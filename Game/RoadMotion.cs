using Godot;
using System.IO.Compression;
using WenXian.Sim;
using GFile=Godot.FileAccess;
using V=Godot.Vector2;
using P=Godot.Vector3;

namespace WenXian.Game;

internal enum RoadPose { Glance, Nod, Back, Explain, Ahead, Scenery, Wave, Promise, Caution, Laugh, Think, Teach }
internal readonly record struct RoadMotion(RoadPose Action,bool Left,float Amount) {
    internal const int Rows=48,PerRig=((int)RoadPose.Teach+1)*2*Rows;
    // Instance custom data has half precision. Pack two small integer
    // indices together and keep both interpolation weights independent.
    internal int Key(int frame)=>((int)Action*2+(Left?1:0))*Rows+frame-StrideBank.Walk;
    internal Vector4 Key(AirPose pose,int dye)=>new(Key(pose.First),Amount,pose.Mix,dye);
}

internal sealed partial class FlightModels {
    internal sealed class RoadRig:IDisposable {
        const int Count=RoadMotion.PerRig*4;
        internal readonly Shader Shader=new(){Code="#define ROAD_TALK\n"+SkinCode};
        internal readonly ImageTexture Joints;
        readonly Transform3D[] back=new Transform3D[Count*2],hands=new Transform3D[Count*4];
        public RoadRig(){
            using var file=GFile.Open("res://Data/RoadTalk.wxa",GFile.ModeFlags.Read)
                ??throw new IOException("缺少同行动作");
            if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXRT01"u8)||file.Get32()!=Count)
                throw new InvalidDataException("同行动作版本或帧数不符");
            using var zip=new ZLibStream(new MemoryStream(file.GetBuffer((long)file.GetLength()-10)),CompressionMode.Decompress);
            byte[] data=new byte[Count*96*16];zip.ReadExactly(data);
            if(zip.ReadByte()!=-1)throw new InvalidDataException("同行动作帧数不符");
            using var image=Image.CreateFromData(96,Count,false,Image.Format.Rgbaf,data);
            Joints=ImageTexture.CreateFromImage(image);
            Transform3D Bone(int offset){
                P Col(int i)=>new(BitConverter.ToSingle(data,offset+i),BitConverter.ToSingle(data,offset+i+16),
                    BitConverter.ToSingle(data,offset+i+32));
                return new(Col(0),Col(4),Col(8),Col(12));
            }
            for(int k=0;k<Count*2;k++){
                int offset=k*48*16;
                back[k]=Bone(offset);
                P palm=(k/(2*RoadMotion.PerRig)) switch{
                    0=>new(99.63f,-7.51f,249.88f),1=>new(95.38f,-7.51f,245.68f),_=>new(98.84f,-7.55f,262.76f)};
                for(int side=0;side<2;side++){
                    var hand=Bone(offset+(side==0?24:36)*16);
                    hand.Origin=hand*new P(side==0?-palm.X:palm.X,palm.Y,palm.Z);
                    hands[k*2+side]=hand;
                }
            }
        }
        // Equipment uses the same two blends as the skinning pass. Open
        // robes and unsplit robes share upper bones but keep their own gait.
        internal Transform3D Mount(int rig,AirPose stride,RoadMotion motion,Transform3D baseFrame,int side=-1){
            int first=(rig/2-4)*RoadMotion.PerRig;
            Transform3D Socket(int frame,int layer){
                int k=2*(first+motion.Key(frame))+layer;
                return side<0?back[k]:hands[2*k+side];
            }
            Transform3D At(int layer)=>Socket(stride.First,layer).InterpolateWith(Socket(stride.Next,layer),stride.Mix);
            float w=motion.Amount*2;
            return w<=1?baseFrame.InterpolateWith(At(0),w):At(0).InterpolateWith(At(1),w-1);
        }
        public void Dispose(){Joints.Dispose();Shader.Dispose();}
    }
    internal ShaderMaterial RoadMaterial(int rig){
        var result=new ShaderMaterial{Shader=Ground.Road.Shader};
        result.BindTexture(MapUniforms.Joints,Ground.Joints);
        result.BindTexture(MapUniforms.Shoulders,Ground.Road.Joints);
        result.SetShaderParameter(MapUniforms.RigBase,(float)rig);
        result.SetShaderParameter(MapUniforms.GroundPose,true);
        result.SetShaderParameter(MapUniforms.Water,-100f);
        return result;
    }
}

internal sealed partial class FlightStage {
    void WarmRoadActors(FlightModels.Figure model,Transform3D at){
        var motion=new RoadMotion(RoadPose.Glance,false,.7f);
        warmPage!.Put(meshes,model.Mesh,at,motion.Key(new(StrideBank.Walk,StrideBank.Walk+1,0),0),
            model.Garment,roadRig:model.Rig);
    }
    private void RoadBody(FlightModels.Figure model,int dye,Wearable? gear,Transform3D at,
                          AirPose stride,RoadMotion motion,GroupPage? group){
        int rig=model.Rig;
        var key=motion.Key(stride,dye);
        var ground=meshes.Ground;
        if(group!=null)group.Put(meshes,model.Mesh,at,key,model.Garment,roadRig:rig);
        else{
            var node=page.Place(model.Mesh,at);
            if(node.MaterialOverride is not ShaderMaterial shader||shader.Shader!=ground.Road.Shader){
                shader=meshes.RoadMaterial(rig);node.MaterialOverride=shader;
            }
            shader.SetShaderParameter(MapUniforms.RigBase,(float)rig);
            shader.BindTexture(MapUniforms.Silk,model.Garment);
            shader.SetShaderParameter(MapUniforms.Pose,key);
        }
        if(gear==null)return;
        var def=gear.Info;
        if(def.Style==Armory.Gloves){
            for(int side=0;side<2;side++){
                var baseFrame=ground.LandHands.At(rig,stride,side);
                Attach(def,at*ground.Road.Mount(rig,stride,motion,baseFrame,side),group);
            }
        }else{
            var back=ground.Road.Mount(rig,stride,motion,ground.Socket(rig,stride,true));
            back.Basis=back.Basis.Scaled(P.One*meshes.Height(rig));
            Attach(def,at*back,group);
        }
    }
    internal void RoadWalker(SpriteBatch batch,FlightModels.Figure model,int dye,Wearable? gear,
                             V foot,float size,Basis view,AirPose stride,RoadMotion motion){
        Begin(foot,size);
        RoadBody(model,dye,gear,new(view.Scaled(P.One*model.Unit),origin),stride,motion,null);
        people++;DetailCount++;Triangles+=model.Triangles;
        Submit(batch);
    }
}
