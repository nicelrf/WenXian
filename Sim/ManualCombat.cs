using System.Text.Json.Serialization;

namespace WenXian.Sim;

// An opening strike owns the same cast, charge, recoil and recovery as a
// duel. Selecting someone only supplies an aim for the cast.
public sealed class OpeningStrike {
    public int Owner,Target,Site;
    public long Start;
    public CombatBody Body=new();
}

public sealed partial class World {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public List<OpeningStrike>? Openings;
    double cursorX,cursorY;
    int cursorOwner;

    public CombatBody? OpeningBody(Actor p){
        if(Openings!=null)foreach(var o in Openings)if(o.Owner==p.Id)return o.Body;
        return null;
    }
    public bool ControlCharging(Actor p)=>(OwnBody(p)??OpeningBody(p)) is {} b&&
        (b.WolfWindup||b.Cast is {Resolved:0} s&&Tick<s.Release);
    [JsonIgnore] public double ControlPaceScale {
        get{
            if(Openings==null||Get(PossessedId) is not {} p||OpeningBody(p) is not {} b)return 1;
            if(b.Cast is {Resolved:0,Power:0} s&&Tick<=s.Release)return s.Rush&&s.Release-Tick<3?0:.5;
            return b.WolfWindup?.5:1;
        }
    }
    public string[] ControlAttacks()=>Get(PossessedId) is {} p?PlayerAttacks(p,true):[];
    public int ControlSlot(string name){
        if(Get(PossessedId) is not {} p)return 0;
        if(name is Stomp or SummonWolves or "近身搏击" or "击掌"||name==p.Wearing(BodySlot.Weapon)?.Info.Name)return 1;
        if(name==BoostWolves)return 2;
        if(name==WolfCare||Formula.Relics.ContainsKey(name))return 3;
        var art=CombatSecret(p);
        if(art!=SecretArt.None&&BookOf(art).Name==name)return 5;
        if(name.EndsWith("·注灵",StringComparison.Ordinal)||
           name==Formula.All[(int)Design.Fire].Name||name==Formula.All[(int)Design.Thunder].Name||
           name==Formula.All[(int)Design.Blast].Name)return 4;
        return 2;
    }
    public static bool CanSteer(SkillCast cast,long tick)=>
        cast.Manual&&cast.Kind==CastKind.Bolt&&cast.Resolved==0&&tick<cast.Release;
    static void Steer(CombatBody b,SkillCast s,double dx,double dy){
        double span=LengthOf(dx,dy);
        if(span<.001||!double.IsFinite(span))return;
        s.X=s.PrevX=s.FromX=b.X;
        s.Y=s.PrevY=s.FromY=b.Y;
        s.AimX=b.X+dx*(s.Reach/span);
        s.AimY=b.Y+dy*(s.Reach/span);
        b.East=dx>=0;
    }
    public void ControlAim(double dx,double dy){
        if(!GoodAim(dx,dy)||LengthOf(dx,dy)<.1||Get(PossessedId) is not {} p)return;
        cursorOwner=p.Id;cursorX=dx;cursorY=dy;
        if((OwnBody(p)??OpeningBody(p)) is not {} b)return;
        if(b.Cast is {} s&&CanSteer(s,Tick))Steer(b,s,dx,dy);
        if(b.Orders is {Strike:{} move} q&&Straight(p,move)){
            q.X=b.X+dx;q.Y=b.Y+dy;
        }
    }
    bool Straight(Actor p,string move){
        if(Keeper(p)||ControlSlot(move)==5)return false;
        var preview=PlayerBlow(p,move,false);
        return preview.Power>0&&DescribeBlow(p,move,preview.Source).Kind==CastKind.Bolt;
    }
    long OpeningRest(Actor p){
        var b=OpeningBody(p);
        if(b?.Cast is {Resolved:0} s)return Math.Max(1,s.End-Tick+1);
        if(b?.HealRelease>Tick)return b.HealRelease-Tick+1;
        return b?.Pack is {} pack?Math.Max(1,pack.Called+WolfWindup-Tick+1):1;
    }
    void ForgetOpening(Actor p){
        if(Openings==null)return;
        for(int i=Openings.Count-1;i>=0;i--)if(Openings[i].Owner==p.Id)Openings.RemoveAt(i);
        if(Openings.Count==0)Openings=null;
    }
    public void EndControlCombat(){
        // A committed cast survives F; only the mouse ceases steering it.
        cursorOwner=0;cursorX=cursorY=0;
    }

