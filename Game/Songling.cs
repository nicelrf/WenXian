using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using GFile=Godot.FileAccess;

namespace WenXian.Game;

// Raw 2x art is read the same way in the editor and in the Windows PCK.
// The source images only live while the shared, depth-sorted sheet is built.
internal sealed partial class PixelArt {
    internal const string ArtRoot="res://Art/Songling/";
    internal static Image ReadArt(string key){
        var image=new Image();
        if(image.LoadPngFromBuffer(GFile.GetFileAsBytes(ArtRoot+key+".png"))!=Error.Ok)
            throw new InvalidDataException("无法读取松岭图集 "+key);
        image.Convert(Image.Format.Rgba8);
        return image;
    }
    // Use the same alpha-weighted shrink for pre-rendered map geometry and travel sprites.
    static byte[] ResizePainted(Image image,int width,int height){
        image.PremultiplyAlpha();
        image.Resize(width,height,Image.Interpolation.Lanczos);
        var bytes=image.GetData();
        for(int i=0;i<bytes.Length;i+=4){
            int a=bytes[i+3];
            if(a<18){bytes[i+3]=0;continue;}
            for(int c=i;c<i+3;c++)bytes[c]=(byte)Math.Min(255,(bytes[c]*255+a/2)/a);
        }
        return bytes;
    }
    internal static ImageTexture MapTexture(Image source,float mapUnitsPerTexel){
        PrepareMapTexture(source,mapUnitsPerTexel);
        return ImageTexture.CreateFromImage(source);
    }
    internal static void PrepareMapTexture(Image source,float mapUnitsPerTexel){
        float fraction=mapUnitsPerTexel*MapTexelsPerUnit;
        if(fraction<1){
            source.Convert(Image.Format.Rgba8);
            int w=Math.Max(1,Mathf.RoundToInt(source.GetWidth()*fraction));
            int h=Math.Max(1,Mathf.RoundToInt(source.GetHeight()*fraction));
            source.SetData(w,h,false,Image.Format.Rgba8,ResizePainted(source,w,h));
        }
        source.FixAlphaEdges();
        source.GenerateMipmaps();
    }
    // The same Store path produces the picking mask and the smaller distance views.
    Sprite Stamp(byte[] rgba,int width,Rect2I rect,V pin,bool medium=true){
        int w=rect.Size.X,h=rect.Size.Y;
        if(w>W||h>H||rect.Position.X<0||rect.Position.Y<0||rect.End.X>width||
           rect.End.Y>rgba.Length/(4*width)||w<1||h<1)throw new InvalidDataException("松岭图集越界 "+rect);
        var pixels=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,uint>(rgba);
        for(int j=0;j<h;j++){
            var line=pixels.Slice((rect.Position.Y+j)*width+rect.Position.X,w);
            var dest=tile.AsSpan(j*W,w);
            line.CopyTo(dest);
        }
        var full=Store(0,0,w,h,pin,2);
        return medium?full with{Reduced=Mini(full,1).Uv}:full;
    }
    public Sprite Cascade,Jetty,JettyDown,CanopyBoat,CanopyDown,Boundary,CompassRose;
    public readonly Sprite[] ShoreRocks=new Sprite[8],OrnamentTrees=new Sprite[3];
    void TravelArt(){
        Sprite Icon(string name,int height,float pin){
            using var image=ReadArt(name);
            int w=Math.Max(1,Mathf.RoundToInt(image.GetWidth()*(float)height/image.GetHeight()))*2;
            int h=2*height;
            return Stamp(ResizePainted(image,w,h),w,new(0,0,w,h),new V(w*.25f,pin*height));
        }
        CompassRose=Icon("CompassRose",35,.5f);
        shuttle=Icon("Shuttlecock",10,.69f);
        words=Icon("TalkMark",14,.57f);
    }
    void Songling(){
        int count=LoadYun();
        GD.Print($"SONGLING · {count} terrain sprites · {Courts.Length} courts");
    }
}
