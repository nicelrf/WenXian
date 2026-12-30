using Godot;
using System.IO.Compression;
using P=Godot.Vector3;

namespace WenXian.Game;

// One indexed surface per wolf. Poses are shared between wolves, while the
// sample on each page node is independent of the others in the same frame.
internal sealed class WolfKing:IDisposable {
    const int Joints=21, Samples=25, Frames=4*Samples;
    static readonly StringName Frame=new("action_frame");
    readonly ImageTexture palette,coat;
    public readonly ArrayMesh Mesh=new();
    public readonly int Triangles;
    readonly Shader skin=new(){Code="""
        shader_type spatial;
        render_mode unshaded, cull_disabled, fog_disabled;
        uniform sampler2D bones : filter_nearest, repeat_disable;
        uniform sampler2D fur : filter_linear_mipmap, repeat_disable;
        uniform float action_frame;

        vec4 row(int column, int frame, float t){
            vec4 a=texelFetch(bones,ivec2(column,frame),0);
            vec4 b=texelFetch(bones,ivec2(column,frame+1),0);
            return mix(a,b,t);
        }
        void vertex(){
            int frame=min(98,int(action_frame));
            float t=action_frame-float(frame);
            int a=int(round(UV2.x));
            int b=int(round(UV2.y));
            vec4 x=mix(row(a,frame,t),row(b,frame,t),COLOR.a);
            vec4 y=mix(row(a+1,frame,t),row(b+1,frame,t),COLOR.a);
            vec4 z=mix(row(a+2,frame,t),row(b+2,frame,t),COLOR.a);
            vec4 p=vec4(VERTEX,1.);
            VERTEX=vec3(dot(x,p),dot(y,p),dot(z,p));
            NORMAL=normalize(vec3(dot(x.xyz,NORMAL),dot(y.xyz,NORMAL),dot(z.xyz,NORMAL)));
        }
        void fragment(){
            vec3 n=normalize(NORMAL);
            vec3 pigment=COLOR.rgb;
            if(UV.x>=0.) pigment*=texture(fur,UV).rgb;
            float key=smoothstep(-.65,.85,dot(n,normalize(vec3(-.34,.83,.62))));
            float edge=pow(1.-clamp(n.z,0.,1.),3.)*smoothstep(-.18,.72,n.y);
            vec3 light=mix(vec3(.67,.71,.8),vec3(1.14,1.13,1.13),key);
            ALBEDO=pigment*light+edge*vec3(.07,.09,.12);
        }
        """};

    public WolfKing(){
        using var file=Godot.FileAccess.Open("res://Data/WolfKing.wxa",Godot.FileAccess.ModeFlags.Read)
            ??throw new IOException("缺少狼神模型");
        if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXWK01"u8))throw new InvalidDataException("狼神模型格式");
        using var stream=new MemoryStream(file.GetBuffer((long)file.GetLength()-6));
        using var reader=new BinaryReader(new BufferedStream(new ZLibStream(stream,CompressionMode.Decompress),65536));
        int count=reader.ReadInt32();
        Triangles=reader.ReadInt32();
        if(count is <3 or >65535||Triangles is <1 or >60000||
           reader.ReadInt32()!=Joints||reader.ReadInt32()!=Frames)throw new InvalidDataException("狼神网格或骨架");
        var positions=new P[count];
        var normals=new P[count];
        var colors=new Color[count];
        var uv=new Vector2[count];
        var joints=new Vector2[count];
        var indices=new int[3*Triangles];
        P Vector()=>new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        for(int i=0;i<count;i++){
            positions[i]=Vector();
            normals[i]=Vector();
            uv[i]=new(reader.ReadSingle(),reader.ReadSingle());
            byte red=reader.ReadByte(),green=reader.ReadByte(),blue=reader.ReadByte();
            int first=reader.ReadByte(),second=reader.ReadByte();
            if(first>=Joints||second>=Joints)throw new InvalidDataException("狼神关节");
            joints[i]=new(3*first,3*second);
            colors[i]=Color.Color8(red,green,blue,reader.ReadByte());
        }
        for(int i=0;i<indices.Length;i++){
            indices[i]=reader.ReadUInt16();
            if(indices[i]>=count)throw new InvalidDataException("狼神顶点");
        }
        var data=reader.ReadBytes(Joints*48*Frames);
        if(data.Length!=Joints*48*Frames)throw new InvalidDataException("狼神动作");
        using var poses=Image.CreateFromData(Joints*3,Frames,false,Image.Format.Rgbaf,data);
        using var paint=new Image();
        int length=reader.ReadInt32();
        if(length is <1 or >8000000||paint.LoadPngFromBuffer(reader.ReadBytes(length))!=Error.Ok)
            throw new InvalidDataException("狼神毛色");
        paint.GenerateMipmaps();
        palette=ImageTexture.CreateFromImage(poses);
        coat=ImageTexture.CreateFromImage(paint);
        using var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        using(Variant v=positions)arrays[(int)Godot.Mesh.ArrayType.Vertex]=v;
        using(Variant v=normals)arrays[(int)Godot.Mesh.ArrayType.Normal]=v;
        using(Variant v=colors)arrays[(int)Godot.Mesh.ArrayType.Color]=v;
        using(Variant v=uv)arrays[(int)Godot.Mesh.ArrayType.TexUV]=v;
        using(Variant v=joints)arrays[(int)Godot.Mesh.ArrayType.TexUV2]=v;
        using(Variant v=indices)arrays[(int)Godot.Mesh.ArrayType.Index]=v;
        Mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles,arrays);
        Mesh.CustomAabb=new Aabb(new P(-103,-55,-8),new P(201,110,111));
        GD.Print($"WOLF KING · {count} vertices · {Triangles} triangles · {Joints} joints / {Frames} frames");
    }
    public void Pose(MeshInstance3D node,int clip,float phase){
        if(node.MaterialOverride is not ShaderMaterial material||material.Shader!=skin){
            material=new ShaderMaterial{Shader=skin};
            material.SetShaderParameter("bones",palette);
            material.SetShaderParameter("fur",coat);
            node.MaterialOverride=material;
        }
        material.SetShaderParameter(Frame,clip*Samples+Math.Clamp(phase,0,1)*(Samples-1));
    }
    public void Dispose(){
        Mesh.Dispose();
        palette.Dispose();
        coat.Dispose();
        skin.Dispose();
    }
}
