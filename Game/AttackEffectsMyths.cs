using Godot;
using static System.MathF;
using V=Godot.Vector2;

namespace WenXian.Game;

internal sealed partial class AttackEffects {
    void Legend(){
        float a=travel,w=.58f+.42f*reach;
        V tail=Tail(66),mid=tail.Lerp(head,.5f),d=Unit(head-tail),n=Across(d);
        switch(style){
            case 6: // 青鸾 · long pinions shed gold-edged feathers into the wind
                Gale(w,a,true);
                Stroke(tail-new V(0,5),mid+new V(12,11*w),head-new V(3,9),1.23f,Gold,a,Dry);
                break;
            case 7: // 玄武 · breaking wave and the darker current below it
                V baseWave=tail+new V(0,3*w);
                V lip=head-new V(2,6*w);
                V turn=lip-new V(8,3)*w;
                Stroke(baseWave,mid+new V(7,15*w),lip,11*w,ink.Shade,.9f*a,Smoke,.42f);
                Cut(baseWave,mid+new V(9,15*w),lip,4.4f*w,a,-1);
                Stroke(tail,mid+new V(8,20*w),head+new V(-3,2),.73f,Gold,a,Silk);
                V river=mid+new V(-10,5*w);
                Stroke(river,turn+new V(1,5)*w,lip,9*w,ink.Body,a,Smoke,.38f);
                Cut(river,turn+new V(2,-1)*w,lip,4.4f*w,a);
                Stroke(turn,lip+new V(6,-3)*w,lip+new V(2,6)*w,2.7f*w,ink.Light,a,Dry);
                Brush(turn,lip+new V(6,-4)*w,lip+new V(1,5)*w,.94f,ink.Edge,a);
                for(int i=0;i<(small?9:38);i++){
                    float t=R(18*i),height=R(14+i)*5,drift=Sin(beat*1.67f+i);
                    V p=turn.Lerp(lip,t)+new V(5-12*R(i+83)+2*drift,1-height+drift)*w;
                    Stamp(p,Dir(-2.27f+drift),.79f*R(i)+.16f,.31f,ink.Edge,.84f*a,Fleck);
                    if(i%3==0)Stamp(p+V.Down,Dir(-.4f),3,1.31f,ink.Light,.85f*a,Dust);
                }
                break;
            case 8: // 金乌 · the arrow heats the air, tongues of flame lift out of the wake
                Stamp(mid,d,head.DistanceTo(tail)*.71f,16*w,ink.Body,.71f*a,Haze);
                Stroke(tail,mid,head,9*w,ink.Shade,.89f*a,Smoke,.48f);
                Stroke(tail,mid,head,7*w,ink.Body,a,Dry,.59f);
                for(int i=0;i<(small?6:18);i++){
                    float t=R(72+i*11);
                    float f=Sin(t*PI);
                    var pin=tail.Lerp(head,t);
                    var root=pin+n*(R(i)*3-1);
                    float sway=Sin(beat*1.82f+i*4);
                    var ember=pin-(d*(6+R(i+6)*11)+n*(2+R(i+13)*11+sway*2))*w*f;
                    var guide=pin-new V(5,R(i+31)*6-1);
                    Stroke(ember,guide,root,3.34f*w,ink.Body,a,Smoke,.6f);
                    Stroke(ember,guide,root,1.52f*w,i%3==0?ink.Edge:ink.Light,a,Dry,.4f);
                }
                Stroke(tail,mid,head,3.76f*w,Gold,a,Dry,.6f);
                Brush(tail,mid,head,1.38f*w,ink.Edge,a);
                Glow(head-d*3,new(13*w,11*w),Gold,.84f*a);
                Arrow(a,true);
                break;
            case 2: // 应龙 · the spine of the thrust twists through fine rain
                V roll=mid-n*2*w;
                Stroke(tail,mid,head,8.41f*w,ink.Body,.69f*a,Smoke);
                Cut(tail,tail.Lerp(mid,.5f)+n*10*w,roll,2.73f*w,a);
                Cut(roll,mid.Lerp(head,.5f)-n*11*w,head,2.26f*w,a);
                Stroke(tail,mid,head,1.71f*w,ink.Edge,a,Silk);
                Lightning(tail,head,w,a);
                Rain(tail,head,a);
                Glint(head,d,5*w,ink.Light,a);
                break;
            case 4: // 太一 · a hot fault bordered by ink and thrown rock
                V top=Tail(27)-new V(1,18)*w;
                V centre=head-new V(7,6)*w;
                V foot=new V(head.X+2,HasSockets?Mathf.Lerp(head.Y+9,end.Y+17,Out(flight)):head.Y+9*w);
                Stroke(tail,centre-V.Right*9,foot,12*w,ink.Body,a*.84f,Smoke,.2f);
                if(HasSockets)Fault(new V(Tail(57).X,end.Y+17),foot,w,a);
                Stroke(top,centre,foot,13*w,ink.Shade,a,Smoke,.2f);
                Stroke(top,centre,foot,7.4f*w,Soot,a,Dry,.35f);
                Cut(top,centre-new V(-4,3)*w,foot,4.54f*w,a);
                Stroke(top,centre-new V(6,-7),foot,1.82f,Gold,a,Dry);
                Brush(top,centre-new V(-11,5),foot,.85f,Gold,a);
                Flicks(top,centre,foot,1,a);
                for(int i=0;i<(small?5:20);i++){
                    float t=R(i+45);
                    V p=top.Lerp(centre,t).Lerp(centre.Lerp(foot,t),t)+new V(-22*R(i),10*R(i+9));
                    V side=Dir(beat*.84f+i);
                    float r=.23f+.58f*R(i+137);
                    Stamp(p,side,r*1.56f,r*.74f,ink.Shade,.84f*a,Fleck);
                    if(i%2==0)Spark(p-V.Down*1.5f,Dir(-2.67f),r*2.6f,r*.59f,Gold,a);
                }
                break;
        }
    }
    void Fault(V crack,V foot,float w,float a){
        Stroke(crack,crack.Lerp(foot,.48f)+V.Down*2,foot,6*w,Soot,a*.84f,Smoke,.41f);
        Stroke(crack,crack.Lerp(foot,.32f)+V.Down*2,foot,1.8f*w,Gold,a,Dry,.23f);
        Glow(foot,new(10,5),Gold,a);
        for(int i=0;i<(small?3:10);i++){
            V root=foot.Lerp(crack,R(i+11));
            V spark=root-new V(8*R(17+i),1+R(2*i)*6);
            Stroke(root,root.Lerp(spark,.8f)-V.Down*2,spark,1.47f,ink.Body,a,Smoke);
            Spark(spark,Unit(spark-root),R(i)+.9f,.34f,Gold,a);
        }
    }
    void Rain(V p,V q,float a){
        for(int i=0;i<(small?7:26);i++){
            float t=(beat*.37f+R(i))%1;
            V pt=p.Lerp(q,R(i+7))+new V(7-t*12,-17+t*32);
            Spark(pt,Dir(1.98f),1+2*R(i+79),.18f,ink.Light,a*Sin(t*PI));
        }
    }
    void Lightning(V p,V q,float w,float a){
        V point=p,side=Across(Unit(q-p));
        for(int i=1;i<=24;i++){
            float t=(i+(i==24?0:.84f*(R(19+i)-.5f)))/24f;
            float height=5*Sin(t*Tau+.5f)+(R(i+11)-.5f)*3+Sin(beat*3+i);
            V next=p.Lerp(q,t)+side*height*w*Sin(t*PI);
            Line(point,next,.54f,ink.Light,.57f*a);
            Line(point,next,.18f,ink.Edge,a);
            if(i is 7 or 16 or 20){
                V fork=next;
                for(int k=1;k<5;k++){
                    V twig=fork+new V(-1.6f+1.7f*R(i*k),-2.3f+2.7f*R(i+k))*(i==7?-1:1);
                    Line(fork,twig,.22f,ink.Edge,a*(1-.17f*k));
                    fork=twig;
                }
            }
            point=next;
        }
    }
    void Echo(float q,float a){
        switch(style){
            case 6:
                for(int i=0;i<7;i++){
                    var d=Dir((i-3)*.71f-.26f);
                    V p=end+d*(4+q*(7+R(i)*8))+new V(0,q*q*6);
                    V tip=p+d*3;
                    var c=p+Across(d)*(2+q*3);
                    Stroke(p-d*4,c,tip,1.88f,ink.Body,a,Dry);
                    Brush(p-d*4,c,tip,.48f,Gold,a);
                }
                break;
            case 7:
                Stroke(end+new V(-13,12),end+new V(3,15),end+new V(7,-6-q*8),4,ink.Body,a,Smoke);
                Stroke(end+new V(-14,7),end+new V(7,13),end+new V(8,-5-q*12),1.64f,ink.Edge,a,Dry);
                break;
            case 8:
                for(int i=0;i<10;i++){
                    var p=end+new V(R(i)*13-7,5-q*9);
                    V c=p+new V(3,-6);
                    V point=p+new V(-3,-6-q*R(i+8)*9);
                    Stroke(p,c,point,2.3f,ink.Body,a,Smoke);
                    Stroke(p,c,point,1.12f,Gold,a,Dry);
                }
                break;
            case 2:
                Rain(end-V.Right*16,end+V.Right*12,a);
                Lightning(end+new V(6,-18),end,1,a);
                break;
            case 4:
                V low=end+new V(5,18);
                if(!HasSockets)Fault(low-new V(18,0),low,1,a);
                Stroke(end-new V(5,22),end,low,3.6f,ink.Shade,a,Dry);
                Brush(end-new V(5,22),end,low,1.03f,Gold,a);
                break;
        }
    }
}
