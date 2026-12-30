namespace WenXian.Game;

// Poses in the archive have no viewing direction. The foot contacts, palms,
// back mount and weighted vertices all live in the original Blender axes.
internal readonly partial record struct AirPose(int First,int Next,float Mix){
    public static AirPose Cycle(int start,float phase){
        int i=(int)MathF.Floor(phase);
        return new(start+(i&7),start+((i+1)&7),phase-i);
    }
    public static AirPose Reach(int start,float phase){
        float t=Math.Clamp(phase,0,15);
        return new(start+(int)t,start+Math.Min(15,(int)t+1),t-(int)t);
    }
    public AirPose Toward(int frame,float amount)=>amount<=0?this:new(First,frame,amount);
}
