using Godot;
using System.Text.Json;
using WenXian.Sim;
using V=Godot.Vector2;
using RFile=Godot.FileAccess;

namespace WenXian.Game;

public partial class Main {
    WildStage? liveWilds;
    WildStage LiveWilds=>liveWilds??=new(this);
    const string TerritoryBase="res://Art/GreatWildBeasts/Territory/";
    void LoadTerritoryIndex(){
        using var catalog=JsonDocument.Parse(RFile.GetFileAsString(TerritoryBase+"territories.json"));
        foreach(var item in catalog.RootElement.EnumerateObject()){
            var data=item.Value;
            var size=data.GetProperty("size");
            int kind=data.GetProperty("species").GetInt32();
            string group=data.GetProperty("group").GetString()!;
            var layout=BossGround.Layout(kind,group);
            var point=data.GetProperty("pivot");
            wildPieces[item.Name]=new(new(0,0,size[0].GetInt32(),size[1].GetInt32()),new(point[0].GetSingle(),point[1].GetSingle()),
                layout.Scale/data.GetProperty("ppu").GetSingle(),data.GetProperty("minZoom").GetSingle(),
                data.GetProperty("name").GetString()!,Offset:new(layout.X,layout.Y),Kind:kind,Group:group);
        }
    }
    WildPiece TerritoryTexture(string key,WildPiece part){
        if(part.Texture!=null)return part;
        using var pixels=ReadWildTile(TerritoryBase+key+".png",part,.36f);
        return InstallTerritory(key,pixels);
    }
    static WildImagePixels ReadWildTile(string path,WildPiece piece,float alpha){
        var image=new Image();
        var mask=new Godot.Bitmap();
        try{
            if(image.LoadPngFromBuffer(RFile.GetFileAsBytes(path))!=Error.Ok||
               (V)image.GetSize()!=piece.Rect.Size)
                throw new InvalidDataException("山界景物缺图或尺寸不符 "+path);
            mask.CreateFromImageAlpha(image,alpha);
            PixelArt.PrepareMapTexture(image,piece.Scale);
            return new(image,mask);
        }catch{
            mask.Dispose();image.Dispose();
            throw;
        }
    }
    WildPiece InstallTerritory(string key,WildImagePixels pixels){
        var texture=ImageTexture.CreateFromImage(pixels.Image);
        return wildPieces[key]=wildPieces[key] with{Texture=texture,Mask=pixels.TakeMask()};
    }
    bool OnScreenTerritory(WildPiece part,V origin,out Rect2 rect){
        rect=default;
        if(zoom<part.Min)return false;
        float pixel=part.Scale*zoom;
        rect=new(origin+part.Offset*zoom-part.Pivot*pixel,part.Rect.Size*pixel);
        return rect.Intersects(new Rect2(0,0,1440,900));
    }
    void DrawWildBeds(Region map){
        LoadWildLand();
        foreach(var den in world.Mountains!.Dens){
            if(!WildStage.Rigged(den.Kind))continue;
            var key="bed"+den.Kind;
            var bed=wildPieces[key];
            if(!OnScreenTerritory(bed,CellScreen(map,den.Cell),out var rect))continue;
            bed=TerritoryTexture(key,bed);
            float pixel=bed.Scale*zoom;
            DrawTextureRect(bed.Texture!,rect,false,new Color(.67f,.72f,.78f));
            // gardenBase is the camera's cached decoration list, regenerated with Terrain.
            // Remove only grass rooted on the Blender ground. Harvestable herbs and
            // physical trunks use independent lists and keep their positions.
            int keep=0;
            for(int i=0;i<gardenBase.Count;i++){
                var tuft=gardenBase[i];
                if(rect.HasPoint(tuft.pos)){
                    var p=(tuft.pos-rect.Position)/pixel;
                    if(bed.Mask!.GetBitv(new((int)Mathf.Clamp(p.X,0,bed.Rect.Size.X-1),(int)Mathf.Clamp(p.Y,0,bed.Rect.Size.Y-1))))continue;
                }
                if(keep!=i)gardenBase[keep]=tuft;
                keep++;
            }
            if(keep<gardenBase.Count)gardenBase.RemoveRange(keep,gardenBase.Count-keep);
        }
    }
    // The offsets are Blender ground coordinates. Every cut has one place in the composition.
    static readonly string[] SiteLayers=["land","den","edge","spine","growth","scar","detail"];
    bool TerritoryLayerReady(WildDen den,string layer)=>layer!="detail"||den.Fresh<=world.Tick;
    void DressTerritory(WildDen den,Region map){
        var origin=CellScreen(map,den.Cell);
        if(!new Rect2(0,0,1440,900).Grow(1050*zoom).HasPoint(origin))return;
        foreach(string layer in SiteLayers){
            if(!TerritoryLayerReady(den,layer))continue;
            var key=layer+den.Kind;
            var part=wildPieces[key];
            if(!OnScreenTerritory(part,origin,out _))continue;
            var foot=origin+part.Offset*zoom;
            wildStack.Add(new(foot,TerritoryTexture(key,part),null));
        }
    }
    void WildSiteIcon(WildDen den){
        V center=new(980,337);
        float magnify=den.Kind==6?.153f:.229f;
        void Layer(string key){
            key+=den.Kind;
            var piece=TerritoryTexture(key,wildPieces[key]);
            var rect=new Rect2(center+(piece.Offset-piece.Pivot*piece.Scale)*magnify,piece.Rect.Size*piece.Scale*magnify);
            DrawTextureRect(piece.Texture!,rect,false);
        }
        Layer("bed");
        foreach(string key in SiteLayers)if(TerritoryLayerReady(den,key))Layer(key);
    }
    void WildSiteLife(WildPiece piece,V foot){
        float t=(float)(WildTime%6000)/10;
        float z=zoom*BossGround.Layout(piece.Kind,piece.Group).Scale;
        V At(float x,float y)=>foot+new V(x,y)*z;
        void Spark(float x,float y,int count,float seed){
            var flame=new Color("ff9d49");
            float breath=.79f+Mathf.Sin(6*t+seed)*.21f;
            for(int i=1;i<=6;i++)
                DrawCircle(At(x,y),z*i*2*breath,new Color(flame,.046f),true,-1,true);
            for(int i=0;i<count;i++){
                float a=(t*(.41f+(i%4)*.06f)+i*.618f+seed)%1;
                var q=At(x+(i%3-1)*2.6f+8*a+Mathf.Sin(5*a+i)*2,y-a*(18+3*(i%5)));
                DrawLine(q,q+new V(.51f,-1.74f)*z,new Color(1,.69f,.26f,Mathf.Sin(a*Mathf.Pi)*.89f),z*.51f,true);
            }
        }
        void Ripples(float x,float y,int count){
            DrawSetTransform(At(x,y),0,new V(1,.5f));
            for(int i=0;i<count;i++){
                float a=(t*.42f+i*.333f)%1;
                DrawArc(V.Zero,(2+18*a)*z,.17f,2.98f,23,new Color(.71f,1,.96f,(1-a)*.49f),.55f*z,true);
            }
            DrawSetTransformMatrix(Transform2D.Identity);
        }
        switch(piece.Kind,piece.Group){
            case (1,"land"):
                Spark(44,-5,9,.11f);Spark(-36,0,5,.42f);break;
            case (1,"den"):
                Spark(-15,-20,11,.75f);Spark(30,3,6,.4f);break;
            case (1,"scar"):Spark(-13,-5,4,.34f);break;
            case (4,"land"):
                for(int i=0;i<16;i++){
                    float a=(i*.62f+t*.13f)%1;
                    var q=At(-43+Mathf.Sin(i*13)*21+Mathf.Sin(a*7)*4,-4-36*a+12*Mathf.Sin(i*5));
                    float intensity=Mathf.Sin(a*Mathf.Pi)*(.74f+.21f*Mathf.Sin(7*t+i));
                    DrawCircle(q,1.91f*z,new Color(1,.72f,.31f,.13f*intensity),true,-1,true);
                    DrawCircle(q,.59f*z,new Color(1,.8f,.4f,intensity),true,-1,true);
                }
                break;
            case (6,"land"):
                for(int i=0;i<14;i++){
                    float a=(1.25f*t+i*.381f)%1;
                    var pt=At(7+i*1.08f-7+4*a,-52+56*a);
                    DrawLine(pt,pt+new V(.32f,3+i%6)*z,new Color(.86f,1,.97f,.53f*Mathf.Sin(a*Mathf.Pi)),.62f*z,true);
                }
                Ripples(11,6,3);break;
            case (6,"spine"):Ripples(-11,4,2);break;
        }
    }
    float WildHeading(WildBeast b){
        var map=world.Maps[b.Map];
        V here=CellScreen(map,b.Cell);
        V delta=here-CellScreen(map,b.From);
        if(b.Dead<0&&b.Strike==0&&(World.Sliding(b,WildTime)||
           b.GroundWalk&&b.From!=b.Cell&&World.WalkProgress(b,WildTime)<1))
            return Mathf.Atan2(delta.Y*2,delta.X);
        if(b.Strike>0&&b.Aim>=0)delta=CellScreen(map,b.Aim)-here;
        else if(b.Cast is {} cast&&WildTime<cast.Impact+5)delta=CellScreen(map,cast.Focus)-CellScreen(map,cast.Origin);
        else if(b.Target>0&&world.Get(b.Target) is {} actor&&world.OnMap(actor)==b.Map){
            var p=world.MotionAt(actor);
            delta=Screen(p.X,p.Y)-here;
        }
        if(delta.LengthSquared()<.001f)return 2.37f+.27f*Mathf.Sin(b.Id*11.1f);
        return Mathf.Atan2(delta.Y*2,delta.X);
    }
}
