using static WenXian.Sim.SecretArt;
namespace WenXian.Sim;

public sealed class Manifestation {
    public SecretArt Art;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Untargeted;
    public long Start;
    public int Map;
    public double X,Y,Angle;
    public List<BladeContact>? Blades;
    public long LastClaw=-100,StompAt=-100;
    public double StompX,StompY;
    internal void Land(long tick,double x,double y){StompAt=tick;StompX=x;StompY=y;}
    public double ClawX,ClawY;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DivineWolfFoot? Wolf;
    public bool Contains(double x,double y){
        double dx=x-X,dy=(y-Y)/.6,cos=Math.Cos(Angle),sin=Math.Sin(Angle);
        return Math.Abs(dx*cos+dy*sin)<=HalfDepth&&Math.Abs(dy*cos-dx*sin)<=HalfWidth;
    }
    public const int HalfDepth=70,HalfWidth=96,Radius=78;
}
public sealed record BladeContact(int Blade,int Target,long At,double X,double Y);

public sealed partial class World {
    public SecretArt CombatSecret(Actor p)=>p.MainSecret!=None?p.MainSecret:
        p.Knows(Marsh)&&FitsBook(p,Marsh)?Marsh:p.Knows(WolfGod)&&FitsBook(p,WolfGod)?WolfGod:None;
    public Manifestation? AuraOf(Actor p)=>p.Manuals?.Aura is {} a&&Tick-a.Start<10*TickRate&&a.Map==Area[p.Site]&&
        a.Art==CombatSecret(p)?a:null;
    bool ValidAura(Actor p,Manifestation a)=>a.Art is >=Swords and <=Giant&&p.Knows(a.Art)&&
        (uint)a.Map<Maps.Length&&a.Start>=0&&a.Start<=Tick&&double.IsFinite(a.X+a.Y+a.Angle+a.ClawX+a.ClawY)&&
        p.Manuals?.Ready?.GetValueOrDefault(a.Art)==a.Start+BookOf(a.Art).Cooldown*TickRate&&
        a.StompAt<=Tick&&double.IsFinite(a.StompX+a.StompY)&&(a.StompAt==-100||a.Art==Giant&&a.StompAt>=a.Start)&&
        (a.Wolf==null||a.Art==WolfGod&&a.Wolf.Valid(Tick,GodWolfStride))&&
        a.LastClaw<=Tick&&(a.Blades==null||a.Art==Swords&&a.Blades.Count<=18&&
        a.Blades.All(h=>h!=null&&h.Blade is >=0 and <18&&h.At>=a.Start&&h.At<=Tick&&double.IsFinite(h.X+h.Y))&&
        a.Blades.Select(h=>h.Blade).Distinct().Count()==a.Blades.Count);
    public long SecretReady(Actor p,SecretArt art)=>p.Manuals?.Ready?.GetValueOrDefault(art)??0;
    public const int GiantScale=5,StompRadius=46,StompReach=35;
    int GiantTime(Actor p)=>AuraOf(p) is {Art:Giant} a?(int)(a.Start+10*TickRate-Tick):0;
    internal static double StepClock(double ticks,int enhanced)=>ticks+(GiantScale-1)*Math.Min(ticks,enhanced);
    static double StepDuration(double ticks,int enhanced)=>ticks-(GiantScale-1)*Math.Min(ticks/GiantScale,enhanced);
    double StrideLength(Actor p)=>CombatStep(p)*(GiantTime(p)>0?GiantScale:1);
    public bool WolfPresent(Actor p)=>AuraOf(p)?.Art==WolfGod;
    static double SecretReach(SecretArt art)=>art switch{Marsh=>195,WolfGod=>160,Swords=>106,_=>90};
    internal bool InvokeSecret(Actor p,double x,double y,double tx,double ty){
        var art=CombatSecret(p);
        if(art==None||SecretReady(p,art)>Tick||!GoodAim(tx,ty)||p.Manuals is not {} lib)return false;
        double reach=LengthOf(tx-x,ty-y);
        if(reach>SecretReach(art))return false;
        if(!Sight(Area[p.Site],x,y,tx,ty))return false;
        double angle=Math.Atan2((ty-y)/Aspect,tx-x);
        DivineWolfFoot? wolf=null;
        if(art==WolfGod){
            wolf=new();
            int stage=p.Encounter is {MeetPriority:>0} arena?arena.Site:-1;
            if(!PlaceWolf(Area[p.Site],p,wolf,x,y,angle,stage))return false;
            wolfGods[p.Id]=p;
        }
        var book=BookOf(art);
        lib.Aura=new(){Art=art,Start=Tick,Map=Area[p.Site],X=tx,Y=ty,Angle=angle,Wolf=wolf};
        (lib.Ready??=[])[art]=Tick+book.Cooldown*TickRate;
        p.Why="施展《"+book.Name+"》";
        return true;
    }
    void PrepareSecret(Actor p,CombatBody b,CombatBody foe){
        if(p.Manuals==null||b.Withdrawing||b.WolfWindup||b.Cast is {Resolved:0}||Tick<b.PushUntil||Tick<b.DodgeUntil)return;
        if(!IsPossessed(p))InvokeSecret(p,b.X,b.Y,foe.X,foe.Y);
    }
    void ApplyZone(Actor p,CombatBody me,CombatBody target){
        if(AuraOf(p) is not {Untargeted:false} aura||ArrayWall(Area[p.Site],me.X,me.Y,target.X,target.Y))return;
        if(aura.Art==Marsh&&aura.Contains(target.X,target.Y))target.Mired=true;
        if(aura is {Art:WolfGod,Wolf:{} wolf}&&Tick==aura.Start&&Sight(aura.Map,wolf.X,wolf.Y,target.X,target.Y)){
            double gap=LengthOf(target.X-wolf.X,target.Y-wolf.Y);
            if(gap>160)return;
            if(gap<.01)return;
            target.PushX=(target.X-wolf.X)/gap*3.4;target.PushY=(target.Y-wolf.Y)/gap*3.4;
            target.PushUntil=Tick+3;target.DodgeUntil=Math.Min(target.DodgeUntil,Tick);
        }
    }
    // Each blade is busy for one second after making contact. A fixed identity
    // roll chooses among idle blades, independently of the renderer's frame rate.
    bool SendBlade(Actor p,Manifestation aura,int id,double x,double y){
        var blades=aura.Blades??=[];
        blades.RemoveAll(b=>Tick-b.At>=TickRate);
        if(blades.Count==18||blades.Exists(b=>b.Target==id))return false;
        int index=(int)(IdentityRoll(Seed,p.Id,unchecked((int)Tick+id*673))%18);
        while(blades.Exists(b=>b.Blade==index))index=(index+1)%18;
        blades.Add(new(index,id,Tick,x,y));return true;
    }
    double SecretPower(Actor p,Manifestation aura,int id,double x,double y,double gap){
        if(aura.Art==Swords&&gap<=Manifestation.Radius&&SendBlade(p,aura,id,x,y))return FightingStats(p).Damage*1.2;
        if(aura is {Art:WolfGod,Wolf:{Placed:true} wolf}&&gap<=160&&Tick>=aura.Start+3&&Tick-aura.LastClaw>=TickRate&&
           LengthOf(wolf.X-x,wolf.Y-y)<=wolf.Radius+WolfGodTargetRadius(id)+12&&Sight(aura.Map,wolf.X,wolf.Y,x,y)){
            aura.LastClaw=Tick;aura.ClawX=x;aura.ClawY=y;return FightingStats(p).Damage*2;
        }
        return 0;
    }
    SkillCast? SecretContact(Actor p,CombatBody me,Actor enemy,CombatBody target){
        if(AuraOf(p) is not {Art:Swords or WolfGod,Untargeted:false} aura||me.Withdrawing)return null;
        if(aura.Art==Swords&&!Sight(Area[p.Site],me.X,me.Y,target.X,target.Y))return null;
        if(aura.Art==WolfGod)StepWolfGod(p,aura,enemy.Id,me.X,me.Y,target.X,target.Y,
            p.Encounter is {MeetPriority:>0} arena?arena.Site:-1);
        double power=SecretPower(p,aura,enemy.Id,target.X,target.Y,FightGap(me,target));
        if(power<=0)return null;
        return new(){Kind=CastKind.Ground,Power=power,FromX=aura.Wolf?.X??me.X,FromY=aura.Wolf?.Y??me.Y,
            X=target.X,Y=target.Y,AimX=target.X,AimY=target.Y,Start=Tick-1,Release=Tick,Resolved=Tick,
            AimedAt=enemy.Id,Victims=[enemy.Id],Blow=new(aura.Art==Swords?"万剑一发":"狼神降·爪击","",0,false)};
    }
    static bool IndependentHit(string move)=>move is "万剑一发" or "狼神降·爪击" or WolfBite;
    Duel DuelSecret(Duel d,Actor p,CombatBody me,Actor enemy,CombatBody target,bool second){
        if(p.Manuals==null||(second?d.Attack:d.Reply).Escaped||(second?d.Reply:d.Attack) is {Loss:>=1} or {Escaped:true}||
            SecretContact(p,me,enemy,target) is not {} shot)return d;
        var hit=BlockStrike(shot,enemy,target,d.Motive==DuelMotive.Spar);
        d.Rounds.Add(new(Tick,second,second?NoBlow:hit,second?hit:NoBlow){
            CastAt=shot.Start,Launched=Tick,Kind=shot.Kind,AimX=target.X,AimY=target.Y,ImpactX=target.X,ImpactY=target.Y,
            TargetX=target.X,TargetY=target.Y});
        return second?d with{Reply=Total(d.Reply,hit)}:d with{Attack=Total(d.Attack,hit)};
    }
    void FieldSecrets(List<FieldRow> field){
        foreach(var row in field){
            if(!row.Up||row.Person.Manuals==null||row.Next==null)continue;
            PrepareSecret(row.Person,row.Body,row.Next.Body);
            if(AuraOf(row.Person)?.Art is not (Marsh or WolfGod))continue;
            foreach(var e in field)if(e.Up&&row.Enemy(e))ApplyZone(row.Person,row.Body,e.Body);
        }
    }
    void ResolveFieldSecrets(List<FieldRow> field){
        foreach(var r in field){
            if(!r.Up||AuraOf(r.Person) is not {Art:Swords or WolfGod,Untargeted:false} aura)continue;
            if(aura.Art==WolfGod&&r.Next is {} mark&&mark.Up&&!r.Body.Withdrawing)
                StepWolfGod(r.Person,aura,mark.Id,r.Body.X,r.Body.Y,mark.Body.X,mark.Body.Y);
            foreach(var e in field){
                if(!e.Up||!r.Enemy(e)||SecretContact(r.Person,r.Body,e.Person,e.Body) is not {} shot)continue;
                var hit=BlockStrike(shot,e.Person,e.Body,false);
                hit=ApplyFieldHit(r,e,hit);
                LogContact(r,e,shot,hit);
            }
        }
    }
    ExchangeBlow ApplyFieldHit(FieldRow r,FieldRow e,ExchangeBlow blow){
        var u=e.State;
        blow=blow with{Loss=Math.Min(1-u.Loss,blow.Loss)};
        if(!u.Out&&(blow.Loss>0||blow.Escaped)){
            u.Loss+=blow.Loss;u.LastHit=r.Id;u.LastHitAt=Tick;
            u.Escaped=blow.Escaped;u.Out=u.Loss>=1||u.Escaped;
        }
        return blow;
    }
}
