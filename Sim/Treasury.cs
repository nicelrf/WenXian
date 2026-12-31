using static WenXian.Sim.Lore;

namespace WenXian.Sim;

// Supply in the heavenly catalogue is independent of mortal workshops.
// -1 means unlimited. Zero keeps a listing visible but out of stock.
public sealed record Treasure(string Key,string Category,string Name,int Price,string Detail,bool GiftOnly=false);
public readonly record struct Offer(int Price,int Remaining=-1,bool Listed=true){
    public bool Valid=>Price is >=0 and <=1000000&&Remaining>=-1;
    public bool Available(int count)=>Listed&&(Remaining<0||Remaining>=count);
}

public sealed partial class World {
    public const string PillKey="pill.foundation",SwordKey="flight.sword",BoatKey="flight.boat";
    public Dictionary<string,Offer> Offers=new();
    public Dictionary<string,long> Sales=new();
    [System.Text.Json.Serialization.JsonInclude]
    public bool TreasuryClosed {get;private set;}
    // Keep individual listings intact while a category or the entire shop is paused.
    public static readonly string[] TreasuryCategories=["丹药","霓裳","功法抄本","攻击法器","防御法器","飞行法器","符箓","图谱","材料","工具"];
    [System.Text.Json.Serialization.JsonInclude]
    public HashSet<string> ClosedShelves {get;private set;}=new();
    public bool SetShelfClosed(string category,bool closed){
        if(!TreasuryCategories.Contains(category))return false;
        bool changed=closed?ClosedShelves.Add(category):ClosedShelves.Remove(category);
        if(changed&&category=="丹药")RefreshPillListings();
        return true;
    }
    public void SetTreasuryClosed(bool closed){
        if(TreasuryClosed==closed)return;
        TreasuryClosed=closed;
        RefreshPillListings();
    }
    void RefreshPillListings(){
        // The availability of a replacement dose can change the surplus a seller keeps.
        foreach(var p in People)if(p.Bag.Pills>0)RefreshOffers(p);
    }
    partial void AddGearListings(List<Treasure> items);
    partial void CheckGearPurchase(Actor buyer,string key,ref string error);
    partial void DeliverGear(Actor buyer,string key);
    partial void ConsiderGear(Actor p,long spare,uint roll,ref bool bought);
    Dictionary<string,Treasure>? catalogue;
    int knownLaws=-1;
    public IReadOnlyDictionary<string,Treasure> Catalogue(){
        // Extend the public shelf without rebuilding the entire workshop.
        if(catalogue!=null&&knownLaws<=Laws.Count){
            for(int i=knownLaws;i<Laws.Count;i++){
                if(Laws[i].PrivateTeaching)continue;
                var scroll=Scroll(Laws[i]);catalogue.Add(scroll.Key,scroll);
            }
            knownLaws=Laws.Count;return catalogue;
        }
        var items=new List<Treasure>{
            new(PillKey,"丹药","筑基丹",I("pillPrice"),"可单买入袋，或补足随身丹药后同时炼化。"),
            new(SwordKey,"飞行法器","青锋剑",I("swordPrice"),$"御剑飞行，单程 {I("swordRange")} 格，仅限本界。"),
            new(BoatKey,"飞行法器","渡云舟",I("boatPrice"),$"乘舟飞行，单程 {I("boatRange")} 格，仅限本界。")
        };
        AddSupplies(items);
        AddMountainGoods(items);
        AddGearListings(items);
        foreach(var book in Manuscripts)items.Add(new(book.Key,"秘籍",book.Name,0,book.Text,GiftOnly:true));
        foreach(var law in Laws)if(!law.PrivateTeaching)items.Add(Scroll(law));
        for(int n=1;n<=100;n++)
            items.Add(new(RobeKey(n),"霓裳",RobeTitle(n),RobePrice,"按体型裁制，入衣橱后可免费换穿、换色。未穿的霓裳可在本界寄售。"));
        catalogue=items.ToDictionary(t=>t.Key);knownLaws=Laws.Count;
        return catalogue;
    }
    Treasure Scroll(Law law)=>new("scroll."+law.Id,"功法抄本",law.Name,I("scrollPrice"),
        law.Category+" · "+(law.HasFixedGain?law.BenefitText+" · 研习 "+StudyYears(law)+" 年":Ranks[law.Need]+"起 · "+law.SkillNames)+" · 抄自"+law.Lineage[0].Name);
    internal Law? ScrollLaw(string key)=>key.StartsWith("scroll.")&&int.TryParse(key.AsSpan(7),out int id)&&(uint)id<Laws.Count?Laws[id]:null;
    internal Offer ShelfOffer(Treasure t)=>Offers.GetValueOrDefault(t.Key,new Offer(t.Price));
    internal Offer ConfiguredOffer(Treasure t){
        if(t.GiftOnly)return new Offer(0,0,false);
        var offer=ShelfOffer(t);
        if(ScrollLaw(t.Key) is not {} law)return offer;
        return offer with{Remaining=offer.Remaining<0?law.CopiesLeft:Math.Min(offer.Remaining,law.CopiesLeft)};
    }
    Offer EffectiveOffer(Offer offer,string category)=>TreasuryClosed||ClosedShelves.Contains(category)?offer with{Listed=false}:offer;
    public Offer OfferFor(Treasure t)=>EffectiveOffer(ConfiguredOffer(t),t.Category);
    public Offer PillOffer=>EffectiveOffer(Offers.GetValueOrDefault(PillKey,new Offer(I("pillPrice"))),"丹药");
    public bool SetOffer(string key,Offer offer){
        if(!offer.Valid||!Catalogue().TryGetValue(key,out var item)||item.GiftOnly)return false;
        Offers[key]=offer;
        if(key==PillKey)RefreshPillListings();
        return true;
    }
    void RecordSale(string key,Offer terms,int count){
        if(ScrollLaw(key)!=null)terms=Offers.GetValueOrDefault(key,new Offer(terms.Price));
        if(terms.Remaining>=0)Offers[key]=terms with{Remaining=terms.Remaining-count};
        Sales[key]=Sales.GetValueOrDefault(key)+count;
    }
    static bool StackableGift(string key)=>key.StartsWith("supply.")||
        gearKeys.TryGetValue(key,out var gear)&&(gear.tier<0||Formula.All[(int)gear.d].Slot==GearSlot.Paper);

