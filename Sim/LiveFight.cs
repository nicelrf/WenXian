namespace WenXian.Sim;

public enum CastKind { Bolt, Ground, Melee }

public sealed partial class Actor {
    public const int SpellForms=10;
    // A cast reserves its pose at wind-up. Only release advances the cycle.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte LastSpellForm;
    internal byte SpellFormFor(int source)=>Path==Discipline.Spell&&source>=0
        ?(byte)(LastSpellForm%SpellForms+1):(byte)0;
}

// A launched shot follows a fixed world-space line. Manual bolts steer
// until release. Autonomous archers still observe their telegraphed lock.
public sealed class SkillCast {
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public long RelicId;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MirrorFlare;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Manual;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Untargeted;
    // Decided once at wind-up. A rule edit, reload or change of focus cannot reroll it.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Presses;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? SourceLaw;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte SpellForm;
    public CastKind Kind;
    public double FromX,FromY,AimX,AimY,X,Y,PrevX,PrevY,Radius,Power;
    public long Start,Release,End,Resolved;
    public bool Miss,Evaded,Reacted,Rush,Counter,FollowUp,Predicted;
    public double Drive,Reach;
    public int AimedAt;
    public int[] Victims=[];
    public bool Intercepted,IsArrow;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool HitWolf;
    public bool CanAimAt(long tick)=>Manual?World.CanSteer(this,tick):
        IsArrow&&!Presses&&Resolved==0&&tick>Start&&tick<=Release-BowSpec.LockTicks;
    public List<int>? Reactions,Evaders;
    public ExchangeBlow Blow=new("","",0,false);
}

public sealed class CombatBody {
    public long TrialAttackUntil,VeilUntil;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public MeetBody? Meet;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PlayerOrders? Orders;
    public double X,Y,PrevX,PrevY,HomeX,HomeY,DashX,DashY;
    public double RunPixels;
    // The last committed stride is also drawn when a battle is reloaded paused.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SpacingStep;
    public bool East;
    public long DodgeUntil,DodgeReady,Ready,HitUntil,RushUntil,CounterUntil,FollowUntil;
    public double PushX,PushY;
    public long PushUntil;
    public int Casts,Steps;
    public int HealWolf;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool PracticeCare;
    public long HealRelease,LastHeal;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FightPack? Pack;
    [System.Text.Json.Serialization.JsonIgnore] public bool WolfWindup=>HealRelease>0||Pack is {Deployed:false};
    [System.Text.Json.Serialization.JsonIgnore] internal bool Mired;
    [System.Text.Json.Serialization.JsonIgnore] internal bool OpeningGap;
    [System.Text.Json.Serialization.JsonIgnore] internal double Mobility=>Mired?.25:1;
    public bool Withdrawing;
    // Trial guards are spent only in this bout. Persist their state through mid-fight saves.
    public long TrialWardUntil;
    public Dictionary<int,int>? TrialPapers;
    public SkillCast? Cast;
}

public sealed class LiveFight {
    public long Deadline;
    public CombatBody A=new(),B=new();
}

public sealed partial class World {
    // Ground coordinates use the map's foreshortened vertical axis, not screen zoom.
    const double Aspect=.6;
    static double LengthOf(double dx,double dy)=>Math.Sqrt(dx*dx+dy*dy/(Aspect*Aspect));
    static double FightGap(CombatBody a,CombatBody b)=>LengthOf(a.X-b.X,a.Y-b.Y);

    bool FightGround(int site,double ox,double oy,double x,double y){
        var m=Maps[Area[site]];
        int k=m.CellAt(x,y),here=m.CellAt(ox,oy),center=m.Center(site);
        if(!m.Land(k)||!m.Land(here))return false;
        return GroundClear(Area[site],ox,oy,x,y)&&m.ClearPatch(here,k)&&m.ClearPatch(center,k);
    }
    Duel EnterFight(Duel d,Actor a,Actor b,OpeningStrike? opening=null){
        CombatBody Start(Actor p){
            if(OpeningBody(p)==null)FitForBattle(p,false);
            var (x,y)=(p.X,p.Y);
            int delay=(int)(IdentityRoll(Seed,p.Id,unchecked((int)Tick+317))%6);
            return new(){X=x,Y=y,PrevX=x,PrevY=y,HomeX=x,HomeY=y,Ready=Tick+1+delay,
                Meet=d.MeetPriority!=0?NewMeetBody(p):null};
        }
        var live=new LiveFight{A=Start(a),B=Start(b)};
        live.A.East=live.A.X<=live.B.X;live.B.East=!live.A.East;
        if(opening==null&&Openings!=null&&d.MeetPriority==0){
            d=AdoptOpening(d,a,live.A,b);
            d=AdoptOpening(d,b,live.B,a);
        }
        live.Deadline=Math.Min(Tick+30*I("rounds"),d.Started+240);
        if(d.MeetPriority!=0)live.Deadline=long.MaxValue;
        else if(d.Motive==DuelMotive.Spar)live.Deadline=Math.Min(live.Deadline,Tick+55);
        if(d.Motive==DuelMotive.Assault)live.A.Ready=Tick+1;
        return Schedule(d with{Live=live,Next=Tick+1,Result="交锋中"},a,b);
    }

