using Godot;
using Stopwatch=System.Diagnostics.Stopwatch;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main
{
    bool measureSavedCalendar;
    ulong calendarProbeStart,calendarProbeDuration;
    long calendarProbeTick;
    int calendarProbeSamples,calendarDraws;
    long calendarRealStart;
    readonly List<double> completedAt=new(6400);
    double calendarWork,calendarSettlement;
    // Called on the simulation owner after the entire step, including AI,
    // monthly settlement and collisions. Read on the UI only after Result().
    void CalendarStep(long tick,long before){
        long end=Stopwatch.GetTimestamp();
        double ms=Stopwatch.GetElapsedTime(before,end).TotalMilliseconds;
        calendarWork+=ms;
        if(tick%World.Month==0)calendarSettlement+=ms;
        completedAt.Add(Stopwatch.GetElapsedTime(calendarRealStart,end).TotalSeconds);
    }

    void SavedCalendarProbe(){
        try{
            if(calendarProbeStart!=0){
                ulong elapsed=Time.GetTicksUsec()-calendarProbeStart;
                if(elapsed>=(ulong)(calendarProbeSamples+1)*3_000_000){
                    calendarProbeSamples++;
                    long advanced=world.Tick-calendarProbeTick;
                    double seconds=elapsed/1e6;
                    GD.Print($"CALENDAR elapsed={seconds:F3} start={calendarProbeTick} tick={world.Tick} advanced={advanced} ticks_per_second={advanced/seconds:F2} date={Date(world.Tick)} rate={speed} debt={carry:F1}");
                }
                if(elapsed<calendarProbeDuration)return;
                double wall=Stopwatch.GetElapsedTime(calendarRealStart).TotalSeconds;
                Speed(0);
                Expect(completedAt.Count==world.Tick-calendarProbeTick,"逐刻计数与实际世界时间一致");
                for(int t=3;t<=wall;t+=3){
                    int done=completedAt.Count(x=>x<=t);
                    GD.Print($"AT {t}s committed={done} actual_rate={done/(t*(double)World.TickRate):F3}");
                }
                for(int i=World.Year;i<=completedAt.Count;i+=World.Year)
                    GD.Print($"YEAR {i/World.Year} tick={calendarProbeTick+i} elapsed={completedAt[i-1]:F5}s");
                GD.Print($"TOTAL simulation_ms={calendarWork:F2} settlement_ms={calendarSettlement:F2} map_hz={(sceneFrame-calendarDraws)/wall:F2} window_fps={Engine.GetFramesPerSecond():F1} memory_MB={System.Environment.WorkingSet/1e6:F0}");
                // Cross-view check is deliberately outside the timed interval.
                // A slow run will otherwise stop on a different simulation tick.
                if(OS.GetCmdlineUserArgs().Contains("--calendar-checksum")){
                    long target=calendarProbeTick+3*World.Year+120;
                    Expect(world.Tick<=target,"固定刻校验需要在目标刻之前结束计时");
                    while(world.Tick<target)world.Advance(1);
                    GD.Print($"UNTIMED CHECK tick={world.Tick} hash={Storage.Hash(world)}");
                }
                GD.Print("CALENDAR PROBE COMPLETE");running=false;GetTree().Quit();return;
            }
            if(++captureFrame%6!=0)return;
            switch(++probeStep){
                case 1:ClickHome(1);break;
                case 2:Expect(view==Page.Saves,"主菜单进入读取存档");Click(915,623);break;
                case 3:
                    Expect(view==Page.Game&&speed==0&&world.Tick>0,"读回退出存档并进入地图");
                    CheckCaptureMap("saved-calendar");
                    GD.Print($"CALENDAR WORLD tick={world.Tick} population={world.People.Count} size={world.Maps[current].Width} viewport={GetWindow().Size} vsync={VSyncEnabled} fps_limit={Engine.MaxFps}");
                    Click(480,53);break;
                case 4:
                    Expect(rateMenu&&SpeedChoiceCount==7,"顶栏可选 20 倍速");
                    calendarProbeDuration=OS.GetCmdlineUserArgs().Contains("--calendar-trace")?30_000_000UL:9_000_000UL;
                    worker??=new TimelineWorker();worker.TickCompleted=CalendarStep;
                    calendarDraws=sceneFrame;
                    bool far=OS.GetCmdlineUserArgs().Contains("--calendar-far");
                    int rate=OS.GetCmdlineUserArgs().Contains("--calendar-one")?1:
                        OS.GetCmdlineUserArgs().Contains("--calendar-five")?5:
                        OS.GetCmdlineUserArgs().Contains("--calendar-ten")?10:20;
                    float original=zoom;
                    calendarRealStart=Stopwatch.GetTimestamp();
                    Click(rate==1?276:rate==5?504:rate==20?618:560,125);
                    if(far){zoom=Fit(world.Maps[current])*.84f;camera=Vector2.Zero;following=0;QueueRedraw();}
                    Expect(speed==rate&&!rateMenu,$"地图已开始 {rate} 倍速推演");
                    GD.Print($"VIEW original={original:F7} zoom={zoom:F7} minimum={Fit(world.Maps[current])*.84f:F7} rate={rate}");
                    calendarProbeTick=world.Tick;calendarProbeStart=Time.GetTicksUsec();break;
            }
        }catch(Exception e){GD.PrintErr("CALENDAR PROBE FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
