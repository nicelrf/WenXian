namespace WenXian.Sim;

public sealed partial class World {
    public readonly record struct CaveListing(int Site,int Owner,int Level,int Price);
    public const int CaveTradeCode=Exchange.Pill+2;
    readonly Dictionary<int,SortedSet<int>> listedCaves=new();

    static CaveListing Quote(Cave c)=>new(c.Site,c.Owner,c.Level,c.Ask);
    void IndexCaveListing(Cave c){
        int map=Area[c.Site];
        if(!listedCaves.TryGetValue(map,out var sites))listedCaves[map]=sites=[];
        sites.Add(c.Site);
    }
    void WithdrawCaveListing(Cave c){
        if(c.Ask==0)return;
        if(listedCaves.TryGetValue(Area[c.Site],out var sites))sites.Remove(c.Site);
        c.Ask=0;
    }
    public bool SetCaveListing(Actor owner,int site,int price){
        if(price<0||!HasKit(owner)||owner.Cave!=site||!Caves.TryGetValue(site,out var c)||
            c.Owner!=owner.Id||c.Donated>=0)return false;
        if(price==0)WithdrawCaveListing(c);
        else{
            c.Ask=price;
            IndexCaveListing(c);
        }
        return true;
    }
    public void ReadCaveMarket(Actor viewer,List<CaveListing> listings)=>ReadCaveMarket(OnMap(viewer),listings);
    public void ReadCaveMarket(int map,List<CaveListing> listings){
        listings.Clear();
        foreach(var (id,sites) in listedCaves)
            if(map==id||map==AllMarkets)foreach(int site in sites)listings.Add(Quote(Caves[site]));
        listings.Sort(static (a,b)=>a.Site.CompareTo(b.Site));
    }
    public string CavePurchaseBlock(Actor buyer,CaveListing listing){
        if(listing.Price<=0||!Caves.TryGetValue(listing.Site,out var c)||Quote(c)!=listing||
            Get(listing.Owner) is not {} seller||!HasKit(seller)||seller.Cave!=c.Site||c.Donated>=0)return "挂单已变更";
        if(buyer==seller)return "本人挂牌";
        if(!HasKit(buyer))return "修士须成年且得闲";
        if(OnMap(buyer)!=Area[c.Site])return "须在洞府所在界";
        if(!OpenShop(buyer))return "修士须成年且得闲";
        if(buyer.Cave>=0)return "已有私人洞府";
        if(buyer.Available<listing.Price)return "可用灵石不足";
        return seller.Stones>int.MaxValue-listing.Price?"卖家暂无法收款":"";
    }
    public bool BuyCave(Actor buyer,CaveListing listing){
        if(CavePurchaseBlock(buyer,listing)!="")return false;
        var c=Caves[listing.Site];
        var seller=Get(listing.Owner)!;
        string item=$"{Place(c.Site)} · {c.Level}级洞府";
        ClearCaveOwner(seller,c);
        Own(buyer,c,$"在交易行以{listing.Price}枚灵石向{seller.Name}购得{c.Level}级洞府",seller.Id,
            "这笔灵石花下去，往后总算有一处自己的洞府。");
        BookSale(seller,buyer,listing.Price,item,CaveTradeCode);
        LifeEvent(seller,Deed.Market,$"通过交易行将{item}售给{buyer.Name}，得{listing.Price}枚灵石",
            "旧洞府已经易主，该好好安排手里这笔灵石了。",buyer.Id,chronicle:true);
        RefreshOffers(seller);RefreshOffers(buyer);
        return true;
    }
    bool HasCaveListings(int map)=>listedCaves.TryGetValue(map,out var sites)&&sites.Count>0;
    bool SeekCave(Actor p){
        if(IsPossessed(p)||!OpenShop(p)||p.Available<=0||
            !listedCaves.TryGetValue(OnMap(p),out var sites)||sites.Count==0)return false;
        Cave? best=null;
        double bestValue=0;
        foreach(int site in sites){
            var cave=Caves[site];
            int rebuild=cave.Level*(cave.Level+1)*50;
            if(cave.Ask>Math.Min(p.Available,rebuild))continue;
            double value=cave.Efficiency*Aura(site)/(cave.Ask*(1+Distance(p.Site,site)*.08));
            if(value<=bestValue||CavePurchaseBlock(p,Quote(cave))!=""||Next(p,site)<0)continue;
            best=cave;bestValue=value;
        }
        return best!=null&&BuyCave(p,Quote(best));
    }
}
