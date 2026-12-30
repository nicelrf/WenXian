using Godot;
using System.IO.Compression;
using WenXian.Sim;
using GFile=Godot.FileAccess;
using P=Godot.Vector3;
using V=Godot.Vector2;

namespace WenXian.Game;

internal enum FieldCycle { Swim, Distress, Offer, Breathe, Build, Carry, Watch, Rescue, Wait, Salute, Study, Write, Mine, Construct }

internal sealed partial class FlightModels {
    LandRig? land;
    internal LandRig Ground=>land??=new LandRig();
    internal sealed class LandRig : IDisposable {
        internal const int Length=StrideBank.Board+StrideBank.BoardFrames;
        internal const int BreatheFirst=108+(int)FieldCycle.Breathe*8,BreatheEnd=BreatheFirst+8;
        readonly GFile file=GFile.Open("res://Data/GroundModels.wxa",GFile.ModeFlags.Read)
            ??throw new IOException("缺少地面人物模型库");
        readonly ulong[] slots=new ulong[Forms+1];
        readonly Transform3D[] tools=new Transform3D[Rigs*Length],backs=new Transform3D[Rigs*Length];
        readonly Vector4[] seatRows=new Vector4[Rigs*8*32];
        public readonly ArrayMesh[] Props=new ArrayMesh[21];
        public readonly ImageTexture Joints;
        internal readonly Hands LandHands;
        SocialRig? social;
        internal SocialRig Social=>social??=new SocialRig();
        RoadRig? road;
        internal RoadRig Road=>road??=new RoadRig();
        BuilderRig? builder;
        internal BuilderRig Builder=>builder??=new BuilderRig();
        public LandRig(){
            if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXGR01"u8))throw new InvalidDataException("地面骨架格式");
            var data=StrideBank.LandSteps(file.GetBuffer(97*Rigs*StrideBank.Walk*16),Rigs);
            var jointRows=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Vector4>(data);
            for(int rig=0;rig<Rigs;rig++)for(int frame=0;frame<8;frame++)for(int joint=0;joint<32;joint++)
                seatRows[(rig*8+frame)*32+joint]=jointRows[(rig*Length+BreatheFirst+frame)*97+joint*3+2];
            LandHands=new(data,Length,97);
            using var tex=Image.CreateFromData(97,Rigs*Length,false,Image.Format.Rgbaf,data);
            Joints=ImageTexture.CreateFromImage(tex);
            var sockets=StrideBank.Extend(file.GetBuffer(Rigs*StrideBank.Walk*48),2,Rigs,StrideBank.Extra*48);
            static Transform3D ReadFrame(byte[] bytes,int pos){
                P Column(int c)=>new(BitConverter.ToSingle(bytes,pos+c),BitConverter.ToSingle(bytes,pos+c+16),BitConverter.ToSingle(bytes,pos+c+32));
                return new(Column(0),Column(4),Column(8),Column(12));
            }
            for(int i=0;i<tools.Length;i++){
                int local=i%Length;
                if(local<StrideBank.Board)tools[i]=ReadFrame(sockets,(i/Length*StrideBank.Board+local)*48);
                backs[i]=ReadFrame(data,i*97*16+2*48);
            }
            for(int i=0;i<Props.Length;i++){
                int n=checked((int)file.Get32());
                if(n is <3 or >100000)throw new InvalidDataException("道具顶点");
                var v=new P[n];var tint=new Color[n];
                using var b=new BinaryReader(new MemoryStream(file.GetBuffer(n*15)));
                for(int k=0;k<n;k++){v[k]=new(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());tint[k]=Pigment(b);}
                Props[i]=Assemble(v,tint);
            }
            slots[0]=file.GetPosition()+4*Forms;
            for(int i=0;i<Forms;i++)slots[i+1]=slots[i]+file.Get32();
            if(slots[^1]!=file.GetLength())throw new InvalidDataException("地面模型索引");
        }
        internal BinaryReader Open(int id){
            file.Seek(slots[id]);
            int n=checked((int)(slots[id+1]-slots[id]));
            return new(new ZLibStream(new MemoryStream(file.GetBuffer(n),false),CompressionMode.Decompress));
        }
        internal Transform3D Socket(int rig,AirPose pose,bool back=false){
            if(pose.IsSocial)return Social.Back(rig,pose.LocalSocial);
            var data=back?backs:tools;
            int i=rig*Length;
            return data[i+pose.First].InterpolateWith(data[i+pose.Next],pose.Mix);
        }
        internal P Point(int rig,int frame)=>tools[rig*Length+frame].Origin;
        // Measure the visible folded lower body in the actual outfit and LOD.
        // One floor for the loop keeps the seat still while the torso breathes.
        internal float SeatClearance(int rig,ReadOnlySpan<P> positions,ReadOnlySpan<Color> parts,
                                     ReadOnlySpan<V> firstWeights,ReadOnlySpan<V> lastWeights){
            float floor=float.PositiveInfinity;
            for(int i=0;i<positions.Length;i++){
                var p=positions[i];
                if(p.Z>235||parts[i].A8<30)continue;
                var point=new Vector4(p.X,p.Y,p.Z,1);
                var first=firstWeights[i];var last=lastWeights[i];
                int a=(int)first.X,b=(int)first.Y,c=(int)last.X,d=(int)last.Y;
                for(int frame=rig*8;frame<(rig+1)*8;frame++){
                    int row=frame*32;
                    float Z(int weight)=>seatRows[row+(weight>>8)].Dot(point)*(weight&255)/128;
                    floor=Math.Min(floor,Z(a)+Z(b)+Z(c)+Z(d));
                    if(floor<=0)return 0;
                }
            }
            return float.IsFinite(floor)?floor:0;
        }
        public void Dispose(){
            road?.Dispose();social?.Dispose();builder?.Dispose();file.Dispose();Joints.Dispose();
            foreach(var prop in Props)prop.Dispose();
        }
    }
    internal ShaderMaterial LandMaterial(bool crowd,bool social=false){
        var material=new ShaderMaterial{Shader=Skin};
        material.BindTexture(MapUniforms.Joints,social?Ground.Social.Joints:Ground.Joints);
        material.SetShaderParameter(MapUniforms.GroundPose,true);
        material.SetShaderParameter(MapUniforms.Crowd,crowd);
        material.SetShaderParameter(MapUniforms.Water,-100f);
        return material;
    }
    internal float Height(int rig)=>height[rig];
    internal static Vector4 Key(Figure model,AirPose pose,int dye,bool devil){
        int row=model.Rig*(pose.IsSocial?AirPose.SocialFrames:LandRig.Length);
        if(pose.IsSocial)pose=pose.LocalSocial;
        return new(row+pose.First,row+pose.Next,pose.Mix,(devil?-1-dye:dye)+pose.SeatTurn);
    }
}

