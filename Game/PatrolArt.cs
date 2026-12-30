using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    static readonly string[] ScoutBones=["jaw","head","sac","root.R","blade.R","lamp","hand.L","hoe","hand.R","wing.R"];
    static readonly string[] ScoutTints=["ff7434","f9bf62","7be8d9","efad49","91de57","ff931c","ff7843","d5e6ec","99d3af","fc482c"];
    void PatrolEffects(Region m,WildBeast b,PatrolMember member,V v){
        int i=b.Kind-8;
        var color=new Color(ScoutTints[i]);var core=color.Lerp(Colors.White,.65f);
        var start=LiveWilds.Joint(b,ScoutBones[i],v-V.Down*11*zoom);
        if(i==5){
            start=LiveWilds.Joint(b,"lamp",start,.56f);
            float flame=.68f+.16f*Mathf.Sin((float)(WildTime*.54+b.Id));
            Gleam(start,10*zoom,color,flame,.24f);
            Gleam(start,3*zoom,core,flame);
        }
        float leap=(float)(WildTime-member.Dash)/3;
        if(leap>=0&&leap<1.38f&&b.Cell!=b.From){
            var origin=CellScreen(m,b.From);
            var cross=(v-origin).Normalized().Orthogonal()*zoom;
            if(i is not (8 or 9))InkCloud(origin,b.Id,27*zoom,leap*.7f,new Color("d8bc88"),.55f);
            if(leap>.03f)for(int j=-1;j<=1;j+=2)
                Strip(12,10,t=>origin.Lerp(v,t)+cross*(j*(3+9*Mathf.Sin(t*3.14f)))+V.Up*(i==9?16:4)*zoom,
                    zoom*2.3f,new Color(color,.65f*(1-Mathf.SmoothStep(.7f,1.38f,leap))));
        }
        if(b.Strike>0){
            float w=(float)Math.Clamp((WildTime-b.Charge)/(b.Strike-b.Charge),0,1);
            Gleam(start,zoom*(5+9*w),color,w,member.Heavy?.8f:0);
            if(member.Heavy&&i is 2 or 5 or 8)InkRing(start,zoom*(12-7*w),core,.74f*w,.79f);
            return;
        }
        float u=(float)(WildTime-member.Impact)/5;
        if(u<0||u>=1||member.Focus<0)return;
        var target=CellScreen(m,member.Focus);
        V point=target-V.Down*(i is 1 or 3 or 6?3:14)*zoom;
        var dir=(point-start).Normalized();
        if(dir.LengthSquared()<.1f)dir=V.Right;
        var normal=dir.Orthogonal();
        float power=1-Mathf.SmoothStep(.18f,1,u),size=zoom*(member.Heavy?1.2f:.8f);
        void Sweep(float bend,float side=0){
            V Trail(float f)=>start.Lerp(point,f)+normal*(Mathf.Sin(Mathf.Pi*f)*bend+side)*size;
            Strip(12,13,Trail,size*5.2f,new Color(color,.69f*power));
            Strip(12,13,Trail,size*1.6f,new Color(core,power));
        }
        switch(i){
            case 0:Sweep(8);Sweep(-9);break;
            case 1:
                InkRing(point,size*(6+20*u),color,power);InkCloud(point,b.Id,26*size,u,color,.48f);break;
            case 2:
                if(!member.Heavy){Sweep(-4);break;}
                for(int n=0;n<3;n++){
                    float k=Math.Clamp(1.54f*u-.2f*n,0,1);
                    InkRing(start.Lerp(point,k),zoom*(4+k*18),n==1?core:color,power,.6f);
                }break;
            case 3:
                for(int j=-1;j<=1;j+=2)Strip(12,18,t=>v.Lerp(target,t)+normal*size*j*(t*10+Mathf.Sin(9*t)*5),4*size,new Color(color,power));
                break;
            case 4:Sweep(-12);if(member.Heavy)Sweep(12);break;
            case 5:Sweep(1.4f);if(member.Heavy){Sweep(-4);Gleam(point,26*size,color,power,1.5f);}break;
            case 6:Sweep(4);InkRing(target,(5+22*u)*size,color,power);InkCloud(target,b.Id,25*size,u,new Color("cf905a"),.6f);break;
            case 7:Sweep(-15);if(member.Heavy)Sweep(6);break;
            case 8:for(int j=-1;j<=1;j++)Sweep(12+j*3,j*3);break;
            case 9:Sweep(8);if(member.Heavy)Sweep(-15);break;
        }
        if(member.Landed){
            Gleam(point,18*size,color,power,1);
            Sparks(point,b.Id,member.Heavy?14:6,24*size,u,core,color);
        }
    }
}