    readonly record struct MoveSpec(CastKind Kind,double Range,double Radius,int Windup,int Recovery,double Speed,int ArrowTicks=0);
    MoveSpec DescribeBlow(Actor p,string title,int source){
        if(source>=0)return SchoolSpec(Laws[source]);
        string name=title.EndsWith("·注灵",StringComparison.Ordinal)?title[..^3]:title;
        if(p.Wearing(BodySlot.Weapon) is {} w&&w.Info.Name==name){
            if(w.Info.Style==Armory.Bow){
                var bow=BowSpec.For(w.Info);
                return new(CastKind.Bolt,bow.Range,7,bow.DrawTicks,0,bow.Speed,bow.FlightTicks);
            }
            return w.Info.Style switch{
                Armory.Gloves=>new(CastKind.Melee,35,15,3,0,0),
                Armory.Staff=>new(CastKind.Bolt,148,11,5,2,15),
                2 or 3=>new(CastKind.Melee,60,13,4,1,0),
                4 or 5=>new(CastKind.Melee,45,21,6,4,0),
                _=>new(CastKind.Melee,40,15,3,0,0)
            };
        }
        if(Formula.Relics.TryGetValue(name,out var kind)){
            var def=Formula.All[(int)kind];int v=def.Variant;
            if(def.Law is {} law)return new(law.Targets>1?CastKind.Ground:CastKind.Bolt,law.Reach,law.Radius,law.Wind,2,law.Targets>1?0:kind==Design.WindNail?26:20);
            return def.Form switch{
                RelicForm.Pin=>new(CastKind.Bolt,166+v*3,8,3,0,21+v),
                RelicForm.Mirror=>new(CastKind.Bolt,135+v*4,11,5,2,18+v),
                RelicForm.Shuttle=>new(CastKind.Bolt,179+v*4,8,4,1,19+v),
                _=>new(CastKind.Ground,115+v*5,16+v,6,3,0)
            };
        }
        return name switch{
            Stomp=>new(CastKind.Ground,StompReach,StompRadius,5,0,0),
            "近身搏击" or "击掌"=>new(CastKind.Melee,35,15,3,0,0),
            "爆炎符"=>new(CastKind.Ground,160,27,8,6,0),
            "落雷符"=>new(CastKind.Ground,178,17,6,3,0),
            _=>new(CastKind.Bolt,154,11,5,2,15)
        };
    }
    internal int PressureChance(Actor source,Actor target){
        int ranks=source.Rank-target.Rank;
        if(ranks<0)return 0;
        if(ranks>0)return Math.Min(100,ranks*I("rankPressure"));
        int stages=Stage(source)-Stage(target);
        if(stages<=0)return 0;
        int chance=I("stagePressure");
        if(stages==1)return chance;
        return Math.Min(I("rankPressure"),100-(int)Math.Round(100*Math.Pow(1-chance/100d,stages)));
    }
    bool PressesTarget(Actor source,Actor target){
        int chance=PressureChance(source,target);
        return chance>0&&IdentityRoll(Seed,source.Id,unchecked((int)Tick+target.Id*397+941))%100<chance;
    }
    // Only the original mark inside the current attack path is constrained.
    // Cover, first contact, guards and actual reach still decide the impact.
    bool PressedBy(SkillCast? s,int site,int id,CombatBody body)=>
        s is {Presses:true,Resolved:0,Untargeted:false}&&(s.AimedAt==0||s.AimedAt==id)&&
        InStrikePath(s,body.X,body.Y)&&Sight(Area[site],s.FromX,s.FromY,body.X,body.Y);

    public string DodgeBlock(Actor p){
        if(Get(p.Id)!=p||p.Encounter is not {Live:{} f} d)return "须在交锋中";
        if(d.MeetPriority!=0)return "擂台斗法期间仅可观战";
        if(d.Unit!=null?d.Unit.Out:d.Attack.Loss>=1||d.Reply.Loss>=1||d.Attack.Escaped||d.Reply.Escaped)return "胜负已定";
        var me=p.Id==d.First?f.A:f.B;
        if(me.WolfWindup)return "正在御狼施法";
        if(Tick<me.DodgeUntil)return "正在闪身";
        if(Tick<me.DodgeReady)return $"闪身尚需 {(me.DodgeReady-Tick)/10.0:0.0} 秒";
        if(me.Cast is {Resolved:0} s&&Tick<s.Release)return "蓄势中，出招后可闪身";
        if(d.Unit==null){
            if(PressedBy((me==f.A?f.B:f.A).Cast,d.Site,p.Id,me))return "境界压制，难以闪身";
        }else foreach(var other in ActiveDuels)
            if(other.CampaignId==d.CampaignId&&other.RaidLeader==d.RaidLeader&&other.Site==d.Site&&
               other.Unit?.Red!=d.Unit.Red&&PressedBy(other.Live?.A.Cast,d.Site,p.Id,me))return "境界压制，难以闪身";
        return "";
    }
    double DodgeStride(Actor p)=>(7.4+Math.Min(p.Rank,4)*.55)*CombatStep(p);
    public bool DodgeToward(Actor p,double mapX,double mapY){
        if(!double.IsFinite(mapX+mapY)||DodgeBlock(p)!="")return false;
        var d=p.Encounter!;var f=d.Live!;
        var me=p.Id==d.First?f.A:f.B;var foe=p.Id==d.First?f.B:f.A;
        double x=mapX-me.X,y=mapY-me.Y;
        double length=LengthOf(x,y);
        if(!double.IsFinite(length)||length<.1)return false;
        double stride=DodgeStride(p);
        double dx=x/length*stride,dy=y/length*stride;
        if(!MayStep(d,me,me.X+dx,me.Y+dy))return false;
        me.DashX=dx;me.DashY=dy;
        // A player order is queued between ticks. The first of four real steps
        // happens when time resumes. No changes to position, incoming aim or damage here.
        me.DodgeUntil=Tick+5;me.DodgeReady=Tick+20;
        if(d.Unit!=null){
            foreach(var other in ActiveDuels)
                if(other.CampaignId==d.CampaignId&&other.RaidLeader==d.RaidLeader&&other.Live?.A.Cast is {Resolved:0} incoming&&
                   other.Unit?.Red!=d.Unit.Red&&Threatens(incoming,me,p.Id))MarkEvasion(incoming,p.Id);
        }else if(foe.Cast is {Resolved:0,Untargeted:false} shot)shot.Evaded=shot.Reacted=true;
        p.Why="应天道指引，准备闪身";
        return true;
    }

