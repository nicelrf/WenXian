using System.Text.Json.Serialization;

namespace WenXian.Sim;

// Catalogue keys are dense within one save version. Entries keep the original mesh indices.
// Condition, upgrade costs and provenance travel with the physical piece.
public enum BodySlot { Weapon, Crown, Shirt, Robe, Trousers, Belt, Bracers, Boots, Ring, Necklace }
public enum Affinity { Attack, Defense, Mana, Life, Myth }
public enum WearSource { Journey, Purchase, Gift, Crafted, Realm }
public readonly record struct WearBonus(int Attack,int Defense,int Mana,int Months){
    public static WearBonus operator +(WearBonus a,WearBonus b)=>new(a.Attack+b.Attack,a.Defense+b.Defense,a.Mana+b.Mana,a.Months+b.Months);
    public static WearBonus operator -(WearBonus a,WearBonus b)=>new(a.Attack-b.Attack,a.Defense-b.Defense,a.Mana-b.Mana,a.Months-b.Months);
    public string LifeText=>Months<12?$"{Months}月":Months%12==0?$"{Months/12}年":$"{Months/12}年{Months%12}月";
}
public sealed record Pattern(int Key,string Name,int Rank,BodySlot Slot,Affinity Focus,int Style,WearBonus Bonus,int Price){
    public bool Myth=>Focus==Affinity.Myth;
    internal int Durability=>400+150*Rank+20*(int)Focus;
}
public static class Armory {
    public static readonly string[] Slots=["武器","头冠","内衬","外袍","长裤","腰带","护腕","靴履","指环","项链"];
    public static readonly string[] Focuses=["攻击","防御","灵力","延寿","神话"];
    public static readonly string[] Sets=["青鸾栖梧","玄武负碑","金乌巡天","应龙行雨","太一开天"];
    public static readonly string[] Origins=["奇遇","购入","天赐","打造","秘境"];
    static readonly string[] Names=[
        "逐雀 斩棘 裂竹 飞萤 赤练 惊鸿 破雾 听雷 穿杨 疾风",
        "岩松 护溪 伏石 磐根 镇山 固本 守拙 铁壁 藏锋 定川",
        "采霞 凝露 观澜 汲泉 流萤 听潮 归气 晓月 栖云 引星",
        "延春 白芷 碧桃 青藤 小满 养元 甘露 松龄 鹤归 长青",
        "饮霜 掣电 逐浪 断流 驭风 挽弦 虎啸 破甲 奔雷 诛邪",
        "铜关 镇岳 玄垒 盘石 犀甲 拒霜 屏澜 镇魄 山河 护法",
        "聚霞 灵台 含光 饮月 泊烟 云津 玉液 碧涧 寒潭 回风",
        "芝兰 春晖 翠柏 延祚 福寿 养真 桃源 灵芝 参露 南山",
        "烬明 丹焰 落日 啸月 赤霄 斩蛟 破军 烈阳 惊涛 流火",
        "紫阙 金城 九垒 悬峰 岳峙 沧壁 北固 伏龙 玄罡 罗城",
        "结露 蕴华 金庭 玄泉 三花 黄庭 云海 汐月 丹池 泉眼",
        "长乐 琼枝 还丹 续命 驻颜 霞寿 延年 千椿 琼浆 返春",
        "劫火 龙吟 裂空 碎岳 诛魔 沉星 焚海 横霄 雷霆 斩魂",
        "天堑 负山 弥罗 北冥 玄冥 天门 万仞 无隙 玉京 镇海",
        "归藏 灵枢 紫府 元泉 星渊 玄牝 昆池 朝元 月魄 虚室",
        "玉髓 长生 蟠桃 万春 归元 不老 瑶池 丹霞 椿龄 仙醪",
        "开劫 断界 裁天 诛仙 陨日 贯虹 绝尘 焚星 灭道 破虚",
        "不动 擎天 无垢 无量 鸿蒙 镇界 亘古 天柱 不周 万法",
        "混元 无相 太虚 造化 星汉 周天 乾坤 天河 归墟 道源",
        "同寿 无疆 永年 太初 长明 岁华 万古 轮回 常寂 不朽"
    ];
    static readonly string[] Forms=[
        "剑 刀 枪 戟 战斧 金锤 拳套 法杖 长弓",
        "玉冠 莲冠 道冠 云冠 银冠 鹤冠 星冠 梁冠 法冠 金冠",
        "布衬 绸衬 纱衬 锦衬 绢衬 罗衬 丝衬 绫衬 雪衬 绣衬",
        "道袍 鹤氅 长袍 法袍 锦袍 云袍 纱袍 灵袍 羽衣 仙袍",
        "布裤 绸裤 绫裤 锦裤 云裤 练功裤 丝裤 束脚裤 行山裤 绣裤",
        "腰带 绶带 佩带 锦带 玉带 银带 丝绦 束带 金带 宝带",
        "腕带 铜护腕 腕甲 铁护腕 护腕 腕环 玉护腕 银护腕 臂钏 金护腕",
        "布靴 云履 快靴 轻履 长靴 道履 软靴 锦履 飞靴 仙履",
        "指环 铜戒 玉戒 银戒 灵戒 宝戒 玄戒 法戒 金戒 仙戒",
        "项链 玉坠 银链 珠链 璎珞 灵坠 宝链 颈环 金链 仙坠"
    ];
    static readonly string[] Myths=[
        "空 鸾羽花冠 梧桐丝衬 栖霞羽衣 落英绫裤 碧枝腰带 归巢护腕 凌烟云履 双栖指环 凤鸣项链",
        "玄武镇潮杖 负碑法冠 灵蛇内衬 玄甲道袍 北海玄裤 盘虬玉带 龟纹护腕 踏浪长靴 沉渊指环 玄水项链",
        "金乌逐日弓 曜灵金冠 曦光锦衬 扶桑焰袍 熔金长裤 赤轮腰带 三足护腕 巡天火履 阳燧指环 日珥项链",
        "应龙布雨枪 云角龙冠 霖雨绡衬 四海鳞袍 惊蛰绸裤 沧溟玉带 雷泽护腕 行雨灵靴 逆鳞指环 骊珠项链",
        "太一开天斧 星斗帝冠 先天道衬 玄黄法袍 太清仙裤 河图金带 两仪护腕 踏虚仙履 无极指环 混沌项链"
    ];
    static readonly int[] MythWeapons=[-1,7,8,2,4];
    // Per-slot emphasis. Attack and defense are basis points, spirit is a flat cap.
    static readonly int[][] Weights=[
        [160,90,80,105,90,100,130,95,120,85],
        [80,115,115,155,125,95,120,100,80,90],
        [90,125,105,95,80,110,85,95,135,150],
        [80,100,135,115,100,120,85,95,110,155]
    ];
    static readonly int[] ManaScale=[1,2,8,180,420000];
    internal static int ManaUnit(int rank)=>ManaScale[rank];
    static readonly int[] Costs=[4,24,110,500,2200];
    public const int Gloves=6,Staff=7,Bow=8,WeaponCount=9;
    static readonly Pattern[] catalogue=Build();
    public static readonly IReadOnlyList<Pattern> All=Array.AsReadOnly(catalogue);
    internal static Pattern ByKey(int key)=>catalogue[key];
    public static readonly Pattern[] Tradable=All.Where(d=>d.Slot==BodySlot.Weapon&&!d.Myth).ToArray();
    static readonly Dictionary<int,int> listings=Tradable.Select((d,i)=>(d.Key,i)).ToDictionary(x=>x.Key,x=>x.i);
    public static int MarketCode(Pattern d)=>Exchange.FirstWeapon+listings[d.Key];
    static readonly Dictionary<(int,BodySlot,Affinity),Pattern[]> groups=All
        .GroupBy(d=>(d.Rank,d.Slot,d.Focus)).ToDictionary(g=>g.Key,g=>g.ToArray());
    public static IReadOnlyList<Pattern> Choices(int rank,BodySlot slot,Affinity focus)=>
        groups.TryGetValue((rank,slot,focus),out var all)?all:Array.Empty<Pattern>();
    public static Pattern Get(int rank,BodySlot slot,Affinity focus,int n=0)=>Choices(rank,slot,focus)[n];
    public static Pattern Weapon(int rank,int style,Affinity focus=Affinity.Attack)=>
        Choices(rank,BodySlot.Weapon,focus).First(d=>d.Style==style);
    public static bool Allows(Actor p,Pattern d)=>d.Slot!=BodySlot.Weapon||
        p.Rank>0&&p.MainSecret!=SecretArt.Giant&&(p.MainSecret!=SecretArt.Swords||d.Style==0)&&
        (d.Style==Staff?p.Path==Discipline.Spirit:p.Path==Discipline.Body);
    public static string Restriction(Pattern d)=>d.Style==Staff?"灵修专用":"体修专用";
    public static IEnumerable<Pattern> Set(int rank){
        for(int i=rank==0?1:0;i<10;i++)yield return Get(rank,(BodySlot)i,Affinity.Myth);
    }
    static Pattern[] Build(){
        var names=Names.Select(s=>s.Split(' ')).ToArray();
        var forms=Forms.Select(s=>s.Split(' ')).ToArray();
        var myth=Myths.Select(s=>s.Split(' ')).ToArray();
        var all=new List<Pattern>(1993);
        int key=0;
        for(int r=0;r<5;r++)for(int s=0;s<10;s++)for(int i=0;i<=40;i++){
            if(s==0&&r==0)continue;
            int f=i/10,n=i%10;
            bool rare=i==40;
            int style=rare?MythWeapons[r]:(n+r*3+f*2+s)%10;
            if(s==0&&style==9)continue;
            string name=rare?myth[r][s]:names[r*4+f][n]+forms[s][style];
            if(s==0&&style==Gloves&&r==1&&f==0)name="破山拳套";
            // A more specialized piece trades away part of its secondary effect.
            int secondary=(f+1+n%3)%4;
            int Points(int attr){
                int strength=rare?22:f==attr?14+n*2:secondary==attr?9-n/2:0;
                int weight=Weights[attr][s];
                return attr switch{
                    0 or 1=>(strength*weight*(10+3*r)+50)/100,
                    2=>(strength*weight*ManaScale[r]+250)/500,
                    _=>(strength*weight*(1<<r)+50)/100
                };
            }
            var bonus=new WearBonus(Points(0),Points(1),Points(2),Points(3));
            int price=rare?0:Costs[r]*(4+n+(s==0?2:0))/4;
            all.Add(new(key++,name,r,(BodySlot)s,(Affinity)f,style,bonus,price));
        }
        return all.ToArray();
    }
}

public sealed partial class Wearable {
    public long Id,Created;
    public int Key,FirstOwner;
    public WearSource Source;
    public bool Equipped;
    [JsonIgnore] public Pattern Info=>Armory.ByKey(Key);
}
public sealed partial class Actor {
    public bool ManualWear;
    [JsonIgnore] internal Wearable?[]? EquippedSlots;
    [JsonIgnore] internal int BrokenSlots;
    internal void TrackSlot(BodySlot slot,Wearable? item){
        int bit=1<<(int)slot;
        if(item is {Broken:true})BrokenSlots|=bit;
        else BrokenSlots&=~bit;
    }
    [JsonIgnore] public WearBonus Benefits {get;internal set{field=value;ChangedActivity();}}
    public Wearable? Wearing(BodySlot slot)=>EquippedSlots?[(int)slot];
    // Bare lifespan is the only deadline written to disk. Restoring or changing
    // a loadout never increments this value. Promotion rebases it once.
    [JsonIgnore] public long End {
        get=>NaturalEnd+(long)Benefits.Months*World.Month;
        set=>NaturalEnd=value-(long)Benefits.Months*World.Month;
    }
}
