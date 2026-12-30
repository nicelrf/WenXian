using Godot;
using WenXian.Sim;
using static System.MathF;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    // One physical blade per slot. Each sword's position is a function of
    // simulation time and its most recent contact, including after a reload.
    void SwordHalo(Manifestation aura,V center,float elapsed){
        float open=Mathf.SmoothStep(-1,6,elapsed);
        float fade=Mathf.SmoothStep(0,6,100-elapsed);
        float alpha=(.32f+.68f*open)*fade;
        float r=Manifestation.Radius*zoom;
        const float angularSpeed=.061f;
        float turn=elapsed*angularSpeed;
        V flat=new(1,.6f);
        V Ground(float a,float s)=>center+TurnSecret(a)*flat*(r*s);
        // A single shared 3D view keeps all eighteen edges depth-tested together.
        const float room=1.51f;
        spiritMasks.Add((center+V.Up*zoom*23,new V(r*1.13f,r*.78f),1));
        Sky.Begin(center,zoom*room,zoom>2.4f&&formation.Count<=6);
        for(int i=0;i<18;i++){
            float theta=i*Tau/18+turn;
            // The guard circles, but the points stay level towards the threat.
            V facing=new V(Cos((float)aura.Angle)<0?-1:1,.095f*Cos(theta)+.05f*Sin(2*theta));
            float height=23+5*Sin(2*theta+.15f*elapsed)+(i%2==0?9:-9)*Pow(Abs(Sin(theta)),3);
            float lift=Mathf.SmoothStep(-1,4,elapsed-i%3)*fade;
            V guard=Ground(theta,.96f)-V.Down*zoom*height;
            V p=(center-V.Down*zoom*9).Lerp(guard,.40f+.60f*lift);
            V axis=facing.Normalized();
            float scale=zoom*(.856f+.027f*Sin(theta))*(.72f+.28f*lift);
            bool striking=false;
            if(aura.Blades is {} blades)foreach(var blade in blades){
                if(blade.Blade!=i)continue;
                float age=(world.Tick-blade.At)+(float)Math.Min(1,carry);
                if(age is <0 or >=9.8f)continue;
                V hit=Screen(blade.X,blade.Y)-V.Down*zoom*11;
                V edge=Ground(theta-angularSpeed*age,.96f)-V.Down*zoom*height;
                // Arc into the flank and drive the tip across the target. Never
                // stand the sword on end, including on the return stroke.
                V thru=new(facing.X,.11f*Sin(theta*4));
                V end=hit-thru*(scale*16);
                V bend=V.Up*zoom*(i%2==0?19:-15);
                V control=new(end.X-thru.X*zoom*36,end.Y+(edge.Y-end.Y)*.12f);
                float drive=Mathf.SmoothStep(-.84f,1.42f,age);
                float recover=Mathf.SmoothStep(2,9.8f,age);
                V dash=SecretCurve(edge,control,end,drive);
                p=SecretCurve(dash,(end+guard)*.5f+bend+thru*zoom*18,guard,recover);
                axis=thru.Lerp(axis,recover).Normalized();
                float bright=1-Mathf.SmoothStep(2,6,age);
                if(bright>0){
                    SecretRibbon(edge,control,hit,zoom*6,new Color("46e9ff",bright*.38f));
                    SecretRibbon(edge,control,hit,zoom*1.3f,new Color("e6fffe",bright));
                    SecretFlash(hit,zoom*13*bright,thru,new Color("fffac7",bright));
                    for(int s=0;s<6;s++){
                        V sp=TurnSecret(s*2.4f+theta);
                        V tip=hit+sp*zoom*(6+age*(2+s%4));
                        SecretStroke(tip,tip+sp*zoom*(3+s%3),zoom*.87f,new Color("fff4ad",bright),0);
                    }
                }
                if(age>2)SecretRibbon(end,(end+p)*.5f+bend*.45f,p,zoom*3,new Color("8bfff5",(1-recover)*.55f));
                striking=true;break;
            }
            V flight=axis*scale;
            if(!striking){
                V from=p-flight*34+V.Up*zoom*2.4f*Sin(theta*3);
                V tail=p-flight*20+V.Down*zoom*3*Cos(theta*4);
                SecretRibbon(from,tail,p,zoom*4.4f,new Color("2cabc1",.24f*alpha),12);
                SecretRibbon(from+V.Up*zoom,tail+V.Up*zoom,p,zoom*.59f,new Color("cbfff8",.58f*alpha),12);
            }
            batch.Draw(art.Glow,p,scale*1.44f,new Color("84fdff",.56f*alpha));
            float roll=Math.Sign(axis.X)*(.5f+.21f*Cos(theta)+.11f*Sin(theta*3+elapsed*.21f));
            Sky.Blade((p-center)/(zoom*room),axis,scale/(zoom*room)*(.42f+.58f*alpha),roll,(p.Y-center.Y)/zoom);
            float shine=Pow(Max(0,Cos(theta*3+elapsed*.18f)),8);
            if(shine>.035f)SecretFlash(p+flight*(5+9*Sin(theta*3+elapsed*.18f)),scale*(2+4*shine),
                TurnSecret(theta*.4f),new Color("fffde7",shine*alpha));
        }
        Sky.SubmitSculpt(batch,zoom);
    }
}
