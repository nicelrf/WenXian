using System.Text.Json;
using System.Text.Json.Serialization;
using System.IO.Compression;

namespace WenXian.Sim;

public record Rule(string Group,string Id,string Label,string Unit,double Value,double Min,double Max,double Step,string Hint){
    public bool Allows(double x){
        if(!double.IsFinite(x)||x<Min||x>Max)return false;
        double n=(x-Min)/Step;
        return double.IsFinite(n)&&Math.Abs(n-Math.Round(n))<=1e-6;
    }
}

public sealed class Rules
{
    public static readonly JsonSerializerOptions Json = new(){ PropertyNamingPolicy=JsonNamingPolicy.CamelCase, IncludeFields=true, MaxDepth=48 };
    public readonly Rule[] Fields;
    public readonly Dictionary<string,Rule> ById=new();
    public readonly Dictionary<string,double> Default;
    public Rules(string json)
    {
        Fields=JsonSerializer.Deserialize<Rule[]>(json,new JsonSerializerOptions(Json){AllowDuplicateProperties=false})??throw new InvalidDataException("缺少规则表");
        var keys=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var f in Fields){
            if(f==null||string.IsNullOrWhiteSpace(f.Id)||f.Id.StartsWith('@')||f.Id.Trim()!=f.Id||
                string.IsNullOrWhiteSpace(f.Group)||string.IsNullOrWhiteSpace(f.Label)||
                string.IsNullOrWhiteSpace(f.Unit)||string.IsNullOrWhiteSpace(f.Hint))
                throw new InvalidDataException($"规则缺少名称、分组、单位或说明，或编号无效 · {f?.Id}");
            if(!keys.Add(f.Id))throw new InvalidDataException($"规则编号重复 · {f.Id}");
            if(!double.IsFinite(f.Min)||!double.IsFinite(f.Max)||!double.IsFinite(f.Step)||f.Step<=0||
               f.Min>=f.Max||!f.Allows(f.Max)||!f.Allows(f.Value))
                throw new InvalidDataException($"{f.Group} / {f.Label} 默认值、范围或步长无效");
            ById.Add(f.Id,f);
        }
        foreach(string key in SkillRules.Owners.Keys)
            if(!ById.ContainsKey(key))throw new InvalidDataException("缺少招式参数 · "+key);
        foreach(string key in World.ArtStudyKeys)
            if(!ById.TryGetValue(key,out var years)||years.Min<1||years.Max>100||years.Min!=Math.Truncate(years.Min)||years.Step!=Math.Truncate(years.Step))
                throw new InvalidDataException("功法研习年限须为 1 至 100 的整数 · "+key);
        foreach(string key in World.FlightRecoveryKeys)
            if(!ById.TryGetValue(key,out var rate)||rate.Min<1||rate.Step!=Math.Truncate(rate.Step)||rate.Min!=Math.Truncate(rate.Min))
                throw new InvalidDataException("飞行恢复速度须为正整数 · "+key);
        if(!ById.TryGetValue("combatFlightGap",out var gap)||gap.Min<1||gap.Min!=Math.Truncate(gap.Min)||gap.Step!=Math.Truncate(gap.Step))
            throw new InvalidDataException("战中起飞距离须为正整数格");
        if(!ById.TryGetValue("airChaseGap",out var chase)||chase.Min<1||chase.Min!=Math.Truncate(chase.Min)||chase.Step!=Math.Truncate(chase.Step))
            throw new InvalidDataException("空中追丢距离须为正整数格");
        if(!ById.TryGetValue("mineWill",out var mining)||mining.Min!=0||mining.Max!=100||mining.Step!=1)
            throw new InvalidDataException("自主采矿意愿须为 0 至 100 的整数百分比");
        if(!ById.TryGetValue("passageRadius",out var passage)||passage.Min!=1||passage.Max!=16||passage.Step!=1)
            throw new InvalidDataException("通路禁停半径须为 1 至 16 的整数格");
        if(!ById.TryGetValue("idleYears",out var idle)||idle.Min!=1||idle.Max!=10||idle.Step!=1)
            throw new InvalidDataException("无效等待上限须为 1 至 10 的整数年");
        if(!ById.TryGetValue("stoneFloor",out var floor)||floor.Min!=0||floor.Max!=10000||floor.Step!=1)
            throw new InvalidDataException("随身灵石目标须为 0 至 10000 的整数");
        foreach(string key in new[]{"produceGrowth","produceDuration","produceEffort"})
            if(!ById.TryGetValue(key,out var production)||production.Min<(key=="produceEffort"?0:1)||production.Max>300||
                production.Step!=Math.Truncate(production.Step)||production.Min!=Math.Truncate(production.Min))
                throw new InvalidDataException("采制和再生倍率须为有效的整数百分比 · "+key);
        Default=Fields.ToDictionary(f=>f.Id,f=>f.Value);
        Validate(Default);
    }
    public static InvalidDataException Conflict(string message,params string[] ids){
        var error=new InvalidDataException(message);
        error.Data["rules"]=ids;
        return error;
    }
    public void Validate(Dictionary<string,double> d)
    {
        foreach(var f in Fields) {
            if(!d.TryGetValue(f.Id,out var x)||!f.Allows(x))
                throw new InvalidDataException($"{f.Group} / {f.Label}  需在 {f.Min} 至 {f.Max} 之间，步长 {f.Step}");
        }
        if(d["heartYears"]>d["heartMajorYears"])throw Conflict("重大经历的保留时间不能短于普通经历","heartYears","heartMajorYears");
        if(d["releaseStress"]>=d["lucidStress"])throw Conflict("脱离魔道的压力线必须低于恢复清醒的压力线","releaseStress","lucidStress");
        if(d["sparse"]>=d["crowded"])throw Conflict("低人口线须低于拥挤线","sparse","crowded");
        if(d["adult"]>=d["life0"])throw Conflict("炼气寿限必须大于成年年龄","adult","life0");
        if(Enumerable.Range(1,5).Sum(i=>d["root"+i])!=1000)throw Conflict("五类灵根生成占比须合计 1000‰","root1","root2","root3","root4","root5");
        if(d["directMin"]>d["directMax"])throw Conflict("亲传最少席位不能超过最多席位","directMin","directMax");
        if(Math.Abs(World.ArrayOdds.Sum(k=>d[k])-100)>1e-7)throw Conflict("阵法书十阶占比须合计 100%",World.ArrayOdds);
        if(d.Count!=Fields.Length)throw new InvalidDataException("预设含未知字段");
        if(d["sprintCost"]<=d["hikeCost"])throw Conflict("奔跑体力消耗须高于赶路","sprintCost","hikeCost");
        if(d["earthArt"]+d["blackArt"]>100)throw Conflict("地、玄阶参悟目标概率合计不可超过 100%","earthArt","blackArt");
        if(d["third"]>d["second"])throw Conflict("同类第三项不能高于第二项","third","second");
        if(d["stagePressure"]>d["rankPressure"])throw Conflict("小境界压制率不能高于大境界压制率","stagePressure","rankPressure");
        for(int i=1;i<4;i++)if(d["cost"+i]<=d["cost"+(i-1)])throw Conflict("各境修为门槛须依次提高","cost"+i,"cost"+(i-1));
    }
}

