using Godot;
using System.IO.Compression;
using WenXian.Sim;
using GFile=Godot.FileAccess;
using P=Godot.Vector3;
using V=Godot.Vector2;

namespace WenXian.Game;

internal sealed partial class FlightModels {
    // Eight adult and elder rigs. The dedicated strip leaves the existing
    // walking texture below the 8192-row limit on integrated GPUs.
    internal sealed class BuilderRig:IDisposable {
        public const int Frames=48,Strike=17;
        public readonly ImageTexture Joints;
        public readonly Transform3D[] Grips=new Transform3D[8*Frames];
        public readonly ArrayMesh[] Props=new ArrayMesh[5];
        public BuilderRig(){
            using var file=GFile.Open("res://Data/BuilderMotion.wxa",GFile.ModeFlags.Read)
                ??throw new IOException("缺少宗门营造动作");
            if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXBU01"u8))throw new InvalidDataException("营造骨架格式");
            using var zip=new ZLibStream(new MemoryStream(file.GetBuffer((long)file.GetLength()-6)),CompressionMode.Decompress);
            byte[] data=new byte[97*16*Grips.Length];zip.ReadExactly(data);
            using var tex=Image.CreateFromData(97,Grips.Length,false,Image.Format.Rgbaf,data);
            Joints=ImageTexture.CreateFromImage(tex);
            using var reader=new BinaryReader(zip);
            P ReadPoint()=>new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
            for(int i=0;i<Grips.Length;i++){
                var x=ReadPoint();float a=reader.ReadSingle();
                var y=ReadPoint();float b=reader.ReadSingle();
                var z=ReadPoint();float c=reader.ReadSingle();
                Grips[i]=new(new Basis(x,y,z).Transposed(),new P(a,b,c));
            }
            for(int i=0;i<Props.Length;i++){
                int n=reader.ReadInt32();
                if(n is <3 or >100000||n%3!=0)throw new InvalidDataException("营造道具顶点");
                var vertices=new P[n];var tint=new Color[n];
                for(int k=0;k<n;k++){vertices[k]=ReadPoint();tint[k]=Pigment(reader);}
                Props[i]=Assemble(vertices,tint);
            }
            if(zip.ReadByte()!=-1)throw new InvalidDataException("营造动作帧数");
        }
        public void Dispose(){
            Joints.Dispose();
            foreach(var prop in Props)prop.Dispose();
        }
    }
}

internal sealed partial class FlightStage {
    // Solve the bench position once from the impact pose, independently of
    // the swinging mallet. Both share the figure's depth buffer at all angles.
    public V Carpentry(SpriteBatch batch,FlightModels.Figure model,int dye,bool devil,V foot,float size,
                       Basis view,AirPose pose,int stage){
        var rig=meshes.Ground.Builder;
        int row=(model.Rig-8)*FlightModels.BuilderRig.Frames;
        float height=meshes.Height(model.Rig);
        var contact=rig.Grips[row+FlightModels.BuilderRig.Strike]*(new P(188,83,0)*height);
        var grip=rig.Grips[row+pose.First].InterpolateWith(rig.Grips[row+pose.Next],pose.Mix);
        Begin(foot,size);
        var transform=new Transform3D(view.Scaled(P.One*model.Unit),origin);
        GroundBody(model,transform,rig.Joints,new Vector4(row+pose.First,row+pose.Next,pose.Mix,devil?-1-dye:dye));
        int piece=stage switch{0=>1,1 or 4=>2,5=>4,_=>3};
        var stock=new Transform3D(Basis.Identity.Scaled(new P(height,height,contact.Z/195)),contact);
        var hammer=new Transform3D(grip.Basis.Scaled(P.One*height),grip.Origin);
        page.Place(rig.Props[piece],transform*stock).MaterialOverride=meshes.Lacquer;
        page.Place(rig.Props[0],transform*hammer).MaterialOverride=meshes.Lacquer;
        people++;DetailCount++;Triangles+=model.Triangles;
        Submit(batch);
        return foot+Project(view*contact)*(model.Unit*size);
    }
}

public partial class Main {
    void DrawBuilder(Actor a,V foot,float size,int age,double seconds,int stage){
        var look=world.OutfitOf(a);
        float yaw=FaceActor(a,(int)a.Facing*Mathf.Pi/4);
        double sample=seconds*(age==3?20:24);
        var pose=AirPose.Field(FieldCycle.Construct,sample);
        var view=FlightStage.Camera(yaw);
        var model=Sky.Model(look,age);
        var shadow=foot+FlightStage.Project(view*new P(0,-356,0))*(size*model.Unit*(age==3?.94f:1));
        batch.Draw(art.Shade,shadow,size*(stage==0?.22f:.4f),new Color("281a1380"));
        var point=Sky.Carpentry(batch,model,look.Dye,a.Devil,foot,size,view,pose,stage);
        if(a.Id==selected)focusContact=point;
        if(zoom<.48f)return;
        // Heavy strike, driving the joint, light seating tap. Playback,
        // rebounds and shavings all use simulation time, including on pause.
        double frame=sample%FlightModels.BuilderRig.Frames;
        int hit=frame>=36?36:frame>=28?28:FlightModels.BuilderRig.Strike;
        float t=(float)(frame-hit)/8;
        if(t<0||t>=1)return;
        int seed=a.Id+hit+unchecked((int)(sample/FlightModels.BuilderRig.Frames));
        float force=hit==17?1:hit==28?.74f:.49f;
        bool stone=stage is 1 or 4;
        if(stone)batch.Draw(art.Glow,point-new V(0,7*t)*size,size*(.15f+.34f*t),new Color(.91f,.88f,.76f,.46f*(1-t)));
        for(int j=0;j<(stone?8:6);j++){
            uint h=Mix(j,seed);
            float dx=((int)(h%57)-28)*force;
            float dz=(17+(h>>10)%16)*force;
            var place=point+FlightStage.Project(view*new P(dx,(int)(h>>7&15)-7,dz-39*t))*(size*t);
            float width=size*(1-.64f*t)*(stone?.73f:1.42f)*force;
            var dir=new V(width,0).Rotated(j+((h&1)==0?9:-9)*t);
            var chip=dir.Orthogonal()*(stone?.81f:.38f);
            Color paint=stone?j%2==0?new("dacbaa"):new("938a7a"):j%2==0?new("ffd183"):new("b67541");
            batch.SolidQuad(place-dir,place+chip,place+dir,place-chip,new Color(paint,1-t*t));
        }
        batch.Flush();
    }
}