    public static long TreasureHeld(Actor p,string key){
        var bag=p.Bag;
        if(RobeNumber(key) is >0 and var robe)return p.OwnsRobe(robe)?1:0;
        if(SecretKey(key,out var art))return bag.CopiesOf(art);
        if(key==PillKey)return bag.Pills;
        if(mountainKeys.TryGetValue(key,out int rare))return bag.Doses(rare);
        if(key==SwordKey)return bag.Swords.Count+(p.Sword==0?0L:1L);
        if(key==BoatKey)return bag.Boats.Count+(p.Boat==0?0L:1L);
        if(key.StartsWith("supply.")){
            int i=SupplyIndex(key);
            return i<0?0:Supply(bag,i);
        }
        if(key.StartsWith("scroll.")&&int.TryParse(key.AsSpan(7),out int law))return bag.Copies.Count(c=>c.Law==law);
        if(!gearKeys.TryGetValue(key,out var product))return 0;
        var (d,tier,grade)=product;
        if(tier<0)return bag.Drawings[(int)d];
        if(Formula.All[(int)d].Slot==GearSlot.Paper)
            return bag.Papers.Find(s=>s.Kind==d&&s.Tier==tier&&s.Quality==grade)?.Count??0;
        return bag.Gear.Count(g=>g.Kind==d&&g.Tier==tier&&g.Quality==grade);
    }

    // Stacks are updated in place. Individually tracked items allocate one record per unit.
    public const int IndividualGiftBatch=10_000;
    public int GiftLimit(Actor p,string key){
        if(p.Encounter is {MeetPriority:>0}||InMeetRite(p))return 0;
        if(key==PillKey||Get(p.Id)!=p||p.End<=Tick||!Catalogue().ContainsKey(key))return 0;
        if(RobeNumber(key) is >0 and var robe)return !p.OwnsRobe(robe)&&CanFitRobe(p,robe,0)?1:0;
        if(SecretKey(key,out var art))return (int)Math.Min(int.MaxValue,(1L<<50)-p.Bag.CopiesOf(art));
        if(StackableGift(key)){
            long room=(1L<<50)-TreasureHeld(p,key);
            return (int)Math.Clamp(room,0,int.MaxValue);
        }
        long available=key switch{
            SwordKey=>Math.Min(int.MaxValue-SwordSeq,Array.MaxLength-p.Bag.Swords.Count),
            BoatKey=>Math.Min(int.MaxValue-BoatSeq,Array.MaxLength-p.Bag.Boats.Count),
            _ when mountainKeys.ContainsKey(key)=>Math.Min(long.MaxValue-10000-DrugSeq,Array.MaxLength-(p.Bag.Medicines?.Count??0)),
            _ when ScrollLaw(key) is {} law=>Math.Min(law.CopiesLeft,Array.MaxLength-p.Bag.Copies.Count),
            _ when gearKeys.ContainsKey(key)=>Math.Min(long.MaxValue-GearSeq,Array.MaxLength-p.Bag.Gear.Count),
            _=>0
        };
        return (int)Math.Min(IndividualGiftBatch,available);
    }

