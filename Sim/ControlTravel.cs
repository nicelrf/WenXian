using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    public double ControlRange(Actor p)=>Math.Max(FlightLeft(p,Way.Escape),
        Math.Max(p.Sword>0?FlightLeft(p,Way.Sword):0,p.Boat>0?FlightLeft(p,Way.Boat):0));
    public string ControlFlight(){
        if(Get(PossessedId) is not {} p||!HasKit(p))return "成年后方能自行飞行";
        if(!Wild)return "此卷没有地形格网";
        if(p.Encounter!=null){
            if(CombatFlightBlocked(p))return CombatFlightHint;
            var way=FlightInRange(p,1e-6);
            return way==Way.Road?"没有可用的飞行手段或余程":ToggleFlight(way)??"";
        }
        if(p.Passenger||p.BusyField||p.Plan!=null||p.Party!=null||p.Act==Aid)return ControlBlock();
        if(p.CrossingId!=0)return "跨界中途不能落地";
        if(p.Moving&&p.AirStep>=0&&MotionAt(p).Airborne){
            string stop=StopOnGround(p,true);
            if(stop=="")FactOf(p,Deed.Reach,"收势落在"+Place(p.Site),personal:true);
            return stop;
        }
        if(Control!.DirectFlight){Control.DirectFlight=false;return "";}
        if(CombatFlightBlocked(p))return CombatFlightHint;
        if(!LocalFlight(p))return "须有飞剑、飞舟或结丹遁术";
        if(p.Moving){
            if(p.Act is not (Away or Wander))return "请先停步";
            return ControlFly(Area[p.Site],Cell(p.Target));
        }
        if(ControlBlock() is {Length:>0} busy)return busy;
        Control.DirectFlight=true;
        return "";
    }
    // A direct flight uses the actual takeoff point, the same weighted span,
    // gear priority, lift, speed and landing clock as a courier's flight.
    public string ControlFly(int map,int cell){
        if(Get(PossessedId) is not {} p||!HasKit(p))return "须先附身成年修士";
        if(!Wild||map!=Area[p.Site])return "手动起降限本界，跨界请取消起飞再按右键";
        if(p.BusyField||p.Passenger||p.Plan!=null||p.Party!=null)return ControlBlock();
        if(p.Moving&&(p.CrossingId!=0||p.Act is not (Away or Wander)||p.RestAfterEscape>0))return "不可中断当前行程";
        if(!p.Moving&&p.Encounter==null&&ControlBlock() is {Length:>0} busy)return busy;
        if(!LocalFlight(p))return "须有飞剑、飞舟或结丹遁术";
        if(CombatFlightBlocked(p))return CombatFlightHint;
        var m=Maps[map];var pos=MotionAt(p);int from=m.CellAt(pos.X,pos.Y);
        if(pos.Airborne)return "飞行中请按空格先着陆";
        bool Safe(int k)=>m.Land(k)||(uint)k<m.Cells.Length&&m.Cells[k]==3;
        if(!Safe(from)||!Safe(cell)||from==cell)return "请选择另一处陆地或山峰";
        var (x,y)=m.Point(cell);
        if(!GroundClear(map,pos.X,pos.Y,pos.X,pos.Y)||!GroundClear(map,x,y,x,y))return "起降处受阻，请选空地";
        if(ArrayWall(map,pos.X,pos.Y,x,y,p))return "宗门大阵封锁，无法穿行";
        double span=CellsApart(pos.X-x,pos.Y-y);
        Way way=FlightInRange(p,span);
        if(way==Way.Road)return $"需飞越 {span:0.0} 格，当前余程 {ControlRange(p):0.0} 格";
        if(p.Encounter!=null){
            if(!CanTouchDown(p,x,y))return "请选择可着陆的空地";
            return ToggleFlight(way)??LandThere(x,y)??"";
        }
        if(p.Moving&&StopOnGround(p) is {Length:>0} blocked)return blocked;
        int dest=Locate(map,cell);
        p.Step=null;p.X=pos.X;p.Y=pos.Y;p.AirStep=0;p.AirRatio=WalkingPace(p)/AirSpeed(p,way);
        int[] path=[from,cell];
        FollowField(p,dest,x,y,path,InCampaign(p)?Wander:Away,"附身"+WayName(way)+"前往"+Place(dest),
            new Trail(p.Site,dest,way,path,m.Width,0,p.AirRatio,span*p.AirRatio));
        p.Focus=dest;p.Journey=1;p.Depth=0;
        Control!.Order="赶路";Control.DirectFlight=false;Control.Trip=SoloTrip.Travel;Control.Subject=0;
        FactOf(p,Deed.Leave,"自"+Place(p.Site)+WayName(way)+"，往"+Place(dest),personal:true);
        Groups();
        return "";
    }
    public string ControlStep(int dx,int dy){
        if(Get(PossessedId) is not {} p||!HasKit(p))return "成年后才能独行";
        if(!Wild||p.CrossingId!=0||p.Moving)return "待当前行程结束再迈步";
        if(ControlBlock() is {Length:>0} busy)return busy;
        int side=(dx,dy) switch{(0,-1)=>4,(0,1)=>5,(-1,0)=>6,(1,0)=>7,
            (-1,-1)=>0,(1,1)=>1,(1,-1)=>2,(-1,1)=>3,_=>-1};
        if(side<0)return "方向无效";
        int map=Area[p.Site];var m=Maps[map];int cell=ActualCell(p);
        if(cell<0)return "当前无法落脚";
        if(Control!.DirectFlight)return ControlFly(map,m.Adjacent(cell,side));
        int next=m.Step(cell,side);
        if(!m.Land(cell)||!m.Land(next))return "前路受阻，可按空格选择飞行方式";
        var (x,y)=m.Point(next);
        if(ArrayWall(map,p.X,p.Y,x,y,p))return "宗门大阵封锁，无法穿行";
        if(!GroundClear(map,p.X,p.Y,x,y))return "前方有障碍，请绕行";
        int dest=Locate(map,next);
        FollowField(p,dest,x,y,[cell,next],InCampaign(p)?Wander:Away,"附身步行");
        p.Focus=dest;p.Journey=1;p.Depth=0;Control.Order="行走";
        Groups();
        return "";
    }
}
