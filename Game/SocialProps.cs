using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    readonly Dictionary<int,V> socialHands=[];
    // Submit at the second participant's depth. Otherwise a parcel coming
    // from the back row would disappear behind the receiving sleeve.
    void SocialContact(Actor actor,SocialPart part,V foot,float size,Basis view,Attire look,int stage,bool grouped){
        if(zoom<.63f||agents.Count>=400)return;
        if(actor.Party is {Stage:OutingStage.Pause} outing){
            if(outing.Activity==RambleAct.Flowers&&part.Kind==Gesture.Gift){
                PassWildflower(actor,part,foot,size,view,look,stage,grouped);return;
            }
            RambleContact(actor,outing,part,foot,size,view,look,stage,grouped);return;
        }
        var kind=part.Kind;
        bool treatment=kind==Gesture.Tend;
        if(!treatment&&kind is not (Gesture.Scroll or Gesture.Pills or Gesture.Gift or Gesture.Trade))return;
        float t=part.Phase;
        if(t is <.10f or >.89f)return;
        V here;
        if(treatment&&!part.Lead)here=foot-new V(0,21)*size;
        else{
            var model=Sky.Model(look,stage,grouped?2:0);
            here=foot+Sky.SocialHand(model,part.Pose,view,treatment||!part.Lead?-1:0)*size;
        }
        socialHands[actor.Id]=here;
        if(!socialHands.TryGetValue(part.Other,out var there))return;
        var (start,finish)=part.Lead?(here,there):(there,here);
        if(treatment){MeridianPulse(start,finish,size,t);return;}
        // Project a single, short toss between moving hands. Fade it into
        // the sleeves at both ends. The economic transfer is already complete.
        float u=Math.Clamp((t-.37f)/.24f,0,1);
        float fade=EaseSeat((t-.10)/.15)*EaseSeat((.85-t)/.16);
        float gap=start.DistanceTo(finish)/size;
        float arc=Math.Clamp(gap*.14f,.7f,7);
        if(gap>15&&u>0&&u<1){
            // Keep the moving packet legible on mottled ground, especially
            // when the focal length makes the handoff only a few pixels wide.
            var tint=kind==Gesture.Pills?new Color("a7fbd5"):new Color("ffdf95");
            float strength=MathF.Sin(u*Mathf.Pi);
            for(int k=1;k<=5;k++){
                float p=Math.Max(0,u-k*.036f);
                V pos=start.Lerp(finish,p)-new V(0,(2.3f+arc*4*p*(1-p))*size);
                float r=size*(.92f-.13f*k);
                batch.SolidQuad(pos-V.Right*r,pos-V.Down*r,pos+V.Right*r,pos+V.Down*r,new Color(tint,(.95f-.14f*k)*strength));
            }
        }
        V at=start.Lerp(finish,u)-new V(0,(2.3f+arc*4*u*(1-u))*size);
        float roll=(finish.X>=start.X?1:-1)*(.4f*u-.24f);
        if(fade>0)Parcel(at,size*fade,roll,kind);
    }
    void Parcel(V at,float size,float roll,Gesture kind){
        var prop=kind switch {
            Gesture.Scroll=>TourPiece.Scroll,Gesture.Pills=>TourPiece.Pills,
            Gesture.Trade=>TourPiece.Pouch,_=>TourPiece.Gift
        };
        batch.Prop(prop,at,size,roll);
    }
    void MeridianPulse(V a,V b,float size,float t){
        float light=EaseSeat((t-.16f)*7)*EaseSeat((.86f-t)*7);
        if(light<=0)return;
        float wave=t*3;
        batch.Draw(art.Glow,a,.36f*size,new Color(.5f,1,.86f,.85f*light));
        batch.Draw(art.Glow,b,.66f*size,new Color(.36f,1,.77f,.48f*light));
        V At(float u)=>a.Lerp(b,u)-new V(0,5*MathF.Sin(u*Mathf.Pi))*size;
        for(int i=0;i<12;i++){
            float u=(i/12f+wave)%1;
            V at=At(u)+V.Down*MathF.Sin(i*11+wave*4)*1.8f*size;
            float r=(i%3==0?.94f:.54f)*size;
            var x=V.Right*r;var y=V.Down*r;
            batch.SolidQuad(at-x,at-y,at+x,at+y,new Color(.81f,1,.84f,light*MathF.Sin(u*Mathf.Pi)));
        }
    }
}
