namespace WenXian.Sim;

// Clockwise, aligned with Compass.At(1..8). Map coordinates are already
// projected onto a 2:1 diamond, so undo the vertical compression first.
public enum Facing : byte { North, NorthEast, East, SouthEast, South, SouthWest, West, NorthWest }

internal readonly record struct SwordPass(double Start,double End,double LiftOff,double Touchdown){
    // Integrate a smooth velocity ramp. The middle recovers the distance
    // so takeoff, landing, stamina costs and the promised arrival stay fixed.
    internal (double Along,float Lift) Sample(double time,double ratio){
        double span=Touchdown-LiftOff;
        if(span<=0||time<=LiftOff)return (0,0);
        if(time>=Touchdown)return (1,0);
        double t=(time-LiftOff)/span;
        double ramp=Math.Min(.4,4.6/span);
        double x=Math.Min(t,1-t),u=Math.Min(1,x/ramp);
        double cruise=(x<ramp?ramp*u*u*u*(1-u*.5):x-.5*ramp)/(1-ramp);
        double blend=Math.Clamp(ratio,0,1);
        double s=cruise+(x-cruise)*blend;
        return (t<=.5?s:1-s,(float)(u*u*(3-2*u)));
    }
}

public readonly record struct Motion(double X,double Y,Facing Facing,bool Airborne=false,int NextCell=0,float Lift=0)
{
    public static Facing Direction(double dx,double dy,Facing fallback=Facing.South){
        if(dx==0&&dy==0)return fallback;
        const double boundary=.414213562373095; // tan(π/8)
        double x=Math.Abs(dx),y=Math.Abs(dy)*2;
        if(y<x*boundary)return dx>0?Facing.East:Facing.West;
        if(x<y*boundary)return dy>0?Facing.South:Facing.North;
        return dy>0?(dx>0?Facing.SouthEast:Facing.SouthWest):(dx>0?Facing.NorthEast:Facing.NorthWest);
    }
}

// Distances in grid units. One immutable table per directed road, shared
// by everyone on it. A diagonal takes sqrt(2) times as long as an edge.
public sealed class Trail(int a,int b,Way mode,int[] cells,int width=0,int airStep=-1,double airRatio=0,double directFlight=0)
{
    internal int LaneStart,LaneEnd,LaneTail,LaneTerrain=-1,LaneRevision;
    public readonly int A=a,B=b;
    public readonly Way Mode=mode;
    public readonly int[] Cells=cells;
    internal readonly TrailExtent Extent=TrailExtent.Measure(cells,width);
    public readonly bool FromFoot=directFlight>0;
    readonly double[] distances=directFlight>0?[0,directFlight]:Measure(cells,width,airStep,airRatio);
    public double Length=>distances.Length==0?0:distances[^1];
    internal double DistanceAt(int index)=>distances[index];
    // Keep the waypoint and its crossing time fixed. Ease toward a sharp turn
    // on the incoming line and accelerate out on the outgoing line.
    // A hint is never trusted at a waypoint. The binary search still
    // chooses exact boundaries and handles changed routes or skipped cells.
    bool BetweenSamples(int index,double distance)=>index>=0&&index<distances.Length-1&&
        distance>distances[index]&&distance<distances[index+1];
    internal double Corner(double at){
        int hint=-1;
        return Corner(at,ref hint);
    }
    internal double Corner(double at,ref int hint){
        if(at<=0||at>=Length||Cells.Length<3)return at;
        int j=BetweenSamples(hint,at)?~(hint+1):Array.BinarySearch(distances,at);
        if(j>=0)return at;
        j=~j;
        hint=j-1;
        if(at-distances[j-1]<distances[j]-at)j--;
        if(j<=0||j>=Cells.Length-1)return at;
        double delta=at-distances[j];
        if(Math.Abs(delta)>=.13||Cells[j-1]+Cells[j+1]==2*Cells[j])return at;
        double blend=1-Math.Abs(delta)/.13;
        return at-delta*blend*blend*.83;
    }
    public Trail Reverse()=>new(B,A,Mode,Cells.Reverse().ToArray(),width);
    static double[] Measure(int[] cells,int width,int step,double ratio){
        var d=new double[cells.Length];
        for(int i=1;i<cells.Length;i++){
            if(i-1==step){
                d[i]=d[i-1]+World.SpanLength(cells[i-1],cells[i],width)*ratio;
                continue;
            }
            int delta=Math.Abs(cells[i]-cells[i-1]);
            d[i]=d[i-1]+(delta==1||delta==width?1:Math.Sqrt(2));
        }
        return d;
    }
    public (int index,double t) Segment(double distance)=>Segment(distance,-1);
    internal (int index,double t) Segment(double distance,int hint){
        int i=BetweenSamples(hint,distance)?hint:Array.BinarySearch(distances,distance);
        i=Math.Clamp(i<0?~i-1:i,0,Cells.Length-2);
        return (i,Math.Clamp((distance-distances[i])/(distances[i+1]-distances[i]),0,1));
    }
}

