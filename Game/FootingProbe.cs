using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    Actor? referenceWalker;
    // Three measured lanes plus the former fixed-rate cycle. Hold each actor
    // at the destination instead of letting the AI choose a new goal.
    void FootingFilm(){
        try{
            int f=captureFrame++;
            if(f==0){
                const int width=64;
                var m=Region.Generate(418,0,width,width,pixels:Enumerable.Repeat((byte)1,width*width).ToArray());
                world=new World(418,0,rules,maps:[m]);
                EnterWorld();ResetFields();zoom=4;camera=new(0,-12);labels=false;toastLife=0;pointer=new(1420,65);
                lifeEnabled=false;
                for(int i=0;i<4;i++){
                    int row=i==3?0:i+1;
                    int start=width*(32+row)+28+row;
                    int[] path=Enumerable.Range(0,5).Select(n=>start+n*(1-width)).ToArray();
                    var p=world.SpawnAt(0,start);
                    p.Focus=world.Locate(0,path[^1]);
                    var (x,y)=m.Point(path[^1]);
                    world.FollowField(p,p.Focus,x,y,path,i==0?Work.Stroll:Work.Wander,"行步实测",
                        purpose:i==2?JourneyPurpose.Support:JourneyPurpose.Routine);
                    if(i==3){
                        referenceWalker=p;
                        p.Until=(long)Math.Ceiling(p.Route!.Length*World.TickRate/2.7);
                        p.Leg=null;
                    }
                    GD.Print($"lane {i} {p.Name} {p.Until} ticks");
                }
            }else{
                if(rendered.Count!=4||Sky.DetailCount!=4)throw new Exception("missing actors");
                Snapshot($"step{f-1:000}");
            }
            if(f==384){GD.Print("FOOTING COMPLETE");GetTree().Quit();running=false;return;}
            double tick=f*World.TickRate/24d;
            world.Tick=(long)tick;carry=tick-world.Tick;motionTime=tick/World.TickRate;
            foreach(var p in world.People)if(p.Moving&&world.Tick>=p.Until){
                p.Facing=world.MotionAt(p).Facing;p.Act=Work.Rest;p.X=p.ToX;p.Y=p.ToY;
            }
            QueueRedraw();
        }catch(Exception ex){GD.PrintErr("FOOTING FAILED ",ex);running=false;GetTree().Quit(2);}
    }
    void DrawFootingFilm(){
        GatherPeople();Terrain(world.Maps[current]);
        scenery.RemoveAll(p=>p.Foot.X is >130 and <1330&&p.Foot.Y>150);
        DrawScene();
        var band=new Color("142f2df5");
        Fill(0,0,1440,117,band);
        T(44,77,"问仙   行路",44,gold,-1,0,true);
        T(320,75,"同一段路   ·   5.66 格   ·   一倍速",25,white);
        T(1386,76,$"{motionTime:0.00} 秒",32,gold,216,2);
        Line(0,116,1440,gold);
        string[] titles=["闲逛","赶路","奔跑","原版"];
        for(int i=0;i<4;i++){
            var p=world.People[i];
            int row=i==3?0:i+1;
            int y=306+row*128;
            var tone=i==3?new Color("eccab0"):gold;
            Fill(26,y-91,120,72,band);T(86,y-46,titles[i],29,tone,114,1,true);
            Line(168,y+12,1100,new Color("fee2a787"));
            for(int k=0;k<=4;k++)Fill(207+256*k,y+6,2,13,new Color("fff1c7ca"));
            Fill(1286,y-91,130,72,band);
            bool done=FieldTime>=p.Until;
            T(1351,y-60,done?"抵达":"在途",17,done?gold:silver,116,1);
            T(1351,y-33,$"{Math.Min(FieldTime,p.Until)/World.TickRate:0.0} 秒",21,white,124,1);
        }
        Fill(0,778,1440,122,band);Line(0,778,1440,gold);
        T(47,832,"脚步与路程",25,gold);
        T(47,868,"看落脚、换重心和收步",18,silver);
        for(int i=0;i<3;i++){
            var a=world.People[i];var leg=a.Leg!;
            double left=1-leg.Spent(leg.At(Math.Clamp(FieldTime/a.Until,0,1),a));
            int x=371+350*i;
            T(x,836,titles[i]+"   体力",21,white);
            T(x+260,836,$"{left*100:0.0}%",23,gold,128,2);
            Bar(x,855,260,(float)left,new Color("63bd9a"));
        }
    }
}
