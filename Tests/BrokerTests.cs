using WenXian.Sim;
using static WenXian.Sim.World;
static class BrokerTests {
 public static void Run(Rules r,Action<bool,string> check){
    World New()=>new(418,0,r,new(r.Default){["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,["insight"]=0,["copyTurns"]=0});
    Actor Add(World w,int site=0){
        var p=w.SpawnOnLand(site,new BirthPlan{Roots=1});
        p.Until=20*Year;p.Stones=0;p.Bag.Papers.Clear();p.Goal=1;
        p.Type=14;
        p.Values=[50,50,0,100,0,100,50,50];
        w.RefreshOffers(p);return p;
    }
    // A one-pill vendor has already established their foundation.
    Actor Vendor(World w){
        var p=Add(w);w.Promote(p,true);w.RefreshOffers(p);return p;
    }
    World Load(World w)=>Storage.Decode(Storage.Encode(w),r);
    bool Bad(World w){try{Load(w);return false;}catch(InvalidDataException){return true;}}
    if(!FairsEnabled){
        const int width=96,cell=48*width+48;
        byte[] land=Enumerable.Repeat((byte)1,width*width).ToArray();
        var field=new World(418,0,r,new(New().Config){["fairVisit"]=100},
            [Region.Generate(418,0,width,width,pixels:land)]);
        int site=field.Locate(0,cell);
        var vendor=Add(field);field.Promote(vendor,true);
        var customers=Enumerable.Range(0,4).Select(_=>Add(field)).ToArray();
        foreach(var customer in customers){
            customer.Stones=1000;
            vendor.Links[customer.Id]=new(){Like=80};
        }
        var customer0=customers[0];
        vendor.Bag.Pills=30;
        check(!field.SeekGoods(customer0,Exchange.Pill)&&vendor.Bag.Pills==30&&vendor.Stones==0,
            "having saleable stock at the same location does not bypass posted orders");
        field.RefreshOffers(vendor);
        check(field.CanSetStall(vendor)&&customers.All(p=>field.FairInterest(p,vendor)>0),
            "vendor and four buyers meet the former stall criteria");
        field.CheckFairs();
        check(!field.PlanFair(vendor)&&!field.ConsiderFair(vendor)&&field.Fairs.Count==0&&field.FieldMail.Count==0,
            "sufficient stock and participating buyers cannot start a fair or send invites");
        field.Fairs.Add(new(){Site=site,Open=true,Stalls=[vendor.Id]});
        field.FieldMail.Add(new(customer0.Id,Month,Market:site,Inviter:vendor.Id));
        var resumed=Load(field);
        var sellerAfterLoad=resumed.Get(vendor.Id)!;
        var buyerAfterLoad=resumed.Get(customer0.Id)!;
        var listings=new List<World.MarketLine>();
        resumed.ReadMarket(buyerAfterLoad,listings);
        var pill=listings.Single(q=>q.Product==Exchange.Pill*32);
        check(resumed.Fairs.Count==0&&resumed.FieldMail.Count==0&&sellerAfterLoad.Bag.Pills==30&&
            resumed.BuyPosted(buyerAfterLoad,pill.Product,pill.Price)&&sellerAfterLoad.Stones==pill.Price&&
            buyerAfterLoad.Stones==1000-pill.Price&&buyerAfterLoad.Bag.Pills==1,
            "loading closes fairs and leaves the exchange listing available for one paid delivery");
        resumed.Advance(2*Month);
        check(resumed.Fairs.Count==0&&resumed.Outings.All(o=>o.Kind!=OutingKind.Market)&&sellerAfterLoad.Shop.Sales>1&&
            customers.Skip(1).Any(p=>resumed.Get(p.Id)!.Shop.Bought>0)&&Storage.Hash(Load(resumed))==Storage.Hash(resumed),
            "automatic exchange trades continue without fairs after loading");
    }
    var w=New();var seller=Vendor(w);var buyer=Add(w);var far=Add(w,1);
    seller.Bag.Pills=1;w.RefreshOffers(seller);w.Advance(2*Month+7);
    check(seller.Asks is {Count:1}&&seller.Asks[0].Since==0&&seller.Bag.Pills==1,"consignment persists across months without removing the item");
    var saved=Load(w);
    check(Storage.Hash(saved)==Storage.Hash(w)&&saved.Get(seller.Id)!.Asks![0].Since==0,"order age and position round trip");
    seller.Asks![0].Units++;check(Bad(w),"reject quantity exceeding real stock");seller.Asks![0].Units--;
    seller.Asks[0].Since=w.Tick+1;check(Bad(w),"reject future listing");seller.Asks[0].Since=0;
    int oldSlot=seller.Asks[0].Slot;seller.Asks[0].Slot=2;check(Bad(w),"reject damaged shelf index");seller.Asks[0].Slot=oldSlot;
    var forecast=seller.TravelPreview(new Mind());w.RefreshOffers(forecast);
    check(forecast.Asks==null&&seller.Asks.Count==1,"route preview cannot cancel live stock");
    buyer.Stones=far.Stones=1000;
    check(!w.SeekGoods(far,Exchange.Pill)&&!w.BuyLocal(buyer,-1,99999),"reject remote and obsolete quotes");
    w.SetConsignment(seller,false);w.Advance(Month);
    check(!w.SeekGoods(buyer,Exchange.Pill)&&seller.Asks==null&&seller.Withhold&&Load(w).Get(seller.Id)!.Withhold,"withdrawal persists through the next market cycle and save");
    w.SetConsignment(seller,true);
    check(seller.Asks![0].Since==w.Tick,"relisting creates new order");
    long when=w.Tick;int money=buyer.Stones+seller.Stones;
    check(w.SeekGoods(buyer,Exchange.Pill)&&buyer.Bag.Pills==1&&seller.Bag.Pills==0&&w.Tick==when&&when%Month!=0&&
        buyer.Stones+seller.Stones==money&&seller.Shop.Revenue==buyer.Shop.Spent&&buyer.Shop.Spent==375&&w.Trades.Between==1,"mid-month instant purchase, exact price, no extra turn");
    check(!w.SeekGoods(buyer,Exchange.Pill)&&seller.Asks==null&&w.Trades.Sales==1,"no second delivery");
    var replay=Load(w);w.Advance(1000);replay.Advance(1000);
    check(Storage.Hash(w)==Storage.Hash(replay),"replay across settlement and visits");
    w=New();seller=Vendor(w);buyer=Add(w);var other=Add(w);buyer.Stones=other.Stones=5000;
    seller.Bag.Pills=1;w.RefreshOffers(seller);
    check(w.SeekGoods(buyer,Exchange.Pill)&&!w.SeekGoods(other,Exchange.Pill)&&buyer.Bag.Pills+other.Bag.Pills==1,"two buyers compete for one dose");
    w=New();seller=Vendor(w);buyer=Add(w);buyer.Stones=5000;
    seller.Bag.Pills=1;w.RefreshOffers(seller);seller.Bag.Pills=0;
    check(!w.SeekGoods(buyer,Exchange.Pill)&&seller.Asks==null&&buyer.Stones==5000,"consumed stock blocked at settlement");
    seller.Bag.Pills=1;w.RefreshOffers(seller);
    check(w.Send(seller,w.Locate(0,w.Maps[0].FindLand(w.Cell(seller.Site)+1)),false)&&seller.Asks==null&&!w.SeekGoods(buyer,Exchange.Pill),"going away withdraws orders immediately");
    w=New();seller=Vendor(w);buyer=Add(w);buyer.Stones=5000;seller.Bag.Pills=1;w.RefreshOffers(seller);
    w.Die(seller,"测试");
    check(seller.Asks==null&&!w.SeekGoods(buyer,Exchange.Pill)&&w.FindEstate(buyer)?.Bag.Pills==1,"death leaves exactly one estate and no sale");
    w=New();seller=Add(w);buyer=Add(w);buyer.Stones=5000;
    var g=new Gear{Kind=Design.Shield,Id=++w.GearSeq,Quality=3,Maker=seller.Id};
    var g2=new Gear{Kind=Design.Shield,Id=++w.GearSeq,Quality=1,Maker=seller.Id};
    seller.Bag.Gear.Add(g);seller.Bag.Gear.Add(g2);w.RefreshOffers(seller);
    check(seller.Asks?.Count==2&&w.SeekGoods(buyer,(int)Design.Shield)&&buyer.Bag.Gear.Contains(g2)&&!buyer.Bag.Gear.Contains(g)&&seller.Bag.Gear.Contains(g),"honor exact grade and choose cheaper adequate stock");
    check(w.Wear(seller,g)&&seller.Asks==null,"worn gear withdrawn");
    w=New();seller=Add(w);buyer=Add(w);buyer.Stones=5000;
    seller.Bag.AddPaper(Design.Fire,0,0,3);w.RefreshOffers(seller);
    var old=seller.Asks![0].Units;
    w.StrikeWithKit(seller,true);
    check(seller.Asks![0].Units==old-1&&seller.Bag.Papers[0].Count==2,"a spent paper lowers its listing");
    w=New();seller=Add(w);buyer=Add(w);buyer.Stones=5000;
    seller.Bag.Drawings[(int)Design.Dome]=2;w.RefreshOffers(seller);
    check(w.Commission(buyer,Design.Dome)&&buyer.Bag.Drawings[(int)Design.Dome]==1&&seller.Bag.Drawings[(int)Design.Dome]==1,"commission triggers immediate matching for a missing drawing");
    w=New();seller=Add(w);buyer=Add(w);buyer.Stones=5000;
    w.SeedHistoricalArt(seller);int law=seller.Arts[0];w.WriteCopy(seller,law);
    check(w.SeekGoods(buyer,Exchange.Pill+1+law)&&buyer.Bag.Copies.Count==1&&buyer.Bag.Copies[0].Source==seller.Id,"targeted manuscript with original provenance");
    w=New();seller=Add(w);buyer=Add(w);buyer.Stones=5000;buyer.Type=8;buyer.PreferBoat=false;seller.Goal=0;seller.PreferBoat=true;w.GiveSword(seller);int serial=seller.Sword;
    check(w.SeekGoods(buyer,Exchange.Sword)&&buyer.Sword==serial&&serial>0&&seller.Sword==0,"transport equipment is transferred, not copied");
    w=New();seller=Vendor(w);buyer=Add(w);buyer.Stones=1000;seller.Bag.Pills=1;w.RefreshOffers(seller);
    var rows=new List<World.MarketLine>();
    string prior=Storage.Hash(w);w.ReadMarket(buyer,rows);var line=rows.Single();
    check(Storage.Hash(w)==prior&&line.Wanted&&line.Total==1&&line.Mine==0,"viewing listings has no simulation effects");
    check(!w.BuyPosted(buyer,line.Product,line.Price-1)&&w.BuyPosted(buyer,line.Product,line.Price)&&buyer.Bag.Pills==1,"displayed-price protection and instant panel purchase");
    // On-hand items, grouped lots and their registration dates are the independent ledger.
    bool TotalsMatch(World z,Actor view){
        var snapshot=z.ReadMarket(view,rows);
        var asks=z.People.Where(p=>p.TradingAt==view.Site&&p.Asks!=null)
            .SelectMany(p=>p.Asks!).ToArray();
        return snapshot.asks==asks.Length&&snapshot.old==asks.Count(l=>l.Since<=z.Tick-Month)
            &&rows.Count==asks.Select(l=>l.Product).Distinct().Count()
            &&rows.All(x=>x.Total==asks.Where(l=>l.Product==x.Product).Sum(l=>l.Units)
               &&x.Mine==asks.Where(l=>l.Product==x.Product&&l.Owner==view).Sum(l=>l.Units));
    }
    w=New();seller=Add(w);buyer=Add(w);var late=Add(w);
    seller.Bag.AddPaper(Design.Fire,0,0,7);w.RefreshOffers(seller);
    w.Advance(Month-1);check(TotalsMatch(w,seller)&&w.ReadMarket(seller,rows).old==0,"49 ticks: no mature orders");
    w.Advance(1);late.Bag.AddPaper(Design.Fire,0,0,9);w.RefreshOffers(late);
    check(TotalsMatch(w,seller)&&w.ReadMarket(buyer,rows).old==1&&rows.Single().Total==16,"50 ticks: new and old lots share a time slot");
    var copy2=Load(w);
    check(TotalsMatch(copy2,copy2.Get(buyer.Id)!)&&copy2.ReadMarket(copy2.Get(buyer.Id)!,rows).old==1,"rebuild shelf totals and cohort ages from save");
    w.SetConsignment(seller,false);w.SetConsignment(seller,true);
    check(TotalsMatch(w,seller)&&w.ReadMarket(buyer,rows).old==0,"withdraw older lot after slot reuse");
    w.Advance(4*Month+2);late.Bag.Papers[0].Count=6;w.RefreshOffers(late);
    check(TotalsMatch(w,late)&&w.ReadMarket(buyer,rows).old==2&&rows[0].Total==13,"reduce a mature order after several wraps");
    w.SetConsignment(late,false);w.SetConsignment(seller,false);
    check(TotalsMatch(w,buyer)&&rows.Count==0,"all withdrawn: no residual stock");
    w=New();seller=Add(w);buyer=Add(w);buyer.Stones=5000;
    for(int i=0;i<26;i++)Add(w);
    seller.Bag.AddPaper(Design.Fire,0,0,1);
    seller.Bag.Drawings[(int)Design.Iron]=1;
    seller.Bag.Drawings[(int)Design.Charm5]=1;
    w.RefreshOffers(seller);
    int Shown(int code){w.ReadMarket(buyer,rows);return rows.Single(l=>l.Product/32==code).Price;}
    int fire=(int)Design.Fire,easy=Exchange.Plan(Design.Iron),rarePlan=Exchange.Plan(Design.Charm5);
    var plain=w.MarketAt(buyer.Site);
    check(Shown(fire)==3&&Shown(easy)==9&&Shown(rarePlan)==16&&plain.Quote(fire,1)==3,"tiered scarcity markup and quote consistency");
    int oldQuote=Shown(fire);
    w.SetMarketRates(r,100,100);
    check(Shown(fire)==8&&Shown(easy)==16&&Shown(rarePlan)==16,"changing rates invalidates every cached quote");
    check(!w.BuyPosted(buyer,fire*32,oldQuote)&&buyer.Stones==5000&&TotalsMatch(w,buyer),"reject old quote after switching pricing");
    w.SetMarketRates(r,30,50);
    bool rejected=false;
    try{w.SetMarketRates(r,-1,101);}catch(InvalidDataException){rejected=true;}
    check(rejected&&Shown(fire)==3&&Shown(easy)==9,"invalid premium settings have no partial effects");
    var testBook=new Exchange{Traders=28};testBook.ReadRates(w);
    testBook.Stock[fire]=1;testBook.Stock[Exchange.Pill]=1;
    check(testBook.Quote(fire,3)==24&&testBook.Quote(Exchange.Pill,250)==2000&&testBook.CopyQuote(0,250)==2000,"expensive papers, pills and copies keep full scarcity");
    int lastPrice=int.MaxValue;bool monotone=true;
    for(int x=1;x<=90;x++){testBook.Stock[fire]=x;int value=testBook.Quote(fire,2);monotone&=value>=1&&value<=lastPrice;lastPrice=value;}
    check(monotone&&lastPrice==1,"monotone prices and surplus discount");
    buyer.Type=8;buyer.Values=[50,50,100,0,100,0,50,50];
    string bn=buyer.Name,sn=seller.Name;
    check(w.BuyPosted(buyer,fire*32,3)&&buyer.Stones==4997&&seller.Stones==3&&TotalsMatch(w,buyer),"tuned purchase: exact debit and credit");
    var sale0=seller.Shop.Journal[^1];var buy0=buyer.Shop.Journal[^1];
    check(sale0.Text==$"售{bn} 炼气·下品火球符 +3石"&&buy0.Text==$"购自{sn} 炼气·下品火球符 -3石","ledger text matches former format");
    buyer.Name="临时改名";check(sale0.Text.Contains(bn),"later name changes cannot rewrite settlement history");buyer.Name=bn;
    check(Load(w).Get(seller.Id)!.Shop.Journal[^1].Text==sale0.Text,"deferred ledger survives save and load");
    check(Armory.Tradable.Length==144&&Armory.Tradable.Select(Armory.MarketCode)
        .SequenceEqual(Enumerable.Range(Exchange.FirstWeapon,Exchange.Pill-Exchange.FirstWeapon))&&
        Armory.Tradable.All(d=>!d.Myth&&d.Slot==BodySlot.Weapon&&Exchange.Label(Armory.MarketCode(d))==d.Name),
        "144 regular weapons have separate trade codes between transport and pills");
    w=New();seller=Add(w);buyer=Add(w);other=Add(w);buyer.Stones=other.Stones=10000;
    var bow=Armory.Weapon(1,Armory.Bow);int code=Armory.MarketCode(bow);
    Wearable NewBow(){
        var smith=Add(w);w.PlanPath(smith,Discipline.Body);w.Promote(smith,true);
        if(!w.AcquireWear(smith,bow,true))throw new Exception("forge bow fixture");
        var created=smith.Wearing(BodySlot.Weapon)!;
        if(!w.ChangeWear(smith,created)||!w.GiveWear(smith,seller,created))throw new Exception("gift bow fixture");
        return created;
    }
    var firstBow=NewBow();var secondBow=NewBow();
    w.PlanPath(buyer,Discipline.Body);w.Promote(buyer,true);
    w.PlanPath(other,Discipline.Spirit);w.Promote(other,true);
    check(w.MarketAt(buyer.Site).Stock[code]==2&&seller.Asks!.Single(l=>l.Product/32==code).Units==2&&
        !w.SeekGoods(other,code)&&TotalsMatch(w,buyer),"identical bows form one lot of two, inaccessible to staff users");
    int oldPrice=Shown(code);
    w.PlanPath(seller,Discipline.Body);w.Promote(seller,true);
    check(seller.Wearing(BodySlot.Weapon)==firstBow&&seller.Asks!.Single(l=>l.Product/32==code).Units==1&&
        TotalsMatch(w,buyer)&&!Bad(w),"promotion immediately removes a now-equipped item from its former lot");
    int fresh=Shown(code);
    check(fresh!=oldPrice&&!w.BuyPosted(buyer,code*32,oldPrice)&&w.BuyPosted(buyer,code*32,fresh)&&
        seller.Wearing(BodySlot.Weapon)==firstBow&&buyer.Wearing(BodySlot.Weapon)==secondBow&&
        w.MarketAt(buyer.Site).Stock[code]==0&&TotalsMatch(w,buyer)&&w.WearSeq==2&&Storage.Hash(Load(w))==Storage.Hash(w),
        "repriced lot only transfers the remaining serial and reloads cleanly");
    var spare=NewBow();
    check(w.ChangeWear(seller,firstBow)&&seller.ManualWear&&w.MarketAt(buyer.Site).Stock[code]==0&&
        w.FreeWear(seller)&&seller.Wearing(BodySlot.Weapon)==firstBow&&w.MarketAt(buyer.Site).Stock[code]==1&&
        !spare.Equipped&&TotalsMatch(w,buyer),"manual wear protects all spares, automatic mode relists only excess weapons");

    w=New();seller=Vendor(w);buyer=Add(w);other=Add(w);buyer.Stones=other.Stones=10000;
    w.SeedHistoricalArt(seller);law=seller.Arts[0];w.WriteCopy(seller,law);seller.Bag.Pills=1;
    w.PlanPath(buyer,Discipline.Spell);w.Promote(buyer,true);w.RefreshOffers(seller);
    int dose=w.MarketAt(buyer.Site).Quote(Exchange.Pill,250);
    check(w.BuyLocal(buyer,-1,dose)&&w.BuyLocal(buyer,law,w.MarketAt(buyer.Site).CopyQuote(law,250))&&
        w.MarketAt(buyer.Site).Stock[Exchange.Pill]==1&&!w.BuyLocal(other,-1,dose),
        "a direct scroll order preserves the same-tick resale ban for an earlier pill");
    var locked=Load(w);
    check(!locked.BuyLocal(locked.Get(other.Id)!,-1,dose)&&Storage.Hash(locked)==Storage.Hash(w),
        "multiple direct purchase locks survive reload");
    // The first resident is already past foundation and won't compete for a pill.
    w.Advance(1);check(w.BuyLocal(other,-1,dose),"prior purchase locks expire at the next tick");
    w=New();w.Apply(r,new(w.Config){["shopChance"]=100,["robeShare"]=0,["findWear"]=0});
    Actor Patron(Discipline path,int stones=3000){
        var p=Add(w);p.Stones=stones;
        if(path!=Discipline.None){w.PlanPath(p,path);w.Promote(p,true);w.Promote(p,true);}
        w.SetConsignment(p,false);return p;
    }
    var patrons=Enumerable.Range(0,80).Select(_=>Patron(Discipline.Body)).ToList();
    var staffUser=Patron(Discipline.Spirit);var magic=Patron(Discipline.Spell);
    var novice=Patron(Discipline.None);var poor=Patron(Discipline.Body,1);
    var manual=Patron(Discipline.Body);manual.ManualWear=true;
    var beforeAnnual=Load(w);w.Advance(Year);beforeAnnual.Advance(Year);
    check(patrons.All(p=>p.Wearing(BodySlot.Weapon) is {Source:WearSource.Purchase,Info.Rank:2} equipped&&
        Armory.Allows(p,equipped.Info)&&p.Stones==3000-w.WearPrice(equipped.Info)&&!p.ManualWear)&&
        patrons.Select(p=>p.Wearing(BodySlot.Weapon)!.Info.Style).Distinct().Count()==8,
        "automatic annual purchases spend the exact price across the eight body weapon families");
    check(HasStaff(staffUser)&&new[]{magic,novice,poor,manual}.All(p=>p.Wearing(BodySlot.Weapon)==null)&&
        Storage.Hash(w)==Storage.Hash(beforeAnnual),"only a funded auto-wear keeper receives a staff, annual shopping replays");

    w=New();w.Apply(r,new(w.Config){["findWear"]=100,["mythWear"]=0,["robeShare"]=0});
    for(int i=0;i<75;i++){
        var mage=Add(w);w.PlanPath(mage,Discipline.Spell);w.Promote(mage,true);
    }
    w.Advance(Year);
    var discoveries=w.People.Where(p=>p.Bag.AttireItems?.Single().Info.Slot==BodySlot.Weapon).ToList();
    check(discoveries.Count>0&&discoveries.All(p=>p.Wearing(BodySlot.Weapon)==null&&p.Asks?.Any(l=>
        l.Product/32==Armory.MarketCode(p.Bag.AttireItems!.Single().Info))==true)&&Storage.Hash(w)==Storage.Hash(Load(w)),
        "unusable weapon discoveries enter the market at once and survive a save on that tick");
    w=new World(413,500,r);
    bool valid=true;
    for(int step=0;step<450;step++){
        w.Advance(1);
        if(step%13==0)foreach(var v in w.People.GroupBy(x=>x.Site).Select(g=>g.First()))valid&=TotalsMatch(w,v);
        if(step==208)w=Load(w);
    }
    check(valid,"all sites: compare maintained totals with independent inventory scan through save and travel");
    w=new World(413,500,r);w.Advance(347);
    var second=Load(w);Console.WriteLine("round="+(Storage.Hash(w)==Storage.Hash(second)));
    for(int j=0;j<1850;j++){
        w.Advance(1);second.Advance(1);
        if(w.People.Any(a=>second.Get(a.Id) is not {} q||q.Site!=a.Site||q.Until!=a.Until||q.Stones!=a.Stones||q.Act!=a.Act||a.Step?.NextX!=q.Step?.NextX||a.Step?.NextY!=q.Step?.NextY)){
            var p=w.People.First(a=>second.Get(a.Id) is not {} q||q.Site!=a.Site||q.Until!=a.Until||q.Stones!=a.Stones||q.Act!=a.Act||a.Step?.NextX!=q.Step?.NextX||a.Step?.NextY!=q.Step?.NextY);
            foreach(var x in new[]{w,second})if(x.Get(p.Id) is {} a)Console.WriteLine($"diff t={x.Tick} id={p.Id} {a.Site} {a.Until} {a.Stones} {a.Why} {x.MotionAt(a)} {a.Step?.NextX} {a.Step?.NextY}");
            break;
        }
    }
    if(Storage.Hash(w)!=Storage.Hash(second)){
        var a=System.Text.Json.JsonSerializer.Serialize(w,Rules.Json);var b=System.Text.Json.JsonSerializer.Serialize(second,Rules.Json);
        int k=Enumerable.Range(0,Math.Min(a.Length,b.Length)).FirstOrDefault(i=>a[i]!=b[i]);
        Console.WriteLine("diff "+k+" "+a.Substring(Math.Max(0,k-135),290)+" / "+b.Substring(Math.Max(0,k-135),290));
    }
    check(Storage.Hash(w)==Storage.Hash(second),"500 agents with staggered listings, round trip and step-size invariance");
 }
}
