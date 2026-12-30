using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using P=Godot.Vector3;
namespace WenXian.Game;

public partial class Main {
    static float WoundedBreath(double ticks,int id){
        const int period=3*World.TickRate;
        return MathF.Sin((float)((ticks%period)*Math.Tau/period)+id%12*(Mathf.Tau/12));
    }
    // A routed actor still in motion uses the same ground contact as the
    // simulation. A casualty falls at that contact, never into a sitting pose.
    void WoundedPose(Actor a,int stage,V foot,float size,double elapsed){
        var look=world.OutfitOf(a);
        float side=(a.Id&1)==0?1:-1;
        float t=Math.Clamp((float)elapsed/4.4f,0,1);
        float drop=Mathf.SmoothStep(0,1,t*t);
        float settle=t>.72f?MathF.Sin((t-.72f)*Mathf.Pi/.28f)*.075f:0;
        float breath=WoundedBreath(FieldTime,a.Id);
        float pitch=side*(drop*1.51f+settle+breath*.013f*drop);
        // The hand recoils first. Rotate the skinned model in three dimensions
        // around the hips, then let the shoulder and hip settle on the ground.
        var pose=AirPose.Track(256,12,Math.Min(7,2+elapsed*1.12)+breath*.18*drop,false);
        float heading=(a.Id%3==0?0:Mathf.Pi)+((a.Id*13)%11-5)*.212f;
        var view=FlightStage.Camera(heading);
        var lean=new Basis(P.Up,pitch)*new Basis(P.Right,.32f*drop);
        var axis=lean*P.Back;
        var support=new P(-axis.X*15,-axis.Y*15,4.6f*drop);
        var pivot=foot+FlightStage.Project(view*support)*size;
        if(drop>.12f){
            batch.Draw(art.Shade,foot,size*(.32f+.32f*drop),new Color("291e29a6"));
            batch.Draw(art.Shade,foot+V.Right*size*side*6,size*.32f,new Color("63332a70"));
        }
        bool group=Grouped(a);
        var model=Sky.Model(look,stage,group?agents.Count>=1200?1:2:0);
        if(group)Sky.InGroup(batch,model,look.Dye,a.Devil,null,pivot,size,view*lean,pose,agents.Count);
        else Sky.OnFoot(batch,model,look.Dye,a.Devil,null,pivot,size,view*lean,pose);
    }

    // The wound starts before a retreat or capture can finish. The active
    // recovery state survives both the end of a campaign and a save/reload.
    static bool Withdrawing(Actor? a)=>a is {RestAfterEscape:>0,Act:Work.Heal,Moving:true};
    static bool WoundedHere(Actor a)=>a.Act==Work.Heal&&a.InjuryUntil>0&&a.InjuryUntil>=a.Since&&
        !a.Moving&&a.Encounter==null&&!a.Child&&a.Water==null&&a.Rescuing==0;

    void TendWound(Actor a,V foot,float size,Facing facing){
        int stage=RescueAge(a);
        if(a.SevereWound){
            WoundedPose(a,stage,foot,size,WatchingInside(a)?Math.Max(5,FieldTime-a.Since):FieldTime-a.Since);
            return;
        }
        // A light wound leaves the fighter on their feet. Lower the hands
        // and bend into the wound, slowly shifting weight during recovery.
        float breath=WoundedBreath(FieldTime,a.Id);
        var pose=AirPose.Track(256,12,5+breath*.52,false);
        float angle=FaceActor(a,RouteYaw(a,facing));
        var view=FlightStage.Camera(angle)*new Basis(P.Right,.14f+breath*.033f);
        var look=world.OutfitOf(a);
        bool group=Grouped(a);
        var model=Sky.Model(look,stage,group?agents.Count>=1200?1:2:0);
        if(group)Sky.InGroup(batch,model,look.Dye,a.Devil,null,foot,size,view,pose,agents.Count);
        else Sky.OnFoot(batch,model,look.Dye,a.Devil,null,foot,size,view,pose);
    }

    bool DrawWarTravel(Actor a,V foot,float size,Facing facing){
        if(WoundedHere(a)){
            TendWound(a,foot,size,facing);
            rendered.Add((foot,a.Id,false));return true;
        }
        bool withdrawing=Withdrawing(a);
        if(!withdrawing&&!marchers.ContainsKey(a.Id)||a.Child||a.Water!=null||a.Rescuing!=0)return false;
        int stage=RescueAge(a);
        if(stage<2)return false;
        float yaw=FaceActor(a,RouteYaw(a,facing));
        var chase=a.Encounter?.Chase;
        bool moving=a.Moving||chase!=null;
        rendered.Add((foot,a.Id,false));
        if(a.Devil)batch.Draw(art.Glow,foot-new V(0,14*size),size,new Color("b61b23a8"));
        bool fleeing=withdrawing||chase!=null&&a.Encounter!.Winner!=a.Id;
        bool relief=!withdrawing&&chase==null&&moving&&isRelief.Contains(a.Id);
        if(chase!=null||relief||withdrawing){
            var dir=new V(Mathf.Sin(yaw),-Mathf.Cos(yaw)*.6f).Normalized();
            RunDust(a,foot,size,dir,fleeing);
        }
        ArmedStride(a,foot,size,stage,yaw,moving);
        return true;
    }

    void RunDust(Actor a,V foot,float size,V dir,bool fleeing){
        if(zoom<.64f)return;
        // Footfalls and short streaks point back along the actual velocity.
        var tint=fleeing?new Color("ffbd776a"):new Color("f8e7b974");
        for(int i=0;i<3;i++){
            float t=(float)((FieldTime*.37+a.Id*.11+i/3d)%1);
            var offset=-dir*(3+18*t)+dir.Orthogonal()*(i%2==0?4:-4)*t;
            batch.Draw(art.Glow,foot+(offset-V.Down*(2+3*t))*size,(.19f+.28f*t)*size,new Color(tint,(1-t)*tint.A));
        }
    }
    void ArmedStride(Actor a,V foot,float size,int stage,float yaw,bool moving){
        var look=world.OutfitOf(a);
        bool group=Grouped(a);
        var chase=a.Encounter?.Chase;
        float strike=chase is {Caught:true}&&a.Encounter!.Winner==a.Id?
            (float)Math.Clamp((FieldTime-chase.End+2.7)/2.7,0,1):0;
        if(a.Wearing(BodySlot.Weapon) is {} gear){
            if(!group)batch.Flush();
            var item=gear.Info;
            int lod=group?agents.Count>=1200?1:2:0;
            var cycle=moving?StepCycle(a,Sky.Model(look,stage,lod)):default;
            float beat=Math.Min(15.99999f,(float)(cycle.Phase*StrideBank.GuardFrames));
            float rest=.027f+.018f*MathF.Sin((float)(FieldTime*.49+a.Id));
            Sky.Arm(look,stage,item.Style,item,foot,size,Mathf.Sin(yaw)>=0,yaw,a.Devil,strike>0?strike*.68f:moving?0:rest,
                0,moving&&strike<=0?3+(int)cycle.Style:-1,beat,instances:group?batch:null,lod:lod);
            if(!group)Sky.Submit(batch);
            return;
        }
        var pose=strike>0?AirPose.Track(244,12,strike*8,false):
            moving?StepPose(a,stage):
            AirPose.Track(236,8,FieldTime*.42+a.Id);
        DrawLand(look,stage,foot,size,yaw,pose,a.Devil,null,group);
    }
}
