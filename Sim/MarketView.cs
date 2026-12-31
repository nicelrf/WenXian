namespace WenXian.Sim;
public sealed partial class World {
    public readonly record struct MarketLine(int Product,string Name,long Total,int Price,long Mine,bool Wanted,string Blocked){
        public bool IsManual=>IsManualCode(Product/32);
        public bool IsSupply=>Exchange.IsSupply(Product/32);
    }
    string ProductTitle(int key){
        int c=key/32;
        if(IsManualCode(c))return "秘籍·"+BookOf(ManualArt(c)).Name;
        if(Exchange.IsSupply(c))return Exchange.Label(c);
        return c>=FirstCopy?"抄本·"+Laws[c-FirstCopy].Name:
            c<Formula.All.Length?Formula.Title((Design)c,key%32/4,key%4):Exchange.Label(c);
    }
    public string StallSummary(Actor seller){
        if(!SellerPresent(seller)||!desks.TryGetValue(seller.TradingAt,out var desk))return "正在收摊";
        Consignment? main=null;int kinds=0;
        foreach(var lot in seller.Asks!){
            if(!Backed(seller,lot))continue;
            if(main==null||BasePriceFor(lot.Product)>BasePriceFor(main.Product))main=lot;
            kinds++;
        }
        if(main==null)return "正在收摊";
        string more=kinds>1?$"    另有 {kinds-1} 种货物":"";
        return $"{ProductTitle(main.Product)} × {main.Units}    单价 {PriceFor(desk,main.Product)} 灵石"+more;
    }
    // These methods never retain a pooled object. The view holds only copied values.
    public (int traders,int asks,int old) ReadMarket(Actor viewer,List<MarketLine> lines){
        lines.Clear();
        int volumes=ArrayOffers(viewer,lines);
        if(!desks.TryGetValue(MarketOf(viewer),out var d))return (0,volumes,0);
        var demand=Appraise(viewer);
        bool eligible=OpenShop(viewer);
        bool manual=IsPossessed(viewer);
        int budget=manual?viewer.Available:demand.FundsForGoods();
        foreach(var shelf in d.Active){
            int key=shelf.Product,c=key/32;
            bool secret=IsManualCode(c);
            int price=PostedPrice(d,shelf);
            long mine=0,total=shelf.Units;
            if(viewer.Asks!=null)foreach(var lot in viewer.Asks)
                if(lot.Product==key){mine=lot.Units;break;}
            // Explicit purchases of supplies allow off-plan items within the
            // usual budget. Autonomous shoppers still check their craft needs.
            bool supply=Exchange.IsSupply(c);
            string blocked=total<=mine?"自有":!eligible?"忙碌":viewer.Available<price?"不足":
                DirectOrder(c)?"":viewer.Shop.LastPurchase==Tick?"已购":
                supply&&Supply(viewer.Bag,c-Exchange.FirstSupply)>=1L<<50?"已满":
                !supply&&(!manual||secret)&&!Needs(viewer,key,in demand)?"不需":budget<price?"预留":"";
            lines.Add(new(key,ProductTitle(key),total,price,mine,blocked=="",blocked));
        }
        return (d.Prices.Traders,d.Orders+volumes,d.Mature(Tick));
    }
    public (int Traders,int Orders,int Mature) LocalOrders(int site)=>ValidSite(site)&&desks.TryGetValue(Area[site],out var d)
        ?(d.Prices.Traders,d.Orders,d.Mature(Tick)):default;
    public const int AllMarkets=-2;
    // Public quotes do not impersonate a resident or change the buyer's decisions.
    public readonly record struct PublicQuote(int Site,MarketLine Item);
    // An aggregated quote is not a seller reservation. Name a person only
    // when every matching consignment other than the buyer's is theirs.
    public string PostedSource(int site,int product,Actor? buyer){
        if(!ValidSite(site))return "本界寄售";
        int map=Area[site];
        if(product<0){
            foreach(var seller in People)if(seller.Bag.Arrays?.Find(b=>b.ProductId==product) is {} book&&
                MarketOf(seller)==map&&ArrayOffer(seller,book))return seller.Name;
            return "本界寄售";
        }
        if(!desks.TryGetValue(map,out var desk)||!desk.ByProduct.TryGetValue(product,out var shelf))return "本界寄售";
        Actor? owner=null;
        foreach(var lot in shelf.Lots){
            if(lot.Owner==buyer)continue;
            if(owner!=null&&owner!=lot.Owner)return "多位卖家";
            owner=lot.Owner;
        }
        return owner?.Name??"本人寄售";
    }
    public void ReadExchange(Actor? buyer,bool local,List<PublicQuote> rows){
        rows.Clear();
        int here=buyer==null?-1:MarketOf(buyer);
        if(buyer!=null&&here>=0){
            List<MarketLine> own=[];
            ReadMarket(buyer,own);
            foreach(var item in own)rows.Add(new(buyer.Site,item));
        }
        if(local)return;
        string block=buyer==null?"选买家":"异界";
        foreach(var (map,d) in desks){
            if(map==here)continue;
            foreach(var shelf in d.Active)
                rows.Add(new(shelf.Lots[0].Owner.Site,new(shelf.Product,ProductTitle(shelf.Product),shelf.Units,PostedPrice(d,shelf),0,false,block)));
        }
        if(ArraySeq==0)return;
        foreach(var seller in People){
            if(seller.Bag.Arrays is not {Count:>0} books||MarketOf(seller)==here)continue;
            foreach(var book in books)if(ArrayOffer(seller,book))
                rows.Add(new(seller.Site,new(book.ProductId,book.Label,1,book.Price,0,false,block)));
        }
    }
    public bool BuyPosted(Actor buyer,int product,int expected){
        if(product<0)return BuyArray(buyer,product,expected);
        int code=product/32;
        bool secret=IsManualCode(code);
        if(DirectOrder(code)){
            if(product%32!=0)return false;
            return BuyListed(buyer,code-FirstCopy,expected,false);
        }
        if(!HasKit(buyer)||!OpenShop(buyer)||buyer.Shop.LastPurchase==Tick||
           !desks.TryGetValue(MarketOf(buyer),out var d)||!d.ByProduct.TryGetValue(product,out var shelf)||
           expected!=PriceFor(d,product))return false;
        var demand=Appraise(buyer);
        bool manual=IsPossessed(buyer);
        int budget=manual?buyer.Available:demand.FundsForGoods();
        return expected<=budget&&(Exchange.IsSupply(code)||manual&&!secret||Needs(buyer,product,in demand))&&MatchShelf(buyer,d,shelf,budget,expected);
    }
}
