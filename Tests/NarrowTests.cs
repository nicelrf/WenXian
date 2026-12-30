using System.Diagnostics;
using WenXian.Sim;
using static WenXian.Sim.NarrowField;

namespace WenXian.Sim {
    public sealed partial class World {
        // Test-only hook for observing [0,1] before the first advance.
        internal void PreviewFirstStep()=>PlanWalks();
    }
}

static class NarrowTests {
    internal static void Regression(Rules rules,Action<bool,string> check){
        Run(rules,64,4000,7,4000,64,166,false);
        check(true,"one-cell bottleneck keeps queued journeys, exact occupied feet and saved continuation");
        Run(rules,256,2500,100,2500,256,719,true);
        check(true,"crowded far bank, 256 distinct destinations reached without displacing anyone");
        var w=Create(rules,16);
        var post=w.SpawnAt(0,Row*Size+128);
        post.Until=5000;
        var at=w.Where(post);
        var goals=w.People.Take(16).Select(p=>p.Target).ToArray();
        bool ended=false;
        for(int t=0;t<450;t++){
            w.Advance(1);
            if(w.Where(post)!=at)throw new Exception("stationary guard displaced");
            if(w.People.Take(16).Where((a,i)=>a.Target!=goals[i]).Any()){ended=true;break;}
        }
        check(ended,"a sealed bridge still expires without pushing the guard");
    }
    public static void Run(Rules rules,int count,int ticks,int pace10,int report,int require,int save,bool packed){
        var clock=Stopwatch.StartNew();
        var w=Create(rules,count,pace10*.1,packed);
        var goals=w.People.Select(p=>p.Target).ToArray();
        var m=w.Maps[0];
        var sweep=new NarrowSweep(count);
        w.PreviewFirstStep();
        foreach(var p in w.People){
            var initial=w.MotionAt(p);
            if(initial.X!=p.X||initial.Y!=p.Y||!w.WalkingNow(p))throw new Exception("Invalid start");
        }
        sweep.Sample(w);
        World? copy=null;
        int wrong=0,firstReroute=0;
        var crossed=new bool[count];var finished=new bool[count];
        int across=0,arrived=0,lost=0,first=0,prior=0,gap=0,waiting=0,peakWait=0;
        Console.WriteLine($"n={count} pace={pace10*.1:F1} tiles/s bridge=7x1 setup={clock.Elapsed.TotalSeconds:F3}s");
        double elapsed=0,maxMs=0;
        for(int t=1;t<=ticks;t++){
            long start=Stopwatch.GetTimestamp();
            w.Advance(1);
            double ms=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            elapsed+=ms;maxMs=Math.Max(maxMs,ms);
            long priorJumps=sweep.Jumps;
            sweep.Sample(w);
            if(sweep.Jumps!=priorJumps&&priorJumps<3)Console.WriteLine($"jump t={w.Tick} fairs={w.Fairs.Count} sites={w.Sects.Count} stalls={w.Fairs.Sum(f=>f.Stalls.Count)} {sweep}");
            if(save>0){
                copy?.Advance(1);
                if(t==save)copy=Storage.Decode(Storage.Encode(w),rules);
                if(t==save||t==save+60){
                    if(Storage.Hash(w)!=Storage.Hash(copy!))throw new Exception("Continuation diverged at "+t);
                    Console.WriteLine($"snapshot t={t} matched");
                    if(t>save)copy=null;
                }
            }
            if(w.People.Count!=count)throw new Exception("Population changed at "+t);
            waiting=0;
            for(int i=0;i<count;i++){
                var p=w.People[i];
                if(finished[i])continue;
                var pos=w.MotionAt(p);
                int c=m.CellAt(pos.X,pos.Y);
                if(!crossed[i]&&c%Size>=Right){
                    crossed[i]=true;across++;if(first==0)first=t;
                    if(prior>0)gap=Math.Max(gap,t-prior);prior=t;
                }
                if(p.Step?.Wait==true)waiting++;
                if(firstReroute==0&&p.Step is {Detours:>0})firstReroute=t;
                if(p.Target!=goals[i]||!p.Moving){
                    finished[i]=true;
                    if(crossed[i]&&!p.Moving&&p.Site==goals[i]&&p.Act==Work.Rest)arrived++;
                    else {
                        if(lost<4)Console.WriteLine($"failed t={t} id={p.Id} at {c%Size},{c/Size} goal={w.Cell(goals[i])%Size},{w.Cell(goals[i])/Size} work={p.Act}");
                        lost++;
                    }
                    if(crossed[i]&&p.Site==goals[i]&&c!=w.Cell(goals[i]))wrong++;
                    // Keep both failures and arrivals in place. They are still
                    // solid participants, never recycled into another journey.
                    if(!p.Moving){
                        p.Until=w.Tick+ticks+1;
                        if(copy!=null)copy.People[i].Until=p.Until;
                    }
                }
            }
            peakWait=Math.Max(peakWait,waiting);
            if(t%report==0||t==ticks||lost+arrived==count||t==1)
                Console.WriteLine($"t={t} across={across} arrived={arrived} lost={lost} waiting={waiting} peak={peakWait} gapNow={t-prior} gapMax={gap} first={first} mean={elapsed/t:F2}ms max={maxMs:F1}ms total={clock.Elapsed.TotalSeconds:F1}s jumps={sweep.Jumps} hits={sweep.Collisions} wet={sweep.Wet} off={wrong}");
            if(lost+arrived==count)break;
        }
        Console.WriteLine($"{sweep} offTargetTile={wrong} firstReroute={firstReroute}");
        if(sweep.Collisions+sweep.Jumps+sweep.Wet+sweep.Air>0||sweep.MaxStride>Math.Max(6.5,pace10*.72))throw new Exception("Invalid passage");
        if(require!=0&&(lost!=0||across<require||require==count&&(arrived!=count||wrong!=0)))throw new Exception("Insufficient passage or abandoned journey");
    }
}
