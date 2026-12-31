using static WenXian.Sim.Medicine;
namespace WenXian.Sim;

public sealed partial class World {
    // Index the heavenly listing by its existing, serialised ingredient kind.
    static readonly Dictionary<string,int> mountainKeys=new(){
        ["mountain.lingzhi"]=Lingzhi,["mountain.fruit"]=SunFruit,["mountain.lotus"]=WildLotus,
        ["mountain.sand"]=GoldSand,["mountain.blood"]=AgedBlood,["mountain.bone"]=ThunderBone,
        ["mountain.ginseng"]=BloodRoot,["mountain.essence"]=VeinEssence,["mountain.scale"]=DragonScale,
        ["mountain.heart"]=WoodHeart
    };
    static void AddMountainGoods(List<Treasure> items){
        foreach(var (key,kind) in mountainKeys){
            int cost=kind switch{SunFruit=>50,GoldSand=>100,_=>Price[kind]*3/2};
            items.Add(new(key,"材料",Medicine.Names[kind],cost,Notes[kind]+"。交易行基价 "+Price[kind]+" 灵石。"));
        }
    }
    void DeliverMountainGoods(Actor p,int kind,int count,bool gift){
        int map=Area[p.Site],cell=OnMap(p)==map?ActualCell(p):-1;
        MakeDrug(p,kind,map,cell<0?Cell(p.Site):cell,count,gift?-3:-2,source:gift?"天赐":"宝阁");
    }

    // A mountain plot may contain one other resource. Both grow back on the
    // same saved clock. Rendering, prospecting and harvesting use this roll.
    static int MountainFind(Region map,int cell,double qi,bool wood,bool bank,bool rock){
        uint value=IdentityRoll(map.Seed,cell,87214)%100;
        int depth=EdgeDistance(map,cell);
        if(depth>=47&&wood&&value<13)return WoodHeart;
        if(depth>=35&&rock&&value<20)return VeinEssence;
        if(depth>=27&&qi>=1&&value<22)return BloodRoot;
        if(bank&&value<75)return GoldSand;
        if(depth>24)return -1;
        if(wood&&value<35)return SunFruit;
        return value<(wood?78:36)?Lingzhi:-1;
    }
    static int MountainMonths(int kind)=>kind switch{
        Lingzhi=>12,SunFruit=>18,GoldSand=>30,BloodRoot=>60,VeinEssence=>84,WoodHeart=>156,_=>0
    };
    void ReceiveMountainFind(Actor collector,int kind,int cell,bool hunt){
        bool team=MountainParty(collector);
        var holder=team?MountainLootRecipient(collector):collector;
        MakeDrug(holder,kind,GreatWildMap,cell,1,maker:collector.Id,source:hunt?"山界狩猎":"山界采集");
        var country=Mountains!;
        if(hunt)country.RaritiesHunted++;else country.RaritiesGathered++;
        if(country.Visits.TryGetValue(holder.Id,out var visit))visit.Rarities++;
        if(team)FactOf(holder,Deed.Loot,"分得山中所获·"+Medicine.Names[kind]+"一份",collector.Id,personal:true);
        RefreshOffers(holder);
    }
    string RareHunt(Actor p,WildBeast beast){
        if(!IsGreatWild(beast.Map)||OnMap(p)!=beast.Map)return "";
        // The creature's identity is stable even if the killing blow is
        // delayed by one tick. A beast that wandered into a human map drops none.
        uint roll=IdentityRoll(Seed,beast.Id,85221)%100;
        int kind=beast.Boss&&roll<(beast.Kind==6?55:14)?DragonScale:
            (beast.Boss||beast.Grade>=2)&&roll<45?ThunderBone:
            roll<16+beast.Grade*12?AgedBlood:-1;
        if(kind<0)return "";
        ReceiveMountainFind(p,kind,beast.Cell,true);
        return "、"+Medicine.Names[kind]+"一份";
    }

