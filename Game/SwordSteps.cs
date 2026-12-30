using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using P=Godot.Vector3;

namespace WenXian.Game;

public partial class Main {
    const float DeckHeight=1.6f;
    float DeckContact(SwordPass pass){
        if(FieldTime<pass.LiftOff)return EaseSeat((FieldTime-pass.Start)/(pass.LiftOff-pass.Start));
        if(FieldTime>pass.Touchdown)return EaseSeat((pass.End-FieldTime)/(pass.End-pass.Touchdown));
        return 1;
    }
    // Blade mesh faces -Y. It comes down outside the trailing hand and
    // levels out before the lead boot touches. The return trails the heel.
    static Transform3D SummonBlade(Basis view,float progress,float contact,bool rising,float height){
        float reach=EaseSeat(progress/.84);
        float flat=EaseSeat(progress/.73);
        float slide=EaseSeat((progress-.35)/.59);
        float arc=Mathf.Sin(Mathf.Pi*flat);
        float width=1-slide;
        float pitch=(rising?.48f:-.32f)*(1-flat);
        float roll=(rising?-1.23f:-1.04f)*width;
        float sweep=(rising?-.55f:.36f)*arc;
        var turn=new Basis(P.Back,sweep)*new Basis(P.Right,pitch)*new Basis(P.Up,roll);
        var offset=new P(-5.3f*width-(rising?5.5f:7.2f)*arc,
            (rising?4.8f:3.5f)*width+(rising?-7.8f:7.2f)*arc,
            (1-flat)*height+DeckHeight*(1-contact)+1.2f*arc);
        return new(view*turn.Scaled(P.One*Math.Max(.001f,reach)),view*offset);
    }
    // Shared mounts have fixed seats, including the hand-to-hand pickup.
    // Unfold the blade about the pilot's soles without moving either seat.
    void SharedSword(int tint,Basis view,float scale,P pilot,double start,double end,double window){
        double elapsed=FieldTime-start,left=end-FieldTime;
        float open=EaseSeat(Math.Min(elapsed,left)/window);
        if(open<=0)return;
        float roll=(elapsed<left?-1:1)*(1-open);
        Sky.Vessel(Way.Sword,tint,view*new Basis(P.Up,roll),scale*open,pilot*(1-open));
    }
    void DissolveWind(V foot,float size,float left){
        float strength=Mathf.Sin(left*Mathf.Pi);
        for(int j=0;j<5;j++){
            float t=j*Mathf.Tau/5-left*2.3f;
            var offset=new V(Mathf.Cos(t)*(8+9*(1-left)),Mathf.Sin(t)*4-12*left);
            batch.Draw(art.Glow,foot+offset*size,size*(.28f+.18f*left),new Color(.72f,.96f,1,.62f*strength));
        }
    }
    // The receiving map uses the final landing timestamp, even after reload.
    const float ArrivalHeight=12;
    float ArrivalWind(Actor p){
        if(p.Rank<2||world.Maps.Length<2||p.Encounter!=null||p.BusyField||WatchingInside(p))return 0;
        for(int i=p.History.Count-1;i>=0;i--){
            var h=p.History[i];
            double elapsed=FieldTime-h.Tick;
            if(elapsed>=5.5)break;
            if(h.Tag==FactTag.Crossed&&h.Where==p.Site&&elapsed>=0)return (float)(1-elapsed/5.5);
        }
        return 0;
    }
    bool DrawArrival(Actor a,V foot,float size,Facing facing){
        float left=ArrivalWind(a);
        if(left<=0)return false;
        DissolveWind(foot,size,left);
        if(a.Moving||a.Act!=Work.Rest)return false;
        foot.Y-=size*ArrivalHeight*EaseSeat(left);
        var pose=AirPose.Track(StrideBank.Board+108,12,11*(1-left),false);
        DrawLand(world.OutfitOf(a),RescueAge(a),foot,size,FaceActor(a,RouteYaw(a,facing)),pose,a.Devil,a.Wearing(BodySlot.Weapon),Grouped(a));
        rendered.Add((foot,a.Id,false));return true;
    }
    bool DrawLandingStep(Actor a,V foot,float size,Facing facing,bool inFlight){
        if(a.Mode is not (Way.Sword or Way.Boat or Way.Escape)||a.Leg is not {Flight:>0} leg||!a.OwnJourney||
           a.Wards is {Count:>0}||a.Encounter!=null||a.Water!=null||a.Rescuing!=0)return false;
        var pass=leg.Passage(a);
        bool boarding=FieldTime<=pass.LiftOff;
        if(a.Mode!=Way.Sword&&(!inFlight||boarding))return false;
        if(!boarding&&FieldTime<pass.Touchdown)return false;
        if(inFlight&&(boarding?pass.Start==pass.LiftOff:pass.Touchdown==pass.End))return false;
        // A queue can hold the route at touchdown. Use the ground pose once the
        // collision step has stopped, even if the flight leg is still active.
        if(!boarding&&!inFlight&&a.Step is {Wait:true,HasStride:false}&&world.WalkingNow(a))return false;
        double distance=boarding?pass.LiftOff-FieldTime:FieldTime-pass.Touchdown;
        double runway=boarding?pass.LiftOff-a.Since:a.Until-pass.Touchdown;
        double window=a.Mode==Way.Sword?Math.Min(boarding?8.8:9.6,runway):pass.End-pass.Touchdown;
        if(window<=0||distance>window)return false;
        float progress=(float)Math.Clamp(1-distance/window,0,1);
        int age=RescueAge(a);
        bool group=a.Mode==Way.Sword&&Grouped(a)&&size<=2;
        var look=world.OutfitOf(a);
        var body=Sky.Model(look,age,group?agents.Count>=1200?1:2:0);
        float yaw=FaceActor(a,RouteYaw(a,facing));
        float contact;
        AirPose pose;
        if(inFlight){
            // The route begins or ends on the bank itself, with no room to walk.
            contact=DeckContact(pass);
            pose=AirPose.Track(StrideBank.Board+96+(boarding?0:12),12,11*(boarding?progress:1-progress),false);
        }else{
            var (style,pixels)=world.Footwork(a,Math.Min(carry,1));
            double halfStep=BodyScale*StrideBank.Span(body,style)*.5;
            double steps=Math.Abs(pixels-leg.FlyFrom*Math.Sqrt(2048))/halfStep;
            float weight=(float)Math.Clamp(1-steps,0,1);
            contact=EaseSeat((weight-.26)/.71);
            if(weight<=0)pose=StepPose(a,age);
            else{
                int start=StrideBank.Board+32*(int)style+(boarding?0:16);
                pose=AirPose.Track(start,16,15*(boarding?weight:1-weight),false);
            }
            if(boarding)foot.Y-=size*DeckHeight*contact;
        }
        var view=FlightStage.Camera(yaw);
        var stance=FlightStage.StepView(yaw);
        stance.X=stance.X.Lerp(view.X,contact);
        stance.Y=stance.Y.Lerp(view.Y,contact);
        Transform3D? blade=a.Mode==Way.Sword?SummonBlade(view,progress,contact,boarding,17*Sky.RigHeight(body)):null;
        if(a.Mode==Way.Escape)DissolveWind(foot,size,progress);
        var gear=a.Wearing(BodySlot.Weapon);
        if(group)Sky.InGroup(batch,body,look.Dye,a.Devil,gear,foot,size,stance,pose,agents.Count,blade,a.Id%3);
        else Sky.OnFoot(batch,body,look.Dye,a.Devil,gear,foot,size,stance,pose,blade,a.Id%3,a.Mode==Way.Boat?progress:0);
        rendered.Add((foot,a.Id,false));
        if(inFlight&&(a.Id==selected||a.Star))flightMarks[a.Id]=foot;
        return true;
    }
}
internal sealed partial class FlightStage {
    public float RigHeight(FlightModels.Figure model)=>meshes.Height(model.Rig);
}
