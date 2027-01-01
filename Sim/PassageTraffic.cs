namespace WenXian.Sim;

// A short walk can interrupt a wait without cancelling a reservation,
// a mine shift or an appointment. Save the actual next turn with the foot.
public sealed class PassageWalk {
    public int Turn=-1,Stalled,Extra;
    public int[]? Path;
    public int Remaining;
    public long Retry;
    internal PassageWalk Copy()=>(PassageWalk)MemberwiseClone();
}

public sealed partial class World {
    bool BoundToPost(Actor p)=>p.QueueMine>=0||p.Party!=null||p.Plan!=null||p.OnDuty||
        p.MeetWaiting||p.MeetWatching||p.RescueBank>=0||p.BuildingUntil>0||OutdoorPost(p)||
        p.TaskMine>=0&&Mines.GetValueOrDefault(p.TaskMine)?.Mouth==p.Site;

    void CommitPassageStep(Actor p,WalkingStep step){
        int map=Area[p.Site];var m=Maps[map];
        int cell=m.CellAt(step.NextX,step.NextY);
        if(!m.Land(cell))return;
        // Keep the logical address for a gate rendezvous or a guard post.
        // Free walkers acquire the address of their actual stopping place.
        if(!InPassage(map,step.NextX,step.NextY)&&!BoundToPost(p)){
            p.Site=Locate(map,cell);
            // A plea names the spot where the injured person stopped. Once
            // they have moved away the old instruction can no longer be used.
            if(p.Mind.Request is {} request&&request.Site!=p.Site)Dismiss(p,false);
            if(!p.Settled)p.Home=WildHome(p);
        }
        p.X=p.FromX=p.ToX=step.NextX;p.Y=p.FromY=p.ToY=step.NextY;
        p.Facing=step.Facing;
        KeepFoot(p);
        if(p.Wards!=null)Accompany(p,false);
    }

    sealed partial class FootTraffic {
        PassageGrid[] passages=[];
        readonly HashSet<int> exitSeen=[];
        readonly List<(int Cell,int Parent)> exitSearch=[];
        bool NeedsRoom(int i){
            ref var b=ref people[i];
            const double r=2*CellSpan;
            for(int row=Grid(b.Y-r*.5);row<=Grid(b.Y+r*.5);row++)
            for(int col=Grid(b.X-r);col<=Grid(b.X+r);col++)
            for(int j=heads[Bin(col,row,b.Map)]-1;j>=0;j=links[j].Next){
                ref var q=ref people[j];
                if(j==i||q.Map!=b.Map||q.Column!=col||q.Row!=row)continue;
                double dx=q.X-b.X,dy=2*(q.Y-b.Y);
                if(dx*dx+dy*dy<=r*r)return true;
            }
            return false;
        }

