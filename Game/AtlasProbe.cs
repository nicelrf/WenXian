using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    // Developer-only runs require --capture. All disk writes are inside its fixture.
    void ClickBearing(int id,bool creation){
        var center=CompassCenter((creation?draftBearings:world.Bearings)[id]);
        Click(center.X,center.Y+(creation?0:47));
    }
    int expectedPerson;
    void AtlasTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:ClickHome(0);break;
                case 2:Expect(view==Page.Create&&drafts.Count==3&&draftBearings.Length==4&&draftBearings.Skip(1).All(Compass.Cardinal),"默认三张人界与十万大山");Snapshot("creation");ClickBearing(1,true);probeStep=-6;break;
                case -5:Expect(pageMap==1,"outer map preview");Click(217,437);probeStep=2;break;
                case 3:Expect(origin==1,"second map chosen for all");Click(525,167);break;
                case 4:Expect(drafts.Count==5,"five drafts");Snapshot("five");Click(383,165);break;
                case 5:Expect(drafts.Count==3,"three drafts");ClickBearing(0,true);probeStep=-4;break;
                case -3:Click(213,438);break;
                case -2:Expect(!linkMaps&&origin==0,"creation has no automatic connections");probeStep=5;break;
                case 6:{
                    // Temporary two-colour input is removed before reloading.
                    var file=System.IO.Path.Combine(saveRoot,"terrain.png");
                    using var source=Image.CreateEmpty(48,48,false,Image.Format.Rgba8);
                    source.Fill(new Color("3567b0"));source.FillRect(new Rect2I(5,4,37,35),new Color("468d38"));
                    source.SavePng(file);ClickBearing(2,true);break;
                }
                case 7:{
                    string file=System.IO.Path.Combine(saveRoot,"terrain.png");GenerateDraft(file);File.Delete(file);
                    Expect(pageMap==2&&Draft.Imported&&Draft.Cells.Contains((byte)2)&&Draft.Cells.Contains((byte)0),"PNG classified by terrain");
                    break;
                }
                case 8:Click(809,690);break;
                case 9:Click(966,459);break;
                case 10:Expect(Draft.Cells.Contains((byte)1),"preview brush changes grass");toastLife=0;break;
                case 11:Snapshot("satellite");Click(321,756);break;
                case 12:
                    Expect(world.HumanMaps==3&&world.GreatWildMap==3&&world.People.Count==0&&speed==0,"三张人界外默认生成山界");
                    Click(1180,845);probeStep=-16;break;
                case -15:
                    Expect(placing&&dropSize==1,"single placement");
                    var spot=CellScreen(world.Maps[0],world.Maps[0].FindLand(world.Maps[0].Cells.Length/2));Click(spot.X,spot.Y);break;
                case -14:
                    Expect(world.People.Count==1&&world.Area[world.Get(1)!.Birthplace]==0,"manual origin from projected cell");
                    Press(Key.Escape);toastLife=0;probeStep=12;break;
                case 13:Snapshot("overview");savedState=Storage.Hash(world);Press(Key.M);probeStep=-10;break;
                case -9:Expect(compassOpen,"live compass");Snapshot("compass");ClickBearing(1,false);probeStep=13;break;
                case 14:Expect(current==1&&counts[1]==0,"inspect empty map");Press(Key.F2);probeStep=94;break;
                case 95:Expect(AtlasShown,"open layers");Click(51,155);probeStep=14;break;
                case 15:Click(132,153);break;
                case 16:Click(190,153);break;
                case 17:Expect(showQi&&showResources&&density&&Storage.Hash(world)==savedState,"camera and overlays never mutate world");Press(Key.Tab);break;
                case 18:Expect(current==2,"Tab switches map");Press(Key.G);break;
                case 19:
                    Expect(view==Page.Game&&world.Gates.Count==0&&Storage.Hash(world)==savedState,"G leaves the world and interface unchanged");
                    Press(Key.M);break;
                case 20:Click(481,471);break;
                case 21:Expect(view==Page.Chronicle&&chronKind=="跨界","compass opens crossing history");Press(Key.Escape);probeStep=24;break;
                case 25:Press(Key.F,true);break;
                case 26:Click(562,214);break;
                case 27:Click(407,270);break;
                case 28:{
                    Expect(selected==1&&current==0&&following==1,"follow across map selection");
                    var p=world.Get(1)!;
                    int dest=world.Locate(2,world.Maps[2].FindLand(0));
                    Expect(!world.AddGate(p.Site,dest)&&!world.Send(p,dest,false),"no portal placement or passage");
                    world.Promote(p,true);world.Promote(p,true);world.Star(p);
                    Open(Page.Places);sub=1;break;
                }
                case 29:Click(567,212);break;
                case 30:Expect(browse==2&&view==Page.Places,"choose empty world");Snapshot("guide");Click(625,460);break;
                case 31:{
                    var traveler=world.Get(1)!;
                    Expect(world.Passage(traveler) is {Mode:Way.Flight,Route:not null}&&world.OnMap(traveler)==0,"core traveler takes off on the origin map");
                    var route=world.Passage(traveler)!.Route!;
                    world.Advance((route.ExitAt+route.EnterAt)/2-world.Tick);toastLife=0;probeStep=37;break;
                }
                case 38:Snapshot("passage");Press(Key.F5);savedState=Storage.Hash(world);break;
                case 39:Press(Key.F9);break;
                case 40:Click(944,535);break;
                case 41:Expect(Storage.Hash(world)==savedState&&world.Get(1)!.CrossingId>0&&world.Maps[2].Imported,"mid-passage exact quick restore without image");Press(Key.C);break;
                case 42:Click(365,270);break;
                case 43:Expect(selected==1&&following==1,"follow crossing favorite");
                    world.Advance(world.Get(1)!.Until-world.Tick);probeStep=56;break;
                case 57:Expect(current==2&&world.OnMap(world.Get(1)!)==2&&world.Crossings.Single() is {Mode:Way.Flight,Result:"抵达"},"follow arrival on new map");Expect(ArrivalWind(world.Get(1)!)>0,"cross-world arrival settles on the new map");toastLife=0;break;
                case 58:Snapshot("arrival");Press(Key.M);break;
                case 59:Click(480,471);break;
                case 60:Expect(view==Page.Chronicle&&chronKind=="跨界","crossing ledger");Snapshot("ledger");Press(Key.Escape);probeStep=63;break;
                case 64:Press(Key.Home);break;
                case 65:Click(749,53);break;
                case 66:Click(285,155);break;
                case 67:Expect(view==Page.Terrain,"open terrain revision");Click(300,746);break;
                case 68:Expect(world.Maps[2].Revision==1,"paths rebuilt live");Press(Key.F3);break;
                case 69:ClickGroup("山川与跨界");break;
                case 70:Expect(group=="山川与跨界"&&rows.All(r=>r.Id!="gateTime")&&rows.Any(r=>r.Id=="flightSpeed"),"flight settings without gate timing");toastLife=0;break;
                case 71:Snapshot("rules");Click(174,794);break;
                case 72:Click(76,111);break;
                case 73:Click(131,154);break;
                case 74:Click(54,153);break;
                case 75:Click(182,151);break;
                case 76:
                    if(view==Page.Field)Press(Key.Escape);
                    Locate(world.Get(1)!.Birthplace);selected=following=0;break;
                case 77:Expect(view==Page.Game,"return to the map for camera checks");
                    Snapshot("field");savedState=Convert.ToBase64String(Storage.Encode(world));Press(Key.Key5);break;
                case 78:Press(Key.Tab);break;
                case 79:Press(Key.Home);break;
                case 80:Press(Key.Tab);break;
                case 83:Press(Key.Space);break;
                case 84:
                    var replay=Storage.Decode(Convert.FromBase64String(savedState),rules);
                    Expect(world.Tick>replay.Tick,"camera sequence advanced time");
                    replay.Advance(world.Tick-replay.Tick);
                    Expect(Storage.Hash(replay)==Storage.Hash(world),"live camera sequence preserves simulation and random state");Click(879,53);probeStep=95;break;
                case 96:Click(790,260);probeStep=84;break;
                case 85:Expect(view==Page.Home,"return to home while world is live");ClickHome(1);break;
                case 86:Expect(view==Page.Create,"create another world from live menu");Click(520,166);break;
                case 87:Click(260,760);break;
                case 88:Click(923,540);break;
                case 89:Expect(world.Gates.Count==0&&world.HumanMaps==5&&world.GreatWildMap==5,"五张人界与一张山界");Press(Key.M);toastLife=0;break;
                case 90:Snapshot("compass-five");Press(Key.G);break;
                case 91:
                    Expect(view==Page.Game&&world.Gates.Count==0,"G cannot open gate controls");
                    // The first grass patch on a random coast can displace a
                    // packed crowd beyond the viewport. Keep the 9x9 pile-up
                    // and the original zoom, with room on all sides to stand.
                    var main=Region.Generate(418,0,160,160,pixels:Enumerable.Repeat((byte)Ground.Grass,160*160).ToArray());
                    world=new World(418,0,rules,maps:[main,..world.Maps.Skip(1).Take(world.HumanMaps-1)],greatWild:true);
                    int grass=80*main.Width+80;
                    int crowd=world.Locate(0,grass);
                    for(int i=0;i<10000;i++)world.SpawnAt(0,grass+i%9-4+(i/9%9-4)*main.Width);
                    EnterWorld();Locate(crowd);zoom=.4f;Speed(0);toastLife=0;break;
                case 92:
                    Expect(rendered.Count==10000&&batch.PeopleSubmitted==10000&&rendered.Select(p=>p.id).Distinct().Count()==10000,$"draw all 10000 people together ({rendered.Count} visible, {batch.PeopleSubmitted} submitted)");
                    Snapshot("crowd");
                    var dot=rendered.Last(t=>ActorAt(new Vector2(t.v.X,t.v.Y-11*zoom))!=0);
                    expectedPerson=ActorAt(new Vector2(dot.v.X,dot.v.Y-11*zoom));
                    DoubleClick(dot.v.X,dot.v.Y-11*zoom);break;
                case 93:
                    Expect(selected>0&&selected==expectedPerson&&world.OnMap(world.Get(selected)!)==0,"hover and click target same actor in crowd");
                    Snapshot("crowd-person");GD.Print("ATLAS COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ATLAS FAILED ",e);running=false;GetTree().Quit(2);}
    }
    readonly List<string> scaleRows=["population,speed,view,seconds,frames,ticks,hz,frame_median_ms,frame_p95_ms,max_ms,backlog_ticks,working_MiB,route_rows,chunks,drawn,switch_loop_ms"];
    readonly List<double> intervals=new();
    int level=-1;
    ulong lastFrame;
    double debt,switchMs;
    ulong switching;
    void ScaleTest(){
        ulong now=Time.GetTicksUsec();
        bool sustained=command=="crowd";
        if(level<0||measuredStart!=0&&now-measuredStart>=(sustained?60000000UL:6000000UL)){
            if(level>=0){
                double seconds=(now-measuredStart)/1000000d;
                long ticks=world.Tick-simStart;
                intervals.Sort();int n=intervals.Count;
                scaleRows.Add($"{world.People.Count},{speed},{(level%2==0?"far":"near")},{seconds:F3},{n},{ticks},{ticks/seconds:F3},{intervals[n/2]:F3},{intervals[n*95/100]:F3},{intervals[^1]:F3},{debt:F3},{System.Environment.WorkingSet>>20},{world.RoutesComputed},{visibleChunks},{rendered.Count},{switchMs:F3}");
                GD.Print(scaleRows[^1]);File.WriteAllLines(System.IO.Path.Combine(capture,"frames.csv"),scaleRows);
                GD.Print("3D near=",wing?.DetailCount," grouped=",wing?.CrowdCount," body triangles=",wing?.Triangles);
            }
            if(++level>=(sustained?1:20)){GD.Print("SCALE COMPLETE · crossing events ",world.Crossings.Count);running=false;GetTree().Quit();return;}
            int pop=sustained?10000:new[]{300,1000,3000,5000,10000}[level/4];
            if(level%4==0){
                world=new World(418,pop,rules,maps:Enumerable.Range(0,5).Select(i=>Region.Generate(418,i,999,999)).ToArray());
                EnterWorld();toastLife=0;
                if(sustained)level=19;
            }
            Speed(level%4<2?1:5);SwitchMap(1);QueueRedraw();
            measuredStart=0;frames=0;intervals.Clear();debt=0;return;
        }
        frames++;
        if(frames==8){
            switching=Time.GetTicksUsec();SwitchMap(0);if(level%2==1)Locate(0);
            QueueRedraw();
        }
        if(frames==9)switchMs=(now-switching)/1000d;
        if(frames<40)return;
        if(measuredStart==0){lastFrame=measuredStart=now;simStart=world.Tick;return;}
        intervals.Add((now-lastFrame)/1000d);lastFrame=now;debt=Math.Max(debt,Math.Floor(carry));
    }
}
