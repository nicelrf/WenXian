using static WenXian.Sim.Work;
namespace WenXian.Sim;

// Ground routes are committed once. In the air both pilots share a moving
// intercept, updated on simulation ticks only.
public sealed record Pursuit(long Start,long End,double HunterX,double HunterY,double RunnerX,double RunnerY,bool Caught){
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Airborne {get;init;}
    public Motion At(Actor p,int hunter,double time){
        if(Airborne&&p.Pilot is {} flight)return new(flight.X,flight.Y,p.Facing,true);
        double dx=(p.Id==hunter?HunterX:RunnerX)-p.X,dy=(p.Id==hunter?HunterY:RunnerY)-p.Y;
        double f=Math.Clamp((time-Start)/(End-Start),0,1);
        if(p.Leg is {Style:Gait.Run,Length:>0} leg)f=leg.At(f,p)/leg.Length;
        return new(p.X+dx*f,p.Y+dy*f,Motion.Direction(dx,dy,p.Facing));
    }
}

public sealed partial class World {
    public List<Duel> ActiveDuels=new();
    static double CellsApart(double x,double y)=>Math.Sqrt((x*x+4*y*y)/2048);

    // A straight retreat within the same settlement must also leave a clear path back to its gate.
    static bool ClearRun(Region map,Actor p,double x,double y){
        if(!double.IsFinite(x)||!double.IsFinite(y))return false;
        int from=map.CellAt(p.X,p.Y),to=map.CellAt(x,y);
        return map.Land(from)&&map.Land(to)&&map.ClearPatch(from,to)&&
            map.ClearPatch(to,map.Center(p.Site));
    }
    Pursuit? PlanPursuit(Actor hunter,Actor runner,bool headStart=false){
        var map=Maps[Area[runner.Site]];
        bool Clear(Actor p,double tx,double ty)=>ClearRun(map,p,tx,ty)&&GroundClear(Area[p.Site],p.X,p.Y,tx,ty);
        double hx0=hunter.Pilot?.X??hunter.X,hy0=hunter.Pilot?.Y??hunter.Y;
        double x=runner.X,y=runner.Y,dx=x-hx0,dy=y-hy0;
        double bearing=Math.Atan2(2*dy,dx);
        double speed=WalkingPace(hunter)*PaceRatio(Gait.Run),pace=WalkingPace(runner)*PaceRatio(Gait.Run)*C("fleePace")/100;
        var h=PlanLeg(hunter,Gait.Run,0);var r=PlanLeg(runner,Gait.Run,0);
        int hunt=GiantTime(hunter),flee=GiantTime(runner);
        double TimeFor(FootLeg leg,double distance,double speed){
            double time=(distance+Math.Max(0,distance-leg.Limit)*(leg.Slowdown-1))/speed;
            int boost=ReferenceEquals(leg,h)?hunt:flee;
            return boost==0?time:StepDuration(time*TickRate,boost)/TickRate;
        }
        double Reach(double seconds){
            double run=(hunt==0?seconds:StepClock(seconds*TickRate,hunt)/TickRate)*speed;
            return Math.Min(run,h.Limit)+Math.Max(0,run-h.Limit)/h.Slowdown;
        }
        const double reach=.55;
        // Prefer the longest clear escape and try either side of a blocked route.
        for(int length=I("chaseRange");length>=0;length--){
            for(int turn=0;turn<=(length==0?0:8);turn++){
                double angle=bearing+((turn+1)/2)*(turn%2==0?1:-1)*Math.PI/8;
                double rx=Math.Cos(angle)*length*Math.Sqrt(2048),ry=Math.Sin(angle)*length*Math.Sqrt(512);
                if(length>0&&!Clear(runner,x+rx,y+ry))continue;
                if(headStart){
                    // Keep the whole route while the hunter is occupied elsewhere.
                    // A cornered runner stays in place for the same escape window.
                    var durationToSafety=TimeFor(r,length==0?I("chaseRange"):length,pace);
                    long until=Tick+Math.Max(1,(long)Math.Ceiling(durationToSafety*TickRate));
                    return new(Tick,until,hx0,hy0,x+rx,y+ry,false);
                }
                double Gap(double f)=>CellsApart(dx+rx*f,dy+ry*f)-reach;
                double Elapsed(double f)=>TimeFor(r,length*f,pace);
                bool Catches(double f)=>Gap(f)<=Reach(Elapsed(f));
                // Check the point where the hunter loses speed too. An early
                // catch is still possible if the runner would win a longer race.
                double lo=0,hi=1;
                if(length>0&&Gap(0)<h.Limit&&Gap(1)>h.Limit){
                    double t=TimeFor(h,h.Limit,speed);
                    t=(flee==0?t:StepClock(t*TickRate,flee)/TickRate)*pace;
                    double split=(Math.Min(t,r.Limit)+Math.Max(0,t-r.Limit)/r.Slowdown)/length;
                    if(split<1&&Catches(split))hi=split;
                }
                bool caught=length==0||Catches(0)||Catches(hi);
                if(caught&&length>0)for(int i=0;i<32;i++){
                    double mid=(lo+hi)*.5;
                    if(Catches(mid))hi=mid;else lo=mid;
                }
                double duration=length==0?TimeFor(h,Math.Max(0,Gap(0)),speed):Elapsed(hi);
                double gap=CellsApart(dx+rx*hi,dy+ry*hi);
                double scale=gap<=reach?0:Math.Min(gap-reach,Reach(duration))/gap;
                double hx=hunter.X+(dx+rx*hi)*scale,hy=hunter.Y+(dy+ry*hi)*scale;
                if(!Clear(hunter,hx,hy)||!Clear(runner,x+rx*hi,y+ry*hi)||
                    caught&&!Sight(Area[hunter.Site],hx,hy,x+rx*hi,y+ry*hi))continue;
                long ticks=Math.Max(1,(long)Math.Ceiling(duration*TickRate));
                return new(Tick,Tick+ticks,hx,hy,x+rx*hi,y+ry*hi,caught);
            }
        }
        return null;
    }
    void EnterDuel(Duel d,Actor p,Actor other){
        p.Encounter=d;
        p.Focus=0;p.Target=p.Pending=-1;
        string why=d.Chase!=null?(p.Id==d.Winner?"追击":"败退，躲避")+other.Name:
            "与"+other.Name+d.Title+"，寻找出手机会";
        Set(p,Rest,d.Next-Tick,why);
        if(d.Chase is {} chase){
            var end=chase.At(p,d.Winner,chase.End);
            p.Leg=PlanLeg(p,Gait.Run,CellsApart(end.X-p.X,end.Y-p.Y)) with{GiantTicks=GiantTime(p)};
        }
    }
    Duel Schedule(Duel d,Actor a,Actor b){
        ActiveDuels.Add(d);
        EnterDuel(d,a,b);EnterDuel(d,b,a);
        return d;
    }
    void Release(Actor a,Actor b){ReleaseFighter(a);ReleaseFighter(b);}
    void ReleaseFighter(Actor p){
        if(p.Encounter is not {} current)return;
        ClearPursuitWolves(p);
        if(current.Live is {} live)CommitFootwork(p,p.Id==current.First?live.A:live.B);
        if(current.Chase is {} chase){
            var point=chase.At(p,current.Winner,Tick);
            p.X=p.ToX=p.FromX=point.X;p.Y=p.ToY=p.FromY=point.Y;p.Facing=point.Facing;
            if(chase.Airborne&&p.Pilot!=null&&p.Id==current.Winner&&CanTouchDown(p,p.X,p.Y))
                EndHuntFlight(p);
        }
        p.Leg=null;p.Encounter=null;p.Until=Tick+Month;p.Since=Tick;p.Why="交手已毕，暂歇调息";
        if(p.Pilot!=null&&current.Chase?.Airborne==true){p.Until=p.End;p.Why=WayName(p.Mode)+"脱离追击";}
    }
    void AdvanceDuels(){
        foreach(var c in Campaigns)if(c.Shared)StepField(c);
        if(ActiveDuels.Exists(d=>d.Relief!=null))
            foreach(var d in ActiveDuels.Where(d=>d.Relief!=null).ToArray())RespondToRaid(d);
        if(ActiveDuels.Exists(d=>d.RaidLeader>0&&d.Live!=null)){
            foreach(var lead in ActiveDuels.Where(d=>d.First==d.RaidLeader&&d.Live!=null).ToArray())
                StepField(null,lead.Site,RaidField(lead.RaidLeader));
        }
        // Personal duels and pursuit routes still own two participants.
        for(int i=ActiveDuels.Count-1;i>=0;i--){
            if(i>=ActiveDuels.Count)continue; // Another battle may have ended the campaign.
            var d=ActiveDuels[i];
            if(d.Unit!=null&&d.Live!=null)continue;
            if(d.Chase is {Airborne:true}){
                if(d.RaidRun is {Fugitives.Count:>0} fleeing)ReleaseEscapes(fleeing);
                if(d.Chase.Start<Tick)StepAirPursuit(i,d);
                continue;
            }
            if(d.CampaignId!=0&&d.Unit!=null&&d.Chase is {} route&&CoveredRetreat(d,Get(d.First)!,Get(d.Second)!,route,out bool allied)){
                ActiveDuels.RemoveAt(i);
                var runner=Get(d.First)!;var hunter=Get(d.Second)!;
                var point=MotionAt(runner);var end=MotionAt(hunter);
                if(!allied&&MemberOf(runner) is {WildCourt:true})Attach(runner,5);
                Settle(d with{Chase=new(route.Start,Tick,end.X,end.Y,point.X,point.Y,false)},runner,hunter,d.Result+(allied?"，盟友掩护脱身":"，同门掩护脱身"));
                continue;
            }
            if(d.RaidRun is {Fugitives.Count:>0} run)ReleaseEscapes(run);
            if(d.Next>Tick)continue;
            var a=Get(d.First)!;var b=Get(d.Second)!;
            if(d.Chase is not {} chase){StepFight(i,d,a,b);continue;}
            ActiveDuels.RemoveAt(i);
            string who=d.Winner==a.Id?b.Name:a.Name;
            Settle(d,a,b,d.Result+(chase.Caught?"，追上击杀":"，"+who+"脱身"),chase.Caught);
        }
        if(Wild&&ActiveDuels.Count>0)FlyWithdrawingFighters();
    }
    // Only a live instance can be stopped. Release samples the current position before
    // Settle records injuries, defers a vendetta and applies recovery.
    public Duel? StayDuel(Duel d){
        if(d.MeetPriority!=0)return null;
        if(LeadingHunt(d) is {} lead)d=lead;
        if(d.Unit==null||d.RaidRun!=null)return Disengage(d,false);
        if(d.RaidLeader!=0)return ReferenceEquals(Get(d.First)?.Encounter,d)?
            EndRaid(RaidField(d.RaidLeader),"天道止戈"):null;
        if(!ReferenceEquals(Get(d.First)?.Encounter,d)||Campaigns.Find(c=>c.Id==d.CampaignId) is not {} war)return null;
        EndWar(war);
        return d with{Next=0,Tick=Tick,Stayed=true,Winner=0,Live=null,Rounds=[],Chase=null,Result="天道调停，双方撤军"};
    }
    Duel? Disengage(Duel d,bool closing){
        if(d.MeetPriority!=0||!d.Ongoing||!closing&&d.Next<=Tick||Get(d.First) is not {} a||Get(d.Second) is not {} b||
            !ReferenceEquals(a.Encounter,d)||!ReferenceEquals(b.Encounter,d)||!ActiveDuels.Remove(d))return null;
        return Settle(d with{Winner=0,Stayed=true},a,b,
            d.Chase==null?(d.Motive==DuelMotive.War?"鸣金收兵，双方撤出战阵":d.Motive==DuelMotive.Attack?"双方收招":"双方收招，未交付财物"):"追击中止，双方保住性命");
    }
    void InterruptDuel(Duel d,Actor departed,bool terrain=false){
        if(d.MeetPriority!=0){
            if(ReferenceEquals(departed.Encounter,d)){
                AbortMeetFight(d);
                MeetResult(d with{Tick=Tick,Next=0,Live=null,Result=terrain?"场地受损，交手中断":departed.Name+"离场，交手中断"},0);
            }
            return;
        }
        if(LeadingHunt(d) is {} lead){
            FinishEscape(lead.RaidRun!,d,terrain?"地形突变，追击中止":null);
            return;
        }
        if(d.RaidLeader!=0&&d.Live!=null){
            if(ReferenceEquals(Get(d.First)?.Encounter,d))
                EndRaid(RaidField(d.RaidLeader),terrain?"地形突变，交手中止":departed.Name+"离场，交手中止",departed);
            return;
        }
        if(d.Unit!=null&&d.Live!=null){RemoveFromLine(d,departed,terrain);return;}
        ActiveDuels.Remove(d);
        Settle(d with{Winner=0},Get(d.First)!,Get(d.Second)!,terrain?"地形突变，双方中止交手":departed.Name+"另因身故，交手中止",false,departed);
    }
    bool ValidRounds(Duel d){
        if(d.Unit!=null)return ValidSortie(d);
        if(d.Stayed&&(d.Ongoing||d.Winner!=0||d.Fallen!=0||d.Property!=""))return false;
        if(d.Rounds==null||d.Rounds.Count>(d.MeetPriority!=0?128:1024)||d.Started<0||d.Started>d.Tick||!Enum.IsDefined(d.Motive)||
           d.Motive==DuelMotive.Spar&&d.Chase!=null)return false;
        static bool Good(ExchangeBlow? b)=>b!=null&&b.Move!=null&&b.Guard!=null&&b.Swing is >=-30 and <=30&&b.Loss is >=0 and <=1;
        var attack=d.Live?.A.Meet?.Prior??NoBlow;var reply=d.Live?.B.Meet?.Prior??NoBlow;
        long when=d.Started,lastA=d.Started,lastB=d.Started;
        foreach(var r in d.Rounds){
            if(r==null||!Good(r.Attack)||!Good(r.Reply)||r.Tick>d.Tick||
                r.Tick<when||r.CastAt<0||r.Launched<=r.CastAt||r.Tick<r.Launched||
                !Enum.IsDefined(r.Kind)||!double.IsFinite(r.AimX+r.AimY+r.ImpactX+r.ImpactY+r.TargetX+r.TargetY))return false;
            bool outside=r.Source!=0;
            if(outside?(r.Target!=(r.SecondLeads?d.First:d.Second)||!KnownId(r.Source)||r.Source==d.First||r.Source==d.Second):r.CastAt<d.Started)
                return false;
            var hit=r.SecondLeads?r.Reply:r.Attack;
            if(r.Rush&&r.Kind!=CastKind.Melee||r.Counter&&r.FollowUp||hit.Move==NoBlow.Move||(r.SecondLeads?r.Attack:r.Reply)!=NoBlow||r.Dodged&&!r.Miss||r.Miss&&(hit.Loss!=0||hit.Escaped))return false;
            bool independent=IndependentHit(hit.Move);
            if(!outside&&(independent?r.Kind!=(hit.Move==WolfBite?CastKind.Melee:CastKind.Ground)||r.Launched!=r.Tick||r.CastAt!=r.Tick-1:
                r.CastAt<(r.SecondLeads?lastB:lastA)))return false;
            if(r.SecondLeads){reply=Total(reply,hit);if(!independent&&!outside)lastB=r.Tick;}
            else{attack=Total(attack,hit);if(!independent&&!outside)lastA=r.Tick;}
            when=r.Tick;
        }
        if(attack!=d.Attack||reply!=d.Reply)return false;
        if(d.Chase is not {} chase)return d.Fallen==0&&(d.Live!=null)==d.Ongoing;
        if(d.Live!=null||chase.Start<when||chase.Start>d.Tick||chase.End<=chase.Start||
            !double.IsFinite(chase.HunterX+chase.HunterY+chase.RunnerX+chase.RunnerY)||
            attack.Escaped||reply.Escaped||Math.Max(attack.Loss,reply.Loss)!=1)return false;
        if(d.Winner==0)return !d.Ongoing&&d.Fallen==0&&d.Tick<=chase.End;
        return d.Winner==(attack.Loss>reply.Loss?d.First:d.Second)&&
            (d.Ongoing?d.Next==chase.End:d.Tick==chase.End&&chase.Caught==(d.Fallen!=0));
    }
    bool ValidLiveBody(Duel d,CombatBody? body){
        if(body==null||!double.IsFinite(body.X+body.Y+body.PrevX+body.PrevY+body.HomeX+body.HomeY+body.DashX+body.DashY)||
           !double.IsFinite(body.PushX+body.PushY)||LengthOf(body.PushX,body.PushY)>3.401||
           body.PushUntil<0||body.PushUntil>Tick+3||body.CounterUntil<0||body.CounterUntil>Tick+9||
           body.FollowUntil<0||body.FollowUntil>Tick+7||body.RushUntil<0||body.RushUntil>Tick+11||
            body.Ready<0||body.DodgeReady<0||body.Casts<0||body.Casts>(d.MeetPriority==0?64:Tick-d.Started)||body.Steps<0||
           LengthOf(body.X-body.HomeX,body.Y-body.HomeY)>225.001+(Wild&&d.BreakOnRetreat?36*(Tick-d.Started):0)||
           LengthOf(body.X-body.PrevX,body.Y-body.PrevY)>36||
           LengthOf(body.DashX,body.DashY)>12)return false;
        bool manualExit=body.Withdrawing&&body.Orders!=null;
        if(body.Orders is {} q&&(PossessedId!=(d.Live!.A==body?d.First:d.Second)||!GoodAim(q.X,q.Y)||
            q.Strike is {Length:0 or >96}||!GoodAim(q.MoveX??q.X,q.MoveY??q.Y)||
            manualExit&&(q.Moving||q.Strike!=null||body.Cast!=null||body.WolfWindup||d.Motive is DuelMotive.Spar or DuelMotive.Assault)))
            return false;
        var owner=Get(d.Live!.A==body?d.First:d.Second);
        if(!ValidFightPack(d,owner,body))return false;
        bool healing=body.HealWolf!=0||body.LastHeal!=0||body.HealRelease!=0;
        if(healing||body.Withdrawing&&!manualExit){
            if(owner==null||d.Motive==DuelMotive.Assault)return false;
            if(body.Withdrawing&&!manualExit){
                if(body.WolfWindup||!d.BreakOnRetreat&&(d.Motive==DuelMotive.Spar||
                   owner.Path is not (Discipline.Spell or Discipline.Spirit)||body.Cast!=null))return false;
            }
            if(healing){
                // A later strike can break the staff after a heal. Only a pending cast still needs it usable.
                if(d.MeetPriority==0&&!HasStaff(owner)&&
                    (body.LastHeal<=0||body.HealRelease!=0||owner.Path!=Discipline.Spirit||
                     owner.Wearing(BodySlot.Weapon) is not {Broken:true,Info.Style:Armory.Staff}))return false;
                if(body.HealWolf<0||body.HealWolf>owner.WolfSerial||
                    body.LastHeal<0||body.LastHeal>Tick||body.LastHeal!=0&&body.LastHeal<d.Started||
                    body.HealRelease!=0&&(body.HealRelease<=Tick||body.HealRelease>Tick+4||body.Cast!=null)||
                    d.Motive==DuelMotive.Spar&&d.MeetPriority==0&&body.HealWolf!=0)return false;
            }
        }
        if(body.VeilUntil<0||body.VeilUntil>Tick+20||body.TrialAttackUntil<0||body.TrialAttackUntil>Tick+Month)return false;
        if(body.Cast is not {} c)return true;
        if(c.Victims==null||c.Untargeted&&(!c.Manual||c.Presses||c.AimedAt!=0||
            !PhysicalManualCast(d,c)&&(!FreeSparCast(d,c)&&c.Resolved>0&&!c.Miss||c.Victims.Length!=0))||
           PhysicalManualCast(d,c)&&(c.Victims.Any(id=>id==owner?.Id||!KnownId(id))||
               c.Victims.Distinct().Count()!=c.Victims.Length||c.Victims.Length>0&&(c.Resolved==0||c.Miss)))return false;
        if(c.SpellForm>Actor.SpellForms||c.SpellForm>0&&c.SourceLaw==null)return false;
        if(c.SourceLaw is int source&&((uint)source>=Laws.Count||
           Get(d.Live!.A==body?d.First:d.Second)?.Arts.Contains(source)!=true||
           Laws[source].Skills is not [var skill,..]||!Enum.IsDefined(skill)||SkillRules.For(skill).All.Length!=4||
           c.Blow?.Move?.StartsWith(SkillName(skill),StringComparison.Ordinal)!=true))return false;
        if(c.Start<d.Started||c.Start>Tick||c.Release<=c.Start||c.End<c.Release||c.End-c.Release>20||
           c.Resolved==0&&c.End<=Tick||c.Resolved>0&&(c.Resolved<c.Release||c.Resolved>c.End||c.Resolved>Tick||Tick-c.Resolved>=3)||
           !Enum.IsDefined(c.Kind)||c.Blow==null||string.IsNullOrEmpty(c.Blow.Move)||c.Blow.Guard==null||
           c.Blow.Loss is not (>=0 and <=1)||!double.IsFinite(c.FromX+c.FromY+c.AimX+c.AimY+c.X+c.Y+c.PrevX+c.PrevY+c.Radius+c.Power)||
           !double.IsFinite(c.Drive+c.Reach)||c.Drive is <0 or >47||c.Reach<0||
           c.Rush!=(c.Drive>0)||c.Counter&&c.FollowUp||c.Rush&&(c.Kind!=CastKind.Melee||body.RushUntil!=c.Release+1||
             c.Reach<=0||LengthOf(c.AimX-c.FromX,c.AimY-c.FromY)<c.Drive)||
           (c.Blow.Move==Stomp?c.Kind!=CastKind.Ground||c.Radius!=StompRadius:c.Radius<1||c.Radius>(d.Unit==null&&c.Blow.Move!="惊潮鼓"?30:38))||c.Power<0||
           (Tick>=c.Release)!=(c.Power>0)||c.Miss&&c.Resolved==0)return false;
        if(HighMove(c.Blow.Move,out var kind)){
            var law=PatternOf(kind);
            if(c.RelicId<=0||c.RelicId>GearSeq||law.Wind==0||c.Kind!=(law.Targets>1?CastKind.Ground:CastKind.Bolt)||
               c.Radius!=law.Radius||c.Victims.Length>law.Targets||c.Reach!=law.Reach||c.SourceLaw!=null||
               Tick<c.Release&&Get(d.Live!.A==body?d.First:d.Second)?.Bag.Worn(GearSlot.Attack)?.Id!=c.RelicId)return false;
        }else if(c.RelicId!=0)return false;
        double span=LengthOf(c.AimX-c.FromX,c.AimY-c.FromY);
        var weapon=Get(d.Live!.A==body?d.First:d.Second)?.Wearing(BodySlot.Weapon)?.Info;
        if(weapon is {Style:Armory.Bow}&&weapon.Name==c.Blow.Move){
            var bow=BowSpec.For(weapon);
            if(!c.IsArrow||c.Kind!=CastKind.Bolt||c.Rush||c.Radius!=7||c.Reach!=bow.Range||
               Math.Abs(span-bow.Range)>1e-6||c.Release-c.Start!=bow.DrawTicks||c.End-c.Release!=bow.FlightTicks)return false;
        }else if(c.IsArrow||c.Release-c.Start>10||c.Reach>195||span>201)return false;
        double f=c.Release>=c.End?1:Math.Clamp((Tick-c.Release)/(double)(c.End-c.Release),0,1);
        if(c.Resolved==0){
            if(Tick<c.Release)f=0;
            if(c.X!=c.FromX+(c.AimX-c.FromX)*f||c.Y!=c.FromY+(c.AimY-c.FromY)*f)return false;
        }
        return true;
    }
    internal void RestoreDuels(){
        if(ActiveDuels==null||ActiveDuels.Count>People.Count)throw new InvalidDataException("在场交手数异常");
        foreach(var d in ActiveDuels){
            if(d==null||!ValidMeetDuel(d))throw new InvalidDataException("擂台交手或先手签异常");
            if(d?.Unit!=null&&d.Live!=null){
                RestoreSortie(d);
                continue;
            }
            bool Ready(Actor? p)=>p!=null&&p.Encounter==null&&!p.Child&&!p.Moving&&p.Act==Rest&&p.Site==d.Site&&p.Until==d.Next&&
                p.DuelReady<=Tick&&p.Focus==0&&p.Plan==null;
            if(d==null||!d.Ongoing||d.Tick>Tick||d.Next<=Tick||!ValidRounds(d)||
                d.Result==null||d.Evidence==null||d.Property!=""||d.First==d.Second||!ValidSite(d.Site)||d.Fallen!=0||
                d.Attack.Escaped||d.Reply.Escaped||
                string.IsNullOrWhiteSpace(d.Challenger)||string.IsNullOrWhiteSpace(d.Opponent)||!Ready(Get(d.First))||!Ready(Get(d.Second)))
                throw new InvalidDataException("在场交手与修士状态不符");
            Actor a=Get(d.First)!,b=Get(d.Second)!;
            if(d.Chase is {} c){
                var map=Maps[Area[d.Site]];
                var hunter=d.Winner==a.Id?a:b;var runner=hunter==a?b:a;
                if(d.Winner==0||(c.Airborne?!ValidAirPursuit(d,hunter,runner,map):
                    hunter.Pilot!=null||runner.Pilot!=null||!ClearRun(map,hunter,c.HunterX,c.HunterY)||
                    !ClearRun(map,runner,c.RunnerX,c.RunnerY)))
                    throw new InvalidDataException("追击路线无效");
            }else if(a.Pilot!=null||b.Pilot!=null||d.Winner!=0||d.Next!=Tick+1||d.Tick!=Tick||d.Live is not {} f||f.Deadline<=d.Started||d.MeetPriority==0&&f.Deadline>d.Started+240||
                     !ValidLiveBody(d,f.A)||!ValidLiveBody(d,f.B))
                throw new InvalidDataException("即时战斗位置或招式状态异常");
            a.Encounter=b.Encounter=d;
        }
        foreach(var d in ActiveDuels)if(d.Unit!=null&&d.Live!=null&&d.RaidLeader==0)LinkSortie(d);
        RestoreRaids();
        ValidateControlCombat();
    }
}
