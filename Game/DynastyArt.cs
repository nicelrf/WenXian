using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // One small independent texture. The scenery sheet is nearly full. Reuse
    // scenery sorting, shadows, picking, and the selected actor's reveal pass.
    sealed record DynastyMark(int War,bool Right,Color Trim,string Hint);
    sealed class DynastySheet {
        const int Width=1056,Height=984;
        public readonly ImageTexture Full,Medium,Far;
        readonly System.Collections.BitArray opaque=new(Width*Height);
        public DynastySheet(){
            using var img=PixelArt.ReadArt("Dynasty");
            if(img.GetWidth()!=Width||img.GetHeight()!=Height)throw new InvalidDataException("秘境与军旗图集尺寸不符");
            var bytes=img.GetData();
            for(int i=0;i<opaque.Length;i++)opaque[i]=bytes[i*4+3]>=128;
            Full=ImageTexture.CreateFromImage(img);
            img.Resize(Width/2,Height/2,Image.Interpolation.Lanczos);
            Medium=ImageTexture.CreateFromImage(img);
            img.Resize(Width/4,Height/4,Image.Interpolation.Lanczos);
            Far=ImageTexture.CreateFromImage(img);
        }
        public bool Solid(V pos)=>opaque[(int)pos.Y*Width+(int)pos.X];
    }
    DynastySheet dynastySheet=null!;
    static readonly Color[] realmLight=[new("7afad4"),new("80caff"),new("ffb4fa")];
    static Color RealmTint(SecretRealm r)=>realmLight[r.Tier];
    static float RealmScale(SecretRealm r)=>.91f+.09f*r.Tier;
    static float RealmRise(SecretRealm r)=>(r.Armory?125:105)*RealmScale(r);
    string RealmCaption(SecretRealm r)=>r.Grade+" · "+r.Name+(world.Tick>=r.Seal?" · 已封":"");
    void DynastyProps(Region m){
        if(world.Realm is {} r&&world.Area[r.Site]==current){
            var cell=world.Cell(r.Site);
            var at=CellScreen(m,cell);
            float z=Math.Max(.20f,zoom)*RealmScale(r);
            if(at.X>=ViewLeft-80*z&&at.X<=ViewRight+80*z&&at.Y>=ViewTop-32*z&&at.Y<=ViewBottom+120*z){
                ClearForecourt(m,cell,84,35,122);
                scenery.Add(new(default,at,z,2.06f,Mark:new(0,false,RealmTint(r),r.Name+" · 查看秘境")));
            }
        }
    }
    (Rect2 rect,V pivot) DynastyTile(){
        var r=world.Realm;
        return (new(r?.Armory==true?320:0,r!=null&&world.Tick>=r.Seal?304:0,320,304),new(80,120));
    }
    bool DynastySolid(Prop p,V pt){
        var (source,pivot)=DynastyTile();
        var pixel=((pt-p.Foot)/p.Scale+pivot)*2;
        if(pixel.X<0||pixel.Y<0||pixel.X>=source.Size.X||pixel.Y>=source.Size.Y)return false;
        return dynastySheet.Solid(source.Position+pixel.Floor());
    }
    void DrawDynasty(Prop p){
        var mark=p.Mark!;
        bool fade=Reveal(p)||terrainBrush!=null&&OnCanvas&&p.Foot.DistanceSquaredTo(pointer)<Mathf.Pow((BrushRadius*43+68)*zoom,2);
        MarkProp(p,fade);
        float alpha=fade?.31f:1;
        var sheet=dynastySheet;
        var (source,pivot)=DynastyTile();
        float z=p.Scale;
        var dst=new Rect2(p.Foot-pivot*z,source.Size*(z*.5f));
        batch.Flush();
        var texture=sheet.Full;
        if(z<.57f){
            source=new(source.Position*.25f,source.Size*.25f);
            texture=sheet.Far;
        }else if(z<1.23f){
            source=new(source.Position*.5f,source.Size*.5f);
            texture=sheet.Medium;
        }
        DrawTextureRectRegion(texture,dst,source,new Color(1,1,1,alpha));
        if(fade||z<.33f)return;
        if(world.Realm is not {} r)return;
        bool locked=world.Tick>=r.Seal;
        var center=p.Foot-new V(0,39.5f)*z;
        var tint=mark.Trim;
        float t=sceneSeconds,pulse=.5f+.5f*MathF.Sin(t*2.26f);
        // The lit core breathes. Seal state, rank and the number of stars are
        // authoritative even on the exact tick when a loaded gate closes.
        batch.Draw(art.Glow,center,z*(locked?.53f:1.51f),new Color(tint,.33f+.27f*pulse));
        for(int d=-1;d<=1;d+=2)
            batch.Draw(art.Glow,p.Foot+new V(d*21,-2)*z,.64f*z,new Color(1,.66f,.19f,.58f));
        int n=locked?0:3+r.Tier;
        for(int i=0;i<n;i++){
            float a=i*Mathf.Tau/n+t*.75f;
            var pos=center+new V(MathF.Cos(a)*26,MathF.Sin(a)*24.45f)*z;
            batch.Draw(art.Glow,pos,z*.56f,new Color(tint,.8f));
        }
        batch.Flush();
        if(z<.52f)return;
        for(int i=0;i<n;i++){
            float a=i*Mathf.Tau/n+t*.75f;
            V prior=default;
            for(int k=0;k<=8;k++){
                float angle=a-k*.042f;
                V pt=center+new V(MathF.Cos(angle)*26,MathF.Sin(angle)*24.45f)*z;
                if(k==0)DrawCircle(pt,1.31f*z,Colors.White);
                else DrawLine(prior,pt,new Color(Colors.White,1-k*.12f),Math.Max(1,z*1.1f));
                prior=pt;
            }
        }
        if(!locked){
            int amount=r.Tier*4+9;
            for(int i=0;i<amount;i++){
                uint salt=Mix(i,r.Number);
                float y=(t*(.16f+(salt%3)*.032f)+(salt%127)*.013f)%1;
                float x=(i%2*2-1)*(31+(salt%25)+MathF.Sin(t*1.37f+i)*6);
                var mote=center+new V(x,24-y*80)*z;
                float radius=z*MathF.Sin(y*Mathf.Pi);
                DrawLine(mote-V.Up*radius*1.8f,mote+V.Up*radius*1.8f,new Color(tint,.8f),Math.Max(1,radius));
                DrawCircle(mote,radius*.78f,Colors.White);
            }
        }
        for(int i=0;i<=r.Tier;i++){
            var pt=center+new V((i-r.Tier*.5f)*9,-33.8f-MathF.Cos(t*1.4f+i)*.42f)*z;
            float ray=3.2f*z;
            var a=V.Up*ray;var b=V.Right*ray*.72f;
            DrawColoredPolygon([pt-a*1.36f,pt+b*1.36f,pt+a*1.36f,pt-b*1.36f],new Color("412a3f"));
            DrawColoredPolygon([pt-a,pt+b,pt+a,pt-b],tint);
            DrawColoredPolygon([pt-a,pt-b,pt],Colors.White);
            batch.Draw(art.Glow,pt,.37f*z,new Color(tint,.8f));
        }
    }
}
