using System.Text.Json.Serialization;

namespace WenXian.Sim;

public enum Vocation { None, Forge, Scribe }
public enum GearSlot { Attack, Defense, Paper }
public enum RelicForm { None, Pin, Mirror, Shuttle, Stamp, Shield, Dome, Jade, Charm }
public enum Design {
    Needle, Mirror, Shield, Pin2, Pin3,
    Pin4, Pin5, Mirror2, Mirror3, Mirror4,
    Mirror5, Shuttle, Shuttle2, Shuttle3, Shuttle4,
    Shuttle5, Stamp, Stamp2, Stamp3, Stamp4,
    Stamp5, Shield2, Shield3, Shield4, Shield5,
    Dome, Dome2, Dome3, Dome4, Dome5,
    Jade, Jade2, Jade3, Jade4, Jade5,
    Charm, Charm2, Charm3, Charm4, Charm5,
    Fire, Thunder, Blast, Iron, Ward, Haste, Spring, Bind, Escape,
    WindNail, TwinFish, SandPouch, Gleam, Scales, TideDrum,
    VerdictBrush, Cicada, Summit, SunPin, StarVeil, ThunderFlags
}

public sealed record Formula(string Name,GearSlot Slot,int Difficulty,string Effect,
    RelicForm Form=RelicForm.None,int BasePower=0,int Variant=0,ForgeLaw? Law=null) {
    public static bool IsGear(int code)=>(uint)code<All.Length&&All[code].Slot!=GearSlot.Paper;
    public Vocation Job=>Slot==GearSlot.Paper?Vocation.Scribe:Vocation.Forge;
    public string Limit=>Slot==GearSlot.Paper?"通用":Lore.Ranks[MaxTier]+"级 · 通用";
    public int MaxTier=>Slot==GearSlot.Paper?4:Law?.Rank??0;
    public int Power(int quality)=>BasePower+(Law==null?quality:0);
    public int Capacity(int quality)=>100+(Variant is 1 or 4?quality*10:0);
    public int Expense(int quality,int normal)=>Math.Max(1,normal-(Variant is 2 or 4?quality*2:0));
    public string Detail(int quality,int normal)=>Slot==GearSlot.Paper?Effect:Law!=null?$"{Effect} · 储灵{Capacity(quality)} · 耗{Expense(quality,normal)}":
        $"{Effect} · {(Slot==GearSlot.Attack?"伤害":"抵挡")}{Power(quality)} · 储灵{Capacity(quality)} · 耗{Expense(quality,normal)}";
    public static readonly string[] Grades=["下品","中品","上品","极品"];
    public static readonly string[] Slots=["攻击","防御","符箓"];
    public static readonly string[] Jobs=["未从业","炼器师","制符师"];
    public static readonly Formula[] All=[
        new("玄铁针",GearSlot.Attack,1,"疾射飞针",RelicForm.Pin,4,0),
        new("离火镜",GearSlot.Attack,3,"镜面聚光",RelicForm.Mirror,6,0),
        new("玄龟盾",GearSlot.Defense,1,"盾面格挡",RelicForm.Shield,8,0),
        new("青蜂针",GearSlot.Attack,2,"疾射飞针",RelicForm.Pin,4,1),
        new("寒芒针",GearSlot.Attack,2,"疾射飞针",RelicForm.Pin,5,2),
        new("赤尾针",GearSlot.Attack,3,"疾射飞针",RelicForm.Pin,5,3),
        new("透骨针",GearSlot.Attack,4,"疾射飞针",RelicForm.Pin,6,4),
        new("凝霜镜",GearSlot.Attack,2,"镜面聚光",RelicForm.Mirror,6,1),
        new("照影镜",GearSlot.Attack,2,"镜面聚光",RelicForm.Mirror,7,2),
        new("赤霞镜",GearSlot.Attack,3,"镜面聚光",RelicForm.Mirror,7,3),
        new("映月镜",GearSlot.Attack,4,"镜面聚光",RelicForm.Mirror,8,4),
        new("穿云梭",GearSlot.Attack,1,"远距飞梭",RelicForm.Shuttle,5,0),
        new("银燕梭",GearSlot.Attack,2,"远距飞梭",RelicForm.Shuttle,5,1),
        new("破风梭",GearSlot.Attack,2,"远距飞梭",RelicForm.Shuttle,6,2),
        new("青鳞梭",GearSlot.Attack,3,"远距飞梭",RelicForm.Shuttle,6,3),
        new("流星梭",GearSlot.Attack,4,"远距飞梭",RelicForm.Shuttle,7,4),
        new("落岩印",GearSlot.Attack,1,"落印小范围攻击",RelicForm.Stamp,5,0),
        new("青铜印",GearSlot.Attack,2,"落印小范围攻击",RelicForm.Stamp,5,1),
        new("镇风印",GearSlot.Attack,2,"落印小范围攻击",RelicForm.Stamp,6,2),
        new("碎石印",GearSlot.Attack,3,"落印小范围攻击",RelicForm.Stamp,6,3),
        new("伏虎印",GearSlot.Attack,4,"落印小范围攻击",RelicForm.Stamp,7,4),
        new("青木盾",GearSlot.Defense,2,"盾面格挡",RelicForm.Shield,8,1),
        new("赤铜盾",GearSlot.Defense,2,"盾面格挡",RelicForm.Shield,9,2),
        new("黑岩盾",GearSlot.Defense,3,"盾面格挡",RelicForm.Shield,9,3),
        new("金鳞盾",GearSlot.Defense,4,"盾面格挡",RelicForm.Shield,10,4),
        new("金光罩",GearSlot.Defense,1,"周身护罩",RelicForm.Dome,7,0),
        new("流霞罩",GearSlot.Defense,2,"周身护罩",RelicForm.Dome,7,1),
        new("凝霜罩",GearSlot.Defense,2,"周身护罩",RelicForm.Dome,8,2),
        new("碧水罩",GearSlot.Defense,3,"周身护罩",RelicForm.Dome,8,3),
        new("玄光罩",GearSlot.Defense,4,"周身护罩",RelicForm.Dome,9,4),
        new("护心佩",GearSlot.Defense,1,"贴身护光",RelicForm.Jade,6,0),
        new("青玉佩",GearSlot.Defense,2,"贴身护光",RelicForm.Jade,6,1),
        new("平安佩",GearSlot.Defense,2,"贴身护光",RelicForm.Jade,7,2),
        new("玄冰佩",GearSlot.Defense,3,"贴身护光",RelicForm.Jade,7,3),
        new("暖阳佩",GearSlot.Defense,4,"贴身护光",RelicForm.Jade,8,4),
        new("镇身玉符",GearSlot.Defense,1,"玉符护体",RelicForm.Charm,7,0),
        new("磐石玉符",GearSlot.Defense,2,"玉符护体",RelicForm.Charm,7,1),
        new("护脉玉符",GearSlot.Defense,2,"玉符护体",RelicForm.Charm,8,2),
        new("凝气玉符",GearSlot.Defense,3,"玉符护体",RelicForm.Charm,8,3),
        new("守元玉符",GearSlot.Defense,4,"玉符护体",RelicForm.Charm,9,4),
        new("火球符",GearSlot.Paper,1,"单体火攻"),
        new("落雷符",GearSlot.Paper,3,"强力雷击"),
        new("爆炎符",GearSlot.Paper,3,"最多波及三敌"),
        new("金刚符",GearSlot.Paper,1,"抵御袭击"),
        new("护身符",GearSlot.Paper,2,"护盾抵伤"),
        new("神行符",GearSlot.Paper,2,"疾行避袭"),
        new("回春符",GearSlot.Paper,1,"缩短养伤时间"),
        new("定身符",GearSlot.Paper,3,"定住来敌止袭"),
        new("遁地符",GearSlot.Paper,4,"脱离本次袭击"),
        ..ForgeLaw.Catalogue()
    ];
    // Small, bounded vocabulary shared by orders, the ledger and the HUD.
    static readonly string[,,] Titles=PrepareTitles();
    static string[,,] PrepareTitles(){
        var result=new string[All.Length,Lore.Ranks.Length,Grades.Length];
        for(int d=0;d<All.Length;d++)
            for(int tier=0;tier<Lore.Ranks.Length;tier++)
                for(int grade=0;grade<Grades.Length;grade++)
                    result[d,tier,grade]=Lore.Ranks[tier]+"·"+Grades[grade]+All[d].Name;
        return result;
    }
    public static readonly Dictionary<string,Design> Relics=Enum.GetValues<Design>()
        .Where(d=>All[(int)d].Slot!=GearSlot.Paper).ToDictionary(d=>All[(int)d].Name);
    public static readonly string[] PlanNames=Array.ConvertAll(All,f=>f.Name+(f.Law==null?"图谱":"锻造法"));
    public static string Title(Design d,int tier,int quality)=>Titles[(int)d,tier,quality];
}
public sealed class Gear {
    public long Id,Ready;
    public int Maker,Tier,Quality,Charge=100;
    public Design Kind;
    public bool Equipped;
    [JsonIgnore] public int Capacity=>Info.Capacity(Quality);
    [JsonIgnore] public int FixedPower=>Info.Power(Quality);
    [JsonIgnore] public Formula Info=>Formula.All[(int)Kind];
    [JsonIgnore] public string Title=>Formula.Title(Kind,Tier,Quality);
}
public sealed class PaperStack {
    public Design Kind;
    public int Tier,Quality;
    public long Count;
    [JsonIgnore] public string Title=>Formula.Title(Kind,Tier,Quality);
}

