using System.Text.Json.Serialization;

namespace WenXian.Sim;

public enum MeetPose { Rise,Walk,Salute,Stand,Sit }
public readonly record struct MeetMotion(double X,double Y,double FaceX,double FaceY,MeetPose Pose,double Progress){
    public bool Boat {get;init;}
    public bool LightStep {get;init;}
    public double Lift {get;init;}
    public double Walked {get;init;}
    public int Stair {get;init;}
    public double StairProgress {get;init;}
    public double StairLineY {get;init;}
}

public readonly record struct MeetFoot(double X,double Y){
    internal static MeetFoot At((int X,int Y) pos)=>new(pos.X,pos.Y);
    internal double Gap(MeetFoot p){
        double x=X-p.X,y=2*(Y-p.Y);return Math.Sqrt(x*x+y*y);
    }
    internal MeetFoot Blend(MeetFoot p,double t)=>t<=0?this:t>=1?p:new(X+(p.X-X)*t,Y+(p.Y-Y)*t);
    internal MeetMotion Face(MeetFoot to,MeetPose pose,double fraction,double walked=0){
        double len=Gap(to);
        return new(X,Y,len>.001?(to.X-X)/len:0,len>.001?(to.Y-Y)/len:.5,pose,fraction){Walked=walked};
    }
    internal MeetMotion Turn(MeetFoot from,MeetFoot to,double t){
        double start=Math.Atan2(2*(from.Y-Y),from.X-X),end=Math.Atan2(2*(to.Y-Y),to.X-X);
        double angle=start+Math.IEEERemainder(end-start,Math.Tau)*t*t*(3-2*t);
        return new(X,Y,Math.Cos(angle),.5*Math.Sin(angle),MeetPose.Stand,t);
    }
}

// One shared phase clock. Paths are derived from the reserved berths and
// the actual final foot positions, so loading never needs a fresh draw.
public sealed class MeetRite {
    public bool Leaving;
    public int First,Second,Rank,Winner;
    public long Since,Until;
    public string Phase="";
    public MeetFoot FromA,FromB;
    [JsonIgnore] internal MeetRoute A=null!,B=null!;
    [JsonIgnore] internal MeetApproach LaneA=null!,LaneB=null!;
    public int DelayA,DelayB;
    internal int Duration=>Phase switch{
        "整衣" or "落座"=>16,
        "行礼" or "还礼"=>13,
        "收势"=>3+(int)Math.Ceiling(Math.Max(FromA.Gap(A.Mark),FromB.Gap(B.Mark))/4),
        "上阶" or "下阶"=>12,
        "转向" or "转身"=>5,
        "离席" or "归席"=>Math.Max(LaneA.End,LaneB.End),
        "候场"=>World.Year,
        "就位"=>Math.Max(LaneA.StepTicks,LaneB.StepTicks),
        "登台" or "退台"=>Math.Max(A.Stage.End,B.Stage.End),
        _=>0
    };
}

internal sealed class MeetLane {
    readonly MeetFoot[] points;
    readonly double distance;
    readonly int ticks;
    internal int Delay;
    internal int End=>Delay+ticks;
    internal MeetFoot Start=>points[0];
    internal MeetFoot Target=>points[^1];
    internal MeetFoot FirstTurn=>points[1];
    internal MeetFoot Ahead=>new(2*Target.X-points[^2].X,2*Target.Y-points[^2].Y);
    internal MeetLane(bool leaving,params MeetFoot[] route){
        if(leaving)Array.Reverse(route);
        points=route;
        for(int i=1;i<points.Length;i++)distance+=points[i].Gap(points[i-1]);
        // 35 projected pixels per second, with two ticks for easing.
        ticks=Math.Max(1,(int)Math.Ceiling(distance/3.5)+2);
    }
    internal MeetFoot Point(double time,out MeetFoot face,out double walked){
        if(time>=End){face=Ahead;walked=distance;return Target;}
        double t=Math.Clamp((time-Delay)/ticks,0,1);
        // Ease the first and last steps, with a constant cruising gait.
        double ramp=Math.Min(.22,2d/ticks),s=Math.Min(t,1-t);
        double run=(s<ramp?s*s/(2*ramp):s-ramp/2)/(1-ramp);
        double left=walked=distance*(t<.5?run:1-run);
        for(int i=1;i<points.Length;i++){
            var p=points[i-1];face=points[i];
            double length=p.Gap(face);
            if(length<.001)continue;
            if(left<length)return p.Blend(face,left/length);
            left-=length;
        }
        face=Target;return Target;
    }
    internal MeetMotion At(double time,MeetFoot arrive){
        var foot=Point(time,out var face,out var walked);
        if(time>=End||time<Delay)return foot.Face(time>=End?arrive:FirstTurn,MeetPose.Stand,1,walked);
        return foot.Face(face,MeetPose.Walk,(time-Delay)/ticks,walked);
    }
}

