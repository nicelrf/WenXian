using static WenXian.Sim.Design;

namespace WenXian.Sim;

public sealed partial class World {
    static bool HighMove(string name,out Design d)=>Formula.Relics.TryGetValue(name,out d)&&ForgeLaw.Is(d);
    BaseStats RelicBasis(Actor p,int rank)=>stageStats[rank,p.Rank>rank?StageCount(rank)-1:Stage(p)-1];
    public double RelicPower(Actor p,Gear g)=>g.Info.Law is not {} law?g.FixedPower/C("duelForce"):
        p.Rank<law.Rank?0:RelicBasis(p,law.Rank).Damage*g.Info.BasePower/100;
    static double RelicImpact(Design d,double power,double gap,double center,double loss,bool winding)=>d switch{
        Gleam when winding=>power*185/135,
        VerdictBrush when loss>=.65=>power*215/150,
        Summit when center<=12=>power*1.75,
        SunPin when gap>=110=>power*230/165,
        _=>power
    };
    double CombatLoss(Actor p){
        if(OwnBody(p)?.Meet is {} duel)return 1-duel.Health/duel.MaxHealth;
        if(p.Encounter is {} d)return d.Unit?.Loss??(p.Id==d.First?d.Reply.Loss:d.Attack.Loss);
        return WildFighters?.GetValueOrDefault(p.Id)?.Loss??0;
    }
    double ContactPower(SkillCast shot,Actor p,CombatBody target){
        if(!HighMove(shot.Blow.Move,out var kind))return shot.Power;
        bool winding=target.Cast is {Resolved:0} s&&s.Release>Tick;
        shot.MirrorFlare=kind==Gleam&&winding;
        return RelicImpact(kind,shot.Power,LengthOf(shot.FromX-target.X,shot.FromY-target.Y),
            LengthOf(shot.AimX-target.X,shot.AimY-target.Y),CombatLoss(p),winding);
    }
    static int VictimLimit(string name)=>HighMove(name,out var d)?PatternOf(d).Targets:
        name.StartsWith("爆炎符",StringComparison.Ordinal)||Formula.Relics.ContainsKey(name)?3:int.MaxValue;
    bool PreferRelic(Actor p,Gear g,double power,double normal,double remaining,double extra,bool reachable,bool winding){
        bool finish=power>=remaining&&(normal<remaining||g.Kind==WindNail);
        if(g.Charge<GearCost(g)&&!finish&&p.Available<=2&&CombatLoss(p)<.65)return false;
        if(!reachable||normal<=0||finish)return true;
        double gate=Math.Clamp(1+(BehaviorNature(p).Prudence-BehaviorNature(p).Drive)*.002,.85,1.15);
        double value=Math.Min(remaining,power)+extra*.78;
        if(winding||g.Kind==WindNail)value*=1.22;
        if(PatternOf(g.Kind).Wind>=8&&!winding)value*=.84;
        return value>=Math.Min(remaining,normal)*gate;
    }
    (string Name,double Power,int Source) ChooseRelic(Duel d,Actor p,CombatBody me,CombatBody foe,Actor enemy,
        (string Name,double Power,int Source) normal,List<FieldRow>? field){
        if(p.Bag.Worn(GearSlot.Attack) is not {Info.Law:{} law} g||normal.Name==Stomp||!CanAttackWith(p,AttackKind.Artifact))return normal;
        bool fallback=normal.Name==g.Info.Name;
        if(me.TrialAttackUntil>Tick||!ReadyToUse(p,g))return fallback?("",0,-1):normal;
        double gap=FightGap(me,foe);
        if(gap>law.Reach)return fallback?("",0,-1):normal;
        double power=RelicPower(p,g);
        bool winding=foe.Cast is {Resolved:0} s&&s.Release>Tick+law.Wind;
        double loss=CombatLoss(enemy);
        int n=1;double extra=0;
        if(field!=null&&law.Targets>1){
            var origin=g.Kind==TideDrum?me:foe;
            double pair=0;
            foreach(var row in field){
                if(!row.Fighting||row.State.Red==d.Unit!.Red||row.Id==enemy.Id)continue;
                double distance=FightGap(origin,row.Body);
                if(distance>law.Radius){
                    // PlaceArea can aim halfway between two enemies. Count at most one
                    // such partner, since different midpoints cannot share the same cast.
                    if(g.Kind!=TideDrum&&distance<=1.82*law.Radius&&
                        LengthOf((origin.X+row.Body.X)/2-me.X,(origin.Y+row.Body.Y)/2-me.Y)<=law.Reach&&
                        Sight(Area[d.Site],origin.X,origin.Y,row.Body.X,row.Body.Y))
                        pair=Math.Max(pair,Math.Min(power,(1-row.State.Loss)*Stats(row.Person).Health/C("duelForce")));
                    continue;
                }
                if(!Sight(Area[d.Site],origin.X,origin.Y,row.Body.X,row.Body.Y)||
                   g.Kind==TideDrum&&ArrayWall(Area[d.Site],me.X,me.Y,row.Body.X,row.Body.Y))continue;
                double remaining=(1-row.State.Loss)*Stats(row.Person).Health/C("duelForce");
                extra+=Math.Min(remaining,RelicImpact(g.Kind,power,gap,FightGap(origin,row.Body),row.State.Loss,false));
                if(++n>=law.Targets)break;
            }
            if(n==1)extra=pair;
        }
        double estimate=RelicImpact(g.Kind,power,gap,0,loss,winding);
        bool reachable=normal.Power>0&&gap<=DescribeBlow(p,normal.Name,normal.Source).Range;
        if(!fallback&&!PreferRelic(p,g,estimate,normal.Power,(1-loss)*Stats(enemy).Health/C("duelForce"),extra,reachable,winding))return normal;
        return (g.Info.Name,power,-1);
    }
    // Selection happens only at wind-up. A later change of formation never swaps the chosen item.
    (string Name,double Power,int Source) ReleaseMove(Actor p,CombatBody me,SkillCast s,bool commit){
        if(HighMove(s.Blow.Move,out _)){
            var gear=p.Bag.Worn(GearSlot.Attack);
            if(gear==null||gear.Id!=s.RelicId||gear.Info.Name!=s.Blow.Move||me.TrialAttackUntil>Tick||
               !(commit?Trigger(p,gear):ReadyToUse(p,gear)))return ("",0,-1);
            if(commit)TraceForge(p,gear.Kind,"出手");
            return (gear.Info.Name,RelicPower(p,gear),-1);
        }
        return s.Manual?PlayerBlow(p,s.Blow.Move,commit):FightStrike(p,me,commit,me.Casts-1);
    }
    static double WildRelicReach(Design kind,ForgeLaw law)=>kind==TideDrum?Math.Max(1.2,law.Radius/18d)*WildTileSpan:law.Reach;
    bool TryWildRelic(Actor p,WildBeast b,WildFighter f,Region m,int cell,int delay,bool beyondWeapon,bool chosen=false){
        if(p.Bag.Worn(GearSlot.Attack) is not {Info.Law:{} law} g||!ReadyToUse(p,g)||!CanAttackWith(p,AttackKind.Artifact))return false;
        var normal=ResolveArmedStrike(p,false,false);
        double gap=Math.Max(0,Math.Sqrt(m.DistanceSquared(cell,b.Cell))*WildTileSpan-BossCore(b));
        if(gap>WildRelicReach(g.Kind,law))return false;
        int at=g.Kind==TideDrum?cell:b.Cell;
        double radius=Math.Max(1.2,law.Radius/18d);
        var nearby=new List<WildBeast>(law.Targets){b};
        if(law.Targets>1){
            foreach(var e in BeastsOn(b.Map)){
                if(e==b||e.Dead>=0||e.Target!=p.Id&&!(e.Target>0&&p.Party!=null&&Get(e.Target)?.Party==p.Party)||
                   m.DistanceSquared(at,e.Cell)>radius*radius||!WildLine(e,p)||!m.ClearPatch(at,e.Cell))continue;
                nearby.Add(e);
            }
            nearby.Sort((x,y)=>{
                int delta=m.DistanceSquared(at,x.Cell).CompareTo(m.DistanceSquared(at,y.Cell));
                return delta!=0?delta:x.Id.CompareTo(y.Id);
            });
        }
        int n=Math.Min(law.Targets,nearby.Count);
        double power=RelicPower(p,g);
        double Estimate(WildBeast e)=>RelicImpact(g.Kind,power,gap,Math.Sqrt(m.DistanceSquared(at,e.Cell))*18,1-e.Hp,e.Strike>Tick);
        double extra=0;
        for(int i=1;i<n;i++)extra+=Math.Min(Estimate(nearby[i]),nearby[i].Hp*BeastHealth(nearby[i])/C("duelForce"));
        if(!chosen&&normal.Name!=g.Info.Name&&!PreferRelic(p,g,Estimate(b),normal.Power,b.Hp*BeastHealth(b)/C("duelForce"),extra,!beyondWeapon,b.Strike>Tick))return false;
        // Bind this exact item, but leave the shot unpowered until launch.
        StartHuntCast(p,b,f,g.Info.Name,0,-1,false,delay,WildRelicReach(g.Kind,law)/WildTileSpan,g.Id);
        return true;
    }
    bool HighGuard(Actor p,Gear g,ref double left,double threat,bool commit,CombatBody? trial,out bool escape){
        escape=false;
        double loss=CombatLoss(p),basis=RelicBasis(p,g.Tier).Defense;
        var body=OwnBody(p);
        var wild=body==null?WildFighters?.GetValueOrDefault(p.Id):null;
        bool active=g.Kind==StarVeil&&(body?.VeilUntil??wild?.VeilUntil??0)>Tick;
        if(!active){
            double danger=loss+threat;
            if(trial?.TrialWardUntil>Tick)return false;
            if(g.Kind==TwinFish&&danger<.5&&threat<.2)return false;
            if(g.Kind==Scales&&left<basis*1.2)return false;
            if(g.Kind==Cicada){
                if(!commit||p.Encounter?.MeetPriority>0||p.Encounter?.Motive==DuelMotive.Spar||p.Encounter?.Chase!=null)return false;
                bool fleeing=body?.Withdrawing==true||!IsPossessed(p)&&wild?.FleeAgain>Tick&&p.Moving;
                if(fleeing){
                    if(danger<.35)return false;
                }else if(IsPossessed(p)||danger<.65||danger<.85&&BehaviorNature(p).Prudence<BehaviorNature(p).Courage)return false;
            }
            if(!(commit?Trigger(p,g):ReadyToUse(p,g)))return false;
            if(trial!=null)trial.TrialWardUntil=Tick+Month;
            if(g.Kind==StarVeil){
                if(body!=null)body.VeilUntil=Tick+20;
                else if(wild!=null)wild.VeilUntil=Tick+20;
            }
            if(commit){
                if(wild!=null){wild.Ward=g.Kind;wild.WardAt=Tick;}
                TraceForge(p,g.Kind,"护身");
            }
        }
        escape=g.Kind==Cicada;
        double cap=basis*g.Info.BasePower/100;
        left=escape?0:Math.Max(0,left-(g.Kind==StarVeil?Math.Min(left*.4,cap):cap));
        return true;
    }
}