// Only physical property follows the owner to the scene of death.
public sealed class Manuscript {
    public int Law,Source;
}

public sealed partial class Satchel {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<long>? SkyStones;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<Wearable>? AttireItems;
    public int Pills;
    public List<Manuscript> Copies=new();
    public List<Gear> Gear=new();
    public List<PaperStack> Papers=new();
    public long Ore,Hide,Sheets,Ink,Brushes;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long Timber;
    public long[] Drawings=new long[Formula.All.Length];
    public List<int> Swords=new(),Boats=new();
    public Gear? Worn(GearSlot slot){
        foreach(var item in Gear)if(item.Equipped&&item.Info.Slot==slot)return item;
        return null;
    }
    public void AddPaper(Design kind,int tier,int quality,long count=1){
        foreach(var s in Papers)if(s.Kind==kind&&s.Tier==tier&&s.Quality==quality){s.Count+=count;return;}
        Papers.Add(new(){Kind=kind,Tier=tier,Quality=quality,Count=count});
    }
    public void UsePaper(PaperStack s){if(--s.Count==0)Papers.Remove(s);}
}
public sealed class CraftSkill {
    public int Skill,Made,Failed,Progress;
    public Design? Study;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public CraftBatch? Batch;
}
// Entries capture the names at settlement, never a reference to the two actors.
public readonly struct ShopEntry {
    public long Tick {get;}
    readonly string message;
    readonly string? partner;
    readonly int delta;
    [JsonConstructor] public ShopEntry(long tick,string text){Tick=tick;message=text;}
    internal ShopEntry(long tick,string other,string item,int change){
        Tick=tick;partner=other;message=item;delta=change;
    }
    public string Text=>partner==null?message:delta>0?$"售{partner} {message} +{delta}石":$"购自{partner} {message} -{-delta}石";
}
public sealed partial class Workshop {
    public Vocation Job;
    public Design? Order;
    public int? WearOrder;
    public CraftEntry Entry;
    public Vocation FirstJob;
    public long Joined,LastWork;
    public int Guide,Attempts,WorkTurns,MissedPractice;
    public bool Paused;
    public ulong Known;
    public long Next;
    public int Shifts,Sales,Bought;
    public long Revenue,Spent,LastPurchase=-1;
    public int Pinned;
    public CraftSkill Forge=new(),Scribe=new();
    public List<ShopEntry> Journal=new();
    public CraftSkill SkillOf(Vocation job)=>job==Vocation.Forge?Forge:Scribe;
    public bool Knows(Design d)=>(Known&(1UL<<(int)d))!=0;
    public void Note(long tick,string text)=>Note(new ShopEntry(tick,text));
    internal void Note(ShopEntry entry){
        if(Journal.Capacity==0)Journal.EnsureCapacity(8);
        if(Journal.Count==8)Journal.RemoveAt(0);
        Journal.Add(entry);
    }
}
public sealed partial class Actor {
    public Satchel Bag=new();
    public Workshop Shop=new();
}
public sealed partial class World {
    public long GearSeq;
    internal void BeginCraft(Actor p){
        // No shared rolls: this must never change birth, route or mind decisions.
        int roll=(int)(IdentityRoll(Seed,p.Id,70)%100);
        var job=roll<Math.Min(100,I("artisanRate")*(p.Aim==Aspiration.Craft?1.5:1))?((roll&1)==0?Vocation.Forge:Vocation.Scribe):Vocation.None;
        p.Shop.Job=job;
        if(job!=Vocation.None){
            p.Shop.Journal.EnsureCapacity(8);
            p.Shop.FirstJob=job;p.Shop.Entry=CraftEntry.Adult;p.Shop.Joined=Tick;
        }
        p.Shop.Next=Tick+(1+p.Id%I("craftMonths"))*Month;
        p.Bag.Gear.Add(new(){Id=++GearSeq,Kind=Design.Needle,Equipped=true});
        p.Bag.AddPaper(Design.Fire,0,0);
        p.Bag.Ore+=2;p.Bag.Hide++;p.Bag.Sheets+=2;p.Bag.Ink++;p.Bag.Brushes++;
        if(ProduceAudit!=null)for(int i=0;i<5;i++)AuditSupply(i,i is 0 or 2?2:1,"初始");
    }
    bool HasKit(Actor a)=>Get(a.Id)==a&&!a.Child&&a.End>Tick;
    public static bool Fits(Actor a,Formula f)=>!a.Child&&a.Rank>=(f.Law?.Rank??0);
    public int GearCost(Gear item)=>item.Info.Expense(item.Quality,I("gearCost"));
    static int ValueOf(Design d,int tier,int quality){
        var f=Formula.All[(int)d];
        if(f.Law is {} law)return tier*1000+law.Fee+quality*6;
        return tier*1000+f.Power(quality)*16+(f.Capacity(quality)-100)/10+25-f.Expense(quality,25);
    }
    static int Worth(Gear g)=>ValueOf(g.Kind,g.Tier,g.Quality);
    void FitBest(Actor p,Gear item,bool? group=null){
        var slot=item.Info.Slot;
        if(!Fits(p,item.Info)||(p.Shop.Pinned&(1<<(int)slot))!=0)return;
        if(p.Bag.Worn(slot) is {} old){
            if(RelativeWorth(p,old.Kind,old.Tier,old.Quality,group)>=RelativeWorth(p,item.Kind,item.Tier,item.Quality,group))return;
            old.Equipped=false;
        }
        item.Equipped=true;
    }
    public bool Wear(Actor p,Gear item){
        if(!HasKit(p)||p.Encounter!=null||OpeningBody(p)?.Cast!=null||!p.Bag.Gear.Contains(item)||!Fits(p,item.Info))return false;
        var slot=item.Info.Slot;
        if(p.Bag.Worn(slot) is {} old)old.Equipped=false;
        item.Equipped=true;p.Shop.Pinned|=1<<(int)slot;RefreshOffers(p);
        return true;
    }
    public bool AutoEquip(Actor p){
        if(!HasKit(p)||p.Encounter!=null||OpeningBody(p)?.Cast!=null)return false;
        p.Shop.Pinned=0;
        foreach(var g in p.Bag.Gear)FitBest(p,g);
        RefreshOffers(p);
        return true;
    }
    public bool Recharge(Actor p,Gear item){
        if(!HasKit(p)||item.Charge>=item.Capacity||p.Available==0||!p.Bag.Gear.Contains(item))return false;
        p.Stones--;item.Charge=Math.Min(item.Capacity,item.Charge+I("stoneCharge"));
        p.Shop.Note(Tick,"以一枚灵石补充"+item.Info.Name+"，储灵 "+item.Charge);
        return true;
    }
    // Don't spend even one stone if this activation still couldn't be paid for.
    bool ReadyToUse(Actor p,Gear g)=>g.Equipped&&CanPower(p,g);
    bool CanPower(Actor p,Gear g)=>Fits(p,g.Info)&&g.Ready<=Tick&&
        g.Charge+(long)p.Available*I("stoneCharge")>=GearCost(g);
    bool Trigger(Actor p,Gear g){
        if(!g.Equipped||!Fits(p,g.Info)||g.Ready>Tick)return false;
        int cost=GearCost(g);
        if(g.Charge<cost){
            int stones=(cost-g.Charge+I("stoneCharge")-1)/I("stoneCharge");
            if(p.Available<stones)return false;
            for(int i=0;i<stones;i++)Recharge(p,g);
        }
        g.Charge-=cost;g.Ready=Tick+Month;
        return true;
    }
    void RestoreCharge(Actor p){
        foreach(var item in p.Bag.Gear)if(item.Charge<item.Capacity)item.Charge=Math.Min(item.Capacity,item.Charge+I("gearRegen"));
    }
}
