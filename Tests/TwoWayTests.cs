using System.Diagnostics;
using WenXian.Sim;
using static WenXian.Sim.NarrowField;

static class TwoWayTests {
    // A displaced traveller still came through the same end of the bridge.
    // At stop seven the follower would otherwise attempt a local bypass.
    static void SharedExitAfterLoad(Rules rules,Action<bool,string> check){
        var w=Create(rules,1,pace:.6,packed:true);
        void March(Actor a,int from,int dest){
            var cells=Enumerable.Range(Row*Size+from,dest-from+1).ToArray();
            var target=w.Maps[0].Point(cells[^1]);
            a.Focus=w.Locate(0,cells[^1]);
            w.FollowField(a,a.Focus,target.X,target.Y,cells,Work.Wander,"过桥赶路");
        }
        var p=w.People[0];
        March(p,Left-1,Right+23);
        while(w.Tick<500&&(p.Step==null||p.Step.NextCell<p.Route!.LaneEnd+6))w.Advance(1);
        check(w.Tick<500&&p.Step!=null,"后队已过桥，正在狭道出口外");
        var q=w.SpawnAt(0,Row*Size+Left-2);
        March(q,Left-2,Right+22);
        var step=p.Step!;
        step.Stopped=6;
        // Just beyond the 17.5 px body. The next stride would overlap.
        double x=step.NextX+17.7,y=step.NextY;
        q.Step=new(){Start=w.Tick,Site=q.Site,Target=q.Target,AnchorX=q.X,AnchorY=q.Y,X=x,NextX=x,Y=y,NextY=y};
        var copy=Storage.Decode(Storage.Encode(w),rules);
        check(Storage.Hash(w)==Storage.Hash(copy),"狭道出口存读当刻一致");
        w.Advance(1);copy.Advance(1);
        check(p.Step is {Stopped:7,Wait:true,Detours:0}&&Storage.Hash(w)==Storage.Hash(copy),
            "同向前队偏离中心线，读档后仍排队等待，不改道");
    }
    internal static void Regression(Rules rules,Action<bool,string> check){
        SharedExitAfterLoad(rules,check);
        // An approach on the wrong side of the bank must not cut directly
        // through the file leaving the bridge. The caller may reuse its array.
        foreach(bool vertical in new[]{false,true}){
            var w=Create(rules,count:2,twoWay:true,vertical:vertical);
            int Cell(int x,int y)=>vertical?y+(Size-x)*Size:x+y*Size;
            int[] back=[Cell(121,125),Cell(122,126),Cell(123,127),Cell(124,128),
                ..Enumerable.Range(125,10).Select(x=>Cell(x,128))];
            var p=w.SpawnAt(0,back[0]);var last=w.Maps[0].Point(back[^1]);
            w.FollowField(p,w.Locate(0,back[^1]),last.X,last.Y,back,Work.Wander,"经过窄路");
            int[] revised=p.Route!.Cells;
            check(!revised.Contains(Cell(123,127))&&revised[^1]==back[^1]&&
                  back[2]==Cell(123,127)&&revised.Zip(revised.Skip(1)).All(pair=>
                      w.Maps[0].DistanceSquared(pair.First,pair.Second)<=2&&w.Maps[0].ClearPatch(pair.First,pair.Second)),
                  $"incoming bend clears the other bank's outbound turn vertical={vertical}");
        }
        // Even with opposing traffic the idle post must leave the lane.
        foreach(bool vertical in new[]{false,true}){
            var blocked=Create(rules,count:64,twoWay:true,vertical:vertical);
            int[] goals=blocked.People.Select(p=>p.Target).ToArray();
            var post=blocked.SpawnAt(0,Row*Size+Row);
            post.Until=2000;
            var initial=(post.X,post.Y);
            var watch=new NarrowSweep(65);
            blocked.PreviewFirstStep();watch.Sample(blocked);
            int peak=0,failures=0;
            for(int i=1;i<=320;i++){
                blocked.Advance(1);watch.Sample(blocked);
                int count=0;
                for(int j=0;j<goals.Length;j++){
                    if(goals[j]<0)continue;
                    var p=blocked.People[j];
                    if(p.Moving&&p.Target==goals[j])continue;
                    goals[j]=-1;p.Until=2000;count++;
                }
                peak=Math.Max(peak,count);failures+=count;
            }
            var foot=blocked.MotionAt(post);
            check(peak<=4&&failures<16&&initial!=(foot.X,foot.Y)&&!blocked.InPassage(0,foot.X,foot.Y)&&
                  watch.Collisions+watch.Jumps+watch.Wet+watch.Air==0,
                  $"post clears the lane between opposing queues vertical={vertical}, peak={peak} failures={failures} {watch}");
        }

        Run(rules,64,3000,7,3000,32,155,assigned:true);
        check(true,"opposing walkers actually pass on one shared tile and resume after reload");
        Run(rules,18,1600,7,1600,9,180,straight:true);
        Run(rules,26,2200,7,2200,13,180,vertical:true,straight:true,fatigue:StartFatigue.OneBank,assigned:true);
        check(true,"straight queues clear each other's tails even with unequal fatigue");
        foreach(bool vertical in new[]{false,true}){
            Run(rules,256,8000,7,8000,128,25,vertical,fatigue:StartFatigue.MostlyExhausted,assigned:true);
            Run(rules,256,8000,7,8000,128,85,vertical,fatigue:StartFatigue.EmptyStamina,assigned:true);
        }
        check(true,"a short step landing on a merge cannot trap the approaching diagonal");
        Run(rules,1024,18000,7,3000,512,1650,assigned:true);
        check(true,"a full queue leaves room for the person ahead to turn onto a goal");
        Run(rules,256,1600,100,1600,128,141,true,assigned:true);
        check(true,"rotated crossing preserves clearance at both banks at maximum walking speed");
        Run(rules,256,1600,90,1600,128,70,true,assigned:true);
        Run(rules,1024,3600,100,3600,512,124,true,assigned:true);
        check(true,"a full-speed merge reserves the intermediate centre and the next turn");
    }
    internal static void Run(Rules rules,int count,int ticks,int pace10,int report,int require,int save,bool vertical=false,bool straight=false,StartFatigue fatigue=StartFatigue.Fresh,int interval=0,string? output=null,bool assigned=false){
        if(interval<0||ticks<1||report<1||require<0||require>count/2||save<0||save>0&&save+60>ticks)
            throw new ArgumentException("Invalid observation window or crossing quota");
        var clock=Stopwatch.StartNew();
        var w=Create(rules,count,pace10/10.0,twoWay:true,vertical:vertical,straight:straight,fatigue:fatigue);
        if(assigned)NarrowTests.AssignBanks(w);
        Console.WriteLine($"initial lifespan tick={w.People.Min(p=>p.End)} world pace={w.C("pace")} remaining actors={w.People.Count}");
        var goals=w.People.Select(p=>p.Target).ToArray();
        int Along(int c)=>vertical?Size-c/Size:c%Size;
        var bank=w.People.Select(p=>Along(w.Cell(p.Site))<Left?0:1).ToArray();
        var m=w.Maps[0];
        var sweep=new NarrowSweep(count);
        w.PreviewFirstStep();
        sweep.Sample(w);
        for(int i=0;i<count;i++){
            var p=w.People[i];ref readonly var pos=ref sweep.At(i);
            if(pos.X!=p.X||pos.Y!=p.Y||!w.WalkingNow(p)||p.Since!=0||
                (bank[i]==0?Along(w.Cell(goals[i]))<=Right:Along(w.Cell(goals[i]))>=Left))
                throw new Exception("Invalid start or goal");
        }
        World? copy=null;
        var crossed=new bool[count];var finished=new bool[count];
        var entered=new bool[count];
        int[] across=new int[2],arrived=new int[2],lost=new int[2],first=new int[2],prior=new int[2],gap=new int[2],inside=new int[2],seen=new int[2];
        int wrong=0,both=0,imbalance=0,maxWait=0;
        // Count actual order changes inside the water strip, separately
        // from simply seeing two rows of people on the same bridge.
        var east=new List<(double From,double To,double Side,double End)>();
        var west=new List<(double From,double To,double Side,double End)>();
        int meetings=0;double minSide=2;
        Console.WriteLine($"n={count} pace={pace10/10.0:F1} tiles/s bridge=7x1 vertical={vertical} setup={clock.Elapsed.TotalSeconds:F3}s");
        double elapsed=0;
        for(int t=1;t<=ticks;t++){
            // Preserve an unmodified world for 1x / 5x rendering comparisons.
            if(interval>0&&t%interval==0){
                var file=Path.Combine(output!,$"pre-{t}.wxs");
                File.WriteAllBytes(file,Storage.Encode(w));
                Console.WriteLine($"checkpoint before t={w.Tick} arrived={arrived.Sum()}");
            }
            long start=Stopwatch.GetTimestamp();
            w.Advance(1);
            elapsed+=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            sweep.Sample(w);
            if(save>0){
                copy?.Advance(1);
                if(t==save)copy=Storage.Decode(Storage.Encode(w),rules);
                if(t==save||t==save+60){
                    if(Storage.Hash(w)!=Storage.Hash(copy!))throw new Exception("Continuation diverged at "+t);
                    Console.WriteLine($"snapshot t={t} matched");
                    if(t>save)copy=null;
                }
            }
            int wait=0;
            Array.Clear(inside);east.Clear();west.Clear();
            for(int i=0;i<count;i++){
                var p=w.People[i];
                if(finished[i])continue;
                ref readonly var pos=ref sweep.At(i);
                int c=m.CellAt(pos.X,pos.Y),x=Along(c),d=bank[i];
                if(x>=Left&&x<=Right){
                    double u=127.5+pos.Y/32+pos.X/64,v=127.5+pos.Y/32-pos.X/64;
                    double eu=127.5+pos.EndY/32+pos.EndX/64,ev=127.5+pos.EndY/32-pos.EndX/64;
                    (d==0?east:west).Add(vertical?(Size-v,Size-ev,u,eu):(u,eu,v,ev));
                }
                if(x>Left&&x<Right){
                    inside[d]++;
                    if(!entered[i]){entered[i]=true;seen[d]++;}
                }
                if(!crossed[i]&&(d==0?x>=Right:x<=Left)){
                    if(!entered[i])throw new Exception("Skipped passage");
                    crossed[i]=true;across[d]++;if(first[d]==0)first[d]=t;
                    if(prior[d]>0)gap[d]=Math.Max(gap[d],t-prior[d]);prior[d]=t;
                }
                if(p.Step?.Wait==true)wait++;
                if(p.Target!=goals[i]||!p.Moving){
                    finished[i]=true;
                    if(crossed[i]&&!p.Moving&&p.Site==goals[i]&&p.Act==Work.Rest&&c==w.Cell(goals[i]))arrived[d]++;
                    else {
                        if(lost[d]<2)Console.WriteLine($"failed t={t} id={p.Id} at {c%Size},{c/Size} goal={w.Cell(goals[i])%Size},{w.Cell(goals[i])/Size} work={p.Act}");
                        lost[d]++;
                        if(p.Site==goals[i]&&c!=w.Cell(goals[i]))wrong++;
                    }
                    if(!p.Moving){
                        p.Until=w.Tick+ticks+1;
                        if(copy!=null)copy.People[i].Until=p.Until;
                    }
                }
            }
            foreach(var a in east)foreach(var b in west){
                if(a.From>=b.From||a.To<b.To||a.To<=a.From||b.To>=b.From)continue;
                double f=(b.From-a.From)/((a.To-a.From)+(b.From-b.To));
                double at=a.From+(a.To-a.From)*f;
                if(at<Left+.5||at>Right-.5)continue;
                meetings++;
                minSide=Math.Min(minSide,(a.Side-b.Side)*(1-f)+(a.End-b.End)*f);
            }
            if(inside[0]>0&&inside[1]>0)both++;
            imbalance=Math.Max(imbalance,Math.Abs(across[0]-across[1]));
            maxWait=Math.Max(maxWait,wait);
            bool done=arrived[0]+arrived[1]+lost[0]+lost[1]==count;
            if(t%report==0||t==ticks||done||t==1)
                Console.WriteLine($"t={t} east={across[0]} west={across[1]} arrivedE={arrived[0]} arrivedW={arrived[1]} lostE={lost[0]} lostW={lost[1]} inside={inside[0]}/{inside[1]} waiting={wait} both={both} meets={meetings} gap={gap[0]}/{gap[1]} lag={imbalance} mean={elapsed/t:F2}ms total={clock.Elapsed.TotalSeconds:F1}s jumps={sweep.Jumps} hits={sweep.Collisions} wet={sweep.Wet} off={wrong}");
            if(require>0&&lost.Sum()>0)throw new Exception($"Lost a journey at t={t}");
            if(done){
                if(save>0&&t<save+60)throw new Exception("Test ended before replay verification");
                break;
            }
        }
        Console.WriteLine($"{sweep} seen={seen[0]}/{seen[1]} first={first[0]}/{first[1]} last={prior[0]}/{prior[1]} peakWait={maxWait} meets={meetings} minLateral={minSide:F5}");
        if(sweep.Collisions+sweep.Jumps+sweep.Wet+sweep.Air>0||sweep.MaxStride>Math.Max(6.5,pace10*.72))throw new Exception("Invalid passage");
        if(lost.Sum()!=0||require!=0&&(meetings==0||minSide<=0||across.Min()<require||require==count/2&&arrived.Sum()!=count))throw new Exception("Insufficient passage or abandoned journey");
    }
}
