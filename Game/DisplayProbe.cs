using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    Vector2I probeWindowSize;

    void CaptureDisplay(string name){
        CheckCaptureMap(name);
        var window=GetWindow();
        V scale=window.GetStretchTransform().Scale;
        Expect(Math.Abs(scale.X-scale.Y)<.002f,$"{name} uniform scale {scale}");
        using var image=window.GetTexture().GetImage();
        var size=image.GetSize();
        Expect(((V)size-displayBounds.Size*scale).Abs().Length()<3,$"{name} covers {size}, mode {window.Mode}, layout {displayBounds}");
        foreach(int x in new[]{0,size.X-1}){
            var edge=image.GetPixel(x,size.Y/2);
            Expect(edge.R+edge.G+edge.B>.1f,$"{name} rendered at x={x}");
        }
        if(image.SavePng(Path.Combine(capture,name+".png"))!=Error.Ok)
            throw new IOException($"Could not save {name}");
    }
    void DisplayProbe(){
        if(++captureFrame%8!=0)return;
        var window=GetWindow();
        try{
            if(OS.GetCmdlineUserArgs().Contains("--display-resume")){
                Expect(Fullscreen,"fullscreen preference restored at launch");
                CaptureDisplay("fullscreen-restored");
                GD.Print("DISPLAY RESTORE OK");running=false;GetTree().Quit();return;
            }
            switch(++probeStep){
                case 1:
                    Expect(window.Mode==Window.ModeEnum.Windowed,"start in a normal window");
                    probeWindowSize=window.Size;
                    CaptureDisplay("windowed-home");
                    window.Mode=Window.ModeEnum.Maximized;break;
                case 2:
                    Expect(window.Mode==Window.ModeEnum.Maximized&&displayBounds.Size.X>LayoutSize.X,"maximized layout expands horizontally");
                    CaptureDisplay("maximized-home");ClickHome(2);break;
                case 3:
                    Expect(view==Page.Settings&&setup,"open settings by clicking the centered home menu");
                    CaptureDisplay("maximized-settings");Click(1037,674);break;
                case 4:
                    Expect(Fullscreen&&window.Size==DisplayServer.ScreenGetSize(window.CurrentScreen),"fullscreen covers the monitor");
                    CaptureDisplay("fullscreen-settings");Press(Key.Escape);break;
                case 5:ClickHome(0);break;
                case 6:Expect(view==Page.Create,"open normal creation page");Click(305,758);break;
                case 7:{
                    if(view==Page.Create&&MapBusy){probeStep--;break;}
                    Expect(view==Page.Game&&speed==0&&world.People.Count==0,"create a fresh, paused world");
                    var map=world.Maps[current];
                    var point=map.Point(map.FindLand(map.Cells.Length/2));
                    camera=new(point.X,point.Y);zoom=1.05f;toastLife=0;
                    savedState=Storage.Hash(world);break;
                }
                case 8:{
                    CaptureDisplay("fullscreen-map");
                    V at=new V(ViewLeft+24,410);
                    V before=camera,anchor=before+(at-LayoutCenter)/zoom;
                    var viewportPoint=at+Position;
                    GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.WheelUp,
                        Pressed=true,Position=viewportPoint,GlobalPosition=viewportPoint},true);
                    Expect(pointer.DistanceTo(at)<.01f&&anchor.DistanceTo(camera+(at-LayoutCenter)/zoom)<.01f&&
                           camera!=before,"zoom anchors on terrain beyond the original left edge");
                    break;
                }
                case 9:Press(Key.F3);break;
                case 10:
                    Expect(view==Page.Settings&&!setup,"open settings in the world");
                    Click(1037,674);break;
                case 11:
                    Expect(window.Mode==Window.ModeEnum.Maximized,"exit fullscreen back to maximized");
                    Press(Key.Escape);break;
                case 12:
                    Expect(view==Page.Game&&Storage.Hash(world)==savedState,"display change preserves world state");
                    CaptureDisplay("maximized-map");
                    window.Mode=Window.ModeEnum.Windowed;break;
                case 13:
                    Expect(window.Mode==Window.ModeEnum.Windowed&&window.Size==probeWindowSize,"restore original window size");
                    Press(Key.F3);break;
                case 14:Click(1037,674);break;
                case 15:
                    Expect(Fullscreen,"enter fullscreen from normal window");Click(1037,674);break;
                case 16:
                    Expect(window.Mode==Window.ModeEnum.Windowed&&window.Size==probeWindowSize,"exit fullscreen back to normal window");
                    Click(1037,674);break;
                case 17:
                    Expect(Fullscreen,"leave fullscreen enabled for restart");
                    GD.Print("DISPLAY COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("DISPLAY FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
