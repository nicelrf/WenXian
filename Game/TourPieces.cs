using Godot;
using V=Godot.Vector2;

namespace WenXian.Game;

// Cell order and projection are authored in Art/TourStudio. Each object is a
// single depth-ordered quad. Props never open a viewport or load on a cut.
internal enum TourPiece {
    Tea,Wine,Picnic,Weiqi,Qin,Blank,Hills,Clouds,Pavilion,Blade,
    Cup,Goblet,Bun,Black,White,Brush,Fan,Flower,Fish,Bobber,Cane,Tip,Stone,Scroll,Gift,Pills,Pouch,Rush
}
public partial class Main {
    ImageTexture? tourCraft;
    static ImageTexture LoadTourCraft(){
        using var page=PixelArt.ReadArt("TourCraft");
        if(page.GetWidth()!=1024||page.GetHeight()!=512||page.GenerateMipmaps()!=Error.Ok)
            throw new InvalidDataException("出游器物图集有误");
        return ImageTexture.CreateFromImage(page);
    }
}
internal sealed partial class SpriteBatch {
    readonly record struct Piece(V Start,V Finish,float Half,float Up,int MapMip);
    static readonly Piece[] pieces=PreparePieces();
    static Piece[] PreparePieces(){
        var order=Enum.GetValues<TourPiece>();
        var models=new Piece[order.Length];
        foreach(var part in order){
            int n=(int)part;
            int tier=n<(int)TourPiece.Cup?0:1;
            int index=tier==0?n:n-(int)TourPiece.Cup;
            int cell=168>>tier,span=6<<tier,pad=12>>tier;
            float x=(index%span*cell+pad)/1024f,y=(index/span*cell+pad+336*tier)/512f;
            float edge=cell-2*pad;
            (float width,float up)=part switch {
                TourPiece.Blade=>(54,0),
                TourPiece.Rush=>(24,0),
                TourPiece.Cup or TourPiece.Goblet or TourPiece.Bun=>(8,1.6f),
                TourPiece.Black or TourPiece.White or TourPiece.Bobber or TourPiece.Stone=>(8,0),
                TourPiece.Fan or TourPiece.Flower=>(22,3),
                TourPiece.Brush=>(22,0),TourPiece.Cane or TourPiece.Tip=>(28,0),
                _=>tier==0?(42f,8f):(16f,0f)
            };
            int mip=Math.Max(0,Mathf.RoundToInt(MathF.Log2(edge/(width*PixelArt.MapTexelsPerUnit))));
            models[n]=new(new(-14-x,y),new(-14-x-edge/1024f,y+edge/512f),width*.5f,up,mip);
        }
        return models;
    }
    public void Prop(TourPiece part,V pivot,float scale,float angle=0,float width=1,float opacity=1){
        if(scale<=.01f||opacity<=.01f)return;
        if(count==capacity||source!=atlas){Flush();source=atlas;}
        var piece=pieces[(int)part];
        var axis=angle==0?V.Right:V.Right.Rotated(angle);
        var down=new V(-axis.Y,axis.X);
        var center=pivot-down*(scale*piece.Up);
        var x=axis*(scale*piece.Half*width);var y=down*(scale*piece.Half);
        int n=count++*4;
        points[n]=center-x-y;points[n+1]=center+x-y;points[n+2]=center+x+y;points[n+3]=center-x+y;
        var a=piece.Start;var b=piece.Finish;
        uv[n]=a;uv[n+1]=new(b.X,a.Y);uv[n+2]=b;uv[n+3]=new(a.X,b.Y);
        colors[n]=colors[n+1]=colors[n+2]=colors[n+3]=new Color(piece.MapMip/255f,1f,1f,opacity);
    }
    public void PropBetween(TourPiece part,V a,V b,float span,float size,float opacity=1){
        V v=b-a;
        if(size<.01f||v.LengthSquared()<.0001f)return;
        Prop(part,(a+b)*.5f,size,v.Angle(),v.Length()/(size*span),opacity);
    }
}

