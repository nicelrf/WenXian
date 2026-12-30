namespace WenXian.Sim;

public sealed partial class World {
    public readonly record struct RobeListing(int Site,int Owner,char Body,int Number,int Price);
    static void WithdrawRobe(Actor p,int number){
        if(p.RobeAsks is {} asks&&asks.Remove(number)&&asks.Count==0)p.RobeAsks=null;
    }
    public string SetRobeListing(Actor p,int number,int price){
        if(Get(p.Id)!=p||!p.OwnsRobe(number))return "衣橱中没有此款";
        if(price==0){WithdrawRobe(p,number);return "";}
        if(price<0)return "售价须为正整数灵石";
        if(p.WornRobe==number)return "请先换下这件霓裳";
        if(!HasKit(p)||!OpenShop(p))return "须成年、停步并得闲";
        if(p.Withhold)return "请先在交易行恢复寄售";
        (p.RobeAsks??=[])[number]=price;
        return "";
    }
    bool RobeReady(Actor seller)=>seller.RobeAsks!=null&&!seller.Withhold&&HasKit(seller)&&OpenShop(seller);
    public void ReadRobeMarket(int site,List<RobeListing> orders){
        orders.Clear();
        foreach(var seller in site==AllMarkets?People:Local[site]){
            if(!RobeReady(seller))continue;
            char body=OutfitOf(seller).Body;
            foreach(var (number,price) in seller.RobeAsks!)
                orders.Add(new(seller.Site,seller.Id,body,number,price));
        }
        orders.Sort(static (a,b)=>a.Price!=b.Price?a.Price.CompareTo(b.Price):
            a.Owner!=b.Owner?a.Owner.CompareTo(b.Owner):a.Number.CompareTo(b.Number));
    }
    public string RobePurchaseBlock(Actor buyer,RobeListing q){
        if(Get(q.Owner) is not {} seller||seller.Site!=q.Site||!RobeReady(seller)||q.Price<=0||
           seller.RobeAsks!.GetValueOrDefault(q.Number)!=q.Price||!seller.OwnsRobe(q.Number)||
           seller.WornRobe==q.Number||OutfitOf(seller).Body!=q.Body)return "挂单已变更";
        if(buyer==seller)return "本人寄售";
        if(buyer.Site!=seller.Site)return "须在同一地点";
        if(!HasKit(buyer)||!OpenShop(buyer))return "须成年且得闲";
        if(buyer.Shop.LastPurchase==Tick)return "本刻已买";
        if(OutfitOf(buyer).Body!=q.Body||!CanFitRobe(buyer,q.Number,0))return "款式不合身";
        if(buyer.OwnsRobe(q.Number))return "衣橱已有此款";
        if(buyer.Available<q.Price)return "可用灵石不足";
        return seller.Stones>int.MaxValue-q.Price?"卖家暂无法收款":"";
    }
    RobeListing? BestRobe(Actor buyer,int number,char body,int limit){
        RobeListing? best=null;
        foreach(var seller in Local[buyer.Site]){
            if(seller.RobeAsks==null||!seller.RobeAsks.TryGetValue(number,out int price)||price>limit||
                best is {} old&&price==limit&&old.Owner<seller.Id)continue;
            RobeListing q=new(buyer.Site,seller.Id,body,number,price);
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
