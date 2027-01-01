using Godot;
using System.Runtime.InteropServices;
using V=Godot.Vector2;
using Sprite=WenXian.Game.PixelArt.Sprite;

namespace WenXian.Game;

internal sealed class HerbBatch {
    const int Species=5,Tile=64;
    const float UnitsPerTexel=.5f;
    static readonly V AtlasSize=new(384,128);
    static readonly Color Forest=new("dbebdf"),Mountain=new("c9deeb"),MountainForest=new("bed5e0");
    readonly record struct Plate(Rect2 Cut,Sprite Sprite);
    internal readonly record struct Glyph(V Foot,int Kind,bool Ripe,bool Shaded);

    readonly Plate[] plates=new Plate[2*Species];
    readonly SpriteBatch batch=new(1024);
    readonly List<Glyph> shown=[];
    ImageTexture? atlas;
    Sprite shadow;
    Rid layer;
    bool requested;
    float size;

    void Load(){
        if(atlas!=null)return;
        using var image=PixelArt.ReadArt("SpiritHerbs");
        if((V)image.GetSize()!=AtlasSize)throw new InvalidDataException("灵植图集尺寸错误");
        for(int stage=0;stage<2;stage++){
            for(int kind=0;kind<Species;kind++){
                var tile=new Rect2I(kind*Tile,stage*Tile,Tile,Tile);
                using var plant=image.GetRegion(tile);
                var used=plant.GetUsedRect();
                var cut=new Rect2(used.Position+tile.Position,used.Size);
                plates[stage*Species+kind]=new(cut,Stamp(cut,new V(32,55)-(V)used.Position));
            }
        }
        shadow=Stamp(new Rect2(320,0,40,16),new V(18,8));
        atlas=ImageTexture.CreateFromImage(image);
    }

    static Sprite Stamp(Rect2 cut,V pivot)=>new(cut.Position/AtlasSize,
        cut.End/AtlasSize,pivot*UnitsPerTexel,cut.Size*UnitsPerTexel);
    static int Index(int kind,bool ripe)=>(ripe?0:Species)+kind;
    public float Height(int kind,bool ripe){
        Load();
        return plates[Index(kind,ripe)].Sprite.Pivot.Y;
    }
    public void DrawPlate(CanvasItem canvas,V foot,int kind,float scale,bool ripe){
        Load();
        var (cut,sprite)=plates[Index(kind,ripe)];
        canvas.DrawTextureRectRegion(atlas!,new Rect2(foot-sprite.Pivot*scale,sprite.Size*scale),cut);
    }
    public void DrawMap(Rid canvas,List<Glyph> glyphs,float scale,bool mountain){
        if(glyphs.Count==0)return;
        Load();
        var day=mountain?Mountain:Colors.White;
        var shade=mountain?MountainForest:Forest;
        batch.Begin(canvas,atlas!);
        foreach(var plant in glyphs){
            batch.Draw(shadow,plant.Foot,scale*(plant.Ripe?1f:.72f),Colors.White);
            batch.Draw(plates[Index(plant.Kind,plant.Ripe)].Sprite,plant.Foot,scale,plant.Shaded?shade:day);
        }
        batch.Flush();
    }

    // A fixed camera can reuse the textured quads until the projected
    // positions, maturity or terrain shading change.
    public Rid BeginLayer(Rid ground,Rid material,List<Glyph> glyphs,float scale){
        if(glyphs.Count==0)return default;
        requested=true;
        if(layer==default){
            layer=RenderingServer.CanvasItemCreate();
            RenderingServer.CanvasItemSetParent(layer,ground);
            RenderingServer.CanvasItemSetMaterial(layer,material);
        }else if(size==scale&&CollectionsMarshal.AsSpan(shown)
                .SequenceEqual(CollectionsMarshal.AsSpan(glyphs)))return default;
        RenderingServer.CanvasItemClear(layer);
        shown.Clear();shown.AddRange(glyphs);size=scale;
        return layer;
    }
    public void Transform(Transform2D transform){
        if(layer!=default)RenderingServer.CanvasItemSetTransform(layer,transform);
    }
    public void EndFrame(){
        if(!requested&&shown.Count!=0){
            RenderingServer.CanvasItemClear(layer);
            shown.Clear();
        }
        requested=false;
    }
    public void Release(){
        if(layer!=default)RenderingServer.FreeRid(layer);
        layer=default;shown.Clear();
        atlas?.Dispose();atlas=null;
    }
}
