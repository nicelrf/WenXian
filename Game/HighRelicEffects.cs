using Godot;
using WenXian.Sim;
using static WenXian.Sim.Design;
using static System.MathF;
using V=Godot.Vector2;
namespace WenXian.Game;

// All motion uses the sampled combat clock. Particles are indexed noise,
// never a new simulation random draw, even if one frame is drawn twice.
internal sealed partial class AttackEffects {
    static readonly Color Azure=new("52eeff"),Viridian=new("27d5af"),Jasper=new("125668"),
        Lilac=new("ccafff"),Violet=new("6d49bb"),Sun=new("ffc144"),Ember=new("ff682a"),Rose=new("ff7583"),
        Tide=new("118fca"),Cinnabar=new("ef352c"),MistJade=new("a6ffe3"),Indigo=new("252652");
    static Color Gem(Design d)=>d switch{
        Gleam or VerdictBrush=>Rose,SunPin or SandPouch=>Sun,ThunderFlags or StarVeil=>Lilac,
        Scales or Summit or TwinFish=>Viridian,_=>Azure
    };
    // A translucent, tapering edge with a coloured belly and a thin lit lip.
    // Fade the outer skirt into the background without hard dark silhouettes.
    void SilkEdge(V p,V b,V q,float w,Color c,Color edge,float a){
        if(a<.01f)return;
        Brush(p,b,q,w*1.66f,c,.31f*a);
        Brush(p,b,q,w,c,.82f*a);
        Brush(p,b,q,w*.26f,edge,a);
    }
    void Firefly(V p,float w,Color hue,float a){
        Glow(p,new(w*3.1f,w*3.1f),hue,.6f*a);
        Shard(p,V.Up,w*1.38f,w*.42f,Pearl,a);
        Shard(p,V.Right,w*.93f,w*.25f,hue,a);
    }
    void Whorl(V p,float rx,float ry,float start,float arc,float w,Color c,Color lit,float a){
        int n=small?10:25;
        for(int i=0;i<=n;i++){
            float t=i/(float)n,m=Sin(t*PI),f=start+t*arc;
            V d=Dir(f),v=p+d*new V(rx,ry);
            float alpha=Max(0,m)*a;
            int k=Point(v-d*w*m,c,0);
            Point(v-d*w*m*.17f,c,alpha*.76f);
            Point(v,lit,alpha);
            Point(v+d*w*m*.17f,c,alpha*.22f);
            if(i==0)continue;
            for(int j=k;j<k+3;j++){Tri(j-4,j-3,j);Tri(j,j-3,j+1);}
        }
    }
    void Spray(V p,float r,float depth,float t,int count,Color c,float a,float lift=0){
        for(int i=0;i<(small?count/2:count);i++){
            float k=(R(7+i)+t)%1,alpha=Sin(k*PI)*a;
            V u=Dir(2.4f*i+.19f*t);
            V q=p+new V(r,depth)*u*(.28f+.72f*k)-V.Down*lift*k;
            float w=.52f+1.44f*R(i+77);
            if(i%5==0)Firefly(q,w,c,alpha);
            else Spark(q,lift==0?u:Unit(u+V.Up*1.2f),1.85f*w,.51f*w,c,alpha);
        }
    }
    static float BoltSpan(Design d)=>d switch{WindNail=>26,Gleam=>31,VerdictBrush=>42,_=>54};
    void BoltBody(Design d,V at,V u,float t,float span,float a){
        float yaw=.35f*Sin(t*Tau),tilt=.21f*Cos(t*Tau);
        float roll=d==Gleam?-.38f+Sin(4*t)*.37f:u.Angle();
        if(d==VerdictBrush)roll-=.22f*Sin(t*PI);
        Sculpt(d,at,span,roll,yaw,d==WindNail?1.12f*Sin(t*Tau):tilt,t*9,a);
    }
    internal void HighBolt(Design kind,V from,V to,float z,float phase){
        MapPass(to,z,Gem(kind));
        V d=Unit(to-from),n=Across(d);
        float l=Min((to-from).Length()/z,kind==SunPin?122:82);
        float span=BoltSpan(kind)*(.6f+.4f*Ramp(l,5,53));
        V p=-d*Min(l*.42f,span*(kind==Gleam?.21f:.42f));
        float pulse=Sin(phase*PI);
        V tail=-d*l;
        if(kind==WindNail){
            SilkEdge(tail,tail*.51f,V.Zero,2.2f,Tide,Azure,.85f);
            for(int s=-1;s<=1;s+=2)
                Brush(tail*.72f,tail*.56f+n*s*8*pulse,p,1.2f,Azure,.94f);
            Spray(p,12,7,phase,9,Azure,.85f);
        }else if(kind==Gleam){
            SilkEdge(tail,tail*.59f,p,3.9f,Rose,Pearl,.98f);
            for(int i=-1;i<=1;i+=2){
                SilkEdge(tail+n*i*11*pulse,tail*.6f+n*6*i,p,1.4f,Ember,Gold,.88f);
                Whorl(p,19,17,i*PI*.5f+phase*3,2.77f,4,Rose,Gold,.88f);
            }
            for(int j=0;j<13;j++){
                float k=(R(j)+phase)%1;
                V at=tail*k+n*(Sin(6*k+j*14)*(5+12*k));
                Shard(at,Dir(k*5+j),4.4f,1.66f,j%2==0?Rose:Gold,.84f*Sin(k*PI));
            }
        }else if(kind==VerdictBrush){
            Stroke(tail,tail*.63f+n*12*pulse,V.Zero,6.1f,Soot,.8f,Dry);
            SilkEdge(tail,tail*.52f-n*12*pulse,V.Zero,3.1f,Cinnabar,Gold,.95f);
            for(int i=0;i<19;i++){
                float k=(phase+R(i))%1;
                V at=tail*k+n*((R(i*21)-.5f)*31);
                Stamp(at,d,2.8f*R(22+i)+.4f,1.53f,i%3==0?Cinnabar:Soot,.87f*Sin(k*PI),Fleck);
            }
        }else{
            // Six pinions stream back from the phoenix, with a sun behind its breast.
            V hub=p-d*6;
            float trail=Ramp(l,8,52);
            Glow(hub,new(43,40),Ember,.86f);
            Disc(hub,new(12,12),Sun,.8f);
            for(int s=-1;s<=1;s+=2){
                for(int j=0;j<3;j++){
                    float bend=Sin(phase*6+j*.4f);
                    V end=tail*(1-.13f*j)+n*s*(6+11*j+9*bend)*pulse;
                    V b=tail*.48f+n*s*(15+j*12+9*Cos(phase*6+j*.7f))*trail;
                    Stroke(end,b,hub,8-j*.61f,j==2?Sun:Ember,.48f*trail,Smoke);
                    SilkEdge(end,b,hub,5.5f-j*.71f,j==2?Sun:Ember,j==0?Pearl:Gold,.99f*trail);
                }
                Whorl(hub,21,21,phase*Tau+s*PI*.5f,2.83f,4.5f,Ember,Gold,1);
            }
            for(int j=0;j<28;j++){
                float k=(R(j*17)+phase)%1;
                V at=tail*k+n*(Sin(9*k+j*14)*(12+17*k));
                Spark(at,d,3+R(j)*7,.73f,Sun,Sin(k*PI)*trail);
            }
        }
        Glint(V.Zero,d,kind==WindNail?5:9,Gem(kind),.94f);
        BoltBody(kind,p,d,phase,span,1);
    }
    internal void HighWind(Design kind,V from,V aim,float z,float radius,float t){
        var hue=Gem(kind);
        bool ground=kind is Summit or TideDrum or ThunderFlags or SandPouch;
        MapPass(ground?aim:from,z,hue);
        t=Sat(t);
        if(ground){GroundRelic(kind,Max(2,radius/z),t,0);return;}
        V d=Unit(aim-from);
        float span=BoltSpan(kind)*(.48f+.46f*Out(t));
        V at=d*(11+span*.37f)+V.Up*(7*Sin(PI*t));
        float a=.34f+.66f*Out(t),r=span*.57f;
        Glow(at,new(r*1.8f,r*1.8f),hue,.58f*a);
        for(int i=0;i<(kind==SunPin?4:2);i++)
            Whorl(at,r+i*1.5f,r*.66f,3*t+PI*i,2.5f,3,hue,Pearl,a);
        Spray(at,r+8,r,1-t,kind==SunPin?24:12,hue,a);
        BoltBody(kind,at,d.Rotated(-.63f*(1-t)),t,span,a);
    }
    internal void HighBurst(Design kind,V at,float z,float radius,float age,bool specialHit=false,int ray=0){
        MapPass(at,z,Gem(kind));
        age=Sat(age);
        float a=1-Ease(age);
        if(!specialHit&&kind is Summit or TideDrum or SandPouch or ThunderFlags){
            GroundRelic(kind,Max(2,radius/z),1,age);return;
        }
        if(kind==ThunderFlags){ForkedBolt(age,a,ray);return;}
        if(kind==VerdictBrush){
            for(int i=0;i<2;i++){
                V u=Dir(i==0?-1.08f:.52f);
                V start=-u*(i==0?24:11),q=u*(i==0?28:13);
                Stroke(start,V.Zero,q,7,Soot,a,Dry);
                SilkEdge(start,V.Zero,q,3.4f,Cinnabar,Gold,a);
            }
            for(int i=0;i<22;i++){
                V u=Dir(2.4f*i);
                Stamp(u*Out(age)*(9+24*R(i)),u,1+R(i+8)*4,1.4f,i%3==1?Cinnabar:Soot,a,Fleck);
            }
        }else if(kind==Gleam){
            for(int i=0;i<(specialHit?12:6);i++){
                V u=Dir(i*PI/3+age*.44f+(i>=6?.52f:0));
                V b=Across(u);
                float h=(i<6?23:32)*(.55f+.45f*Out(age));
                SilkEdge(u*4,b*12+u*h*.8f,u*h,3,Rose,i<6?Pearl:Gold,a);
                Brush(u*h,b*2+u*h*.48f,u*2,1.5f,Gold,a);
            }
            if(specialHit)Glint(V.Zero,V.Right,25,Rose,a);
        }else if(kind==SunPin){
            float r=13+17*Out(age);
            Glow(V.Zero,new(48,48),Ember,.85f*a);
            Disc(V.Zero,new(r*.59f,r*.59f),Sun,.67f*a);
            for(int i=0;i<9;i++){
                V u=Dir(i*Tau/9+age);
                SilkEdge(u*4,u*r*.9f,u*r+Across(u)*18,4.8f,Ember,Gold,a);
                Whorl(V.Zero,r,r,i*Tau/9+age,.87f,4,Sun,Pearl,a);
            }
        }else Brush(new(-12,6),V.Zero,new(14,-7),2.1f,Azure,a);
        int rank=Formula.All[(int)kind].Law!.Rank;
        Spray(V.Zero,10+7*rank,10+7*rank,age,8+6*rank,Gem(kind),a);
        Glint(V.Zero,Dir(.43f),10,Pearl,a);
    }

