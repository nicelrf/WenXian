using System.Text.Json.Serialization;
namespace WenXian.Sim;

// Stored on the hunter, including the previous target sample for swept hits after a reload.
public sealed class HuntCast {
    public SkillCast Shot=new();
    public int Map;
    public bool Close;
    public double LastX,LastY;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Fallen;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int[]? Companions;
}

public sealed partial class World {
    // Once released, a missile can outlive the hunter. Keep only flight data,
    // never a dead actor or a continuing turn in the fighter table.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<HuntCast>? LastShots;
    void RetireHunter(Actor p){
        if(WildFighters==null||!WildFighters.Remove(p.Id,out var f)||
            f.Attack is not {Shot.Kind:CastKind.Bolt} shot||shot.Shot.Release>Tick||shot.Shot.Power<=0)return;
        shot.Fallen=p.Id;
        if(MountainParty(p))shot.Companions=p.Party!.Members.Where(id=>id!=p.Id).ToArray();
        (LastShots??=[]).Add(shot);
    }
    void AdvanceLastShots(){
        if(LastShots==null)return;
        foreach(var cast in LastShots){
            var s=cast.Shot;
            if(s.Resolved!=0||Tick<=s.Release)continue;
            var b=BeastById(s.AimedAt);
            if(b==null||b.Map!=cast.Map||b.Dead>=0)b=null;
            var at=b==null?(X:cast.LastX,Y:cast.LastY):BeastPosition(Maps[cast.Map],b,Tick);
            ResolveHunt(null,cast,b,at,s.FromX,s.FromY);
        }
        LastShots.RemoveAll(c=>c.Shot.Resolved>0&&Tick>=c.Shot.Resolved+3);
        if(LastShots.Count==0)LastShots=null;
    }
    public static (double X,double Y) BeastPosition(Region m,WildBeast b,double time){
        var at=m.Point(b.Cell);
        double x=at.X,y=at.Y;
        if(b.From!=b.Cell&&b.NextStep>b.Stepped&&b.Strike==0&&b.Dead<0){
            var from=m.Point(b.From);double t=WalkProgress(b,time);
            x=from.X+(x-from.X)*t;y=from.Y+(y-from.Y)*t;
        }
        if(b.Boss){
            var off=BossOffset(m,b,time);x+=off.X;y+=off.Y;
        }
        return (x,y);
    }

    void StartHuntCast(Actor p,WildBeast b,WildFighter f,string name,double power,int source,
        bool close,int delay,double cells,long relic=0){
        f.AttackAt=Tick;f.NextAttack=Tick+delay;f.LastTarget=b.Id;f.Move=name;
        f.SpellBearing=null;f.ThunderHits=null;
        if(name==Stomp)return; // GiantStep already resolves at footfall.
        var spec=DescribeBlow(p,name,source);
        var from=MotionAt(p);var at=BeastPosition(Maps[b.Map],b,Tick);
        long release=Tick+Math.Max(1,spec.Windup);
        var s=new SkillCast{
            Kind=spec.Kind,Start=Tick,Release=release,End=release,AimedAt=b.Id,
            FromX=from.X,FromY=from.Y,X=from.X,Y=from.Y,PrevX=from.X,PrevY=from.Y,
            AimX=at.X,AimY=at.Y,Power=power,Radius=spec.Radius,Reach=cells*WildTileSpan,
            SpellForm=p.SpellFormFor(source),SourceLaw=source<0?null:source,
            RelicId=relic,IsArrow=spec.ArrowTicks!=0,Blow=new(name,"",0,false)
        };
        if(relic!=0&&s.Kind==CastKind.Ground)
            s.Radius=Math.Max(1.2,spec.Radius/18d)*WildTileSpan;
        if(name=="惊潮鼓"){s.AimX=from.X;s.AimY=from.Y;}
        if(s.Kind==CastKind.Bolt){
            // Retain the beast attack interval. Longer mountain lanes have more travel
            // than a duel arena, so reserve the remaining beats up to the next swing.
            double distance=LengthOf(at.X-from.X,at.Y-from.Y);
            int ticks=(int)Math.Ceiling(distance/Math.Max(1,spec.Speed));
            s.End+=Math.Clamp(ticks,1,Math.Max(1,delay-spec.Windup-1));
        }
        f.Attack=new(){Map=b.Map,Shot=s,LastX=at.X,LastY=at.Y,Close=close};
        f.NextAttack=Math.Max(f.NextAttack,s.End+1);
    }

