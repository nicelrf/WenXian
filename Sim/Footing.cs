using System.Text.Json.Serialization;
namespace WenXian.Sim;

public enum Gait { Stroll, Travel, Run }
internal enum JourneyPurpose { Routine, Patrol, Support, Urgent, Mining, Escape }

public sealed partial class Actor {
    // Stored as a share so a change in cultivation or equipment does not
    // create a free refill. Swimming still uses absolute stamina points.
    [field:JsonInclude,JsonPropertyName("fatigue"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    [JsonIgnore,JsonPropertyName(nameof(Fatigue))] public double Fatigue {get;set{if(field<=0&&value>0)Wake();field=value;}}
    [field:JsonInclude,JsonPropertyName("leg"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    [JsonIgnore,JsonPropertyName(nameof(Leg))] public FootLeg? Leg {get;set{field=value;ChangedActivity();}}
}

// The path table weights the airborne span by ground speed / flying speed.
// Convert to ground distance before applying fatigue, then insert that span
// back into the clock. The same function drives position, feet and arrival.
public sealed record FootLeg(Gait Style,double Length,double FlyFrom,double Flight,
                             double Limit,double Slowdown,double Cost,double StartFatigue){
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public double Landing {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int FlightCapacity {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public WaterPass? Water {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int GiantTicks {get;init;}
    // An edit changes the stamina balance without moving the actor along the timed route.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public double FatigueOffset {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int CoverBeast {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Backstep {get;init;}
    [JsonIgnore] double AirTime=>Flight*(Water?.TimeShare()??1);
    [JsonIgnore] public bool Valid=>GiantTicks is >=0 and <=10*World.TickRate&&(GiantTicks==0||Flight==0)&&(Water==null||Flight>0&&Water.Valid())&&Landing>=0&&double.IsFinite(Landing)&&(Landing==0||Flight>0)&&Enum.IsDefined(Style)&&double.IsFinite(Length+FlyFrom+Flight+Limit+Slowdown+Cost+StartFatigue+FatigueOffset)
        &&Length>=0&&FlyFrom>=0&&Flight>=0&&FlyFrom+Flight<=Length+1e-6&&Limit>=0&&Slowdown>=1&&Cost>=0&&StartFatigue is >=0 and <=1;
    double Weight(double ground)=>ground+Math.Max(0,ground-Limit)*(Slowdown-1);
    // Same weighted clock as At(). A route may begin or end on the very
    // edge of a cliff, with no ground approach for boarding or dismounting.
    internal SwordPass Passage(Actor p){
        double ticks=(p.Until-p.Since)/DurationWeight;
        double start=p.Since+Weight(FlyFrom)*ticks,end=start+AirTime*ticks;
        if(Landing>0)return new(start,end+Landing*ticks,start,end);
        double hold=Math.Min(4.2,(end-start)*.24);
        return new(start,end,FlyFrom<1e-6?start+hold:start,Length-FlyFrom-Flight<1e-6?end-hold:end);
    }
    [JsonIgnore] public double DurationWeight=>Weight(Length-Flight)+AirTime+Landing;
    public double Ground(double at)=>at-Math.Clamp(at-FlyFrom,0,Flight);
    public double At(double progress,Actor p){
        int hint=-1;
        return At(progress,p,ref hint);
    }
    internal double At(double progress,Actor p,ref int hint){
        if(progress<=0)return 0;
        if(progress>=1)return Length;
        if(GiantTicks>0){
            long span=p.Encounter?.Chase is {} chase?chase.End-chase.Start:p.Until-p.Since;
            if(span>0)progress=World.StepClock(progress*span,GiantTicks)/World.StepClock(span,GiantTicks);
        }
        if(Flight==0&&Landing==0&&Water==null){
            double groundClock=progress*Weight(Length);
            double ground=Math.Min(groundClock,Limit)+Math.Max(0,groundClock-Limit)/Slowdown;
            return EaseStep(ground,p,ref hint);
        }
        double clock=progress*DurationWeight;
        if(Water is {Swift:true}){
            double elapsed=Math.Clamp(clock-Weight(FlyFrom),0,AirTime);
            clock+=elapsed*(Flight/AirTime-1);
        }
        double air=Math.Clamp(clock-Weight(FlyFrom),0,Flight+Landing);
        // Keep sampling the airborne segment until the last boot is down.
        // Passage.Sample supplies the exact horizontal position during this interval.
        if(air>0&&air<Flight+Landing)return FlyFrom+Flight*(air/(Flight+Landing));
        clock-=Math.Min(air,Landing);
        air=Math.Min(air,Flight);
        double t=clock-air;
        double at=air+Math.Min(t,Limit)+Math.Max(0,t-Limit)/Slowdown;
        return EaseStep(at,p,ref hint);
    }
    double EaseStep(double at,Actor p,ref int hint){
        if(p.Encounter?.Chase!=null)return at;
        // Short ramps leave the middle of a stride at cruising speed.
        double head=Math.Min(Length*.5,Flight>0?FlyFrom:Length);
        double tail=Math.Min(Length*.5,Flight>0?Length-FlyFrom-Flight:Length);
        static double Ramp(double d,double span){
            double x=d/Math.Min(.12,span);
            return d*x*(2-x);
        }
        if(at<Math.Min(.12,head))return Ramp(at,head);
        if(Length-at<Math.Min(.12,tail))return Length-Ramp(Length-at,tail);
        return Flight==0&&p.Route is {} road?p.Entry+road.Corner(at-p.Entry,ref hint):at;
    }
    public double Spent(double ground)=>FatigueOffset!=0?Math.Clamp(StartFatigue+Cost*ground+FatigueOffset,0,1):
        Cost>0&&ground>=Limit?1:Math.Min(1,StartFatigue+Cost*ground);
    public Gait AtDistance(double ground)=>ground>=Limit&&Limit<Length-Flight?Gait.Stroll:Style;
}

public sealed partial class World {
    const double CellSpan=45.254833995939045;
    public double Stamina(Actor p)=>p.Water?.Stamina??(1-p.Fatigue)*FightingStats(p).Stamina;
    static Gait PurposeOf(Work act,JourneyPurpose purpose)=>purpose switch{
        JourneyPurpose.Patrol=>Gait.Stroll,
        JourneyPurpose.Support or JourneyPurpose.Escape=>Gait.Run,
        _=>act switch{
            Work.Stroll or Work.Rejoin or Work.Lodge=>Gait.Stroll,
            Work.Heal=>Gait.Run,
            _=>Gait.Travel
        }
    };
    double PaceRatio(Gait gait)=>gait switch{
        Gait.Stroll=>C("strollSpeed")/100,Gait.Run=>C("runSpeed")/100,_=>1
    };
    double CostPerCell(Actor p,Gait gait){
        if(gait==Gait.Stroll)return 0;
        double cap=FightingStats(p).Stamina;
        // Stage multipliers span many orders of magnitude. Logarithmic scaling
        // keeps endurance meaningful even for the highest realms.
        return C(gait==Gait.Run?"sprintCost":"hikeCost")/(100*(1+.12*Math.Log2(Math.Max(1,cap))));
    }
    FootLeg PlanLeg(Actor p,Gait gait,double length,double flyFrom=0,double flight=0){
        double cost=CostPerCell(p,gait);
        double limit=cost>0?(1-p.Fatigue)/cost:length;
        return new(gait,length,flyFrom,flight,limit,PaceRatio(gait)/PaceRatio(Gait.Stroll),cost,p.Fatigue);
    }
    void Depart(Actor p,Work act,double length,string why,JourneyPurpose purpose=JourneyPurpose.Routine){
        var gait=PurposeOf(act,purpose);
        double from=0,flight=0;
        if(p.AirStep>=0&&p.Route is {} path){
            from=p.Entry+path.DistanceAt(p.AirStep);
            flight=path.DistanceAt(p.AirStep+1)-path.DistanceAt(p.AirStep);
        }
        var leg=PlanLeg(p,gait,length,from,flight);
        if(flight>0&&p.Mode==Way.Escape&&p.Route is {} trail){
            var m=Maps[Area[p.Site]];
            (double X,double Y) start=trail.FromFoot?(p.X,p.Y):m.Point(trail.Cells[p.AirStep]);
            var end=m.Point(trail.Cells[p.AirStep+1]);
            if(TraceWater(p,m,start.X,start.Y,end.X,end.Y) is {} water)leg=leg with{Water=water};
        }
        double pace=(act==Work.Arrive?C("pace")*C("move0")/100:WalkingPace(p))*PaceRatio(gait);
        if(flight>0&&p.Mode is Way.Boat or Way.Escape)leg=leg with{Landing=pace*.55};
        double duration=leg.DurationWeight*TickRate/pace;
        int boost=GiantTime(p);
        if(flight==0&&boost>0){
            duration=StepDuration(duration,boost);
            leg=leg with{GiantTicks=boost};
        }
        Set(p,act,(long)Math.Ceiling(duration),why);
        p.Leg=flight>0&&!AboardMeetBoat(p)?leg with{FlightCapacity=FlightCapacity(p,p.Mode)}:leg;
    }
    static double LegDistance(Actor p,FootLeg leg,double time){
        double fraction=p.Encounter?.Chase is {} chase?(time-chase.Start)/(chase.End-chase.Start):
            (time-p.Since)/Math.Max(1,p.Until-p.Since);
        return leg.Ground(leg.At(fraction,p));
    }
    public (Gait Style,double Pixels) Footwork(Actor p,double fraction=0){
        if(p.Guardian!=0&&p.Playmate==0&&Get(p.Guardian) is {} escort)p=escort;
        if(DirectWalking(p))return (directGait,directPixels-directStride*(1-Math.Clamp(fraction,0,1)));
        if(p.Step is {Recoiling:false} aside&&(aside.ClearRoad||aside.Passage!=null)&&aside.Matches(p,Tick))
            return (Gait.Stroll,(aside.WalkedPixels??0)+aside.StridePixels*Math.Clamp(fraction,0,1));
        if(p.Leg is {} leg&&(p.OwnJourney||p.Encounter?.Chase!=null)){
            double ground=LegDistance(p,leg,Tick+(p.Step is {Wait:true} turn&&turn.Matches(p,Tick)?0:fraction));
            double pixels=ground*CellSpan;
            if(fraction is >=0 and <=1&&p.Step is {WalkedPixels:double walked} step&&step.Matches(p,Tick))
                pixels=walked+step.StridePixels*fraction;
            return (leg.AtDistance(ground),pixels);
        }
        // Companions and scripted walks can move without owning a trail.
        var pt=MotionAt(p,fraction);
        if(p.Playmate!=0){
            double phase=Tick%Month+fraction;
            double start=phase<Month-MeetWalk?0:Month-MeetWalk;
            var origin=MotionAt(p,start-Tick%Month);
            return (Gait.Stroll,CellsApart(pt.X-origin.X,pt.Y-origin.Y)*CellSpan);
        }
        return (p.Encounter?.Chase!=null?Gait.Run:Gait.Travel,
            CellsApart(pt.X-p.FromX,pt.Y-p.FromY)*CellSpan);
    }
    public string PaceLabel(Actor p){
        if(p.Pilot!=null)return WayName(p.Mode);
        if(DirectWalking(p))return directGait==Gait.Run?"奔跑":"慢行";
        if(!p.OwnJourney&&p.Encounter?.Chase==null)return "";
        if(AboardMeetBoat(p))return "大会飞舟";
        if(p.CrossingId!=0||p.AirStep>=0&&MotionAt(p).Airborne)return WayName(p.Mode);
        return Footwork(p).Style switch{Gait.Run=>"奔跑",Gait.Travel=>"赶路",_=>p.Fatigue>=.999999?"力竭慢行":"慢行"};
    }
    void StepStamina(Actor p,double recovery){
        if(p.Water!=null)return;
        if(p.Leg is {} leg){
            if(p.OwnJourney&&leg.Water is {} water)SpendWater(p,leg,water);
            if(!p.OwnJourney&&p.Encounter?.Chase==null)p.Leg=null;
            else if(leg.Style!=Gait.Stroll){
                // HoldWalkers just advanced both clock anchors. No distance
                // (or stamina) can change on a held tick.
                if(p.Step is {Wait:true} held&&held.Matches(p,Tick-1))return;
                p.Fatigue=leg.Spent(LegDistance(p,leg,Tick));
                return;
            }
        }
        if(p.Fatigue<=0||p.Encounter!=null||p.BusyField||p.Rescuing!=0||p.CrossingId!=0)return;
        if(DirectWalking(p)){
            if(directGait==Gait.Stroll&&!Control!.Run)p.Fatigue=Math.Max(0,p.Fatigue-C("restStamina")/(200*TickRate));
            return;
        }
        if(p.Moving&&(p.Leg?.Style!=Gait.Stroll||p.AirStep>=0&&MotionAt(p).Airborne))return;
        p.Fatigue=Math.Max(0,p.Fatigue-recovery*(p.Moving?.5:1));
    }
    double SprintEffort(Actor p)=>PaceRatio(p.Fatigue>=1?Gait.Stroll:Gait.Run)/2.2*C("pace")/.7;
    double RunStride(Actor p,double stride)=>stride*Math.Min(1.8,1.6*SprintEffort(p));
    void SpendRun(Actor p,double dx,double dy){
        p.Fatigue=Math.Min(1,p.Fatigue+CostPerCell(p,Gait.Run)*CellsApart(dx,dy));
    }
}