    void GroundRelic(Design d,float r,float t,float age){
        float a=(.28f+.72f*Out(t))*(1-Ease(age));
        float clock=t+age*.67f;
        V oval=new(r,.6f*r);
        var tint=Gem(d);
        Disc(V.Zero,oval,d==ThunderFlags?Indigo:d==TideDrum?Tide:tint,.15f*a);
        Glow(V.Zero,oval*1.56f,tint,.38f*a);
        // The perimeter stays on the recorded footprint throughout the cast.
        Arc(V.Zero,r,.6f*r,0,Tau,.72f,tint,a*.78f);
        for(int i=0;i<3;i++)
            Whorl(V.Zero,r,r*.6f,i*Tau/3+clock*2,2.14f,3,tint,Pearl,a);
        float show=Sat(.28f+Out(t))*(1-Ramp(age,.18f,.84f));
        if(d==SandPouch){
            V origin=V.Up*(28+7*Sin(t*PI)-age*9);
            for(int i=-1;i<=1;i+=2){
                V land=new(i*r*.7f,0);
                Stroke(origin,new(i*r,-22),land,3.5f,Sand,a*.7f,Smoke);
                Brush(origin,new(i*r,-20),land,1.23f,Sun,a);
            }
            for(int i=0;i<(small?18:38);i++){
                float k=(clock*1.8f+R(331+i))%1;
                V u=Dir(i*2.4f+clock*.67f);
                V p=origin.Lerp(u*oval*(.62f+.38f*R(3+i)),k)+new V(Sign(u.X)*Sin(PI*k)*r*.41f,-Sin(PI*k)*5);
                Shard(p,u,.7f+R(48+i)*1.47f,.87f,i%3==0?Gold:Sun,a*Sin(k*PI));
            }
            Spray(V.Zero,r,r*.6f,clock,22,Gold,a);
            Sculpt(d,origin,27*(.8f+.2f*t),.28f*Sin(7*t),.42f*Cos(6*t),.15f,clock*9,show);
        }else if(d==TideDrum){
            float hit=age>0?1-Ramp(age,0,.46f):0;
            V drum=V.Up*(51+3*Sin(PI*t)-3*hit);
            for(int i=0;i<2;i++){
                float k=(clock*1.47f+.5f*i)%1,rr=r*(.16f+.82f*k);
                Whorl(V.Zero,rr,rr*.6f,clock*3+i*PI,5.88f,5,Tide,Azure,a*Sin(PI*k));
            }
            for(int i=0;i<7;i++){
                float f=clock*1.4f+i*Tau/7;
                float x=Sin(f*3+5*clock);
                V p=Dir(f)*oval*(.73f+hit*.12f+.06f*x);
                Breaker(p,Sign(Cos(f+.75f)),Min(18,r*.43f)*(.74f+.26f*x+.3f*hit),clock+i,a);
            }
            for(int s=-1;s<=1;s+=2){
                V foot=new(s*r*.61f,-r*.23f);
                SilkEdge(foot,new(s*r*.76f,-38),drum,3.1f,Tide,Azure,.76f*a);
                Firefly(drum+new V(s*12,-8),2.3f,Gold,a);
            }
            Spray(V.Zero,r,r*.5f,clock,36,Azure,a,12);
            Glow(drum,new(33,23),Azure,.61f*a);
            Sculpt(d,drum,38+hit*4,-.17f+.14f*hit,-.53f+.18f*Sin(clock*6),.09f+hit*.23f,clock*8,show);
        }else if(d==Summit){
            float slam=Ramp(t,.62f,1);
            float inner=r*12/28;
            Whorl(V.Zero,inner,inner*.6f,clock*4,5.99f,3,Sun,Gold,a);
            V seal=V.Up*(66-38*slam+3*Out(age));
            // Square red impression in perspective, surrounded by green ridges.
            for(int i=0;i<4;i++){
                V u=Dir(i*PI*.5f+.33f),v=Across(u);
                V left=u*oval*.74f,right=v*oval*.74f;
                Line(left,right,1.42f,Cinnabar,slam*a);
                Line(left*.85f,right*.85f,.62f,Gold,slam*a);
                V start=left.Lerp(right,.23f);
                Line(start,start*.73f,1,Gold,slam*a);
                Line(start*.73f,left.Lerp(right,.54f)*.73f,1,Gold,slam*a);
            }
            for(int i=0;i<9;i++){
                float k=i/8f;
                V low=new(r*(k*2-1)*.93f,-r*.45f*Sin(k*PI));
                float h=(11+22*R(i+51))*t*(1-age);
                V peak=low+new V(4*Sin(i),-h);
                Stroke(low+V.Left*7,peak,peak,7,Jasper,a,Smoke);
                SilkEdge(low+V.Left*8,low+new V(3,-h*.52f),peak,3.8f,Jasper,Viridian,a);
                Brush(peak,low+new V(4,-h*.4f),low+V.Right*8,1.84f,MistJade,a);
                Stamp(low,V.Right,12,6,MistJade,.62f*a,Dust);
            }
            for(int i=-1;i<=1;i+=2)
                Stroke(seal+new V(i*10,2),seal+new V(i*20,21),new V(i*r*.8f,0),5.2f,Viridian,a*.56f,Smoke);
            Spray(V.Zero,r,r*.5f,clock,32,Gold,a,17);
            Glow(seal,new(29,29),Viridian,.76f*a);
            Sculpt(d,seal,42+6*slam,0,-.54f+1.53f*(1-slam),.28f,clock,show*(1-.3f*slam));
        }else if(d==ThunderFlags){
            for(int i=0;i<8;i++){
                // Back to front. The feet touch the rim; lightning gets separate victim data.
                int j=(6+(i+1)/2*(i%2==1?1:-1)+8)%8;
                float f=j*PI/4;
                V u=Dir(f),v=Across(u),baseAt=u*oval;
                float raised=Ramp(t,0,.47f),h=16+14*raised;
                V tip=baseAt+new V(u.X*3,-h*.77f);
                V core=baseAt+new V(5.6f,-h*.379f);
                float start=f+clock*1.8f;
                Whorl(V.Zero,r*.72f,r*.43f,start,.72f,2.1f,Violet,Lilac,a);
                for(int b=-1;b<=1;b++){
                    V pt=u*oval*(.56f+.047f*b);
                    Line(pt-v*new V(2.1f,1.26f),pt+v*new V(2.1f,1.26f),.73f,Gold,a*.8f);
                }
                Glow(tip,new(10,12),Violet,a);
                Firefly(tip,1.52f,Lilac,a);
                if(i<5){
                    V high=V.Up*(48+6*Sin(f*2+clock*4));
                    Brush(tip,tip.Lerp(high,.61f)+V.Up*4,high,.81f,Lilac,a*.71f);
                }
                Sculpt(d,core,h,u.X*.14f,.33f*u.X,.1f,clock*13+j*.58f,show);
            }
            Glow(V.Up*50,new(24,14),Violet,a*.71f);
            Spray(V.Zero,r,r*.5f,clock,28,Lilac,a,37);
        }
    }
    // Each breaker has a deep wall, a turning crest and a thinning trail of foam.
    void Breaker(V foot,float sign,float h,float t,float a){
        V side=new(sign*h,0),up=V.Up*h;
        V tip=foot+up+side*.21f,hook=tip+side*.31f-up*.27f;
        V b=foot-side*.69f+up*.98f;
        Stroke(foot-side*.76f,b,tip,.62f*h,Tide,.95f*a,Smoke);
        Stroke(foot-side*.57f,b+side*.24f,tip,.45f*h,Azure,.66f*a,Dry);
        SilkEdge(foot-side*.78f,foot+up*.22f-side*.66f,tip,h*.31f,Tide,Azure,a);
        Brush(foot-side*.78f,b,tip,.135f*h,Azure,a);
        SilkEdge(tip-side*.46f+V.Down*h*.21f,tip+side*.44f+V.Up*1.9f,hook,.14f*h,Azure,Pearl,a);
        Brush(foot-side*.13f,tip-side*.09f,hook,.114f*h,Pearl,.82f*a);
        for(int j=0;j<(small?4:11);j++){
            float k=(R(j+23)+t*1.71f)%1;
            V p=tip+side*((R(j)-.48f)*.92f+.39f*k)+up*(.5f*Sin(PI*k)-k*k*.36f);
            Stamp(p,Unit(side+up),2.15f,1.34f,Pearl,a*Sin(k*PI),Fleck);
            Stamp(p,Unit(side+up),4,3,Azure,.31f*a*Sin(k*PI),Dust);
            Stamp(foot+side*(k-.54f),V.Right,3.6f,1.4f,Azure,.74f*a,Dust);
        }
    }
    void ForkedBolt(float age,float a,int seed){
        V p=new((R(seed+8)-.5f)*28,-72),root=p;
        Glow(root,new(29,17),Violet,.67f*a);
        for(int i=1;i<=11;i++){
            float k=i/11f;
            V q=root*(1-k)+V.Right*((R(i+seed*9)-.5f)*17*Sin(k*PI));
            V b=p.Lerp(q,.45f)+V.Right*Sin(i*16)*1.5f;
            Stamp(p,Unit(q-p),11,7,Violet,.64f*a,Haze);
            float width=1.22f-.38f*k;
            V mid=p.Lerp(q,.45f)+Across(Unit(q-p))*(R(seed+i*21)-.5f)*4;
            Line(p,mid,3.3f*width,Violet,.55f*a);
            Line(mid,q,3*width,Violet,.55f*a);
            Line(p,mid,1.8f*width,Lilac,a);
            Line(mid,q,1.7f*width,Lilac,a);
            Line(p,mid,.88f*width,Pearl,a);
            Line(mid,q,.75f*width,Pearl,a);
            if(i%3==1){
                V fork=p+new V((i%2==0?-1:1)*(8+3*Sin(seed+i)),9);
                Brush(p,b,fork,1,Lilac,a);
                V split=fork+new V(-2,4);
                Line(fork,split,.56f,Lilac,a);
                Brush(split,fork+new V(3,6),fork+new V(-5,13),.83f,Pearl,.76f*a);
            }
            p=q;
        }
        Spray(V.Zero,14,10,age,17,Lilac,a,9);
        Glint(V.Zero,V.Right,12,Lilac,a);
    }