    static void FinishPose(CombatBody b,long tick){
        if(b.Cast is {Resolved:>0} c&&tick>=c.Resolved+3)b.Cast=null;
        b.Mired=b.OpeningGap=b.SpacingStep=false;b.PrevX=b.X;b.PrevY=b.Y;
    }
    const double DisengageGap=186;
    bool ShouldWithdraw(Actor p,Duel d){
        if(d.Motive is DuelMotive.Spar or DuelMotive.Assault)return false;
        double loss=d.Unit?.Loss??(d.First==p.Id?d.Reply.Loss:d.Attack.Loss);
        double grit=BlendNature((p.Values[5]-50)*.15,(p.Temper.Courage-p.Temper.Prudence)*.5);
        double threshold=Math.Clamp(.6+.012*grit,.15,.94);
        if(Keeper(p)){
            if(WolfPresent(p))return false;
            var body=OwnBody(p)!;
            return body.Pack==null?!MayCall(p):body.Pack.Deployed&&(!ActivePack(p,body)||loss>=threshold);
        }
        if(p.Path!=Discipline.Spell||PreviewSchool(p)!=null)return false;
        if(KitStrike(p,false,false,false)==null)return true;
        return loss>=threshold;
    }
    // Estimate the bearing from the last completed step only. Never
    // extrapolate a very fast dash, or aim behind the shooter.
    static (double x,double y,double length) AimVector(CombatBody foe,double dx,double dy,
        CastKind kind,int windup,double travel,double limit){
        double vx=foe.X-foe.PrevX,vy=foe.Y-foe.PrevY;
        double speed=LengthOf(vx,vy);
        bool melee=kind==CastKind.Melee;
        double lead=foe.Steps<2||speed<.4||speed>7?0:Math.Min((melee?10:24)/speed,
            melee?windup*.58:kind==CastKind.Ground?windup*.55:(windup+travel)*.79);
        double tx=dx+vx*lead,ty=dy+vy*lead;
        double len=LengthOf(tx,ty);
        if(len>limit){tx*=limit/len;ty*=limit/len;len=limit;}
        if(len<6||dx*tx+dy*ty/(Aspect*Aspect)<0)return (dx,dy,LengthOf(dx,dy));
        return (tx,ty,len);
    }
    void AimArrow(int site,CombatBody shooter,CombatBody target){
        if(shooter.Cast is not {} s||s.Manual||!s.CanAimAt(Tick)||
           !Sight(Area[site],s.FromX,s.FromY,target.X,target.Y))return;
        double dx=target.X-s.FromX,dy=target.Y-s.FromY;
        double travel=LengthOf(dx,dy)*(s.End-s.Release)/s.Reach;
        var (tx,ty,len)=AimVector(target,dx,dy,CastKind.Bolt,(int)(s.Release-Tick),travel,double.PositiveInfinity);
        if(len<.001)return;
        s.Predicted=LengthOf(tx-dx,ty-dy)>.5;
        s.AimX=s.FromX+tx*(s.Reach/len);
        s.AimY=s.FromY+ty*(s.Reach/len);
        shooter.East=tx>=0;
    }
    // A shot already in flight must still resolve. Stop an AI wind-up
    // before it spends ammunition, drives a rush or follows the runner.
    void DropAim(CombatBody body){
        if(body.Cast is not {Resolved:0,Manual:false} s||s.Release<Tick)return;
        body.Cast=null;body.RushUntil=0;
    }
    void StartCast(Duel d,Actor p,CombatBody me,CombatBody foe,Actor opponent,List<FieldRow>? field=null){
        if(d.BreakOnRetreat&&foe.Withdrawing&&!IsPossessed(p))return;
        if(me.Cast!=null||Tick<me.Ready||Tick<me.DodgeUntil||Tick<me.PushUntil||Tick>=d.Live!.Deadline||
           d.Motive==DuelMotive.Assault&&(p.Id==d.Second||me.Casts>0))return;
        bool manual=IsPossessed(p);
        if(me.Withdrawing||me.WolfWindup)return;
        if(manual&&me.Orders?.Strike==null)return;
        // Open with a short retreat if there is room. Thereafter use the
        // normal recovery window for footwork, without delaying every shot.
        if(!manual&&me.OpeningGap&&Tick-d.Started<=4)return;
        if(!manual&&ShouldWithdraw(p,d)){
            me.Withdrawing=true;p.Why=Keeper(p)?"收拢灵狼，退离战圈":"灵力不足，退离战圈";return;
        }
        string? choice=me.Orders?.Strike;
        if(manual)me.Orders!.Strike=null;
        if(Keeper(p)&&!MeetPalm(p,me)){
            if(me.Pack==null||choice==SummonWolves&&me.Pack.Untargeted){
                if(!StartPack(d,p,me,foe,opponent,choice)&&manual)p.Why="未能唤狼，请确认距离与灵力";
            }else if(!StartWolfSupport(d,p,me,choice,manual&&me.Orders!.Untargeted)&&manual)p.Why="此时无法为灵狼施法";
            return;
        }
        var (name,power,source)=manual?PlayerBlow(p,choice!,false):FightStrike(p,me,false,me.Casts);
        if(!manual&&!Keeper(p)&&me.Meet is not {Stalled:>=MeetPalmAfter})
            (name,power,source)=ChooseRelic(d,p,me,foe,opponent,(name,power,source),field);
        BuildCast(d,p,me,manual,name,power,source,foe,opponent,field);
    }
    // A manual cast uses the aim stored on the caster. It needs neither a
    // victim nor an actor created and placed in the world for target practice.
    void BuildCast(Duel d,Actor p,CombatBody me,bool manual,string name,double power,int source,
        CombatBody? foe=null,Actor? opponent=null,List<FieldRow>? field=null){
        if(power<=0){if(manual)p.Why="所选招式已不可用";return;}
        bool empty=manual&&me.Orders!.Untargeted;
        var spec=DescribeBlow(p,name,source);
        bool melee=spec.Kind==CastKind.Melee;
        bool counter=me.CounterUntil!=0&&me.CounterUntil>=Tick,chain=!counter&&me.FollowUntil!=0&&me.FollowUntil>=Tick;
        double gap=manual?0:FightGap(me,foe!);
        double extra=melee?(spec.Range>=50?(counter?47:39):counter?31:23)*CombatStep(p):0;
        if(!manual&&melee&&gap>spec.Range*.75&&IncomingWolf(d,opponent!,foe!,me,field,spec.Range+extra) is {} pet){
            foe=new CombatBody{X=pet.X,Y=pet.Y,PrevX=pet.PrevX,PrevY=pet.PrevY,Steps=2};
            opponent=null; // The lunge is aimed at the wolf, not its owner.
            gap=FightGap(me,foe);
        }
        if(!manual&&(gap>spec.Range+extra||gap<14&&Tick<d.Started+6&&name!="惊潮鼓"||!Sight(Area[d.Site],me.X,me.Y,foe!.X,foe.Y)))return;
        int windup=spec.Windup;
        bool arrow=spec.ArrowTicks!=0;
        if(!arrow&&!HighMove(name,out _)&&(counter||chain))windup=Math.Max(melee?2:3,windup-2);
        double dx=manual?0:foe!.X-me.X,dy=manual?0:foe!.Y-me.Y;
        bool presses=!empty&&opponent!=null&&PressesTarget(p,opponent);
        var (tx,ty,len)=manual?PlayerBearing(me,spec.Range+extra):
            presses?(dx,dy,gap):
            AimVector(foe!,dx,dy,spec.Kind,windup,spec.Speed>0?gap/spec.Speed:0,spec.Range+extra);
        if(!manual&&name==Stomp&&!Sight(Area[d.Site],me.X,me.Y,me.X+tx,me.Y+ty))(tx,ty,len)=(dx,dy,gap);
        if(empty&&spec.Kind==CastKind.Ground)(tx,ty,len)=PracticePoint(Area[d.Site],me.X,me.Y,tx,ty);
        if(name=="惊潮鼓"){tx=ty=len=0;}
        if(manual&&(len<.001&&name!="惊潮鼓"&&!(empty&&spec.Kind==CastKind.Ground)||spec.Kind==CastKind.Ground&&!Sight(Area[d.Site],me.X,me.Y,me.X+tx,me.Y+ty))){
            p.Why="未能瞄准，重新选定落点";return;
        }
        // A lunge and its blade are one finite attack. The last steps are
        // committed to the warned direction even if the opponent moves away.
        double drive=melee?Math.Clamp(len-spec.Range*.64,0,extra):0;
        if(drive>extra*.95)windup=Math.Max(windup,3);
        if(drive<2)drive=0;
        if(manual&&melee&&len<spec.Range){
            tx*=spec.Range/len;ty*=spec.Range/len;
        }
        long release=Tick+windup;
        int flight=spec.Speed<=0?0:(int)Math.Ceiling(len/spec.Speed);
        bool predicted=!manual&&LengthOf(tx-dx,ty-dy)>.5;
        if(arrow||manual&&spec.Kind==CastKind.Bolt){
            // The aim point supplies a bearing, never a fuse. Even if the
            // intended victim moves, the arrow sweeps the remaining lane.
            if(len<.001)return;
            tx*=spec.Range/len;ty*=spec.Range/len;
            flight=arrow?spec.ArrowTicks:(int)Math.Ceiling(spec.Range/spec.Speed);
        }
        me.East=tx>=0;me.Casts++;
        me.CounterUntil=me.FollowUntil=0;
        me.RushUntil=drive>0?release+1:0;
        me.Cast=new(){RelicId=HighMove(name,out _)?p.Bag.Worn(GearSlot.Attack)!.Id:0,FromX=me.X,FromY=me.Y,AimX=me.X+tx,AimY=me.Y+ty,
            PrevX=me.X,PrevY=me.Y,X=me.X,Y=me.Y,Blow=new(name,"",0,false),
            Kind=spec.Kind,Radius=spec.Radius,Start=Tick,Release=release,End=release+flight,
            Counter=counter,FollowUp=chain,Predicted=predicted,IsArrow=arrow,Presses=presses,
            Rush=drive>0,Drive=drive,Reach=spec.Range,Manual=manual,Untargeted=empty,SpellForm=p.SpellFormFor(source),SourceLaw=source>=0?source:null};
        int variation=(int)(IdentityRoll(Seed,p.Id,unchecked((int)Tick+me.Casts*101))%6);
        int cooldown=I("roundTicks")+spec.Recovery+variation-3-Math.Min(3,p.Rank);
        // Short strings always have a recovery. Heavy strikes keep their longer commitment.
        me.Ready=release+Math.Max(4,cooldown+(chain?3:melee?-1:-3));
        p.Why=(counter?"回身反击，":chain?"乘势追击，":drive>0?"踏步抢攻，":"正使")+name+(arrow?"，拉弓蓄力":"蓄势待发");
    }
    void Launch(Duel d,Actor p,CombatBody me){
        if(me.Cast is not {Resolved:0} s||s.Release<Tick)return;
        if(s.Manual&&s.Kind==CastKind.Bolt)Steer(me,s,s.AimX-s.FromX,s.AimY-s.FromY);
        if(s.Release!=Tick)return;
        bool commit=d.MeetPriority!=0||d.Motive!=DuelMotive.Spar;
        // A ward may already have drawn on the caster's spirit during preparation.
        var (name,power,source)=ReleaseMove(p,me,s,false);
        if(power<=0||name!=s.Blow.Move||source!=(s.SourceLaw??-1)){me.Cast=null;me.RushUntil=0;p.Why="招式未成，重新寻机";return;}
        if(commit)(name,power,_)=ReleaseMove(p,me,s,true);
        else if(s.RelicId!=0){me.TrialAttackUntil=Tick+Month;TraceForge(p,Formula.Relics[s.Blow.Move],"切磋试用");}
        // Spend once on release. An in-flight arrow keeps its recorded power and bow.
        if(commit&&source<0)WearOnStrike(p,name);
        if(name==Stomp)AuraOf(p)?.Land(Tick,s.AimX,s.AimY);
        if(s.SpellForm!=0)p.LastSpellForm=s.SpellForm;
        p.Why=s.IsArrow?"已用"+name+"射出一箭":"已使"+name+"，观察来势";
        if(Formula.Relics.ContainsKey(name)){s.Power=power;return;}
        int spread=commit?I("strikeSpread"):0;
        int swing=spread==0?0:(int)(IdentityRoll(Seed,p.Id,unchecked((int)Tick+703))%(2*spread+1))-spread;
        s.Power=power*(1+swing/100d)*(s.FollowUp?.72:1);
        s.Blow=s.Blow with{Swing=swing};
    }

