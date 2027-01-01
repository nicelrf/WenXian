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
    MotionFrames? frames;
    public void RequestYield()=>yieldRequested=true;
    public void Start(World world,int steps,int milliseconds,bool yieldAtMonth=true,MotionFrames? positions=null){
        lock(gate){
            if(!complete||stopping)throw new InvalidOperationException("时间线仍在运行或已结束");
            requested=steps;budget=milliseconds;frames=positions;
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
            // Publish complete ticks only. No scene nodes or world references
            // cross the render boundary, and the renderer never stalls us.
            frames?.Publish(world);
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

// The display owns one immutable buffer. The simulation writes a second
// and can replace an unread one in the third. A reader that falls behind
// gets the newest complete snapshot, never partially written positions.
internal sealed class MotionFrames {
    public const int Columns=512;
    record struct Track(int Id,float X,float Y,float LastX,float LastY);
    Track[] actors=[];
    byte[] front=[],back=[],pending=[];
    readonly object handoff=new();
    long waiting=-1;
    int count,map;
    float cameraX,cameraY,originX,originY,zoom;
    public int Count=>count;
    public byte[] Current=>front;
    public long ShownTick {get;private set;}
    public float Margin {get;private set;}
    // Called while the timeline is idle, when a new depth-sorted map is built.
    public void Begin(int capacity,long tick,int region,float scale,float x,float y,float cx,float cy){
        count=0;waiting=-1;ShownTick=tick;map=region;zoom=scale;
        cameraX=x;cameraY=y;originX=cx;originY=cy;
        Margin=Math.Clamp(32*scale,.5f,9);
        if(actors.Length>=capacity)return;
        int n=(capacity+Columns-1)/Columns*Columns;
        actors=new Track[n];
        front=new byte[n*16];back=new byte[n*16];pending=new byte[n*16];
    }
    public int Bind(int id,float x,float y,float dx,float dy){
        if(count>=actors.Length||count>=0xFFFFFF||dx==0&&dy==0)return 0;
        actors[count]=new(id,x,y,0,0);
        var data=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,float>(front.AsSpan());
        int i=count*4;
        data[i]=data[i+1]=0;data[i+2]=dx;data[i+3]=dy;
        return ++count;
    }
    // The simulation stays at a completed tick until all slices finish.
    // Each slice owns its tracks and its part of the private back buffer.
    // The renderer can still swap the other two buffers during this work.
    internal void Publish(World w){
        if(count==0)return;
        if(count<2048||World.WorkParallelism<3)WritePositions(w,0,count);
        else World.SimulationBlocks((count+255)/256,i=>
            WritePositions(w,i*256,Math.Min(count,(i+1)*256)));
        lock(handoff){
            (back,pending)=(pending,back);
            waiting=w.Tick;
        }
    }
    // Do not slide an old sprite through a teleport or outside the
    // original canopy mask on a death, map change or switch to combat.
    void WritePositions(World w,int first,int end){
        var data=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,float>(back.AsSpan());
        for(int i=first;i<end;i++){
            ref var a=ref actors[i];
            int k=i*4;
            if(w.FrameStep(a.Id,map) is {} s){
                float x=originX+((float)s.X-cameraX)*zoom-a.X,y=originY+((float)s.Y-cameraY)*zoom-a.Y;
                float dx=(float)(s.NextX-s.X)*zoom,dy=(float)(s.NextY-s.Y)*zoom;
                if(Math.Abs(x)<=Margin&&Math.Abs(y)<=Margin&&Math.Abs(x+dx)<=Margin&&Math.Abs(y+dy)<=Margin){
                    a.LastX=x+dx;a.LastY=y+dy;
                    data[k]=x;data[k+1]=y;data[k+2]=dx;data[k+3]=dy;
                    continue;
                }
            }
            data[k]=a.LastX;data[k+1]=a.LastY;
            data[k+2]=data[k+3]=0;
        }
    }
    public bool TryRead(){
        lock(handoff){
            if(waiting<0)return false;
            (front,pending)=(pending,front);
            ShownTick=waiting;waiting=-1;
            return true;
        }
    }
}
