using Godot;
using static System.MathF;
using System.IO.Compression;
using WenXian.Sim;
using P=Godot.Vector3;
using V=Godot.Vector2;

namespace WenXian.Game;

// Blender geometry is in a unit sphere. The optical centre is halfway up
// the depth cell, not at the foot anchor used by the character rigs.
internal sealed class RelicModels:IDisposable {
    internal readonly record struct Part(ArrayMesh Shape,int Faces);
    internal readonly Part[] Pieces=new Part[12];
    internal static readonly StringName Motion="relic_motion";
    internal readonly ShaderMaterial Finish=new(){Shader=new Shader{Code="""
        shader_type spatial;
        render_mode unshaded,cull_disabled,fog_disabled;
        instance uniform vec2 relic_motion;
        void vertex(){
            float f=UV.y;
            float u=relic_motion.x;
            if (relic_motion.y>0.5){
                float a=(.4+.36*sin(u))*sign(VERTEX.x)*smoothstep(0.,.21,f);
                VERTEX.xz=mat2(vec2(cos(a),sin(a)),vec2(-sin(a),cos(a)))*VERTEX.xz;
                NORMAL.xz=mat2(vec2(cos(a),sin(a)),vec2(-sin(a),cos(a)))*NORMAL.xz;
            }else{
                VERTEX.z+=.11*f*sin(u-6.*f+VERTEX.y);
                VERTEX.y+=.052*f*cos(1.3*u-5.*f);
                VERTEX.x+=.049*f*sin(u+VERTEX.y*3.);
            }
        }
        void fragment(){
            vec3 n=normalize(NORMAL);
            if(n.z<0.) n=-n;
            float key=dot(n,normalize(vec3(-.52,.78,.43)));
            float rim=pow(1.-clamp(n.z,0.,1.),2.2);
            float hot=max(dot(n,normalize(vec3(-.35,.54,1.))),0.);
            float sky=max(dot(n,normalize(vec3(.77,.4,.29))),0.);
            vec3 c=COLOR.rgb;
            float metal=1.-step(.45,abs(UV.x-1.));
            float stone=1.-step(.45,abs(UV.x-2.));
            vec3 l=mix(vec3(.37,.39,.58),vec3(1.17,1.13,1.03),smoothstep(-.72,.69,key));
            float band=smoothstep(.13,.34,n.y)-smoothstep(.33,.59,n.y);
            vec3 body=c*l+vec3(.49,.75,1.)*(.062*sky+.08*rim);
            body+=metal*(c*(.38*band-.14)+vec3(.91,.8,.46)*(.42*pow(sky,7.)+.46*pow(hot,10.)));
            body+=stone*(c*(.35*rim+.2*pow(max(-n.y,0.),2.))+.21*vec3(.67,1.,1.)*pow(sky,5.));
            body+=vec3(1.,.98,.92)*pow(hot,38.)*(.09+.62*metal+.67*stone);
            ALBEDO=mix(body,c*1.06,step(2.5,UV.x));
        }
        """}};
    internal RelicModels(){
        using var file=Godot.FileAccess.Open("res://Data/RelicModels.wxa",Godot.FileAccess.ModeFlags.Read);
        if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXRA01"u8))throw new InvalidDataException("法器模型格式");
        using var stream=new MemoryStream(file.GetBuffer((long)file.GetLength()-6));
        using var r=new BinaryReader(new ZLibStream(stream,CompressionMode.Decompress));
        if(r.ReadInt32()!=Pieces.Length)throw new InvalidDataException("法器数量");
        for(int i=0;i<Pieces.Length;i++)Pieces[i]=Read(r);
        GD.Print($"RELIC 3D · {Pieces.Length} models · {Pieces.Sum(p=>p.Faces)} triangles");
    }
    static Part Read(BinaryReader r){
        int n=r.ReadInt32(),count=r.ReadInt32();
        if(n is <3 or >65535||count is <3 or >120000||count%3!=0)throw new InvalidDataException("法器网格");
        var pos=new P[n];var normal=new P[n];var tint=new Color[n];var uv=new V[n];var elements=new int[count];
        for(int i=0;i<n;i++){
            pos[i]=new P(r.ReadInt16(),r.ReadInt16(),r.ReadInt16())/32000;
            var v=new P(r.ReadSByte(),r.ReadSByte(),r.ReadSByte());
            normal[i]=v.LengthSquared()>0?v.Normalized():P.Back;
            tint[i]=Color.Color8(r.ReadByte(),r.ReadByte(),r.ReadByte());
            uv[i]=new(r.ReadByte(),r.ReadByte()/255f);
        }
        for(int i=0;i<count;i++)elements[i]=r.ReadUInt16();
        using var a=new Godot.Collections.Array();
        a.Resize((int)Mesh.ArrayType.Max);
        using(Variant x=pos)a[(int)Mesh.ArrayType.Vertex]=x;
        using(Variant x=normal)a[(int)Mesh.ArrayType.Normal]=x;
        using(Variant x=tint)a[(int)Mesh.ArrayType.Color]=x;
        using(Variant x=uv)a[(int)Mesh.ArrayType.TexUV]=x;
        using(Variant x=elements)a[(int)Mesh.ArrayType.Index]=x;
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,a);
        return new(mesh,count/3);
    }
    public void Dispose(){
        foreach(var piece in Pieces)piece.Shape.Dispose();
        Finish.Shader.Dispose();Finish.Dispose();
    }
}

