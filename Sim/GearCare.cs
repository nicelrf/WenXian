using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class Wearable {
    public const int LastGrade=10;
    [JsonRequired] public int Grade=1;
    [JsonRequired] public int Wear;
    [JsonRequired] public int Basis;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Paid;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Attempts;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int SaleLimit;
    [JsonIgnore] public int Capacity=>Info.Durability;
    [JsonIgnore] public int Durability=>Capacity-Wear;
    [JsonIgnore] public bool Broken=>Durability==0;

    // Round once from the catalogue. Changing suits and restoring saves never compound bonuses.
    public WearBonus AtGrade(int grade){
        var b=Info.Bonus;
        if(grade==1)return b;
        int factor=45+7*(grade-1);
        int Scale(int n)=>(int)(((long)n*factor+22)/45);
        return new(Scale(b.Attack),Scale(b.Defense),Scale(b.Mana),Scale(b.Months));
    }
    [JsonIgnore] public WearBonus Bonus {
        get{
            var b=AtGrade(Grade);
            // A cracked piece stays in its slot and still anchors the owner's lifespan.
            return Broken?new(0,0,0,b.Months):b;
        }
    }
}

public sealed partial class Actor {
    [JsonIgnore] public Pattern? UsableWeapon=>Wearing(BodySlot.Weapon) is {Broken:false} w?w.Info:null;
}

public enum CareAction { Upgrade, Repair, Recycle }
public readonly record struct CareQuote(CareAction Action,int Owner,long Serial,int Grade,int Wear,int Attempts,bool Equipped,
    int Stones,int FailurePerThousand,string Block);

public sealed partial class World {
    // Myths have no shop listing. Value them at 1.5 times a top regular of that slot.
    static int CareBase(Pattern d)=>d.Myth?
        Armory.Choices(d.Rank,d.Slot,Affinity.Attack)[^1].Price*3/2:d.Price;
    int CarePrice(Pattern d)=>Math.Max(1,(CareBase(d)*I("wearPrice")+50)/100);
    static int InitialBasis(Pattern d,WearSource source,int price){
        if(source==WearSource.Gift)return 0;
        var material=ForgeCost(d);
        return source==WearSource.Crafted?Math.Min(price,material.Ore+material.Hide):price;
    }
    Wearable MakeWear(Actor p,Pattern design,WearSource source)=>new(){
        Id=++WearSeq,Key=design.Key,FirstOwner=p.Id,Created=Tick,Source=source,
        Basis=InitialBasis(design,source,CarePrice(design))
    };

