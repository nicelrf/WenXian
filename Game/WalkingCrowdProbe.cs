using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    IEnumerator<int>? walkingCrowd;
    readonly Dictionary<int,AirPose> crowdClearPoses=[];

    void WalkingCrowdTest(){
        try{
            if(walkingCrowd==null){Engine.MaxFps=60;walkingCrowd=CheckWalkingCrowd().GetEnumerator();}
            if(walkingCrowd.MoveNext())return;
            walkingCrowd.Dispose();walkingCrowd=null;
            GD.Print("WALKING CROWD COMPLETE");running=false;GetTree().Quit();
        }catch(Exception e){
            walkingCrowd?.Dispose();walkingCrowd=null;
            GD.PrintErr("WALKING CROWD FAILED ",e);running=false;GetTree().Quit(2);
        }
    }

    IEnumerable<int> CheckWalkingCrowd(){
        int testSeed=418;
        foreach(string arg in OS.GetCmdlineUserArgs())
            if(arg.StartsWith("--walking-crowd-seed=",StringComparison.Ordinal))testSeed=int.Parse(arg[21..]);
        const int size=256;
        var terrain=Region.Generate(testSeed,0,size,size,forest:10,mountains:10);
        int clearing=Enumerable.Range(16*size,size*(size-32)).First(c=>c%size is >=16 and <size-16&&
            Enumerable.Range(-10,21).All(y=>Enumerable.Range(-10,21).All(x=>terrain.Cells[c+y*size+x]==(byte)Ground.Grass)));
        var (x0,y0)=terrain.Point(clearing);
        var map=terrain;
        void Setup(){
            map=terrain.Copy();
            world=new World(testSeed,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["sectChance"]=0},maps:[map]);
            EnterWorld();Speed(0);zoom=1.82f;camera=new(x0,y0-14);labels=false;toastLife=0;
            seed=testSeed;
        }
        Actor Place(int dx,int dy){
            double x=x0+dx,y=y0+dy;
            var p=Artisan(map.CellAt(x,y),27);
            p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;p.Until=World.Year*3;
            return p;
        }
        void Rows(int halfWidth,int[] rows){
            foreach(int y in rows)for(int x=-halfWidth;x<=halfWidth;x+=24)Place(x,y);
        }
        using var log=File.CreateText(System.IO.Path.Combine(capture,"foot-samples.csv"));
        log.WriteLine("mode,tick,actor,nearby,screen_error,step_boundary_gap,stride,step_animation_error,waiting,on_original_route,clear_road,stroll_pose");
        double ProjectedError(Actor p,Motion at){
            foreach(var item in rendered)if(item.id==p.Id){
                if(item.tiny)throw new Exception("foot was rendered as a distant marker");
                return Screen(at.X,at.Y).DistanceTo(item.v)/zoom;
            }
            throw new Exception($"missing rendered actor {p.Id} at tick {world.Tick}");
        }
        static double Gap(Motion a,Motion b){
            double x=b.X-a.X,y=b.Y-a.Y;
            return Math.Sqrt(x*x+y*y);
        }
        int Nearby(Actor p,Motion at)=>world.People.Count(q=>q!=p&&Gap(at,world.MotionAt(q,.5))<88);
        void Paint(Actor? follow=null){
            carry=.5;
            crowdClearPoses.Clear();
            if(follow!=null)Track(follow);
            QueueRedraw();
        }

        Setup();
        var hero=Place(-192,0);
        var blocker=Place(192,0);
        Rows(144,[-112,-82,-52,-22,22,52,82,112]);
        world.Advance(1);
        Select(hero.Id,true,false);Press(Key.F);
        Expect(world.IsPossessed(hero),"F 接管扎堆场景中的修士");
        HoldKey(Key.D,true);
        var manualEnd=world.DisplayMotion(hero,1);
        double manualError=0,manualJump=0,straightSide=0,stopDrift=0;
        int stopped=0,closestCrowd=0,minModels=int.MaxValue,period=0;
        bool crowdShot=false;
        V stoppedFoot=default;
        for(int tick=0;tick<410;tick++){
            UpdatePossessionInput();world.Advance(1);
            int drawn=sceneFrame;
            do{Paint(hero);yield return 0;}while(drawn==sceneFrame);
            var start=world.DisplayMotion(hero,0);var middle=world.DisplayMotion(hero,.5);var end=world.DisplayMotion(hero,1);
            double error=ProjectedError(hero,middle),jump=Gap(manualEnd,start),stride=Gap(start,end);
            int neighbours=Nearby(hero,middle);
            log.WriteLine($"manual,{world.Tick},{hero.Id},{neighbours},{error:F6},{jump:F6},{stride:F6},0,{stride<.0001},{stride>=.0001},False,False");
            manualError=Math.Max(manualError,error);manualJump=Math.Max(manualJump,jump);manualEnd=end;
            closestCrowd=Math.Max(closestCrowd,neighbours);minModels=Math.Min(minModels,rendered.Count);
            if(!crowdShot&&Math.Abs(end.X-x0)<4){Snapshot("possession-in-crowd");crowdShot=true;}
            if(period==0){
                straightSide=Math.Max(straightSide,Math.Abs(end.Y-y0));
                stopped=stride<.0001&&end.X>x0+140?stopped+1:0;
                if(stopped>=8){HoldKey(Key.D,false);HoldKey(Key.S,true);period=1;}
            }else if(period==1&&end.Y>=y0+21){
                HoldKey(Key.S,false);HoldKey(Key.D,true);period=2;
            }else if(period==2&&end.X>x0+224){
                HoldKey(Key.D,false);stoppedFoot=new((float)end.X,(float)end.Y);period=3;
            }else if(period>=3){
                stopDrift=Math.Max(stopDrift,stoppedFoot.DistanceTo(new((float)end.X,(float)end.Y)));
                if(++period==12)break;
            }
        }
        GD.Print($"CROWD MANUAL seed={testSeed} cell={clearing} population={world.People.Count} min_drawn={minModels} neighbours_in_88={closestCrowd} stage={period} blocked_ticks={stopped} end_x={manualEnd.X-x0:F3} blocker_x={blocker.X-x0:F3} render_error={manualError:F6} tick_gap={manualJump:F6} sideways={straightSide:F6} released={stopDrift:F6}");
        bool manualOk=period==12&&crowdShot&&closestCrowd>=18&&minModels>=80;

        Setup();
        Place(0,0);Place(-24,-32);Place(24,32);
        Rows(216,[-124,-92,92,124]);
        var routes=new Dictionary<int,(Actor Person,int Goal)>();
        foreach(int y in new[]{-64,-32,0,32,64})foreach(int sign in new[]{-1,1})for(int i=0;i<2;i++){
            var p=Place(sign*(196+48*i),y);
            int goal=world.Locate(0,map.CellAt(x0-sign*240,y0+y));
            routes.Add(p.Id,(p,goal));
            Expect(world.Send(p,goal,true),"相向修士已启程 "+p.Id);
        }
        var prior=new Dictionary<int,Motion>();
        var clearEnd=new Dictionary<int,double>();
        var finished=new HashSet<int>();
        var departed=new HashSet<int>();
        double autoError=0,autoJump=0,arrivalJump=0,gaitError=0,sideStep=0;
        int slowing=0,waiting=0,passed=0,blocked=0,autoCrowd=0,grouped=0;
        int clearSteps=0,clearPoses=0,stationaryWalkPoses=0,afterRoutes=0;
        double clearGaitError=0,clearPhaseGap=0,recoveryJump=0;
        var clearingActors=new HashSet<int>();
        World? loaded=null;
        bool resumed=false;
        double widestGap=0;int widestActor=0;long widestTick=0;
        bool autoShot=false;
        for(int tick=0;tick<540&&afterRoutes<60;tick++){
            world.Advance(1);
            if(loaded!=null){
                loaded.Advance(1);
                resumed=Storage.Hash(loaded)==Storage.Hash(world);
                loaded=null;
            }
            int drawn=sceneFrame;
            do{Paint();yield return 0;}while(drawn==sceneFrame);
            grouped=Math.Max(grouped,Sky.CrowdCount);
            foreach(var (p,goal) in routes.Values){
                if(finished.Contains(p.Id)&&p.Moving)departed.Add(p.Id);
                if(departed.Contains(p.Id))continue;
                var start=world.MotionAt(p);var middle=world.MotionAt(p,.5);var end=world.MotionAt(p,1);
                double error=ProjectedError(p,middle),jump=prior.TryGetValue(p.Id,out var old)?Gap(old,start):0;
                double stride=Gap(start,end),animationError=0;
                bool advancing=!finished.Contains(p.Id)&&p.OwnJourney&&p.Target==goal;
                bool held=advancing&&p.Step is {Wait:true};
                bool clearingRoad=p.Step is {ClearRoad:true}&&world.WalkingNow(p);
                bool strollPose=crowdClearPoses.TryGetValue(p.Id,out var pose)&&
                    pose.First is >=StrideBank.Walk and <StrideBank.Walk+StrideBank.Frames&&
                    pose.Next is >=StrideBank.Walk and <StrideBank.Walk+StrideBank.Frames;
                double dx=end.X-start.X,dy=2*(end.Y-start.Y);
                double stepPixels=Math.Sqrt(dx*dx+dy*dy);
                autoError=Math.Max(autoError,error);
                if(!advancing){
                    if(finished.Add(p.Id)){
                        if(p.Site==goal)passed++;
                        if(p.Why.Contains("拥挤",StringComparison.Ordinal))blocked++;
                        arrivalJump=Math.Max(arrivalJump,jump);
                    }else recoveryJump=Math.Max(recoveryJump,jump);
                    if(clearingRoad){
                        var begin=world.Footwork(p);
                        var middleStep=world.Footwork(p,.5);
                        var endStep=world.Footwork(p,1);
                        animationError=Math.Max(Math.Abs(endStep.Pixels-begin.Pixels-stepPixels),
                            Math.Abs(middleStep.Pixels-begin.Pixels-stepPixels*.5));
                        clearGaitError=Math.Max(clearGaitError,animationError);
                        if(clearEnd.TryGetValue(p.Id,out double prevPixels))
                            clearPhaseGap=Math.Max(clearPhaseGap,Math.Abs(prevPixels-begin.Pixels));
                        clearEnd[p.Id]=endStep.Pixels;
                        if(stride>.0001){
                            clearingActors.Add(p.Id);
                            if(strollPose)clearPoses++;
                            if(++clearSteps==1){
                                Snapshot("stepping-aside");
                                loaded=Storage.Decode(Storage.Encode(world),rules);
                                var restored=loaded.Get(p.Id)!;
                                Expect(loaded.MotionAt(restored,.5)==middle&&loaded.Footwork(restored,.5)==middleStep,
                                    "让路中途存读保留落脚点和步态");
                            }
                        }else if(strollPose)stationaryWalkPoses++;
                    }else clearEnd.Remove(p.Id);
                }else{
                    autoJump=Math.Max(autoJump,jump);sideStep=Math.Max(sideStep,Math.Abs(end.Y-p.FromY));
                    if(held){if(stride>.0001)slowing++;else waiting++;}
                    if(world.WalkingNow(p)){
                        animationError=Math.Abs(world.Footwork(p,1).Pixels-world.Footwork(p).Pixels-stepPixels);
                        gaitError=Math.Max(gaitError,animationError);
                    }
                }
                if(jump>widestGap){widestGap=jump;widestActor=p.Id;widestTick=world.Tick;}
                prior[p.Id]=end;
                int neighbours=Nearby(p,middle);autoCrowd=Math.Max(autoCrowd,neighbours);
                log.WriteLine($"auto,{world.Tick},{p.Id},{neighbours},{error:F6},{jump:F6},{stride:F6},{animationError:F6},{held},{advancing},{clearingRoad},{strollPose}");
                if(!autoShot&&neighbours>=12&&held&&stride>.0001){Snapshot("autonomous-in-crowd");autoShot=true;}
            }
            if(finished.Count==routes.Count)afterRoutes++;
        }
        GD.Print($"CROWD AUTO seed={testSeed} population={world.People.Count} routes={routes.Count} arrived={passed} blocked={blocked} grouped={grouped} near_88={autoCrowd} moving_wait={slowing} stopped_wait={waiting} side_travel={sideStep:F4} render_error={autoError:F6} tick_gap={autoJump:F6} arrival_gap={arrivalJump:F6} recovery_gap={recoveryJump:F6} gait_error={gaitError:F6} largest_gap_actor={widestActor} largest_gap_tick={widestTick}");
        GD.Print($"CROWD CLEAR seed={testSeed} clearing_steps={clearSteps} clearing_actors={clearingActors.Count} stroll_poses={clearPoses} stationary_walk_poses={stationaryWalkPoses} stride_error={clearGaitError:F6} phase_gap={clearPhaseGap:F6} resumed={resumed}");
        Expect(manualOk,"穿过百人窄缝，持续按键受阻，绕开后松键");
        Expect(autoShot&&passed>0&&grouped>=80&&slowing>0&&waiting>0,"覆盖人群中的自主绕行、慢步与完全等待");
        Expect(manualError<.01&&manualJump<.01&&straightSide<.01&&stopDrift<.01,"附身鞋底落点和运动轨迹连续");
        Expect(autoError<.01&&autoJump<.01&&arrivalJump<.01&&recoveryJump<.01&&gaitError<.001,"自主修士脚点、步态和行程交接连续");
        Expect(clearSteps>0&&clearPoses==clearSteps&&stationaryWalkPoses==0&&clearGaitError<.001&&clearPhaseGap<.001,
            "堵久让路时按实际步幅迈步，停住时收步");
        Expect(resumed,"让路途中读档后继续推演一致");
    }
}