    // Pick a clear lateral route using only the visible wind-up and committed aiming line.
    // Deciding to dodge grants no invulnerability. ResolveStrike still tests the actual path.
    void Respond(Duel d,Actor p,CombatBody me,CombatBody foe,Actor opponent){
        if(IsPossessed(p))return;
        if(me.WolfWindup||foe.Cast is not {Resolved:0,Reacted:false} s||Tick<=s.Start||Tick<me.DodgeReady||
            me.Cast is {Resolved:0} mine&&mine.Release>=Tick)return;
        if(!PhysicalManualCast(d,s)&&!FreeSparCast(d,s)&&(s.Untargeted||s.Manual&&s.AimedAt!=0&&s.AimedAt!=p.Id))return;
        if(Tick<s.Start+2)return;
        s.Reacted=true;
        if(PressedBy(s,d.Site,p.Id,me))return;
        int will=I("evadeWill");
        if(will<=0)return;
        uint roll=IdentityRoll(Seed,p.Id,unchecked((int)s.Start+foe.Casts*59));
        if(will<100&&roll%10000>=100*PersonalChance(will,50+(p.Values[3]-50)*.15,
            50+(p.Temper.Prudence-p.Temper.Courage)*.24))return;
        double dir=Math.Atan2((s.AimY-s.FromY)/Aspect,s.AimX-s.FromX);
        double stride=DodgeStride(p);
        double ux=Math.Cos(dir),uy=Math.Sin(dir);
        bool back=opponent.Path==Discipline.Body&&RangedFighter(p)&&!me.Withdrawing;
        int sign=(roll&256)==0?1:-1;
        double best=0,vx=0,vy=0;
        // Prefer a side step. Backing up can also evade a sweep or a ground impact.
        for(int i=0;i<5;i++){
            double slant=back?.78:2.19;
            double angle=dir+sign*(i switch{0=>1.57,1=>-1.57,2=>slant,3=>-slant,_=>0});
            double x=stride*Math.Cos(angle),y=stride*Aspect*Math.Sin(angle);
            for(int n=1;n<=4;n++){
                double tx=me.X+n*x,ty=me.Y+n*y;
                if(!MayStep(d,me,tx,ty))break;
                // Pick usable space outside the line, not just the farthest
                // point from the aim. Close fighters can slip diagonally in.
                double along=(tx-s.FromX)*ux+(ty-s.FromY)/Aspect*uy;
                double across=Math.Abs((tx-s.FromX)*uy-(ty-s.FromY)/Aspect*ux);
                double away=LengthOf(tx-s.AimX,ty-s.AimY);
                bool clear=s.Kind==CastKind.Ground?away>s.Radius:across>s.Radius+2;
                double score=away+(clear?36:0)+(i<2?4:0);
                if(back)score+=LengthOf(tx-foe.PrevX,ty-foe.PrevY);
                if(clear&&along>60&&i is 2 or 3&&s.Kind==CastKind.Bolt&&p.Path==Discipline.Body)score+=6;
                if(score>best){vx=x;vy=y;best=score;}
            }
        }
        if(best<=0)return;
        me.DashX=vx;me.DashY=vy;me.DodgeUntil=Tick+4;me.DodgeReady=Tick+17+roll%8;
        s.Evaded=true;
        p.Why="看准"+s.Blow.Move+"的来势，侧身闪避";
    }
    bool MayStep(Duel d,CombatBody me,double x,double y,List<Duel>? peers=null){
        int id=d.Live?.A==me?d.First:d.Second;
        bool LeavesStrike(SkillCast? shot)=>shot is {Presses:true,Resolved:0}&&(shot.AimedAt==0||shot.AimedAt==id)&&
            !InStrikePath(shot,x,y)&&PressedBy(shot,d.Site,id,me);
        if(d.Unit==null&&d.Live is {} live&&LeavesStrike((me==live.A?live.B:live.A).Cast))return false;
        if(Get(id) is {} walker&&
           !ClearOfWolves(Area[d.Site],me.X,me.Y,x,y,PersonRadius(walker),separate:true))return false;
        if(d.MeetPriority!=0)return OnMeetStage(d.Site,x,y)&&FightGround(d.Site,me.X,me.Y,x,y);
        double radius=LengthOf(x-me.HomeX,y-me.HomeY);
        if(radius>225&&!(Wild&&d.BreakOnRetreat&&
            (me.Withdrawing||radius<LengthOf(me.X-me.HomeX,me.Y-me.HomeY))))return false;
        if(ArrayWall(Area[d.Site],me.X,me.Y,x,y,Get(id))||!FightGround(d.Site,me.X,me.Y,x,y))return false;
        if(Wild&&d.CampaignId==0&&d.RaidLeader==0&&!walking.ClearWalkers(this,Area[d.Site],me,x,y))return false;
        if(d.CampaignId!=0||d.RaidLeader!=0)foreach(var other in peers??ActiveDuels){
            if(other.CampaignId!=d.CampaignId||other.RaidLeader!=d.RaidLeader||other.Live is not {} pair||pair==d.Live)continue;
            if(d.Unit!=null&&other.Site==d.Site&&other.Unit?.Red!=d.Unit.Red&&LeavesStrike(pair.A.Cast))return false;
            if(other.Unit?.Out!=true&&(Crowded(pair.A)||other.Unit==null&&Crowded(pair.B)))return false;
        }
        return true;
        bool Crowded(CombatBody body){
            double gap=LengthOf(x-body.X,y-body.Y);
            return gap<(d.Unit==null?31:21)&&gap<LengthOf(me.X-body.X,me.Y-body.Y);
        }
    }
    void WalkInFight(Duel d,Actor p,CombatBody me,CombatBody foe,Actor opponent,List<FieldRow>? field=null,List<Duel>? peers=null){
        double vx=0,vy=0;
        bool supporting=false,running=false;
        if(me.Cast is {Resolved:0,Rush:true} rush&&Tick<=rush.Release){
            (vx,vy)=RushStep(rush,me.Mobility);
            if(vx==0&&vy==0)return;
            // A blocked step shortens reach. Don't slide or snap around a wall.
            if(!MayStep(d,me,me.X+vx,me.Y+vy,peers))return;
            me.X+=vx;me.Y+=vy;me.Steps++;return;
        }
        if(Tick<me.DodgeUntil){
            if(p.Why=="应天道指引，准备闪身")p.Why="应天道指引，正闪身移步";
            vx=me.DashX;vy=me.DashY;
        }
        else if(Tick<me.PushUntil){
            vx=me.PushX*(me.PushUntil-Tick);vy=me.PushY*(me.PushUntil-Tick);
        }
        else if(IsPossessed(p)){
            WalkPlayer(d,p,me,foe);
            return;
        }
        else{
            if(Tick==me.DodgeUntil)p.Why="闪身后重整步法，寻找出手机会";
            if(me.WolfWindup||me.Cast is {Resolved:0} cast&&Tick<=cast.Release)return;
            double x=foe.PrevX-me.X,y=foe.PrevY-me.Y;
            double dist=LengthOf(x,y);
            if(me.Cast==null&&dist>2)me.East=x>0;
            double stride=(4.1+.4*p.Rank)*StrideLength(p);
            if(me.Withdrawing&&d.BreakOnRetreat){
                if(Tick==me.DodgeUntil)p.Why="闪身避招，继续撤离";
                RunFromRaid(d,p,me,foe,stride*me.Mobility,field);return;
            }
            if(d.BreakOnRetreat&&foe.Withdrawing)return;
            var spec=FightFooting(p,me);
            bool hasMove=spec.Range>0;
            double toward=0,orbit=0;
            bool close=spec.Range<75;
            bool active=I("evadeWill")>0;
            // A drum is centered on the caster. Decide before a ranged fighter
            // commits to opening a gap, while still allowing dodges and retreats.
            bool holdDrum=false;
            if(!Keeper(p)&&!me.Withdrawing&&field!=null&&me.TrialAttackUntil<=Tick&&
               p.Bag.Worn(GearSlot.Attack) is {Kind:Design.TideDrum,Info.Law:{} law} drum&&
               dist<=law.Radius+stride&&me.Ready<=Tick+6&&ReadyToUse(p,drum)&&
               CanAttackWith(p,AttackKind.Artifact)&&GiantTime(p)<=0&&Sight(Area[d.Site],me.X,me.Y,foe.X,foe.Y)){
                foreach(var other in field){
                    if(!other.Fighting||other.State.Red==d.Unit!.Red||other.Body==foe||FightGap(me,other.Body)>law.Radius+stride||
                       !Sight(Area[d.Site],me.X,me.Y,other.Body.X,other.Body.Y)||
                       ArrayWall(Area[d.Site],me.X,me.Y,other.Body.X,other.Body.Y))continue;
                    holdDrum=true;break;
                }
            }
            if(!holdDrum&&!me.Withdrawing&&!close&&hasMove&&RangedFighter(p)&&
               SpaceFromBody(d,p,me,foe,opponent,field,spec.Range,stride))return;
            if(dist<20)toward=-stride;
            else if(hasMove&&dist>spec.Range*(close?.83:.78))toward=stride*(close&&active?1.34:1);
            else if(active){
                if(dist<(close?26:80))toward=-stride*(close?.74:.91);
                else if(close&&dist>34)toward=stride*.5;
            }
            if(active&&dist>=18){
                // Opponents circle independently and break towards different
                // flanks. Backpedalling is slower than closing with a blade.
                int side=((Tick/16+p.Id*13L)&1)==0?1:-1;
                double bend=close?(dist>70?1.8:2.65):(dist<65?2.75:1.72);
                orbit=side*bend*StrideLength(p);
                if(!close&&dist<80&&me.Cast is {Power:>0} last&&Tick<=last.Release+2)toward-=stride*.55;
            }
            if(holdDrum){toward=Math.Clamp(dist-26,0,stride);orbit=0;}
            if(GiantTime(p)>0){
                // Close to the edge of the stomp, not through the victim.
                if(toward>0)toward=Math.Min(toward,Math.Max(0,dist-25));
                else if(toward<0)toward=Math.Max(toward,Math.Min(0,28-dist));
                if(dist<38)orbit*=.35;
            }
            if(me.Withdrawing){toward=-stride;orbit=0;}
            if(dist<.01){x=p.Id==d.First?1:-1;y=0;dist=1;}
            vx=(toward*x-orbit*y/Aspect)/dist;vy=(toward*y+orbit*x*Aspect)/dist;
            if(!me.Withdrawing&&RoundObstacle(Area[d.Site],me,foe,out double ax,out double ay)){
                double speed=stride/LengthOf(ax,ay);
                vx=ax*speed;vy=ay*speed;
            }
            // Move toward a threatened ally or into the path of an incoming bolt.
            if(!Keeper(p)&&!me.Withdrawing&&d.Unit is {Support:>0} escort){
                supporting=true;
                GuardStep(escort,me,stride,ref vx,ref vy);
                double effort=Math.Min(1.6,SprintEffort(p));
                vx*=effort;vy*=effort;
            }
            // Match a retreating runner's pace while closing for melee. Keep
            // the existing direction and don't stack running with the close bonus.
            else if((toward>0&&!holdDrum&&hasMove&&p.Path==Discipline.Body&&spec.Kind==CastKind.Melee&&dist>spec.Range)||
                    (toward<0&&opponent.Path==Discipline.Body&&RangedFighter(p))){
                running=true;
                double scale=RunStride(p,stride)/Math.Max(.001,LengthOf(vx,vy));
                vx*=scale;vy*=scale;
            }
            if(d.CampaignId>0||d.RaidLeader!=0)foreach(var other in peers??ActiveDuels){
                if(other.CampaignId!=d.CampaignId||other.RaidLeader!=d.RaidLeader||other.Live is not {} pair||pair==d.Live)continue;
                if(other.Unit?.Out==true)continue;
                Repel(pair.A);if(other.Unit==null)Repel(pair.B);
                void Repel(CombatBody body){
                    var dx=me.X-body.X;var dy=me.Y-body.Y;
                    double near=LengthOf(dx,dy);
                    if(near is >.01 and <30){
                        vx+=dx/near*(30-near)*.18;vy+=dy/near*(30-near)*.18;
                    }
                }
            }
        }
        if(vx==0&&vy==0)return;
        double step=LengthOf(vx,vy);
        if(step>36){vx*=35.99/step;vy*=35.99/step;}
        if(me.Mired&&Tick>=me.PushUntil){vx*=me.Mobility;vy*=me.Mobility;}
        // Slide along dry terrain. A blocked escape can still be hit.
        for(int i=0;i<3;i++){
            double x=me.X+(i==2?0:vx),y=me.Y+(i==1?0:vy);
            if(x==me.X&&y==me.Y||!MayStep(d,me,x,y,peers))continue;
            if(supporting||running)SpendRun(p,x-me.X,y-me.Y);
            me.SpacingStep=running;
            me.X=x;me.Y=y;me.Steps++;return;
        }
    }

