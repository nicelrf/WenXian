using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World
{
    // Base vehicles can cross obstacles without fatigue but cruise at a fresh run.
    public double AirSpeed(Actor a,Way mode)=>mode==Way.Boat&&AboardMeetBoat(a)?MeetBoatSpeed:
        mode is Way.Sword or Way.Boat?
        Math.Min(C("airPace"),WalkingPace(a)*PaceRatio(Gait.Run)):C("airPace");

    public bool GiveSword(Actor a,bool granted=true){
        if(Get(a.Id)!=a||a.Child||a.Sword!=0||SwordSeq==int.MaxValue)return false;
        a.Sword=++SwordSeq;RefreshOffers(a);
        FactOf(a,Deed.Sword,granted?"得天道所赐「青锋剑」，可御剑渡险":"漫步山野，偶得飞剑「青锋」");
        Think(a,VoiceTopic.Sword);
        return true;
    }
    public bool GiveBoat(Actor a,bool granted=true){
        if(Get(a.Id)!=a||a.Child||a.Boat!=0||BoatSeq==int.MaxValue)return false;
        a.Boat=++BoatSeq;RefreshOffers(a);
        FactOf(a,Deed.Boat,granted?"得天道所赐「渡云舟」，可乘舟凌空":"漫步山野，偶得飞舟「渡云」");
        Think(a,VoiceTopic.Boat);
        return true;
    }
    internal void RetireFerry(Actor p){
        p.Mode=Way.Road;
        if(!p.Moving)return;
        p.FourWayLeg=false;p.X=p.FromX;p.Y=p.FromY;
        p.Journey=p.Site==p.Home?0:2;
        p.Depth=Math.Max(1,p.Depth);
        Halt(p,"旧渡已停，回到出发处重新择路");
    }

    internal static double SpanLength(int a,int b,int width){
        double x=a%width-b%width,y=a/width-b/width;
        return Math.Sqrt(x*x+y*y);
    }
    readonly record struct Gap(int From,int To,int Length,Way Mode,string Error);
    // Approach from each shore. Diagonals may not squeeze past a blocked corner.
    // Only the uncovered span consumes flight range.
    Gap Barrier(Actor a,int goal){
        var m=Maps[Area[a.Site]];
        int start=m.CellAt(a.X,a.Y);
        if(!(m.Land(start)||m.Wild&&start>=0&&m.Cells[start]==3)||!(m.Land(goal)||m.Wild&&goal>=0&&m.Cells[goal]==3)||start==goal)return new(0,0,0,Way.Road,"请选择可落脚的草地、林地或山谷");
        if(!LocalFlight(a))return new(0,0,0,Way.Road,"山水阻隔，需飞剑、飞舟或结丹遁术");
        if(CombatFlightBlocked(a))return new(0,0,0,Way.Road,CombatFlightHint);
        var (from,to,length,best)=MeasureGap(m,start,goal);
        if(length==0)return new(0,0,0,Way.Road,"请沿陆路前往");
        Way mode=FlightInRange(a,best);
        return new(from,to,length,mode,mode==Way.Road?$"需飞越 {best:0.#} 格，当前余程 {ControlRange(a):0.#} 格":"");
    }
    static (int From,int To,int Length,double Span) MeasureGap(Region m,int start,int goal){
        int dx=goal%m.Width-start%m.Width,dy=goal/m.Width-start/m.Width;
        int n=Math.Max(Math.Abs(dx),Math.Abs(dy));
        int Cell(int i)=>start+(dx*i+Math.Sign(dx)*(n/2))/n+m.Width*((dy*i+Math.Sign(dy)*(n/2))/n);
        int left=0,right=n;
        while(left<right&&m.ClearPatch(Cell(left),Cell(left+1)))left++;
        while(right>left&&m.ClearPatch(Cell(right),Cell(right-1)))right--;
        // A pond or ridge on the way to a shore may be walkable around.
        // Compare only cells on the line that are actually reachable from
        // the respective banks. Unsettled islets keep their clear approach.
        int from=Cell(left),to=Cell(right),last=from;
        double best=SpanLength(from,to,m.Width);
        for(int i=left+1;i<=right;i++){
            int c=Cell(i);
            if(m.Connected(start,c)){last=c;continue;}
            if(i!=right&&!m.Connected(goal,c))continue;
            double span=SpanLength(last,c,m.Width);
            if(span<best){from=last;to=c;best=span;}
        }
        return (from,to,(int)Math.Ceiling(best),best);
    }
    Gap ToSettlement(Actor a,int site){
        var m=Maps[Area[a.Site]];
        return Barrier(a,m.Center(site));
    }
    // Check the real, clear takeoff and landing points. A road can be cut by
    // construction even when the terrain still labels both ends one island.
    bool FlyMineRoute(Actor a,int site,int goal,Work act,string why)=>
        TryDirectFlight(a,site,goal,act,why,JourneyPurpose.Mining);
    bool TryDirectFlight(Actor a,int site,int goal,Work act,string why,JourneyPurpose purpose){
        int map=Area[a.Site];
        if(!LocalFlight(a)||Houses(map) is not {} houses)return false;
        var m=Maps[map];var dst=m.Point(goal);
        var launch=MotionAt(a);
        int from=m.CellAt(launch.X,launch.Y),to=houses.Approach(m,goal,dst.X,dst.Y,false);
        // A guided walk retraces its path, so the takeoff waypoint must
        // also be a safe landing on the way back to the original feet.
        if(act==Stroll){
            from=DepartureCell(a,m,houses,m.CellAt(a.X,a.Y));
            if(!m.Land(from))return false;
            var node=m.Point(from);
            launch=new Motion(node.X,node.Y,a.Facing);
        }
        // A paved mountain stair or bridge is also a legal door, unlike
        // bare cliffs or water. Use the same footprint as a ground courier.
        if(!m.Land(from)||!m.Land(to)||from==to)return false;
        (double X,double Y) landing=m.Point(to);
        if(purpose==JourneyPurpose.Mining&&act!=Stroll&&MineForArrival(site) is {} mine&&
            !CanTouchDown(a,map,landing.X,landing.Y)){
            if(!MineExitFoot(a,mine,out var berth))return false;
            landing=(berth.X,berth.Y);
            to=m.CellAt(berth.X,berth.Y);
            if(from==to)return false;
        }
        if(ArrayWall(map,launch.X,launch.Y,landing.X,landing.Y,a))return false;
        double dx=launch.X-landing.X,dy=launch.Y-landing.Y;
        double span=Math.Sqrt((dx*dx+4*dy*dy)/2048);
        var flight=FlightForDistance(a,span);
        if(flight==Way.Road||span<1.5&&purpose==JourneyPurpose.Mining&&m.Connected(from,to))return false;
        if(!GroundClear(map,launch.X,launch.Y,launch.X,launch.Y)||
            !GroundClear(map,landing.X,landing.Y,landing.X,landing.Y))return false;
        if(act!=Stroll){a.X=launch.X;a.Y=launch.Y;}
        a.AirStep=0;a.AirRatio=WalkingPace(a)*PaceRatio(PurposeOf(act,purpose))/AirSpeed(a,flight);
        int[] direct=[from,to];
        FollowField(a,site,landing.X,landing.Y,direct,act,why,
            new Trail(a.Site,site,flight,direct,m.Width,0,a.AirRatio,act==Stroll?0:span*a.AirRatio),purpose);
        return true;
    }
    string CrossBarrier(Actor a,int site,int goal,Work act,string why,JourneyPurpose purpose=JourneyPurpose.Routine){
        var m=Maps[Area[a.Site]];
        var gap=Barrier(a,goal);
        if(gap.Error!="")return gap.Error;
        int start=m.CellAt(a.X,a.Y);
        uint style=act is Work.Aid or Work.Keep or Work.Invite?0:WalkingStyle(a);
        var houses=Houses(Area[a.Site]);
        if(houses!=null){
            start=DepartureCell(a,m,houses,start);
            if(start<0||!HouseClear(Area[a.Site],m.Point(gap.From).X,m.Point(gap.From).Y,m.Point(gap.From).X,m.Point(gap.From).Y)||
               !HouseClear(Area[a.Site],m.Point(gap.To).X,m.Point(gap.To).Y,m.Point(gap.To).X,m.Point(gap.To).Y))
                return TryDirectFlight(a,site,goal,act,why,purpose)?"":"房屋阻挡起落处";
        }
        var lift=m.Point(gap.From);var drop=m.Point(gap.To);
        if(ArrayWall(Area[a.Site],lift.X,lift.Y,drop.X,drop.Y,a))return "宗门大阵阻隔";
        int[]? approach=gap.From==start?[start]:landSearch.Find(m,start,gap.From,style,int.MaxValue,houses,forbidden:ArrayPath(a,start));
        int[]? exit=gap.To==goal?[goal]:landSearch.Find(m,gap.To,goal,style,int.MaxValue,houses,forbidden:ArrayPath(a,gap.To));
        if(approach==null||exit==null)return TryDirectFlight(a,site,goal,act,why,purpose)?"":"无法到达起落处";
        a.AirStep=approach.Length-1;a.AirRatio=WalkingPace(a)*PaceRatio(PurposeOf(act,purpose))/AirSpeed(a,gap.Mode);
        var (x,y)=m.Point(goal);
        int[] path=[..approach,..exit];
        var trail=new Trail(a.Site,site,gap.Mode,path,m.Width,a.AirStep,a.AirRatio);
        FollowField(a,site,x,y,path,act,why,trail,purpose);
        return "";
    }
    public string TravelLabel(Actor p){
        if(WaitingForFlight(p))return "等候余程恢复";
        if(p.CrossingId!=0&&Passage(p)?.Route is {} flight){
            int b=(int)HeadingBetween(Area[p.Site],Area[p.Target]);
            if(Tick<=flight.ExitAt)return "向"+Compass.At(b+1).Label+"出界";
            if(Tick>=flight.EnterAt)return "自"+Compass.At((b+4)%8+1).Label+"入界";
        }
        if(p.AirStep<0)return p.Leg!=null?PaceLabel(p):WayName(p.Mode);
        var pos=MotionAt(p);
        string method=WayName(p.Mode);
        return pos.Airborne?method:pos.NextCell<=p.AirStep?"步行待飞":"落地步行";
    }
}
