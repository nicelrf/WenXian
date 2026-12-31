using Godot;
using System.IO.Compression;
using GFile=Godot.FileAccess;
using V=Godot.Vector2;
using P=Godot.Vector3;
using static WenXian.Game.SocialPose;

namespace WenXian.Game;

// This order and the directed links below are also read by Tests/BakeSocial.py.
internal enum SocialPose {
    Rest, Nod, Bow, DeepBow, Wave, WaveBack, Point, Explain, OpenArms, Salute,
    FoldArms, ShakeLeft, ShakeRight, Think, ReturnSalute, Give, Receive, Thank,
    Heal, Hurt, Form, Fist, ClapOpen, Clap, Comfort, Beckon, Listen, Look,
    Pledge, Refuse, Cheer, Invite, Teach, Mimic, Pray,
    LiftCup, Sip, WindUp, Skim, Scoop, Skyward, Pluck, Tune, PlaceStone,
    DipBrush, Write, CastRod, DrawBow, Loose, RaiseBlade, Cut, Fan
}

internal readonly partial record struct AirPose {
    // Negative frame numbers identify this strip. Two consecutive social
    // frames share a physical row. Each local index remains exact in half.
    internal bool IsSocial=>First<0;
    internal AirPose LocalSocial=>this with{First=~First,Next=~Next};
    // A fraction of the palette index carries the glance in MultiMesh too.
    // 1/256 steps stay exact in half for all five dyes, even with the
    // negative demon palette. The root transform never changes.
    internal float SeatTurn {get;private init;}
    internal AirPose LookSeated(float radians){
        if(!IsSocial||(~First<Sitting&&~Next<Sitting))return this;
        return this with{SeatTurn=MathF.Round(Math.Clamp(radians,-1.36f,1.36f)*80f)/256f};
    }
    // Camera(yaw+angle) = Camera(yaw) * rotationZ(-angle). Equipment
    // sockets follow the shoulder share, not the extra turn of the head.
    internal Transform3D FollowShoulders(Transform3D at){
        if(SeatTurn==0)return at;
        var turn=new Basis(P.Back,-SeatTurn*3.2f*.42f);
        return new(turn*at.Basis,turn*at.Origin);
    }
    internal P FollowShoulders(P at)=>SeatTurn==0?at:at.Rotated(P.Back,-SeatTurn*3.2f*.42f);
    internal const int PoseCount=(int)Fan+1;
    internal static readonly (SocialPose,SocialPose)[] Links=[
        (Wave,WaveBack),(ClapOpen,Clap),(ShakeLeft,ShakeRight),
        (Bow,DeepBow),(Salute,Bow),(Salute,DeepBow),(Salute,ReturnSalute),
        (ReturnSalute,Nod),(Thank,Bow),(Receive,Thank),(Give,Receive),
        (OpenArms,Give),(OpenArms,Receive),(Pledge,Give),(Explain,Give),
        (Explain,Point),(Explain,OpenArms),(Explain,Think),(Explain,Invite),
        (Point,Teach),(Point,Look),(Point,Form),(Teach,Form),(Mimic,Form),
        (Fist,Form),(Fist,Mimic),(Salute,Fist),(Pray,Heal),(Heal,Comfort),
        (Pray,DeepBow),(Listen,Nod),(Listen,Think),(Listen,Look),(Think,Nod),
        (FoldArms,Think),(FoldArms,Refuse),(Beckon,Invite),(Wave,Beckon),
        (Wave,Cheer),(Cheer,ClapOpen),(Pledge,Salute),(Comfort,Explain),
        (Give,Nod),(Look,Receive),(Form,Heal),
        (LiftCup,Sip),(WindUp,Skim),(Scoop,Skim),(Pluck,Tune),(DipBrush,Write),
        (PlaceStone,Think),(DrawBow,Loose),(RaiseBlade,Cut),(Look,Skyward),(LiftCup,Give)
    ];
    // Preserve the original standing indices, including the 32-frame
    // gap formerly needed to avoid the land atlas's clipping planes.
    static int SocialKey(int index)=>~(index<108?index:index+32);
    static readonly int Tracks=PoseCount-1+Links.Length;
    static readonly int Sitting=PoseCount+4*Tracks+32;
    static readonly int Descent=Sitting+PoseCount+2*Tracks;
    const int SitSteps=8;
    // The original 779 keys (including both seated strips) are unchanged.
    // BakeSocial appends one looping stride and five non-looping clips.
    static readonly int Procession=Descent+SitSteps-1;
    const int WalkSamples=40,StairSamples=49,FoldSamples=33,SleeveSamples=17,InviteSamples=41;
    internal static readonly int SocialFrames=Procession+WalkSamples+2*StairSamples+FoldSamples+SleeveSamples+InviteSamples;
    static AirPose MeetClip(int start,int count,double t,bool loop=false){
        var pose=Track(Procession+start,count,t*(loop?count:count-1),loop);
        return new(~pose.First,~pose.Next,pose.Mix);
    }
    internal static AirPose MeetStride(double cycle,float weight){
        var step=MeetClip(0,WalkSamples,cycle,true);
        return weight>=1?step:new(~0,step.Mix<.5f?step.First:step.Next,weight);
    }
    internal static AirPose MeetStairs(int direction,double t)=>
        MeetClip(WalkSamples+(direction<0?StairSamples:0),StairSamples,t);
    internal static AirPose MeetFold(double t)=>MeetClip(WalkSamples+2*StairSamples,FoldSamples,t);
    internal static AirPose MeetSleeves(double t)=>MeetClip(WalkSamples+2*StairSamples+FoldSamples,SleeveSamples,t);
    internal static AirPose FoundingInvite(double t)=>
        MeetClip(WalkSamples+2*StairSamples+FoldSamples+SleeveSamples,InviteSamples,t);
    // Convert a standing social gesture or cross-fade. A seated pose or
    // descent is already in its correct strip and must not move twice.
    internal AirPose Seated(){
        if(!IsSocial||~First>=Sitting||~Next>=Sitting)return this;
        // The sitting strip has the same named keys and transitions, with
        // three intervals per arc. Preserve time even in reversed links.
        static int Index(int f)=>~f>=140?~f-32:~f;
        int a=Index(First),b=Index(Next);
        if(a<PoseCount&&b<PoseCount)return new(~(Sitting+a),~(Sitting+b),Mix);
        int track=((a<PoseCount?b:a)-PoseCount)/4;
        int start=PoseCount+track*4;
        int k=a<PoseCount?0:a-start+1;
        var (from,to)=track<PoseCount-1?(Rest,(SocialPose)(track+1)):Links[track-PoseCount+1];
        float time=(k+Mix)*.6f;
        int i=Math.Min(2,(int)time);
        int middle=Sitting+PoseCount+track*2;
        return new(~(i==0?Sitting+(int)from:middle+i-1),~(i==2?Sitting+(int)to:middle+i),time-i);
    }
    // Run backwards for rising, starting and ending with both hands at rest.
    internal static AirPose Sit(float amount){
        if(amount<=0)return Social(Rest);
        if(amount>=1)return Social(Rest).Seated();
        float t=amount*SitSteps;
        int i=(int)t;
        return new(~(i==0?0:Descent+i-1),~(i==SitSteps-1?Sitting:Descent+i),t-i);
    }
    internal static AirPose Social(SocialPose pose,float amount=1)=>Social(Rest,pose,amount);
    internal static AirPose Social(SocialPose from,SocialPose to,float t){
        int a=(int)from,b=(int)to;
        if(from==to||t<=0)return new(SocialKey(a),SocialKey(a),0);
        if(t>=1)return new(SocialKey(b),SocialKey(b),0);
        if(to==Rest){(a,b)=(b,a);t=1-t;}
        // Each arm travels on a curve solved for its length. Interpolate
        // between neighbouring samples instead of folding across the torso.
        int start=PoseCount+4*(b-1),steps=5;
        if(a!=0){
            int i=0;
            for(;i<Links.Length;i++){
                var (x,y)=Links[i];
                if(from==x&&to==y)break;
                if(from==y&&to==x){(a,b)=(b,a);t=1-t;break;}
            }
            if(i==Links.Length)return new(SocialKey(a),SocialKey(b),t);
            start=PoseCount+4*(PoseCount-1)+4*i;steps=5;
        }
        float sample=t*steps;
        int k=Math.Min(steps-1,(int)sample);
        return new(SocialKey(k==0?a:start+k-1),SocialKey(k==steps-1?b:start+k),sample-k);
    }
}