    // Check the whole batch before allocating any serials. Shelf terms only apply to purchases.
    public bool GiveTreasure(Actor p,string key,int count=1){
        if(count<1||count>GiftLimit(p,key))return false;
        var item=Catalogue()[key];
        var bag=p.Bag;
        if(RobeNumber(key) is >0 and var robe)ReceiveRobe(p,robe,0);
        else if(SecretKey(key,out var art)){
            bag.AddSecret(art,count);
            if(SecretBlock(p,art)=="")StartBook(p,art,false);
        }else if(key==SwordKey||key==BoatKey){
            bool sword=key==SwordKey;
            ref int current=ref (sword?ref p.Sword:ref p.Boat);
            ref int serial=ref (sword?ref SwordSeq:ref BoatSeq);
            var spare=sword?bag.Swords:bag.Boats;
            int remaining=count;
            if(current==0){
                if(!p.Child&&count==1)return sword?GiveSword(p):GiveBoat(p);
                current=++serial;remaining--;
                if(!p.Child)Think(p,sword?VoiceTopic.Sword:VoiceTopic.Boat);
            }
            for(int i=0;i<remaining;i++)spare.Add(++serial);
        }else if(key.StartsWith("scroll.")){
            var law=Laws[int.Parse(key[7..])];
            for(int i=0;i<count;i++)bag.Copies.Add(new(){Law=law.Id,Source=law.Author});
            law.RecordCopies(count);
        }else if(key.StartsWith("supply.")){
            Supply(bag,SupplyIndex(key))+=count;AuditSupply(SupplyIndex(key),count,"天赐");
        }else if(mountainKeys.TryGetValue(key,out int rare)){
            DeliverMountainGoods(p,rare,count,true);
        }else if(gearKeys.TryGetValue(key,out var product)){
            PutGear(p,product,count,!p.Child&&p.Encounter==null);
        }else return false;
        FactOf(p,Deed.Treasure,$"得天道所赐{item.Name}"+(count==1?"":$" × {count:N0}"),personal:true,tag:FactTag.HeavenGrant);
        RefreshOffers(p);
        return true;
    }
    public string PurchaseBlock(Actor? p,string key){
        if(p!=null&&(p.Encounter is {MeetPriority:>0}||InMeetRite(p)))return "正在擂台比武";
        if(!Catalogue().TryGetValue(key,out var item))return "此物尚未现世";
        if(TreasuryClosed)return "天道宝阁已关闭";
        if(item.GiftOnly)return "仅可天赐";
        if(ClosedShelves.Contains(item.Category))return item.Category+"已停售";
        if(ScrollLaw(key) is {CopiesLeft:0})return "此法的五次抄录已用完";
        var offer=OfferFor(item);
        if(!offer.Listed)return "已下架";
        if(!offer.Available(1))return "已售罄";
        if(p==null||Get(p.Id)!=p)return "选中一位修士后，可用其灵石购买";
        if(p.Child)return "成年后方可购买";
        if(mountainKeys.ContainsKey(key)&&GiftLimit(p,key)==0)return "行囊已满";
        if(RobeNumber(key) is >0 and var robe){
            if(p.OwnsRobe(robe))return "衣橱已有此款";
            if(!CanFitRobe(p,robe,0))return "此款不合身";
        }
        if(key==PillKey)return PillBlock(p);
        if(key==SwordKey&&p.Sword!=0||key==BoatKey&&p.Boat!=0)return "已有这件飞行法器";
        if(key.StartsWith("scroll.")){
            var law=Laws[int.Parse(key[7..])];
            if(p.Arts.Contains(law.Id))return "已习得这门功法";
            if(p.Rank<law.Need)return "境界未至"+Ranks[law.Need];
            if(!Qualified(p,law))return "流派不合，灵修仅可兼习黄级法术";
            if(p.Act==Work.Learn&&p.Pending==law.Id||p.Studying(law.Id) is {NeedsTeacher:false})return "正在研习这门功法";
        }
        if(key.StartsWith("supply.")&&Supply(p.Bag,SupplyIndex(key))>=1L<<50)return "行囊已满";
        if(key.StartsWith("gear.")){
            string error="";CheckGearPurchase(p,key,ref error);
            if(error!="")return error;
        }
        return p.Available<offer.Price?$"还缺 {offer.Price-p.Available} 枚灵石":"";
    }
    public bool BuyTreasure(Actor p,string key){
        if(PurchaseBlock(p,key)!="")return false;
        if(key==PillKey)return BuyPills(p);
        var item=Catalogue()[key];var offer=OfferFor(item);
        p.Stones-=offer.Price;RecordSale(key,offer,1);
        switch(key){
            case SwordKey:p.Sword=++SwordSeq;break;
            case BoatKey:p.Boat=++BoatSeq;break;
            default:
                if(RobeNumber(key) is >0 and var robe)ReceiveRobe(p,robe,0);
                else if(key.StartsWith("scroll.")){
                    var law=Laws[int.Parse(key[7..])];
                    ReceiveArt(p,law,Succession.Treasury,law.Author);
                    law.RecordCopies(1);
                }else if(key.StartsWith("supply.")){Supply(p.Bag,SupplyIndex(key))++;AuditSupply(SupplyIndex(key),1,"宝阁");}
                else if(mountainKeys.TryGetValue(key,out int rare))DeliverMountainGoods(p,rare,1,false);
                else DeliverGear(p,key);
                break;
        }
        FactOf(p,Deed.Treasure,$"在天道宝阁花{offer.Price}灵石购得{item.Name}");
        RefreshOffers(p);return true;
    }
    void ConsiderTreasure(Actor p){
        if(!Free(p)||p.Plan!=null||p.Child||C("shopChance")==0)return;
        if(p.CrossingGoal is {Price:>0})return;
        uint roll=IdentityRoll(Seed,p.Id,unchecked(71931+(int)(Tick/Year)));
        if(roll%10000>=C("shopChance")*100)return;
        // Reserve a full course once affordable. An unaffordable course must
        // not block an otherwise affordable listing, including a free one.
        int budget=p.Available;
        if(p.Rank==0&&PillOffer.Available(MissingPills(p))&&budget>=PillBill(p)&&Appraise(p).WantsDose)budget-=PillBill(p);
        long spare=AfterRepairReserve(p,budget);
        if(p.Rank<2&&p.Sword==0&&p.Boat==0){
            if(SeekGoods(p,p.PreferBoat?Exchange.Boat:Exchange.Sword))return;
            string key=p.PreferBoat?BoatKey:SwordKey;
            var terms=OfferFor(Catalogue()[key]);
            if(!terms.Available(1)||terms.Price>spare)key=p.PreferBoat?SwordKey:BoatKey;
            var fallback=OfferFor(Catalogue()[key]);
            if(fallback.Price<=spare&&BuyTreasure(p,key))return;
            // A private repair reserve is not a reason to draw more sect funds.
            if(spare==budget&&MemberOf(p) is {WildCourt:true} court&&court.Stock.Swords.Count+court.Stock.Boats.Count==0){
                if(terms.Available(1)&&(!fallback.Available(1)||terms.Price<fallback.Price)){
                    key=p.PreferBoat?BoatKey:SwordKey;fallback=terms;
                }
                if(fallback.Available(1)&&fallback.Price>spare&&
                    AskCash(court,p,(int)(fallback.Price-spare),"购置飞行法宝",true)&&BuyTreasure(p,key))return;
            }
        }
        if(BuyFirstWeapon(p,spare,roll/10000))return;
        bool bought=false;ConsiderGear(p,spare,roll,ref bought);
        if(bought||Laws.Count==0)return;
        var law=Laws[(int)((roll/10000)%Laws.Count)];
        string scroll="scroll."+law.Id;
        if(Catalogue().TryGetValue(scroll,out var listing)&&OfferFor(listing).Price<=spare)BuyTreasure(p,scroll);
    }
    internal void RestoreTreasury(){
        if(ClosedShelves==null||ClosedShelves.Any(c=>!TreasuryCategories.Contains(c))||
            Offers==null||Sales==null||Offers.Any(pair=>!pair.Value.Valid||!Catalogue().ContainsKey(pair.Key))||
            Sales.Any(pair=>pair.Value<0||!Catalogue().ContainsKey(pair.Key)))throw new InvalidDataException("天道宝阁记录异常");
    }
}
