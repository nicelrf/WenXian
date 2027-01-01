using System.Numerics;

namespace WenXian.Sim;

public sealed partial class Actor {
    // Only the simulation owner changes actor activity. The index holds no
    // authoritative game state. A setter can wake an earlier slot immediately
    // during the reverse deadline pass.
    internal sealed class ActivityWatch {
        public long[] Due=[];
        public bool[] CheckStamina=[];
        public (long At,double Value)[] Stamina=[];
        public TrailPoint[] Trail=[];
        public ulong[] Dirty=[],MineTrips=[],Mountain=[];
        // An independent mark survives SyncActivity consuming a dirty row
        // between two construction decisions in the same settlement.
        public ulong[]? PlotEdits;
        public readonly HashSet<Actor> Builders=[];
    }
    // Exact, unsteered endpoint of a ground trail, distinct from the
    // crowd-adjusted foot. Valid only for the next tick of the same leg.
    internal struct TrailPoint {
        public long At;
        public double X,Y,Exit;
        public int NextCell,Width,Height;
        public int Cursor,Count,Land,Revision;
        public bool Plain;
    }
    internal ActivityWatch? Activity;
    internal int ActivitySlot;
    void ChangedPlot(){
        if(Activity?.PlotEdits is {} edits)edits[ActivitySlot>>6]|=1UL<<ActivitySlot;
    }
    void Wake(){
        if(Activity is not {} w)return;
        w.Due[ActivitySlot]=w.Trail[ActivitySlot].At=0;
        if(w.PlotEdits is {} edits)edits[ActivitySlot>>6]|=1UL<<ActivitySlot;
    }
    void ChangedActivity(){
        if(Activity is not {} w)return;
        w.Due[ActivitySlot]=w.Trail[ActivitySlot].At=0;
        w.Dirty[ActivitySlot>>6]|=1UL<<ActivitySlot;
        if(w.PlotEdits is {} edits)edits[ActivitySlot>>6]|=1UL<<ActivitySlot;
    }
    internal long NextService(long tick,out bool checkStamina){
        // An unfatigued stroll has nothing to spend or recover. A new
        // journey, flight, encounter or positive fatigue wakes this slot.
        checkStamina=Fatigue>0||Leg!=null&&(Encounter!=null||Water!=null||!OwnJourney||
            Leg is not {Style:Gait.Stroll,Flight:0,Water:null});
        if(Moment.Lead==Id||ToolSpent>0||EscapeSpent>0||Pilot!=null||Furnace!=null||
            ProduceWork!=null||Studies!=null||Manuals!=null)return 0;
        if(checkStamina&&(Encounter!=null||Water!=null||Leg is {Flight:>0} or {Water:not null}))return 0;
        long due=Math.Min(Until,End);
        return NaturalEnd>tick?Math.Min(NaturalEnd,due):due;
    }
}

