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
    // Ordinary trips may give up after one year, even if the head of the
    // queue is moving. Check that rule separately from bridge capacity.
    static void OrdinaryQueue(Rules rules,Action<bool,string> check){
        var w=Create(rules,64);
        var goals=w.People.Select(p=>p.Target).ToArray();
        var from=new long[goals.Length];
        int arrived=0,expired=0;
        w.PreviewFirstStep();
        for(int t=1;t<=4000&&arrived+expired<goals.Length;t++){
            for(int i=0;i<goals.Length;i++)from[i]=w.People[i].IdleFoot?.From??-1;
            w.Advance(1);
            for(int i=0;i<goals.Length;i++){
                var p=w.People[i];
                if(goals[i]<0||p.Moving&&p.Target==goals[i])continue;
                if(!p.Moving&&p.Act==Work.Rest&&p.Site==goals[i])arrived++;
                else if(from[i]>=0&&t==from[i]+World.Year+1&&p.History.Any(f=>f.Type==Deed.Blocked&&f.Tick==t))
                    expired++;
                else throw new Exception($"意外丢失原行程 t={t} id={p.Id} from={from[i]}");
                goals[i]=-1;
                if(!p.Moving)p.Until=t+4001;
            }
            if(t==World.Year)check(expired==0,"满一年仍未超过普通行程的等待上限");
            if(t==World.Year+1)check(expired==10,"第一批 10 人按个人停步时间放弃受阻的路线");
        }
        check(arrived==47&&expired==17,"单格窄桥普通行程 47 人到达，17 人先后超时");
    }
    // Capacity probes require everyone to stay on task, some for more
    // than ten years. Use the existing order to reach an assigned bank.
    // It follows the same ground trail and has no ordinary idle deadline.
    internal static void AssignBanks(World w){
        foreach(var p in w.People)p.RescueBank=p.Target;
    }
    internal static void Regression(Rules rules,Action<bool,string> check){
        OrdinaryQueue(rules,check);
        Run(rules,64,4000,7,4000,64,166,false,assigned:true);
        check(true,"one-cell bottleneck keeps queued journeys, exact occupied feet and saved continuation");
        Run(rules,256,2500,100,2500,256,719,true,assigned:true);
        check(true,"crowded far bank, 256 distinct destinations reached without displacing anyone");
        var w=Create(rules,16);
        var post=w.SpawnAt(0,Row*Size+128);
        post.Until=5000;
        var at=w.MotionAt(post);
        check(w.InPassage(0,at.X,at.Y),"natural one-cell bridge is a through route");
        w.Advance(450);
        var clear=w.MotionAt(post);
        check(!w.InPassage(0,clear.X,clear.Y),"idle guard clears the natural bridge and both approaches");
    }
    public static void Run(Rules rules,int count,int ticks,int pace10,int report,int require,int save,bool packed,bool assigned=false){
        var clock=Stopwatch.StartNew();
        var w=Create(rules,count,pace10*.1,packed);
        if(assigned)AssignBanks(w);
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
