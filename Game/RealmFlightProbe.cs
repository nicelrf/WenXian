using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    World? flightReplay;
    Vector2 flightCamera;
    long flightEntry,flightSerial;
    int flightPerson,flightTrips,flightSite;
    void RealmTransferProbe(){
        if(++captureFrame%5!=0)return;
        try{
            var pilot=world.Get(flightPerson);
            switch(++probeStep){
                case 1:ClickHome(0);break;
                case 2:
                    Expect(view==Page.Create&&drafts.Count==3&&draftBearings.Length==4&&draftBearings.Skip(1).All(Compass.Cardinal),
                        "默认三张人界，十万大山已在舆图");
                    Snapshot("01-default");Click(430,90);break;
                case 3:Click(525,167);break;
                case 4:
                    Expect(drafts.Count==5&&draftBearings.Skip(1).Take(4).All(Compass.Cardinal)&&!Compass.Cardinal(draftBearings[5]),
                        "四张外围人界占四正，十万大山落在斜向");
                    Click(218,477);break;
                case 5:
                    Snapshot("02-five-human-worlds");Click(321,756);break;
                case 6:
                    Expect(world.HumanMaps==5&&world.GreatWildMap==5&&world.People.Count==0&&speed==0,"开局自动生成十万大山");
                    toastLife=0;Press(Key.M);break;
                case 7:
                    Expect(compassOpen,"已打开实机八方舆图");Snapshot("03-compass");Press(Key.M);
                    int start=world.Maps[0].FindLand(world.Maps[0].Cells.Length/2);
                    var traveler=world.SpawnAt(0,start,new BirthPlan{Name="云行舟",Roots=1});
                    world.Promote(traveler,true);world.Promote(traveler,true);
                    flightPerson=traveler.Id;
                    var mountain=world.Maps[world.GreatWildMap];
                    flightSite=world.Locate(world.GreatWildMap,mountain.FindLand(mountain.Width*8));
                    Expect(world.Send(traveler,flightSite,false)&&traveler.Focus==flightSite&&
                        world.Passage(traveler) is {Route:not null} first&&world.Area[first.To]>0&&world.Area[first.To]<5,
                        "从中州指路去斜向十万大山，第一程去正向人界");
                    Select(traveler.Id,true);break;
                case 8:
                    flightReplay=Storage.Decode(Storage.Encode(world),rules);
                    world.Advance(pilot!.Until-world.Tick);
                    Expect(world.Crossings.Count==2&&world.Area[pilot.Site] is >0 and <5&&pilot.Target==flightSite,
                        "先在正向人界落脚，再起飞去十万大山");
                    break;
                case 9:
                    Expect(current==world.Area[pilot!.Site],"跟随镜头经过中转人界");Snapshot("04-transfer");
                    world.Advance(pilot.Until-world.Tick);break;
                case 10:
                    flightReplay!.Advance(world.Tick-flightReplay.Tick);
                    Expect(current==5&&world.OnMap(pilot!)==5&&!pilot!.Moving&&world.Crossings.All(c=>c.Result=="抵达")&&
                        Storage.Hash(flightReplay)==Storage.Hash(world),"两段按正向越界，抵达山界后与存档续推一致");
                    Snapshot("05-arrival");GD.Print("REALM TRANSFER COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("REALM TRANSFER FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void RealmFlightProbe(){
        if(++captureFrame%5!=0)return;
        bool mountain=command=="realm-mountain";
        try{
            if(captureFrame>1500)throw new Exception("跨界跟随检查超时");
            if(probeStep==0){
                Region Island(int id,int w,int h){
                    var cells=new byte[w*h];
                    for(int y=3;y<h-3;y++)Array.Fill(cells,(byte)1,y*w+3,w-6);
                    // Isolate the starting island from the gate on the mainland.
                    if(mountain&&id==1)Array.Clear(cells,29*w,4*w);
                    return Region.Generate(418,id,w,h,pixels:cells);
                }
                world=new(418,0,rules,new(rules.Default){["risk"]=0,["visitors"]=0,["sectChance"]=0,["insight"]=0,
                    ["crossChance"]=100,["socialWalk"]=0,["shopChance"]=0,["artisanRate"]=0},
                    mountain?[Island(0,64,64),Island(1,72,96)]:[Island(0,64,64),Island(1,72,96),Island(2,102,61)],
                    start:1,greatWild:mountain);
                world.Bearings=mountain?[0,5,4]:[0,2,3];
                // Let the ordinary decision loop supply the traveller, motive
                // and destination. Only watch a leg long enough to sample.
                for(int i=0;i<(mountain?120:24);i++){
                    int cell=mountain?72*(10+3*(i/24))+14+i%24:72*(10+3*i)+14+i;
                    var adult=world.SpawnAt(1,cell,new BirthPlan{Roots=1});
                    world.Promote(adult,true);world.Promote(adult,true);
                    if(mountain)world.Promote(adult,true);
                }
                Actor? pilot=null;
                while(pilot==null&&world.Tick<5*World.Year){
                    world.Advance(1);
                    pilot=world.People.Find(a=>a.Act is Work.Away or Work.Wander&&!a.Mind.Guided&&
                        a.Since==world.Tick&&world.Passage(a) is {Route:{} route} trip&&
                        world.Area[trip.From]==1&&world.Area[trip.To]==2&&route.ExitAt-world.Tick>15&&trip.Due-route.EnterAt>35&&
                        (!mountain||a.Birthplace==a.Site&&a.EscapeSpent<=trip.Distance&&
                            world.Mountains!.Dens.Any(d=>d.Cell==world.Cell(trip.To))&&
                            !world.HumanMountainGates.Any(g=>world.Area[g]==1&&world.Maps[1].Connected(world.Cell(g),world.Cell(a.Site)))));
                }
                if(pilot==null)throw new Exception("未观察到可采样的自主出游");
                flightPerson=pilot.Id;flightSerial=pilot.CrossingId;flightTrips=pilot.Trips;flightSite=pilot.Target;
                for(int i=0;world.People.Count<501;i++)world.SpawnAt(0,(10+i/25)*64+10+i%25).Until=10*World.Year;
                EnterWorld();Speed(0);Select(pilot.Id,true);zoom=1.52f;toastLife=0;
                Expect(world.PossessedId==0&&!pilot.Mind.Guided,$"未附身 · {pilot.Name}自主出发 · {pilot.Why} · 第{world.Tick}刻 · {world.Place(pilot.Site)} → {world.Place(pilot.Target)}");
                flightReplay=Storage.Decode(Storage.Encode(world),rules);
                var outbound=world.Passage(pilot)!.Route!;
                flightEntry=outbound.EnterAt;
                world.Advance(outbound.ExitAt-13-world.Tick);
                probeStep++;QueueRedraw();return;
            }
            var p=world.Get(flightPerson)!;
            void Visible(int map,string name){
                Expect(current==map&&following==p.Id&&world.OnMap(p)==map&&world.MotionAt(p).Airborne&&
                    agents.Any(row=>row.a==p&&row.flying)&&rendered.Any(row=>row.id==p.Id&&!row.tiny)&&
                    FollowedBorderTrip()==null&&world.PossessedId==0,name+" · 本图绘出遁空模型，跟随正常");
                GD.Print($"FLIGHT {world.Tick} map={map} cell={world.ActualCell(p)} speed={speed}");
                Snapshot(name);
            }
            void Compare(){
                flightReplay!.Advance(world.Tick-flightReplay.Tick);
                Expect(Storage.Hash(world)==Storage.Hash(flightReplay),"实机跟随、切图与不绘制的同刻世界一致");
            }
            switch(probeStep){
                case 1:Visible(1,"01-departure");world.Advance(13);break;
                case 2:
                    Visible(1,"02-exit");
                    Expect(World.EdgeDistance(world.Maps[1],world.ActualCell(p))==0,"到达正向出界边缘");
                    world.Advance((flightEntry-world.Tick)/2);break;
                case 3:
                    Expect(current==1&&following==p.Id&&world.OnMap(p)<0&&!rendered.Any(row=>row.id==p.Id),"界间无重复人物");
                    Snapshot("03-between");Compare();
                    world.Advance(flightEntry-world.Tick-2);Speed(1);break;
                case 4:
                    if(current!=2||world.Tick<=flightEntry+1)return;
                    Expect(speed==1&&UseTimeline&&fieldRegion==world.Maps[2],"后台推演切图后保持一倍速");
                    var foot=rendered.Single(row=>row.id==p.Id).v;
                    Expect(Math.Abs(foot.X-(720-FollowOffset))<24&&Math.Abs(foot.Y-450)<110,
                        "入界时人物位于跟随镜头中央");
                    Visible(2,"04-entry");
                    Speed(0);carry=0;
                    world.Advance((p.Until-world.Tick)/2);break;
                case 5:Visible(2,"05-inbound");Compare();world.Advance(p.Until-world.Tick);break;
                case 6:
                    if(mountain)Expect(world.IsGreatWild(current)&&world.Mountains!.Visits[p.Id].Origin==p.Birthplace&&
                        p.EscapeSpent==world.Crossings.Single(c=>c.Id==flightSerial).Distance,"界门隔海，自主遁空入山保留原人界落脚点，只扣一程");
                    var journey=world.Crossings.Single(c=>c.Id==flightSerial);
                    bool landed=mountain?world.Maps[current].DistanceSquared(world.ActualCell(p),world.Cell(flightSite))<=9:
                        p.Site==flightSite&&world.ActualCell(p)==world.Cell(flightSite);
                    Expect(landed&&!p.Moving&&p.Trips==flightTrips+1&&journey.To==flightSite&&journey.Result=="抵达"&&
                        p.History.Count(f=>f.Id==flightSerial&&f.Tag==FactTag.Crossed)==1,
                        mountain?"抵达原定兽巢采集范围且只结算一次 · "+world.Place(p.Site):"落在原目标格且只结算一次");
                    Snapshot("06-arrival");Compare();
                    CloseProfile();Speed(5);flightCamera=camera;
                    Expect(world.Send(p,p.Birthplace,false)&&flightReplay!.Send(flightReplay.Get(p.Id)!,p.Birthplace,false),"反向起飞并取消跟随");
                    world.Advance(world.Passage(p)!.Route!.EnterAt-world.Tick-3);break;
                case 7:
                    if(world.OnMap(p)!=1)return;
                    Expect(current==2&&following==0&&speed==5&&camera==flightCamera&&!ChangingMap&&
                        FollowedBorderTrip()==null&&!rendered.Any(row=>row.id==p.Id),"未跟随的修士进入另一界，玩家视角与五倍速不变");
                    Compare();Snapshot("07-unfollowed");
                    GD.Print("REALM FLIGHT COMPLETE");running=false;GetTree().Quit();break;
            }
            probeStep++;QueueRedraw();
        }catch(Exception ex){GD.PrintErr("REALM FLIGHT FAILED ",ex);running=false;GetTree().Quit(2);}
    }
}
