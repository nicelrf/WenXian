using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // Same harbour and clock for the two camera distances. Sample before
    // reading back any pixels and keep the capture path out of normal play.
    (double cpu,double gpu,long bytes,ulong time) seaStats;
    void SeaProbe(){
        try{
            bool film=command=="sea-film";
            int warm=film?6:120,frames=film?150:1000;
            int shot=captureFrame/(warm+frames),frame=captureFrame++%(warm+frames);
            var viewport=GetViewport().GetViewportRid();
            if(captureFrame==1){
                HarbourScene();lifeEnabled=true;live=false;pointer=new(-100,-100);
                savedState=Storage.Hash(world);
                Engine.MaxFps=0;DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                if(film)lifeFilmStream=File.Create(Path.Combine(capture,"sea.rgb"));
                else RenderingServer.ViewportSetMeasureRenderTime(viewport,true);
                GD.Print($"SEA {GetWindow().Size} seed 418 film={film}");
            }
            if(frame==0){
                bool near=shot%2==0;
                zoom=near?3.4f:1.45f;camera=near?new(-151,62):new(0,129);
            }
            if(frame==warm-1&&!film)seaStats=(0,0,GC.GetAllocatedBytesForCurrentThread(),Time.GetTicksUsec());
            if(frame>=warm){
                if(film){
                    using var image=GetViewport().GetTexture().GetImage();
                    image.Convert(Image.Format.Rgb8);
                    lifeFilmStream!.Write(image.GetData());
                }else{
                    seaStats.cpu+=RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport);
                    seaStats.gpu+=RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
                }
            }
            if(frame==warm+frames-1){
                if(!film){
                    var ms=(Time.GetTicksUsec()-seaStats.time)*.001/frames;
                    long bytes=GC.GetAllocatedBytesForCurrentThread()-seaStats.bytes;
                    GD.Print($"SEA shot={shot} zoom={zoom} ms={ms:F4} cpu={seaStats.cpu/frames:F4} gpu={seaStats.gpu/frames:F4} bytes/frame={bytes/frames} draw={Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame)} texture={RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed)}");
                    if(shot<2)Snapshot("sea-"+shot);
                }
                if(shot==(film?1:5)){
                    lifeFilmStream?.Dispose();
                    Expect(floor.Visible&&savedState==Storage.Hash(world),"sea animation leaves the world unchanged");
                    GD.Print("SEA COMPLETE");running=false;GetTree().Quit();return;
                }
            }
            lifeClock=12.8+Math.Max(0,frame-warm+1)/(film?30d:60d);
            QueueRedraw();
        }catch(Exception e){lifeFilmStream?.Dispose();GD.PrintErr(e.ToString());running=false;GetTree().Quit(2);}
    }

    byte[]? stillBay;
    byte[] ReadBay(){
        using var image=GetViewport().GetTexture().GetImage();
        using var bay=image.GetRegion(new Rect2I(970,625,221,115));
        return bay.GetData();
    }
    // Seed 418 has a one-cell inlet and a thin spit with willows on both sides.
    // Revisit the same area after the overview to catch screen-anchored texture.
    void BankArtTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,256,256)]);
                    EnterWorld();Speed(0);labels=false;toastLife=0;pointer=new V(1370,55);
                    lifeClock=19.5;lifeEnabled=true;camera=new V(2592,146);zoom=4;
                    GD.Print($"Seed 418 camera {camera}");savedState=Storage.Hash(world);break;
                case 2:
                    Expect(treeLight.Any(t=>t.Water)&&gardenBase.Any(t=>art.Margins.Contains(t.Item1)),
                        "tree reflections and shore plants on unedited land");
                    Snapshot("inlet");stillBay=ReadBay();zoom=2.1f;break;
                case 3:Snapshot("grove");zoom=.85f;break;
                case 4:Snapshot("valley");zoom=.27f;break;
                case 5:Snapshot("river");zoom=Fit(world.Maps[0]);break;
                case 6:Snapshot("map");zoom=4;break;
                case 7:
                    Expect(stillBay!.SequenceEqual(ReadBay()),"paused water identical after zoom round trip");
                    lifeClock+=1;break;
                case 8:
                    Expect(stillBay!.Zip(ReadBay()).Count(t=>t.First!=t.Second)>800,"running water changes on the map");
                    Expect(Storage.Hash(world)==savedState,"changing zoom and water leaves the simulation untouched");
                    HarbourScene();zoom=3.4f;camera=new V(-151,62);lifeClock=12.8;break;
                case 9:
                    Snapshot("harbour");GD.Print("BANK ART COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr(e.ToString());running=false;GetTree().Quit(2);}
    }
}
