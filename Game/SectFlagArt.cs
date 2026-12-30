using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    const int FlagPixelsX=50,FlagPixelsY=100;
    static readonly PixelArt.Sprite flagSprite=new(V.Zero,V.One,new V(2,49),new V(25,50));
    readonly Dictionary<int,ImageTexture> flagTextures=new();

    bool FlagSolid(Prop prop,V point){
        V local=(point-prop.Foot)/prop.Scale+prop.Sprite.Pivot;
        if(local.X<0||local.Y<0||local.X>=flagSprite.Size.X||local.Y>=flagSprite.Size.Y)return false;
        int x=(int)(local.X*2),y=(int)(local.Y*2);
        if(prop.Sprite.Uv.X>prop.Sprite.End.X)x=FlagPixelsX-1-x;
        return art.ClothFlag[4*(y*FlagPixelsX+x)+3]>=128;
    }
    ImageTexture SectFlagTexture(int id){
        if(flagTextures.TryGetValue(id,out var texture))return texture;
        byte[] pixels=PaintSectCloth(SectFlags.Decode(id));
        using var image=Image.CreateFromData(FlagPixelsX,FlagPixelsY,false,Image.Format.Rgba8,pixels);
        texture=ImageTexture.CreateFromImage(image);
        if(flagTextures.Count>=384)flagTextures.Remove(flagTextures.Keys.First());
        flagTextures.Add(id,texture);
        return texture;
    }
    byte[] PaintSectCloth(SectFlags.Style style){
        var source=art.ClothFlag;
        var pixels=(byte[])source.Clone();
        var palette=SectFlags.Palettes[style.Palette];
        for(int y=8;y<63;y++)
        for(int x=9;x<46;x++){
            int i=4*(y*FlagPixelsX+x);
            if(source[i+3]==0)continue;
            // The cyan pixels are the cloth in the native scene atlas.
            // Reconstruct the fold values through its old painted diamond.
            int light=source[i+1];
            if(x is >=17 and <=37&&y is >=24 and <=51){
                int a=source[4*(22*FlagPixelsX+x)+1],b=source[4*(50*FlagPixelsX+x)+1];
                if(b>175)b=a-6;
                int surface=(a*(52-y)+b*(y-22))/30;
                if(Math.Min(light,source[i+2])-source[i]<8||Math.Abs(light-surface)>27)light=surface;
            }else if(Math.Min(light,source[i+2])-source[i]<8)continue;

            float fold=2.4f*MathF.Sin((x-10)*Mathf.Pi/36);
            int u=Math.Clamp((x-10)*SectFlags.Width/34,0,SectFlags.Width-1);
            int v=Math.Clamp((int)((y-14-fold)*SectFlags.Height/40),0,SectFlags.Height-1);
            int symbolX=(int)MathF.Floor((x-16)*14/23f);
            int symbolY=(int)MathF.Floor((y-25-fold)*12/24);
            int ink=SectFlags.Symbol(style.Emblem,symbolX,symbolY)?2:SectFlags.FieldInk(style,u,v);
            uint col=palette[ink];
            float shade=.75f+Math.Clamp(light-50,0,95)*.0045f;
            pixels[i]=ThreadColor((int)(col>>16),shade,103);
            pixels[i+1]=ThreadColor((int)((col>>8)&255),shade,98);
            pixels[i+2]=ThreadColor((int)(col&255),shade,86);
        }
        return pixels;
    }
    static byte ThreadColor(int dye,float shade,int linen)=>
        (byte)Math.Clamp(Mathf.RoundToInt((dye*.88f+linen*.12f)*shade),0,255);

    static PixelArt.Sprite FlagFacing(bool flip)=>flip?flagSprite.Mirrored():flagSprite;
    void DrawSectFlag(Prop prop,Sect sect,Color tint){
        var texture=SectFlagTexture(world.SectFlag(sect));
        var rect=new Rect2(prop.Foot-prop.Sprite.Pivot*prop.Scale,prop.Sprite.Size*prop.Scale);
        MarkProp(prop,tint.A<.5f);
        batch.SceneTexture(texture.GetRid(),rect,prop.Sprite.Uv.X>prop.Sprite.End.X,tint);
    }
}
