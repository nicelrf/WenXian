using System.Diagnostics;
using WenXian.Sim;

static class MarketScaleTests {
    public static void Run(Rules rules,Action<bool,string> check){
        var world=new World(418,10000,rules,maps:[Region.Generate(418,0,999,999)]);
        int living=world.People.Count;
        var jobs=new List<double>(72);
        long bytes=GC.GetTotalAllocatedBytes(true);
        var gc=GC.GetTotalPauseDuration();
        var watch=Stopwatch.StartNew();
        for(int step=1;step<=6*World.Year;step++){
            var start=Stopwatch.GetTimestamp();world.Advance(1);
            if(step%World.Month==0)jobs.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        double elapsed=watch.Elapsed.TotalMilliseconds;
        long used=GC.GetTotalAllocatedBytes(true)-bytes;
        double pause=(GC.GetTotalPauseDuration()-gc).TotalMilliseconds;
        jobs.Sort();
        var t=world.Trades;
        int orders=0,mature=0;
        var lines=new List<World.MarketLine>();
        foreach(var group in world.People.GroupBy(world.MarketOf)){
            var v=group.First();
            var q=world.ReadMarket(v,lines);
            var actual=group.Where(p=>p.Asks!=null).SelectMany(p=>p.Asks!).ToArray();
            // Individually identified formation books appear alongside standing
            // orders, but never enter the fungible shelves or age as lots.
            var books=group.Where(p=>p.Bag.Arrays!=null)
                .SelectMany(p=>p.Bag.Arrays!.Where(b=>world.ArrayOffer(p,b))).Select(b=>b.ProductId).Order().ToArray();
            var quoted=lines.Where(l=>l.Product<0).Select(l=>l.Product).Order();
            if(!quoted.SequenceEqual(books)||q.asks!=actual.Length+books.Length||
               q.old!=actual.Count(a=>world.Tick-a.Since>=World.Month)||
               lines.Sum(l=>l.Total)!=actual.Sum(a=>a.Units)+books.Length)
                throw new InvalidOperationException($"market at {group.Key} out of sync: {q.asks} quotes vs {actual.Length} lots + {books.Length} books");
            orders+=q.asks;mature+=q.old;
        }
        Console.WriteLine($"alive={world.People.Count} tick={world.Tick} sales={t.Sales} between={t.Between} stones={t.Turnover} open={orders} mature={mature} time_ms={elapsed:F1} month_mean_ms={jobs.Average():F2} month_p95_ms={jobs[(int)Math.Ceiling(jobs.Count*.95)-1]:F2} month_max_ms={jobs[^1]:F2} allocated_MiB={used/1048576d:F2} pause_total_ms={pause:F2}");
        check(world.People.Count==living&&living==10000&&t.Between>0&&mature>0&&t.Sales>0,"999x999 world, small-world market totals, midmonth sales and standing orders");
        check(world.People.Sum(p=>p.Shop.Revenue)==t.Turnover&&world.People.Sum(p=>p.Shop.Spent)==t.Turnover&&
            world.People.Sum(p=>p.Shop.Sales)==t.Sales&&world.People.Sum(p=>p.Shop.Bought)==t.Sales,"10000-person double-entry balance");
        var loaded=Storage.Decode(Storage.Encode(world),rules);
        check(Storage.Hash(world)==Storage.Hash(loaded),"10000-person market save and restore");
        world.Advance(2*World.Month+3);
        for(int step=0;step<2*World.Month+3;step++)loaded.Advance(1);
        check(Storage.Hash(world)==Storage.Hash(loaded),"10000-person replay over month boundaries");
        var demo=Storage.Decode(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Sample.wxs")),rules);
        var copy=Storage.Decode(Storage.Encode(demo),rules);
        demo.Advance(110);copy.Advance(110);
        check(demo.People.Count>0&&Storage.Hash(demo)==Storage.Hash(copy),"bundled world continues identically");
    }
}
