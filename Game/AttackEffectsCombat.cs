using Godot;
using WenXian.Sim;
using static System.MathF;
using V=Godot.Vector2;

namespace WenXian.Game;

internal sealed partial class AttackEffects {
    static readonly Color Coal=new("22222c"),Chalk=new("fff9e5");
    static readonly Color Hot=new("ff7742"),Cool=new("59ebf7"),Clay=new("be9962");
    float crowd;
    bool watched,warm;
    internal void FightView(int actors,bool focus,bool red){
        watched=focus;
        warm=red;
        crowd=focus?0:Ramp(actors,3,12);
    }

    // Read the current aim point from the simulation. Height is compressed in
    // ground space only. The inside of the warning stays clear for footwork.
    internal void ReadWindup(CastKind kind,V from,V aim,float radius,float z,float charge,float flightLeft,bool adjusting=false){
        basePoint=aim;scale=V.One;vertices=indices=0;
        small=z<1.15f;
        float k=Sat(charge),left=Sat(flightLeft);
        V back=from-aim;
        float dist=back.Length(),pen=Math.Clamp(z*.74f,1.18f,3.3f);
        float r=Max(radius,.1f),ry=r*.60f;
        float alpha=(watched?1:.9f-.38f*crowd)*(.67f+.33f*k);
        if(adjusting)alpha*=.62f;
        bool bolt=kind==CastKind.Bolt,ground=kind==CastKind.Ground;
        Color tint=warm?Hot:Cool;
        Color light=tint.Lerp(Chalk,.46f+.39f*Ramp(k,.68f,1));
        if(bolt&&dist>radius){
            // The tail is progressively erased under the simulated projectile.
            V u=Unit(back);
            float border=r/Max(.1f,new V(u.X,u.Y/.60f).Length());
            float to=dist-(left<1?0:5*z);
            float stride=Max(8.7f*z,7);
            for(float s=border+2*pen;s<to;s+=stride){
                V a=u*s,b=u*Min(s+stride*.48f,to);
                Line(a,b,pen*1.78f,Coal,.64f*alpha);
                Line(a,b,pen,light,.92f*alpha);
            }
            if(to>border+6*pen&&(watched||crowd<.55f)){
                V p=u*Mathf.Lerp(to-3*pen,border+2*pen,k);
                V n=Across(u)*pen*1.6f;
                Brush(p+u*pen*3.5f+n,p,p+u*pen*3.5f-n,pen,Chalk,alpha);
            }
        }
        if(radius<1)return;
        float edge=alpha*(bolt?.72f+.28f*left:1);
        if(ground||watched)
            Disc(V.Zero,new V(r,ry),tint,edge*(ground?.075f+.14f*k*k:.058f));
        Arc(V.Zero,r,ry,0,Tau,pen*1.94f,Coal,.69f*edge);
        Arc(V.Zero,r,ry,0,Tau,pen,tint,edge);
        // Close the two arcs *on the true boundary*. No false inward radius.
        float span=.08f+(PI-.08f)*k;
        for(int i=0;i<2;i++){
            float pivot=i*PI;
            Arc(V.Zero,r,ry,pivot,span,1.22f*pen,light,edge);
            V p=Dir(pivot+span)*new V(r,ry);
            if(!small&&crowd<.87f)Glow(p,new V(3,2)*pen,light,.8f*edge);
        }
        if(!ground&&dist>2*pen){
            V u=Unit(back/new V(1,.6f));
            float arc=bolt?.43f:.89f;
            Arc(V.Zero,r,ry,u.Angle()-arc,arc*2,1.96f*pen,Chalk,edge);
        }
    }

