namespace WenXian.Sim;

// This state belongs to one fight. The owner's real pack, including pre-existing
// wounds, stays intact. Only the wolves remaining on this roster can act.
public sealed class MeetBody {
    public double MaxHealth,Health;
    public List<SpiritWolf>? Pack;
    public int Stalled;
    public ExchangeBlow? Prior;
}

public sealed partial class World {
    public const double MeetHealthFloor=10;
    const int MeetPalmAfter=4;
    MeetBody NewMeetBody(Actor p){
        double hp=FightingStats(p).Health;
        return new(){MaxHealth=hp,Health=hp,Pack=p.Wolves?.ConvertAll(w=>new SpiritWolf{
            Number=w.Number,Level=w.Level,Training=w.Training,Born=w.Born,Health=w.Health
        })};
    }
    public List<SpiritWolf>? CombatPack(Actor p)=>OwnBody(p)?.Meet is {} state?state.Pack:p.Wolves;

    const int MeetMarkOffset=57;
    internal bool StartMeetFight(Actor first,Actor second,int site,int priorityId,bool swapped=false){
        bool Ready(Actor p)=>HasKit(p)&&p.Site==site&&!p.Child&&!p.Moving&&!p.BusyField&&
            p.Encounter==null&&p.Plan==null&&!p.Refining&&!p.SevereWound&&FightingStats(p).Health>MeetHealthFloor;
        if(first==second||!ValidSite(site)||!Ready(first)||!Ready(second)||
            priorityId!=first.Id&&priorityId!=second.Id)return false;
        var (cx,cy)=(Sites[site].X,Sites[site].Y);
        if(!OnMeetStage(site,cx-MeetMarkOffset,cy)||!OnMeetStage(site,cx+MeetMarkOffset,cy))return false;
        if(IsPossessed(first)||IsPossessed(second)){
            ReleasePossession();
            PossessionNote="大会选手登台，附身结束，仅可观战";
        }
        void Stand(Actor p,int offset){
            p.Step=null;p.DuelReady=Tick;
            p.X=p.FromX=p.ToX=cx+offset;p.Y=p.FromY=p.ToY=cy;
            p.Facing=offset<0?Facing.East:Facing.West;
        }
        int right=swapped?-MeetMarkOffset:MeetMarkOffset;
        Stand(first,-right);Stand(second,right);
        var d=new Duel(Tick,site,DuelMotive.Spar,false,first.Id,second.Id,first.Name,second.Name,
            NoBlow,NoBlow,0,0,""){MeetPriority=priorityId};
        EnterFight(d,first,second);
        return true;
    }
    void LeaveMeetStage(Actor p,string note){
        ReleaseFighter(p);
        p.Until=Tick+1;p.Why=note;
    }
    internal void AbortMeetFight(Duel d){
        if(d.MeetPriority==0||!ActiveDuels.Remove(d))return;
        foreach(int id in new[]{d.First,d.Second})
            if(Get(id) is {} p&&ReferenceEquals(p.Encounter,d))LeaveMeetStage(p,"擂台比试中断，离场");
    }

    (string Name,double Power,int Source) FightStrike(Actor p,CombatBody body,bool commit,int turn){
        if(body.Meet is not {} fighter)return ResolveArmedStrike(p,commit,false,turn);
        // Never consume a spell or a relic for a discarded preview. If the
        // current attack cannot get through, close in with the palm instead.
        if(!MeetPalm(p,body)&&fighter.Stalled<MeetPalmAfter){
            var hit=ResolveArmedStrike(p,false,false,turn);
            if(hit.Power>0)return commit?ResolveArmedStrike(p,true,false,turn):hit;
        }
        return ("击掌",Math.Max(.001,FightingStats(p).Damage),-1);
    }
    static ExchangeBlow MeetHit(MeetBody target,string move,ExchangeBlow blow,bool stalledWolf){
        double damage=blow.Loss*target.MaxHealth;
        if(move is "击掌" or "近身搏击"||stalledWolf)damage=Math.Max(1,damage);
        double old=target.Health;
        target.Health=Math.Max(MeetHealthFloor,old-damage);
        if(target.Health<MeetHealthFloor+1e-9)target.Health=MeetHealthFloor;
        return blow with{Loss=(old-target.Health)/target.MaxHealth};
    }