    // Exact powers of 1.2, indexed by the grade BEFORE the attempt.
    static readonly int[] UpgradeRate=[0,390625,468750,562500,675000,810000,972000,1166400,1399680,1679616];
    static int UpgradeFee(int price,int grade,int rate)=>
        (int)(((long)price*rate*UpgradeRate[grade]+39062499)/39062500);
    static int PaidLimit(int price,int grade,int rate){
        int total=0;
        for(int i=1;i<grade;i++)total+=UpgradeFee(price,i,rate);
        return total;
    }
    static bool ValidCare(Wearable w){
        if(w.Grade is <1 or >Wearable.LastGrade||w.Wear<0||w.Wear>w.Capacity||
           w.Attempts<w.Grade-1||w.Paid<w.Grade-1||w.SaleLimit<0||
           w.Ask<0||w.ListedBy<0||(w.Ask==0)!=(w.ListedBy==0)||w.Ask>0&&(w.Equipped||!Garment(w))||
           w.SaleLimit!=0&&(w.Info.Myth||w.Info.Slot!=BodySlot.Weapon||w.SaleLimit>w.Info.Price*5*12))return false;
        int max=CareBase(w.Info)*5;
        if(w.Basis<InitialBasis(w.Info,w.Source,Math.Max(1,(CareBase(w.Info)+5)/10))||
           w.Basis>InitialBasis(w.Info,w.Source,max))return false;
        return w.Paid<=PaidLimit(max,w.Grade,25);
    }
    int MendFee(Wearable item)=>(int)(((long)item.Wear*CarePrice(item.Info)*I("wearMend")+9999)/10000);
    int RecycleValue(Wearable item){
        if(item.Source==WearSource.Gift||item.Broken)return 0;
        int price=CarePrice(item.Info);
        int paid=Math.Min(item.Paid,PaidLimit(price,item.Grade,I("wearUpgrade")));
        long amount=(long)Math.Min(price,item.Basis)*I("wearSalvage")+20L*paid;
        int cash=(int)(amount*item.Durability/(100*item.Capacity));
        return item.SaleLimit>0?Math.Min(cash,item.SaleLimit-1):cash;
    }
    bool FightingBeast(Actor p)=>WildFighters?.TryGetValue(p.Id,out var f)==true&&
        (f.NextAttack>Tick||f.Last+2*TickRate>Tick);
    public CareQuote QuoteCare(Actor p,Wearable item,CareAction action){
        int price=0,risk=0;
        CareQuote Result(string why)=>new(action,p.Id,item.Id,item.Grade,item.Wear,item.Attempts,item.Equipped,price,risk,why);
        if(p.Bag.AttireItems?.Contains(item)!=true)return Result("此件已不在随身装备中");
        if(!HasKit(p))return Result("须由在世的成年修士整备");
        string block=WearActivityBlock(p);
        if(block!="")return Result(block);
        switch(action){
            case CareAction.Upgrade:
                if(item.Broken)return Result("请先维修破损装备");
                if(item.Grade==Wearable.LastGrade)return Result("已达十阶");
                if(item.Attempts==int.MaxValue)return Result("强化次数已达上限");
                price=UpgradeFee(CarePrice(item.Info),item.Grade,I("wearUpgrade"));
                risk=Math.Min(1000,((40+25*item.Info.Rank+18*(item.Grade-1))*I("wearRisk")+50)/100);
                break;
            case CareAction.Repair:
                if(item.Wear==0)return Result("耐久已满");
                price=MendFee(item);
                break;
            case CareAction.Recycle:
                if(item.Equipped)return Result(p.End-(long)item.Bonus.Months*Month<=Tick?"续命所需，不能卸下":"请先卸下");
                price=RecycleValue(item);
                return Result(price>int.MaxValue-p.Stones?"灵石已达上限":"");
            default:return Result("未知整备操作");
        }
        return Result(price>p.Available?$"可用灵石还差 {price-p.Available} 枚":"");
    }
    void UpdateBonus(Actor p,Wearable item,WearBonus old){
        if(!item.Equipped)return;
        p.Benefits=p.Benefits-old+item.Bonus;
        p.TrackSlot(item.Info.Slot,item);
        p.Spirit=Math.Min(p.Spirit,Stats(p).Spirit);
    }
    void GearNote(Actor p,string text){
        p.Shop.Note(Tick,text);
        FactOf(p,Deed.Equipment,text,personal:true);
    }
    // An actionable quote is bound to an object, grade, wear, paid attempt and price.
    // Check all of them again BEFORE changing money, rolling or touching public offers.
    public bool ApplyCare(Actor p,Wearable item,CareQuote offer,out string result){
        var now=QuoteCare(p,item,offer.Action);
        result=now.Block;
        if(result!="")return false;
        if(offer!=now){result="装备状态或报价有变，请重新核对";return false;}
        string name=$"{item.Info.Name}（编号 {item.Id}）";
        int cost=now.Stones;
        if(now.Action==CareAction.Recycle){
            p.Bag.AttireItems!.Remove(item);
            SunkenWear.Add(item.Id);
            p.Stones+=cost;
            result=$"回收{name}，得 {cost} 枚灵石";
        }else{
            var before=item.Bonus;
            p.Stones-=cost;
            if(now.Action==CareAction.Repair){
                item.Wear=0;
                result=$"花 {cost} 枚灵石修好{name}，耐久已满";
            }else{
                item.Attempts++;
                bool failed=now.FailurePerThousand>0&&Pick(1000)<now.FailurePerThousand;
                if(!failed){item.Grade++;item.Paid+=cost;}
                result=$"花 {cost} 枚灵石强化{name}，"+(failed?$"失手，仍为 {item.Grade} 阶":$"升至 {item.Grade} 阶");
            }
            UpdateBonus(p,item,before);
        }
        RefreshOffers(p);
        GearNote(p,result);
        return true;
    }

    void WearDown(Actor p,Wearable item,int loss){
        int capacity=item.Capacity;
        if(loss<=0||item.Wear>=capacity)return;
        if(item.Wear+loss<capacity){item.Wear+=loss;return;}
        var before=item.Bonus;
        item.Wear=capacity;
        UpdateBonus(p,item,before);
        if(p.TradingAt>=0&&item.Info.Slot==BodySlot.Weapon)RefreshOffers(p);
        string note=$"{item.Info.Name}（编号 {item.Id}）在交战中破损，待维修"+(before.Months>0?"，延寿仍在":"");
        if(item.Equipped&&before.Months>0&&p.End-(long)before.Months*Month<=Tick){
            p.Shop.Note(Tick,note);
            LifeEvent(p,Deed.Equipment,note+"，当前仍靠此物续命","好在损的是装备的耐久，续命的效力还在。得尽早修好。");
        }else GearNote(p,note);
    }
    void WearOnStrike(Actor p,string move){
        if(p.Wearing(BodySlot.Weapon) is {} item&&item.Info.Name==move)
            WearDown(p,item,I("wearLoss"));
    }
    void WearOnHit(Actor p){
        if(p.EquippedSlots is not {} slots)return;
        int loss=I("wearLoss");
        if(loss==0)return;
        for(int i=1;i<slots.Length;i++)if(slots[i] is {} item)WearDown(p,item,loss);
    }
}
