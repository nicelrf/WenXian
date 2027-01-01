using System.Text.Json.Serialization;
namespace WenXian.Sim;

// A consignment is a revocable instruction for fungible units of the same
// kind/grade, not a duplicate item. Slots preserve the matching order on load.
public sealed class Consignment {
    public int Product,Slot;
    public long Units,Since;
    [JsonIgnore] internal Actor Owner=null!;
    [JsonIgnore] internal bool Seen;
}
public sealed partial class Actor {
    // Map owning this actor's market membership, independent of their address.
    public int TradingAt=-1;
    public bool Withhold;
    public int PurchasedClass=-1;
    // A normal purchase is singular. Direct orders may additionally buy a
    // pill or a manuscript before the clock advances.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? AdditionalPurchases;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<Consignment>? Asks;
}
public sealed partial class World {
    const int FirstCopy=Exchange.Pill+1;
    const int FirstManual=Exchange.FirstManual;
    static bool IsManualCode(int code)=>code>=FirstManual;
    static bool DirectOrder(int code)=>code is >=Exchange.Pill and <Exchange.FirstSupply;
    static SecretArt ManualArt(int code)=>(SecretArt)(code-FirstManual+1);
    static int ManualCode(SecretArt art)=>FirstManual+(int)art-1;
    static int Product(int code,int tier=0,int grade=0)=>checked(code*32+tier*4+grade);
    sealed class Shelf(int product) {
        public readonly int Product=product,Code=product/32;
        public readonly int Priority=RankProduct(product/32);
        public readonly Vocation Job=product/32>=Formula.All.Length&&product/32<Exchange.Sword
            ?Formula.All[product/32-Formula.All.Length].Job:Vocation.None;
        static int RankProduct(int code)=>Exchange.IsSupply(code)?2:code==Exchange.Pill?8:code>=FirstCopy?7:
            code>=Exchange.FirstWeapon?6:code==Exchange.Boat||code==Exchange.Sword?6:code>=Formula.All.Length?5:
            Formula.IsGear(code)?4:3;
        public readonly List<Consignment> Lots=new();
        // A hint only. After a sale it may stay true until the shelf closes.
        public bool MayHaveUpgrades;
        public int Traders=-1,CachedPrice;
        public long Stock=-1,Units;
    }
    sealed class Desk {
        public readonly Exchange Prices=new();
        // At most one still-young cohort per tick modulo Month. No per-order timers.
        readonly long[] cohortTick=new long[Month];
        readonly int[] cohortSize=new int[Month];
        public int Orders;
        // Retain only small, fully vacated counters. Posted lots and owners
        // never travel with a counter to another site.
        public bool Reusable=>Orders==0&&Active.Count==0&&ByProduct.Count==0&&Active.Capacity<=16;
        public void Reset(){
            Prices.Reset();
            Array.Clear(cohortTick);Array.Clear(cohortSize);
        }
        public void Posted(long since,long now){
            Orders++;
            if(now-since>=Month)return;
            int slot=(int)(since%Month);
            if(cohortTick[slot]!=since){cohortTick[slot]=since;cohortSize[slot]=0;}
            cohortSize[slot]++;
        }
        public void Removed(long since){
            Orders--;
            int slot=(int)(since%Month);
            if(cohortTick[slot]==since)cohortSize[slot]--;
        }
        public int Mature(long now){
            int n=Orders;
            for(int i=0;i<Month;i++)if(now-cohortTick[i]<Month)n-=cohortSize[i];
            return n;
        }
        public readonly Dictionary<int,Shelf> ByProduct=new();
        public readonly List<Shelf> Active=new();
        // Different profession indexes all refer to the same shelf. Compare buyers'
        // preferred groups first, retaining product order inside a group for ties.
        public readonly List<Shelf>[] Shopping=[new(),new(),new()];
        public void Close(Shelf shelf){
            Active.Remove(shelf);ByProduct.Remove(shelf.Product);
            foreach(var list in Shopping)if(shelf.Job==Vocation.None||list==Shopping[(int)shelf.Job])list.Remove(shelf);
        }
        public Shelf Add(int product){
            if(ByProduct.TryGetValue(product,out var s))return s;
            s=new(product);ByProduct.Add(product,s);
            int n=Active.Count;
            while(n>0&&Active[n-1].Product>product)n--;
            Active.Insert(n,s);
            for(int j=0;j<Shopping.Length;j++){
                if(s.Job!=Vocation.None&&(int)s.Job!=j)continue;
                var list=Shopping[j];
                int pos=list.Count;
                while(pos>0&&(list[pos-1].Priority<s.Priority||
                    list[pos-1].Priority==s.Priority&&list[pos-1].Product>s.Product))pos--;
                list.Insert(pos,s);
            }
            return s;
        }
        public void Count(Shelf shelf,long units){
            shelf.Units=checked(shelf.Units+units);
            int c=shelf.Product/32;
            if(IsManualCode(c))Prices.CountManual(ManualArt(c),units);
            else if(Exchange.IsSupply(c)){
                int i=c-Exchange.FirstSupply;
                Prices.Supplies[i]=checked(Prices.Supplies[i]+units);
            }
            else if(c<FirstCopy)Prices.Stock[c]=checked(Prices.Stock[c]+units);
            else{
                int id=c-FirstCopy;
                var value=checked(Prices.Copies.GetValueOrDefault(id)+units);
                if(value==0)Prices.Copies.Remove(id);else Prices.Copies[id]=value;
            }
        }
    }
    // Only transient indexes and reusable work buffers. Save data lives with each owner.
    readonly Dictionary<int,Desk> desks=new();
    readonly List<Actor>[] windows=Enumerable.Range(0,Month).Select(_=>new List<Actor>()).ToArray();
    readonly Dictionary<int,int> volumes=new();
    // Lists are private to one simulation. Do not keep owners alive in the pool.
    readonly Stack<List<Consignment>> freeLists=new();
    readonly Stack<Consignment> freeOffers=new();
    // Delay reuse until a later tick, after any in-flight purchase has returned.
    readonly Queue<(long Released,Desk Value)> freeDesks=new();
    // A posting can be managed while its owner travels or works within a
    // small world. A crossing has no market until the traveller lands.
    public int MarketOf(Actor p)=>p.CrossingId==0&&!p.Passenger&&ValidSite(p.Site)?Area[p.Site]:-1;
    bool MarketParticipant(Actor p)=>MarketOf(p)>=0&&!p.Child&&!p.Devil&&!p.OnDuty&&p.Encounter==null&&
        !p.Stranded&&p.Water==null&&!p.InRealm&&(OpenShop(p)||p.Moving||p.Pilot!=null||p.ProduceWork!=null||
        p.InMine>=0||p.QueueMine>=0||p.BuildingUntil>0);
    bool CanList(Actor p)=>!p.Withhold&&MarketParticipant(p)&&HasKit(p);
    Desk Counter(int map){
        if(!desks.TryGetValue(map,out var desk)){
            if(freeDesks.TryPeek(out var pending)&&pending.Released<Tick){
                desk=freeDesks.Dequeue().Value;
                desk.Reset();
            }else desk=new();
            desks[map]=desk;
            desk.Prices.ReadRates(this);
        }
        return desk;
    }
    void Withdraw(Actor p,Desk desk,int index){
        var owned=p.Asks!;
        var lot=owned[index];var shelf=desk.ByProduct[lot.Product];var list=shelf.Lots;
        desk.Count(shelf,-lot.Units);desk.Removed(lot.Since);
        var last=list[^1];last.Slot=lot.Slot;list[lot.Slot]=last;list.RemoveAt(list.Count-1);
        if(list.Count==0)desk.Close(shelf);
        owned.RemoveAt(index);
        if(owned.Count==0){
            p.Asks=null;PackStall(p);
            if(owned.Capacity<=16&&freeLists.Count<2048)freeLists.Push(owned);
        }
        lot.Owner=null!;
        if(freeOffers.Count<4096)freeOffers.Push(lot);
    }
    void LeaveDesk(Actor p){
        if(p.TradingAt<0||Get(p.Id)!=p)return;
        var desk=desks[p.TradingAt];
        while(p.Asks is {Count:>0} owned)Withdraw(p,desk,owned.Count-1);
        if(--desk.Prices.Traders==0&&Wild){
            desks.Remove(p.TradingAt);
            if(freeDesks.Count<128&&desk.Reusable)freeDesks.Enqueue((Tick,desk));
        }
        p.TradingAt=-1;
    }
    public bool SetConsignment(Actor p,bool enabled){
        if(!HasKit(p))return false;
        if(IsPossessed(p))Control!.Withhold=!enabled;
        p.Withhold=!enabled;RefreshOffers(p);return true;
    }
    // Reuse the original appraisals. A quantity change retains the order's age.
    static int PurchaseClass(int code)=>Exchange.IsSupply(code)?code:Math.Min(code,FirstCopy);
    bool Locked(Actor p,int code){
        if(p.Shop.LastPurchase!=Tick)return false;
        int kind=PurchaseClass(code);
        return p.PurchasedClass==kind||p.AdditionalPurchases?.Contains(kind)==true;
    }
    void RememberPurchase(Actor p,int code){
        int kind=PurchaseClass(code);
        if(p.Shop.LastPurchase!=Tick){
            p.PurchasedClass=kind;p.AdditionalPurchases=null;
        }else if(!Locked(p,kind))(p.AdditionalPurchases??=[]).Add(kind);
    }
    void Put(Actor p,Desk d,int product,long units){
        if(units<=0)return;
        var mine=p.Asks??=freeLists.TryPop(out var list)?list:new(4);
        foreach(var lot in mine)if(lot.Product==product){
            long target=lot.Seen?checked(lot.Units+units):units;
            if(target!=lot.Units){d.Count(d.ByProduct[product],target-lot.Units);lot.Units=target;}
            lot.Seen=true;return;
        }
        var shelf=d.Add(product);var queue=shelf.Lots;
        var ask=freeOffers.TryPop(out var recycled)?recycled:new Consignment();
        ask.Owner=p;ask.Product=product;ask.Slot=queue.Count;ask.Units=units;ask.Since=Tick;ask.Seen=true;
        queue.Add(ask);mine.Add(ask);d.Count(shelf,units);d.Posted(Tick,Tick);
    }
    // Only the owner's inventory is read while pricing crafted goods.
    // A worker writes into its own block. The simulation owner posts the
    // same products in catalogue order, including repeated equipment.
    readonly record struct CraftOffers(List<(int Product,long Units)>? Items,int First,int End);
    void QuoteCraft(Actor p,Appraisal a,Desk? desk,List<(int Product,long Units)>? items){
        void Offer(int product,long units){
            if(units<=0)return;
            if(desk!=null)Put(p,desk,product,units);
            else items!.Add((product,units));
        }
        var b=p.Bag;
        foreach(var g in b.Gear)if(!g.Equipped&&a.Equipment(g).Selling)Offer(Product((int)g.Kind,g.Tier,g.Quality),1);
        foreach(var paper in b.Papers)Offer(Product((int)paper.Kind,paper.Tier,paper.Quality),a.Paper(paper).Offered);
        if(b.Drawings.AsSpan().ContainsAnyExcept(0L)){
            for(int i=0;i<b.Drawings.Length;i++)if(b.Drawings[i]>0)
                Offer(Product(Exchange.Plan((Design)i)),a.Drawing((Design)i,b.Drawings[i]).Offered);
        }
    }
    public void RefreshOffers(Actor p)=>RefreshOffers(p,default);
    void RefreshOffers(Actor p,CraftOffers quotes){
        if(!MarketParticipant(p)||!HasKit(p)){LeaveDesk(p);return;}
        int map=Area[p.Site];
        if(p.TradingAt!=map){LeaveDesk(p);p.TradingAt=map;Counter(map).Prices.Traders++;}
        var d=desks[map];
        if(p.Asks!=null)foreach(var item in p.Asks)item.Seen=false;
        if(!p.Withhold){
            var b=p.Bag;var a=Appraise(p);
            if(HasSurplusSupplies(b))for(int i=0;i<Exchange.SupplyCount;i++)
                Put(p,d,Product(Exchange.FirstSupply+i),SupplyStock(p,i).Offered);
            if(b.Pills>0)Put(p,d,Product(Exchange.Pill),a.Pills().Offered);
            if(b.Medicines is {Count:>0} medicines){
                // Count once, then quote in catalogue order, including
                // withdrawals below when the last unit has been consumed.
                Span<int> doses=stackalloc int[Medicine.Count];doses.Clear();
                foreach(var unit in medicines)doses[unit.Kind]++;
                int? recipe=null;
                for(int i=0;i<doses.Length;i++)if(doses[i]!=0)
                    Put(p,d,Product(Exchange.FirstMedicine+i),MedicineStock(p,i,doses[i],ref recipe).Offered);
            }
            if(b.Copies.Count>0){
                volumes.Clear();
                foreach(var copy in b.Copies)volumes[copy.Law]=volumes.GetValueOrDefault(copy.Law)+1;
                foreach(var (law,count) in volumes)Put(p,d,Product(FirstCopy+law),a.Copies(law,count).Offered);
            }
            if(b.SecretCopies!=null)foreach(var book in Manuscripts)
                Put(p,d,Product(ManualCode(book.Art)),OfferedManuals(p,book.Art));
            if(quotes.Items is {} prepared){
                for(int i=quotes.First;i<quotes.End;i++){
                    var lot=prepared[i];Put(p,d,lot.Product,lot.Units);
                }
            }else QuoteCraft(p,a,d,null);
            if(b.AttireItems!=null)foreach(var item in b.AttireItems){
                if(!SellWeapon(p,item))continue;
                int product=Product(Armory.MarketCode(item.Info));
                Put(p,d,product,1);
                if(item.Grade>1)d.ByProduct[product].MayHaveUpgrades=true;
            }
            if(p.Sword!=0||b.Swords.Count>0)Put(p,d,Product(Exchange.Sword),a.Flight(false).Offered);
            if(p.Boat!=0||b.Boats.Count>0)Put(p,d,Product(Exchange.Boat),a.Flight(true).Offered);
        }
        if(p.Asks!=null)for(int i=p.Asks.Count-1;i>=0;--i)
            if(!p.Asks![i].Seen)Withdraw(p,d,i);
    }
    int BasePriceFor(int product){
        int code=product/32;
        return code switch{
            >=Exchange.FirstSupply and <FirstManual=>I(supplyPrices[code-Exchange.FirstSupply]),
            >=FirstCopy=>I("scrollPrice"),
            Exchange.Pill=>I("pillCost"),
            >=Exchange.FirstWeapon=>WearPrice(Armory.Tradable[code-Exchange.FirstWeapon]),
            >=Exchange.FirstMedicine=>Medicine.Price[code-Exchange.FirstMedicine],
            Exchange.Sword or Exchange.Boat=>100,
            _ when code>=Formula.All.Length=>2,
            _ when Formula.IsGear(code)=>Exchange.GearPrice((Design)code,(product%32)/4,product%4),
            _=>Exchange.BasePrice((product%32)/4,product%4,0,true)
        };
    }
    int PriceFor(Desk d,int product){
        int code=product/32,price=BasePriceFor(product);
        if(IsManualCode(code))return d.Prices.ManualQuote(ManualArt(code),price);
        if(Exchange.IsSupply(code))return d.Prices.Quote(code,price);
        return code>=FirstCopy?d.Prices.CopyQuote(code-FirstCopy,price):d.Prices.Quote(code,price);
    }
    int PostedPrice(Desk d,Shelf shelf){
        int code=shelf.Product/32;
        // Configurable pill / copy prices are checked live.
        if(code>=Exchange.Pill)return PriceFor(d,shelf.Product);
        long stock=d.Prices.Stock[code];
        if(stock!=shelf.Stock||d.Prices.Traders!=shelf.Traders){
            shelf.Traders=d.Prices.Traders;shelf.Stock=stock;
            shelf.CachedPrice=PriceFor(d,shelf.Product);
        }
        return shelf.CachedPrice;
    }
    bool NeedsGear(Actor p,int code,int tier,int grade){
        var f=Formula.All[code];
        if(!Fits(p,f)||(p.Shop.Pinned&(1<<(int)f.Slot))!=0)return false;
        var old=p.Bag.Worn(f.Slot);
        return old==null||RelativeWorth(p,old.Kind,old.Tier,old.Quality)<RelativeWorth(p,(Design)code,tier,grade);
    }
    static bool OwnsCopy(Actor p,int id){
        foreach(var c in p.Bag.Copies)if(c.Law==id)return true;
        return false;
    }
    bool WantsListedWeapon(Actor p,int key,int code){
        var design=Armory.Tradable[code-Exchange.FirstWeapon];
        if(WantsWeapon(p,design))return true;
        // A design's ordinary stats can be insufficient even when one upgraded
        // copy beats the buyer's weapon or is the only safe lifespan swap.
        if(p.ManualWear||p.Rank<design.Rank||!Armory.Allows(p,design)||
            !desks.TryGetValue(MarketOf(p),out var desk)||!desk.ByProduct.TryGetValue(key,out var shelf)||!shelf.MayHaveUpgrades)return false;
        foreach(var offer in shelf.Lots){
            var seller=offer.Owner;
            if(seller==p||!SellerPresent(seller)||Locked(seller,code)||seller.Bag.AttireItems is not {} bag)continue;
            foreach(var i in bag)if(i.Key==design.Key&&i.Grade>1&&SellWeapon(seller,i)&&WantsWeapon(p,design,i))return true;
        }
        return false;
    }
    bool Needs(Actor p,int key,in Appraisal buyer){
        int code=key/32,tier=key%32/4,grade=key%4;
        if(IsManualCode(code))return WantsManual(p,ManualArt(code));
        if(Exchange.IsSupply(code))return NeedsSupply(p,code-Exchange.FirstSupply);
        if(code>=FirstCopy)return CanStudy(p,Laws[code-FirstCopy])&&!OwnsCopy(p,code-FirstCopy);
        if(code==Exchange.Pill)return p.Rank==0&&MissingPills(p)>0&&buyer.WantsDose&&RefiningBlock(p)=="";
        if(code>=Exchange.FirstWeapon)return WantsListedWeapon(p,key,code);
        if(code>=Exchange.FirstMedicine)return NeedsDrug(p,code-Exchange.FirstMedicine);
        if(code==Exchange.Sword||code==Exchange.Boat){
            bool boat=code==Exchange.Boat;
            return (boat?p.Boat:p.Sword)==0&&buyer.WantsFlight(boat);
        }
        if(code>=Formula.All.Length){
            int i=code-Formula.All.Length;
            var item=(Design)i;var n=p.Bag.Drawings[i];
            return n==0&&p.Shop.Job==Formula.All[i].Job&&!p.Shop.Knows(item)&&buyer.Drawing(item,1).Kept>0;
        }
        if(!Formula.IsGear(code))return buyer.WantsPaper((Design)code,tier,grade);
        return NeedsGear(p,code,tier,grade);
    }
    // A buyer only visits relevant shelves. A deterministic rotation avoids always
    // picking the first resident and never consumes the simulation's random stream.
    bool MatchShelf(Actor buyer,Desk d,Shelf shelf,int budget,int expected=-1,bool travel=false){
        var all=shelf.Lots;
        int attempts=all.Count;
        int slot=(int)(IdentityRoll(Seed,buyer.Id,unchecked((int)Tick+shelf.Product))%(uint)attempts);
        while(attempts-->0&&all.Count>0){
            if(slot>=all.Count)slot=0;
            var seller=all[slot].Owner;
            int price=PriceFor(d,shelf.Product);
            if(price>budget||expected>=0&&price!=expected)return false;
            if(seller==buyer||Locked(seller,shelf.Product/32)||seller.Stones>int.MaxValue-price){slot++;continue;}
            if(SellerPresent(seller)&&TradeGoods(seller,buyer,d.Prices,shelf.Product,travel))return true;
            // An old order may have been consumed or become private. Removing it
            // moves the last order here, so retry this slot and reprice.
            int before=all.Count;
            RefreshOffers(seller);
            if(before==all.Count)slot++;
        }
        return false;
    }
    // Earmarked travel savings may be spent on this purchase. A quotation
    // never reserves the item or treats the buyer's own consignment as supply.
    public int FlightMarketPrice(Actor buyer,bool boat){
        int code=boat?Exchange.Boat:Exchange.Sword;
        if(!desks.TryGetValue(MarketOf(buyer),out var desk)||
            !desk.ByProduct.TryGetValue(Product(code),out var shelf))return -1;
        int price=PostedPrice(desk,shelf);
        foreach(var ask in shelf.Lots){
            var owner=ask.Owner;
            if(owner!=buyer&&SellerPresent(owner)&&!Locked(owner,code)&&owner.Stones<=int.MaxValue-price&&
               Appraise(owner).Flight(boat).Selling)return price;
        }
        return -1;
    }
    public bool BuyFlightForTravel(Actor buyer,bool boat,int expected){
        if(expected<=0||buyer.Available<expected||IsPossessed(buyer)||!HasKit(buyer)||!OpenShop(buyer)||
           (boat?buyer.Boat:buyer.Sword)!=0||buyer.Shop.LastPurchase==Tick||
           !desks.TryGetValue(MarketOf(buyer),out var desk)||
           !desk.ByProduct.TryGetValue(Product(boat?Exchange.Boat:Exchange.Sword),out var shelf))return false;
        return MatchShelf(buyer,desk,shelf,buyer.Available,expected,travel:true);
    }
    public bool SeekGoods(Actor buyer,int only=-1){
        if(IsPossessed(buyer)||!OpenShop(buyer)||buyer.Available<=0||!HasKit(buyer)||
            (buyer.Shop.LastPurchase>=0&&buyer.Shop.LastPurchase/Month==Tick/Month)||
            !desks.TryGetValue(MarketOf(buyer),out var d)||d.Prices.Traders<2||d.Orders==0)return false;
        var demand=Appraise(buyer);
        int budget=demand.FundsForGoods();
        if(budget<=0&&(!d.ByProduct.ContainsKey(Product(Exchange.Pill))||only>=0&&only!=Exchange.Pill))return false;
        Shelf? best=null;
        int amount=int.MaxValue;
        var candidates=d.Shopping[(int)buyer.Shop.Job];
        foreach(var shelf in candidates){
            if(best!=null&&best.Priority>shelf.Priority)break;
            int code=shelf.Code;
            if(only>=0&&code!=only)continue;
            int funds=code==Exchange.Pill?buyer.Available:budget;
            if(funds<=0)continue;
            if(shelf.Job!=Vocation.None){
                int item=code-Formula.All.Length;
                if(buyer.Shop.Knows((Design)item)||buyer.Bag.Drawings[item]!=0)continue;
            }
            var offers=shelf.Lots;
            if(offers.Count==1&&offers[0].Owner==buyer)continue;
            int price=PostedPrice(d,shelf);
            if(price>funds||price>amount)continue;
            // Only break ties between equally affordable, equally necessary
            // designs. Never displace a cheaper lot, a dose or a direct order.
            if(best!=null&&price==amount){
                if(code>=Exchange.Sword||only>=0)continue;
                if(DesignPreference(buyer,(Design)(code%Formula.All.Length))<=
                    DesignPreference(buyer,(Design)(best.Code%Formula.All.Length)))continue;
            }
            if(!Needs(buyer,shelf.Product,in demand))continue;
            best=shelf;amount=price;
            if(price==1&&(code>=Exchange.Sword||only>=0))break;
        }
        return best!=null&&MatchShelf(buyer,d,best,best.Code==Exchange.Pill?buyer.Available:budget);
    }
    CraftOffers[] routineCraft=[];
    // Craft quotes read only the seller's kit. Prices, pills, shelf
    // insertion, purchase choices and all random draws remain ordered.
    // Packing the last stall can end a fair and change another seller's
    // outing, so use live quotes throughout a fair.
    void PrepareRoutineCraft(List<Actor> batch,int period,int phase){
        const int size=32;
        int blocks=(batch.Count+size-1)/size;
        while(craftBlocks.Count<blocks)craftBlocks.Add([]);
        if(routineCraft.Length<batch.Count)routineCraft=new CraftOffers[batch.Count+64];
        SimulationBlocks(blocks,b=>{
            var offers=craftBlocks[b];offers.Clear();
            int end=Math.Min((b+1)*size,batch.Count);
            for(int i=b*size;i<end;i++){
                var p=batch[i];
                routineCraft[i]=default;
                if(p.TradingAt>=0&&p.Id/Month%period!=phase||!CanList(p))continue;
                int first=offers.Count;
                QuoteCraft(p,Appraise(p),null,offers);
                routineCraft[i]=new(offers,first,offers.Count);
            }
        });
    }
    void TradeTick(){
        // At most one routine visit per craft cycle, spread across its ticks.
        // Matching new listings, a requested design and immediate needs do
        // not have to wait for this maintenance visit.
        var batch=windows[(int)(Tick%Month)];
        int period=I("craftMonths"),phase=(int)(Tick/Month%period);
        bool split=batch.Count>=256&&WorkParallelism>=3&&Fairs.Count==0;
        if(split)PrepareRoutineCraft(batch,period,phase);
        for(int i=0;i<batch.Count;i++){
            var p=batch[i];
            if(p.Id/Month%period==phase||(p.TradingAt>=0)!=MarketParticipant(p))
                RefreshOffers(p,split?routineCraft[i]:default);
        }
        foreach(var p in batch)if(p.TradingAt>=0&&p.Id/Month%period==phase)SeekGoods(p);
    }
    // Direct orders from the player use a fresh small-world quote. Only an explicit
    // command refreshes the desk, never looking at the HUD.
    bool BuyListed(Actor buyer,int law,int expected,bool rescan=true){
        if(!HasKit(buyer)||!OpenShop(buyer)||law< -1||law>=Laws.Count||buyer.Available<expected)return false;
        // Programmatic orders may follow direct inventory edits. The live panel
        // already has a registered shelf and must never rescan the population.
        int map=MarketOf(buyer);
        if(map<0)return false;
        if(rescan)foreach(var p in People)if(MarketOf(p)==map||p.TradingAt==map)RefreshOffers(p);
        if(!desks.TryGetValue(map,out var d))return false;
        int key=Product(law<0?Exchange.Pill:FirstCopy+law);
        if(!d.ByProduct.TryGetValue(key,out var s)||PriceFor(d,key)!=expected)return false;
        foreach(var ask in s.Lots){
            var seller=ask.Owner;
            if(seller!=buyer&&seller.TradingAt==map&&SellerPresent(seller)&&
                !Locked(seller,key/32)&&TradePersonal(seller,buyer,d.Prices,key,false))return true;
        }
        return false;
    }
    // A saved quantity must be backed by private inventory. Transient preference
    // changes are deliberately rechecked on settlement, never trusted on load.
    static long Backing(Actor p,int key){
        var b=p.Bag;
        int c=key/32,v=key%32;
        long units=0;
        if(IsManualCode(c))return b.CopiesOf(ManualArt(c));
        if(Exchange.IsSupply(c))return Supply(b,c-Exchange.FirstSupply);
        if(c>=FirstCopy){
            foreach(var t in b.Copies)if(t.Law==c-FirstCopy)units++;
            return units;
        }
        if(c==Exchange.Pill)return b.Pills;
        if(c>=Exchange.FirstWeapon){
            if(b.AttireItems!=null)foreach(var w in b.AttireItems)
                if(!w.Equipped&&w.Key==Armory.Tradable[c-Exchange.FirstWeapon].Key)units++;
            return units;
        }
        if(c>=Exchange.FirstMedicine)return b.Doses(c-Exchange.FirstMedicine);
        if(c==Exchange.Sword)return b.Swords.Count+(p.Sword==0?0:1);
        if(c==Exchange.Boat)return b.Boats.Count+(p.Boat==0?0:1);
        if(c>=Formula.All.Length)return b.Drawings[c-Formula.All.Length];
        if(!Formula.IsGear(c)){
            foreach(var t in b.Papers)if((int)t.Kind==c&&t.Tier*4+t.Quality==v)units=checked(units+t.Count);
        }else foreach(var t in b.Gear)if(!t.Equipped&&(int)t.Kind==c&&t.Tier*4+t.Quality==v)units++;
        return units;
    }
    internal void RestoreMarket(){
        desks.Clear();freeDesks.Clear();robeVendors.Clear();foreach(var g in windows)g.Clear();
        static void Require(bool ok){if(!ok)throw new InvalidDataException("交易行挂单异常");}
        foreach(var p in People){
            windows[p.Id%Month].Add(p);
            if(p.RobeAsks!=null)foreach(int n in p.RobeAsks.Keys)IndexRobe(p,n);
            Require(p.TradingAt==-1||p.TradingAt>=0&&p.TradingAt==MarketOf(p)&&!p.Child);
            Require(p.PurchasedClass is >=-1 and <=FirstCopy||Exchange.IsSupply(p.PurchasedClass));
            if(p.AdditionalPurchases is {} more)
                Require(p.PurchasedClass>=0&&more.Count is 1 or 2&&more.All(c=>c is Exchange.Pill or FirstCopy&&c!=p.PurchasedClass)&&
                    (more.Count==1||more[0]!=more[1]));
            if(p.TradingAt<0){Require(p.Asks==null);continue;}
            var d=Counter(p.TradingAt);d.Prices.Traders++;
            if(p.Asks==null)continue;
            Require(!p.Withhold&&p.Asks.Count>0);
            var keys=new HashSet<int>();
            foreach(var item in p.Asks){
                if(item==null)throw new InvalidDataException("空挂单");
                int code=item.Product/32,grade=item.Product%32;
                Require(item.Product>=0&&(code>=Exchange.FirstSupply||code<FirstCopy+Laws.Count)&&grade<20&&(code<Formula.All.Length||grade==0)&&
                    item.Units>0&&item.Units<=Backing(p,item.Product)&&item.Since>=0&&item.Since<=Tick&&
                    item.Slot>=0&&item.Slot<People.Count&&keys.Add(item.Product));
                item.Owner=p;
                var shelf=d.Add(item.Product);var queue=shelf.Lots;
                if(code is >=Exchange.FirstWeapon and <Exchange.Pill&&p.Bag.AttireItems is {} inventory)
                    foreach(var piece in inventory)if(piece.Grade>1&&!piece.Equipped&&piece.Key==Armory.Tradable[code-Exchange.FirstWeapon].Key){
                        shelf.MayHaveUpgrades=true;break;
                    }
                while(queue.Count<=item.Slot)queue.Add(null!);
                Require(queue[item.Slot]==null);
                queue[item.Slot]=item;d.Count(shelf,item.Units);d.Posted(item.Since,Tick);
            }
        }
        foreach(var d in desks.Values)foreach(var s in d.Active)foreach(var lot in s.Lots)Require(lot!=null);
    }
}
