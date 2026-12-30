using System.Runtime.ExceptionServices;

namespace WenXian.Sim;

// One producer (the game thread), one simulation owner, at most one job.
// Keep the thread asleep between ticks, independent of other thread-pool work.
internal sealed class TimelineWorker : IDisposable {
    readonly object gate=new();
    readonly Thread thread;
    World? model;
    int requested,budget,left;
    bool stopping,yieldAtMonth;
    volatile bool complete=true;
    volatile bool yieldRequested;
    ExceptionDispatchInfo? fault;

    public TimelineWorker(){
        thread=new Thread(Run){IsBackground=true,Name="WenXian timeline"};
        thread.Start();
    }

    internal Action<long,long>? TickCompleted {get;set;}
    public bool IsCompleted=>complete;
    public void RequestYield()=>yieldRequested=true;
    public void Start(World world,int steps,int milliseconds,bool yieldAtMonth=true){
        lock(gate){
            if(!complete||stopping)throw new InvalidOperationException("时间线仍在运行或已结束");
            requested=steps;budget=milliseconds;
            this.yieldAtMonth=yieldAtMonth;
            model=world;fault=null;yieldRequested=false;complete=false;
            Monitor.Pulse(gate);
        }
    }
    public void Wait(int milliseconds){
        lock(gate)if(!complete)Monitor.Wait(gate,milliseconds);
    }
    public int Result(){
        lock(gate){
            while(!complete)Monitor.Wait(gate);
            fault?.Throw();
            return left;
        }
    }

    void Run(){
        while(true){
            World world;
            lock(gate){
                while(model==null&&!stopping)Monitor.Wait(gate);
                if(model==null)return;
                world=model;
                model=null;
            }
            try{left=Advance(world,requested,budget);}
            catch(Exception e){fault=ExceptionDispatchInfo.Capture(e);}
            lock(gate){
                complete=true;
                Monitor.PulseAll(gate);
            }
        }
    }

    int Advance(World world,int n,int milliseconds){
        // Yield only at a committed tick and return the untouched remainder.
        long start=System.Diagnostics.Stopwatch.GetTimestamp();
        for(int done=1;done<=n;done++){
            var observe=TickCompleted;
            long before=observe==null?0:System.Diagnostics.Stopwatch.GetTimestamp();
            world.Advance(1);
            observe?.Invoke(world.Tick,before);
            // Show the last complete tick before settlement, and publish the
            // settled state before running any further catch-up work.
            if(done==n||yieldRequested||yieldAtMonth&&(world.Tick%World.Month==0||(world.Tick+1)%World.Month==0)||
               milliseconds!=Timeout.Infinite&&System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds>=milliseconds)
                return n-done;
        }
        return 0;
    }

    public void Dispose(){
        lock(gate){
            stopping=true;
            Monitor.PulseAll(gate);
        }
        thread.Join();
    }
}