internal sealed partial class FlightModels {
    internal sealed class SocialRig:IDisposable {
        readonly Transform3D[] backs;
        readonly P[] palms;
        internal readonly Hands Gloves;
        internal readonly ImageTexture Joints;
        public SocialRig(){
            using var file=GFile.Open("res://Data/SocialMotion.wxa",GFile.ModeFlags.Read)
                ??throw new IOException("缺少交往动作");
            int rows=AirPose.SocialFrames*Rigs;
            if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXSO03"u8)||file.Get32()!=rows||rows>8192*2)
                throw new InvalidDataException("交往动作版本或帧数不符");
            using var zip=new ZLibStream(new MemoryStream(file.GetBuffer((long)file.GetLength()-10)),CompressionMode.Decompress);
            var data=new byte[97*16*rows];
            zip.ReadExactly(data);
            Gloves=new(data,AirPose.SocialFrames,97);
            backs=new Transform3D[rows];palms=new P[rows*2];
            using var reader=new BinaryReader(zip);
            for(int i=0;i<rows;i++){
                int j=i*97*16+2*48;
                P Column(int c)=>new(BitConverter.ToSingle(data,j+c),BitConverter.ToSingle(data,j+c+16),BitConverter.ToSingle(data,j+c+32));
                backs[i]=new(Column(0),Column(4),Column(8),Column(12));
                for(int side=0;side<2;side++)palms[2*i+side]=new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            }
            if(zip.ReadByte()!=-1)throw new InvalidDataException("交往动作握点数不符");
            using var tex=Image.CreateFromData(194,rows/2,false,Image.Format.Rgbaf,data);
            Joints=ImageTexture.CreateFromImage(tex);
        }
        internal Transform3D Back(int rig,AirPose pose){
            int row=rig*AirPose.SocialFrames;
            return pose.FollowShoulders(backs[row+pose.First].InterpolateWith(backs[row+pose.Next],pose.Mix));
        }
        internal P Hand(int rig,AirPose pose,int side){
            int start=rig*AirPose.SocialFrames;
            P At(int k){
                int p=(start+k)*2;
                return side<0?(palms[p]+palms[p+1])*.5f:palms[p+side];
            }
            return pose.FollowShoulders(At(pose.First).Lerp(At(pose.Next),pose.Mix));
        }
        public void Dispose()=>Joints.Dispose();
    }
}

internal sealed partial class FlightStage {
    internal V SocialHand(FlightModels.Figure model,AirPose pose,Basis view,int side=0)=>
        Project(view*meshes.Ground.Social.Hand(model.Rig,pose.LocalSocial,side))*model.Unit;
}