    void AdvanceHuntCast(Actor p,WildFighter f){
        var cast=f.Attack!;var s=cast.Shot;
        if(Tick<=s.Start)return;
        var b=BeastById(s.AimedAt);
        if(b==null||b.Map!=cast.Map||b.Dead>=0)b=null;
        bool area=s.Kind==CastKind.Ground&&s.RelicId!=0;
        if(OnMap(p)!=cast.Map||Tick<=s.Release&&(!WildExposed(p,cast.Map)||b==null&&!area)){
            f.Attack=null;return;
        }
        var m=Maps[cast.Map];var hand=MotionAt(p);
        var at=b==null?(X:cast.LastX,Y:cast.LastY):BeastPosition(m,b,Tick);
        if(Tick<=s.Release){
            s.X=s.PrevX=s.FromX=hand.X;s.Y=s.PrevY=s.FromY=hand.Y;
            // Aimed ground strikes stay at their warned position. Straight shots
            // follow the target only until launch, never bend after leaving the hand.
            if(s.Kind!=CastKind.Ground){s.AimX=at.X;s.AimY=at.Y;}
            cast.LastX=at.X;cast.LastY=at.Y;
            if(Tick<s.Release)return;
            if(s.RelicId!=0&&s.Power==0){
                // A warned area may still catch other hostiles if its original
                // target died. An interrupted wind-up never buys a replacement.
                if(b==null&&!HasHuntVictim(p,cast)||
                   p.Bag.Worn(GearSlot.Attack) is not {Info.Law:not null} gear||
                   gear.Id!=s.RelicId||gear.Info.Name!=s.Blow.Move||
                   !CanAttackWith(p,AttackKind.Artifact)||!Trigger(p,gear)){
                    f.Attack=null;return;
                }
                s.Power=RelicPower(p,gear);
                TraceForge(p,gear.Kind,"兽战出手");
            }
            if(s.SpellForm>0){
                p.LastSpellForm=s.SpellForm;
                f.SpellBearing=(float)Math.Atan2(s.AimX-s.FromX,(s.FromY-s.AimY)/Aspect);
            }
            if(s.Kind==CastKind.Bolt){
                double distance=LengthOf(s.AimX-s.FromX,s.AimY-s.FromY);
                if(distance>s.Reach&&distance>0){
                    s.AimX=s.FromX+(s.AimX-s.FromX)*s.Reach/distance;
                    s.AimY=s.FromY+(s.AimY-s.FromY)*s.Reach/distance;
                }
                return;
            }
        }
        ResolveHunt(p,cast,b,at,hand.X,hand.Y);
        if(s.Resolved==0)return;
        if(s.Blow.Move=="八方雷旗")f.ThunderHits=s.Victims;
        f.Attack=null;f.Contact=cast;
    }
    void ResolveHunt(Actor? p,HuntCast cast,WildBeast? b,(double X,double Y) at,double handX,double handY){
        var s=cast.Shot;
        MoveShot(s,handX,handY);
        bool blocked=!Sight(cast.Map,s.PrevX,s.PrevY,s.X,s.Y);
        double t=1;
        bool hit=!blocked&&b!=null&&Touches(s,cast.LastX,cast.LastY,at.X,at.Y,
            b.Boss?BossCore(b):.11*b.Size,out t);
        cast.LastX=at.X;cast.LastY=at.Y;
        if(!hit&&!blocked&&Tick<s.End)return;
        if(blocked){s.X=s.PrevX;s.Y=s.PrevY;}
        if(hit&&s.Kind!=CastKind.Ground){
            s.X=s.PrevX+(s.X-s.PrevX)*t;s.Y=s.PrevY+(s.Y-s.PrevY)*t;
        }
        double dealt=0;
        if(!blocked&&p!=null&&s.Kind==CastKind.Ground&&s.RelicId!=0){
            dealt=HuntRelicArea(p,cast);
        }else if(hit){
            dealt=HuntContact(p,cast,b!,at.X,at.Y);
            if(dealt>0)s.Victims=[b!.Id];
        }
        s.Resolved=Tick;s.Miss=dealt<=0;s.Blow=s.Blow with{Loss=dealt};
    }

    double HuntContact(Actor? p,HuntCast cast,WildBeast b,double x,double y){
        var s=cast.Shot;double before=b.Hp,power=s.Power;
        if(s.RelicId!=0&&HighMove(s.Blow.Move,out var kind)){
            double gap=Math.Max(0,LengthOf(x-s.FromX,y-s.FromY)-BossCore(b));
            power=RelicImpact(kind,power,gap,LengthOf(x-s.AimX,y-s.AimY)*18/WildTileSpan,
                1-b.Hp,b.Strike>Tick)*(b.Boss?1:C("duelForce")/23);
            s.MirrorFlare=kind==Design.Gleam&&b.Strike>Tick;
        }
        HurtBeast(p,b,power,cast.Close,cast);
        return before-b.Hp;
    }

    bool HuntCandidate(Actor p,HuntCast cast,WildBeast e,double x,double y,out (double X,double Y) pos,out double distance){
        pos=default;distance=0;
        if(e.Dead>=0||e.Id!=cast.Shot.AimedAt&&e.Target!=p.Id&&!(e.Target>0&&p.Party!=null&&Get(e.Target)?.Party==p.Party))return false;
        pos=BeastPosition(Maps[cast.Map],e,Tick);
        distance=LengthOf(pos.X-x,pos.Y-y);
        return distance<=cast.Shot.Radius+BossCore(e)&&Sight(cast.Map,x,y,pos.X,pos.Y);
    }
    bool HasHuntVictim(Actor p,HuntCast cast){
        foreach(var e in BeastsOn(cast.Map))
            if(HuntCandidate(p,cast,e,cast.Shot.AimX,cast.Shot.AimY,out _,out _))return true;
        return false;
    }
    double HuntRelicArea(Actor p,HuntCast cast){
        var s=cast.Shot;
        if(!HighMove(s.Blow.Move,out var kind)||Formula.All[(int)kind].Law is not {} law)return 0;
        var victims=new List<(double Distance,WildBeast Beast,double X,double Y)>();
        foreach(var e in BeastsOn(cast.Map)){
            if(!HuntCandidate(p,cast,e,s.X,s.Y,out var pos,out double distance))continue;
            victims.Add((distance,e,pos.X,pos.Y));
        }
        victims.Sort((a,b)=>a.Distance!=b.Distance?a.Distance.CompareTo(b.Distance):a.Beast.Id.CompareTo(b.Beast.Id));
        double dealt=0;List<int> struck=[];
        foreach(var v in victims){
            if(struck.Count>=law.Targets)break;
            double loss=HuntContact(p,cast,v.Beast,v.X,v.Y);
            if(loss>0){dealt+=loss;struck.Add(v.Beast.Id);}
        }
        s.Victims=struck.ToArray();
        return dealt;
    }
}
