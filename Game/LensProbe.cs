using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

// Real map, terrain, rig submission and UI. Control world time and alternate
// two fixed populations so camera churn can be compared across builds.
public partial class Main {
    int lens=-1,lastLensScene;
    ulong lensTime;
    readonly List<string> lensRows=new(3001){"i,test,t,step,x,zoom,shown,parts,grouped,scene,ms,heap_mib,ws_mib"};
    void LensProbe(){
        try{
            var now=Time.GetTicksUsec();
            if(lens<0){
                Engine.MaxFps=0;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                var m=Region.Generate(418,0,160,160,pixels:Enumerable.Repeat((byte)Ground.Grass,160*160).ToArray());
                world=new World(418,0,rules,maps:[m]);
                EnterWorld();Speed(0);zoom=2.2f;camera=V.Zero;labels=false;toastLife=0;pointer=new(1379,40);
                world.Tick=100;carry=0;
                foreach(var side in new[]{-1,1})for(int r=0;r<10;r++)for(int c=0;c<6;c++){
                    double x=side*1100+(c-2.5)*31,y=(r-4.5)*17;
                    int loc=m.CellAt(x,y);
                    Actor MakeAt(double pos){
                        var p=world.SpawnAt(0,loc);p.X=p.FromX=pos;p.Y=p.FromY=y;
                        p.Act=Work.Rest;p.Since=0;p.Until=World.Year;return p;
                    }
                    var a=MakeAt(x-7.5);var b=MakeAt(x+7.5);
                    a.Moment=b.Moment=new SocialMoment(Gesture.Scroll,a.Id,b.Id,90,22);
                }
                GD.Print($"LENS {GetWindow().Size} {world.People.Count} paused");
            }else{
                if(lastLensScene==sceneFrame){QueueRedraw();return;}
                var t=lens%180;
                int block=lens/180%6;
                if(t>12&&((block==2&&camera.X==0)?rendered.Count!=0:rendered.Count<25))
                    throw new Exception($"lost actors {lens} {camera.X} {rendered.Count}");
                lensRows.Add(FormattableString.Invariant($"{lens},{block},{t},{t%6},{camera.X},{zoom},{rendered.Count},{socialParts.Count},{Sky.CrowdCount},{sceneFrame},{(now-lensTime)*.001:F4},{GC.GetTotalMemory(false)>>20},{(t%10==0?System.Environment.WorkingSet>>20:0)}"));
                if(t==179)GD.Print($"block {lens/180} count={rendered.Count} active={socialParts.Count} grouped={Sky.CrowdCount}");
            }
            if(++lens>=12*180){
                File.WriteAllLines(System.IO.Path.Combine(capture,"frames.csv"),lensRows);
                GD.Print("LENS COMPLETE");GetTree().Quit();return;
            }
            int mode=lens/180%6;
            bool other=lens/6%2!=0;
            camera=new(other&&mode==1?1100:other&&mode==2?0:-1100,0);
            zoom=mode switch{3 when other=>3.55f,4 when other=>2.5f,5=>other?3.9f:1.08f,_=>2.2f};
            lastLensScene=sceneFrame;QueueRedraw();lensTime=Time.GetTicksUsec();
        }catch(Exception ex){GD.PrintErr("LENS ERROR ",ex);GetTree().Quit(2);}
    }
}
