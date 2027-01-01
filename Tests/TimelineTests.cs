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
        {
            var sample=New(rules,391);
            var p=sample.People[0];
            var step=new WalkingStep{Site=p.Site,Target=p.Target,AnchorX=p.X,AnchorY=p.Y,
                Start=sample.Tick,X=12,Y=20,NextX=13,NextY=20};
            p.Step=step;
            var frames=new MotionFrames();
            frames.Begin(2,sample.Tick,sample.Area[p.Site],1,10,10,50,50);
            check(frames.Bind(p.Id,52,60,0,0)==0&&frames.Bind(p.Id,52,60,1,0)==1&&
                frames.Bind(-1,55,60,1,0)==2,"only moving feet reserve slots");
            var display=frames.Current;
            void AdvanceFoot(double x){
                step.Start=++sample.Tick;
                step.X=x;step.NextX=x+1;
                frames.Publish(sample);
            }
            AdvanceFoot(13);
            AdvanceFoot(14);
            static float Value(byte[] bytes,int i)=>BitConverter.ToSingle(bytes,4*i);
            check(Value(display,0)==0&&Value(display,2)==1&&frames.TryRead()&&
                frames.ShownTick==sample.Tick&&Value(frames.Current,0)==2&&Value(frames.Current,2)==1&&
                Value(frames.Current,6)==0&&!frames.TryRead(),"only newest committed position replaces an immutable display");
            AdvanceFoot(200);
            check(frames.TryRead()&&Value(frames.Current,0)==3&&Value(frames.Current,2)==0,
                "do not slide old geometry across a teleport");
            frames.Begin(1,sample.Tick,sample.Area[p.Site]+1,1,10,10,50,50);
            frames.Bind(p.Id,52,60,1,0);
            AdvanceFoot(13);
            check(frames.TryRead()&&Value(frames.Current,0)==0&&Value(frames.Current,2)==0,
                "changing map invalidates a tracked foot");
            AdvanceFoot(14);
            frames.Begin(1,sample.Tick,0,1,10,10,50,50);
            check(frames.Count==0&&!frames.TryRead(),"a new view discards pending positions and slots");
        }
        {
            // Cross several worker boundaries and leave a partial last
            // block. Every slot is unique even for the same foot appearing
            // on more than one layer of the retained canvas.
            var sample=New(rules,403);
            const int count=2063;
            for(int i=sample.People.Count;i<2049;i++)
                sample.SpawnAt(0,(i%100+1)+120*(i/100+1));
            var frames=new MotionFrames();
            frames.Begin(count,0,0,1,0,0,0,0);
            foreach(var a in sample.People){
                a.Step=new(){Site=a.Site,Target=a.Target,AnchorX=a.X,AnchorY=a.Y,
                    X=0,Y=0,NextX=1,NextY=0};
            }
            sample.PrepareLoadedTraffic();
            for(int i=0;i<count;i++){
                var a=sample.People[i%sample.People.Count];
                frames.Bind(a.Id,0,0,1,0);
            }
            var before=frames.Current;
            for(int n=1;n<=2;n++){
                sample.Tick=n;
                foreach(var a in sample.People){
                    var s=a.Step!;
                    s.Start=n;s.X=n;s.NextX=s.X+a.Id%5;
                }
                frames.Publish(sample);
            }
            bool all=frames.Count==count&&frames.TryRead()&&frames.ShownTick==2&&!frames.TryRead();
            for(int i=0;i<count;i++){
                int id=sample.People[i%sample.People.Count].Id;
                all&=BitConverter.ToSingle(before,16*i)==0&&BitConverter.ToSingle(frames.Current,16*i)==2&&
                    BitConverter.ToSingle(frames.Current,16*i+8)==id%5;
            }
            check(all,"parallel foot samples publish a complete frame and retain the old front buffer");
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
