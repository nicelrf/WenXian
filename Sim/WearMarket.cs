using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class Wearable {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int ListedBy,Ask;
    internal void ClearListing(){ListedBy=Ask=0;}
}

public sealed partial class World {
    public const int GarmentTradeCode=CaveTradeCode+1;
    public readonly record struct WearListing(long Item,int Owner,int Pattern,int Grade,int Durability,int Price);

    static WearListing WearQuote(Actor p,Wearable w)=>new(w.Id,p.Id,w.Key,w.Grade,w.Durability,w.Ask);
    static bool Garment(Wearable item)=>item.Info.Slot!=BodySlot.Weapon&&!item.Info.Myth;
    bool SaleReady(Actor seller,Wearable item)=>item.ListedBy==seller.Id&&item.Ask>0&&
        Garment(item)&&!item.Equipped&&!item.Broken&&CanList(seller);

    public string SetWearListing(Actor owner,Wearable item,int price){
        if(Get(owner.Id)!=owner||owner.Bag.AttireItems?.Contains(item)!=true||!Garment(item))
            return "须是本人持有的常规衣冠装备";
        if(price==0){item.ClearListing();return "";}
        if(price<0)return "售价不可低于零";
        if(item.Equipped||item.Broken)return "仅可挂出已卸下且完好的装备";
        if(!HasKit(owner)||!OpenShop(owner)||WearActivityBlock(owner)!="")return "须成年、停步并得闲";
        if(owner.Withhold)return "请先在交易行恢复寄售";
        item.ListedBy=owner.Id;item.Ask=price;
        return "";
    }
    public void ReadWearMarket(Actor viewer,List<WearListing> listings){
        listings.Clear();
        if(MarketOf(viewer)<0)return;
        ReadWearMarket(viewer.Site,listings);
    }
    public void ReadWearMarket(int site,List<WearListing> listings){
        listings.Clear();
        foreach(var seller in People){
            if(seller.Bag.AttireItems is not {} bag||site!=AllMarkets&&(!ValidSite(site)||MarketOf(seller)!=Area[site]))continue;
            foreach(var item in bag)if(SaleReady(seller,item))listings.Add(WearQuote(seller,item));
        }
        listings.Sort(static (a,b)=>a.Item.CompareTo(b.Item));
    }
    public string WearPurchaseBlock(Actor buyer,WearListing listing){
        if(Get(listing.Owner) is not {} seller||
            seller.Bag.AttireItems?.Find(w=>w.Id==listing.Item) is not {} item||
            !SaleReady(seller,item)||WearQuote(seller,item)!=listing)return "挂单已变更";
        if(buyer==seller)return "本人寄售";
        if(MarketOf(seller)!=MarketOf(buyer))return "须在同一小世界";
        if(Get(buyer.Id)!=buyer||!HasKit(buyer)||!OpenShop(buyer)||WearActivityBlock(buyer)!="")return "须成年且得闲";
        if(buyer.Shop.LastPurchase==Tick)return "本刻已买";
        if(!Armory.Allows(buyer,item.Info)||buyer.Rank<item.Info.Rank)return "境界不合";
        long budget=IsPossessed(buyer)?buyer.Available:Appraise(buyer).FundsForGoods();
        if(listing.Price>budget)return "可用灵石不足";
        return seller.Stones>int.MaxValue-listing.Price?"卖家暂无法收款":"";
    }
    public bool BuyWearListing(Actor buyer,WearListing listing){
        if(WearPurchaseBlock(buyer,listing)!="")return false;
        var seller=Get(listing.Owner)!;
        var item=seller.Bag.AttireItems!.Find(w=>w.Id==listing.Item)!;
        seller.Bag.AttireItems.Remove(item);item.ClearListing();
        (buyer.Bag.AttireItems??=[]).Add(item);
        if(!buyer.ManualWear&&!IsPossessed(buyer))ConsiderPiece(buyer,item);
        SettleSale(seller,buyer,listing.Price,item.Info.Name,GarmentTradeCode,item.Info.Rank>=3);
        return true;
    }
}
