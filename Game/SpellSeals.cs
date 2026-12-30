using Godot;
using System.IO.Compression;
using WenXian.Sim;
using GFile=Godot.FileAccess;
using V=Godot.Vector2;
using P=Godot.Vector3;

namespace WenXian.Game;

// Only the normal 32-joint map skeleton. Every outfit and every caster
// shares the same texture. 1920 rows still fit exact half-float indices.
internal sealed class SpellSeals {
    const int Width=97,Frames=24,Rows=8*Actor.SpellForms*Frames;
    internal readonly ImageTexture Joints;
    readonly P[] palms=new P[Rows*2];
    internal SpellSeals(){
        using var file=GFile.Open("res://Data/SpellSeals.wxa",GFile.ModeFlags.Read)
            ??throw new IOException("缺少法修动作库");
        if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXSS01"u8))throw new InvalidDataException("法修动作库格式");
        using var stream=new ZLibStream(new MemoryStream(file.GetBuffer((long)file.GetLength()-6),false),CompressionMode.Decompress);
        byte[] data=GC.AllocateUninitializedArray<byte>(Rows*Width*16);
        stream.ReadExactly(data);
        if(stream.ReadByte()!=-1)throw new InvalidDataException("法修动作库帧数");
        for(int i=0;i<Rows;i++){
            int rig=8+i/(Frames*Actor.SpellForms);
            for(int side=0;side<2;side++)
                palms[i*2+side]=ArmedModels.HandSocket(data,i,rig,side,Width).Origin;
        }
        using var image=Image.CreateFromData(Width,Rows,false,Image.Format.Rgbaf,data);
        Joints=ImageTexture.CreateFromImage(image);
    }
    internal static Vector4 Pose(int rig,int form,float phase,int dye,bool devil){
        // The common battle clock puts release at 7/15. The spell library
        // devotes the first 15 intervals to preparation, the final 8 to recovery.
        int first=((rig-8)*Actor.SpellForms+form-1)*Frames;
        float frame=Math.Clamp(phase*15,0,15);
        frame=frame<7?frame*(15f/7):frame+8;
        int k=(int)frame;
        return new(first+k,first+Math.Min(k+1,Frames-1),frame-k,devil?-1-dye:dye);
    }
    internal P Palm(Vector4 key,int side)=>palms[(int)key.X*2+side].Lerp(palms[(int)key.Y*2+side],key.Z);
}

internal sealed partial class FlightStage {
    SpellSeals? spells;
    internal (V Main,V Other) CastSpell(Attire look,int stage,int form,V foot,float size,float yaw,
            bool devil,float phase,SpriteBatch? instances=null,int lod=0){
        var seals=spells??=new SpellSeals();
        var body=Model(look,stage,lod);
        var key=SpellSeals.Pose(body.Rig,form,phase,look.Dye,devil);
        var view=Camera(yaw);
        var basis=view.Scaled(P.One*body.Unit);
        if(instances!=null){
            var group=Wide(instances,foot,size,body,out var center);
            group.Put(meshes,body.Mesh,new Transform3D(basis,center),key,body.Garment,seals:seals.Joints);
            return default;
        }
        Begin(foot,size);
        GroundBody(body,new Transform3D(basis,origin),seals.Joints,key);
        people++;DetailCount++;Triangles+=body.Triangles;
        V Point(int side)=>foot+Project(basis*seals.Palm(key,side))*size;
        V right=Point(0),left=Point(1);
        return form switch{
            2 or 4 or 10=>(left,right),
            5 or 7 or 9=>((right+left)*.5f,left),
            _=>(right,left)
        };
    }
}

