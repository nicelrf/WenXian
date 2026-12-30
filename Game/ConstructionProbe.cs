using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    int worksFrame,worksRound;
    void ConstructionProbe(){
        try{
            bool film=OS.GetCmdlineUserArgs().Contains("--film");
            bool series=!film&&OS.GetCmdlineUserArgs().Contains("--series");
            if(!film&&++captureFrame%3!=0)return;
            void CaptureStage(string name){
                if(!series||worksRound%10==0)Snapshot(series?$"look{worksRound:00}-{name}":name);
            }
            int f=worksFrame++;
            if(f==0){
                const int n=96,c=n*48+48;
                int seed=1405+worksRound*397,look=series?worksRound:12;
                while(World.FoundingLook(seed,1,0)!=look)seed++;
                world=new World(seed,0,rules,new(rules.Default){
                    ["visitors"]=0,["settle"]=0,["stipend"]=0,["directPay"]=0,["robePrice"]=99999,["courtShare"]=0,["sectChance"]=0,["courtAid"]=0,["shopChance"]=0,["artisanRate"]=0
                },[Region.Generate(315,0,n,n,pixels:Enumerable.Repeat((byte)1,n*n).ToArray())]);
                var head=world.SpawnAt(0,c);world.Promote(head,true);head.Stones=1000;head.Until=World.Year*2;
                Expect(world.FoundSect(head),"founding");
                var court=world.Leads(head)!;court.Stones=5000;
                Expect(court.Appearance==look,$"look {look:00}, seed {seed}");
                var p=world.SpawnAt(0,c+1);p.Stones=0;p.Until=World.Year;world.SetConsignment(p,false);
                Expect(world.Admit(court,p),"disciple joins");
                world.Advance(World.Month);
                Expect(p.Act==Work.Construct&&p.Moving&&court.SiteWork?.Builder==p.Id,"assigned and walking");
                for(int i=0;i<World.Month*4&&p.Moving;i++)world.Advance(1);
                Expect(p.Act==Work.Construct&&!p.Moving&&court.SiteWork?.Done==0,"actual arrival");
                Expect(court.SiteWork?.Duration==World.Year,"one year of actual construction after travel");
                world=Storage.Decode(Storage.Encode(world),rules);
                EnterWorld();Speed(0);zoom=4;labels=true;toastLife=0;
                pointer=new V(1405,35);
                var t=world.Sites[court.Site];var (x,y)=court.SiteWork!.Plot.Anchor;
                camera=new(t.X+x,t.Y+y-29);
                QueueRedraw();return;
            }
            var s=world.Sects.Values.Single();
            var a=world.Get(2)!;
            if(film){
                if(f<5){QueueRedraw();return;}
                int frame=f-5;
                Snapshot($"frame{frame:000}");
                const int framesPerTick=30/World.TickRate,workFrames=World.Year*framesPerTick;
                if(frame>=workFrames+29){Expect(s.Has(Hall.Alchemy)&&a.Stones==60,"film completion");running=false;GetTree().Quit();return;}
                if(frame<workFrames){
                    carry=((frame+1)%framesPerTick)/(double)framesPerTick;
                    if(carry==0)world.Advance(1);
                }
                QueueRedraw();return;
            }
            if(f<=6){
                var job=s.SiteWork!;
                Expect(job.Done==(f-1)*World.Month*2&&job.Stage==f-1&&Activity(a)==FieldCycle.Construct&&rendered.Any(v=>v.id==a.Id)&&
                    scenery.Any(v=>v.Site==s.Site&&v.House==job.Plot&&v.Sprite==art.Courts[s.Appearance].Site(job)),
                    "onsite hammer + Blender stage "+job.Stage);
                CaptureStage($"stage{job.Stage}");
                if(f<6)world.Advance(2*World.Month);
                else OpenSect(s,job.Plot);
            }else if(f==7){
                Expect(view==Page.Compound&&hallTab==0,"job opens overview");CaptureStage("status");
                Click(324,747);
            }else if(f==8){
                Expect(view==Page.Game&&zoom>3,"locate site");CaptureStage("located");
                world.Advance(s.SiteWork!.Duration-s.SiteWork.Done-1);
                Expect(s.SiteWork?.Done==World.Year-1&&!s.Has(Hall.Alchemy)&&a.Stones==59,"no early completion or final wage");
                world.Advance(1);
            }else if(f==9){
                Expect(s.Has(Hall.Alchemy)&&a.Stones==60&&s.Stones==4840&&Activity(a)!=FieldCycle.Construct,"completed and paid");
                CaptureStage("finished");OpenSect(s);AtHall(6);
            }else{
                CaptureStage("accounts");
                Expect(s.ConstructionPaid==60&&s.LabourPaid==0&&s.Accounts.Any(e=>e.Name==a.Name&&e.Change==-60),"ledger shows builder and actual pay");
                GD.Print($"CONSTRUCTION ROUND {++worksRound:00} PASS");
                if(series&&worksRound<Sect.Looks){worksFrame=0;return;}
                GD.Print("CONSTRUCTION PASS");running=false;GetTree().Quit();
            }
            QueueRedraw();
        }catch(Exception ex){GD.PrintErr(ex.ToString());running=false;GetTree().Quit(1);}
    }
}