    bool CanGrow(Actor p)=>p.Rank<4&&p.Xp<Need(p)&&Rate(p)>0;
    bool CanBrewGrowth(Actor p)=>Tick>=p.NextGrowthPill&&p.Bag.Doses(GrowthPill)==0&&CanGrow(p);
    bool WantsLingzhiHealing(Actor p)=>p.Bag.Doses(Marrow)==0&&(p.Bag.Doses(Spring)==0||p.InjuryUntil>Tick||Herbalist(p));
    static bool AcquiredFromOthers(Actor p,int kind){
        foreach(var u in p.Bag.Medicines!)if(u.Kind==kind&&(u.Maker!=p.Id||u.Formula==-2))return true;
        return false;
    }
    bool ReserveMountainDose(Actor p,int kind){
        // A poor forager can try selling the fresh harvest first, then prepare
        // their own dose if nobody bought it. Buyers have already paid for it.
        if(IsGreatWild(Area[p.Site])||!WantsMountainGood(p,kind))return false;
        if(p.Available>=I("stoneFloor")||p.InjuryUntil>Tick&&kind==Lingzhi)return true;
        foreach(var u in p.Bag.Medicines!)
            if(u.Kind==kind&&(u.Maker!=p.Id||u.Formula==-2||Tick-u.Tick>=2*Year))return true;
        return false;
    }
    bool WantsMountainGood(Actor p,int kind){
        var bag=p.Bag;var job=p.Shop.Job;
        return kind switch{
            Lingzhi=>WantsLingzhiHealing(p)||p.Rank>0&&bag.Doses(SpiritDraught)==0&&(Herbalist(p)||p.Spirit<Stats(p).Spirit*.65),
            SunFruit=>CanBrewGrowth(p),
            WildLotus=>bag.Doses(Core)>0&&bag.Doses(Blood)>0&&bag.Doses(Restore)==0,
            BloodRoot=>NeedsRestoring(p)&&bag.Doses(Restore)==0,
            GoldSand=>job==Vocation.Forge&&p.Sword==0&&p.Boat==0&&p.Shop.Forge.Skill>=15,
            AgedBlood=>job==Vocation.Scribe&&CraftTier(p,p.Shop.Scribe)>=1,
            ThunderBone=>job==Vocation.Forge&&CraftTier(p,p.Shop.Forge)>=1,
            DragonScale=>job==Vocation.Forge&&p.Shop.Project is {} d&&PatternOf(d).Rank>=3,
            VeinEssence=>p.Cave>=0&&Caves.TryGetValue(p.Cave,out var home)&&home.Level<4&&!home.Inlaid,
            WoodHeart=>MemberOf(p) is {WildCourt:true} sect&&sect.Leader==p.Id&&sect.ArrayLibrary.Count>0&&
                sect.Formation is not {Rooted:true}&&sect.Stock.Doses(kind)==0,
            _=>false
        };
    }
    bool SpendMountainGood(Satchel bag,int kind,string use){
        if(bag.Medicines is not {Count:>0} stock)return false;
        int i=stock.FindIndex(u=>u.Kind==kind);if(i<0)return false;
        stock.RemoveAt(i);AuditHerb(kind,-1,use);return true;
    }
    // Fine ingredients are optional. Apply the modifier to the existing
    // batch once at ignition, so reloading cannot spend it or reroll it.
    void EnrichBatch(Actor p,CraftBatch batch,int tier,bool ink){
        if(tier<1||p.Bag.Medicines is not {Count:>0})return;
        int kind=ink?AgedBlood:tier>=3&&batch.Recipe is {} high&&ForgeLaw.Is(high)&&p.Bag.Doses(DragonScale)>0?DragonScale:ThunderBone;
        if(!SpendMountainGood(p.Bag,kind,ink?"制符":"炼器"))return;
        batch.Chance=Math.Min(100,batch.Chance+(kind==DragonScale?30:15));
        batch.QualityRoll=Math.Min(59,batch.QualityRoll+(kind==DragonScale?59:30));
        p.Shop.Note(Tick,"投入"+Medicine.Names[kind]+"一份，"+batch.Name+"成率与品质提升");
        RefreshOffers(p);
    }
    // This uses a smith's work shift. It never changes range, terrain,
    // available flight energy or any of the normal landing checks.
    bool ForgeFlight(Actor p){
        var bag=p.Bag;
        if(p.Sword!=0||p.Boat!=0||p.Shop.Forge.Skill<15||bag.Doses(GoldSand)==0)return false;
        bool boat=p.PreferBoat;
        int ore=boat?2:4,hide=boat?3:1;
        if((boat?BoatSeq:SwordSeq)==int.MaxValue||bag.Ore<ore||bag.Hide<hide)return false;
        if(!SpendMountainGood(bag,GoldSand,"炼制飞行法器"))return false;
        bag.Ore-=ore;bag.Hide-=hide;
        AuditSupply(0,-ore,"炼制飞行法器");AuditSupply(1,-hide,"炼制飞行法器");
        if(boat)p.Boat=++BoatSeq;else p.Sword=++SwordSeq;
        string text=$"耗乌金灵砂一份、玄铁{ore}份、兽皮{hide}份，炼成"+(boat?"渡云舟":"青锋剑");
        p.Shop.Note(Tick,text);FactOf(p,boat?Deed.Boat:Deed.Sword,text,personal:true);
        RefreshOffers(p);return true;
    }
}
