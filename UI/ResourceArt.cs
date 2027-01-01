using Godot;
using V=Godot.Vector2;

namespace WenXian.Game;

// Keep the rock, the crystals and the shader's five live mineral palettes
// identical to the quarry in the world. At this scale the ledge is only a
// few pixels wide, so pack its quartz as a separate, enlarged detail.
internal sealed partial class PixelArt {
    internal const int MapQuarry=16;
    internal Sprite MapQuartz {get;private set;}
    void PackMapQuartz(){
        var frame=Mines[MapQuarry].Region;
        var center=(Vector2I)(frame.Position+(Mines[MapQuarry].Pivot+MineCrystals[MapQuarry])*MapTexelsPerUnit);
        var pixels=Page;
        for(int y=-26;y<=25;y++)for(int x=-37;x<=37;x++){
            var point=center+new Vector2I(x,y);
            if(!frame.HasPoint(point))continue;
            uint pixel=pixels[point.Y*Sheet+point.X];
            int r=(byte)pixel,g=(byte)(pixel>>8),b=(byte)(pixel>>16);
            // Same material signal as scenery_color in Yun.gdshaderinc.
            float quartz=Mathf.SmoothStep(.035f,.11f,Math.Min(b-g,2*(r-g))/255f);
            if(quartz>0)Fine(x,y,(uint)((r<<16)|(g<<8)|b),Mathf.RoundToInt(quartz*(pixel>>24)));
        }
        MapQuartz=Pack(true);
    }
}
public partial class Main {
    enum MapSign { Amber, Jade, Azure, Violet, Spent, Pine, Lotus, Paw, BarePaw, Produce }
    readonly SpriteBatch signBatch=new(12);
    void Pictograph(MapSign sign,V center,int side){
        float s=side/30f;
        void Layer(PixelArt.Sprite sprite,float x,float y,float width,float height,Color tint){
            float scale=Math.Min(width/sprite.Size.X,height/sprite.Size.Y)*s;
            var pivot=center+new V(x,y)*s+(sprite.Pivot-sprite.Size*.5f)*scale;
            signBatch.Draw(sprite,pivot,scale,tint);
        }
        signBatch.Begin(GetCanvasItem(),art.Atlas);
        Layer(art.Shade,0,10,38,12,new Color("0d2420bf"));
        switch(sign){
            case MapSign.Pine:
                Layer(art.FarTrees[6],-8,-1,15,23,Colors.White);
                Layer(art.FarTrees[35],5,-3,19,27,Colors.White);
                Layer(art.FarTrees[8],-2,3,21,22,Colors.White);
                break;
            case MapSign.Lotus:
                signBatch.Flush();
                herbs.DrawPlate(DrawingCanvas,center+new V(0,13)*s,4,1.12f*s,true);
                return;
            case MapSign.Paw:case MapSign.BarePaw:
                signBatch.Flush();DenPictograph(center,side,sign==MapSign.Paw);return;
            default:
                // The editor can show its first mineral before the world is open.
                EnsureWardrobe();
                int dye=art.Courts.Length+1+(int)sign;
                Layer(art.FarMines[PixelArt.MapQuarry] with{Dye=dye},0,4,30,22,Colors.White);
                var gem=art.MapQuartz with{Dye=dye};
                Layer(gem,0,-4,24,17,new Color("16202bce"));
                Layer(gem,0,-6,24,17,Colors.White);
                break;
        }
        signBatch.Flush();
    }
    void DenPictograph(V center,int side,bool ready){
        // Use the mountain's own cave, with a small brushed track above its lip.
        var cave=wildPieces["den3"].Rect;
        const float fraction=WildAtlasUnitsPerTexel*PixelArt.MapTexelsPerUnit;
        var size=cave.Size*(side*1.17f/cave.Size.X);
        DrawTextureRectRegion(wildLand!,new Rect2(center-size*.5f+V.Down*(side*.15f),size),
            new Rect2(cave.Position*fraction,cave.Size*fraction));
        var key=("兽迹",Mathf.RoundToInt(side*.62f));
        if(!emblems.TryGetValue(key,out var print)){
            const string path="M4 14Q2 10 3 6Q9 12 9 17Q5 18 4 14M10 9L11 1Q16 8 15 13Q10 14 10 9M17 11Q18 5 22 1Q23 10 20 13Q17 14 17 11M24 14Q26 9 30 8Q29 15 24 18Q22 16 24 14M16 15C12 15 12 20 7 23L5 28Q8 31 14 28L19 29Q27 30 24 23L19 17Z";
            using var im=new Image();
            if(im.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='32' height='32' viewBox='0 0 32 32'><path fill='white' d='{path}'/></svg>",key.Item2/32f)!=Error.Ok)
                throw new IOException("兽迹图案载入失败");
            emblems[key]=print=ImageTexture.CreateFromImage(im);
        }
        var at=(center-print.GetSize()*.5f-V.Down*(side*.25f)).Round();
        DrawTexture(print,at+V.Down*2,dark);
        DrawTexture(print,at+V.Down,ready?new Color("9b602e"):new Color("515962"));
        DrawTexture(print,at,ready?gold:new Color("879a9a"));
    }
}
