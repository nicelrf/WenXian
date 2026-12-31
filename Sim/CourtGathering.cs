using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed record CourtGatherLoad(int Court,int Supply,int Count,Medicinal[]? Herbs=null,long Retry=0){
    [JsonIgnore] public string Title=>Herbs is {Length:>0}
        ?string.Join("、",Herbs.GroupBy(h=>h.Kind).Select(g=>Medicine.Names[g.Key]+" × "+g.Count()))
        :(Supply<0?"木料":World.SupplyNames[Supply])+" × "+Count;
}

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public CourtGatherLoad? GatherLoad;
}

public sealed partial class World {
    readonly List<ProduceSpot> courtProduce=[];
    readonly List<HerbSpot> courtHerbs=[];
    readonly List<(int Score,int Cell,ProduceSpot? Produce,HerbSpot? Herb)> courtPlots=[];

    Sect? GatheringCourt(Actor p,int court)=>MemberOf(p) is {WildCourt:true,Declining:false} s&&
        s.Id==court&&s.Has(Hall.Store)?s:null;
    bool HasCourtGathering(Actor p,int court)=>p.GatherLoad is {Retry:0} load&&load.Court==court||
        p.Moving&&p.GatherLoad?.Court==court||p.HerbTrip?.Court==court||
        p.ProduceTrip?.Court==court||p.ProduceWork?.Court==court;
    bool CourtWorker(Sect s,Actor p)=>p.End>Tick&&!IsPossessed(p)&&!p.Mind.Guided&&!p.Mind.Interrupted&&
        p.GatherLoad==null&&!s.Orders.ContainsKey(p.Id)&&p.Wards is not {Count:>0}&&p.Alert==null&&
        !p.ReconsiderRoad&&AtSect(p,s)&&ProduceBlockReason(p)=="";

    // A vault against the shore may share the same island as a tree and
    // still have no walkable approach. Check the actual return leg before
    // committing a worker and public goods to that trip.
    bool CanReturnHarvest(Sect s,Actor p,int cell){
        if(s.Buildings.Find(b=>b.Kind==Hall.Store) is not {} store)return false;
        int map=Area[s.Site];var m=Maps[map];
        int plot=store.Cell(m,s.Site);
        if(!m.Connected(cell,plot))return false;
        if(Houses(map) is not {} houses)return true;
        var foot=m.Point(cell);
        int from=houses.WalkLink(m,houses.Approach(m,cell,foot.X,foot.Y,true),foot.X,foot.Y);
        if(!houses.ApproachDoor(m,plot,out int to,out double x,out double y)){
            var at=m.Point(plot);
            int approach=houses.Approach(m,plot,at.X,at.Y,false);
            if(approach<0)return false;
            (x,y)=m.Point(approach);
            to=houses.WalkLink(m,approach,x,y);
        }
        if(from<0||to<0)return false;
        if(from==to)return true;
        if(LocalFlight(p)&&FlightForDistance(p,SpanLength(cell,m.CellAt(x,y),m.Width))!=Way.Road&&
            !ArrayWall(map,foot.X,foot.Y,x,y,p))return true;
        if(!houses.HasWayOut(m,to))return false;
        return ArrayPath(p,from) is {} wall
            ?landSearch.Find(m,from,to,0,int.MaxValue,houses,forbidden:wall)!=null
            :houses.OreRoad(landSearch,from,to);
    }

