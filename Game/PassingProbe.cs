using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    // Capture the normal map at thirty samples per simulation second.
    // The simulation advances just once per three frames. No manual actor offsets.
    void PassingTest(){
        try{
            if(captureFrame++==0){
                FieldStage(23,true);
                var m=world.Maps[0];
                var left=Artisan(m.CellAt(-192,16),29,20);
                var right=Artisan(m.CellAt(192,16),34,27);
                if(world.GuideWalk(left,0,m.CellAt(192,16))!=""||world.GuideWalk(right,0,m.CellAt(-192,16))!="")
                    throw new Exception("cannot start routes");
                long middle=(left.Until+right.Until)/4;
                GD.Print($"PASSING turn {left.Until}/{right.Until}, mid {middle}");
                world.Advance(Math.Max(1,middle-45));carry=0;zoom=3.6f;camera=new(0,0);
                QueueRedraw();return;
            }
            int frame=captureFrame-2;
            if(rendered.Count!=2)throw new Exception($"passing frame {frame}, visible {rendered.Count}");
            foreach(var item in rendered){
                var actual=world.Where(world.Get(item.id)!,carry);
                if(Screen(actual.X,actual.Y).DistanceTo(item.v)>.05)throw new Exception($"display shift at {frame}");
            }
            var delta=(rendered[0].v-rendered[1].v)/zoom;
            if(Math.Abs(delta.X)<21.49&&Math.Abs(delta.Y)<27.49)throw new Exception($"contact at {frame}");
            if(frame%30==15)GD.Print($"PASS frame {frame}: {delta.X:F2} / {delta.Y:F2}");
            if(OS.GetCmdlineUserArgs().Contains("--film")||frame is 15 or 102 or 135 or 171 or 255)
                Snapshot($"passing-{frame:D3}");
            if(frame>=269){
                if(world.Where(world.People[0]).X<=0||world.Where(world.People[1]).X>=0)throw new Exception("did not cross");
                GD.Print("PASSING COMPLETE");running=false;GetTree().Quit();return;
            }
            if(frame%3==2)world.Advance(1);
            carry=((frame+1)%3)/3.0;
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("PASSING FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
