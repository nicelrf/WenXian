using Godot;
using WenXian.Sim;
namespace WenXian.Game;
public partial class Main {
    void SettlementTest(){
        if(++captureFrame%5!=0)return;
        try{
            const int center=48*96+48;
            var m=world.Maps[current];
            switch(++probeStep){
                case 1:ClickHome(0);break;
                case 2:Expect(view==Page.Create&&drafts.All(d=>d.Wild&&d.Habitable>0),"no settlement on any draft");Snapshot("creation");Click(300,758);break;
                case 3:Expect(live&&world.Wild&&world.Gates.Count==0&&world.Maps.All(d=>d.Wild&&d.Cells.Length==d.Width*d.Height),"empty wilderness without portals");toastLife=0;break;
                case 4:Snapshot("empty");Press(Key.P);break;
                case 5:{
                    int k=Enumerable.Range(0,m.Cells.Length).First(i=>m.Land(i)&&CellScreen(m,i).DistanceTo(new(720,450))<170);
                    var v=CellScreen(m,k);Click(v.X,v.Y);break;
                }
                case 6:Expect(world.People.Count==1&&!world.Get(1)!.Settled,"first field placement");Press(Key.Escape);Select(1);zoom=1.9f;Track(world.Get(1)!);break;
                case 7:Snapshot("traveler");Click(116,122);break;
                case 8:Expect(view==Page.Field,"field journal opens from map");Snapshot("field");Back();world.Advance(600);Press(Key.F5);savedState=Storage.Hash(world);break;
                case 9:Press(Key.F9);break;
                case 10:Click(916,533);break;
                case 11:{
                    Expect(savedState==Storage.Hash(world),"quick save/load");world.Advance(50);
                    byte[] land=Enumerable.Repeat((byte)1,96*96).ToArray();
                    for(int k=0;k<land.Length;k++)if(k%17==0)land[k]=2;
                    var map=Region.Generate(23,0,96,96,pixels:land);
                    world=new World(23,0,rules,maps:[map]);EnterWorld();Speed(0);
                    zoom=2.1f;BeginBrush();placeMine=true;oreGrade=3;oreSize=0;break;
                }
                case 12:var pos=CellScreen(m,center);Click(pos.X,pos.Y);break;
                case 13:Expect(terrainBrush!.Additions.Count==1,"manual peak and entrance");Snapshot("ore-brush");UndoBrush(false);Expect(terrainBrush.Additions.Count==0,"undo ore");UndoBrush(true);ApplyBrush();break;
                case 14:{
                    var v=world.Mines.Values.Single();Expect(v.Grade==3&&v.Capacity==3,"mine committed");
                    for(int i=0;i<3;i++)world.QueueShift(world.SpawnAt(0,world.Cell(v.Mouth)),v,true);
                    world.Advance(15);world.Star(world.Get(1)!);Select(1);zoom=2.7f;Track(world.Get(1)!);toastLife=0;break;
                }
                case 15:Expect(selected==1&&following==0&&world.Get(1)!.Star&&agents.Count==0,"selection and favourite hide miners");Snapshot("unfollowed");Click(1006,248);break;
                case 16:Expect(agents.Count==1&&Swings(world.Get(1)!),"only followed miner");Snapshot("swing");Select(2,true);break;
                case 17:Expect(agents.Count==1&&Swings(world.Get(2)!),"switch miner");Click(1006,248);break;
                case 18:Expect(selected==2&&following==0&&agents.Count==0&&world.Mines.Values.Single().Workers.Count==3&&
                        scenery.Where(p=>p.Ore!=null).All(p=>!Reveal(p)),"cancel follow keeps selection and restores opacity");Snapshot("cancelled");OpenField(2,world.Mines.Keys.First());break;
                case 19:Expect(agents.Count==0,"mine roster hides workers");Snapshot("mine");Click(1111,422);
                    Expect(following==1&&Swings(world.Get(1)!),"follow explicitly from roster");world.Advance(136);break;
                case 20:{
                    Expect(!Swings(world.Get(1)!),"after shift");
                    var leader=world.SpawnAt(0,center+14);world.Promote(leader,true);leader.Stones=1000;
                    Expect(world.FoundSect(leader),"direct founding in field");ShowCompound(world.Sects[leader.Site]);toastLife=0;break;
                }
                case 21:Snapshot("court");var resident=world.SpawnAt(0,center-6);world.Promote(resident,true);resident.Stones=100;world.BuildCave(resident);world.Advance(50);Locate(resident.Site);zoom=1.83f;break;
                case 22:Snapshot("cave");OpenField(4);break;
                case 23:{
                    Snapshot("council");Expect(world.Caves.Count==1,"personal cave");Back();
                    var vein=world.Mines.Values.Single();var flier=world.SpawnAt(0,world.Cell(vein.Mouth));var trapped=world.SpawnAt(0,world.Cell(vein.Mouth));
                    foreach(int id in vein.Workers.ToArray())world.FinishShift(world.Get(id)!,vein);
                    world.GiveSword(flier);world.QueueShift(flier,vein,true);world.QueueShift(trapped,vein,true);
                    world.Advance(4);Locate(vein.Site);zoom=2.4f;BeginBrush();placeMine=false;toolIndex=sizeIndex=0;break;
                }
                case 24:
                    for(int i=0;i<8;i++){var at=CellScreen(m,m.Adjacent(center,i));Click(at.X,at.Y);}
                    ApplyBrush();break;
                case 25:{
                    var vein=world.Mines.Values.Single();
                    Expect(vein.Mouth<0&&world.Get(6)!.InMine<0&&world.Get(7)!.Trapped&&world.Get(7)!.Water==null,"flooded mine keeps nonflier inside");
                    toastLife=0;showResources=true;break;
                }
                case 26:Snapshot("sealed");Press(Key.F5);savedState=Storage.Hash(world);break;
                case 27:Press(Key.F9);break;
                case 28:Click(916,533);break;
                case 29:Expect(Storage.Hash(world)==savedState&&world.Get(7)!.Trapped,"restore trapped miner");OpenField(2,world.Mines.Keys.First());break;
                case 30:Snapshot("trapped");Back();Locate(world.Mines.Keys.First());BeginBrush();toolIndex=2;break;
                case 31:Click(720,466);ApplyBrush();break;
                case 32:Expect(world.Mines.Count==0&&!world.Get(7)!.Trapped&&world.Get(7)!.Water==null,"erase whole mountain to forest");
                    world.Advance(100);Open(Page.Home);live=false;break;
                case 33:Load("sample");break;
                case 34:Expect(view==Page.Books&&world.Tick==450*World.Year&&world.Wild,"load current wilderness sample");Open(Page.Game);Speed(0);OpenField(4);toastLife=0;break;
                case 35:Snapshot("natural-sects");OpenField(3);break;
                case 36:Snapshot("natural-fairs");OpenField(2);break;
                case 37:Snapshot("natural-ore");Back();Speed(0);world.Advance(50);Press(Key.F5);savedState=Storage.Hash(world);break;
                case 38:Press(Key.F9);break;
                case 39:Click(916,533);break;
                case 40:
                    Expect(Storage.Hash(world)==savedState,"sample after one month saves and restores in game");
                    world.Advance(10);Press(Key.F3);break;
                case 41:ClickGroup("山野与矿脉");break;
                case 42:
                    Expect(group=="山野与矿脉"&&rows.Count(r=>r.Group==group)==10&&rows.Any(r=>r.Group==group&&r.Id=="mineWill")&&world.I("mineDensity")==3200&&
                        rows.Any(r=>r.Group==group&&r.Id=="buildWage")&&world.I("buildWage")==60,"field settings, personal mining, default density and construction wage");
                    Snapshot("field-rules");break;
                case 43:
                    ClickGroup("营建与洞府");break;
                case 44:
                    Expect(fieldKeys.Contains("vbuildWage")&&draft["buildWage"]=="60","construction wage in building settings");
                    Snapshot("construction-rules");GD.Print("SETTLEMENT COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("SETTLEMENT FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
