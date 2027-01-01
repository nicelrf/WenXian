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
            // Split by method, not by type: most of the work belongs to World.
            // Bound the startup burst so loading and rendering can still run.
            var types=new[]{typeof(World),typeof(SightContacts),typeof(Actor),typeof(Region),typeof(FootLeg),typeof(Trail),
                typeof(WalkingStep),typeof(LandSearch),typeof(FootCosts),typeof(HouseGrid),typeof(HouseBase),typeof(TreeLayout),
                typeof(Sect),typeof(Parcels),typeof(Sim.Mind),typeof(CombatBody),typeof(Main),typeof(FlightStage),typeof(FlightModels),
                typeof(AttackEffects),typeof(AirPose),typeof(KitBrush),typeof(RoadMotion),typeof(ArmedModels),typeof(ExchangeBlow)};
            // The monthly work also enters compiler-generated helpers for
            // elections, building surveys, orders and annual stipends. They
            // are declared on nested types, not on World or Sect directly.
            var settlement=new[]{typeof(World),typeof(Sect),typeof(Region),typeof(LandSearch)};
            var helpers=settlement.SelectMany(t=>t.GetNestedTypes(flags))
                .Where(t=>!t.ContainsGenericParameters&&!t.IsEnum);
            var supplies=new[]{typeof(CraftBatch),typeof(Workshop),typeof(ForgeLaw),typeof(CourtPlinth),
                typeof(Armory),typeof(CareQuote),typeof(Proposal),typeof(Satchel),typeof(MindFrame)};
            var methods=new List<RuntimeMethodHandle>();
            foreach(var type in types.Concat(helpers).Concat(supplies)){
                foreach(var m in type.GetMethods(flags)){
                    if(m.IsAbstract||m.ContainsGenericParameters||m.IsSpecialName&&type!=typeof(CraftBatch)||
                        m.Name.Contains("Probe")||m.Name.Contains("Test")||m.Name.Contains("Godot"))continue;
                    if(type==typeof(Main)&&!m.Name.StartsWith("Draw")&&!m.Name.StartsWith("Gather")&&
                        !m.Name.StartsWith("Field")&&!m.Name.StartsWith("Life")&&!SceneInteraction(m.Name)&&
                        m.Name is not ("_UnhandledInput" or "DeferTimelineInput" or "Speed" or "Terrain" or "Foliage" or "LocateLandings" or "Map" or "Compound" or "SeparatePeople" or "OrderHouses" or "Indicators" or "TimeStrip" or "Hud"))continue;
                    methods.Add(m.MethodHandle);
                }
            }
            Parallel.ForEach(methods,new ParallelOptions{MaxDegreeOfParallelism=Math.Min(3,World.WorkParallelism)},
                System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod);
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
    // At 5x the display can already miss a whole tick while submitting
    // one large map. Account for elapsed time and batch any outstanding
    // work, but keep the short-job behaviour when the display is current.
    bool AcceleratedRate(int rate)=>rate>=DefaultSpeedLimit&&!throughputLegacyClock;
    readonly Queue<InputEvent> timelineInput=new();
    static readonly StringName WaterClock=new("water_time");
    internal static readonly StringName StrideClock=new("stride_clock");
    internal static readonly StringName MotionTable=new("motion_frames"),MotionPhase=new("motion_phase");
    // Geometry and depth order live in retained canvas commands. Only the
    // visible moving feet need new data during a multi-tick advance.
    readonly MotionFrames feet=new();
    bool streamingFeet;
    ImageTexture? motionImage;
    int motionHeight;
    double motionFraction,motionLimit;
    // Geometry can be retained between game ticks in a stationary overview.
    // A new command, changed camera or new world tick requires fresh geometry.
    bool animateOverview;
    long shownTick=-1;
    double shownPhase;
    bool CanAnimateOverview=>scheduledSteps>=0&&speed==1&&zoom*19.5f<1&&view==Page.Game&&
        selected==0&&following==0&&!placing&&!stroking&&!panning&&terrainBrush==null&&
        world.PossessedId==0&&!Arena&&mapWardrobe!=null;
    bool ReuseOverview(){
        if(!CanAnimateOverview||!freeCamera||!mapSubmitted||drawMapPending||drawControlsPending||
            world.Tick!=shownTick||shownMap!=current||shownZoom!=zoom||shownCamera!=camera||
            shownPhase>phase||previewMoved||timelineInput.Count!=0||scheduledSteps>1||MapBusy||
            scheduledSteps==1&&(world.Tick+1)%World.Month==0)return false;
        PresentMap((float)(phase-shownPhase),lifeClock);
        ReleaseTimeline();
        return true;
    }
    void PresentMap(float stride,double time){
        float waterTime=(float)(time%86400);
        surface.SetShaderParameter(WaterClock,waterTime);
        if(mapWardrobe==null)return;
        var mat=mapWardrobe.Material;
        mat.SetShaderParameter(WaterClock,waterTime);
        mat.SetShaderParameter(StreamClock,(Time.GetTicksMsec()%3600000)/1000f);
        mat.SetShaderParameter(StrideClock,stride);
        figureMask?.Present(stride);
    }
    void BeginMotionFrame(int capacity){
        // A short catch-up at an ordinary rate usually finishes within
        // one display frame. Avoid creating a position texture for it.
        streamingFeet=scheduledSteps>1&&(speed==1||speed>DefaultSpeedLimit&&AcceleratedRate(speed)||scheduledSteps>=4)&&
            view==Page.Game&&current>=0&&!placing&&!stroking&&!Arena&&
            world.PossessedId==0&&terrainBrush==null&&mapWardrobe!=null&&capacity>0;
        if(streamingFeet)feet.Begin(capacity,world.Tick,current,zoom,camera.X,camera.Y,LayoutCenter.X,LayoutCenter.Y);
    }
    void StreamFoot(int id,Vector2 foot){
        var v=batch.Stride;
        if(v!=Vector2.Zero)batch.MotionSlot=feet.Bind(id,foot.X,foot.Y,v.X,v.Y);
    }
    void SetMotionPhase(float fraction){
        mapWardrobe!.Material.SetShaderParameter(MotionPhase,fraction);
        figureMask?.SetPhase(fraction);
    }
    void UploadMotionFrame(){
        // Only the scene thread creates/updates Godot resources. The
        // simulation can already be working on a separate buffer.
        int height=feet.Current.Length/(MotionFrames.Columns*16);
        using var image=Image.CreateFromData(MotionFrames.Columns,height,false,Image.Format.Rgbaf,feet.Current);
        if(motionImage==null){
            motionImage=ImageTexture.CreateFromImage(image);
            mapWardrobe!.Material.SetShaderParameter(MotionTable,motionImage);
            figureMask?.SetFrames(motionImage);
            TreeExiting+=motionImage.Dispose;
        }else if(motionHeight!=height)motionImage.SetImage(image);
        else motionImage.Update(image);
        motionHeight=height;
    }
    void FinishMotionFrame(){
        if(!streamingFeet)return;
        streamingFeet=feet.Count>0;
        if(!streamingFeet)return;
        UploadMotionFrame();
        SetMotionPhase(0);
        motionFraction=0;motionLimit=1-phase;
    }
    int TimelineRate=>view==Page.Sea?resume:speed;
    bool UseTimeline=>live&&(view==Page.Game&&speed>0||view==Page.Sea&&seaRunning)&&world.People.Count>=500&&
        (capture.Length==0||command is "play" or "possess-live" or "border-flight" or "realm-flight" or "border-mountain" or "realm-mountain" or "narrow" or "two-way" or "ramble-10000" or "ramble-switch" or "map-resources" or "speed-settings" or "speed-throughput" or "large-play");
    Vector2 FootDelta(Actor p){
        if(scheduledSteps<=0&&!animateOverview||following==p.Id||!world.WalkingNow(p))return default;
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
        if(advanceJob is {IsCompleted:false} pending){
            // At ordinary accelerated rates, a short tick can still make
            // this presentation. Respect its original spare draw budget.
            // The 1x overview and streamed batches can present immediately.
            int rate=TimelineRate;
            bool shortJob=!streamingFeet&&(rate<=DefaultSpeedLimit||!AcceleratedRate(rate));
            if(shortJob)pending.RequestYield();
            if((!mapSubmitted||shortJob&&rate>1)&&lastDrawCost<12000&&timelineInput.Count==0&&!panning&&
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
            if(arrivingMap!=null||view==Page.Sea)return false;
            PreviewCameraKeys(delta);
            if(streamingFeet){
                if(feet.TryRead()){UploadMotionFrame();motionFraction=0;motionLimit=1;}
                else motionFraction+=delta*speed*World.TickRate;
                SetMotionPhase((float)Math.Min(motionFraction,motionLimit));
            }
            double start=animateOverview?shownPhase:phase;
            PresentMap((float)Math.Clamp(phase-start+lag*speed*World.TickRate,0,1-start),
                lifeClock+(lifeEnabled?lag:0));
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
        int rate=TimelineRate;
        settling=rate>=DefaultSpeedLimit&&(world.Tick+1)%World.Month==0;
        bool accelerated=AcceleratedRate(rate)&&(rate>DefaultSpeedLimit||n>=4);
        // When high speed falls behind, amortize the render handoff over
        // several complete ticks. Any queued input still yields after one.
        int budget=rate==1?12:90;
        if(accelerated){
            // Amortize a map submission only when there is real debt. A
            // tracked subject or camera drag needs more frequent snapshots.
            bool interactive=panning||stroking||following!=0||timelineInput.Count!=0;
            budget=interactive||n<8?18:rate==20&&n>=12?64:34;
        }
        // A backlogged batch will usually run until its budget expires.
        // Keep presenting instead of sleeping for 5-11 ms on each poll.
        catchingUp=accelerated&&n>=8;
        earliestYield=catchingUp?Time.GetTicksUsec()+(ulong)(budget-2)*1000:0;
        streamingFeet=streamingFeet&&n>1&&mapSubmitted&&view==Page.Game&&feet.ShownTick==world.Tick;
        if(streamingFeet&&!panning&&following==0&&timelineInput.Count==0){
            // We can publish intermediate positions without another full
            // scenery pass. Orders still cause a yield on the next tick.
            budget=accelerated?rate==DefaultSpeedLimit&&n>=12?166:114:76;
        }
        worker.Start(world,n,budget,yieldAtMonth:!accelerated,positions:streamingFeet?feet:null);
        advanceJob=worker;
    }
}