public sealed partial class World {
    // Reuse the same position/membership facts for sight, neighbours, route
    // costs and walking. The segment itself remains live, including changes
    // made by decisions earlier in the same tick.
    struct ActivityRow {
        public Actor Person;
        public WalkingStep? Step;
        public double X,Y;
        public long End;
        public int Site,Map,Id,Target,Radius,CheckedCell;
        public Facing Facing;
        public Work Action;
        public bool Moving,Child,Local,CaveGuest,Special,NeedsRescue,Building,Escorted,Ground,FieldStep;
        public readonly bool GroundFoot(long tick,out Motion foot){
            if(!Special&&Step is {} s&&s.Site==Site&&s.Target==Target&&s.AnchorX==X&&s.AnchorY==Y){
                if(s.Start==tick-1){foot=new(s.NextX,s.NextY,s.Facing,false,s.NextCell);return true;}
                if(s.Start==tick){foot=new(s.X,s.Y,s.Facing,false,s.NextCell);return true;}
            }
            foot=default;return false;
        }
        // Between HoldWalkers and the next plan, an unmodified foot is
        // exactly at its previous segment endpoint (MotionAt at fraction 1).
        public readonly int FootCell(World w)=>FootCell(w,out _);
        public readonly int FootCell(World w,out bool fromStep){
            if(!Special&&Step is {} s&&s.Start==w.Tick-1&&s.Site==Site&&s.Target==Target&&
                s.AnchorX==X&&s.AnchorY==Y){
                fromStep=true;
                return w.Maps[Map].CellAt(s.NextX,s.NextY);
            }
            fromStep=false;
            return w.ActualCell(Person);
        }
        public void Read(World w,Actor p){
            FieldStep=false;
            End=p.End;CheckedCell=-2;Person=p;Step=p.Step;Site=p.Site;Map=w.Area[Site];Id=p.Id;
            Moving=p.Moving;Child=p.Child;
            bool atRest=!Moving&&!p.BusyField;
            Local=atRest&&!Child;CaveGuest=atRest&&p.Rank==0;
            X=p.X;Y=p.Y;Target=p.Target;Facing=p.Facing;Action=p.Act;Radius=w.Sense(p);
            Escorted=p.Guardian!=0;
            Ground=Moving&&p.AirStep<0&&p.Leg is {Flight:0}&&p.Route is {FromFoot:false};
            NeedsRescue=p.Stranded||p.Trapped||p.Water!=null||p.Rescue!=null;
            Building=p.BuildingUntil>0;
            Special=Escorted||p.Pilot!=null||p.InRealm||p.InMine>=0||p.Water!=null||
                p.Rescue!=null||p.Rescuing!=0||p.CrossingId!=0||p.Encounter!=null||
                p.Act==Work.Construct||p.QueueMine>=0||p.Unloading!=null||p.MineExitedAt>=w.Tick;
        }
    }
    // SavedHistory has already packed the feet in population order.
    // Build only derived indices while the loaded world is still private.
    internal void PrepareLoadedTraffic(){
        if(!Wild||People.Count<2048)return;
        MapOres(0);
        for(int map=0;map<Maps.Length;map++){
            var passages=Passages(map);
            if(passages.Homes.Count!=0||Sects.Values.Any(s=>Area[s.Site]==map))Houses(map);
        }
        foreach(var p in People){
            int map=Area[p.Site];
            if(p.Moving)Maps[map].LandSize(Cell(p.Site));
            if(!p.Child&&!IsGreatWild(map)&&C("mineWill")>0)Maps[map].PrepareRidges();
        }
        // Reindex restored local membership before all travel and field
        // records were read. Prime its incremental form now, without
        // choosing an action or planning a step on behalf of the next tick.
        SyncActivity();
        Groups(prepared:true);
        walking.Reserve(rowCount);
    }
    readonly Actor.ActivityWatch activity=new();
    // Only a crossing or a guardian can put an actor on a different map
    // from their address. Keep both in the set until the live map test.
    void IndexMountain(int slot){
        ref readonly var r=ref rows[slot];
        ref ulong word=ref activity.Mountain[slot>>6];
        if(r.Map==Maps.Length-1||r.Escorted||r.Person.CrossingId!=0)word|=1UL<<slot;
        else word&=~(1UL<<slot);
    }
    ActivityRow[] rows=[];
    // Bounded direct lookup for the common case of a sighting of another
    // living actor. An old ID can share a slot with a newer ID. The caller
    // always checks the permanent ID and falls back to the full index.
    int[] recentSlots=[];
    int rowCount=-1,rowSeq;
    int removedSlot=-1;
    void RemovePerson(Actor p){
        // Until the next sync, setters still mark the pre-removal slots.
        // A second removal or any birth takes the ordinary rebuild path.
        int i=p.ActivitySlot;
        if(p.Activity==activity&&(uint)i<(uint)People.Count&&People[i]==p){
            bool single=rowCount==People.Count&&rowSeq==Seq&&rows[i].Person==p;
            People.RemoveAt(i);
            removedSlot=single?i:-1;
        }else{
            People.Remove(p);
            removedSlot=-1;
        }
        p.Activity=null;
        p.PeerTracker=null;
    }
    static void DropBit(ulong[] words,int slot,int size){
        int first=slot>>6,last=(size-1)>>6;
        ulong low=(1UL<<slot)-1;
        ulong keep=words[first]&low;
        for(int j=first;j<=last;j++)
            words[j]=(words[j]>>1)|(j<last?words[j+1]<<63:0);
        words[first]=(words[first]&~low)|keep;
    }
    void DropRow(int slot,int n){
        // Only one index was removed. Keep the exact wake times and pending
        // edits of every survivor. Forecast samples are addressed by slot.
        int length=n-slot;
        void Drop<T>(T[] a){
            Array.Copy(a,slot+1,a,slot,length);
            a[n]=default!;
        }
        activity.Builders.Remove(rows[slot].Person);
        if(rows[slot].CaveGuest)RemoveGuest(rows[slot].Site);
        Drop(rows);Drop(activity.Due);Drop(activity.Stamina);Drop(activity.CheckStamina);
        DropBit(activity.Dirty,slot,n+1);
        DropBit(activity.MineTrips,slot,n+1);
        DropBit(activity.Mountain,slot,n+1);
        Array.Clear(activity.Trail,slot,length+1);
        for(int i=slot;i<n;i++){
            var p=rows[i].Person;
            p.ActivitySlot=p.PeerSlot=i;
            recentSlots[rows[i].Id&(recentSlots.Length-1)]=i;
        }
        // Endpoints, plot blockers and local seating also use dense slots.
        fieldEndpoints=holdPrepared=false;
        activity.PlotEdits=null;
        localCount=-1;
        rowCount=n;
    }
    // The reader only runs after the timeline has yielded. Do not sync or
    // consume dirty bits from a view. A new step, changed activity, interior
    // or any special placement falls back to the live actor.
    internal WalkingStep? CommittedFoot(int slot,out int map,out bool local){
        map=-1;local=false;
        if(rowCount!=People.Count||rowSeq!=Seq||(activity.Dirty[slot>>6]&(1UL<<slot))!=0)return null;
        ref readonly var r=ref rows[slot];
        if(r.Special||r.Building||r.Person!=People[slot]||r.Id==PossessedId||
           r.Step is not {} s||s.Start!=Tick||s.Site!=r.Site||s.Target!=r.Target||
           s.AnchorX!=r.X||s.AnchorY!=r.Y||!r.Moving&&MayUseLodging(r.Site,r.Id,r.Action))return null;
        map=r.Map;local=!r.Moving;
        return s;
    }
    internal WalkingStep? FrameStep(int id,int map){
        if(rowCount==People.Count&&rowSeq==Seq&&rowCount>0){
            int i=recentSlots[id&(recentSlots.Length-1)];
            if(i<rowCount&&(activity.Dirty[i>>6]&(1UL<<i))==0){
                ref readonly var r=ref rows[i];
                if(r.Id==id&&!r.Special){
                    return r.Map==map&&r.Step is {} s&&s.Start==Tick&&s.Site==r.Site&&
                        s.Target==r.Target&&s.AnchorX==r.X&&s.AnchorY==r.Y?s:null;
                }
            }
        }
        return Get(id) is {Step:{} step} p&&step.Matches(p,Tick)&&Area[step.Site]==map?step:null;
    }
    void SyncActivity(){
        int n=People.Count;
        if(removedSlot>=0){
            if(n>=2048&&rowCount==n+1&&rowSeq==Seq)DropRow(removedSlot,n);
            removedSlot=-1;
        }
        if(rowCount!=n||rowSeq!=Seq){
            activity.PlotEdits=null;
            // A birth appends one new ID. If more IDs were allocated than
            // rows added, a removal may have shifted every later slot.
            int first=rowCount>=0&&n>rowCount&&n<=rows.Length&&n-rowCount==Seq-rowSeq?rowCount:0;
            holdPrepared=false;
            rowCount=n;rowSeq=Seq;localCount=-1;
            int size=(n+255)&~255;
            if(rows.Length<size){
                rows=new ActivityRow[size];
                recentSlots=new int[BitOperations.RoundUpToPowerOf2((uint)size*2)];
                activity.CheckStamina=new bool[size];activity.Stamina=new (long,double)[size];
                activity.Trail=new Actor.TrailPoint[size];
                activity.Due=new long[size];activity.Dirty=new ulong[size>>6];
                activity.MineTrips=new ulong[size>>6];
                activity.Mountain=new ulong[size>>6];
            }else if(first==0){
                Array.Clear(rows);Array.Clear(activity.Due);Array.Clear(activity.Stamina);
                Array.Clear(activity.Trail);Array.Clear(activity.Dirty);Array.Clear(activity.MineTrips);
                Array.Clear(activity.Mountain);
            }
            if(first==0){activity.Builders.Clear();guestCounts.Clear();}
            for(int i=first;i<n;i++){
                var p=People[i];p.Activity=activity;p.ActivitySlot=i;peerColumns.Track(p,i);
                recentSlots[p.Id&(recentSlots.Length-1)]=i;
                if(p.BuildingUntil>0)activity.Builders.Add(p);
                if(p.TaskMine>=0)activity.MineTrips[i>>6]|=1UL<<i;
                rows[i].Read(this,p);
                IndexMountain(i);
                if(rows[i].CaveGuest)AddGuest(rows[i].Site);
            }
            if(first==0)return;
        }
        var dirty=activity.Dirty;
        for(int j=0;j<dirty.Length;j++){
            ulong bits=dirty[j];
            if(bits==0)continue;
            // A street detour can request a nested path search during
            // HoldWalkers. Preserve the affected slots before consuming
            // their dirty bits, without discarding all other exclusions.
            if(holdPrepared)holdChecks[j]|=bits;
            dirty[j]=0;
            do{
                int i=(j<<6)+BitOperations.TrailingZeroCount(bits);
                if(i<n){
                    ref var row=ref rows[i];
                    int prior=row.Local?row.Site:-1;
                    int guest=row.CaveGuest?row.Site:-1;
                    row.Read(this,People[i]);
                    IndexMountain(i);
                    if(guest!=(row.CaveGuest?row.Site:-1)){
                        if(guest>=0)RemoveGuest(guest);
                        if(row.CaveGuest)AddGuest(row.Site);
                    }
                    if(prior!=(row.Local?row.Site:-1))LocalEdited(i);
                }
                bits&=bits-1;
            }while(bits!=0);
        }
    }
}
