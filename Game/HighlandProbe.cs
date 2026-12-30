using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // Matched, static cameras. Ground and foliage use the normal map path.
    void HighlandTest(){
        if(++captureFrame%5!=0)return;
        try{
            void SetView(int seed,float z,int rise){
                FieldStage(seed);lifeClock=11.7;lifeEnabled=true;
                var p=world.Maps[0].Point(Crop);
                camera=new V(p.X,p.Y-rise);zoom=z;
            }
            switch(++probeStep){
                case 1:
                    bool Native(PixelArt.Sprite sprite){
                        var hd=art.Detail(sprite,4);
                        var samples=(hd.End-hd.Uv).Abs()*(V)art.Alpine.GetSize();
                        return hd.Uv.X<=-12 && (samples-hd.Size*4).Length()<.02f
                            && hd.Pivot.X>=sprite.Pivot.X && hd.Pivot.Y>=sprite.Pivot.Y
                            && hd.Size.Y-hd.Pivot.Y>=sprite.Size.Y-sprite.Pivot.Y;
                    }
                    Expect(art.Peaks.All(Native)&&art.Mines.All(Native),"native 4x for all 18 peaks and 24 mine views");
                    Expect(Native(art.Tailings)&&Native(art.Tailings.Mirrored()),"4x rubble on either approach");
                    Expect(Enumerable.Range(0,5).All(i=>{
                        var hd=art.Detail(art.Mines[0] with{Dye=31+i},4);
                        return (int)(hd.Uv.Y/2)==31+i && hd.Dye==0;
                    }),"four live mineral palettes and depletion on 4x frames");
                    SetView(Enumerable.Range(1,1024).First(n=>((Mix(Crop,n)>>13)%18)==4),4,51);
                    world.Maps[0].Cells[Crop]=3;
                    break;
                case 2:
                    Snapshot("peak");SetView(23,4,42);SetVein(Crop,5,3);break;
                case 3:
                    Snapshot("quarry");var vein=world.Mines.Values.Single();
                    Expect(scenery.Any(p=>p.Ore==vein&&!p.Entrance),"near mine on map");
                    vein.Remaining=0;break;
                case 4:
                    Snapshot("spent");SetView(146,4,0);break;
                case 5:
                    Snapshot("meadow");camera+=new V(-43,-212);break;
                case 6:
                    Snapshot("wood");SetView(62,3.55f,16);
                    var region=world.Maps[0];
                    for(int i=-6;i<7;i++)for(int j=-6;j<7;j++)
                        if(i+j<-1&&Math.Abs(i-j)<6)region.Cells[Crop+i+j*96]=3;
                    break;
                case 7:
                    Snapshot("range");zoom=1.52f;break;
                case 8:
                    Snapshot("hills");zoom=.84f;break;
                case 9:
                    Snapshot("distant");GD.Print("HIGHLAND COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("HIGHLAND FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
