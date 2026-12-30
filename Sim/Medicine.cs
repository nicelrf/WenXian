using System.Text.Json.Serialization;
using static WenXian.Sim.Medicine;
namespace WenXian.Sim;

// All sources, including a monster drop and a finished dose, create exactly
// one numbered unit per item. A listing holds no copy of this record.
public sealed record Medicinal(long Id,int Kind,int Maker,int Map,int Cell,long Tick,int Formula=-1);
public sealed record Distillation(int Formula,int Site,long Start,long Due,int Chance);
public sealed record Prescription(int Product,string Name,int Months,int Chance,int Yield,params (int Kind,int Count)[] Inputs){
    public int Needs(int item){
        foreach(var pair in Inputs)if(pair.Kind==item)return pair.Count;
        return 0;
    }
}
public static class Medicine {
    public const int Dew=0,Root=1,Orchid=2,Stone=3,WildLotus=4,Bone=5,Blood=6,Core=7,
        Spring=8,SpiritDraught=9,Evergreen=10,Restore=11,CalmDraught=12,Marrow=13,Count=14;
    public static readonly string[] Names=["甘霖草","赤霞参","月心兰","石髓花","玄霜莲","皮骨","精血","妖丹",
        "回春丹","回灵丹","定颜丹","复原丹","清心丹","玉髓丹"];
    public static readonly int[] Price=[2,3,5,7,24,7,12,55,7,9,38,68,15,28];
    public static readonly string[] Notes=[
        "草甸常见，尤喜水边","向阳草坡，偶生于林下","林下多见，灵地亦生","山脚多见，灵气浓处偶生",
        "十万大山独有，喜阴寒山林","妖兽遗材，可炼玉髓丹","妖兽遗材，可引药入脉","妖兽内丹，与玄霜莲同炼",
        "缩短本次养伤时间，每伤一次","恢复一半灵力上限，炼气无效","长留成年容貌，不改寿元与根骨",
        "康复永久伤残，仍须调养新伤","减轻三十点功法冲突积压","本次养伤仅余一成，每伤一次"];
    public static readonly Prescription[] Recipes=[
        new(Spring,"春风散",1,100,2,(Dew,2)),
        new(SpiritDraught,"纳气方",1,95,2,(Dew,1),(Root,1)),
        new(Evergreen,"驻春方",3,82,1,(Orchid,2),(Root,2)),
        new(Restore,"续脉方",4,78,1,(Stone,2),(Orchid,2),(Root,2)),
        new(CalmDraught,"澄心方",2,90,1,(Orchid,1),(Dew,2)),
        new(Marrow,"融骨方",2,95,2,(Bone,1),(Blood,1),(Dew,1)),
        new(Restore,"玄霜续脉方",2,100,2,(Core,1),(WildLotus,1),(Blood,1))];
}
public sealed partial class Actor {
    [field:JsonInclude,JsonPropertyName("furnace"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    [JsonIgnore,JsonPropertyName(nameof(Furnace))] public Distillation? Furnace {get;set{field=value;ChangedActivity();}}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public HerbOrder? HerbTrip;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long NextHerbs;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int MedicineSkill;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool FaceKept;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool WoundDosed;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int SavedRecipe; // index + 1
    public double AppearanceShare(long tick)=>FaceKept?Math.Min(.5,LifeShare(tick)):LifeShare(tick);
}
public sealed partial class Satchel {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<Medicinal>? Medicines;
    public int Doses(int item){
        int n=0;
        if(Medicines!=null)foreach(var unit in Medicines)if(unit.Kind==item)n++;
        return n;
    }
    internal void MoveDose(Satchel to,Medicinal unit){
        if(Medicines?.Remove(unit)!=true)throw new InvalidOperationException("药材或丹品已不在囊中");
        (to.Medicines??=[]).Add(unit);
    }
}
public sealed partial class World {
    public long DrugSeq;
    bool NeedsRestoring(Actor p)=>NeedsRestoration(p);
    bool WildHerbs(int map)=>IsGreatWild(map);

    public string DrugSource(Medicinal unit){
        var m=Maps[unit.Map];
        string verb=unit.Formula>=0?"以"+Recipes[unit.Formula].Name+"炼制":unit.Kind<Bone?"采得":"取得";
        return $"{Who(unit.Maker)}{verb} · {Lore.Date(unit.Tick)} · {m.Name} ({unit.Cell%m.Width},{unit.Cell/m.Width})";
    }
    void MakeDrug(Actor p,int kind,int map,int cell,int count,int recipe=-1,int maker=0,string source="采药"){
        AuditHerb(kind,count,source);
        var stock=p.Bag.Medicines??=[];
        for(int i=0;i<count;i++)stock.Add(new(++DrugSeq,kind,maker==0?p.Id:maker,map,cell,Tick,recipe));
    }
    public bool TryReceiveWildMaterial(Actor p,int kind,int count,string source="山界猎获"){
        if(!HasKit(p)||(uint)kind>2||count is <1 or >10000||!Wild||OnMap(p)<0)return false;
        int cell=ActualCell(p);
        if(cell<0)cell=Cell(p.Site);
        MakeDrug(p,Bone+kind,OnMap(p),cell,count,source:source);
        RefreshOffers(p);return true;
    }
    string MedicineBlock(Actor p,bool dose=false){
        if(!HasKit(p)||!Wild)return "须为在世成年修士，且身在山野地图";
        if(WildThreat(p)!=null||p.Encounter!=null||InCampaign(p))return "交锋或出征中，暂不可用";
        if(p.BusyField||p.Moving||p.Plan!=null||p.Party!=null||p.TalkWith!=0||p.Refining||p.RestAfterEscape>0)return "行程或事务未了";
        if(dose&&p.Act==Work.Heal)return "";
        if(IsPossessed(p)&&ControlBlock() is {Length:>0} busy)return busy;
        if(p.Act is not (Work.Rest or Work.Meditate or Work.Calm))return "须先得闲";
        if(!dose&&(p.Cargo.Count!=0||p.TaskMine>=0||p.Alert!=null||p.Devil))return "另有职责或心绪未宁";
        return "";
    }
    public string MissingIngredients(Actor p,int recipe){
        var f=Recipes[recipe];
        return string.Join("、",f.Inputs.Where(k=>p.Bag.Doses(k.Kind)<k.Count)
            .Select(k=>Medicine.Names[k.Kind]+"×"+(k.Count-p.Bag.Doses(k.Kind))));
    }
    public bool HasIngredients(Actor p,int recipe){
        foreach(var k in Recipes[recipe].Inputs)if(p.Bag.Doses(k.Kind)<k.Count)return false;
        return true;
    }
    public int BrewChance(Actor p,int recipe)=>Math.Clamp(Recipes[recipe].Chance+p.MedicineSkill/5+
        (MemberOf(p) is {} s&&AtSect(p,s)&&s.Has(Hall.Alchemy)?10:0)+I("medicineChance"),0,100);
    public int BrewTime(int recipe)=>Recipes[recipe].Months*Month*I("medicineDuration")/100;
    public string BrewMedicine(Actor p,int recipe){
        if((uint)recipe>=Recipes.Length)return "没有此丹方";
        if(MedicineBlock(p) is {Length:>0} issue)return issue;
        if(OnPassage(p))return PassageNotice;
        if(!HasIngredients(p,recipe))return "缺少"+MissingIngredients(p,recipe);
        var f=Recipes[recipe];int time=BrewTime(recipe);
        var job=new Distillation(recipe,p.Site,Tick,Tick+time,BrewChance(p,recipe));
        // The fire consumes the inputs at ignition. Only the immutable job
        // survives, never a second inventory of sellable or inheritable inputs.
        var items=p.Bag.Medicines!;
        foreach(var k in f.Inputs){
            for(int i=0;i<k.Count;i++)items.RemoveAt(items.FindIndex(m=>m.Kind==k.Kind));
            AuditHerb(k.Kind,-k.Count,"炼丹");
        }
        if(p.Step is {ClearRoad:true})p.Step=null;
        if(p.SavedRecipe==recipe+1)p.SavedRecipe=0;
        Set(p,Work.Rest,time,$"按{f.Name}炼制{Medicine.Names[f.Product]}，守火至{Lore.Date(job.Due)}",job);
        RefreshOffers(p);
        p.Shop.Note(Tick,$"开炉 · {f.Name}，成丹率 {job.Chance}%");
        return "";
    }
    void AbandonFire(Actor p){
        var job=p.Furnace;
        p.Furnace=null;
        if(Get(p.Id)!=p||job==null)return;
        var recipe=Recipes[job.Formula];
        if(recipe.Product==Restore||recipe.Inputs.Any(ingredient=>ingredient.Kind==WildLotus))
            LifeEvent(p,Deed.Craft,$"炼制{Medicine.Names[recipe.Product]}时守火中断，一炉药材尽毁",
                "这一炉药材已毁。若还要炼，得重新凑齐用料。");
        else FactOf(p,Deed.Craft,"守火中断，一炉药材尽毁",personal:true);
    }
    void CheckFurnace(Actor p,Distillation job){
        if(p.Site!=job.Site||p.Act!=Work.Rest||p.Water!=null||p.Encounter!=null||p.Mind.Interrupted){
            AbandonFire(p);return;
        }
        if(job.Due>Tick)return;
        p.Furnace=null;
        var f=Recipes[job.Formula];
        bool success=job.Chance==100||job.Chance>0&&Chance(job.Chance);
        p.MedicineSkill=Math.Min(100,p.MedicineSkill+(success?3:2));
        if(success)MakeDrug(p,f.Product,Area[job.Site],Cell(job.Site),f.Yield,job.Formula);
        string note="以"+f.Name+(success?"炼得"+Medicine.Names[f.Product]+" × "+f.Yield:"试炼，火候未稳，丹药尽毁");
        p.Shop.Note(Tick,note);
        bool mastery=success&&NewCraftMastery(p,CraftMastery.Medicine,p.MedicineSkill);
        if(mastery||f.Product==Restore||f.Inputs.Any(ingredient=>ingredient.Kind==WildLotus))
            LifeEvent(p,Deed.Craft,note+(mastery?"，炼丹手艺由此大成":""),success?$"{Medicine.Names[f.Product]}已成，这次的火候得好好记下。":
                $"这炉{Medicine.Names[f.Product]}未能成丹，先前备下的药料也收不回了。");
        else FactOf(p,Deed.Craft,note,personal:true);
        if(success)RecognizeCraftMastery(p,CraftMastery.Medicine,p.MedicineSkill);
        if(!IsPossessed(p))TakeNeededDose(p);
        RefreshOffers(p);
    }
    public string DoseBlock(Actor p,int item){
        if(item<Spring||item>=Medicine.Count)return "原料须先炼成丹药";
        if(MedicineBlock(p,true) is {Length:>0} issue)return issue;
        if(p.Bag.Doses(item)==0)return "囊中无此药";
        return item switch{
            Spring or Marrow when p.Act!=Work.Heal||p.Until<=Tick+1=>"尚无须调养的伤势",
            Spring or Marrow when p.WoundDosed=>"本次伤势已服过药",
            SpiritDraught when p.Rank==0||p.Spirit>=Stats(p).Spirit=>"当前无须补灵",
            CalmDraught when p.Stress<=0=>"没有积压的冲突",
            Evergreen when p.FaceKept=>"容貌已定",
            Restore when !NeedsRestoring(p)=>"未留下永久伤残",
            _=>""
        };
    }
    public string UseMedicine(Actor p,int item,long unitId=0){
        if(DoseBlock(p,item) is {Length:>0} issue)return issue;
        var inv=p.Bag.Medicines!;
        var unit=inv.Find(t=>t.Kind==item&&(unitId==0||unitId==t.Id));
        if(unit==null)return "这颗丹药已不在药匣";
        string result;
        switch(item){
            case Spring:case Marrow:
                long before=p.Until;
                p.Until=Tick+Math.Max(1,(before-Tick)*(item==Marrow?10:100-I("medicineHeal"))/100);
                if(p.Mind.Request is {} call&&call.Delivered>=p.Until)Dismiss(p,false);
                p.WoundDosed=true;result=$"调养缩短 {before-p.Until} 刻";break;
            case SpiritDraught:
                double cap=Stats(p).Spirit;double gain=Math.Min(cap-p.Spirit,cap*.5);
                p.Spirit=Math.Min(cap,p.Spirit+gain);result=$"灵力恢复 {gain:0.#}";break;
            case Evergreen:p.FaceKept=true;result="留住成年容貌，寿数如故";break;
            case CalmDraught:
                double less=Math.Min(p.Stress,30);p.Stress-=less;result=$"冲突积压减轻 {less:0.#}";break;
            case Restore:
                if(!HealDisability(p))return "未能康复，丹药仍在囊中";
                result="旧伤残已康复";break;
            default:return "请选择成丹";
        }
        inv.Remove(unit);
        string msg=$"服{Who(unit.Maker)}所炼{Medicine.Names[item]}，{result}";
        p.Shop.Note(Tick,msg);
        if(item!=Restore)FactOf(p,Deed.Craft,msg,personal:true);
        RefreshOffers(p);return "";
    }

    bool ValidDrug(Medicinal u)=>u!=null&&u.Id>0&&u.Id<=DrugSeq&&(uint)u.Kind<Medicine.Count&&u.Maker>0&&u.Maker<=Seq&&
        u.Tick>=0&&u.Tick<=Tick&&(uint)u.Map<Maps.Length&&(uint)u.Cell<Maps[u.Map].Cells.Length&&
        (u.Kind<Spring?u.Formula==-1:(uint)u.Formula<Recipes.Length&&Recipes[u.Formula].Product==u.Kind);
    bool ValidMedicineWork(Actor p){
        if(!ValidHerbSearch(p))return false;
        if(p.MedicineSkill is <0 or >100||(uint)p.SavedRecipe>Recipes.Length||p.NextHerbs<0||p.NextHerbs>Tick+Year*2||
            p.Child&&(p.Furnace!=null||p.HerbTrip!=null||p.FaceKept||p.SavedRecipe!=0))return false;
        if(p.HerbTrip is {} order&&(!p.Moving||order.Site!=p.Target||!ValidSite(order.Site)||Area[order.Site]!=Area[p.Site]||
            p.Act!=Work.Wander||order.Kind is <0 or >=Bone))return false;
        return p.Furnace is not {} j||((uint)j.Formula<Recipes.Length&&j.Site==p.Site&&j.Start>=0&&j.Start<=Tick&&
            j.Due>Tick&&j.Due<=j.Start+Year*2&&j.Chance is >=0 and <=100&&p.Act==Work.Rest&&!p.Moving&&p.Until==j.Due);
    }
}
