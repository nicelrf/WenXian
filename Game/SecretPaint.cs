using Godot;
using static System.MathF;
using V=Godot.Vector2;
namespace WenXian.Game;

internal sealed partial class SpriteBatch {
    public void VeilTree(PixelArt.Sprite tree,V foot,float scale,V center,V radius,float opening,float opacity){
        var s=tree.AtScale(scale);
        bool detailed=s.Uv.X<=-6;
        float Band(float u)=>detailed?u-24:-28-u;
        Draw(s with{Uv=new(Band(s.Uv.X),s.Uv.Y),End=new(Band(s.End.X),s.End.Y),Reduced=default},foot,scale,Colors.White);
        int at=(count-1)*4;
        for(int i=at;i<at+4;i++){
            var q=(points[i]-center)/radius*.052f+V.One*.5f;
            colors[i]=new Color(Math.Clamp(q.X,0,1),Math.Clamp(q.Y,0,1),opening,opacity);
        }
    }
    public void Oriented(PixelArt.Sprite s,V mid,V u,V v,Color color,int band=20,Rid picture=default){
        if(picture==default)picture=atlas;
        if(count==capacity||source!=picture){Flush();source=picture;}
        int n=count++*4;
        points[n]=mid-u-v;points[n+1]=mid+u-v;points[n+2]=mid+u+v;points[n+3]=mid-u+v;
        uv[n]=new(-band-s.Uv.X,s.Uv.Y);uv[n+1]=new(-band-s.End.X,s.Uv.Y);
        uv[n+2]=new(-band-s.End.X,s.End.Y);uv[n+3]=new(-band-s.Uv.X,s.End.Y);
        colors[n]=colors[n+1]=colors[n+2]=colors[n+3]=color;
    }
}
internal sealed partial class PixelArt {
    public Sprite Mire;
    void PaintManuals(){
        // Compact multi-scale value noise for pools, exposed silt and moss.
        float Noise(float x,float y){
            int ix=(int)Floor(x),iy=(int)Floor(y);
            float a=Mathf.SmoothStep(0,1,x-ix),b=Mathf.SmoothStep(0,1,y-iy);
            float N(int u,int v)=>Main.SecretScatter(u*65537+v);
            return Mathf.Lerp(Mathf.Lerp(N(ix,iy),N(ix+1,iy),a),Mathf.Lerp(N(ix,iy+1),N(ix+1,iy+1),a),b);
        }
        Color deep=new("102d31"),pool=new("375e4b"),clay=new("63502f"),moss=new("849448"),rim=new("cdc872");
        for(int y=-288;y<0;y++)for(int x=-108;x<108;x++){
            float u=x/108f,v=(y+144)/144f;
            float fine=Noise(x*.47f,y*.47f);
            float bank=Noise(x*.071f,y*.082f),edge=Max(Abs(u),Abs(v))+.15f*(bank-.5f)+.06f*(fine-.5f);
            float fade=1-Mathf.SmoothStep(.84f,1,edge);
            if(fade<=0)continue;
            float h=Noise(x*.027f,y*.03f)*.56f+bank*.26f+Noise(x*.17f,y*.18f)*.11f+.07f*fine;
            h+=.25f*Mathf.SmoothStep(.73f,.95f,edge);
            var color=deep.Lerp(pool,Mathf.SmoothStep(.16f,.52f,h)).Lerp(clay,Mathf.SmoothStep(.51f,.57f,h))
                .Lerp(moss,Mathf.SmoothStep(.58f,.79f,h)).Lerp(rim,.42f*(1-Mathf.SmoothStep(0,.014f,Abs(h-.534f))));
            color*=.82f+fine*.34f;
            Fine(x,y,color.ToRgba32()>>8,(int)(fade*238));
        }
        Mire=Pack();
    }
}
