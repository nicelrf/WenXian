using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    Region? alternative,untouched;
    int wilderness,other,water;
    void WildTest(){
        if(++captureFrame%5!=0)return;
        try{
            var m=world.Maps[current];
            void ClickCell(int k){var p=CellScreen(m,k);Click(p.X,p.Y);}
            void DragTo(int k){
                var p=CellScreen(m,k);
                GetViewport().PushInput(new InputEventMouseMotion{Position=p,GlobalPosition=p,ButtonMask=MouseButtonMask.Left},true);
            }
            switch(++probeStep){
                case 1:Expect(world.People.Count==0&&!live,"no menu population");ClickHome(0);break;
                case 2:Snapshot("creation");untouched=drafts[1];Click(1225,761);break;
                case 3:
                    if(variants.Count<6){probeStep--;return;}
                    Expect(variants.Select(c=>Geography.Shape(c.map.Seed)).Distinct().Count()==6,"six different relief families");
                    pointer=new(777,74);break;
                case 4:Snapshot("choices");alternative=variants[1].map;Click(724,345);break;
                case 5:
                    Expect(view==Page.Create&&Draft==alternative&&drafts[1]==untouched,"replace only chosen region");
                    Click(318,557);break;
                case 6:
                    Expect(Draft.Seed==alternative!.Seed&&!Draft.Cells.SequenceEqual(alternative.Cells)&&drafts[1]==untouched,"sea level keeps the same seed");
                    terrainSeed="381907";Click(910,169);probeStep=-3;break;
                case -2:
                    Expect(Draft.Cells.SequenceEqual(Region.Generate(381907,0,Region.DefaultSize,Region.DefaultSize).Cells),"typed terrain seed reproduces candidate");
                    Press(Key.Escape);probeStep=6;break;
                case 7:ClickHome(0);break;
                case 8:Click(305,758);break;
                case 9:
                    Expect(world.Tick==0&&world.People.Count==0&&speed==0,"empty paused world");
                    toastLife=0;pointer=new(1350,54);break;
                case 10:
                    Snapshot("empty");savedState=Storage.Hash(world);Press(Key.P);
                    water=m.CellAt(-1900,400);
                    if(m.Land(water)||m.Cells[water]!=0)water=Enumerable.Range(0,m.Cells.Length).First(i=>m.Cells[i]==0&&CellScreen(m,i).Y>250);
                    ClickCell(water);break;
                case 11:
                    Expect(placing&&savedState==Storage.Hash(world),"water rejected without altering world");
                    wilderness=Enumerable.Range(0,m.Cells.Length).First(i=>m.OpenGround(i)&&
                        m.Cells[i]==1&&i%m.Width<m.Width-5&&Enumerable.Range(1,4).All(j=>m.OpenGround(i+j)&&m.Cells[i+j]==1));
                    other=wilderness+4;
                    var focus=m.Point(wilderness+2);camera=new V(focus.X,focus.Y);zoom=1.6f;
                    pointer=CellScreen(m,wilderness);toastLife=0;break;
                case 12:
                    Expect(savedState==Storage.Hash(world)&&HoverCell()==wilderness,"hover preview is read-only");
                    var p=CellScreen(m,wilderness);
                    GetViewport().PushInput(new InputEventMouseButton{Position=p,GlobalPosition=p,ButtonIndex=MouseButton.Left,ButtonMask=MouseButtonMask.Left,Pressed=true},true);
                    for(int k=wilderness+1;k<=other;k++)DragTo(k);
                    DragTo(wilderness);
                    GetViewport().PushInput(new InputEventMouseButton{Position=p,GlobalPosition=p,ButtonIndex=MouseButton.Left,Pressed=false},true);
                    break;
                case 13:
                    Expect(world.People.Count==5&&world.People.Select(a=>m.CellAt(a.X,a.Y)).SequenceEqual(Enumerable.Range(wilderness,5)),"drag respects exact land cells and skips repeats");
                    Click(608,781);break;
                case 14:
                    Expect(dropSize==5&&world.People.Count==5,"toolbar consumes clicks");
                    pointer=CellScreen(m,wilderness+2+m.Width);
                    if(!m.OpenGround(HoverCell()))pointer=CellScreen(m,other);
                    break;
                case 15:Snapshot("brush");Click(pointer.X,pointer.Y);break;
                case 16:
                    Expect(world.People.Count==10,"five new people from one click");
                    Press(Key.Tab);break;
                case 17:
                    Expect(counts[1]==0&&placing&&current==1,"switching maps never spawns anyone");
                    int ground=m.FindLand(m.Cells.Length/2);Locate(world.Locate(current,ground));ClickCell(ground);break;
                case 18:
                    Expect(world.People.Count==15&&counts[1]==5,"second map requires a click");
                    Press(Key.Escape);Press(Key.Home);break;
                case 19:
                    Expect(!placing&&speed==0,"cancel placement without resuming");
                    Snapshot("islands");Press(Key.F5);savedState=Storage.Hash(world);
                    var marker=rendered.First(dot=>dot.tiny);
                    Expect(ActorAt(marker.v)>0,"overview markers use their rendered position");break;
                case 20:Press(Key.F9);break;
                case 21:Click(924,541);break;
                case 22:
                    Expect(Storage.Hash(world)==savedState,"manual world quicksave preserves free placement");
                    Select(1);zoom=4;Track(world.Get(1)!);toastLife=0;pointer=new V(1390,65);break;
                case 23:Snapshot("detail");Press(Key.Space);break;
                case 27:
                    Expect(world.Tick>0,"resume after placement");GD.Print("WILD COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("WILD FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
