using Godot;
using WenXian.Sim;
using R=WenXian.Sim.RambleAct;
using V=Godot.Vector2;
using static WenXian.Game.Main.KitBrush;

namespace WenXian.Game;
public partial class Main {
    void AtStream(Actor a,Outing o,SocialPart part,V wrist,V foot,float size,int seat,float t,float u){
        var m=world.Maps[current];
        if((uint)o.ViewCell>=m.Cells.Length||m.Cells[o.ViewCell]!=0)return;
        V water=Outlook(o,foot);
        // Offset the floats within this particular water diamond.
        float dx=seat==0?0:(seat%2==1?1:-1)*(6+seat*1.4f);
        V splash=water+new V(dx,seat%3*2.5f-2)*zoom;
        V dir=(splash-foot).Normalized();
        var pool=new KitBrush(batch,splash,size);
        if(o.Activity==R.Fish){
            float slack=EaseSeat((t-.67)/.16);
            float reel=Math.Max(1-EaseSeat((t-.09)/.15),slack);
            float along=dir.X<0?-1:1;
            V tip=wrist+new V(along*Math.Clamp(Math.Abs(dir.X)*31,14,30),-17-10*slack)*size;
            V bend=tip.Lerp(wrist,.50f)-V.Down*(2.6f+slack*1.25f)*size;
            V shaft=(bend-wrist).Normalized();
            batch.PropBetween(TourPiece.Cane,wrist-shaft*size*3,bend+shaft*size*.27f,24,size);
            batch.PropBetween(TourPiece.Tip,bend,tip,24,size);
            V floatAt=splash.Lerp(tip+V.Down*size*12,reel)+V.Down*size*RestBeat(t*7);
            V middle=tip.Lerp(floatAt,.49f)+V.Down*(1-slack)*size*2;
            Stroke(tip,middle,size*.26f,0xfff7d6a8);
            Stroke(middle,floatAt,size*.26f,0xfff7d6a8);
            batch.Prop(TourPiece.Bobber,floatAt,size*.95f,-.18f*along);
            if(reel<.12f)pool.Loop(0,0,4+RestBeat(t*3),1.5f,.39f,0xc4ffffcf);
            if(slack>.12f&&o.Winner==a.Id){
                float sway=MathF.Sin(98*t);
                var catchAt=floatAt+new V(sway*1.1f,5.35f)*size;
                Stroke(floatAt,catchAt,size*.18f,0xfaf3c5ff);
                batch.Prop(TourPiece.Fish,catchAt,size*.91f,-sway*.36f);
            }
        }else if(o.Activity==R.Skim){
            float q=SkipToss(o,a,t);
            if(q<.48f||q>.97f)return;
            q=(q-.48f)/.49f;
            V first=splash-dir*4*zoom;
            V pebble;
            if(q<.34f)pebble=wrist.Lerp(first,q/.34f)-V.Down*MathF.Sin(q/.34f*Mathf.Pi)*size*5;
            else{
                float travel=(q-.34f)/.66f;
                int count=a.Id==o.Winner?4:2;
                float hop=travel*count;
                pebble=first+dir*travel*10*zoom-V.Down*MathF.Sin((hop%1)*Mathf.Pi)*size*5*(1-travel);
                for(int i=0;i<count;i++){
                    float age=hop-i;
                    if(age is <0 or >=1.7f)continue;
                    var mark=new KitBrush(batch,first+dir*i/count*10*zoom,size);
                    mark.Loop(0,0,1+age*3,.42f+age*1.3f,.53f,0xc9ffffcb);
                }
            }
            batch.Prop(TourPiece.Stone,pebble,size,q*9);
        }else{
            V target=RambleFoot(part.Other,foot)-V.Down*20*size;
            if(u<.12f||u>.68f)return;
            float q=(u-.12f)/.56f;
            if(q<.35f)pool.Loop(0,0,2+q*12,1+q*5,.64f,Jade);
            for(int k=0;k<10;k++){
                float step=(q-.32f-k*.012f)*1.86f;
                if(step<0||step>1)continue;
                V drop=wrist.Lerp(target,step)-V.Down*(MathF.Sin(step*Mathf.Pi)*(6+2*(k%4)))*size;
                drop+=new V(k-5,MathF.Sin(k*5)*4)*size*step;
                new KitBrush(batch,drop,size).Wing(0,0,.76f,1.42f,.94f-step*2,0xfbffffff,0x4dc9fbff);
            }
        }
    }
}
