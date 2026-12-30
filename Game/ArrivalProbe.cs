using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    readonly List<string> waves=["run,seconds,ticks,rate,arrival_loop_ms,decision_loop_ms,return_loop_ms,worst_ms,peak_tick,actors"];
    Region[]? waveMaps;
    int wave,warmup;
    double arrivalLoop,decisionLoop,returnLoop,peakLoop;
    long peakTick,lastTick;
    // Time complete engine iterations including Advance and the map draw, with
    // the camera on the destination. Exclude world creation and texture warm-up.
    void ArrivalTest(){
        try{
            ulong now=Time.GetTicksUsec();
            if(warmup==0){
                waveMaps??=Enumerable.Range(0,5).Select(i=>Region.Generate(418,i,999,999)).ToArray();
                world=new World(418,0,rules,maps:waveMaps);
                int dest=world.LandSpot(4);
                for(int j=0;j<10000;j++){
                    var p=world.SpawnOnLand();world.Promote(p,true);world.Promote(p,true);
                    if(!world.Send(p,dest,false)||p.Mode!=Way.Flight)throw new Exception("missing departure");
                }
                EnterWorld();Locate(dest);Speed(0);toastLife=0;
                warmup=1;return;
            }
            if(warmup<40){
                if(++warmup==40){Speed(5);measuredStart=lastFrame=now;lastTick=0;peakLoop=0;}
                return;
            }
            int arrival=checked((int)world.Crossings[0].Due),decision=arrival+world.I("stay")*World.Month;
            double ms=(now-lastFrame)/1000d;
            bool HitTick(int t)=>lastTick<t&&world.Tick>=t;
            if(HitTick(arrival)){
                arrivalLoop=ms;
                if(world.People.Count!=10000||world.People.Any(a=>world.OnMap(a)!=4||a.Trips!=1)
                    ||world.Crossings.Count!=10000||world.Crossings.Any(c=>c.End!=arrival))throw new Exception("arrival mismatch");
            }
            if(HitTick(decision))decisionLoop=ms;
            if(HitTick(decision+arrival))returnLoop=ms;
            if(ms>peakLoop){peakLoop=ms;peakTick=world.Tick;}
            lastFrame=now;lastTick=world.Tick;
            if(world.Tick<decision+arrival+15)return;
            double elapsed=(now-measuredStart)/1000000d;
            waves.Add($"{++wave},{elapsed:F3},{world.Tick},{world.Tick/elapsed:F3},{arrivalLoop:F3},{decisionLoop:F3},{returnLoop:F3},{peakLoop:F3},{peakTick},{world.People.Count}");
            GD.Print(waves[^1]);
            File.WriteAllLines(System.IO.Path.Combine(capture,"waves.csv"),waves);
            Speed(0);warmup=0;
            if(wave==4){GD.Print("ARRIVAL COMPLETE");running=false;GetTree().Quit();}
        }catch(Exception e){GD.PrintErr("ARRIVAL FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
