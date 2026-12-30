using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    // Capture-only slow motion. Use the live effect entry points so a change
    // to the combat art is visible in the same frame of the review sequence.
    int relicFrame=-1;
    const int RelicFramesPerRank=60;
    void RelicFilm(){
        if(++captureFrame<2)return;
        captureFrame=0;
        if(relicFrame>=0)Snapshot($"frame{relicFrame:D4}");
        if(++relicFrame==4*RelicFramesPerRank){
            GD.Print("RELIC FILM COMPLETE ",relicFrame);
            running=false;GetTree().Quit();return;
        }
        QueueRedraw();
    }
    void PlayRelicFilm(){
        var fx=attackEffects??=new();
        int rank=relicFrame/RelicFramesPerRank;
        float t=(relicFrame%RelicFramesPerRank)/(RelicFramesPerRank-1f);
        var gold=new Color("ffdc9a");
        var mint=new Color("8ccbc1");
        Fill(0,0,1440,900,new Color("081a22"));
        T(57,66,"问 仙    ·    十 二 器",32,gold,450);
        T(720,66,Lore.Ranks[rank+1],31,gold,400,1);
        T(1380,64,$"卷 {new[]{"一","二","三","四"}[rank]}    /    四 境 异 象",20,mint,430,2);
        Fill(52,94,1336,1,new Color("366163"));
        Fill(52,94,1336*(rank+t)/4,2,gold);
        for(int j=0;j<3;j++){
            var d=Design.WindNail+rank*3+j;
            V center=new(270+j*450,291);
            float x=center.X;
            Fill(x-218,117,436,730,new Color("102932"));
            fx.Study(d,center,0,t);
            fx.Submit(GetCanvasItem());
            T(x,481,Formula.All[(int)d].Name,28,gold,398,1);
            Fill(x-172,507,344,1,new Color("35595b"));
            V hub=new(x,690);
            if(j==0){
                V start=hub+V.Left*130,end=hub+V.Right*112;
                if(t<.27f)fx.HighWind(d,start,end,2.87f,18,t/.27f);
                else if(t<.74f){
                    float flight=(t-.27f)/.47f;
                    fx.HighBolt(d,start,start.Lerp(end,flight),2.87f,flight);
                }else fx.HighBurst(d,end,2.45f,18,(t-.74f)/.26f,rank==1);
            }else if(j==1){
                fx.HighWard(d,hub+V.Down*(rank==3?43:rank==2?33:0),rank==3?3.23f:3.56f,t);
            }else{
                V feet=hub+V.Down*44;
                float z=rank==1?2.67f:rank==2?2.54f:3.19f;
                float radius=rank==0?102:rank==1?140:rank==2?125:151;
                if(t<.68f)fx.HighWind(d,feet,feet,z,radius,t/.68f);
                else fx.HighBurst(d,feet,z,radius,(t-.68f)/.32f);
                if(rank==3&&t>=.68f){
                    fx.Submit(GetCanvasItem());
                    for(int n=-1;n<=1;n++){
                        fx.HighBurst(d,feet+new V(n*64,17-Math.Abs(n)*30),3,radius,(t-.68f)/.32f,true,3+n);
                        if(n!=1)fx.Submit(GetCanvasItem());
                    }
                }
            }
            fx.Submit(GetCanvasItem());
        }
    }
    void RelicStudy(int view){
        var fx=attackEffects??=new();
        Fill(0,0,1440,900,new Color("091d24"));
        T(54,57,"问 仙    ·    十 二 器",29,new Color("ffdc9e"),450);
        T(1380,54,view switch{0=>"器  形",1=>"侧  视",_=>"背  视"},20,new Color("99d3cc"),420,2);
        for(int i=0;i<12;i++){
            var d=Design.WindNail+i;
            var f=Formula.All[(int)d];
            float x=207+i/3*342,y=196+i%3*265;
            var center=new V(x,y);
            Fill(x-168,y-114,336,258,new Color(i/3%2==0?"102c33":"112934"));
            fx.Study(d,center,view);
            fx.Submit(GetCanvasItem());
            T(x,y+123,Lore.Ranks[i/3+1]+"   ·   "+f.Name,21,new Color("ffe6b5"),306,1);
        }
    }
    void RelicSheet(){
        var fx=attackEffects??=new();
        Fill(0,0,1440,900,new Color("0b1722"));
        T(55,56,"问 仙   /   法 器 图 录",25,new Color("ffdc9a"),500);
        T(1375,55,"十二器     ·     四境异象",18,new Color("aad0cf"),380,2);
        for(int j=0;j<4;j++){
            int y=79+j*201;
            Fill(48,y,1344,193,new Color(j%2==0?"112432":"10202e"));
            T(120,y+100,Lore.Ranks[j+1],25,new Color("ecd196"),100,1);
            for(int i=0;i<3;i++){
                var d=Design.WindNail+j*3+i;
                var f=Formula.All[(int)d];
                V h=new(365+i*405,y+76);
                float z=j==3?2.38f:2.54f;
                if(i==1)fx.HighWard(d,h+(j==3?V.Down*25:j==2?V.Down*20:V.Zero),j==3?1.71f:2.19f,.34f);
                else if(i==0)fx.HighBolt(d,h+V.Left*162,h+V.Right*(j==0?92:115),z,.58f);
                else fx.HighWind(d,h,h+V.Down*(j==3?21:j==0?24:36),j==1?1.57f:1.81f,63+j*4,.81f);
                fx.Submit(GetCanvasItem());
                if(d==Design.ThunderFlags){
                    fx.HighBurst(d,h+V.Down*21,1.01f,74,.12f,true,7);fx.Submit(GetCanvasItem());
                }
                T(h.X,y+179,f.Name,21,new Color("f6e7ca"),330,1);
            }
        }
    }
    void FlagField(){
        BannerStage(true);
        world.Config["duelForce"]=1;world.Config["evadeWill"]=0;
        var war=world.Campaigns.Single();
        var caster=world.Get(war.SideA[0])!;
        for(int j=caster.Rank;j<4;j++)world.Promote(caster,true);
        Expect(world.GiveTreasure(caster,$"gear.{(int)Design.ThunderFlags}.4.3"),"flags acquired");
        void Place(int id,double x,double y){
            var p=world.Get(id)!;
            p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;
        }
        Place(caster.Id,-58,-15);Place(war.SideA[1],-108,-46);Place(war.SideA[2],-111,12);
        for(int j=0;j<3;j++)Place(war.SideB[j],24,-25+j*10);
        for(int n=0;n<20&&caster.Encounter?.Live?.A.Cast==null;n++)world.Advance(1);
        var cast=caster.Encounter!.Live!.A.Cast!;
        Expect(cast.Blow.Move=="八方雷旗","armed fighter chose flags");
        for(int j=0;j<3;j++){
            var actor=world.Get(war.SideB[j])!;
            var b=actor.Encounter!.Live!.A;
            b.X=b.PrevX=b.HomeX=cast.AimX+18*(j-1);
            b.Y=b.PrevY=b.HomeY=cast.AimY+(j==1?8:-2);
            b.PushUntil=cast.Release+1;b.PushX=b.PushY=0;
        }
        world.Advance(cast.Release-world.Tick+1);
        GD.Print("FLAG HITS ",string.Join(",",cast.Victims));
        Expect(cast.Victims.Length==3&&cast.Victims.All(war.SideB.Contains),"three true lightning strikes");
        camera=new(-16,-18);zoom=3.75f;pointer=new(168,156);selected=0;carry=.2;labels=false;toastLife=0;
    }
    void RelicProbe(){
        if(++captureFrame<6)return;
        captureFrame=0;
        string[] ids=["catalogue","forge","thunder","sunbird","mountain","flags","pieces","side","back","drum","drum-hit","flight","ink","mirror","sand"];
        try{
            int n=probeStep++;
            if(n>0){
                Snapshot(ids[n-1]);
                Expect(Storage.Hash(world)==savedState,"render preserved simulation state");
            }
            if(n==ids.Length){GD.Print("RELICS COMPLETE");running=false;GetTree().Quit();return;}
            if(n is >=6 and <=8){QueueRedraw();return;}
            if(n==5){FlagField();savedState=Storage.Hash(world);QueueRedraw();return;}
            FieldStage(23,false);
            var p=Artisan(Crop,28,68);var q=Artisan(Crop,32,66);
            p.Until=q.Until=World.Year*60;p.End=q.End=100*World.Year;
            p.X=p.FromX=p.ToX=-52;q.X=q.FromX=q.ToX=52;
            p.Y=p.FromY=p.ToY=q.Y=q.FromY=q.ToY=-9;
            if(n is 9 or 10){p.X=p.FromX=p.ToX=-14;q.X=q.FromX=q.ToX=14;}
            pointer=new(135,153);zoom=3.3f;camera=new(0,-54);selected=0;labels=false;carry=.55;toastLife=0;
            if(n==1){
                world.Advance(2);
                world.PlanPath(p,Discipline.Body);
                for(int rank=1;rank<=3;rank++)world.Promote(p,true);
                world.SetVocation(p,Vocation.Forge);p.Shop.Forge.Skill=85;
                var d=Design.Summit;
                world.ForgeBooks[d]=new(){Insight=1,Written=2,Author=p.Id};
                p.Bag.Drawings[(int)d]=1;p.Shop.Known|=1UL<<(int)d;
                Select(p.Id);OpenKit(KitPage.High);index=2;pointer=new(1125,786);
            }
            if(n>=2){
                var d=n switch{
                    2=>Design.ThunderFlags,3 or 11=>Design.SunPin,9 or 10=>Design.TideDrum,
                    12=>Design.VerdictBrush,13=>Design.Gleam,14=>Design.SandPouch,_=>Design.Summit
                };
                int rank=Formula.All[(int)d].Law!.Rank;
                world.Config["evadeWill"]=0;world.Config["duelForce"]=1;
                foreach(var actor in new[]{p,q}){
                    actor.Roots=31;actor.DivineRoots=true;
                    world.PlanPath(actor,Discipline.Body);
                    for(int k=0;k<rank;k++)world.Promote(actor,true);
                }
                Expect(world.GiveTreasure(p,$"gear.{(int)d}.{rank}.2"),"give relic");
                Expect(world.Possess(p)&&world.PlayerChallenge(p,q,DuelMotive.Wealth)=="","duel");
                Expect(world.PlayerStrike(p,q.X,q.Y,Array.IndexOf(world.PlayerAttacks(p),Formula.All[(int)d].Name))=="","strike");
                p.Encounter!.Live!.B.PushUntil=world.Tick+23;
                for(int t=0;t<16&&p.Encounter?.Live?.A.Cast==null;t++)world.Advance(1);
                var cast=p.Encounter!.Live!.A.Cast!;
                Expect(cast.RelicId!=0,"selected artifact");
                int offset=n switch{2=>1,3=>2,10=>1,11 or 12 or 13=>(int)((cast.End-cast.Release)*.73),_=>-1};
                world.Advance(cast.Release-world.Tick+offset);camera.Y=-41;selected=0;
                if(d==Design.TideDrum){
                    zoom=4.55f;camera.Y=-35;
                    if(n==10)Expect(cast.Resolved>0&&!cast.Miss&&cast.Blow.Loss>0,"drum hit in frame");
                }
            }
            savedState=Storage.Hash(world);QueueRedraw();
        }catch(Exception e){GD.PrintErr("RELICS FAILED ",probeStep," ",e);running=false;GetTree().Quit(2);}
    }
}