internal readonly partial record struct AirPose {
    public static AirPose Track(int start,int count,double time,bool loop=true){
        time=loop?(time%count+count)%count:Math.Clamp(time,0,count-1);
        int f=(int)time;
        int next=f+1<count?f+1:loop?0:f;
        return new(start+f,start+next,(float)(time-f));
    }
    public static AirPose Gait(int age,bool moving,int id,double seconds){
        int period=moving?(age switch{0=>20,3=>30,_=>24}):72;
        return Track(moving?72:0,period,seconds*24+id*17d);
    }
    public static AirPose Field(FieldCycle action,double phase)=>action switch{
        FieldCycle.Mine=>Track(204,32,phase),
        FieldCycle.Construct=>Track(0,FlightModels.BuilderRig.Frames,phase),
        _=>Track(108+(int)action*8,8,phase)
    };
}

internal sealed partial class FlightStage {
    static P SeatOffset(FlightModels.Figure model,Basis view,AirPose pose)=>
        !pose.IsSocial&&pose.First is >=FlightModels.LandRig.BreatheFirst and <FlightModels.LandRig.BreatheEnd&&
        pose.Next is >=FlightModels.LandRig.BreatheFirst and <FlightModels.LandRig.BreatheEnd
            ?-view.Z*model.SeatClearance:P.Zero;
    static int Tool(int f,int rig)=>f switch{
        >=StrideBank.Carry and <StrideBank.Board=>1,
        106 or 107=>5+rig/2*2+f-106,
        >=140 and <148=>0,>=148 and <156=>1,>=188 and <196=>2,
        >=196 and <204=>3,>=204 and <236=>4,_=>-1
    };
    internal V Point(FlightModels.Figure model,AirPose pose,Basis view){
        int r=model.Rig;
        float h=meshes.Height(r);
        P point=pose.First switch{
            >=140 and <148=>meshes.Ground.Socket(r,new(146,146,0))*new P(153*h,68*h,0),
            >=196 and <204=>meshes.Ground.Socket(r,new(196,196,0))*new P(0,0,-96*h),
            >=204 and <236=>meshes.Ground.Socket(r,new(225,225,0))*new P(274*h,126*h,0),
            _=>meshes.Ground.Point(r,pose.First).Lerp(meshes.Ground.Point(r,pose.Next),pose.Mix)
        };
        return Project(view*point)*model.Unit;
    }
    internal int DetailCount {get;private set;}
    internal int CrowdCount {get;private set;}
    internal long Triangles {get;private set;}
    void GroundBody(FlightModels.Figure model,Transform3D transform,ImageTexture joints,Vector4 key){
        var body=page.Place(model.Mesh,transform);
        if(body.MaterialOverride is not ShaderMaterial mat||mat.Shader!=meshes.Skin){
            mat=meshes.Material();body.MaterialOverride=mat;
        }
        mat.BindTexture(MapUniforms.Joints,joints);
        mat.SetShaderParameter(MapUniforms.GroundPose,true);
        mat.BindTexture(MapUniforms.Silk,model.Garment);
        mat.SetShaderParameter(MapUniforms.Pose,key);
        mat.SetShaderParameter(MapUniforms.Water,-100f);
        mat.SetShaderParameter(MapUniforms.Darkened,false);
    }
    internal void OnFoot(SpriteBatch batch,FlightModels.Figure model,int dye,bool devil,Wearable? gear,V foot,float size,
                         Basis view,AirPose pose,Transform3D? blade=null,int tint=0,float boat=0,int actorCount=0){
        Begin(foot,size,actorCount:actorCount);
        if(boat>0){
            float rest=boat*boat*(3-2*boat);
            Vessel(Way.Boat,0,view*new Basis(P.Up,(1-rest)*.33f),Math.Max(.001f,rest),
                view*new P(-8*(1-rest),6*(1-rest),-1.5f*(1-rest)));
        }
        if(blade is {} sword){
            sword.Origin+=origin;
            page.Place(meshes.Prop(tint+1),sword).MaterialOverride=meshes.Lacquer;
        }
        var transform=new Transform3D(view.Scaled(P.One*model.Unit),origin+SeatOffset(model,view,pose));
        GroundBody(model,transform,pose.IsSocial?meshes.Ground.Social.Joints:meshes.Ground.Joints,FlightModels.Key(model,pose,dye,devil));
        int rig=model.Rig;
        var scale=P.One*meshes.Height(rig);
        int tool=Tool(pose.First,rig);
        if(tool>=0){
            var at=Transform3D.Identity;
            if(tool>=5){
                if(pose.Next==107&&pose.Mix>.48f)tool=6+rig/2*2;
                // Youth props were baked in model coordinates. Pivot the
                // open covers about the grip, clear of the sleeves.
                var box=meshes.Ground.Props[tool].GetAabb();
                var grip=box.GetCenter();
                var hold=Basis.Identity.Scaled(new P(1.28f,1.15f,1.42f));
                at=new(hold,grip-hold*grip+new P(0,-box.Size.X*.20f,box.Size.Z*.16f));
            }else{
                var hand=meshes.Ground.Socket(rig,pose);
                if(tool==2){
                    var pages=hand.Basis*Basis.Identity.Scaled(new P(1.08f,1.12f,1.30f));
                    at=new(pages.Scaled(scale),hand.Origin+hand.Basis*new P(0,-12,3)*scale.X);
                }else at=new(hand.Basis.Scaled(scale),hand.Origin);
            }
            page.Place(meshes.Ground.Props[tool],transform*at).MaterialOverride=meshes.Lacquer;
        }
        if(gear?.Info.Style==Armory.Gloves)WearLandGloves(gear,transform,rig,pose);
        else if(gear!=null){
            var def=gear.Info;
            var spine=meshes.Ground.Socket(rig,pose,true);
            var mount=new Transform3D(spine.Basis.Scaled(scale),spine.Origin);
            Attach(def,transform*mount);
        }
        people++;DetailCount++;Triangles+=model.Triangles;
        Submit(batch);
    }
    void WearLandGloves(Wearable gear,Transform3D body,int rig,AirPose pose,GroupPage? group=null){
        if(pose.IsSocial)WearGloves(gear,body,rig,pose.LocalSocial,meshes.Ground.Social.Gloves,group);
        else WearGloves(gear,body,rig,pose,meshes.Ground.LandHands,group);
    }
}