public enum Work { Rest, Meditate, Talk, Away, Wander, Return, Heal, Retreat, Seek, Teach, Learn, Calm, Visit, Explore, Arrive, Stroll, Rejoin, Aid, Keep, Summon, Plea, Invite, Share, Hoard, Revenge, Reconcile, Court, Raise, Malice, Lodge, Construct }
public enum Deed : byte { Start, Leave, Roam, Reach, Return, Move, Meet, Ally, Teacher, Pupil, Create, Pass, Learn, Relic, Grief, Injured, Recover, Win, Fail, Vow, Devil, Clean, Lost, Die, Gift, Rename, Cross, Blocked, Sword, Aid, Petition, Reunion, Expedition, Gratitude, Repaid, PromiseLost, Division, Grudge, Exposed, Redress, Peace, Testament, Answer, Counsel, Tempered, Refusal, Restitution, Reneged, TurnedAway, Contest, Partiality, Proposal, Marriage, Birth, Child, Ward, Tutor, ComingOfAge, Bereaved, Ease, Lucid, Relapse, Purchase, Obsession, Malice, Boat, Discipline, FoundSect, ForgePill, Succession, Treasure, Equipment, Craft, Market, Loot, Wolf, Membership, Duel, Evidence, Inherit, Spar }
public readonly record struct Fact(long Id,long Tick,Deed Type,int Where,int Other,int Art,string Text,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] FactTag Tag=FactTag.None,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] HeartChange? Change=null);
public enum ThoughtKind : byte { Event, Daily, Reflection, TurningPoint }
public sealed record Thought(long Tick,string Text,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] ThoughtKind Kind=ThoughtKind.Event,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] VoiceTopic Topic=VoiceTopic.None);
public record Dead(int Id,string Name,int Rank,int Age,int Site,int Master,long Tick,int Stage,Discipline Path){
    // A visual key only. The seed, sex and age are already retained; only reincarnations need a different body seed.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public ushort LastDress {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int BorrowedBody {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool FaceKept {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int[]? Pupils {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public long? TeacherSince {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string[]? FormerNames {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public CaveSuccession? Bequest {get;init;}
    public int Killer {get;init;}
    public int[]? Witnesses {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Mourner[]? Circle {get;init;}
}
public sealed record Book(int Id,string Story);
public record Town(string Name,string Type,int X,int Y,double Qi);
public class Bond {
    // Debts, hostility and family records alone are not introductions.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Conversation? Talked;
    public int Like, Trust;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Meetings;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long LastMet;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public byte ChildhoodMeetings;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long WarnedUntil;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<Kindness>? Memories;
}
public partial class Law
{
    public int Id,Author,Site,Kind,Up,Down,Power,InitialPower,Cost,InitialCost,Need;
    public string Name="",Origin="";
    public long Born;
    // Through v12 this was only a list of identities, with no reliable source or time.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<int>? Heirs;
    public List<Transmission> Lineage=new();
    public LawCondition Condition;
    public string Requirement=>Condition switch {
        LawCondition.Home=>"在定居地",LawCondition.Travel=>"有游历经历",LawCondition.Contact=>"已结识他人",_=>"不限"
    };
    public bool Active(Actor a)=>a.Slotted(Id)&&a.Rank>=Need&&a.Suspended?.Contains(Id)!=true&&Condition switch{
        LawCondition.Home=>a.Settled&&a.Site==a.Home,LawCondition.Travel=>a.Trips>0,LawCondition.Contact=>a.HasContacts(1),_=>true
    };
    public int Shrine=-1;
    public string ShrineRoute="";
    public int Holders;
    public string Effect=>Lore.Effects[Kind];
    public string Summary()=>HasFixedGain?$"{Category}  ·  {BenefitText}":$"{Category}  ·  {SkillNames}  ·  {BenefitText}";
}
public sealed partial class Actor
{
    public int Id,Type,Roots;
    [field:JsonInclude,JsonPropertyName("rank")]
    [JsonIgnore,JsonPropertyName(nameof(Rank))] public int Rank {get;set{field=value;ChangedActivity();}}
    public int Home;
    [field:JsonInclude,JsonPropertyName("site")]
    [JsonIgnore,JsonPropertyName(nameof(Site))] public int Site {get;set{field=value;MovedColumn();}}
    public int Goal,Mood,Trips,Teacher,Friend,Focus,Depth,Journey;
    [field:JsonInclude,JsonPropertyName("target")]
    [JsonIgnore,JsonPropertyName(nameof(Target))] public int Target {get;set{field=value;MovedColumn();}}=-1;
    public int Pending=-1;
    public int Birthplace=-1;
    public int Beloved;
    // Reserve the original field order in saves. Give the ignored
    // accessors a distinct name so they do not take the field slots.
    [field:JsonInclude,JsonPropertyName("guardian")]
    [JsonIgnore,JsonPropertyName(nameof(Guardian))] public int Guardian {get;set{field=value;MovedColumn();}}
    [field:JsonInclude,JsonPropertyName("matureAt")]
    [JsonIgnore,JsonPropertyName(nameof(MatureAt))] public long MatureAt {get;set{field=value;ChangedActivity();}}
    [JsonIgnore] public bool Child=>MatureAt>0;
    [JsonIgnore] public List<Actor>? Wards;
    [JsonIgnore] public Kin? Family;
    public long GriefUntil,InjuryUntil;
    [field:JsonInclude,JsonPropertyName("restAfterEscape"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    [JsonIgnore,JsonPropertyName(nameof(RestAfterEscape))] public int RestAfterEscape {get;set{field=value;MovedColumn();}}
    public Mind Mind=new();
    public int VisitWho;
    [JsonIgnore] public Appeal? Alert;
    [JsonIgnore] public bool OnDuty=>Act is Work.Summon or Work.Invite or Work.Keep&&Target<0;
    // Only the sender owns the serialized plan. Rebuild the reverse reference on load.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Invitation? Invitation;
    [JsonIgnore] public Invitation? Incoming;
    [JsonIgnore] public Invitation? Plan=>Invitation??Incoming;
    [JsonIgnore] public bool Corresponding=>Act==Work.Visit&&Target<0;
    public int Sword,Boat;
    [field:JsonInclude,JsonPropertyName("airStep")]
    [JsonIgnore,JsonPropertyName(nameof(AirStep))] public int AirStep {get;set{field=value;ChangedActivity();}}=-1;
    public bool PreferBoat;
    public double AirRatio;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int[]? Footpath;
    [JsonIgnore] public bool WalkingOut=>Act is Work.Stroll or Work.Rejoin;
    public Way Mode;
    [field:JsonInclude,JsonPropertyName("crossingId")]
    [JsonIgnore,JsonPropertyName(nameof(CrossingId))] public long CrossingId {get;set{field=value;ChangedActivity();}}
    public int[] Values=Array.Empty<int>();
    public long Start,Born;
    [field:JsonInclude,JsonPropertyName("naturalEnd")]
    [JsonIgnore,JsonPropertyName(nameof(NaturalEnd))] public long NaturalEnd {get;set{field=value;ChangedActivity();}}
    [field:JsonInclude,JsonPropertyName("until")]
    [JsonIgnore,JsonPropertyName(nameof(Until))] public long Until {get;set{field=value;Wake();}}
    [field:JsonInclude,JsonPropertyName("since")]
    [JsonIgnore,JsonPropertyName(nameof(Since))] public long Since {get;set{field=value;Wake();}}
    public long Retry,NextYear;
    public bool Star,Auto,Devil,Scar;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool DarkPath;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int SteadyMonths;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<int>? Suspended;
    public string Name="",Intent="",Why="",Concern="";
    [field:JsonInclude,JsonPropertyName("act")]
    [JsonIgnore,JsonPropertyName(nameof(Act))] public Work Act {get;set{field=value;MovedColumn();}}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int TalkWith;
    [field:JsonInclude,JsonPropertyName("x")]
    [JsonIgnore,JsonPropertyName(nameof(X))] public double X {get;set{field=value;MovedColumn();}}
    [field:JsonInclude,JsonPropertyName("y")]
    [JsonIgnore,JsonPropertyName(nameof(Y))] public double Y {get;set{field=value;ChangedActivity();}}
    // A doorway adjustment may move only the end of a committed leg.
    [field:JsonInclude,JsonPropertyName("fromX")]
    [JsonIgnore,JsonPropertyName(nameof(FromX))] public double FromX {get;set{field=value;ChangedPlot();}}
    [field:JsonInclude,JsonPropertyName("fromY")]
    [JsonIgnore,JsonPropertyName(nameof(FromY))] public double FromY {get;set{field=value;ChangedPlot();}}
    [field:JsonInclude,JsonPropertyName("toX")]
    [JsonIgnore,JsonPropertyName(nameof(ToX))] public double ToX {get;set{field=value;ChangedPlot();}}
    [field:JsonInclude,JsonPropertyName("toY")]
    [JsonIgnore,JsonPropertyName(nameof(ToY))] public double ToY {get;set{field=value;ChangedPlot();}}
    public double Xp,Stress;
    public List<Fact> History=new();
    public Thought? Voice;
    // Cooldowns only. Past thoughts have no record, including in a save.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long DailyAfter,QuietAfter;
    public List<int> Arts=new();
    public List<int> Pupils=new();
    public Dictionary<int,Bond> Links=new();
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Ledger? Ties;
    public int Age(long tick)=>(int)((tick-Born)/World.Year);
    public double LifeShare(long tick)=>Math.Clamp((tick-Born)/(double)Math.Max(1,End-Born),0,1);
    public int Left(long tick)=>(int)Math.Max(0,(End-tick+World.Year-1)/World.Year);
    [field:JsonInclude,JsonPropertyName("facing")]
    [JsonIgnore,JsonPropertyName(nameof(Facing))] public Facing Facing {get;set{field=value;ChangedActivity();}}=Facing.South;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool FourWayLeg;
    [JsonIgnore] public Trail? Route {get;set{field=value;ChangedActivity();}}
    [JsonIgnore] public double Entry {get;set{field=value;Wake();}}
    [JsonIgnore] public double Exit;
    // An adult birthday can fall mid-leg. The escort still owns the path until arrival.
    [JsonIgnore] public bool Passenger=>Guardian!=0&&!Child;
    [JsonIgnore] public bool OwnJourney=>Act is Work.Away or Work.Return or Work.Wander or Work.Seek or Work.Explore or Work.Arrive or Work.Lodge or Work.Stroll or Work.Rejoin||
        Target>=0&&(RestAfterEscape>0||Act is Work.Aid or Work.Visit or Work.Keep or Work.Invite or Work.Revenge or Work.Construct);
    public bool Moving=>Passenger||OwnJourney;
    public string Action()=>Step?.Passage!=null&&!Moving&&Encounter==null?"让开通路":
        FieldAction.Length>0?FieldAction:RestAfterEscape>0?"撤离":Encounter is {} d?d.Stage(Id):
        Passenger?"随行":Refining?"炼化":Child?ChildAction():Party!=null?Party.ActivityText:
        Corresponding&&Invitation!=null?Invitation.Study:MountainQuarry!=0&&Act is Work.Rest or Work.Wander?"围猎":Lore.Actions[(int)Act];
    // Route prediction may change scalar travel fields and Interrupted only.
    internal Actor TravelPreview(Mind scratch){
        var copy=(Actor)MemberwiseClone();copy.Activity=null;copy.Mind=scratch;copy.Invitation=copy.Incoming=null;copy.Party=null;
        copy.Asks=null;copy.TradingAt=-1;return copy;
    }
    public int Affinity(int who)=>Links.TryGetValue(who,out var r)?r.Like:0;
}

public static partial class Lore
{
    public static readonly string[] Ranks=["炼气","筑基","结丹","元婴","化神"];
    public static readonly string[] Types="INTJ INTP ENTJ ENTP INFJ INFP ENFJ ENFP ISTJ ISFJ ESTJ ESFJ ISTP ISFP ESTP ESFP".Split();
    public static readonly string[] Hearts="筹天 玄思 凌霄 逐变 观澜 守真 济世 逍遥 磐石 守灯 执衡 同袍 砺锋 听风 破阵 游侠".Split();
    public static readonly string[] Dims="Ni Ne Si Se Ti Te Fi Fe".Split();
    public static readonly string[] Stacks="0563 4127 5036 1472 0743 6125 7034 1652 2561 2741 5236 7214 4327 6305 3470 3650".Split();
    internal const int RetiredAspiration=5;
    internal const int OriginalAspirationCount=(int)Aspiration.Home+1;
    public static readonly string[] Goals=["求道长生","踏遍山河","结交知己","广传所学","守望故乡","旧志向","开宗立业","护持师门","钻研术法","精研百艺","经营聚财","以斗证道"];
    internal static readonly Aspiration[] AspirationChoices=Enum.GetValues<Aspiration>();
    internal static bool ValidAspiration(int id)=>(uint)id<Goals.Length&&id!=RetiredAspiration;
    public static readonly string[] Effects=["修炼效率","行路速度","避险几率","结交意愿"];
    public static readonly string[] Actions=["小憩","打坐","论道","出游","云游","返乡","养伤","闭关","寻徒","传法","研习","静心","访友","探遗","入世","漫步","折返","救护","应约","召集","求援","邀伴","分享","独吞","报复","化解","结缘","育子","心魔","归舍","营建"];
    public static string RootText(int mask)=>string.Concat("金木水火土".Where((_,i)=>(mask&(1<<i))!=0));
    public static string Date(long t)=>$"太初 {1+t/600} 年 · {1+t/50%12} 月";
    public static string CN(int n){
        const string d="零一二三四五六七八九";
        if(n<10)return d[n].ToString();
        if(n>=10000)return n.ToString();
        string r="";bool z=false;
        for(int k=1000;k>=1;k/=10){int v=n/k%10;if(v==0){if(r.Length>0) z=true;continue;}
            if(z)r+="零";z=false;
            if(k!=10||v!=1||r.Length!=0)r+=d[v];r+=k switch{1000=>"千",100=>"百",10=>"十",_=>""};}
        return r;
    }
}

public sealed partial class World
{
    public const int Year=600, Month=50, TickRate=10;
    public int Seed,Seq,SwordSeq,BoatSeq;
    public ulong State;
    public long Tick,Serial;
    public Dictionary<string,double> Config=new();
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool UnlimitedPopulation;
    [JsonIgnore] public int PopulationLimit=>I("population");
    [JsonIgnore] public int PopulationSlots=>UnlimitedPopulation?int.MaxValue:Math.Max(0,PopulationLimit-People.Count);
    [JsonIgnore] public bool PopulationFull=>PopulationSlots==0;
    public List<Actor> People=new();
    public Dictionary<int,Dead> Past=new();
    public List<Book> Books=new();
    public List<Law> Laws=new();
    public int Natural;
    [JsonIgnore] public readonly Dictionary<int,Actor> Index=new();
    [JsonIgnore] public List<List<Actor>> Local=[];
    [JsonIgnore] public readonly HashSet<string> Names=new();
    bool initialPopulation;
    public World(){}
    public World(int seed,int size,Rules rules,Dictionary<string,double>? initial=null,Region[]? maps=null,int start=0,bool linkMaps=false,bool greatWild=false,bool unlimitedPopulation=false){
        CenturyInsight=true;
        UnlimitedPopulation=unlimitedPopulation;
        Seed=seed;State=(uint)seed+1UL;
        Apply(rules,initial??rules.Default);
        if(size<0||size>PopulationSlots)throw new InvalidDataException("投放人数超出世界人口上限");
        Maps=maps?.Select(m=>m.Copy()).ToArray()??[Region.Generate(seed,0,128,128)];StartMap=start;
        if(greatWild)AppendGreatWild();
        Bearings=Compass.Arrange(seed,HumanMaps,greatWild);
        BuildAtlas(creating:true);
        var origin=Maps[start];
        if(origin.Habitable==0)throw new InvalidDataException("开局地图没有可居住陆地，请修正地貌或另选地图");
        initialPopulation=true;
        if(Mountains!=null){SeedMountainGates();SeedWilds();}
        PrepareMountainLife();
        for(int i=0;i<size;i++){
            int roll=Pick(origin.Cells.Length),ground=ArrivalGround(start,roll);
            SpawnAt(start,ground<0?origin.FindLand(roll):ground);
        }
        initialPopulation=false;
        foreach(var a in People)if(a.TalkWith==0&&!a.Stranded)Decide(a);
        Groups();
        foreach(var a in People)if(OpenShop(a))RefreshOffers(a);
        if(GatesEnabled&&linkMaps&&Maps.Length>1)LinkAtCreation();
    }
    // Keep the index ordered by law id so saving and reloading never changes a destination.
    readonly List<Law> shrines=new();
    void Abandon(Law law,int site){
        law.Shrine=site;
        int before=shrines.FindIndex(l=>l.Id>law.Id);
        if(before<0)shrines.Add(law);else shrines.Insert(before,law);
    }
    void Claim(Actor a,Law law){
        ReceiveArt(a,law,Succession.Ruin,law.Lineage[^1].Person);
    }
    void DiscoverRuin(Actor a,Law law){
        Claim(a,law);
        FactOf(a,Deed.Relic,"探得前人遗迹，"+(law.TimedStudy?"开始研习":"习得")+"《"+law.Name+"》",art:law.Id,major:true);
        if(!law.TimedStudy)Think(a,VoiceTopic.Relic,law.Name);
    }
    public void Reindex(){
        houseMaps.Clear();treeMaps.Clear();
        dueActors.Clear();dueActors.EnsureCapacity(People.Count);
        shrines.Clear();foreach(var law in Laws)if(law.Shrine>=0)shrines.Add(law);
        appeals.Clear();Index.Clear(); Names.Clear(); foreach(var d in Past.Values)Names.Add(d.Name);
        foreach(var p in People){
            Index.Add(p.Id,p);Names.Add(p.Name);
            p.Alert=null;p.Incoming=null;p.Party=null;if(!p.Child)p.Mind.Prepare();
            if(p.Moving)p.History.EnsureCapacity(p.History.Count+2);
        }
        RestoreFamilies();
        RestoreOutings();
        Groups();
        // A v7 save may already contain one or more healers on the same journey.
        // Keep the first existing claim. The others stand down at their next stop.
        foreach(var p in People){
            RestoreInvitation(p);RestoreAppeal(p);ValidateLedger(p);
            if(p.Act==Work.Aid&&p.Moving&&Get(p.VisitWho) is {Act:Work.Heal} patient&&patient.Mind.Rescuer==0)
                patient.Mind.Rescuer=p.Id;
            if(p.TalkWith!=0&&!PairedTalk(p,Get(p.TalkWith)))throw new InvalidDataException("论道双方记录不符");
        }
    }
    long groupedAt=-1;
    int[] previousLocal=[];
    ulong[] localEdits=[],firstLocals=[];
    int localSeq=-1,localCount=-1;
    void LocalEdited(int i){
        if(localCount>=0&&i<localCount)localEdits[i>>6]|=1UL<<i;
    }
    void RemoveLocal(Actor p){
        if(!Local[p.Site].Remove(p)||localCount<0)return;
        // Even an immediate return to this site must restore the original
        // ordering. The snapshot's first occupant is kept until Groups.
        LocalEdited(p.ActivitySlot);
    }
    // Local is sorted by the stable population slot. Maintain its first
    // occupants as a bit set, so occupied still follows population order.
    void GroupChanges(){
        void First(int site,bool present){
            var list=Local[site];
            if(list.Count==0)return;
            int i=list[0].ActivitySlot;
            if(present)firstLocals[i>>6]|=1UL<<i;
            else firstLocals[i>>6]&=~(1UL<<i);
        }
        for(int j=0;j<localEdits.Length;j++){
            var edits=localEdits[j];localEdits[j]=0;
            for(;edits!=0;edits&=edits-1){
                int i=(j<<6)+System.Numerics.BitOperations.TrailingZeroCount(edits);
                ref readonly var row=ref rows[i];
                int old=previousLocal[i],next=row.Local?row.Site:-1;
                if(old==next&&(old<0||Local[old].Contains(row.Person)))continue;
                firstLocals[j]&=~(1UL<<i);
                if(old>=0){
                    Local[old].Remove(row.Person);
                    First(old,true);
                }
                previousLocal[i]=next;
                if(next<0)continue;
                First(next,false);
                var list=Local[next];
                int at=list.Count;
                while(at>0&&list[at-1].ActivitySlot>i)at--;
                list.Insert(at,row.Person);
                First(next,true);
            }
        }
        occupied.Clear();
        for(int j=0;j<firstLocals.Length;j++)
            for(ulong bits=firstLocals[j];bits!=0;bits&=bits-1)
                occupied.Add(previousLocal[(j<<6)+System.Numerics.BitOperations.TrailingZeroCount(bits)]);
    }
    void Groups(bool prepared=false){
        groupedAt=Tick;
        if(prepared&&Wild){
            if(localSeq==Seq&&localCount==People.Count){
                int changes=0;
                foreach(ulong bits in localEdits)changes+=System.Numerics.BitOperations.PopCount(bits);
                // Mass arrivals can shift an entire crowd at once. Rebuild
                // linearly instead of inserting thousands of individual seats.
                if(changes<=Math.Max(32,localCount/8)){GroupChanges();return;}
            }
            localSeq=Seq;localCount=People.Count;
            if(previousLocal.Length<localCount){
                Array.Resize(ref previousLocal,localCount*2);
                localEdits=new ulong[(previousLocal.Length+63)>>6];
                firstLocals=new ulong[localEdits.Length];
            }else{
                Array.Clear(localEdits);Array.Clear(firstLocals);
            }
        }else localCount=-1;
        if(!Wild){foreach(var g in Local)g.Clear();}
        else {
            foreach(var site in occupied)Local[site].Clear();
            occupied.Clear();
        }
        // Only the first occupant registers a site. Append in population
        // order; ties, local invitation seats and random starting slots depend on it.
        for(int i=0;i<People.Count;i++){
            var p=People[i];
            int site=prepared?(rows[i].Local?rows[i].Site:-1):p.Moving||p.Child||p.BusyField?-1:p.Site;
            if(prepared&&Wild)previousLocal[i]=site;
            if(site<0)continue;
            var here=Local[site];
            if(Wild&&here.Count==0){
                occupied.Add(site);
                if(prepared)firstLocals[i>>6]|=1UL<<i;
            }
            here.Add(p);
        }
    }
    public Actor? Get(int id)=>Index.GetValueOrDefault(id);
    public string Who(int id)=>Get(id)?.Name??Past.GetValueOrDefault(id)?.Name??"无";
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public int Pick(int n){
        // Explicit generator state is part of the save. UI and scenery never call this stream.
        ulong x=State;x^=x>>12;x^=x<<25;x^=x>>27;State=x;
        return (int)((x*2685821657736338717UL>>32)*(uint)n>>32);
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    bool Chance(double percent)=>Pick(10000000)<percent*100000;
    public double C(string key)=>Config[key];
    public int I(string key)=>(int)Config[key];
    public void Apply(Rules schema,Dictionary<string,double> replacement){
        int previous=NatureWeight;
        schema.Validate(replacement);Config=new(replacement);skillSchema=schema;catalogue=null;ReadMindRules();ReadStageRules();
        RefreshRates();
        foreach(var p in People){
            p.Spirit=Math.Min(p.Spirit,Stats(p).Spirit);
            if(previous!=NatureWeight||p.Bag.Pills>0)RefreshOffers(p);
        }
    }
    // Change only the two pricing options during an interactive side-by-side check.
    public void SetMarketRates(Rules schema,int papers,int diagrams){
        var proposed=new Dictionary<string,double>(Config){
            ["staplePremium"]=papers,["diagramPremium"]=diagrams
        };
        schema.Validate(proposed);
        Config=proposed;RefreshRates();
    }
    void RefreshRates(){
        foreach(var desk in desks.Values){
            desk.Prices.ReadRates(this);
            foreach(var s in desk.Active)s.Traders=-1;
        }
    }
}
