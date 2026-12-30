using Godot;
using V=Godot.Vector2;
using static System.MathF;

namespace WenXian.Game;

internal sealed partial class AttackEffects {
    V Tail(float span)=>Path(Max(0,flight-span/Max(end.X,1)*(1-after)));
    // Broken underpainting, loaded centre and a single fine reflected edge.
    // The offset follows the curve instead of outlining both sides equally.
    void Cut(V start,V guide,V point,float w,float alpha,int side=1){
        V n=Across(Unit(point-start))*w*side;
        Stroke(start,guide+n*.46f,point,1.45f*w,ink.Shade,alpha*.89f,Smoke,.29f);
        Stroke(start,guide+n*.35f,point,w,ink.Body,alpha*.94f,Dry,.19f);
        Stroke(start,guide-n*.48f,point,w*.74f,ink.Light,alpha*.87f,Dry,.26f);
        Stroke(start+n*.52f,guide-n*1.55f,point,w*.33f,ink.Edge,alpha,Silk,.23f);
        Stroke(start,guide-n*1.18f,point,.46f,ink.Edge,alpha,Dry,.12f);
        if(small)return;
        Brush(start-n*.45f,guide-n*1.91f,point-n*.12f,.31f,ink.Light,alpha*.78f);
        Stroke(start+n*.6f,guide+n*1.12f,point,.66f,ink.Shade,alpha*.73f,Dry);
        for(int i=0;i<8;i++){
            float t=R(i+443)*.76f;
            V d=Unit((guide-start).Lerp(point-guide,t));
            V p=start.Lerp(guide,t).Lerp(guide.Lerp(point,t),t)+Across(d)*(w*(R(i+97)*2.65f-1.27f));
            Stamp(p,d,1+R(i)*2,.22f+.28f*R(i+1),i%3==0?ink.Edge:ink.Shade,alpha*.83f,Fleck);
        }
    }
    void Sweep(V p,int sign,float r,float a){
        var tail=p+new V(-1.52f,-sign)*r;
        var b=p+new V(.46f,-.44f*sign)*r;
        Cut(tail,b,p+new V(-.16f,.75f*sign)*r,.23f*r,a,sign);
    }
    void WeaponFlight(){
        var tail=Tail(58);
        var mid=tail.Lerp(head,.5f);
        V d=Unit(head-tail),n=Across(d);
        float a=travel,w=swell*(.54f+.46f*reach);
        switch(style){
            case 0: // Sword: direct extension of the point, bright on one side.
                Stroke(tail,mid+n*1.3f,head,4*w,ink.Shade,.63f*a,Smoke,.45f);
                Stroke(tail,mid-n*.55f,head,2.6f*w,ink.Body,a,Dry,.54f);
                Stroke(tail,mid-n*.62f,head,1.92f*w,ink.Light,a,Silk,.4f);
                Brush(tail,mid,head+d*2,.62f*w,Pearl,a);
                Stroke(tail+n*2,mid+n*4,head-d*4,.55f,ink.Light,.86f*a,Dry);
                Glint(head,d,4.5f*w,ink.Light,a);
                break;
            case 1: // Dao: shoulder to knee, carrying the high cut through the target.
                Slash(1,w,a);
                break;
            case 2: // Spear: a violent narrow thrust with a single twisting wake.
                Stroke(tail,mid,head,4.9f*w,ink.Body,.87f*a,Smoke,.35f);
                Stroke(tail,mid+n*.68f,head,1.83f*w,ink.Light,a,Dry,.3f);
                Stroke(tail,mid,head+d*3,1.02f*w,ink.Edge,a,Silk,.55f);
                Cut(tail+n*4*w,mid-n*8*w,head,1.32f*w,a*.94f);
                Brush(mid-n*2,head-d*7+n*4*w,head,.62f,ink.Light,a);
                Glint(head,d,3.5f,ink.Light,a);
                break;
            case 3: // Hook: lower sweep, then a much shorter lifting cut.
                Slash(-1,w,a);
                Stroke(mid+n*8*w,head-d*3+n*3,head-n*5,1.5f*w,ink.Light,a,Dry);
                break;
            case 4:
                Chopper(w,a);
                break;
            case 5: // Only the hammer sends the compression along the ground.
                if(!HasSockets){
                    var hammer=head-d*(head.X*.24f);
                    Stroke(tail,mid,head,8.5f*w,ink.Shade,.76f*a,Smoke,.42f);
                    Cut(hammer-n*10*w,head+d*6,hammer+n*9*w,4.2f*w,a);
                    Brush(tail,mid,head,1.7f*w,Gold,a);
                    break;
                }
                var floor=new V(head.X,end.Y+18);
                var root=new V(tail.X,floor.Y);
                V curl=mid+new V(0,16);
                Stroke(tail,curl,head,4.7f*w,ink.Body,.7f*a,Smoke,.46f);
                Cut(root,mid+new V(0,13),head-new V(0,4),3.2f*w,a,-1);
                Ground(root,floor,flight,a,1.1f);
                break;
            case 6:
                Gale(w,a,false);
                break;
            case 7: // Staff: point followed by a curl of gathered mist.
                Stroke(tail,mid-n*5,head,4.8f*w,ink.Body,.84f*a,Smoke,.43f);
                var knot=head-d*4;
                Cut(tail,mid-n*7,head,2.2f*w,a);
                Stroke(head-n*2,knot-n*9*w,knot-d*7,1.41f*w,ink.Light,.81f*a,Dry);
                Brush(knot-d*10,knot+n*10*w,head,.79f,ink.Light,a);
                Glow(knot,new(11*w,10*w),ink.Light,.84f*a);
                Glint(head,d,4.3f*w,ink.Edge,a);
                break;
            case 8:
                Arrow(a,false);
                break;
            case 9: // Whisk: uneven strands, stiffer near the wrist.
                SilkThreads(tail,d,n,w,a);
                Glint(head,d,2.8f,ink.Light,a);
                break;
        }
    }
    void SilkThreads(V tail,V d,V n,float w,float a){
        float wave=(5+3*Sin(beat*1.3f))*w,turn=.46f+.08f*Sin(beat);
        for(int i=0;i<(small?4:10);i++){
            float offset=(R(i+17)-.5f)*13*w;
            V p=tail+d*R(i+8)*4+n*offset*.43f;
            V q=head+n*offset*.73f-d*R(i+92)*7;
            V b1=p.Lerp(q,.22f)+n*(wave+offset);
            V b2=p.Lerp(q,.74f)-n*(wave+2-offset);
            // A pair of tangential curves. Vary the crossing, rather than
            // forcing every loose thread into the same point.
            V at=b1.Lerp(b2,turn+.27f*R(i)-.13f);
            float r=i%3==0?1.82f:.4f+.64f*R(i+18);
            var dye=i%3==0?ink.Body:i==5?Gold:i%4==1?ink.Edge:ink.Light;
            int load=i%3==0?Dry:Silk;
            Stroke(p,b1,at+(b2-b1)*.086f,r,dye,.86f*a,load,.16f);
            Stroke(at-(b2-b1)*.15f,b2,q,r,dye,.94f*a,load,-.05f);
        }
    }
    void Slash(int sign,float w,float a){
        float span=(.58f+.42f*reach)*swell*(.68f+.32f*Out(flight));
        var start=Tail(50)+new V(-5,-sign*14)*span;
        var q=head+new V(1,sign*7*flight)*span;
        V b=new(head.X-1,start.Y-sign*6*span);
        if(HasSockets&&beat<9.6f){
            V join=start.Lerp(b,.41f).Lerp(b.Lerp(q,.41f),.41f);
            V bend=new V(tip.X+6*w,join.Y+sign*1.6f*w);
            float fade=a*(1-Ramp(beat,8.24f,9.55f));
            Stroke(tip,bend,join,7*w,ink.Body,fade*.76f,Smoke);
            Stroke(tip,bend+new V(3,sign*3),join,2.9f*w,ink.Light,fade*.69f,Dry);
            Brush(tip,bend,join,.53f*w,ink.Edge,fade*.65f);
        }
        Cut(start,b,q,4.65f*w,a,sign);
        Stroke(start+new V(0,3*sign),b+new V(-7,sign*6),q,3.9f*w,ink.Shade,.67f*a,Smoke,.12f);
        Brush(start,b+new V(4,-sign*4),q,.76f*w,ink.Light,.82f*a);
        Flicks(start,b,q,sign,a);
    }
    void Flicks(V p,V b,V q,int sign,float a){
        if(small)return;
        for(int i=0;i<13;i++){
            float t=.18f+.69f*R(i*11);
            V d=Unit((b-p).Lerp(q-b,t));
            V pos=p.Lerp(b,t).Lerp(b.Lerp(q,t),t)+Across(d)*sign*(R(i+18)*14-8);
            Spark(pos,d,.54f+R(i+29)*2.15f,.34f,Gold,a*(.48f+.5f*R(i)));
        }
    }
    void Chopper(float w,float a){
        float h=w*(.55f+.45f*Out(flight));
        V p=Tail(24)+new V(-2,-18)*h;
        V b=head-new V(5,5)*h;
        V q=head+new V(4,12)*h;
        Stroke(Tail(58),b-new V(13,0),q,7*w,ink.Body,.77f*a,Smoke,.45f);
        Cut(p,b,q,6*w,a);
        Stroke(p+new V(-6,4),b+new V(-6,1),q-V.Right*2,2.4f*w,ink.Body,a,Dry);
        Brush(p+new V(-5,6),b+new V(-12,2),q-V.Right*2,.83f*w,ink.Light,a);
        Flicks(p,b,q,1,a);
    }
    void Gale(float w,float a,bool feathers){
        var tail=Tail(57);
        float t=flight*PI;
        float fan=(.36f+.64f*Sin(t))*(feathers?1.23f:1);
        V mid=tail.Lerp(head,.5f);
        V guide=mid+new V(5,14)*w*fan;
        V curl=head-new V(0,6)*w*fan;
        Stroke(tail,guide,curl,7.3f*w,ink.Body,.84f*a,Smoke,.28f);
        Cut(tail,guide,curl,feathers?3.87f*w:2.82f*w,a,-1);
        V over=head-new V(4,14)*fan;
        V wrist=tail+new V(2,8)*fan;
        V lift=mid+new V(4,6)*fan;
        Stroke(wrist,lift,over,4.78f*w,ink.Body,.83f*a,Smoke);
        Stroke(wrist,lift-V.Down*3,over,1.97f*w,ink.Light,.92f*a,Dry);
        Brush(wrist,lift-V.Down*4,over,.71f,feathers?Gold:ink.Edge,a);
        Stroke(tail+V.Down*3,mid+new V(9,23)*fan,head-V.Right*6,1.29f*w,ink.Light,.9f*a,Dry);
        for(int i=0;i<(feathers?7:5);i++){
            float age=Sat(flight*1.25f-R(i)*.27f);
            V p=tail.Lerp(head,.18f+.76f*R(i+86))+new V(0,(R(i+371)-.52f)*19*fan*w+4*Sin(4*age+i));
            V d=Dir(-.27f+Sin(age*4+i)*.73f);
            float l=(feathers?4.8f:2.1f)*(.53f+.76f*R(i+77))*w;
            V n=Across(d);
            Stroke(p-d*l,p+n*l*.51f,p+d*l,l*.59f,ink.Body,.96f*a,Dry);
            Stroke(p-d*l,p+n*l*.81f,p+d*l,l*.41f,ink.Light,a,Dry);
            Brush(p-d*l*1.32f,p+n*l*.46f,p+d*l,.42f,feathers?Gold:ink.Edge,a);
            if(feathers&&!small){
                for(int j=-1;j<=1;j++){
                    V root=p+(d*(j*.35f-.21f)+n*.22f)*l;
                    Brush(root,root+d*.33f*l,root+(d*.58f-n*.39f)*l,.46f,ink.Light,a);
                }
            }
        }
    }
    void Arrow(float a,bool fire){
        V d=Unit(end),n=Across(d);
        V tail=Tail(47),mid=tail.Lerp(head,.5f);
        if(!fire&&a>0){
            Stroke(tail,mid,head,2.34f,ink.Body,.7f*a,Smoke,.36f);
            Stroke(tail,mid,head,.81f,ink.Light,.96f*a,Dry,.46f);
        }
        float f=1-Ramp(after,0,.23f);
        if(f<=0)return;
        // Match the nocked shaft at practice scale. The enlarged field
        // silhouette would put the fletching across the archer's face here.
        V back=head-d*Min(HasSockets?9:16,end.X*.76f);
        Line(back,head,1.02f,ink.Shade,f);
        Line(back,head,.46f,fire?Gold:ink.Edge,f);
        Shard(head-d*1.59f,d,1.78f,.93f,ink.Shade,f);
        Shard(head-d*1.06f,d,1.24f,.61f,Pearl,f);
        for(int i=-1;i<=1;i+=2){
            var pin=back+n*i;
            Stroke(pin-d,pin+d*2,back+d*4,.97f,fire?Gold:ink.Light,f,Dry);
        }
        Glint(head,d,fire?4.2f:2.72f,ink.Light,a);
    }
}
