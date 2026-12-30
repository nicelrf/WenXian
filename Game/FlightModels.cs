using Godot;
using System.IO.Compression;
using System.Buffers;
using static System.Buffers.Binary.BinaryPrimitives;
using WenXian.Sim;
using GFile=Godot.FileAccess;
using V=Godot.Vector2;

namespace WenXian.Game;

internal sealed partial class FlightModels : IDisposable {
    const int Rigs=16,Frames=112,Props=54,Forms=1728,Clothes=432;
    readonly GFile file=GFile.Open("res://Data/FlightModels.wxa",GFile.ModeFlags.Read)
        ??throw new IOException("缺少飞行模型库");
    readonly ulong[] offsets=new ulong[Props+Forms+Clothes+1];
    internal sealed class Hands {
        readonly Transform3D[] frames;
        readonly int length;
        public Hands(byte[] data,int length,int width){
            this.length=length;
            frames=new Transform3D[(Rigs-8)*length*2];
            for(int i=0;i<frames.Length;i++){
                int row=i/2+8*length;
                frames[i]=ArmedModels.HandSocket(data,row,row/length,i%2,width);
            }
        }
        public Transform3D At(int rig,AirPose pose,int side){
            int start=(rig-8)*length*2+side;
            return pose.FollowShoulders(frames[start+pose.First*2].InterpolateWith(frames[start+pose.Next*2],pose.Mix));
        }
    }
    internal readonly Hands FlightHands;
    readonly Vector3[] palms=new Vector3[Rigs*Frames];
    readonly Transform3D[] backs=new Transform3D[Rigs*Frames];
    readonly float[] height=new float[Rigs];
    readonly ImageTexture bones;
    internal ImageTexture FlightJoints=>bones;
    readonly Dictionary<int,ArrayMesh> objects=new();
    readonly Dictionary<int,ImageTexture> dyes=new();
    readonly Dictionary<int,Figure> bodies=new();
    // One stamp per possible outfit/LOD. Repeated outfits are common in
    // a large crowd and don't need a per-person hash set insertion.
    readonly int[] lastBody=new int[Forms*3],lastFabric=new int[Clothes];
    int frame=1,seenBodies,seenFabrics;
    internal int LoadedThisFrame{get;private set;}
    internal bool HasBody(Attire look,int age,int lod)=>bodies.ContainsKey(MapWardrobe.Index(look,age)+lod*Forms);
    internal sealed record Figure(ArrayMesh Mesh,ImageTexture Garment,int Rig,float Unit,int Triangles,float SeatClearance);
    internal readonly Shader Skin=new(){Code=SkinCode};
    internal readonly ShaderMaterial Lacquer=new(){Shader=new Shader{Code=LacquerCode}};
    public FlightModels(){
        if(!file.GetBuffer(6).AsSpan().SequenceEqual("WX3D01"u8))throw new InvalidDataException("飞行模型格式");
        var data=file.GetBuffer(96*Rigs*Frames*16);
        FlightHands=new(data,Frames,96);
        using var tex=Image.CreateFromData(96,Rigs*Frames,false,Image.Format.Rgbaf,data);
        bones=ImageTexture.CreateFromImage(tex);
        for(int i=0;i<backs.Length;i++){
            int j=i*96*16+2*48;
            Vector3 Column(int c)=>new(BitConverter.ToSingle(data,j+c),BitConverter.ToSingle(data,j+c+16),BitConverter.ToSingle(data,j+c+32));
            backs[i]=new(Column(0),Column(4),Column(8),Column(12));
            palms[i]=new(file.GetFloat(),file.GetFloat(),file.GetFloat());
        }
        for(int i=0;i<Rigs;i++)height[i]=file.GetFloat();
        offsets[0]=file.GetPosition()+4*(uint)(offsets.Length-1);
        for(int i=1;i<offsets.Length;i++)offsets[i]=offsets[i-1]+file.Get32();
        if(offsets[^1]!=file.GetLength())throw new InvalidDataException("飞行模型目录");
    }
    byte[] Read(int index){
        file.Seek(offsets[index]);
        int count=checked((int)(offsets[index+1]-offsets[index]));
        if(count is <1 or >8000000)throw new InvalidDataException("飞行模型索引 "+index);
        return file.GetBuffer(count);
    }
    BinaryReader Open(int index)=>new(new ZLibStream(new MemoryStream(Read(index),false),CompressionMode.Decompress));
    // Godot copies each packed span into its own array. Dispose only the
    // temporary Variants created here, never the mesh or the array slots.
    static ArrayMesh Assemble(Span<Vector3> xyz,Span<Color> pigment,Span<int> faces=default,
                              Span<Vector3> normals=default,Span<V> a=default,Span<V> b=default){
        using var arrays=new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        using(Variant packed=xyz)arrays[(int)Mesh.ArrayType.Vertex]=packed;
        using(Variant packed=pigment)arrays[(int)Mesh.ArrayType.Color]=packed;
        if(!faces.IsEmpty){
            using(Variant packed=faces)arrays[(int)Mesh.ArrayType.Index]=packed;
            using(Variant packed=normals)arrays[(int)Mesh.ArrayType.Normal]=packed;
            using(Variant packed=a)arrays[(int)Mesh.ArrayType.TexUV]=packed;
            using(Variant packed=b)arrays[(int)Mesh.ArrayType.TexUV2]=packed;
        }
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        return mesh;
    }
    static Color Pigment(BinaryReader data,byte part=255)=>Color.Color8(data.ReadByte(),data.ReadByte(),data.ReadByte(),part);
    public ArrayMesh Prop(int id){
        // Boat and three flying mounts only. All worn items go through ArmedModels.
        if((uint)id>=4)throw new ArgumentOutOfRangeException(nameof(id));
        if(objects.TryGetValue(id,out var known))return known;
        using var reader=Open(id);
        using var data=new MemoryStream();
        reader.BaseStream.CopyTo(data);
        int n=checked((int)data.Length/15);
        var xyz=new Vector3[n];var colors=new Color[n];
        data.Position=0;
        using var f=new BinaryReader(data);
        for(int i=0;i<n;i++){xyz[i]=new(f.ReadSingle(),f.ReadSingle(),f.ReadSingle());colors[i]=Pigment(f);}
        return objects[id]=Assemble(xyz,colors);
    }
    // Decoding is confined to this stage on the render thread. Each span
    // is overwritten fully before upload. Do not submit unused capacity.
    Vector3[] meshPositions=[],meshNormals=[];
    Color[] meshColors=[];
    V[] meshUV=[],meshUV2=[];
    int[] meshIndices=[];
    static Span<T> Output<T>(ref T[] array,int length) where T:unmanaged {
        if(array.Length<length)array=GC.AllocateUninitializedArray<T>((int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)length));
        return array.AsSpan(0,length);
    }
    static void SkipMeshBytes(Stream stream,int count){
        if(count<0)throw new InvalidDataException("地面模型长度");
        Span<byte> scratch=stackalloc byte[4096];
        while(count>0){
            int n=Math.Min(scratch.Length,count);
            stream.ReadExactly(scratch[..n]);count-=n;
        }
    }
    public Figure Body(Attire look,int age,int lod=0){
        int id=MapWardrobe.Index(look,age);
        int cloth=id%Clothes;
        int key=id+lod*Forms;
        if(lastBody[key]!=frame){lastBody[key]=frame;seenBodies++;}
        if(lastFabric[cloth]!=frame){lastFabric[cloth]=frame;seenFabrics++;}
        if(bodies.TryGetValue(key,out var cached))return cached;
        LoadedThisFrame++;
        if(!dyes.TryGetValue(cloth,out var fabric)){
            using var image=new Image();
            if(image.LoadPngFromBuffer(Read(Props+Forms+cloth))!=Error.Ok)throw new InvalidDataException("飞行衣纹 "+cloth);
            fabric=ImageTexture.CreateFromImage(image);
            dyes[cloth]=fabric;
        }
        using var extra=Ground.Open(id);
        int eyes=extra.ReadInt32();
        if(lod>0)SkipMeshBytes(extra.BaseStream,checked(eyes*8));
        if(lod==2){
            int vertices=extra.ReadInt32(),corners=extra.ReadInt32();
            SkipMeshBytes(extra.BaseStream,checked(8+vertices*21+corners*2));
        }
        using var main=lod==0?Open(Props+id):null;
        var f=main??extra;
        int n=f.ReadInt32(),count=f.ReadInt32(),rig=f.ReadInt32();
        float unit=f.ReadSingle();
        if(n is <3 or >65535||count is <3 or >1000000||rig is <0 or >=Rigs||!(unit>0&&unit<1))throw new InvalidDataException("飞行骨架 "+id);
        var xyz=Output(ref meshPositions,n);var normals=Output(ref meshNormals,n);
        var pigment=Output(ref meshColors,n);var indices=Output(ref meshIndices,count);
        var a=Output(ref meshUV,n);var b=Output(ref meshUV2,n);
        // Read one contiguous mesh payload. Calling into zlib per byte and
        // per index stalls the follow camera as a new character enters view.
        int length=21*n+2*count;
        byte[] rented=ArrayPool<byte>.Shared.Rent(length);
        try{
            var payload=rented.AsSpan(0,length);
            f.BaseStream.ReadExactly(payload);
            for(int i=0;i<n;i++){
                var v=payload.Slice(i*21,21);
                xyz[i]=new Vector3(ReadInt16LittleEndian(v),ReadInt16LittleEndian(v[2..]),ReadInt16LittleEndian(v[4..]))/16;
                normals[i]=new Vector3((sbyte)v[6],(sbyte)v[7],(sbyte)v[8]).Normalized();
                pigment[i]=Color.Color8(v[10],v[11],v[12],v[9]);
                a[i]=new(ReadUInt16LittleEndian(v[13..]),ReadUInt16LittleEndian(v[15..]));
                b[i]=new(ReadUInt16LittleEndian(v[17..]),ReadUInt16LittleEndian(v[19..]));
            }
            var corners=payload[(21*n)..];
            for(int i=0;i<count;i++)indices[i]=ReadUInt16LittleEndian(corners[(2*i)..]);
        }finally{ArrayPool<byte>.Shared.Return(rented);}
        // Eyelid vertices are rigidly attached to Head. The unused three
        // influences carry the Blender closed-eye shape key in model space.
        if(lod==0)for(int k=0;k<eyes;k++){
            int i=extra.ReadUInt16();
            if((int)a[i].X%256!=128)throw new InvalidDataException("眼睑骨骼");
            a[i].Y=extra.ReadInt16()/32f;
            b[i]=new Vector2(extra.ReadInt16(),extra.ReadInt16())/32;
        }
        float seat=Ground.SeatClearance(rig,xyz,pigment,a,b)*unit;
        return bodies[key]=new(Assemble(xyz,pigment,indices,normals,a,b),fabric,rig,unit,count/3,seat);
    }
    public Vector3 Palm(Figure f,AirPose pose){
        int k=f.Rig*Frames;
        return palms[k+pose.First].Lerp(palms[k+pose.Next],pose.Mix)*f.Unit;
    }
    public Transform3D Back(Figure f,AirPose pose){
        int k=f.Rig*Frames;
        var frame=backs[k+pose.First].InterpolateWith(backs[k+pose.Next],pose.Mix);
        return new Transform3D(frame.Basis.Scaled(Vector3.One*height[f.Rig]),frame.Origin);
    }
    public ShaderMaterial Material(){
        var mat=new ShaderMaterial{Shader=Skin};
        mat.BindTexture(MapUniforms.Joints,bones);
        return mat;
    }
    public static void Dress(ShaderMaterial mat,Figure f,AirPose pose,int dye,bool devil,float cut){
        int row=f.Rig*Frames;
        mat.BindTexture(MapUniforms.Silk,f.Garment);
        mat.SetShaderParameter(MapUniforms.Pose,new Vector4(row+pose.First,row+pose.Next,pose.Mix,dye));
        mat.SetShaderParameter(MapUniforms.Water,cut);
        mat.SetShaderParameter(MapUniforms.Darkened,devil);
    }
    // MeshInstance3D and its material retain the resources still on screen.
    public void Trim(){
        // Never discard the most recent visible set. Reserve a bounded
        // margin for quick backtracking, removing old entries first.
        if(bodies.Count>seenBodies+160||bodies.Count>80&&(frame&15)==0)
            Prune(bodies,lastBody,seenBodies+160);
        if(dyes.Count>seenFabrics+128||dyes.Count>80&&(frame&15)==0)
            Prune(dyes,lastFabric,seenFabrics+128);
        seenBodies=seenFabrics=LoadedThisFrame=0;frame++;
    }
    void Prune<T>(Dictionary<int,T> pool,int[] seen,int limit){
        foreach(int id in pool.Keys)if(frame-seen[id]>100)pool.Remove(id);
        if(pool.Count<=limit)return;
        for(int age=32;age>0&&pool.Count>limit;age/=2)
            foreach(int id in pool.Keys){
                if(frame-seen[id]>=age)pool.Remove(id);
                if(pool.Count<=limit)return;
            }
    }
    public void Dispose(){
        land?.Dispose();file.Dispose();bones.Dispose();Skin.Dispose();Lacquer.Dispose();
        foreach(var mesh in objects.Values)mesh.Dispose();
        foreach(var f in bodies.Values)f.Mesh.Dispose();
        foreach(var t in dyes.Values)t.Dispose();
    }
    const string LacquerCode="""
        shader_type spatial;
        render_mode unshaded, cull_disabled, fog_disabled;
        void fragment(){ALBEDO=COLOR.rgb;}
        """;
    internal const string SkinCode="""
        shader_type spatial;
        render_mode unshaded, cull_disabled, fog_disabled;
        uniform sampler2D joints : filter_nearest, repeat_disable;
        uniform sampler2D silk : filter_linear, repeat_disable;
        uniform vec4 pose;
        uniform bool ground_pose = false;
        uniform bool crowd = false;
        uniform float rig_base = 0.;
        varying flat vec4 keyframes;
        uniform float water;
        uniform bool darkened;
        varying float level;
        varying float clipped;
        #ifndef ROAD_TALK
        varying flat ivec4 frame_uv;
        #endif
        #ifdef ROAD_TALK
        uniform sampler2D shoulders : filter_nearest, repeat_disable;
        vec4 road_row(int col,int tick,int next_tick){
            return mix(texelFetch(shoulders,ivec2(col,tick),0),
                       texelFetch(shoulders,ivec2(col,next_tick),0),keyframes.z);
        }
        #endif
        vec4 row(int col) {
            #ifdef ROAD_TALK
            // The stride and upper strip share the same 24-sample clock.
            // Never blend the lower body toward a stationary pose.
            int key=int(keyframes.x);
            int step_key=key%48;
            int delta=step_key%24==23?-23:1;
            int tick=int(rig_base)*(textureSize(joints,0).y/16)+268+step_key;
            vec4 gait=mix(texelFetch(joints,ivec2(col,tick),0),
                          texelFetch(joints,ivec2(col,tick+delta),0),keyframes.z);
            if(col<6||(col>=33&&col<54)||(col>=66&&col<87)||col>=96)return gait;
            int arm=col-(col<33?6:col<66?27:48);
            int frame=(int(rig_base)/2-4)*(textureSize(shoulders,0).y/4)+key;
            vec4 half_turn=road_row(arm,frame,frame+delta);
            float weight=keyframes.y*2.;
            if(weight<=1.)return mix(gait,half_turn,weight);
            return mix(half_turn,road_row(arm+48,frame,frame+delta),weight-1.);
            #else
            return mix(texelFetch(joints,frame_uv.xy+ivec2(col,0),0),
                texelFetch(joints,frame_uv.zw+ivec2(col,0),0),keyframes.z);
            #endif
        }
        mat4 bone(float packed_weight) {
            int v=int(round(packed_weight));
            if(v==0)return mat4(0.);
            int col=(v>>8)*3;
            return transpose(mat4(row(col),row(col+1),row(col+2),vec4(0.,0.,0.,1.)))*(float(v&255)/128.);
        }
        #ifndef ROAD_TALK
        // The lower robe and legs have separate joints, even where an
        // outstretched arm overlaps the knees. Turn by skin weight, not height.
        vec2 seated_weights(float packed_weight,float spine) {
            int v=int(round(packed_weight));
            int id=v>>8;
            float w=float(v&255)/128.;
            if(id==2||id==30)return vec2(w*spine,0.);
            if(id>=3&&id<=7)return vec2(w,w*(id==3?.5:id==7?.55:id==6?.83:1.));
            if((id>=8&&id<=10)||(id>=18&&id<=21)||id==29)return vec2(w,0.);
            return vec2(0.);
        }
        mat2 seated_rotation(float angle) {
            float c=cos(angle),s=sin(angle);
            return mat2(vec2(c,s),vec2(-s,c));
        }
        #endif
        void vertex(){
            keyframes=crowd?INSTANCE_CUSTOM:pose;
            #ifndef ROAD_TALK
            if(crowd)keyframes.xy+=vec2(rig_base);
            // Two 97-texel skeletal frames share a social texture scanline.
            // Resolve both addresses once, also when the blend crosses a row.
            ivec2 ticks=ivec2(keyframes.xy);
            bool social_strip=textureSize(joints,0).x==194;
            float glance=0.;
            float bind_z=VERTEX.z;
            frame_uv=ivec4(0,ticks.x,0,ticks.y);
            if(social_strip){
                frame_uv=ivec4((ticks.x&1)*97,ticks.x>>1,(ticks.y&1)*97,ticks.y>>1);
                float dye=round(keyframes.w);
                glance=(dye-keyframes.w)*3.2;
                keyframes.w=dye;
            }
            #endif
            float part=round(COLOR.a*255.);
            mat4 skin=bone(UV.x);
            if(part>=2. && part<=4.){
                if(ground_pose&&!crowd)VERTEX+=vec3(UV.y,UV2)*row(96).x;
            }else{
                skin+=bone(UV.y)+bone(UV2.x)+bone(UV2.y);
            }
            VERTEX=(skin*vec4(VERTEX,1.)).xyz;
            NORMAL=normalize(mat3(skin)*NORMAL);
            #ifndef ROAD_TALK
            if(glance!=0.){
                vec3 pivot=row(96).yzw;
                float spine=smoothstep(339.*pivot.z,421.*pivot.z,bind_z);
                vec2 w=part>=2.&&part<=4.?vec2(1.):
                    seated_weights(UV.x,spine)+seated_weights(UV.y,spine)+
                    seated_weights(UV2.x,spine)+seated_weights(UV2.y,spine);
                if(w.y>0.){
                    mat2 neck=seated_rotation(glance*.58*w.y);
                    VERTEX.xy=pivot.xy+neck*(VERTEX.xy-pivot.xy);
                    NORMAL.xy=neck*NORMAL.xy;
                }
                if(w.x>0.){
                    mat2 shoulders=seated_rotation(glance*.42*w.x);
                    VERTEX.xy=shoulders*VERTEX.xy;
                    NORMAL.xy=shoulders*NORMAL.xy;
                }
            }
            #endif
            level=(MODELVIEW_MATRIX*vec4(VERTEX,0.)).y;
            #ifdef ROAD_TALK
            clipped=1.;
            #else
            if(social_strip)clipped=VERTEX.z+6.;
            else if(ground_pose){
                float frame=mod(keyframes.x,float(textureSize(joints,0).y/16));
                clipped=frame>=108.&&frame<124.?VERTEX.z:frame>=132.&&frame<140.?VERTEX.z+6.:1.;
            }else clipped=mod(keyframes.x,112.)<32.?VERTEX.z:1.;
            #endif
        }
        void fragment(){
            if(level<water||clipped<-.08)discard;
            vec3 n=normalize(NORMAL+vec3(0.,0.,.001));
            if(n.z<0.)n=-n;
            float l=clamp(dot(n,vec3(-.385,.59,.70)),0.,1.);
            float lightness=.739+.32*l+.068*n.y+.043*pow(max(0.,1.-n.z),3.);
            int code=int(round(COLOR.a*255.));
            if(code==1||code==20||code==25||code==22||code==15)lightness=.811+.242*l+.032*n.y;
            if(code>=2&&code<=4)lightness=1.;
            if(code>=5&&code<=7)lightness*=1.14;
            vec3 col=COLOR.rgb*lightness;
            if(code>=30){
                vec2 uv=vec2(COLOR.x,1.-COLOR.y+max(keyframes.w,-1.-keyframes.w)*256./float(textureSize(silk,0).y));
                col=texture(silk,uv).rgb*(lightness+((code==38||code==39)?max(0.,lightness-.945)*.4:0.));
            }
            if(darkened||keyframes.w<0.){
                float v=dot(col,vec3(.30,.57,.13));
                col=mix(mix(vec3(.09,.036,.085),vec3(.69,.19,.12),v*v),col,.23+.53*smoothstep(.7,.92,v));
            }
            ALBEDO=col;
        }
        """;
}
