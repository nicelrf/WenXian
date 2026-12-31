using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed record WildKind(string Name,string Art,double Hide,double Force,int Reach,int Radius,int Windup,int Pace);
public sealed class WildDen {
    public int Kind,Cell,View,Detail,Depth;
    public long Fresh;
}
public sealed class WildBeast {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Mountain;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int MountainHome;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int ChiefRank;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Dictionary<int,double>? Contribution;
    public int Stride,RouteLeft;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool GroundWalk;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public double GaitPhase;
    public int Id,Den,Map,Cell,From,Kind,Grade,Size,Target,Aim=-1,Dir;
    public long Born,End,NextStep,Stepped,Charge,Strike,NextAttack,Hit=-100,Dead=-1,RoamUntil;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int BogDelay;
    public double Hp=1;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public BeastCast? Cast;
    [JsonIgnore] public string Name=>World.WildKinds[Kind].Name;
    [JsonIgnore] public bool Boss=>World.LesserBoss(Kind);
    [JsonIgnore] public int Bulk=>Boss?Size/3:Size;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public PatrolMember? Scout;
    public string Title= "";
}
public sealed class WildVisit {
    public int Origin,Collected,Slain;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Rarities;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool SearchedDen;
    public long Arrived;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Withdrawing;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<int>? ReturningWith;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool MetPatrol;
}
public sealed class WildFighter {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public HuntPack? Pack;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public HuntCast? Attack;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public HuntCast? Contact;
    public long VeilUntil,WardAt=-100;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Design? Ward;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int[]? ThunderHits;
    public double Loss,PushX,PushY;
    public long Struck=-100;
    public int Impactor;
    public long NextAttack,Evade,Ready,Last,AttackAt=-100,FleeAgain;
    public int LastTarget;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public float? SpellBearing;
    public string Move="";
}
public sealed class WildCountry {
    public List<GroundScar> Scars=[];
    public List<WildDen> Dens=[];
    public List<WildBeast> Beasts=[];
    public List<WildPatrol> Patrols=[];
    // Re-entry must enumerate visitors in the same order after a save and load.
    public SortedDictionary<int,WildVisit> Visits=[];
    public SortedDictionary<int,WildFighter> Fighters=[];
    public int Serial,Departures,Slain,Victims,Foraged,Returned,Broods,Aged;
    public long RaritiesGathered,RaritiesHunted;
    public uint Random;
    // A separate saved stream keeps the motion of unobserved animals independent of actor draws.
    internal int Roll(int max)=>Draw(ref Random,max);
    internal static int Draw(ref uint random,int max){
        uint x=random;x^=x<<13;x^=x>>17;x^=x<<5;random=x;
        return (int)((ulong)x*(uint)max>>32);
    }
}
public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long NextWild;
}
public sealed partial class World {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public WildCountry? Mountains;
    [JsonIgnore] public int GreatWildMap=>Mountains==null?-1:Maps.Length-1;
    [JsonIgnore] public int HumanMaps=>Maps.Length-(Mountains==null?0:1);
    public bool IsGreatWild(int map)=>map>=0&&map==GreatWildMap;
    // Stable model keys are sparse. Only registered creatures may inhabit the mountain.
    public static readonly IReadOnlyDictionary<int,WildKind> WildKinds=BuildWildKinds();
    static Dictionary<int,WildKind> BuildWildKinds(){
        var all=new Dictionary<int,WildKind>{
            [1]=new("赤鬃豕","突牙",1.12,.86,3,1,15,7),
            [4]=new("铜脊犰","滚岩",2.25,.92,4,1,17,8),
            [6]=new("碧冠虺","毒雾",1.23,1.12,4,2,14,6)
        };
        int key=8;
        foreach(var form in PatrolKinds())all.Add(key++,form);
        return all;
    }
    public static string WildTactic(int kind)=>kind switch{
        1=>"侧避突进，横扫后远离余烬。",
        4=>"甲壳蓄力减伤，贴身躲开钟震。",
        6=>"避开毒牙和连扫，毒瘴会反复喷发。",
        _=>Scouts[kind-8].Hint
    };
    // Habitat art is independent of the creature occupying a post.
    public static int WildHabitat(int kind)=>kind switch{8 or 10 or 16=>0,11 or 12 or 15=>2,9 or 13 or 14=>3,17=>5,_=>kind};
    static readonly int[] DenKinds=[8,10,8,10,9,9, 9,10,1,12,11,13, 14,12,13,4,15,14, 16,6,17,16,17,15];
    static readonly (int X,int Y)[] DenRings=[
        (23,22),(68,23),(120,24),(121,116),(72,120),(24,117),
        (40,39),(75,37),(108,43),(104,106),(67,103),(37,99),
        (55,47),(84,49),(98,70),(88,90),(58,92),(43,76),
        (82,55),(64,68),(86,72),(72,88),(41,63),(47,87)
    ];
    public static readonly string[] WildDepth=["险度一","险度二","险度三","险度四"];
    public const int WildSide=144;
    void AppendGreatWild(){
        if(Maps.Length is <1 or >5||Maps.Any(m=>!m.Wild))throw new InvalidDataException("十万大山须附于一至五座人界");
        const int n=WildSide;
        var w=Mountains=new(){Random=unchecked((uint)Seed^0xb2c350a9u)|1u};
        var m=new Region{Width=n,Height=n,Wild=true,Seed=unchecked(Seed^0x5e512),
            Name="十万大山",Cells=new byte[n*n]};
        double a=w.Roll(628)/100d,b=w.Roll(628)/100d;
        // Ridgelines cut by three north-south trails, with a winding stream and fords.
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            double ridge=Math.Sin(.207*y+1.28*Math.Sin(.116*x+a)+b)+.48*Math.Cos(x*.29-y*.15+a);
            double water=Math.Abs(x-71-17*Math.Sin(y*.084+a)-4*Math.Cos(y*.24+b));
            double tree=Math.Sin(x*.18+y*.13+b)+Math.Cos(x*.09-y*.24+a);
            int edge=Math.Min(Math.Min(x,n-1-x),Math.Min(y,n-1-y));
            bool trail=edge is >=11 and <=13||Math.Abs((x+4*Math.Sin(y*.15+b))%36-18)<2.7||y%30 is 19 or 20 or 21;
            m.Cells[y*n+x]=(byte)(x<3||y<3||x>=n-3||y>=n-3?3:!trail&&water<2.3?0:
                !trail&&ridge>.77-.25*(1-y/(double)n)?3:tree+w.Roll(95)*.01>.42?2:1);
            if(edge is >=11 and <=13){
                m.Cells[y*n+x]=(byte)Ground.Grass;m.SuppressedTrees.Add(y*n+x);
            }
        }
        var species=DenKinds;
        for(int i=0;i<species.Length;i++){
            int k=species[i],depth=i/6;
            var (x,y)=DenRings[i];
            if(!LesserBoss(k)){x+=w.Roll(5)-2;y+=w.Roll(5)-2;}
            int c=y*n+x;
            for(int j=-6;j<=6;j++)for(int h=-6;h<=6;h++){
                if(j*j+h*h>31)continue;
                int cell=c+h+j*n;
                if(j*j+h*h<=12)m.Cells[cell]=(byte)(WildHabitat(k)==2?2:1);
                else if(j< -2)m.Cells[cell]=(byte)(WildHabitat(k) switch{0 or 1 or 6=>0,2=>2,_=>3});
            }
            // Keep a clear approach to the landmark, den mouth and shed material.
            foreach(int anchor in new[]{c-3,c,c+2+n})for(int j=-2;j<=3;j++)for(int h=-2;h<=3;h++){
                int cell=anchor+h+j*n;
                if(Math.Abs(h-j)>3||h+j is <-1 or >5)continue;
                m.SuppressedTrees.Add(cell);
                if(m.Cells[cell]==3&&h+j>=0)m.Cells[cell]=1;
            }
            m.Cells[c-3]=m.Cells[c+2+n]=1;
            w.Dens.Add(new(){Kind=k,Cell=c,Depth=depth,View=c-3,Detail=c+2+n});
        }
        foreach(var d in w.Dens)if(LesserBoss(d.Kind)){
            int radius=d.Kind==6?18:12;
            for(int j=-radius;j<=radius;j++)for(int h=-radius;h<=radius;h++){
                if(j*j+h*h>radius*radius)continue;
                int tile=d.Cell+j*n+h;
                m.Cells[tile]=1;m.SuppressedTrees.Add(tile);
            }
            // (column +1,row -2) projects to the collectible at (+96,-16).
            d.Detail=d.Cell+1-2*n;
        }
        foreach(var d in w.Dens){
            m.Cells[d.Cell]=m.Cells[d.View]=m.Cells[d.Detail]=(byte)Ground.Grass;
        }
        CarveMountainGates(m,w);
        m.CarveValleys(rim:3);
        m.Settle();Maps=[..Maps,m];
    }
    void SeedWilds(){
        var w=Mountains!;
        int limit=I("wildsLimit");
        foreach(int site in new[]{8,15,19,0,1,4,13,20})SpawnBeast(site);
        SeedPatrols(limit);
        while(w.Beasts.Count<limit)SpawnBeast(ChooseDen());
    }
    int ChooseDen(){
        var w=Mountains!;
        Span<int> populations=stackalloc int[24];populations.Clear();
        foreach(var b in w.Beasts)if(b.Dead<0)populations[b.Den]++;
        // A vacated guard post can be repopulated on the usual brood clock.
        // Include the visible death animation in the reservation.
        for(int i=0;i<w.Dens.Count;i++)if(LesserBoss(w.Dens[i].Kind)&&populations[i]==0&&
            !w.Beasts.Any(b=>b.Den==i)&&BossSpawn(i,345)>=0)return i;
        int first=w.Roll(24),index=-1,best=int.MaxValue;
        for(int j=0;j<24;j++){
            int i=(first+j)%24;
            if(LesserBoss(w.Dens[i].Kind))continue;
            int score=populations[i]*(w.Dens[i].Depth>=2?3:2)+(w.Patrols.Any(t=>t.Den==i)?8:0);
            if(score<best){index=i;best=score;}
        }
        return index;
    }
    void SpawnBeast(int index){
        var w=Mountains!;var d=w.Dens[index];var m=Maps[GreatWildMap];
        int cell=d.Cell;
        for(int n=0;n<16;n++){
            int k=d.Cell+w.Roll(7)-3+(w.Roll(7)-3)*m.Width;
            if(m.Land(k)&&m.Connected(k,d.Cell)&&!w.Beasts.Any(o=>o.Map==GreatWildMap&&o.Cell==k)
                &&(LesserBoss(d.Kind)||AwayFromBossCourts(m,k))){
                cell=k;break;
            }
        }
        int size=85+w.Roll(31),grade=Math.Min(3,d.Depth+(w.Roll(12)==0?1:0));
        if(LesserBoss(d.Kind)){
            if(w.Beasts.Any(o=>o.Den==index))throw new InvalidOperationException("据点已有小首领");
            size*=3;cell=BossSpawn(index,size);
            if(cell<0)throw new InvalidOperationException("无可用的首领出生位置");
        }
        w.Beasts.Add(new(){Id=++w.Serial,Den=index,Kind=d.Kind,Map=GreatWildMap,Cell=cell,From=cell,
            Scout=LesserBoss(d.Kind)?null:new(){Team=-1},
            Grade=grade,Size=size,Born=Tick,End=Tick+Year*(18+grade*16+(int)((uint)(w.Serial*7919+Seed)%39)),
            Stepped=Tick,NextStep=Tick+4+w.Roll(12),Dir=w.Roll(8),
            Title=LesserBoss(d.Kind)?"小首领":"游荡"});
    }
    int WildHome(Actor p)=>IsGreatWild(Area[p.Site])?Mountains!.Visits.GetValueOrDefault(p.Id)?.Origin??p.Birthplace:p.Site;
    void WildArrival(Actor p,Crossing trip){
        var w=Mountains!;
        if(IsGreatWild(Area[trip.To])){
            p.MountainEntry=0;
            int origin=trip.From;
            if(trip.Mode==Way.Flight){
                int map=Area[origin];int foot=Maps[map].CellAt(p.FromX,p.FromY);
                if(Maps[map].Land(foot))origin=Locate(map,foot);
            }
            w.Visits[p.Id]=new(){Origin=origin,Arrived=Tick};
            if(!p.History.Exists(f=>f.Tag==FactTag.WildEntry)){
                FactOf(p,Deed.Expedition,"初入十万大山，自"+Place(origin)+"抵达山中",personal:true,tag:FactTag.WildEntry);
                React(p,"这便是十万大山了。先记清来路，再看山里有什么。",ThoughtKind.TurningPoint);
            }
        }
        if(IsGreatWild(Area[trip.From])&&w.Visits.Remove(p.Id,out var visit)){
            p.MountainExit=0;
            p.NextWild=Tick+Year*2;w.Returned++;
            string gains=visit.Collected>0||visit.Slain>0?$"，此行亲手斩妖{visit.Slain}只，实收妖材{visit.Collected}份":"";
            if(visit.Rarities>0){
                int home=p.Bag.Medicines?.Count(u=>u.Map==GreatWildMap&&u.Tick>=visit.Arrived&&u.Formula==-1&&Medicine.Mountain(u.Kind))??0;
                gains+=$"，获山中特产{visit.Rarities}份，带回{home}份";
            }
            if(visit.ReturningWith is {Count:>0} companions&&(gains!=""||Tick-visit.Arrived>=6*Month))
                LifeEvent(p,Deed.Expedition,"与"+string.Join("、",companions.Select(Who))+"同历山中，各自启程后回到人界"+gains,
                    "同伴各走各的归路，也不知这会儿到了哪里。",companions:companions);
            else if(gains!="")FactOf(p,Deed.Expedition,"自十万大山还界"+gains,personal:true);
        }
    }
    void LeaveWilds(Actor p){
        var w=Mountains!;
        w.Visits.Remove(p.Id);
        foreach(var team in w.Patrols)if(team.Target==p.Id)StandDown(team);
        foreach(var b in w.Beasts)if(b.Target==p.Id)DropTarget(b);
    }
    int WildExit(Actor p,WildVisit trip){
        if(CombatFlightBlocked(p))return -1;
        int map=Area[trip.Origin];var m=Maps[map];
        int origin=Cell(trip.Origin),cell=m.Land(origin)?origin:m.FindLand(origin);
        return cell>=0&&CanReachByFlight(p,map,cell)?Locate(map,cell):-1;
    }
    public string ControlWildReturn(){
        if(Get(PossessedId) is not {} p||Mountains==null||!Mountains.Visits.TryGetValue(p.Id,out var trip))
            return "尚未入山";
        if(OnMap(p)<0)return "正在遁空途中";
        p.MountainExit=0;
        int dest=WildReturnDestination(p,trip);
        if(dest<0)return CombatFlightBlocked(p)?CombatFlightHint:"无可达的人界落脚处，请查看山界门与遁术距离";
        return ControlMove(Area[dest],Cell(dest));
    }
    bool FreeForWilds(Actor p)=>Free(p)&&p.Plan==null&&p.Party==null&&p.Cargo.Count==0&&
        p.TaskMine<0&&p.Alert==null&&p.Wards is not {Count:>0}&&!InCampaign(p);
    bool CanSetOutForWilds(Actor p)=>Tick>=p.NextWild&&p.End>Tick+Year&&!p.Mind.Interrupted&&
        C("crossChance")>0&&C("wildsVisit")>0&&!p.ReconsiderRoad&&!DueBeforeTalk(p)&&
        !(MemberOf(p) is {} sect&&RequiredDuty(sect,p))&&
        !(PrioritizesDose(p)&&RefiningBlock(p)=="");
    double MountainTripCost(Actor p,int gate){
        // Estimate the approach using this traveller's pace. The party still
        // has to walk the actual terrain, cross the gate and return to it.
        double years=gate<0?0:Distance(p.Site,gate)*TickRate/(WalkingPace(p)*Year);
        bool supplies=NeedsWildBlood(p);
        bool weak=WildStrength(p)<WildGuard(8)*1.1;
        double risk=weak?1.2:p.Rank==0?.55:0;
        // Gathering at the edge pays even when the den itself is too dangerous.
        bool fringe=gate>=0&&C("medicineEffort")>0;
        double profit=p.Withhold?0:(fringe?2.3:!weak&&p.Rank>=1?1.55:0)*StonePressure(p,StoneTarget(p))/100d;
        return Math.Log(1+years*years*.45)+risk*.75+LeisureCost(p)*.5-profit-
            (supplies?.8:p.Aim is Aspiration.Travel or Aspiration.Duel?.35:0);
    }
    // A den is a fixed landmark. Its normal guards are known, but a moving
    // animal and the state of a distant cache cannot be seen from the gate.
    double WildGuard(int kind){
        if(LesserBoss(kind))return BossPower*2;
        var form=Scouts[kind-8];
        return stageStats[form.Rank,form.Stage-1].Damage*form.Attack;
    }
    double WildGuard(int den,int kind){
        var patrol=Mountains!.Patrols.Find(s=>s.Den==den);
        return patrol==null?WildGuard(kind):patrol.Kinds.Sum(WildGuard);
    }
    double WildStrength(Actor p)=>FightingStats(p).Damage*(1-(WildFighters?.GetValueOrDefault(p.Id)?.Loss??0));
    // An empty bag is not an order to skip the outer dens. Seek blood on
    // a later trip to match spare bones, a core or an explicit prescription.
    static bool NeedsWildBlood(Actor p){
        int held=p.Bag.Doses(Medicine.Blood);
        return held<p.Bag.Doses(Medicine.Bone)||held<p.Bag.Doses(Medicine.Core)||
            p.SavedRecipe>0&&held<Medicine.Recipes[p.SavedRecipe-1].Needs(Medicine.Blood);
    }
    // A group must also be able to cover the member who takes the first hit.
    double OutingStrength(Outing o){
        double sum=0,weak=double.MaxValue;
        foreach(int id in o.Members){
            double power=WildStrength(Get(id)!);
            sum+=power;weak=Math.Min(weak,power);
        }
        return Math.Min(sum,weak*2.5);
    }
    int WildHuntingGround(int cell,double strength,int sight,bool blood,Outing? party,out int score){
        var m=Maps[GreatWildMap];var w=Mountains!;
        int target=-1;score=int.MaxValue;
        for(int index=0;index<w.Dens.Count;index++){
            var d=w.Dens[index];
            int distance=m.DistanceSquared(cell,d.Cell);
            if(distance<=9||distance>64*64||distance<=sight*sight&&d.Fresh>Tick||
               party?.Route.Any(s=>Cell(s)==d.Cell)==true||!m.Connected(cell,d.Cell))continue;
            double guard=WildGuard(index,d.Kind);
            if(strength<guard*1.1)continue;
            int cost=distance+(strength<guard*2?900:0)-(blood&&d.Depth>=2?3600:0);
            if(cost>=score)continue;
            score=cost;target=d.Cell;
        }
        return target;
    }
    int HuntingGate(Actor p,int fallback){
        double power=WildStrength(p);
        if(power<WildGuard(8)*1.1)return fallback;
        int best=int.MaxValue;
        foreach(int gate in MountainGates){
            if(WildHuntingGround(Cell(gate),power,0,NeedsWildBlood(p),null,out int score)<0||score>=best)continue;
            best=score;fallback=gate;
        }
        return fallback;
    }
    WildBeast? NativeQuarry(Actor guide,int cell,double strength,Outing? party){
        var m=Maps[GreatWildMap];int reach=Math.Min(Sense(guide),32),best=int.MaxValue;
        WildBeast? chosen=null;
        foreach(var b in Mountains!.Beasts){
            if(b.Dead>=0||b.Map!=GreatWildMap||b.Boss)continue;
            int distance=m.DistanceSquared(cell,b.Cell);
            if(distance>reach*reach||distance>=best||party?.Route.Any(s=>Cell(s)==b.Cell)==true||
               !m.Connected(cell,b.Cell)||!WildLine(b,guide))continue;
            double force=b.Scout is {Team:>=0}?WildGuard(b.Den,b.Kind):BeastForce(b);
            if(strength<force*1.1)continue;
            best=distance;chosen=b;
        }
        return chosen;
    }
    // Inexperienced visitors can gather a real herb near their landing.
    // No herb at this gate simply means an uneventful return.
    bool GatherOnFringe(Actor p){
        if(Tick<p.NextHerbs||C("medicineEffort")==0||MedicineBlock(p)!="")return false;
        int cell=ActualCell(p);
        bool fringe=EdgeDistance(Maps[GreatWildMap],cell)<=10;
        bool trade=!p.Withhold&&p.Available<StoneTarget(p);
        NearbyHerbs(GreatWildMap,cell,Math.Min(HerbRange(p),fringe?12:9),expeditionHerbs,readyOnly:true);
        if(trade)foreach(var spot in expeditionHerbs){
            if(spot.Specialty<0||fringe&&EdgeDistance(Maps[GreatWildMap],spot.Cell)>10||
                GatherMedicine(p,spot.Map,spot.Cell)!="")continue;
            p.NextHerbs=Tick+4*Month;
            if(!p.Moving)Set(p,Rest,8,"采得"+Medicine.Names[spot.Specialty]+"，准备带回出售");
            return true;
        }
        if(!fringe)return false;
        // Attend to a real prescription first. Avoid repeatedly picking slow
        // growing herbs simply because their patch is closest to a gate.
        int plan=DesiredRecipe(p);
        for(int pass=0;pass<2;pass++)foreach(var herb in expeditionHerbs){
            int held=p.Bag.Doses(herb.Kind);
            bool need=held<(plan>=0?Medicine.Recipes[plan].Needs(herb.Kind):0)||held<ForgeNeed(p,herb.Kind)+SavedForDose(p,herb.Kind);
            if(pass==0?!need:need||held>0)continue;
            if(EdgeDistance(Maps[GreatWildMap],herb.Cell)>7||GatherMedicine(p,herb.Map,herb.Cell)!="")continue;
            p.NextHerbs=Tick+4*Month;
            if(!p.Moving)Set(p,Rest,8,"采得灵草，准备还界");
            return true;
        }
        return false;
    }
    bool WildChoice(Actor p){
        if(!FreeForWilds(p))return false;
        var w=Mountains!;
        if(w.Visits.TryGetValue(p.Id,out var visit)){
            // After a kill the old branch skipped scavenging altogether.
            // Allow one short, visible detour, never an indefinite second hunt.
            if(visit.Slain>0&&!visit.SearchedDen&&!visit.Withdrawing&&!p.Withhold&&p.Available<StoneTarget(p)&&
               Tick-visit.Arrived<6*Month&&w.Fighters.GetValueOrDefault(p.Id)?.Loss is not >.4&&WildThreat(p)==null){
                if(GatherWild(p)==""){
                    visit.SearchedDen=true;
                    Set(p,Rest,8,"收好兽巢旁的遗材，准备带回出售");return true;
                }
                int cell=ActualCell(p),reach=Math.Min(16,Sense(p));
                int den=WildHuntingGround(cell,WildStrength(p),Sense(p),false,null,out _);
                if(den>=0&&Maps[GreatWildMap].DistanceSquared(cell,den)<=reach*reach&&
                   ErrandTrip(p,Locate(GreatWildMap,den),FieldErrand.Salvage,"斩妖后就近拾取遗材，准备回界交易")){
                    visit.SearchedDen=true;return true;
                }
            }
            if(visit.Collected>0&&Tick-visit.Arrived<4*Month&&w.Fighters.GetValueOrDefault(p.Id)?.Loss is not >.4&&
                WildThreat(p)==null&&GatherWildHerb(p))return true;
            if(visit.Slain==0&&visit.Rarities==0&&!visit.Withdrawing&&w.Fighters.GetValueOrDefault(p.Id)?.Loss is not >.4){
                int cell=ActualCell(p);
                double strength=WildStrength(p);
                if(visit.Collected==0&&GatherWild(p)==""){Set(p,Rest,8,"收好山中遗材，留神附近的妖兽");return true;}
                if(Tick-visit.Arrived<6*Month&&WildThreat(p)==null){
                    if(visit.Collected==0&&Tick-visit.Arrived<3*Month&&!p.Withhold&&p.Available<StoneTarget(p)&&
                        (p.Rank==0||strength<WildGuard(8)*1.1||!MountainGates.Contains(p.Site))&&GatherOnFringe(p))return true;
                    if(visit.Collected==0&&Tick-visit.Arrived<3*Month&&!p.Withhold&&p.Available<StoneTarget(p)){
                        int cache=WildHuntingGround(cell,strength,Sense(p),NeedsWildBlood(p),null,out _);
                        if(cache>=0&&Go(p,Locate(GreatWildMap,cache),"循兽迹往兽巢采材，带回交易"))return true;
                    }
                    if(NativeQuarry(p,cell,strength,null) is {} quarry){
                        if(StrikeBeast(p,quarry)==""){Set(p,Rest,8,"伺机围猎"+quarry.Name);return true;}
                        if(ApproachQuarry(p,quarry,cell))return true;
                    }
                    if(visit.Collected==0&&Tick-visit.Arrived<3*Month){
                        int den=WildHuntingGround(cell,strength,Sense(p),NeedsWildBlood(p),null,out _);
                        if(den>=0&&Go(p,Locate(GreatWildMap,den),"循兽迹寻取山中遗材"))return true;
                        if(GatherOnFringe(p))return true;
                    }
                }
            }
            // A healthy hunter can stay for the kill. Wounded, cautious and outmatched
            // travellers take the return leg instead of spending the whole year at a den.
            if(visit.Slain==0&&Tick-visit.Arrived<2*Month&&WildThreat(p) is {} foe&&
               w.Fighters.GetValueOrDefault(p.Id)?.Loss is not >.4&&
               FightingStats(p).Damage*(.7+BehaviorNature(p).Courage/100d)>=BeastForce(foe)*.75){
                Set(p,Rest,8,"紧盯"+foe.Name+"，伺机还击");return true;
            }
            int dest=WildReturnDestination(p,visit);
            if(dest>=0&&Go(p,dest,"历练已毕，还界"))return true;
            Set(p,Rest,Month,"归途超出遁术所及，暂避山野");return true;
        }
        if(!CanSetOutForWilds(p))return false;
        int gate=ClosestMountainGate(p,false);
        if(gate<0&&p.Rank<2)return false;
        if(w.Roll(10000)>=Odds(C("wildsVisit"),-MountainTripCost(p,gate))*100||!Chance(CrossingInterest(p)))return false;
        int entry=MountainGates.Count>0&&gate>=0?MountainGates[w.Roll(MountainGates.Count)]:-1;
        if(entry>=0){
            entry=HuntingGate(p,entry);
            // A failed gathering or blocked approach also costs preparation
            // time. Successful return still sets the full two-year interval.
            p.NextWild=Tick+Year;
            string reason=!p.Withhold&&p.Available<StoneTarget(p)?
                p.Rank==0?"赴十万大山外围采集珍材，带回出售":"赴十万大山采材猎妖，筹措灵石":"前往界门，赴十万大山历练";
            return TryMountainOuting(p,entry)||Go(p,entry,reason);
        }
        if(p.Rank<2)return false;
        int depth=Math.Clamp(p.Rank-2+(w.Roll(100)<BehaviorNature(p).Curiosity*.4?1:0),0,3);
        int start=w.Roll(6);
        for(int i=0;i<6;i++){
            var d=w.Dens[depth*6+(start+i)%6];
            if(d.Fresh>Tick)continue;
            if(!CanReachByFlight(p,GreatWildMap,d.Cell))continue;
            if(Go(p,Locate(GreatWildMap,d.Cell),"赴十万大山寻觅妖兽遗材")){
                FactOf(p,Deed.Expedition,"遁往十万大山历练，探寻兽巢",personal:true);
                return true;
            }
        }
        return false;
    }
}
