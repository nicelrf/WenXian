using System.Text.Json.Serialization;

namespace WenXian.Sim;

// The committed segment for [Start,Start+1]. It belongs to the world clock,
// never the viewport. The next step starts exactly where this one ends.
public sealed class WalkingStep {
    internal object? CheckedPassage;
    internal bool CheckedSharing,CheckedEmpty;
    internal Work CheckedAction;
    internal WalkingStep Copy(){
        var copy=(WalkingStep)MemberwiseClone();
        copy.Passage=Passage?.Copy();
        return copy;
    }
    public long Start;
    public int Site,Target,NextCell;
    public double AnchorX,AnchorY,X,Y,NextX,NextY;
    public bool Wait,ClearRoad;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public PassageWalk? Passage;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long CourtPauseUntil;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Recoiling;
    public int Stopped,Delayed;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int MineWait;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int GateWait;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public byte Detours;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public byte YieldSteps;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public byte StreetTries;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool KeepRight;
    public double Bias,Missed;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public double? WalkedPixels;
    public Facing Facing;
    internal bool HasStride=>X!=NextX||Y!=NextY;
    internal double StridePixels {
        get {
            double dx=NextX-X,dy=2*(NextY-Y);
            return Math.Sqrt(dx*dx+dy*dy);
        }
    }
    internal bool Matches(Actor a,long tick)=>Start==tick&&Site==a.Site&&Target==a.Target&&
        AnchorX==a.X&&AnchorY==a.Y&&a.Encounter==null&&a.Water==null&&a.CrossingId==0&&a.Rescue==null&&a.Rescuing==0;
    internal bool Valid(long tick)=>Start==tick&&double.IsFinite(AnchorX+AnchorY+X+Y+NextX+NextY)&&
        Math.Abs(X)<500000&&Math.Abs(Y)<500000&&Math.Abs(NextX)<500000&&Math.Abs(NextY)<500000&&double.IsFinite(Bias+Missed)&&
        MineWait>=0&&GateWait>=0&&CourtPauseUntil>=0&&CourtPauseUntil<=tick+World.Month&&
        (Passage==null||Passage is {Turn:>=-1,Stalled:>=0 and <=6,Extra:>=0 and <=4,Retry:>=0}&&
            Passage.Retry<=tick+World.TickRate&&Passage.Remaining>=0&&Passage.Remaining<=(Passage.Path?.Length??0))&&
        (WalkedPixels==null||WalkedPixels>=0&&double.IsFinite(WalkedPixels.Value))&&Stopped>=0&&Delayed>=0&&Facing<=Facing.NorthWest;
}
public sealed partial class Actor {
    [field:JsonInclude,JsonPropertyName("step"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    [JsonIgnore,JsonPropertyName(nameof(Step))] public WalkingStep? Step {get;set{field=value;MovedColumn();}}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool ReconsiderRoad;
}

public sealed partial class World {
    public bool WalkingNow(Actor a)=>a.Step is {} step&&step.Matches(a,Tick);
    public bool SteppingAside(Actor a)=>a.Step is {Recoiling:false,HasStride:true} step&&
        (step.ClearRoad||step.Passage!=null)&&step.Matches(a,Tick);
    public Motion MotionAt(Actor a,double fraction=0){
        if(a.Step is {} s&&s.Matches(a,s.Start)&&Tick>=s.Start&&Tick<=s.Start+1){
            double t=(Tick-s.Start)+fraction;
            if(t>=0&&t<=1){
                double x=t==1?s.NextX:s.X+(s.NextX-s.X)*t;
                double y=t==1?s.NextY:s.Y+(s.NextY-s.Y)*t;
                return new(x,y,s.Facing,false,s.NextCell);
            }
        }
        return RouteMotion(a,fraction);
    }

    // A blocked walker spends a tick on the same piece of trail. Move both
    // clock anchors, so neither fatigue nor the arrival event runs ahead.
    void DelayFootClock(Actor p){
        // Time spent waiting also consumes the ten-second transformation.
        if(p.Leg is {GiantTicks:>0} leg&&Tick-p.Since<=leg.GiantTicks){
            if(p.Until-p.Since>=leg.GiantTicks)p.Until+=GiantScale-1;
            p.Leg=leg with{GiantTicks=leg.GiantTicks-1};
        }
        p.Since++;p.Until++;
    }
    // Only prepare exclusions. A possible wait, agreement, mine or crossing
    // is rechecked against the live journey, in population order. A setter
    // wakes a later actor immediately, even if it was absent from this mask.
    ulong[] holdChecks=[];
    bool holdPrepared;
    void FindHolds(int block){
        int end=Math.Min(rowCount,(block+1)*256);
        for(int start=block*256;start<end;start+=64){
            ulong bits=0;
            int limit=Math.Min(end,start+64);
            for(int i=start;i<limit;i++){
                ref readonly var r=ref rows[i];
                if(r.Step is not {} step)continue;
                if(step.Wait||step.Recoiling||step.ClearRoad||step.Passage!=null||
                    (r.Moving||step.HasStride)&&r.Person.IdleFoot!=null||r.Moving&&r.Special){
                    bits|=1UL<<i;continue;
                }
                // Without a pending wait the only remaining action is early
                // arrival at a gate (3 cells) or a mine (1.5 cells). Check
                // the committed endpoint, including any lateral avoidance.
                if(!r.Moving||!ValidSite(r.Target))continue;
                var door=Sites[r.Target];
                if(CellsApart(step.NextX-door.X,step.NextY-door.Y)<=3&&
                    (r.Person.TaskMine>=0||MountainApproach(r.Person)))bits|=1UL<<i;
            }
            holdChecks[start>>6]=bits;
        }
    }
    void HoldWalkers(){
        if(!walking.MayWait)return;
        SyncActivity();
        if(rowCount>=2048&&Environment.ProcessorCount>=4){
            if(holdChecks.Length<activity.Dirty.Length)holdChecks=new ulong[activity.Dirty.Length];
            SimulationBlocks((rowCount+255)/256,FindHolds);
            holdPrepared=true;
        }
        for(int k=0;k<rowCount;k++){
            if(holdPrepared){
                // Re-read after each serviced walker. A delay, rescue or
                // new order can wake a later slot in this very same word.
                ulong pending=(holdChecks[k>>6]|activity.Dirty[k>>6])>>(k&63);
                if(pending==0){k|=63;continue;}
                k+=System.Numerics.BitOperations.TrailingZeroCount(pending);
                if(k>=rowCount)break;
            }
            ref readonly var row=ref rows[k];
            if(row.Step is not {} s)continue;
            // Progress also counts on a mine or gate approach. These get
            // special arrival handling even when the walker is not queued.
            // Stationary actors sharing an address may be drawn at a small
            // offset from their logical anchor. That offset is not a step.
            // Ignore it even on the first tick after loading (MayWait=true).
            if((row.Moving||s.HasStride)&&row.Person.IdleFoot is {} idle&&s.Matches(row.Person,Tick-1)&&
               (idle.Map!=row.Map||CellsApart(s.NextX-idle.X,s.NextY-idle.Y)>=.5))row.Person.IdleFoot=null;
            bool gate=row.Moving&&MountainApproach(row.Person);
            bool mining=row.Moving&&MineApproachOnFoot(row.Person);
            if(!mining&&!gate&&!s.Wait&&!s.Recoiling&&!s.ClearRoad&&s.Passage==null)continue;
            var p=row.Person;
            if(mining&&s.Matches(p,Tick-1)&&AtMineDoor(p,p.Target,s.NextX,s.NextY)){
                p.Until=Tick;
                if(p.Wards!=null)foreach(var child in p.Wards)if(child.Passenger)child.Until=Tick;
                continue;
            }
            if(gate&&s.Matches(p,Tick-1)&&AtMountainDoor(p,s)){
                p.Until=Tick;
                continue;
            }
            if(p.Step is {Passage:not null,HasStride:true} leaving&&!p.Moving&&leaving.Matches(p,Tick-1)){
                CommitPassageStep(p,leaving);
                continue;
            }
            if(!p.Moving&&p.Act==Work.Rest&&s.Passage!=null&&s.Matches(p,Tick-1)&&StalledJourney(p,s))
                p.Until=Tick;
            if(p.Step is {Recoiling:true} hit&&hit.Matches(p,Tick-1)&&!p.Moving&&IsGreatWild(Area[p.Site])){
                int area=Area[p.Site],end=Maps[area].CellAt(hit.NextX,hit.NextY);
                if(Maps[area].Land(end)){
                    p.Site=Locate(area,end);p.X=p.FromX=p.ToX=hit.NextX;p.Y=p.FromY=p.ToY=hit.NextY;
                    KeepFoot(p);p.Step=null;
                }
            }
            if(p.Step is {HasStride:true} moving&&moving.Matches(p,Tick-1)&&
                moving.ClearRoad&&p.Act==Work.Rest){
                int map=Area[p.Site],cell=Maps[map].CellAt(moving.NextX,moving.NextY);
                if(Maps[map].Land(cell)){
                    p.Site=Locate(map,cell);
                    p.X=p.FromX=p.ToX=moving.NextX;p.Y=p.FromY=p.ToY=moving.NextY;
                    if(!p.Settled)p.Home=WildHome(p);
                    KeepFoot(p);
                    if(p.Wards!=null)Accompany(p,false);
                }
            }
            if(p.Step is not {Wait:true} step||!step.Matches(p,Tick-1)||!p.OwnJourney)continue;
            // Followers can be held still even as the leader advances. The
            // individual limit counts waiting ticks only, never travel time.
            if(mining)step.MineWait++;
            if(gate)step.GateWait++;
            if(p.Party!=null&&step.Delayed>=8&&ReachedCompany(p,step)){
                p.Until=Tick;
                if(p.Wards!=null)foreach(var child in p.Wards)if(child.Passenger)child.Until=Tick;
                continue;
            }
            // A completely sealed approach must not pin a normal journey
            // forever. Use the usual failed-route decision at the real foot.
            // The lane clock is shared with the head of a file. Keep a
            // personal limit as well, even when that head is still moving.
            bool timedOut=StalledJourney(p,step);
            bool exhausted=timedOut||mining&&step.MineWait>=6*Month||gate&&step.GateWait>=6*Month;
            if(!exhausted&&(step.YieldSteps>0||mining&&step.MineWait>=Month||
                gate&&step.Stopped>=2*Month||step.Delayed>=Month&&step.Missed>=32||
                step.Delayed>=2*TickRate&&step.Missed>=12&&p.GiftFrom!=null)&&YieldStreet(p,step)){
                if(step.Wait)DelayFootClock(p);
                continue;
            }
            if((exhausted||step.Delayed>=Month*2&&step.Missed>=32||gate&&step.Stopped>=4*Month)&&p.Act!=Work.Heal){
                int map=Area[p.Site],cell=Maps[Area[p.Site]].CellAt(step.NextX,step.NextY);
                if(Maps[map].Land(cell)){
                    p.Site=Locate(map,cell);
                    p.X=p.FromX=p.ToX=step.NextX;p.Y=p.FromY=p.ToY=step.NextY;
                    p.Route=null;p.Footpath=null;p.Entry=p.Exit=p.AirRatio=0;p.AirStep=-1;p.Mode=Way.Road;p.Leg=null;
                    if(!p.Settled)p.Home=WildHome(p);
                    if(!timedOut&&gate&&TryWiderMountainGate(p))continue;
                    // A new assignment may have arrived while the worker was
                    // travelling elsewhere. Release that slot as well.
                    if(p.TaskMine>=0||p.Act==Work.Wander&&HeadingToVault(p))
                        RestMineRoute(p);
                    if(p.Act==Work.Wander)p.ReconsiderRoad=true;
                    if(p.GiftFrom is {} sender)ReturnGift(sender,"道路持续拥堵，未能抵达库房");
                    Blocked(p,timedOut?"久候仍未前进，放弃此行，另作打算":"前路拥挤，停下重新择路");
                    if(timedOut)p.Until=Tick;
                    step.ClearRoad=true;
                    step.WalkedPixels=null;
                    KeepFoot(p);
                    if(p.Wards!=null)Accompany(p,false);
                    continue;
                }
            }
            DelayFootClock(p);
            if(p.Wards!=null)foreach(var child in p.Wards)if(child.Passenger)child.Until=p.Until;
        }
        holdPrepared=false;
    }
    // Keep this rare test out of the loop's capture scope. Otherwise every
    // walker allocates a closure even when no delivery is blocked.
    bool HeadingToVault(Actor p){
        foreach(var load in p.Cargo)if(VaultSite(load)==p.Focus)return true;
        return false;
    }
    // A route change at the end of a step keeps the foot already committed
    // for that instant, including at a turn-around or an occupied destination.
    void KeepFoot(Actor p){
        if(p.Step is not {} step||step.Start!=Tick-1)return;
        if(step.Site!=p.Site||step.AnchorX!=p.X||step.AnchorY!=p.Y)step.CheckedPassage=null;
        step.Site=p.Site;step.AnchorX=p.X;step.AnchorY=p.Y;step.Wait=false;
        step.KeepRight=false;step.Stopped=step.Delayed=step.YieldSteps=step.StreetTries=step.Detours=0;step.Missed=step.Bias=0;
    }
    readonly FootTraffic walking=new();
    void PlanWalks(){fieldEndpoints=false;walking.Plan(this);CheckArraySteps();}
    bool UnderRoof(Actor p)=>IndoorAt(p)!=null||WorksiteAt(p)!=null;

    sealed partial class FootTraffic {
        internal bool MayWait=true;
        struct Body {
            public Actor Person;
            public Trail? HeldPath;
            public FootLeg? HeldLeg;
            public int Map,Column,Row,Bucket,Id;
            public int Key,NextCell,Waypoint,Line,ClaimSlot;
            public double X,Y,DX,DY,AX,AY,VX,VY,Speed;
            public Facing Facing;
            public bool Walk,ReuseClaim,QueuedWait,Direct,Resting;
            public bool PlainTrail,Ready;
            public bool ClearLane,SharedEntry,PendingEntry;
            public WalkingStep? WalkStep;
        }
        // Keep the spatial chains and ready-work tags together. The owner
        // can merge a sampled row without fetching its route, claim or actor.
        enum FootWork:byte { Full,Idle,Door,Walk,Line }
        struct FootLink {
            public int Next,Bucket;
            public FootWork Work;
        }
        FootLink[] links=[];
        Body[] people=[];
        int[] heads=[],laterHeads=[],laterNext=[];
        bool laterReady;
        int count;
        readonly Dictionary<(int,double,double),int> spread=[];
        readonly HashSet<int> stalls=[];
        const double BodyWidth=17.5,BodyDepth=15;
        double width,depth;
        static int SpatialHash(int x,int y,int map)=>unchecked(x*73856093^y*19349663^map*83492791);
        int Bin(int x,int y,int map)=>SpatialHash(x,y,map)&(heads.Length-1);
        static int Grid(double x)=>(int)Math.Floor(x/32);
        // Priority zero is inserted before the parallel samples. Mark every
        // coarse bin within reach of each post, including both sides of a
        // boundary. Hash collisions only cause an extra exact query.
        const int PostWords=1024;
        readonly uint[] postBins=new uint[PostWords];
        static int PostBin(int x,int y,int map)=>SpatialHash(x,y,map)&(32*PostWords-1);
        static int PostCell(double x)=>(int)Math.Floor(x/256);
        void MarkPost(in Body b){
            int right=PostCell(b.X+width+1),bottom=PostCell(b.Y+depth+1);
            for(int y=PostCell(b.Y-depth-1);y<=bottom;y++)
            for(int x=PostCell(b.X-width-1);x<=right;x++){
                int key=PostBin(x,y,b.Map);
                postBins[key>>5]|=1u<<key;
            }
        }
        bool NearPost(int map,double x,double y){
            int key=PostBin(PostCell(x),PostCell(y),map);
            return (postBins[key>>5]&(1u<<key))!=0;
        }
        void LocateBucket(ref Body b){
            b.Column=Grid(b.X);b.Row=Grid(b.Y);
            b.Bucket=Bin(b.Column,b.Row,b.Map);
        }
        void Insert(int i){
            ref Body b=ref people[i];
            if(b.SharedEntry)return;
            if(!b.Ready)LocateBucket(ref b);
            links[i].Next=heads[b.Bucket]-1;heads[b.Bucket]=i+1;
            if(coverMap==b.Map)MarkCovered(b.X,b.Y);
        }
        // Duels advance before this tick's walk plan. Respect the complete
        // committed pedestrian segment. Restore uses the same saved steps
        // until the first post-load plan has rebuilt the local spatial bins.
        long indexedAt=long.MinValue;
        public bool ClearWalkers(World w,int map,CombatBody body,double tx,double ty)=>
            ClearWalkers(w,map,body.X,body.Y,tx,ty,null);
        public bool ClearWalkers(World w,int map,double fromX,double fromY,double tx,double ty,Actor? except,List<Actor>? nearby=null,bool posts=false){
            if(except!=null&&except.Encounter==null&&w.Passages(map).SharedEntry(tx,ty)&&
                (fromX==tx&&fromY==ty||w.Passages(map).SharedEntry(fromX,fromY)))return true;
            bool Hit(Actor p){
                if(p==except||w.Area[p.Site]!=map)return false;
                double x,y,dx,dy;
                if(p.Step is {} s&&s.Start==w.Tick-1&&p.Encounter==null){
                    x=fromX-s.X;y=fromY-s.Y;dx=tx-fromX-(s.NextX-s.X);dy=ty-fromY-(s.NextY-s.Y);
                }else if(posts){
                    if(p.Stranded||p.Pilot!=null||p.Guardian!=0||p.InRealm||p.InMine>=0||p.Water!=null||p.Rescue!=null||
                        p.Rescuing!=0||p.CrossingId!=0||w.UnderRoof(p))return false;
                    var foot=w.MotionAt(p);
                    if(foot.Airborne)return false;
                    x=fromX-foot.X;y=fromY-foot.Y;dx=tx-fromX;dy=ty-fromY;
                }else return false;
                if(Math.Abs(x)>=BodyWidth+Math.Abs(dx)||Math.Abs(y)>=BodyDepth+Math.Abs(dy))return false;
                // Insert omits pedestrians sharing an entrance. On the first
                // tick after load the fallback scan must omit the same feet
                // or a detour can choose a different first waypoint.
                if(indexedAt!=w.Tick-1&&p.Encounter==null&&w.Passages(map).SharedEntry(fromX-x,fromY-y))return false;
                if(Math.Abs(x)<BodyWidth&&Math.Abs(y)<BodyDepth&&x*dx>=0&&y*dy>=0&&(!posts||dx!=0||dy!=0))return false;
                double a=0,z=1;
                return HouseBase.Slab(x,dx,BodyWidth,ref a,ref z)&&HouseBase.Slab(y,dy,BodyDepth,ref a,ref z);
            }
            if(indexedAt!=w.Tick-1){
                foreach(var p in nearby??w.People)if(Hit(p))return false;
                return true;
            }
            double ex=BodyWidth+maxStep,ey=BodyDepth+maxStep;
            for(int row=Grid(Math.Min(fromY,ty)-ey);row<=Grid(Math.Max(fromY,ty)+ey);row++)
            for(int col=Grid(Math.Min(fromX,tx)-ex);col<=Grid(Math.Max(fromX,tx)+ex);col++)
            for(int j=heads[Bin(col,row,map)]-1;j>=0;j=links[j].Next){
                var p=people[j].Person;
                if(people[j].Map==map&&w.Get(p.Id)==p&&Hit(p))return false;
            }
            return true;
        }
        bool Free(int map,double x,double y,bool fixedOnly=false,double pad=0,bool bodyOnly=false){
            double dx=bodyOnly?BodyWidth:width+pad,dy=bodyOnly?BodyDepth:depth+pad;
            if(fixedOnly&&pad<=0&&!NearPost(map,x,y))return true;
            for(int row=Grid(y-dy);row<=Grid(y+dy);row++)
            for(int col=Grid(x-dx);col<=Grid(x+dx);col++)
            for(int j=heads[Bin(col,row,map)]-1;j>=0;j=links[j].Next){
                ref Body q=ref people[j];
                if((!fixedOnly||q.Key==0)&&q.Map==map&&Math.Abs(q.X-x)<dx&&Math.Abs(q.Y-y)<dy){
                    if(fixedOnly&&(q.Direct||q.Person.Encounter is {Live:not null,CampaignId:0,RaidLeader:0})&&
                        (Math.Abs(q.X-x)>=BodyWidth||Math.Abs(q.Y-y)>=BodyDepth))continue;
                    return false;
                }
            }
            return true;
        }
        // Established feet later in the same pass are not yet in the index.
        // Don't displace a walker onto a neighbour that has yet to be indexed.
        bool LaterFoot(int i,double x,double y){
            // Build only if a fixed post actually displaced a settled foot.
            // Priority 1 visits in ascending order, so all j>i still have
            // the exact positions at which they were indexed.
            if(!laterReady){
                if(laterHeads.Length<heads.Length){
                    laterHeads=new int[heads.Length];laterNext=new int[people.Length];
                }else Array.Clear(laterHeads);
                for(int j=i+1;j<count;j++){
                    ref Body q=ref people[j];
                    if(q.Key!=1)continue;
                    int key=Bin(Grid(q.X),Grid(q.Y),q.Map);
                    laterNext[j]=laterHeads[key]-1;laterHeads[key]=j+1;
                }
                laterReady=true;
            }
            int map=people[i].Map;
            for(int row=Grid(y-depth);row<=Grid(y+depth);row++)
            for(int col=Grid(x-width);col<=Grid(x+width);col++)
            for(int j=laterHeads[Bin(col,row,map)]-1;j>i;j=laterNext[j]){
                ref Body q=ref people[j];
                if(q.Map==map&&Math.Abs(q.X-x)<width&&Math.Abs(q.Y-y)<depth)return true;
            }
            return false;
        }
        // Dense arrival bursts alone build this optional local test. A square is
        // marked only when every point within it would fail the original Free().
        // Unmarked squares, remote locations and other maps use the full test.
        const int CoverWidth=1024,CoverHeight=512;
        int coverMap=-1,coverX,coverY,trials;
        bool[] covered=[];
        void MarkCovered(double x,double y){
            int left=Math.Max(0,(int)Math.Floor((x-width)/4)+1-coverX);
            int right=Math.Min(CoverWidth,(int)Math.Floor((x+width)/4)-coverX);
            if(right<=left)return;
            int top=Math.Max(0,(int)Math.Floor((y-depth)/4)+1-coverY);
            int bottom=Math.Min(CoverHeight,(int)Math.Floor((y+depth)/4)-coverY);
            for(int r=top;r<bottom;r++)covered.AsSpan(r*CoverWidth+left,right-left).Fill(true);
        }
        void BuildCover(int map,double x,double y){
            coverMap=map;coverX=(int)Math.Floor(x/4)-CoverWidth/2;coverY=(int)Math.Floor(y/4)-CoverHeight/2;
            if(covered.Length==0)covered=new bool[CoverWidth*CoverHeight];else Array.Clear(covered);
            foreach(int head in heads)for(int j=head-1;j>=0;j=links[j].Next){
                ref Body p=ref people[j];if(p.Map==map)MarkCovered(p.X,p.Y);
            }
        }
        readonly (double dx,double dy)[] spiral=new (double,double)[8192];
        int nextSpiral;
        double spiralWidth;
        PlacementGround?[] placementGround=[];
        bool ClearPlacement(World w,int map,double x,double y,double toX,double toY){
            if(!w.ClearOfWolves(map,x,y,toX,toY,9,separate:true))return false;
            if(!w.Wild)return true;
            var m=w.Maps[map];
            // Keep the transient index bounded on the largest maps.
            if(count<1000||m.Cells.Length>1_048_576)return w.GroundClear(map,x,y,toX,toY);
            var index=placementGround[map];
            if(index?.Map!=m)index=placementGround[map]=new(m);
            if(index.Trees==null)index.Prepare(w.Trees(map),w.Houses(map));
            return (index.Houses?.Entry(x,y,toX,toY)??double.PositiveInfinity)>1&&
                NaturalHit(m,index.Trees!,x,y,toX,toY,3,false,index).Cell<0;
        }
        // New arrivals at a shared doorway need a starting place, not a shove
        // each tick. Reuse the search cursor for a whole brush of new people.
        void Place(World w,ref Body b,int establishedIndex=-1){
            var key=(b.Map,b.X,b.Y);
            // An existing bystander can only step aside locally. In a
            // sealed pocket, retry next tick instead of searching across
            // the map or jumping to a distant free point.
            int start=establishedIndex<0?spread.GetValueOrDefault(key):0;
            int end=establishedIndex<0?start+Math.Max(180,count*6):24;
            // A new fixed post can appear on top of a walker. Keep a tour
            // on its trail: use the three close rings, never the wide spiral.
            if(establishedIndex>=0&&b.Walk&&b.Person.Party?.Kind==OutingKind.Ramble)end=0;
            var m=w.Maps[b.Map];int cell=m.CellAt(b.X,b.Y);
            for(int i=establishedIndex<0?start:start-24;i<end;i++){
                double x,y;
                if(i<start){
                    // Three staggered eight-point rings, each closer than
                    // the shortest normal arrival offset. Try the nearest first.
                    int k=i-start+24,ring=k/8+1;
                    var (sin,cos)=Math.SinCos((k%8+(ring&1)*.5)*Math.PI/4);
                    x=b.X+5*ring*cos;y=b.Y+5*ring*sin;
                }else{
                    if(i<nextSpiral){
                        x=b.X+spiral[i].dx;y=b.Y+spiral[i].dy;
                    }else{
                        double angle=Math.PI*.5+i*2.399963229728653,scale=Math.Sqrt(1.1+.47*i);
                        double sx=(width+1)*Math.Cos(angle)*scale,sy=(depth+1)*Math.Sin(angle)*scale;
                        if(i==nextSpiral&&i<spiral.Length)spiral[nextSpiral++]=(sx,sy);
                        x=b.X+sx;y=b.Y+sy;
                    }
                }
                if(++trials==8192&&count>=1000)BuildCover(b.Map,b.X,b.Y);
                if(coverMap==b.Map){
                    int col=(int)Math.Floor(x/4)-coverX,row=(int)Math.Floor(y/4)-coverY;
                    if((uint)col<CoverWidth&&(uint)row<CoverHeight&&covered[row*CoverWidth+col])continue;
                }
                if(!Free(b.Map,x,y)||establishedIndex>=0&&LaterFoot(establishedIndex,x,y))continue;
                int c=m.CellAt(x,y);
                if(!m.Land(c)||!m.Connected(cell,c)||!m.LandSegment(b.X,b.Y,x,y)||!ClearPlacement(w,b.Map,b.X,b.Y,x,y)||
                    (w.IsGreatWild(b.Map)&&!w.BossPassage(b.X,b.Y,x,y)||!w.MountainBossPassage(b.Map,b.X,b.Y,x,y)))continue;
                if(!b.Walk&&(BlocksLane(b.Map,x,y)||BuildingSite(w,b.Map,x,y)))continue;
                b.X=x;b.Y=y;if(establishedIndex<0)spread[key]=i+1;return;
            }
        }
        // No construction can happen inside one movement plan. Only a missing
        // main hall has a future footprint that the current collision grid lacks.
        readonly List<Sect> pendingHalls=[];
        bool BuildingSite(World w,int map,double x,double y){
            foreach(var s in pendingHalls){
                var t=w.Sites[s.Site];
                if(w.Area[s.Site]!=map||Math.Abs(t.X-x)>450||Math.Abs(t.Y-y)>320)continue;
                if(s.Survey(w.Maps[map],Hall.Main) is {} b&&new HouseBase(s.Appearance,b,t.X,t.Y).Entry(x,y,x,y)<=1)return true;
            }
            return false;
        }
        // Index the full height of each lane, including both sides of a
        // strip boundary. Check the exact table and bay before blocking.
        readonly Dictionary<(int Map,int Strip),int> lanes=[];
        readonly HashSet<int> marketMaps=[];
        readonly List<(FairCounter Table,int Prior)> laneEntries=[];
        bool CheckMarket(int map,int id)=>stalls.Count!=0&&(marketMaps.Contains(map)||stalls.Contains(id));
        static int Strip(double y)=>(int)Math.Floor(y/128);
        void IndexCounter(int map,FairCounter t){
            stalls.Add(t.Seller);marketMaps.Add(map);
            for(int row=Strip(t.Middle-FairCounter.Lane*1.5);row<=Strip(t.Middle+FairCounter.Lane*1.5);row++){
                var key=(map,row);
                laneEntries.Add((t,lanes.GetValueOrDefault(key)));
                lanes[key]=laneEntries.Count;
            }
        }
        bool BlocksLane(int map,double x,double y){
            int index=lanes.GetValueOrDefault((map,Strip(y)));
            while(index!=0){
                var (t,prior)=laneEntries[index-1];
                if(Math.Abs(t.Middle-y)<FairCounter.Lane*1.5&&Math.Min(Math.Abs(t.X-x),Math.Abs(t.Bay-x))<=FairCounter.Pitch/2)return true;
                index=prior;
            }
            return false;
        }
        // Park a visitor by the goods, never in the three through lanes.
        // Once reserved, these feet participate in the same queries as a walker.
        bool ByCounter(World w,ref Body b,int establishedIndex){
            var p=b.Person;
            if(p.Act!=Work.Rest||p.Child||p.BusyField||p.Cargo.Count!=0||p.OnDuty||p.Plan!=null||w.InCampaign(p))return false;
            foreach(var f in w.Fairs){
                if(!f.Open||f.Site!=p.Site||f.Counters is not {Count:>0} row)continue;
                uint h=IdentityRoll(p.Id,p.Site,134);
                var m=w.Maps[b.Map];int start=(int)(h%row.Count);
                for(int j=0;j<row.Count;j++){
                    var t=row[(start+j)%row.Count];
                    for(int k=0;k<2;k++){
                        int sign=((h&1)==k)?1:-1;
                        double x=t.X+sign*(24+(int)((h>>10)%7)),y=t.Middle+(t.North?1:-1)*(43+(int)((h>>16)%6));
                        if(!Free(b.Map,x,y)||establishedIndex>=0&&LaterFoot(establishedIndex,x,y)||!m.Connected(w.Cell(p.Site),m.CellAt(x,y))||BlocksLane(b.Map,x,y)||
                            !m.LandSegment(b.X,b.Y,x,y)||!w.GroundClear(b.Map,b.X,b.Y,x,y)||
                    !w.ClearOfWolves(b.Map,b.X,b.Y,x,y,w.PersonRadius(p),separate:true)||
                    (w.IsGreatWild(b.Map)&&!w.BossPassage(b.X,b.Y,x,y)||!w.MountainBossPassage(b.Map,b.X,b.Y,x,y)))continue;
                        b.X=x;b.Y=y;b.Facing=Motion.Direction(t.X-x,t.Y-y);
                        return true;
                    }
                }
            }
            return false;
        }
        // Classify only from the current activity snapshot. A stopped
        // traveller also needs the previous body slot, which isn't known
        // until the owner compacts the list in population order.
        enum Candidate:byte { Full,Established,Waiting,OffGround,Outside,MixedWalk }
        // A mixed trail can spend hundreds of ticks walking on either side
        // of a single flight. Evaluate both ends on the owning row's worker.
        // Flight/landing boundaries and held departures keep the route clock.
        (Motion At,Motion Next)[] mixedSteps=[];
        Candidate ClassifyFlight(World w,int i,in ActivityRow row){
            // The caller already excluded duels, rescues, crossings and
            // escorts. Only a grounded return flight may still be delayed.
            var p=row.Person;
            int hint=(row.Step?.NextCell??0)-1;
            bool waiting=w.WaitingForFlight(p);
            var at=waiting?w.RouteMotion(p,0,ref hint):w.TrailMotion(p,0,ref hint,out _);
            if(at.Airborne)return Candidate.OffGround;
            var next=waiting?at:w.TrailMotion(p,1,ref hint,out _);
            if(next.Airborne)return Candidate.OffGround;
            if(row.Step is not {YieldSteps:0,WalkedPixels:null,Passage:null,ClearRoad:false} s||
                s.Start!=w.Tick-1||s.Site!=row.Site||s.Target!=row.Target||s.AnchorX!=row.X||s.AnchorY!=row.Y)
                return Candidate.Full;
            mixedSteps[i]=(at,next);
            return Candidate.MixedWalk;
        }
        Candidate[] candidates=[];
        Candidate Classify(World w,in ActivityRow row,bool outside=false){
            if(row.Special||row.NeedsRescue||row.Step is not {} s||s.Start!=w.Tick-1||
               s.Site!=row.Site||s.Target!=row.Target||s.AnchorX!=row.X||s.AnchorY!=row.Y)return Candidate.Full;
            if(row.Moving){
                if(!row.Ground||CheckMarket(row.Map,row.Id)||s.YieldSteps!=0||s.WalkedPixels==null)return Candidate.Full;
                return s.Wait?Candidate.Waiting:Candidate.Established;
            }
            if(s.Wait||s.ClearRoad||s.Passage!=null||s.Recoiling||s.WalkedPixels!=null||s.HasStride||
               w.Control?.Id==row.Id||s.CheckedPassage!=null&&s.CheckedAction!=row.Action||
               !outside&&(passages[row.Map].Homes.Contains(row.Site)||w.MayUseCourt(row.Id,row.Action)))return Candidate.Full;
            if(stalls.Count!=0&&(stalls.Contains(row.Id)||s.Facing!=row.Facing||BlocksLane(row.Map,s.X,s.Y)))
                return Candidate.Full;
            var land=w.Maps[row.Map];
            return s.CheckedPassage==passages[row.Map]||land.Land(land.CellAt(row.X,row.Y))
                ?Candidate.Established:Candidate.Full;
        }
        void ClassifyRange(int part){
            var w=source!;
            int end=Math.Min(w.rowCount,(part+1)*256);
            for(int i=part*256;i<end;i++){
                ref readonly var row=ref w.rows[i];
                // A court member can stand outdoors far from their residence.
                // Resolve the actual host or room before reusing an established
                // foot. Door occupancy and the ban on lingering remain live.
                bool outside=!row.Moving&&!row.Special&&!row.NeedsRescue&&w.Fairs.Count==0;
                if(outside&&(passages[row.Map].Homes.Contains(row.Site)||w.MayUseCourt(row.Id,row.Action))&&
                   w.IndoorAt(row.Person,eligible:true)!=null){
                    candidates[i]=Candidate.OffGround;
                    continue;
                }
                var kind=Classify(w,in row,outside);
                if(kind==Candidate.Full&&row.Moving&&!row.Special&&!row.NeedsRescue&&!row.Ground&&
                    row.Person is {AirStep:>=0,Leg.Flight:>0,Route:not null}&&!CheckMarket(row.Map,row.Id))
                    kind=ClassifyFlight(w,i,in row);
                if(kind==Candidate.Full&&outside)kind=Candidate.Outside;
                candidates[i]=kind;
            }
        }
        // Each sample owns a single established foot and its step. Fixed
        // posts are already indexed and frozen. No worker inserts into the
        // grid, changes an actor reference or resolves a contested move.
        (int Slot,int Body)[] samples=[];
        int sampleCount;
        // Compact worklists. Bodies are still inserted in the ordering used
        // by the spatial queries. Quiescent posts stay visible to all sweeps.
        int[] mobile=[],passageChecks=[],sideSteps=[];
        readonly List<int> posts=[],arrivals=[],departures=[];
        int mobileCount,passageCount,sideCount;
        World? source;
        // Combat has already committed all wolf sweeps. Their index and
        // the fixed posts are frozen until the sampling workers return.
        bool ClearPost(World w,in Body b)=>Free(b.Map,b.X,b.Y,true)&&
            (w.solidWolves[b.Map] is not {Count:>0}||w.ClearOfWolves(b.Map,b.X,b.Y,b.X,b.Y,w.PersonRadius(b.Person)));
        // Only the unsteered interior of an unchanged trail is predictable.
        // Store at most seven future samples. A new leg, hold, clock change,
        // endpoint change or gap between plans invalidates the strip. Store
        // no collision result, priority or actual position across ticks.
        const int LookAhead=8;
        readonly record struct Waypoint(double X,double Y,double Fatigue,int Cell,Facing Facing);
        Waypoint[] prediction=[];
        void SampleRoute(World w,in ActivityRow row,int slot,out Motion at,out Motion next,out bool plain){
            var p=row.Person;var step=row.Step!;var m=w.Maps[row.Map];
            ref var last=ref w.activity.Trail[slot];
            bool carry=last.At==w.Tick&&w.Tick>0&&last.Width==m.Width&&last.Height==m.Height&&last.Exit==p.Exit;
            int hint=step.NextCell-1;
            if(carry){
                at=new(last.X,last.Y,row.Facing,false,last.NextCell);
                if(last.Cursor<last.Count&&last.Land==m.LandVersion&&last.Revision==m.Revision){
                    ref readonly var q=ref prediction[slot*LookAhead+last.Cursor++];
                    next=new(q.X,q.Y,q.Facing,false,q.Cell);
                    last.At++;last.X=q.X;last.Y=q.Y;last.NextCell=q.Cell;
                    if(q.Fatigue>=0)w.activity.Stamina[slot]=(w.Tick+1,q.Fatigue);
                    plain=last.Plain&&step.Detours==0;
                    return;
                }
                hint=last.NextCell-1;
            }else at=w.TrailMotion(p,0,ref hint,out _);
            var path=p.Route!;
            bool noLane=path.LaneTerrain==m.LandVersion&&path.LaneRevision==m.Revision&&path.LaneStart==0;
            plain=noLane&&step.Detours==0;
            next=w.TrailMotion(p,1,ref hint,out double distance);
            var leg=p.Leg!;
            bool spend=leg is {Length:>0,Style:not Gait.Stroll};
            if(spend)w.activity.Stamina[slot]=(w.Tick+1,leg.Spent(distance));
            if(next.NextCell<=0||next.NextCell>=path.Cells.Length){last.At=0;return;}
            last=new(){At=w.Tick+1,X=next.X,Y=next.Y,NextCell=next.NextCell,Width=m.Width,Height=m.Height,
                Exit=p.Exit,Plain=noLane,Land=m.LandVersion,Revision=m.Revision};
            if(!carry||step.Wait||!noLane||step.Detours!=0||step.Bias!=0)return;
            // Spread refills across ticks after loading a large population.
            int n=w.Tick<startForecast+LookAhead?2+row.Id%(LookAhead-1):LookAhead;
            for(int j=2;j<=n&&w.Tick+j<p.Until;j++){
                var q=w.TrailMotion(p,j,ref hint,out double d);
                if(q.NextCell<=0||q.NextCell>=path.Cells.Length)break;
                prediction[slot*LookAhead+last.Count++]=new(q.X,q.Y,spend?leg.Spent(d):-1,q.NextCell,q.Facing);
            }
        }
        long startForecast=-1;
        void SampleRange(int batch){
            var w=source!;
            int end=Math.Min(sampleCount,(batch+1)*128);
            for(int k=batch*128;k<end;k++){
                var pair=samples[k];
                ref readonly var row=ref w.rows[pair.Slot];
                var p=row.Person;var s=row.Step!;
                ref var b=ref people[pair.Body];
                if(!row.Moving){
                    if(!b.Resting||b.Person!=p||b.Map!=row.Map||b.X!=s.X||b.Y!=s.Y){
                        b=default;b.Person=p;b.Id=row.Id;b.Map=row.Map;
                        b.X=s.X;b.Y=s.Y;
                        LocateBucket(ref b);
                    }
                    var lanes=passages[row.Map];
                    if(s.CheckedPassage!=lanes&&lanes.StillEmpty(s,b.X,b.Y))
                        s.CheckedPassage=lanes;
                    b.ClearLane=s.CheckedPassage==lanes;
                    b.Key=1;b.Resting=true;b.WalkStep=s;b.DX=b.DY=0;
                    b.AX=row.X;b.AY=row.Y;b.Facing=row.Facing;
                    b.SharedEntry=b.ClearLane?s.CheckedSharing:passages[b.Map].SharedEntry(b.X,b.Y,proximityOnly:true);
                    b.Ready=ClearPost(w,in b);
                    if(b.Ready){
                        s.Start=w.Tick;s.NextCell=0;s.Facing=b.Facing;
                        if(b.ClearLane||!b.SharedEntry){
                            ref var idle=ref links[pair.Body];
                            idle.Work=b.ClearLane?FootWork.Idle:FootWork.Door;
                            idle.Bucket=b.SharedEntry?-1:b.Bucket;
                        }
                    }
                    continue;
                }
                Motion at,next;bool plain=true;
                if(!row.Ground)(at,next)=mixedSteps[pair.Slot];
                else SampleRoute(w,in row,pair.Slot,out at,out next,out plain);
                double vx=next.X-at.X,vy=next.Y-at.Y;
                b=default;
                b.Person=p;b.Map=row.Map;b.X=s.NextX;b.Y=s.NextY;
                b.AX=at.X;b.AY=at.Y;b.VX=vx;b.VY=vy;
                b.Speed=Math.Sqrt(vx*vx+vy*vy);b.Walk=true;b.Waypoint=at.NextCell;
                b.Facing=next.Facing;b.NextCell=next.NextCell;b.Key=1;
                b.WalkStep=s;b.Id=row.Id;
                b.PlainTrail=plain;
                b.SharedEntry=passages[b.Map].SampleEntry(b.X,b.Y,out b.PendingEntry);
                b.Ready=ClearPost(w,in b);
                if(!b.Ready)continue;
                LocateBucket(ref b);
                if(!b.PendingEntry){
                    ref var link=ref links[pair.Body];
                    link.Work=b.PlainTrail||b.SharedEntry?FootWork.Walk:FootWork.Line;
                    link.Bucket=b.SharedEntry?-1:b.Bucket;
                }
                if(row.Ground)s.WalkedPixels=s.WalkedPixels!.Value+s.StridePixels;
                s.NextCell=b.NextCell;s.Start=w.Tick;
                s.X=s.NextX=b.X;s.Y=s.NextY=b.Y;
                s.Wait=s.Recoiling=s.ClearRoad=false;
                s.Passage=null;s.CourtPauseUntil=0;s.CheckedPassage=null;s.Facing=b.Facing;
            }
        }
        public void Reserve(int n){
            if(people.Length>=n)return;
            int capacity=(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(16,n));
            Array.Resize(ref prediction,checked(capacity*LookAhead));
            links=new FootLink[capacity];people=new Body[capacity];heads=new int[capacity*4];
            claims=new Claim[capacity+1];
            mobile=new int[capacity];passageChecks=new int[capacity];sideSteps=new int[capacity];
            samples=new (int,int)[capacity];
        }
        public void Plan(World w){
            strideGroundReady=false;
            if(startForecast<0)startForecast=w.Tick;
            w.SyncActivity();
            int n=w.People.Count;
            if(n==0)return;
            if(people.Length<n)Reserve(n);else Array.Clear(heads);
            width=n>=1200?19.55:21.55;depth=n>=1200?15.05:27.55;
            if(width!=spiralWidth){nextSpiral=0;spiralWidth=width;}
            coverMap=-1;trials=0;laterReady=false;
            if(placementGround.Length!=w.Maps.Length)placementGround=new PlacementGround?[w.Maps.Length];
            if(passages.Length!=w.Maps.Length)passages=new PassageGrid[w.Maps.Length];
            for(int map=0;map<passages.Length;map++)passages[map]=w.Passages(map);
            foreach(var ground in placementGround)ground?.StartPlan();
            MayWait=false;maxStep=0;stalls.Clear();spread.Clear();
            if(sweep.Length<w.Maps.Length)sweep=new SweepBounds[w.Maps.Length];
            else Array.Clear(sweep);
            Array.Clear(postBins);
            pendingHalls.Clear();
            foreach(var sect in w.Sects.Values)if(sect.Declining&&sect.SiteWork==null)pendingHalls.Add(sect);
            lanes.Clear();laneEntries.Clear();marketMaps.Clear();
            foreach(var f in w.Fairs)if(f.Open&&f.Counters!=null)foreach(var t in f.Counters)IndexCounter(w.Area[f.Site],t);
            Array.Clear(links,0,n);
            int oldCount=count;count=0;bool fixedPosts=false,clearRoad=false;
            int priorities=0;
            sampleCount=mobileCount=passageCount=sideCount=0;
            posts.Clear();arrivals.Clear();departures.Clear();
            // Reserve established positions before admitting newcomers. Separate
            // buckets per map. Active combatants use their own movement solver.
            w.BuildWolfIndex();
            bool classifyTogether=n>=2048&&Environment.ProcessorCount>=4;
            if(classifyTogether){
                if(candidates.Length<n){
                    candidates=new Candidate[people.Length];
                    mixedSteps=new (Motion,Motion)[people.Length];
                }
                source=w;
                try{SimulationBlocks((n+255)/256,ClassifyRange);}
                finally{source=null;}
            }
            for(int slot=0;slot<n;slot++){
                ref readonly var row=ref w.rows[slot];
                var candidate=classifyTogether?candidates[slot]:Classify(w,in row);
                if(candidate is Candidate.Established or Candidate.MixedWalk||candidate==Candidate.Waiting&&people[count].HeldPath==null){
                    samples[sampleCount++]=(slot,count++);
                    priorities|=2;
                    continue;
                }
                var p=row.Person;
                if(candidate==Candidate.OffGround){
                    if(p.Step!=null)p.Step=null;
                    continue;
                }
                bool boarding=p.Rescue is {Store:not null} ride&&w.Tick<ride.Grip;
                // Once play has begun, pin the child's actual spot in the same
                // grid that steers passers-by. Never displace a child per frame.
                bool playing=p.Guardian!=0&&p.Pastime==Pastime.Play&&
                    (p.Playmate==0||!WalkingToPlay(w.Tick))&&w.Get(p.Guardian) is {Moving:false,Rescuing:0,Rescue:null};
                bool moving=p.Moving;
                if(p.Stranded||p.Pilot!=null||p.InRealm||p.InMine>=0||p.Water!=null||p.Rescue!=null&&!boarding||p.Rescuing!=0||p.CrossingId!=0||
                   p.Guardian!=0&&!playing||!moving&&candidate!=Candidate.Outside&&
                   (row.Special||w.MayUseLodging(row.Site,row.Id,row.Action))&&w.UnderRoof(p)){
                    if(p.Step!=null)p.Step=null;
                    continue;
                }
                bool walk=moving&&p.Encounter==null;
                if(walk&&!boarding&&!playing&&!CheckMarket(row.Map,row.Id)&&p.Step is not {YieldSteps:>0}&&ReuseHalted(w,p,ref people[count])){
                    priorities|=2;count++;
                    continue;
                }
                var prior=p.Step;
                int hint=(prior?.NextCell??0)-1;
                var at=walk||playing||p.Encounter!=null?w.RouteMotion(p,0,ref hint):new Motion(p.X,p.Y,p.Facing);
                var next=walk?w.RouteMotion(p,1,ref hint):at;
                int map=w.Area[p.Site];
                var terrain=w.Maps[map];
                if(at.Airborne||next.Airborne||!walk&&p.Encounter==null&&!terrain.Land(terrain.CellAt(p.X,p.Y))){
                    if(p.Step!=null)p.Step=null;
                    continue;
                }
                bool direct=w.DirectFoot(p)&&(w.DirectWalking(p)||!passages[map].Contains(p.X,p.Y));
                bool fixedFoot=p.Act==Work.Construct&&!walk||boarding||stalls.Count!=0&&stalls.Contains(p.Id)||
                    p.Encounter!=null||direct||p.MineExitedAt==w.Tick;
                fixedPosts|=fixedFoot;
                bool active=!fixedFoot&&prior!=null&&prior.Start==w.Tick-1&&prior.Site==p.Site&&
                    prior.AnchorX==p.X&&prior.AnchorY==p.Y;
                double x=active?prior!.NextX:at.X,y=active?prior!.NextY:at.Y;
                double vx=next.X-at.X,vy=next.Y-at.Y;
                // Initialize the reused slot in place. Copying a temporary
                // body invokes reference write barriers across the whole row.
                ref var body=ref people[count++];body=default;
                body.Person=p;body.Id=row.Id;body.Map=map;body.X=x;body.Y=y;body.Direct=direct;
                body.AX=at.X;body.AY=at.Y;body.VX=vx;body.VY=vy;
                body.Speed=Math.Sqrt(vx*vx+vy*vy);body.Walk=walk;body.Waypoint=at.NextCell;
                body.Facing=next.Facing;body.NextCell=next.NextCell;body.Key=fixedFoot?0:active?1:walk?3:2;
                priorities|=1<<body.Key;
                if(body.Key!=1)(body.Key==0?posts:body.Key==2?arrivals:departures).Add(count-1);
            }
            if(oldCount>count)Array.Clear(people,count,oldCount-count);
            bool inOrder=priorities==2;
            if(inOrder)BeginLines();
            for(int priority=0;priority<=3;priority++){
                if((priorities&(1<<priority))==0)continue;
                if(priority==1&&sampleCount>0){
                    source=w;
                    int batches=(sampleCount+127)/128;
                    try{
                        if(sampleCount>=1024&&Environment.ProcessorCount>=4)
                            SimulationBlocks(batches,SampleRange);
                        else for(int k=0;k<batches;k++)SampleRange(k);
                    }finally{source=null;}
                }
                var subset=priority switch{0=>posts,2=>arrivals,3=>departures,_=>null};
                int length=subset?.Count??count;
                for(int slot=0;slot<length;slot++){
                    int i=subset==null?slot:subset[slot];
                    ref var link=ref links[i];
                    // A coverage search started by a displaced arrival also
                    // needs each later foot. Keep the full Insert for that case.
                    if(priority==1&&link.Work!=FootWork.Full&&coverMap<0){
                        if(link.Bucket>=0){
                            ref int head=ref heads[link.Bucket];
                            link.Next=head-1;head=i+1;
                        }
                        if(inOrder&&link.Work==FootWork.Line)IndexLine(w,i);
                        continue;
                    }
                    ref Body b=ref people[i];if(b.Key!=priority)continue;
                    if(b.Ready){
                        if(b.SharedEntry&&(b.Walk?b.PendingEntry:!b.ClearLane))b.SharedEntry=passages[b.Map].SharedEntry(b.X,b.Y);
                        Insert(i);
                        if(inOrder&&b.Walk)IndexLine(w,i);
                        continue;
                    }
                    // Keep individual terrain checks and stride clocks. A crowd at
                    // an entrance neither blocks the next arrival nor forms a line.
                    b.SharedEntry=b.Person.Encounter==null&&passages[b.Map].SharedEntry(b.X,b.Y);
                    if(b.SharedEntry){b.ReuseClaim=false;b.HeldPath=null;b.Line=0;b.QueuedWait=false;}
                    // Only exceptional or displaced feet still need the full pass.
                    if(b.Resting)b.Resting=false;
                    if(b.ReuseClaim&&(!fixedPosts||Free(b.Map,b.X,b.Y,true))){
                        Insert(i);
                        if(inOrder)AddClaim(w,i);
                        continue;
                    }
                    if(b.ReuseClaim){b.HeldPath=null;b.HeldLeg=null;b.ReuseClaim=false;}
                    var p=b.Person;
                    bool inLane=!b.Walk&&priority!=0&&stalls.Count>0&&BlocksLane(b.Map,b.X,b.Y);
                    // Keep an established stride inside the spacing margin.
                    // Only an actual footprint overlap can move its starting point.
                    bool blocked=!b.SharedEntry&&(priority>1?!Free(b.Map,b.X,b.Y):fixedPosts&&priority==1&&
                        !Free(b.Map,b.X,b.Y,true,bodyOnly:b.Walk&&p.Party?.Kind==OutingKind.Ramble))||
                        priority>0&&w.solidWolves[b.Map] is {Count:>0}&&!w.ClearOfWolves(b.Map,b.X,b.Y,b.X,b.Y,w.PersonRadius(p));
                    // A returning fighter already has a committed foot at the
                    // end of the pursuit. Steer out of overlap from that point.
                    if((blocked||inLane)&&!(b.Walk&&w.ResumingMarch(p.Id))){
                        if(b.Walk||stalls.Count==0||!inLane&&priority==1||!ByCounter(w,ref b,priority==1?i:-1))
                            Place(w,ref b,priority==1?i:-1);
                    }
                    if(priority==1&&!blocked&&!inLane&&!b.Walk&&stalls.Count>0)b.Facing=p.Step!.Facing;
                    Insert(i);
                    if(priority==0){MarkPost(in b);p.Step=null;continue;}
                    var step=b.WalkStep=p.Step??=new();
                    step.CheckedPassage=null;
                    if(priority!=1||p.Target!=step.Target){step.KeepRight=false;step.GateWait=step.MineWait=step.Stopped=step.Delayed=step.YieldSteps=step.StreetTries=step.Detours=0;step.Bias=step.Missed=0;}
                    if(priority!=1||p.Act!=Work.Rest||b.Walk||p.HostingAssembly!=0||p.BusyField||p.Plan!=null||p.OnDuty||p.Until<=w.Tick+1||w.IsPossessed(p))step.ClearRoad=false;
                    // The gait follows each committed stride, including slow steps
                    // during a route hold and steps aside after a trip ends.
                    bool groundLeg=b.Walk&&p.OwnJourney&&p.Leg is {Flight:0};
                    if(groundLeg||step.ClearRoad||step.Passage!=null){
                        if(step.WalkedPixels is double walked&&step.Matches(p,w.Tick-1))
                            step.WalkedPixels=walked+step.StridePixels;
                        else step.WalkedPixels=groundLeg?LegDistance(p,p.Leg!,w.Tick)*CellSpan:0;
                    }else step.WalkedPixels=null;
                    if(b.Walk||priority!=1){step.Passage=null;step.CourtPauseUntil=0;}
                    clearRoad|=step.ClearRoad;
                    step.NextCell=b.NextCell;
                    step.Start=w.Tick;step.Site=p.Site;step.Target=p.Target;step.AnchorX=p.X;step.AnchorY=p.Y;
                    step.X=step.NextX=b.X;step.Y=step.NextY=b.Y;step.Wait=false;step.Recoiling=false;step.Facing=b.Facing;
                    if(inOrder)IndexLine(w,i);
                }
            }
            if(!inOrder)BeginLines();
            for(int i=0;i<count;i++){
                var work=links[i].Work;
                if(work!=FootWork.Full){
                    if(work>=FootWork.Walk){
                        mobile[mobileCount++]=i;
                        if(!inOrder&&work==FootWork.Line)IndexLine(w,i);
                    }else if(work==FootWork.Door)passageChecks[passageCount++]=i;
                    continue;
                }
                ref var b=ref people[i];
                if(b.Walk){
                    if(b.WalkStep==null)continue;
                    mobile[mobileCount++]=i;
                    if(!inOrder)IndexLine(w,i);
                }else if(b.WalkStep!=null&&(!b.Resting||!b.ClearLane)){
                    passageChecks[passageCount++]=i;
                }
                if(clearRoad&&b.WalkStep is {ClearRoad:true})sideSteps[sideCount++]=i;
            }
            if(w.WildFighters is {Count:>0} fighters&&HasPush(w.Tick,fighters))
            for(int i=0;i<count;i++){
                ref Body b=ref people[i];
                if(b.WalkStep is not {} step||
                   !fighters.TryGetValue(b.Id,out var f)||w.Tick-f.Struck is <0 or >=4||
                   f.PushX==0&&f.PushY==0)continue;
                double scale=(4-(w.Tick-f.Struck))*.1;
                for(int j=0;j<5;j++,scale*=.5){
                    if(!Try(w,i,f.PushX*scale,f.PushY*scale))continue;
                    step.NextX=b.X+b.DX;step.NextY=b.Y+b.DY;
                    step.Recoiling=MayWait=true;step.Wait=b.Walk;
                    break;
                }
            }
            bool batch=mobileCount>=1024&&Environment.ProcessorCount>=4;
            if(batch){
                // Materialize lazy collision grids once, before readers start.
                if(strideGround.Length!=passages.Length)strideGround=new HouseGrid?[passages.Length];
                for(int map=0;map<passages.Length;map++)strideGround[map]=w.Houses(map);
                strideGroundReady=true;
                if(intents.Length<count)intents=new Intent[people.Length];
                source=w;
                try{SimulationBlocks((mobileCount+sideCount+95)/96,PrepareIntents);}
                finally{source=null;}
            }
            for(int k=0;k<mobileCount;k++){
                int i=mobile[k];
                ref var body=ref people[i];
                var step=body.WalkStep!;
                if(!MayWait&&(body.Person.IdleFoot!=null||w.MountainApproach(body.Person)||w.MineApproachOnFoot(body.Person)))MayWait=true;
                if(step.Recoiling)continue;
                // The worker has checked the entire terrain segment. If no
                // neighbour could sweep into it, only the ordered reservation
                // and clock changes remain. A long prior stride reopens the
                // exact pairwise check on this map, never on another map.
                if(batch){
                    ref readonly var v=ref intents[i];
                    if(v.Prepared&&v.Allowed&&(body.SharedEntry||
                        v.Isolated&&sweep[body.Map] is {X:<=PeerMargin,Y:<=PeerMargin})){
                        step.Bias=v.Bias;
                        Accept(ref body,v.DX,v.DY);
                        CommitStride(ref body,step,v.Result);
                        continue;
                    }
                }
                // Sharing a gate removes pedestrian queues. A detour already
                // requested for a blocked path must still finish on terrain.
                if(people[i].SharedEntry&&(step.YieldSteps==0||!w.MountainApproach(people[i].Person))){step.YieldSteps=0;Steer(w,i,batch);}
                else if(step.YieldSteps>0){step.Wait=MayWait=true;StepAside(w,i);}
                else if(people[i].Line==0||!QueueStep(w,i))Steer(w,i,batch);
            }
            RefreshLines();indexedAt=w.Tick;
            ClearPassages(w);
            if(clearRoad&&(w.Tick+1)%Month!=0)for(int k=0;k<sideCount;k++){
                int i=sideSteps[k];if(people[i].WalkStep is {ClearRoad:true})StepAside(w,i,batch);
            }
        }
        // A hunt can last for months, a recoil for four ticks. Only scan
        // the population when there is a live impulse. Application stays
        // in walking order, including simultaneous impacts.
        static bool HasPush(long tick,SortedDictionary<int,WildFighter> fighters){
            foreach(var f in fighters.Values)
                if(tick-f.Struck is >=0 and <4&&(f.PushX!=0||f.PushY!=0))return true;
            return false;
        }
        // Predict closing trajectories using the unshifted route. For an
        // oncoming pair the two local right vectors point in opposite directions.
        double Lead(int i,double ux,double uy){
            ref Body b=ref people[i];
            double radius=Math.Clamp(11*b.Speed+64,76,270),best=double.MaxValue,bias=0;
            for(int row=Grid(b.Y-radius);row<=Grid(b.Y+radius);row++)
            for(int col=Grid(b.X-radius);col<=Grid(b.X+radius);col++)
            for(int j=heads[Bin(col,row,b.Map)]-1;j>=0;j=links[j].Next){
                ref Body q=ref people[j];
                // Distinct cells share buckets. Only predict from the actual
                // cell, regardless of table capacity before and after a save.
                if(j==i||b.Map!=q.Map||q.Column!=col||q.Row!=row)continue;
                double x=(q.Walk?q.AX:q.X)-b.AX,y=(q.Walk?q.AY:q.Y)-b.AY;
                double along=x*ux+y*uy;
                if(along< -32||along>radius)continue;
                double vx=b.VX-q.VX,vy=b.VY-q.VY;
                double approach=x*vx+y*vy,sq=vx*vx+vy*vy;
                // Near-parallel flow needs only a swept step. Tiny heading
                // differences must not send a whole queue weaving sideways.
                if(sq<Math.Max(.000001,b.Speed*b.Speed*.04)||approach<0&&along>0||b.Speed<.45&&approach>sq*50)continue;
                double t=approach/sq;
                if(t>best||t*b.Speed>radius||t<0&&along< -Math.Max(width,depth))continue;
                double nearX=x-vx*t,nearY=y-vy*t;
                if(Math.Abs(nearX)>width+3||Math.Abs(nearY)>depth+3)continue;
                double gap=nearY*ux-nearX*uy;
                double space=width*Math.Abs(uy)+depth*Math.Abs(ux)+3;
                if(Math.Abs(gap)>=space||t<0&&Math.Abs(b.Y-b.AY)+Math.Abs(b.X-b.AX)<1)continue;
                // Do not swerve after dismounting to pass someone beyond a
                // clear stopping point. Clear() still sweeps each real step.
                if(!q.Walk&&along>0){
                    double gx=b.Person.ToX-b.AX,gy=b.Person.ToY-b.AY;
                    if(Math.Abs(gx*uy-gy*ux)<.001&&along>gx*ux+gy*uy&&
                       (x>=width&&x-gx>=width||x<=-width&&x-gx<=-width||
                        y>=depth&&y-gy>=depth||y<=-depth&&y-gy<=-depth))continue;
                }
                bool meeting=q.VX*ux+q.VY*uy<-.25*q.Speed;
                double side=gap>3?-1:1;
                double offset=(side*space+gap)*(meeting?.53:1);
                double range=Math.Clamp((radius-along)/(radius*.55),0,1);
                bias=offset*range*range*(3-2*range);best=t;
            }
            return bias;
        }
        // The shoulders of two stationary neighbours can close a gap even
        // when neither stands on the centreline. Route around their outer
        // edge. Only the approaching walker may change their step.
        double AroundStanders(int i,double ux,double uy,double bias,double side){
            ref Body b=ref people[i];
            double radius=Math.Clamp(b.Speed*9+42,58,116);
            double span=BodyWidth*Math.Abs(uy)+BodyDepth*Math.Abs(ux)+3;
            double lo=0,hi=0,near=radius;
            for(int row=Grid(b.Y-radius);row<=Grid(b.Y+radius);row++)
            for(int col=Grid(b.X-radius);col<=Grid(b.X+radius);col++)
            for(int j=heads[Bin(col,row,b.Map)]-1;j>=0;j=links[j].Next){
                ref Body q=ref people[j];
                if(q.Walk||q.Map!=b.Map||q.Column!=col||q.Row!=row)continue;
                double x=q.X-b.AX,y=q.Y-b.AY;
                double along=x*ux+y*uy,across=y*ux-x*uy;
                if(along< -26||along>radius||Math.Abs(across)>span*1.65)continue;
                if(along>0&&along>(b.Person.ToX-b.AX)*ux+(b.Person.ToY-b.AY)*uy+1)continue;
                lo=Math.Min(lo,across-span);hi=Math.Max(hi,across+span);near=Math.Min(near,along);
            }
            if(lo>=-span||hi<=span)return bias;
            double sign=Math.Abs(side)>4?side:Math.Abs(hi+lo)<1?1:-hi-lo;
            return (sign<0?lo:hi)*Math.Clamp((radius-near)/(radius*.42),0,1);
        }
        // Sweep BOTH footprints with a shared time interval. Reserving the
        // starting foot of a not-yet-processed neighbour always leaves it a
        // safe option to stop. Endpoint checks alone would allow swaps.
        bool Clear(int i,double dx,double dy,bool separating=false){
            const double width=BodyWidth,depth=BodyDepth;
            ref Body b=ref people[i];
            if(b.SharedEntry)return true;
            double overlapChange=0;
            // Only committed moves on this map can enter the search box.
            // The exact pairwise sweep below remains the final test.
            ref var bound=ref sweep[b.Map];
            double ex=width+bound.X,ey=depth+bound.Y;
            int endX=Grid(b.X+Math.Max(0,dx)+ex),endY=Grid(b.Y+Math.Max(0,dy)+ey);
            int startX=Grid(b.X+Math.Min(0,dx)-ex);
            for(int row=Grid(b.Y+Math.Min(0,dy)-ey);row<=endY;row++)
            for(int col=startX;col<=endX;col++)
            for(int j=heads[Bin(col,row,b.Map)]-1;j>=0;j=links[j].Next){
                ref Body q=ref people[j];
                if(j==i||b.Map!=q.Map)continue;
                double x=b.X-q.X,y=b.Y-q.Y,vx=dx-q.DX,vy=dy-q.DY;
                if(Math.Abs(x)>=width+Math.Abs(vx)||Math.Abs(y)>=depth+Math.Abs(vy))continue;
                // If the step began inside an existing overlap, allow separation only.
                if(Math.Abs(x)<width&&Math.Abs(y)<depth){
                    if(separating){
                        overlapChange+=Math.Max(0,width-Math.Abs(x+vx))*Math.Max(0,depth-Math.Abs(y+vy))
                            -(width-Math.Abs(x))*(depth-Math.Abs(y));
                        continue;
                    }
                    if(x*vx>=0&&y*vy>=0&&(vx!=0||vy!=0))continue;
                }
                double a=0,z=1;
                if(HouseBase.Slab(x,vx,width,ref a,ref z)&&HouseBase.Slab(y,vy,depth,ref a,ref z))return false;
            }
            return !separating||overlapChange<-.05;
        }
        double maxStep; // Prior plan's full extent for combat vs pedestrian sweeps.
        struct SweepBounds{public double X,Y;}
        SweepBounds[] sweep=[];
        bool Try(World w,int i,double dx,double dy,bool separating=false){
            ref Body b=ref people[i];
            if(!Clear(i,dx,dy,separating)||!TerrainAllows(w,in b,dx,dy))return false;
            return Accept(ref b,dx,dy);
        }
        HouseGrid?[] strideGround=[];
        bool strideGroundReady;
        bool TerrainAllows(World w,in Body b,double dx,double dy){
            double x=b.X+dx,y=b.Y+dy;
            if(!w.Maps[b.Map].LandSegment(b.X,b.Y,x,y))return false;
            if(w.solidWolves[b.Map] is {Count:>0}&&!w.ClearOfWolves(b.Map,b.X,b.Y,x,y,w.PersonRadius(b.Person),separate:true))return false;
            if(w.IsGreatWild(b.Map)&&(!w.BossPassage(b.X,b.Y,x,y)||!w.HouseClear(b.Map,b.X,b.Y,x,y)))return false;
            if(!w.MountainBossPassage(b.Map,b.X,b.Y,x,y))return false;
            if(Math.Abs(x-b.AX-b.VX)+Math.Abs(y-b.AY-b.VY)+Math.Abs(b.X-b.AX)+Math.Abs(b.Y-b.AY)>.001)
                return (strideGroundReady?strideGround[b.Map]:w.Houses(b.Map))?.ClearStep(b.X,b.Y,x,y)??true;
            return true;
        }
        bool Accept(ref Body b,double dx,double dy){
            ref var bound=ref sweep[b.Map];
            bound.X=Math.Max(bound.X,Math.Abs(dx));bound.Y=Math.Max(bound.Y,Math.Abs(dy));
            maxStep=Math.Max(maxStep,Math.Max(bound.X,bound.Y));
            b.DX=dx;b.DY=dy;return true;
        }
        // At the end of a failed trip step out of the stream, checking every
        // segment just like a walker. The next decision starts at the new foot.
        (double X,double Y) SideDirection(int i){
            ref Body b=ref people[i];
            double fx=0,fy=0;
            int near=0;
            const int radius=96;
            for(int y=Grid(b.Y-radius);y<=Grid(b.Y+radius);y++)
            for(int x=Grid(b.X-radius);x<=Grid(b.X+radius);x++)
            for(int j=heads[Bin(x,y,b.Map)]-1;j>=0;j=links[j].Next){
                ref Body q=ref people[j];
                if(j==i||q.Map!=b.Map||q.Column!=x||q.Row!=y)continue;
                double dx=b.X-q.X,dy=(b.Y-q.Y)*1.5,r2=dx*dx+dy*dy;
                if(r2>=radius*radius)continue;
                near++;
                double gain=1/Math.Max(1,r2)-1.0/(radius*radius);
                fx+=dx*gain;fy+=dy*gain;
            }
            if(near<3)return default;
            double size=Math.Sqrt(fx*fx+fy*fy);
            if(size<.003)return default;
            return (fx*(1.6/size),fy*(1.2/size));
        }
        void StepAside(World w,int i,bool batch=false){
            ref Body b=ref people[i];
            var (fx,fy)=batch?(intents[i].DX,intents[i].DY):SideDirection(i);
            if(fx==0&&fy==0)return;
            if(!Nudge(w,i,fx,fy)&&!Nudge(w,i,fx,0)&&!Nudge(w,i,0,fy)&&
                !Nudge(w,i,.6*fx-.8*fy,.6*fy+.8*fx)&&!Nudge(w,i,.6*fx+.8*fy,.6*fy-.8*fx))return;
            var step=b.Person.Step!;
            step.NextX=b.X+b.DX;step.NextY=b.Y+b.DY;
            step.Facing=Motion.Direction(b.DX,b.DY,b.Facing);
            MayWait=true;
        }
        bool Nudge(World w,int i,double dx,double dy,bool separating=false){
            ref Body b=ref people[i];
            if(Math.Abs(dx)+Math.Abs(dy)<.01||BlocksLane(b.Map,b.X+dx,b.Y+dy)||BuildingSite(w,b.Map,b.X+dx,b.Y+dy))return false;
            return Try(w,i,dx,dy,separating);
        }
        // Read only starting positions, route velocities and terrain. An
        // earlier reservation can affect Clear(), never Lead() or the land.
        // Shoulder queues, combatants and alternate strides stay ordered.
        struct Intent {
            public double Bias,DX,DY;
            public bool Prepared,Allowed,Isolated;
            public StrideResult Result;
        }
        readonly record struct StrideResult(bool Stopped,bool Wait,bool Turn,Facing Facing);
        Intent[] intents=[];
        // The grid is frozen until all intents are ready. A body outside the
        // swept footprint enlarged by this margin cannot make contact unless
        // its committed stride exceeds the margin. This is a query size, not
        // a speed limit: recheck the live bound when accepting the intent.
        const double PeerMargin=12;
        bool IsolatedStride(int i,double dx,double dy){
            ref readonly var b=ref people[i];
            const double ex=BodyWidth+PeerMargin+.001,ey=BodyDepth+PeerMargin+.001;
            double left=b.X+Math.Min(0,dx)-ex,right=b.X+Math.Max(0,dx)+ex;
            double top=b.Y+Math.Min(0,dy)-ey,bottom=b.Y+Math.Max(0,dy)+ey;
            int x0=Grid(left),x1=Grid(right),y1=Grid(bottom);
            for(int y=Grid(top);y<=y1;y++)
            for(int x=x0;x<=x1;x++)
            for(int j=heads[Bin(x,y,b.Map)]-1;j>=0;j=links[j].Next){
                if(j==i)continue;
                ref readonly var q=ref people[j];
                if(q.Map==b.Map&&q.X>=left&&q.X<=right&&q.Y>=top&&q.Y<=bottom)return false;
            }
            return true;
        }
        void PrepareIntents(int block){
            var w=source!;
            int end=Math.Min(mobileCount+sideCount,(block+1)*96);
            for(int k=block*96;k<end;k++){
                if(k>=mobileCount){
                    int at=sideSteps[k-mobileCount];
                    (intents[at].DX,intents[at].DY)=SideDirection(at);
                    continue;
                }
                int i=mobile[k];
                ref var b=ref people[i];
                ref var v=ref intents[i];
                v.Prepared=false;
                if(b.Line!=0||b.Speed<.00001||b.WalkStep is not {Recoiling:false,YieldSteps:0} s||
                    SkipStride(w,in b,s)||w.IsGreatWild(b.Map))continue;
                v=Direction(w,i,s);
                v.Allowed=TerrainAllows(w,in b,v.DX,v.DY);
                v.Isolated=v.Allowed&&!b.SharedEntry&&IsolatedStride(i,v.DX,v.DY);
                v.Prepared=true;
            }
        }
        bool SkipStride(World w,in Body b,WalkingStep s)=>!b.SharedEntry&&count>=1200&&
            s.Stopped>=5&&s.Delayed>=5&&(w.Tick+b.Id)%3!=0;
        Intent Direction(World w,int i,WalkingStep step){
            ref readonly var b=ref people[i];
            double ux=b.VX/b.Speed,uy=b.VY/b.Speed;
            double ox=b.X-b.AX,oy=b.Y-b.AY;
            double side=oy*ux-ox*uy,behind=-ox*ux-oy*uy;
            // Stagger prediction by speed in a crowd. The swept
            // collision test still runs on every step, regardless of load.
            int mask=count<1200?0:b.Speed<.45?15:b.Speed<2?7:b.Speed<4?3:b.Speed<8?1:0;
            double aim=step.Bias;
            if(b.SharedEntry)aim=0;
            else if(((b.Id+w.Tick)&mask)==0||b.Key!=1){
                double lane=Lead(i,ux,uy);
                aim=lane==0?0:AroundStanders(i,ux,uy,lane,side);
            }
            double cap=Math.Min(6,b.Speed*.62);
            double lateral=Math.Clamp((aim-side)*.46,-cap,cap);
            if(Math.Abs(aim-side)<Math.Min(cap,1))lateral=aim-side;
            double forward=Math.Clamp(b.Speed+behind,0,b.Speed*1.1);
            double dx=ux*forward-uy*lateral,dy=uy*forward+ux*lateral;
            if(aim==0&&Math.Abs(ox)+Math.Abs(oy)<.0001){dx=b.VX;dy=b.VY;}
            return new(){Bias=aim,DX=dx,DY=dy,Result=AssessStride(w,in b,dx,dy,ux,uy,behind)};
        }
        // The wait threshold, arrival exception and heading depend only
        // on this walker. Evaluate them with the proposed stride. A rejected
        // proposal is discarded, including its heading and wait decision.
        static StrideResult AssessStride(World w,in Body b,double dx,double dy,double ux,double uy,double behind){
            double along=dx*ux+dy*uy;
            bool wait=behind+b.Speed-along>b.Speed*.62;
            if(wait){
                var p=b.Person;
                double gx=p.ToX-(b.X+dx),gy=p.ToY-(b.Y+dy);
                if(gx*gx+gy*gy<34*34&&p.Until<=w.Tick+Math.Max(1,Math.Ceiling(34/b.Speed)))wait=false;
            }
            return new(along<b.Speed*.15,wait,along>0,along>0?Motion.Direction(dx,dy,b.Facing):default);
        }
        void Steer(World w,int i,bool batch){
            ref var b=ref people[i];var p=b.Person;var step=b.WalkStep!;
            if(b.Speed<.00001)return;
            if(SkipStride(w,in b,step)){
                step.Wait=MayWait=true;step.Delayed++;step.Missed+=b.Speed;step.Stopped++;
                return;
            }
            var v=batch&&intents[i].Prepared?intents[i]:Direction(w,i,step);
            double aim=step.Bias=v.Bias,dx=v.DX,dy=v.DY;
            if(!(v.Prepared?v.Allowed&&Clear(i,dx,dy)&&Accept(ref b,dx,dy):Try(w,i,dx,dy))){
                double ux=b.VX/b.Speed,uy=b.VY/b.Speed;
                double ox=b.X-b.AX,oy=b.Y-b.AY;
                double side=oy*ux-ox*uy,behind=-ox*ux-oy*uy;
                double cap=Math.Min(6,b.Speed*.62);
                if(step.Stopped>=4&&aim==0){
                    // Choose one shoulder for a few strides rather than alternating
                    // sides at the same obstructed corner.
                    double direction=Math.Abs(side)>1?Math.Sign(side):(p.Id&1)==0?1:-1;
                    double skirt=direction*Math.Min(b.Speed*.85,6);
                    dx=b.VX*.12-uy*skirt;dy=b.VY*.12+ux*skirt;
                }
                // Try a narrower stride before yielding. If a bank blocks the
                // customary side, step around the other shoulder.
                double sign=aim<0||aim==0&&side<0?-1:1;
                double bend=sign*cap;
                if((count>=1200&&dx==b.VX&&dy==b.VY||!Try(w,i,b.VX,b.VY))&&!Try(w,i,dx*.5,dy*.5)&&
                   !Try(w,i,b.VX*.38-uy*bend,b.VY*.38+ux*bend)&&
                   !Try(w,i,b.VX*.38+uy*bend,b.VY*.38-ux*bend)&&
                   !Try(w,i,-uy*bend,ux*bend)&&Math.Abs(side)<cap)
                    Try(w,i,uy*bend,-ux*bend);
                v.Result=AssessStride(w,in b,b.DX,b.DY,ux,uy,behind);
            }
            CommitStride(ref b,step,v.Result);
        }
        void CommitStride(ref Body b,WalkingStep step,StrideResult result){
            step.NextX=b.X+b.DX;step.NextY=b.Y+b.DY;
            step.Stopped=result.Stopped?step.Stopped+1:0;
            step.Wait=result.Wait;
            if(step.Wait){MayWait=true;step.Delayed++;step.Missed+=b.Speed;}
            else {step.Delayed=Math.Max(0,step.Delayed-2);step.Missed=Math.Max(0,step.Missed-2*b.Speed);}
            if(result.Turn)step.Facing=result.Facing;
        }
    }
}
