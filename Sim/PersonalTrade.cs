namespace WenXian.Sim;

public sealed partial class World {
    static readonly string[] supplies=["ore","hide","sheets","ink","brush"];
    static readonly string[] supplyPrices=Array.ConvertAll(supplies,n=>n+"Price");
    public static readonly string[] SupplyNames=["玄铁","兽皮","符纸","灵墨","符笔"];
    static readonly string[] supplyDetails=["炼器用矿料","炼器用辅料","制符、抄录功法用纸","制符、抄录功法用墨","可重复使用的制符工具"];
    static readonly string[] supplyKeys=Array.ConvertAll(supplies,n=>"supply."+n);
    public static string SupplyKey(int i)=>supplyKeys[i];
    void AddSupplies(List<Treasure> items){
        for(int i=0;i<supplies.Length;i++)
            items.Add(new(SupplyKey(i),i==4?"工具":"材料",SupplyNames[i],I(supplyPrices[i]),
                supplyDetails[i]+"。留足自用后，余量可在交易行寄售。"));
    }
    static ref long Supply(Satchel bag,int i){
        switch(i){
            case 0:return ref bag.Ore;
            case 1:return ref bag.Hide;
            case 2:return ref bag.Sheets;
            case 3:return ref bag.Ink;
            case 4:return ref bag.Brushes;
            default:throw new ArgumentOutOfRangeException(nameof(i));
        }
    }
    static int SupplyIndex(string key)=>Array.IndexOf(supplies,key["supply.".Length..]);
    // Preserve the basic kit. Craftspeople also reserve the materials they
    // seek in the mountains, and enough for a larger pending commission.
    static int SupplyTarget(Actor p,int i){
        var shop=p.Shop;
        int bill=WorkNeed(p,i);
        if(shop.Job!=(i<2?Vocation.Forge:Vocation.Scribe))return Math.Max(bill,i is 0 or 2?2:1);
        int target=Math.Max(bill,HuntSupplyTarget(i));
        if(i==4)return target;
        if(shop.WearOrder is int key){
            var cost=ForgeCost(Armory.All[key]);
            return Math.Max(target,i==0?cost.Ore:cost.Hide);
        }
        if((shop.Project??shop.Order) is {} d)
            return Math.Max(target,i%2==0?BatchCost(d):Formula.All[(int)d].Law?.Hide??1);
        return target;
    }
    internal static bool HasSurplusSupplies(Satchel b)=>b.Ore>2||b.Hide>1||b.Sheets>2||b.Ink>1||b.Brushes>1;
    public Holding SupplyStock(Actor p,int i){
        long count=Supply(p.Bag,i);
        if(count==0)return default;
        if(p.Child)return new(count,count,"留待成年");
        long keep=Math.Min(count,SupplyTarget(p,i));
        string reason=i==4?"留作制符工具":WorkNeed(p,i)>0?"为待办的活计留料":"留作百工用料";
        return DivideSurplus(p,count,keep,reason,tool:i==4);
    }
    static bool NeedsSupply(Actor p,int i)=>(p.Shop.Job==(i<2?Vocation.Forge:Vocation.Scribe)||WorkNeed(p,i)>0)&&
        Supply(p.Bag,i)<SupplyTarget(p,i);
    // Check the entire order before charging. A failed order consumes neither quota nor stones.
    bool Restock(Actor p,bool forge,int units,int secondary,int reserved=0){
        Span<int> needs=stackalloc int[5];needs.Clear();
        needs[forge?0:2]=units;needs[forge?1:3]=secondary;
        bool brush=!forge&&p.Shop.Job==Vocation.Scribe;
        if(brush)needs[4]=1;
        // A new commission shouldn't inherit a casual gatherer's long pause.
        if(p.Shop.NeedMaterials==null&&p.NextProduce>Tick+Month)p.NextProduce=Tick+Month;
        p.Shop.NeedMaterials=new(forge,units,secondary,brush);
        if(ProduceAudit!=null)for(int i=0;i<5;i++)if(needs[i]>Supply(p.Bag,i))AuditSupply(i,0,"缺料");
        long bill=0;
        var items=Catalogue();
        for(int i=0;i<needs.Length;i++){
            int n=needs[i]=(int)Math.Max(0,needs[i]-Supply(p.Bag,i));
            if(n==0)continue;
            if(Wild&&BuyNearbySupply(p,i,reserved))return true;
            var terms=OfferFor(items[SupplyKey(i)]);
            if(!terms.Available(n)){
                p.Shop.Note(Tick,TreasuryClosed?"宝阁已关闭，尚缺"+SupplyNames[i]+"，可到交易行补货":
                    "宝阁"+SupplyNames[i]+(terms.Listed?"余量不足":"已下架")+"，暂停备料");return false;
            }
            bill+=(long)n*terms.Price;
        }
        int reserve=p.Rank==0&&CanAffordPills(p)&&Appraise(p).WantsDose?PillBill(p):0;
        reserve=Math.Max(reserve,TravelReserve(p))+reserved;
        long shortage=bill+reserve-p.Available;
        if(shortage>0&&bill+reserve<=int.MaxValue&&MemberOf(p) is {WildCourt:true} court)
            AskCash(court,p,(int)shortage,"百工备料",true);
        if(p.Available-reserve<bill){p.Shop.Note(CraftNote(EntryKind.Short,default,(int)Math.Min(int.MaxValue,bill)));return false;}
        p.Stones-=(int)bill;
        string result="";
        for(int i=0;i<needs.Length;i++){
            if(needs[i]==0)continue;
            var key=SupplyKey(i);
            RecordSale(key,OfferFor(items[key]),needs[i]);
            Supply(p.Bag,i)+=needs[i];AuditSupply(i,needs[i],"宝阁");
            result+=SupplyNames[i]+needs[i]+" ";
        }
        p.Shop.NeedMaterials=null;
        p.Shop.Note(Tick,$"宝阁备料 {result}-{bill}石");
        if(IsPossessed(p))FactOf(p,Deed.Craft,$"按百工安排，向宝阁购{result}，共{bill}灵石");
        return true;
    }

