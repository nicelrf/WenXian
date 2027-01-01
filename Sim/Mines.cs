using System.Text.Json.Serialization;
namespace WenXian.Sim;

public record Deposit(int Peak,int Entrance,int Grade,int Size);
public record Cargo(int Mine,int Recipient,int Amount,int Wage,int Missing,int Witness);
public record MiningDecision(int Sect,int Leader,MineNews News,bool Willing,long Next);
public record Consent(int Applicant,int Respondent,int Leader,bool Yes,long Expires);
public sealed class Mine {
    public int Site,Mouth,Grade,Size,Remaining,Manager=-1,Quote,Last=-1;
    public long Refill,Confer;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int NewsRevision;
    public bool Placed;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Claimed;
    public List<int> Workers=[],Queue=[],Flags=[],Guards=[],Banned=[];
    public List<Consent> Replies=[];
    public SortedDictionary<int,long> WatchUntil=[];
    [JsonIgnore] internal int Approaching;
    [JsonIgnore] public int Capacity=>(Grade switch{0=>9,1=>6,2=>3,_=>1})*(3+Size);
    [JsonIgnore] public int Full=>(Grade switch{0=>800,1=>400,2=>160,_=>40})*(3+Size)*World.Year;
    [JsonIgnore] public string Name=>(Size switch{0=>"小型",1=>"中型",_=>"大型"})+"次中上极"[Grade]+"品灵石矿";
}
public sealed partial class Actor {
    [field:JsonInclude,JsonPropertyName("inMine")]
    [JsonIgnore,JsonPropertyName(nameof(InMine))] public int InMine {get;set{field=value;ChangedActivity();}}=-1;
    [field:JsonInclude,JsonPropertyName("queueMine")]
    [JsonIgnore,JsonPropertyName(nameof(QueueMine))] public int QueueMine {get;set{field=value;ChangedActivity();}}=-1;
    [field:JsonInclude,JsonPropertyName("taskMine")]
    [JsonIgnore,JsonPropertyName(nameof(TaskMine))] public int TaskMine {
        get;
        set{
            field=value;
            if(value>=0&&Activity is {} watch)watch.MineTrips[ActivitySlot>>6]|=1UL<<ActivitySlot;
        }
    }=-1;
    public int Shift,Percent,Employer=-1,Worked,ShiftStones;
    public long MineFraction,LastSurvey;
    public long MineRetryAt;
    [field:JsonInclude,JsonPropertyName("trapped")]
    [JsonIgnore,JsonPropertyName(nameof(Trapped))] public bool Trapped {get;set{field=value;ChangedActivity();}}
    public bool Seize,Guard;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool MineExitPending;
    [JsonIgnore] internal long MineExitedAt {get;set{field=value;ChangedActivity();}}=-1;
    public List<Cargo> Cargo=[];
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int OreCredit;
    // Present only during the same-tick transaction. Navigation keeps the outside foot.
    [JsonIgnore] internal Interior? Unloading {get;set{field=value;ChangedActivity();}}
    public Dictionary<int,MiningDecision> Reports=[];
    public int Assault=-1;
}
public sealed partial class Region {
    public int Entrance(int peak,HashSet<int> mouths)=>MineValley(peak,mouths,false);
    internal int MineValley(int peak,HashSet<int> mouths,bool paint,int preferred=-1,bool rescue=false,Foothills? foothills=null){
        if((uint)peak>=Cells.Length)return -1;
        if(OpenGround(preferred)&&DistanceSquared(peak,preferred) is 1 or 2&&!mouths.Contains(preferred)&&
           !OccupiedPlots.Contains(preferred)&&TraceMineValley(peak,preferred,paint,foothills))return preferred;
        // The peak and seed choose a face, independent of the viewer. Preview,
        // placement and a replacement entrance use the same ordering.
        uint h=unchecked((uint)(peak*15485863+Seed));
        h=(h^(h>>16))*0x7feb352du;
        ReadOnlySpan<int> sides=[1,3,0,2,5,6,4,7];
        int emergency=-1;
        for(int i=0;i<8;i++){
            int k=Adjacent(peak,sides[((int)(h>>29)+i)&7]);
            if(k==preferred||!OpenGround(k)||mouths.Contains(k)||OccupiedPlots.Contains(k))continue;
            if(TraceMineValley(peak,k,paint,foothills))return k;
            // When the player floods an existing mine, even a single dry
            // foothold lets trapped workers out. Never seed a mine this way.
            if(rescue&&emergency<0)emergency=k;
        }
        return emergency;
    }
    internal IEnumerable<Deposit> PlaceMines(IEnumerable<Deposit> proposals,HashSet<int> peaks,HashSet<int> mouths){
        foreach(var d in proposals){
            if((uint)d.Peak>=Cells.Length||Cells[d.Peak]!=(byte)Ground.Peak||
                peaks.Contains(d.Peak)||OccupiedPlots.Contains(d.Peak))continue;
            int door=MineValley(d.Peak,mouths,true,d.Entrance);
            if(door<0)continue;
            peaks.Add(d.Peak);mouths.Add(door);
            yield return d with{Entrance=door};
        }
    }
    public Deposit? SurveyMine(int peak,int grade,int size,IEnumerable<int>? reserved=null){
        if((uint)peak>=Cells.Length||Manual.Any(v=>v.Peak==peak)||OccupiedPlots.Contains(peak))return null;
        var mouths=new HashSet<int>(Manual.Select(v=>v.Entrance));if(reserved!=null)mouths.UnionWith(reserved);
        int k=Entrance(peak,mouths);if(k<0||mouths.Contains(peak))return null;
        var rng=new Random(Seed^peak^Revision);
        return new(peak,k,grade<0?rng.Next(4):grade,size<0?rng.Next(3):size);
    }
}
public sealed partial class World {
    public SortedList<int,Mine> Mines=[];
    internal int MineFlagRevision;
    // The UI tracks all flags, but a late report must be ordered against
    // changes to its own mine. Terrain edits can also replace the same peak.
    void MineFlagChanged(Mine v){MineFlagRevision++;v.NewsRevision++;}
    MineNews MineObservation(Mine v)=>new(v.Site,v.Mouth,v.Grade,v.Manager,Tick,[..v.Flags],
        ((long)Maps[Area[v.Site]].Revision<<32)|(uint)v.NewsRevision);
    static bool NewerMineNews(MineNews n,MineNews old)=>n.Seen>old.Seen||n.Seen==old.Seen&&n.Revision>old.Revision;
    // Count commitments before departure, including orders issued earlier this tick.
    long countedApproaches=-1;
    readonly Dictionary<int,Mine> shiftMines=new();
    void CountMineTrips(){
        if(countedApproaches==Tick)return;
        // Rebuild from the current mine roster while resetting counts.
        // Thousands of walkers can be heading to the same few mouths.
        shiftMines.Clear();
        foreach(var (site,m) in Mines){m.Approaching=0;shiftMines.Add(site,m);}
        // Assignments set a bit immediately. Retire stale bits on this
        // ordered pass, retaining the live count and same-tick reservations.
        // Births or deaths may have shifted slots since the last activity sync.
        if(rowCount!=People.Count||rowSeq!=Seq){
            foreach(var a in People)
                if(a.TaskMine>=0&&shiftMines.TryGetValue(a.TaskMine,out var m))m.Approaching++;
        }else for(int word=0;word<activity.MineTrips.Length;word++){
            ulong bits=activity.MineTrips[word];
            while(bits!=0){
                int slot=(word<<6)+System.Numerics.BitOperations.TrailingZeroCount(bits);
                bits&=bits-1;
                if(slot>=rowCount||People[slot].TaskMine<0)activity.MineTrips[word]&=~(1UL<<slot);
                else if(shiftMines.TryGetValue(People[slot].TaskMine,out var mine))mine.Approaching++;
            }
        }
        countedApproaches=Tick;
    }
    bool RoomForShift(Mine v){
        CountMineTrips();
        // Reserve work positions, not space on the road to the mine.
        return v.Workers.Count+v.Queue.Count+v.Approaching<v.Capacity;
    }
    bool MineApproachOnFoot(Actor p)=>p.TaskMine>=0&&p.Act==Work.Wander&&p.Mode==Way.Field&&
        p.Target>=0&&p.OwnJourney&&p.Party==null&&p.AirStep<0&&!IsPossessed(p)&&
        Mines.TryGetValue(p.TaskMine,out var shift)&&shift.Mouth==p.Target;
    bool AtMineDoor(Actor p,int mouth,double x,double y){
        int map=Area[mouth];
        if(map!=Area[p.Site])return false;
        var door=Sites[mouth];
        return CellsApart(x-door.X,y-door.Y)<=1.5&&Maps[map].LandSegment(x,y,door.X,door.Y)&&
            GroundClear(map,x,y,door.X,door.Y)&&!ArrayWall(map,x,y,door.X,door.Y,p);
    }
    void RestMineRoute(Actor p){
        p.TaskMine=-1;p.Guard=p.Seize=false;
        // Try a different activity before revisiting a blocked pass. Keep any
        // cargo intact. Stagger the return even when a whole shift was stopped.
        p.MineRetryAt=Tick+Year+IdentityRoll(p.Id,p.Site,91)%(Year/2);
    }
    int VaultSite(Cargo load){
        int recipient=load.Recipient;
        if(recipient<0&&Mines.TryGetValue(load.Mine,out var mine))recipient=mine.Manager;
        return Sects.TryGetValue(recipient,out var s)?VaultSite(s):-1;
    }
    int VaultSite(Sect s){
        if(s.Buildings.Find(b=>b.Kind==Hall.Store) is not {} b)return -1;
        int map=Area[s.Site];
        return Locate(map,b.Cell(Maps[map],s.Site));
    }
    // Check the return route, independent of the number of loads in transit.
    bool CanBringOre(Actor p,Mine v,Sect? employer){
        var court=employer??Sects.GetValueOrDefault(v.Manager);
        if(court==null)return true;
        int site=VaultSite(court);
        if(site<0||v.Mouth<0)return false;
        if(Area[v.Mouth]!=Area[site])return p.Rank>=2&&Distance(v.Mouth,site)<=FlightLeft(p,Way.Escape)+1e-8;
        int map=Area[site];var m=Maps[map];
        if(Houses(map) is not {} houses)return true;
        int start=Cell(v.Mouth),goal=Cell(site);
        var a=m.Point(start);var b=m.Point(goal);
        int from=houses.Approach(m,start,a.X,a.Y,true),to=houses.Approach(m,goal,b.X,b.Y,false);
        if(!m.Land(from)||!m.Land(to))return false;
        if(LocalFlight(p)&&FlightForDistance(p,SpanLength(from,to,m.Width))!=Way.Road)return true;
        if(!m.Connected(from,to))return LocalFlight(p)&&(p.Site!=v.Mouth||Next(p,site)>=0);
        return from==to||houses.OreRoad(landSearch,from,to);
    }
    // Retain site order within each map. Only peak coordinates are fixed;
    // a new entrance, manager or flag is observed directly on the live mine.
    readonly record struct MinePoint(Mine Ore,int X,int Y);
    List<MinePoint>[]? visibleOres;
    int indexedOres;
    // Index a peak in all observer blocks within 32 cells, in the same
    // order as MapOres. ObserveField still checks the exact circle and reads
    // the live mine. Longer ranges keep the ordered whole-map traversal.
    List<MinePoint>?[][] nearbyOres=[];
    ReadOnlySpan<MinePoint> MineCandidates(int map,int x,int y,int radius){
        var all=MapOres(map);
        if(radius>32||all.Count<16)return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(all);
        int stride=(Maps[map].Width+31)/32;
        return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(nearbyOres[map][(y>>5)*stride+(x>>5)]);
    }
    List<MinePoint> MapOres(int map){
        if(visibleOres!=null&&indexedOres==Mines.Count)return visibleOres[map];
        visibleOres=new List<MinePoint>[Maps.Length];
        for(int i=0;i<Maps.Length;i++)visibleOres[i]=[];
        foreach(var ore in Mines.Values){
            int area=Area[ore.Site],cell=Cell(ore.Site),width=Maps[area].Width;
            visibleOres[area].Add(new(ore,cell%width,cell/width));
        }
        nearbyOres=new List<MinePoint>?[Maps.Length][];
        for(int i=0;i<Maps.Length;i++){
            if(visibleOres[i].Count<16)continue;
            int cols=(Maps[i].Width+31)/32,rows=(Maps[i].Height+31)/32;
            var blocks=nearbyOres[i]=new List<MinePoint>?[cols*rows];
            foreach(var point in visibleOres[i]){
                int col=point.X>>5,row=point.Y>>5;
                for(int y=Math.Max(0,row-1);y<=Math.Min(rows-1,row+1);y++)
                for(int x=Math.Max(0,col-1);x<=Math.Min(cols-1,col+1);x++)
                    (blocks[y*cols+x]??=[]).Add(point);
            }
        }
        indexedOres=Mines.Count;
        return visibleOres[map];
    }
    static readonly int[] budgets=[25,20,40,25,25,20,35,20,40,35,50,40,40,25,45,30];
    public Mine? MineAt(int map,int cell)=>Maps[map].Addresses.TryGetValue(cell,out int id)?Mines.GetValueOrDefault(id):null;
    internal Mine AddOre(int map,Deposit d,bool placed=true){
        var v=new Mine{Site=Locate(map,d.Peak),Mouth=Locate(map,d.Entrance),Grade=d.Grade,Size=d.Size,Placed=placed};
        v.Remaining=v.Full;Mines.Add(v.Site,v);visibleOres=null;return v;
    }
    List<(int Map,Deposit Ore,bool Placed)> SeedOres(){
        List<(int,Deposit,bool)> ores=[];
        for(int map=0;map<Maps.Length;map++){
            if(IsGreatWild(map))continue;
            var m=Maps[map];var rng=new Random(m.Seed^153019);
            HashSet<int> mouths=[],placed=[];
            if(m.Manual.Count!=0){
                m.Manual=m.PlaceMines(m.Manual,placed,mouths).ToList();
                foreach(var d in m.Manual)ores.Add((map,d,true));
            }
            foreach(var (k,entry,interior) in m.NaturalOreSites(C("mineDensity"),placed,mouths)){
                int roll=rng.Next(100);
                int grade=interior?(roll<77?2:3):(roll<60?0:roll<86?1:roll<97?2:3);
                ores.Add((map,new(k,entry,grade,rng.Next(3)),false));
            }
        }
        return ores;
    }
    public int MineBudget(Actor p){
        var n=p.Temper;
        // Soft time budget only. Quarters, pay, yield and required duty stay fixed.
        double share=BlendNature(budgets[p.Type],20+.20*n.Discipline+.10*n.Prudence);
        return (int)Math.Round(Year*share/100);
    }
    public double MineYield(Actor p,Mine v)=>(40<<(2*p.Rank+v.Grade))*C("yield"+v.Grade);
    public int Quota(Sect s)=>SectPower(s) is double n&&n>0?Math.Max(1,(int)Math.Sqrt(n/640)):0;
    public double ClaimWeight(Sect s){
        int limit=Quota(s),count=Mines.Values.Count(v=>v.Flags.Contains(s.Site));
        return 2/(1+Math.Max(0,count+1-limit)/(double)Math.Max(1,limit));
    }
    int PriceFor(Sect s,Mine v)=>Get(s.Leader) is {} a?Math.Clamp(10+(int)Ambition(a)/4+v.Grade*3+(s.Stones<100?5:0)+v.Workers.Count/2,5,65):20;
    public bool ApplyJoint(Sect s,Mine v){
        if(v.Flags.Contains(s.Site)||Get(s.Leader) is not {} a)return false;
        if(v.Flags.Any(k=>AtWar(s,Sects[k])))return false;
        // One cached vote per incumbent. Prior consent cannot outlive a
        // change of chief or the expiry of one of the individual consents.
        bool agreed=true;
        foreach(int id in v.Flags){
            var other=Sects[id];
            if(Get(other.Leader) is not {} p)return false;
            var reply=v.Replies.Find(d=>d.Applicant==s.Site&&d.Respondent==id&&d.Leader==p.Id&&d.Expires>Tick);
            if(reply==null){
                var n=p.Temper;
                var edge=Relations(id,s.Site);
                double offer=50+p.Affinity(a.Id)/2+(edge.Allied?40:0)+edge.Trust*.25-Calling(p)/2;
                bool yes=Chance(PersonalChance(offer,50+.15*(p.Values[7]-50),.4*n.Trust+.35*n.Giving+.25*(100-n.Authority)));
                v.Replies.RemoveAll(d=>d.Applicant==s.Site&&d.Respondent==id);
                v.Replies.Add(reply=new(s.Site,id,p.Id,yes,Tick+Year*(yes?10:5)));
                if(!yes){
                    string refusal=ChangeStanding(edge,$"{other.Name}未允共采{v.Name}",-2);
                    CourtEvent(s,$"{s.Name}申请共采，{refusal}",p.Id,other);
                }
            }
            agreed&=reply.Yes;
        }
        return agreed;
    }
    bool ProtectsFlag(Sect s,int site)=>Sects.TryGetValue(site,out var other)&&Treaty(s,other) is {} r&&
        (Bound(s,other)||r.PeaceUntil>Tick||r.Trust>=60);
    public bool RaiseFlag(Actor p,Mine v,bool seize=false){
        if(!Free(p)||MemberOf(p) is not {} s||v.Mouth!=p.Site||v.Flags.Contains(s.Site)||Get(s.Leader) is not {} leader)return false;
        var former=v.Flags.Select(site=>Sects[site].Id).ToArray();
        // An agreement or a new flag may have appeared during the march.
        if(seize&&v.Flags.Any(site=>ProtectsFlag(s,site)))seize=false;
        if(seize&&v.Flags.Count>0){
            foreach(int id in v.Guards.ToArray()){
                if(Get(id) is not {} g||g.Site!=v.Mouth||g.Moving||MemberOf(g) is not {} owner||!v.Flags.Contains(owner.Site)){
                    v.Guards.Remove(id);v.WatchUntil.Remove(id);continue;
                }
                Conflict(owner,s,"争夺矿脉",v.Mouth);
                if(g.Encounter!=null)return false;
                if(g.Act!=Work.Heal&&Might(g)>=Might(p)*.7){
                    if(Challenge(p,g,DuelMotive.Spar)!=null){p.Assault=v.Site;return false;}
                    if(Might(g)*(80+Pick(41))>=Might(p)*(80+Pick(41))){
                        FactOf(p,Deed.Membership,"未能突破守矿修士的阻拦，暂退");return false;
                    }
                }
                v.Guards.Remove(id);v.WatchUntil.Remove(id);g.Guard=false;Go(g,g.Home,"守矿失利，退守山门");
            }
            foreach(int old in v.Flags)if(Sects[old].Roster.Any(id=>Get(id) is {} witness&&Within(witness,p,Sense(witness))))Conflict(Sects[old],s,"矿口易帜",v.Mouth);
            v.Flags.Clear();v.Replies.Clear();v.Manager=-1;
            foreach(int id in v.Workers.ToArray())if(Get(id) is {Employer:>=0} worker&&Chance(Ambition(leader)))FinishShift(worker,v);
        }else if(v.Flags.Count>0){
            if(!ApplyJoint(s,v))return false;
            foreach(int site in v.Flags)
                ChangeStanding(Relations(s.Site,site),$"议定共采{v.Name}，{p.Name}到场立旗",5);
        }
        TraceMineStage(p,v,former.Length==0?"claim":seize?"seize":"share");
        v.Flags.Add(s.Site);
        MineFlagChanged(v);
        v.Replies.RemoveAll(r=>r.Applicant==s.Site);
        if(v.Flags.Count==1){v.Manager=s.Site;v.Quote=PriceFor(s,v);v.Confer=0;}
        BindManager(v);
        var news=MineObservation(v);LearnMine(p,news);ReportMine(p,s,news);
        string label=former.Length==0?"占矿":seize?"夺矿":"共采";
        string prior=string.Join("、",former.Select(id=>Dynasties[id].Name));
        bool first=former.Length==0&&!v.Claimed&&!Annals.Exists(e=>e.Site==v.Mouth&&e.Category==""&&e.Text.Contains("立旗占领"));
        v.Claimed=true;
        string action=first?"率先在"+v.Name+"立旗，占下矿脉":former.Length==0?"在无主的"+v.Name+"立旗":
            seize?"从"+prior+"手中夺下"+v.Name:"与"+prior+"共采"+v.Name;
        RememberEvent(v.Mouth,s.Name+"的"+p.Name+action,"宗门",p.Id,s.Id,former.FirstOrDefault(),
            category:label,others:former.Length>1?former[1..]:null);
        FactOf(p,Deed.Membership,"为"+s.Name+action,personal:true);
        return true;
    }
    public void RemoveFlag(Sect s,Mine v){
        if(!v.Flags.Remove(s.Site))return;
        MineFlagChanged(v);
        v.Claimed=true;
        v.Guards.RemoveAll(id=>{
            if(!s.Roster.Contains(id))return false;
            v.WatchUntil.Remove(id);return true;
        });
        v.Replies.RemoveAll(r=>r.Respondent==s.Site||r.Applicant==s.Site);
        if(v.Manager!=s.Site&&v.Manager!=-1)return;
        v.Manager=-1;
        if(v.Flags.Count==0){v.Quote=0;v.Confer=0;return;}
        var highest=v.Flags.GroupBy(i=>SectPower(Sects[i])).OrderByDescending(g=>g.Key).First().ToList();
        if(highest.Count==1){v.Confer=0;v.Manager=highest[0];v.Quote=PriceFor(Sects[v.Manager],v);BindManager(v);}
        else v.Confer=Tick+Month;
    }
    void BindManager(Mine v){
        if(v.Manager<0)return;
        foreach(var p in People)for(int i=0;i<p.Cargo.Count;i++){
            var c=p.Cargo[i];
            if(c.Mine==v.Site&&c.Recipient<0)p.Cargo[i]=c with{Recipient=v.Manager};
        }
    }
    void ResolveGuard(Actor attacker,Actor guard,Actor? winner){
        if(attacker.Assault<0)return;
        int mine=attacker.Assault;attacker.Assault=-1;
        if(winner!=attacker||!Mines.TryGetValue(mine,out var v))return;
        v.Guards.Remove(guard.Id);v.WatchUntil.Remove(guard.Id);
        attacker.TaskMine=mine;attacker.Seize=true;
        FactOf(attacker,Deed.Membership,"击退守矿修士"+guard.Name+"，继续争夺矿口");
    }
    public bool QueueShift(Actor p,Mine v,bool accept){
        if(!Free(p)||p.Plan!=null||p.Site!=v.Mouth||p.QueueMine>=0||v.Workers.Count>=v.Capacity||v.Remaining==0||v.Banned.Contains(p.Id)||
            (MemberOf(p) is {} s?!v.Flags.Contains(s.Site):v.Flags.Count>0&&!accept))return false;
        var foot=MotionAt(p);var door=Sites[v.Mouth];
        if(foot.Airborne||CellsApart(foot.X-door.X,foot.Y-door.Y)>1.5)return false;
        p.QueueMine=v.Site;p.Percent=v.Quote;v.Queue.Add(p.Id);TraceMineStage(p,v,"queue");Set(p,Work.Rest,1,"抵达矿口，登记本班矿位");return true;
    }
    double QuoteWill(Actor p,double basis){
        var n=p.Temper;
        return PersonalChance(basis,50+.10*(p.Values[5]-50),.40*n.Trust+.30*n.Giving+.30*n.Discipline);
    }
    void FillShifts(Mine v){
        if(v.Mouth<0||v.Remaining<=0)return;
        foreach(int id in v.Queue.ToArray()){
            var p=Get(id);
            if(p!=null&&p.Site==v.Mouth&&p.QueueMine==v.Site&&!p.Moving&&p.Encounter==null&&p.Plan==null&&!v.Banned.Contains(id)&&
                (MemberOf(p) is {} s?v.Flags.Contains(s.Site):p.Percent==v.Quote||Chance(QuoteWill(p,95-v.Quote)))){
                p.Percent=v.Quote;continue;
            }
            v.Queue.Remove(id);
            if(p!=null)p.QueueMine=-1;
        }
        while(v.Workers.Count<v.Capacity&&v.Queue.Count>0){
            int id=0,idx=v.Flags.IndexOf(v.Last);
            for(int i=1;id==0&&i<=v.Flags.Count;i++){
                int flag=v.Flags[(idx+i)%v.Flags.Count];
                id=v.Queue.Find(x=>MemberOf(Get(x)!)?.Site==flag);
                if(id>0){v.Last=flag;break;}
            }
            if(id==0)id=v.Queue[0];
            var p=Get(id)!;
            v.Queue.Remove(id);v.Workers.Add(id);
            p.QueueMine=-1;p.InMine=v.Site;p.Employer=MemberOf(p)?.Site??-1;
            p.Percent=p.Employer<0?v.Flags.Count==0?0:v.Quote:70;p.Shift=p.ShiftStones=0;
            TraceMineStage(p,v,"work");
            Set(p,Work.Rest,3*Month,"从山脚入洞采矿");
        }
        // Only simultaneous applications compete, retaining the joint
        // operators' rotation. Nobody queues outside for a later shift.
        foreach(int id in v.Queue){
            var p=Get(id)!;p.QueueMine=-1;
            if(!IsPossessed(p))RestMineRoute(p);
            TraceMineStage(p,v,"full");
            Set(p,Work.Rest,1,"这班矿位已满，另谋生计");
        }
        v.Queue.Clear();
    }
    // FinishShift removes the active miner. Keep the original worker order
    // until this pass ends, without allocating a snapshot for every deposit.
    readonly List<int> shiftWorkers=[];
    void ExpireMineGuards(Mine v){
        v.Guards.RemoveAll(id=>{
            if(Get(id) is {} g&&g.Site==v.Mouth&&!g.Moving&&!g.BusyField&&MemberOf(g) is {} gs&&
                v.Flags.Contains(gs.Site)&&v.WatchUntil.GetValueOrDefault(id,long.MaxValue)>Tick)return false;
            v.WatchUntil.Remove(id);return true;
        });
    }
    void WorkMines(){
        if(Tick%Year==1)foreach(var p in People)p.Worked=0;
        foreach(var v in Mines.Values){
            if(v.Guards.Count>0)ExpireMineGuards(v);
            if(v.Confer>0&&Tick>=v.Confer&&v.Flags.Count>0){
                v.Manager=v.Flags.OrderByDescending(i=>SectPower(Sects[i])).ThenByDescending(i=>Get(Sects[i].Leader) is {} leader?Ambition(leader):0).First();
                MineFlagChanged(v);v.Confer=0;v.Quote=PriceFor(Sects[v.Manager],v);BindManager(v);
            }
            if(v.Refill>0&&v.Refill<=Tick){v.Remaining=v.Full;v.Refill=0;}
            if(v.Mouth<0)continue;
            if(v.Remaining==0)continue;
            if(v.Queue.Count>0)FillShifts(v);
            if(v.Workers.Count==0)continue;
            shiftWorkers.Clear();shiftWorkers.AddRange(v.Workers);
            foreach(int id in shiftWorkers){
                var p=Get(id)!;
                if(p.MineExitPending||p.Trapped)continue;
                p.Worked++;p.Shift++;p.MineFraction+=(long)Math.Round(MineYield(p,v)*10);
                p.ShiftStones+=(int)(p.MineFraction/(Year*10));p.MineFraction%=Year*10;
                if(--v.Remaining==0){
                    v.Refill=Tick+10*Year;
                    foreach(int miner in v.Workers.ToArray())FinishShift(Get(miner)!,v);
                    foreach(int waiter in v.Queue)Get(waiter)!.QueueMine=-1;
                    v.Queue.Clear();break;
                }
                if(p.Shift>=3*Month)FinishShift(p,v);
            }
        }
    }
    void LeaveMine(Actor p){
        if(Mines.TryGetValue(p.InMine,out var v))v.Workers.Remove(p.Id);
        if(Mines.TryGetValue(p.QueueMine,out var q)){
            q.Queue.Remove(p.Id);
        }
        p.QueueMine=p.InMine=-1;p.Trapped=p.MineExitPending=false;
    }
    public void FinishShift(Actor p,Mine v){
        if(p.InMine!=v.Site)return;
        TraceMineStage(p,v,"finish");
        p.MineExitPending=true;
        if(!p.Trapped)p.Why="采掘已结束，准备出洞交割";
    }
    void WorkMineExits(){
        foreach(var mine in Mines.Values){
            if(mine.Mouth<0||mine.Workers.Count==0)continue;
            shiftWorkers.Clear();shiftWorkers.AddRange(mine.Workers);
            foreach(int id in shiftWorkers){
                if(Get(id) is not {MineExitPending:true,Trapped:false} person)continue;
                if(MineExitFoot(person,mine,out var foot)){
                    int map=Area[mine.Mouth];
                    StandAtFoot(person,map,Maps[map].CellAt(foot.X,foot.Y),foot);
                    person.MineExitedAt=Tick;
                    CompleteMineShift(person,mine);
                }
            }
        }
    }
    // Unavoidable ore income must survive a full purse. Claim the balance after spending.
    void CreditOre(Actor p,long amount){
        long due=p.OreCredit+amount;
        int paid=(int)Math.Min(due,int.MaxValue-p.Stones);
        p.Stones+=paid;due-=paid;
        // A second full purse is the maximum retained credit. Keep any excess at this site.
        if(due>int.MaxValue)LeaveOre(p.Site,due-int.MaxValue);
        p.OreCredit=(int)Math.Min(int.MaxValue,due);
    }
    void LeaveOre(int site,long amount){
        if(!Estates.TryGetValue(site,out var here))Estates[site]=here=[];
        while(amount>0){
            int part=(int)Math.Min(int.MaxValue,amount);
            here.Add(new Estate(0,site,part,new()));amount-=part;
        }
    }
    // Flood and air rescue set the miner down at their own safe destination.
    void CompleteMineShift(Actor p,Mine v){
        if(p.InMine!=v.Site)return;
        int total=p.ShiftStones,recipient=p.Employer<0?v.Manager:p.Employer;
        int due=(int)((long)total*p.Percent/100),wage=p.Employer<0?0:total-due;
        int witness=v.Guards.Concat(v.Workers).FirstOrDefault(id=>id!=p.Id&&Get(id) is {} g&&(MemberOf(g)?.Site==recipient||Chance(20+g.Affinity(Sects.GetValueOrDefault(recipient)?.Leader??0)/2)));
        int theft=0;
        if(p.Employer<0){
            var n=p.Temper;
            // Keeping a discovery quiet and stealing an agreed share are distinct.
            double integrity=.40*n.Score(Work.Keep)+.25*n.Honesty+.20*n.Fairness+.15*n.Giving;
            // A firm commitment to the agreed share takes theft off the table,
            // even without a witness. A pledge never changes the quote or yield.
            if(!IsPossessed(p)&&due>0&&recipient>=0&&BlendNature(50,integrity)<62){
                double opportunity=7+(p.Available<50?8:0)-
                    (witness>0?12:0)+Math.Clamp(Math.Log(Power(p)/(SectPower(Sects[recipient])+1)),-10,10);
                if(Chance(PersonalChance(opportunity,50,100-integrity)))theft=Chance(50)?due:due/2;
            }
            CreditOre(p,(long)total-due+theft);
        }
        if(theft>0)Shape(p,Experience.Interest,"贪婪",$"私吞应交矿款{theft}枚",other:Sects[recipient].Leader);
        if(due+wage>0)p.Cargo.Add(new(v.Site,recipient,due-theft,wage,theft,witness));
        TraceOrePayment(p,v,total,due,wage,theft);
        LeaveMine(p);p.ShiftStones=0;p.MineRetryAt=0;
        Set(p,Work.Rest,1,$"出洞，采得{total}枚灵石"+(due>0?"，准备送缴":p.OreCredit>0?$"。行囊已满，尚有{p.OreCredit}枚待领":"，收入行囊"));
        FactOf(p,Deed.Craft,p.Why);
    }
    double Strictness(Actor leader){
        var n=leader.Temper;
        return Ambition(leader)+BlendNature(0,.38*(50-n.Mercy)+.12*(n.Discipline-50));
    }
    public bool DeliverCargo(Actor p,Cargo load){
        if(!p.Cargo.Contains(load)||!Free(p))return false;
        int recipient=load.Recipient;
        if(recipient<0&&Mines.TryGetValue(load.Mine,out var mine)){
            recipient=mine.Manager;if(recipient<0&&mine.Flags.Count>0)return false;
        }
        if(!Sects.TryGetValue(recipient,out var s)){CreditOre(p,(long)load.Amount+load.Wage);p.Cargo.Remove(load);return true;}
        int site=VaultSite(s);if(site<0)return false;
        if(p.Site!=site){
            if(p.MineRetryAt>Tick||p.Plan!=null)return false;
            if(p.MineRetryAt>0&&TryOreRide(p,s,site))return true;
            if(Go(p,site,"亲运采矿所得，前往"+s.Name+"库房",JourneyPurpose.Mining))return true;
            RestMineRoute(p);return false;
        }
        var door=Outside(site);
        int map=Area[site];var m=Maps[map];
        // A site can be shared by several exterior feet. A walker stopped short
        // of the actual approach must finish that last stretch before entering.
        var foot=MotionAt(p);
        double dx=foot.X-door.x,dy=foot.Y-door.y;
        if(dx*dx+dy*dy>34*34||!m.Land(m.CellAt(foot.X,foot.Y))||!m.ClearPatch(m.CellAt(door.x,door.y),m.CellAt(foot.X,foot.Y))||
            !GroundClear(map,foot.X,foot.Y,door.x,door.y)){
            if(p.MineRetryAt>Tick||p.Plan!=null)return false;
            p.X=foot.X;p.Y=foot.Y;
            p.Focus=site;
            if(TryCrossCountry(p,site,Work.Wander,"亲运采矿所得，走到"+s.Name+"库房门前",true,JourneyPurpose.Mining))return true;
            RestMineRoute(p);return false;
        }
        p.Unloading=new(s.Site,s.Buildings.First(b=>b.Kind==Hall.Store));
        try { PayOre(p,load,s); }
        finally { p.Unloading=null; }
        LeaveStore(p,door,(p.Id&1)==0?1:-1);
        p.MineRetryAt=0;
        return true;
    }
    void LeaveStore(Actor p,(double x,double y) door,int side){
        // Leave by a clear side of the steps, never through a wall or off a cliff.
        // The normal walking pass separates simultaneous exits from one another.
        int map=Area[p.Site];var m=Maps[map];
        for(int i=0;i<8;i++){
            double x=door.x+side*(i<4?27:23),y=door.y+(i/2%2==0?4:-4);
            side=-side;
            int cell=m.CellAt(x,y);
            if(!m.Land(cell)||!m.ClearPatch(m.CellAt(door.x,door.y),cell)||!GroundClear(map,door.x,door.y,x,y))continue;
            p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;
            break;
        }
        p.Step=null;
    }
    void PayOre(Actor p,Cargo load,Sect s){
        s.Stones+=load.Amount;CreditOre(p,load.Wage);p.Cargo.Remove(load);
        TraceCargo(p,load);
        PostVault(s,load.Amount,"矿款交割",p.Id);
        if(load.Amount>0&&MemberOf(p)==s)s.Service[p.Id]=s.Service.GetValueOrDefault(p.Id)+load.Amount;
        FactOf(p,Deed.Craft,$"向{s.Name}库房交付{load.Amount}枚，领得{load.Wage}枚");
        if(load.Missing==0&&load.Amount>0&&load.Wage==0&&load.Witness==0&&MemberOf(p)!=s){
            // An independent miner with no witness still delivered the entire due share.
            if(HasNature(p,"贪婪"))Shape(p,Experience.Interest,"知足","独采只取应得，足额交款给"+s.Name,other:s.Leader);
            else if(HasNature(p,"圆滑"))Shape(p,Experience.Interest,"质朴","无人看管仍如数交款给"+s.Name,other:s.Leader);
        }
        if(load.Missing>0&&load.Witness!=0&&Get(s.Leader) is {} leader&&Mines.TryGetValue(load.Mine,out var v)){
            bool punish=Chance(Strictness(leader)+load.Missing-leader.Affinity(p.Id)/2+Math.Log((1+SectPower(s))/Power(p))*3);
            if(punish){
                v.Banned.Add(p.Id);
                if(s.Direct.ContainsKey(p.Id))DismissDirect(s,p,"侵吞矿款");
            }
            if(leader.Id!=p.Id&&leader.Affinity(p.Id)>=60)
                Shape(leader,Experience.Conviction,punish?"公正":"偏私",(punish?"查实亲近的":"宽免私吞矿款的")+p.Name+(punish?"私吞矿款，照章禁采":""),other:p.Id);
            FactOf(leader,Deed.Membership,$"据{Who(load.Witness)}所报核对入库，查实{p.Name}私吞{load.Missing}枚，"+
                (punish?"禁止再采":"从宽免究"),p.Id,personal:true);
        }
    }
    static bool SameMine(MineNews a,MineNews b)=>a.Owner==b.Owner&&a.Mouth==b.Mouth&&a.Grade==b.Grade&&a.Flags.SequenceEqual(b.Flags);
    // Old and new flags may even look identical after a claim and withdrawal.
    // Do not drop the last correction while the intervening notice is in transit.
    static bool CoversMineNews(MineNews old,MineNews n)=>!NewerMineNews(n,old)||old.Revision==n.Revision&&SameMine(old,n);
    void ReportMine(Actor p,Sect s,MineNews n){
        // A year-old observation already in the archive is not fresh news.
        // Re-report only if there is a newer sighting or a changed flag.
        if(s.Intel.TryGetValue(n.Site,out var known)&&(!NewerMineNews(n,known)||
            known.Seen>=Tick-Year&&known.Revision==n.Revision&&SameMine(known,n)))return;
        if(p.Id==s.Leader){Broadcast(s,n);return;}
        if(Get(s.Leader) is not {} leader)return;
        if(!p.Reports.TryGetValue(n.Site,out var decision)||decision.Sect!=s.Site||decision.Leader!=s.Leader||!SameMine(n,decision.News)||decision.Next<=Tick){
            var nature=p.Temper;
            double report=.30*nature.Candor+.40*nature.Loyalty+.30*nature.Giving;
            double basis=20+(p.Belonging-60)*.4+n.Grade*5+p.Affinity(leader.Id)/3
                +(p.Available<50?-12:0)+(s.Elders.Contains(p.Id)?15:0);
            p.Reports[n.Site]=decision=new(s.Site,s.Leader,n,Chance(PersonalChance(basis,50,report)),Tick+Year);
        }
        if(!decision.Willing)return;
        if(AtSect(p,s))Broadcast(s,n);
        else if(CanMessage(p,leader.Site)){
            if(!FieldMail.Any(l=>l.Report==s.Site&&l.Mine?.Site==n.Site&&CoversMineNews(l.Mine,n)))
                FieldMail.Add(new(leader.Id,Tick+HelpDelay(p,leader),Mine:n,Report:s.Site,From:p.Id));
        }else if(Free(p)&&p.Cargo.Count==0)Go(p,s.Site,"回宗禀报灵石矿脉");
    }
    void Broadcast(Sect s,MineNews n,bool relay=true){
        if(s.Intel.TryGetValue(n.Site,out var old)&&!NewerMineNews(n,old))return;
        if(old!=null&&old.Flags.Contains(s.Site)&&!n.Flags.Contains(s.Site)&&Sects.TryGetValue(n.Owner,out var rival))Conflict(s,rival,"夺矿换旗",n.Mouth);
        s.Intel[n.Site]=n;
        // The sect archive is not every disciple's personal memory.
        if(Get(s.Leader) is not {} sender)return;
        LearnMine(sender,n);
        foreach(int id in s.Roster){
            if(id==sender.Id||Get(id) is not {} p||!CanMessage(sender,p.Site)||
                p.Prospects.TryGetValue(n.Site,out var seen)&&CoversMineNews(seen,n)||
                FieldMail.Any(l=>l.Bulletin==s.Id&&l.To==id&&l.Mine?.Site==n.Site&&CoversMineNews(l.Mine,n)))continue;
            FieldMail.Add(new(id,Tick+HelpDelay(sender,p),Mine:n,From:sender.Id,Bulletin:s.Id));
        }
        if(relay&&LeagueOf(s) is {} alliance){
            foreach(int peer in alliance.Members.Keys)
                if(peer!=s.Id&&CourtById(peer) is {} ally&&Get(ally.Leader) is {} chief&&CanMessage(sender,chief.Site)&&
                    (!ally.Intel.TryGetValue(n.Site,out var known)||NewerMineNews(n,known)))
                    FieldMail.Add(new(chief.Id,Tick+HelpDelay(sender,chief),Mine:n,Report:ally.Site,From:sender.Id,Relay:false));
        }
        // A newer observation of the same flag is not a fresh provocation.
        if((old==null||old.Owner!=n.Owner||!old.Flags.SequenceEqual(n.Flags))&&Area[n.Site]==Area[s.Site]&&
            s.Land.Contains(Cell(n.Site))&&!n.Flags.Contains(s.Site)&&Sects.TryGetValue(n.Owner,out var other))
            Conflict(s,other,"领地内被立外旗",n.Mouth);
    }
    void GovernMines(Sect s,Actor leader){
        foreach(int id in s.Roster)if(Get(id) is {} reporter){
            foreach(var n in reporter.Prospects.Values.ToArray())ReportMine(reporter,s,n);
            ConsultSurveyBook(s,reporter);
        }
        foreach(var owned in Mines.Values.Where(m=>m.Manager==s.Site)){
            owned.Quote=PriceFor(s,owned);
            if(owned.Remaining==0&&Chance(8)&&s.Stones<50)RemoveFlag(s,owned);
        }
        // The roster and mine flags are fixed for this single ranking pass.
        double? strength=null,claim=null;
        var choice=s.Intel.Values.Where(n=>n.Mouth>=0&&Mines.TryGetValue(n.Site,out var stock)&&
            (!n.Flags.Contains(s.Site)||stock.Guards.Count==0||RoomForShift(stock))).OrderByDescending(n=>
            (1<<n.Grade)*(n.Flags.Contains(s.Site)?1:(claim??=ClaimWeight(s)))/
            (1+Distance(s.Site,n.Site)/80d+n.Flags.Length/(1+(strength??=SectPower(s))))).FirstOrDefault();
        if(choice==null)return;
        var v=Mines[choice.Site];
        var candidate=s.Roster.Select(Get).OfType<Actor>().Where(p=>!IsPossessed(p)&&p.Id!=leader.Id&&(RequiredDuty(s,p)||!s.Elders.Contains(p.Id))&&Free(p)&&!InCampaign(p)&&p.Plan==null&&p.TaskMine<0&&p.Cargo.Count==0&&!p.ReconsiderRoad&&p.MineRetryAt<=Tick&&Next(p,choice.Mouth)>=0)
            .OrderByDescending(Power).FirstOrDefault();
        if(candidate==null)return;
        var a=candidate;
        bool own=choice.Flags.Contains(s.Site);
        bool guardNeeded=own&&v.Guards.Count==0&&s.Roster.Count>2;
        bool onlyGuard=own&&(!RoomForShift(v)||!CanBringOre(a,v,s));
        if(onlyGuard&&(!guardNeeded||!Chance(25)))return;
        if(!own&&!Chance(45*ClaimWeight(s)))return;
        double duty=50+(a.Belonging-60)/2+a.Affinity(leader.Id)/2-(a.Xp>=Need(a)?60:0);
        if(!RequiredDuty(s,a)&&(own||s.Direct.ContainsKey(a.Id))&&!Chance(ServiceWill(a,duty))){
            if(s.Direct.ContainsKey(a.Id)){
                FactOf(a,Deed.Membership,"辞谢矿务相邀，自行安排修行");return;
            }
            bool harsh=Chance(Strictness(leader)+(s.Stones<50?10:0)-leader.Affinity(a.Id)/2-(a.Xp>=Need(a)?35:0));
            FactOf(a,Deed.Membership,"辞谢采矿委派，宗主"+(harsh?"予以训斥":"体谅"));
            if(harsh){
                Change(a,-12);
                if(!s.Elders.Contains(a.Id)&&Chance(Ambition(leader)/3))Depart(s,a);
                else if(s.Has(Hall.Store)&&Chance(35)){
                    int fine=Math.Min(10,a.Available);a.Stones-=fine;s.Stones+=fine;
                    PostVault(s,fine,"拒役罚款",a.Id);
                    FactOf(a,Deed.Membership,"因拒绝差事受罚"+fine+"枚灵石");
                }
            }
            return;
        }
        a.Guard=onlyGuard||guardNeeded&&Chance(25);
        a.TaskMine=v.Site;
        a.Seize=!own&&choice.Flags.Length>0&&Chance(Ambition(leader)*
            (choice.Flags.Any(site=>Sects.TryGetValue(site,out var other)&&Treaty(s,other) is {Allied:true,Trust:>=20})?.5:1));
        if(a.Seize&&choice.Flags.Any(site=>ProtectsFlag(s,site)))a.Seize=false;
        if(!own&&!a.Seize&&choice.Flags.Length>0&&!ApplyJoint(s,v))a.TaskMine=-1;
        TraceMineStage(a,v,a.TaskMine<0?"no-consent":a.Guard?"order-guard":a.Seize?"order-seize":"order");
        if(a.TaskMine>=0&&countedApproaches==Tick)v.Approaching++;
    }
    bool FieldDuty(Sect s,Actor p){
        // A commissioned artisan returns to a real workshop. With no available mine
        // shift, send one prospecting patrol per quarter using the usual sight rules.
        if(s.Orders.TryGetValue(p.Id,out var order)&&s.Has(Hall.Forge)&&s.Has(Hall.Store)&&
            p.Shop.Job==JobFor(order)&&Spendable(s)>=I("courtWage")){
            if(!AtSect(p,s))return Go(p,s.Site,"奉命回宗赶制"+order.Name);
            Set(p,Work.Rest,Month,"奉命在炼器房赶制"+order.Name);return true;
        }
        if(HandleMineIntent(p))return true;
        if(p.LastSurvey>0&&Tick-p.LastSurvey<3*Month||InCampaign(p)||s.Declining||SkipOreSurvey(p))return false;
        int dest=ExploreField(p,false);
        if(dest<0||!Go(p,dest,"奉命巡山探矿",JourneyPurpose.Mining))return false;
        p.LastSurvey=Tick;p.Errand=FieldErrand.Prospect;return true;
    }
    bool HandleMineIntent(Actor p,bool allowSurvey=true){
        if(p.QueueMine>=0){Set(p,Work.Rest,1,"抵达矿口，登记本班矿位");return true;}
        if(p.MineRetryAt>Tick)return false;
        foreach(var load in p.Cargo)if(load.Recipient>=0)return false;
        if(p.TaskMine<0){
            var s=MemberOf(p);
            bool forced=s!=null&&RequiredDuty(s,p);
            int pressure=StonePressure(p,StoneTarget(p));
            if(!forced){
                int budget=MineBudget(p);
                bool exposed=p.Rank>0&&HousingPressure(p)==100;
                double desire=pressure==0?C("mineWill")*.08:
                    Odds(C("mineWill"),(pressure-50)/85d+(exposed?.85:0)+(p.Worked>0&&p.Worked<budget?.75:0));
                desire=PersonalChance(desire,50+(p.Values[2]-50)*.10,50+(p.Temper.Discipline+p.Temper.Prudence-100)*.12);
                // A poor worker may take an extra quarter while already on
                // site. Keep the personality budget and the usual taper.
                int extra=pressure>0&&p.Worked>0?3*Month*pressure/100:0;
                if(!Chance(desire/(1+Math.Max(0,p.Worked-budget-extra)*2d/budget)))return false;
            }
            MineNews? known=null;double best=0;
            foreach(var n in p.Prospects.Values){
                TraceOreOption(p,n,"consider",0,0);
                if(n.Mouth<0||s!=null&&!n.Flags.Contains(s.Site)&&!(forced&&n.Flags.Length==0)||
                   !Mines.TryGetValue(n.Site,out var stock)||stock.Remaining<=0||stock.Banned.Contains(p.Id)||
                   stock.Mouth<0||!CanBringOre(p,stock,s)||Next(p,n.Mouth)<0)continue;
                TraceOreOption(p,n,"capacity",0,0);
                if(!RoomForShift(stock))continue;
                double income=MineYield(p,stock)*(s!=null?.3:n.Flags.Length==0?1:1-stock.Quote/100d);
                TraceOreOption(p,n,"yield",income,0);
                if(income<=0&&!forced)continue;
                double score=income/(1+Distance(p.Site,n.Mouth)/12d)/(1+(stock.Workers.Count+stock.Approaching)/(double)stock.Capacity);
                TraceOreOption(p,n,"scored",income,score);
                if(known==null||score>best){known=n;best=score;}
            }
            TraceOreChoice(p,known,pressure,forced);
            if(known==null)return allowSurvey&&!forced&&pressure>0&&s==null&&SeekOre(p);
            p.TaskMine=known.Site;p.Seize=p.Guard=false;
            if(p.Site!=known.Mouth)Mines[known.Site].Approaching++;
        }
        if(!Mines.TryGetValue(p.TaskMine,out var v)||v.Mouth<0||v.Remaining<=0){p.TaskMine=-1;return false;}
        if(p.Site!=v.Mouth){
            // An exit can lie in the adjacent cell. Use the actual foot,
            // never a second trip through the exact centre of the doorway.
            if(AtMineDoor(p,v.Mouth,p.X,p.Y)&&!p.Guard&&!p.Seize&&(MemberOf(p) is not {} court||v.Flags.Contains(court.Site))){
                p.Site=v.Mouth;KeepFoot(p);
                if(!p.Settled)p.Home=WildHome(p);
            }else{
                string motive=p.Guard||p.Seize||MemberOf(p)!=null||p.Available>=StoneTarget(p)?"":"为"+SavingsPurpose(p)+"筹资，";
                if(Go(p,v.Mouth,motive+"前往山脚矿洞",JourneyPurpose.Mining))return true;
                RestMineRoute(p);return false;
            }
        }
        p.TaskMine=-1;
        if(MemberOf(p) is {} owner&&!v.Flags.Contains(owner.Site)){
            if(!RaiseFlag(p,v,p.Seize))return p.Encounter!=null;
            // Without a message route the flag-bearer may already have set off
            // to report in person. Do not overwrite that journey with another action.
            if(p.Moving){p.Guard=false;return true;}
        }
        if(p.Guard&&MemberOf(p)!=null){
            if(!v.Guards.Contains(p.Id))v.Guards.Add(p.Id);
            v.WatchUntil[p.Id]=Tick+Year;
            TraceMineStage(p,v,"on-guard");
            p.Guard=false;Set(p,Work.Rest,Year,"奉命驻守矿脉");return true;
        }
        return CanBringOre(p,v,MemberOf(p))&&QueueShift(p,v,v.Flags.Count==0||Chance(QuoteWill(p,100-v.Quote+(p.Available<50?15:0))));
    }
}
