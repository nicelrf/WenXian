using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    // Input is in viewport coordinates. Exercise a second map and a
    // populated world so that a wrong preview target is immediately visible.
    int riverCount,brushInitialLand;
    void CheckFieldPages(Region map,string stage){
        // Read the actual uploaded layers. Compare the valid rows, including
        // gutters, against a fresh full-map encode, not the preview buffers.
        using var reference=PrepareField(CaptureField(map));
        int width=reference.GetWidth(),height=reference.GetHeight();
        var bytes=reference.GetData();
        int layer=0;
        for(int y=0;y<height;y+=FieldSide)for(int x=0;x<width;x+=FieldSide){
            using var page=fieldTexture!.GetLayerData(layer++);
            var pixels=page.GetData();
            int left=Math.Max(x-1,0),right=Math.Min(width,x+FieldSide+1);
            for(int row=Math.Max(y-1,0);row<Math.Min(height,y+FieldSide+1);row++){
                int offset=(row-y+1)*PageSize+left-x+1;
                if(!bytes.AsSpan(4*(row*width+left),4*(right-left)).SequenceEqual(pixels.AsSpan(4*offset,4*(right-left))))
                    throw new InvalidDataException($"field mismatch {stage} page {layer-1} row {row}");
            }
        }
        Expect(layer==fieldTexture!.GetLayers(),$"{stage}: {layer} GPU pages match a full encode");
    }
    void BrushTest(){
        if(++captureFrame%5!=0)return;
        try{
            var m=world.Maps[current];
            int At(int x,int y)=>world.Cell(world.People[0].Site)+x+y*m.Width;
            V Pos(int x,int y)=>CellScreen(m,At(x,y));
            void Mouse(V v,MouseButton button,bool down,bool ctrl=false){
                GetViewport().PushInput(new InputEventMouseButton{Position=v,GlobalPosition=v,ButtonIndex=button,
                    ButtonMask=down&&button==MouseButton.Left?MouseButtonMask.Left:0,Pressed=down,CtrlPressed=ctrl},true);
            }
            void Control(Key key)=>GetViewport().PushInput(new InputEventKey{Keycode=key,CtrlPressed=true,Pressed=true},true);
            void Drag(params V[] points){
                Mouse(points[0],MouseButton.Left,true);
                foreach(var v in points.Skip(1))
                    GetViewport().PushInput(new InputEventMouseMotion{Position=v,GlobalPosition=v,ButtonMask=MouseButtonMask.Left},true);
                Mouse(points[^1],MouseButton.Left,false);
            }
            switch(++probeStep){
                case 1:
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,80,96),Region.Generate(381907-104729,1,128,128,35)],start:1,linkMaps:true);
                    EnterWorld();world.SpawnAt(1,world.Maps[1].FindLand(64*128+64));
                    Speed(0);toastLife=0;pointer=new(1170,53);savedState=Storage.Hash(world);break;
                case 2:Snapshot("entry");Click(1170,53);break;
                case 3:
                    Expect(view==Page.Brush&&terrainBrush!.Draft.Seed==m.Seed&&current==1,"open brush on the current map");
                    var p=m.Point(At(0,0));camera=new V(p.X,p.Y);zoom=.52f;Click(90,805);pointer=Pos(0,0);break;
                case 4:
                    // A real mouse may move between probe frames. Test the projected
                    // position synchronously through the same input path as play.
                    var center=Pos(0,0);
                    GetViewport().PushInput(new InputEventMouseMotion{Position=center,GlobalPosition=center},true);
                    Expect(BrushTool==Ground.Sea,"water brush selected");
                    Expect(HoverCell()==At(0,0),$"cursor at {pointer} projects to {HoverCell()}, expected {At(0,0)}");
                    Expect(Storage.Hash(world)==savedState,"brush preview is read-only");
                    Snapshot("before");
                    Drag(Pos(-21,-10),Pos(-13,-7),Pos(-8,-8),Pos(-4,-7),Pos(1,-5),Pos(3,2),Pos(14,9));
                    pointer=Pos(1,-5);break;
                case 5:
                    riverCount=terrainBrush!.Changed;
                    Expect(riverCount>35&&terrainBrush.Draft.Cells[At(-5,-7)]==0&&Storage.Hash(world)==savedState,"sparse mouse events form one continuous river");
                    Snapshot("river");Click(955,48);break;
                case 6:
                    Expect(terrainBrush!.Changed==0&&terrainBrush.Draft.Cells.SequenceEqual(m.Cells),"undo entire stroke");
                    Click(1097,47);break;
                case 7:
                    Expect(terrainBrush!.Changed==riverCount,"redo restores exact changes");
                    Click(359,805);break;
                case 8:Drag(Pos(-16,2),Pos(-9,1),Pos(-7,5));Click(487,805);break;
                case 9:Drag(Pos(8,-12),Pos(9,-9),Pos(13,-7));pointer=Pos(13,-7);break;
                case 10:
                    Expect(terrainBrush!.Draft.Cells[At(-12,2)]==2&&terrainBrush.Draft.Cells[At(10,-9)]==3,"forest and ridge strokes");
                    Snapshot("palette");Click(920,807);break;
                case 11:
                    Click(720,450);
                    Expect(BrushRadius==0&&terrainBrush!.Draft.Cells[At(0,0)]==(byte)Ground.Peak,"single-cell tip edits occupied ground");
                    Mouse(Pos(3,2),MouseButton.WheelUp,true);
                    Expect(HoverCell()==At(3,2),"zoom anchored to cursor");
                    Mouse(Pos(3,2),MouseButton.WheelDown,true);
                    Press(Key.Key6);var v=Pos(-5,-7);Click(v.X,v.Y);
                    Expect(terrainBrush!.Draft.Cells[At(-5,-7)]==m.Cells[At(-5,-7)],"restore brush samples original map");
                    Control(Key.Z);Control(Key.Y);Control(Key.Z);
                    Expect(terrainBrush.Draft.Cells[At(-5,-7)]==0&&terrainBrush.CanRedo,"Ctrl+Z and Ctrl+Y");
                    Press(Key.Escape);break;
                case 12:
                    Expect(view==Page.Confirm&&Storage.Hash(world)==savedState,"cancel prompts without touching simulation");
                    Press(Key.Escape);break;
                case 13:
                    Expect(view==Page.Brush&&terrainBrush!.Changed>0,"retain draft after returning to editor");
                    Click(1335,49);break;
                case 14:
                    Expect(view==Page.Game&&speed==0&&current==1&&m.Revision==1&&world.Maps[0].Revision==0&&
                        m.Cells[At(-12,2)]==2&&m.Cells[At(10,-9)]==3&&world.Gates.Count==0,"commit one map without creating gates or unpausing");
                    toastLife=0;pointer=new(500,50);Press(Key.F5);savedState=Storage.Hash(world);toastLife=0;break;
                case 15:Snapshot("applied");Press(Key.F9);break;
                case 16:Click(929,539);break;
                case 17:
                    Expect(view==Page.Game&&Storage.Hash(world)==savedState,"quicksave includes edited cells and rebuilds atlas");
                    Press(Key.P);Press(Key.B);break;
                case 18:
                    Expect(!placing&&view==Page.Brush,"brush replaces population tool");
                    Press(Key.Key3);Click(720,450);Press(Key.Escape);break;
                case 19:Click(921,540);break;
                case 20:
                    Expect(view==Page.Game&&terrainBrush==null&&Storage.Hash(world)==savedState,"discard changes atomically");
                    Press(Key.Space);break;
                case 23:Press(Key.B);pausedAt=world.Tick;break;
                case 25:
                    Expect(world.Tick==pausedAt&&view==Page.Brush,"pause a running world while editing");
                    Mouse(new(720,450),MouseButton.Right,true);break;
                case 28:
                    Expect(world.Tick>pausedAt&&view==Page.Game&&m.Revision==1,"right-click finishes, empty session has no revision");
                    world=new World(11,0,rules,maps:[Region.Generate(11,0,999,999,25)]);
                    brushInitialLand=world.Maps[0].Habitable;
                    EnterWorld();Speed(0);Press(Key.B);Press(Key.Key1);break;
                case 29:
                    for(int i=0;i<8;i++)Mouse(new V(720,450),MouseButton.WheelUp,true,true);
                    Expect(BrushRadius==64&&zoom==Fit(m),"Ctrl-wheel changes diameter without zooming");
                    Drag(new(460,450),new(980,450));break;
                case 30:
                    Expect(terrainBrush!.Changed>60000,"large stroke on generated terrain");
                    CheckFieldPages(terrainBrush.Draft,"cross-page");
                    Snapshot("large");Control(Key.Z);Press(Key.Escape);break;
                case 31:
                    CheckFieldPages(m,"discard");
                    Expect(view==Page.Game&&m.Revision==0&&m.Habitable==brushInitialLand,"large preview undone without touching world");
                    const int hubCell=499*999+499;
                    var populated=Region.Generate(418,0,999,999,25);
                    world=new World(418,0,rules,maps:[populated]);
                    foreach(int cell in Enumerable.Range(0,populated.Cells.Length).Where(populated.OpenGround)
                        .OrderBy(c=>populated.DistanceSquared(c,hubCell)).Take(10000))world.SpawnAt(0,cell);
                    EnterWorld();Speed(0);camera=V.Zero;zoom=.2f;labels=false;
                    Press(Key.B);Press(Key.Key1);sizeIndex=diameters.Length-1;pointer=CellScreen(world.Maps[0],hubCell);break;
                case 32:
                    Expect(world.People.Count==10000&&terrainBrush!.Changed==0,"brush opens without changing the populated field");
                    Snapshot("crowded-field");Press(Key.Key3);break;
                case 33:
                    Expect(BrushTool==Ground.Wood&&terrainBrush!.Changed==0,"change tool without marking terrain");
                    Press(Key.Key4);break;
                case 34:
                    Expect(BrushTool==Ground.Peak&&terrainBrush!.Changed==0,"mountain tool has no preselected routes");
                    Press(Key.Escape);break;
                case 35:
                    Expect(view==Page.Game&&world.People.Count==10000&&m.Revision==0,"preserve all actors after closing brush");
                    if(!OS.GetCmdlineUserArgs().Contains("--brush-large"))goto case 41;
                    var giant=Region.Generate(418,0,5000,5000,25,forest:0);
                    brushInitialLand=giant.Habitable;
                    world=new World(418,0,rules,maps:[giant]);EnterWorld();Speed(0);
                    zoom=.12f;Press(Key.B);Press(Key.Key3);sizeIndex=diameters.Length-1;
                    break;
                case 36:
                    Drag(new(420,435),new(680,468),new(977,450));
                    riverCount=terrainBrush!.Changed;
                    Expect(riverCount>12000&&m.Habitable==brushInitialLand&&!m.Cells.Contains((byte)Ground.Wood),
                        "129-cell tip on 5000 square keeps original intact");
                    break;
                case 37:
                    CheckFieldPages(terrainBrush!.Draft,"giant draw");
                    Snapshot("giant-draft");Control(Key.Z);
                    Expect(terrainBrush!.Changed==0&&terrainBrush.Draft.Cells.SequenceEqual(m.Cells),"giant undo");
                    break;
                case 38:
                    CheckFieldPages(terrainBrush!.Draft,"giant undo");
                    Control(Key.Y);break;
                case 39:
                    CheckFieldPages(terrainBrush!.Draft,"giant redo");
                    Expect(terrainBrush!.Changed==riverCount&&terrainBrush.Draft.Cells.Count(k=>k==2)==riverCount,"giant redo");
                    Click(1335,49);break;
                case 40:
                    Expect(view==Page.Game&&m.Revision==1&&m.Cells.Count(k=>k==2)==riverCount,"giant commit");
                    var copy=Storage.Decode(Storage.Encode(world),rules);
                    Expect(copy.Maps[0].Cells.SequenceEqual(m.Cells),"giant edited terrain roundtrip");
                    world.Advance(World.Month);copy.Advance(World.Month);
                    Expect(Storage.Hash(world)==Storage.Hash(copy),"giant edited world deterministic continuation");
                    break;
                case 41:
                    GD.Print("BRUSH COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("BRUSH FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