public sealed partial class World
{
    // Walk from the actual starting spot to the road, and from the last
    // waypoint to the resting spot. Old legs used one tick weight per end.
    internal double BindRoute(Actor a,Trail route){
        a.Route=route;
        static double Gap(double x,double y)=>Math.Sqrt((x*x+4*y*y)/2048);
        if(route.Mode is Way.Field or Way.Sword or Way.Boat or Way.Escape){
            var m=Maps[Area[a.Site]];
            var first=m.Point(route.Cells[0]);var last=m.Point(route.Cells[^1]);
            a.Entry=route.FromFoot?0:Gap(a.FromX-first.X,a.FromY-first.Y);
            // The meeting boat lands on the exact cushion. Its direct span
            // already includes the offset from the final terrain cell.
            a.Exit=route.FromFoot&&route.Mode==Way.Boat&&MeetTrips.TryGetValue(a.Id,out var trip)&&
                trip is {Leg:MeetLeg.Outbound}?0:Gap(a.ToX-last.X,a.ToY-last.Y);
            return a.Entry+route.Length+a.Exit;
        }
        var start=Sites[a.Site];var end=Sites[a.Target];
        a.Entry=route.A==route.B?0:a.FourWayLeg?1:Gap(a.FromX-start.X,a.FromY-start.Y);
        a.Exit=route.A==route.B?0:a.FourWayLeg?1:Gap(a.ToX-end.X,a.ToY-end.Y);
        return a.Entry+route.Length+a.Exit;
    }
    public (double X,double Y) Where(Actor a,double fraction=0){
        if((IndoorAt(a)??WorksiteAt(a)) is {} place)return IndoorPoint(place);
        var m=MotionAt(a,fraction);
        return (m.X,m.Y);
    }
    static (int x,int y) WardOffset(Actor a,Actor guardian){
        int seat=guardian.Wards?.IndexOf(a)??0;
        return ((seat%2==0?1:-1)*(13+seat/2*5),3+seat/2*7);
    }
    Motion Beside(Actor a,Actor guardian,Motion escort){
        var offset=WardOffset(a,guardian);
        var home=escort with {X=escort.X+offset.x,Y=escort.Y+offset.y};
        if(guardian.CrossingId!=0){
            int here=OnMap(guardian);
            if(here>=0&&Maps[here].CellAt(home.X,home.Y)<0)return escort;
        }
        if(!Wild||escort.Airborne)return home;
        int map=Area[guardian.Site];var m=Maps[map];
        if(!m.LandSegment(escort.X,escort.Y,home.X,home.Y)||!GroundClear(map,escort.X,escort.Y,home.X,home.Y))return escort;
        return home;
    }
    // Navigation keeps an exterior point for departure, even while Where()
    // locates a resident inside a solid wall.
    Motion RouteMotion(Actor a,double fraction){
        int hint=-1;
        return RouteMotion(a,fraction,ref hint);
    }
    Motion RouteMotion(Actor a,double fraction,ref int hint)=>RouteMotion(a,fraction,ref hint,out _);
    Motion RouteMotion(Actor a,double fraction,ref int hint,out double distance){
        distance=0;
        if(a.Pilot is {} pilot)return new(pilot.X,pilot.Y,a.Facing,true,0,(float)Math.Clamp((Tick+fraction-pilot.Launch)/3,0,1));
        if(FlightFor(a) is {} flight)return RescueMotion(a,flight,Tick+fraction);
        if(a.Guardian!=0&&Get(a.Guardian) is {} guardian){
            // Keep the same foot cell and path in the simulation. Stagger companions
            // on screen so they can be selected separately at a shared arrival point.
            var escort=guardian.Rescuing>0?new Motion(guardian.X,guardian.Y,guardian.Facing):MotionAt(guardian,fraction);
            var home=Beside(a,guardian,escort);
            if(a.Playmate!=0&&Get(a.Playmate) is {} mate&&Get(mate.Guardian) is {} other){
                // The pair meets between the two households, then walks back before month end.
                double phase=Tick%Month+fraction;
                double progress=Math.Clamp(Math.Min(phase,Month-phase)/MeetWalk,0,1);
                int side=PlaySide(a,mate,guardian,other);
                var (mx,my)=Playground(guardian,other,side);
                int playMap=Area[guardian.Site];
                if(!Maps[playMap].LandSegment(home.X,home.Y,mx,my)||!GroundClear(playMap,home.X,home.Y,mx,my))return home;
                double dx=mx-home.X,dy=my-home.Y;
                var view=side<0?Facing.SouthEast:Facing.NorthWest;
                if(progress<1)view=phase<MeetWalk?Motion.Direction(dx,dy,view):Motion.Direction(-dx,-dy,view);
                return new(home.X+progress*dx,home.Y+progress*dy,view);
            }
            return home;
        }
        if(a.Encounter is {} duel){
            if(duel.Live is {} f){
                var me=a.Id==duel.First?f.A:f.B;
                return new(me.X,me.Y,Motion.Direction(me.X-me.PrevX,me.Y-me.PrevY,me.East?Facing.East:Facing.West));
            }
            if(duel.Chase is {} route)return route.At(a,duel.Winner,Tick+fraction);
            if(Get(a.Id==duel.First?duel.Second:duel.First) is {} other)
                return new(a.X,a.Y,Motion.Direction(other.X-a.X,other.Y-a.Y,a.Facing));
        }
        if(a.CrossingId!=0&&Passage(a)?.Route is {} flightRoute)return RealmMotion(a,flightRoute,fraction);
        if(!a.Moving||a.CrossingId!=0)return new(a.X,a.Y,a.Facing);
        if(WaitingForFlight(a)&&a.Route is {} waiting){
            var shore=Maps[Area[a.Site]].Point(waiting.Cells[a.AirStep]);
            return new(shore.X,shore.Y,a.Facing,false,a.AirStep);
        }
        return TrailMotion(a,fraction,ref hint,out distance);
    }
    // Plain unescorted ground journeys are identified by the activity index.
    // They use exactly the same route clock and interpolation as RouteMotion.
    Motion TrailMotion(Actor a,double fraction,ref int hint,out double distance){
        distance=0;
        double w=Progress(a,fraction);
        if(a.Leg is {Length:>0} leg){distance=leg.At(w,a,ref hint);w=distance/leg.Length;}
        Motion Between((double X,double Y) p,(double X,double Y) q,double t,int next=0,bool airborne=false){
            double dx=q.X-p.X,dy=q.Y-p.Y;
            float lift=airborne?(float)Math.Sin(Math.PI*Math.Min(.5,Math.Min(t,1-t)*2.5)):0;
            if(airborne&&a.Mode is Way.Sword or Way.Boat or Way.Escape&&a.Leg is {Flight:>0} ride)
                {
                    (t,lift)=ride.Passage(a).Sample(Tick+fraction,a.AirRatio);
                    if(ride.Water is {} water)t=water.Position(t);
                }
            return new(p.X+dx*t,p.Y+dy*t,Motion.Direction(dx,dy,a.Facing),airborne,next,lift);
        }
        if(a.Route is not {Cells.Length:>1} path)
            return Between((a.FromX,a.FromY),(a.ToX,a.ToY),w);
        var map=Maps[Area[a.Site]];
        int[] cells=path.Cells;
        double at=w*(a.Entry+path.Length+a.Exit)-a.Entry;
        if(at<0&&a.Entry>0)
            return Between((a.FromX,a.FromY),map.Point(cells[0]),1+at/a.Entry);
        if(at>=path.Length&&a.Exit>0)
            return Between(map.Point(cells[^1]),(a.ToX,a.ToY),(at-path.Length)/a.Exit,cells.Length);
        var (i,t)=path.Segment(at,hint);
        hint=i;
        if(path.FromFoot)return Between((a.FromX,a.FromY),a.Exit==0?(a.ToX,a.ToY):map.Point(cells[1]),t,1,true);
        return Between(map.Point(cells[i]),map.Point(cells[i+1]),t,i+1,i==a.AirStep);
    }
}
