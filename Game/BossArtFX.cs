using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    void BossGroundArt(Region m,WildBeast b){
        if(b.Cast is not {} cast||b.Dead>=0||b.Strike<=0)return;
        var art=World.BossArt(b);
        float t=(float)Math.Clamp((WildTime-b.Charge)/(b.Strike-b.Charge),0,1);
        for(int i=0;i<World.ZoneCount(art);i++)DrawBeastZone(World.BossZone(m,b,cast.Wave,i),b.Kind,t);
    }
    void DrawBeastZone(BeastZone z,int kind,float t){
        float a=(float)z.Angle,r=(float)z.Radius*zoom,w=(float)z.Width,inner=(float)z.Inner*zoom;
        var o=Screen(z.X,z.Y);
        bool sector=z.Shape==BeastShape.Sector,lane=z.Shape==BeastShape.Lane;
        var ember=new Color(kind==1?"ff5b26":kind==4?"f7ac43":"ef4965");
        var light=new Color(kind==1?"ffd9a1":kind==4?"ffedbc":"ffb7b3");
        var shade=new Color(kind==1?"8c220f":kind==4?"906121":"7d1434",.1f+.11f*t);
        float width=Math.Clamp(zoom,1.16f,2.46f),bright=.68f+.29f*t;
        void Edge(V[] pts){
            DrawPolyline(pts,new Color(ember,.17f),width*4.2f,true);
            DrawPolyline(pts,new Color(ember,bright),width*1.42f,true);
            DrawPolyline(pts,new Color(light,bright),width*.58f,true);
        }
        var axis=GroundDir(a);var side=GroundDir(a+Mathf.Pi*.5f);
        if(lane){
            var half=side*w*zoom;var end=axis*r;
            DrawColoredPolygon([o-half,o+half,o+half+end,o-half+end],shade);
            Edge([o+half,o+half+end,o-half+end,o-half]);
            for(int j=0;j<2;j++){
                V flank=o+(j==0?half:-half);
                V q=flank+end*t;
                Stamp(2,q,64*zoom,6*zoom,new Color(light,.82f),axis.Angle());
                Gleam(q,14*zoom,ember,t);
            }
            return;
        }
        float start=sector?a-w:0,span=sector?2*w:Mathf.Tau;
        V[] Curve(float radius,float angle,float arc){
            var pts=new V[61];
            for(int j=0;j<=60;j++)pts[j]=o+GroundDir(angle+arc*j/60)*radius;
            return pts;
        }
        if(inner>0){
            for(int i=0;i<2;i++){
                float angle=i*Mathf.Pi;
                DrawColoredPolygon([..Curve(r,angle,Mathf.Pi),..Curve(inner,angle+Mathf.Pi,-Mathf.Pi)],shade);
            }
            Edge(Curve(inner,start,span));
        }else if(sector){
            DrawColoredPolygon([o,..Curve(r,start,span)],shade);
            Edge([o+GroundDir(start)*r,o,o+GroundDir(start+span)*r]);
        }else DrawColoredPolygon(Curve(r,0,Mathf.Tau-.002f),shade);
        Edge(Curve(r,start,span));
        if(!sector&&inner==0)InkRing(o,r*.91f,ember,.69f*t);
        for(int j=0;j<2;j++){
            float dir=start+span*(j==0?.5f*t:1-.5f*t);
            var q=o+GroundDir(dir)*r;
            Strip(12,12,f=>o+GroundDir(dir+(j==0?1:-1)*(.5f-f)*.51f)*r,6*zoom,new Color(light,.7f));
            Gleam(q,12*zoom,light,t);
        }
    }
}
