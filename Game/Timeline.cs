using Godot;
using System.Runtime;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    // Compile the regular map and simulation hot paths in parallel with
    // loading the artwork. Do not instantiate objects or consume any RNG.
    static void WarmTimeline(){
        if(!System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported)return;
        _=Task.Run(()=>{
            const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.NonPublic|
                System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance|
                System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.DeclaredOnly;
            foreach(var type in new[]{typeof(World),typeof(World).GetNestedType("FootTraffic",flags)!,typeof(SightContacts),typeof(Actor),typeof(Region),typeof(FootLeg),typeof(Trail),typeof(Main),typeof(FlightStage),typeof(FlightModels),typeof(AttackEffects),typeof(AirPose),
                typeof(KitBrush),typeof(RoadMotion),typeof(ArmedModels),typeof(ExchangeBlow)}){
                foreach(var m in type.GetMethods(flags)){
                    if(m.IsAbstract||m.ContainsGenericParameters||m.IsSpecialName||
                        m.Name.Contains("Probe")||m.Name.Contains("Test")||m.Name.Contains("Godot"))continue;
                    if(type==typeof(Main)&&!m.Name.StartsWith("Draw")&&!m.Name.StartsWith("Gather")&&
                        !m.Name.StartsWith("Field")&&!m.Name.StartsWith("Life")&&!SceneInteraction(m.Name)&&
                        m.Name is not ("_UnhandledInput" or "DeferTimelineInput" or "Speed" or "Terrain" or "Foliage" or "LocateLandings" or "Map" or "Compound" or "SeparatePeople" or "OrderHouses" or "Indicators" or "TimeStrip" or "Hud"))continue;
                    System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle);
                }
            }
        });
    }
    // A whole party can take its seats in one frame. Preparing just Draw*
    // leaves the layout, gestures and props to compile on that same frame.
    static bool SceneInteraction(string name)=>
        name.StartsWith("Ramble",StringComparison.Ordinal)||name.StartsWith("<Ramble",StringComparison.Ordinal)||
        name is nameof(ReserveGathering) or nameof(PlaceGatherings) or nameof(SpotOffset) or nameof(SharesTable)
            or nameof(Vacant) or nameof(ObstructsMarket) or nameof(GuestNumber) or nameof(Circle)
            or nameof(NextGuest) or nameof(Outlook) or nameof(ActingTime) or nameof(SeatedTime)
            or nameof(GuestBeat) or nameof(RestBeat) or nameof(BoardAt) or nameof(SitTogether)
            or nameof(SeatBlend) or nameof(SeatHeading) or nameof(LookAcross) or nameof(CupsAtRest)
            or nameof(SocialContact) or nameof(CarvedBoard) or nameof(AtStream) or nameof(Steam)
            or nameof(Discussion) or nameof(Pair) or nameof(EventPoses) or nameof(Lesson)
            or nameof(RoadGroups) or nameof(BeckonTraveller) or nameof(CastHue) or nameof(CastPose)
            or nameof(PaintExchange) or nameof(WeaponAction) or nameof(MoveBase);
    // Exactly one owner. From the end of drawing to completion of Advance,
    // neither input, the camera nor UI code may inspect a mutable world.
    // RenderingServer continues presenting the last submitted geometry with
    // updated water, particle clocks and the committed walking segments.
    TimelineWorker? worker,advanceJob;
    int scheduledSteps=-1;
    bool tunedLatency;
    void SetTimelineLatency(bool active){
        if(active==tunedLatency)return;
        if(active){
            if(GCSettings.LatencyMode!=GCLatencyMode.Interactive)return;
            GCSettings.LatencyMode=GCLatencyMode.SustainedLowLatency;
        }else if(GCSettings.LatencyMode==GCLatencyMode.SustainedLowLatency)
            GCSettings.LatencyMode=GCLatencyMode.Interactive;
        tunedLatency=active;
    }
    double lag,wallLag,phase,pendingCarry;
    bool AcceleratedRate(int rate)=>rate>DefaultSpeedLimit&&!throughputLegacyClock;
    readonly Queue<InputEvent> timelineInput=new();
    static readonly StringName WaterClock=new("water_time");
    internal static readonly StringName StrideClock=new("stride_clock");
    bool UseTimeline=>view==Page.Game&&live&&speed>0&&world.People.Count>=500&&
        (capture.Length==0||command is "play" or "possess-live" or "border-flight" or "realm-flight" or "border-mountain" or "realm-mountain" or "narrow" or "two-way" or "ramble-10000" or "ramble-switch" or "map-resources" or "speed-settings" or "speed-throughput" or "large-play");
    Vector2 FootDelta(Actor p){
        if(scheduledSteps<=0||following==p.Id||!world.WalkingNow(p))return default;
        return StepDelta(p.Step!);
    }
    Vector2 StepDelta(WalkingStep step){
        var v=new Vector2((float)(step.NextX-step.X),(float)(step.NextY-step.Y))*zoom;
        return Math.Abs(v.X)<=31&&Math.Abs(v.Y)<=31?v:default;
    }

    void CheckSelection(){
        CheckControlEnded();
        FollowBorderFlight();
        if(selected==0||world.Get(selected)!=null)return;
        int dead=selected;selected=following=0;
        if(view==Page.Sea)Open(Page.Game);
        Notice(world.Books.Any(x=>x.Id==dead)?world.Who(dead)+" 已故，传记已收入藏卷":world.Who(dead)+" 已身故");
    }
    void CompleteTimeline(){
        if(advanceJob is not {} job)return;
        advanceJob=null;
        // Carry over every tick that the worker yielded before simulating.
        carry+=job.Result();
        CheckSelection();
    }
    void StopTimeline(){
        try{CompleteTimeline();}
        finally{worker?.Dispose();worker=null;SetTimelineLatency(false);}
        while(timelineInput.TryDequeue(out var input))input.Dispose();
    }
    bool DeferTimelineInput(InputEvent ev){
        if(advanceJob==null&&timelineInput.Count==0)return false;
        if(timelineInput.Count==0&&advanceJob is {IsCompleted:true}){
            CompleteTimeline();
            return false;
        }
        if(ev is InputEventMouseMotion {ButtonMask:0} mouse&&!panning&&!stroking&&timelineInput.Count==0)
            pointer=mouse.Position-Position;
        else if(ev is InputEventKey or InputEventMouseButton or InputEventMouseMotion){
            advanceJob?.RequestYield();
            timelineInput.Enqueue((InputEvent)ev.Duplicate());
        }
        return true;
    }
    bool dispatching;
    ulong drawStart;
    int lastDrawCost=16000;
    bool settling,catchingUp;
    ulong earliestYield;
    void StartMapBudget(){drawStart=Time.GetTicksUsec();}
    void FinishMapBudget(){
        if(scheduledSteps>=0)lastDrawCost=(int)Math.Min(16000UL,Time.GetTicksUsec()-drawStart);
    }
    bool ReadTimeline(ref double delta,ref double wallDelta){
        // A nearly finished single tick would otherwise miss the entire next
        // presentation. Spend only spare time from the most recent draw,
        // reserving time for input and submission. Never block on a long batch.
        if(advanceJob is {IsCompleted:false} pending){
            // Ordinary play publishes a still-running batch at the next tick.
            if(!AcceleratedRate(speed))pending.RequestYield();
            // A month boundary can also finish partway through the
            // second frame. Use its spare time under the same draw budget.
            if(lastDrawCost<12000&&timelineInput.Count==0&&
               (!catchingUp||Time.GetTicksUsec()>=earliestYield)){
                // A settlement often completes just after the ordinary 5 ms
                // wait. Allow another 2 ms inside the draw budget, with
                // no extra wait when input is queued.
                int spare=Math.Min(lag>0?11:settling?7:5,(13500-lastDrawCost)/1000);
                if(catchingUp)spare=Math.Min(spare,2);
                pending.Wait(spare);
            }
        }
        if(advanceJob is {IsCompleted:false}){
            lag+=delta;
            wallLag+=wallDelta;
            if(arrivingMap!=null)return false;
            float waterTime=(float)((lifeClock+(lifeEnabled?lag:0))%86400);
            surface.SetShaderParameter(WaterClock,waterTime);
            if(mapWardrobe!=null){
                var mat=mapWardrobe.Material;
                mat.SetShaderParameter(WaterClock,waterTime);
                mat.SetShaderParameter(StreamClock,(Time.GetTicksMsec()%3600000)/1000f);
                float stride=(float)Math.Min(1-phase,lag*speed*World.TickRate);
                mat.SetShaderParameter(StrideClock,stride);
                figureMask?.Present(stride);
            }
            return false;
        }
        CompleteTimeline();
        delta+=lag;lag=0;
        wallDelta+=wallLag;wallLag=0;
        if(timelineInput.Count>0){
            dispatching=true;
            try{
                while(timelineInput.TryDequeue(out var input)){
                    using(input)if(!MapBusy&&!ChangingMap)_UnhandledInput(input);
                }
            }finally{dispatching=false;}
        }
        if(controlFocusLost){controlFocusLost=false;ClearHeldDirections();}
        return true;
    }
    void ReleaseTimeline(){
        int n=scheduledSteps;
        scheduledSteps=-1;
        SetTimelineLatency(n>=0&&mapJob==null);
        if(n<0)return;
        carry=pendingCarry;
        if(n==0||!running||mapJob!=null||!UseTimeline)return;
        carry-=n;
        worker??=new TimelineWorker();
        settling=speed>=DefaultSpeedLimit&&(world.Tick+1)%World.Month==0;
        bool accelerated=AcceleratedRate(speed);
        // Never monopolize the map for the entire backlog. Yield at a
        // complete tick and return untouched work to the wall clock.
        // When high speed falls behind, amortize the render handoff over
        // several complete ticks. Any queued input still yields after one.
        int budget=accelerated?(n>=12&&speed==20?39:18):speed==1?12:90;
        // A backlogged batch will usually run until its budget expires.
        // Keep presenting instead of sleeping for 5-11 ms on each poll.
        catchingUp=accelerated&&n>=8;
        earliestYield=catchingUp?Time.GetTicksUsec()+(ulong)(budget-2)*1000:0;
        worker.Start(world,n,budget,yieldAtMonth:!accelerated);
        advanceJob=worker;
    }
}
