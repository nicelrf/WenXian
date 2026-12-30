using Godot;
using WenXian.Sim;
using static WenXian.Sim.BodySlot;

namespace WenXian.Game;

public partial class Main {
    void GearCareProbe(){
        if(++captureFrame%5!=0)return;
        try{
            Actor Owner()=>world.Get(selected)!;
            Wearable RobeOf()=>Owner().Bag.AttireItems!.Single(i=>i.Info.Slot==Robe);
            switch(++probeStep){
                case 1:{
                    world=new World(418,0,rules,new(rules.Default){["wearRisk"]=0},
                        maps:[Region.Generate(418,0,128,128)]);
                    EnterWorld();Speed(0);zoom=4;
                    var p=SpawnForPanel(new BirthPlan{Name="齐念舟"});
                    world.PlanPath(p,Discipline.Body);world.Promote(p,true);p.Stones=1000;
                    world.AcquireWear(p,Armory.Weapon(1,0),false);
                    world.AcquireWear(p,Armory.Get(1,Robe,Affinity.Defense,8),false);
                    p.Wearing(Robe)!.Wear=441;
                    Select(p.Id);toastLife=0;break;
                }
                case 2:Press(Key.F7);break;
                case 3:Click(870,75);break;
                case 4:Expect(wearView==WearView.Owned&&wearList[0]==RobeOf(),"owned sorted by actual item");
                    Snapshot("01-owned");Click(1160,694);break;
                case 5:Expect(carePiece==RobeOf(),"open care from bag");
                    Snapshot("02-care");savedState=Storage.Hash(world);Click(1153,437);break;
                case 6:Expect(view==Page.Confirm&&dialogText.Contains("强化"),"confirm upgrade");Press(Key.Escape);break;
                case 7:Expect(view==Page.Armory&&Storage.Hash(world)==savedState,"cancel changes nothing");
                    Click(1153,437);break;
                case 8:Click(918,533);break;
                case 9:Expect(RobeOf().Grade==2&&RobeOf().Wear==441,"upgrade same item");
                    Snapshot("03-upgrade");Click(1153,536);break;
                case 10:Expect(view==Page.Confirm&&dialogText.Contains("维修"),"confirm repair");Click(918,533);break;
                case 11:Expect(RobeOf().Wear==0&&RobeOf().Grade==2,"repair leaves grade");
                    Snapshot("04-repair");Press(Key.Escape);break;
                case 12:Expect(carePiece==null&&wearView==WearView.Owned,"back to gear list");
                    Press(Key.Escape);break;
                case 13:savedState=Storage.Hash(world);Press(Key.F5);Load("quick");Speed(0);Select(1);break;
                case 14:Expect(Storage.Hash(world)==savedState&&RobeOf().Grade==2,"quick save and reload");
                    Press(Key.F7);break;
                case 15:Click(871,74);break;
                case 16:Click(1295,694);break;
                case 17:Expect(!RobeOf().Equipped,"remove before recycling");Click(1160,694);break;
                case 18:Expect(carePiece==RobeOf(),"same spare selected by serial");
                    Snapshot("05-spare");Click(1153,636);break;
                case 19:Expect(view==Page.Confirm&&dialogText.Contains("永久销毁"),"confirm irreversible action");
                    Snapshot("06-confirm");Click(918,533);break;
                case 20:Expect(carePiece==null&&wearList.Count==1&&world.SunkenWear.SequenceEqual([2L]),"recycle once and refresh");
                    Snapshot("07-recycled");Click(1160,694);break;
                case 21:Expect(carePiece?.Info.Slot==Weapon,"inspect remaining weapon");
                    savedState=Storage.Hash(world);pointer=new(323,252);break;
                case 22:Snapshot("10-turntable");pointer=new(412,252);break;
                case 23:Snapshot("11-turntable");Expect(savedState==Storage.Hash(world),"weapon turntable is visual only");
                    Press(Key.Escape);break;
                case 24:Press(Key.Escape);break;
                case 25:Press(Key.F3);break;
                case 26:ClickGroup("穿戴装备");break;
                case 27:Expect(VisibleRules().Any(r=>r.Id=="wearUpgrade")&&VisibleRules().Any(r=>r.Id=="wearRecycle"),"F3 gear fields");
                    Snapshot("08-settings");Click(1186,622);break;
                case 28:Expect(HasChanges()&&world.I("wearLoss")==rules.Default["wearLoss"],"loss adjustment staged only");
                    Click(942,695);break;
                case 29:Snapshot("09-settings");Click(1204,776);break;
                case 30:Click(1204,776);break;
                case 31:Expect(world.I("wearLoss")==rules.Default["wearLoss"]+1&&!HasChanges(),"review and apply wear rule");
                    GD.Print("GEAR CARE COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("GEAR CARE FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