internal sealed class MeetRoute(MeetFoot seat,MeetFoot bottom,MeetFoot top,MeetFoot mark,MeetLane stage){
    internal readonly MeetFoot Seat=seat,Bottom=bottom,Top=top,Mark=mark;
    internal MeetLane Stage=stage;

    // Four individual treads. Rise early on ascent and transfer weight
    // before dropping to the next tread on descent. Only the feet change
    // elevation here. The renderer adds the walker's leg articulation.
    internal MeetMotion Stairs(bool leaving,double t){
        var start=leaving?Top:Bottom;var target=leaving?Bottom:Top;
        double step=t*4,n=Math.Floor(step),u=step-n;
        double height=Math.Clamp((u-(leaving?.36:.05))/.59,0,1);
        height=height*height*(3-2*height);
        double x=start.X+(target.X-start.X)*t;
        double y=start.Y+(target.Y-start.Y)*(n+height)/4;
        return new(x,y,Math.Sign(target.X-start.X),0,MeetPose.Walk,t){
            Stair=leaving?-1:1,StairProgress=t,StairLineY=start.Y+(target.Y-start.Y)*t,Walked=start.Gap(target)*t
        };
    }
}

public sealed partial class World {
    public bool InMeetRite(Actor p)=>MeetRiteFor(p)!=null;
    public bool MeetProcession(Actor a,double carry,out MeetMotion motion){
        motion=default;
        if(MeetRiteFor(a) is not {} r||MeetAt(Area[a.Site]) is not {} m||a.Site!=m.Site)return false;
        motion=RiteMotion(m,r,a.Id==r.First,Tick+Math.Clamp(carry,0,1)-r.Since);
        return true;
    }
    MeetMotion RiteMotion(MeetWorld m,MeetRite r,bool first,double age){
        var own=first?r.A:r.B;var other=first?r.B:r.A;
        var site=Sites[m.Site];var center=new MeetFoot(site.X,site.Y);
        double t=Math.Clamp(age/r.Duration,0,1);
        var lane=first?r.LaneA:r.LaneB;
        switch(r.Phase){
            case "整衣":return own.Seat.Face(center,MeetPose.Rise,t);
            case "离席":case "归席":return lane.At(age);
            case "候场":return lane.Hold.Face(center,MeetPose.Stand,1);
            case "就位":return lane.ToStair(age);
            case "上阶":case "下阶":return own.Stairs(r.Leaving,t);
            case "登台":return own.Stage.At(age,other.Stage.Point(age,out _,out _));
            case "收势":{
                // Face the opponent throughout the backstep. Start at the
                // real last impact, decelerate and plant both feet before bowing.
                double u=t*(2-t);
                var from=first?r.FromA:r.FromB;
                var at=from.Blend(own.Mark,u);
                var target=(first?r.FromB:r.FromA).Blend(other.Mark,u);
                double distance=from.Gap(own.Mark);
                return at.Face(at.Gap(target)<.001?other.Mark:target,
                    distance>.001?MeetPose.Walk:MeetPose.Stand,t,distance*u);
            }
            case "行礼":case "还礼":return own.Mark.Face(other.Mark,MeetPose.Salute,t);
            case "转向":return own.Mark.Turn(other.Mark,own.Stage.FirstTurn,t);
            case "退台":return own.Stage.At(age,own.Bottom);
            case "转身":return own.Seat.Turn(lane.ArrivalFacing,center,t);
            case "落座":return own.Seat.Face(center,MeetPose.Sit,t);
            default:throw new InvalidDataException("大会进退场动作缺失");
        }
    }
    // Check pending moves too, including the partner waiting for the
    // common stair phase. No movement is changed at render time.
    static double RiteClearance(MeetLane a,MeetLane b){
        double nearest=double.PositiveInfinity;
        for(double t=0;t<=Math.Max(a.End,b.End);t+=.5)
            nearest=Math.Min(nearest,a.Point(t,out _,out _).Gap(b.Point(t,out _,out _)));
        return nearest;
    }
    static void YieldAisle(MeetLane a,MeetLane b){
        const int gap=23;
        if(RiteClearance(a,b)>=gap)return;
        int limit=Math.Max(a.End,b.End)+4;
        int da=0,db=0;double best=0;
        for(int delay=2;delay<=limit;delay+=2)for(int side=0;side<2;side++){
            a.Delay=side==0?delay:0;b.Delay=side==1?delay:0;
            double distance=RiteClearance(a,b);
            if(distance>=gap)return;
            if(distance>best){best=distance;da=a.Delay;db=b.Delay;}
        }
        a.Delay=da;b.Delay=db;
    }
    // Work in the unprojected arena plane. Preserve the attack axis,
    // giving north/south pairs extra room in the foreshortened view.
    internal static (MeetFoot A,MeetFoot B) MeetSaluteMarks(MeetFoot center,MeetFoot a,MeetFoot b,int firstSide){
        double gap=a.Gap(b);
        double x=gap==0?firstSide:(a.X-b.X)/gap,y=gap==0?0:2*(a.Y-b.Y)/gap;
        double half=30+8*y*y;
        if(gap>=2*half)return (a,b);
        // Clip the midpoint to the intersection of the two allowed disks.
        // At the rim the inside fighter takes the longer step.
        const double radius=MeetStageRadius-1;
        var mid=a.Blend(b,.5);
        double dx=mid.X-center.X,dy=2*(mid.Y-center.Y);
        double limit=Math.Sqrt(radius*radius-half*half);
        double across=Math.Clamp(dy*x-dx*y,-limit,limit);
        double room=Math.Max(0,Math.Sqrt(radius*radius-across*across)-half);
        double along=Math.Clamp(dx*x+dy*y,-room,room);
        MeetFoot Mark(double s)=>new(center.X+x*s-y*across,center.Y+(y*s+x*across)*.5);
        return (Mark(along+half),Mark(along-half));
    }
    void PlanMeetRite(MeetWorld m,MeetRite r){
        var site=Sites[m.Site];var center=new MeetFoot(site.X,site.Y);
        var seatA=MeetFoot.At(MeetDock(m.Site,r.First));var seatB=MeetFoot.At(MeetDock(m.Site,r.Second));
        bool swap=seatA.X>seatB.X||seatA.X==seatB.X&&seatA.Y>seatB.Y;
        int dx=swap?MeetMarkOffset:-MeetMarkOffset;
        var a=new MeetFoot(center.X+dx,center.Y);var b=new MeetFoot(center.X-dx,center.Y);
        if(r.Leaving)(a,b)=MeetSaluteMarks(center,r.FromA,r.FromB,Math.Sign(dx));
        // Both contestants use the stairs on their own side. In a shared
        // stairway keep one file on each half, ordered by approach angle.
        bool sameSide=Math.Sign(seatA.X-center.X)==Math.Sign(seatB.X-center.X);
        bool north=(seatA.Y-center.Y)*Math.Abs(seatB.X-center.X)<(seatB.Y-center.Y)*Math.Abs(seatA.X-center.X);
        double lane=sameSide?(north?-7.5:7.5):0;
        MeetLane Stage(MeetFoot top,MeetFoot mark,MeetFoot? bend=null){
            var lip=new MeetFoot(top.X-Math.Sign(top.X-center.X)*11,top.Y);
            return bend is {} turn?new(r.Leaving,top,lip,turn,mark):new(r.Leaving,top,lip,mark);
        }
        MeetRoute Plan(MeetFoot seat,MeetFoot mark,double offset){
            int side=Math.Sign(seat.X-center.X);
            var bottom=new MeetFoot(center.X+side*165,center.Y+9+offset);
            var top=new MeetFoot(center.X+side*143,center.Y+offset);
            return new(seat,bottom,top,mark,Stage(top,mark));
        }
        r.A=Plan(seatA,a,lane);
        r.B=Plan(seatB,b,-lane);
        r.LaneA=new(this,m,r.First,r.A,r.Leaving){Delay=r.DelayA};
        r.LaneB=new(this,m,r.Second,r.B,r.Leaving){Delay=r.DelayB};
        // Detours are confined to the stone surface, never to the edge
        // or audience. A shorter path gets priority among safe alternatives.
        var directA=r.A.Stage;var directB=r.B.Stage;
        if(RiteClearance(directA,directB)>=26)return;
        int cost=int.MaxValue;
        for(int i=0;i<16;i++){
            double angle=i*Math.PI/8;
            var bend=new MeetFoot(center.X+Math.Cos(angle)*78,center.Y+Math.Sin(angle)*39);
            for(int side=0;side<2;side++){
                var left=side==0?Stage(r.A.Top,a,bend):directA;
                var right=side==1?Stage(r.B.Top,b,bend):directB;
                int duration=left.End+right.End;
                if(duration>=cost||RiteClearance(left,right)<26)continue;
                cost=duration;r.A.Stage=left;r.B.Stage=right;
            }
        }
        if(cost==int.MaxValue)YieldAisle(directA,directB);
    }
    void BeginMeetRite(MeetWorld m,MeetBout match,Actor a,Actor b,bool leaving){
        if(IsPossessed(a)||IsPossessed(b)){
            ReleasePossession();PossessionNote="大会选手登台，附身结束，仅可观战";
        }
        var r=m.Rite=new MeetRite{First=a.Id,Second=b.Id,Rank=m.LastRank,Winner=match.Winner,Leaving=leaving,
            FromA=new(a.X,a.Y),FromB=new(b.X,b.Y)};
        PlanMeetRite(m,r);
        SetRitePhase(m,r,leaving?"收势":"整衣");
    }
    void SetRitePhase(MeetWorld m,MeetRite r,string phase){
        if(phase is "离席" or "归席")SeparateApproach(m,r);
        r.Phase=phase;r.Since=Tick;r.Until=Tick+r.Duration;
        void Begin(Actor a){
            a.Step=null;a.MeetWaiting=true;
            Set(a,Work.Rest,r.Duration,"斗法大会 · "+phase);
        }
        Begin(Get(r.First)!);Begin(Get(r.Second)!);
        CommitRiteFeet(m,r);
    }
    void CommitRiteFeet(MeetWorld m,MeetRite r){
        void Move(Actor a,bool first){
            var p=RiteMotion(m,r,first,Tick-r.Since);
            a.X=a.FromX=a.ToX=p.X;a.Y=a.FromY=a.ToY=p.Y;
            a.Facing=Motion.Direction(p.FaceX,p.FaceY,a.Facing);
        }
        Move(Get(r.First)!,true);Move(Get(r.Second)!,false);
    }
    void CancelMeetRite(MeetWorld m,int invalid){
        if(m.Rite is not {} r)return;
        m.Rite=null;
        if(Get(invalid==r.First?r.Second:r.First) is {} other)SeatAfterRite(other);
        if(!r.Leaving)m.LastRank=1-r.Rank;
        m.NextBout=Tick+1;
    }
    void AdvanceMeetRite(MeetWorld m){
        var r=m.Rite!;
        if(Tick<r.Until){CommitRiteFeet(m,r);return;}
        var a=Get(r.First)!;var b=Get(r.Second)!;
        switch(r.Phase){
            case "整衣":SetRitePhase(m,r,"离席");return;
            case "离席":SetRitePhase(m,r,"就位");return;
            case "就位":SetRitePhase(m,r,"上阶");return;
            case "上阶":SetRitePhase(m,r,"登台");return;
            case "登台":SetRitePhase(m,r,"行礼");return;
            case "收势":SetRitePhase(m,r,"还礼");return;
            case "还礼":SetRitePhase(m,r,"转向");return;
            case "转向":SetRitePhase(m,r,"退台");return;
            case "退台":SetRitePhase(m,r,"下阶");return;
            case "下阶":
                m.Returning=r;m.Rite=null;m.NextBout=Tick+5;
                SetRitePhase(m,r,"归席");return;
            case "行礼":
                m.Rite=null;
                var bout=m.Groups[r.Rank].Current!;
                PrepareMeetFighter(a,m.Site);PrepareMeetFighter(b,m.Site);
                if(StartMeetFight(a,b,m.Site,bout.Priority,a.X>b.X)){bout.Started=Tick;return;}
                SeatAfterRite(a);SeatAfterRite(b);
                m.LastRank=1-r.Rank;m.NextBout=Tick+1;return;
        }
    }
    void ValidateMeetRite(MeetWorld m){
        if(m.Rite is not {} r)return;
        bool Ready(int id)=>m.Entries.Find(e=>e.Person==id&&!e.Out&&e.Rank==r.Rank) is {} e&&ReadyAtMeet(m,e);
        if(r.DelayA is <0 or >100||r.DelayB is <0 or >100||!m.Announced||!m.Drawn||m.Running!=null||r.First==r.Second||r.Rank!=m.LastRank||r.Rank is <0 or >1||
           PossessedId==r.First||PossessedId==r.Second||
           !Ready(r.First)||!Ready(r.Second)||r.Since<m.OpenAt||r.Since>Tick||r.Until<=Tick||
           (r.Leaving?r.Phase is not ("收势" or "还礼" or "转向" or "退台" or "下阶"):
                      r.Phase is not ("整衣" or "离席" or "就位" or "上阶" or "登台" or "行礼")))
            throw new InvalidDataException("大会入退场状态不符");
        var group=m.Groups[r.Rank];
        int index=group.Next-(r.Leaving?1:0);
        if((uint)index>=group.Bouts.Count)throw new InvalidDataException("大会入退场签位越界");
        var match=group.Bouts[index];
        bool Origin(MeetFoot foot,int id)=>r.Leaving?OnMeetStage(m.Site,foot.X,foot.Y):foot==MeetFoot.At(MeetDock(m.Site,id));
        if(match.First!=r.First||match.Second!=r.Second||match.Priority!=r.First&&match.Priority!=r.Second||
           match.Winner!=r.Winner||r.Leaving!=(r.Winner>0)||r.Leaving&&match.Ended>r.Since||
           !Origin(r.FromA,r.First)||!Origin(r.FromB,r.Second))throw new InvalidDataException("大会入退场选手与签表不符");
        PlanMeetRite(m,r);
        bool Feet(Actor p,bool first){
            var point=RiteMotion(m,r,first,Tick-r.Since);
            return p.X==point.X&&p.Y==point.Y&&p.Until==r.Until&&p.Since==r.Since;
        }
        if(r.Until!=r.Since+r.Duration||!Feet(Get(r.First)!,true)||!Feet(Get(r.Second)!,false))
            throw new InvalidDataException("大会入退场时刻或站位不符");
    }
}