    // Swept relative motion catches fast needles and a defender crossing between ticks.
    internal static bool Touches(SkillCast shot,CombatBody target,out double fraction)=>
        Touches(shot,target.PrevX,target.PrevY,target.X,target.Y,0,out fraction);
    static bool Touches(SkillCast shot,double prevX,double prevY,double nowX,double nowY,double bodyRadius,out double fraction){
        fraction=1;
        double radius=shot.Radius+bodyRadius;
        if(shot.Kind==CastKind.Ground)return LengthOf(nowX-shot.AimX,nowY-shot.AimY)<=radius;
        double x=shot.PrevX-(shot.Kind==CastKind.Melee?nowX:prevX);
        double y=(shot.PrevY-(shot.Kind==CastKind.Melee?nowY:prevY))/Aspect;
        double dx=shot.X-nowX-x,dy=(shot.Y-nowY)/Aspect-y;
        double sq=dx*dx+dy*dy;
        double t=sq>1e-9?Math.Clamp(-(x*dx+y*dy)/sq,0,1):1;
        if((x+t*dx)*(x+t*dx)+(y+t*dy)*(y+t*dy)>radius*radius)return false;
        fraction=t;
        return true;
    }

    void MoveShot(SkillCast shot,CombatBody shooter)=>MoveShot(shot,shooter.X,shooter.Y);
    void MoveShot(SkillCast shot,double fromX,double fromY){
        shot.PrevX=shot.X;shot.PrevY=shot.Y;
        double along=shot.End==shot.Release?1:(Tick-shot.Release)/(double)(shot.End-shot.Release);
        shot.X=shot.FromX+(shot.AimX-shot.FromX)*along;
        shot.Y=shot.FromY+(shot.AimY-shot.FromY)*along;
        if(shot.Kind==CastKind.Melee){
            shot.PrevX=fromX;shot.PrevY=fromY;
            double dx=shot.AimX-fromX,dy=shot.AimY-fromY;
            double distance=LengthOf(dx,dy);
            if(shot.Reach>0&&distance>shot.Reach){
                shot.X=fromX+dx*shot.Reach/distance;shot.Y=fromY+dy*shot.Reach/distance;
            }
        }
    }
    ExchangeBlow BlockStrike(SkillCast shot,Actor blocker,CombatBody target,bool spar){
        var blow=shot.Blow;
        var (left,used)=KitGuard(blocker,ContactPower(shot,blocker,target),!spar,false,out bool escaped,spar?target:null);
        if(left>0&&blocker.Rank>0){
            string school=SchoolGuard(blocker,ref left,!spar);
            if(school!="")used+=(used==""?"":"、")+school;
        }
        if(!spar&&MemberOf(blocker) is {Formation:not null} sect&&Area[sect.Site]==Area[blocker.Site]&&
            InSquare(sect,Maps[Area[sect.Site]].CellAt(target.X,target.Y)))left*=1-ArrayReduction(sect);
        double capacity=target.Meet?.MaxHealth??Stats(blocker).Health;
        blow=blow with{Guard=used,Loss=Math.Min(1,left*C("duelForce")/capacity),Escaped=escaped};
        if(!spar&&shot.Power>0)WearOnHit(blocker);
        target.HitUntil=Tick+3;
        return blow;
    }

