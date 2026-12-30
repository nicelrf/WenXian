using Godot;
using System.Text.Json;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    sealed record NaturalMove(int X,int Y,int Ticks);
    sealed record NaturalPass(string Kind,int Site,int Hero,int Lead,int AutoTicks,NaturalMove[] Moves,bool RequireSwordWait=false);
    IEnumerator<int>? naturalWalking;

    void NaturalWalkingTest(){
        try{
            if(naturalWalking==null){Engine.MaxFps=60;naturalWalking=CheckNaturalWalking().GetEnumerator();}
            if(naturalWalking.MoveNext())return;
            naturalWalking.Dispose();naturalWalking=null;
            GD.Print("NATURAL WALKING COMPLETE");running=false;GetTree().Quit();
        }catch(Exception e){
            naturalWalking?.Dispose();naturalWalking=null;
            GD.PrintErr("NATURAL WALKING FAILED ",e);running=false;GetTree().Quit(2);
        }
    }

    IEnumerable<int> CheckNaturalWalking(){
        string FileAt(string name)=>System.IO.Path.Combine(capture,name);
        var pass=JsonSerializer.Deserialize<NaturalPass>(File.ReadAllText(FileAt("pass.json")))!;
        int map=0;
        V place=default;
        void Restore(){
            world=Storage.Read(FileAt("checkpoint.wxs"),rules);
            seed=world.Seed;
            map=world.Area[pass.Site];
            if(pass.Kind=="gate"&&world.Sects.TryGetValue(pass.Site,out var sect)&&world.HasGate(sect)){
                var site=world.Sites[sect.Site];place=new(site.X,site.Y+179);
            }else if(pass.Kind=="mine"&&world.Mines.TryGetValue(pass.Site,out var mine)&&!mine.Placed&&mine.Mouth>=0){
                var site=world.Sites[mine.Mouth];place=new(site.X,site.Y);
            }else throw new InvalidDataException("Checkpoint lacks the natural gate or mine mouth.");
            EnterWorld();SwitchMap(map);Speed(0);zoom=2.65f;camera=place-new V(0,23);
            labels=false;toastLife=0;pointer=new(1376,37);
        }
        static V Position(Motion p)=>new((float)p.X,(float)p.Y);
        static double Distance(Motion a,Motion b){
            double dx=b.X-a.X,dy=b.Y-a.Y;return Math.Sqrt(dx*dx+dy*dy);
        }
        bool Outside(Actor p)=>world.OnMap(p)==map&&!p.InRealm&&p.InMine<0&&p.Water==null&&
            p.Pilot==null&&p.CrossingId==0&&p.Rescue==null&&p.Rescuing==0&&world.IndoorAt(p)==null;
        void Paint(Actor? hero=null){
            carry=.5;crowdClearPoses.Clear();
            if(hero!=null)Track(hero);
            QueueRedraw();
        }
        using var samples=File.CreateText(FileAt("foot-samples.csv"));
        samples.WriteLine("mode,tick,id,x,y,nearby,render_error,boundary_gap,stride,animation_error,wait,clearing,stroll_pose,landed_sword_wait");

        Restore();
        GD.Print($"NATURAL SITE kind={pass.Kind} seed={seed} tick={world.Tick} population={world.People.Count} site={pass.Site} x={place.X} y={place.Y} hash={Storage.Hash(world)}");
        var previous=new Dictionary<int,(long Tick,Motion End)>();
        var visible=new Dictionary<int,V>();
        int peak=0,walk=0,slow=0,wait=0,clear=0,strollPoses=0,missing=0;
        int streetMoves=0,firstGapActor=0,firstGapTick=0;
        double autoError=0,autoGap=0,gaitError=0,maxClearGaitError=0;
        int swordWait=0,swordActor=0;
        double swordWaitError=0;
        int crowdShot=0;
        bool clearShot=false;
        for(int tick=0;tick<pass.AutoTicks;tick++){
            if(tick>0)world.Advance(1);
            int drawn=sceneFrame;
            do{Paint();yield return 0;}while(drawn==sceneFrame);
            visible.Clear();
            foreach(var item in rendered)if(!item.tiny)visible[item.id]=item.v;
            int crowd=0;
            foreach(var p in world.People){
                if(!Outside(p))continue;
                var mid=world.MotionAt(p,.5);
                if(mid.Airborne||Position(mid).DistanceSquaredTo(place)>92*92)continue;
                crowd++;
                if(!world.WalkingNow(p)||p.Step is not {} step)continue;
                if(!visible.TryGetValue(p.Id,out var foot)){
                    if(step.HasStride)missing++;
                    continue;
                }
                var start=world.MotionAt(p);var end=world.MotionAt(p,1);
                double stride=Distance(start,end),error=Screen(mid.X,mid.Y).DistanceTo(foot)/zoom;
                bool landedSwordWait=p.Mode==Way.Sword&&p.Leg is {Flight:>0} flight&&p.OwnJourney&&
                    step.Wait&&!step.HasStride&&FieldTime>=flight.Passage(p).Touchdown;
                if(landedSwordWait){
                    swordWaitError=Math.Max(swordWaitError,error);
                    if(swordWait++==0){swordActor=p.Id;Snapshot("sword-grounded-wait");}
                }
                double gap=previous.TryGetValue(p.Id,out var last)&&last.Tick==world.Tick-1?Distance(last.End,start):0;
                previous[p.Id]=(world.Tick,end);
                bool strollPose=crowdClearPoses.TryGetValue(p.Id,out var pose)&&pose.First is >=StrideBank.Walk and <StrideBank.Walk+StrideBank.Frames;
                double animationError=0;
                if(p.Leg is {Flight:0}||step.ClearRoad){
                    double dx=end.X-start.X,dy=2*(end.Y-start.Y);
                    animationError=Math.Abs(world.Footwork(p,1).Pixels-world.Footwork(p).Pixels-Math.Sqrt(dx*dx+dy*dy));
                }
                if(step.ClearRoad&&stride>.0001){
                    clear++;
                    if(strollPose)strollPoses++;
                    maxClearGaitError=Math.Max(maxClearGaitError,animationError);
                    if(!clearShot){Snapshot("natural-clearing");clearShot=true;}
                }
                if(p.Moving){
                    if(stride>.0001){
                        walk++;
                        if(step.Wait)slow++;
                        if(step.YieldSteps>0)streetMoves++;
                    }else if(step.Wait)wait++;
                    gaitError=Math.Max(animationError,gaitError);
                }
                autoError=Math.Max(autoError,error);
                autoGap=Math.Max(autoGap,gap);
                if(firstGapActor==0&&gap>.05){firstGapActor=p.Id;firstGapTick=(int)world.Tick;}
                if(p.Moving||step.ClearRoad||gap>.05)
                    samples.WriteLine($"auto,{world.Tick},{p.Id},{mid.X:F4},{mid.Y:F4},0,{error:F6},{gap:F6},{stride:F6},{animationError:F6},{step.Wait},{step.ClearRoad},{strollPose},{landedSwordWait}");
            }
            peak=Math.Max(peak,crowd);
            if(crowd>=3&&crowd>crowdShot){Snapshot("natural-crowd");crowdShot=crowd;}
        }
        GD.Print($"NATURAL AUTO kind={pass.Kind} peak={peak} moving={walk} slow={slow} waiting={wait} short_detours={streetMoves} cleared={clear} clear_pose={strollPoses} missing={missing} max_offset={autoError:F6} max_gap={autoGap:F6} gait_error={gaitError:F6} clear_gait_error={maxClearGaitError:F6} first_gap_actor={firstGapActor} first_gap_tick={firstGapTick}");
        GD.Print($"NATURAL SWORD WAIT kind={pass.Kind} actor={swordActor} samples={swordWait} max_offset={swordWaitError:F6}");
        if(pass.RequireSwordWait)Expect(swordWait>0,"覆盖御剑已经落地、路线仍停等的场景");
        if(swordWait>0)Expect(swordWaitError<.01,"御剑着地后等待时脚点贴地");
        if(pass.Hero==0){
            Expect(peak>=3&&clear>0,"覆盖自然拥堵下的自主挪步");
            yield break;
        }

        Restore();
        world.Advance(pass.Lead);
        var hero=world.Get(pass.Hero)??throw new InvalidDataException("Manual route actor no longer exists.");
        var beforeControl=world.DisplayMotion(hero,0);
        Select(hero.Id,true,false);Press(Key.F);
        Expect(world.IsPossessed(hero),"从自然人群中选中修士并附身");
        double attachGap=Distance(beforeControl,world.DisplayMotion(hero,0));
        var keys=new Dictionary<(int X,int Y),Key>{{(1,0),Key.D},{(-1,0),Key.A},{(0,-1),Key.W},{(0,1),Key.S}};
        var down=new HashSet<Key>();
        void Direction(int x,int y){
            foreach(var (d,key) in keys){
                bool pressed=d.X!=0?d.X==x:d.Y==y;
                if(pressed?down.Add(key):down.Remove(key))HoldKey(key,pressed);
            }
        }
        var moves=pass.Moves.Append(new(0,0,8));
        int manualNear=0,manualSteps=0,blocked=0,nearTicks=0,releasedSteps=0,gateCrossings=0;
        double manualError=0,manualGap=0,minimumDistance=double.PositiveInfinity,walked=0;
        var prior=world.DisplayMotion(hero,1);
        bool manualShot=false;
        foreach(var move in moves){
            Direction(move.X,move.Y);
            for(int tick=0;tick<move.Ticks;tick++){
                UpdatePossessionInput();world.Advance(1);
                int drawn=sceneFrame;
                do{Paint(hero);yield return 0;}while(drawn==sceneFrame);
                var start=world.DisplayMotion(hero,0);var mid=world.DisplayMotion(hero,.5);var end=world.DisplayMotion(hero,1);
                var seen=rendered.Single(p=>p.id==hero.Id);
                double stride=Distance(start,end),gap=Distance(prior,start),error=Screen(mid.X,mid.Y).DistanceTo(seen.v)/zoom;
                int nearby=world.People.Count(p=>p!=hero&&Outside(p)&&Distance(mid,world.MotionAt(p,.5))<64);
                if((start.Y-place.Y)*(end.Y-place.Y)<=0&&start.Y!=end.Y&&Math.Abs(mid.X-place.X)<18)gateCrossings++;
                minimumDistance=Math.Min(minimumDistance,Position(mid).DistanceTo(place));
                manualError=Math.Max(manualError,error);manualGap=Math.Max(manualGap,gap);
                prior=end;manualNear=Math.Max(manualNear,nearby);
                if(stride>.0001){
                    walked+=stride;manualSteps++;
                    if(nearby>=2&&Position(mid).DistanceTo(place)<92){
                        nearTicks++;
                        if(!manualShot){Snapshot("natural-possession");manualShot=true;}
                    }
                    if(move.X==0&&move.Y==0)releasedSteps++;
                }else if(move.X!=0||move.Y!=0)blocked++;
                samples.WriteLine($"manual,{world.Tick},{hero.Id},{mid.X:F4},{mid.Y:F4},{nearby},{error:F6},{gap:F6},{stride:F6},0,{stride<=.0001},False,False,False");
            }
        }
        GD.Print($"NATURAL MANUAL kind={pass.Kind} actor={hero.Id} moves={manualSteps} near_steps={nearTicks} peak_neighbours={manualNear} blocked={blocked} released_steps={releasedSteps} walkthrough={walked:F4} min_site_distance={minimumDistance:F4} gate_crossings={gateCrossings} attach_gap={attachGap:F6} max_offset={manualError:F6} max_gap={manualGap:F6}");
        Expect(walk>0&&peak>=3&&nearTicks>0&&releasedSteps==0,"覆盖自然拥堵、自主行路、附身穿行和松键停步");
    }
}
