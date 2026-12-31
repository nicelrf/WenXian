using WenXian.Sim;
static class TrafficTests {
    static World Field(Rules rules,int size=96){
        var grass=Enumerable.Repeat((byte)Ground.Grass,size*size).ToArray();
        return new World(418,0,rules,new(rules.Default){["visitors"]=0,["sectChance"]=0},
            maps:[Region.Generate(418,0,size,size,pixels:grass)]);
    }
    static Actor Foot(World w,int x,int y,int tx,int ty,int ticks=64) {
        var map=w.Maps[0];int cell=map.CellAt(x,y);
        var p=w.SpawnAt(0,cell);
        p.X=p.FromX=x;p.Y=p.FromY=y;
        p.Act=Work.Wander;p.Since=w.Tick;p.Until=w.Tick+ticks;p.Target=p.Focus=w.Locate(0,map.CellAt(tx,ty));
        p.ToX=tx;p.ToY=ty;
        return p;
    }
    static void SearchOrder(Action<bool,string> check){
        // Symmetric detours have the same score. Keep insertion order and
        // budget accounting even when the previous search stopped early.
        var search=new LandSearch();
        var map=new Region{Width=7,Height=5,Cells=Enumerable.Repeat((byte)1,35).ToArray()};
        map.Cells[17]=0;
        int[] lower=[14,15,23,24,25,19,20];
        check(search.Find(map,14,20,0,4)==null&&search.Find(map,14,20,0,8)?.SequenceEqual(lower)==true,
            "equal-score detours preserve budget and FIFO order");
        var crowd=new FootCosts();crowd.Reset(1);crowd.Add(24,80);
        check(search.Find(map,14,20,0,100,null,crowd) is {} upper&&upper.Contains(10)&&!upper.Contains(24),
            "a changed crowd snapshot can choose the opposite detour");
        var corner=new Region{Width=2,Height=2,Cells=[1,0,0,1]};
        check(search.Find(corner,0,3,0,10)==null,"no diagonal through two water tiles");
        corner.Steps.Add(1);
        check(search.Find(corner,0,3,0,10)?.SequenceEqual([0,1,3])==true,
            "a new crossing is usable without cutting the remaining corner");
        var lane=new Region{Width=2049,Height=1,Cells=Enumerable.Repeat((byte)1,2049).ToArray()};
        crowd.Reset(1);crowd.Add(1024,140000);
        check(search.Find(lane,0,2048,0,int.MaxValue,null,crowd)?.SequenceEqual(Enumerable.Range(0,2049))==true&&
              search.Find(map,14,20,0,8)?.SequenceEqual(lower)==true,
            "extreme traffic scores stay traversable and do not affect the next map");
    }
    static void WaterEdges(Rules rules,Action<bool,string> check){
        const int size=96;
        static Region Grass()=>Region.Generate(418,0,size,size,pixels:Enumerable.Repeat((byte)Ground.Grass,size*size).ToArray());
        World Empty(Region map){
            map.Settle();
            map.SuppressedTrees.UnionWith(Enumerable.Range(0,map.Cells.Length));
            return new World(418,0,rules,new(rules.Default){["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["population"]=1200},maps:[map]);
        }
        var m=Grass();
        int water=47+48*size;m.Cells[water]=(byte)Ground.Sea;
        check(m.Land(m.CellAt(-1,-1))&&m.Land(m.CellAt(-1,1))&&m.CellAt(-1,0)==water&&
              !m.LandSegment(-1,-1,-1,1)&&!m.LandSegment(-1,1,-1,-1),"two-pixel step clips a water corner between dry endpoints");
        check(!m.LandSegment(0,-16,0,16)&&!m.LandSegment(0,16,0,-16)&&!m.LandSegment(1e-12,-16,1e-12,16)&&
              m.LandSegment(1,-16,1,16),"exact and near diagonals require both sides, a clear detour remains open");
        m.Steps.Add(water);
        check(m.LandSegment(-1,-1,-1,1)&&m.LandSegment(0,-16,0,16),"steps open a legal diagonal");
        m.Steps.Clear();
        check(m.LandSegment(0,-16,0,-16)&&!m.LandSegment(-1,0,-1,0)&&
              !m.LandSegment(0,-16,0,-1536.001)&&!m.LandSegment(double.NaN,0,0,-16),"stationary feet, map bounds and nonfinite input");
        // The second committed step on a straight route would cut the corner
        // without checking even the nominal (unsteered) movement.
        var shortStep=Empty(m);
        var walker=Foot(shortStep,-1,-3,-1,5,4);
        shortStep.Advance(1);
        var foot=shortStep.MotionAt(walker);
        var sample=new NarrowSweep(1);sample.Sample(shortStep);
        check(foot.X==-1&&foot.Y==-1&&walker.Step!=null&&sample.Wet==0&&sample.Air==0,
            "the actual step on an unsteered route stays on land");

        var strip=Grass();
        for(int y=0;y<size;y++)if(y!=40)strip.Cells[48+y*size]=(byte)Ground.Sea;
        var world=Empty(strip);
        int origin=47+47*size;
        var start=strip.Point(origin);
        var end=strip.Point(90+47*size);
        var gate=strip.Point(47+40*size);
        check(strip.Connected(origin,49+47*size)&&!strip.LandSegment(start.X,start.Y,44.81918,16.98429)&&
              !strip.LandSegment(end.X,end.Y,start.X,start.Y)&&strip.LandSegment(gate.X,gate.Y,gate.X+64,gate.Y+32),
              "a distant opening does not legalize a straight crossing elsewhere");
        // Reproduce the initial spiral near a bank at the high-population
        // threshold. A separate pair is 14.5 px apart, inside the hard depth.
        for(int i=0;i<12;i++)world.SpawnAt(0,origin);
        world.SpawnAt(0,72+72*size);
        var near=world.SpawnAt(0,72+72*size);
        near.Y=near.FromY=near.ToY=near.Y+14.5;
        for(int i=0;i<1186;i++)world.SpawnAt(0,3+i%30+(2+i/30)*size);
        var crowd=new NarrowSweep(1200);
        world.Advance(1);crowd.Sample(world);
        bool sameBank=true;
        for(int i=0;i<12;i++){
            var pos=world.MotionAt(world.People[i]);
            int cell=strip.CellAt(pos.X,pos.Y);
            sameBank&=cell>=0&&cell%size<48&&strip.LandSegment(start.X,start.Y,pos.X,pos.Y);
        }
        world.Advance(1);crowd.Sample(world);
        check(sameBank&&crowd.Wet==0&&crowd.Air==0&&crowd.Jumps==0&&crowd.Collisions==0,
              "1200 people, twelve at one address stay on the source bank and 14.5px neighbours separate: "+crowd);
    }
    public static void Run(Rules rules,Action<bool,string> check,string output){
        SearchOrder(check);
        WaterEdges(rules,check);
        NarrowTests.Regression(rules,check);
        TwoWayTests.Regression(rules,check);
        void Test(string name,World w,int ticks,bool save=false){
            using var log=File.CreateText(Path.Combine(output,name+".csv"));
            log.WriteLine("tick,id,x,y,target,wait");
            var previous=new Dictionary<int,Motion>();
            bool safe=true,continuous=true;
            double min=1e6,jump=0,maxStep=0,sum=0;
            World? reload=null;
            for(int tick=1;tick<=ticks;tick++){
                w.Advance(1);reload?.Advance(1);
                if(save&&tick==ticks/2-2){
                    reload=Storage.Decode(Storage.Encode(w),rules);
                    check(Storage.Hash(w)==Storage.Hash(reload),name+" save mid-step");
                }
                var positions=new List<Motion>();
                foreach(var a in w.People){
                    var pos=w.MotionAt(a);
                    if(previous.TryGetValue(a.Id,out var prev)){
                        double gap=Math.Abs(pos.X-prev.X)+Math.Abs(pos.Y-prev.Y);
                        jump=Math.Max(gap,jump);
                        if(gap>.001)continuous=false;
                    }
                    var next=w.MotionAt(a,1);
                    double vx=next.X-pos.X,vy=next.Y-pos.Y;
                    maxStep=Math.Max(maxStep,Math.Sqrt(vx*vx+vy*vy));sum+=Math.Sqrt(vx*vx+vy*vy);
                    previous[a.Id]=next;
                    log.WriteLine(FormattableString.Invariant($"{tick},{a.Id},{pos.X:F6},{pos.Y:F6},{a.Target},{a.Step?.Wait}"));
                }
                for(int k=0;k<=10;k++){
                    positions.Clear();
                    foreach(var a in w.People){
                        var p=w.MotionAt(a,.1*k);
                        foreach(var q in positions){
                            double sep=Math.Max(Math.Abs(p.X-q.X)/21.5,Math.Abs(p.Y-q.Y)/27.5);
                            min=Math.Min(min,sep);
                            if(sep<.999)safe=false;
                        }
                        positions.Add(p);
                    }
                }
            }
            Console.WriteLine($"{name}: gap {min:F4} widths, discontinuity {jump:F4}, max stride {maxStep:F3}, total {sum:F2}, stops {w.People.Count(p=>p.Step?.Wait==true)}");
            check(safe,name+" 11 samples per tick");
            check(continuous,name+" no lateral snap between ticks");
            if(reload!=null)check(Storage.Hash(w)==Storage.Hash(reload),name+" deterministic continuation");
        }
        var pair=Field(rules);
        var a=Foot(pair,-160,16,160,16);var b=Foot(pair,160,16,-160,16);
        Test("opposite",pair,61);
        check(pair.Where(a).X>120&&pair.Where(b).X< -120,"both continue past each other");
        var cross=Field(rules);
        Foot(cross,-160,16,160,16);Foot(cross,0,-144,0,176);
        Test("crossing",cross,60);
        var rest=Field(rules);
        Foot(rest,-160,16,160,16);
        var rock=rest.SpawnAt(0,rest.Maps[0].CellAt(0,16));rock.Until=500;
        Test("standing",rest,60);
        check(rest.Where(rest.People[0]).X>105,"pass a stationary person");
        var path=Field(rules);var m=path.Maps[0];
        int start=m.CellAt(-256,16),end=m.CellAt(256,16);
        var l=path.SpawnAt(0,start);var r=path.SpawnAt(0,end);
        check(path.GuideWalk(l,0,end)==""&&path.GuideWalk(r,0,start)=="","real opposing routes");
        int length=(int)Math.Min(l.Until,r.Until);
        Test("road",path,length-1,true);
        check(path.Where(l).X>155&&path.Where(r).X< -155,"real routes pass");
        for(int i=0;i<length*2&&(l.Moving||r.Moving);i++)path.Advance(1);
        check(l.Act!=Work.Rejoin&&r.Act!=Work.Rejoin&&l.Act!=Work.Stroll&&r.Act!=Work.Stroll,"out and back both complete");
        // A queue fills the only way forward until its occupants leave.
        var queue=Field(rules);var qmap=queue.Maps[0];
        var visitor=queue.SpawnAt(0,qmap.CellAt(-192,16));
        var fence=new List<Actor>();
        for(int n=-5;n<=5;n++){
            var f=queue.SpawnAt(0,qmap.CellAt(0,16+28*n));
            f.X=f.FromX=f.ToX=0;f.Y=f.FromY=f.ToY=16+28*n;f.Until=5000;fence.Add(f);
        }
        check(queue.GuideWalk(visitor,0,qmap.CellAt(192,16))=="","walk towards a queue");
        long due=visitor.Until;
        for(int n=0;n<due&&visitor.Step?.Wait!=true;n++)queue.Advance(1);
        check(visitor.Step?.Wait==true&&queue.Where(visitor).X<0,"brakes before a blocked way");
        var saved=Storage.Decode(Storage.Encode(queue),rules);
        queue.Advance(4);saved.Advance(4);
        check(Storage.Hash(queue)==Storage.Hash(saved)&&visitor.Until>due,"waiting saved, arrival postponed");
        foreach(var f in fence){f.X=f.FromX=f.ToX=320;f.Step=null;}
        for(int n=0;n<due*2&&queue.Where(visitor).X<95;n++)queue.Advance(1);
        check(queue.Where(visitor).X>=95,"walk resumes after other people clear the route");

        var gate=Field(rules);
        var walker=Foot(gate,-160,16,160,16);
        var neighbours=new List<Actor>();
        foreach(int y in new[]{2,30}){
            var p=gate.SpawnAt(0,gate.Maps[0].CellAt(0,y));
            p.X=p.FromX=p.ToX=0;p.Y=p.FromY=p.ToY=y;p.Until=5000;
            if(y==2)p.Act=Work.Meditate;
            neighbours.Add(p);
        }
        bool outside=false;
        for(int i=0;i<80&&gate.Where(walker).X<105;i++){
            gate.Advance(1);
            foreach(var p in neighbours){
                var s=gate.MotionAt(p);
                if(s.X!=p.X||s.Y!=p.Y)throw new Exception("bystander displaced");
            }
            var at=gate.Where(walker);
            if(Math.Abs(at.X)<17.5)outside|=at.Y<2-15||at.Y>30+15;
        }
        check(outside&&gate.Where(walker).X>=105,"go around two stationary neighbours without moving either");
        // A completely sealed ring cannot be opened by moving a bystander.
        var ring=Field(rules);ring.Tick=1;
        var ground=ring.Maps[0];
        Actor Stand(int x,int y){
            var p=ring.SpawnAt(0,ground.CellAt(x,y));
            p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;p.Until=5000;
            p.Step=new WalkingStep{Start=ring.Tick,Site=p.Site,Target=p.Target,
                AnchorX=x,AnchorY=y,X=x,Y=y,NextX=x,NextY=y};
            return p;
        }
        var trapped=Stand(0,16);
        Stand(18,16);Stand(0,3);Stand(0,29);
        Stand(-18,3);Stand(-18,16);Stand(-18,29);
        check(ring.GuideWalk(trapped,0,ground.CellAt(192,16))=="","leave a tight ring");
        trapped.Step!.Target=trapped.Target;
        World? resume=null;
        bool steady=true;
        for(int tick=0;tick<60;tick++){
            ring.Advance(1);resume?.Advance(1);
            foreach(var p in ring.People){
                var pos=ring.MotionAt(p);
                steady&=pos.X==p.X&&pos.Y==p.Y;
            }
            if(tick==20)resume=Storage.Decode(Storage.Encode(ring),rules);
        }
        check(steady&&trapped.Step?.Wait==true,"sealed ring waits without pushing neighbours");
        check(resume!=null&&Storage.Hash(resume)==Storage.Hash(ring),"reload during a blocked step");
        var fast=Field(rules);
        Foot(fast,-160,16,160,16,16);Foot(fast,160,16,-160,16,16);
        Test("quick",fast,15);
        var group=Field(rules);
        for(int k=0;k<6;k++){Foot(group,-120-k*37,16,600-k*37,16,144);Foot(group,120+k*37,16,-600+k*37,16,144);}
        Test("group",group,120);
        check(group.People.All(p=>group.Where(p).X*Math.Sign(p.ToX)>0),"groups pass");

        // A prior peak of 17 residents leaves a larger traffic hash table than
        // a reload with 16. The second walker starts outside the first one's
        // search rectangle but hashes into it only in the smaller table.
        var original=Field(rules);var plain=original.Maps[0];
        var east=original.SpawnAt(0,plain.CellAt(0,16));
        var north=original.SpawnAt(0,plain.CellAt(64,112));
        for(int i=0;i<15;i++)original.SpawnAt(0,plain.CellAt(384,16+32*i));
        original.Advance(1);
        original.Die(original.People[^1],"测试减员");
        check(original.GuideWalk(east,0,plain.CellAt(128,16))==""&&
              original.GuideWalk(north,0,plain.CellAt(64,-80))=="","approach from separate traffic cells");
        // Fixed linear speeds of 1 and 1.5 pixels per tick.
        east.Leg=north.Leg=null;
        east.Until=north.Until=original.Tick+128;
        var restored=Storage.Decode(Storage.Encode(original),rules);
        check(Storage.Hash(original)==Storage.Hash(restored),"identical state before steering");
        original.Advance(1);restored.Advance(1);
        Console.WriteLine($"east bias live={east.Step?.Bias} reload={restored.Get(east.Id)?.Step?.Bias}, next y={east.Step?.NextY} vs {restored.Get(east.Id)?.Step?.NextY}");
        check(east.Step?.Bias==0&&restored.Get(east.Id)?.Step?.Bias==0,"ignore a remote traffic bucket collision");
        check(Storage.Hash(original)==Storage.Hash(restored),"identical steering after population drop and reload");
        original.Advance(80);restored.Advance(80);
        check(Storage.Hash(original)==Storage.Hash(restored),"identical continuation after the crossing");
    }
}
