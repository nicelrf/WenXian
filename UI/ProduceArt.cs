using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using Sprite=WenXian.Game.PixelArt.Sprite;

namespace WenXian.Game;

public partial class Main {
    // The map and gazetteer share the atlas and projected harvest anchors.
    ImageTexture? produceArt;
    const int ProduceTile=128,ProduceColumns=4,ProduceRows=4,GrassVariants=4;
    const int ProduceKinds=(int)ProduceKind.Brush;
    static readonly V produceAtlasSize=new(ProduceColumns*ProduceTile,ProduceRows*ProduceTile);
    readonly Sprite[] produceSprites=new Sprite[ProduceKinds+GrassVariants-1];
    readonly SpriteBatch produceBatch=new(384);
    static Vector2I ProduceTileOrigin(int slot)=>new(slot%ProduceColumns*ProduceTile,slot/ProduceColumns*ProduceTile);
    static int GrassSlot(int variant)=>variant==0?(int)ProduceKind.Grass:ProduceKinds+variant-1;
    static bool HideTracks(ProduceKind kind)=>kind is ProduceKind.Trail or ProduceKind.PoorHide;
    ImageTexture ProduceAtlas(){
        if(produceArt!=null)return produceArt;
        using var image=PixelArt.ReadArt("ProduceWild");
        if((V)image.GetSize()!=produceAtlasSize)
            throw new InvalidDataException("山野物产图集尺寸错误");
        for(int i=0;i<ProduceKinds;i++)
            produceSprites[i]=ProduceSprite(i,new(16,24),32);
        var tile=new Vector2I(ProduceTile,ProduceTile);
        using var tracks=PixelArt.ReadArt("ProduceTracks");
        if(tracks.GetSize()!=new Vector2I(ProduceTile*2,ProduceTile))
            throw new InvalidDataException("泥地兽迹图集尺寸错误");
        void InstallTrack(ProduceKind kind,int column){
            int slot=(int)kind;
            image.BlitRect(tracks,new Rect2I(new Vector2I(column*ProduceTile,0),tile),ProduceTileOrigin(slot));
            produceSprites[slot]=ProduceSprite(slot,new(14,86*28f/ProduceTile),28);
        }
        InstallTrack(ProduceKind.Trail,0);
        InstallTrack(ProduceKind.PoorHide,1);
        using var grass=PixelArt.ReadArt("ProduceGrass");
        if(grass.GetSize()!=new Vector2I(ProduceTile*GrassVariants,ProduceTile))
            throw new InvalidDataException("长草坡图集尺寸错误");
        for(int i=0;i<GrassVariants;i++){
            int slot=GrassSlot(i);
            image.BlitRect(grass,new Rect2I(new Vector2I(i*ProduceTile,0),tile),ProduceTileOrigin(slot));
            produceSprites[slot]=ProduceSprite(slot,new(16,24),32);
        }
        return produceArt=ImageTexture.CreateFromImage(image);
    }
    static Sprite ProduceSprite(int slot,V pivot,int size){
        V origin=ProduceTileOrigin(slot);
        return new(origin/produceAtlasSize,(origin+V.One*ProduceTile)/produceAtlasSize,pivot,V.One*size);
    }
    void ProducePlate(ProduceKind kind,V center,float side,bool ready=true){
        int i=(int)kind;
        if(HideTracks(kind))center.Y-=side*.16f;
        DrawTextureRectRegion(ProduceAtlas(),new Rect2(center-V.One*side*.5f,V.One*side),
            new Rect2(ProduceTileOrigin(i),V.One*ProduceTile),ready?Colors.White:spentProduce);
    }
    static readonly Color spentProduce=new("a19686b2");
}
