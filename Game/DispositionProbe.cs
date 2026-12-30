using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    // --disposition in the simulator produces these isolated fixtures.
    void DispositionProbe(){
        if(++captureFrame%6!=0)return;
        if(probeStep is 29 or 34&&!hintLayer.Visible&&Time.GetTicksMsec()-hintSince<1800){
            QueueRedraw();return;
        }
        void Show(string name,int id=1){
            world=Storage.Read(System.IO.Path.Combine(capture,name+".wxs"),rules);
            EnterWorld();Speed(0);Select(id);toastLife=0;pointer=new(714,36);
            savedState=Storage.Hash(world);
        }
        try{
            switch(++probeStep){
                case 1:Show("before");break;
                case 2:case 7:
                    Snapshot(probeStep==2?"before-profile":"after-profile");Press(Key.N);break;
                case 3:case 8:Expect(view==Page.Sea,"see actual decision");Click(866,68);break;
                case 4:case 9:{
                    var point=seaCorner+weave.Spot[(int)Work.Aid];Click(point.X,point.Y);pointer=new(1235,335);break;
                }
                case 5:case 10:{
                    bool prior=probeStep==5;
                    var p=world.Get(1)!;var f=p.Mind.Recent[0];
                    Expect(seaPick==Work.Aid&&seaPast==0&&f.Rolled&&f.Choice==(prior?Work.Aid:Work.Meditate)&&
                        f.Patient==4&&f.Profile(p).Name==(prior?"重情":"薄情")&&
                        f.Preference(Work.Aid,p)==World.Mix(f.Personality[(int)Work.Aid],f.Profile(p).Score(Work.Aid),40)&&
                        Storage.Hash(world)==savedState,"historical preference, actual 60/40 blend and read-only UI");
                    GD.Print($"AID {p.Name} {f.Choice} {f.Probability(Work.Aid):P2}");
                    Snapshot(prior?"before-odds":"after-odds");Press(Key.N);break;
                }
                case 6:Show("after");break;
                case 11:case 15:Click(1050,204);break;
                case 12:case 16:Expect(view==Page.Temperament,"personality details");Click(647,122);break;
                case 13:case 17:
                    Expect(sub==1&&temperamentHistory.Length==(probeStep==13?1:2),"transition timeline");
                    Snapshot(probeStep==13?"cold":"softened");Click(790,700);break;
                case 14:case 18:
                    Expect(Inspecting&&part==1&&Storage.Hash(world)==savedState,"biography link");
                    Snapshot(probeStep==14?"acquired-life":"softened-life");
                    if(probeStep==14)Show("softened");
                    else Show("reversal",2);
                    break;
                case 19:Click(1050,204);break;
                case 20:Click(647,122);break;
                case 21:
                    Expect(sub==1&&world.Get(2)!.History.Any(h=>h.Change is {From:5,To:4}),"opposite choices changed disposition");
                    Snapshot("reversal");Click(765,122);break;
                case 22:Click(864,68);break;
                case 23:case 25:{
                    var action=probeStep==23?Work.Share:Work.Hoard;
                    var point=seaCorner+weave.Spot[(int)action];Click(point.X,point.Y);pointer=new(1235,335);break;
                }
                case 24:Expect(seaPast==0&&seaPick==Work.Share&&world.Get(2)!.Mind.Recent[0].Profile(world.Get(2)!).Name=="慷慨","new attitude used on next division");
                    Snapshot("new-mind");Click(756,68);break;
                case 26:Expect(seaPast==1&&seaPick==Work.Hoard&&world.Get(2)!.Mind.Recent[1].Profile(world.Get(2)!).Name=="吝啬"&&
                    Storage.Hash(world)==savedState,"old decision uses the earlier disposition");
                    Snapshot("old-mind");Show("pending");break;
                case 27:Click(1050,204);break;
                case 28:Click(503,122);break;
                case 29:{
                    var actor=world.Get(1)!;
                    var m=world.PendingHearts(actor).Single();
                    Expect(sub==2&&actor.Temper.Name=="重情"&&m.Trace is {Moments:[{Field:Experience.Bond},{Field:Experience.Bond}]}&&
                        m.Total==2*world.Feeling(actor,Experience.Bond)&&m.Total<world.HeartNeed(actor,m.Kind),"two real pleas below threshold");
                    Snapshot("response");pointer=new(782,710);break;
                }
                case 30:Expect(hintLayer.Visible&&hintText.Contains("还差"),"pending hover explains the remaining evidence");
                    Snapshot("pending-heart");Click(647,122);break;
                case 31:Expect(sub==1&&temperamentHistory.Length==0&&Storage.Hash(world)==savedState,"pending is not an actual change");
                    Show("after");break;
                case 32:Click(1050,204);break;
                case 33:Click(647,122);break;
                case 34:pointer=new(775,704);break;
                case 35:{
                    var h=world.Get(1)!.History[temperamentHistory.Single()].Change!;
                    Expect(h.Trace is {Events:3} t&&t.Total>=t.Need&&Storage.Hash(world)==savedState,"immutable evidence in biography");
                    Expect(hintLayer.Visible&&hintText.Contains("许渡")&&hintText.Contains("顾望舒")&&hintText.Contains("苏远山")&&
                        hintText.Contains("当时需"),"historical hover shows all three causes and threshold");
                    Snapshot("change-detail");Click(503,122);break;
                }
                case 36:Expect(sub==2&&!world.PendingHearts(world.Get(1)!).Any(),"settled evidence cleared");
                    Snapshot("settled");GD.Print("DISPOSITION COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("DISPOSITION FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