    string? OpeningBlock(CombatBody? current){
        if(current==null||current.Pack is {Deployed:true,Untargeted:true}&&!current.WolfWindup&&current.Ready<=Tick)
            return null;
        return current.WolfWindup||current.Cast is {Resolved:0}?"前招尚未结束":"正在调息";
    }
    public string? ControlAttack(Actor? target,string name){
        if(Control is not {} owner||Get(owner.Id) is not {} p)return "请先附身";
        if(target!=null&&(Get(target.Id)!=target||target==p||OnMap(p)!=OnMap(target)||
           p.Encounter==null&&owner.TargetId!=target.Id))return "请选择同界的另一位修士";
        int index=Array.IndexOf(PlayerAttacks(p,target==null),name);
        if(index<0)return "此招暂不可用，请检查灵力、装备或器符";
        if(p.Encounter is {} battle){
            string blocked=target!=null?PlayerTarget(p,target):PlayerCombatBlock(p);
            if(blocked.Length!=0)return blocked;
            var body=OwnBody(p)!;
            if(body.WolfWindup)return "正在蓄势";
            bool winding=body.Cast is {Resolved:0} cast&&Tick<cast.Release;
            // A final-windup tap can prepare one follow-up. The ordinary
            // resolver still waits for the current cast and recovery to finish.
            if(winding&&(body.Cast!.Release-Tick>2||ControlSlot(name)==5))return "正在蓄势";
            var foe=p.Id==battle.First?p.Encounter!.Live!.B:p.Encounter!.Live!.A;
            var point=target==null?PracticeAim(p,body.X,body.Y):AimForAttack(p,name,body.X,body.Y,foe.X,foe.Y);
            string reason=PlayerStrike(p,point.X,point.Y,index,target==null,queueDuringWindup:winding);
            return reason.Length>0?reason:null;
        }
        bool directedOrder=target!=null&&(name==SummonWolves||ControlSlot(name)==5);
        if(directedOrder&&target!=null&&(!HasKit(target)||target.Party!=null||p.Party!=null||InCampaign(p)||InCampaign(target)||
           target.Encounter!=null||target.Passenger||target.BusyField||target.Plan!=null))return "对方目前无法私斗";
        if(Wild&&(IndoorAt(p)!=null||MotionAt(p).Airborne||
            directedOrder&&target!=null&&(IndoorAt(target)!=null||MotionAt(target).Airborne)))return "请在室外地面出手";
        var current=OpeningBody(p);
        if(OpeningBlock(current) is {} blockedOpening)return blockedOpening;
        var hunting=WildCombat.GetValueOrDefault(p.Id);
        if(hunting!=null&&(hunting.Attack!=null||Tick<hunting.NextAttack))return "猎妖招式尚未收招";
        if(p.Moving&&ControlStop() is {Length:>0} stop)return stop;
        if(DuelStatus(p,practice:target==null) is {Length:>0} why)return why;
        if(directedOrder&&target!=null&&!target.Moving&&DuelStatus(target) is {Length:>0} busy)return "对方"+busy;
        if(p.Act is Work.Meditate or Work.Talk){LeaveTalk(p);ControlIdle(p);}
        var foot=target==null?default:MotionAt(target);
        var aim=target==null?PracticeAim(p,p.X,p.Y):AimForAttack(p,name,p.X,p.Y,foot.X,foot.Y);
        int mark=target?.Id??0;
        var opening=new OpeningStrike{Owner=p.Id,Target=mark,Site=p.Site,Start=Tick};
        if(name is BoostWolves or WolfCare){
            if(current?.Pack is not {Deployed:true})return "请先唤狼";
            return StartWolfSupport(OpeningDuel(opening),p,current,name,target==null)?null:"当前无法为灵狼施法";
        }
        if(ControlSlot(name)==5){
            var result=FirstSecret(p,target,opening,aim.X,aim.Y);
            if(result==null)ForgetOpening(p);
            return result;
        }
        var b=opening.Body;
        b.HomeX=b.PrevX=b.X=p.X;b.HomeY=b.PrevY=b.Y=p.Y;
        if(name==SummonWolves){
            if(hunting!=null)hunting.Pack=null;
            b.Pack=new(){Called=Tick,Target=mark,Untargeted=target==null};
            b.East=aim.X>=p.X;
            p.Why="正在唤狼";
        }else{
            b.Orders=new(){X=aim.X,Y=aim.Y,Untargeted=target==null};
            var move=PlayerBlow(p,name,false);
            BuildCast(OpeningDuel(opening),p,b,true,move.Name,move.Power,move.Source,opponent:target);
            b.Orders=null;
            if(b.Cast==null)return "此招暂时无法施展";
            b.Cast.AimedAt=mark;
        }
        if(current!=null)ForgetOpening(p);
        (Openings??=[]).Add(opening);
        return null;
    }
    (double X,double Y) PracticeAim(Actor p,double x,double y)=>
        cursorOwner==p.Id?(x+cursorX,y+cursorY):(x+(p.Facing==Facing.West?-1:1)*100,y);
    // The cursor may lie beyond a wall. A ground cast stops on our side of
    // it, just as a bolt travelling along this line would hit the obstacle.
    (double dx,double dy,double length) PracticePoint(int map,double x,double y,double dx,double dy){
        bool Clear(double t)=>Sight(map,x,y,x+t*dx,y+t*dy)&&!ArrayWall(map,x,y,x+t*dx,y+t*dy);
        double from=0,to=1;
        if(Clear(1))from=1;
        else for(int i=0;i<12;i++){
            double t=(from+to)/2;
            if(Clear(t))from=t;else to=t;
        }
        return (dx*from,dy*from,LengthOf(dx,dy)*from);
    }
    (double X,double Y) AimForAttack(Actor p,string move,double x,double y,double tx,double ty){
        if(cursorOwner==p.Id&&Straight(p,move))return (x+cursorX,y+cursorY);
        if(LengthOf(tx-x,ty-y)<.1)tx=x+(p.Facing==Facing.West?-1:1);
        return (tx,ty);
    }
    bool InvokeManualSecret(Actor p,double x,double y,double tx,double ty,bool untargeted=false){
        double reach=SecretReach(CombatSecret(p)),distance=LengthOf(tx-x,ty-y);
        double scale=distance>reach?(reach-1e-6)/distance:1;
        double dx=(tx-x)*scale,dy=(ty-y)*scale;
        if(untargeted)(dx,dy,_)=PracticePoint(Area[p.Site],x,y,dx,dy);
        if(!InvokeSecret(p,x,y,x+dx,y+dy))return false;
        p.Manuals!.Aura!.Untargeted=untargeted;
        return true;
    }
    string? FirstSecret(Actor p,Actor? target,OpeningStrike opening,double tx,double ty){
        // Ground-targeted manifestations land at their reach limit when the
        // intended point is further away. They never snap the caster to it.
        var art=CombatSecret(p);
        double distance=LengthOf(tx-p.X,ty-p.Y);
        if(!InvokeManualSecret(p,p.X,p.Y,tx,ty,target==null))return "神通尚未就绪或落位受阻";
        if(target==null)return null;
        if(AuraOf(p) is {} aura&&(art switch{
            SecretArt.Marsh=>aura.Contains(tx,ty),
            SecretArt.WolfGod=>distance<=160,
            SecretArt.Swords=>distance<=Manifestation.Radius,
            _=>false
        })&&Sight(Area[p.Site],p.X,p.Y,tx,ty)&&!ArrayWall(Area[p.Site],p.X,p.Y,tx,ty)&&
           PlayerFight(p,target,DuelMotive.Attack,null,opening)==""&&p.Encounter?.Live is {} live)
            ApplyZone(p,live.A,live.B);
        return null;
    }
    Duel OpeningDuel(OpeningStrike o)=>new(Tick,o.Site,DuelMotive.Attack,true,o.Owner,o.Target,"","",NoBlow,NoBlow,0,0,""){
        Started=o.Start,Live=new(){A=o.Body,Deadline=o.Start+240}
    };