    // Inspect collisions without charging a defensive item. Tournament bouts need
    // all contacts for this tick before they can commit the first defense.
    SkillCast? PrepareContact(Duel d,CombatBody shooter,Actor defender,CombatBody target,out double entry,out WolfTarget? wolf){
        entry=1;
        wolf=null;
        if(shooter.Cast is not {Resolved:0} shot||Tick<shot.Release)return null;
        MoveShot(shot,shooter);
        double wall=WallHit(d.Site,shot);
        if(PhysicalManualCast(d,shot)&&Get(ReferenceEquals(shooter,d.Live!.A)?d.First:d.Second) is {} caster){
            var hits=ManualContacts(d.Site,caster,shot,wall);
            if(shot.Kind!=CastKind.Ground||hits==null)
                wolf=FindWolfTarget(d,defender,target,shot,hits?[0].Entry??wall);
            if(wolf is {} touchedWolf){
                shot.Resolved=Tick;
                if(shot.Kind==CastKind.Bolt){
                    entry=touchedWolf.Entry;
                    shot.X=shot.PrevX+(shot.X-shot.PrevX)*entry;
                    shot.Y=shot.PrevY+(shot.Y-shot.PrevY)*entry;
                }else{shot.X=touchedWolf.Foot.X;shot.Y=touchedWolf.Foot.Y;}
                return shot;
            }
            if(hits!=null){
                ResolveManualTouch(shot,hits);
                bool opposed=false;
                foreach(var contact in hits){
                    if(contact.Person==defender){opposed=true;entry=contact.Entry;}
                    else collateralHits.Add((caster,contact,shot));
                }
                return opposed?shot:null;
            }
            return MissedStrike(shot,wall);
        }
        bool sweep=shot.IsArrow||d.MeetPriority!=0&&shot.Kind==CastKind.Bolt;
        double t=1;
        bool intended=FreeSparCast(d,shot)||!shot.Untargeted&&(!shot.Manual||shot.AimedAt==0||shot.AimedAt==defender.Id);
        bool hit=intended&&!ArrayWall(Area[d.Site],shot.FromX,shot.FromY,target.X,target.Y)&&(sweep?FirstTouch(shot,target,out t):Touches(shot,target,out t))&&t<wall&&
            Sight(Area[d.Site],shot.Kind==CastKind.Ground?shot.AimX:shot.PrevX,shot.Kind==CastKind.Ground?shot.AimY:shot.PrevY,target.X,target.Y);
        if(intended&&(shot.Kind!=CastKind.Ground||!hit))
            wolf=FindWolfTarget(d,defender,target,shot,hit?Math.Min(t,wall):wall);
        if(wolf is {} pet){t=pet.Entry;hit=true;}
        if(!hit&&wall<=1)HitWall(shot,wall);
        else if(!hit&&Tick<shot.End)return null;
        shot.Resolved=Tick;shot.Miss=!hit;
        if(!hit)shot.Blow=shot.Blow with{Guard=wall<=1?"被障碍挡下":shot.Evaded?"闪身避开":"招式落空"};
        else if(shot.Kind==CastKind.Bolt){
            if(shot.Release<Tick)entry=t;
            shot.X=shot.PrevX+(shot.X-shot.PrevX)*t;
            shot.Y=shot.PrevY+(shot.Y-shot.PrevY)*t;
        }
        if(wolf is {} touched&&shot.Kind!=CastKind.Bolt){shot.X=touched.Foot.X;shot.Y=touched.Foot.Y;}
        return shot;
    }
    SkillCast? MissedStrike(SkillCast shot,double wall){
        if(wall<=1)HitWall(shot,wall);
        else if(Tick<shot.End)return null;
        shot.Resolved=Tick;shot.Miss=true;
        shot.Blow=shot.Blow with{Guard=wall<=1?"被障碍挡下":shot.Evaded?"闪身避开":"招式落空"};
        return shot;
    }
    Duel ResolveStrike(Duel d,Actor blocker,CombatBody shooter,CombatBody target,bool second){
        if(PrepareContact(d,shooter,blocker,target,out _,out var wolf) is not {} shot)return d;
        return RecordContact(d,blocker,target,second,shot,wolf);
    }
    Duel RecordContact(Duel d,Actor blocker,CombatBody target,bool second,SkillCast shot,WolfTarget? wolf=null){
        bool hit=!shot.Miss;
        if(ForgeEvent!=null&&shot.RelicId!=0&&Get(second?d.Second:d.First) is {} caster)
            TraceForge(caster,Formula.Relics[shot.Blow.Move],hit?"命中":"落空");
        if(wolf is {} pet)HitFightWolf(d,shot,pet);
        var blow=hit&&!shot.HitWolf?BlockStrike(shot,blocker,target,d.MeetPriority==0&&d.Motive==DuelMotive.Spar):shot.Blow;
        if(hit&&!shot.HitWolf&&target.Meet is {} state)blow=MeetHit(state,shot.Blow.Move,blow,
            shot.Blow.Move==WolfBite&&(second?d.Live!.B:d.Live!.A).Meet!.Stalled>=MeetPalmAfter);
        if(shot.Blow.Move==WolfBite)blow=blow with{Loss=Math.Min(blow.Loss,1-(second?d.Reply.Loss:d.Attack.Loss))};
        shot.Blow=blow;
        d.Rounds.Add(new(Tick,second,second?NoBlow:blow,second?blow:NoBlow){
            Rush=shot.Rush,Counter=shot.Counter,FollowUp=shot.FollowUp,Predicted=shot.Predicted,
            CastAt=shot.Start,Launched=shot.Release,Miss=!hit,Dodged=!hit&&shot.Evaded,Kind=shot.Kind,
            AimX=shot.AimX,AimY=shot.AimY,ImpactX=shot.X,ImpactY=shot.Y,
            TargetX=wolf?.Foot.X??target.X,TargetY=wolf?.Foot.Y??target.Y});
        return second?d with{Reply=Total(d.Reply,blow)}:d with{Attack=Total(d.Attack,blow)};
    }

