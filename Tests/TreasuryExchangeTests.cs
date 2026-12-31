namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckTreasuryExchange(Rules rules,Action<bool,string> check){
        var config=new Dictionary<string,double>(rules.Default){
            ["visitors"]=0,["insight"]=0,["sectChance"]=0,["artisanRate"]=0,["shopChance"]=0,
            ["robeShare"]=0,["craftMonths"]=1,["copyTurns"]=0,["craftBase"]=100,["buildMonths"]=1
        };
        World New()=>new(418,0,rules,config);
        World Load(World w)=>Storage.Decode(Storage.Encode(w),rules);
        Actor Add(World w,bool woman=false,int offset=0){
            var p=w.SpawnOnLand(offset,new BirthPlan{Roots=31,Woman=woman});
            p.Bag.Papers.Clear();p.Until=10*Year;p.Stones=100_000;
            w.RefreshOffers(p);return p;
        }
        var w=New();var vendor=Add(w);var customer=Add(w);
        w.SeedHistoricalArt(vendor);
        var items=w.Catalogue().Values.ToArray();
        {
            var shelf=New();var owner=Add(shelf);
            shelf.SetOffer(PillKey,new(12,8));shelf.SetOffer(BoatKey,new(6,5,false));
            check(!shelf.SetShelfClosed("秘籍",true)&&!shelf.SetShelfClosed("未定义",true)&&
                items.Where(t=>!t.GiftOnly).Select(t=>t.Category).ToHashSet().SetEquals(TreasuryCategories),"销售类别覆盖全货架，排除仅可赐予的秘籍");
            foreach(string category in TreasuryCategories){
                check(shelf.SetShelfClosed(category,true)&&shelf.Catalogue().Values.Where(t=>t.Category==category).All(t=>
                    !shelf.OfferFor(t).Available(1)&&!shelf.BuyTreasure(owner,t.Key)&&!shelf.BuyForBag(owner,t.Key)),
                    "停售后各购买渠道生效 "+category);
            }
            shelf.SeedHistoricalArt(owner);
            check(!shelf.BuyPills(owner)&&!shelf.BuyRobe(owner,1,0)&&shelf.PillOffer==new Offer(12,8,false)&&
                shelf.Catalogue().Values.All(t=>!shelf.OfferFor(t).Available(1))&&shelf.Sales.Count==0&&
                shelf.GiftLimit(owner,PillKey)==0&&!shelf.GiveTreasure(owner,PillKey)&&shelf.GiveTreasure(owner,SupplyKey(0)),
                "停售覆盖新领悟功法、衣橱和丹药，仍能天赐材料，不能天赐筑基丹");
            var copy=Load(shelf);
            check(copy.ClosedShelves.SetEquals(TreasuryCategories)&&Storage.Hash(copy)==Storage.Hash(shelf),"品类停售读档一致");
            copy.Advance(Month);shelf.Advance(Month);
            check(Storage.Hash(copy)==Storage.Hash(shelf),"品类停售读档续推一致");
            copy.SetTreasuryClosed(true);
            copy.SetShelfClosed("丹药",false);copy.SetShelfClosed("飞行法器",false);
            check(!copy.PillOffer.Listed,"整阁关闭优先于品类开关");
            copy.SetTreasuryClosed(false);
            check(copy.PillOffer==new Offer(12,8)&&copy.OfferFor(copy.Catalogue()[BoatKey])==new Offer(6,5,false)&&
                !copy.OfferFor(copy.Catalogue()[SupplyKey(0)]).Listed&&copy.BuyForBag(copy.Get(owner.Id)!,PillKey)&&
                copy.PillOffer.Remaining==7,"重开品类保留单品下架、价格和限量，其余品类仍停售");
        }
        w.SetOffer(PillKey,new(12,8));w.SetOffer(BoatKey,new(1,9,false));w.SetOffer(SupplyKey(0),new(0,4));
        w.SetTreasuryClosed(true);
        var before=Storage.Hash(w);
        check(items.All(t=>!w.OfferFor(t).Available(1)&&!w.BuyTreasure(customer,t.Key)&&!w.BuyForBag(customer,t.Key))&&
            !w.BuyPills(customer)&&!w.BuyRobe(customer,1,0)&&Storage.Hash(w)==before,"闭阁后所有代购、入袋、购丹和衣橱直购均不扣款");
        var restored=Load(w);
        check(restored.TreasuryClosed&&Storage.Hash(restored)==before&&restored.PillOffer==new Offer(12,8,false),
            "闭阁状态和独立货架设置随世界保存");
        restored.SetTreasuryClosed(false);
        check(restored.PillOffer==new Offer(12,8)&&restored.OfferFor(restored.Catalogue()[BoatKey])==new Offer(1,9,false)&&
            restored.BuyForBag(restored.Get(customer.Id)!,PillKey)&&restored.PillOffer.Remaining==7,"重开只恢复原有供应，单品下架、余量和定价不变");
        check(w.StockTestPills(customer,w.PillCount(customer))&&w.UsePills(customer)&&customer.Refining&&w.Sales.Count==0,
            "闭阁仍可炼化随身丹药");
        w.Advance(Year);var next=Load(w);w.Advance(Month+1);next.Advance(Month+1);
        check(w.TreasuryClosed&&w.Sales.Count==0&&Storage.Hash(w)==Storage.Hash(next),"闭阁读档续推一致");

        // Each case posts and settles one entry in isolation. Use the normal buyer
        // controls for off-plan items and qualified readers for the seven manuals.
        List<PublicQuote> board=[];List<RobeListing> robes=[];
        foreach(var item in items){
            w=New();vendor=Add(w);customer=Add(w,offset:1);
            vendor.Bag.Gear.Clear(); // Do not list the starter needle when equipping a new weapon.
            vendor.Stones=0;vendor.Type=14;
            vendor.Values=[50,50,0,100,0,100,50,50];
            w.SeedHistoricalArt(vendor);
            w.SetTreasuryClosed(true);
            string key=item.Key;
            int robe=RobeNumber(key);
            if(robe!=0){
                while(w.OutfitOf(customer).Body!=w.OutfitOf(vendor).Body)customer=Add(w,offset:1);
            }else if(SecretKey(key,out var art)){
                var path=art switch{
                    SecretArt.Swords or SecretArt.Giant=>Discipline.Body,SecretArt.WolfGod=>Discipline.Spirit,
                    SecretArt.Marsh or SecretArt.Waves=>Discipline.Spell,_=>Discipline.None};
                if(path!=Discipline.None){w.PlanPath(customer,path);w.Promote(customer,true);}
                if(art==SecretArt.Waves)w.Promote(customer,true);
                if(art==SecretArt.Lovers){
                    var partner=Add(w,true,1);customer.PreviouslyMet(partner);
                    if(w.EditTie(customer,partner,DivineTie.Pair)!="")throw new Exception("道侣未结成");
                }
            }else if(!w.Possess(customer))throw new Exception("未能接管买家");
            int n=robe!=0?1:w.ScrollLaw(key)!=null?Law.CopyLimit:40;
            if(!(key==PillKey?w.StockTestPills(vendor,n):w.GiveTreasure(vendor,key,n)))throw new Exception("未能备货 "+key);
            long got=TreasureHeld(customer,key),held=TreasureHeld(vendor,key);
            int cash=customer.Stones,price;
            bool traded;
            if(robe!=0){
                if(!w.WearRobe(vendor,0)||w.SetRobeListing(vendor,robe,9)!="")throw new Exception("霓裳未挂牌 "+key);
                w.ReadRobeMarket(AllMarkets,robes);
                var q=robes.Single();price=q.Price;traded=w.BuyRobeListing(customer,q);
            }else{
                w.ReadExchange(null,false,board);
                if(board.Count!=1||vendor.Site==customer.Site||w.Area[board[0].Site]!=w.MarketOf(customer))throw new Exception("未找到唯一公开挂单 "+key);
                var posted=board.Single().Item;
                w.ReadExchange(customer,true,board);
                var q=board.Single().Item;price=q.Price;
                if(!q.Wanted||q.Product!=posted.Product||q.Price!=posted.Price||q.Total<=0||q.Mine!=0)
                    throw new Exception("不可成交 "+key+" "+q.Blocked);
                traded=w.BuyPosted(customer,q.Product,price);
            }
            check(traded&&price>0&&TreasureHeld(customer,key)==got+1&&TreasureHeld(vendor,key)==held-1&&
                vendor.Stones==price&&customer.Stones==cash-price&&vendor.Shop.Revenue==price&&customer.Shop.Spent==price&&
                w.Sales.Count==0&&w.Trades.Sales==1,"闭阁实物成交 "+key+" "+item.Name);
        }
        Console.WriteLine($"Catalogue sold: {items.Length} | "+string.Join(" ",items.GroupBy(t=>t.Category).Select(g=>g.Key+"="+g.Count())));

        for(int i=0;i<Exchange.SupplyCount;i++){
            w=New();vendor=Add(w);customer=Add(w);w.SetTreasuryClosed(true);
            w.SetVocation(customer,i<2?Vocation.Forge:Vocation.Scribe);
            Supply(customer.Bag,i)=0;
            w.GiveTreasure(vendor,SupplyKey(i),1);
            int code=Exchange.FirstSupply+i;
            w.ReadExchange(customer,true,board);
            var line=board.Single().Item;
            var snapshot=w.MarketAt(vendor.Site);
            check(line.IsSupply&&line.Name==SupplyNames[i]&&line.Total==1&&snapshot.Supplies[i]==1&&
                snapshot.Quote(code,1)==line.Price&&!w.BuyPosted(customer,line.Product,line.Price+1)&&
                !w.BuyPosted(vendor,line.Product,line.Price),"实物报价、拒绝旧价与自买 "+line.Name);
            restored=Load(w);
            check(Storage.Hash(w)==Storage.Hash(restored)&&restored.SeekGoods(restored.Get(customer.Id)!,code)&&
                restored.Trades.Count[FirstSupplyTrade+i]==1&&Supply(restored.Get(customer.Id)!.Bag,i)==1&&
                restored.Get(vendor.Id)!.Asks==null&&restored.Sales.Count==0&&Storage.Hash(restored)==Storage.Hash(Load(restored)),
                "挂单读回、按职业补货、售罄撤单和当刻再存 "+line.Name);
            w.SetConsignment(vendor,false);
            check(!w.BuyPosted(customer,line.Product,line.Price)&&w.MarketAt(vendor.Site).Supplies[i]==0,"停寄立即撤单 "+line.Name);
            w.SetConsignment(vendor,true);Supply(vendor.Bag,i)--;
            check(!w.BuyPosted(customer,line.Product,line.Price)&&w.Trades.Sales==0&&vendor.Asks==null,"成交前复核卖方留料 "+line.Name);
        }
        w=New();vendor=Add(w);customer=Add(w,offset:1);w.SetTreasuryClosed(true);
        customer.Shop.Known|=1UL<<(int)Design.Shield;
        customer.Bag.Ore=1;w.Commission(customer,Design.Shield);
        w.SetOffer(SupplyKey(0),new(0,10));
        w.Advance(Month);
        check(w.Sales.Count==0&&customer.Bag.Ore==1&&customer.Shop.Forge.Batch==null,"闭阁不从免费货架补料");
        w.GiveTreasure(vendor,SupplyKey(0),1);w.Advance(3*Month);
        check(w.Trades.Count[FirstSupplyTrade]==1&&w.Sales.Count==0&&customer.Shop.Forge.Made==1,
            "自然推演从本界异地购入余料并开工，闭阁期间不动宝阁库存");

        w=New();vendor=Add(w);customer=Add(w);w.SetTreasuryClosed(true);
        w.GiveTreasure(vendor,SupplyKey(0),1);
        w.ReadExchange(customer,true,board);
        var ore=board.Single().Item;
        w.Apply(rules,new(w.Config){["orePrice"]=10});
        w.ReadExchange(customer,true,board);
        var higher=board.Single().Item;
        check(higher.Price==15&&!w.BuyPosted(customer,ore.Product,ore.Price)&&customer.Stones==100_000,
            "材料基价修改后旧报价失效");
        customer.Bag.Ore=1L<<50;w.SetConsignment(customer,false);
        w.ReadExchange(customer,true,board);
        check(board.Single().Item.Blocked=="已满"&&!w.BuyPosted(customer,higher.Product,higher.Price)&&vendor.Bag.Ore==3,
            "材料已满不收款不交货");
        customer.Bag.Ore=2;w.SetConsignment(customer,true);
        check(w.BuyPosted(customer,higher.Product,higher.Price)&&vendor.Bag.Ore==2&&customer.Bag.Ore==3&&
            !w.BuyPosted(vendor,higher.Product,higher.Price),"刚买的余料当刻不能转卖");
        restored=Load(w);
        check(!restored.BuyPosted(restored.Get(vendor.Id)!,higher.Product,higher.Price),"存读不清除当刻限制");
        restored.Advance(1);
        check(restored.BuyPosted(restored.Get(vendor.Id)!,higher.Product,higher.Price),"下一刻可正常买入余料");

        w=New();vendor=Add(w);w.Promote(vendor,true);
        check(w.FoundSect(vendor),"卖家在可建宗的地块开宗");
        // A new court already has its store. Check deposits before the owner leaves to build.
        var sect=w.Leads(vendor)!;
        w.SetTreasuryClosed(true);
        check(w.GiveTreasure(vendor,SupplyKey(0),7),"入库前赐给宗主七份玄铁");
        check(w.MarketAt(vendor.Site).Supplies[0]==7,"宗主入库前在本界挂售七份玄铁");
        check(w.MoveMaterial(sect,vendor,0,true,7),"宗主将七份玄铁存入公库");
        check(w.MarketAt(vendor.Site).Supplies[0]==0&&
            vendor.Asks?.Any(l=>Exchange.IsSupply(l.Product/32))!=true&&Storage.Hash(Load(w))==Storage.Hash(w),
            "存入公库立即撤单，读回没有虚挂库存");
        check(w.MoveMaterial(sect,vendor,0,false,7)&&w.MarketAt(vendor.Site).Supplies[0]==7&&
            w.SetVocation(vendor,Vocation.Forge)&&w.MarketAt(vendor.Site).Supplies[0]==4,"领出后按职业重新核定余料");
        sect.Stones=100_000;
        var order=new CraftBatch{Recipe=Design.Needle};
        check(w.SupplyOrder(sect,vendor,order,true).Contains("宝阁已关闭")&&sect.Stones==100_000&&
            sect.Orders.Count==0&&w.Sales.Count==0,"闭阁也阻止宗门自动补料");
        w.SetTreasuryClosed(false);
        check(w.SupplyOrder(sect,vendor,order,true)==""&&sect.Stones==99_997&&w.Sales[SupplyKey(0)]==2&&
            w.Sales[SupplyKey(1)]==1,"重新开启后宗门可照常按缺口备料");
    }
}
