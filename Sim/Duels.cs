using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

public enum DuelMotive { Spar, Wealth, Blood, War, Assault, Attack }
public sealed record ExchangeBlow(string Move,string Guard,double Loss,bool Escaped,int Swing=0);
public sealed record DuelRound(long Tick,bool SecondLeads,ExchangeBlow Attack,ExchangeBlow Reply){
    public int Source {get;init;}
    public int Target {get;init;}
    public int AimedAt {get;init;}
    public int Targets {get;init;}
    public bool Intercepted {get;init;}
    public double SourceLoss {get;init;}
    public double TargetLoss {get;init;}
    public bool Rush {get;init;}
    public bool Counter {get;init;}
    public bool FollowUp {get;init;}
    public bool Predicted {get;init;}
    public long CastAt {get;init;}
    public long Launched {get;init;}
    public bool Miss {get;init;}
    public bool Dodged {get;init;}
    public CastKind Kind {get;init;}
    public double AimX {get;init;}
    public double AimY {get;init;}
    public double ImpactX {get;init;}
    public double ImpactY {get;init;}
    public double TargetX {get;init;}
    public double TargetY {get;init;}
}
public sealed record Duel(long Tick,int Site,DuelMotive Motive,bool Guided,int First,int Second,
    string Challenger,string Opponent,ExchangeBlow Attack,ExchangeBlow Reply,int Winner,int Fallen,string Result){
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int BloodVictim {get;init;}
    // The arena lots decide exact simultaneous impacts only. Zero is an ordinary duel.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int MeetPriority {get;init;}
    public long Started {get;init;}=Tick;
    public LiveFight? Live {get;init;}
    public int CampaignId {get;init;}
    // One field per attacking leader. Only that leader holds the claim.
    public int RaidLeader {get;init;}
    public RaidPrize? Stake {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public RaidAid? Relief {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool SoloRaid {get;init;}
    public RaidAftermath? RaidRun {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int[]? RaidFallen {get;init;}
    [JsonIgnore] public int DeathCount=>RaidFallen?.Length??(Fallen!=0?1:0);
    public WarFighter? Unit {get;init;}
    public long Next {get;init;}
    public List<DuelRound> Rounds {get;init;}=[];
    public Pursuit? Chase {get;init;}
    public bool Stayed {get;init;}
    [JsonIgnore] public bool Ongoing=>Next!=0;
    public string Stage(int id)=>MeetPriority!=0?"擂台斗法":Chase==null?"斗法":Chase.Airborne?
        (id==Winner?"空中追击":"逃避追杀"):id==Winner?"追击":"奔逃";
    public string Evidence {get;init;}="";
    public string Property {get;init;}="";
    [JsonIgnore] public string Title=>MeetPriority!=0?"大会斗法":RaidLeader!=0&&!SoloRaid?"合谋夺宝":Motive switch{DuelMotive.Spar=>"切磋",DuelMotive.Wealth=>"争财",DuelMotive.War=>"宗战",DuelMotive.Assault=>"袭击",DuelMotive.Attack=>"私斗",_=>"寻仇"};
    [JsonIgnore] public bool BreakOnRetreat=>Motive is DuelMotive.Wealth or DuelMotive.Attack;
    [JsonIgnore] public string Verdict=>Unit!=null&&Chase==null&&!Stayed?(Ongoing?(Unit.Out?"已退阵":"混战中"):Unit.Escaped?"脱身退阵":Fallen!=0?"阵亡":Unit.Out?"败退":"收兵"):Stayed?"天道止戈":Ongoing?(Chase==null?"交锋中":"追击中"):Winner==0?"未分胜负":(Winner==First?Challenger:Opponent)+"胜";
}
public sealed partial class Actor {
    [JsonIgnore] public Duel? Encounter {get;set{field=value;ChangedActivity();}}
    public long DuelReady;
    public bool SevereWound;
}

public sealed partial class World {
    public const int DuelLimit=100;
    public List<Duel> Duels=new();
    // Diagnostics can inspect a completed fight synchronously, before its turn data is discarded.
    internal event Action<Duel>? DuelResolved;
    internal static Duel OutcomeOnly(Duel d)=>d with{Relief=null,Attack=NoBlow,Reply=NoBlow,Rounds=[],Chase=null,Live=null,Unit=null};
    public long Spars,Raids,Feuds,Assaults,PrivateDuels,Misses,Dodges,DuelDeaths,LongDuels,DuelRounds,Chases,Escapes;
    static readonly ExchangeBlow NoBlow=new("未出招","",0,false);

    public string DuelStatus(Actor p)=>DuelStatus(p,false);
    string DuelStatus(Actor p,bool practice){
        if(!HasKit(p))return "须为在世成年修士";
        if(p.Encounter is {} d)return d.Stage(p.Id)+"中";
        if(p.Moving)return "途中不能交手";
        if(p.Act==Heal)return p.SevereWound?"重伤调养中":"养伤中";
        if(!practice&&p.DuelReady>Tick)return "休整尚余 "+MonthsLeft(p.DuelReady,Tick);
        if(!OpenShop(p)||p.Mind.Interrupted)return "须无约，正在小憩、打坐或论道";
        return "";
    }
    public static bool HasFeud(Actor p,int opponent)=>p.Ties?.Cases?.Any(x=>
        x.Cause==Offense.Blood&&x.Proof!=null&&x.Target==opponent&&x.Master==0&&x.Active)==true;
    static bool HasRansom(Actor p)=>p.Available>0||p.Bag.Gear.Exists(g=>!g.Equipped);
    bool Armed(Actor p)=>WolfPresent(p)||p.UsableWeapon!=null||PreviewSchool(p)!=null||KitStrike(p,false,false,false)!=null;
    public string DuelBlock(Actor a,Actor b,DuelMotive motive)=>CheckDuel(a,b,motive,true);
    string CheckDuel(Actor a,Actor b,DuelMotive motive,bool guided,bool opening=false){
        if(motive==DuelMotive.Attack&&(!guided||!IsPossessed(a)&&!opening))return "须附身后亲自发起攻击";
        if(motive==DuelMotive.Assault&&guided)return "心魔袭击由修士自行发起";
        if(motive==DuelMotive.War&&guided)return "宗门交战须在行军途中或据点附近遇敌";
        if(a.BusyField||b.BusyField)return "目前无法交手";
        if(motive==DuelMotive.Spar&&Openings!=null&&(OpeningBody(a)!=null||OpeningBody(b)!=null))return "须先收招再切磋";
        if(a.Encounter!=null||b.Encounter!=null)return "交手尚未结束";
        if(!Enum.IsDefined(motive)||a==b||a.Site!=b.Site)return "须选同一地点的另一人";
        // At a decision deadline the initiator has already completed the previous task.
        if(guided||motive==DuelMotive.Spar){
            string stop=DuelStatus(a);if(stop!="")return stop;
        }else if(!HasKit(a)||a.Moving||a.Plan!=null||a.Act==Heal||a.DuelReady>Tick)return "暂不可出手";
        string reason=DuelStatus(b);if(reason!="")return reason;
        if(motive==DuelMotive.Blood&&!HasFeud(a,b.Id))return "没有指向此人的未结血仇或目击证言";
        if(motive==DuelMotive.Wealth&&!HasRansom(b))return "对方没有灵石或备用法器";
        if(motive==DuelMotive.Spar&&(Shuns(a,b.Id)||Shuns(b,a.Id)))return "旧怨未解，不愿切磋";
        if(!opening&&!Armed(a))return "发起者没有可用招式、器符或武器";
        if(motive==DuelMotive.Spar&&!Armed(b))return "对方暂时无招可用";
        return "";
    }
    // A local encounter only. Do not inspect the entire population or pick a
    // victim behind a closed door, in another settlement or through an obstacle.
    internal bool SeekPlunder(Actor a){
        if(IsPossessed(a))return false;
        if(Tick==0||C("plunder")<=0||a.DuelReady>Tick||a.Cargo.Count>0||
           a.TaskMine>=0||a.Plan!=null||a.TalkWith!=0||!Free(a)||a.Mind.Interrupted||a.Alert!=null||
           !(HasBehaviorNature(a,"贪婪")||HasBehaviorNature(a,"邪恶")||HasBehaviorNature(a,"残暴"))||
           HasBehaviorNature(a,"善良")||HasBehaviorNature(a,"仁慈")||OutdoorPost(a)||InCampaign(a)||!Armed(a))return false;
        var here=Local[a.Site];
        if(Wild&&TryPlanRaid(a))return true;
        if(here.Count<2)return false;
        uint key=IdentityRoll(Seed,a.Id,unchecked((int)Tick+38916));
        int start=(int)(key%here.Count);
        for(int i=0;i<Math.Min(24,here.Count);i++){
            var b=here[(start+i)%here.Count];
            if(b==a||b.Site!=a.Site||b.Rank>a.Rank||b.DuelReady>Tick||b.TalkWith!=0||b.Plan!=null||
               b.Act is not (Rest or Meditate)||!Free(b)||b.Mind.Interrupted||b.End<=Tick||
               b.Available<=0&&!b.Bag.Gear.Exists(g=>!g.Equipped)||ProtectedFrom(a,b)||
               IndoorAt(b)!=null||InCampaign(b)||OutdoorPost(b))continue;
            var from=MotionAt(a);var at=MotionAt(b);
            if(CellsApart(at.X-from.X,at.Y-from.Y)>3||!Sight(Area[a.Site],from.X,from.Y,at.X,at.Y))continue;
            if(Wild&&RaidStrength(a)<RaidStrength(b)&&CovetedPrize(a,b)!=null)continue;
            double temptation=b.Available>a.Available||b.Bag.Gear.Exists(g=>!g.Equipped)?1.5:1;
            double rate=PlunderInterest(a);
            if(rate<100&&IdentityRoll(Seed,a.Id,unchecked((int)Tick+38917))%10000>=rate*temptation*100)return false;
            if(Fight(a,b,DuelMotive.Wealth,false)==null)continue;
            TracePlunder(a,b);
            FactOf(a,Deed.Duel,"见财起意，拦下"+b.Name+"索要财物",b.Id,personal:true);
            return true;
        }
        return false;
    }
    double PlunderInterest(Actor p)=>Odds(C("plunder"),Wild?.7*StonePressure(p,StoneTarget(p))/100d:0);
    bool TemperedRoll(Actor p,string key,double adjustment){
        double rate=C(key);
        if(rate<=0||rate>=100)return rate>=100;
        var n=p.Temper;
        double stance=key switch{
            "concede"=>n.Mercy,
            "raidRate"=>100-(2*n.Giving+n.Mercy+n.Fairness)/4,
            _=>(3*(100-n.Mercy)+n.Drive+n.Courage)/5
        };
        return Chance(PersonalChance(Math.Clamp(rate+adjustment,0,100),50+(p.Values[4]-50)*.07,stance));
    }
    string PayRansom(Actor loser,Actor winner){
        int n=Math.Min(I("ransom"),Math.Min(loser.Available,int.MaxValue-winner.Stones));
        string what;
        if(n>0){
            loser.Stones-=n;winner.Stones+=n;what=n+" 枚灵石";
        }else if(loser.Bag.Gear.Find(g=>!g.Equipped) is {} item){
            loser.Bag.Gear.Remove(item);winner.Bag.Gear.Add(item);FitBest(winner,item);
            what=item.Title;
        }else return "未交财物";
        loser.Shop.Note(Tick,"争财交给"+winner.Name+" · "+what);
        winner.Shop.Note(Tick,"争财收自"+loser.Name+" · "+what);
        CourtEncounter(winner,loser,$"{winner.Name}从{loser.Name}手中夺走{what}",-8);
        return "交出"+what;
    }
    void Wound(Actor p,Actor striker,double loss)=>Wound(p,striker.Id,loss);
    void Wound(Actor p,int strikerId,double loss){
        if(loss<=0)return;
        p.SevereWound=loss*100>=C("severeAt");
        bool scar=p.SevereWound&&LastingWound(p,strikerId);
        p.InjuryUntil=Tick+MemorySpan;p.Mind.Tended=false;
        int months=I("heal")*(p.SevereWound?2:1);
        string why="与"+Who(strikerId)+"交手"+(p.SevereWound?"受重伤":"负伤")+(scar?"，"+p.Disability!.Title+"，留下伤残":"");
        FactOf(p,Deed.Injured,why,strikerId,personal:true,tag:p.SevereWound?FactTag.Milestone:FactTag.None);
        if(scar)InjuryVoice(p);
        else if(p.SevereWound)Think(p,VoiceTopic.Wound,Who(strikerId),strikerId);
        p.Focus=0;p.Target=-1;
        if(p.Pilot is {} flight){
            // The wound and its cause are real now. Begin the full period of
            // convalescence and issue any calls for aid at the landing site.
            flight.Care=HealingTime(p,months);flight.Severe=p.SevereWound;
            p.SevereWound=false;
            return;
        }
        Set(p,Heal,HealingTime(p,months),why+"，暂歇调养");
    }
    void WoundAlert(Actor p){
        Forced(p,Heal,IsPossessed(p));p.Mind.Recent[0].Reason=p.Why;NotifyWound(p);
    }
    public Duel? Challenge(Actor a,Actor b,DuelMotive motive)=>motive==DuelMotive.Attack?null:Fight(a,b,motive,true);
    Duel? Fight(Actor a,Actor b,DuelMotive motive,bool guided,Dispute? selected=null,OpeningStrike? opening=null){
        if(!guided&&(IsPossessed(a)||motive==DuelMotive.Spar&&IsPossessed(b)))return null;
        if(CheckDuel(a,b,motive,guided,opening!=null)!="")return null;
        var start=new Duel(Tick,a.Site,motive,guided,a.Id,b.Id,a.Name,b.Name,NoBlow,NoBlow,0,0,"");
        if(motive==DuelMotive.Blood){
            var grievance=selected??a.Ties!.Cases!.First(x=>x.Cause==Offense.Blood&&x.Target==b.Id&&x.Active);
            if(grievance.Proof is not {} proof||!grievance.Active||grievance.Target!=b.Id||
                a.Ties?.Cases?.Contains(grievance)!=true)return null;
            string victim=proof.Relation+Who(proof.Victim);
            string basis=proof.Route==EvidenceRoute.Seen?"亲见"+b.Name+"杀害"+victim+"，今日寻仇":
                "据目击者"+EvidenceSource(proof)+"，为"+victim+"寻仇";
            start=start with{Evidence=a.Name+basis,BloodVictim=proof.Victim};
        }
        if(Wild&&(!guided||IsPossessed(a))&&motive==DuelMotive.Wealth&&!Solitary(b))
            start=start with{Guided=false,Relief=new()};
        // The first committed cast predates the instant the opponent detects danger.
        if(opening!=null)start=start with{Started=opening.Start};
        return EnterFight(start,a,b,opening);
    }

    // Both solo robbery and a group raid give the victor one decision per fight.
    bool RuthlessRobber(Actor p,bool aggressor)=>aggressor&&(HasBehaviorNature(p,"残暴")||HasBehaviorNature(p,"邪恶"));
    bool GrantMercy(Actor winner,Actor loser,bool aggressor)=>
        TemperedRoll(winner,"concede",RobberyAffinity(winner,loser.Id)*.15-(RuthlessRobber(winner,aggressor)?45:0));
    bool HuntForLoot(Actor winner,Actor loser,bool aggressor)=>
        TemperedRoll(winner,"raidKill",(RuthlessRobber(winner,aggressor)?40:0)-RobberyAffinity(winner,loser.Id)*.15);

    Duel EndExchange(Duel d,Actor a,Actor b){
        bool spar=d.Motive==DuelMotive.Spar;
        var attack=d.Attack;var defense=d.Reply;
        if(attack.Escaped||defense.Escaped){
            var who=attack.Escaped?b:a;
            string source=(attack.Escaped?attack:defense).Guard.Contains("蜕蝉玉",StringComparison.Ordinal)?"蜕蝉玉":"遁地符";
            return Settle(d,a,b,spar?"遁地符可脱身，比试止于此":who.Name+"以"+source+"脱身，交手中止");
        }
        double worst=Math.Max(attack.Loss,defense.Loss);
        Actor? winner=attack.Loss==defense.Loss?null:attack.Loss>defense.Loss?a:b;
        d=d with{Winner=winner?.Id??0};
        if(spar){
            string note=winner!=null?$"点到即止，比试损耗 {defense.Loss:0.##%} 对 {attack.Loss:0.##%}":worst>0?"双方余力相当":
                d.Rounds.Count==0?"双方均未出招":d.Rounds.All(r=>r.Miss)?"双方均未命中":
                $"命中 {d.Rounds.Count(r=>!r.Miss)} 招，均被化解";
            return Settle(d,a,b,note);
        }
        if(d.Motive==DuelMotive.Assault)
            return Settle(d,a,b,winner==a?b.Name+"被袭负伤":d.Rounds.LastOrDefault()?.Miss==true?"躲开偷袭":"未能伤及对方");
        if(winner==null)return Settle(d,a,b,d.Motive==DuelMotive.Attack?"双方罢手":"双方罢手，无人交付财物");
        var loser=winner==a?b:a;
        bool wealth=d.Motive==DuelMotive.Wealth;
        bool aggressor=!d.Guided&&winner==a;
        bool player=IsPossessed(winner);
        if(wealth&&(player?!PlayerPursuing(winner):GrantMercy(winner,loser,aggressor))){
            if(!d.Guided&&winner==b)Shape(winner,Experience.Bond,"仁慈","放过求饶的劫财者"+loser.Name,other:loser.Id);
            return Settle(d,a,b,loser.Name+"求饶获准，"+(winner==a?PayRansom(loser,winner):"守方放其离去"));
        }
        string refusal=wealth?"求饶未获准，":"";
        if(worst<1||!(player?PlayerPursuing(winner):wealth?HuntForLoot(winner,loser,aggressor):
            TemperedRoll(winner,d.Motive==DuelMotive.War?"warKill":"feudKill",-winner.Affinity(loser.Id)*.15)))
            return Settle(d,a,b,refusal+loser.Name+"败退，未再追击");
        if(PlanPursuit(winner,loser) is not {} chase)
            return Settle(d,a,b,refusal+"地形阻隔，"+loser.Name+"脱身");
        return Schedule(d with{Chase=chase,Next=chase.End,Result=refusal+winner.Name+"追击"+loser.Name},a,b);
    }
    static ExchangeBlow Total(ExchangeBlow prior,ExchangeBlow hit)=>
        hit with{Loss=Math.Min(1,prior.Loss+hit.Loss)};
    Duel Settle(Duel d,Actor a,Actor b,string result,bool fatal=false,Actor? departing=null){
        if(d.RaidRun!=null)return EndRaidPursuit(d,a,b,result,fatal,departing);
        var motive=d.Motive;bool guided=d.Guided,spar=motive==DuelMotive.Spar;
        var winner=d.Winner==a.Id?a:d.Winner==b.Id?b:null;
        var loser=winner==a?b:a;
        Release(a,b);
        d=d with{Live=null};
        if(d.Chase?.Airborne==true&&d.Unit==null){
            int site=WarSite(loser);
            SetBattleSite(a,fatal?site:WarSite(a));
            SetBattleSite(b,fatal?site:WarSite(b));
            d=d with{Site=site};
        }
        if(Wild&&spar)ResolveGuard(a,b,winner);
        a.DuelReady=b.DuelReady=Tick+Month*I("duelWait");
        bool onward=false;
        if(d.Unit is {} unit){
            CountSortie(d);
            if(d.Chase!=null&&Wild){
                if(a!=departing&&Maps[Area[a.Site]].OpenGround(ActualCell(a)))a.Site=WarSite(a);
                // Death, witnesses and looting share the site of contact.
                // The hunter keeps their own feet, one weapon length away.
                if(b!=departing)b.Site=fatal?a.Site:WarSite(b);
                d=d with{Site=a.Site};
            }
            if(winner==b&&departing==null&&b.Pilot==null&&d.Attack.Loss*100<C("severeAt")&&
                Campaigns.Find(c=>c.Id==d.CampaignId) is {} campaign&&Tick<campaign.End&&
                MemberOf(b)?.Id==campaign.HomeCourt(b.Id)){
                onward=true;
            }
        }
        else{
            DuelRounds+=d.Rounds.Count;
            Misses+=d.Rounds.Count(r=>r.Miss);
            Dodges+=d.Rounds.Count(r=>r.Dodged);
            if(d.Rounds.Count>1)LongDuels++;
        }
        if(d.Chase is {} trail){
            Chases++;
            if(!trail.Caught&&departing==null&&!d.Stayed)Escapes++;
        }
        if(spar){
            Spars++;
            if(departing==null&&!d.Stayed&&!d.Attack.Escaped&&!d.Reply.Escaped)ShowMoment(Gesture.Spar,a,b);
        }
        else{
            if(motive==DuelMotive.Wealth)Raids++;else if(motive==DuelMotive.War){if(d.Unit==null)WarDuels++;}
            else if(motive is DuelMotive.Assault or DuelMotive.Attack){
                if(motive==DuelMotive.Attack)PrivateDuels++;else Assaults++;
                if(b!=departing&&b.End>Tick&&(!fatal||loser!=b)&&(d.Rounds.Count>0||motive==DuelMotive.Attack))
                    Resent(b,a,Offense.Assault,Tick,b.Site,-1);
            }else Feuds++;
            if(motive==DuelMotive.Wealth&&departing==null&&(!fatal||loser!=b))Resent(b,a,Offense.Robbery,Tick,b.Site,-1);
            if(!onward&&b!=departing&&b.End>Tick&&(!fatal||loser!=b))Wound(b,d.Unit?.HunterHit??a.Id,d.Attack.Loss);
            if(a!=departing&&a.End>Tick&&(!fatal||loser!=a))Wound(a,d.Unit?.LastHit??b.Id,d.Reply.Loss);
            if(a.SevereWound||b.SevereWound)result+="，"+(a.SevereWound&&b.SevereWound?"双方":a.SevereWound?a.Name:b.Name)+"重伤";
        }
        var duel=d with{Tick=Tick,Next=0,Fallen=fatal?loser.Id:0,Result=result};
        string opening=(guided&&!IsPossessed(a)?"应天道指引，":"")+"在"+Place(a.Site);
        string ending="，"+duel.Verdict+"，"+result;
        // A fatal exchange is already the victim's closing fact. The opponent has a separate account.
        var deed=spar?Deed.Spar:Deed.Duel;
        var outcome=!fatal?FactTag.None:motive==DuelMotive.Blood&&loser==b?FactTag.Avenged:FactTag.Kill;
        if(!fatal&&departing==null&&!d.Stayed&&d.Chase is {Airborne:true,Caught:false}&&winner!=null){
            LifeEvent(loser,Deed.Duel,$"遭{winner.Name}空中追击，{result}",
                $"{winner.Name}已经追不上了。得先稳住眼下的伤势。",winner.Id);
            LifeEvent(winner,Deed.Duel,$"在空中追击{loser.Name}，{result}",
                $"{loser.Name}脱了身，这一程追不上了。",loser.Id);
        }else{
            if((motive!=DuelMotive.War||fatal)&&duel.Fallen!=a.Id)FactOf(a,deed,opening+(motive==DuelMotive.Attack?"主动攻击"+b.Name:motive==DuelMotive.Blood?"向"+b.Name+"寻仇":"与"+b.Name+duel.Title)+ending,b.Id,personal:true,tag:outcome);
            if((motive!=DuelMotive.War||fatal)&&duel.Fallen!=b.Id)FactOf(b,deed,"在"+Place(b.Site)+(spar?"与"+a.Name+"切磋":"遭"+a.Name+(motive==DuelMotive.Attack?"攻击":duel.Title))+ending,a.Id,personal:true,tag:outcome);
        }
        if(!guided&&!d.Stayed&&departing==null&&d.Rounds.Count>0){
            if(spar&&winner!=null){
                if(a.Rank<=b.Rank&&winner==b)Shape(a,Experience.Contest,"好胜","向"+b.Name+"挑战未胜",other:b.Id);
                else Shape(a,Experience.Contest,"好斗","主动与"+b.Name+"切磋",other:b.Id);
            }else if(spar&&!d.Attack.Escaped&&!d.Reply.Escaped){
                Shape(a,Experience.Contest,Reading(a,(Se,Te,"好斗"),(Ne,Ti,"好胜"),(Si,Fe,"平和"),(Ni,Fi,"谦和")),
                    "主动与"+b.Name+"切磋，未分胜负",other:b.Id);
            }else if(motive==DuelMotive.Wealth&&fatal&&winner==a)
                Shape(a,Experience.Contest,"残暴","为夺财追杀败退的"+b.Name,2,b.Id);
            else if(motive==DuelMotive.Assault&&winner==a&&d.Attack.Loss>0)
                Shape(a,Experience.Contest,"邪恶","偷袭并伤及"+b.Name,fatal||b.SevereWound?2:1,b.Id);
            else if(motive==DuelMotive.Blood&&winner==a&&fatal)
                Shape(a,Experience.Conviction,"忠义","为"+Who(d.BloodVictim)+"报仇，击杀"+b.Name,2,b.Id);
            else if(motive==DuelMotive.Wealth&&winner==a&&!fatal)
                Shape(a,Experience.Interest,"霸道","为争财逼败"+b.Name,other:b.Id);
        }
        if(motive==DuelMotive.Blood&&a.Ties?.Cases is {} matters)foreach(var grievance in matters){
            if(!grievance.Active||grievance.Target!=b.Id||grievance.Proof==null)continue;
            if(fatal&&loser==b)Close(a,grievance,Response.Ended,"亲手报了"+grievance.Title);
            else if(!fatal&&grievance.Proof.Victim==d.BloodVictim){
                grievance.State=Response.Deferred;grievance.Next=a.DuelReady;grievance.Attempts=1;
            }
        }
        if(motive==DuelMotive.War)CountWarDuel(duel);
        if(fatal){
            DuelDeaths++;
            var who=winner!;
            string cause=motive==DuelMotive.Attack?(loser==a?"主动攻击他人，遭":"私斗中遭"):motive==DuelMotive.War?"宗战中遭":motive==DuelMotive.Blood?(loser==a?d.BloodVictim==a.Teacher?"为师寻仇，遭":"寻仇时遭":"被仇家"):(loser==a?"夺财不成，遭":"遭人夺财，被");
            TurningPoint(who,VoiceTopic.Killed,loser.Name,loser.Id);
            Die(loser,cause+who.Name+"击杀",who,motive==DuelMotive.War?Campaigns.Find(c=>c.Id==d.CampaignId):null);
            if(d.Unit!=null&&Wild)who.Site=WarSite(who);
            var loot=who.History.LastOrDefault(f=>f.Type==Deed.Loot&&f.Tick==Tick&&f.Other==loser.Id);
            duel=duel with{Property=loot.Text!=null?who.Name+loot.Text:
                Estates.TryGetValue(duel.Site,out var drops)&&drops.Exists(e=>e.Owner==loser.Id)?"未能收下遗物，留在当地":"无随身遗物"};
        }
        // A last defender's death can dissolve their sect. Do not let
        // CloseWar send the killer home before the estate and witnesses settle.
        if(onward){
            if(Campaigns.Find(c=>c.Id==d.CampaignId) is {} war){
                war.Vanguard[b.Id]=new(d.Attack.Loss,d.Unit!.HunterHit);
                b.DuelReady=Tick;b.Why="追击已毕，回身再战";
            }else Wound(b,d.Unit!.HunterHit,d.Attack.Loss);
        }
        DuelResolved?.Invoke(duel);
        if(motive!=DuelMotive.War){
            if(Duels.Count==DuelLimit)Duels.RemoveAt(0);
            Duels.Add(OutcomeOnly(duel));
        }
        if(!spar){
            // Resolve both injuries and any death before asking a bystander for help.
            foreach(var p in new[]{a,b})if(Get(p.Id)==p&&p!=departing&&p.End>Tick){
                if(p.Act==Heal&&(d.Unit==null||p!=a||d.Stayed||departing!=null||
                   Campaigns.Find(c=>c.Id==d.CampaignId) is not {} battle||!ReachShelter(p,battle)))WoundAlert(p);
                RefreshOffers(p);
            }
        }
        return duel;
    }
    double SparInterest(Actor p){
        var n=p.Temper;
        return BlendNature(50+(p.Values[3]+p.Values[5]-100)*.16,(n.Courage+n.Drive)*.5)+(p.Aim==Aspiration.Duel?16:0);
    }
    void SparAfterTalk(Actor a,Actor b){
        if(a.Rank==b.Rank&&a.DuelReady<=Tick&&b.DuelReady<=Tick&&
            IdentityRoll(Seed,a.Id,unchecked((int)Tick+b.Id*43+991))%10000<100*Odds(C("sparRate"),(SparInterest(a)+SparInterest(b)-100)*.048))
            Fight(a,b,DuelMotive.Spar,false);
    }
    internal void ValidateDuels(){
        long pursuitLimit=Raids+RaidHelpers+RaidDefenders+Feuds+WarDuels+PrivateDuels+ActiveDuels.Sum(d=>(long)(d.RaidRun?.Completed??0));
        long personal=Spars+Raids+Feuds+Assaults+PrivateDuels,total=personal+WarDuels;
        if(Spars<0||Raids<0||Feuds<0||Assaults<0||PrivateDuels<0||WarDuels<0||DuelDeaths<0||DuelDeaths>pursuitLimit||Duels==null||
            Duels.Count>Math.Min(DuelLimit,total)||
            Duels.Count<Math.Min(DuelLimit,personal)-WarDuels)throw new InvalidDataException("交手总数异常");
        static bool Good(ExchangeBlow? x)=>x!=null&&x.Move!=null&&x.Guard!=null&&x.Loss is >=0 and <=1;
        if(LongDuels<0||LongDuels>total||DuelRounds<2*LongDuels||RaidHelpers<0||RaidHelpers>Raids*7||
            RaidDefenders<0||RaidDefenders>(decimal)Raids*Math.Max(0,Seq-2)||DuelRounds>(total+RaidHelpers+RaidDefenders)*128||Dodges<0||Misses<Dodges||Misses>DuelRounds||
            Chases<0||Chases>pursuitLimit||Escapes<0||DuelDeaths+Escapes>Chases)
            throw new InvalidDataException("交锋招数或追击次数异常");
        RestoreDuels();
        long time=0;
        foreach(var d in Duels){
            if(d==null||d.Ongoing||d.Live!=null||d.Relief!=null||d.RaidRun!=null||!ValidRaidCasualties(d)||d.Rounds==null||d.Started<0||d.Started>d.Tick||
                d.Stayed&&(d.Winner!=0||d.Fallen!=0||d.Property!=""&&d.RaidLeader==0)||
                (d.Rounds.Count>0||d.Chase!=null||d.Unit!=null)&&!ValidRounds(d))throw new InvalidDataException("交锋过程异常");
            if(d==null||!Enum.IsDefined(d.Motive)||d.Tick<time||d.Tick>Tick||!ValidSite(d.Site)||d.Result==null||d.Evidence==null||d.Property==null||
                d.First==d.Second||!KnownId(d.First)||!KnownId(d.Second)||d.Challenger==null||d.Opponent==null||
                d.Winner!=0&&d.Winner!=d.First&&d.Winner!=d.Second||!Good(d.Attack)||!Good(d.Reply)||
                d.Fallen!=0&&(d.Motive==DuelMotive.Spar||d.Winner==0||d.Winner==d.Fallen||d.Fallen!=d.First&&d.Fallen!=d.Second||
                    !Past.TryGetValue(d.Fallen,out var dead)||dead.Tick!=d.Tick||dead.Site!=d.Site||dead.Killer!=d.Winner))
                throw new InvalidDataException("交手结果与身故记录不符");
            time=d.Tick;
        }
        foreach(var p in People)if(p.DuelReady<0||p.DuelReady>Tick+36*Month||p.SevereWound&&p.Act!=Heal||
            p.RestAfterEscape<0||p.RestAfterEscape>0&&(!Wild||p.Act!=Heal||p.Encounter!=null||
                (p.Water==null?p.Footpath==null||p.Target!=p.Focus:p.Target>=0||p.Footpath!=null)||
                p.RestAfterEscape>Month*72||p.Child)||p.Child&&(p.DuelReady!=0||p.DisabledByWound||p.SevereWound))throw new InvalidDataException("交手时限或伤势异常");
        foreach(var p in Past.Values)if(p.Killer!=0&&(!KnownId(p.Killer)||p.Killer==p.Id))throw new InvalidDataException("击杀者身份异常");
    }
}
