using static WenXian.Sim.Lore;

namespace WenXian.Sim;

public sealed partial class World {
    public long WearSeq;
    public int WearPrice(Pattern design)=>design.Myth?0:Math.Max(1,(design.Price*I("wearPrice")+50)/100);

    static void SetPiece(Actor p,BodySlot slot,Wearable? item){
        var slots=p.EquippedSlots??=new Wearable?[10];
        if(slots[(int)slot] is {} old){
            old.Equipped=false;
            p.Benefits-=old.Bonus;
        }
        slots[(int)slot]=item;
        p.TrackSlot(slot,item);
        if(item==null)return;
        item.ClearListing();
        item.Equipped=true;
        p.Benefits+=item.Bonus;
    }
    void ReplacePiece(Actor p,BodySlot slot,Wearable? item){
        SetPiece(p,slot,item);
        // Raising the cap is not a refill. Lowering it discards excess spirit.
        p.Spirit=Math.Min(p.Spirit,Stats(p).Spirit);
    }
    string WearActivityBlock(Actor p){
        if(p.BuildingUntil>0)return "开辟洞府结束后可换装和整备";
        if(p.Encounter!=null)return "交手或追逃结束后可换装和整备";
        if(OpeningBody(p) is {Cast:not null} or {Pack:not null})return "收招后可换装和整备";
        return FightingBeast(p)?"兽战收招后可换装和整备":"";
    }
    string WearBlock(Actor p,int rank){
        if(!HasKit(p))return "成年后方可穿戴";
        string block=WearActivityBlock(p);
        if(block!="")return block;
        if(p.Rank<rank)return "须达到"+Ranks[rank];
        return "";
    }
    public string ChangeBlock(Actor p,BodySlot slot,Pattern? next,Wearable? piece=null){
        if(next!=null&&((uint)next.Key>=Armory.All.Count||!ReferenceEquals(next,Armory.All[next.Key])||next.Slot!=slot))
            return "装备与部位不符";
        string block=WearBlock(p,next?.Rank??0);
        if(block!="")return block;
        if(next!=null&&!Armory.Allows(p,next))return p.MainSecret==SecretArt.Swords?"主修万剑一发，只可用剑":
            p.MainSecret==SecretArt.Giant?"主修巨灵神功，只可用拳":p.Rank==0?"筑基后择道":p.Path==Discipline.Spell?"法修空手施法":Armory.Restriction(next);
        var old=p.Wearing(slot);
        int delta=(piece?.Bonus.Months??next?.Bonus.Months??0)-(old?.Bonus.Months??0);
        return p.End+delta*Month<=Tick?"靠此装备续命，须先补足寿元":"";
    }
    public bool ChangeWear(Actor p,Wearable item){
        if(p.Bag.AttireItems?.Contains(item)!=true)return false;
        var slot=item.Info.Slot;
        var next=item.Equipped?null:item;
        if(ChangeBlock(p,slot,next?.Info,next)!="")return false;
        ReplacePiece(p,slot,next);
        p.ManualWear=true;RefreshOffers(p);
        return true;
    }
    void RecordBorrowedYears(Actor p){
        var items=p.EquippedSlots?.Where(item=>item is {Bonus.Months:>0}).OfType<Wearable>().ToArray();
        if(items is not {Length:>0})return;
        string names=string.Join("、",items.Select(i=>i.Info.Name).Distinct());
        LifeEvent(p,Deed.Equipment,$"本身寿元已尽，仍借{names}延寿",
            $"若非{names}延寿，此刻寿元已经耗尽。这段日子得好好用。");
    }
    Wearable CreateWear(Actor p,Pattern design,WearSource source){
        var item=MakeWear(p,design,source);
        (p.Bag.AttireItems??=[]).Add(item);
        return item;
    }
    public bool AcquireWear(Actor p,Pattern design,bool gift)=>AcquireWear(p,design,gift,false);
    bool AcquireWear(Actor p,Pattern design,bool gift,bool automatic){
        if(ChangeBlock(p,design.Slot,design)!=""||p.Bag.AttireItems?.Exists(i=>i.Key==design.Key)==true)return false;
        int cost=gift?0:WearPrice(design);
        if(!gift&&(design.Myth||p.Available<cost))return false;
        p.Stones-=cost;
        var item=CreateWear(p,design,gift?WearSource.Gift:WearSource.Purchase);
        ReplacePiece(p,design.Slot,item);
        p.ManualWear=!automatic;RefreshOffers(p);
        string text=(gift?"天道赐下":$"花{cost}灵石购得")+design.Name+"，随身穿戴";
        p.Shop.Note(Tick,text);FactOf(p,Deed.Equipment,text,personal:true);
        return true;
    }
    public string SetBlock(Actor p,int rank){
        if((uint)rank>=5)return "未知套装";
        string block=WearBlock(p,rank);
        if(block!="")return block;
        int months=0;
        foreach(var slot in Enum.GetValues<BodySlot>()){
            var part=Armory.Choices(rank,slot,Affinity.Myth).FirstOrDefault();
            var old=p.Wearing(slot);
            if(part==null||!Armory.Allows(p,part)||old?.Key==part.Key)months+=old?.Bonus.Months??0;
            else months+=p.Bag.AttireItems?.Find(i=>i.Key==part.Key)?.Bonus.Months??part.Bonus.Months;
        }
        return p.NaturalEnd+months*Month<=Tick?"换齐后寿元不足":"";
    }
    // Check the final lifespan and clamp spirit only once for an atomic suit change.
    public bool GrantSet(Actor p,int rank){
        if(SetBlock(p,rank)!="")return false;
        int gifts=0,changed=0;
        foreach(var def in Armory.Set(rank)){
            if(!Armory.Allows(p,def))continue;
            var slot=def.Slot;
            if(p.Wearing(slot)?.Key==def.Key)continue;
            var item=p.Bag.AttireItems?.Find(i=>i.Key==def.Key);
            if(item==null){item=CreateWear(p,def,WearSource.Gift);gifts++;}
            SetPiece(p,slot,item);changed++;
        }
        if(changed==0)return false;
        p.ManualWear=true;RefreshOffers(p);
        p.Spirit=Math.Min(p.Spirit,Stats(p).Spirit);
        FactOf(p,Deed.Equipment,(gifts==0?"":$"天道赐装{gifts}件，")+"穿上适用的神话套装「"+Armory.Sets[rank]+"」",personal:true);
        return true;
    }
    public bool FreeWear(Actor p){
        if(WearBlock(p,0)!="")return false;
        p.ManualWear=false;ChooseWearables(p);RefreshOffers(p);
        return true;
    }
    public bool CanReceiveWear(Actor from,Actor to)=>from!=to&&from.Site==to.Site&&
        HasKit(from)&&HasKit(to)&&OpenShop(from)&&OpenShop(to);
    public bool GiveWear(Actor from,Actor to,Wearable item){
        // The actual spare must still be in the giver's bag at confirmation.
        // Neither a stale UI selection nor the same numeric ID is proof of ownership.
        if(!CanReceiveWear(from,to)||item.Equipped||from.Bag.AttireItems?.Remove(item)!=true)return false;
        item.ClearListing();
        (to.Bag.AttireItems??=[]).Add(item);
        if(!to.ManualWear)ConsiderPiece(to,item);
        RefreshOffers(from);RefreshOffers(to);
        string name=$"{item.Info.Name}（编号 {item.Id}）";
        string sent="将"+name+"赠予"+to.Name;
        string received="收到"+from.Name+"赠予的"+name+(item.Equipped?"，已穿戴":"，收入随身装备");
        from.Shop.Note(Tick,sent);to.Shop.Note(Tick,received);
        FactOf(from,Deed.Equipment,sent,to.Id,personal:true);
        FactOf(to,Deed.Equipment,received,from.Id,personal:true);
        return true;
    }
    int Preference(Actor p,Wearable piece)=>piece.Broken?0:Preference(p,piece.Info,piece.Bonus);
    int Preference(Actor p,Pattern d,WearBonus b){
        int need=p.Left(Tick)<30?4:1;
        int attack=p.Path==Discipline.Body?3:2;
        int defense=p.SevereWound?4:2;
        int mana=p.Path is Discipline.Spell or Discipline.Spirit?3:1;
        // Normalize absolute mana and lifetime by the item's realm.
        return d.Rank*2000+(d.Myth?1600:0)+
            (b.Attack*attack+b.Defense*defense)*10/(10+d.Rank*3)+
            b.Mana*mana*50/Armory.ManaUnit(d.Rank)+(b.Months>>d.Rank)*need*10;
    }
    internal bool SellWeapon(Actor p,Wearable item){
        if(item.Equipped||item.Info.Slot!=BodySlot.Weapon||item.Info.Myth||p.ManualWear||item.Broken)return false;
        if(!Armory.Allows(p,item.Info))return true;
        return p.Wearing(BodySlot.Weapon) is {} worn&&Preference(p,worn)>=Preference(p,item);
    }
    bool WantsWeapon(Actor p,Pattern d,Wearable? piece=null)=>!p.ManualWear&&Armory.Allows(p,d)&&d.Rank<=p.Rank&&
        (p.Wearing(BodySlot.Weapon) is not {} old||Preference(p,old)<Preference(p,d,piece?.Bonus??d.Bonus))&&
        ChangeBlock(p,BodySlot.Weapon,d,piece)=="";
    // A self-purchase uses the same funds as the manual catalogue. Never pin an AI choice.
    bool BuyFirstWeapon(Actor p,long spare,uint roll){
        if(p.Rank<1||p.ManualWear||p.Path==Discipline.Spell||p.Wearing(BodySlot.Weapon)!=null)return false;
        if(p.MainSecret==SecretArt.Giant)return false;
        int style=p.MainSecret==SecretArt.Swords?0:p.Path==Discipline.Spirit?Armory.Staff:(int)(roll%8);
        if(p.Path==Discipline.Body&&style==Armory.Staff)style=Armory.Bow;
        for(int rank=p.Rank;rank>0;rank--){
            var d=Armory.Weapon(rank,style);
            if(WearPrice(d)>spare||!WantsWeapon(p,d))continue;
            return AcquireWear(p,d,false,true);
        }
        return false;
    }
    void ConsiderPiece(Actor p,Wearable item){
        if(item.Equipped||item.Info.Rank>p.Rank||item.Broken)return;
        var slot=item.Info.Slot;
        if(p.Wearing(slot) is {} old&&Preference(p,old)>=Preference(p,item))return;
        if(ChangeBlock(p,slot,item.Info,item)=="")ReplacePiece(p,slot,item);
    }
    void ChooseWearables(Actor p){
        if(p.ManualWear||p.Child||p.Encounter!=null||p.Bag.AttireItems is not {} bag)return;
        // A promotion can turn previously listed spares into worn equipment.
        // Rebuild once after selecting the winner, before this world can be saved.
        bool hasWeapon=false;
        foreach(var item in bag){
            ConsiderPiece(p,item);
            hasWeapon|=item.Info.Slot==BodySlot.Weapon;
        }
        if(hasWeapon&&p.TradingAt>=0)RefreshOffers(p);
    }
    void FindWearable(Actor p){
        if(p.Moving||p.Encounter!=null||p.Act==Work.Retreat||I("findWear")==0)return;
        int channel=unchecked(30001+(int)(Tick/Year)*3);
        if(IdentityRoll(Seed,p.Id,channel)%100>=I("findWear"))return;
        uint roll=IdentityRoll(Seed,p.Id,channel+1);
        var slot=(BodySlot)(p.Rank==0?1+roll%9:roll%10);
        bool myth=IdentityRoll(Seed,p.Id,channel+2)%1000<I("mythWear");
        var options=Armory.Choices(p.Rank,slot,myth?Affinity.Myth:(Affinity)(roll/10%4));
        var design=options[(int)(roll/40%options.Count)];
        if(p.Bag.AttireItems?.Exists(i=>i.Key==design.Key)==true)return;
        var item=CreateWear(p,design,WearSource.Journey);
        if(!p.ManualWear){
            ConsiderPiece(p,item);
            if(slot==BodySlot.Weapon&&p.TradingAt>=0)RefreshOffers(p);
        }
        var note="在"+Place(p.Site)+"偶得"+(myth?"神话装备":"")+design.Name+(item.Equipped?"，已穿戴":"，收入装备栏");
        p.Shop.Note(Tick,note);
        if(myth||item.Equipped)FactOf(p,Deed.Equipment,note,personal:true);
    }
    // Rebuild the bounded lookup before progression validation. Never repair an
    // invalid save by silently lowering spirit, removing gear or changing a deadline.
    internal void RestoreWearables(){
        var owned=new HashSet<long>();
        if(WearSeq<0||WearSeq==long.MaxValue)throw new InvalidDataException("装备序号异常");
        void Restore(Satchel? bag,Actor? owner){
            if(bag?.AttireItems is not {} items)return;
            foreach(var item in items){
                if(item==null||(uint)item.Key>=Armory.All.Count||item.Id<=0||item.Id>WearSeq||!owned.Add(item.Id)||
                    item.Created<0||item.Created>Tick||item.FirstOwner<=0||item.FirstOwner>Seq||
                    !Enum.IsDefined(item.Source)||item.Info.Myth&&item.Source is WearSource.Purchase or WearSource.Crafted||
                    !ValidCare(item))
                    throw new InvalidDataException("装备来源或归属异常");
                if(!item.Equipped)continue;
                if(owner==null||owner.Child||owner.Rank<item.Info.Rank||!Armory.Allows(owner,item.Info)||owner.Wearing(item.Info.Slot)!=null)
                    throw new InvalidDataException("穿戴部位或境界异常");
                SetPiece(owner,item.Info.Slot,item);
            }
        }
        foreach(var p in People)Restore(p.Bag,p);
        if(Estates!=null)foreach(var drops in Estates.Values)if(drops!=null)foreach(var e in drops)Restore(e?.Bag,null);
        if(Sects!=null)foreach(var s in Sects.Values){
            Restore(s?.Stock,null);
            if(s?.InTransit!=null)foreach(var e in s.InTransit)Restore(e?.Bag,null);
        }
        if(SunkenWear==null||SunkenWear.Any(id=>id<=0||id>WearSeq||!owned.Add(id))||owned.Count!=WearSeq)
            throw new InvalidDataException("穿戴装备缺失或沉没记录重复");
    }
}