    // Both outgoing attacks must have resolved for this tick before either
    // fighter can receive recoil or a counter window. Order must not change play.
    void AfterContact(CombatBody shooter,CombatBody target,ExchangeBlow? impact=null){
        if(shooter.Cast is not {} shot||shot.Resolved!=Tick)return;
        bool committed=target.Cast is {Resolved:0};
        if(shot.Miss){
            if(shot.Evaded&&!committed){
                target.CounterUntil=Tick+9;
                target.Ready=Math.Min(target.Ready,Tick+Math.Max(1,I("roundTicks")/6));
            }
            return;
        }
        var contact=impact??shot.Blow;
        if(contact.Loss<=0||contact.Escaped)return;
        double x=shot.AimX-shot.FromX,y=shot.AimY-shot.FromY;
        double span=LengthOf(x,y);
        if(span>1&&!committed&&Tick>=target.DodgeUntil){
            double push=shot.Kind==CastKind.Melee?3.4:1.75;
            target.PushX=x/span*push;target.PushY=y/span*push;target.PushUntil=Tick+3;
        }
        if(!shot.FollowUp&&shot.Kind!=CastKind.Ground){
            shooter.FollowUntil=Tick+7;
            shooter.Ready=Math.Min(shooter.Ready,Tick+Math.Max(3,I("roundTicks")/4));
        }
    }
    void StepFight(int index,Duel d,Actor a,Actor b){
        var f=d.Live!;var left=f.A;var right=f.B;
        FinishPose(left,Tick);FinishPose(right,Tick);
        bool decided=d.Attack.Loss>=1||d.Reply.Loss>=1||d.Attack.Escaped||d.Reply.Escaped;
        if(!decided){
            if(d.Motive==DuelMotive.Wealth&&(!d.Guided||IsPossessed(a)))ReassessRobbery(d,a,b);
            if(d.BreakOnRetreat){
                if(right.Withdrawing)DropAim(left);
                if(left.Withdrawing)DropAim(right);
            }
            CompleteHealing(d,a,left);CompleteHealing(d,b,right);
            if(d.Motive!=DuelMotive.Assault){
                PrepareSecret(a,left,right);PrepareSecret(b,right,left);
                ApplyZone(a,left,right);ApplyZone(b,right,left);
            }
            Respond(d,a,left,right,b);Respond(d,b,right,left,a);
            WalkInFight(d,a,left,right,b);WalkInFight(d,b,right,left,a);
            TrackFightStride(left);TrackFightStride(right);
            if(!d.BreakOnRetreat||!(left.Withdrawing||right.Withdrawing)||FightGap(left,right)<=DisengageGap){
                StartCast(d,a,left,right,b);StartCast(d,b,right,left,a);
            }
            AimArrow(d.Site,left,right);AimArrow(d.Site,right,left);
            // Launch both before resolving either, including attacks arriving on the same tick.
            Launch(d,a,left);Launch(d,b,right);
            ReleasePack(d,a,left,right,b);ReleasePack(d,b,right,left,a);
        }
        var leftBites=left.Pack==null?null:new List<SkillCast>();
        var rightBites=right.Pack==null?null:new List<SkillCast>();
        if(!decided){
            if(leftBites!=null)StepPack(d,a,left,b,right,leftBites);
            if(rightBites!=null)StepPack(d,b,right,a,left,rightBites);
        }
        if(d.MeetPriority!=0){ResolveMeetTick(index,d,a,b,leftBites,rightBites);return;}
        d=ResolveStrike(d,b,left,right,false);
        d=ResolveStrike(d,a,right,left,true);
        if(leftBites!=null)foreach(var bite in leftBites){
            if(d.Attack.Loss>=1||d.Attack.Escaped)break;
            d=RecordContact(d,b,right,false,bite);
        }
        if(rightBites!=null)foreach(var bite in rightBites){
            if(d.Reply.Loss>=1||d.Reply.Escaped)break;
            d=RecordContact(d,a,left,true,bite);
        }
        if(left.Cast is not {Manual:true,Victims.Length:>0} ls||ls.Victims.Contains(b.Id))AfterContact(left,right);
        if(right.Cast is not {Manual:true,Victims.Length:>0} rs||rs.Victims.Contains(a.Id))AfterContact(right,left);
        if(!decided&&d.Motive!=DuelMotive.Assault){
            d=DuelSecret(d,a,left,b,right,false);
            d=DuelSecret(d,b,right,a,left,true);
        }
        decided=d.Attack.Loss>=1||d.Reply.Loss>=1||d.Attack.Escaped||d.Reply.Escaped;
        if(decided){
            // Already released attacks keep flying. An unfinished healing action,
            // like any other windup, can no longer resolve after a decisive hit.
            const string interrupted="战局已定，灵狼治疗中止";
            if(left.HealRelease!=0)a.Why=interrupted;
            if(right.HealRelease!=0)b.Why=interrupted;
            StopWolfOrder(left);StopWolfOrder(right);
            if(left.Cast?.Release>Tick)left.Cast=null;
            if(right.Cast?.Release>Tick)right.Cast=null;
        }
        bool assault=d.Motive==DuelMotive.Assault;
        bool disengaged=(left.Withdrawing||right.Withdrawing)&&FightGap(left,right)>DisengageGap;
        bool ambushSpent=left.Casts>0||left.Pack is {Deployed:true} pack&&
            (pack.Wolves.All(w=>w.Contact>=0)||Tick>=pack.Called+22);
        bool done=decided||disengaged||Tick>=f.Deadline||assault&&ambushSpent||
            !FightArmed(a,left)&&(assault||!FightArmed(b,right));
        if(!d.Attack.Escaped&&!d.Reply.Escaped&&(!done||left.Cast!=null||right.Cast!=null)){
            var next=d with{Tick=Tick,Next=Tick+1};
            a.Encounter=b.Encounter=next;a.Until=b.Until=next.Next;
            ActiveDuels[index]=next;return;
        }
        ActiveDuels.RemoveAt(index);
        CommitFootwork(a,left);CommitFootwork(b,right);
        var ended=d with{Tick=Tick,Next=0,Live=null,Relief=null};
        if(d.BreakOnRetreat&&!decided&&!d.Attack.Escaped&&!d.Reply.Escaped&&
           (left.Withdrawing||right.Withdrawing)){
            if(Wild){SetBattleSite(a,WarSite(a));SetBattleSite(b,WarSite(b));}
            Settle(ended,a,b,d.Motive==DuelMotive.Attack?(left.Withdrawing?a.Name:b.Name)+"主动退离战圈":
                left.Withdrawing?a.Name+"放弃劫财，"+b.Name+"保住财物":b.Name+"脱离战圈，保住财物");
        }
        else if(disengaged&&!decided&&!d.Attack.Escaped&&!d.Reply.Escaped)
            Settle(ended,a,b,(left.Withdrawing?a.Name:b.Name)+"主动退离战圈");
        else EndExchange(ended,a,b);
        // The last grounded duel position is an established foot, not a
        // newly spawned person. Keep the actual segment through PlanWalks.
        if(Wild&&d.CampaignId==0&&d.RaidLeader==0&&
            (Math.Abs(left.X-right.X)>=17.5||Math.Abs(left.Y-right.Y)>=15)){
            Resume(a,left);Resume(b,right);
        }
        void Resume(Actor p,CombatBody body){
            if(p.Encounter!=null||Get(p.Id)!=p||p.X!=body.X||p.Y!=body.Y||p.Step!=null)return;
            p.Step=new WalkingStep{Start=Tick-1,Site=p.Site,Target=p.Target,AnchorX=p.X,AnchorY=p.Y,
                X=body.PrevX,Y=body.PrevY,NextX=body.X,NextY=body.Y,Facing=p.Facing};
        }
    }
    static void TrackFightStride(CombatBody body)=>
        body.RunPixels+=CellsApart(body.X-body.PrevX,body.Y-body.PrevY)*CellSpan;

    static void CommitFootwork(Actor p,CombatBody body){
        p.X=p.FromX=p.ToX=body.X;p.Y=p.FromY=p.ToY=body.Y;
        p.Facing=body.East?Facing.East:Facing.West;
    }
}
