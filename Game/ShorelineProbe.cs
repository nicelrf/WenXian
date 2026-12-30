using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    void ShorelineProbe(){
        if(++captureFrame%8!=0)return;
        try{
            const int width=96,islet=width*48+36,shore=islet+5;
            switch(++probeStep){
                case 1:{
                    var cells=new byte[width*width];
                    cells[islet]=(byte)Ground.Grass;
                    for(int r=-8;r<=8;r++)for(int c=0;c<=12;c++)cells[shore+r*width+c]=(byte)Ground.Grass;
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,width,width,pixels:cells)]);
                    EnterWorld();Speed(0);labels=false;toastLife=0;zoom=2.4f;
                    var (x,y)=world.Maps[0].Point(islet);
                    camera=new V(x+96,y+3);
                    break;
                }
                case 2:{
                    Snapshot("shoreline");
                    for(int i=0;i<36;i++)world.SpawnAt(0,islet);
                    savedState=Storage.Hash(world);
                    break;
                }
                case 3:{
                    var m=world.Maps[0];
                    Expect(agents.Count==36&&agents.All(item=>{
                        var foot=(item.v-new V(720,450))/zoom+camera;
                        return !item.flying&&m.CellAt(foot.X,foot.Y)==islet;
                    }),"36 visible figures stay on their one dry tile when every separate spot is full");
                    Expect(Storage.Hash(world)==savedState,"separating the crowd leaves the simulation untouched");
                    Snapshot("crowd-on-islet");
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,width,width,pixels:(byte[])m.Cells.Clone())]);
                    EnterWorld();Speed(0);labels=false;toastLife=0;zoom=3.6f;
                    var (x,y)=m.Point(islet);camera=new V(x+30,y+2);
                    var guardian=world.SpawnAt(0,islet);var ward=world.SpawnAt(0,islet);
                    ward.Born=-7*World.Year;ward.MatureAt=ward.Until=9*World.Year;
                    ward.Guardian=guardian.Id;guardian.Wards=[ward];
                    var flooded=(byte[])m.Cells.Clone();flooded[islet]=0;
                    world.Reshape(0,flooded);
                    break;
                }
                case 4:{
                    Expect(agents.Count==2&&rendered.Count==2&&agents.All(item=>Activity(item.a)==FieldCycle.Swim),
                        "guardian and child use swimming poses after their island floods");
                    Snapshot("guardian-and-child-swimming");
                    GD.Print("SHORELINE COMPLETE");running=false;GetTree().Quit();break;
                }
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr(e.ToString());running=false;GetTree().Quit(2);}
    }
}
