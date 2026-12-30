using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Value data only. A slot collision can cost a lookup but cannot retain
    // actors from a previous world or keep a retired Godot mesh alive.
    struct WalkingLook {
        public int Id,Seed,Robe,Dye,Birth;
        public int? Founder;
        public bool Woman;
        public Attire Look;
        public long DxBits,DyBits;
        public float Target;
    }
    readonly WalkingLook[] walkingLooks=new WalkingLook[16384];

    // During a queue hold World.Footwork samples the start of the tick,
    // independent of display time. Retain that exact pose while the same
    // immutable journey and same effective clock are in force. Camera,
    // turn, outfit, weapon sockets and actual foot coordinates remain live.
    struct HeldPose {
        public FootLeg? Leg;
        public Trail? Route;
        public long Duration;
        public double Elapsed,Entry;
        public double? WalkedPixels;
        public int Id,Rig,Draw;
        public float Unit;
        public AirPose Pose;
    }
    readonly HeldPose[] waitingPoses=new HeldPose[16384];
    int poseDraw;
    internal void ExpireWaitingPoses(int draw){
        poseDraw=draw;
        // Sweep one small slice at a time, never a whole crowd on tick change.
        int start=(draw&63)*(waitingPoses.Length/64);
        for(int i=start;i<start+waitingPoses.Length/64;i++){
            ref var old=ref waitingPoses[i];
            if(old.Leg!=null&&old.Draw!=draw-1)old=default;
        }
    }
    AirPose WaitingStep(Actor p,int stage,FlightModels.Figure body){
        // The first and last 1.65 ticks include a live transition to rest.
        if(!p.OwnJourney||p.Leg==null||Math.Min(FieldTime-p.Since,p.Until-FieldTime)<1.65)return StepPose(p,stage,body);
        ref var held=ref waitingPoses[p.Id&(waitingPoses.Length-1)];
        long duration=p.Until-p.Since;
        double elapsed=(double)world.Tick-p.Since;
        if(held.Id!=p.Id||!ReferenceEquals(held.Leg,p.Leg)||!ReferenceEquals(held.Route,p.Route)||
           held.Duration!=duration||held.Elapsed!=elapsed||held.Entry!=p.Entry||held.WalkedPixels!=p.Step?.WalkedPixels||
           held.Rig!=body.Rig||held.Unit!=body.Unit){
            held.Id=p.Id;held.Leg=p.Leg;held.Route=p.Route;held.Rig=body.Rig;held.Unit=body.Unit;
            held.Elapsed=elapsed;held.Duration=duration;held.Entry=p.Entry;held.WalkedPixels=p.Step?.WalkedPixels;
            held.Pose=StepPose(p,stage,body);
        }
        held.Draw=poseDraw;
        return held.Pose;
    }

    void DrawWalker(Actor p,V foot,float size,int stage,Attire look,float target,bool group,bool waiting=false){
        int lod=group?(agents.Count>=1200?1:2):0;
        var body=Sky.Model(look,stage,lod);
        var pose=waiting?WaitingStep(p,stage,body):StepPose(p,stage,body);
        float yaw=FaceActor(p,target);
        DrawLandModel(body,look.Dye,foot,size,yaw,pose,p.Devil,p.Wearing(BodySlot.Weapon),group);
    }

    // Called in depth order after the distant-marker check. Only ordinary
    // group walkers without overlays may bypass the other action renderers.
    bool FastWalker(Actor p,V foot,float size,Facing side){
        if(!Grouped(p)||p==referenceWalker||p.Child||!p.Moving||p.Act==Work.Heal||
           p.Mode is not (Way.Road or Way.Field)||p.Guardian!=0||p.Playmate!=0||p.Devil||
           p.Party!=null||p.TalkWith!=0||p.Moment.Kind!=Gesture.None||
           p.QueueMine>=0||p.Cargo.Count!=0||p.BuildingUntil>world.Tick||p.InMine>=0||
           !world.WalkingNow(p)||world.Maps.Length>1&&p.Rank>=2||
           marchers.Count!=0&&marchers.ContainsKey(p.Id)||formation.Count!=0&&formation.ContainsKey(p.Id)||
           socialParts.Count!=0&&socialParts.ContainsKey(p.Id))return false;
        ref var cache=ref walkingLooks[p.Id&(walkingLooks.Length-1)];
        // All inputs to World.OutfitOf, including edits made without advancing
        // time. A change of stage, held item or focus is read every draw.
        bool woman=world.Woman(p.Id);
        int? founder=p.WornRobe==0?world.MemberOf(p)?.Founder:null;
        if(cache.Id!=p.Id||cache.Seed!=world.Seed||cache.Woman!=woman||cache.Robe!=p.WornRobe||
           cache.Dye!=p.RobeDye||cache.Birth!=p.BirthDress||cache.Founder!=founder){
            cache.Id=p.Id;cache.Seed=world.Seed;cache.Woman=woman;cache.Robe=p.WornRobe;
            cache.Dye=p.RobeDye;cache.Birth=p.BirthDress;cache.Founder=founder;
            cache.Look=world.OutfitOf(p);
        }
        var step=p.Step!;
        double dx=step.NextX-step.X,dy=step.NextY-step.Y;
        // Only the geometric bearing is constant for the step. A held or
        // tiny correction consults the preceding rendered turn every time.
        float target;
        if(dx*dx+4*dy*dy>.0025){
            // Atan2 distinguishes +0 and -0 across the half-turn boundary.
            long bx=BitConverter.DoubleToInt64Bits(dx),by=BitConverter.DoubleToInt64Bits(dy);
            if(cache.DxBits!=bx||cache.DyBits!=by){
                cache.DxBits=bx;cache.DyBits=by;
                cache.Target=Bearing(dx,dy,side);
            }
            target=cache.Target;
        }else target=RouteYaw(p,side);
        DrawWalker(p,foot,size,RescueAge(p),cache.Look,target,true,step.Wait&&dx==0&&dy==0);
        rendered.Add((foot,p.Id,false));
        return true;
    }
}
