using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using P=Godot.Vector3;

namespace WenXian.Game;

internal readonly record struct WeaponTrace(V Grip,V Tip,V Launch,V Older,V Previous);
internal sealed partial class AttackEffects {
    internal WeaponTrace? BladePath;
}

internal sealed partial class FlightStage {
    ArmedModels? heldModels;
    internal int Attachments {get;private set;}
    // A single ArrayMesh per design for walking, flight, the crowd and combat.
    void Attach(Pattern d,Transform3D socket,GroupPage? group=null){
        var held=heldModels??=new ArmedModels();
        var piece=held.Weapon(d);
        var at=socket*ArmedModels.Carry(d);
        if(group!=null)group.Put(meshes,piece.Mesh,at,ArmedModels.ShapeKey(piece,-1,0),arms:held,steel:piece);
        else held.Equip(page.Place(piece.Mesh,at),piece,-1,0);
        Attachments++;
    }
    internal WeaponTrace Arm(Attire look,int stage,int style,Pattern? item,V foot,float size,bool east,
        float? yaw,bool devil,float phase,float practiceAngle,int mode=-1,float step=0,Wearable? carried=null,SpriteBatch? instances=null,int lod=0){
        var held=heldModels??=new ArmedModels();
        var body=Model(look,stage,lod);
        bool boxing=item?.Style==Armory.Gloves;
        if(boxing)style=mode>=0?0:12;
        int figure=body.Rig/2-4;
        int index=figure*160+style*16;
        // The practice camera looks slightly down the blade so the bevels and
        // near and far hands are legible. In battle the cast locks the heading.
        var view=mode>=3&&yaw.HasValue?StepView(yaw.Value):Camera(yaw??((east?1:-1)*Mathf.Pi/2+practiceAngle));
        if(yaw==null)view=new Basis(P.Right,-.23f)*view;
        float metres=400*body.Unit;
        var basis=view.Scaled(P.One*metres);
        float key=Math.Clamp(phase*15,0,15);
        float Frame(float tick){
            // The hammer and axe still have a long downward stroke after the
            // wrist crosses the body. Bring the striking face to the release.
            float contact=style switch{0=>7.6f,1=>7.1f,2=>7.65f,3=>6.73f,4=>7.65f,5=>8f,7=>7.34f,_=>7f};
            float offset=tick<4?0:tick<=7?(tick-4)/3:Math.Max(0,(12-tick)/5);
            return tick+(contact-7)*offset;
        }
        float f=Frame(key);
        P center;
        GroupPage? group=null;
        if(instances!=null)group=Wide(instances,foot,size,body,out center);
        else {Begin(foot,size,yaw==null);center=origin;}
        var torso=new Transform3D(view.Scaled(P.One*body.Unit),center);
        if(group!=null){
            group.Put(meshes,body.Mesh,torso,ArmedModels.Pose(body,look.Dye,devil,style,mode>=0?step:f,mode),
                body.Garment,held);
        }else{
            held.Dress(page.Place(body.Mesh,torso),body,look.Dye,devil,style,mode>=0?step:f,mode);
            people++;DetailCount++;Triangles+=body.Triangles;
        }
        if(boxing||carried?.Info.Style==Armory.Gloves){
            var gloves=boxing?item!:carried!.Info;
            var pose=ArmedModels.Pose(body,look.Dye,devil,style,mode>=0?step:f,mode);
            for(int side=0;side<2;side++){
                var transform=torso*held.Hand(pose,side);
                Attach(gloves,transform,group);
            }
        }
        if(style==9||boxing){
            V Point(float at,int side=0)=>foot+Project(view*held.Hand(ArmedModels.Pose(body,look.Dye,devil,style,at,-1),side).Origin)*(body.Unit*size);
            return new(Point(f),Point(f,1),Point(7),default,default);
        }
        if(item==null){
            if(carried!=null&&carried.Info.Style!=Armory.Gloves){
                var def=carried.Info;
                var spine=held.Back(body.Rig,style,f);
                var mount=new Transform3D(spine.Basis.Scaled(P.One*meshes.Height(body.Rig)),spine.Origin);
                Attach(def,torso*mount,group);
            }
            V Hand(float time)=>foot+Project(view*held.Palm(body.Rig,style,time))*(body.Unit*size);
            return new(Hand(f),default,Hand(7),default,default);
        }
        var piece=held.Weapon(item);
        P Edge(float keyframe)=>held.Mount(index,keyframe)*piece.Tip;
        var grip=held.Mount(index,f);
        if(mode>=0)grip=held.Step(body.Rig,style,mode,step)*grip;
        var place=new Transform3D(basis,center);
        void Place(ArmedModels.Piece part,Transform3D at){
            if(group!=null)group.Put(meshes,part.Mesh,at,ArmedModels.ShapeKey(part,figure,f),arms:held,steel:part);
            else held.Equip(page.Place(part.Mesh,at),part,figure,f);
        }
        Place(piece,place*grip);
        Attachments++;
        if(mode>=0)return default;
        if(style==8&&key>=2&&key<7){
            var arrow=held.Mount(figure*16,f,true);
            Place(held.Arrow,place*arrow);
        }
        if(instances!=null)return default;
        V launch=Project(basis*Edge(Frame(7)));
        V Past(float time)=>(Project(basis*Edge(Frame(Math.Max(0,time))))-launch)*new V(east?1:-1,1);
        return new(foot+Project(basis*grip.Origin)*size,foot+Project(basis*Edge(f))*size,
            foot+launch*size,Past(key-2),Past(key-1));
    }
}

