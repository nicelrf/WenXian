using WenXian.Sim;
using static WenXian.Sim.World;

static class TreasuryTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        World New()=>new(714,0,rules,new(rules.Default){["buildMonths"]=1,["visitors"]=0,["insight"]=0,["artisanRate"]=0,["stipend"]=0,["shopChance"]=0,["sectChance"]=100});
        {
            var sim=New();var who=sim.SpawnOnLand();var other=sim.SpawnOnLand();
            int before=who.Stones,untouched=other.Stones,events=who.History.Count;
            sim.SetOffer(PillKey,new(100,0,false));
            var differentWorld=Round(sim);
            var prior=Storage.Hash(sim);
            check(!sim.GiveStones(who,0)&&!sim.GiveStones(who,-1)&&!sim.GiveStones(differentWorld.Get(who.Id)!,10)&&
                prior==Storage.Hash(sim),"invalid amounts and stale selections have no effect");
            check(sim.GiveStones(who,100)&&sim.GiveStones(who,357)&&who.Stones==before+457&&other.Stones==untouched&&
                who.History.Count==events+2&&who.History[^1].Tag==FactTag.HeavenGrant&&who.History[^1].Text.Contains("357")&&
                sim.PillOffer==new Offer(100,0,false)&&sim.Sales.Count==0&&sim.Sold==0,"stone grants go only to the intended purse and biography, independent of the shop");
            prior=Storage.Hash(sim);
            check(!sim.GiveStones(who,int.MaxValue)&&Storage.Hash(sim)==prior,"overflow never partially credits or records a stone grant");
            var restored=Round(sim);
            check(Storage.Hash(restored)==prior&&restored.Get(who.Id)!.Stones==who.Stones,"stone grants roundtrip");
            sim.Advance(Year);restored.Advance(Year);
            check(Storage.Hash(sim)==Storage.Hash(restored),"stone grants preserve deterministic continuation");
            sim.Die(who,"试验");prior=Storage.Hash(sim);
            check(!sim.GiveStones(who,100)&&prior==Storage.Hash(sim),"a dead recipient cannot receive a grant");
        }
        {
            var sim=New();var author=sim.SpawnOnLand();var who=sim.SpawnOnLand();
            sim.SeedHistoricalArt(author);
            who.Stones=0;
            var bag=who.Bag;
            var first=bag.Gear.Single();
            check(sim.Wear(who,first),"pin an attack relic before gifting");
            var items=sim.Catalogue().Values.Where(t=>t.Key!=PillKey).ToArray();
            var closedOffer=new Offer(999,0,false);
            foreach(var t in items.Where(t=>!t.GiftOnly))sim.SetOffer(t.Key,closedOffer);
            int history=who.History.Count;
            long gear=sim.GearSeq;
            int laws=sim.Laws[0].Holders;
            var before=Storage.Hash(sim);
            check(!sim.GiveTreasure(who,"unknown")&&sim.GiftLimit(who,PillKey)==0&&!sim.GiveTreasure(who,PillKey,1)&&
                !sim.GiveTreasure(who,"gear.0.0.1",int.MaxValue)&&!sim.GiveTreasure(Round(sim).Get(who.Id)!,SwordKey)&&
                Storage.Hash(sim)==before,"invalid gift, batch or stale actor cannot change history, items or serials");
            foreach(var t in items){
                long held=World.TreasureHeld(who,t.Key);
                if(!sim.GiveTreasure(who,t.Key)||!who.History[^1].Text.Contains(t.Name)||World.TreasureHeld(who,t.Key)!=held+1)
                    throw new Exception("missing heavenly gift "+t.Key);
            }
            check(who.History.Count==history+items.Length&&who.Stones==0&&sim.Sales.Count==0&&sim.Sold==0&&
                items.All(t=>t.GiftOnly?!sim.OfferFor(t).Available(1)&&!sim.Offers.ContainsKey(t.Key):sim.OfferFor(t)==closedOffer)&&
                who.Shop.Bought==0&&who.Shop.Spent==0,
                $"all {items.Length} catalogue entries granted at zero balance with every listing unavailable");
            check(bag.Pills==0&&!who.Refining&&bag.Copies.Single().Source==author.Id&&bag.Copies[0].Law==0&&
                who.Arts.Count==0&&sim.Laws[0].Holders==laws,"no divine pills, manuscripts delivered without instant learning");
            check(bag.Drawings.Take((int)Design.WindNail).All(n=>n==1)&&bag.Drawings.Skip((int)Design.WindNail).All(n=>n==0)&&bag.Ore==3&&bag.Hide==2&&bag.Sheets==3&&bag.Ink==2&&bag.Brushes==2&&
                bag.Papers.Count==180&&bag.Papers.Sum(s=>s.Count)==181&&bag.Gear.Count==209&&sim.GearSeq==gear+208&&bag.Gear.Count(g=>g.Info.Law!=null)==48&&
                bag.Gear.Select(g=>g.Id).Distinct().Count()==209&&bag.Gear.All(g=>g.Charge==g.Capacity)&&
                bag.Worn(GearSlot.Attack)==first&&bag.Worn(GearSlot.Defense)!=null,"all public drawings, twelve fixed-rank designs in four grades, no gifted forge books, pinned slot preserved");
            check(who.Sword>0&&who.Boat>0&&sim.GiveTreasure(who,SwordKey)&&sim.GiveTreasure(who,BoatKey)&&
                bag.Boats.Single()!=who.Boat&&bag.Swords.Single()!=who.Sword,"extra flight gifts have independent serials");
            check(!sim.GiveTreasure(who,PillKey,10)&&sim.GiveTreasure(who,SupplyKey(0),10)&&
                sim.GiveTreasure(who,"gear.plan.0",10)&&sim.GiveTreasure(who,"gear.40.0.0",10)&&bag.Pills==0&&
                bag.Ore==13&&bag.Drawings[0]==11&&bag.Papers.Single(s=>s.Kind==Design.Fire&&s.Quality==0&&s.Tier==0).Count==12,
                "bulk gifts increase the exact stack");
            var copy=Round(sim);
            check(Storage.Hash(copy)==Storage.Hash(sim),"full heavenly catalogue survives reload");
            sim.Advance(Year);copy.Advance(Year);
            check(Storage.Hash(copy)==Storage.Hash(sim),"full catalogue continues identically after reload");
            var many=New();var target=many.SpawnOnLand();var writer=many.SpawnOnLand();
            many.SeedHistoricalArt(writer);target.Stones=0;
            int start=target.History.Count;
            foreach(var t in many.Catalogue().Values.Where(t=>t.Key!=PillKey)){
                long held=World.TreasureHeld(target,t.Key);
                if(!t.GiftOnly)many.SetOffer(t.Key,new(100,0,false));
                if(t.Category=="霓裳"){
                    check(!many.GiveTreasure(target,t.Key,7)&&many.GiveTreasure(target,t.Key)&&
                        !many.GiveTreasure(target,t.Key)&&target.History[^1].Tag==FactTag.HeavenGrant,"unique robe "+t.Name);
                    continue;
                }
                int count=many.ScrollLaw(t.Key)!=null?Law.CopyLimit:7;
                if(!many.GiveTreasure(target,t.Key,count)||World.TreasureHeld(target,t.Key)!=held+count||
                    target.History[^1].Tag!=FactTag.HeavenGrant||!target.History[^1].Text.EndsWith("× "+count))
                    throw new Exception("custom quantity failed for "+t.Key);
            }
            check(target.History.Count==start+many.Catalogue().Count-1&&target.Stones==0&&many.Sold==0&&many.Sales.Count==0&&
                target.Bag.Copies.Count==Law.CopyLimit&&target.Bag.Copies.Distinct().Count()==Law.CopyLimit&&target.Arts.Count==0&&
                target.Bag.Swords.Count==6&&target.Bag.Boats.Count==6&&target.Bag.Gear.Count==1+7*52*4&&
                target.Bag.Gear.Count(g=>g.Equipped)==2&&target.Bag.Gear.All(g=>g.Charge==g.Capacity),
                "custom grants respect scroll limits, one record per batch, unique items with correct slots");
            check(many.GiveTreasure(target,SwordKey,23)&&many.GiveTreasure(target,BoatKey,23)&&
                many.GiveTreasure(target,"gear.40.0.3",123456)&&!many.GiveTreasure(target,PillKey,37)&&
                target.Bag.Pills==0&&target.Bag.Swords.Count==29&&target.Bag.Boats.Count==29&&
                World.TreasureHeld(target,"gear.40.0.3")==123463,"odd quantities, large stack and surplus flight serials");
            var again=Round(many);
            check(Storage.Hash(again)==Storage.Hash(many),"custom batches survive reload with unique serials");
            many.Advance(Month);again.Advance(Month);
            check(Storage.Hash(again)==Storage.Hash(many),"custom quantities continue deterministically");
            var boundary=New();var receiver=boundary.SpawnOnLand();
            boundary.SwordSeq=int.MaxValue-3;boundary.BoatSeq=int.MaxValue-3;boundary.GearSeq=long.MaxValue-3;
            before=Storage.Hash(boundary);
            check(!boundary.GiveTreasure(receiver,SwordKey,4)&&!boundary.GiveTreasure(receiver,BoatKey,4)&&
                !boundary.GiveTreasure(receiver,"gear.0.0.1",4)&&!boundary.GiveTreasure(receiver,PillKey,-2)&&
                before==Storage.Hash(boundary),"serial exhaustion rejects the entire batch before issuing any item");
            var burst=New();var owner=burst.SpawnOnLand();
            const string shield="gear.2.0.3";
            check(burst.GiveTreasure(owner,shield,IndividualGiftBatch)&&World.TreasureHeld(owner,shield)==IndividualGiftBatch&&
                owner.Bag.Gear.Select(g=>g.Id).Distinct().Count()==IndividualGiftBatch+1&&
                owner.Bag.Gear.Count(g=>g.Equipped&&g.Kind==Design.Shield)==1&&
                Storage.Hash(burst)==Storage.Hash(Round(burst)),"one batch of 10,000 independent relics saves and reloads");
            before=Storage.Hash(burst);
            check(!burst.GiveTreasure(owner,shield,IndividualGiftBatch+1)&&Storage.Hash(burst)==before&&
                burst.GiveTreasure(owner,SupplyKey(0),123456)&&owner.Bag.Ore==123458,"10,001 independent relics rejected atomically but stackable gifts can exceed 10,000");
            var full=New();var holder=full.SpawnOnLand();holder.Bag.Pills=int.MaxValue;
            holder.Bag.Ore=holder.Bag.Drawings[0]=holder.Bag.Papers[0].Count=(1L<<50)-2;
            before=Storage.Hash(full);
            check(!full.GiveTreasure(holder,PillKey)&&!full.GiveTreasure(holder,SupplyKey(0),10)&&
                !full.GiveTreasure(holder,"gear.plan.0",10)&&!full.GiveTreasure(holder,"gear.40.0.0",10)&&
                before==Storage.Hash(full),"overfull grants never create invalid satchels or partial records");
        }
        var w=New();w.Advance(Year*3);
        check(w.Sects.Count==0&&w.Sold==0&&w.PillOffer==new Offer(250)&&w.I("pillCost")==250&&
            w.Catalogue().Values.Where(t=>!t.GiftOnly).All(t=>w.OfferFor(t).Remaining==-1),"no opening mortal supply, all offers unlimited");
        var a=w.SpawnOnLand(0,new BirthPlan{Roots=1});var b=w.SpawnOnLand(0,new BirthPlan{Roots=1});
        a.Stones=b.Stones=500;
        check(!w.FoundSect(a)&&!w.SetOffer(PillKey,new(-1))&&!w.SetOffer(PillKey,new(1,-2))&&!w.SetOffer("unknown",new(2)),"no foundation or invalid offers");
        w.SetOffer(PillKey,new(99,1,false));var hash=Storage.Hash(w);
        check(!w.BuyTreasure(a,PillKey)&&!w.BuyPills(b)&&Storage.Hash(w)==hash,"delisted pills unavailable across both purchase routes");
        w.Advance(Month);
        check(!a.Refining&&!b.Refining&&w.Sold==0,"no autonomous bypass while delisted");
        w=New();a=w.SpawnOnLand(0,new BirthPlan{Roots=1});b=w.SpawnOnLand(0,new BirthPlan{Roots=1});
        a.Stones=b.Stones=100;w.SetOffer(PillKey,new(99,1));w.Advance(Month);
        check(a.Refining&&!b.Refining&&a.Stones==1&&b.Stones==100&&w.PillOffer.Remaining==0&&w.Sold==1,"two autonomous buyers compete for last pill");
        var clone=Round(w);w.Advance(5*Year);clone.Advance(5*Year);
        check(w.PillOffer.Remaining==0&&a.Rank==1&&Storage.Hash(clone)==Storage.Hash(w),"sold out remains sold out after reload and five years");
        w=New();a=w.SpawnOnLand();b=w.SpawnOnLand();a.Stones=999;
        w.SetOffer(SwordKey,new(72,1));
        check(w.BuyTreasure(a,SwordKey)&&a.Sword>0&&a.Stones==927&&!w.BuyTreasure(b,SwordKey)&&!w.BuyTreasure(a,SwordKey),
            "heavenly sword grant has one owner and one debit");
        w.SetOffer(BoatKey,new(0));check(w.BuyTreasure(a,BoatKey)&&w.BuyTreasure(b,BoatKey)&&a.Boat!=b.Boat&&a.Stones==927,"unlimited boats get individual serials");
        w.SeedHistoricalArt(b);w.Die(b,"试验");
        check(w.Laws[0].Shrine>=0&&w.BuyTreasure(a,"scroll.0")&&w.Laws[0].Holders==1&&w.Laws[0].Shrine==-1&&
            w.Laws[0].Lineage[^1].Kind==Succession.Treasury&&!w.BuyTreasure(a,"scroll.0")&&Storage.Hash(w)==Storage.Hash(Round(w)),
            "scroll copy revives lost art, keeps one transmission after reload");
        var field=Region.Generate(418,0,96,96);
        w=new World(418,0,rules,new(New().Config){["buildMonths"]=1,["visitors"]=0,["sectChance"]=0},maps:[field]);
        a=w.SpawnOnLand();b=w.SpawnOnLand();a.Stones=12000;
        w.Promote(a,true);a.Until=b.Until=Year*10;
        check(w.FoundSect(a),"found a current field sect");
        var sect=w.Leads(a)!;
        check(!w.ForgePill(sect)&&sect.Produced==0&&sect.Pills==0,"no pill production before the hall opens");
        w.SetConsignment(a,false);w.SetConsignment(b,false);
        check(w.MoveMaterial(sect,a,5,true,10000),"fund the alchemy hall from the founder's purse");
        for(int tick=0;tick<Year&&!sect.Has(Hall.Alchemy);tick++)w.Advance(1);
        check(sect.Has(Hall.Alchemy),"build the alchemy hall");
        long surplus=w.Spendable(sect);
        check((surplus==0||w.MoveMaterial(sect,a,5,false,surplus))&&w.Spendable(sect)==0,
            "isolate the leader's pill budget from the public treasury");
        a.Stones=249;
        check(sect.Leader==a.Id&&sect.Pills==0&&a.Stones==249&&!w.ForgePill(sect),"foundation leader, no free production");
        a.Stones=250;check(w.ForgePill(sect),"brew at the exact price");
        check(sect.Pills==1&&sect.Produced==1&&a.Stones==0&&!w.ForgePill(sect)&&w.Sold==0,"one workshop production costs 250 and stays local");
        a.Stones=249;
        check(w.ForgeBlock(sect)=="宗主灵石不足"&&!w.ForgePill(sect)&&sect.Produced==1&&a.Stones==249,"completed alchemy workshop still requires the full price");
        a.Stones=0;
        w.SetOffer(PillKey,new(1,0,false));
        check(sect.Pills==1&&!w.BuyPills(b),"heavenly inventory independent of sect stock");
        w.Apprentice(a,b,true);w.Promote(b,true);
        check(w.Admit(sect,b)&&w.Designate(sect,b.Id),"join the sect and designate the pupil before succession");
        w.Die(a,"试验");
        clone=Round(w);check(sect.Leader==b.Id&&clone.Leads(clone.Get(b.Id)!)?.Pills==1,"eligible pupil inherits workshop and stock");
        w=New();w.Apply(rules,new(w.Config){["shopChance"]=100,["sectChance"]=0});
        a=w.SpawnOnLand();a.Until=2*Year;w.Promote(a,true);a.Stones=100;w.Advance(Year);
        check((a.Sword!=0||a.Boat!=0)&&a.Stones==0&&w.Sales.Values.Sum()==1,"eligible adult buys a single flight item at actual price");
        w=New();w.Apply(rules,new(w.Config){["shopChance"]=100});
        a=w.SpawnOnLand(0,new BirthPlan{Roots=5});a.Until=2*Year;a.Stones=10;
        w.SetOffer(BoatKey,new(10,1));w.Advance(Year);
        check(a.Rank==0&&a.Boat>0&&a.Stones==0&&w.Sales[BoatKey]==1,
            "unaffordable pills do not prevent a qi cultivator from buying a discounted boat");
    }
}
