using Godot;
using WenXian.Sim;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace WenXian.Game;

public partial class Main {
    // Count process callbacks even while the worker owns the simulation.
    // Only its TickCompleted callback touches ticks until Result() returns.
    sealed class LargeRun {
        public readonly List<double> Frames=new(1024),Maps=new(1024),Draws=new(1024);
        public readonly List<(long tick,double ms)> Ticks=new(2048);
        public ulong Start,Previous,LastMap;
        public long First;
        public double Debt;
        readonly ulong[] costs=new ulong[7];
        ulong mark;
        public void Mark(int i){
            ulong now=Time.GetTicksUsec();
            if(i>0)costs[i]+=now-mark;
            mark=now;
        }
        public void Frame(ulong now){
            if(Start==0)return;
            Frames.Add((now-Previous)*.001);Previous=now;
        }
        public void Draw(ulong start){
            if(Start==0)return;
            ulong end=Time.GetTicksUsec();
            Draws.Add((end-start)*.001);
            if(LastMap!=0)Maps.Add((end-LastMap)*.001);
            LastMap=end;
        }
        public void Step(long tick,long before)=>Ticks.Add((tick,Stopwatch.GetElapsedTime(before).TotalMilliseconds));
        public void WriteSamples(string dir){
            // The simulation worker has handed the world back. Keep disk I/O
            // and sorting out of the measured interval.
            System.IO.File.WriteAllLines(System.IO.Path.Combine(dir,"steps.csv"),
                Ticks.Select(t=>FormattableString.Invariant($"{t.tick},{t.ms:F6}")).Prepend("tick,advance_ms"));
            System.IO.File.WriteAllLines(System.IO.Path.Combine(dir,"frames.csv"),
                Frames.Select(t=>FormattableString.Invariant($"{t:F4}")).Prepend("process_gap_ms"));
            System.IO.File.WriteAllLines(System.IO.Path.Combine(dir,"map.csv"),
                Maps.Select(t=>FormattableString.Invariant($"{t:F4}")).Prepend("map_gap_ms"));
        }
        public void Begin(long tick,double debt,ulong now){
            First=tick;Debt=debt;Start=Previous=now;LastMap=0;
            Frames.Clear();Maps.Clear();Draws.Clear();Ticks.Clear();
            Array.Clear(costs);
        }
        public void Report(string label,long tick,double carry,int shown){
            double seconds=(Previous-Start)/1e6;
            static double P95(List<double> list){
                list.Sort();return list.Count==0?0:list[(list.Count-1)*95/100];
            }
            GD.Print($"LARGE {label} tick={First}:{tick} seconds={seconds:F3} tps={(tick-First)/seconds:F2} debt={Debt:F2}:{carry:F2} fps={Frames.Count/seconds:F2} frame95={P95(Frames):F2} worst={Frames.Max():F2} map_hz={Draws.Count/seconds:F2} map95={P95(Maps):F2} map_max={Maps.DefaultIfEmpty().Max():F2} draw_avg={Draws.DefaultIfEmpty().Average():F2} draw95={P95(Draws):F2} sim_ms={Ticks.Sum(t=>t.ms):F1} month_ms={Ticks.Where(t=>t.tick%World.Month==0).Sum(t=>t.ms):F1} tick_max={Ticks.Select(t=>t.ms).DefaultIfEmpty().Max():F2} shown={shown} MiB={System.Environment.WorkingSet>>20}");
            GD.Print("LARGE average_us people/terrain/indicators/scene/labels/hud ",
                string.Join(" ",costs.Skip(1).Select(c=>c/(ulong)Math.Max(1,Draws.Count))));
            Start=0;
        }
    }
    LargeRun? largeRun;
    int largePhase,largeMoves;
    ulong largeReady;
    bool largeNear,largeCheck,largeSerial,largeClash;
    bool monthBench;
    double maxMonthBacklog;
    int duelsAtMonth;
    // Optional synthetic load on the same generated terrain. Keep it
    // separate from the normal placement run and its camera comparison.
    void PrepareLargeClash(){
        world.Advance(World.Month-1);
        foreach(var group in world.People.GroupBy(a=>a.Site)){
            var people=group.ToArray();
            for(int i=0;i<people.Length;i++){
                var a=people[i];
                for(int j=1;j<=16&&j<people.Length;j++){
                    var b=people[(i+j)%people.Length];
                    a.Links.TryAdd(b.Id,new(){Talked=new(a.Site,world.Tick),Like=36,Trust=24});
                    b.Links.TryAdd(a.Id,new(){Talked=new(a.Site,world.Tick),Like=36,Trust=24});
                }
                if(i%2==1&&world.ActiveDuels.Count<256)
                    world.Challenge(people[i-1],a,DuelMotive.Spar);
            }
        }
        int links=world.People.Sum(a=>a.Links.Count);
        Expect(links>=200000&&world.ActiveDuels.Count>=100,
            $"before settlement, {links} directed links and {world.ActiveDuels.Count} duels");
        worker!.TickCompleted=(tick,before)=>{
            largeRun!.Step(tick,before);
            if(tick==World.Month)duelsAtMonth=world.ActiveDuels.Count;
        };
    }
    void CheckLargeProjection(){
        // No advance during these checks. Compare both views of the same
        // committed step, including stride, depth ties, and pick order.
        var eye=camera;float scale=zoom;
        var saved=(speed,carry,sceneFrame,current);
        try{
            speed=1;
            foreach(bool reuse in new[]{false,true})foreach(bool near in new[]{false,true}){
                ForgetCandidates();
                if(near)Locate(world.People[0].Site);
                else SwitchMap(0);
                scheduledSteps=reuse?0:1;
                carry=.15;
                if(reuse){
                    // Settle the visible fringe, then advance only the visual
                    // fraction, just like a second frame of a 1x tick.
                    GatherPeople();ForgetCandidates();GatherPeople();
                    sceneFrame++;carry=.88;scheduledSteps=1;
                }
                GatherPeople();
                if(reuse)Expect(candidateScene==sceneFrame+1&&candidateWorld==world,
                    "same-tick projection cache is active");
                var sample=agents.ToArray();
                var totals=counts.ToArray();var local=locals.ToArray();
                var sites=busySites.ToArray();bool dotsVisible=dotsOnly;
                largeSerial=true;
                GatherPeople();
                Expect(agents.SequenceEqual(sample)&&counts.SequenceEqual(totals)&&locals.SequenceEqual(local)&&
                    busySites.SetEquals(sites),$"serial projection and counts agree at zoom {zoom}, {agents.Count} agents");
                if(dotsVisible){
                    OrderCrowd();
                    for(int i=0;i<agents.Count;i++){
                        var (v,p,_,_)=orderedAgents[i];
                        if(orderedDots[i]!=new MapDot(v,FootDelta(p),p.Id))throw new Exception($"map dot {i}");
                    }
                    Expect(dotCount==agents.Count,"depth order, picking IDs and strides agree");
                }
                largeSerial=false;
            }
        }finally{
            ForgetCandidates();largeSerial=false;scheduledSteps=-1;camera=eye;zoom=scale;
            (speed,carry,sceneFrame,current)=saved;
        }
    }
    void LargePlayProbe(){
        try{
            ulong now=previousProcessAt;
            if(largeRun==null){
                var args=OS.GetCmdlineUserArgs();
                largeNear=args.Contains("--large-near");largeCheck=args.Contains("--large-check");
                largeClash=args.Contains("--large-clash");
                monthBench=args.Contains("--month-bench");
                bool natural=monthBench&&!largeClash&&args.Contains("--month-natural");
                Engine.MaxFps=60;speedLimit=20;showFps=true;
                world=natural?new World(418,10000,rules,maps:[Region.Generate(418,0,999,999)]):
                    new World(418,0,rules,maps:[Region.Generate(418,0,5000,5000)],greatWild:true);
                CheckCaptureMap("large-play");
                var m=world.Maps[0];
                var random=new Random(418);
                dropSize=100;
                for(int i=0;world.People.Count<10000&&i<2000;i++){
                    Footprint(m,random.Next(m.Cells.Length));
                    foreach(int cell in landingCells){
                        // Sparring requires a shared site. In the stress
                        // run only, concentrate each drop on its first cell.
                        world.SpawnAt(0,largeClash?landingCells[0]:cell);
                        if(world.People.Count==10000)break;
                    }
                }
                Expect(world.People.Count==10000,"10000 people placed in groups of up to 100");
                if(natural)world.Advance(2*World.Month);
                EnterWorld();Speed(0);toastLife=0;pointer=new(1320,52);
                if(largeNear)Locate(world.People[0].Site);
                GD.Print($"LARGE START seed=418 size={m.Width}x{m.Height} population={world.People.Count} mines={world.Mines.Count} zoom={zoom} window={GetWindow().Size} vsync={VSyncEnabled}");
                largeRun=new();worker??=new TimelineWorker();worker.TickCompleted=largeRun.Step;
                if(largeClash){
                    PrepareLargeClash();
                    largePhase=3;
                }
                if(monthBench)largePhase=3;
                largeReady=Time.GetTicksUsec()+2_000_000;return;
            }
            if(now<largeReady)return;
            if((largeClash||monthBench)&&largeRun.Start==0)Speed(5);
            string label=largePhase switch{0=>"pause",1=>"brush",_=>$"x{speed}"};
            if(largeRun.Start==0)largeRun.Begin(world.Tick,carry,now);
            if(monthBench){
                if(speed!=5)throw new Exception("Month benchmark requires 5x playback");
                maxMonthBacklog=Math.Max(maxMonthBacklog,carry);
                if(now-largeRun.Start<20_000_000UL)return;
                largeRun.WriteSamples(capture);
                GD.Print($"MONTH BENCH population={world.People.Count} peak_carry={maxMonthBacklog:F3} month_count={largeRun.Ticks.Count(t=>t.tick%World.Month==0)}");
            }
            if(largePhase==1&&largeMoves<36){
                var pos=new Vector2(495+13*largeMoves,450)+Position;
                using InputEvent ev=largeMoves==0?new InputEventMouseButton{Position=pos,GlobalPosition=pos,ButtonIndex=MouseButton.Left,Pressed=true,ButtonMask=MouseButtonMask.Left}
                    :new InputEventMouseMotion{Position=pos,GlobalPosition=pos,ButtonMask=MouseButtonMask.Left};
                GetViewport().PushInput(ev,true);largeMoves++;return;
            }
            if(largePhase!=1&&now-largeRun.Start<(largePhase==0?1_500_000UL:5_000_000UL))return;
            Expect(largeRun.Ticks.Count==world.Tick-largeRun.First,"worker tick count agrees with elapsed world ticks");
            largeRun.Report(label,world.Tick,carry,rendered.Count);
            if(largePhase==0){
                // A close-up may be entirely forest. The landing cell is
                // guaranteed walkable, so a water stroke always changes it.
                Press(Key.B);Press(largeNear?Key.Key1:Key.Key3);sizeIndex=diameters.Length-1;
            }else if(largePhase==1){
                using var up=new InputEventMouseButton{Position=new Vector2(950,450)+Position,ButtonIndex=MouseButton.Left};
                GetViewport().PushInput(up,true);
                Expect(terrainBrush!.Changed>0,"continuous terrain stroke "+terrainBrush.Changed);
                Press(Key.Z,true);Press(Key.Escape);
                Expect(view==Page.Game&&world.Tick==0,"discard entire brush preview");
                Speed(1);
            }else if(largePhase<5&&!largeClash&&!monthBench)Speed(largePhase switch{2=>5,3=>10,_=>20});
            else{
                Speed(0);
                if(largeClash)Expect(duelsAtMonth>0,$"{duelsAtMonth} duels active at tick {World.Month}");
                if(largeCheck){
                    CheckLargeProjection();
                    long target=monthBench?1200:2500;
                    Expect(world.Tick<=target,"fixed comparison tick");
                    world.Advance(target-world.Tick);
                    GD.Print($"LARGE HASH tick={world.Tick} hash={Storage.Hash(world)}");
                    var copy=Storage.Decode(Storage.Encode(world),rules);
                    world.Advance(World.Month);copy.Advance(World.Month);
                    Expect(Storage.Hash(world)==Storage.Hash(copy),"large world save and continue");
                    if(monthBench)GD.Print($"MONTH CONTINUE tick={world.Tick} hash={Storage.Hash(world)}");
                }
                GD.Print("LARGE COMPLETE");running=false;GetTree().Quit();return;
            }
            largePhase++;largeReady=Time.GetTicksUsec()+1_000_000;
        }catch(Exception ex){GD.PrintErr("LARGE FAILED ",ex);running=false;GetTree().Quit(2);}
    }
}
