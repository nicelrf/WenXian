namespace WenXian.Sim;

// A campaign has one clock and one body per participant. Each Duel with Unit
// is a fighter's view of this field, never a reservation on a second fighter.
// A owns the body. B aliases the current enemy's A, including after a reload.
public sealed class WarFighter {
    public bool Red,Out,Escaped,Fleeing,Spared;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Disengaged;
    public int Hunter,HunterHit;
    public long FledAt;
    public int Order,Support,LastHit;
    public long Changed,LastHitAt;
    public double Loss,PriorLoss;
    public int PriorHit;
}

public sealed partial class World {
    sealed class FieldRow(int index,Duel view,Actor actor) {
        public readonly int Index=index;
        public readonly Actor Person=actor;
        public readonly WarFighter State=view.Unit!;
        public readonly CombatBody Body=view.Live!.A;
        public Duel View=view;
        public int Id=>Person.Id;
        public bool Enemy(FieldRow other)=>State.Red!=other.State.Red;
        public bool Up=>!State.Out;
        public bool Fighting=>Up&&(View.RaidLeader==0||!Body.Withdrawing);
        public int Focus=>View.Second;
        public FieldRow? Next;
        public int Aid;
        public int Pressure,ThreatStart,ThreatEnd;
    }
    List<FieldRow> FieldOf(Campaign c,int site=-1){
        var field=new List<FieldRow>();
        for(int i=0;i<ActiveDuels.Count;i++){
            var d=ActiveDuels[i];
            if(d.CampaignId==c.Id&&(site<0||d.Site==site)&&d.Unit!=null&&d.Live!=null)
                field.Add(new(i,d,Get(d.First)!));
        }
        field.Sort((x,y)=>x.Id.CompareTo(y.Id));
        return field;
    }
    void JoinField(Campaign c,Sect a,Sect b,List<Scout> scouts){
        if(scouts.Count<2||scouts.All(s=>s.Fighting))return;
        int map=Area[c.Site];var m=Maps[map];
        double reach=C("warContact");
        var open=new Dictionary<int,List<FieldRow>>();
        var changed=new HashSet<int>();
        bool InReach(Scout x,Scout y)=>x.Red!=y.Red&&x.Gap(y)<=reach&&m.ClearPatch(x.Cell,y.Cell)&&Sight(map,x.X,x.Y,y.X,y.Y);
        void Join(Scout s,int site){
            var p=s.Person;
            if(p.Encounter!=null)return;
            if(!open.TryGetValue(site,out var field))open[site]=field=FieldOf(c,site);
            long end=field.Count>0?field[0].View.Live!.Deadline:Tick+30*I("rounds");
            if(Tick>=end||!HaltOnRoad(p))return;
            FitForBattle(p,true);
            var body=new CombatBody{X=s.X,Y=s.Y,PrevX=s.X,PrevY=s.Y,HomeX=s.X,HomeY=s.Y,East=s.Red,
                Ready=Tick+1+IdentityRoll(Seed,p.Id,unchecked((int)Tick+317))%6};
            var unit=new WarFighter{Red=s.Red};
            if(c.Vanguard.Remove(p.Id,out var march)){
                unit.Loss=unit.PriorLoss=march.Loss;unit.LastHit=unit.PriorHit=march.LastHit;c.Reentries++;
            }
            var d=new Duel(Tick,site,DuelMotive.War,false,p.Id,0,p.Name,"",NoBlow,NoBlow,0,0,"交锋中"){
                CampaignId=c.Id,Unit=unit,Live=new(){A=body,Deadline=end},Next=Tick+1,
                Evidence=a.Name+"与"+b.Name+"因"+c.Cause+"交战"};
            c.Spent.Add(p.Id);changed.Add(site);
            field.Add(new(ActiveDuels.Count,d,p));
            ActiveDuels.Add(d);p.Encounter=d;p.Site=site;
            Set(p,Work.Rest,1,"途中遇敌，就地迎战");
        }
        // Reinforce nearby fights first. Two distant engagements can coexist
        // in the same war without sharing arrows, orders or an end time.
        bool Reinforce(){
            bool added=false;
            foreach(var s in scouts){
                if(s.Person.Encounter!=null)continue;
                foreach(var t in scouts){
                    if(t.Person.Encounter is not {Live:{} live} d||live.Deadline<=Tick||!InReach(s,t))continue;
                    Join(s,d.Site);added|=s.Person.Encounter!=null;break;
                }
            }
            return added;
        }
        while(Reinforce()){}
        foreach(var x in scouts){
            if(!x.Red||x.Person.Encounter!=null)continue;
            foreach(var y in scouts){
                if(y.Person.Encounter!=null||!InReach(x,y))continue;
                int site=Locate(map,x.Cell);
                Join(x,site);Join(y,site);
                if(x.Person.Encounter==null)continue;
                c.Shared=true;
                if(c.Clash==0)c.Clash=Tick;
                while(Reinforce()){}
                break;
            }
        }
        foreach(int site in changed){
            var field=open[site];
            ChooseTargets(field);
            foreach(var r in field){
                if(r.View.Second==0&&r.Next!=null)r.Body.East=r.Next.Body.X>=r.Body.X;
                Publish(r);
            }
        }
    }
    void Publish(FieldRow row,bool preserveClock=false){
        var d=row.View;
        var t=row.Next;
        if(t!=null){
            if(d.Second!=t.Id){
                row.State.Changed=Tick;
            }
            d.Live!.B=t.Body;
        }
        d=d with{
            Second=t==null?d.Second:t.Id,Opponent=t==null?d.Opponent:t.Person.Name,
            Attack=t==null?d.Attack:d.Attack with{Loss=t.State.Loss,Escaped=t.State.Escaped},
            Tick=preserveClock?d.Tick:Tick,Next=preserveClock?d.Next:Tick+1,
            Reply=d.Reply with{Loss=row.State.Loss,Escaped=row.State.Escaped}
        };
        ActiveDuels[row.Index]=row.Person.Encounter=row.View=d;
        row.Person.Until=d.Next;
    }
    // An order changes intent immediately. The body, casting timers and every
    // trajectory already committed stay intact. A fallen order target releases it.
    public bool OrderWar(Actor actor,int targetId){
        if(Get(actor.Id)!=actor||actor.Encounter is not {Unit:{Out:false},Live.A.Withdrawing:false} d||
           Campaigns.Find(c=>c.Id==d.CampaignId) is not {} war)return false;
        var field=FieldOf(war,d.Site);
        var row=field.Find(f=>f.Id==actor.Id)!;
        if(targetId==actor.Id)targetId=0;
        if(targetId!=0&&!field.Exists(f=>f.Id==targetId&&f.Up&&!Separated(row,f)))return false;
        if(!field.Exists(f=>row.Enemy(f)&&f.Up))return false;
        row.State.Order=targetId;
        Pick(row,field,ReadThreats(field));
        row.State.Support=row.Aid;
        Publish(row);
        actor.Why=targetId==0?"自行寻机":(row.Aid!=0?"回护同门":"转攻")+Who(targetId);
        return true;
    }
    // Threats and focus are shared facts for the duration of ONE selection
    // pass. Store indices (no references to past battles) in original order.
    readonly List<(int Index,bool Danger)> fieldThreats=[];
    bool ReadThreats(List<FieldRow> field){
        fieldThreats.Clear();
        bool walls=HasArrayWalls();
        foreach(var e in field){
            e.Pressure=0;
            e.ThreatStart=fieldThreats.Count;
            if(e.Fighting)for(int i=0;i<field.Count;i++){
                var ally=field[i];
                if(!ally.Fighting||!ally.Enemy(e))continue;
                if(ally.Focus==e.Id)e.Pressure++;
                bool danger=e.Body.Cast is {Resolved:0} s&&Threatens(s,ally.Body,ally.Id);
                if(danger||e.Focus==ally.Id)fieldThreats.Add((i,danger));
            }
            e.ThreatEnd=fieldThreats.Count;
        }
        return walls;
    }
    void ChooseTargets(List<FieldRow> field){
        bool walls=ReadThreats(field);
        // Support, positions and previous focus stay unchanged until every pick is complete.
        foreach(var r in field)Pick(r,field,walls);
        foreach(var r in field)r.State.Support=r.Aid;
    }
    bool Separated(FieldRow a,FieldRow b)=>ArrayWall(Area[a.View.Site],a.Body.X,a.Body.Y,b.Body.X,b.Body.Y);
    void Pick(FieldRow r,List<FieldRow> field,bool walls){
        r.Next=null;r.Aid=0;
        if(!r.Up){r.State.Order=0;return;}
        if(IsPossessed(r.Person)){
            // Keep a valid enemy link for display and save/load, without
            // turning it into a new attack, escort or movement order.
            r.State.Order=0;
            r.Next=field.Find(f=>f.Up&&r.Enemy(f)&&f.Id==r.Focus&&!Separated(r,f))??
                field.Where(f=>f.Up&&r.Enemy(f)&&!Separated(r,f)).MinBy(f=>FightGap(r.Body,f.Body));
            return;
        }
        if(r.Body.Withdrawing){
            // Face and retreat from the nearest live threat. Escort and focus
            // orders must not steer a depleted caster back into a firing lane.
            r.State.Order=0;
            foreach(var e in field)
                if(e.Fighting&&r.Enemy(e)&&!Separated(r,e)&&(r.Next==null||FightGap(r.Body,e.Body)<FightGap(r.Body,r.Next.Body)))r.Next=e;
            return;
        }
        if(r.View.RaidLeader!=0&&!field.Exists(e=>e.Fighting&&r.Enemy(e)))return;
        var order=r.State.Order==0?null:field.Find(f=>f.Id==r.State.Order&&f.Up&&!Separated(r,f));
        if(order==null)r.State.Order=0;
        else if(r.Enemy(order)){r.Next=order;return;}
        double best=double.NegativeInfinity;
        var move=FightFooting(r.Person,r.Body);
        bool drum=false;
        if(!Keeper(r.Person)&&r.Body.TrialAttackUntil<=Tick&&r.Person.Bag.Worn(GearSlot.Attack) is {Info.Law.Targets:>1} relic&&ReadyToUse(r.Person,relic)){
            drum=relic.Kind==Design.TideDrum;
            move=DescribeBlow(r.Person,relic.Info.Name,-1);
        }
        foreach(var e in field){
            if(!r.Enemy(e)||!e.Fighting||walls&&Separated(r,e))continue;
            double gap=FightGap(r.Body,e.Body);
            int help=0,pressure=e.Pressure-(r.Fighting&&r.Focus==e.Id?1:0),cluster=0;
            double relief=0;
            if(move.Kind==CastKind.Ground&&(!drum||gap<=move.Radius)){
                foreach(var other in field){
                    if(other==e||!other.Fighting||!r.Enemy(other))continue;
                    if(drum?FightGap(r.Body,other.Body)<=move.Radius&&(!walls||!Separated(r,other)):
                        FightGap(e.Body,other.Body)<move.Radius*1.75){
                        if(++cluster==3)break; // only the first three enter the score
                    }
                }
            }
            if(order!=null){
                // An explicit escort can help even when no attack is imminent.
                if(order!=r&&order.Fighting){
                    bool danger=e.Body.Cast is {Resolved:0} s&&Threatens(s,order.Body,order.Id);
                    double value=230+(danger?115:e.Focus==order.Id?85:0)-FightGap(e.Body,order.Body)*.5;
                    if(value>relief)relief=value;
                }
            }else for(int j=e.ThreatStart;j<e.ThreatEnd;j++){
                var (index,danger)=fieldThreats[j];
                var ally=field[index];
                if(ally==r)continue;
                double value=(danger?32:11)+ally.State.Loss*44+(FightGap(e.Body,ally.Body)<55?17:0)-FightGap(r.Body,ally.Body)*.20;
                if(value>relief){relief=value;help=ally.Id;}
            }
            double score=-gap*(move.Range<75?.88:.47)+Math.Min(2,pressure)*14-Math.Max(0,pressure-2)*19
                +e.State.Loss*59+(gap<move.Range?12:0)+Math.Min(3,cluster)*28+relief;
            // Blocked sight can only lower this score. Keep the exact order of
            // additions on each branch, including the first-wins tie rule.
            double Bonuses(double value){
                if(e.Focus==r.Id&&gap<70)value+=18;
                if(r.State.LastHit==e.Id&&Tick-r.State.LastHitAt<=8)value+=14;
                if(e.Id==r.Focus)value+=Tick-r.State.Changed<6?24:9;
                return value;
            }
            double clear=Bonuses(score);
            if(clear<=best)continue;
            score=!Wild||TerrainSight(Area[r.View.Site],r.Body.X,r.Body.Y,e.Body.X,e.Body.Y)?clear:Bonuses(score-240);
            if(score<=best)continue;
            r.Next=e;best=score;r.Aid=order?.Id??(relief>=17?help:0);
        }
    }
    // Meet the closest visible missile aimed at the protected ally, a little
    // upstream of their feet. No damage modifier or immunity is granted.
    void GuardStep(WarFighter unit,CombatBody me,double stride,ref double vx,ref double vy){
        if(Get(unit.Support)?.Encounter?.Live?.A is not {} ally)return;
        double x=ally.PrevX,y=ally.PrevY;
        long nearest=long.MaxValue;
        var allyFight=Get(unit.Support)!.Encounter!;
        foreach(var d in ActiveDuels){
            if(d.CampaignId!=allyFight.CampaignId||d.RaidLeader!=allyFight.RaidLeader||d.Unit?.Red==unit.Red||d.Live?.A.Cast is not {Kind:CastKind.Bolt,Resolved:0} s||
               !Threatens(s,ally,unit.Support)||s.End>=nearest)continue;
            double dx=s.FromX-s.AimX,dy=s.FromY-s.AimY,span=LengthOf(dx,dy);
            if(span<26)continue;
            // The arrow's endpoint is its maximum range. Stand between the
            // shooter and the ally, not 26 steps short of the far endpoint.
            double back=26;
            if(s.IsArrow){
                double projection=((ally.PrevX-s.AimX)*dx+(ally.PrevY-s.AimY)*dy/(Aspect*Aspect))/span;
                back=Math.Clamp(projection+26,26,span);
            }
            x=s.AimX+dx/span*back;y=s.AimY+dy/span*back;nearest=s.End;
        }
        double dist=LengthOf(x-me.X,y-me.Y);
        if(nearest==long.MaxValue){
            if(dist<60)return;
            vx=vx*.28+stride*(x-me.X)/dist;vy=vy*.28+stride*(y-me.Y)/dist;
        }else if(dist>0){
            double ratio=Math.Min(1,stride*1.55/dist);
            vx=(x-me.X)*ratio;vy=(y-me.Y)*ratio;
        }
    }
    static bool Threatens(SkillCast s,CombatBody body,int id)=>!s.Untargeted&&
        (s.AimedAt==id||InStrikePath(s,body.X,body.Y,warning:true));
    static bool InStrikePath(SkillCast s,double px,double py,bool warning=false){
        if(s.Kind==CastKind.Ground)return LengthOf(px-s.AimX,py-s.AimY)<=s.Radius+(warning?6:0);
        double sx=s.X,sy=s.Y;
        if(!warning&&s.Rush){
            // A blade starts at the end of its committed lunge.
            double k=s.Drive/LengthOf(s.AimX-s.FromX,s.AimY-s.FromY);
            sx=s.FromX+(s.AimX-s.FromX)*k;sy=s.FromY+(s.AimY-s.FromY)*k;
        }
        double dx=s.AimX-sx,dy=(s.AimY-sy)/Aspect;
        double x=px-sx,y=(py-sy)/Aspect;
        double t=Math.Clamp((dx*x+dy*y)/Math.Max(.01,dx*dx+dy*dy),0,1);
        double radius=s.Radius+(warning?4:0);
        return (x-t*dx)*(x-t*dx)+(y-t*dy)*(y-t*dy)<=radius*radius;
    }
    static void MarkEvasion(SkillCast s,int id){
        s.Reactions??=[];s.Evaders??=[];
        if(!s.Reactions.Contains(id))s.Reactions.Add(id);
        if(!s.Evaders.Contains(id))s.Evaders.Add(id);
        if(id==s.AimedAt)s.Evaded=true;
    }
    void RespondOnField(FieldRow r,List<FieldRow> field){
        if(IsPossessed(r.Person))return;
        if(Tick<r.Body.DodgeReady||r.Body.Cast is {Resolved:0} own&&Tick<=own.Release)return;
        FieldRow? urgent=null;
        foreach(var e in field){
            if(!r.Enemy(e)||e.Body.Cast is not {Resolved:0} s||s.Reactions?.Contains(r.Id)==true||
               s.Start>=Tick||!Threatens(s,r.Body,r.Id))continue;
            // Hold the interception lane instead of dodging a charge meant for our ward.
            if(r.Body.WolfWindup)return;
            if(s.Kind==CastKind.Bolt&&r.State.Support==s.AimedAt)continue;
            if(urgent==null||s.End<urgent.Body.Cast!.End)urgent=e;
        }
        if(urgent==null)return;
        var shot=urgent.Body.Cast!;
        shot.Reacted=false;
        bool prior=shot.Evaded;shot.Evaded=false;
        Respond(r.View,r.Person,r.Body,urgent.Body,urgent.Person);
        if(shot.Reacted)(shot.Reactions??=[]).Add(r.Id);
        if(shot.Evaded)MarkEvasion(shot,r.Id);
        shot.Evaded=prior||shot.Evaders?.Contains(shot.AimedAt)==true;
        shot.Reacted=shot.Reactions?.Contains(shot.AimedAt)==true;
    }
}
