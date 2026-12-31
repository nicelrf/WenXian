namespace WenXian.Sim;

public sealed partial class World {
    bool TradeGoods(Actor seller,Actor buyer,Exchange prices,int exact,bool travel=false){
        if(seller==buyer||seller.TradingAt!=MarketOf(buyer)||!OpenShop(buyer)||!HasKit(buyer)||
            buyer.Shop.LastPurchase==Tick)return false;
        int code=exact/32;
        if(DirectOrder(code))return TradePersonal(seller,buyer,prices,exact,true);
        if(buyer.Available<=0)return false;
        var demand=Appraise(buyer);
        // A posted order from the controlled owner replaces the AI's wish list.
        // Seller eligibility, quantity, posting price and reserved funds still apply.
        bool manual=IsPossessed(buyer)||travel&&code is Exchange.Sword or Exchange.Boat;
        int coins=Math.Min(int.MaxValue-seller.Stones,manual?buyer.Available:demand.FundsForGoods());
        if(coins<=0)return false;
        if(IsManualCode(code))return TradeManual(seller,buyer,prices,ManualArt(code),coins);
        if(Exchange.IsSupply(code)){
            int i=code-Exchange.FirstSupply;
            int price=prices.Quote(code,I(supplyPrices[i]));
            if(price>coins||!SupplyStock(seller,i).Selling||Supply(buyer.Bag,i)>=1L<<50)return false;
            Supply(seller.Bag,i)--;Supply(buyer.Bag,i)++;AuditSupply(i,1,"交易");
            SettleSale(seller,buyer,price,SupplyNames[i],code);
            return true;
        }
        if(TradeDrug(seller,buyer,prices,exact,coins,manual))return true;
        var stock=seller.Bag;var want=buyer.Bag;
        var appraisal=Appraise(seller);
        if(exact/32 is >=Exchange.FirstWeapon and <Exchange.Pill&&stock.AttireItems!=null){
            foreach(var item in stock.AttireItems){
                var info=item.Info;
                if(!SellWeapon(seller,item)||!manual&&!WantsWeapon(buyer,info,item))continue;
                if(Armory.MarketCode(info)!=code)continue;
                int price=prices.Quote(code,WearPrice(info));
                if(price>coins)continue;
                stock.AttireItems.Remove(item);(want.AttireItems??=[]).Add(item);
                item.SaleLimit=item.SaleLimit==0?price:Math.Min(item.SaleLimit,price);
                if(!manual)ConsiderPiece(buyer,item);
                SettleSale(seller,buyer,price,info.Name+"（编号 "+item.Id+"）",code,info.Rank>=3);return true;
            }
        }
        if(Formula.IsGear(exact/32))foreach(var g in stock.Gear){
            if(Product((int)g.Kind,g.Tier,g.Quality)!=exact)continue;
            if(g.Equipped||!appraisal.Equipment(g).Selling)continue;
            if(!manual&&(!Fits(buyer,g.Info)||(buyer.Shop.Pinned&(1<<(int)g.Info.Slot))!=0||
                want.Worn(g.Info.Slot) is {} old&&RelativeWorth(buyer,old.Kind,old.Tier,old.Quality)>=RelativeWorth(buyer,g.Kind,g.Tier,g.Quality)))continue;
            int price=prices.Quote((int)g.Kind,Exchange.GearPrice(g.Kind,g.Tier,g.Quality));
            if(price>coins)continue;
            stock.Gear.Remove(g);want.Gear.Add(g);if(!manual)FitBest(buyer,g);
            SettleSale(seller,buyer,price,g.Title,(int)g.Kind,g.Tier>=3||g.Info.Law!=null);return true;
        }
        if((manual||buyer.Shop.Job!=Vocation.None)&&exact/32>=Formula.All.Length&&exact/32<Exchange.Sword){
            int i=exact/32-Formula.All.Length;
            if(stock.Drawings[i]>0&&want.Drawings[i]!=long.MaxValue&&appraisal.Drawing((Design)i,stock.Drawings[i]).Selling&&
                (manual||!buyer.Shop.Knows((Design)i)&&Formula.All[i].Job==buyer.Shop.Job&&
                    demand.Drawing((Design)i,want.Drawings[i]+1).Kept>want.Drawings[i])){
                int price=prices.Quote(Exchange.Plan((Design)i),2);
                if(price<=coins){
                    stock.Drawings[i]--;want.Drawings[i]++;
                    SettleSale(seller,buyer,price,Formula.PlanNames[i],Exchange.Plan((Design)i));return true;
                }
            }
        }
        if(exact/32>=(int)Design.Fire&&exact/32<Formula.All.Length)foreach(var s in stock.Papers){
            if(Product((int)s.Kind,s.Tier,s.Quality)!=exact)continue;
            int price=prices.Quote((int)s.Kind,Exchange.BasePrice(s.Tier,s.Quality,0,true));
            if(price>coins||!appraisal.Paper(s).Selling||!manual&&!demand.WantsPaper(s.Kind,s.Tier,s.Quality))continue;
            stock.UsePaper(s);want.AddPaper(s.Kind,s.Tier,s.Quality);
            SettleSale(seller,buyer,price,s.Title,(int)s.Kind);return true;
        }
        if(seller.Sword==0&&seller.Boat==0&&stock.Swords.Count==0&&stock.Boats.Count==0)return false;
        for(int i=0;i<2;i++){
            bool boat=i==1;
            if(Product(boat?Exchange.Boat:Exchange.Sword)!=exact)continue;
            bool spare=(boat?buyer.Boat:buyer.Sword)>0;
            if(spare&&!manual||!appraisal.Flight(boat).Selling)continue;
            int price=prices.Quote(boat?Exchange.Boat:Exchange.Sword,100);
            if(price>coins||!manual&&!demand.WantsFlight(boat))continue;
            var extra=boat?stock.Boats:stock.Swords;
            int id;
            if(extra.Count>0){id=extra[^1];extra.RemoveAt(extra.Count-1);}
            else if(boat){id=seller.Boat;seller.Boat=0;}
            else{id=seller.Sword;seller.Sword=0;}
            if(spare)(boat?want.Boats:want.Swords).Add(id);
            else if(boat)buyer.Boat=id;else buyer.Sword=id;
            SettleSale(seller,buyer,price,boat?"渡云舟":"青锋剑",boat?Exchange.Boat:Exchange.Sword);return true;
        }
        return false;
    }
    bool TradeManual(Actor seller,Actor buyer,Exchange prices,SecretArt art,int coins){
        int price=prices.ManualQuote(art,I("scrollPrice"));
        if(price>coins||Locked(seller,FirstCopy)||!TransferManual(seller,buyer,art))return false;
        SettleSale(seller,buyer,price,"《"+BookOf(art).Name+"》卷册",FirstCopy,true);
        return true;
    }
    (ShopEntry Sold,ShopEntry Bought) BookSale(Actor seller,Actor buyer,int price,string item,int code){
        CountTrade(seller,buyer,price,item,code);
        buyer.Stones-=price;seller.Stones+=price;
        seller.Shop.Sales++;seller.Shop.Revenue+=price;
        EncourageGoal(seller,Aspiration.Trade,"多年以货易财，经营渐成",8);
        buyer.Shop.Bought++;buyer.Shop.Spent+=price;
        var sold=new ShopEntry(Tick,buyer.Name,item,price);
        var bought=new ShopEntry(Tick,seller.Name,item,-price);
        seller.Shop.Note(sold);buyer.Shop.Note(bought);
        return (sold,bought);
    }
    void SettleSale(Actor seller,Actor buyer,int price,string item,int code,bool important=false){
        var (sold,bought)=BookSale(seller,buyer,price,item,code);
        if(code!=GarmentTradeCode)RememberPurchase(buyer,code);
        buyer.Shop.LastPurchase=Tick;
        ShowMoment(Gesture.Trade,seller,buyer);
        if(important){
            LifeEvent(seller,Deed.Market,sold.Text,$"{item}已经交给{buyer.Name}，这笔买卖结清了。",buyer.Id);
            LifeEvent(buyer,Deed.Market,bought.Text,$"已从{seller.Name}手里买到{item}，得好好用在正处。",seller.Id);
        }else{
            if(seller.Shop.Sales==1||IsPossessed(seller))FactOf(seller,Deed.Market,sold.Text,buyer.Id);
            if(buyer.Shop.Bought==1||IsPossessed(buyer))FactOf(buyer,Deed.Market,bought.Text,seller.Id);
        }
        Windfall(seller,price,"售予"+buyer.Name+item,buyer.Id);
        RefreshOffers(seller);RefreshOffers(buyer);
    }
}
