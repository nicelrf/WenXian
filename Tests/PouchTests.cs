using WenXian.Sim;
using static WenXian.Sim.World;

static class PouchTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World New()=>new(418,0,rules,new(rules.Default){
            ["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,
            ["copyTurns"]=0,["stipend"]=0,["insight"]=0});
        World Reload(World sim)=>Storage.Decode(Storage.Encode(sim),rules);
        Actor Add(World sim,int type,int stones=3){
            var a=sim.SpawnOnLand(0,new BirthPlan{Type=type,NatureIds=[Array.FindIndex(Natures,n=>n.Name=="守信")],Roots=3,Goal=1});

            a.Values=Enumerable.Repeat(50,8).ToArray();
            a.Until=10*Year;a.Bag.Papers.Clear();a.Stones=stones;return a;
        }
        {
            var goods=New();
            var owner=Add(goods,8);
            owner.Bag.Pills=6;
            owner.NatureIds=[Array.FindIndex(Natures,n=>n.Name=="吝啬")];
            int reserve=goods.SalePills(owner);
            owner.NatureIds=[Array.FindIndex(Natures,n=>n.Name=="慷慨")];
            check(goods.SalePills(owner)>reserve,"given identical MBTI, inventory and needs, stinginess keeps more supplies than generosity");
            int mixed=goods.MineBudget(owner);
            goods.Apply(rules,new(goods.Config){["natureWeight"]=0});
            int byType=goods.MineBudget(owner),offered=goods.SalePills(owner);
            check(byType==Year*40/100&&owner.Asks?.Single(l=>l.Product/32==Exchange.Pill).Units==offered,
                "applying a rule refreshes actual pill listings and preserves the MBTI mining budget");
            goods.Apply(rules,new(goods.Config){["natureWeight"]=100});
            int byNature=goods.MineBudget(owner),released=goods.SalePills(owner);
            owner.Type=14;
            check(released>offered&&released==goods.SalePills(owner)&&byNature==goods.MineBudget(owner)&&
                Math.Abs(mixed-.6*byType-.4*byNature)<.71&&owner.Asks?.Single(l=>l.Product/32==Exchange.Pill).Units==released,
                "pure nature drives sale quantities and mining time independently of MBTI, blended time rounds to ticks");
        }
        var w=New();var a=Add(w,8);var b=Add(w,14);
        a.Bag.Pills=b.Bag.Pills=6;
        a.Bag.AddPaper(Design.Fire,0,0,5);b.Bag.AddPaper(Design.Fire,0,0,5);
        var first=w.Appraise(a);var second=w.Appraise(b);
        check(first.Pills().Kept==4&&second.Pills().Kept==3,"MBTI changes the surplus split without dipping into either three-pill dose");
        check(first.Paper(a.Bag.Papers[0]).Kept>second.Paper(b.Bag.Papers[0]).Kept,"different preferences affect papers too");
        var hash=Storage.Hash(w);var board=w.MarketAt(a.Site);
        check(board.Stock[Exchange.Pill]==w.SalePills(a)+w.SalePills(b)&&
            board.Stock[(int)Design.Fire]==first.Paper(a.Bag.Papers[0]).Offered+second.Paper(b.Bag.Papers[0]).Offered,
            "local availability matches both personal views");
        for(int i=0;i<100;i++){w.Appraise(a).Pills();w.MarketAt(a.Site);}
        check(Storage.Hash(w)==hash,"read-only valuation never consumes RNG or rewrites a save");
        var clone=Reload(w);
        check(clone.MarketAt(a.Site).Stock.SequenceEqual(board.Stock)&&clone.SalePills(clone.Get(a.Id)!)==w.SalePills(a),"restored inventory decisions");
        a.Stones=0;long poor=w.Appraise(a).Pills().Kept;a.Stones=500;
        check(poor>=w.PillCount(a)&&w.Appraise(a).Pills().Kept>poor,"cash needs change only how much surplus the owner keeps");
        a.Stones=3;
        b.Stones=3;long home=w.Appraise(b).Paper(Design.Spring,0,0,7).Kept;
        b.InjuryUntil=w.Tick+Year;
        check(w.Appraise(b).Paper(Design.Spring,0,0,7).Kept>home,"injury increases personal healing reserves");
        b.InjuryUntil=0;b.Journey=1;
        check(w.Appraise(b).Paper(Design.Fire,0,0,7).Kept>second.Paper(Design.Fire,0,0,7).Kept,"travelling increases individual readiness");
        b.Journey=0;
        var all=new HashSet<long>();
        for(int t=0;t<16;t++){
            b.Type=t;var v=w.Appraise(b);
            var plan=v.Paper(Design.Fire,0,0,2);all.Add(plan.Kept);
            foreach(var n in new long[]{0,1,4,1L<<50}){
                var paper=v.Paper(Design.Spring,0,1,n);
                if(paper.Kept<0||paper.Offered<0||paper.Kept+paper.Offered!=n)throw new Exception("invalid quantity");
            }
        }
        check(all.SetEquals(new long[]{0,1,2}),"sixteen types include keep all, partial and sell all, even for two papers");
        w=New();a=Add(w,14,0);b=Add(w,8,1000);
        a.Bag.AddPaper(Design.Fire,0,0);w.RefreshOffers(a);
        check(w.MarketAt(a.Site).Stock[(int)Design.Fire]==1&&w.SeekGoods(b,(int)Design.Fire)&&
            a.Bag.Papers.Count==0&&b.Bag.Papers.Single().Count==1&&w.MarketAt(a.Site).Stock[(int)Design.Fire]==0,
            "last paper can be sold, new owner makes a fresh decision");
        check(!w.SeekGoods(a,(int)Design.Fire),"actual seller respects full personal retention");
        w=New();a=Add(w,14,0);b=Add(w,8,1000);
        a.Shop.Job=b.Shop.Job=Vocation.Forge;int d=(int)Design.Shield;
        a.Bag.Drawings[d]=1;
        check(w.MarketAt(a.Site).Stock[Exchange.Plan(Design.Shield)]==1,"can sell final unlearned plan for one's own vocation");
        w.Commission(a,Design.Shield);
        check(w.MarketAt(a.Site).Stock[Exchange.Plan(Design.Shield)]==0&&!w.SeekGoods(b,Exchange.Plan(Design.Shield)),"an active order changes the same plan's value");
        a.Shop.Order=null;w.RefreshOffers(a);
        check(w.SeekGoods(b,Exchange.Plan(Design.Shield))&&b.Bag.Drawings[d]==1&&a.Bag.Drawings[d]==0,"plan transfer follows current preference");
        w=New();a=Add(w,14,0);b=Add(w,8,1000);
        a.Goal=0;a.PreferBoat=true;w.GiveSword(a);int serial=a.Sword;w.RefreshOffers(a);
        check(w.MarketAt(a.Site).Stock[Exchange.Sword]==1&&w.SeekGoods(b,Exchange.Sword)&&
            a.Sword==0&&b.Sword==serial&&w.MarketAt(a.Site).Stock[Exchange.Sword]==0,"single idle flying artifact sold with preserved serial");
        check(Storage.Hash(w)==Storage.Hash(Reload(w)),"resold flying equipment survives load");
        w=New();a=Add(w,8,400);b=Add(w,14,0);
        a.NatureIds=[Array.FindIndex(Natures,n=>n.Name=="吝啬")];
        var old=a.Bag.Gear.Single();w.SetOffer("gear.0.0.0",new(0));
        w.BuyTreasure(a,"gear.0.0.0");var spare=a.Bag.Gear.Last();
        check(!w.Appraise(a).Equipment(old).Selling&&!w.Appraise(a).Equipment(spare).Selling,"equipped gear stays in use and spare may be kept");
        a.Stones=0;
        check(w.Appraise(a).Equipment(spare).Selling&&w.MarketAt(a.Site).Stock[(int)Design.Needle]==1,"same unused artifact offered after funds run low");
        w.SeedHistoricalArt(a);w.WriteCopy(a,a.Arts[0]);var c=a.Bag.Copies[0];
        int id=c.Law;w.SetOffer("scroll."+id,new(0));w.BuyForBag(b,"scroll."+id);
        check(w.Appraise(a).OffersCopy(c)&&!w.Appraise(b).OffersCopy(b.Bag.Copies[0]),"manuscript decisions use knowledge of the current holder");
        check(w.MarketAt(a.Site).Copies[id]==1,"only a willing owner is counted");
        w.BuyForBag(b,"scroll."+id);
        check(w.MarketAt(a.Site).Copies[id]==a.Bag.Copies.Count(x=>w.Appraise(a).OffersCopy(x))+
            b.Bag.Copies.Count(x=>w.Appraise(b).OffersCopy(x)),"duplicate copies use the same aggregate and individual verdict");
        clone=Reload(w);w.Advance(Year);clone.Advance(Year);
        check(Storage.Hash(w)==Storage.Hash(clone),"one more year of decisions matches after reloading");
    }
}

