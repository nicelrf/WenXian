using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    const string NarrowCounts="population,en_route,stepping,delayed,rendered,feet_in_view,markers";
    readonly List<string> narrowResults=["speed,seconds,frames,fps,map_frames,map_fps,p95_ms,max_ms,map_p95_ms,map_max_ms,start_tick,end_tick,ticks,ticks_per_second,target_ticks_per_second,"+NarrowCounts];
    readonly List<string> narrowSamples=[];
    readonly List<(ulong usec,int scene)> narrowFrames=[];
    int narrowRate,narrowFirstScene;
    long narrowFirstTick;
    int narrowSeconds=12;
    double firstDebt,peakDebt;
    ulong narrowReady,narrowStart;
    readonly HashSet<int> narrowFromLeft=[];
    int narrowPhotoAfter,narrowPresented;
    bool narrowMarkSides,narrowCheckpoint,narrowVertical;

    // The game can keep drawing the previous geometry while the worker simulates.
    // Count those frames separately from fresh maps. Never read the model here.
    void NarrowFrame(){
        if(narrowStart!=0)narrowFrames.Add((Time.GetTicksUsec(),sceneFrame));
        else narrowPresented=sceneFrame;
    }
    void PrepareBanks(int rate){
        // Both speeds start at the same saved tick. This file is only
        // read by the explicit capture scenario, never from player slots.
        world=narrowCheckpoint
            ?Storage.Read(System.IO.Path.Combine(capture,"checkpoint.wxs"),rules)
            :command=="two-way"?NarrowField.Create(rules,twoWay:true):NarrowField.Create(rules);
        EnterWorld();SwitchMap(0);Speed(0);
        var m=world.Maps[0];
        if(command=="two-way"){
            // Remember origins before any rerouting. A step can be sideways or stationary.
            narrowFromLeft.Clear();
            if(m.Width!=NarrowField.Size||m.Height!=NarrowField.Size)throw new Exception("unexpected fixture size");
            // Vertical fixtures run from bottom left to top right. The centre
            // point itself is walkable along both bridge orientations.
            narrowVertical=!m.Land((NarrowField.Left+1)*m.Width+NarrowField.Left-10);
            foreach(var p in world.People){
                if(narrowCheckpoint){
                    int goal=world.Cell(p.Moving?p.Target:p.Site);
                    int far=narrowVertical?NarrowField.Size-goal/m.Width:goal%m.Width;
                    if(far>=NarrowField.Right)narrowFromLeft.Add(p.Id);
                    else if(far>NarrowField.Left)throw new Exception($"bad destination for {p.Id}");
                    continue;
                }
                if(!p.Moving||p.Since!=0||p.Route is not {Cells.Length:>1} path)throw new Exception($"missing initial route for {p.Id}");
                int from=path.Cells[0]%m.Width,to=path.Cells[^1]%m.Width;
                if(from<=NarrowField.Left&&to>=NarrowField.Right)narrowFromLeft.Add(p.Id);
                else if(from<NarrowField.Right||to>NarrowField.Left)throw new Exception($"bad crossing for {p.Id}");
            }
            if((!narrowCheckpoint&&world.Tick!=0)||world.People.Count!=10000||narrowFromLeft.Count!=5000)
                throw new Exception("expected 5000 routes from each bank");
            GD.Print($"NARROW two-way {rate}x tick={world.Tick} from_left=5000 from_right=5000 vertical={narrowVertical}");
        }
        int center=(NarrowField.Left+NarrowField.Right)/2;
        var pt=m.Point(center+NarrowField.Row*m.Width);
        camera=new(pt.X,pt.Y);zoom=.52f;pointer=new(510,566);toastLife=0;
    }
    bool seatedLoad;
    // Capture-only stress fixture. Each of the 1,250 groups has eight places.
    // Offset the stop clocks so the same jump sees greetings, turns and sips.
    void LoadSeatedCrowd(){
        var map=Region.Generate(418,0,160,160,pixels:Enumerable.Repeat((byte)Ground.Grass,160*160).ToArray());
        world=new World(418,0,rules,maps:[map]);
        EnterWorld();camera=Godot.Vector2.Zero;zoom=.4f;labels=false;toastLife=0;pointer=new(1379,40);
        ReadOnlySpan<RambleAct> scenes=[RambleAct.Talk,RambleAct.Tea,RambleAct.Chess,RambleAct.Qin,
            RambleAct.Poetry,RambleAct.Picnic,RambleAct.Paint,RambleAct.Shade];
        for(int i=0;i<1250;i++){
            double x=(i%50-24.5)*64,y=(i/50-12)*76;
            int cell=map.CellAt(x,y);
            long start=-(i*403%3400);
            var o=new Outing{Kind=OutingKind.Ramble,Stage=OutingStage.Pause,Stop=1,
                Activity=scenes[i%scenes.Length],PauseStart=start,Deadline=start+4500};
            o.Route.Add(world.Locate(0,cell));world.Outings.Add(o);
            for(int k=0;k<8;k++){
                // The walking solver uses larger clearances than a seated
                // figure. Start from eight legal stops around a free centre.
                var a=world.SpawnAt(0,cell);int slot=k<4?k:k+1;
                if(k==0)o.Showman=o.Leader=a.Id;
                o.Members.Add(a.Id);a.Party=o;a.Act=k==0?Work.Invite:Work.Keep;
                a.X=x+21*(slot%3-1);a.Y=y+21*(slot/3-1);a.Since=start;a.Until=o.Deadline;
            }
        }
        GD.Print("SEATED CROWD 1250 groups x 8");
    }
    void NarrowStage(int rate){
        if(command is "ramble-10000" or "ramble-switch"){
            seatedLoad=OS.GetCmdlineUserArgs().Contains("--seated-parties");
            if(seatedLoad)LoadSeatedCrowd();else LoadCrowd();
            Speed(0);
            if(world.Outings.Count!=(seatedLoad?1250:2000)||world.People.Count!=10000)throw new Exception("incorrect touring population");
        }else PrepareBanks(rate);
        narrowRate=rate;
        narrowSamples.Clear();narrowSamples.Add("seconds,tick,frames,map_frames,"+NarrowCounts);
        narrowFrames.Clear();
        // Let world generation and the first terrain draw finish while paused.
        narrowReady=Time.GetTicksUsec()+500_000;
        QueueRedraw();
    }
    string NarrowHeadcount(){
        int routes=0,stepping=0,delayed=0,inside=0,markers=0;
        foreach(var p in world.People){
            if(!p.Moving)continue;
            routes++;
            if(!world.WalkingNow(p))continue;
            var step=p.Step!;
            if(step.X!=step.NextX||step.Y!=step.NextY)stepping++;
            // A short avoidance step can also delay the journey clock.
            if(step.Wait)delayed++;
        }
        foreach(var (v,_,tiny) in rendered){
            if(v.X>=0&&v.X<1440&&v.Y>=0&&v.Y<900)inside++;
            if(tiny)markers++;
        }
        return $"{world.People.Count},{routes},{stepping},{delayed},{rendered.Count},{inside},{markers}";
    }
    void NarrowNext(){
        narrowPhotoAfter=0;narrowMarkSides=false;
        if(narrowRate==1){NarrowStage(5);return;}
        Speed(0);running=false;GD.Print("NARROW COMPLETE");GetTree().Quit();
    }
    void NarrowCloseup(){
        // Leave the timed run untouched. On slow machines let the fronts reach
        // the crossing before pausing, then wait for fresh, presented map frames.
        if(Time.GetTicksUsec()>narrowReady)throw new TimeoutException("no fresh close-up of the crossing");
        if(speed>0){
            if(world.Tick<120)return;
            Speed(0);carry=0;zoom=3.6f;
            narrowPhotoAfter=sceneFrame+3;QueueRedraw();return;
        }
        if(narrowPresented<narrowPhotoAfter){QueueRedraw();return;}
        if(narrowMarkSides){Snapshot($"narrow-{narrowRate}x-sides");NarrowNext();return;}
        var m=world.Maps[0];
        if(textured!=m||sceneryZoom!=zoom||sceneryCamera!=camera||!floor.Visible)
            throw new Exception("close-up terrain not ready");
        int left=0,right=0,bridgeLeft=0,bridgeRight=0;
        foreach(var (foot,id,tiny) in rendered){
            if(foot.X<0||foot.X>=1440||foot.Y<100||foot.Y>=800)continue;
            var pos=world.Where(world.Get(id)!);
            if(tiny||Screen(pos.X,pos.Y).DistanceTo(foot)>.05f)throw new Exception($"incorrect close-up foot for {id}");
            bool fromLeft=narrowFromLeft.Contains(id);
            if(fromLeft)left++;else right++;
            int c=m.CellAt(pos.X,pos.Y);
            int side=narrowVertical?c%m.Width:c/m.Width;
            int along=narrowVertical?NarrowField.Size-c/m.Width:c%m.Width;
            if(side!=NarrowField.Row||along<=NarrowField.Left||along>=NarrowField.Right)continue;
            if(fromLeft)bridgeLeft++;else bridgeRight++;
        }
        if(left==0||right==0)throw new Exception("missing one side of the close-up");
        GD.Print($"NARROW close {narrowRate}x tick={world.Tick} visible_from_left={left} visible_from_right={right} bridge_from_left={bridgeLeft} bridge_from_right={bridgeRight}");
        Snapshot($"narrow-{narrowRate}x-close");
        narrowMarkSides=true;narrowPhotoAfter=sceneFrame+2;QueueRedraw();
    }
    void DrawNarrowSides(){
        var left=new Color("ffb445");var right=new Color("56eaff");
        foreach(var (foot,id,_) in rendered){
            if(foot.X<0||foot.X>=1440||foot.Y<100||foot.Y>=800)continue;
            DrawCircle(foot,7,dark);DrawCircle(foot,4.5f,narrowFromLeft.Contains(id)?left:right);
        }
        Fill(28,659,210,114,new Color("102732eb"));
        T(45,688,$"第 {world.Tick} 刻 · 出发岸",18,white);
        DrawCircle(new(52,715),5,left);T(68,721,narrowVertical?"左下岸出发":"左上岸出发",18,left);
        DrawCircle(new(52,746),5,right);T(68,752,narrowVertical?"右上岸出发":"右下岸出发",18,right);
    }
    void NarrowTest(){
        try{
            if(narrowRate==0){
                if(DisplayServer.GetName()=="headless")throw new Exception("narrow requires a rendered window");
                const string duration="--narrow-seconds=";
                foreach(string argument in OS.GetCmdlineUserArgs()){
                    if(!argument.StartsWith(duration,StringComparison.Ordinal))continue;
                    if(!int.TryParse(argument[duration.Length..],out int measure)||measure is <12 or >600)
                        throw new ArgumentException("expected --narrow-seconds=12..600");
                    narrowSeconds=measure;
                }
                narrowCheckpoint=command=="two-way"&&OS.GetCmdlineUserArgs().Contains("--narrow-checkpoint");
                SetProcessUnhandledInput(false);
                RenderingServer.FramePostDraw+=NarrowFrame;
                TreeExiting+=()=>RenderingServer.FramePostDraw-=NarrowFrame;
                GD.Print($"NARROW {command} window={GetWindow().Size} cap={Engine.MaxFps} vsync={DisplayServer.WindowGetVsyncMode()}");
                NarrowStage(1);return;
            }
            if(narrowPhotoAfter!=0){NarrowCloseup();return;}
            ulong now=Time.GetTicksUsec();
            if(now<narrowReady)return;
            if(speed==0){
                Speed(narrowRate);narrowReady=now+2_000_000;return;
            }
            if(!UseTimeline||speed!=narrowRate)throw new Exception("unexpected simulation mode");
            if(narrowStart==0){
                narrowStart=now;narrowFirstTick=world.Tick;narrowFirstScene=sceneFrame;
                firstDebt=peakDebt=carry;
            }
            // _Process has retired the previous batch here. Sample tick
            // credit directly, before this frame's elapsed time is added.
            peakDebt=Math.Max(peakDebt,carry);
            double seconds=(now-narrowStart)/1_000_000d;
            if(seconds<narrowSamples.Count-1&&seconds<narrowSeconds)return;
            int maps=sceneFrame-narrowFirstScene,n=narrowFrames.Count;
            if(command=="ramble-10000"&&(world.Outings.Count!=(seatedLoad?1250:2000)||rendered.Count!=10000||
                Sky.CrowdCount+Sky.DetailCount!=10000))throw new Exception("lost a traveller");
            string counts=NarrowHeadcount();
            if(command=="ramble-switch"){
                int cut=narrowSamples.Count;
                zoom=(cut%4) switch{1=>1.4f,2=>3.55f,3=>2.25f,_=>.4f};
                camera=zoom<1?Godot.Vector2.Zero:new((cut%2==0?1:-1)*710,(cut%3-1)*340);
                GD.Print($"TOUR CUT {cut} at tick {world.Tick}, drawn {rendered.Count}, interacting {socialParts.Count}");
            }
            narrowSamples.Add($"{seconds:F6},{world.Tick},{n},{maps},{counts}");
            if(seconds<narrowSeconds)return;

            narrowStart=0;
            long ticks=world.Tick-narrowFirstTick;
            if(n<2||maps<2||ticks<=0||rendered.Count==0)throw new Exception("no rendered crowd or clock progress");
            // First and last partial frame intervals are omitted from percentiles.
            var times=new List<double>(n);var mapTimes=new List<double>(maps);
            ulong lastMap=narrowFrames[0].usec;
            for(int i=1;i<n;i++){
                var f=narrowFrames[i];var prev=narrowFrames[i-1];
                times.Add((f.usec-prev.usec)/1000d);
                if(f.scene==prev.scene)continue;
                mapTimes.Add((f.usec-lastMap)/1000d);lastMap=f.usec;
            }
            times.Sort();mapTimes.Sort();
            double P95(List<double> ms)=>ms[(ms.Count-1)*95/100];
            string row=$"{speed},{seconds:F6},{n},{n/seconds:F2},{maps},{maps/seconds:F2},{P95(times):F3},{times[^1]:F3},{P95(mapTimes):F3},{mapTimes[^1]:F3},{narrowFirstTick},{world.Tick},{ticks},{ticks/seconds:F3},{World.TickRate*speed},{counts}";
            narrowResults.Add(row);GD.Print("NARROW ",row);
            GD.Print($"TIMELINE {speed}x seconds={seconds:F6} start_carry={firstDebt:F3} end_carry={carry:F3} peak_carry={peakDebt:F3} elapsed_tick_gap={seconds*World.TickRate*speed-ticks:F3}");
            File.WriteAllLines(System.IO.Path.Combine(capture,"narrow.csv"),narrowResults);
            File.WriteAllLines(System.IO.Path.Combine(capture,$"narrow-{speed}x.csv"),narrowSamples);
            Snapshot($"narrow-{speed}x");
            if(command=="two-way"){
                narrowReady=Time.GetTicksUsec()+30_000_000;
                narrowPhotoAfter=-1;NarrowCloseup();return;
            }
            NarrowNext();
        }catch(Exception e){GD.PrintErr("NARROW FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
