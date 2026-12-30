using System.Diagnostics;
using WenXian.Sim;

static class AtlasTests
{
    static Region[] Make(int count,int width=96)=>Enumerable.Range(0,count).Select(i=>Region.Generate(418,i,width,width)).ToArray();
    public static void Run(Rules rules,Action<bool,string> check){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Reject(Action job,string name){
            try{job();throw new Exception(name);}catch(InvalidDataException){check(true,name);}
        }
        var cells=new HashSet<int>();
        var mountains=new HashSet<int>();
        for(int seed=1;seed<=256;seed++){
            var full=Compass.Arrange(seed,5);
            cells.Add(full[1]);
            for(int count=1;count<=5;count++){
                var withMountain=Compass.Arrange(seed,count,true);
                if(full[0]!=0||!full.Skip(1).ToHashSet().SetEquals(new[]{1,3,5,7})||
                    !withMountain.Take(count).SequenceEqual(full.Take(count))||
                    !withMountain.Take(count).SequenceEqual(Compass.Arrange(seed,count))||
                    withMountain.Distinct().Count()!=count+1||Compass.Cardinal(withMountain[^1])!=(count<5))
                    throw new Exception("人界优先四正方位，山界使用空位");
                if(count==5)mountains.Add(withMountain[^1]);
            }
        }
        check(cells.SetEquals(new[]{1,3,5,7})&&mountains.SetEquals(new[]{2,4,6,8}),"人界随机使用四正方位，四正占满后山界随机使用斜向");
        var regions=Make(5);
        var linked=new World(418,300,rules,maps:regions,start:3,linkMaps:true);
        var detached=new World(418,300,rules,maps:regions,start:3);
        check(linked.Maps[0].Name=="中州"&&linked.Bearings[0]==0&&linked.People.All(p=>linked.Area[p.Site]==3)
            &&linked.State==detached.State&&detached.Gates.Count==0,"central map independent of spawn and simulation RNG");
        int from=linked.LandSpot(3);
        check(linked.Gates.Count==0&&!linked.AddGate(from,0)&&linked.Next(new Actor{Site=from},0)<0,"automatic and manual gates are disabled");
        var saved=Round(linked);
        check(saved.Bearings.SequenceEqual(linked.Bearings)&&saved.Gates.Count==0,"no gates on reload");
        saved.Bearings[1]=saved.Bearings[2];
        Reject(()=>Round(saved),"reject two maps in one direction");
        var metric=Enumerable.Range(0,4).Select(_=>Region.Generate(1,0,48,48,pixels:Enumerable.Repeat((byte)1,48*48).ToArray())).ToArray();
        var grid=new World(418,0,rules,maps:metric);
        grid.Bearings=[0,1,5,2];grid.BuildAtlas();
        int mid=grid.LandSpot(0),north=grid.LandSpot(1),south=grid.LandSpot(2),ne=grid.LandSpot(3);
        check(grid.Distance(mid,north)==80&&grid.Distance(north,south)==160&&grid.Distance(mid,ne)==114&&grid.Distance(ne,mid)==114,
            "flight uses compass geometry rather than list ordering");
        Reject(()=>new World(1,100,rules,maps:[]),"zero maps rejected");
        Reject(()=>new World(1,100,rules,maps:[..Make(5),Make(1)[0]]),"six maps rejected");
        Reject(()=>Region.Generate(418,0,5001,48),"width above 5000 rejected");
        Reject(()=>Region.Generate(418,0,48,5001),"height above 5000 rejected");
        Reject(()=>Region.Generate(418,0,47,5000),"width below 48 rejected");
        Region.Dimensions(5000,5000);
        check(Region.Sizes.Select(p=>p.Side).SequenceEqual(new[]{128,512,1000,2500,5000})&&
            Region.Sizes.Select(p=>p.Name).Distinct().Count()==5,"five world sizes including 5000 square");
        Reject(()=>new World(1,10001,rules),"world population cap");
        var ocean=Region.Generate(418,0,48,48,pixels:new byte[48*48]);
        Reject(()=>new World(418,300,rules,maps:[ocean,Make(1)[0]]),"all-sea origin rejected without redistribution");
        var islands=new World(418,0,rules,maps:[ocean,regions[1],ocean,regions[3]],start:3,linkMaps:true);
        check(islands.Gates.Count==0&&!islands.AddGate(islands.LandSpot(1),islands.LandSpot(3)),"no links between outer islands");
        for(int i=1;i<=5;i++){
            var w=new World(418,300,rules,maps:Make(i),start:i-1);
            check(w.Maps.Length==i&&w.People.All(a=>w.OnMap(a)==i-1&&w.Area[a.Birthplace]==i-1&&a.Arts.Count==0),"single origin for "+i+" maps");
            check(w.Maps.All(m=>m.Wild&&m.Habitable>0),"procedural terrain "+i);
        }
        var maps=Make(3);
        var snapshot=Make(3);
        check(maps.Zip(snapshot).All(p=>p.First.Cells.SequenceEqual(p.Second.Cells))&&
            !maps[0].Cells.SequenceEqual(maps[1].Cells),"independent deterministic maps");
        var s=new World(418,0,rules,new(rules.Default){["crossChance"]=0,["risk"]=0,["stipend"]=0},maps);var a=s.SpawnOnLand();int origin=a.Site;
        int c=s.LandSpot(2);
        for(int i=1;i<300;i++)s.SpawnOnLand();
        s.Star(a);
        check(!s.Send(a,c,false)&&!s.AddGate(0,1),"no free crossing or same-map gate");
        s.Promote(a,true);
        check(!s.Send(a,c,false)&&!s.AddGate(0,c)&&s.Crossings.Count==0,"foundation stays on the origin map");
        s.Promote(a,true);
        check(s.Send(a,c,false)&&a.Mode==Way.Flight,"direct flight after core formation");
        s.Advance(a.Until/2);var resumed=Round(s);
        check(s.People.Count(x=>s.OnMap(x)==0)==299&&s.OnMap(a)<0&&s.Crossings.Single().End<0&&s.Tick==resumed.Tick&&
            resumed.Get(a.Id)!.Until==a.Until&&Storage.Hash(s)==Storage.Hash(resumed),"299 local + one in flight, exact remaining time");
        var cut=Round(s);
        check(!cut.RemoveGate(1)&&cut.Passage(cut.Get(a.Id)!) is {Mode:Way.Flight},"there is no portal to interrupt a flight");
        var killed=Round(s);var ghost=killed.Get(a.Id)!;
        killed.SeedHistoricalArt(ghost);var publicArt=killed.Laws[^1];
        killed.Die(ghost,"寿尽");bool leftRelic=publicArt.Shrine==origin;killed.Advance(80);
        check(killed.Crossings.Single().Result=="途中身故"&&killed.Books.Single().Story.Contains("途中")&&leftRelic&&
            killed.People.Count==299&&killed.Get(ghost.Id)==null,"in-transit death, relic and biography");
        long remaining=a.Until-s.Tick;s.Advance(remaining);resumed.Advance(remaining);
        check(Storage.Hash(s)==Storage.Hash(resumed)&&a.Site==c&&a.Birthplace==origin&&s.Crossings.Single().Result=="抵达"&&
            a.History.Count(f=>f.Type==Deed.Cross)==1&&a.History.All(f=>f.Type!=Deed.Reach)&&s.OnMap(a)==2,"one crossing shared at arrival");
        var grounded=Round(s);
        check(s.Range(a)==400&&a.Arts.Count==1&&s.SetActive(a,a.Arts[0],false)&&s.Range(a)==400,"core formation grants natural escape even with foundation manual suspended");
        int distance=s.Distance(c,origin);
        s.Apply(rules,new(s.Config){["escape2"]=distance-1});
        check(!s.CanFly(a,origin),"falls one li short after layout changes");
        s.Apply(rules,new(s.Config){["escape2"]=distance});
        check(!s.CanFly(a,origin)&&a.EscapeSpent==s.Crossings.Single().Distance,
            "a new range setting does not erase the previous crossing");
        long rest=(long)Math.Ceiling(a.EscapeSpent*World.Year/s.FlightPerYear(a));
        a.Until=s.Tick+rest+1;s.Advance(rest);
        a.Spirit=0;int balance=a.Stones;
        check(s.CanFly(a,origin)&&s.Send(a,origin,false)&&a.Mode==Way.Flight,"direct flight at exact boundary");
        var flown=Round(s);var flyer=flown.Get(a.Id)!;flown.Advance(flyer.Until-flown.Tick);
        check(flyer.Site==origin&&flyer.Spirit==0&&flyer.Stones==balance,$"flight free across restore site={flyer.Site}/{origin} spirit={flyer.Spirit}, stones={flyer.Stones}/{balance}");
        var high=grounded.Get(1)!;grounded.Promote(high,true);
        check(grounded.Send(high,origin,false)&&high.Mode==Way.Flight&&grounded.Range(high)==900,"Yuan Ying flies without art");
        var other=new World(418,0,rules,maps:maps);
        var p=other.SpawnOnLand();int dest=other.LandSpot(2);
        int entrance=other.Locate(0,other.Maps[0].FindLand(0));
        check(!other.AddGate(entrance,dest)&&!other.Send(p,dest,false)&&!p.Moving,"no indirect transfer through a local point");
        other.Advance(1000);
        check(other.OnMap(p)==0&&other.Crossings.Count==0&&other.Maps.All(m=>m.Seasons==20&&m.Harvest>0),"unviewed worlds still evolve");
        var imported=Region.Generate(123,0,48,48,pixels:Enumerable.Repeat((byte)1,48*48).ToArray());
        const int west=48*24+6,east=48*24+40;
        var terrain=new World(123,0,rules,maps:[imported]);
        int[]? Route()=>new LandSearch().Find(terrain.Maps[0],west,east,0,int.MaxValue);
        double Length(int[] path)=>new Trail(0,1,Way.Field,path,imported.Width).Length;
        var original=Route()!;
        var edit=(byte[])imported.Cells.Clone();for(int j=10;j<40;j++)edit[24+48*j]=3;
        terrain.Reshape(0,edit);
        check(Route() is {} path&&Length(path)>Length(original)&&path.All(terrain.Maps[0].Land)
            &&Round(terrain).Maps[0].Cells.SequenceEqual(edit),"brush reroutes, import embedded in save");
        for(int j=0;j<48;j++)edit[24+48*j]=3;
        terrain.Reshape(0,edit);
        check(Route()==null&&!terrain.Send(terrain.SpawnAt(0,west),terrain.Locate(0,east),false),"no land path through a ridge");
        var travelling=new World(1,0,rules,maps:[imported]);var visitor=travelling.SpawnAt(0,west);
        check(travelling.Send(visitor,travelling.Locate(0,east),false),"begin a field journey");
        travelling.Reshape(0,edit);
        check(Storage.Hash(travelling)==Storage.Hash(Round(travelling)),"terrain edit during a journey reloads consistently");
        var lowered=new World(418,3,rules,maps:Make(2));
        lowered.Apply(rules,new(lowered.Config){["population"]=2});
        bool refused=false;
        try{lowered.Spawn(lowered.LandSpot(1));}catch(InvalidOperationException){refused=true;}
        check(refused&&lowered.People.Count==3,"lowering shared cap does not kill actors or grant a second quota");
        var transit=new World(418,0,rules,maps:Make(3));
        var pass=transit.SpawnOnLand();var hub=transit.LandSpot(1);var last=transit.LandSpot(2);
        check(!transit.AddGate(0,hub)&&!transit.AddGate(hub,last)&&!transit.Send(pass,last,false),"no multi-hop gate chain");
        transit.Promote(pass,true);transit.Promote(pass,true);
        transit.Send(pass,last,false);transit.Advance(pass.Until);
        check(pass.Site==last&&transit.Area[pass.Birthplace]==0&&transit.Crossings.Single() is {Mode:Way.Flight,Result:"抵达"},"direct flight has one history entry");
        var noStar=Round(transit);var anonymous=noStar.Get(pass.Id)!;noStar.Star(anonymous);noStar.Star(anonymous);
        noStar.Die(anonymous,"天命既终");check(noStar.Books.Count==0,"unstarred after crossing never receives a book");
        var land=Enumerable.Repeat((byte)Ground.Grass,64*64).ToArray();
        var wild=new World(418,0,rules,new(rules.Default){["crossChance"]=100,["short"]=100,["long"]=100,["sectChance"]=0,["settle"]=0,["visitors"]=0},
            [Region.Generate(418,0,64,64,pixels:land),Region.Generate(418,1,64,64,pixels:land)],linkMaps:true);
        check(wild.Gates.Count==0&&!wild.Destinations(1).Any(),"an empty wild world has no portal landing");
        for(int i=0;i<16;i++){
            var explorer=wild.SpawnAt(0,128+i*37,new BirthPlan{Goal=1,Type=7,Roots=1});
            wild.Promote(explorer,true);wild.Promote(explorer,true);
        }
        for(int i=0;i<10&&wild.Crossings.Count==0;i++)wild.Advance(World.Year);
        check(wild.Crossings.Any(t=>wild.Area[t.To]==1)&&wild.Crossings.All(t=>t.Mode==Way.Flight&&t.Distance<=400)&&
            Round(wild).Gates.Count==0,"wild explorers can still discover an uninhabited map by direct flight");
        var group=new World(418,300,rules,maps:Make(3));
        foreach(var pilot in group.People.Take(40)){group.Promote(pilot,true);group.Promote(pilot,true);}
        group.Apply(rules,new(group.Config){["crossChance"]=100,["short"]=100,["long"]=100});
        group.Advance(1800);var replay=Round(group);
        group.Advance(1200);for(int k=0;k<240;k++)replay.Advance(5);
        check(group.Crossings.Count>0&&group.Crossings.All(c=>c.Mode==Way.Flight)&&Storage.Hash(group)==Storage.Hash(replay),"autonomous migration and multi-map replay");
    }
    public static int LaunchWave(World s,int dest,int count){
        for(int i=0;i<count;i++){
            var a=s.SpawnOnLand();s.Promote(a,true);s.Promote(a,true);
            if(!s.Send(a,dest,false)||a.Mode!=Way.Flight)throw new Exception("flight wave departure");
        }
        return checked((int)s.People[0].Until);
    }
    public static void CheckWaveSave(Rules rules,Action<bool,string> check){
        var live=new World(418,0,rules,maps:Make(5));
        int dest=live.LandSpot(4);
        long due=LaunchWave(live,dest,10000);
        live.Advance(due-1);
        var restored=Storage.Decode(Storage.Encode(live),rules);
        live.Advance(1);restored.Advance(1);
        check(restored.Crossings.Count==10000&&restored.People.All(p=>p.Site==dest&&p.Trips==1&&p.History.Count(f=>f.Type==Deed.Cross)==1)
            &&Storage.Hash(live)==Storage.Hash(restored),"10000 arrivals unchanged after loading one tick before deadline");
        live.Advance(400);restored.Advance(400);
        check(Storage.Hash(live)==Storage.Hash(restored),"10000-person return wave matches after restore");
    }
    public static void Scale(Rules rules,string output){
        var rows=new List<string>{"maps,width,people,layout,build_ms,mean_step_ms,p95_ms,worst_ms,working_MiB,save_bytes,save_ms,read_ms,route_rows,crossings"};
        foreach(int n in new[]{1,5})foreach(int pop in new[]{300,1000,3000,5000,10000})
        foreach(string layout in n==5&&pop==10000?new[]{"origin","spread","burst"}:new[]{"origin"}){
            GC.Collect();GC.WaitForPendingFinalizers();
            var watch=Stopwatch.StartNew();var s=new World(418,layout=="origin"?pop:0,rules,maps:Make(n,999));
            if(layout=="spread")for(int j=0;j<pop;j++)s.Spawn(s.LandSpot(j%n));
            if(layout=="burst"){
                LaunchWave(s,s.LandSpot(4),pop);
            }
            long build=watch.ElapsedMilliseconds;var times=new double[600];
            for(int j=0;j<times.Length;j++){watch.Restart();s.Advance(1);times[j]=watch.Elapsed.TotalMilliseconds;}
            Array.Sort(times);long mem=Environment.WorkingSet>>20;
            watch.Restart();var data=Storage.Encode(s);long save=watch.ElapsedMilliseconds;
            watch.Restart();var read=Storage.Decode(data,rules);long load=watch.ElapsedMilliseconds;
            if(read.People.Count!=pop||s.People.Count!=pop||Storage.Hash(read)!=Storage.Hash(s))throw new Exception("invalid scale round trip");
            rows.Add($"{n},999,{pop},{layout},{build},{times.Average():F4},{times[570]:F4},{times[^1]:F4},{mem},{data.Length},{save},{load},{s.RoutesComputed},{s.Crossings.Count}");
            Console.WriteLine(rows[^1]);File.WriteAllLines(Path.Combine(output,"scale.csv"),rows);
        }
    }
}
