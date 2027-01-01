using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class World
{
    public Region[] Maps=[];
    // One switch for generation, placement, pathfinding and the player controls.
    public static bool GatesEnabled=>false;
    public int StartMap,GateSeq;
    public List<Gate> Gates=new();
    public List<Crossing> Crossings=new();
    [JsonIgnore] public List<Town> Sites=[];
    [JsonIgnore] public List<int> Area=[];
    [JsonIgnore] public long RoutesComputed;
    readonly Dictionary<long,Crossing> active=new();
    readonly Dictionary<(int,int),int> gateIds=new();
    readonly Dictionary<int,int> incoming=new();
    List<string> places=[],restText=[],reachedText=[],trainingText=[];
    readonly Dictionary<(int from,int to,Way mode),string> arrivalText=new();
    // Text is immutable and shared by travelers on the same leg. IDs, dates
    // and individual journals remain separate and are still saved verbatim.
    void PrepareDescriptions(){
        places=Sites.Select((s,i)=>Maps.Length==1?s.Name:Maps[Area[i]].Name+"·"+s.Name).ToList();
        restText=places.Select(s=>"在"+s+"歇脚，留意本地人事").ToList();
        reachedText=places.Select(s=>"抵"+s).ToList();
        trainingText=places.Select(s=>"借"+s+"的灵气安静修行").ToList();
        arrivalText.Clear();
    }

    public void BuildAtlas()=>BuildAtlas(false);
    void BuildAtlas(bool creating){
        if(HumanMaps is <1 or >5||IsGreatWild(StartMap)||(uint)StartMap>=Maps.Length||Maps.Any(m=>!m.Wild))
            throw new InvalidDataException("请创建 1 至 5 张地图并指定唯一开局地图");
        if(Bearings.Length!=Maps.Length||Bearings[0]!=0||Bearings.Any(b=>b<0||b>8)||Bearings.Distinct().Count()!=Maps.Length)
            throw new InvalidDataException("大地图方位重复或超出八方");
        foreach(var m in Maps){
            m.PrepareTerrain();
            if(m.Harvest<0||m.Harvest>m.Habitable)throw new InvalidDataException("山林资源存量异常");
            if(m.SuppressedTrees==null||m.SuppressedTrees.Any(k=>(uint)k>=m.Cells.Length))throw new InvalidDataException("树木坐标异常");
            if(m.FelledTrees?.Any(entry=>(uint)entry.Key>=m.Cells.Length||m.Cells[entry.Key]!=(byte)Ground.Wood||
                entry.Value<=Tick||entry.Value%Month!=0||entry.Value>Tick+(3*MaxForestMonths+1)*Month)==true)
                throw new InvalidDataException("林木再生记录异常");
        }
        Sites=[];Area=[];Local=[];
        PrepareDescriptions();PrepareDistances();
        // Valley floors can replace woodland. Survey the final terrain before
        // assigning names and addresses. Loading uses the saved cells verbatim.
        var ores=creating?SeedOres():null;
        PrepareNames();
        RestoreLocations();
        RestoreGeoHistory();
        if(ores!=null)foreach(var (map,d,placed) in ores)AddOre(map,d,placed);
        if(Gates.Any(g=>!ValidSite(g.A)||!ValidSite(g.B)||Area[g.A]==Area[g.B]||g.Id<1||g.Id>GateSeq)
            ||Gates.Select(g=>g.Id).Distinct().Count()!=Gates.Count)throw new InvalidDataException("跨界通道无效");
        Connect();
        active.Clear();incoming.Clear();
        foreach(var trip in Crossings){
            if(!ValidSite(trip.From)||!ValidSite(trip.To)||Area[trip.From]==Area[trip.To]||trip.Mode is not (Way.Gate or Way.Flight)
                ||trip.BorderPilot!=null&&(trip.End>=0||trip.Mode!=Way.Flight)
                ||trip.Route!=null&&(trip.End>=0||trip.Mode!=Way.Flight||trip.BorderPilot!=null)
                ||trip.Start>Tick||trip.Due<=trip.Start||trip.End<0&&trip.Due<=Tick)throw new InvalidDataException("跨界记录异常");
            if(trip.End<0)Register(trip,false);
        }
    }
    void Connect(){
        gateIds.Clear();
        foreach(var g in Gates){gateIds[(g.A,g.B)]=g.Id;gateIds[(g.B,g.A)]=g.Id;}
    }
    public void Reshape(int map,byte[] cells)=>PrepareReshape(map,cells)();
    internal Action PrepareReshape(int map,byte[] cells,List<Deposit>? added=null){
        if(IsGreatWild(map))throw new InvalidDataException("大山的兽巢依地貌生成，不能使用画笔");
        var old=Maps[map];
        if(cells.Length!=old.Cells.Length)throw new InvalidDataException("无法修改这张地图");
        var m=old.Copy();cells.CopyTo(m.Cells,0);m.Revision++;
        return PrepareFlood(map,old,m,added);
    }
    public bool ValidSite(int site)=>(uint)site<Sites.Count;
    public string Place(int site)=>places[site];
    public int OnMap(Actor a){
        if(a.Guardian!=0&&Get(a.Guardian) is {CrossingId:not 0} guardian)a=guardian;
        if(a.CrossingId==0)return Area[a.Site];
        if(Passage(a)?.Route is not {} flight)return -1;
        return Tick<=flight.ExitAt?Area[a.Site]:Tick<flight.EnterAt?-1:Area[a.Target];
    }
    public Crossing? Passage(Actor a)=>active.GetValueOrDefault(a.CrossingId);
    public static string WayName(Way way)=>way switch{Way.Boat=>"飞舟",Way.Sword=>"御剑",Way.Escape=>"遁空",Way.Gate=>"通道",Way.Flight=>"飞越",Way.Field=>"步行",_=>"行路"};
    public double Progress(Actor a,double fraction=0)=>Math.Clamp((Tick+fraction-a.Since)/Math.Max(1,a.Until-a.Since),0,1);
    public bool AddGate(int a,int b){
        if(!GatesEnabled)return false;
        if(!ValidSite(a)||!ValidSite(b)||Area[a]==Area[b]||Gates.Any(g=>g.A==a&&g.B==b||g.A==b&&g.B==a))return false;
        Gates.Add(new(++GateSeq,a,b));Connect();return true;
    }
    public bool RemoveGate(int id){
        if(Gates.RemoveAll(g=>g.Id==id)==0)return false;
        Connect();
        foreach(var a in People)if(Passage(a) is {Mode:Way.Gate} c&&c.GateId==id){
            Resolve(a,"通道撤去，退回入口");Blocked(a,"通道已撤，留在"+Place(a.Site));
        }
        return true;
    }
    // Run after restoring family, invitation and travel indexes. Existing flights
    // and completed crossing records are independent of the closed portals.
    internal void RetireGates(){
        if(GatesEnabled||Gates.Count==0)return;
        Gates.Clear();Connect();
        foreach(var a in People)if(Passage(a) is {Mode:Way.Gate,GateId:>0}){
            Resolve(a,"通道关闭，退回出发地");
            a.Mode=Way.Road;
            Blocked(a,"跨界中止，留在"+Place(a.Site));
            if(a.Wards is {Count:>0})Accompany(a,false);
        }
        Groups();
    }
    public int Range(Actor a)=>a.Rank switch{
        2=>I("escape2"),3=>I("escape3"),4=>int.MaxValue,_=>0
    };
    bool LocalFlight(Actor a)=>a.Rank>=2||a.Sword>0||a.Boat>0;
    public bool CanFly(Actor a,int target)=>ValidSite(target)&&MayFlyTo(a,Area[target])&&
        DirectRealmLeg(Area[a.Site],Area[target])&&Distance(a.Site,target)<=FlightLeft(a,Way.Escape)+1e-8;
    public int Next(Actor a,int dest)=>Next(a,dest,out _);
    int Next(Actor a,int dest,out (int Map,int Cell)? transfer){
        transfer=null;
        if(!ValidSite(dest)||BlockArrayTrip(a,dest))return -1;
        if(Area[a.Site]!=Area[dest]&&MountainGateNext(a,dest) is int mountain&&mountain>=0)return mountain;
        if(!GatesEnabled&&Area[a.Site]!=Area[dest]){
            int map=Area[dest];
            if(!MayFlyTo(a,map)||FindRealmCourse(a,map,Cell(dest)) is not {} route||
                route.Distance>FlightLeft(a,Way.Escape)+1e-8)return -1;
            // Feasibility checks must not add an address for an unused transfer.
            if(route.FirstMap!=map)transfer=(route.FirstMap,route.FirstCell);
            return dest;
        }
        return FieldNext(a,dest);
    }
    public string RouteHint(Actor a,int dest){
        if(a.Site==dest)return "已在此地";
        if(SameLand(a.Site,dest))return "陆地相连，启程时勘路";
        if(Area[a.Site]==Area[dest]){
            var gap=ToSettlement(a,dest);
            return gap.Error!=""?gap.Error:$"{WayName(gap.Mode)} {gap.Length} 格";
        }
        if(BlockArrayTrip(a,dest))return "宗门大阵封锁，无法跨界";
        if(MountainGateNext(a,dest)>=0)return "经界门可达";
        int map=Area[dest];
        if(IsGreatWild(map)&&a.Wards is {Count:>0})return "监护幼年修士时不能携其入山";
        if(Range(a)==0)return "跨界须结丹后遁空";
        if(CombatFlightBlocked(a))return CombatFlightHint;
        if(FindRealmCourse(a,map,Cell(dest)) is not {} route)return "没有可落脚的正向跨界路线";
        if(route.Distance>FlightLeft(a,Way.Escape)+1e-8)return $"遁术余程 {FlightLeft(a,Way.Escape):0.#} 里，需 {route.Distance} 里";
        return route.FirstMap==map?$"遁空飞越 {route.Distance} 里":$"经{Maps[route.FirstMap].Name}中转 · {route.Distance} 里";
    }
    bool CanTravel(Actor a)=>Maps[Area[a.Site]].Habitable>1;
    int Destination(Actor a,bool far)=>ExploreField(a,far);
    void Blocked(Actor a,string reason,Inhibit failure=Inhibit.Road,string? thought=null){
        long pause=I("stay")*Month;
        if(failure==Inhibit.Road&&a.Moving)RememberBlockedRoad(a,a.Target,pause);
        if(a.Act==Work.Revenge&&a.Ties?.Cases is {} matters)foreach(var d in matters)
            if(d.Travelling){d.Travelling=false;Close(a,d,Response.Ended,"追索途中受阻，至此作罢");}
        if(a.Act==Work.Aid&&a.Alert!=null)ReleaseAppeal(a);
        if(a.Plan is {} mail)BreakPromise(mail,a,a.Name+"行程受阻");
        if(a.Moving||a.Act is Work.Aid or Work.Visit)Defer(a,Mind.NodeOf(a.Act),failure);
        if(a.VisitWho!=0){a.VisitWho=0;a.Concern="";}
        a.Journey=a.Site==a.Home?0:2;a.Depth=Math.Max(1,a.Depth);
        if(a.Party is {Kind:OutingKind.Mountain,Stage:OutingStage.Gather})
            LeaveOuting(a,a.Name+"赶往界门途中受阻，改日再聚");
        Halt(a,reason);
        if(thought!=null)React(a,thought);
        else Passing(a,"前路不通，暂且留下，再作打算。");
        if(a.History.Count==0||a.History[^1].Tick!=Tick||
            a.History[^1].Type!=Deed.Cross&&(a.History[^1].Type!=Deed.Blocked||a.History[^1].Text!=reason))
            FactOf(a,Deed.Blocked,reason);
        a.Until=Tick+pause;
    }
    void Register(Crossing trip,bool departing=true){
        active.Add(trip.Id,trip);
        int n=incoming.GetValueOrDefault(trip.To)+1;
        incoming[trip.To]=n;
        // Reserve enough space for settlement grouping and the return wave
        // while departures are recorded. Capacity has no gameplay effect.
        if(n>=128&&(n&(n-1))==0){
            Local[trip.To].EnsureCapacity(2*n);
            if(departing)Crossings.EnsureCapacity(Crossings.Count+2*n);
        }
    }
    void Resolve(Actor a,string result){
        var p=active[a.CrossingId];p.End=Tick;p.Result=result;p.GeoEnd=GeoEdits.Count;
        if(p.BorderPilot!=null&&result=="抵达"&&IsPossessed(a))BorderCameraTrip=p;
        p.BorderPilot=null;p.Route=null;
        active.Remove(a.CrossingId);incoming[p.To]--;a.CrossingId=0;
        bool arrived=result=="抵达";
        if(arrived&&Mountains!=null)WildArrival(a,p);
        var key=(p.From,p.To,p.Mode);
        bool cache=arrived&&p.GeoStart==p.GeoEnd;
        if(!cache||!arrivalText.TryGetValue(key,out var text)){
            text=$"{WayName(p.Mode)} · {AtEdition(p.From,p.GeoStart)} → {Place(p.To)}，{result}";
            if(cache)arrivalText[key]=text;
        }
        if(IsPossessed(a))text=ControlSource(Deed.Cross)+text;
        RecordLifeContext(a);
        a.History.Add(new Fact(p.Id,Tick,Deed.Cross,arrived?p.To:p.From,0,-1,text,arrived?FactTag.Crossed:FactTag.None));
    }
    public bool ValidJourney(Actor a){
        if(a.Facing>Facing.NorthWest||a.FourWayLeg)return false;
        if(a.Pilot is {} pilot)return ValidPilot(a,pilot);
        if(a.Footpath!=null||a.WalkingOut||a.Act==Work.Lodge){
            var m=Maps[Area[a.Site]];
            if(!a.Moving||a.Act==Work.Arrive||!ValidSite(a.Target)||Area[a.Target]!=Area[a.Site]||
                a.Since>Tick||a.Until<=Tick||!ValidFootpath(m,a))return false;
            if(a.Act==Work.Lodge)return false;
            bool atStore=Wild&&a.Act==Work.Wander&&a.Focus==a.Site&&a.Target==a.Site&&a.Cargo.Count>0;
            // The market address or doorway can differ from the actual foot.
            bool gathering=Wild&&a.Act==Work.Wander&&(a.HerbTrip?.Site==a.Target||a.ProduceTrip?.Site==a.Target)&&a.Focus==a.Target;
            // Guests can share the host's address while their actual feet
            // are several cells apart. RestoreInvitation still validates the
            // other participant and agreement after everyone has been read.
            bool visit=Wild&&a.Act==Work.Keep&&a.Mode==Way.Field&&a.Focus==a.Target&&
                a.Invitation is {Purpose:Work.Visit,Depart:>0} plan&&plan.Guest==a.Id&&
                plan.Host==a.VisitWho&&plan.Site==a.Target&&plan.Depart<=a.Since;
            if(a.WalkingOut?a.Target!=a.Site:
               a.Target==a.Site&&!atStore&&!gathering&&!visit&&a.Act!=Work.Construct&&!ValidMeetFlight(m,a)||
               !ValidSite(a.Act==Work.Return?a.Home:a.Focus))return false;
            // A direct takeoff uses the actual exterior foot, which can be
            // off-centre. The timed distance is already part of the saved leg.
            double flight=a.AirStep==0&&a.Footpath!.Length==2&&a.Leg is {FlyFrom:0,Flight:>0} leg?leg.Flight:0;
            BindRoute(a,new Trail(a.Site,a.Target,a.Mode,a.Footpath!,m.Width,a.AirStep,a.AirRatio,flight));
            return true;
        }
        if(a.AirStep!=-1||a.Mode is Way.Sword or Way.Boat or Way.Escape||a.Moving&&a.Mode==Way.Field)return false;
        if(!a.OwnJourney)return a.CrossingId==0;
        if(a.Act==Work.Arrive||a.CrossingId==0||!ValidSite(a.Target)||!ValidSite(a.Act==Work.Return?a.Home:a.Focus)||
           a.Since>Tick||a.Until<=Tick)return false;
        return Passage(a) is {} c&&c.Person==a.Id&&c.From==a.Site&&c.To==a.Target&&c.Due==a.Until&&c.Start==a.Since&&c.Mode==a.Mode&&(c.Mode!=Way.Flight||a.Rank>=2)
            &&(c.Mode!=Way.Flight||DirectRealmLeg(Area[c.From],Area[c.To]))
            &&(c.BorderPilot==null||ValidBorderFlight(a,c,c.BorderPilot))
            &&(c.Route==null||ValidRealmFlight(a,c,c.Route))
            &&(c.Mode!=Way.Gate||(c.GateId==0?IsMountainGateCrossing(c.From,c.To):Gates.Any(g=>g.Id==c.GateId)));
    }
    void AdvanceRegions(){
        foreach(var m in Maps){
            m.Seasons++;
            m.Harvest=(int)Math.Min(m.Habitable,(long)m.Harvest+I("growth")*((m.Habitable+999)/1000));
        }
    }
}
