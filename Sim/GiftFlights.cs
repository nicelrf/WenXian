using System.Text.Json.Serialization;

namespace WenXian.Sim;

// A court boat is in exactly one place: its vault or this bound flight.
// It grants no private flight, sale, inheritance or rescue rights.
public sealed record GiftBoat(int Court,int Number,int Target,long Start);
public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public GiftBoat? GiftFlight;
}

public sealed partial class World {
    readonly record struct GiftPlan(Actor? Envoy,Way Mode,int Boat,int Door,double X,double Y,double Span){
        public string Travel=>Boat!=0?"公库借舟 #"+Boat:WayName(Mode);
    }

    // Compute the approach once per dispatch. Do not create a map address
    // while previewing an offer, or run ground pathfinding per candidate.
    GiftPlan PlanGiftTrip(Sect s,Sect? peer){
        int map=Area[s.Site];var m=Maps[map];
        int plot=-1,door=-1;double x=0,y=0;
        bool flight=peer!=null&&Area[peer.Site]==map&&peer.Buildings.Find(b=>b.Kind==Hall.Store) is {} vault&&
            Houses(map) is {} houses&&houses.ApproachDoor(m,plot=vault.Cell(m,peer.Site),out door,out x,out y);
        var landing=flight?m.Point(door):default;
        if(flight&&!GroundClear(map,landing.X,landing.Y,x,y))flight=false;
        int boat=s.Stock.Boats.Count==0?0:s.Stock.Boats[0];
        GiftPlan best=default;int rank=int.MaxValue;
        foreach(int id in s.Roster){
            int office=id==s.Leader?2:s.Elders.Contains(id)?1:0;
            if(office>=rank||Get(id) is not {} p||p.Act is not (Work.Rest or Work.Meditate)||
                !AtSect(p,s)||p.Child||p.Wards is {Count:>0}||p.Guard||p.WarReturn!=0||p.MountainQuarry!=0||
                p.GiftFrom!=null||p.GiftFlight!=null||p.Mind.Guided||AtBench(p)||s.Orders.ContainsKey(id)||
                Solitary(p)||!OutingFree(p)||Cell(p.Site)==plot)continue;
            var mode=Way.Field;int loan=0;double span=0;
            if(flight&&(LocalFlight(p)||boat>0)&&!CombatFlightBlocked(p)){
                int from=m.CellAt(p.X,p.Y);
                double dx=p.X-landing.X,dy=p.Y-landing.Y;
                span=Math.Sqrt((dx*dx+4*dy*dy)/2048);
                if(m.Land(from)&&from!=door&&GroundClear(map,p.X,p.Y,p.X,p.Y)&&
                   !ArrayWall(map,p.X,p.Y,landing.X,landing.Y,p)){
                    var own=FlightInRange(p,span);
                    if(own!=Way.Road)mode=own;
                    else if(boat>0&&span<=FlightLeft(p,Way.Boat)+1e-8){mode=Way.Boat;loan=boat;}
                }
            }
            // A destination-free roster query is only an indication of ability.
            int group=peer==null?(LocalFlight(p)?0:2):loan!=0?1:mode==Way.Field?2:0;
            int priority=group*3+office;
            if(priority>=rank)continue;
            best=new(p,mode,loan,door,x,y,span);rank=priority;
            if(rank==0)break;
        }
        return best;
    }
    public Actor? GiftEnvoy(Sect s)=>PlanGiftTrip(s,null).Envoy;
    public (Actor? Envoy,string Travel) PreviewGiftTrip(Sect s,Sect peer){
        var plan=PlanGiftTrip(s,peer);
        return (plan.Envoy,plan.Envoy==null?"":plan.Travel);
    }
    string BeginGiftTrip(Sect s,GiftPlan plan,int site,string why){
        var p=plan.Envoy!;
        if(plan.Mode==Way.Field)return TravelLeg(p,site,Work.Away,why,true,false);
        if(BlockArrayTrip(p,site))return "宗门大阵阻隔";
        var m=Maps[Area[p.Site]];
        int[] path=[m.CellAt(p.X,p.Y),plan.Door];
        p.AirStep=0;
        p.AirRatio=WalkingPace(p)*PaceRatio(PurposeOf(Work.Away,JourneyPurpose.Routine))/AirSpeed(p,plan.Mode);
        var trail=new Trail(p.Site,site,plan.Mode,path,m.Width,0,p.AirRatio,plan.Span*p.AirRatio);
        FollowField(p,site,plan.X,plan.Y,path,Work.Away,why,trail);
        if(plan.Boat!=0){
            s.Stock.Boats.RemoveAt(0);
            p.GiftFlight=new(s.Id,plan.Boat,site,Tick);
        }
        return "";
    }

    // A mandate may be cancelled in mid-air. Its money returns immediately,
    // but the vessel is unavailable until landing or termination of that leg.
    void ReturnGiftBoat(Actor p){
        if(p.GiftFlight is not {} loan)return;
        p.GiftFlight=null;
        var s=CourtById(loan.Court);
        if(s!=null&&s.Has(Hall.Store)){s.Stock.Boats.Add(loan.Number);return;}
        int site=s?.Site??p.Site;
        if(!Estates.TryGetValue(site,out var drops))Estates[site]=drops=[];
        var bag=new Satchel();bag.Boats.Add(loan.Number);
        drops.Add(new Estate(0,site,0,bag));
    }
    internal bool ValidGiftBoat(Actor p,GiftBoat loan)=>loan.Court>0&&loan.Court<NextSectId&&
        loan.Number>0&&loan.Number<=BoatSeq&&p.Act==Work.Away&&p.Mode==Way.Boat&&p.AirStep==0&&
        p.Footpath is {Length:2}&&p.Since==loan.Start&&loan.Start>=0&&
        p.Target==loan.Target&&p.Focus==loan.Target&&p.Leg is {FlyFrom:0,Flight:>0};
}
