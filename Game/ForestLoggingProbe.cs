using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    int loggingActor,loggingCourt,loggingCell;
    TreeRoot loggingRoot;
    void ForestLoggingProbe(){
        if(++captureFrame%12!=0)return;
        try{
            switch(probeStep++){
                case 0:{
                    var (state,actor,court)=ForestTrial.Found(rules);
                    world=state;loggingActor=actor.Id;loggingCourt=court.Site;
                    EnterWorld();Speed(0);Select(actor.Id,true);zoom=2.8f;
                    OpenProduce(actor);
                    break;
                }
                case 1:
                    Click(962,194);
                    Expect(view==Page.Produce&&sub==2,"the logging tab opens through the real UI");
                    break;
                case 2:{
                    Expect(loggingRows.Count>0,"the logging tab lists actual nearby trees");
                    Snapshot("01-伐木入口");
                    Open(Page.Game);
                    var actor=world.Get(loggingActor)!;
                    for(int i=0;i<2*World.Month&&actor.ProduceTrip==null;i++)world.Advance(1);
                    Expect(actor.ProduceTrip?.Kind==ProduceKind.Timber&&actor.Moving,"the cultivator takes the forest job autonomously");
                    loggingCell=world.Cell(actor.ProduceTrip!.Site);
                    Expect(world.LoggingTree(0,loggingCell,out loggingRoot),"the autonomous job picked a physical tree");
                    Select(actor.Id,true);zoom=2.8f;
                    break;
                }
                case 3:{
                    Snapshot("02-自主进林");
                    var actor=world.Get(loggingActor)!;
                    var last=world.MotionAt(actor);
                    bool clear=true;
                    for(int i=0;i<World.Year&&actor.Moving;i++){
                        var next=world.MotionAt(actor);
                        clear&=!next.Airborne&&world.GroundClear(0,last.X,last.Y,next.X,next.Y);
                        last=next;world.Advance(1);
                    }
                    Expect(actor.ProduceWork?.Kind==ProduceKind.Timber&&clear,"the cultivator reaches the tree on foot and starts logging");
                    following=0;camera=new V(loggingRoot.X,loggingRoot.Y-20)+V.Right*(Inspecting?TrackOffset/zoom:0);
                    break;
                }
                case 4:{
                    var actor=world.Get(loggingActor)!;
                    Expect(!world.GroundClear(0,loggingRoot.X,loggingRoot.Y,loggingRoot.X,loggingRoot.Y),"the trunk is solid until completion");
                    Snapshot("03-伐木前");
                    var job=actor.ProduceWork!;
                    world.Advance(job.Due-world.Tick);
                    var court=world.Sects[loggingCourt];
                    long timber=actor.Bag.Timber+(actor.GatherLoad?.Count??0)+court.Stock.Timber;
                    bool cleared=world.GroundClear(0,loggingRoot.X,loggingRoot.Y,loggingRoot.X,loggingRoot.Y);
                    Expect(timber==World.TimberPerTree&&cleared,
                        $"timber harvest={timber}, cleared={cleared}, tick={world.Tick}, arrived at={job.Cell}, target={loggingCell}, {actor.Why}");
                    break;
                }
                case 5:{
                    Snapshot("04-伐木后");
                    var court=world.Sects[loggingCourt];
                    for(int i=0;i<4*World.Month&&court.SiteWork==null;i++)world.Advance(1);
                    Expect(court.SiteWork?.Timber==World.TimberPerTree,"real construction consumes the gathered timber");
                    OpenSect(court);
                    break;
                }
                case 6:{
                    Snapshot("05-工地用料");
                    Open(Page.Game);following=0;
                    camera=new V(loggingRoot.X,loggingRoot.Y-20)+V.Right*(Inspecting?TrackOffset/zoom:0);
                    // Keep this view on one harvest cycle. The long simulation separately keeps demand active.
                    world.Sects[loggingCourt].Stones=0;
                    world.Config["produceEffort"]=0;
                    var m=world.Maps[0];
                    for(int i=0;i<12&&m.FelledTrees?.TryGetValue(loggingCell,out long due)==true;i++)world.Advance(due-world.Tick);
                    bool visible=world.Trees(0).TryGet(loggingCell,out var grown);
                    bool solid=!world.GroundClear(0,loggingRoot.X,loggingRoot.Y,loggingRoot.X,loggingRoot.Y);
                    Expect(visible&&(grown.X,grown.Y)==(loggingRoot.X,loggingRoot.Y)&&solid,
                        $"original woodland regrowth, tick={world.Tick}, visible={visible}, solid={solid}, deferred={m.FelledTrees?.ContainsKey(loggingCell)==true}");
                    break;
                }
                case 7:
                    Snapshot("06-林木补生");
                    GD.Print("FOREST LOGGING COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("FOREST LOGGING FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