    internal void AssignCourtGathering(Sect s){
        if(s.Declining||!s.Has(Hall.Store)||Get(s.Leader) is not {} leader||IsPossessed(leader)||
            I("produceEffort")==0&&I("medicineEffort")==0||
            s.Roster.Any(id=>Get(id) is {} worker&&HasCourtGathering(worker,s.Id)))return;
        int map=Area[s.Site],vault=VaultSite(s);
        var m=Maps[map];
        var b=s.Stock;
        int materialTarget=Math.Clamp(3+s.Roster.Count/16,4,16);
        int herbTarget=Math.Clamp(2+s.Roster.Count/24,2,6);
        int timberTarget=NextConstruction(s)!=null?6:3;
        int offset=(int)((Tick/Month+s.Id)%9);
        foreach(int id in s.Roster){
            if(Get(id) is not {} p||p.Id==s.Leader||!CourtWorker(s,p))continue;
            bool required=RequiredDuty(s,p);
            if(!required){
                if(s.Elders.Contains(id))continue;
                double willingness=ServiceWill(p,65+(p.Belonging-60)/2+p.Affinity(s.Leader)/3);
                if(IdentityRoll(Seed,id,unchecked(45013+(int)(Tick/Month)))%100>=willingness)continue;
            }
            int here=ActualCell(p);
            if(here<0)continue;
            bool Nearby(int cell)=>m.Connected(here,cell)&&m.Connected(Cell(vault),cell)&&!PassageCell(map,cell);
            int Score(int item,long held,int target,int distance)=>100*(int)(target-held)/target-
                Math.Min(30,distance/4)+(9+offset-item)%9;
            courtPlots.Clear();
            if(I("produceEffort")>0){
                NearbyProduce(map,here,Math.Min(14,ProduceRange(p)),courtProduce,false,true);
                foreach(var spot in courtProduce){
                    long held=Supply(b,spot.Supply);
                    if(held<materialTarget&&Nearby(spot.Cell))
                        courtPlots.Add((Score(spot.Supply,held,materialTarget,spot.Distance2),spot.Cell,spot,null));
                }
                if(b.Timber<timberTarget){
                    int near=NearbyLoggingTree(map,here,Math.Min(14,ProduceRange(p)),here,sustainable:true);
                    if(near>=0&&Nearby(near))
                        courtPlots.Add((Score(8,b.Timber,timberTarget,m.DistanceSquared(here,near)),near,null,null));
                }
            }
            if(I("medicineEffort")>0){
                NearbyHerbs(map,here,Math.Min(14,HerbRange(p)),courtHerbs,false,true);
                foreach(var h in courtHerbs){
                    int held=b.Doses(h.Kind);
                    if(held<herbTarget&&Nearby(h.Cell))
                        courtPlots.Add((Score(4+h.Kind,held,herbTarget,h.Distance2),h.Cell,null,h));
                }
            }
            courtPlots.Sort(static(left,right)=>left.Score==right.Score?
                left.Cell.CompareTo(right.Cell):right.Score.CompareTo(left.Score));
            for(int i=0;i<Math.Min(4,courtPlots.Count);i++){
                var plot=courtPlots[i];
                if(!CanReturnHarvest(s,p,plot.Cell))continue;
                string issue,work;
                if(plot.Produce is {} material){
                    work=material.Action;issue=TravelToProduce(p,material,here,s.Id);
                }else if(plot.Herb is {} plant){
                    work="采集"+Medicine.Names[plant.Kind];issue=TravelToHerb(p,plant,here,s.Id);
                }else{
                    work="砍伐木料";issue=CutTreeForCourt(p,map,plot.Cell,s.Id);
                }
                if(issue==""){
                    LogCourt(s.Ledger,p.Name,"派工 · "+work);
                    return;
                }
            }
        }
    }

    void RecordCourtHarvest(Actor p,CourtGatherLoad load){
        p.GatherLoad=load;
        p.Why="收得"+load.Title+"，待运回宗门";
        p.Shop.Note(Tick,p.Why);
    }

    bool ValidGatherOrder(Actor p,int court)=>court==0||court>0&&court<NextSectId&&p.GatherLoad==null;

    public string CourtBrewBlock(Sect s,Actor? p,int recipe){
        if((uint)recipe>=Medicine.Recipes.Length)return "没有此丹方";
        if(!s.WildCourt||!Exists(s)||s.Declining||!s.Has(Hall.Alchemy)||!s.Has(Hall.Store))return "需本宗炼丹房和库房";
        if(p==null||MemberOf(p)!=s||!AtSect(p,s)||p.GatherLoad!=null)return "须本宗空闲门人在场";
        if(MedicineBlock(p) is {Length:>0} block)return block;
        if(OnPassage(p))return PassageNotice;
        if(s.Roster.Any(id=>Get(id)?.Furnace?.Court==s.Id))return "公炉已有丹药在炼";
        var missing=Medicine.Recipes[recipe].Inputs.Where(k=>s.Stock.Doses(k.Kind)<k.Count)
            .Select(k=>Medicine.Names[k.Kind]+" × "+(k.Count-s.Stock.Doses(k.Kind)));
        string shortage=string.Join("、",missing);
        return shortage==""?"":"库中缺"+shortage;
    }

