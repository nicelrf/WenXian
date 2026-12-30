using Godot;
using WenXian.Sim;
using R=WenXian.Sim.RambleAct;
using V=Godot.Vector2;
using static WenXian.Game.Main.KitBrush;

namespace WenXian.Game;
public partial class Main {
    void RambleContact(Actor a,Outing o,SocialPart part,V foot,float size,Basis view,Attire look,int stage,bool grouped){
        if(o.Activity is R.Talk or R.Cultivate or R.View or R.Chase or R.Race)return;
        float t=part.Phase;
        bool host=part.Lead;
        int seat=GuestNumber(o,a.Id);
        float u=GuestBeat(t,seat);
        float fade=RambleFade(t);
        var kit=new KitBrush(batch,foot,size);
        if(o.Activity==R.Guard){
            if(host){
                kit.Loop(0,0,15+2*RestBeat(t*3),5,.62f,0x8ffffabd);
                for(int i=0;i<6;i++){
                    float w=(i*.19f+t*2)%1;
                    kit.Star(MathF.Sin(i*2.3f+w)*12,-4-20*w,1.6f,0xb4ffe8b3);
                }
            }else kit.Wing(0,-3,7,1.4f,0,0x85e6dcb8);
            return;
        }
        if(!part.Pose.IsSocial||fade<=0&&o.Activity is not (R.Qin or R.Paint))return;
        var model=Sky.Model(look,stage,grouped?2:0);
        V right=foot+Sky.SocialHand(model,part.Pose,view)*size;
        V left=foot+Sky.SocialHand(model,part.Pose,view,1)*size;
        V centre=(right+left)*.5f;
        float side=part.Facing.X<0?-1:1;
        switch(o.Activity){
            case R.Chess:{
                float turn=t*4;
                int move=(int)turn;
                float beat=turn-move;
                int player=RambleHost(o);
                bool black=(move%2)==0;
                if(move>=4||beat<.16f||beat>.66f||a.Id!=(black?player:NextGuest(o,player)))break;
                V at=BoardAt(o,foot);
                if(at==RambleFoot(player,foot))break;
                V stop=at+StoneAt(8+move)*size;
                if(beat<.53f){
                    float travel=EaseSeat((beat-.25f)/.28f);
                    V from=(right-stop).LengthSquared()<(left-stop).LengthSquared()?right:left;
                    if((from-stop).LengthSquared()>49*49*zoom*zoom)break;
                    V point=from.Lerp(stop,travel)-V.Down*3*size*MathF.Sin(travel*Mathf.Pi);
                    var stone=new KitBrush(batch,point,size);
                    if(travel>0)stone.Star(0,0,2.16f,0xa6fff6a8);
                    batch.Prop(black?TourPiece.Black:TourPiece.White,point,size);
                }else{
                    float ring=(beat-.53f)/.13f;
                    new KitBrush(batch,stop,size).Loop(0,0,1+ring*3,.79f+ring*1.5f,.44f*(1-ring),0xfff8d3ce);
                }
                break;
            }
            case R.Tea:case R.Wine:{
                float drink=DrinkTime(t,seat);
                float sip=EaseSeat((drink-.21f)/.19)*EaseSeat((.84f-drink)/.19);
                var cup=right+new V(-side*.08f,.63f)*size;
                batch.Prop(o.Activity==R.Wine?TourPiece.Goblet:TourPiece.Cup,cup,size*.85f,-side*.33f*sip,opacity:fade);
                if(o.Activity==R.Tea&&drink<.31f&&fade>.95f)Steam(cup-new V(0,2.65f)*size,size,t,3.5f);
                break;
            }
            case R.Picnic:
                if(u is >.18f and <.79f)batch.Prop(TourPiece.Bun,right+V.Down*.44f*size,size*.8f,
                    opacity:EaseSeat((u-.18)/.09)*EaseSeat((.79-u)/.09));
                break;
            case R.Qin when host:{
                // The instrument stands on the ground throughout the motion.
                var at=DeskFoot(foot,side,size,true);
                var rack=new KitBrush(batch,at,size);
                rack.SoftShadow(18,4.6f,.65f,1.2f);
                rack.SoftShadow(3.1f,1.06f,-12.3f,2.1f);rack.SoftShadow(3.1f,1.06f,12.4f,.9f);
                batch.Prop(TourPiece.Qin,at,size*1.035f);
                if(fade<=0)break;
                float phase=t*6%1;
                float along=Math.Clamp((left.X-at.X)/size,-9,9);
                V pluck=at+new V(along,-7.62f-.0525f*along)*size;
                float r=.18f+.18f*MathF.Sin(phase*Mathf.Pi);
                batch.Draw(art.Glow,pluck,size*r,new Color(1,.76f,.35f,.31f));
                new KitBrush(batch,pluck,size).Loop(0,0,2+phase*6,.65f+phase*2,.29f*(1-phase),0xffe6b890,-2.8f,2.3f);
                break;
            }
            case R.Poetry when host:
            case R.Arts when host:
                batch.Prop(TourPiece.Scroll,left-new V(0,1.44f)*size,size,-.27f*side,opacity:fade);break;
            case R.Paint when host:{
                var at=DeskFoot(foot,side,size,false);
                var desk=new KitBrush(batch,at,size);
                desk.SoftShadow(19,7,1,1.6f,115);desk.SoftShadow(16,4,0,1,82);
                desk.SoftShadow(3,1.16f,-13.2f,3.35f);desk.SoftShadow(3,1.16f,13.2f,3.35f);
                batch.Prop(PaintingAt(t),at,size);
                if(fade<=0)break;
                V nib=at+new V(-2.4f+2*MathF.Sin(t*17),-7.1f+MathF.Sin(t*31)*1.15f)*size;
                V towardPalm=right-nib;
                if(towardPalm.Length()<size*1.5f)towardPalm=new(-side*2.4f*size,-5*size);
                float len=Math.Clamp(towardPalm.Length()*1.42f,7.2f*size,12.4f*size);
                // The rendered brush is centred on its tip, which stays on the paper.
                batch.Prop(TourPiece.Brush,nib,size,towardPalm.Angle(),len/(size*8.5f),fade);
                break;
            }
            case R.Shade:{
                float arc=side*(.19f+.73f*RestBeat(t*4+seat*.13f));
                batch.Prop(TourPiece.Fan,right,size*.65f,arc,opacity:fade);break;
            }
            case R.Flowers:
                if(host){
                    batch.Prop(TourPiece.Flower,right,size,-.36f+.24f*RestBeat(t),opacity:fade);
                    for(int i=0;i<6;i++){
                        float q=(i*.19f+t*1.6f)%1;
                        kit.Wing(9*MathF.Sin(i*13)+14*q,-25+q*26,.61f,1.57f,q*7,0xffb1bfff);
                    }
                }
                if(host||seat%2==0)batch.Prop(TourPiece.Flower,foot+V.Right*8*side*size,size*.72f,.34f*side);
                break;
            case R.Stars when host:{
                var sky=new KitBrush(batch,foot,size);
                V prior=default;
                for(int j=0;j<7;j++){
                    V point=new(-24+8*j,-58+MathF.Sin(j*1.42f)*3-j);
                    if(j!=0)Stroke(foot+prior*size,foot+point*size,.52f*size,0x82f9ff8e);
                    sky.Star(point.X,point.Y,1.7f+RestBeat(j*.26f+t*3),White);
                    prior=point;
                }
                break;
            }
            case R.Spell:case R.Sense:{
                float phase=(t*3+seat*.19f)%1;
                var light=new KitBrush(batch,centre,size*fade);
                uint color=host?Jade:Gold;
                light.Loop(0,0,4.3f+phase*3,3.5f+phase*2,.48f,color,t*8,4);
                for(int j=0;j<5;j++){
                    float spin=j*1.25664f+phase*Mathf.Tau;
                    light.Star(MathF.Cos(spin)*5,MathF.Sin(spin)*4,1.3f,color);
                }
                if(o.Activity==R.Sense)kit.Loop(0,0,9+16*phase,4+phase*6,.6f,0x90ffddb8);
                break;
            }
            case R.Fish when host:case R.Skim:case R.Splash:
                AtStream(a,o,part,right,foot,size,seat,t,u);break;
        }
    }
    void Stroke(V a,V b,float width,uint color){
        V side=(b-a).Orthogonal().Normalized()*(width*.5f);
        batch.SolidQuad(a-side,b-side,b+side,a+side,new(color));
    }
}
