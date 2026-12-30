using Godot;
using System.IO.Compression;
using WenXian.Sim;
using GFile=Godot.FileAccess;

namespace WenXian.Game;

// Extra Blender poses, split into packets so an unarmed world need not
// inflate the ten weapon sets. Each gait stores a measured two-step span.
internal static class StrideBank {
    public const int Walk=268,Carry=340,Extra=120,Frames=24,GuardFrames=16,GuardRows=10*3*GuardFrames;
    public const int Board=Walk+Extra,BoardFrames=120;
    public static byte[] LandSteps(byte[] original,int rigs){
        using var file=GFile.Open("res://Data/SwordSteps.wxa",GFile.ModeFlags.Read)
            ??throw new IOException("缺少踏剑动作");
        if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXSW01"u8))throw new InvalidDataException("踏剑格式");
        using var zip=new ZLibStream(new MemoryStream(file.GetBuffer((long)file.GetLength()-6)),CompressionMode.Decompress);
        const int bytes=97*16,rows=Board+BoardFrames;
        using var extra=OpenPacket(1);
        byte[] result=GC.AllocateUninitializedArray<byte>(rigs*rows*bytes);
        for(int r=0;r<rigs;r++){
            Buffer.BlockCopy(original,r*Walk*bytes,result,r*rows*bytes,Walk*bytes);
            extra.ReadExactly(result.AsSpan((r*rows+Walk)*bytes,Extra*bytes));
            zip.ReadExactly(result.AsSpan((r*rows+Board)*bytes,BoardFrames*bytes));
        }
        if(extra.ReadByte()!=-1||zip.ReadByte()!=-1)throw new InvalidDataException("踏剑帧数");
        return result;
    }
    static ZLibStream OpenPacket(int index){
        using var file=GFile.Open("res://Data/Strides.wxa",GFile.ModeFlags.Read)
            ??throw new IOException("缺少步态骨架");
        if(!file.GetBuffer(6).AsSpan().SequenceEqual("WXST01"u8))throw new InvalidDataException("步态格式");
        for(int i=0;i<index;i++){
            uint bytes=file.Get32();
            file.Seek(file.GetPosition()+bytes);
        }
        return new ZLibStream(new MemoryStream(file.GetBuffer(file.Get32()),false),CompressionMode.Decompress);
    }
    public static byte[] Read(int index,int size){
        using var zip=OpenPacket(index);
        byte[] result=new byte[size];zip.ReadExactly(result);
        if(zip.ReadByte()!=-1)throw new InvalidDataException("步态帧数");
        return result;
    }
    public static byte[] Extend(byte[] original,int packet,int count,int extra){
        using var added=OpenPacket(packet);
        int first=original.Length/count;
        byte[] result=GC.AllocateUninitializedArray<byte>(original.Length+count*extra);
        for(int i=0;i<count;i++){
            Buffer.BlockCopy(original,i*first,result,i*(first+extra),first);
            added.ReadExactly(result.AsSpan(i*(first+extra)+first,extra));
        }
        if(added.ReadByte()!=-1)throw new InvalidDataException("步态帧数");
        return result;
    }
    static readonly byte[] spans=Read(0,16*3*4);
    public static float Span(FlightModels.Figure body,Gait style)=>
        BitConverter.ToSingle(spans,(body.Rig*3+(int)style)*4)*body.Unit;
}

internal sealed partial class FlightStage {
    // Map ground is projected at 2:1. Keep the height used by idle figures
    // while matching the projected forward and lateral travel of the boots.
    internal static Basis StepView(float yaw){
        var basis=Camera(yaw);
        basis.X=new(basis.X.X,basis.X.Y*1.25f,basis.X.Z);
        basis.Y=new(basis.Y.X,basis.Y.Y*1.25f,basis.Y.Z);
        return basis;
    }
}

public partial class Main {
    const float BodyScale=1.16f*MapFigureScale;
    double CombatStride(Actor actor,CombatBody body,FlightModels.Figure model,Gait gait){
        double x=body.X-body.PrevX,y=2*(body.Y-body.PrevY);
        double distance=Math.Max(0,body.RunPixels-(1-CombatFraction)*Math.Sqrt(x*x+y*y));
        return distance/(BodyScale*StrideBank.Span(model,gait))+actor.Id%2*.5;
    }
    (Gait Style,double Phase) StepCycle(Actor a,FlightModels.Figure model){
        if(a.Encounter is {Live:{} live} d){
            var b=d.First==a.Id?live.A:live.B;
            var gait=a.Fatigue>=1?Gait.Stroll:Gait.Run;
            double phase=CombatStride(a,b,model,gait);
            return (gait,phase-Math.Floor(phase));
        }
        var (style,pixels)=world.Footwork(a,Math.Min(carry,1));
        // Phase follows the world, never the camera, frame rate or wall time.
        double cycle=pixels/(BodyScale*StrideBank.Span(model,style));
        if(style==Gait.Stroll&&a.Leg is {Style:not Gait.Stroll} leg){
            double at=leg.Limit*Math.Sqrt(2048)/BodyScale;
            cycle+=at/StrideBank.Span(model,leg.Style)-at/StrideBank.Span(model,style);
        }
        // Match the planted foot to the ground when stepping away from a
        // quarry with the weapon still raised towards it.
        if(a.Leg is {Backstep:true})cycle=-cycle;
        cycle+=a.Id%2*.5;
        // Right foot boards, left foot steps off. Offset the whole walking
        // loop by one constant so neither contact needs a last-frame snap.
        if(a.Mode==Way.Sword&&a.Leg is {Flight:>0} ride&&a.OwnJourney){
            double at=ride.FlyFrom;
            double delta=pixels/Math.Sqrt(2048)-at;
            cycle=.5+delta*Math.Sqrt(2048)/(BodyScale*StrideBank.Span(model,style));
            if(style!=ride.Style&&at<ride.Limit){
                double first=(ride.Limit-at)*Math.Sqrt(2048)/BodyScale;
                cycle+=first/StrideBank.Span(model,ride.Style)-first/StrideBank.Span(model,style);
            }
        }
        return(style,cycle-Math.Floor(cycle));
    }
    AirPose StepPose(Actor a,int stage,bool carrying=false){
        int lod=!carrying&&Grouped(a)?agents.Count>=1200?1:2:0;
        var body=Sky.Model(world.OutfitOf(a),stage,lod);
        return StepPose(a,stage,body,carrying);
    }
    AirPose StepPose(Actor a,int stage,FlightModels.Figure body,bool carrying=false){
        var (style,phase)=StepCycle(a,body);
        int start=carrying?StrideBank.Carry+Math.Min(1,(int)style)*24:StrideBank.Walk+(int)style*24;
        var pose=AirPose.Track(start,24,phase*24);
        // Shift the weight from both soles to the leading heel and close
        // the trailing foot on arrival. The walking loop itself stays continuous.
        if(a.Leg!=null&&a.OwnJourney&&a.Encounter==null){
            double dt=Math.Min(FieldTime-a.Since,a.Until-FieldTime);
            if(dt<1.65){
                float blend=Mathf.SmoothStep(0,1.65f,(float)dt);
                int rest=carrying?150:AirPose.Gait(stage,false,a.Id,IdleSeconds).First;
                return new(pose.Mix<.5f?pose.First:pose.Next,rest,1-blend);
            }
        }
        return pose;
    }
}
