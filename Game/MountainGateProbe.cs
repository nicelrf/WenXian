using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    int firstHumanGateLook;
    void MountainGateProbe(){
        if(++captureFrame%8!=0)return;
        try{
            World Valley(int seed)=>new(seed,0,rules,new(rules.Default){["risk"]=0,["visitors"]=0,["wildsVisit"]=0},
                [Region.Generate(seed,0,128,128)],greatWild:true);
            var p=world.People.FirstOrDefault();
            int mount=world.GreatWildMap;
            switch(++probeStep){
                case 1:
                    world=Valley(418);
                    int gate=world.HumanMountainGates[0],cell=world.Cell(gate);
                    firstHumanGateLook=cell%4;
                    var person=world.SpawnAt(0,cell,new BirthPlan{Name="陆青禾",Roots=1});
                    EnterWorld();Speed(0);Select(person.Id,false);
                    Expect(world.Possess(person),"炼气修士可操作界门");
                    var at=world.Maps[0].Point(cell);
                    camera=new V(at.X,at.Y-36);zoom=2.4f;
                    break;
                case 2:
                    Expect(Native(firstHumanGateLook),"青玉月门近景精度 "+firstHumanGateLook);
                    Snapshot("01-青玉月门");
                    Press(Key.Y);
                    break;
                case 3:
                    Expect(view==Page.GreatWild,"十万大山面板已打开");
                    Click(890,141);break;
                case 4:
                    Expect(mountainGateList,"可在面板选择山界门");
                    Snapshot("02-选门");
                    Click(1060,616);break;
                case 5:
                    Expect(view==Page.Game&&p!=null&&world.Passage(p) is {Mode:Way.Gate} enter&&
                        enter.Start==world.Tick&&enter.Due==world.Tick+1,"界面确认后炼气修士立即过门");
                    world.Advance(p!.Until-world.Tick);
                    Expect(world.OnMap(p)==mount,"炼气实际抵山");
                    FocusControl(p);
                    zoom=2.4f;
                    var foot=world.MotionAt(p);
                    camera=new V((float)foot.X,(float)foot.Y-35);
                    break;
                case 6:
                    Expect(mountainGateArt.Skip(4).Any(x=>x!=null),"山界太古石门模型投影载入");
                    Snapshot("03-太古石门");
                    OpenMountainGateList(world.MountainGates[0]);
                    break;
                case 7:Click(1060,616);break;
                case 8:
                    Expect(p!=null&&world.Passage(p) is {Mode:Way.Gate} exit&&
                        exit.Start==world.Tick&&exit.Due==world.Tick+1,"从选定的山界门立即返程");
                    world.Advance(p!.Until-world.Tick);
                    Expect(p.Site==world.HumanMountainGates[0]&&world.OnMap(p)==0,"穿门回到原人界门");
                    world.ReleasePossession();ResetControlView();selected=following=0;toastLife=0;
                    FrameGate(world.HumanMountainGates[0],.95f);
                    break;
                case 9:
                    Snapshot("04-人界常距");
                    FrameGate(world.HumanMountainGates[0],4);
                    break;
                case 10:
                    Snapshot("05-人界近景");
                    FrameGate(world.MountainGates[0],.95f);
                    break;
                case 11:
                    Snapshot("06-大山常距");
                    FrameGate(FindSide(0),3.2f);
                    break;
                case >=12 and <=15:
                    int side=probeStep-12;
                    Expect(Native(4+side),"太古石门各向近景精度 "+side);
                    Snapshot($"{7+side:D2}-大山{"西北东南"[side]}");
                    if(side<3)FrameGate(FindSide(side+1),3.2f);
                    else NewValley(1);
                    break;
                case >=16 and <=18:
                    int index=probeStep-15;
                    int look=(firstHumanGateLook+index)%4;
                    Expect(world.Cell(world.HumanMountainGates[0])%4==look&&Native(look),"青玉月门近景精度 "+look);
                    Snapshot($"{10+index}-人界{world.Seed}");
                    if(index<3){NewValley(index+1);break;}
                    int from=world.HumanMountainGates[0],to=world.MountainGates[0];
                    var arrivals=Enumerable.Range(0,100).Select(_=>world.SpawnAt(0,world.Cell(from))).ToArray();
                    Expect(arrivals.All(a=>world.Send(a,to,true)&&world.Passage(a) is {Mode:Way.Gate} crossing&&
                        crossing.Start==world.Tick&&crossing.Due==world.Tick+1),"同门百人同时进入界门");
                    world.Advance(1);
                    Expect(arrivals.All(a=>a.Site==to&&world.OnMap(a)==world.GreatWildMap),"同门百人一刻内抵山");
                    GD.Print($"MOUNTAIN GATE CROWD OK seed={world.Seed} tick={world.Tick} arrived={arrivals.Length}");
                    GD.Print("MOUNTAIN GATES OK");
                    GetTree().Quit();break;
            }
            bool Native(int index){
                var peak=art.Detail(art.Peaks[0],4);
                V density=(peak.End-peak.Uv).Abs()*art.Alpine.GetSize()/peak.Size;
                return mountainGateArt[index] is {} tex&&tex.GetSize()==GateExtent*4&&
                    (tex.GetSize()/GateExtent-density).Length()<.002f;
            }
            int FindSide(int side)=>world.MountainGates.First(g=>world.MountainGateSide(g)==side);
            void NewValley(int offset){
                // Terrain and approach clearance determine the actual gate
                // cell. Cover each current model without moving any gates.
                for(int seed=419;seed<483;seed++){
                    var field=Valley(seed);
                    if(field.Cell(field.HumanMountainGates[0])%4!=(firstHumanGateLook+offset)%4)continue;
                    world=field;
                    EnterWorld();Speed(0);toastLife=0;
                    FrameGate(world.HumanMountainGates[0],3.2f);
                    return;
                }
                throw new InvalidOperationException("未生成指定外观的青玉界门");
            }
            void FrameGate(int site,float scale){
                SwitchMap(world.Area[site]);
                var pos=world.Sites[site];camera=new(pos.X,pos.Y-26);zoom=scale;
            }
            QueueRedraw();
        }catch(Exception failure){GD.PushError(failure.ToString());GetTree().Quit(1);}
    }
}
