using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    const int ResourceMapSide=1800, ResourcePeoplePerMap=120;
    readonly List<V> resourceCameras=[];
    int resourceStop=-1;
    bool resourceReturns;
    int resourceArrivals;
    ulong resourceLastFrame;
    double resourceLongestFrame;
    ulong resourceNext,resourceFirstCover;
    long resourceCoverTick,resourceInitialTick;
    byte[] resourceInitial=[];
    string ResourceEvents=>System.IO.Path.Combine(capture,"events.csv");

    void MapResourceTest(){
        try{
            if(resourceStop<0){
                resourceReturns=OS.GetCmdlineUserArgs().Contains("--mountain-returns");
                var maps=Enumerable.Range(0,5).Select(i=>Region.Generate(418,i,ResourceMapSide,ResourceMapSide)).ToArray();
                world=new World(418,0,rules,maps:maps,greatWild:true);
                for(int i=0;i<maps.Length;i++){
                    var m=maps[i];int center=m.FindLand(m.Cells.Length/2+m.Width/2);
                    var (x,y)=m.Point(center);resourceCameras.Add(new(x,y));
                    for(int n=0;n<ResourcePeoplePerMap;n++){
                        int cell=m.FindLand(center+n/12*m.Width+n%12);
                        world.SpawnAt(i,cell);
                    }
                }
                var den=world.Mountains!.Dens.First(d=>World.LesserBoss(d.Kind));
                var (dx,dy)=world.Maps[world.GreatWildMap].Point(den.Cell);
                resourceCameras.Add(new(dx,dy));
                EnterWorld();PositionResourceCamera(0);toastLife=0;
                Speed(0);resourceStop=0;resourceNext=Time.GetTicksMsec()+2500;
                File.WriteAllText(ResourceEvents,"utc_ms,stage,map,tick,value,managed_allocated,managed_live,working_set\n");
                RenderingServer.FramePostDraw+=RecordResourceCover;
                TreeExiting+=()=>RenderingServer.FramePostDraw-=RecordResourceCover;
                return;
            }
            ulong now=Time.GetTicksMsec();
            if(now<resourceNext)return;
            if(resourceStop==0){
                resourceInitial=Storage.Encode(world);resourceInitialTick=world.Tick;
                ResourceEvent("steady_before","");Speed(1);resourceNext=Time.GetTicksMsec()+5500;
            }else if(resourceStop<=6){
                int destination=resourceReturns?(resourceStop%2==0?0:world.GreatWildMap):resourceStop%6;
                ResourceEvent("request",destination.ToString());
                PositionResourceCamera(destination);
                resourceNext=now+(resourceReturns?5000UL:destination==0?15000UL:3200UL);
            }else{
                ResourceEvent("end","");
                long ticks=world.Tick-resourceInitialTick;
                var replay=Storage.Decode(resourceInitial,rules);
                replay.Advance(ticks);
                Expect(ticks>150&&Storage.Hash(world)==Storage.Hash(replay),"offscreen simulation matches a replay with no map visits");
                if(resourceReturns)Expect(resourceArrivals==6,"three complete trips between human realm and Great Wilds");
                GD.Print($"MAP RESOURCES COMPLETE · {ticks} ticks · {world.People.Count} living · {world.Maps.Length} maps");
                running=false;GetTree().Quit();return;
            }
            resourceStop++;
        }catch(Exception e){GD.PrintErr("MAP RESOURCES FAILED ",e);running=false;GetTree().Quit(2);}
    }

    void PositionResourceCamera(int mapId){
        SwitchMap(mapId);zoom=.8f;camera=resourceCameras[mapId];
    }

    void ResourceEvent(string stage,string value)=>File.AppendAllText(ResourceEvents,
        $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()},{stage},{current},{world.Tick},{value},{GC.GetTotalAllocatedBytes(false)},{GC.GetTotalMemory(false)},{System.Environment.WorkingSet}\n");

    void RecordResourceCover(){
        ulong now=Time.GetTicksUsec();
        if(arrivingMap!=null&&resourceFirstCover==0){
            resourceFirstCover=Time.GetTicksMsec();resourceCoverTick=world.Tick;
            resourceLongestFrame=0;
            ResourceEvent("cover","");
        }else if(resourceFirstCover!=0){
            resourceLongestFrame=Math.Max(resourceLongestFrame,(now-resourceLastFrame)/1000d);
            if(arrivingMap==null){
                ResourceEvent("arrival",FormattableString.Invariant($"{Time.GetTicksMsec()-resourceFirstCover}:{world.Tick-resourceCoverTick}:{resourceLongestFrame:F3}"));
                if(resourceReturns)Snapshot("arrival-"+resourceArrivals);
                resourceArrivals++;
                resourceFirstCover=0;
            }
        }
        resourceLastFrame=now;
    }
}
