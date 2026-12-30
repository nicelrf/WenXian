using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;

namespace WenXian.Sim {
    public sealed partial class World {
        // Use a genuine outdoor retreat spot. The centre of a generated
        // map may be an entrance where refinement is forbidden.
        internal IEnumerable<int> PillCamps(){
            var m=Maps[0];int center=m.FindLand(m.Cells.Length/2+m.Width/2);
            return Enumerable.Range(0,m.Cells.Length).Where(k=>m.OpenGround(k)&&m.Connected(k,center)&&
                !Passages(0).Contains(m.Point(k).X,m.Point(k).Y,2)&&GroundClear(0,m.Point(k).X,m.Point(k).Y,m.Point(k).X,m.Point(k).Y))
                .OrderBy(k=>m.DistanceSquared(center,k));
        }
        // Prepare pre-existing medicine for inventory, market and consumption tests only.
        internal bool StockTestPills(Actor p,int count=1){
            if(Get(p.Id)!=p||count<1||p.Bag.Pills>int.MaxValue-count)return false;
            ReceivePills(p,count);RefreshOffers(p);
            return true;
        }
    }
}

static class PillFateTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World New(){
            var w=new World(418,0,rules,new(rules.Default){
                ["visitors"]=0,["insight"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,
                ["chance0"]=0,["copyTurns"]=0
            },maps:[Region.Generate(315,0,96,96)]);
            w.SetOffer(PillKey,new(250,0,false));return w;
        }
        Actor Add(World w,int roots=3,string nature="进取",int site=0){
            var plan=new BirthPlan{Roots=roots,Type=14,Goal=1,NatureIds=[HeartId(nature)]};
            var p=site==0?w.SpawnAt(0,w.PillCamps().First(),plan):w.SpawnOnLand(site,plan);
            p.Stones=0;p.Bag.Papers.Clear();p.Until=Year;
            return p;
        }
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        {
            var w=New();
            var camps=w.PillCamps().Take(1000).ToArray();
            for(int i=0;i<1000;i++){
                var p=w.SpawnAt(0,camps[i%camps.Length]);p.Stones=0;
                if(!w.StockTestPills(p,w.PillCount(p)))throw new Exception("pill fixture");
            }
            check(w.People.All(p=>w.SalePills(p)==0)&&w.MarketAt(w.People[0].Site).Stock[Exchange.Pill]==0,
                "1,000 random cashless recipients, no stored dose listed while paused");
            w.Advance(1);
            int started=w.People.Count(p=>p.Refining);
            check(started>900&&started<1000&&w.Sold==0&&w.People.All(p=>p.Refining
                ? p.Bag.Pills==0&&!p.Mind.Guided
                : HasNature(p,"洒脱")&&p.Goal!=0&&p.Bag.Pills==w.PillCount(p)&&w.SalePills(p)==0),
                $"seed 418, first tick: {started}/1000 started voluntary refinement, {1000-started} carefree recipients kept the whole dose");
            w.Advance(Month-1);
            // Field travel competes with voluntary refinement. Only carefree recipients
            // without a cultivation goal may choose to depart with their dose intact.
            var waiting=w.People.Where(p=>!p.Refining).ToArray();
            check(w.People.Count(p=>p.Refining&&p.Bag.Pills==0)>started&&
                waiting.All(p=>p.Act==Wander&&HasNature(p,"洒脱")&&p.Goal!=0&&
                    p.Bag.Pills==w.PillCount(p)&&w.SalePills(p)==0)&&w.Sold==0,
                $"month one: {1000-waiting.Length} refining, {waiting.Length} carefree travelers holding their full dose");
        }
        for(int n=1;n<=5;n++){
            var w=New();var p=Add(w,(1<<n)-1);int dose=w.PillCount(p);
            if(n>1)check(w.StockTestPills(p,dose-1)&&w.SalePills(p)==0&&p.Until==Year&&
                w.MarketAt(p.Site).Stock[Exchange.Pill]==0,"an incomplete stored dose cannot be sold, roots "+n);
            if(n==2)p.Xp=w.Need(p);
            if(n==3)p.Retry=Year;
            if(n==4)p.Act=Meditate;
            check(w.StockTestPills(p)&&!p.Refining&&w.SalePills(p)==0&&p.Bag.Pills==dose,
                "paused gift protects one full dose without consuming it, roots "+n);
            var replay=Copy(w);
            w.Advance(1);
            check(p.Refining&&p.Bag.Pills==0&&w.Sold==0&&p.Stones==0&&p.Mind.Recent[0] is {Guided:false,Pill:true,Choice:Retreat},
                "autonomous stored dose on the next tick, no cash or shop required, roots "+n);
            w.Advance(w.RefiningTicks);replay.Advance(replay.RefiningTicks+1);
            check(p.Rank==1&&!p.Refining&&p.History.Count(e=>e.Type==Deed.Purchase)==1&&Storage.Hash(w)==Storage.Hash(replay),
                "guaranteed ascent and identical save continuation from a paused grant, roots "+n);
        }
        {
            var w=New();var p=Add(w);
            w.StockTestPills(p,7);
            check(w.SalePills(p)<=4,"a wild cultivator protects a full dose from field markets");
            w.Advance(1);
            check(p.Refining&&p.Bag.Pills==4&&!p.Moving,"field exploration waits while the owner takes exactly three of seven pills");
        }
        {
            var w=New();var p=Add(w);var buyer=Add(w);buyer.Stones=5000;
            w.StockTestPills(p,9);
            check(w.SalePills(p)>0&&w.SalePills(p)<=6&&w.SeekGoods(buyer,Exchange.Pill),"only surplus can actually change hands");
            w.Apply(rules,new(w.Config){["pills2"]=8});
            check(w.SalePills(p)==0&&p.Asks==null&&!w.SeekGoods(buyer,Exchange.Pill)&&p.Bag.Pills==8,
                "raising the dose withdraws existing listings before the next buyer");
        }
        {
            var w=New();var p=Add(w,3,"洒脱");p.Until=Month;
            w.StockTestPills(p,3);w.Advance(1);
            check(!p.Refining&&w.SalePills(p)==0&&p.Until==Month,"a carefree cultivator can finish resting without sacrificing the dose");
            w.Advance(Month-1);check(p.Refining,"a carefree cultivator can still choose to refine");
        }
        {
            var w=New();var p=Add(w);p.Act=Heal;p.Until=Month;
            w.StockTestPills(p,3);w.Advance(1);
            check(p.Act==Heal&&p.Until==Month&&w.SalePills(p)==0,"an award cannot cancel healing");
            w.Advance(Month-1);check(p.Refining&&p.Bag.Pills==0,"refinement follows completed healing");
        }
        {
            var w=New();var p=Add(w);w.Attune(p,Retreat,2);
            w.StockTestPills(p,3);w.Advance(Year);
            check(!p.Refining&&p.Bag.Pills==3&&w.SalePills(p)==0,"explicit suppression of retreat remains in effect");
        }
        void Link(Actor a,Actor b){
            a.Links[b.Id]=new(){Like=100,Trust=100};b.Links[a.Id]=new(){Like=100,Trust=100};
            a.PreviouslyMet(b);
        }
        {
            var w=New();var p=Add(w,7);var friend=Add(w);var stranger=Add(w,1);Link(p,friend);
            w.StockTestPills(p,2);w.StockTestPills(friend);
            p.End=4*Year;w.Advance(Month);
            check(p.Bag.Pills==2&&friend.Bag.Pills==1,"no early gift even if the course now takes longer than the remaining life");
            p.End=w.Tick+3*Year;var replay=Copy(w);
            w.Advance(Month);replay.Advance(Month);
            Console.WriteLine($"give {p.Bag.Pills} -> {friend.Bag.Pills}, {w.MotionAt(p)}, {w.MotionAt(friend)}, {w.IsCloseFriend(p,friend.Id)}, {Storage.Hash(replay)==Storage.Hash(w)}");
            check(p.Bag.Pills==0&&friend.Bag.Pills==3&&stranger.Bag.Pills==0&&w.Sold==0&&p.Shop.Sales==0&&
                p.History.Any(e=>e.Other==friend.Id&&e.Text.Contains("赠予"))&&friend.History.Any(e=>e.Other==p.Id&&e.Text.Contains("所赠"))&&
                Storage.Hash(replay)==Storage.Hash(w),"a dying friend passes on the missing two pills with matching biographies and no market sale");
            w.Advance(1);check(friend.Refining&&friend.Bag.Pills==0,"the recipient can start refining the inherited dose");
        }
        foreach(bool complete in new[]{false,true}){
            var w=New();var p=Add(w);var friend=Add(w,site:complete?0:1);Link(p,friend);
            p.End=2*Year;int count=complete?3:2;w.StockTestPills(p,count);w.Advance(Month);
            check(!p.Refining&&p.Bag.Pills==count&&friend.Bag.Pills==0&&w.SalePills(p)==0,
                complete?"a complete dose is never given away at the deathbed":"no remote delivery to an absent friend");
        }
    }
}
