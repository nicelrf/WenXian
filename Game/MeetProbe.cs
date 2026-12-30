using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    void MeetRowsTest(){
        if(++captureFrame%6!=0){QueueRedraw();return;}
        try{
            if(probeStep++==0){
                world=MeetFixture.Create(rules,20,20);EnterWorld();Speed(0);
                var meet=world.Meets.Single();
                world.Advance(meet.OpenAt-1);WatchGallery(meet);Speed(0);pointer=new(-400,-400);
            }else{
                var m=world.Meets.Single();
                if(probeStep==2){
                    var entries=m.Entries.Where(e=>!e.Out&&e.Arrived>=0).ToArray();
                    var feet=entries.Select(e=>world.MeetDock(m.Site,e.Person)).ToArray();
                    Expect(entries.Length==40&&meetPairs.Count==20&&feet.Distinct().Count()==40,"二十宗四十人分别实到并落座");
                    var center=world.Sites[m.Site];
                    Expect(entries.GroupBy(e=>e.Sect).All(g=>{
                        var left=world.MeetDock(m.Site,g.First().Person);
                        var right=world.MeetDock(m.Site,g.Last().Person);
                        double x=left.X-right.X,y=2*(left.Y-right.Y);
                        return g.Count()==2&&Math.Abs(Math.Sqrt(x*x+y*y)-64)<2;
                    }),"同宗两蒲团沿切线等距并排");
                    foreach(var (x,y) in feet)GD.Print($"SEAT {x-center.X} {y-center.Y}");
                    Expect(meetSeats.Count==24&&feet.All(p=>feet.Contains((2*center.X-p.X,p.Y))),"每圈六席，左右镜像");
                    var origin=Screen(center.X,center.Y);
                    Expect(meetSeats.All(s=>s.Foot.Y>=origin.Y||Math.Abs(s.Foot.X-origin.X)>2*(origin.Y-s.Foot.Y)),"逐圈让出大会碑后两方");
                    Expect(meetSeats.All(s=>s.Foot.X-67*zoom>0&&s.Foot.X+67*zoom<1440&&s.Foot.Y-63*zoom>89&&s.Foot.Y+33*zoom<815),"全景包含各排与宗旗");
                    Snapshot("twenty");world.Advance(1);
                    for(int i=0;i<850&&m.Rite?.Phase!="上阶";i++)world.Advance(1);
                    Expect(m.Rite?.Phase=="上阶","四十人签表首场到达石阶");world.Advance(6);SyncArena();
                }else if(probeStep==3){
                    Snapshot("stairs");
                    for(int i=0;i<850&&m.Running==null;i++)world.Advance(1);
                    Expect(m.Running!=null,"首场两名选手实际登台开赛");SyncArena();
                }else{
                    Snapshot("match");GD.Print("ROWS COMPLETE");running=false;GetTree().Quit();return;
                }
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("MEET ROWS FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void MeetTest(){
        if(++captureFrame%8!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    world=MeetFixture.Create(rules);EnterWorld();Speed(0);
                    world.Advance(World.Year*3);
                    ViewWild(0,world.Cell(world.MeetAt(0)!.Site));
                    break;
                }
                case 2:Expect(meetPairs.Count==5&&meetSeats.Count==6,"五宗实席，空席不挂旗");Snapshot("venue");zoom=.73f;probeStep=20;break;
                case 21:Snapshot("middle");zoom=.28f;break;
                case 22:{
                    Snapshot("distant");
                    var pos=CellScreen(world.Maps[0],world.Cell(world.Meets[0].Site));
                    DoubleClick(pos.X,pos.Y);break;
                }
                case 23:
                    Expect(view==Page.Meet,"远景双击擂台打开大会");
                    Open(Page.Game);zoom=2.05f;Press(Key.F6);probeStep=2;break;
                case 3:Expect(view==Page.Duels,"open ordinary combat log");Snapshot("duels");Click(666,99);break;
                case 4:{
                    Expect(view==Page.Meet&&meetTab==0,"大会名册");Snapshot("roster");
                    Open(Page.Game);world.Advance(world.MeetAt(0)!.OpenAt-world.Tick);
                    OpenMeet(0);break;
                }
                case 5:
                    Expect(view==Page.Meet&&meetTab==1&&world.MeetAt(0)?.Rite is {Leaving:false},"两组签表与首场");
                    Snapshot("bracket");Click(1190,220);Speed(0);break;
                case 6:{
                    Expect(Arena&&meetView&&watched==null,"候场观礼");Snapshot("rise");
                    Click(852,850);Expect(meetDetail,"切换近观选手");
                    world.Advance(8);probeStep=23;break;
                }
                case 24:{
                    Snapshot("rising");
                    var m=world.Meets[0];
                    for(int n=0;n<600&&m.Rite is {Phase:not "上阶"};n++)world.Advance(1);
                    Expect(m.Rite?.Phase=="上阶","从过道抵达石阶");world.Advance(6);probeStep=31;break;
                }
                case 32:{
                    Snapshot("stepsUp");Click(852,850);Expect(!meetDetail,"切回全景观战");
                    var m=world.Meets[0];
                    for(int n=0;n<600&&m.Rite is {Phase:not "行礼"};n++)world.Advance(1);
                    Expect(m.Rite is {Phase:"行礼"},"登台后先行礼");
                    world.Advance(7);probeStep=24;break;
                }
                case 25:{
                    Snapshot("salute");Press(Key.F6);
                    Expect(view==Page.Meet&&meetTab==1,"观礼期间可返回签表");break;
                }
                case 26:
                    Click(1190,220);Speed(0);
                    for(int n=0;n<60&&world.Meets[0].Running==null;n++)world.Advance(1);
                    break;
                case 27:
                    Expect(Arena&&watched?.MeetPriority>0,"选手实战，镜头跟随");Press(Key.Q);
                    Expect(!GuidingDodge,"观众不能指引闪身");
                    world.Advance(6);toastLife=0;probeStep=6;break;
                case 7:{
                    Snapshot("fight");
                    if(world.Meets[0].Preparing is {} pair){
                        var current=watched;
                        Click(70,50);
                        Expect(meetDetail&&following==pair.First&&watched==current,"近观候场选手，台上实战继续");
                    }
                    // Each click consumes the current hit list. Wait for
                    // the score strip to redraw before returning to the bout.
                    probeStep=34;break;
                }
                case 35:{
                    if(meetSideFocus){
                        Snapshot("next-ready");
                        Click(280,50);
                        Expect(!meetSideFocus&&following==watched!.First,"从候场切回本场近观");
                    }
                    long start=watched!.Started;
                    for(int n=0;n<1000&&world.MeetAt(0)!.Running?.Started==start;n++)world.Advance(1);
                    Expect(world.Meets[0].Rite is {Leaving:true,Winner:>0,Phase:"收势"},"决胜后收势");
                    world.Advance(world.Meets[0].Rite!.Duration/2);probeStep=32;break;
                }
                case 33:{
                    Snapshot("recover");
                    var m=world.Meets[0];
                    world.Advance(m.Rite!.Until-world.Tick+6);
                    Expect(m.Rite.Phase=="还礼"&&m.Rite.A.Mark.Gap(m.Rite.B.Mark)>=59.999,"退开后还礼");
                    probeStep=27;break;
                }
                case 28:{
                    Snapshot("bow");if(!meetDetail)Click(852,850);
                    var m=world.Meets[0];
                    for(int n=0;n<600&&m.Rite is {Phase:not "下阶"};n++)world.Advance(1);
                    Expect(m.Rite?.Phase=="下阶","还礼后由台内走至石阶");
                    world.Advance(6);break;
                }
                case 29:{
                    Snapshot("return");
                    var m=world.Meets[0];
                    world.Advance(m.Rite!.Until-world.Tick+6);probeStep=33;break;
                }
                case 34:{
                    if(world.Meets[0].Returning is {} back){
                        Click(1370,73);
                        Expect(meetDetail&&following==back.Second,"近观上一场归席");
                    }
                    probeStep=35;break;
                }
                case 36:{
                    if(meetSideFocus){
                        Snapshot("previous-return");
                        Click(852,850);
                        Expect(!meetDetail&&!meetSideFocus,"从归席切回全景");
                    }
                    for(int n=0;n<900&&world.Meets[0].Running==null;n++)world.Advance(1);
                    probeStep=7;break;
                }
                case 8:{
                    Expect(Arena&&watched!.Started>World.MeetNotice&&watched.First==world.MeetAt(0)?.Running?.First,"观战自动接续下一场");
                    Snapshot("second");Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);break;
                }
                case 9:{
                    Expect(Storage.Hash(world)==savedState,"擂台快存读回");var m=world.MeetAt(0)!;
                    for(int i=0;i<18000&&m.Announced;i++)world.Advance(1);
                    Expect(!m.Announced&&m.History.Single().Medals.Count==6,"两组各列三甲");
                    OpenMeet(0);toastLife=0;break;
                }
                case 10:Expect(meetTab==2,"默认打开历届三甲");Snapshot("awards");Click(1198,309);break;
                case 11:Expect(meetRank==1,"切换至筑基榜");Snapshot("foundation");Open(Page.Game);selected=following=0;Press(Key.F2);break;
                case 12:Expect(meetSeats.Count==0,"闭幕后撤席");Snapshot("tools");Click(692,209);break;
                case 13:Expect(view==Page.Meet,"地图工具打开本界大会");Click(1147,91);break;
                case 14:{
                    Snapshot("placement");Expect(view==Page.Brush&&placingMeet&&terrainBrush!=null,"从会历进入地图选址");
                    var pos=CellScreen(world.Maps[0],MeetFixture.Mid+18*MeetFixture.Size-18);
                    GetViewport().PushInput(new InputEventMouseMotion{Position=pos,GlobalPosition=pos},true);
                    Click(pos.X,pos.Y);break;
                }
                case 15:
                    Expect(chosenMeetCell==MeetFixture.Mid+18*MeetFixture.Size-18,"选定新址，显示落址预览");
                    Snapshot("preview");Click(1317,47);break;
                case 16:
                    Expect(view==Page.Meet&&world.Cell(world.MeetAt(0)!.Site)==MeetFixture.Mid+18*MeetFixture.Size-18,"休会期立即迁建并返回会历");
                    GD.Print("MEET COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("MEET FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
