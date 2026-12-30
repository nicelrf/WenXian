using Godot;
using System.Text.Json;
using V=Godot.Vector2;

namespace WenXian.Game;

internal sealed partial class PixelArt {
    public readonly Sprite[] Margins=new Sprite[8];
    public ImageTexture Riparian {get;private set;}=null!;
    // Draw with the 4x Blender frame at close range. The corresponding 2x
    // stamp still owns hit testing, reduced sprites and the usual draw order.
    readonly Dictionary<V,Sprite> nearGreen=[];
    public Sprite Detail(Sprite sprite,float scale){
        if(alpineFrames.TryGetValue(sprite.Uv,out var rock)){
            // The full apron is wider than the pickable rock. Preserve the
            // live mineral palette in Y while X selects the 4x sampler.
            float band=sprite.Dye*2;
            return rock with{Uv=new(-12-rock.Uv.X,rock.Uv.Y+band),End=new(-12-rock.End.X,rock.End.Y+band)};
        }
        if(scale<1.85f||!nearGreen.TryGetValue(sprite.Uv,out var hd))return sprite;
        return hd with{Uv=new(-6-hd.Uv.X,hd.Uv.Y),End=new(-6-hd.End.X,hd.End.Y)};
    }
    public Sprite TreeFrame(Sprite sprite)=>nearGreen[sprite.Uv];
    void LoadRiparian(Dictionary<string,Sprite> frames,JsonElement flora){
        using var src=ReadArt("Riparian");
        var dims=(V)src.GetSize();
        src.PremultiplyAlpha();
        Riparian=ImageTexture.CreateFromImage(src);
        var rgba=HalfSizePixels(src);
        foreach(var item in flora.EnumerateObject().OrderByDescending(p=>p.Value[3].GetInt32())){
            var f=item.Value;
            // The camera gates provide a one-unit transparent gutter all around.
            var rect=new Rect2I(2*f[0].GetInt32()+2,2*f[1].GetInt32()+2,
                2*f[2].GetInt32()-4,2*f[3].GetInt32()-4);
            V pin=new(f[4].GetSingle()-1,f[5].GetSingle()-1);
            var sprite=Stamp(rgba,src.GetWidth(),rect,pin,false);
            frames.Add(item.Name,sprite);
            nearGreen.Add(sprite.Uv,new((V)rect.Position*2/dims,(V)rect.End*2/dims,pin,sprite.Size));
        }
        GD.Print($"RIPARIAN · {nearGreen.Count} frames · {dims}");
    }
    static byte[] HalfSizePixels(Image src){
        src.ShrinkX2();
        byte[] rgba=src.GetData();
        for(int i=0;i<rgba.Length;i+=4){
            int a=rgba[i+3];
            if(a is 0 or 255)continue;
            for(int c=i;c<i+3;c++)rgba[c]=(byte)Math.Min(255,(rgba[c]*255+a/2)/a);
        }
        return rgba;
    }
}