internal readonly record struct RelicPose(Design Id,V At,float Diameter,float Roll,float Yaw,float Tilt,float Pulse,float Alpha);
internal sealed partial class FlightStage {
    RelicModels? relics;
    internal void Relic(Rid canvas,RelicPose item){
        float units=item.Diameter/104;
        Begin(item.At,Math.Min(5,units*1.95f));
        var library=relics??=new();
        var shape=library.Pieces[item.Id-Design.WindNail];
        var spin=new Basis(P.Back,-item.Roll)*new Basis(P.Right,item.Tilt)*new Basis(P.Up,item.Yaw);
        var node=page.Place(shape.Shape,new(spin.Scaled(P.One*52),origin+P.Up*(Waterline-H/2)));
        node.MaterialOverride=library.Finish;
        node.SetInstanceShaderParameter(RelicModels.Motion,new V(item.Pulse,item.Id==Design.Cicada?1:0));
        Triangles+=shape.Faces;
        var size=new V(W,H)*units;
        RenderingServer.CanvasItemAddTextureRectRegion(canvas,new Rect2(item.At-size*.5f,size),page.Picture.GetRid(),
            source,new Color(1,1,1,item.Alpha));
    }
}

internal sealed partial class AttackEffects {
    internal FlightStage? RelicStage;
    readonly List<RelicPose> castModels=new(8);
    void Sculpt(Design id,V p,float diameter,float roll,float yaw,float tilt,float phase,float alpha){
        if(alpha<.02f||diameter*scale.Y<4)return;
        castModels.Add(new(id,basePoint+p*scale,diameter*scale.Y,roll,yaw,tilt,phase,Sat(alpha)));
    }
    internal void Study(Design d,V center,int view,float phase=-1){
        MapPass(center,1,new Color("acd6be"));
        Glow(V.Zero,new(173,131),new Color("227276"),.52f);
        bool longBody=d is Design.WindNail or Design.VerdictBrush or Design.SunPin;
        var roll=longBody?-.39f:d is Design.Gleam or Design.TwinFish?-.24f:0;
        float yaw=d switch{Design.TideDrum=>-.55f,Design.Summit=>-.51f,Design.ThunderFlags=>.12f,_=>.18f};
        float tilt=d is Design.StarVeil or Design.Summit?.31f:.14f;
        bool movie=phase>=0;
        if(movie){
            yaw+=.64f*Sin((phase-.5f)*PI);
            tilt+=.13f*Cos(phase*Tau);
            roll+=.07f*Sin(phase*Tau);
        }
        float span=longBody?282:d is Design.TwinFish or Design.Gleam?204:224;
        Sculpt(d,V.Zero,movie?span*1.32f:span,roll,yaw+view*1.42f,tilt,movie?phase*9:view+1.1f,1);
    }
    void SubmitRelics(Rid canvas){
        if(RelicStage!=null)foreach(var item in castModels)RelicStage.Relic(canvas,item);
        castModels.Clear();
    }
}
