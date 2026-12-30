using Godot;
using WenXian.Sim;
using static System.MathF;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    void DrawArtifactEffects(Design design,V grip,V origin,V target,bool east,float phase,float size,ExchangeBlow blow,bool effects=true){
        var fx=attackEffects??=new();
        // The live high-relic pass already draws the actual model at its release point.
        if(ForgeLaw.Is(design))return;
        fx.BuildArtifact(design,grip,origin,target,east,phase,size,blow,effects);
        fx.Submit(GetCanvasItem());
    }
}

internal sealed partial class AttackEffects {
    RelicForm relic;
    internal void BuildArtifact(Design design,V hand,V origin,V target,bool east,float phase,float size,ExchangeBlow blow,bool effects=true){
        rank=2;myth=false;
        relic=Formula.All[(int)design].Form;
        style=relic switch{RelicForm.Pin or RelicForm.Shuttle=>10,RelicForm.Mirror or RelicForm.Stamp=>11,_=>-1};
        if(style<0){vertices=indices=0;return;}
        ink=Inks[style-1];
        Paint(hand,hand,origin,target,east,phase,size,blow,effects);
    }
    void Seal(V p,float r,float a){
        Line(p+V.Left*r,p+V.Right*r,r*1.5f,ink.Shade,a);
        for(int i=-1;i<=1;i+=2){
            Line(p+new V(-r,i*r*.73f),p+new V(r,i*r*.73f),r*.23f,Gold,a);
            Line(p+new V(i*r,-r*.73f),p+new V(i*r,r*.73f),r*.18f,Gold,a);
        }
        Shard(p-V.Down*r,V.Up,r*.68f,r*.53f,Gold,a);
        Shard(p,V.Down,r*.61f,r*.43f,ink.Light,a);
    }
    void ArtifactInHand(bool effects){
        float charge=Ease(Sat(beat/7))*(1-Out(Sat((beat-7)/3)));
        float a=Ease(Sat(beat*1.7f))*Ease(Sat(15-beat));
        float r=style==11?9:6;
        if(effects){
            if(imbued)Glint(grip,V.Right,r*.54f,Gold,charge);
            Glow(grip,new(r,r),ink.Body,.76f*charge);
        }
        if(relic==RelicForm.Stamp){if(beat<7)Seal(grip,3.5f,a);return;}
        if(relic==RelicForm.Shuttle){if(beat<7)Shard(grip,V.Right,6,2,Gold,a);return;}
        switch(style){
            case 10:
                if(beat<7){
                    var d=Dir(-.94f*(1-Ease(beat/7)));
                    Needle(grip,d,a);
                    if(effects)Glint(grip+d*3,d,charge*3,ink.Light,charge);
                }
                break;
            case 11:
                // Bronze hand mirror, faceted red glass and a tassel on the grip.
                V center=grip+new V(0,-3.6f);
                Line(center,grip+new V(0,1.6f),1.84f,ink.Shade,a);
                Line(center,grip+new V(0,1.6f),.86f,Gold,a);
                Brush(grip+V.Down,grip+new V(-1,3),grip+new V(.7f*Sin(beat),5),.76f,ink.Body,a);
                Disc(center,new(4,4.46f),ink.Shade,a);
                Disc(center,new(3.46f,3.89f),Gold,a);
                Disc(center,new(2.8f,3.08f),ink.Body,a);
                Glow(center+new V(.45f,.25f),new(2.9f,3.2f),ink.Shade,a);
                Glow(center-new V(.45f,.75f),new(2.24f,2.23f),ink.Light,a);
                Shard(center+new V(-.88f,-1.33f),Dir(-.7f),1.26f,.53f,Pearl,a);
                Brush(center-V.Right*2.7f,center-new V(2.43f,3.04f),center-V.Down*2.91f,.61f,Pearl,a);
                for(int i=0;i<8;i++){
                    V d=Dir(i*PI*.25f);
                    Shard(center+d*new V(3.52f,3.9f),d,.95f,.63f,Gold,a);
                }
                if(effects)Glint(center,V.Right,4*charge,Gold,charge);
                break;
        }
    }
    void Disc(V p,V radii,Color c,float a){
        int k=Point(p,c,a);
        for(int i=0;i<16;i++){
            Point(p+radii*Dir(Tau*i/16),c,a);
            if(i>0)Tri(k,k+i,k+i+1);
        }
        Tri(k,k+16,k+1);
    }
    void Needle(V p,V d,float a){
        Line(p-d*3,p+d*3,.98f,ink.Shade,a);
        Line(p-d*3,p+d*3,.47f,ink.Light,a);
        Shard(p+d*3,d,1.8f,.45f,ink.Edge,a);
        Shard(p-d*3,d,1.36f,.81f,Gold,a);
        Shard(p-d*3,d,.76f,.38f,ink.Shade,a);
    }

