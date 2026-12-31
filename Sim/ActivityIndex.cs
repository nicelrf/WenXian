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
        public ulong[] Dirty=[];
    }
    internal ActivityWatch? Activity;
    internal int ActivitySlot;
    void Wake(){
        if(Activity is {} w)w.Due[ActivitySlot]=0;
    }
    void ChangedActivity(){
        if(Activity is not {} w)return;
        w.Due[ActivitySlot]=0;
        w.Dirty[ActivitySlot>>6]|=1UL<<ActivitySlot;
    }
    internal long NextService(long tick,out bool checkStamina){
        checkStamina=Leg!=null||Fatigue>0;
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
        public bool Moving,Child,Local,Special,NeedsRescue,Building,Escorted,Ground;
        // Between HoldWalkers and the next plan, an unmodified foot is
        // exactly at its previous segment endpoint (MotionAt at fraction 1).
        public readonly int FootCell(World w){
            if(!Special&&Step is {} s&&s.Start==w.Tick-1&&s.Site==Site&&s.Target==Target&&
                s.AnchorX==X&&s.AnchorY==Y)return w.Maps[Map].CellAt(s.NextX,s.NextY);
            return w.ActualCell(Person);
        }
        public void Read(World w,Actor p){
            End=p.End;CheckedCell=-2;Person=p;Step=p.Step;Site=p.Site;Map=w.Area[Site];Id=p.Id;
            Moving=p.Moving;Child=p.Child;Local=!Moving&&!Child&&!p.BusyField;
            X=p.X;Y=p.Y;Target=p.Target;Facing=p.Facing;Radius=w.Sense(p);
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
        for(int map=0;map<Maps.Length;map++)Passages(map);
        foreach(var p in People){
            int map=Area[p.Site];
            if(p.Moving)Maps[map].LandSize(Cell(p.Site));
            if(!p.Child&&!IsGreatWild(map)&&C("mineWill")>0)Maps[map].PrepareRidges();
        }
    }
    readonly Actor.ActivityWatch activity=new();
    ActivityRow[] rows=[];
    int rowCount=-1,rowSeq;
    void SyncActivity(){
        // A nested path search may consume Dirty during the ordered hold pass.
        // From then on recheck every remaining foot against the refreshed rows.
        holdPrepared=false;
        int n=People.Count;
        if(rowCount!=n||rowSeq!=Seq){
            rowCount=n;rowSeq=Seq;localCount=-1;
            int size=(n+255)&~255;
            if(rows.Length<size){
                rows=new ActivityRow[size];
                activity.CheckStamina=new bool[size];activity.Stamina=new (long,double)[size];
                activity.Due=new long[size];activity.Dirty=new ulong[size>>6];
            }else{
                Array.Clear(rows);Array.Clear(activity.Due);Array.Clear(activity.Stamina);Array.Clear(activity.Dirty);
            }
            for(int i=0;i<n;i++){
                var p=People[i];p.Activity=activity;p.ActivitySlot=i;peerColumns.Track(p,i);
                rows[i].Read(this,p);
            }
            return;
        }
        var dirty=activity.Dirty;
        for(int j=0;j<dirty.Length;j++){
            ulong bits=dirty[j];
            if(bits==0)continue;
            dirty[j]=0;
            do{
                int i=(j<<6)+BitOperations.TrailingZeroCount(bits);
                if(i<n){
                    ref var row=ref rows[i];
                    int prior=row.Local?row.Site:-1;
                    row.Read(this,People[i]);
                    if(prior!=(row.Local?row.Site:-1))LocalEdited(i);
                }
                bits&=bits-1;
            }while(bits!=0);
        }
    }
}
