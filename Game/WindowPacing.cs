using Godot;
using System.Runtime.InteropServices;

namespace WenXian.Game;

public partial class Main {
    // On some high-refresh Windows desktops the native GL swap blocks for
    // several refreshes even on an almost empty canvas. Measure the part
    // after submitting the canvas, excluding all game and simulation work.
    [DllImport("dwmapi.dll",ExactSpelling=true)]
    static extern int DwmFlush();
    [DllImport("dwmapi.dll",ExactSpelling=true)]
    static extern int DwmIsCompositionEnabled(out int enabled);

    bool desktopSync,syncBlocked;
    int syncSamples,syncSlow,syncScreen;
    ulong submittedAt;
    void WatchPresentation(){
        if(!OperatingSystem.IsWindows()||DisplayServer.GetName()=="headless"||
           RenderingServer.GetCurrentRenderingDriverName()!="opengl3"||
           OS.GetCmdlineUserArgs().Contains("--native-vsync"))return;
        RenderingServer.FramePostDraw+=PaceWindow;
        TreeExiting+=()=>{
            RenderingServer.FramePostDraw-=PaceWindow;
            RestoreNativeSync();
        };
    }
    void RestoreNativeSync(){
        if(!desktopSync)return;
        desktopSync=false;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Enabled);
    }
    static bool WindowOnDesktop()=>DisplayServer.WindowGetMode() is
        DisplayServer.WindowMode.Windowed or DisplayServer.WindowMode.Maximized;

    void PaceWindow(){
        ulong submitted=submittedAt;submittedAt=0;
        if(desktopSync){
            // Wait for the compositor's present after each window swap.
            // Never use desktop pacing for fullscreen or after a display move.
            if(!WindowOnDesktop()||DisplayServer.WindowGetCurrentScreen()!=syncScreen)
                RestoreNativeSync();
            else if(DwmFlush()!=0){
                syncBlocked=true;
                RestoreNativeSync();
            }
            return;
        }
        if(syncBlocked||submitted==0||!VSyncEnabled||!WindowOnDesktop())return;
        if(Time.GetTicksUsec()-submitted>=20000)syncSlow++;
        if(++syncSamples<16)return;
        bool delayed=syncSlow>=8;
        syncSamples=syncSlow=0;
        if(!delayed)return;
        int screen=DisplayServer.WindowGetCurrentScreen();
        if(screen!=DisplayServer.GetPrimaryScreen()||DisplayServer.ScreenGetRefreshRate(screen)<100)return;
        try{
            if(DwmIsCompositionEnabled(out int active)!=0||active==0||DwmFlush()!=0){
                syncBlocked=true;return;
            }
        }catch(Exception e) when(e is DllNotFoundException or EntryPointNotFoundException){
            syncBlocked=true;return;
        }
        // Only one wait per frame. Leave the saved preference untouched.
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        if(DisplayServer.WindowGetVsyncMode()!=DisplayServer.VSyncMode.Disabled){
            syncBlocked=true;return;
        }
        syncScreen=screen;desktopSync=true;
        GD.Print("Window sync: Windows desktop compositor");
    }
}
