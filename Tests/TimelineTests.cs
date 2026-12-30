using WenXian.Sim;

static class TimelineTests {
    public static void Run(Rules rules,Action<bool,string> check){
        static World New(Rules rules,int seed){
            const int side=120;
            var m=Region.Generate(seed,0,side,side,pixels:Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray());
            var w=new World(seed,0,rules,maps:[m]);
            for(int i=0;i<520;i++)w.SpawnAt(0,(4+i%26*4)+side*(4+i/26*5));
            return w;
        }
        var w=New(rules,418);
        var reference=New(rules,418);
        using(var worker=new TimelineWorker()){
            // A budget of zero still commits exactly one tick. Every unstarted
            // step must remain on the game clock for the next dispatch.
            worker.Start(w,8,0);
            check(worker.Result()==7&&w.Tick==1&&worker.IsCompleted,"timeline budget preserves seven remaining ticks");
            w.Advance(World.Month-3);
            worker.Start(w,4,int.MaxValue);
            check(worker.Result()==3&&w.Tick==World.Month-1,"timeline presents the last tick before settlement");
            worker.Start(w,3,int.MaxValue);
            check(worker.Result()==2&&w.Tick==World.Month,"timeline presents settlement alone and keeps both later ticks");
            long end=World.Year+World.Month+2;
            int jobs=0;
            while(w.Tick<end){
                int n=(int)Math.Min(end-w.Tick,1+jobs%8);
                long start=w.Tick;
                worker.Start(w,n,jobs%3==0?1:90);
                if(jobs%4==1)worker.RequestYield();
                if(jobs%5==2)worker.Wait(2);
                int left=worker.Result();
                if(left<0||left>=n||w.Tick-start!=n-left||!worker.IsCompleted)
                    throw new Exception("timeline lost or duplicated a tick");
                jobs++;
            }
            reference.Advance(end);
            check(Storage.Hash(w)==Storage.Hash(reference),$"timeline {jobs} jobs match direct advance through month and year");
            var next=Storage.Decode(Storage.Encode(w),rules);
            worker.Start(next,4,0);
            check(worker.Result()==3&&next.Tick==end+1&&w.Tick==end,"timeline changes world only after completion");
            reference.Advance(1);
            check(Storage.Hash(next)==Storage.Hash(reference),"timeline continues identically after reload");
        }
        using(var worker=new TimelineWorker()){worker.Start(w,1,90);}
        check(Storage.Hash(w)==Storage.Hash(reference),"timeline shutdown joins an in-flight job");
        using(var worker=new TimelineWorker()){
            int committed=0;
            long start=w.Tick;
            worker.TickCompleted=(tick,_)=>{
                if(tick!=start+(++committed))throw new Exception("unexpected completed tick");
                if(committed==7)worker.RequestYield();
            };
            const int batch=120;
            worker.Start(w,batch,Timeout.Infinite,yieldAtMonth:false);
            int remaining=worker.Result();
            check(remaining==batch-7&&committed==7&&w.Tick==start+7,"fast timeline handles input after a complete tick");
            worker.Start(w,remaining,Timeout.Infinite,yieldAtMonth:false);
            check(worker.Result()==0&&committed==batch&&w.Tick==start+batch,"fast timeline crosses settlements without dropping ticks");
            reference.Advance(batch);
            check(Storage.Hash(w)==Storage.Hash(reference),"fast timeline matches direct advance after input and catch-up");
        }
    }
}