    internal void HighWard(Design kind,V chest,float z,float t){
        MapPass(chest,z,Gem(kind));
        WardShape(kind,V.Zero,Sat(t),kind==StarVeil?Sat((1-t)*6):1-Ramp(t,.32f,1));
    }
    void WardShape(Design kind,V p,float t,float a){
        if(a<.015f)return;
        float open=Ramp(t,0,.19f);
        if(kind==TwinFish){
            for(int i=0;i<2;i++){
                float b=t*Tau+i*PI;
                Color c=i==0?Azure:Gold;
                Whorl(p,18,16,b,2.94f,5,c,Pearl,a);
                Firefly(p+Dir(b+2.63f)*new V(18,16),1.89f,c,a);
            }
            Glow(p,new(26,23),Viridian,.47f*a);
            Sculpt(kind,p,25+5*open,.42f*Cos(t*6),.36f*Sin(7*t),.2f,t*9,a*.94f);
        }else if(kind==Scales){
            for(int s=-1;s<=1;s+=2){
                V low=p+V.Down*21;
                SilkEdge(p+new V(s*22,-13),p+new V(s*22,12),low,4.3f,Jasper,Gold,a);
                for(int i=0;i<4;i++){
                    V q=p+new V(s*(21-i*1.4f),-11+i*6);
                    Brush(q+new V(s*7,-9),p.Lerp(q,.7f),q+new V(-s*3,7),2.34f,Viridian,a);
                    Firefly(q,1.4f,Gold,a);
                }
            }
            Glow(p,new(36,30),Azure,.45f*a);
            Sculpt(kind,p,42+open*6,0,.46f*Cos(7*t),.07f,t*4,a);
            Glint(p+V.Down*20,V.Up,5,Gold,a);
        }else if(kind==Cicada){
            V at=p+V.Up*(3+13*Out(t));
            Glow(at,new(31,31),Viridian,.71f*a);
            for(int s=-1;s<=1;s+=2){
                V q=at+new V(s*(36+8*t),-14-11*t);
                SilkEdge(p+new V(0,16),p+new V(s*32,13),q,6,Viridian,Azure,a);
                Brush(p,new V(q.X,p.Y-13),q,2.6f,MistJade,a);
                for(int i=0;i<6;i++){
                    V end=at+new V(s*(35-i*2),-15+i*6);
                    Brush(at,at+new V(s*17,-4+i),end,.72f,Gold,a);
                }
                Spray(q,12,17,t,13,MistJade,a,12);
            }
            Sculpt(kind,at,66+open*8,-.1f,.1f,-.12f,t*12+2,a);
        }else if(kind==StarVeil){
            V hub=p+V.Up*(24+2*Sin(t*Tau)),ground=p+V.Down*17;
            Glow(hub,new(46,33),Violet,.51f*a);
            for(int s=-1;s<=1;s+=2){
                SilkEdge(hub,hub+new V(36*s,6),ground+new V(24*s,0),4.44f,Violet,Lilac,.64f*a);
                for(int i=0;i<3;i++){
                    V low=ground+new V(s*(20+i*3),i*2-6);
                    V high=hub+new V(s*(17+i*4),1);
                    Brush(high,low.Lerp(high,.5f)+new V(s*4,0),low,1.2f,Lilac,.63f*a);
                    Firefly(high.Lerp(low,(t*3+i*.32f)%1),1.71f,Gold,a);
                }
                Whorl(ground,28,11,t*6+s*PI*.5f,3.16f,4,Violet,Gold,a);
                Whorl(ground,22,8,-t*6+s*PI*.5f,3.4f,3,Lilac,Pearl,.79f*a);
            }
            for(int i=0;i<10;i++){
                float angle=t*3+i*Tau/10;
                V node=ground+Dir(angle)*new V(27,10);
                Firefly(node,1.27f,i%2==1?Lilac:Azure,a);
            }
            Spray(ground,29,11,t*2,22,Lilac,a,43);
            Sculpt(kind,hub,65+open*4,0,t*2.7f,.26f,t*11,a);
        }
    }
}

