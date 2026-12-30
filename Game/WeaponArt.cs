using Godot;
using WenXian.Sim;
using GFile=Godot.FileAccess;

namespace WenXian.Game;

// Rows follow the same style / realm / focus tuple verified by ArmedModels.
internal sealed class WeaponArt {
    readonly Dictionary<int,CanvasTexture> sheets=new();
    public static int Slot(Pattern d)=>d.Myth?144+d.Rank-1:d.Style*16+(d.Rank-1)*4+(int)d.Focus;
    public static CanvasTexture Texture(Image pixels)=>new(){
        DiffuseTexture=ImageTexture.CreateFromImage(pixels),TextureFilter=CanvasItem.TextureFilterEnum.Linear
    };
    public CanvasTexture Sheet(int w){
        if(sheets.TryGetValue(w,out var known))return known;
        string path=w==0?"res://Data/RelicIcons.png":$"res://Data/Arsenal{w}.png";
        using var pixels=new Image();
        if(pixels.LoadPngFromBuffer(GFile.GetFileAsBytes(path))!=Error.Ok||
           pixels.GetSize()!=(w==0?new Vector2I(560,200):new Vector2I(w*16,w*5/4*10)))
            throw new InvalidDataException("兵器图集 "+path);
        return sheets[w]=Texture(pixels);
    }
    public void Draw(CanvasItem canvas,int slot,int x,int y,int h,bool relic=false,Color? tint=null){
        int w=relic?80:h<=50?40:h<=100?80:160;
        int cols=relic?7:16;
        var src=new Rect2(slot%cols*w,slot/cols*w*5/4,w,w*5/4);
        var rect=new Rect2(x-h*2/5,y-h/2,h*4/5,h);
        canvas.DrawTextureRectRegion(Sheet(relic?0:w),rect,src,tint??Colors.White);
    }
}
