using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    int mapVisitTransitions,mapVisitLoadingFrames,mapVisitSpeed,mapVisitFps;
    bool mapVisitCold,mapVisitContinued;
    ulong mapVisitCover;
    long mapVisitTick;
    void ObserveMapVisit(){
        if(arrivingMap==null||transitionDrawnAt==0)return;
        try{
            if(mapVisitCover!=transitionDrawnAt){
                mapVisitCover=transitionDrawnAt;mapVisitTransitions++;mapVisitLoadingFrames=0;
                mapVisitSpeed=speed;mapVisitTick=world.Tick;
                int destination=current;
                Press(Key.Tab);
                Expect(current==destination,"inputs cannot change destination under the loading cover");
            }
            if(arrivingField!=null)mapVisitCold=true;
            if(++mapVisitLoadingFrames==1&&mapVisitTransitions==1)Snapshot("loading-1");
            if(mapVisitLoadingFrames==4&&mapVisitTransitions==1)Snapshot("loading-2");
            if(world.Tick>mapVisitTick)mapVisitContinued=true;
            if(floor.Visible||hits.Count>0||Engine.MaxFps!=mapVisitFps||speed!=mapVisitSpeed||
                mapVisitSpeed==0&&world.Tick!=mapVisitTick||transitionStarted&&fieldRegion!=null&&fieldRegion!=arrivingMap)
                throw new InvalidOperationException("Map draw, input, frame cap, or timeline was active during loading");
        }catch(Exception e){GD.PrintErr("MAP VISIT FAILED ",e);running=false;GetTree().Quit(2);}
    }

    // Run with --capture=<isolated directory> --scenario=map-visit.
    void MapVisitTest(){
        if(++captureFrame%5!=0)return;
        try{
            void WheelIn(){
                Vector2 at=new(470,450);
                GetViewport().PushInput(new InputEventMouseButton{
                    Position=at,GlobalPosition=at,Pressed=true,ButtonIndex=MouseButton.WheelUp},true);
            }
            switch(++probeStep){
                case 1:{
                    RenderingServer.FramePostDraw+=ObserveMapVisit;
                    TreeExiting+=()=>RenderingServer.FramePostDraw-=ObserveMapVisit;
                    mapVisitFps=Engine.MaxFps;
                    var maps=Enumerable.Range(0,3).Select(i=>Region.Generate(418,i,1000,1000)).ToArray();
                    world=new World(418,0,rules,maps:maps);
                    world.SpawnAt(0,maps[0].FindLand(500500));
                    EnterWorld();Speed(0);toastLife=0;
                    savedState=Storage.Hash(world);Press(Key.F,true);break;
                }
                case 2:Expect(view==Page.Roster,"open roster");Click(413,275);break;
                case 3:
                    Expect(current==0&&following==1&&zoom>=1.17f,"roster follows at portrait scale");
                    Click(1087,ProfileTabsY+30);break;
                case 4:Expect(part==1,"history tab");Press(Key.Home);break;
                case 5:
                    Expect(zoom==Fit(world.Maps[0])&&following==0&&selected==1,"overview keeps selection only");
                    Expect(mapVisitTransitions==0,"same map overview skips transition");
                    Click(1006,248);break;
                case 6:{
                    var pos=world.Where(world.Get(1)!);
                    Expect(part==1&&following==1&&zoom>=1.17f&&
                        Screen(pos.X,pos.Y).DistanceTo(new(ProfileLeft/2,450))<1,
                        "follow returns to person without resetting profile");
                    Snapshot("refollow");WheelIn();break;
                }
                case 7:
                    Expect(zoom>1.17f&&following==0,"zoom takes control");
                    Click(1006,248);break;
                case 8:Expect(zoom>1.17f&&following==1,"follow preserves closer view");Press(Key.Tab);break;
                case 9:
                    Expect(current==1&&following==0&&selected==1,"switch away from the selected actor");
                    Click(116,122);break;
                case 10:
                    Expect(view==Page.Field&&sub==0&&!hits.Any(h=>h.r.HasPoint(new(1110,290))),
                        "no local action for an actor in another world");
                    Snapshot("remote");Click(720,500);break;
                case 11:
                    Expect(view==Page.Game&&current==0&&following==1&&zoom>=1.17f,"return to actor's map");
                    Click(44,122);break;
                case 12:Expect(view==Page.Places&&browse==0,"open gazetteer");Click(448,217);break;
                case 13:Expect(browse==1,"select unpopulated world");Click(714,460);break;
                case 14:
                    Expect(current==1&&placing&&camera==Vector2.Zero&&zoom==Fit(world.Maps[1]),
                        "empty world opens at its own full extent");
                    Snapshot("empty-world");Press(Key.Escape);WheelIn();break;
                case 15:
                    Expect(!placing&&zoom>Fit(world.Maps[1]),"manual zoom on empty map");
                    Click(44,122);break;
                case 16:Expect(view==Page.Places&&browse==1,"stay on same empty map");Click(714,460);break;
                case 17:
                    Expect(placing&&current==1&&zoom>Fit(world.Maps[1])&&camera!=Vector2.Zero,
                        "same-map placement preserves camera and zoom");
                    Expect(Storage.Hash(world)==savedState,"navigation leaves world untouched");
                    Press(Key.Escape);Press(Key.F,true);break;
                case 18:Click(413,275);break;
                case 19:{
                    var actor=world.Get(1)!;
                    for(int n=0;n<4;n++)world.Promote(actor,true);
                    int dest=world.Locate(2,world.Maps[2].FindLand(500500));
                    Expect(world.Send(actor,dest,false)&&world.OnMap(actor)==0,"start inter-world flight");
                    world.Advance(world.Passage(actor)!.Route!.ExitAt+1-world.Tick);
                    Expect(world.OnMap(actor)<0,"depart from the edge before checking transit");
                    savedState=Storage.Hash(world);
                    Click(116,122);break;
                }
                case 20:
                    Expect(view==Page.Field&&sub==0&&!hits.Any(h=>h.r.HasPoint(new(1110,290))),
                        "transit does not expose origin as current location");
                    Snapshot("in-transit");Click(720,500);break;
                case 21:
                    Expect(view==Page.Game&&selected==1&&part==0&&Storage.Hash(world)==savedState,
                        "return to transit progress without changing travel");
                    Press(Key.F5);Expect(mapJob!=null&&writingSlot,"save runs behind the map job gate");break;
                case 22:
                    Expect(!writingSlot&&File.Exists(PathFor("quick"))&&Storage.Hash(world)==savedState,"save preserves state");
                    Press(Key.F9);break;
                case 23:
                    Expect(view==Page.Confirm,"confirm reloading");Click(920,535);break;
                case 24:
                    Expect(view==Page.Game&&Storage.Hash(world)==savedState,"restore saved trip unchanged");
                    pausedAt=world.Tick;Press(Key.Key5);break;
                case 25:
                    Expect(speed==5&&world.Tick>pausedAt,"resume restored trip at 5x");
                    Press(Key.Tab);break;
                case 26:
                    Expect(current==1&&speed==5&&mapVisitSpeed==5&&mapVisitContinued,
                        "world continues at 5x under the cover");
                    Expect(mapVisitTransitions==5&&mapVisitCold&&fieldRegion==world.Maps[current]&&floor.Visible,
                        "five transitions release offscreen fields and restore map rendering");
                    GD.Print("MAP VISIT COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("MAP VISIT FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
