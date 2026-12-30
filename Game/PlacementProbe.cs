using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    V[] placementSpots=[];
    V placementStart,placementFar;

    void PlacementTest(){
        if(++captureFrame%5!=0)return;
        try{
            var map=world.Maps[current];
            void Mouse(V at,bool down){
                var pos=at+Position;
                GetViewport().PushInput(new InputEventMouseButton{Position=pos,GlobalPosition=pos,
                    ButtonIndex=MouseButton.Left,Pressed=down,ButtonMask=down?MouseButtonMask.Left:0},true);
            }
            void Move(V at,bool down){
                var pos=at+Position;
                GetViewport().PushInput(new InputEventMouseMotion{Position=pos,GlobalPosition=pos,
                    ButtonMask=down?MouseButtonMask.Left:0},true);
            }
            void ClickAt(V at)=>Click(at.X,at.Y);
            bool Ground(V at){pointer=at;return OnGround()&&map.OpenGround(HoverCell());}
            switch(++probeStep){
                case 1:
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,1000,1000)],greatWild:true);
                    EnterWorld();Speed(0);Press(Key.P);break;
                case 2:
                    Expect(placing&&dropSize==1&&zoom==Fit(map)&&world.People.Count==0,"1000×1000 generated map, default one person at full view");
                    placementSpots=(from row in Enumerable.Range(0,7) from col in Enumerable.Range(0,13)
                        let spot=new V(390+col*55,245+row*55) where Ground(spot) select spot).ToArray();
                    placementStart=placementSpots.First(p=>Ground(p+new V(12,0)));
                    placementFar=placementSpots.First(p=>p.DistanceTo(placementStart)>180);
                    savedState=Storage.Hash(world);Move(placementStart,false);
                    Expect(Storage.Hash(world)==savedState,"hover does not change the world");
                    ClickAt(placementStart);Expect(world.People.Count==1,"default click adds one person");
                    Click(608,781);break;
                case 3:
                    ClickAt(placementStart);Expect(world.People.Count==6,"five-person click adds five");
                    Click(691,781);break;
                case 4:
                    Mouse(placementStart,true);
                    int start=HoverCell();
                    Move(placementStart+new V(12,0),true);
                    Expect(HoverCell()!=start&&world.People.Count==26,"small hand movement crosses cells and adds zero people");
                    Move(placementFar,true);
                    Expect(world.People.Count==46,"one long mouse event adds a single batch of twenty");
                    Move(placementStart,true);
                    Expect(world.People.Count==46,"returning to the same point adds zero people");
                    foreach(var spot in placementSpots)Move(spot,true);
                    Expect(world.People.Count==106&&strokeCount==100,"continuous drag has a hard limit of one hundred");
                    break;
                case 5:
                    Snapshot("drag-limit");Mouse(placementFar,false);Click(774,781);break;
                case 6:
                    Mouse(placementStart,true);
                    foreach(var spot in placementSpots)Move(spot,true);
                    Mouse(placementFar,false);
                    Expect(world.People.Count==206,"one hundred preset adds one batch even while dragging");
                    Press(Key.Escape);Press(Key.P);break;
                case 7:
                    Expect(dropSize==1,"reopening placement resets the size to one");
                    ClickAt(placementStart);Expect(world.People.Count==207,"next click starts a new stroke");
                    world.Config["population"]=210;Click(691,781);break;
                case 8:
                    ClickAt(placementStart);ClickAt(placementFar);
                    Expect(world.People.Count==210,"placement respects the remaining world population capacity");
                    Press(Key.Escape);Press(Key.F5);savedState=Storage.Hash(world);break;
                case 9:Press(Key.F9);break;
                case 10:Click(924,541);break;
                case 11:
                    Expect(view==Page.Game&&Storage.Hash(world)==savedState,"save and reload preserves the placed people");
                    pausedAt=world.Tick;Press(Key.Space);break;
                case 15:
                    Expect(world.Tick>pausedAt,"loaded world can resume");
                    Press(Key.Space);world.Config["population"]=300;Press(Key.P);break;
                case 16:Click(874,780);break;
                case 17:
                    Expect(view==Page.Custom,"custom placement opens the person editor");
                    Click(1062,754);break;
                case 18:
                    Expect(placing&&pendingBirth!=null,"custom placement is ready to land");
                    int before=world.People.Count;
                    Mouse(placementStart,true);Move(placementFar,true);Mouse(placementFar,false);
                    Expect(world.People.Count==before+1&&!placing&&world.Get(selected)!=null,"custom placement adds and selects exactly one person");
                    GD.Print("PLACEMENT COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("PLACEMENT FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
