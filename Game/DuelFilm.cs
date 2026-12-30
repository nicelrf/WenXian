using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    Actor[]? filmDuelActors;
    int duelTake,duelFrame,duelWarm;
    long duelStart;
    readonly Dictionary<int,double> filmDuelLoss=[];

    void StartDuelFilm(){
        FieldStage(23);
        world.Apply(rules,new(world.Config){["duelForce"]=12,["visitors"]=0,["raidKill"]=0,
            ["concede"]=100,["warKill"]=0,["warParty"]=3,["rounds"]=4});
        var map=world.Maps[0];
        var at=map.Point(Crop);
        Actor fighter(Discipline school,double dx,double dy,int cell=Crop){
            var p=Artisan(cell,28,school switch{Discipline.Spirit=>69,Discipline.Spell=>67,_=>68});
            world.PlanPath(p,school);world.Promote(p,true);
            p.Xp=world.Need(p)*.375;p.Fatigue=0;p.Until=World.Year;
            p.X=p.FromX=p.ToX=at.X+dx;p.Y=p.FromY=p.ToY=at.Y+dy;
            p.Bag.Gear.Clear();p.Bag.Papers.Clear();
            if(school!=Discipline.Spell){
                int style=school==Discipline.Spirit?Armory.Staff:2;
                Expect(world.AcquireWear(p,Armory.Weapon(1,style),true),"斗法演示戴装");
            }
            if(school==Discipline.Spirit){
                Expect(world.PackLimit(p)>=3,"筑基中期灵契容量");
                p.Wolves!.Add(new(){Number=++p.WolfSerial,Born=world.Tick});
                if(duelTake==0)p.Wolves[1].Health=.29;
            }
            world.RefreshOffers(p);return p;
        }
        var keeper=fighter(Discipline.Spirit,-65,0);
        if(duelTake==0){
            var foe=fighter(Discipline.Body,55,9);
            Expect(world.Challenge(keeper,foe,DuelMotive.Wealth) is {Live:not null},"地图上开启灵修与体修单挑");
            filmDuelActors=[keeper,foe];
        }else{
            var front=fighter(Discipline.Body,-37,27);
            var caster=fighter(Discipline.Spell,-71,-24);
            var rival=fighter(Discipline.Body,73,-8);
            var second=fighter(Discipline.Spell,95,27);
            filmDuelActors=[keeper,front,caster,rival,second];
            int site=world.Locate(0,Crop);
            Sect Court(int cell,Actor[] people){
                var chief=Artisan(cell,32);chief.Until=World.Year;
                world.PlanPath(chief,Discipline.Body);world.Promote(chief,true);
                Expect(world.FoundSect(chief),"演练宗门成立");
                chief.DuelReady=World.Year;
                var sect=world.Leads(chief)!;
                foreach(var person in people){
                    person.Friend=chief.Id;
                    person.Site=chief.Site;
                    Expect(world.Admit(sect,person),world.AdmissionBlock(sect,person));
                    person.Site=site;
                }
                return sect;
            }
            var a=Court(Crop-12,[keeper,front,caster]);var b=Court(Crop+12,[rival,second]);
            world.Reindex();
            Expect(world.DeclareWar(a,b,"争夺山口",site),"开启真实宗战");
            var campaign=world.Campaigns.Single();
            campaign.SideA.AddRange([keeper.Id,front.Id,caster.Id]);campaign.SideB.AddRange([rival.Id,second.Id]);
            a.Formation=b.Formation=null;
            for(int i=0;i<20&&world.ActiveDuels.Count<5;i++)world.Advance(1);
            Expect(world.ActiveDuels.Count==5,"三对二同时到场");
            Expect(world.OrderWar(front,keeper.Id)&&world.OrderWar(keeper,rival.Id),"体修受命掩护，灵修锁定敌方前排");
        }
        selected=following=0;pointer=new(-500,-500);labels=false;toastLife=0;
        camera=new((float)at.X,(float)at.Y-14);zoom=3.75f;
        duelStart=world.Tick;duelFrame=0;duelWarm=8;carry=.01;
        filmDuelLoss.Clear();
        GD.Print($"DUEL FILM take={duelTake+1} tick={world.Tick} seed={world.Seed} keeper={keeper.Id}");
    }

    void FilmDuel(){
        try{
            if(filmDuelActors==null){Engine.MaxFps=0;StartDuelFilm();QueueRedraw();return;}
            if(duelWarm>0){duelWarm--;QueueRedraw();return;}
            if(duelFrame%21==0||duelFrame==0){
                var keeper=filmDuelActors[0];var b=keeper.Encounter?.Live?.A;
                GD.Print($"FILM tick={world.Tick} wolves={b?.Pack?.Wolves.Count??0} draw3D={Sky.PackDraws} focus={b?.Pack?.Target} why={keeper.Why}");
            }
            using(var shot=GetViewport().GetTexture().GetImage()){
                string path=System.IO.Path.Combine(capture,$"duel{duelTake+1}-{duelFrame:D4}.jpg");
                if(shot.SaveJpg(path,.88f)!=Error.Ok)throw new IOException(path);
            }
            duelFrame++;
            bool active=filmDuelActors[0].Encounter?.Live!=null;
            if(duelFrame>=30&&(!active||world.Tick-duelStart>=109)){
                GD.Print($"DUEL CLIP {duelTake+1} frames={duelFrame} end={world.Tick} hash={Storage.Hash(world)}");
                duelTake++;filmDuelActors=null;
                if(duelTake==2){GD.Print("DUEL PACK FILM COMPLETE");running=false;GetTree().Quit();}
                return;
            }
            if(duelFrame%3==0){
                if(duelTake==1&&world.Tick-duelStart==29&&filmDuelActors[4].Encounter?.Unit is {Out:false}){
                    bool changed=world.OrderWar(filmDuelActors[0],filmDuelActors[4].Id);
                    GD.Print("FILM 转火 ",changed);
                }
                if(duelTake==1&&world.Tick-duelStart==54&&filmDuelActors[0].Encounter?.Unit is {Out:false}){
                    // Show the normal player withdrawal on the same shared field.
                    var keeper=filmDuelActors[0];
                    if(world.Possess(keeper))GD.Print("FILM 附身撤离 ",world.PlayerWithdraw(keeper));
                }
                world.Advance(1);
                foreach(var p in filmDuelActors){
                    var d=p.Encounter;
                    if(d?.Live!=null){
                        filmDuelLoss[p.Id]=d.Unit?.Loss??(p.Id==d.First?d.Reply.Loss:d.Attack.Loss);
                        foreach(var r in d.Rounds.Where(r=>r.Tick==world.Tick&&(d.Unit==null||!r.SecondLeads))){
                            if(d.Unit==null&&p.Id!=d.First)continue;
                            var blow=r.SecondLeads?r.Reply:r.Attack;
                            GD.Print($"CONTACT {world.Tick} {r.Source} {r.Target} {blow.Move} {blow.Guard} {blow.Loss:F5}");
                        }
                    }
                }
            }
            carry=.01+duelFrame%3/3d;
            AimDuelFilm();
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("DUEL FILM FAILED ",e);running=false;GetTree().Quit(2);}
    }

    void AimDuelFilm(){
        V low=new(float.PositiveInfinity,float.PositiveInfinity),high=-low;
        void Include(double x,double y){
            low=new(Math.Min(low.X,(float)x),Math.Min(low.Y,(float)y));
            high=new(Math.Max(high.X,(float)x),Math.Max(high.Y,(float)y));
        }
        foreach(var p in filmDuelActors!){
            if(p.Encounter is not {Live:{} pair} d){Include(p.X,p.Y);continue;}
            var body=p.Id==d.First?pair.A:pair.B;
            Include(body.X,body.Y);
            if(body.Pack is {} pack)foreach(var pet in pack.Wolves)Include(pet.X,pet.Y);
        }
        camera=camera.Lerp((low+high)*.5f-V.Down*16,.17f);
        float framing=Math.Min(4.15f,Math.Min(1150/(high.X-low.X+100),570/(high.Y-low.Y+70)));
        zoom=Mathf.Lerp(zoom,framing,.15f);
    }

    void DuelFilmCaption(){
        var actors=filmDuelActors!;
        Color bg=new("142321ee"),gold=new("e6c68c"),text=new("f9efd7"),green=new("8adeb1"),red=new("e78d6e");
        Fill(0,0,1440,84,bg);Fill(0,779,1440,121,bg);
        SealText(28,57,"问仙",43,gold);
        T(151,50,duelTake==0?"修士斗法 · 单挑":"修士斗法 · 三对二",26,text,460,0,true);
        T(1405,50,$"{(world.Tick-duelStart+carry)/10:F1} 秒",23,gold,180,2);
        int width=1440/actors.Length;
        for(int i=0;i<actors.Length;i++){
            var p=actors[i];var d=p.Encounter;
            var b=d?.Live is {} live?p.Id==d.First?live.A:live.B:null;
            float x=width*i+21,hp=(float)(1-filmDuelLoss.GetValueOrDefault(p.Id));
            T(x,814,$"{p.Name} · {World.PathName(p.Path)}",22,text,width-76,0,true);
            T(x+width-42,814,$"{hp:P0}",20,hp<.35?red:green,67,2);
            Fill(x,828,width-42,5,new Color("45554e"));Fill(x,828,(width-42)*hp,5,hp<.35?red:green);
            string move=b?.Withdrawing==true?"正在撤离":b?.HealRelease>0?(b.HealWolf>0?"举杖疗伤":"举杖增伤"):
                b?.LastHeal>0&&world.Tick-b.LastHeal<3?(b.HealWolf>0?"法杖疗伤生效":"法杖增伤生效"):
                b?.Pack is {Deployed:true} pack?$"灵狼 {pack.Wolves.Count} 只 · "+(pack.Target==0?"回护":world.Who(pack.Target)):
                b?.Cast is {} cast?cast.Blow.Move:d?.Unit is {Support:>0} unit?"援护 "+world.Who(unit.Support):p.Why;
            T(x,864,move,18,green,width-42);
        }
    }
}