    public void StepControlCombat(){
        if(Openings==null)return;
        for(int i=Openings.Count-1;i>=0;i--){
            var o=Openings[i];
            if(Get(o.Owner) is not {} p||p.Encounter!=null||Area[o.Site]!=Area[p.Site]||!AdvanceOpening(p,o))
                Openings.RemoveAt(i);
        }
        if(Openings.Count==0)Openings=null;
    }
    bool AdvanceOpening(Actor p,OpeningStrike o){
        var b=o.Body;
        FinishPose(b,Tick);
        if(b.Cast==null&&b.Pack==null)return Tick<b.Ready;
        if(b.Pack!=null||b.Cast is {Power:0}){b.X=p.X;b.Y=p.Y;}
        if(b.Pack is {} pack){
            if(Tick<pack.Called+WolfWindup)return true;
            if(pack.Untargeted){
                var context=OpeningDuel(o);
                if(!pack.Deployed)ReleasePack(context,p,b,null,null);
                if(b.Pack==null)return false;
                if(b.HealRelease>0)CompleteHealing(context,p,b);
                if(!IsPossessed(p)&&!b.WolfWindup||p.Moving||p.BusyField||p.Pilot!=null)return false;
                // The pack stays at heel until dismissed or given a new,
                // explicit summon. Selection changes alone are not commands.
                b.HomeX=b.X;b.HomeY=b.Y;
                StepPack(context,p,b,null,null,null);
                return pack.Wolves.Count!=0;
            }
            var target=Get(o.Target);
            bool same=target!=null&&Area[target.Site]==Area[o.Site]&&target.Encounter==null&&!target.BusyField;
            var foot=same?MotionAt(target!):default;
            var call=SelectSkill(p,Skill.CallPack);
            if(!MayCall(p))return false;
            double reach=SchoolSpec(Laws[call.Source]).Range;
            if(same&&!foot.Airborne&&LengthOf(foot.X-b.X,foot.Y-b.Y)<=reach&&!ArrayWall(Area[p.Site],b.X,b.Y,foot.X,foot.Y)&&
               Sight(Area[p.Site],b.X,b.Y,foot.X,foot.Y)&&PlayerFight(p,target!,DuelMotive.Attack,null,o)==""&&p.Encounter is {Live:{} f} d){
                f.A.Pack=pack;
                ReleasePack(d,p,f.A,f.B,target);
                return false;
            }
            p.Spirit-=call.Cost;
            p.Why="唤狼落空";
            b.Pack=null;b.Ready=Tick+2;
            return true;
        }
        if(b.Cast is not {Resolved:0} s)return true;
        if(s.Rush&&Tick<=s.Release)OpeningRush(p,b,s);
        if(Tick<=s.Release){
            Launch(OpeningDuel(o),p,b);
            if(b.Cast==null)return false;
        }
        if(Tick<s.Release)return true;
        MoveShot(s,b);
        double wall=WallHit(o.Site,s);
        if(ManualContacts(o.Site,p,s,wall) is {} hits){
            ResolveManualTouch(s,hits);
            bool joined=false;
            foreach(var hit in hits){
                if(!joined&&PlayerFight(p,hit.Person,DuelMotive.Attack,null,o)==""){
                    JoinOpening(p,hit.Person,o);
                    joined=true;
                }else collateralHits.Add((p,hit,s));
            }
            if(!joined&&IsPossessed(p))p.Why=s.Blow.Move+" · 命中";
            return !joined;
        }
        if(MissedStrike(s,wall)!=null&&IsPossessed(p))p.Why=s.Blow.Move+" · "+s.Blow.Guard;
        return true;
    }
    (double dx,double dy) RushStep(SkillCast rush,double mobility){
        long remaining=rush.Release-Tick;
        if(remaining>=3)return (0,0);
        double x=rush.AimX-rush.FromX,y=rush.AimY-rush.FromY;
        double span=LengthOf(x,y);
        double share=rush.Release-rush.Start==2?(remaining==1?.60:.40):remaining==2?.28:remaining==1?.46:.26;
        return (x/span*rush.Drive*share*mobility,y/span*rush.Drive*share*mobility);
    }
    void OpeningRush(Actor p,CombatBody b,SkillCast rush){
        if(!IsPossessed(p)||p.Act!=Work.Rest||p.Moving||p.BusyField)return;
        var (dx,dy)=RushStep(rush,1);
        if(dx==0&&dy==0)return;
        if(Wild){
            if(!TryManualStride(p,dx,dy))return;
        }else{
            p.X=p.FromX=p.ToX=b.X+dx;
            p.Y=p.FromY=p.ToY=b.Y+dy;
        }
        b.X=p.X;b.Y=p.Y;b.Steps++;
    }
    // Another actor may initiate a duel while our release is in progress.
    // Preserve the actual missile, bearing and recovery.
    Duel AdoptOpening(Duel d,Actor owner,CombatBody body,Actor foe){
        if(OpeningBody(owner) is not {} pending)return d;
        ForgetOpening(owner);
        body.Ready=Math.Max(body.Ready,pending.Ready);
        if(pending.Pack is {} pack&&(pack.Target==foe.Id||pack.Untargeted)){
            body.Pack=pack;
            if(pending.HealRelease>Tick){body.HealWolf=pending.HealWolf;body.HealRelease=pending.HealRelease;body.PracticeCare=pending.PracticeCare;}
            if(pack.Untargeted)return d;
            return d with{Started=Math.Min(d.Started,pack.Called)};
        }
        if(pending.Cast is not {Resolved:0} shot)return d;
        TransferCast(pending,body);
        return d with{Started=Math.Min(d.Started,shot.Start)};
    }
    static void TransferCast(CombatBody start,CombatBody b){
        b.Cast=start.Cast;b.East=start.East;b.Ready=start.Ready;b.Casts=start.Casts;b.RushUntil=start.RushUntil;
    }
    void JoinOpening(Actor p,Actor target,OpeningStrike o){
        var d=p.Encounter!;var live=d.Live!;
        var b=live.A;
        TransferCast(o.Body,b);
        p.Why="主动攻击"+target.Name+" · "+b.Cast!.Blow.Move;
        var next=RecordContact(d,target,live.B,false,b.Cast);
        AfterContact(b,live.B);
        ActiveDuels[ActiveDuels.IndexOf(d)]=p.Encounter=target.Encounter=next;
    }
    void ValidateControlCombat(){
        if(Openings==null)return;
        var owners=new HashSet<int>();
        foreach(var o in Openings){
            if(o==null||!owners.Add(o.Owner)||o.Owner==o.Target||Get(o.Owner)==null||
               o.Target!=0&&!KnownId(o.Target)||!ValidSite(o.Site)||o.Start<0||o.Start>Tick||
               o.Body==null||o.Body.Orders!=null||o.Body.Withdrawing||
               o.Body.Pack is {} pack&&(pack.Target!=o.Target||pack.Called!=o.Start||pack.Untargeted!=(o.Target==0)||pack.Deployed&&!pack.Untargeted||o.Body.Cast!=null)||
               o.Body.Cast is {} s&&(!s.Manual||s.Start!=o.Start||s.AimedAt!=o.Target||s.Untargeted!=(o.Target==0))||
               !ValidLiveBody(OpeningDuel(o),o.Body))
                throw new InvalidDataException("未交战的出招状态异常");
        }
    }
}