    // Trail the actual advancing foot. A counter may be stationary, in
    // which case only a short gold flick points toward its locked aim.
    internal void FootRush(V foot,V aim,V step,float z,float k,bool counter){
        vertices=indices=0;basePoint=foot;scale=new V(z,z);small=z<1.25f;
        bool moving=step.LengthSquared()>.01f;
        if((!moving&&!counter)||k<=0||k>=1)return;
        V d=Unit(moving?step:aim-foot);
        // Leave room for the selected actor's foot marker. Foreshorten
        // the ground strokes without changing the bearing of the step.
        d/=new V(d.X,d.Y/.60f).Length();
        V n=Across(Unit(d));
        float a=Sin(PI*k)*(.94f-.36f*crowd);
        Color tint=counter?Gold:warm?Hot:Cool;
        if(moving){
            float len=(watched?14:8)+6*Out(k);
            V heel=-d*len;
            V curl=heel*.78f+n*2;
            Stamp(heel*.69f,d,5.4f,2.2f,Soot,.8f*a,Dust);
            Stroke(heel+n*4,curl,-d*3+n*2,1.32f,tint,a,Dry);
            Brush(heel*.95f+n*3,curl,-d*4+n*2,.58f,Chalk,a);
            if(!small&&crowd<.85f)
                Stroke(heel*.76f-n*3,-d*6-n,d-n*2,.92f,Sand,.91f*a,Dry);
        }
        if(counter){
            V front=d*((watched?9:5)+3*k);
            Stroke(front-d*6-n*3,front-n*2,front+d*2,1.15f,Gold,a,Silk,.31f);
            Shard(front,d,3,.87f,Chalk,a);
        }
    }

    // A near miss should read along the floor, below the person's torso.
    // It must never show the white hot core or bloodless sparks of a hit.
    internal void Skid(V ground,float z,V incoming,float age,float radius,bool heavy){
        vertices=indices=0;basePoint=ground;scale=new V(z,z);small=z<1.25f;
        V aspect=new(1,.60f);
        V u=Unit(incoming/aspect),n=Across(u);
        float a=(1-Ramp(age,.04f,.83f))*(.88f-crowd*.28f);
        if(a<=.004f)return;
        float r=Math.Clamp(radius/z*.77f,5,heavy?19:12);
        float q=Out(age);
        V p=u*(q*r*.36f)*aspect;
        Stamp(p,V.Right,r*1.35f,4,Soot,a*.88f,Haze);
        int count=small?4:crowd>.73f?6:11;
        for(int i=0;i<count;i++){
            float f=(R(i+11)-.5f)*2;
            V off=(u*((.31f+R(i+12)*.81f)*q-.3f)+n*(f*.62f*q))*r*aspect;
            V at=p+off-V.Down*Sin(age*PI)*(1+R(15+i)*3);
            Stamp(at,u*aspect,3.3f+4*R(i),2+R(i+14)*2,i%3==0?Clay:Sand,a*.72f,Dust);
            if(i%3==1)Stamp(at,u,1.5f,.45f,Coal,a*.74f,Fleck);
        }
        Stroke(p-u*r*aspect,p-V.Down*2,p+u*r*aspect,1.19f,Sand,.94f*a,Dry);
        if(heavy){
            Arc(p,r*(.5f+.5f*q),r*.56f,-2.72f,2.41f,.91f,Sand,a);
            Arc(p,r*(.5f+.5f*q),r*.56f,.35f,2.41f,.91f,Sand,a);
        }
    }

    // Brief impact with light travelling along the blow, not a radial glyph.
    void ContactCut(V p,V d,float force,float age,float a){
        float flash=1-Ramp(age,0,.27f);
        if(flash<.004f)return;
        float length=force*(.45f+.52f*Out(Sat(age*6)));
        V n=Across(d);
        Stamp(p,d,force*1.31f,force*.69f,ink.Shade,.86f*flash*a,Haze);
        Stroke(p-d*length,p+n,p+d*length,3.45f,ink.Edge,a*flash,Silk);
        Stroke(p-n*length*.55f,p,p+n*length*.53f,1.71f,Chalk,a*flash,Silk);
        Shard(p,d,length*.69f,1.12f,Chalk,a*flash);
        for(int i=0;i<(small||crowd>.74f?3:6);i++){
            V side=Dir(d.Angle()+.76f+R(67*i)*4.73f);
            float k=R(i+66);
            var outer=p+side*length*(.52f+.68f*k);
            Stroke(p,outer.Lerp(p,.57f),outer,.77f+.97f*k,i%2==0?Gold:ink.Light,a*flash,Dry,-.24f);
        }
    }
}
