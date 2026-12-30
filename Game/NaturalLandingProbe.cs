using Godot;
using System.Globalization;
using System.Text.Json;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    sealed record NaturalLandingCase(string Way,int Site,int Hero,bool Manual,int Ticks,
        double LandX=0,double LandY=0,int WalkX=0,int WalkY=0,bool RequireBlocked=true);
    IEnumerator<int>? naturalLanding;

    void NaturalLandingTest(){
        try{
            if(naturalLanding==null){Engine.MaxFps=60;naturalLanding=CheckNaturalLanding().GetEnumerator();}
            if(naturalLanding.MoveNext())return;
            GD.Print("NATURAL LANDING COMPLETE");running=false;GetTree().Quit();
        }catch(Exception e){
            GD.PrintErr("NATURAL LANDING FAILED ",e);running=false;GetTree().Quit(2);
        }
        naturalLanding?.Dispose();naturalLanding=null;
    }

    IEnumerable<int> CheckNaturalLanding(){
        string FileAt(string name)=>System.IO.Path.Combine(capture,name);
        var test=JsonSerializer.Deserialize<NaturalLandingCase>(File.ReadAllText(FileAt("landing.json")))!;
        if(test.Hero==0){
            foreach(int frame in CheckMineMouthTraffic(test.Site,test.Ticks))yield return frame;
            yield break;
        }
        var way=Enum.Parse<Way>(test.Way);
        Expect(way is Way.Boat or Way.Escape,"指定飞舟或遁术");
        world=Storage.Read(FileAt("checkpoint.wxs"),rules);
        seed=world.Seed;
        if(!world.Mines.TryGetValue(test.Site,out var mine)||mine.Placed||mine.Mouth<0)
            throw new InvalidDataException("Checkpoint lacks a naturally formed mine mouth.");
        var site=world.Sites[mine.Mouth];
        var mouth=new V(site.X,site.Y);
        int map=world.Area[test.Site];
        var hero=world.Get(test.Hero)??throw new InvalidDataException("Checkpoint lacks the selected traveller.");
        EnterWorld();SwitchMap(map);Speed(0);zoom=2.65f;labels=false;toastLife=0;
        GD.Print($"NATURAL LANDING world={seed} mine={test.Site} x={site.X} y={site.Y} input={test.Manual} actor={hero.Id} mode={way} tick={world.Tick} hash={Storage.Hash(world)}");

        void Paint(){
            carry=.5;
            camera=mouth-new V(0,18);
            QueueRedraw();
        }
        static double Distance(double x,double y,double toX,double toY){
            double dx=toX-x,dy=toY-y;
            return Math.Sqrt(dx*dx+dy*dy);
        }
        bool Outside(Actor p)=>world.OnMap(p)==map&&!p.InRealm&&p.InMine<0&&p.Water==null&&
            p.Pilot==null&&p.CrossingId==0&&p.Rescue==null&&p.Rescuing==0&&world.IndoorAt(p)==null;
        int drawn=sceneFrame;
        do{Paint();yield return 0;}while(drawn==sceneFrame);
        Key walkKey=Key.None;
        if(test.Manual){
            Select(hero.Id,true,false);Press(Key.F);
            Expect(world.IsPossessed(hero),"从自然场景选中修士并附身");
            drawn=sceneFrame;
            do{Paint();yield return 0;}while(drawn==sceneFrame);
            int option=Array.IndexOf(world.FlyingWays(),way);
            Expect(option>=0,"被附身修士自然具备所测飞行方式");
            Press(Key.Space);
            if(controlPicker==1)Press((Key)((int)Key.Key1+option));
            Expect(hero.Pilot!=null&&hero.Mode==way,"空格与飞行菜单起飞");
            Paint();
            var target=Screen(test.LandX,test.LandY);
            foreach(bool down in new[]{true,false})GetViewport().PushInput(new InputEventMouseButton{
                Position=target,GlobalPosition=target,ButtonIndex=MouseButton.Right,Pressed=down},true);
            Expect(hero.Pilot is {Destination:true},"右键指定矿洞口落点 "+toast);
            walkKey=(test.WalkX,test.WalkY) switch {
                (1,0)=>Key.D,(-1,0)=>Key.A,(0,1)=>Key.S,(0,-1)=>Key.W,
                _=>throw new InvalidDataException("Checkpoint requires a cardinal walk direction.")
            };
        }

        using var samples=File.CreateText(FileAt("landing-samples.csv"));
        samples.WriteLine("tick,mode,airborne,pilot,grounded_after_flight,input,x,y,stride,crowd,blocker,committed_wait,blocked,drawn,foot_dx,foot_dy");
        int airborne=0,visibleAir=0,blocked=0,missing=0,peak=0,blockedPeak=0,consecutive=0,longest=0,visibleGround=0;
        long landedAt=-1,firstBlocked=-1;
        bool shotAir=false,walking=false;
        double groundError=0,blockedError=0;
        for(int i=0;i<test.Ticks;i++){
            if(test.Manual)UpdatePossessionInput();
            world.Advance(1);
            drawn=sceneFrame;
            do{Paint();yield return 0;}while(drawn==sceneFrame);
            var start=world.DisplayMotion(hero,0);
            var mid=world.DisplayMotion(hero,.5);
            var end=world.DisplayMotion(hero,1);
            var drawnFoot=rendered.FindIndex(p=>p.id==hero.Id&&!p.tiny);
            bool seen=drawnFoot>=0;
            var offset=seen?(rendered[drawnFoot].v-Screen(mid.X,mid.Y))/zoom:V.Zero;
            if(mid.Airborne&&hero.Mode==way&&(test.Manual?hero.Pilot!=null:hero.Leg is {Flight:>0}&&hero.OwnJourney)){
                airborne++;
                if(seen){
                    visibleAir++;
                    if(!shotAir&&Distance(mid.X,mid.Y,mouth.X,mouth.Y)<103&&offset.Y<-.5){
                        Snapshot("descending");shotAir=true;
                    }
                }
            }
            bool grounded=airborne>0&&!start.Airborne&&!mid.Airborne&&!end.Airborne&&hero.Pilot==null;
            if(landedAt<0&&grounded){
                landedAt=world.Tick;
                Snapshot("grounded");
            }
            int crowd=0,blocker=0;
            double closest=double.PositiveInfinity;
            foreach(var p in world.People){
                if(!Outside(p))continue;
                var foot=world.MotionAt(p,.5);
                if(foot.Airborne)continue;
                if(Distance(foot.X,foot.Y,mouth.X,mouth.Y)<92)crowd++;
                if(!test.Manual||p==hero)continue;
                double dx=foot.X-mid.X,dy=foot.Y-mid.Y;
                double ahead=dx*test.WalkX+dy*test.WalkY;
                double toX=mid.X+test.WalkX*5,toY=mid.Y+test.WalkY*5;
                if(ahead<=0||Math.Abs(dx)>=21||Math.Abs(dy)>=19||
                    !world.Maps[map].LandSegment(mid.X,mid.Y,toX,toY)||!world.GroundClear(map,mid.X,mid.Y,toX,toY))continue;
                double distance=dx*dx+dy*dy;
                if(distance<closest){closest=distance;blocker=p.Id;}
            }
            peak=Math.Max(peak,crowd);
            double stride=Distance(start.X,start.Y,end.X,end.Y);
            bool waiting=world.WalkingNow(hero)&&hero.Step is {Wait:true,HasStride:false};
            bool near=Distance(mid.X,mid.Y,mouth.X,mouth.Y)<92;
            bool stopped=grounded&&near&&crowd>=5&&stride<.00001&&
                (test.Manual?walking&&blocker!=0:waiting&&hero.Mode==way&&hero.Leg is {Flight:>0}&&hero.OwnJourney);
            if(grounded&&near&&seen){
                visibleGround++;
                groundError=Math.Max(groundError,offset.Length());
            }
            if(stopped){
                if(!seen)missing++;
                blocked++;
                longest=Math.Max(longest,++consecutive);
                blockedPeak=Math.Max(blockedPeak,crowd);
                blockedError=Math.Max(blockedError,offset.Length());
                if(firstBlocked<0){firstBlocked=world.Tick;Snapshot("blocked-grounded");}
            }else consecutive=0;
            samples.WriteLine(FormattableString.Invariant($"{world.Tick},{hero.Mode},{mid.Airborne},{hero.Pilot!=null},{grounded},{walking},{mid.X:F6},{mid.Y:F6},{stride:F6},{crowd},{blocker},{waiting},{stopped},{seen},{offset.X:F6},{offset.Y:F6}"));
            if(test.Manual&&grounded&&!walking){
                Expect(Distance(mid.X,mid.Y,test.LandX,test.LandY)<.03,"抵达右键指定落点，脚点已进入地面状态");
                HoldKey(walkKey,true);walking=true;
            }
        }
        if(walking)HoldKey(walkKey,false);
        GD.Print(string.Create(CultureInfo.InvariantCulture,$"NATURAL LANDING RESULT manual={test.Manual} mode={way} actor={hero.Id} airborne={airborne} rendered_air={visibleAir} landed_tick={landedAt} first_blocked_tick={firstBlocked} blocked={blocked} longest={longest} crowd_peak={peak} blocked_crowd_peak={blockedPeak} missing={missing} rendered_ground={visibleGround} max_ground_offset={groundError:F6} max_blocked_offset={blockedError:F6}"));
        Expect(world.IsPossessed(hero)==test.Manual,"验证自主或附身的控制归属");
        Expect(airborne>0&&visibleAir>0&&landedAt>=0,"覆盖可见飞行与随后真正落地");
        if(test.RequireBlocked)Expect(longest>=3&&missing==0,"覆盖矿洞口人群中落地后的连续堵停和画面采样");
        Expect(visibleGround>0&&groundError<.01&&blockedError<.01,"矿洞口落地后画面脚点贴地");
    }

    IEnumerable<int> CheckMineMouthTraffic(int siteId,int ticks){
        string FileAt(string name)=>System.IO.Path.Combine(capture,name);
        world=Storage.Read(FileAt("checkpoint.wxs"),rules);
        seed=world.Seed;
        if(!world.Mines.TryGetValue(siteId,out var mine)||mine.Placed||mine.Mouth<0)
            throw new InvalidDataException("Expected a naturally formed mine mouth.");
        var site=world.Sites[mine.Mouth];
        var mouth=new V(site.X,site.Y);
        int map=world.Area[mine.Mouth];
        EnterWorld();SwitchMap(map);Speed(0);zoom=2.65f;labels=false;toastLife=0;
        camera=mouth-new V(0,18);carry=.5;
        using var log=File.CreateText(FileAt("mine-traffic.csv"));
        log.WriteLine("tick,crowd,exact_pairs,overlap_pairs,pending,exits,overlapping_exits,side_steps,queue_side_steps,max_stride_error");
        var feet=new List<(Actor Person,Motion Foot)>();
        int population=0,peakExact=0,peakOverlap=0,initialExact=0,lastExact=0,exits=0,exitOverlap=0,
            aside=0,queueAside=0,pending=0,visibleAside=0;
        double maxStrideError=0;
        for(int i=0;i<=ticks;i++){
            if(i>0)world.Advance(1);
            feet.Clear();
            foreach(var p in world.People){
                if(world.OnMap(p)!=map||p.InRealm||p.InMine>=0||p.Guardian!=0||p.Water!=null||p.CrossingId!=0||
                    p.Rescue!=null||p.Rescuing!=0||world.IndoorAt(p)!=null)continue;
                var foot=world.DisplayMotion(p,.5);
                double dx=foot.X-site.X,dy=foot.Y-site.Y;
                if(!foot.Airborne&&dx*dx+dy*dy<92*92)feet.Add((p,foot));
            }
            int exact=0,overlap=0,exitCount=0,exitHits=0,stepCount=0,queueStepCount=0;
            double stepError=0;
            for(int j=0;j<feet.Count;j++){
                var (p,foot)=feet[j];
                if(p.MineExitedAt==world.Tick)exitCount++;
                if(p.Step is {Passage:not null} step&&world.SteppingAside(p)){
                    stepCount++;
                    if(p.QueueMine==siteId)queueStepCount++;
                    stepError=Math.Max(stepError,Math.Abs(world.Footwork(p,1).Pixels-world.Footwork(p).Pixels-step.StridePixels));
                }
                for(int k=j+1;k<feet.Count;k++){
                    var (other,at)=feet[k];
                    double dx=Math.Abs(foot.X-at.X),dy=Math.Abs(foot.Y-at.Y);
                    if(dx>=17.5||dy>=15)continue;
                    overlap++;
                    if(dx<.01&&dy<.01)exact++;
                    if(p.MineExitedAt==world.Tick||other.MineExitedAt==world.Tick)exitHits++;
                }
            }
            if(i==0)initialExact=exact;
            lastExact=exact;
            bool capturePeak=feet.Count>population;
            population=Math.Max(population,feet.Count);
            peakExact=Math.Max(peakExact,exact);peakOverlap=Math.Max(peakOverlap,overlap);
            exits+=exitCount;exitOverlap+=exitHits;aside+=stepCount;queueAside+=queueStepCount;
            int waiting=mine.Workers.Count(id=>world.Get(id)?.MineExitPending==true);
            pending=Math.Max(pending,waiting);maxStrideError=Math.Max(maxStrideError,stepError);
            log.WriteLine(FormattableString.Invariant($"{world.Tick},{feet.Count},{exact},{overlap},{waiting},{exitCount},{exitHits},{stepCount},{queueStepCount},{stepError:F6}"));
            bool showStep=stepCount>0&&visibleAside==0;
            if(!capturePeak&&!showStep&&i!=ticks&&i%25!=0)continue;
            int drawn=sceneFrame;
            do{QueueRedraw();yield return 0;}while(drawn==sceneFrame);
            if(capturePeak)Snapshot("crowd-peak");
            if(showStep){
                visibleAside=rendered.Count(r=>!r.tiny&&world.Get(r.id) is {} p&&
                    p.Step is {Passage:not null}&&world.SteppingAside(p));
                if(visibleAside>0)Snapshot("approach-step");
            }
            if(i==ticks)Snapshot("crowd-end");
        }
        GD.Print(string.Create(CultureInfo.InvariantCulture,$"MINE TRAFFIC RESULT mine={siteId} peak={population} exact_first={initialExact} exact_peak={peakExact} exact_last={lastExact} footprint_peak={peakOverlap} pending_peak={pending} exits={exits} overlapping_exits={exitOverlap} side_steps={aside} queue_side_steps={queueAside} visible_aside={visibleAside} max_stride_error={maxStrideError:F6}"));
        Expect(exits>0&&exitOverlap==0,"覆盖出洞且落脚位未重叠");
        Expect(aside>0&&visibleAside>0&&maxStrideError<.01,"覆盖可见侧移和实际步幅");
    }
}