    // An unopened purchase does not teach a technique or start a retreat.
    public bool BuyForBag(Actor p,string key){
        if(!HasKit(p)||!Catalogue().TryGetValue(key,out var item)||
            key!=PillKey&&!key.StartsWith("scroll."))return false;
        var terms=OfferFor(item);
        if(!terms.Available(1)||p.Available<terms.Price)return false;
        if(key==PillKey){
            if(p.Bag.Pills==int.MaxValue)return false;
            ReceivePills(p,1);Sold++;
        }else{
            var law=Laws[int.Parse(key[7..])];
            p.Bag.Copies.Add(new(){Law=law.Id,Source=law.Author});
            law.RecordCopies(1);
        }
        p.Stones-=terms.Price;RecordSale(key,terms,1);
        p.Shop.Note(Tick,$"宝阁购入 {item.Name} -{terms.Price}石");
        FactOf(p,Deed.Treasure,$"在天道宝阁花{terms.Price}灵石购得{item.Name}，收入行囊");
        RefreshOffers(p);return true;
    }
    public bool WriteCopy(Actor p,int law){
        if(!HasKit(p)||!OpenShop(p)||!p.Arts.Contains(law)||Laws[law].CopiesLeft==0||p.Bag.Sheets<1||p.Bag.Ink<1)return false;
        p.Bag.Sheets--;p.Bag.Ink--;AuditSupply(2,-1,"抄录");AuditSupply(3,-1,"抄录");
        p.Bag.Copies.Add(new(){Law=law,Source=p.Id});
        Laws[law].RecordCopies(1);
        p.Shop.Note(Tick,"抄录《"+Laws[law].Name+"》，入行囊");
        RefreshOffers(p);return true;
    }
    public bool ReadCopy(Actor p,Manuscript copy){
        if(!HasKit(p)||!OpenShop(p)||!p.Bag.Copies.Contains(copy))return false;
        var f=Laws[copy.Law];
        if(f.PrivateTeaching||!CanStudy(p,f))return false;
        p.Bag.Copies.Remove(copy);
        ReceiveArt(p,f,Succession.PersonalCopy,copy.Source);
        FactOf(p,Deed.Learn,(f.TimedStudy?"开始":"")+$"研读{Who(copy.Source)}所抄《{f.Name}》",copy.Source,f.Id);
        p.Shop.Note(Tick,"研读《"+f.Name+"》"+(f.TimedStudy?"，已开始研习":"，已习得"));
        RefreshOffers(p);return true;
    }
    void ManageCopies(Actor p){
        foreach(var copy in p.Bag.Copies){
            if(CanStudy(p,Laws[copy.Law])&&!Appraise(p).OffersCopy(copy)&&ReadCopy(p,copy))return;
        }
        int turns=I("copyTurns");
        if(turns>0&&p.Shop.Shifts%turns==0&&p.Arts.Count>0&&p.Bag.Copies.Count==0&&p.Shop.Order==null){
            int start=ShopRoll(p,71,p.Arts.Count);
            for(int i=0;i<p.Arts.Count;i++){
                int id=p.Arts[(start+i)%p.Arts.Count];
                if(Laws[id].CopiesLeft>0){WriteCopy(p,id);break;}
            }
        }
    }
    // The market holds no inventory. Explicit orders refresh the small-world quote and
    // move one unit only if another owner in this world still offers it.
    public bool BuyLocal(Actor buyer,int law,int expectedPrice)=>BuyListed(buyer,law,expectedPrice);
    bool TradePersonal(Actor seller,Actor buyer,Exchange board,int exact,bool auto){
        var stock=seller.Bag;var want=buyer.Bag;
        int limit=int.MaxValue-seller.Stones;
        if(exact==Product(Exchange.Pill)&&stock.Pills>0&&want.Pills<int.MaxValue&&SalePills(seller)>0&&
            (!auto||buyer.Rank==0&&MissingPills(buyer)>0&&Appraise(buyer).WantsDose&&RefiningBlock(buyer)=="")){
            int price=board.Quote(Exchange.Pill,I("pillCost"));
            if(price<=buyer.Available&&price<=limit){
                stock.Pills--;ReceivePills(buyer,1);
                SettleSale(seller,buyer,price,"筑基丹",Exchange.Pill);return true;
            }
        }
        if(stock.Copies.Count==0||exact<Product(FirstCopy))return false;
        int coins=Math.Min(limit,auto?Appraise(buyer).FundsForGoods():buyer.Available);
        foreach(var copy in stock.Copies){
            if(exact!=Product(FirstCopy+copy.Law))continue;
            var f=Laws[copy.Law];
            if(auto){
                if(!CanStudy(buyer,f))continue;
                bool duplicate=false;
                foreach(var existing in want.Copies)if(existing.Law==f.Id){duplicate=true;break;}
                if(duplicate)continue;
            }
            int price=board.CopyQuote(copy.Law,I("scrollPrice"));
            if(price>coins||!Appraise(seller).OffersCopy(copy))continue;
            stock.Copies.Remove(copy);want.Copies.Add(copy);
            SettleSale(seller,buyer,price,"《"+f.Name+"》抄本",Exchange.Pill+1,f.TimedStudy);return true;
        }
        return false;
    }
}