        // First try a clear straight line. Look in every direction before
        // settling for a longer walk. A stable per-person offset splits crowds.
        int PassageTurn(World w,int i,PassageWalk walk,bool detour){
            ref var b=ref people[i];
            int extra=walk.Extra;
            walk.Path=null;walk.Remaining=0;
            int map=b.Map;var m=w.Maps[map];var grid=passages[map];
            double x=b.X,y=b.Y;var p=b.Person;
            bool Open(double ax,double ay,double bx,double by){
                if(detour){
                    if(ax==x&&ay==y){
                        if(!Clear(i,bx-x,by-y))return false;
                    }else if(!Free(map,bx,by,bodyOnly:true))return false;
                }
                return m.LandSegment(ax,ay,bx,by)&&w.GroundClear(map,ax,ay,bx,by)&&!w.ArrayWall(map,ax,ay,bx,by,p);
            }
            bool Done(double px,double py)=>!grid.Contains(px,py,extra)&&Free(map,px,py,bodyOnly:true);
            int turn=(int)(IdentityRoll(w.Seed,p.Id,unchecked((int)(w.Tick/16)))&15);
            {
                int blocked=0;
                for(int r=1;r<=grid.Version.Radius+5&&blocked!=65535;r++){
                    for(int k=0;k<16;k++){
                        if((blocked&(1<<k))!=0)continue;
                        var (dy,dx)=exitAxes[(turn+k)&15];
                        int cell=m.CellAt(x+dx*r,y+dy*r);
                        if(!m.Land(cell)){blocked|=1<<k;continue;}
                        var at=m.Point(cell);
                        if(Done(at.X,at.Y)&&Open(x,y,at.X,at.Y))return cell;
                    }
                }
            }

            // A wall can hide every clear spot. Search the connected ground,
            // including short visible links from a foot between grid centres.
            int start=m.CellAt(x,y);
            exitSeen.Clear();exitSearch.Clear();
            foreach(var (first,last) in TerrainBrush.Rows(m,start,2))
            for(int cell=first;cell<=last;cell++){
                if(!m.Land(cell))continue;
                var at=m.Point(cell);
                if(!Open(x,y,at.X,at.Y))continue;
                exitSeen.Add(cell);exitSearch.Add((cell,-1));
            }
            int fallback=-1;
            for(int head=0;head<exitSearch.Count&&head<4096;head++){
                int cell=exitSearch[head].Cell;
                var at=m.Point(cell);
                if(!detour&&extra==0&&m.DistanceSquared(start,cell)>1&&
                    Free(map,at.X,at.Y,bodyOnly:true))fallback=head;
                if(Done(at.X,at.Y)){
                    int j=head;
                    List<int>? path=null;
                    while(exitSearch[j].Parent>=0&&!Open(x,y,at.X,at.Y)){
                        (path??=[]).Add(exitSearch[j].Cell);
                        j=exitSearch[j].Parent;at=m.Point(exitSearch[j].Cell);
                    }
                    // Remember the far side of a bend. Picking a new exit at
                    // the bend can send walkers back the way they just came.
                    walk.Path=path?.ToArray();walk.Remaining=path?.Count??0;
                    return exitSearch[j].Cell;
                }
                for(int d=0;d<8;d++){
                    int next=m.Step(cell,(d+turn)&7);
                    if(!m.Land(next)||exitSeen.Contains(next))continue;
                    var to=m.Point(next);
                    if(!Open(at.X,at.Y,to.X,to.Y))continue;
                    exitSeen.Add(next);exitSearch.Add((next,head));
                }
            }
            // A small island may have no land beyond the radius. Keep
            // walking on reachable ground until an exit opens.
            if(fallback<0)return -1;
            while(exitSearch[fallback].Parent>=0)fallback=exitSearch[fallback].Parent;
            return exitSearch[fallback].Cell;
        }
        static readonly (double Y,double X)[] exitAxes=Enumerable.Range(0,16).Select(i=>{
            var (y,x)=Math.SinCos(i*Math.PI/8);
            return (y*CellSpan*.5,x*CellSpan);
        }).ToArray();

