using Godot;
using System.IO.Compression;
using P=Godot.Vector3;
using V=Godot.Vector2;

namespace WenXian.Game;

// Mesh coordinates and the bind-to-pose transforms are sampled by Blender.
// The same camera, page allocator and depth buffer are shared with flying props.
internal sealed class ManualModels:IDisposable {
    internal readonly record struct Part(ArrayMesh Mesh,Transform3D[] Action,int Faces);
    public readonly Part Jian;
    public readonly Part[] Wolf;
    public readonly ShaderMaterial Surface=new(){Shader=new Shader{Code="""
        shader_type spatial;
        render_mode unshaded, cull_disabled, fog_disabled;
        void fragment(){
            vec3 n=normalize(cross(dFdx(VERTEX),dFdy(VERTEX)));
            if(n.z<0.) n=-n;
            float key=dot(n,normalize(vec3(-.44,.83,.52)));
            float bounce=max(0.,dot(n,vec3(.72,.27,.59)));
            float rim=pow(1.-max(n.z,0.),3.);
            float spec=pow(max(dot(n,normalize(vec3(-.32,.48,1.))),0.),24.);
            vec3 kd=COLOR.rgb;
            vec3 light=mix(vec3(.49,.57,.73),vec3(1.11,1.08,1.02),clamp(key*.75+.41,0.,1.));
            vec3 shine=(.085*bounce+.17*rim)*vec3(.55,.87,1.)+.19*spec;
            if(kd.g>.75 && kd.r<.51)light+=vec3(.33);
            ALBEDO=kd*light+shine*(.16+.84*kd);
        }
        """}};
    public ManualModels(){
        using var file=Godot.FileAccess.Open("res://Data/ManualModels.wxa",Godot.FileAccess.ModeFlags.Read);
        if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXMM01"u8))throw new InvalidDataException("剑阵狼神格式");
        using var stream=new MemoryStream(file.GetBuffer((long)file.GetLength()-6));
        using var reader=new BinaryReader(new ZLibStream(stream,CompressionMode.Decompress));
        if(reader.ReadInt32()!=1||reader.ReadInt32()!=1)throw new InvalidDataException("剑阵模型");
        Jian=ReadPart(reader,1);
        int parts=reader.ReadInt32(),frames=reader.ReadInt32();
        if(parts!=18||frames!=51)throw new InvalidDataException("狼神骨架");
        Wolf=new Part[parts];
        for(int i=0;i<parts;i++)Wolf[i]=ReadPart(reader,frames);
        GD.Print($"MANUAL 3D · Jian {Jian.Faces} · wolf {Wolf.Sum(p=>p.Faces)} triangles · {parts} bones / {frames} frames");
    }
    static Part ReadPart(BinaryReader r,int frames){
        int n=r.ReadInt32();
        if(n is <1 or >50000)throw new InvalidDataException("法相面数异常");
        var pos=new P[n*3];var colors=new Color[n*3];
        P Vector()=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        for(int i=0;i<pos.Length;i+=3){
            var tint=Color.Color8(r.ReadByte(),r.ReadByte(),r.ReadByte());
            for(int k=0;k<3;k++){pos[i+k]=Vector();colors[i+k]=tint;}
        }
        using var a=new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        using(Variant xyz=pos)a[(int)Mesh.ArrayType.Vertex]=xyz;
        using(Variant rgb=colors)a[(int)Mesh.ArrayType.Color]=rgb;
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,a);
        var poses=new Transform3D[frames];
        for(int i=0;i<frames;i++){
            var x=Vector();var dx=r.ReadSingle();var y=Vector();var dy=r.ReadSingle();var z=Vector();var dz=r.ReadSingle();
            poses[i]=new(new Basis(x,y,z).Transposed(),new P(dx,dy,dz));
        }
        return new(mesh,poses,n);
    }
    public void Dispose(){
        foreach(var part in Wolf)part.Mesh.Dispose();
        Jian.Mesh.Dispose();Surface.Shader.Dispose();Surface.Dispose();
    }
}

internal sealed partial class FlightStage {
    ManualModels? manuals;
    WolfKing? wolfKing;
    // Resolve the shared depth cell onto the same sampling grid as nearby map art.
    internal void SubmitSculpt(SpriteBatch batch,float zoom,bool fullDetail=false){
        batch.Flush();
        var dims=page.Picture.GetSize();
        var start=source.Position/dims;
        var region=new PixelArt.Sprite(start,source.End/dims,default,default);
        var half=destination.Size*.5f;
        float unitsPerCellPixel=destination.Size.X/(W*zoom);
        float density=fullDetail?page.Density:Math.Min(page.Density,PixelArt.MapTexelsPerUnit*unitsPerCellPixel);
        int quarters=Math.Max(1,Mathf.RoundToInt(4*density));
        var grid=Color.Color8((byte)(quarters*page.Cols),0,0);
        batch.Oriented(region,destination.Position+half,V.Right*half.X,V.Down*half.Y,grid,26,page.Picture.GetRid());
        batch.Flush();
    }
    internal void Blade(V offset,V heading,float scale,float roll,float depth){
        var models=manuals??=new();
        // The blade axis stays in the ground plane. Roll exposes the two bevels.
        var ground=new Basis(P.Right,new P(0,.6f,-.8f),new P(0,.8f,.6f));
        var yaw=Mathf.Atan2(-heading.Y/.6f,heading.X);
        var view=ground*new Basis(P.Back,yaw)*new Basis(P.Right,roll);
        var at=new Transform3D(view.Scaled(P.One*scale),origin+new P(offset.X,-offset.Y,depth));
        page.Place(models.Jian.Mesh,at).MaterialOverride=models.Surface;
        Triangles+=models.Jian.Faces;
    }
    internal void Wolf(V foot,float size,float sign,float turn,int clip,float phase,bool moving=false,double cycle=0){
        var model=wolfKing??=new();
        const float room=1.38f;
        Begin(foot,size*room,size>1.44f&&current<2);
        var view=new Basis(P.Right,-1.26f)*new Basis(P.Back,-turn);
        var at=new Transform3D(view.Scaled(new P(sign,1,1)/room),origin);
        if(moving){
            clip=3;
            phase=(float)(cycle-Math.Floor(cycle));
        }
        model.Pose(page.Place(model.Mesh,at),clip,phase);
        Triangles+=model.Triangles;
    }
}
