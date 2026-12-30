using Godot;
using WenXian.Sim;
using static System.MathF;
using V=Godot.Vector2;
using P=Godot.Vector3;
using T3=Godot.Transform3D;

namespace WenXian.Game;

// The ground rig uses 32 world-space bone transforms in Blender coordinates.
// Solve the two legs separately. The supporting sole never moves and the other
// lands on frame 7, the release frame of the ground impact.
internal sealed class GiantStep {
    const int Frames=16,Spans=9,Rows=8*2*Spans*Frames;
    readonly P[] boots=new P[Rows],heads=new P[Rows];
    public readonly ImageTexture Joints;
    public GiantStep(){
        var data=new float[Rows*97*4];
        for(int row=0;row<Rows;row++)Build(row,data);
        using var image=Image.CreateFromData(97,Rows,false,Image.Format.Rgbaf,
            System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.AsSpan()).ToArray());
        Joints=ImageTexture.CreateFromImage(image);
    }
    static T3 Hinge(P rest,P at,Basis rotation)=>new(rotation,at-rotation*rest);
    static T3 Align(P a,P b,P from,P to)=>Hinge(a,from,new Basis(new Quaternion((b-a).Normalized(),(to-from).Normalized())));
    static T3 Shift(P by)=>new(Basis.Identity,by);
    static Basis Rotation(float x,float y=0,float z=0)=>new Basis(P.Back,z)*new Basis(P.Up,y)*new Basis(P.Right,x);
    static (P Joint,P End) Bend(P start,P end,float upper,float lower,P pole){
        var line=(end-start).Normalized();
        float length=Math.Clamp(start.DistanceTo(end),Abs(upper-lower)+.5f,upper+lower-.5f);
        float along=(upper*upper+length*length-lower*lower)/(2*length);
        var side=(pole-line*pole.Dot(line)).Normalized();
        return (start+line*along+side*Sqrt(Max(0,upper*upper-along*along)),start+line*length);
    }
    void Build(int row,float[] data){
        int f=row%Frames,span=row/Frames%Spans,rig=8+row/(Frames*Spans*2),body=rig/2;
        int lead=row/(Frames*Spans)%2==0?-1:1;
        float height=body switch{4=>.951f,5=>.935f,_=>1};
        float width=body switch{4=>1.008f,5=>.965f,_=>1};
        P Joint(float x,float y,float z)=>new(x*width,y,z*height);
        float rise=Mathf.SmoothStep(0,4,f),down=Mathf.SmoothStep(4,7,f),withdraw=Mathf.SmoothStep(9,15,f);
        float raise=rise*(1-down),plant=down*(1-withdraw),step=rise*(1-withdraw);
        float transfer=Mathf.SmoothStep(0,2,f)*(1-down);
        float pitch=.08f-.22f*raise+.19f*plant,twist=lead*(.19f*raise-.22f*plant);
        float stride=span*21+33;
        float dip=13+10*raise+(45+stride*.11f)*plant;
        P hip=Joint(0,0,326),weight=Joint(-lead*(37*transfer-9*plant),-stride*plant*.37f,-dip);
        var pelvis=Hinge(hip,hip+weight,Rotation(0,lead*.052f*raise,twist*.41f));
        P waist=Joint(0,0,376),neck=Joint(0,0,491),skull=Joint(0,0,508)+P.Back*11;
        var torso=Hinge(waist,pelvis*waist,Rotation(pitch,lead*.085f*(raise-plant),twist));
        var throat=Hinge(neck,torso*neck,Rotation(.12f+.16f*step,0,twist*.56f));
        var head=Hinge(skull,throat*skull,Rotation(.14f+.28f*step,0,twist*.33f));
        heads[row]=head*(skull+P.Back*40);
        P hairline=Joint(0,69,508)+P.Back*52,tail=hairline+new P(0,7,-100);
        var hair=Hinge(hairline,head*hairline,Rotation(.12f+.18f*raise,0,twist));
        int at=row*97*4;
        void Put(T3 bone){
            for(int j=0;j<3;j++){
                for(int k=0;k<3;k++)data[at++]=bone.Basis[k][j];
                data[at++]=bone.Origin[j];
            }
        }
        Put(T3.Identity);Put(pelvis);Put(torso);Put(throat);Put(head);Put(head);Put(hair);
        Put(Hinge(tail,hair*tail,Rotation(.1f+.34f*raise-.15f*plant)));
        for(int s=-1;s<=1;s+=2){
            bool kicking=s==lead;
            P a=Joint(64*s,0,463),e=Joint(83*s,0,377),wrist=Joint(98.84f*s,-7.55f,262.76f);
            var shoulder=torso*a;
            var guard=shoulder+Joint(s*(18+67*raise),-96+(kicking?68:-16)*raise,-97+rise*(1-withdraw)*(kicking?42:85));
            var (elbow,palm)=Bend(shoulder,guard,a.DistanceTo(e),e.DistanceTo(wrist),new P(s,.42f,-1.2f));
            var arm=Align(a,e,shoulder,elbow);
            var fore=Align(elbow,arm*wrist,elbow,palm)*arm;
            Put(arm);Put(fore);Put(fore);
            a=Joint(s*32,0,335);
            P knee=Joint(s*43,-2,196),foot=Joint(s*(body%2==0?50:44),0,41);
            var goal=foot;
            if(kicking){
                goal.X=Mathf.Lerp(foot.X,lead*31,step);
                goal.Y=-stride*(.68f*raise+plant);
                goal.Z+=height*(165*raise+Sin(PI*withdraw)*39);
            }
            var (bent,ankle)=Bend(pelvis*a,goal,a.DistanceTo(knee),knee.DistanceTo(foot),new P(s*(.25f+.23f*step),-1,.21f));
            var thigh=Align(a,knee,pelvis*a,bent);
            var shin=Align(knee,foot,bent,ankle);
            var sole=Hinge(foot,ankle,Rotation(kicking?-.16f*raise:0));
            Put(thigh);Put(shin);Put(sole);
            if(kicking)boots[row]=sole*new P(foot.X,-13,0);
            for(int side=-1;side<=1;side+=2){
                if(rig%2==0){
                    Put(Shift(new(s*3,side*3,1))*thigh);Put(Shift(new(s*4,side*4,3))*shin);
                }else{
                    float travel=side<0?Min(0,bent.Y+12):weight.Y*.3f;
                    float hike=kicking&&side<0?raise:0;
                    Put(Shift(new(s*(3+dip*.16f),travel*.86f+side*4,-dip*.46f+60*hike)));
                    Put(Shift(new(s*(6+dip*.21f),travel*.37f+goal.Y*.56f+side*9,6+131*hike)));
                }
            }
            var sleeve=Joint(s*101,29,297);
            Put(Hinge(sleeve,fore*sleeve,Rotation(.18f,-s*.09f,twist*.2f)));
        }
        P collar=Joint(0,52,453),train=Joint(0,76,295);
        var cape=Hinge(collar,torso*collar,Rotation(.12f+.31f*raise,0,twist*.42f));
        Put(cape);Put(Hinge(train,cape*train,Rotation(.13f+.36f*raise,0,twist*.18f)));
    }
    public (Basis View,Vector4 Key,V Boot,V Head) Sample(FlightModels.Figure model,V delta,float size,float phase,int dye,bool devil){
        float scale=size*model.Unit;
        V ground=delta*new V(1,2.5f)/scale;
        int side=delta.X>=0?0:1;
        int span=Math.Clamp((int)Round((Sqrt(Max(0,ground.LengthSquared()-961))-46)/21),0,Spans-1);
        int offset=((model.Rig-8)*2+side)*Spans*Frames+span*Frames;
        float frame=Math.Clamp(phase*15,0,15);
        int i=(int)frame,j=Math.Min(15,i+1);
        P landing=boots[offset+7];
        float yaw=Atan2(ground.X,-ground.Y)+Atan2(landing.X,-landing.Y);
        var view=FlightStage.Camera(yaw);
        V Screen(P[] joints)=>FlightStage.Project(view*joints[offset+i].Lerp(joints[offset+j],frame-i))*scale;
        return (view,new(offset+i,offset+j,frame-i,devil?-1-dye:dye),Screen(boots),Screen(heads));
    }
}

