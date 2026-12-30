using Godot;
using System.Text.Json;
using File = Godot.FileAccess;
namespace WenXian.Game;

/// <summary>Real skinned scene. The caller owns the instance through its parent Node3D.</summary>
public sealed class WildRig {
    public const string BasePath="res://Art/GreatWildBeasts/Rigged/";
    public static string Key(int kind)=>kind switch {1=>"boar",4=>"pangolin",6=>"serpent",>=8 and <=17=>WenXian.Sim.World.Scouts[kind-8].Key,_=>throw new ArgumentOutOfRangeException(nameof(kind))};
    public static readonly string[] Clips=["Idle","Travel","Strike","Flinch","Fall","Threat","Special","Rush","Chase","Uncoil","Recoil"];
    public const int Patrol=1, Chase=8, Uncoil=9, Recoil=10;
    public static int Locomotion(bool pursuing)=>pursuing?Chase:Patrol;
    public int ClipCount=>Kind>=8?(Kind==12?10:9):Kind==6?14:12;
    string ClipName(int i)=>Kind==12&&i==9?"StrikeL":i<(Kind==6?11:9)?Clips[i]:
        WenXian.Sim.World.BossArts(Kind)[i-(Kind==6?11:9)].Move.ToString();
    public readonly Node3D Model;
    public readonly Skeleton3D Skeleton;
    public readonly AnimationPlayer Player;
    public readonly float Units;
    public readonly int Kind;
    readonly double[] lengths=new double[14];
    int previous=-1;
    public WildRig(Node3D parent,int kind,WildRig? template=null) {
        Kind=kind;
        string basename=BasePath+Key(kind);
        using var metadata=JsonDocument.Parse(File.GetFileAsString(basename+".json"));
        var meta=metadata.RootElement;
        Units=meta.GetProperty("scale").GetSingle();
        if(template?.Kind==kind)Model=(Node3D)template.Model.Duplicate();
        else Model=ReadModel(basename);
        static Node3D ReadModel(string basename){
            // The export packs a scene from this exact GLB. Source runs can
            // still open the current Blender export directly.
            string baked=basename+".scn";
            if(File.FileExists(baked))return ResourceLoader.Load<PackedScene>(baked).Instantiate<Node3D>();
            using var document=new GltfDocument();
            using var state=new GltfState();
            var result=document.AppendFromBuffer(File.GetFileAsBytes(basename+".glb"),"",state);
            if(result!=Error.Ok)throw new InvalidDataException($"{basename} {result}");
            return (Node3D)document.GenerateScene(state);
        }
        parent.AddChild(Model);
        Skeleton=(Skeleton3D)Model.FindChildren("*","Skeleton3D",true,false).Single();
        Player=(AnimationPlayer)Model.FindChildren("*","AnimationPlayer",true,false).Single();
        if(Skeleton.GetBoneCount()!=meta.GetProperty("bones").GetInt32())throw new InvalidDataException(basename+" bones");
        for(int i=0;i<ClipCount;i++){
            string clip=ClipName(i);
            if(!Player.HasAnimation(clip))throw new InvalidDataException(basename+" "+clip);
            lengths[i]=Player.GetAnimation(clip).Length;
            var expected=meta.GetProperty("clips").GetProperty(clip).GetProperty("seconds").GetDouble();
            if(Math.Abs(lengths[i]-expected)>.005)throw new InvalidDataException(basename+" "+clip+" duration "+lengths[i]);
        }
        Player.CallbackModeProcess=AnimationMixer.AnimationCallbackModeProcess.Manual;
    }
    public double Duration(int action)=>action>=0&&action<ClipCount?lengths[action]:throw new ArgumentOutOfRangeException(nameof(action));
    public void Move(bool pursuing,double elapsedSeconds,float yawRadians){
        int action=Locomotion(pursuing);
        Transition(action,elapsedSeconds/Duration(action),yawRadians,elapsedSeconds);
    }
    public void ResetBlend(){previous=-1;blendStart=null;}
    Transform3D[]? blendStart;
    /// Elapsed seconds must start at zero on changes of gait. Individual clip sampling remains stateless.
    public void Transition(int action,double phase,float yawRadians,double elapsedSeconds){
        double duration=action>=(Kind==6?11:9)?.145:action==3?.086:action==4?.12:.197;
        if(action!=previous){
            blendStart=null;
            if(previous>=0 && elapsedSeconds<duration){
                blendStart=new Transform3D[Skeleton.GetBoneCount()];
                for(int i=0;i<blendStart.Length;i++)blendStart[i]=Skeleton.GetBonePose(i);
            }
        }
        Pose(action,phase,yawRadians);
        if(blendStart==null)return;
        if(elapsedSeconds>=duration){blendStart=null;return;}
        float t=Math.Clamp((float)(elapsedSeconds/duration),0,1);
        for(int i=0;i<blendStart.Length;i++)
            Skeleton.SetBonePose(i,blendStart[i].InterpolateWith(Skeleton.GetBonePose(i),t*t*(3-2*t)));
    }
    public void Pose(int action,double phase,float yawRadians){
        if((uint)action >= (uint)ClipCount)throw new ArgumentOutOfRangeException(nameof(action));
        Model.Basis=new Basis(Vector3.Up,-yawRadians);
        if(previous!=action){Player.Play(ClipName(action));previous=action;}
        double t=action is 0 or 1 or 7 or 8?phase-Math.Floor(phase):Math.Clamp(phase,0,1);
        Player.Seek(t*lengths[action],true);
    }
}
