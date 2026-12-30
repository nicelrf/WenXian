using Godot;
using System.IO.Compression;
using WenXian.Sim;
using GFile=Godot.FileAccess;
using V=Godot.Vector2;
using P=Godot.Vector3;

namespace WenXian.Game;

// Palm-local metres. Shared control textures contain offsets for the three
// bowstring anchors and the two types of tassel, sampled on the actual rigs.
internal sealed class ArmedModels : IDisposable {
    internal sealed record Piece(ArrayMesh Mesh,P Tip,bool Flexible);
    readonly Piece?[] pieces=new Piece?[Armory.All.Count];
    public Piece Arrow{get;}
    readonly Transform3D[] mounts=new Transform3D[4*160],arrows=new Transform3D[4*16];
    readonly Transform3D[] hands=new Transform3D[16*(Rows+StrideBank.GuardRows)];
    readonly P[] palms=new P[8*64];
    readonly Transform3D[] steps=new Transform3D[4*24];
    readonly Transform3D[] runs=new Transform3D[8*StrideBank.GuardRows];
    const int Rows=224+10*24;
    readonly ImageTexture shapes;
    readonly ImageTexture joints;
    readonly Transform3D[] chests=new Transform3D[8*Rows];
    readonly Shader skin=new(){Code=FlightModels.SkinCode};
    readonly Shader steel=new(){Code=SteelCode};
    public ArmedModels(){
        using var file=GFile.Open("res://Data/Arsenal.wxa",GFile.ModeFlags.Read)
            ??throw new IOException("缺少持械模型库");
        if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXAR01"u8))throw new InvalidDataException("持械模型格式");
        file.Get32(); // Byte offset of the mesh list, for the offline icon renderer.
        int count=checked((int)file.Get32());
        if(count!=Armory.All.Count(d=>d.Slot==BodySlot.Weapon))throw new InvalidDataException("兵器总数");
        // Decode directly into the final rig buffers, without holding a
        // second growable copy of the entire decompressed weapon library.
        using var input=new ZLibStream(new MemoryStream(file.GetBuffer((long)file.GetLength()-14),false),CompressionMode.Decompress);
        using var data=new BufferedStream(input,32768);
        using var r=new BinaryReader(data);
        var motion=r.ReadBytes(96*8*Rows*16);
        for(int i=0;i<chests.Length;i++){
            int j=i*96*16+96;
            P Column(int c)=>new(BitConverter.ToSingle(motion,j+c),BitConverter.ToSingle(motion,j+c+16),BitConverter.ToSingle(motion,j+c+32));
            chests[i]=new(Column(0),Column(4),Column(8),Column(12));
        }
        motion=StrideBank.Extend(motion,3,8,96*StrideBank.GuardRows*16);
        // Action 9 is free. Bring both hands together, then extend the casting
        // hand. Blend the authored skinning transforms before extracting sockets.
        for(int rig=0;rig<8;rig++){
            int first=rig*(Rows+StrideBank.GuardRows);
            for(int f=0;f<16;f++){
                float mix=Mathf.SmoothStep(4,7,f)*(1-Mathf.SmoothStep(9,15,f));
                for(int n=0;n<96*16;n+=4){
                    float At(int action)=>BitConverter.ToSingle(motion,(first+action*16+f)*1536+n);
                    BitConverter.TryWriteBytes(motion.AsSpan((first+9*16+f)*1536+n),Mathf.Lerp(At(11),At(10),mix));
                }
            }
            for(int row=first;row<first+Rows+StrideBank.GuardRows;row++)
                for(int side=0;side<2;side++)hands[row*2+side]=HandSocket(motion,row,rig+8,side);
        }
        using(var tex=Image.CreateFromData(96,8*(Rows+StrideBank.GuardRows),false,Image.Format.Rgbaf,motion))
            joints=ImageTexture.CreateFromImage(tex);
        P Point()=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        void Matrices(Transform3D[] table){
            for(int i=0;i<table.Length;i++){
                var x=Point();float a=r.ReadSingle();var y=Point();float b=r.ReadSingle();var z=Point();
                table[i]=new(new Basis(x,y,z).Transposed().Orthonormalized(),new(a,b,r.ReadSingle()));
            }
        }
        Matrices(mounts);Matrices(arrows);
        for(int i=0;i<palms.Length;i++)palms[i]=Point();
        Matrices(steps);
        var walk=StrideBank.Read(4,runs.Length*48);
        for(int i=0;i<runs.Length;i++){
            P Col(int off)=>new(BitConverter.ToSingle(walk,48*i+off),BitConverter.ToSingle(walk,48*i+16+off),BitConverter.ToSingle(walk,48*i+32+off));
            runs[i]=new(Col(0),Col(4),Col(8),Col(12));
        }
        using(var tex=Image.CreateFromData(5,64,false,Image.Format.Rgbah,r.ReadBytes(5*64*8)))
            shapes=ImageTexture.CreateFromImage(tex);
        Piece LoadPiece(P tip,bool arrow){
            int n=r.ReadInt32(),corners=r.ReadInt32();
            if(n is <3 or >65535||corners is <3 or >1000000||corners%3!=0)throw new InvalidDataException("兵器网格");
            var xyz=new P[n];var uv=new V[n];var faces=new int[corners];var pigment=new Color[n];
            for(int i=0;i<n;i++)xyz[i]=Point();
            for(int i=0;i<corners;i++){
                faces[i]=r.ReadUInt16();
                if(faces[i]>=n)throw new InvalidDataException("兵器顶点索引");
            }
            for(int i=0;i<n;i++)pigment[i]=Color.Color8(r.ReadByte(),r.ReadByte(),r.ReadByte());
            bool flexible=false;
            if(!arrow)for(int i=0;i<n;i++){
                uv[i]=new(r.ReadByte(),r.ReadByte()/255f);
                flexible|=uv[i].Y!=0;
            }
            using var arrays=new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            using(Variant packed=xyz)arrays[(int)Mesh.ArrayType.Vertex]=packed;
            using(Variant packed=pigment)arrays[(int)Mesh.ArrayType.Color]=packed;
            using(Variant packed=uv)arrays[(int)Mesh.ArrayType.TexUV]=packed;
            using(Variant packed=faces)arrays[(int)Mesh.ArrayType.Index]=packed;
            var mesh=new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
            if(flexible)mesh.CustomAabb=mesh.GetAabb().Grow(.42f);
            return new(mesh,tip,flexible);
        }
        Arrow=LoadPiece(default,true);
        for(int i=0;i<count;i++){
            int key=r.ReadInt32(),style=r.ReadByte(),rank=r.ReadByte(),focus=r.ReadByte();
            string name=System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
            var d=Armory.All[key];
            if(pieces[key]!=null||d.Name!=name||d.Slot!=BodySlot.Weapon||d.Style!=style||rank!=d.Rank||focus!=(int)d.Focus)
                throw new InvalidDataException("图鉴与兵器不符 "+name);
            pieces[key]=LoadPiece(Point(),false);
        }
        if(data.ReadByte()!=-1)throw new InvalidDataException("兵器库尾部");
    }
    // Wrist bones and bind-pose palm centres of the four adult rigs.
    internal static Transform3D HandSocket(byte[] motion,int row,int rig,int side,int width=96){
        int j=row*width*16+(side==0?10:21)*48;
        P Col(int c)=>new(BitConverter.ToSingle(motion,j+c),BitConverter.ToSingle(motion,j+c+16),BitConverter.ToSingle(motion,j+c+32));
        var basis=new Basis(Col(0),Col(4),Col(8));
        P rest=(rig/2) switch{4=>new(99.63f,-7.51f,249.88f),5=>new(95.38f,-7.51f,245.68f),_=>new(98.84f,-7.55f,262.76f)};
        if(side==0)rest.X=-rest.X;
        return new(basis.Orthonormalized(),basis*rest+Col(12));
    }
    internal Transform3D Hand(Vector4 pose,int side)=>hands[(int)pose.X*2+side].InterpolateWith(hands[(int)pose.Y*2+side],pose.Z);
    public Piece Weapon(Pattern weapon)=>pieces[weapon.Key]??throw new InvalidDataException(weapon.Name);
    // Preserve the original spine sockets, including the inverted sword mount.
    // Axes are the local millimetre-to-rig calibration expressed per metre.
    static readonly Transform3D[] carrier=[
        new(new(0,-393,57),new(-292,-40,-262),new(269,-41,-297),new(-107,104,540)),
        new(new(0,-393,57),new(-290,-41,-265),new(271,-41,-295),new(-107,104,540)),
        new(new(0,-347,79),new(273,52,229),new(-213,55,241),new(-3,80,406)),
        new(new(0,-347,79),new(279,50,221),new(-206,56,247),new(-3,80,406)),
        new(new(0,-341,49),new(251,38,261),new(-260,35,245),new(-18,83,421)),
        new(new(0,-341,49),new(251,37,260),new(-260,35,246),new(-18,83,421)),
        new(Basis.Identity.Scaled(P.One*400),P.Zero),
        new(new(0,-347,79),new(281,50,219),new(-227,63,277),new(-3,80,405)),
        new(new(0,-392,89),new(286,53,231),new(-264,71,311),new(-9,81,412))
    ];
    public static Transform3D Carry(Pattern d)=>carrier[d.Style];
    public Transform3D Back(int rig,int action,float frame){
        int row=(rig-8)*Rows+action*16;
        return chests[row+(int)frame].InterpolateWith(chests[row+Math.Min(15,(int)frame+1)],frame-(int)frame);
    }
    public P Palm(int rig,int action,float f){
        int i=(rig-8)*64+(action-10)*16;
        return palms[i+(int)f].Lerp(palms[i+Math.Min(15,(int)f+1)],f-(int)f);
    }
    public Transform3D Mount(int index,float f,bool arrow=false){
        var table=arrow?arrows:mounts;
        int a=(int)f;
        return table[index+a].InterpolateWith(table[index+Math.Min(a+1,15)],f-a);
    }
    static ShaderMaterial Surface(MeshInstance3D node,Shader shader){
        if(node.MaterialOverride is ShaderMaterial m&&m.Shader==shader)return m;
        var mat=new ShaderMaterial{Shader=shader};node.MaterialOverride=mat;return mat;
    }
    public Transform3D Step(int rig,int style,int mode,float f){
        if(mode>=3){
            int start=(rig-8)*StrideBank.GuardRows+(style*3+mode-3)*StrideBank.GuardFrames;
            return runs[start+(int)f].InterpolateWith(runs[start+((int)f+1)%StrideBank.GuardFrames],f-(int)f);
        }
        int figure=rig/2-4;
        int i=figure*24+mode*8;
        return steps[i+(int)f].InterpolateWith(steps[i+(((int)f+1)%8)],f-(int)f);
    }
    internal ShaderMaterial InstancedBody(){
        var mat=new ShaderMaterial{Shader=skin};
        mat.BindTexture(MapUniforms.Joints,joints);return mat;
    }
    internal ShaderMaterial InstancedSteel(){
        var mat=new ShaderMaterial{Shader=steel};
        mat.BindTexture(MapUniforms.Shape,shapes);
        mat.SetShaderParameter(MapUniforms.Crowd,true);return mat;
    }
    internal static Vector4 Pose(FlightModels.Figure body,int dye,bool devil,int action,float f,int mode){
        int row=(body.Rig-8)*(Rows+StrideBank.GuardRows)+(mode>=3?Rows+(action*3+mode-3)*StrideBank.GuardFrames:
            mode>=0?224+action*24+mode*8:16*action);
        int next=mode>=3?((int)f+1)%StrideBank.GuardFrames:mode>=0?((int)f+1)%8:Math.Min(15,(int)f+1);
        return new(row+(int)f,row+next,f-(int)f,devil?-1-dye:dye);
    }
    public void Dress(MeshInstance3D node,FlightModels.Figure body,int dye,bool devil,int action,float f,int mode=-1){
        var mat=Surface(node,skin);
        mat.BindTexture(MapUniforms.Joints,joints);
        mat.BindTexture(MapUniforms.Silk,body.Garment);
        mat.SetShaderParameter(MapUniforms.Pose,Pose(body,dye,devil,action,f,mode));
        mat.SetShaderParameter(MapUniforms.Water,-100f);
        mat.SetShaderParameter(MapUniforms.Darkened,devil);
    }
    internal static Vector4 ShapeKey(Piece item,int figure,float f){
        if(figure<0||!item.Flexible)return new(0,0,-1,0);
        int start=figure*16;
        return new(start+(int)f,start+Math.Min(15,(int)f+1),f-(int)f,0);
    }
    public void Equip(MeshInstance3D node,Piece item,int figure,float f){
        var mat=Surface(node,steel);
        mat.BindTexture(MapUniforms.Shape,shapes);
        var key=ShapeKey(item,figure,f);
        mat.SetShaderParameter(MapUniforms.Frames,new P(key.X,key.Y,key.Z));
    }
    public void Dispose(){
        joints.Dispose();steel.Dispose();skin.Dispose();
        foreach(var p in pieces)p?.Mesh.Dispose();
        Arrow.Mesh.Dispose();shapes.Dispose();
    }
    const string SteelCode="""
        shader_type spatial;
        render_mode unshaded, cull_disabled, fog_disabled;
        uniform sampler2D shape : filter_nearest, repeat_disable;
        uniform vec3 frames;
        uniform bool crowd = false;
        void vertex(){
            vec3 key=crowd?INSTANCE_CUSTOM.xyz:frames;
            if(key.z>=0. && UV.y>0.){
                int anchor=int(round(UV.x));
                VERTEX+=UV.y*mix(texelFetch(shape,ivec2(anchor,int(key.x)),0).xyz,
                                 texelFetch(shape,ivec2(anchor,int(key.y)),0).xyz,key.z);
            }
        }
        void fragment(){
            vec3 n=normalize(cross(dFdx(VERTEX),dFdy(VERTEX)));
            if(n.z<0.) n=-n;
            float fill=max(0.,dot(n,vec3(-.38,.65,.658)));
            float gleam=pow(max(0.,dot(n,vec3(-.18,.36,.915))),22.);
            float rim=pow(1.-clamp(n.z,0.,1.),3.);
            vec3 metal=COLOR.rgb*(.65+.46*fill+.08*n.y);
            ALBEDO=metal+vec3(.82,.94,1.)*(.42*gleam+.10*rim)*(.21+.79*COLOR.g);
        }
        """;
}
