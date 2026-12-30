using System.Diagnostics;
using System.Text.Json;
using System.Security.Cryptography;
using WenXian.Sim;

// Each run deliberately synchronizes every actor. Include the next decision
// and return waves so moving a stall from one deadline to another is visible.
static class BurstTest
{
    const int Count=10000,Steps=600;
    public static void Run(Rules rules,string output,int repeats){
        var maps=Enumerable.Range(0,5).Select(i=>Region.Generate(418,i,999,999)).ToArray();
        string[] columns=["run","tick","event","ms","allocated_bytes","gen0","gen1","gen2","moving_between","crossings"];
        var csv=new List<string>{string.Join(",",columns)};
        var times=new double[Steps+1];var bytes=new long[Steps+1];var gc=new int[Steps+1,3];
        var samples=new List<(double arrival,double peak,long allocation)>();
        string? hash=null;
        for(int run=0;run<=repeats;run++){
            var s=new World(418,0,rules,maps:maps);
            int dest=s.LandSpot(4);
            int arrival=AtlasTests.LaunchWave(s,dest,Count),decision=arrival+s.I("stay")*World.Month;
            var positions=new (int active,int total)[Steps+1];
            for(int tick=1;tick<=Steps;tick++){
                int g0=GC.CollectionCount(0),g1=GC.CollectionCount(1),g2=GC.CollectionCount(2);
                long before=GC.GetAllocatedBytesForCurrentThread(),start=Stopwatch.GetTimestamp();
                s.Advance(1);
                times[tick]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                bytes[tick]=GC.GetAllocatedBytesForCurrentThread()-before;
                gc[tick,0]=GC.CollectionCount(0)-g0;gc[tick,1]=GC.CollectionCount(1)-g1;gc[tick,2]=GC.CollectionCount(2)-g2;
                if(tick==arrival||tick==arrival-1||tick==decision||tick==decision+arrival||tick==Steps||times[tick]>3)
                    positions[tick]=(s.People.Count(a=>a.CrossingId!=0),s.Crossings.Count);
                if(tick==arrival-1&&positions[tick].active!=Count)throw new Exception("premature arrival");
                if(tick==arrival&&(s.People.Count!=Count||s.People.Any(a=>a.Site!=dest||a.Trips!=1||a.CrossingId!=0)
                    ||s.Crossings.Count!=Count||s.Crossings.Any(c=>c.End!=arrival||c.Result!="抵达")))
                    throw new Exception("arrival time or population changed");
            }
            int peak=Array.IndexOf(times,times.Max());
            for(int t=1;t<=Steps;t++){
                if(positions[t].total==0&&t!=peak)continue;
                string label=t==arrival?"arrival":t==decision?"decision":t==decision+arrival?"return":t==Steps?"year":t==arrival-1?"before":"other";
                csv.Add($"{run},{t},{label},{times[t]:F4},{bytes[t]},{gc[t,0]},{gc[t,1]},{gc[t,2]},{positions[t].active},{positions[t].total}");
            }
            if(run>0)samples.Add((times[arrival],times[peak],bytes[arrival]));
            Console.WriteLine($"run={run} arrival={times[arrival]:F2}ms {bytes[arrival]}B decision={times[decision]:F2}ms return={times[decision+arrival]:F2}ms peak={times[peak]:F2}ms@{peak}");
            if(run==0||run==repeats){
                var state=new{s.Tick,s.State,s.Serial,s.People,s.Crossings};
                var current=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(state,Rules.Json)));
                if(hash!=null&&hash!=current)throw new Exception("nondeterministic simulation");
                hash=current;
            }
        }
        double Median(IEnumerable<double> data){
            var a=data.Order().ToArray();return (a[a.Length/2]+a[(a.Length-1)/2])/2;
        }
        var summary=new {repeats,arrival_median_ms=Median(samples.Select(x=>x.arrival)),arrival_worst_ms=samples.Max(x=>x.arrival),
            arrival_bytes=Median(samples.Select(x=>(double)x.allocation)),year_peak_median_ms=Median(samples.Select(x=>x.peak)),year_peak_ms=samples.Max(x=>x.peak),hash};
        File.WriteAllLines(Path.Combine(output,"burst.csv"),csv);
        var result=JsonSerializer.Serialize(summary);
        Console.WriteLine(result);File.WriteAllText(Path.Combine(output,"burst.json"),result);
    }
}