        void ClearPassages(World w){
            for(int visit=0;visit<passageCount;visit++){
                int i=passageChecks[visit];
                ref var b=ref people[i];
                if(b.Resting&&b.Person.QueueMine<0&&b.WalkStep is {Recoiling:false} idle&&idle.CheckedPassage==passages[b.Map])continue;
                if(b.Walk||b.WalkStep is not {} step||step.Recoiling||b.Person.Guardian!=0)continue;
                var p=b.Person;
                // The next decision registers an actual arrival. Don't push
                // a miner off the threshold in the intervening tick.
                if(p.QueueMine>=0||p.TaskMine>=0&&p.Act==Work.Rest&&p.Until==w.Tick+1&&
                   w.Mines.GetValueOrDefault(p.TaskMine)?.Mouth==p.Site)continue;
                bool inside=passages[b.Map].Contains(b.X,b.Y);
                if(!inside&&(step.Passage is not {Extra:>0} prior||
                    prior.Turn<0&&prior.Remaining==0||prior.Stalled>=6||p.Act!=Work.Rest||
                    !passages[b.Map].Contains(b.X,b.Y,prior.Extra))){
                    if(b.Resting){
                        passages[b.Map].Remember(step,b.X,b.Y);step.CheckedSharing=b.SharedEntry;
                        step.CheckedAction=p.Act;
                    }
                    step.CourtPauseUntil=0;
                    step.Passage=null;
                    continue;
                }
                step.ClearRoad=false;
                if(p.Act==Work.Rest&&!p.BusyField&&w.HoldingObjective(p,b.Map,b.X,b.Y)){
                    step.Passage=null;
                    step.CourtPauseUntil=0;
                    continue;
                }
                if(p.Act==Work.Rest&&!p.BusyField&&w.CanPauseAtCourt(p,checkNeighbours:b.SharedEntry)&&!NeedsRoom(i)){
                    if(step.CourtPauseUntil==0)step.CourtPauseUntil=w.Tick+Month;
                    continue;
                }
                if(p.BuildingUntil>0){
                    w.ReturnCaveFee(p);
                    w.Halt(p,"地基位于通行区域，停工退还百枚灵石");
                }
                if(p.Act is Work.Meditate or Work.Talk or Work.Teach or Work.Learn){
                    long until=p.Until;
                    if(w.IsPossessed(p))w.ControlIdle(p);
                    else w.Halt(p,"让开通路，往外走");
                    p.Until=Math.Max(until,p.Until);
                }
                if(p.ProduceWork!=null)w.StopProduce(p,"通路内不可停留，停止采制");
                if(p.Furnace!=null)w.AbandonFire(p);
                if(step.Passage==null){
                    // Spread the front rows past the boundary. A line of
                    // stationary feet on the rim would seal a narrow valley.
                    step.Passage=new(){Extra=b.SharedEntry||NeedsRoom(i)?1+p.Id%4:0};
                    if(p.Wards!=null)foreach(var child in p.Wards)w.EndPastime(child);
                }
                var walk=step.Passage;
                MayWait=true;
                if(w.Tick<walk.Retry)continue;
                var m=w.Maps[b.Map];
                if(walk.Turn<0&&walk.Remaining>0)walk.Turn=walk.Path![--walk.Remaining];
                if(!m.Land(walk.Turn)||walk.Stalled>=6){
                    bool blocked=walk.Stalled>=6;
                    walk.Stalled=0;
                    walk.Turn=PassageTurn(w,i,walk,blocked);
                    if(walk.Turn<0&&blocked)walk.Turn=PassageTurn(w,i,walk,false);
                    if(walk.Turn<0&&walk.Extra>0){
                        walk.Extra=0;walk.Turn=PassageTurn(w,i,walk,false);
                    }
                    if(walk.Turn<0){
                        // A sealed island or a temporary enclosure has no
                        // valid exit. Never snap through a wall or across water.
                        walk.Retry=w.Tick+TickRate;
                        continue;
                    }
                }
                var aim=m.Point(walk.Turn);
                double dx=aim.X-b.X,dy=2*(aim.Y-b.Y);
                double gap=Math.Sqrt(dx*dx+dy*dy);
                if(gap<.02){walk.Turn=-1;continue;}
                double pace=Math.Min(gap,Math.Min(12,w.WalkingPace(p)*CellSpan/TickRate));
                bool overlap=OverlapsAtRest(i);
                bool moved=false;
                int sign=(p.Id&1)==0?1:-1;
                ReadOnlySpan<int> turns=[0,1,-1,2,-2,3,-3,4,-4,5,-5,6,-6,7,-7,8];
                foreach(int turn in turns){
                    var (sin,cos)=exitAxes[(turn*sign)&15];
                    double vx=(dx*cos-dy*2*sin)*pace/(gap*CellSpan);
                    double vy=(dy*cos*.5+dx*sin)*pace/(gap*CellSpan);
                    if(!inside&&passages[b.Map].Contains(b.X+vx,b.Y+vy))continue;
                    if(w.ArrayWall(b.Map,b.X,b.Y,b.X+vx,b.Y+vy,p)||!Nudge(w,i,vx,vy,overlap))continue;
                    step.NextX=b.X+b.DX;step.NextY=b.Y+b.DY;
                    step.Facing=Motion.Direction(b.DX,b.DY,b.Facing);
                    step.WalkedPixels??=0;
                    // Only the physical step consumes care or seclusion time.
                    // A failed exit search must not keep moving the end date.
                    if(p.Act is Work.Heal or Work.Retreat or Work.Calm)p.Until++;
                    MayWait=moved=true;
                    if(turn==0&&pace==gap)walk.Turn=-1;
                    if(turn!=0)walk.Stalled++;
                    break;
                }
                if(!moved)walk.Stalled++;
            }
        }
    }
}
