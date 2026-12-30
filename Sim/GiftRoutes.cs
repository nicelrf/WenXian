namespace WenXian.Sim;

public sealed partial class World {
    sealed partial class FootTraffic {
        readonly PriorityQueue<int,int> giftFrontier=new();
        // Start at the actual foot. A free destination cell alone does not
        // mean the segment to its centre is clear. Test each edge against
        // the same previous-tick bodies that walkers normally sweep.
        public int[]? GiftDetour(World w,Actor p,int map,ReadOnlySpan<int> joins,double x,double y,int attempt,out int offset){
            var m=w.Maps[map];
            int cell=m.CellAt(x,y),goal=joins[0];
            offset=0;
            List<Actor>? nearby=null;
            if(indexedAt!=w.Tick-1){
                // A save restores feet before the spatial index. Collect the
                // local actors once, never scan the population per edge.
                nearby=[];
                foreach(var q in w.People)if(q.Step is {} s&&w.Area[q.Site]==map&&
                    Math.Min(s.X,s.NextX)<=x+800&&Math.Max(s.X,s.NextX)>=x-800&&
                    Math.Min(s.Y,s.NextY)<=y+400&&Math.Max(s.Y,s.NextY)>=y-400)nearby.Add(q);
            }
            previous.Clear();giftFrontier.Clear();
            void Add(int from,int k,double ax,double ay){
                if(!m.Land(k)||previous.ContainsKey(k)||m.DistanceSquared(cell,k)>16*16||
                   !m.ClearPatch(from<0?cell:from,k))return;
                var q=m.Point(k);
                if(!m.LandSegment(ax,ay,q.X,q.Y)||!w.GroundClear(map,ax,ay,q.X,q.Y)||
                   !ClearWalkers(w,map,ax,ay,q.X,q.Y,p,nearby))return;
                previous[k]=from;
                giftFrontier.Enqueue(k,m.DistanceSquared(k,goal));
            }
            foreach(var (first,last) in TerrainBrush.Rows(m,cell,3))
                for(int k=first;k<=last;k++)Add(-1,k,x,y);
            while(giftFrontier.TryDequeue(out int at,out _)&&previous.Count<=384){
                // Keep the original search order, but accept a reachable
                // point just beyond a blocked one in this same search.
                int match=joins.IndexOf(at);
                if(match>=0){
                    offset=match;
                    var path=new List<int>();
                    for(int j=at;j>=0;j=previous[j])path.Add(j);
                    path.Reverse();return path.ToArray();
                }
                var a=m.Point(at);
                for(int d=0;d<8;d++)Add(at,m.Step(at,(d+attempt)%8),a.X,a.Y);
            }
            return null;
        }
    }
    // A pedestrian can finish the scheduled stride beside a crowd instead of
    // at the threshold. Keep the original trip alive before Finish clears it.
    bool RetryGiftDoor(Actor p,Motion foot){
        if(p.Step is not {} step||!step.Matches(p,Tick-1)||step.StreetTries>=StreetRetryLimit||
           foot.Airborne||AtGiftDoor(p.Target,foot.X,foot.Y))return false;
        step.StreetTries++;
        return ResumeGiftRoute(p,step);
    }

    // Use the ordinary street wait and its saved, finite attempt count.
    // Keep the same parcel, mandate, actor, origin site and destination. Only
    // re-anchor the walking leg, never re-dispatch or debit another gift.
    bool ResumeGiftRoute(Actor p,WalkingStep step){
        if(p.GiftFrom is not {Gift:{} gift} sender||p.Target!=gift.Destination||p.Act!=Work.Away||
           p.Footpath is not {Length:>0} old||MemberOf(p)!=sender||Solitary(p)||
           CourtById(gift.To) is not {} peer||GiftConditions(sender,peer,gift.Amount)!=""||
           VaultSite(peer)!=p.Target)return false;
        int map=Area[p.Site];var m=Maps[map];
        double x=step.NextX,y=step.NextY;
        int cell=m.CellAt(x,y);
        if(!m.Land(cell)||Houses(map) is not {} houses||
           !houses.ApproachDoor(m,Cell(p.Target),out int door,out double tx,out double ty))return false;
        // A blocked bank may have no walkable exit at all. Use the envoy's
        // own range, speed and actual takeoff point. Never fly in circles at
        // a packed doorway. Arrival still requires the normal door check.
        string purpose=gift.SeeksPeace?"送礼求和":"送礼";
        if(m.DistanceSquared(cell,door)>=9&&LocalFlight(p)&&
           TryDirectFlight(p,p.Target,door,Work.Away,$"道路拥堵，改从空中前往{peer.Name}库房{purpose}",JourneyPurpose.Routine)){
            // HoldWalkers still owns the old step until this call returns.
            // Do not delay the newly bound flight by a ground waiting tick.
            step.Wait=false;
            p.Step=null;
            return true;
        }
        if(step.StreetTries>StreetRetryLimit)return false;
        // Rejoin a valid stretch beyond the obstruction on long trips.
        // Use the current doorway directly for the last few strides.
        // The approach to a ferry or flying sword is still a walk. Reuse
        // the actual crossing and landing, or drop them once already ashore.
        bool boarding=p.AirStep>=0&&step.NextCell<=p.AirStep;
        int end=boarding?p.AirStep:old.Length-1;
        int join=Math.Clamp(step.NextCell,0,end);
        while(join<end&&m.DistanceSquared(cell,old[join])<64)join++;
        bool reuse=join<end&&(boarding||old[end]==door)&&houses.OpenTrail(old.AsSpan(join,end-join+1));
        // Only offer points on the checked ground leg. Never skip a flight
        // or substitute a nearby cell for the actual door.
        ReadOnlySpan<int> joins=reuse?old.AsSpan(join,Math.Min(4,end-join+1)):[boarding?old[end]:door];
        var route=walking.GiftDetour(this,p,map,joins,x,y,step.StreetTries,out int offset);
        if(route==null)return false;
        join+=offset;
        if(reuse)route=[..route,..old.AsSpan(join+1,end-join)];
        if(route.Length+old.Length-1-end>m.Cells.Length)return false;
        Trail? trail=null;
        if(boarding){
            p.AirStep=route.Length-1;
            route=[..route,..old.AsSpan(end+1)];
            trail=new Trail(p.Site,p.Target,p.Mode,route,m.Width,p.AirStep,p.AirRatio);
            tx=p.ToX;ty=p.ToY;
        }else{
            if(route.Length==1&&(!m.ClearPatch(cell,m.CellAt(tx,ty))||!GroundClear(map,x,y,tx,ty)))return false;
            p.AirStep=-1;p.AirRatio=0;
        }
        p.X=step.AnchorX=x;p.Y=step.AnchorY=y;
        FollowField(p,p.Target,tx,ty,route,Work.Away,$"前路拥挤，改道携{gift.Amount}灵石前往{peer.Name}库房{purpose}",trail);
        step.KeepRight=step.Wait=false;step.NextCell=0;
        step.Stopped=step.Delayed=step.Detours=step.YieldSteps=0;step.Missed=step.Bias=0;
        return true;
    }
}
