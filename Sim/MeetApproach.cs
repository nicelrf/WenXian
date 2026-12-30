namespace WenXian.Sim;

public sealed partial class World {
    internal static double MeetCruiseTicks(double distance)=>distance*TickRate/(MeetBoatSpeed*CellSpan);
}

// Derived entirely from the reserved seat and the assigned stair lane.
// Coordinates use the same 2:1 projection as MeetFoot and MeetRoute.
internal sealed class MeetApproach {
    readonly MeetRoute route;
    readonly MeetFoot hold,arrive;
    readonly MeetLane first;
    readonly MeetLane? last;
    readonly int firstTicks,lastTicks;
    readonly double cruise;
    const double Launch=.30*World.TickRate,Landing=.55*World.TickRate;

    int AirTicks=>(int)Math.Ceiling(Launch+cruise+Landing);
    internal int End=>Delay+firstTicks+(ByBoat?AirTicks+lastTicks:0);
    internal int Delay {get;set;}
    internal bool ByBoat=>last!=null;
    internal MeetFoot Hold=>hold;
    internal MeetFoot ArrivalFacing=>arrive;
    internal int StepTicks=>12;

    internal MeetApproach(World world,MeetWorld m,int id,MeetRoute route,bool leaving){
        this.route=route;
        var site=world.Sites[m.Site];
        int side=Math.Sign(route.Bottom.X-site.X);
        double offset=route.Bottom.Y-site.Y-9;
        MeetFoot Point(double x,double y)=>new(site.X+side*x,site.Y+y);
        // The next pair waits north of the foot. The departing pair steps
        // south first. The upper incoming lane passes behind the lower hold.
        hold=offset<0?Point(151,-36.5):offset>0?Point(160,-17):Point(157,-25.5);
        var row=MeetFoot.At(world.MeetRowExit(m.Site,id));
        var aisle=MeetFoot.At(world.MeetAisle(m.Site,id));
        bool boat=world.MeetTrips[id].Berth>=2*World.MeetRingSeats;
        var foot=new List<MeetFoot>();
        if(boat){
            // Stop clear of the stair itself. The whole final approach to
            // the waiting place, or the first steps away, stays on foot.
            foot.Add(leaving?Point(205,13):Point(205,-9));
        }else{
            foot.Add(route.Seat);foot.Add(row);foot.Add(aisle);
            // Follow a spoke before turning along the inside of the ring.
            // Small chords preserve the arc around the edge of the stage.
            double from=Math.Atan2(2*(aisle.Y-site.Y),Math.Abs(aisle.X-site.X));
            const double radius=192;
            double until=leaving?Math.Asin((offset>0?49:offset<0?14:34)/radius):0;
            int n=Math.Max(1,(int)Math.Ceiling(Math.Abs(until-from)*30/Math.PI));
            for(int i=0;i<=n;i++){
                double angle=from+(until-from)*i/n;
                if(i>0&&Math.Abs(until-from)<1e-8)break;
                foot.Add(Point(radius*Math.Cos(angle),radius*.5*Math.Sin(angle)));
            }
        }
        if(leaving){
            if(boat)foot.Add(offset>0?Point(182,25):Point(186,8));
            foot.Add(route.Bottom);
        }else{
            if(offset<0){
                if(!boat)foot.Add(Point(205,-13));
                foot.Add(Point(200,-32));
            }
            foot.Add(hold);
        }
        var near=new MeetLane(leaving,foot.ToArray());
        if(boat){
            var far=new MeetLane(leaving,route.Seat,row);
            first=leaving?near:far;last=leaving?far:near;
            lastTicks=WalkTicks(last);
            cruise=World.MeetCruiseTicks(first.Target.Gap(last.Start));
        }else first=near;
        firstTicks=WalkTicks(first);
        arrive=leaving?(last??first).Ahead:route.Top;
    }

    // MeetLane already stores cumulative gait distance and eases the ends.
    // Compress just its clock, preserving all corners and the actor's stride.
    static int WalkTicks(MeetLane lane)=>Math.Max(2,(int)Math.Ceiling((lane.End-2)*3.5/8.25)+2);
    static MeetMotion Walk(MeetLane lane,double t,int span,MeetFoot arrive){
        var pose=lane.At(t*lane.End/span,arrive);
        return pose with {LightStep=pose.Pose==MeetPose.Walk};
    }
    internal MeetMotion At(double age){
        double t=age-Delay;
        if(t<0)return first.Start.Face(first.FirstTurn,MeetPose.Stand,0);
        if(last==null)return Walk(first,t,firstTicks,arrive);
        if(t<firstTicks)return Walk(first,t,firstTicks,last.Start);
        t-=firstTicks;
        int air=AirTicks;
        if(t>=air)return Walk(last,t-air,lastTicks,arrive);

        var a=first.Target;var b=last.Start;
        // Summon and lift the boat at the boarding point. Never cross a
        // cushion until fully aloft, and descend only over the landing.
        double u=Math.Clamp((t-Launch)/cruise,0,1);
        double lift=Math.Clamp(Math.Min(t/Launch,(air-t)/Landing),0,1);
        var face=a.Face(b,MeetPose.Stand,t/air);
        var point=a.Blend(b,u);
        return face with {X=point.X,Y=point.Y,Boat=true,Lift=lift*lift*(3-2*lift)};
    }
    internal MeetMotion ToStair(double age){
        if(age<0)return hold.Face(route.Top,MeetPose.Stand,0);
        if(age>=StepTicks)return route.Bottom.Face(route.Top,MeetPose.Stand,1,hold.Gap(route.Bottom));
        // Both lanes move by the same fraction on every tick. This keeps
        // the stagger at the two holds and the full width at the treads.
        double t=age/StepTicks;
        double u=t*t*(3-2*t);
        return hold.Blend(route.Bottom,u).Face(route.Bottom,MeetPose.Walk,t,hold.Gap(route.Bottom)*u)
            with {LightStep=true};
    }
}
