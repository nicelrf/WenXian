using Godot;
using WenXian.Sim;
using static System.MathF;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // All movement is sampled from the simulation clock. Effects do not advance it.
    static V TurnSecret(float a)=>new(Cos(a),Sin(a));
    void SecretStroke(V a,V b,float width,Color c,float tail=1){
        var n=(b-a).Orthogonal().Normalized()*width*.5f;
        batch.SolidQuad(a+n,a-n,b-n*tail,b+n*tail,c);
    }
    void SecretArc(V at,float radius,float height,float start,float span,float width,Color c,int count=28){
        V Point(float a)=>at+TurnSecret(a)*new V(radius,height);
        var prior=Point(start);
        for(int i=1;i<=count;i++){
            var next=Point(start+span*i/count);
            SecretStroke(prior,next,width,c);prior=next;
        }
    }
    void SecretPetals(Actor p,V at,float z,float now){
        float phase=now*.069f+(p.Id%2)*PI;
        if(p.Family is {Mate:>0} family&&family.Mate>p.Id&&world.Get(family.Mate) is {} mate){
            var pos=world.MotionAt(mate,Math.Min(carry,1));
            V end=socialFeet.GetValueOrDefault(mate.Id,Screen(pos.X,pos.Y));
            if(end.DistanceTo(at)<z*165)for(int side=-1;side<=1;side+=2){
                V mid=(at+end)*.5f-V.Down*(17+side*13*Cos(phase))*z;
                V from=at-V.Down*9*z,to=end-V.Down*9*z;
                SecretRibbon(from,mid,to,5*z,new Color("ad65ff75"));
                SecretRibbon(from,mid,to,.85f*z,new Color("ffcfedca"));
                float t=(.044f*now)%1;
                V pearl=SecretCurve(from,mid,to,side==1?t:1-t);
                SecretFlash(pearl,z*3,TurnSecret(phase),new Color("fffee8"));
            }
        }
        for(int i=0;i<10;i++){
            float theta=i*2.4f+phase;
            var off=new V(Cos(theta)*17,-9+Sin(theta)*6-5*Cos(theta*3));
            batch.Draw(art.Glow,at+off*z,z*(1.04f+.28f*Sin(phase+i)),
                new Color(i%3==0?"ffa3f16a":"9f48f597"));
        }
        for(int k=0;k<8;k++){
            float a=k*Tau/8+phase*.44f;
            V r=TurnSecret(a)*new V(1,.41f)*z,n=TurnSecret(a+PI*.5f)*new V(1,.41f)*z;
            V tip=at+r*29;
            for(int side=-1;side<=1;side+=2)
                SecretRibbon(at+r*11,at+r*19+side*n*9,tip,z*.89f,new Color("ffd9f8d4"),9);
        }
        for(int i=0;i<27;i++){
            float a=i*2.4f+phase*1.3f,t=(now*.026f+SecretScatter(i+38))%1;
            V pos=at+new V(Cos(a)*(16+14*t),Sin(a)*8-(4+t*37))*z;
            V d=TurnSecret(.65f*a+Sin(5*t))*z*(1.2f+SecretScatter(i+9)*1.18f),n=d.Orthogonal()*(.44f+.23f*Sin(a));
            var c=new Color(i%2==0?"fff1e1":"ffb2df",Sin(t*PI));
            batch.SolidQuad(pos-d,pos+n,pos+d,pos,new Color("e469b7",c.A),c);
            batch.SolidQuad(pos-d,pos,pos+d*.91f,pos-n*.71f,c);
        }
    }
    static readonly PixelArt.Sprite PlaneUV=new(V.Zero,V.One,default,default);
    void SecretWater(Actor pilot,float z,float now){
        var motion=world.MotionAt(pilot,Math.Min(carry,1));
        V at=Screen(motion.X,motion.Y);
        V f=TurnSecret(((int)motion.Facing-2)*PI/4);
        V along=f*new V(1,.6f)*zoom,side=f.Orthogonal()*new V(1,.6f)*zoom;
        batch.Oriented(PlaneUV,at-along*44.1f,-along*70,side*64.4f,new Color(now*.055f%1,0,0),22);
        // The spray clears the crest, then falls back into the moving wake.
        for(int sign=-1;sign<=1;sign+=2){
            V outwards=side*sign;
            for(int i=0;i<54;i++){
                int id=i+sign*67;
                float t=(now*(.064f+SecretScatter(id+8)*.095f)+SecretScatter(id+353))%1;
                float s=SecretScatter(id+117);
                float lift=Sin(PI*t)*(4+s*s*12);
                float travel=11+SecretScatter(id+38)*29;
                var start=at+outwards*(5+11*SecretScatter(id+2))+along*6;
                V pos=start+outwards*(5+s*16)*t-along*travel*t+V.Up*zoom*lift;
                V drift=outwards*(5+s*16)-along*travel+V.Up*zoom*(PI*Cos(PI*t)*(4+s*s*12));
                float alpha=Sin(PI*t);
                if(i%4==0)batch.Draw(art.Glow,pos,z*(.26f+.27f*t),new Color("baffff",alpha*.76f));
                var d=drift.Normalized()*zoom*(.46f+SecretScatter(id+53)*1.13f);
                var n=d.Orthogonal()*.53f;
                batch.SolidQuad(pos-d,pos-n,pos+d,pos+n,new Color("91e4f9",alpha*.46f),new Color("f7ffff",alpha));
            }
        }
    }
    void SecretSeal(V at,float z,float now,int outcome=0,float age=0){
        bool burst=outcome!=0;
        float t=burst?Min(1,age/35):0;
        float alpha=1-Mathf.SmoothStep(.58f,1,t);
        var col=new Color(outcome switch{1=>"ffcf78",-1=>"ffa493",_=>"e3abff"},alpha);
        V mid=at+V.Up*48*z;
        batch.Draw(art.Glow,mid,z*1.5f,new Color("36064e",alpha));
        batch.Draw(art.Glow,at+V.Up*17*z,z*(burst?3:1.65f),new Color("602491",alpha*.72f));
        float angle=now*.064f;
        for(int k=0;k<3;k++){
            float a=angle+k*Tau/3;
            SecretArc(mid,z*11,z*11,a,1.77f,z*.76f,new Color("4c1255",alpha),19);
            SecretArc(mid,z*10,z*10,a,1.83f,z*.55f,col,19);
            V side=TurnSecret(a)*z;
            SecretFlash(mid+side*10,z*2.7f,side,col);
        }
        var dir=V.Up*z*7;
        batch.SolidQuad(mid+dir,mid+dir.Orthogonal()*.61f,mid-dir,mid-dir.Orthogonal()*.61f,col);
        batch.SolidQuad(mid+dir*.76f,mid+dir.Orthogonal()*.39f,mid-dir*.76f,mid-dir.Orthogonal()*.39f,new Color("4c165a",alpha));
        SecretFlash(mid,z*3,V.Up,col);
        for(int i=0;i<(burst?33:12);i++){
            float r=burst?t:(i*.46f+now*.027f)%1,a=i*2.4f+angle;
            float range=burst?(outcome==1?1-r:r)*(34+22*SecretScatter(i)):22-15*r;
            V point=at+new V(Cos(a)*range,Sin(a)*range*.55f-42*r)*z;
            V d=TurnSecret(a+PI/2)*z;
            SecretRibbon(point,point+d*11,point+d*15-V.Down*9*z,z*(burst?3.6f:2.1f),
                new Color("39134e",Sin(PI*r)*alpha),8);
            SecretStroke(point,point+d*(burst?5:2),z*.91f,new Color(col,alpha*Sin(PI*r)),0);
        }
        if(burst)SecretArc(at,(52-40*t)*z,(21-16*t)*z,angle,6.14f,z*1.25f,col,56);
    }
    internal static float SecretScatter(int i){
        uint x=(uint)i*0x9e3779b9u;x=(x^(x>>16))*0x7feb352du;
        return ((x^(x>>15))&0xffff)/65535f;
    }
    static V SecretCurve(V a,V b,V c,float t)=>a.Lerp(b,t).Lerp(b.Lerp(c,t),t);
    void SecretRibbon(V a,V b,V c,float width,Color color,int count=14){
        V left=a,right=a;
        var tint=new Color(color,0);
        for(int k=1;k<=count;k++){
            float t=k/(float)count;
            V p=SecretCurve(a,b,c,t);
            V offset=(b.Lerp(c,t)-a.Lerp(b,t)).Normalized().Orthogonal()*(width*.5f*Sin(PI*t));
            var next=new Color(color,color.A*Min(1,4*t*(1-t)*1.4f));
            batch.SolidQuad(left,right,p-offset,p+offset,tint,next);
            left=p+offset;right=p-offset;tint=next;
        }
    }
    void SecretFlash(V p,float r,V d,Color c){
        V s=d.Orthogonal();
        batch.SolidQuad(p-d*r,p+s*r*.12f,p+d*r,p-s*r*.12f,c);
        batch.SolidQuad(p-s*r*.7f,p+d*r*.095f,p+s*r*.7f,p-d*r*.095f,c);
    }
    void SecretMarsh(Manifestation a,float elapsed){
        var v=Screen(a.X,a.Y);
        float angle=(float)a.Angle;
        V Flat(V dir)=>dir*new V(zoom,zoom*.6f);
        var u=Flat(TurnSecret(angle))*Manifestation.HalfDepth;
        var w=Flat(TurnSecret(angle+PI/2))*Manifestation.HalfWidth;
        float alpha=Mathf.SmoothStep(0,7,100-elapsed)*(.53f+.47f*Mathf.SmoothStep(0,4,elapsed));
        batch.Oriented(art.Mire,v,u*1.1f,w*1.1f,new Color(Colors.White,alpha));
        for(int i=0;i<38;i++){
            var spot=v+u*(SecretScatter(i+231)-.5f)*1.93f+w*(SecretScatter(i+432)-.5f)*1.93f;
            float t=(elapsed*.029f+SecretScatter(i+86))%1;
            batch.Draw(art.Glow,spot-V.Down*zoom*6*t,zoom*(.5f+t*.71f),
                new Color(i%2==0?"c5d75f":"7ac489",alpha*Sin(PI*t)*.37f));
        }
        for(int i=0;i<62;i++){
            var p=v+u*(SecretScatter(i+921)-.5f)*1.95f+w*(SecretScatter(i+42)-.5f)*1.95f;
            float t=(elapsed*(.024f+.016f*SecretScatter(i))+SecretScatter(i+31))%1;
            float size=zoom*(1.4f+SecretScatter(i+120)*2.6f);
            if(i%3==0){
                for(int k=-1;k<=1;k++){
                    var tip=p+new V(k*size*.74f+zoom*Sin(i+elapsed*.12f),-size*(1.35f+SecretScatter(i+k))*.89f);
                    SecretStroke(p,tip,zoom*1.19f,new Color(k==0?"acc568":"557336",alpha*.94f),.06f);
                }
            }else if(t<.52f){
                float radius=size*(.2f+t*1.41f);
                V at=p-V.Down*radius*.54f;
                SecretArc(at,radius,radius*.78f,PI-.32f,2.42f,zoom*.54f,new Color("c0ce72",alpha*.88f),7);
                SecretStroke(at+V.Up*radius*.47f,at+new V(-.5f,-.3f)*radius,zoom*.77f,new Color("fff7ac",alpha*.87f));
            }else{
                float r=(t-.52f)*2;
                float radius=size*(1+2.4f*r);
                SecretArc(p,radius,radius*.41f,i,4.8f,zoom*(.83f-.56f*r),new Color("dcec88",alpha*.72f*(1-r)),13);
                V bubble=p+new V(Sin(i)*size*r,-(size*3+zoom*5)*r);
                SecretStroke(bubble,bubble+V.Up*zoom*1.6f,zoom,new Color("e2ff81",alpha*(1-r)),.55f);
            }
        }
    }
    void DivineWolf(Manifestation aura,float z,float elapsed){
        if(aura.Wolf is not {Placed:true} wolf)return;
        var at=wolf.At(world.Tick,CombatFraction);
        var start=Screen(at.X,at.Y);
        float age=(float)(CombatTime-aura.LastClaw);
        V hit=Screen(aura.ClawX,aura.ClawY)-V.Down*10*zoom;
        var (fromX,fromY)=wolf.At(world.Tick,0);
        var step=new V((float)(wolf.X-fromX),(float)(wolf.Y-fromY));
        bool moving=step.LengthSquared()>.02f;
        V direction=age is >=0 and <8?hit-start:moving?step:Screen(aura.X,aura.Y)-start;
        bool east=direction.X>=0;
        float sign=east?1:-1;
        bool howl=elapsed<3;
        float attack=age;
        float opacity=Mathf.SmoothStep(0,6,100-elapsed);
        if(elapsed<8){
            V throat=start+new V(sign*39,-75)*z;
            for(int i=0;i<19;i++){
                float t=(elapsed-SecretScatter(i+20)*2)/6;
                if(t<=0||t>=1)continue;
                var dir=TurnSecret(i*2.48f);
                var mid=throat+dir*new V(1,.53f)*zoom*(13+t*103);
                var w=dir.Orthogonal()*zoom*(9+21*t);
                SecretRibbon(mid-w,mid+dir*zoom*(9+11*t),mid+w,zoom*1.8f,
                    new Color("cbf9ff",.76f*Sin(PI*t)*(1-t)),9);
            }
        }
        var u=V.Right*sign*z*69;
        var v=V.Down*z*40;
        V center=start-v;
        batch.Draw(art.Shade,start,z*2.05f,new Color(footShadow,.47f));
        batch.Draw(art.Glow,center,z*4.1f,new Color("56dfff",opacity*.56f));
        for(int i=0;i<16;i++){
            float t=(elapsed*(.04f+SecretScatter(i)*.033f)+SecretScatter(i+84))%1;
            float y=SecretScatter(i+36)-.5f;
            var pos=center+u*(-.13f-1.07f*t)+v*(y*.94f+.21f*Sin(t*Tau+i));
            V tip=pos-u*(.34f*t+.08f)-v*(.18f+.79f*t);
            float alpha=Sin(t*PI)*opacity;
            SecretRibbon(pos,(pos+tip)*.5f+v*(.19f*Cos(i+elapsed*.11f)),tip,
                (i%3+1)*z,new Color(i%3==0?"6fdaff":"eaffff",alpha*.8f),10);
            if(i%3==0)SecretFlash(tip,2.1f*z,TurnSecret(i+t),new Color("ceffff",alpha));
        }
        int clip=howl?1:attack is >=0 and <9?2:0;
        float frame=clip==1?elapsed/3:clip==2?.5f+attack/18:elapsed*.08f%1;
        spiritMasks.Add((center,new V(81,52)*z,0));
        float turn=.24f+Mathf.Atan2(-direction.Y/ .6f,Math.Max(.01f,Math.Abs(direction.X)))*sign;
        double span=World.WolfDistance(step.X,step.Y);
        double cycle=(wolf.Travel-span*(1-CombatFraction))/112;
        Sky.Wolf(start,z*(.72f+.28f*opacity),sign,turn,clip,frame,clip==0&&moving,cycle);
        Sky.SubmitSculpt(batch,zoom,fullDetail:true);
        if(attack is >=0 and <6){
            age=attack;
            float cut=Mathf.SmoothStep(0,2.7f,age),alpha=1-Mathf.SmoothStep(2.6f,6,age);
            for(int i=-1;i<=1;i++){
                V origin=hit+new V(sign*(11+i*4),-16+i*3)*zoom;
                V tip=origin+new V(-sign*(27-i*3),29)*zoom*cut;
                V mid=(origin+tip)*.5f+new V(sign*6,4)*zoom;
                SecretRibbon(origin,mid,tip,zoom*3.6f,new Color("159dda",alpha*.61f));
                SecretRibbon(origin,mid,tip,zoom*1.16f,new Color("e9ffff",alpha));
                SecretFlash(tip,zoom*4*alpha,TurnSecret(1),new Color("ffffd7",alpha));
            }
        }
    }
    void GiantSpirit(V foot,float z,float elapsed,V? halo=null){
        float alpha=Mathf.SmoothStep(0,7,100-elapsed);
        var gold=new Color("fff1ad",alpha*.93f);
        V body=foot-V.Down*z*85;
        spiritMasks.Add((body,new V(74,127)*z,0));
        batch.Draw(art.Glow,body,z*6.4f,new Color("ffad52",alpha*.42f));
        batch.Draw(art.Shade,foot,z*2.2f,new Color("612f14",alpha*.4f));
        V head=halo??foot-V.Down*z*141;
        for(int j=0;j<3;j++){
            float radius=z*(38+j*5);
            SecretArc(head,radius,radius,0,Tau,z*(j==1?2.55f:.64f),new Color(j==1?"ffaf46":"fff2a6",alpha*(j==1?.55f:.95f)),74);
        }
        for(int j=0;j<16;j++){
            float angle=j*Tau/16+elapsed*.024f;
            var d=TurnSecret(angle)*z;
            var b=d.Orthogonal();
            V gem=head+d*48;
            batch.SolidQuad(gem-d*6,gem+b*1.7f,gem+d*(j%2==0?15:6),gem-b*1.7f,gold);
        }
        for(int k=0;k<30;k++){
            float t=(SecretScatter(k)+elapsed*(.017f+SecretScatter(k+6)*.031f))%1;
            float theta=k*2.4f+t*2.65f;
            V p=foot+new V(Cos(theta)*(48+24*t),Sin(theta)*17-t*(72+98*SecretScatter(k+9)))*z;
            float intensity=Sin(t*PI)*alpha;
            SecretStroke(p,p+V.Up*z*(2+SecretScatter(k+91)*7),z*(.6f+k%3*.33f),new Color(k%4==0?"ffaf31":"fff4bf",intensity),.08f);
        }
    }
    void BrokenEarth(Manifestation a,float age){
        if(age is <0 or >=15)return;
        V at=Screen(a.StompX,a.StompY);
        float radius=World.StompRadius*zoom;
        V Ground(float angle)=>TurnSecret(angle)*new V(radius,radius*.6f);
        float rot=(a.Start%53)*.842f+a.StompAt%11;
        batch.Oriented(PlaneUV,at,Ground(rot)*1.54f,Ground(rot+PI*.5f)*1.54f,new Color(age/15,0,0),24);
        float flash=1-Mathf.SmoothStep(0,3,age);
        batch.Draw(art.Glow,at,zoom*1.08f,new Color("ffb03c",.75f*flash));
        if(age>=9)return;
        for(int j=0;j<45;j++){
            float s=SecretScatter(j+132);
            float t=Min(1,(age+.39f)/(4+5*s));
            if(t>=1)continue;
            float theta=j*2.39996f+rot;
            var outward=Ground(theta);
            V point=at+outward*(.19f+s*.37f+Sqrt(t)*(.45f+.44f*SecretScatter(j+4)));
            float height=Sin(t*PI);
            V dust=point+V.Up*(3+10*s)*height*zoom;
            batch.Draw(art.Glow,dust,zoom*(.36f+t*.55f+s*.19f),
                new Color(j%3==0?"f9cb87":"b98346",(.26f+.3f*height)*(1-t)));
            float size=zoom*(.7f+Pow(SecretScatter(j+73),2)*3.5f);
            point+=V.Up*zoom*height*(5+25*SecretScatter(j+12));
            float alpha=1-Mathf.SmoothStep(.62f,1,t);
            V u=TurnSecret(theta+t*7)*size,v=u.Orthogonal()*(.46f+s*.52f);
            batch.SolidQuad(point-u,point-v*.92f,point+u*.87f,point+v*.62f,new Color("3a261a",alpha));
            batch.SolidQuad(point-u,point-u*.33f+v,point+u+v*.54f,point+u*.61f,
                new Color("b4946d",alpha),new Color("826448",alpha));
            if(j%2==1&&flash>.02f){
                var end=point+outward*.13f;
                SecretStroke(point,end,zoom*1.11f,new Color("ffe298",flash),.09f);
                batch.Draw(art.Glow,end,zoom*.29f,new Color("ffa11f",flash));
            }
        }
    }
    float DrawSecrets(Actor p,V foot,float size){
        float now=(float)(world.Tick%100000+Math.Min(carry,1));
        if(world.DualPractice(p))SecretPetals(p,foot,size,now);
        if(p.Teacher!=0&&world.Get(p.Teacher)?.Manuals?.Mark==p.Id)SecretSeal(foot,size,now);
        if(p.Manuals is {} soul){
            long when=Math.Max(soul.RebornAt,soul.BackfireAt);
            if(when>0&&world.Tick-when<35)SecretSeal(foot,size,now,when==soul.RebornAt?1:-1,(float)(world.Tick-when+Math.Min(1,carry)));
        }
        if(world.AuraOf(p) is not {} aura||p.Encounter?.Unit?.Out==true)return size;
        float elapsed=(float)(world.Tick-aura.Start+Math.Min(carry,1));

        switch(aura.Art){
            case SecretArt.Swords:SwordHalo(aura,foot,elapsed);break;
            case SecretArt.Marsh:break;
            case SecretArt.Giant:
                GiantSpirit(foot,size,elapsed);
                return size*World.GiantScale;
        }
        return size;
    }
}
