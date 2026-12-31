using WenXian.Sim;
using static WenXian.Sim.World;

static class WardrobeTests {
    public static void Run(Rules schema,Action<bool,string> check){
        World Fresh(int enthusiasm=0)=>new(418,0,schema,new(schema.Default){
            ["robeShare"]=enthusiasm,["visitors"]=0,["shopChance"]=0,["sectChance"]=0,
            ["pillPrice"]=10,["insight"]=0,["artisanRate"]=0
        });
        World Round(World w)=>Storage.Decode(Storage.Encode(w),schema);
        void Reject(Action act,string message){
            try{act();throw new Exception(message);}catch(InvalidDataException){check(true,message);}
        }
        Reject(()=>schema.Validate(new(schema.Default){["robePrice"]=0}),"invalid dress price rejected");
        Reject(()=>schema.Validate(new(schema.Default){["robeShare"]=101}),"invalid dress percentage rejected");
        {
            var shop=Fresh();var seller=shop.SpawnOnLand();var away=shop.SpawnOnLand(1);
            var buyer=shop.SpawnOnLand(1);
            while(shop.OutfitOf(buyer).Body!=shop.OutfitOf(seller).Body)buyer=shop.SpawnOnLand(1);
            seller.Stones=0;buyer.Stones=400;away.Stones=400;
            const int n=12;
            string key=RobeKey(n);
            shop.SetOffer(key,new Offer(111,1));
            shop.SetTreasuryClosed(true);
            check(shop.Catalogue().Values.Count(t=>t.Category=="霓裳")==100&&shop.GiveRobe(seller,n,3)&&
                seller.RobeDye==3&&seller.Stones==0&&seller.History[^1].Tag==FactTag.HeavenGrant&&shop.Sales.Count==0&&
                shop.Offers[key].Remaining==1,"百款入宝阁，闭阁仍能天赐并换色，不动库存和灵石");
            var hash=Storage.Hash(shop);
            check(!shop.GiveRobe(seller,n,4)&&!shop.GiveTreasure(buyer,key,2)&&!shop.GiveRobe(buyer,n,7)&&
                !shop.BuyRobe(buyer,n,0)&&shop.SetRobeListing(seller,n,99)!=""&&Storage.Hash(shop)==hash,
                "重复、批量、无效衣色、闭阁购买和在身寄售均不改动世界");
            check(shop.WearRobe(seller,0)&&shop.SetRobeListing(seller,n,90)=="","换下后寄售");
            List<RobeListing> robes=[];
            shop.ReadRobeMarket(AllMarkets,robes);
            var quote=robes.Single();
            check(shop.RobePurchaseBlock(seller,quote)=="本人寄售"&&seller.Site!=buyer.Site&&shop.RobePurchaseBlock(buyer,quote)==""&&
                shop.SetRobeListing(seller,n,100)==""&&!shop.BuyRobeListing(buyer,quote),"允许同界异地，拒绝自买和改价前报价");
            check(shop.WearRobe(seller,n,2)&&seller.RobeAsks==null&&shop.WearRobe(seller,0)&&
                shop.SetRobeListing(seller,n,120)=="","换穿撤单再上架");
            check(shop.SetConsignment(seller,false),"暂停寄售");shop.ReadRobeMarket(AllMarkets,robes);
            check(robes.Count==0&&shop.SetConsignment(seller,true),"暂停后隐藏，允许恢复");
            hash=Storage.Hash(shop);var back=Round(shop);shop.ReadRobeMarket(buyer.Site,robes);
            check(Storage.Hash(back)==hash&&robes.Single().Price==120,"霓裳标价和归属随当前版本存读");
            quote=robes.Single();
            check(shop.BuyRobeListing(buyer,quote,4)&&!shop.BuyRobeListing(buyer,quote)&&seller.Robes==null&&
                seller.RobeAsks==null&&seller.Stones==120&&buyer.Stones==280&&buyer.WornRobe==n&&buyer.RobeDye==4&&
                shop.Sales.Count==0&&shop.Offers[key].Remaining==1,"闭阁后同界异地交割一次，原主收款，无复制，无宝阁扣货");
            check(back.BuyRobeListing(back.Get(buyer.Id)!,quote,4)&&Storage.Hash(back)==Storage.Hash(shop),"读回后同价成交");
            shop.Advance(Month+1);back.Advance(Month+1);
            check(Storage.Hash(shop)==Storage.Hash(back),"交易后读档跨月续推一致");
            shop.SetTreasuryClosed(false);seller.Stones=111;
            check(shop.BuyRobe(seller,n,1)&&seller.Stones==0&&shop.Sales[key]==1&&shop.Offers[key].Remaining==0&&
                !shop.BuyRobe(away,n,0)&&shop.GiveTreasure(away,key),"宝阁按新价扣库存，售罄后仍可天赐");
        }
        {
            var local=Fresh(100);
            var buyer=local.SpawnOnLand();
            var seller=local.SpawnOnLand(1);
            while(local.OutfitOf(buyer).Body!=local.OutfitOf(seller).Body)seller=local.SpawnOnLand(1);
            var look=Attire.Identity(local.Seed,buyer.BodyIdentity,local.Woman(buyer.Id));
            buyer.Stones=900;seller.Stones=0;
            local.SetTreasuryClosed(true);
            check(local.GiveRobe(seller,look.Favourite,0)&&local.WearRobe(seller,0)&&
                local.SetRobeListing(seller,look.Favourite,199)=="","准备同界异地同款寄售");
            local.ConsiderRobe(buyer);
            check(buyer.WornRobe==look.Favourite&&buyer.RobeDye==look.Dye&&buyer.Stones==701&&
                seller.Stones==199&&seller.Robes==null&&local.Sales.Count==0,"闭阁时修士可自主从本界另一地点买下合身且偏好的款式");
        }
        var w=Fresh();var p=w.SpawnOnLand();var q=w.SpawnOnLand(1);var other=w.SpawnOnLand();
        check(w.RobePrice==399&&w.People.All(a=>w.OutfitOf(a).Series=='S'&&a.Robes==null),"independent origins start plain");
        var dress=w.OutfitOf(p);p.Stones=398;
        var before=Storage.Hash(w);
        check(!w.BuyRobe(p,3,0)&&before==Storage.Hash(w),"short by one stone, no charge or change");
        p.Stones=399;ulong state=w.State;
        check(!w.BuyRobe(p,101,0)&&!w.BuyRobe(p,0,0)&&!w.BuyRobe(p,1,5)&&!w.WearRobe(p,2)&&p.Stones==399,"invalid style, dye and unowned outfit refused");
        check(w.BuyRobe(p,3,2)&&p.Stones==0&&p.OwnsRobe(3)&&w.OutfitOf(p).Fancy&&w.OutfitOf(p).Dye==2,"399 paid from owner only");
        p.Stones=800;
        check(!w.BuyRobe(p,3,1)&&w.WearRobe(p,0)&&w.OutfitOf(p)==dress&&w.WearRobe(p,3,4)&&
            p.Stones==800&&!w.WearRobe(q,3)&&w.State==state,"no double charge, free dyes and private wardrobe, RNG stable");
        check(w.ParentsDress(p,q)==(p.BirthDress,p),"plain parents pass on plain design while wearing luxury");
        var saved=Round(w);check(Storage.Hash(w)==Storage.Hash(saved),"wardrobe save equality");
        saved.Advance(60);w.Advance(60);
        check(Storage.Hash(w)==Storage.Hash(saved),"continued simulation after wardrobe reload");
        var broken=Round(w);broken.Get(p.Id)!.Robes!.Add(3);
        Reject(()=>Round(broken),"duplicate paid style rejected");
        broken=Round(w);broken.Get(p.Id)!.WornRobe=9;
        Reject(()=>Round(broken),"unowned worn style rejected");
        broken=Round(w);broken.Get(p.Id)!.BirthDress=49;
        Reject(()=>Round(broken),"unknown birth outfit rejected");
        w=Fresh();p=w.SpawnOnLand();q=w.SpawnOnLand(1);other=w.SpawnOnLand();
        w.Promote(p,true);w.Promote(q,true);p.Stones=q.Stones=5000;
        check(w.FoundSect(p)&&w.ParentsDress(p,q)==w.ParentsDress(q,p)&&w.ParentsDress(q,p).Code>4,"one parent in a sect, either order");
        var code=w.ParentsDress(p,q);
        check(w.FoundSect(q)&&code==w.ParentsDress(p,q)&&w.ParentsDress(q,p).Parent==q,"different sects follow first carer");
        p.Stones=399;w.BuyRobe(p,5,3);
        check(w.ParentsDress(p,q)==code&&w.WearRobe(p,0)&&w.OutfitOf(p).Series=='M'&&w.WearRobe(p,-1)&&w.OutfitOf(p).Series=='S',"paid garment does not pass down and founder retains birth clothes");
        foreach(int percent in new[]{0,100}){
            w=Fresh(percent);p=w.SpawnOnLand();p.Until=10*Year;p.Stones=798;
            w.Advance(Year);
            check(p.Stones==(percent==0?798:399)&&w.OutfitOf(p).Fancy==(percent>0),"annual wardrobe preference "+percent);
            if(percent==100){
                p.Stones=2000;w.WearRobe(p,0);w.Advance(Year);
                check(p.Stones==2000&&p.Robes!.Count==1&&!w.OutfitOf(p).Fancy,"no second autonomous purchase or forced change");
            }
        }
        w=Fresh(5);
        for(int n=0;n<500;n++){var a=w.SpawnOnLand();a.Stones=900;a.Shop.Next=Year*10;a.Until=10*Year;}
        w.Advance(Year);
        int buyers=w.People.Count(a=>w.OutfitOf(a).Fancy);
        check(w.People.Sum(a=>a.Shop.Revenue)==w.People.Sum(a=>a.Shop.Spent)&&
              w.People.Sum(a=>a.Stones)==500*900-buyers*399,"every private sale balances independently of clothing purchases");
        check(buyers is >5 and <50&&w.People.All(a=>a.Stones==(a.Robes==null?900:501)+a.Shop.Revenue-a.Shop.Spent),$"500 affluent adults, {buyers} voluntary buyers, only buyers charged");
    }
}
