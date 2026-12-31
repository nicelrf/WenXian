namespace WenXian.Sim;

public sealed partial class World {
    public readonly record struct RobeListing(int Site,int Owner,char Body,int Number,int Price);
    // Only manually listed styles enter this index. Routine outfit choices
    // need not scan all residents, including when no robes are on offer.
    readonly Dictionary<int,HashSet<int>> robeVendors=new();
    void IndexRobe(Actor p,int number){
        if(!robeVendors.TryGetValue(number,out var ids))robeVendors[number]=ids=[];
        ids.Add(p.Id);
    }
    void WithdrawRobe(Actor p,int number){
        if(p.RobeAsks is not {} asks||!asks.Remove(number))return;
        if(asks.Count==0)p.RobeAsks=null;
        if(robeVendors.TryGetValue(number,out var sellers))sellers.Remove(p.Id);
    }
    void RetireRobes(Actor owner){
        if(owner.RobeAsks==null)return;
        foreach(int n in owner.RobeAsks.Keys)robeVendors.GetValueOrDefault(n)?.Remove(owner.Id);
        owner.RobeAsks=null;
    }
    public string SetRobeListing(Actor p,int number,int price){
        if(Get(p.Id)!=p||!p.OwnsRobe(number))return "衣橱中没有此款";
        if(price==0){WithdrawRobe(p,number);return "";}
        if(price<0)return "售价不可低于零";
        if(p.WornRobe==number)return "请先换下这件霓裳";
        if(!HasKit(p)||!OpenShop(p))return "须成年、停步并得闲";
        if(p.Withhold)return "请先在交易行恢复寄售";
        (p.RobeAsks??=[])[number]=price;IndexRobe(p,number);
        return "";
    }
    bool RobeReady(Actor seller)=>seller.RobeAsks!=null&&CanList(seller);
    public void ReadRobeMarket(int site,List<RobeListing> orders){
        orders.Clear();
        foreach(var seller in People){
            if(!RobeReady(seller)||site!=AllMarkets&&(!ValidSite(site)||MarketOf(seller)!=Area[site]))continue;
            char body=OutfitOf(seller).Body;
            foreach(var (number,price) in seller.RobeAsks!)
                orders.Add(new(seller.Site,seller.Id,body,number,price));
        }
        orders.Sort(static (a,b)=>a.Price!=b.Price?a.Price.CompareTo(b.Price):
            a.Owner!=b.Owner?a.Owner.CompareTo(b.Owner):a.Number.CompareTo(b.Number));
    }
    public string RobePurchaseBlock(Actor buyer,RobeListing q){
        if(Get(q.Owner) is not {} seller||!ValidSite(q.Site)||MarketOf(seller)!=Area[q.Site]||!RobeReady(seller)||q.Price<=0||
           seller.RobeAsks!.GetValueOrDefault(q.Number)!=q.Price||!seller.OwnsRobe(q.Number)||
           seller.WornRobe==q.Number||OutfitOf(seller).Body!=q.Body)return "挂单已变更";
        if(buyer==seller)return "本人寄售";
        if(MarketOf(buyer)!=MarketOf(seller))return "须在同一小世界";
        if(!HasKit(buyer)||!OpenShop(buyer))return "须成年且得闲";
        if(buyer.Shop.LastPurchase==Tick)return "本刻已买";
        if(OutfitOf(buyer).Body!=q.Body||!CanFitRobe(buyer,q.Number,0))return "款式不合身";
        if(buyer.OwnsRobe(q.Number))return "衣橱已有此款";
        if(buyer.Available<q.Price)return "可用灵石不足";
        return seller.Stones>int.MaxValue-q.Price?"卖家暂无法收款":"";
    }
    RobeListing? BestRobe(Actor buyer,int number,char body,int limit){
        RobeListing? best=null;
        if(!robeVendors.TryGetValue(number,out var ids))return null;
        foreach(int id in ids){
            if(Get(id) is not {} seller||seller.RobeAsks==null||!seller.RobeAsks.TryGetValue(number,out int price)||price>limit||
                best is {} old&&price==limit&&old.Owner<seller.Id)continue;
            RobeListing q=new(seller.Site,seller.Id,body,number,price);
            if(RobePurchaseBlock(buyer,q)!="")continue;
            best=q;limit=price;
        }
        return best;
    }
    public bool BuyRobeListing(Actor buyer,RobeListing q,int dye=0){
        if(RobePurchaseBlock(buyer,q)!=""||!CanFitRobe(buyer,q.Number,dye))return false;
        var seller=Get(q.Owner)!;
        WithdrawRobe(seller,q.Number);
        seller.Robes!.Remove(q.Number);
        if(seller.Robes.Count==0)seller.Robes=null;
        ReceiveRobe(buyer,q.Number,dye);
        SettleSale(seller,buyer,q.Price,RobeTitle(q.Number),GarmentTradeCode);
        return true;
    }
}