internal sealed partial class FlightStage {
    GiantStep? stomp;
    internal (V Boot,V Head) StompPose(Attire outfit,int stage,V foot,float size,V delta,float phase,bool devil){
        var body=Model(outfit,stage);
        var rig=stomp??=new();
        var pose=rig.Sample(body,delta,size,phase,outfit.Dye,devil);
        Begin(foot,size);
        GroundBody(body,new Transform3D(pose.View.Scaled(P.One*body.Unit),origin),rig.Joints,pose.Key);
        people++;DetailCount++;Triangles+=body.Triangles;
        return (foot+pose.Boot,foot+pose.Head);
    }
}

public partial class Main {
    bool DrawGiantStep(Actor p,V foot,float z){
        if(world.AuraOf(p) is not {Art:SecretArt.Giant} aura||p.Encounter?.Unit?.Out==true)return false;
        float phase,age;
        V aim;
        bool missed=false;
        if(formation.TryGetValue(p.Id,out var post)&&post.Body?.Cast is {} strike&&strike.Blow.Move==World.Stomp){
            age=(float)(CombatTime-strike.Release);
            phase=age<0?CastPose(strike,CombatTime):(7+8*Mathf.SmoothStep(.29f,2,age))/15;
            aim=strike.Resolved>0?Screen(strike.X,strike.Y):Screen(strike.AimX,strike.AimY);
            missed=strike.Miss;
        }else if(world.WildCombat.TryGetValue(p.Id,out var fight)&&fight.Move==World.Stomp&&
            WildTime-fight.AttackAt<5){
            age=(float)(WildTime-fight.AttackAt)-2;
            phase=age<0?7*Mathf.SmoothStep(-2,0,age)/15:(7+8*Mathf.SmoothStep(.22f,3,age))/15;
            aim=Screen(aura.X,aura.Y);
        }else return false;
        int stage=MapWardrobe.Stage(p.Age(world.Tick),p.AppearanceShare(world.Tick)>=.7);
        if(stage<2)return false;
        batch.Flush();
        var (boot,head)=Sky.StompPose(world.OutfitOf(p),stage,foot,z*World.GiantScale,aim-foot,phase,p.Devil);
        GiantSpirit(foot,z,(float)(world.Tick-aura.Start+Math.Min(1,carry)),head);
        float r=World.StompRadius*zoom;
        if(age<0){
            float charge=Mathf.SmoothStep(-4,0,age);
            SecretArc(aim,r,r*.6f,0,Tau,zoom*.66f,new Color("ffdb78",charge*.68f));
            batch.Draw(art.Glow,boot,z*1.72f,new Color("ffaf29",charge*.93f));
        }
        Sky.Submit(batch);
        if(command=="manuals"&&Abs(age)<.1f)GD.Print("STOMP release error ",boot.DistanceTo(aim)/zoom," units, miss ",missed);
        rendered.Add((foot,p.Id,false));
        return true;
    }
}
