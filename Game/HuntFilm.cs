using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    HuntTrial? runD;
    int dFrame,dTake,dWarm,dHold,dSamples=3;
    void FilmHunt(){
        try{
            if(runD==null){
                Engine.MaxFps=0;
                // Record actual intermediate poses for the equipment comparison.
                dSamples=OS.GetCmdlineUserArgs().Contains("--hunt-detail")?9:3;
                runD=new HuntTrial(rules,dTake,msg=>GD.Print(msg),command!="hunt-film",command=="trio-unarmed");
                if(command=="trio-care"){
                    runD.P[2].Wolves![1].Health=.28;
                    GD.Print("CARE 第二只狼预置受伤，气血28%");
                }
                world=runD.W;EnterWorld();Speed(0);ViewWild(1,runD.Mark);
                selected=following=0;pointer=new(-500,-500);labels=false;toastLife=0;
                dFrame=0;dWarm=10;dHold=0;
                AimHunt(true);QueueRedraw();return;
            }
            if(dWarm>0){dWarm--;QueueRedraw();return;}
            {
                using var screen=GetViewport().GetTexture().GetImage();
                var name=System.IO.Path.Combine(capture,$"fight{dTake+1}-{dFrame:D4}.jpg");
                if(screen.SaveJpg(name,.96f)!=Error.Ok)throw new IOException(name);
                if(dFrame%60==0)GD.Print($"ROLL {dTake+1} f={dFrame} tick={world.Tick} camera={camera} zoom={zoom:F2}");
                if(command!="hunt-film"&&Sky.PackDraws>0&&dFrame%dSamples==0)GD.Print($"WOLVES tick={world.Tick} draws={Sky.PackDraws}");
            }
            dFrame++;
            // Keep the real death animation and any late projectile on
            // screen. Stop scoring at the deciding hit.
            if(runD.Over>=0&&command!="hunt-film"&&runD.B.Dead>=0&&world.Tick<runD.Over+12){
                if(dFrame%dSamples==0)world.Advance(1);
            }else if(runD.Over>=0){
                if(++dHold>=2*dSamples/3){
                    GD.Print($"CLIP OK {dTake+1} frames={dFrame} end={world.Tick} decision={runD.Over}");
                    dTake++;runD=null;
                    bool trio=command!="hunt-film";
                    if(dTake==(trio?1:3)){GD.Print(trio?"TRIO HUNT OK":"THREE FIGHTS OK");running=false;GetTree().Quit();}
                    return;
                }
            }else if(dFrame%dSamples==0)runD.Step();
            carry=dHold>0?0:(dFrame%dSamples)/(double)dSamples;
            AimHunt(false);QueueRedraw();
        }catch(Exception e){GD.PrintErr("FILM ERROR ",e);running=false;GetTree().Quit(1);}
    }
    void AimHunt(bool instant){
        var d=runD!;var m=world.Maps[1];
        var pos=World.BeastPosition(m,d.B,WildTime);
        V center=new((float)pos.X,(float)pos.Y);
        V lo=center,hi=center;
        foreach(var p in d.P){
            if(world.Get(p.Id)==null||world.OnMap(p)!=1)continue;
            var motion=world.MotionAt(p,carry);
            var here=new V((float)motion.X,(float)motion.Y);
            lo=new V(Math.Min(lo.X,here.X),Math.Min(lo.Y,here.Y));
            hi=new V(Math.Max(hi.X,here.X),Math.Max(hi.Y,here.Y));
        }
        V focus=(lo+hi)*.5f-new V(0,18);
        float wanted=Math.Min(5.1f,Math.Min(1110/(hi.X-lo.X+100),530/(hi.Y-lo.Y+63)));
        camera=instant?focus:camera.Lerp(focus,1-Mathf.Pow(.89f,3f/dSamples));
        zoom=instant?wanted:Mathf.Lerp(zoom,wanted,1-Mathf.Pow(.91f,3f/dSamples));
    }
    void HuntCaption(){
        var d=runD!;
        bool trio=command!="hunt-film";
        var foe=World.Scouts[d.B.Kind-8];
        Color dark=new("102725f7"),ivory=new("fff1d0"),jade=new("83d6b5"),sand=new("e4bf79"),soft=new("b2c6b6"),rust=new("ef9474"),basebar=new("415251");
        Fill(0,0,1440,101,dark);Line(0,100,1440,sand);
        SealText(36,67,"问仙",43,sand);
        T(153,44,"十万大山",23,ivory,200,0,true);
        T(154,76,trio?"筑基中期  ·  三人围猎":"炼气六层  ·  三人围猎",17,soft);
        T(720,45,d.B.Name,30,ivory,310,1,true);
        T(480,45,World.RealmName(foe.Rank,foe.Stage),18,rust);
        T(960,45,$"{100*d.B.Hp:F1}%",22,ivory,175,2);
        Fill(480,65,480,10,basebar);Fill(480,65,(float)d.B.Hp*480,10,rust);
        T(1400,45,command=="trio-care"?"治疗复测  ·  预置伤狼":command=="trio-unarmed"?"三修空装  ·  自主围猎":trio?"三修满装  ·  自主围猎":$"第{new[]{"一","二","三"}[d.Take]}场   /   三场",23,sand,330,2,true);
        T(1400,75,$"场内计时    {(world.Tick+carry)/10:F1} 秒",18,soft,325,2);
        Fill(0,780,1440,120,dark);Line(0,780,1440,sand);
        for(int i=0;i<3;i++){
            int left=i*480+36;var p=d.P[i];float hp=(float)(1-d.Lost[i]);
            bool dead=world.Get(p.Id)==null;
            bool aim=d.B.Target==p.Id&&!dead;
            Color shade=dead?soft:aim?sand:ivory;
            if(i>0)DrawLine(new V(left-36,803),new V(left-36,878),basebar,1);
            T(left,825,p.Name,26,shade,145,0,true);
            if(trio){
                T(left+97,824,World.PathName(p.Path),18,sand);
                if(!dead&&d.B.Dead<0){
                    string act=world.Mountains!.Visits.GetValueOrDefault(p.Id)?.Withdrawing==true?"负伤撤离":
                        p.Why.Contains("拉开距离")?"跑步拉距":p.Leg is {CoverBeast:>0}?"移步掩护":
                        p.Moving?"跟进":d.B.Target==0?"同行":p.Path==Discipline.Body?"贴身迎击":p.Path==Discipline.Spirit?"御狼":"停步掩护";
                    T(left+155,824,(aim?"被追击 · ":"")+act,17,aim?rust:jade,165);
                }
            }else if(aim)T(left+116,824,"被追击",17,rust);
            if(!trio&&!dead&&d.B.Dead<0){
                if(world.Mountains!.Visits.GetValueOrDefault(p.Id)?.Withdrawing==true)
                    T(left+194,824,"负伤撤离",17,rust);
                else if(aim&&p.Moving&&world.Footwork(p,carry).Style==Gait.Run)
                    T(left+194,824,p.Why.Contains("拉开距离")?"跑步拉距":"奔跑中",17,jade);
                else if(!aim&&d.B.Target>0&&p.Party!=null&&p.Why.Contains("掩护"))
                    T(left+116,824,p.Leg is {CoverBeast:>0}?"移步掩护":p.Moving?"跟进掩护":"停步掩护",17,jade);
            }
            T(left+408,825,dead?"阵亡":$"{hp*100:F1}%",23,dead?rust:shade,145,2);
            Fill(left,838,408,7,basebar);if(hp>0)Fill(left,838,408*hp,7,hp<.35f?rust:jade);
            var f=world.WildCombat.GetValueOrDefault(p.Id);
            var last=world.LastShots?.FirstOrDefault(c=>c.Fallen==p.Id)?.Shot;
            string now=dead?(last==null?"已阵亡":last.Blow.Move+(last.Resolved==0?" · 飞行":last.Miss?" · 落空":" · 命中")):f?.Attack?.Shot is {} a?a.Blow.Move+(a.Release>world.Tick?" · 蓄势":" · 飞行"):f?.Contact?.Shot is {} s?s.Blow.Move+(s.Miss?" · 落空":" · 命中"):p.Why.Contains("撤")?"撤离中":p.Moving?"行进中":"待机";
            if(f?.Pack is {} pack){
                now=pack.Release==0&&world.Tick>=pack.Called+5?"灵狼围攻 · 无法杖增伤":
                    pack.Release==0?"唤狼 · "+pack.Wolves.Count+" 狼出战":
                    pack.Release>world.Tick?f.Move+" · 施法":
                    pack.Heal>0?"法杖疗伤 · 已生效":pack.Blessed>world.Tick?"法杖增伤 · 已生效":"灵狼围攻";
            }
            if(trio&&d.B.Dead>=0&&!dead)now="战斗结束";
            if(command=="trio-care"&&p.Path==Discipline.Spirit&&p.Wolves?.Find(w=>w.Number==2) is {} patient)
                now=patient.Name(p.Id)+$" {patient.Health:P0}  ·  "+(f?.Pack is {Heal:>0} h?h.Release>world.Tick?"举杖治疗":"治疗生效":now);
            T(left,877,now,18,dead?soft:jade,253);
            T(left+408,877,(trio&&p.Path==Discipline.Spirit?"狼群":"")+$"命中 {d.Landed[i]} 次",18,soft,155,2);
        }
        if(d.Over>=0){
            Fill(422,647,596,83,dark);Border(422,647,596,83,sand);
            T(720,699,$"{d.Outcome}   ·   {d.B.Name}剩余气血 {100*d.B.Hp:F1}%",26,ivory,568,1,true);
        }
    }
}