    // An empty Shot is a potential independent strike (swords or claw).
    // Defer calling SecretContact, which advances the caster's ability timers,
    // until that strike's turn. After the clinching impact no defense is spent.
    readonly record struct MeetContact(bool Second,SkillCast? Shot,double Time,long Release,bool Priority,WolfTarget? Wolf=null)
        : IComparable<MeetContact>{
        public int CompareTo(MeetContact other){
            int c=Time.CompareTo(other.Time);
            if(c==0)c=Release.CompareTo(other.Release);
            if(c==0)c=other.Priority.CompareTo(Priority);
            return c!=0?c:(Shot==null).CompareTo(other.Shot==null);
        }
    }
    void ResolveMeetTick(int index,Duel d,Actor a,Actor b,List<SkillCast>? leftBites,List<SkillCast>? rightBites){
        var f=d.Live!;
        List<MeetContact>? events=null;
        void QueueSide(bool second,Actor p,CombatBody me,Actor enemy,CombatBody foe,List<SkillCast>? bites){
            bool priority=d.MeetPriority==p.Id;
            if(PrepareContact(d,me,enemy,foe,out var time,out var pet) is {} shot)
                (events??=new(4)).Add(new(second,shot,time,shot.Release,priority,pet));
            if(bites!=null)foreach(var bite in bites)
                (events??=new(4)).Add(new(second,bite,1,Tick,priority));
            if(AuraOf(p)?.Art is SecretArt.Swords or SecretArt.WolfGod)
                (events??=new(4)).Add(new(second,null,1,Tick,priority));
        }
        QueueSide(false,a,f.A,b,f.B,leftBites);QueueSide(true,b,f.B,a,f.A,rightBites);
        if(events!=null){
            events.Sort();
            foreach(var hit in events){
                var me=hit.Second?f.B:f.A;var target=hit.Second?f.A:f.B;
                var caster=hit.Second?b:a;var defender=hit.Second?a:b;
                var shot=hit.Shot??SecretContact(caster,me,defender,target);
                if(shot==null)continue;
                d=RecordContact(d,defender,target,hit.Second,shot,hit.Wolf);
                if(hit.Shot!=null){
                    var body=me.Meet!;
                    if(shot.Blow.Loss>0)body.Stalled=0;
                    else if(body.Stalled<MeetPalmAfter)body.Stalled++;
                }
                if(target.Meet!.Health<=MeetHealthFloor){
                    ActiveDuels.RemoveAt(index);
                    LeaveMeetStage(caster,"擂台获胜，下台候场");
                    LeaveMeetStage(defender,"擂台落败，下台候场");
                    var won=d with{Tick=Tick,Next=0,Winner=caster.Id,Live=null,Result=defender.Name+"气血降至 10 点，比赛结束"};
                    MeetResult(won,caster.Id);
                    DuelResolved?.Invoke(won);
                    return;
                }
            }
            CompactMeetRounds(d);
        }
        AfterContact(f.A,f.B);AfterContact(f.B,f.A);
        var next=d with{Tick=Tick,Next=Tick+1};
        ActiveDuels[index]=next;a.Encounter=b.Encounter=next;a.Until=b.Until=next.Next;
    }

    // Retain a bounded recent log for the live viewer. Aggregate older hits
    // with the same operation and ordering used when validating a saved fight.
    static void CompactMeetRounds(Duel d){
        if(d.Rounds.Count<=128)return;
        for(int i=0;i<64;i++){
            var r=d.Rounds[i];
            var actor=(r.SecondLeads?d.Live!.B:d.Live!.A).Meet!;
            actor.Prior=Total(actor.Prior??NoBlow,r.SecondLeads?r.Reply:r.Attack);
        }
        d.Rounds.RemoveRange(0,64);
    }
    bool ValidMeetDuel(Duel d){
        if(d.MeetPriority==0)return d.Live?.A?.Meet==null&&d.Live?.B?.Meet==null;
        if(d.Motive!=DuelMotive.Spar||d.MeetPriority!=d.First&&d.MeetPriority!=d.Second||
            d.Live is not {} f||f.Deadline!=long.MaxValue||d.Unit!=null||d.Chase!=null||
            d.CampaignId!=0||d.RaidLeader!=0||d.Guided||d.Stayed||!ValidSite(d.Site))return false;
        return Valid(d.First,f.A,d.Reply)&&Valid(d.Second,f.B,d.Attack);
        bool Valid(int id,CombatBody? body,ExchangeBlow? against){
            if(Get(id) is not {} p||IsPossessed(p)||body?.Meet is not {} m||
                body.Orders!=null||body.Withdrawing||body.Cast is {Manual:true}||
                !double.IsFinite(body.X+body.Y+m.Health+m.MaxHealth)||!OnMeetStage(d.Site,body.X,body.Y)||
                m.Health<=MeetHealthFloor||m.Health>m.MaxHealth||m.Stalled is <0 or >MeetPalmAfter||
                against==null||Math.Abs(m.Health/m.MaxHealth+against.Loss-1)>1e-7||
                m.Prior is {} prior&&(prior.Escaped||prior.Loss is not (>=0 and <=1)||prior.Swing is < -30 or >30||
                    string.IsNullOrEmpty(prior.Move)||prior.Guard==null))return false;
            if(m.Pack==null)return p.Wolves==null;
            if(p.Wolves==null||m.Pack.Count>p.Wolves.Count)return false;
            for(int i=0;i<m.Pack.Count;i++){
                var wolf=m.Pack[i];var old=p.Wolves.Find(w=>w.Number==wolf?.Number);
                if(wolf==null||old==null||i>0&&m.Pack[i-1].Number>=wolf.Number||wolf.Level!=old.Level||wolf.Born!=old.Born||
                    wolf.Training!=old.Training||wolf.Health is not (>0 and <=1))return false;
            }
            return true;
        }
    }
}
