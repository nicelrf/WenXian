namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckWorldExchange(Rules rules,Action<bool,string> check){
        const int seed=207;
        World New()=>new(seed,0,rules,new(rules.Default){
            ["risk"]=0,["visitors"]=0,["wildsVisit"]=0,["artisanRate"]=0,["shopChance"]=0,["sectChance"]=0,
            ["insight"]=0,["copyTurns"]=0,["craftMonths"]=1,["natureWeight"]=0
        },[Region.Generate(seed,0,96,96),Region.Generate(seed,1,96,96)],greatWild:true);
        World Load(World sim)=>Storage.Decode(Storage.Encode(sim),rules);
        var w=New();
        var land=w.Maps[0];
        int gate=w.HumanMountainGates.First(g=>w.Area[g]==0);
        int coast=w.Cell(gate);
        int island=Enumerable.Range(0,land.Cells.Length).Where(k=>land.OpenGround(k)&&!land.Connected(k,coast)&&w.RestingGround(null,0,k))
            .OrderByDescending(land.LandSize).First();
        Actor Add(int cell,int map=0){
            var p=w.SpawnAt(map,cell,new BirthPlan{Roots=1,Goal=0,Type=14});
            p.Bag.Papers.Clear();p.Until=20*Year;p.Stones=0;
            p.Values=[50,50,0,100,0,100,50,50];
            w.RefreshOffers(p);return p;
        }
        var seller=Add(island);var buyer=Add(coast);
        var other=Add(w.Maps[1].FindLand(100),1);
        buyer.Stones=other.Stones=1000;
        w.SetTreasuryClosed(true);
        seller.Bag.Ore=12;buyer.Bag.Ore=0;
        w.SetVocation(buyer,Vocation.Forge);w.RefreshOffers(seller);
        int ore=Exchange.FirstSupply;
        List<PublicQuote> rows=[];
        string hash=Storage.Hash(w);
        w.ReadExchange(null,false,rows);
        var q=rows.Single(x=>x.Item.Product/32==ore);
        w.ReadExchange(buyer,true,rows);
        Console.WriteLine($"seed={seed}, coast={coast}, island={island}, main={land.LandSize(coast)}, other={land.LandSize(island)}, offer={rows.Single(r=>r.Item.Product==q.Item.Product).Item}");
        check(!w.SameLand(seller.Site,buyer.Site)&&w.MarketOf(buyer)==w.MarketOf(seller)&&
            rows.Single(r=>r.Item.Product==q.Item.Product).Item is {Wanted:true,Total:10}&&
            w.PostedSource(buyer.Site,q.Item.Product,buyer)==seller.Name&&Storage.Hash(w)==hash,
            "96×96 山野同界隔海可见同一份行囊余料，查看行情不改动世界");
        w.ReadExchange(other,false,rows);
        check(rows.Single(x=>x.Item.Product==q.Item.Product).Item.Blocked=="异界"&&
            !w.BuyPosted(other,q.Item.Product,q.Item.Price)&&w.MarketAt(other.Site).Supplies[0]==0&&
            !w.BuyPosted(buyer,q.Item.Product,q.Item.Price+1)&&Storage.Hash(w)==hash,
            "各界可旁观报价，换界和旧价均不能扣款");
        var again=Load(w);
        check(w.SeekGoods(buyer,ore)&&again.SeekGoods(again.Get(buyer.Id)!,ore)&&Storage.Hash(w)==Storage.Hash(again)&&
            buyer.Bag.Ore==1&&seller.Bag.Ore==11&&seller.Stones==q.Item.Price&&buyer.Stones==1000-q.Item.Price&&
            buyer.Site==gate&&w.Cell(seller.Site)==island&&w.Sales.Count==0&&!w.SeekGoods(buyer,ore),
            "有需求且付得起的异岛百工按实价补料，无跑腿、无宝阁补贴、存读后单次交割");

        w=New();seller=Add(island);buyer=Add(coast);other=Add(w.Maps[1].FindLand(100),1);
        buyer.Stones=other.Stones=1500;
        var crown=Armory.Get(0,BodySlot.Crown,Affinity.Defense);
        check(w.AcquireWear(seller,crown,true),"备一件可寄售的常规衣冠");
        var piece=seller.Wearing(BodySlot.Crown)!;
        check(w.ChangeWear(seller,piece)&&w.SetWearListing(seller,piece,42)=="","衣冠卸下后标价");
        List<WearListing> clothes=[];
        w.ReadWearMarket(buyer,clothes);
        var coat=clothes.Single();
        check(!w.BuyWearListing(other,coat)&&!w.BuyWearListing(buyer,coat with{Price=1})&&
            w.BuyWearListing(buyer,coat)&&!w.BuyWearListing(buyer,coat)&&
            buyer.Bag.AttireItems!.Contains(piece)&&!seller.Bag.AttireItems!.Contains(piece)&&
            buyer.Stones==1458&&seller.Stones==42&&Storage.Hash(w)==Storage.Hash(Load(w)),
            "同界异岛交割衣冠原件，异界、篡价和重复成交均被拒");
        w=New();seller=Add(island);buyer=Add(coast);other=Add(w.Maps[1].FindLand(100),1);
        buyer.Stones=other.Stones=1500;
        var array=w.WriteArray(seller,4);
        w.ReadExchange(buyer,true,rows);
        check(rows.Any(r=>r.Item.Product==array.ProductId)&&!w.BuyPosted(other,array.ProductId,array.Price)&&
            w.BuyPosted(buyer,array.ProductId,array.Price)&&buyer.Bag.Arrays!.Contains(array)&&
            seller.Shop.Revenue==array.Price&&buyer.Shop.Spent==array.Price&&!w.BuyPosted(buyer,array.ProductId,array.Price)&&
            Storage.Hash(w)==Storage.Hash(Load(w)),"同界跨岛交割阵法书原件，异界不得买入且账目存读一致");
        foreach(bool boat in new[]{false,true}){
            w=New();seller=Add(coast);buyer=Add(island);
            seller.PreferBoat=!boat;w.Promote(seller,true);w.Promote(seller,true);
            if(boat)w.GiveBoat(seller);else w.GiveSword(seller);
            int serial=boat?seller.Boat:seller.Sword;
            int ask=w.FlightMarketPrice(buyer,boat);
            check(ask>0&&w.FlightMarketPrice(seller,boat)<0,"渡海筹资按真实寄售询价、排除自卖 "+WayName(boat?Way.Boat:Way.Sword));
            buyer.CrossingGoal=new(0,island,coast,boat,ask,Month);
            buyer.Stones=ask-1;
            check(!w.BuyFlightForTravel(buyer,boat,ask)&&seller.Stones==0,"渡海购买缺一枚也不能赊账");
            buyer.Stones=ask;
            check(!w.BuyFlightForTravel(buyer,boat,ask-1)&&w.BuyFlightForTravel(buyer,boat,ask)&&
                buyer.Stones==0&&seller.Stones==ask&&(boat?buyer.Boat:buyer.Sword)==serial&&
                (boat?seller.Boat:seller.Sword)==0&&!w.Appraise(buyer).Flight(boat).Selling&&
                w.FlightMarketPrice(seller,boat)<0&&Storage.Hash(w)==Storage.Hash(Load(w)),
                "渡海储蓄按实价支付，保留法器编号与自用意愿，拒绝过时报价");
        }
        w=New();seller=Add(coast);buyer=Add(island);
        seller.Bag.Ore=12;w.RefreshOffers(seller);
        int mountain=w.MountainGates[0];
        check(w.Go(seller,mountain,"经界门入山")&&seller.CrossingId!=0&&seller.TradingAt<0&&seller.Asks==null&&
            w.MarketAt(buyer.Site).Supplies[0]==0,"进入界门即撤人界寄售");
        again=Load(w);w.Advance(1);again.Advance(1);
        check(w.MarketOf(seller)==w.GreatWildMap&&w.MarketAt(buyer.Site).Supplies[0]==0&&
            w.MarketAt(seller.Site).Supplies[0]==10&&Storage.Hash(w)==Storage.Hash(again),
            "山界与人界货架隔离，过门途中存读续推一致");
    }
}
