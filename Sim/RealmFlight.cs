namespace WenXian.Sim;

// One committed journey. Site and Target remain the two original addresses
// until landing. Neither boundary is a settlement, a stop, or a new decision.
public sealed record RealmFlight(long ExitAt,long EnterAt,double ExitX,double ExitY,int Entry);

public sealed partial class World {
    readonly record struct RealmCourse(int FirstMap,int FirstCell,int Distance);

    bool DirectRealmLeg(int from,int to)=>BorderNeighbor(from,HeadingBetween(from,to))==to;
    bool MayFlyTo(Actor p,int map)=>p.Rank>=2&&
        (!IsGreatWild(map)||p.Wards is not {Count:>0})&&!CombatFlightBlocked(p);

    RealmCourse? FindRealmCourse(Actor p,int to,int cell){
        int from=Area[p.Site],start=Cell(p.Site);
        if(from==to||Maps[to].Habitable==0)return null;
        if(DirectRealmLeg(from,to))return new(to,cell,FlightDistance(from,start,to,cell));

        Span<int> costs=stackalloc int[Maps.Length];
        Span<int> first=stackalloc int[Maps.Length];
        Span<int> landings=stackalloc int[Maps.Length];
        costs.Fill(int.MaxValue);costs[from]=0;
        for(int i=0;i<Maps.Length;i++)
            landings[i]=i==from?start:i==to?cell:IsGreatWild(i)?-1:Maps[i].TransferCell();
        int visited=0;
        // Use the total range of the cardinal legs. All routes through a
        // transfer map depart from the same landing selected for that map.
        for(int step=0;step<Maps.Length;step++){
            int map=-1,least=int.MaxValue;
            for(int i=0;i<Maps.Length;i++)
                if((visited&(1<<i))==0&&costs[i]<least){map=i;least=costs[i];}
            if(map<0)break;
            if(map==to)return new(first[map],landings[first[map]],least);
            visited|=1<<map;
            for(int b=1;b<8;b+=2){
                int next=BorderNeighbor(map,(Facing)(b-1));
                if(next<0||(visited&(1<<next))!=0||landings[next]<0||
                    map==from&&BlockArrayTrip(p,next,landings[next]))continue;
                int cost=least+FlightDistance(map,landings[map],next,landings[next]);
                if(cost>=costs[next])continue;
                costs[next]=cost;first[next]=map==from?next:first[map];
            }
        }
        return null;
    }

    bool CanReachByFlight(Actor p,int map,int cell)=>MayFlyTo(p,map)&&
        !BlockArrayTrip(p,map,cell)&&FindRealmCourse(p,map,cell) is {} route&&
        route.Distance<=FlightLeft(p,Way.Escape)+1e-8;

    (double X,double Y,int Entry) RealmEdges(Actor p){
        int from=Area[p.Site],to=Area[p.Target];
        var m=Maps[from];
        // Keep the already chosen world even if a nearer one lies on this ray.
        var (x,y,_)=Compass.At((int)HeadingBetween(from,to)+1);
        var (dx,dy)=Heading(x,y,m.Width+m.Height);
        var (t,_,entry)=BorderPoints(m,Maps[to],p.FromX,p.FromY,dx,dy);
        // CellAt has half-open limits. Keep the foot just inside the last tile
        // without snapping an off-centre takeoff to an unrelated cell centre.
        double inside=Math.Max(0,t-1e-10);
        return (p.FromX+dx*inside,p.FromY+dy*inside,entry);
    }
    RealmFlight PlanRealmFlight(Actor p,ref long duration){
        var (x,y,entry)=RealmEdges(p);
        var start=Maps[Area[p.Target]].Point(entry);
        double pace=AirSpeed(p,Way.Escape);
        long Span(double dx,double dy)=>Math.Max(1,(long)Math.Ceiling(CellsApart(dx,dy)*TickRate/pace));
        long exit=Tick+Span(x-p.FromX,y-p.FromY),enter=exit+duration;
        duration=enter-Tick+Span(p.ToX-start.X,p.ToY-start.Y);
        return new(exit,enter,x,y,entry);
    }
    bool ValidRealmFlight(Actor p,Crossing c,RealmFlight route){
        if(!Wild||p.Child||c.GateId!=0||c.Distance<=0||c.Start>=route.ExitAt||
            route.ExitAt>=route.EnterAt||route.EnterAt>=c.Due||
            Maps[Area[c.From]].CellAt(p.FromX,p.FromY)<0||
            Maps[Area[c.To]].CellAt(p.ToX,p.ToY)<0)return false;
        // Map dimensions and bearings are stable. Speed, range, gap and the
        // terrain may have been edited in flight, so retain the original dates.
        var (x,y,entry)=RealmEdges(p);
        return entry==route.Entry&&Math.Abs(route.ExitX-x)<1e-6&&Math.Abs(route.ExitY-y)<1e-6;
    }
    Motion RealmMotion(Actor p,RealmFlight route,double fraction){
        // The integer tick owns the map. A render sample on either side of
        // the boundary must never interpolate between two coordinate spaces.
        bool inbound=Tick>=route.EnterAt;
        double x=p.FromX,y=p.FromY,tx=route.ExitX,ty=route.ExitY;
        long start=p.Since,end=route.ExitAt;
        if(inbound){
            (x,y)=Maps[Area[p.Target]].Point(route.Entry);
            tx=p.ToX;ty=p.ToY;start=route.EnterAt;end=p.Until;
        }
        double elapsed=Tick-start+fraction;
        double along=Math.Clamp(elapsed/(end-start),0,1);
        double ramp=Math.Min(3,end-start);
        float lift=(float)Math.Clamp((inbound?end-start-elapsed:elapsed)/ramp,0,1);
        return new(x+(tx-x)*along,y+(ty-y)*along,Motion.Direction(tx-x,ty-y,p.Facing),true,0,lift);
    }
}