    void FlyingNeedle(bool effects){
        if(after>=.25f)return;
        if(close){Needle(grip,V.Right,1-flight);return;}
        V d=Unit(end);
        V p=head-d*Min(4,end.X*.24f)*flight;
        if(effects){
            V tail=Tail(21);
            Stroke(tail,tail.Lerp(p,.5f),p,1.29f,ink.Light,travel,Dry,.42f);
            Glint(p+d*3,d,2.58f,ink.Light,travel);
        }
        Needle(p,d,1-Out(after*4));
    }
    void ArtifactFlight(){
        float a=travel;
        V tail=Tail(47);
        V mid=tail.Lerp(head,.5f);
        switch(style){
            case 10 when relic==RelicForm.Shuttle:
                Stroke(tail,mid,head,2.6f,ink.Light,a,Silk);
                Shard(head,Unit(end),7,2.4f,Gold,a);
                Shard(head,Unit(end),5,1.45f,ink.Body,a);
                break;
            case 10: FlyingNeedle(true);break;
            case 11:
                V start=Path(0).Lerp(head,Out(Sat(after*3)));
                Stamp(start,V.Right,10,8,ink.Body,.92f*a,Haze);
                mid=start.Lerp(head,.5f);
                Stroke(start,mid,head,6.8f,ink.Body,.86f*a,Smoke);
                Stroke(start,mid,head,3.48f,ink.Light,.93f*a,Dry);
                Stroke(start,mid,head,1.43f,Pearl,a,Silk);
                for(int i=0;i<13;i++){
                    float t=R(i+17);
                    V p=start.Lerp(head,t);
                    V flame=p-new V(11*R(i+5),4+7*R(i+27))*Sin(t*PI);
                    Stroke(flame,p-new V(1,3),p,1.28f,ink.Body,.92f*a,Smoke);
                    Brush(flame,p+V.Left*4,p,.53f,Gold,a);
                }
                Glint(head,V.Right,5.2f,Gold,a);
                break;
            case 12:
                V floor=new V(head.X,end.Y+18);
                if(HasSockets)Ground(new V(tail.X,floor.Y),floor,flight,.66f*a,.75f);
                Stroke(tail,mid,head,9,ink.Shade,a*.76f,Smoke,.39f);
                Stroke(tail,mid,head,6,ink.Light,a*.91f,Dry,.38f);
                for(int i=0;i<8;i++){
                    V n=new V(0,R(i*11)*10-5);
                    Stroke(tail.Lerp(head,R(i)*.58f)+n,mid+n*1.27f,head+n*1.15f,1.72f*R(i+1)+.47f,
                        i%3==0?Pearl:ink.Body,.92f*a,Dry,.28f);
                }
                Stroke(head-new V(8,9),head+new V(4,-1),head-new V(5,-6),2.9f,ink.Light,a,Smoke);
                Brush(head-new V(6,7),head+new V(5,1),head-new V(5,-7),1.34f,Pearl,a);
                Glint(head,V.Right,5.5f,Gold,a);
                break;
        }
    }
}
