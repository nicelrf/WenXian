using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    readonly List<(float Zoom,int Den,string Name)> patrolFrames=[];
    int patrolFrame;
    bool patrolRecording,groundRecording,bipedRecording;
    void PatrolProbe(){
        try{
            if(captureFrame==0){
                var flags=OS.GetCmdlineUserArgs();
                groundRecording=flags.Contains("--ground-film");
                bipedRecording=flags.Contains("--biped-film");
                patrolRecording=bipedRecording||groundRecording||flags.Contains("--walk-film");
            }
            if(patrolRecording){FilmWalk();return;}
            if(captureFrame++==0){
                int pick=9,when=54;
                foreach(string arg in OS.GetCmdlineUserArgs()){
                    if(arg.StartsWith("--post="))pick=int.Parse(arg.Substring(7));
                    if(arg.StartsWith("--patrol-ticks="))when=int.Parse(arg.Substring(15));
                }
                world=new(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0},[Region.Generate(418,0,96,96)],greatWild:true);
                world.Advance(when);
                EnterWorld();Speed(0);ViewWild(1,world.Mountains!.Dens[pick].Cell);
                var m=world.Maps[1];
                for(float z=Fit(m)*.84f;;z=Math.Min(4,z*1.28205f)){
                    patrolFrames.Add((z,pick,$"{patrolFrames.Count+1:D2}-zoom-{z:0.000}"));
                    if(z>=4)break;
                }
                foreach(var group in world.Mountains.Patrols)
                    patrolFrames.Add((2.85f,group.Den,$"squad-{group.Den:D2}"));
                patrolFrames.Add((0,pick,"patrol-panel"));
                pointer=new(1415,865);toastLife=0;Engine.MaxFps=30;
                SetPatrolView();return;
            }
            if(captureFrame%5!=0){QueueRedraw();return;}
            var f=patrolFrames[patrolFrame];
            Snapshot(f.Name);
            GD.Print($"PATROL VIEW {f.Name} {f.Den} {zoom:F5} t={world.Tick} {camera} live={LiveWilds.Active}");
            if(++patrolFrame<patrolFrames.Count){SetPatrolView();return;}
            GD.Print("PATROL VIEWS PASS ",patrolFrames.Count);
            running=false;GetTree().Quit();
        }catch(Exception ex){GD.PrintErr("PATROL VIEWS FAILED ",ex);running=false;GetTree().Quit(1);}
    }
    // Deterministic one-speed footage with Godot --fixed-fps 30.
    // Only the camera is controlled. Goals, positions and poses are live.
    void FilmWalk(){
        const int span=150,warm=9;
        ReadOnlySpan<int> sites=bipedRecording?[12,9]:groundRecording?[2,9,12,3]:[8,15,19,9,12];
        if(captureFrame++==0){
            world=new(418,0,rules,new(rules.Default){["visitors"]=0},[Region.Generate(418,0,96,96)],greatWild:true);
            EnterWorld();ViewWild(1,world.Mountains!.Dens[sites[0]].Cell);
            pointer=new(1421,863);Speed(1);Engine.MaxFps=30;
        }
        int frame=captureFrame-1;
        if(frame>0&&(frame-1)%(span+warm)>=warm){
            using var screen=GetViewport().GetTexture().GetImage();
            if(screen.SaveJpg(System.IO.Path.Combine(capture,$"walk{patrolFrame:D4}.jpg"),.95f)!=Error.Ok)
                throw new Exception("巡山录制失败");
            patrolFrame++;
        }
        int part=frame/(span+warm);
        if(part==sites.Length){
            GD.Print($"WALK FILM PASS {patrolFrame} t={world.Tick}");
            running=false;GetTree().Quit();return;
        }
        int den=sites[part];
        var m=world.Maps[1];var w=world.Mountains!;
        var crowd=w.Beasts.Where(b=>b.Den==den&&(b.Boss||b.Scout is {Team:>=0})&&b.Dead<0&&
            (!bipedRecording||b.Kind==(part==0?15:13))).ToArray();
        V mid=V.Zero;
        foreach(var b in crowd){
            var from=m.Point(b.From);var to=m.Point(b.Cell);
            mid+=new V(from.X,from.Y).Lerp(new(to.X,to.Y),(float)World.WalkProgress(b,WildTime));
        }
        mid/=crowd.Length;
        int within=frame%(span+warm);
        zoom=bipedRecording?6f:groundRecording?3.15f:part switch{0=>1.65f,1=>1.8f,2=>1.3f,_=>2.45f};
        var aim=mid-V.Down*(bipedRecording?11:groundRecording?12:part==2?92:part<3?69:22);
        if(within==0){
            camera=aim;
            GD.Print($"WALK CLIP {part} t={world.Tick} {string.Join(" ",crowd.Select(b=>b.Name))}");
        }else{
            var diff=aim-camera;
            if(bipedRecording)camera+=diff*.10f;
            else if(diff.Length()>90)camera+=diff.Normalized()*(diff.Length()-90)*.09f;
        }
        toastLife=0;QueueRedraw();
    }
    void SetPatrolView(){
        var f=patrolFrames[patrolFrame];var m=world.Maps[1];
        if(f.Zoom==0){OpenGreatWild();wildPick=f.Den;wildDepth=f.Den/6;QueueRedraw();return;}
        var beasts=world.Mountains!.Beasts.Where(b=>b.Den==f.Den&&b.Scout is {Team:>=0}&&b.Dead<0).ToArray();
        if(beasts.Length<2)throw new Exception("巡山队未集结");
        V sum=V.Zero;
        foreach(var b in beasts){
            var (x,y)=m.Point(b.Cell);var from=m.Point(b.From);
            float t=(float)World.WalkProgress(b,WildTime);
            sum+=new V(from.X,from.Y).Lerp(new(x,y),t);
        }
        camera=sum/beasts.Length-V.Down*16;
        zoom=f.Zoom;QueueRedraw();
    }
}
