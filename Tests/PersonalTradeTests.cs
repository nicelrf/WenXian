using WenXian.Sim;
using static WenXian.Sim.World;

static class PersonalTradeTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World.CheckTreasuryExchange(rules,check);
        World New()=>new(418,0,rules,new(rules.Default){["buildMonths"]=1,["visitors"]=0,["shopChance"]=0,["sectChance"]=0,
            ["insight"]=0,["artisanRate"]=0,["craftBase"]=100,["craftMonths"]=1,["stipend"]=0,["copyTurns"]=0});
        Actor Add(World sim,int site=0,int roots=1){
            var a=sim.SpawnOnLand(site,new BirthPlan{Roots=roots});
            // Keep independent starter talisman preferences out of the pill and manuscript fixtures.
            a.Bag.Papers.Clear();a.Until=20*Year;sim.RefreshOffers(a);return a;
        }
        World Load(World sim)=>Storage.Decode(Storage.Encode(sim),rules);
        bool Reject(World sim){try{Load(sim);return false;}catch(InvalidDataException){return true;}}
        var w=New();var a=Add(w);var b=Add(w);var far=Add(w,1);
        check(w.Catalogue().Keys.Count(k=>k.StartsWith("supply."))==5,"five supply listings in heavenly shop");
        for(int i=0;i<5;i++){
            var k=SupplyKey(i);w.SetOffer(k,new(2,1));
            check(w.BuyTreasure(a,k)&&!w.BuyTreasure(b,k)&&w.Sales[k]==1,"one finite sale of "+SupplyNames[i]);
        }
        check(a.Stones==0&&a.Bag.Ore==3&&a.Bag.Hide==2&&a.Bag.Sheets==3&&a.Bag.Ink==2&&a.Bag.Brushes==2&&
            w.MarketAt(a.Site).Supplies.All(n=>n==1)&&!w.SeekGoods(b),"five spare supplies listed, no speculative purchase by a non-artisan");
        w=New();a=Add(w);a.Bag.Ore=a.Bag.Hide=0;
        a.Shop.Known|=1UL<<(int)Design.Shield;w.Commission(a,Design.Shield);
        w.SetOffer(SupplyKey(0),new(2,2));w.SetOffer(SupplyKey(1),new(3,1,false));
        w.Advance(Month);
        check(a.Stones==10&&a.Bag.Ore==0&&a.Bag.Hide==0&&w.Sales.Count==0,"delisted ingredient blocks entire automatic order");
        w.SetOffer(SupplyKey(1),new(3,1));a.Stones=6;w.Advance(Month);
        check(w.Sales.Count==0&&a.Stones==6,"insufficient funds do not consume any quota");
        a.Stones=7;w.Advance(Month);
        check(a.Stones==0&&a.Bag.Ore==2&&a.Bag.Hide==1&&w.Sales[SupplyKey(0)]==2&&w.Sales[SupplyKey(1)]==1,"automatic purchases pay the actual price for the deficit");
        w.Advance(Month);
        check(a.Shop.Forge is {Made:0,Batch.Done:1}&&a.Bag.Hide+a.Bag.Ore==0,"production debits purchased materials at the first shift");
        w.Advance(Month);
        check(a.Shop.Forge.Made==1&&a.Bag.Hide+a.Bag.Ore==0,"automatic production consumes purchased materials");
        w=New();a=Add(w);b=Add(w);far=Add(w,1);
        w.SeedHistoricalArt(a);int law=a.Arts[0];w.Promote(a,true);
        a.Stones=500;b.Stones=1200;far.Stones=1200;
        w.SetOffer(PillKey,new(250,1));
        check(w.BuyForBag(a,PillKey)&&!a.Refining&&a.Bag.Pills==1&&a.Stones==250&&!w.BuyForBag(a,PillKey)&&
            w.PillOffer.Remaining==0,"buy one unopened pill with shelf limit");
        check(w.WriteCopy(a,law)&&a.Bag.Sheets==1&&a.Bag.Ink==0&&!w.WriteCopy(a,law)&&a.Arts.Contains(law),"writing makes one physical copy while retaining knowledge");
        var copy=a.Bag.Copies.Single();var board=w.MarketAt(a.Site);
        int quote=board.Quote(Exchange.Pill,250);
        check(board.Stock[Exchange.Pill]==1&&board.Copies[law]==1&&quote==375,"local prices count only available private items");
        check(!w.BuyLocal(a,-1,quote)&&!w.BuyLocal(far,-1,quote)&&!w.BuyLocal(b,-1,quote+1)&&
            !w.SeekGoods(far,Exchange.Pill)&&a.Bag.Pills==1,"refuse self, distance and stale price");
        w.SetOffer(PillKey,new(999,0,false));
        check(w.SeekGoods(b,Exchange.Pill)&&a.Bag.Pills==0&&b.Bag.Pills==1&&a.Stones==625&&b.Stones==825&&w.Sold==1&&
            !w.BuyLocal(b,-1,quote)&&w.MarketAt(a.Site).Stock[Exchange.Pill]==0,"real automatic pill trade, no double sale or treasury bypass");
        check(w.BuyLocal(b,law,board.CopyQuote(law,250))&&b.Bag.Copies.Single()==copy&&a.Bag.Copies.Count==0&&a.Arts.Contains(law)&&
            !b.Arts.Contains(law)&&w.MarketAt(a.Site).Copies.Count==0&&a.Shop.Revenue==b.Shop.Spent&&a.Stones+b.Stones==1450,
            "manual copy transfer conserves coin and provenance, no instant study");
        w.Die(a,"试验");
        check(w.Laws[law].Shrine>=0&&w.ReadCopy(b,copy)&&!w.ReadCopy(b,copy)&&w.Laws[law].Shrine<0&&
            w.Laws[law].Lineage.Last() is {Kind:Succession.PersonalCopy,Source:1},"one copy revives a lost technique with its late copyist");
        check(w.UsePills(b)&&b.Bag.Pills==0&&b.Stones==450&&w.Sold==1&&!w.UsePills(b),"personal pill usable while shelf is closed");
        var replay=Load(w);w.Advance(5*Year);replay.Advance(5*Year);
        check(b.Rank==1&&Storage.Hash(w)==Storage.Hash(replay),"identical five-year continuation after both purchases");
        w=New();a=Add(w,0,3);a.Stones=500;a.Bag.Pills=1;
        w.SetOffer(PillKey,new(250,2));
        check(w.PillCount(a)==3&&w.BuyPills(a)&&a.Stones==0&&a.Bag.Pills==0&&w.Sold==2,"use bag first and buy exactly the remaining dose");
        w=New();a=Add(w);b=Add(w);w.SeedHistoricalArt(a);law=a.Arts[0];
        w.SetOffer("scroll."+law,new(4,1));b.Stones=900;w.Promote(b,true);
        check(w.BuyForBag(a,"scroll."+law)&&a.Stones==6&&w.SeekGoods(b,Exchange.Pill+1+law)&&b.Bag.Copies.Single().Source==a.Id,
            "automatic local purchase of an unopened heavenly scroll");
        w.Advance(Month);
        check(b.Arts.Contains(law)&&b.Bag.Copies.Count==0&&w.Laws[law].Holders==2,"automatic buyer reads the copy at the next visit");
        w=New();a=Add(w);b=Add(w);
        w.SeedHistoricalArt(a);law=a.Arts[0];w.Promote(a,true);a.Stones=12000;
        check(w.FoundSect(a),"open the trading fixture's court on actual terrain");
        var s=w.Leads(a)!;
        check(w.MoveMaterial(s,a,5,true,10000),"fund construction at the court");
        for(int t=0;t<3*Year&&(!s.Has(Hall.Alchemy)||!s.Has(Hall.Library)||!World.OpenShop(a));t++)w.Advance(1);
        check(s.Has(Hall.Alchemy)&&s.Has(Hall.Library)&&World.OpenShop(a),"workshops open and owner available");
        a.Stones=250;b.Stones=1000;w.WriteCopy(a,law);copy=a.Bag.Copies.Single();
        check(w.ForgePill(s)&&w.CopyScroll(s,a,law)&&w.MoveCopy(s,a,copy,true)&&!w.MovePill(s,b,false)&&
            w.MarketAt(a.Site).Copies.Count==0&&w.MarketAt(a.Site).Stock[Exchange.Pill]==0&&!w.SeekGoods(b,Exchange.Pill)&&
            !w.SeekGoods(b,Exchange.Pill+1+law)&&
            s.Pills==1&&s.Scrolls.Count==1&&s.Stock.Copies.Single()==copy,"public store, archived laws and unissued manuscripts cannot be sold");
        check(w.MovePill(s,a,false)&&s.Pills==0&&w.MoveCopy(s,a,copy,false)&&w.MarketAt(a.Site).Copies[law]==1&&
            w.MarketAt(a.Site).Stock[Exchange.Pill]==1&&s.Scrolls.Count==1,"only explicitly transferred property becomes available");
        check(w.MovePill(s,a,true)&&w.MoveCopy(s,a,copy,true)&&!w.SeekGoods(b,Exchange.Pill)&&!w.SeekGoods(b,Exchange.Pill+1+law)&&
            Storage.Hash(Load(w))==Storage.Hash(w),"deposit withdraws listing and survives save");
        // The builder may now stand at the new hall instead of at the court seat.
        b=w.Spawn(s.Site);b.Bag.Pills=2;w.SeedHistoricalArt(b);w.WriteCopy(b,b.Arts[0]);
        w.Die(b,"试验");var drop=w.Estates[s.Site].Single(d=>d.Owner==b.Id);
        check(w.Reclaim(s,a,drop)&&!w.Reclaim(s,a,drop)&&s.Stock.Copies.Count==2&&s.Pills==3&&
            w.MarketAt(a.Site).Copies.Count==0&&Storage.Hash(w)==Storage.Hash(Load(w)),"estate recovered by sect is never personal stock");
        w=New();a=Add(w);b=Add(w);w.PlanPath(a,Discipline.Spell);w.Promote(a,true);w.PlanPath(b,Discipline.Body);w.Promote(b,true);
        w.SeedHistoricalArt(a);
        w.Laws[a.Arts[0]].PrivateTeaching=false; // A public scroll from a historical world.
        a.Bag.Pills=1;w.WriteCopy(a,a.Arts[0]);copy=a.Bag.Copies.Single();b.Stones=999;
        check(!w.SeekGoods(b,Exchange.Pill+1+copy.Law)&&!w.ReadCopy(b,copy),"no automatic purchase of an incompatible school or study by a nonowner");
        w.Die(a,"试验",b);
        check(b.Bag.Pills==1&&b.Bag.Copies.Single()==copy&&!w.ReadCopy(b,copy)&&Storage.Hash(w)==Storage.Hash(Load(w)),
            "loot preserves both items and respects learning restrictions");
        copy.Source=99999;check(Reject(w),"reject forged manuscript provenance");copy.Source=a.Id;
        b.Bag.Pills=-1;check(Reject(w),"reject negative personal pill balance");

        w=New();a=Add(w);b=Add(w);
        a.Bag.Pills=1;b.Stones=0;a.Goal=1;a.Type=8;a.Values=Enumerable.Repeat(50,8).ToArray();
        a.Stones=0;
        check(w.MarketAt(a.Site).Stock[Exchange.Pill]==0,"a careful qi owner keeps a dose for personal use");
        a.Type=14;w.Advance(Month);
        check(a.Bag.Pills==1&&w.MarketAt(a.Site).Stock[Exchange.Pill]==0,"a cash-strapped owner still protects the last dose");
        b.Stones=500;w.SetOffer(PillKey,new(0,0,false));a.Values[3]=100;a.Values[5]=100;
        check(!w.SeekGoods(b,Exchange.Pill),"cash pressure cannot expose the reserved pill to an automatic buyer");
        a.Bag.Pills=2;w.RefreshOffers(a);w.Advance(Month);
        check(a.Bag.Pills==1&&a.Shop.Sales==1&&b.Shop.Bought==1&&b.Stones==125&&
            (b.Bag.Pills==1||b.Refining),"monthly market transfers only the extra pill when heavenly supply is closed");
        w=New();a=Add(w);b=Add(w);
        w.Apply(rules,new(w.Config){["copyTurns"]=1});
        w.SeedHistoricalArt(a);w.Advance(Month);
        check(a.Bag.Copies.Count==1&&a.Bag.Ink==0&&w.MarketAt(a.Site).Copies.Count==1,"autonomous copying spends personal paper and ink");
        w.SeedHistoricalArt(b);w.Advance(Month);
        check(w.MarketAt(a.Site).Copies.Count==2&&w.MarketAt(a.Site).Copies.Values.All(x=>x==1),"unrelated techniques have separate supply counts");
        w=New();a=Add(w);b=Add(w);w.Promote(a,true);a.Stones=1000;
        check(w.FoundSect(a),"open court with a store before building the library");s=w.Leads(a)!;
        b.Bag.Pills=23;w.SeedHistoricalArt(b);w.WriteCopy(b,b.Arts[0]);w.Die(b,"试验");
        drop=w.FindEstate(a)!;
        check(w.Reclaim(s,a,drop)&&!w.Reclaim(s,a,drop)&&s.Pills==20&&w.FindEstate(a)?.Bag.Pills==3&&
            w.FindEstate(a)?.Bag.Copies.Count==1&&s.Stock.Copies.Count==0&&Storage.Hash(w)==Storage.Hash(Load(w)),
            "full vault and missing library leave the unaccepted property at the original site");
    }
}

