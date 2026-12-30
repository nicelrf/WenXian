using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    ulong throughputStart,throughputReady;
    long throughputTick;
    int throughputRate,throughputScene;
    double throughputDebt,throughputPeakDebt;
    byte[]? throughputCheckpoint;
    bool throughputLegacyClock;

    void SpeedThroughputProbe(){
        try{
            ulong now=Time.GetTicksUsec();
            if(throughputReady==0){
                string[] args=OS.GetCmdlineUserArgs();
                throughputLegacyClock=args.Contains("--speed-legacy");
                int Option(string key,int fallback){
                    string? arg=Array.Find(args,value=>value.StartsWith(key,StringComparison.Ordinal));
                    return arg==null?fallback:int.Parse(arg[key.Length..]);
                }
                int population=Option("--speed-pop=",2000);
                throughputRate=Option("--speed-rate=",20);
                var maps=Enumerable.Range(0,3).Select(i=>Region.Generate(418+i*37,i,512,512)).ToArray();
                world=new World(418,population,rules,maps:maps,linkMaps:true,greatWild:true);
                CheckCaptureMap("speed-throughput");
                world.Advance(Option("--speed-age=",World.Year));
                if(args.Contains("--speed-compare")){
                    var checkpoint=Path.Combine(capture,"fixture","throughput.wxs");
                    Storage.Write(checkpoint,world);
                    throughputCheckpoint=File.ReadAllBytes(checkpoint);
                    world=Storage.Decode(throughputCheckpoint,rules);
                }
                GD.Print($"SPEED WORLD seed=418 tick={world.Tick} initial_population={population} population={world.People.Count} rate={throughputRate} legacy_clock={throughputLegacyClock}");
                speedLimit=20;Engine.MaxFps=Option("--speed-fps=",60);
                EnterWorld();Speed(0);toastLife=0;
                throughputReady=Time.GetTicksUsec()+800_000;return;
            }
            if(now<throughputReady)return;
            if(speed==0){Speed(throughputRate);throughputReady=now+1_500_000;return;}
            if(throughputStart==0){
                throughputStart=now;throughputTick=world.Tick;throughputScene=sceneFrame;
                throughputDebt=carry;
            }
            throughputPeakDebt=Math.Max(throughputPeakDebt,carry);
            double seconds=(now-throughputStart)/1e6;
            if(seconds<10)return;
            int frames=sceneFrame-throughputScene;
            long ticks=world.Tick-throughputTick;
            GD.Print($"SPEED RESULT target={speed*World.TickRate} ticks={ticks} seconds={seconds:F3} ticks_per_second={ticks/seconds:F2} debt_start={throughputDebt:F2} debt_end={carry:F2} debt_peak={throughputPeakDebt:F2} map_hz={frames/seconds:F2} fps={Engine.GetFramesPerSecond():F1}");
            Speed(0);
            if(throughputCheckpoint!=null){
                var direct=Storage.Decode(throughputCheckpoint,rules);
                direct.Advance(world.Tick-direct.Tick);
                Expect(Storage.Hash(direct)==Storage.Hash(world),"同一存档、同一游戏刻的后台推演和逐刻对照一致");
            }
            GD.Print("SPEED THROUGHPUT COMPLETE");running=false;GetTree().Quit();
        }catch(Exception e){GD.PrintErr("SPEED THROUGHPUT FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
