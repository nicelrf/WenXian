using Godot;
using WenXian.Sim;
using R=WenXian.Sim.RambleAct;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // Batch small props in the same depth stream as the map and the traveller.
    // Units are local to the actor, including the projected wrist sockets.
    internal readonly struct KitBrush(SpriteBatch canvas,V origin,float size){
        public const uint Ink=0x312b30ff,White=0xfff7d6ff,Gold=0xffcf71ff,Jade=0xa3ffdcff;
        public V At(float x,float y)=>origin+new V(x,y)*size;
        public void Rod(float x,float y,float ex,float ey,float width,uint color){
            V a=At(x,y),b=At(ex,ey);
            var off=(a-b).Orthogonal().Normalized()*(width*.5f*size);
            canvas.SolidQuad(a-off,b-off,b+off,a+off,new(color));
        }
        public void Wing(float x,float y,float w,float h,float angle,uint color,uint edge=0){
            V center=At(x,y),a=V.Right.Rotated(angle)*size*w,b=V.Down.Rotated(angle)*size*h;
            canvas.SolidQuad(center-a,center-b,center+a,center+b,new(color),new(edge==0?color:edge));
        }
        public void Loop(float x,float y,float w,float h,float weight,uint color,float from=0,float arc=Mathf.Tau){
            int n=arc>5?18:10;
            float u=x+w*MathF.Cos(from),v=y+h*MathF.Sin(from);
            for(int i=1;i<=n;i++){
                float a=from+arc*i/n,b=x+w*MathF.Cos(a),c=y+h*MathF.Sin(a);
                Rod(u,v,b,c,weight,color);u=b;v=c;
            }
        }
        public void Star(float x,float y,float radius,uint tint){
            Wing(x,y,radius,.38f*radius,0,tint);
            Wing(x,y,radius*1.4f,.32f*radius,Mathf.Pi*.5f,tint);
        }
        public void SoftShadow(float w,float h,float x=0,float y=.7f,byte density=170){
            V middle=At(x,y),last=middle+V.Right*w*size;
            var core=new Color(0x17251f00u+density);
            for(int i=1;i<=16;i++){
                V next=middle+V.Right.Rotated(Mathf.Tau*i/16)*new V(w,h)*size;
                canvas.SolidQuad(middle,middle,last,next,core,new(0x17251f00));
                last=next;
            }
        }
        // The projection is fixed by the orthographic art camera. The board
        // surface is 6 units high and the playing intersections are 2.35 apart.
        public static V StoneAt(int i){
            ReadOnlySpan<(int x,int y)> stones=[(2,2),(6,6),(4,4),(6,2),(2,6),(5,5),(5,3),(6,3),(4,5),(4,6),(5,4),(6,4)];
            var (x,y)=stones[i];
            return new((x-4)*2.35f,(y-4)*1.175f-5.58f);
        }
    }
    V BoardAt(Outing o,V fallback){
        if(gatheringSpots.TryGetValue(o,out var at))return Screen(at.X,at.Y);
        int host=RambleHost(o);
        var a=RambleFoot(host,fallback);var b=RambleFoot(NextGuest(o,host),fallback);
        V line=b-a;
        if(line.Length()<.1f)line=V.Right*25*zoom;
        V goal=a+line.LimitLength(46*zoom)*.5f;
        var origin=(a-new V(720,450))/zoom+camera;
        var end=(goal-new V(720,450))/zoom+camera;
        return OpenExchange(origin,end)?goal:a;
    }
    void CupsAtRest(Outing o,V at,float size,float t){
        float opacity=1-RambleFade(t);
        if(opacity<=0)return;
        bool tea=o.Activity==R.Tea;
        int n=o.Members.Count;
        for(int i=0;i<n;i++){
            float x=i switch{0=>-8,1=>8,2=>0,3=>-4,4=>4,5=>-9,6=>9,_=>4.5f};
            float y=i<2?-3.1f:i<5?-2.05f:-5.65f;
            V tray=at+new V(x*(tea?1:.86f),y)*size;
            batch.Prop(tea?TourPiece.Cup:TourPiece.Goblet,tray,size*(n>5?.72f:.84f),opacity:opacity);
        }
    }
    void CarvedBoard(V at,float size,float t){
        batch.Prop(TourPiece.Weiqi,at,size);
        int placed=Math.Min(12,8+(int)(t*4+.47f));
        for(int i=0;i<placed;i++){
            V stone=at+KitBrush.StoneAt(i)*size;
            batch.Prop((i&1)==0?TourPiece.Black:TourPiece.White,stone,size);
        }
    }
    static V DeskFoot(V foot,float side,float size,bool qin)=>
        foot+new V(side*.72f,qin?5.48f:5.26f)*size;
    static TourPiece PaintingAt(float t)=>t switch{
        <.14f=>TourPiece.Blank,<.38f=>TourPiece.Hills,<.66f=>TourPiece.Clouds,_=>TourPiece.Pavilion
    };
    void Steam(V at,float size,float t,float reach){
        // Nearly transparent, continuous wisps behind the hot tea.
        for(int strand=0;strand<2;strand++){
            V prev=at;
            for(int j=1;j<=10;j++){
                float u=j*.1f;
                float x=MathF.Sin(t*14-u*5+strand*1.8f)*(.1f+u*.18f)*reach;
                V p=at+new V(x*u+strand*.52f,-reach*u)*size;
                var tangent=(p-prev).Orthogonal().Normalized()*size*(.16f+u*.42f);
                var c=new Color(1,.97f,.89f,.46f);
                batch.SolidQuad(prev-tangent,prev+tangent,p+tangent,p-tangent,new(c,c.A*(1.1f-u)),new(c,c.A*(1-u)));
                prev=p;
            }
        }
    }
    void RambleGround(Actor p,V foot,float size){
        if(zoom<.63f||agents.Count>=400||p.Party is not {} o)return;
        if(rambleFeet.TryGetValue(p.Id,out var run)&&run.Air){
            float angle=run.Aim.Angle();
            var glide=new KitBrush(batch,foot,size);
            glide.Wing(0,0,22,2.4f,angle,0x65dce762);
            batch.Prop(TourPiece.Blade,foot-V.Right.Rotated(angle)*6*size,size*1.16f,angle);
        }
        if(p.Id!=RambleHost(o)||!SharesTable(o.Activity))return;
        V at=BoardAt(o,foot);
        if(at==foot)return;
        float t=ActingTime(o);
        var table=new KitBrush(batch,at,size);
        bool wide=o.Activity==R.Picnic;
        table.SoftShadow(wide?21:18,wide?8:7,1,1,132);
        table.SoftShadow(wide?16:14,5.5f,0,1,89);
        float x=o.Activity switch{R.Chess=>13.5f,R.Tea=>11.5f,R.Wine=>8.6f,_=>14.1f};
        float y=wide?4.68f:o.Activity==R.Wine?3.4f:4.15f;
        table.SoftShadow(2.7f,1.08f,-x,y);
        table.SoftShadow(2.7f,1.08f,x,y);
        switch(o.Activity){
            case R.Chess:CarvedBoard(at,size,t);break;
            case R.Wine:batch.Prop(TourPiece.Wine,at,size);CupsAtRest(o,at,size,t);break;
            case R.Picnic:batch.Prop(TourPiece.Picnic,at,size);break;
            case R.Tea:
                batch.Prop(TourPiece.Tea,at,size);
                CupsAtRest(o,at,size,t);
                Steam(at-new V(1.33f,11.39f)*size,size,t,6.1f);break;
        }
    }
}