    public string BrewCourtMedicine(Sect s,Actor? p,int recipe){
        string issue=CourtBrewBlock(s,p,recipe);
        if(issue!="")return issue;
        StartDistillation(p!,recipe,s.Stock,s.Id);
        LogCourt(s.Ledger,p!.Name,"公库备料 · "+Medicine.Recipes[recipe].Name);
        return "";
    }

    void CourtAlchemy(Sect s){
        if(I("medicineEffort")==0||s.Declining||!s.Has(Hall.Alchemy)||!s.Has(Hall.Store)||
            Get(s.Leader) is not {} leader||IsPossessed(leader)||s.Stock.Medicines is not {Count:>0})return;
        int recipe=Array.FindIndex(Medicine.Recipes,f=>s.Stock.Doses(f.Product)<Math.Clamp(1+s.Roster.Count/20,2,6)&&
            f.Inputs.All(k=>s.Stock.Doses(k.Kind)>=k.Count));
        if(recipe<0)return;
        var worker=s.Roster.Select(Get).OfType<Actor>().Where(p=>CourtWorker(s,p)&&!OnPassage(p))
            .OrderByDescending(p=>p.MedicineSkill).ThenBy(p=>p.Id==s.Leader).ThenBy(p=>p.Id).FirstOrDefault();
        if(worker!=null)BrewCourtMedicine(s,worker,recipe);
    }

    bool UnpackGathering(Actor p,Satchel stock){
        var load=p.GatherLoad!;
        if(load.Herbs is {} herbs)(stock.Medicines??=[]).AddRange(herbs);
        else if(load.Supply<0){
            if(stock.Timber>(1L<<50)-load.Count)return false;
            stock.Timber+=load.Count;
        }else{
            ref long amount=ref Supply(stock,load.Supply);
            if(amount>(1L<<50)-load.Count)return false;
            amount+=load.Count;
        }
        p.GatherLoad=null;
        return true;
    }

    bool ReturnCourtGathering(Actor p){
        if(p.GatherLoad is not {} load||!Free(p)||p.Plan!=null||p.Alert!=null||InCampaign(p))return false;
        if(CourtById(load.Court) is not {} s){
            if(!UnpackGathering(p,p.Bag))return false;
            p.Shop.Note(Tick,"原宗已散，收起未交的"+load.Title);
            RefreshOffers(p);
            return true;
        }
        int site=VaultSite(s);
        // Keep undelivered goods sealed on the carrier. A destroyed or full
        // vault must not reserve the only builder needed for its replacement.
        bool AwaitDelivery(){
            if(load.Retry<=Tick)p.GatherLoad=load with{Retry=Tick+Month};
            return false;
        }
        if(site<0)return AwaitDelivery();
        if(p.Site==site&&AtGiftDoor(site,p.X,p.Y)){
            if(!UnpackGathering(p,s.Stock))return AwaitDelivery();
            string note="交库 · "+load.Title;
            int wage=p.Id==s.Leader?0:I("courtWage");
            if(wage>0&&Spendable(s)>=wage&&p.Stones<=int.MaxValue-wage){
                s.Stones-=wage;p.Stones+=wage;
                PostVault(s,-wage,"山野工钱",p.Id);
                note+=$"，领工钱{wage}枚";
                RefreshOffers(p);
            }
            LogCourt(s.Ledger,p.Name,note);
            p.Shop.Note(Tick,s.Name+" · "+note);
            FactOf(p,Deed.Craft,"为"+s.Name+note,personal:true);
            return true;
        }
        if(load.Retry>Tick)return false;
        string why="运送"+load.Title+"，前往"+s.Name+"库房";
        if(p.Site!=site?Go(p,site,why):TryCrossCountry(p,site,Work.Wander,why,true,JourneyPurpose.Routine)){
            p.Focus=site;
            return true;
        }
        return AwaitDelivery();
    }

    void LoseGathering(Actor p){
        if(p.GatherLoad is not {} load)return;
        if(CourtById(load.Court) is {} s)LogCourt(s.Ledger,p.Name,"途中身故，遗落"+load.Title);
        var bag=new Satchel();
        UnpackGathering(p,bag);
        if(!Estates.TryGetValue(p.Site,out var drops))Estates[p.Site]=drops=[];
        drops.Add(new(p.Id,p.Site,0,bag));
    }
}