public partial class Main {
    // No resheathing between blows. Keep the fighter facing the opponent
    // while backpedalling. Simulated displacement is already in post.Foot.
    bool ArmedGuard(Actor a,Fighter post,int stage,float size,V step,bool dodge,bool struck){
        if(a.Encounter is not {Live:{} duel} fight||post.Body is not {} body||
            a.Wearing(BodySlot.Weapon) is not {} weapon)return false;
        var foe=a.Id==fight.First?duel.B:duel.A;
        var delta=BattlefieldPoint(foe)-BattlefieldPoint(body);
        float yaw=delta.LengthSquared()>1?Mathf.Atan2(delta.X,-delta.Y/.6f):(body.East?1:-1)*Mathf.Pi/2;
        int mode=-1;float key=0;
        bool group=Grouped(a)&&zoom<=.58f;
        int lod=group?agents.Count>=1200?1:2:0;
        var look=world.OutfitOf(a);
        if(!group)batch.Flush();
        if(dodge){
            mode=1;
            key=7*(float)Math.Clamp(1-(body.DodgeUntil-CombatTime)/4,0,1);
            if(zoom>.62f){
                var drift=step*zoom;
                batch.Draw(art.Glow,post.Foot-drift*.6f-new V(0,10*size),.77f*size,new Color("85f9f799"));
                batch.Flush();
            }
        }else if(struck){
            mode=2;key=7*(float)Math.Clamp(1-(body.HitUntil-CombatTime)/3,0,1);
        }else if(step.LengthSquared()>.12f){
            var gait=Gait.Travel;
            var model=Sky.Model(look,stage,lod);
            mode=3+(int)gait;
            double phase=CombatStride(a,body,model,gait);
            if(step.Dot(delta)<0)phase=-phase;
            key=Math.Min(15.99999f,(float)((phase-Math.Floor(phase))*StrideBank.GuardFrames));
        }
        var item=weapon.Info;
        Sky.Arm(look,stage,item.Style,item,post.Foot,size,body.East,yaw,a.Devil,0,0,mode,key,
            instances:group?batch:null,lod:lod);
        if(!group)Sky.Submit(batch);
        return true;
    }
    // The map and catalogue both nock at key 2, pull to 6, settle briefly
    // at full draw, then let go at 7. Counters keep their whole draw.
    static double BowDrawClock(double t,bool seconds){
        ReadOnlySpan<double> keys=[0,2,4,6,6.25,7];
        ReadOnlySpan<double> times=[0,.22,.46,.76,.92,1];
        return RetimedKey(keys,times,t,seconds);
    }
    // Time in simulation ticks. The wrist passes key 7 exactly at Release.
    // Hit resistance is local to this pose; the arena never pauses.
    internal static float WeaponBeat(int style,SkillCast cast,double now){
        float weight=style switch{0=>.06f,1=>.37f,2=>.24f,3=>.57f,4=>.89f,5=>1,6=>.09f,7=>.61f,8=>.53f,_=>.19f};
        if(now<cast.Release){
            float t=(float)Math.Clamp((now-cast.Start)/Math.Max(1,cast.Release-cast.Start),0,1);
            if(style==Armory.Bow)return (float)(BowDrawClock(t,false)/15);
            float ready=.56f+.18f*weight;
            if(cast.Rush)ready=Math.Min(ready,.67f);
            float start=cast.Counter?2.35f:cast.FollowUp?1.55f:0;
            if(cast.Counter||cast.FollowUp)ready*=.78f;
            if(t<=ready)return Mathf.Lerp(start,4,Mathf.SmoothStep(0,ready,t))/15;
            float u=(t-ready)/(1-ready);
            return (4+3*u*(.32f+.68f*u))/15;
        }
        float time=Math.Clamp((float)(now-cast.Release)/3,0,1);
        if(cast.Kind!=CastKind.Melee)return (7+8*time)/15;
        float catchTime=.06f+.14f*weight;
        bool contact=cast.Resolved>0&&now>=cast.Resolved&&!cast.Miss;
        if(contact){
            if(time<=catchTime)return (7+.24f*time/catchTime)/15;
            float u=(time-catchTime)/(1-catchTime);
            return (7.24f+7.76f*Mathf.SmoothStep(0,1,u))/15;
        }
        // A missed edge runs on past the target, spending longer at full reach.
        float end=.33f-.09f*weight;
        return time<end?(7+3.1f*(1-Mathf.Pow(1-time/end,2)))/15:
            (10.1f+4.9f*Mathf.SmoothStep(end,1,time))/15;
    }
}
