using Godot;
namespace WenXian.Game;

// String-to-StringName conversions register disposable native handles.
// Keep one name per uniform, and release temporary texture Variants as
// soon as Godot has taken its own reference to the material parameter.
internal static class MapUniforms {
    internal static readonly StringName Joints=new("joints");
    internal static readonly StringName Shape=new("shape");
    internal static readonly StringName Crowd=new("crowd");
    internal static readonly StringName Silk=new("silk");
    internal static readonly StringName Pose=new("pose");
    internal static readonly StringName Water=new("water");
    internal static readonly StringName Darkened=new("darkened");
    internal static readonly StringName Frames=new("frames");
    internal static readonly StringName GroundPose=new("ground_pose");
    internal static readonly StringName RigBase=new("rig_base");
    internal static readonly StringName Shoulders=new("shoulders");
    internal static readonly StringName Field=new("field");
    internal static readonly StringName Eye=new("eye");
    internal static readonly StringName Scale=new("scale");

    // Mesh pages reuse the same material across frames. Retain only its
    // current textures. When the material leaves the pool its key and
    // all these managed references can go away together.
    sealed class Bindings {
        public Texture2D? Bones,Garment,Blade;
    }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ShaderMaterial,Bindings> bound=new();
    internal static void BindTexture(this ShaderMaterial material,StringName name,Texture2D texture){
        if(ReferenceEquals(name,Joints)||ReferenceEquals(name,Silk)||ReferenceEquals(name,Shape)){
            var current=bound.GetValue(material,static _=>new Bindings());
            ref var prior=ref (ReferenceEquals(name,Joints)?ref current.Bones:
                ref (ReferenceEquals(name,Silk)?ref current.Garment:ref current.Blade));
            if(ReferenceEquals(prior,texture))return;
            prior=texture;
        }
        using Variant value=texture;
        material.SetShaderParameter(name,value);
    }
}
