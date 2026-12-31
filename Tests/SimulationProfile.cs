using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using WenXian.Sim;

// A headless, reproducible observation of the normal wilderness simulation.
// The first two months warm up the process. Saving and reporting stay outside
// the timed interval. Never attach a listener that changes the world.
static class SimulationProfile {
    public static void Run(Rules rules,string output,int seed,int people,int size,int ticks){
        if(people is <1 or >10000 || ticks is <1 or >36000)throw new ArgumentOutOfRangeException();
        var world=new World(seed,people,rules,maps:[Region.Generate(seed,0,size,size)]);
        world.Advance(World.Month*2);
        var start=world.Tick;
        var snapshot=Storage.Encode(world);
        var initial=Storage.Hash(world);
        var durations=new double[ticks];
        var rows=new string[ticks+1];
        rows[0]="tick,month_boundary,advance_ms,thread_alloc_bytes,gen0,gen1,gen2,people,duels";
        long allocation=0;
        for(int i=0;i<ticks;i++){
            int a=GC.CollectionCount(0),b=GC.CollectionCount(1),c=GC.CollectionCount(2);
            long bytes=GC.GetAllocatedBytesForCurrentThread(),before=Stopwatch.GetTimestamp();
            world.Advance(1);
            durations[i]=Stopwatch.GetElapsedTime(before).TotalMilliseconds;
            bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
            allocation+=bytes;
            rows[i+1]=string.Create(CultureInfo.InvariantCulture,
                $"{world.Tick},{world.Tick%World.Month==0},{durations[i]:F6},{bytes},{GC.CollectionCount(0)-a},{GC.CollectionCount(1)-b},{GC.CollectionCount(2)-c},{world.People.Count},{world.ActiveDuels.Count}");
        }
        File.WriteAllLines(Path.Combine(output,"ticks.csv"),rows);
        var end=Storage.Hash(world);
        var replay=Storage.Decode(snapshot,rules);
        if(Storage.Hash(replay)!=initial)throw new InvalidDataException("起点存读不一致");
        replay.Advance(ticks);
        if(replay.Tick!=start+ticks||world.Tick!=replay.Tick||Storage.Hash(replay)!=end)
            throw new InvalidDataException("按刻推进与存读续推不一致");
        // Export only the narrator's own known, directed facts, never the reverse edge.
        var facts=world.People.SelectMany(p=>p.History.Where(f=>f.Other>0&&f.Other!=p.Id&&f.Tick>0&&f.Tick<=world.Tick)
            .Select(f=>new {actor=p.Id,target=f.Other,tick=f.Tick,kind=f.Type.ToString(),tag=f.Tag.ToString(),text=f.Text}))
            .OrderBy(f=>f.tick).Take(10000).ToArray();
        void Save(string file,object value)=>File.WriteAllText(Path.Combine(output,file),JsonSerializer.Serialize(value));
        Save("facts.json",facts);
        var peak=Array.IndexOf(durations,durations.Max());
        Array.Sort(durations);
        Save("profile.json",new {seed,people,size,start,ticks,endTick=world.Tick,month=World.Month,allocation,
            meanMs=durations.Average(),p95Ms=durations[(int)Math.Ceiling(ticks*.95)-1],
            maxMs=durations[^1],peakTick=start+peak+1,initial,end,verified=true,knownFacts=facts.Length});
        Console.WriteLine($"PASS {ticks} ticks, save/load replay {end}");
    }
}
