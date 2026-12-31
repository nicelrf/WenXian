using System.Text.Json.Serialization;

namespace WenXian.Sim;

// A budget is a preference. Stones stay in the purse until a real order
// settles. Cell is a known shore, not a route or a reservation.
public sealed record CrossingPlan(int Map,int Origin,int Cell,bool Boat,int Price,long Review);

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public CrossingPlan? CrossingGoal;
}

public sealed partial class World {
    // Optional economic survey only. Each transition is counted at the
    // moment it happens, including purchases and arrivals within one month.
    [JsonIgnore] internal Action<Actor,string,int>? VoyageAudit;
    static int TravelReserve(Actor p){
        if(p.CrossingGoal is not {Price:>0} plan)return 0;
        return Math.Min(plan.Price,p.Available>=plan.Price?p.Available:p.Available-p.Available/10);
    }
    // Follow news of real mines, public gates, shared sightings or a shore
    // within perception. Do not inspect deposits on unexplored islands.
    int OtherShore(Actor p,int map,int here){
        var m=Maps[map];
        int best=-1,distance=int.MaxValue;
        void Consider(int cell,bool approach){
            if(!m.Land(cell)||m.Connected(here,cell))return;
            if(!RestingGround(p,map,cell)){
                if(!approach)return;
                cell=FindLeisureClearing(map,cell,(x,y)=>RestingGround(p,map,m.CellAt(x,y)));
                if(cell<0)return;
            }
            int d=m.DistanceSquared(here,cell);
            if(d>=distance||AvoidRoadAt(cell))return;
            distance=d;best=cell;
        }
        bool AvoidRoadAt(int cell)=>m.Addresses.TryGetValue(cell,out int site)&&AvoidRoad(p,site);
        foreach(var n in p.Prospects.Values)if(n.Mouth>=0&&Area[n.Mouth]==map)Consider(Cell(n.Mouth),true);
        if(best>=0)return best;
        foreach(int g in HumanMountainGates)if(Area[g]==map)Consider(Cell(g),true);
        if(best>=0)return best;
        foreach(var n in p.Sights.Values)if(n.Map==map)Consider(n.Cell,false);
        foreach(var (lo,hi) in TerrainBrush.Rows(m,here,Sense(p)))
            for(int k=lo;k<=hi;k++)
                if(m.DistanceSquared(here,k)<distance&&m.OpenGround(k)&&m.LandSize(k)>=4)Consider(k,false);
        return best;
    }
    (bool Boat,int Price,bool Market) FlightQuote(Actor p,int span){
        bool boat=p.PreferBoat,market=false;
        int best=-1;
        void Quote(bool vessel){
            if((vessel?p.Boat:p.Sword)>0)return;
            if(FlightCapacity(p,vessel?Way.Boat:Way.Sword)<span)return;
            int listed=FlightMarketPrice(p,vessel);
            var offer=OfferFor(Catalogue()[vessel?BoatKey:SwordKey]);
            bool trade=listed>0&&(!offer.Available(1)||listed<=offer.Price);
            if(!trade&&!offer.Available(1))return;
            int price=trade?listed:offer.Price;
            if(best>=0&&(price>best||price==best&&(!trade||market)))return;
            best=price;boat=vessel;market=trade;
        }
        Quote(p.PreferBoat);Quote(!p.PreferBoat);
        return (boat,best,market);
    }
    void ReachedOtherLand(Actor p){
        if(p.CrossingGoal is not {} old)return;
        int map=Area[p.Site],here=Cell(p.Site);
        if(old.Map==map&&Maps[map].Connected(here,old.Origin))return;
        p.CrossingGoal=null;
        if(old.Map!=map||!Maps[map].Connected(here,old.Cell))return;
        LifeEvent(p,Deed.Reach,"渡过天险，在彼岸另寻生计","总算渡过来了，先打听这里的矿脉和物产。");
        VoyageAudit?.Invoke(p,"到岸",0);
    }
    bool ConsiderCrossing(Actor p){
        int map=Area[p.Site],here=Cell(p.Site);
        if(IsGreatWild(map)||p.InRealm||p.Cargo.Count>0||p.Wards is {Count:>0}||InCampaign(p))return false;
        var m=Maps[map];
        var old=p.CrossingGoal;
        if(old!=null&&(old.Map!=map||!m.Connected(here,old.Origin))){
            ReachedOtherLand(p);
            return false;
        }
        if(old==null&&(!BelievesOreScarce(p)||!NeedsLivelihood(p)))return false;
        if(old!=null&&Tick<old.Review&&!LocalFlight(p)&&(old.Price<0||p.Available<old.Price))return false;
        if(ClosestMountainGate(p,false)>=0||p.Prospects.Values.Any(n=>n.Mouth>=0&&SameLand(p.Site,n.Mouth))||
            old!=null&&!BelievesOreScarce(p)&&!LocalFlight(p)){
            p.CrossingGoal=null;return false;
        }
        int cell=old!=null&&RestingGround(p,map,old.Cell)&&!m.Connected(here,old.Cell)&&
            !(m.Addresses.TryGetValue(old.Cell,out int site)&&AvoidRoad(p,site))?old.Cell:OtherShore(p,map,here);
        if(cell<0){p.CrossingGoal=null;return false;}
        var gap=MeasureGap(m,here,cell);
        if(gap.Length<1){p.CrossingGoal=null;return false;}
        bool equipped=LocalFlight(p)&&(p.Rank>=2&&Range(p)>=gap.Length||
            p.Sword>0&&I("swordRange")>=gap.Length||p.Boat>0&&I("boatRange")>=gap.Length);
        var q=equipped?(Boat:p.Boat>0,Price:0,Market:false):FlightQuote(p,gap.Length);
        var plan=new CrossingPlan(map,old?.Origin??here,cell,q.Boat,q.Price,Tick+Month);
        p.CrossingGoal=plan;
        if(old==null&&!equipped){
            VoyageAudit?.Invoke(p,q.Price<0?"潜修":"筹资",q.Price);
            string name=q.Boat?"飞舟":"飞剑";
            LifeEvent(p,Deed.Move,q.Price<0?"本地难寻矿脉，决意潜修，待能遁空再渡海":$"此地少矿，又无陆路可达界门，打算攒{q.Price}灵石购{name}",
                q.Price<0?"眼下买不到能渡海的法器，得潜心修炼，待结丹后自行遁空。":
                $"此地资源贫瘠，若能购得{(q.Boat?"一艘":"一柄")}{name}，便可渡海另寻机缘。");
        }
        if(!equipped&&q.Price>=0&&p.Available>=q.Price&&OpenShop(p)&&
            (q.Market?BuyFlightForTravel(p,q.Boat,q.Price):BuyTreasure(p,q.Boat?BoatKey:SwordKey))){
            p.CrossingGoal=plan with{Price=0};
            VoyageAudit?.Invoke(p,q.Market?"交易行":"宝阁",q.Price);
            React(p,"渡海的法器有了，看看能否平安到达彼岸。",ThoughtKind.TurningPoint);
        }
        if(!LocalFlight(p)||!Willing(p,Work.Wander)||Barrier(p,cell).Error!="")return false;
        if(!Go(p,Locate(map,cell),"此地矿少路断，渡海另寻机缘"))return false;
        VoyageAudit?.Invoke(p,"启程",0);
        return true;
    }
}
