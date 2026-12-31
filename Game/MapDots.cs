using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // In a marker-only overview the old depth passes repeatedly fetched
    // the same 10,000 actors in screen order. Read the flags and committed
    // stride once in population order. Keep the same quarter-pixel buckets.
    readonly record struct MapDot(V Foot,V Stride,int Id);
    MapDot[] dots=[],orderedDots=[];
    bool dotsOnly;
    int dotCount;
    // Only plain simulation data is read while the timeline is idle.
    // Parallel ranges never touch nodes, render lists, or simulation caches.
    // The game thread handles exceptions (seats, fights, flights) and merges
    // in population order, preserving ties in the depth sort and picking.
    readonly record struct Projection(int Here,int Site,bool Building,bool Local,bool VisibleMap,
        bool Walker,V Foot,Facing Facing,V Stride,bool NeedsModel,int Id);
    Projection[] projection=[];
    static readonly ParallelOptions projectionWorkers=new(){MaxDegreeOfParallelism=4};
    bool preparedDots;
    void ProjectRange(int part){
        int first=part*256,end=Math.Min(first+256,world.People.Count);
        double t=Math.Min(carry,1);
        bool openAir=world.Sects.Count==0&&world.Caves.Count==0;
        for(int i=first;i<end;i++){
            var a=world.People[i];
            int here=world.OnMap(a);
            bool local=here>=0&&!a.Moving&&!(a.Guardian!=0&&world.Get(a.Guardian) is {Moving:true});
            bool visible=here==current&&!a.InRealm;
            bool walker=visible&&(a.Moving||openAir&&a.Guardian==0)&&a.Unloading==null&&a.InMine<0&&
                world.WalkingNow(a)&&!formation.ContainsKey(a.Id)&&!sellers.ContainsKey(a.Id);
            V foot=default,stride=default;
            Facing facing=default;
            if(walker){
                var s=a.Step!;
                foot=WalkerFoot(s,t);facing=s.Facing;
                if(preparedDots&&scheduledSteps>0)stride=StepDelta(s);
            }
            projection[i]=new(here,a.Site,a.BuildingUntil>world.Tick,local,visible,walker,foot,
                facing,stride,preparedDots&&(a.Star||a.Manuals?.Aura!=null),a.Id);
        }
    }
    bool CanUseDots=>!largeSerial&&zoom*19.5f<1&&!placing&&selected==0&&following==0&&
        world.Control==null&&!world.IsGreatWild(current)&&!Arena;
    void ReserveDots(int capacity){
        if(dots.Length>=capacity)return;
        dots=new MapDot[capacity];orderedDots=new MapDot[capacity];
    }
    void GatherProjected(){
        int count=world.People.Count;
        if(projection.Length<count)projection=new Projection[world.People.Capacity];
        preparedDots=CanUseDots;
        if(preparedDots)ReserveDots(count);
        Parallel.For(0,(count+255)/256,projectionWorkers,ProjectRange);
        for(int i=0;i<count;i++){
            ref readonly var item=ref projection[i];
            if(item.Building)busySites.Add(item.Site);
            if(item.Here<0)continue;
            if(item.Site>=locals.Length)Array.Resize(ref locals,Math.Max(item.Site+1,locals.Length*2));
            counts[item.Here]++;if(item.Local)locals[item.Site]++;
            if(!item.VisibleMap)continue;
            var a=world.People[i];
            if(item.Walker){
                if(!VisibleFigure(item.Foot)){RememberFringe(a,item.Foot);continue;}
                if(item.NeedsModel)preparedDots=false;
                if(preparedDots)dots[agents.Count]=new(item.Foot,item.Stride,item.Id);
                agents.Add((item.Foot,a,item.Facing,false));
            }else{
                int before=agents.Count;
                GatherOne(a);
                if(agents.Count==before||!preparedDots)continue;
                if(item.NeedsModel||agents[before].flying&&(a.Rescue!=null||a.Rescuing!=0))preparedDots=false;
                else dots[before]=new(agents[before].v,FootDelta(a),item.Id);
            }
        }
    }
    bool PrepareMapDots(){
        if(agents.Count<1200||!CanUseDots)return false;
        ReserveDots(agents.Count);
        ResetDepthBuckets();
        for(int i=0;i<agents.Count;i++){
            if(!preparedDots){
                var (foot,a,_,flying)=agents[i];
                if(a.Star||a.Manuals?.Aura!=null||flying&&(a.Rescue!=null||a.Rescuing!=0))return false;
                dots[i]=new(foot,FootDelta(a),a.Id);
            }
            depthOffsets[DepthBucket(dots[i].Foot)]++;
        }
        StartDepthBuckets();
        for(int i=0;i<agents.Count;i++)orderedDots[depthOffsets[DepthBucket(dots[i].Foot)]++]=dots[i];
        dotCount=agents.Count;
        return true;
    }
    void DrawMapDots(ref int next,PixelArt.Sprite marker,float size){
        for(int i=0;i<dotCount;i++){
            ref readonly var dot=ref orderedDots[i];
            var foot=dot.Foot;
            if(fightWolfCursor<fightWolfViews.Count||divineWolfCursor<divineWolfViews.Count)
                DrawFightWolves(ref next,foot.Y,size);
            if(wildCursor<wildStack.Count)DrawWildDepth(ref next,foot.Y);
            if(next<scenery.Count&&scenery[next].Foot.Y<=foot.Y)DrawPropsTo(ref next,foot.Y);
            batch.Stride=dot.Stride;
            batch.Mask?.Stamp(foot,marker.Size.Y,false,dot.Stride);
            batch.Marker(marker,foot);
            rendered.Add((foot,dot.Id,true));
        }
    }
}
