using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    Vector2I probeWindowSize;
    ulong fpsLimitAppliedAt;

    void FrameRateProbe(){
        if(++captureFrame%8!=0)return;
        try{
            if(OS.GetCmdlineUserArgs().Contains("--fps-resume")){
                Expect(showFps&&displayedFps>0&&Engine.MaxFps==120,"restore FPS display and 120 FPS cap at startup");
                Snapshot("fps-restored");
                GD.Print("FPS RESTORE OK");running=false;GetTree().Quit();return;
            }
            switch(++probeStep){
                case 1:
                    Expect(!showFps&&Engine.MaxFps==60,"FPS hidden and 60 FPS cap by default");
                    ClickHome(2);break;
                case 2:
                    Expect(view==Page.Settings&&setup,"game settings from the main menu");
                    Snapshot("settings-default");
                    Click(1037,575);break;
                case 3:
                    Expect(showFps&&displayedFps>0,"counter displays measured FPS immediately");
                    if(VSyncEnabled)Click(1037,501);
                    break;
                case 4:
                    Expect(!VSyncEnabled,"vertical synchronization disabled for the frame rate measurement");
                    Click(573,640);fpsLimitAppliedAt=Time.GetTicksMsec();break;
                case 5:
                    if(Time.GetTicksMsec()-fpsLimitAppliedAt<2300){probeStep--;break;}
                    Expect(Engine.MaxFps==30&&displayedFps is >=27 and <=32,$"30 FPS cap measured {displayedFps} FPS");
                    Press(Key.Escape);break;
                case 6:ClickHome(0);break;
                case 7:Expect(view==Page.Create,"open normal world creation");Click(305,758);break;
                case 8:
                    if(MapBusy){probeStep--;break;}
                    Expect(view==Page.Game&&speed==0,"start a fresh, paused world");
                    Expect(showFps&&Engine.MaxFps==30,"current display preferences apply in the world");
                    savedState=Storage.Hash(world);
                    Snapshot("fps-in-world");Press(Key.F3);break;
                case 9:
                    Expect(view==Page.Settings&&!setup,"game settings via F3");
                    Click(1037,575);break;
                case 10:
                    Expect(!showFps,"counter can be hidden");Click(1037,640);break;
                case 11:
                    Expect(Engine.MaxFps==0,"unlimited clears the engine frame rate cap");
                    Click(758,640);break;
                case 12:
                    Expect(Engine.MaxFps==120&&!HasChanges(),"120 FPS applies without a rule draft");
                    Click(1037,575);break;
                case 13:
                    Snapshot("settings-120");Press(Key.Escape);break;
                case 14:
                    Expect(view==Page.Game&&Storage.Hash(world)==savedState,"frame rate settings preserve the paused world");
                    GD.Print("FPS SETTINGS COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("FPS SETTINGS FAILED ",e);running=false;GetTree().Quit(2);}
    }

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
                    CaptureDisplay("maximized-settings");Click(1037,419);break;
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
                    Click(1037,419);break;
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
                case 14:Click(1037,419);break;
                case 15:
                    Expect(Fullscreen,"enter fullscreen from normal window");Click(1037,419);break;
                case 16:
                    Expect(window.Mode==Window.ModeEnum.Windowed&&window.Size==probeWindowSize,"exit fullscreen back to normal window");
                    Click(1037,419);break;
                case 17:
                    Expect(Fullscreen,"leave fullscreen enabled for restart");
                    GD.Print("DISPLAY COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("DISPLAY FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
