using System.Text.Json.Serialization;
using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public enum Offense : byte { Absence=1, Refused, Breach, Deceit, Displaced, Abandoned, Forsaken, Favored, Preempted, Sabotaged, Assault, Robbery, Blood }
public static class Offenses {
    // Save codes never determine how seriously an incident is taken.
    public static int Weight(this Offense c)=>c switch{
        Offense.Absence=>1,
        Offense.Breach or Offense.Sabotaged or Offense.Assault or Offense.Robbery=>3,
        Offense.Deceit or Offense.Forsaken or Offense.Blood=>4,
        _=>2
    };
    public static bool HasLaw(this Offense c)=>c is Offense.Refused or Offense.Breach or Offense.Deceit or Offense.Favored or Offense.Preempted;
}
public enum Response : byte { Open, Pledged, Deferred, Declined, Forgiven, Paid, Severed, Ended, Mediate }
public sealed class Dispute {
    public int Target,Site,Art=-1,Master,Attempts,Support;
    public long Origin,Known,Next,Closed;
    public Offense Cause;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public BloodProof? Proof;
    public Response State;
    public bool Asked,Travelling;
    public byte Refusals;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<FriendReaction>? Reactions;
    internal HashSet<int>? ReactedFriends;
    [JsonIgnore] public int Severity=>Cause.Weight();
    [JsonIgnore] public bool PersonalFeud=>Master==0&&Severity>=3;
    [JsonIgnore] public bool Active=>State is Response.Open or Response.Pledged or Response.Deferred or Response.Mediate;
    [JsonIgnore] public string Title=>Cause switch{
        Offense.Blood=>Proof?.Title??"血仇",Offense.Robbery=>"出手夺财",Offense.Assault=>"出手伤人",Offense.Absence=>"失约",Offense.Refused=>"拒分遗法",Offense.Breach=>"背约独占",Offense.Deceit=>"欺瞒藏法",
        Offense.Displaced=>"强占修行地",Offense.Sabotaged=>"夺位扰关",Offense.Abandoned=>"遇险拒援",
        Offense.Forsaken=>"负恩拒救",Offense.Favored=>"偏授爱徒",_=>"抢先求授"
    };
    [JsonIgnore] public string Status=>State switch{
        Response.Pledged=>"答应追索",Response.Deferred=>"暂忍",Response.Declined=>"辞却",Response.Forgiven=>"释怀",
        Response.Paid=>"已补偿",Response.Severed=>"断交",Response.Ended=>"已了结",Response.Mediate=>"愿调解",_=>"未解"
    };
}
public sealed class Ledger {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<Dispute>? Cases;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<Secret>? Secrets;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<int>? Told;
    public long ResolveUntil;
}

public sealed partial class World {
    static bool Shuns(Actor a,int other){
        if(a.Ties?.Cases is not {} matters)return false;
        foreach(var d in matters)if(d.Master==0&&d.Target==other&&
            (d.State==Response.Severed||d.Active&&d.Severity>=3))return true;
        return false;
    }
    void Decline(Actor a,Actor b,string task){
        string text="旧怨未消，拒绝"+task;
        if(task=="拜访"&&b.Friend==a.Id)b.Friend=0;
        // At most one refusal of each kind for this incident.
        byte flag=task switch{"救护"=>1,"拜访"=>2,"同行"=>4,_=>8};
        if(a.Ties?.Cases is not {} matters)return;
        foreach(var d in matters){
            if(d.Target!=b.Id||d.Master!=0||!d.Active&&d.State!=Response.Severed)continue;
            if((d.Refusals&flag)!=0)return;
            d.Refusals|=flag;break;
        }
        FactOf(a,Deed.Refusal,text+" · "+b.Name,b.Id,personal:true);
        React(a,"与"+b.Name+"的旧事还未说清，恕我不能答应。");
        if(task=="救护")Shape(a,Experience.Bond,"薄情","因旧怨拒救"+b.Name,other:b.Id);
    }
    static bool AddCase(Actor a,Dispute d){
        var matters=(a.Ties??=new()).Cases??=new(6);
        if(d.Cause!=Offense.Blood&&matters.Count>=6&&matters.Count(x=>x.Cause!=Offense.Blood)>=6){
            int drop=matters.FindLastIndex(x=>x.Cause!=Offense.Blood&&!x.Active&&x.State!=Response.Severed);
            if(drop<0){
                for(int i=matters.Count-1;i>=0;i--)
                    if(matters[i].Cause!=Offense.Blood&&matters[i].Master==0&&!matters[i].Travelling&&(drop<0||matters[i].Severity<matters[drop].Severity))drop=i;
                if(drop<0||d.Master==0&&matters[drop].Severity>d.Severity)return false;
            }
            matters.RemoveAt(drop);
        }
        matters.Insert(0,d);return true;
    }
    // Severing a tie removes goodwill without cancelling existing hostility.
    static void BreakTrust(Bond bond){
        bond.Like=Math.Min(0,bond.Like);bond.Trust=Math.Min(0,bond.Trust);
    }
    void Resent(Actor a,Actor other,Offense cause,long origin,int site,int art){
        var d=new Dispute{Target=other.Id,Cause=cause,Origin=origin,Known=Tick,Site=site,Art=art};
        if(a.Ties?.Cases?.Any(x=>x.Master==0&&x.Target==d.Target&&x.Origin==origin&&x.Cause==cause&&x.Art==art)==true)return;
        if(!AddCase(a,d))return;
        var bond=Link(a,other);
        int loss=d.Severity*9;
        if(cause==Offense.Assault){if(a.Demon>0)Haunt(a,1,"遭袭后旧怨再起");}
        else if(d.Severity>=3)Haunt(a,1,d.Title);
        bond.Like=Math.Max(-100,bond.Like-loss);bond.Trust=Math.Max(-100,bond.Trust-loss*2);
        Change(a,-loss/2);
        if(cause!=Offense.Absence){
            string at=art>=0?" · 《"+Laws[art].Name+"》":" · "+Place(site);
            FactOf(a,Deed.Grudge,other.Name+d.Title+at+"，心生怨隙",other.Id,art,personal:true);
            if(cause is Offense.Robbery or Offense.Assault||PastOf(a).With(other.Id).Grudges>1)
                React(a,VoiceTopic.Grudge,other.Name,other.Id);
            else React(a,cause switch{
                Offense.Deceit=>"那卷古法他早已悟得，当时却骗了我。",
                Offense.Breach=>"明明说好共享，怎能独占？",
                Offense.Forsaken=>"我曾救过此人，今日求救却换来一声回绝。",
                Offense.Abandoned=>"伤重求援，却被对方回绝，实在心寒。",
                Offense.Favored=>"同在师门等候，师父却越过我先教了旁人。",
                Offense.Preempted=>"我还在等师父传法，同门竟抢在我前头。",
                Offense.Displaced or Offense.Sabotaged=>"吐纳正到紧要处，竟被强行挤走。",
                _=>"我也出过力，竟连一句心法也不肯传。"
            });
        }
        // Concealment counts when the injured party learns the truth.
        // A quarrel or a wound alone does not imply a broken promise.
        if(cause is Offense.Absence or Offense.Breach or Offense.Deceit or Offense.Abandoned or Offense.Forsaken)
            Shape(a,cause switch{
                Offense.Deceit=>Experience.Discovery,
                Offense.Breach=>Experience.Conviction,
                _=>Experience.Bond
            },"深沉","得知"+other.Name+d.Title,d.Severity==4?2:1,other.Id);
        else if(cause==Offense.Favored)
            Shape(a,Experience.Conviction,Reading(a,(Fi,Te,"公正"),(Se,Ni,"桀骜"),(Si,Ti,"独立"),(Fe,Ne,"忍让")),
                "等候传法却被师父"+other.Name+"越过",other:other.Id);
    }
    void Close(Actor a,Dispute d,Response state,string result){
        if(!d.Active)return;
        d.State=state;d.Closed=Tick;
        if(d.Master==0&&d.Cause==Offense.Absence&&a.Links.GetValueOrDefault(d.Target)?.Memories is {} entries){
            int ix=entries.FindIndex(x=>x.Kind==Grace.Absence&&x.Tick==d.Origin);
            if(ix>=0)entries[ix]=entries[ix] with{Returned=Tick};
        }
        if(d.Cause!=Offense.Blood&&d.Master==0&&d.Severity>=3&&state is Response.Paid or Response.Forgiven)RecallWord(a,d);
        string text=d.Cause==Offense.Blood?d.Proof!.Relation+Who(d.Proof.Victim)+"之仇，所指之人是"+Who(d.Target)+"，"+result:
            (d.Master==0?"":Who(d.Master)+"遗愿 · ")+Who(d.Target)+d.Title+"，"+result;
        FactOf(a,state==Response.Severed?Deed.Redress:Deed.Peace,text,d.Target,d.Art,personal:true,
            tag:state==Response.Forgiven&&d.Master==0?FactTag.Forgiven:FactTag.None);
        if(state==Response.Severed)TurningPoint(a,VoiceTopic.Sever,Who(d.Target),d.Target);
        else React(a,result+"。");
    }
    void Reconsider(Actor a){
        if(a.Ties?.Cases is not {} matters)return;
        foreach(var d in matters){
            if(!d.Active)continue;
            if(a.KnowsDeath(d.Target)){if(!d.Travelling)Close(a,d,Response.Ended,"故人已逝，旧事至此为止");continue;}
            if(Get(d.Target)==null)continue;
            if(d.Master!=0&&!a.KnowsDeath(d.Master))continue;
            if(d.State==Response.Deferred&&Tick>=d.Next&&d.Master!=0&&d.Attempts==0)
                DecideWish(a,d,true);
        }
        if(a.Pupils.Count!=0&&Dying(a))LeaveWord(a);
    }
    void WeighDispute(Actor a,MindFrame f,Ledger ties){
        if(ties.ResolveUntil>Tick){
            f.Weight[(int)Meditate]*=2.6f;
            f.Priority[(int)Meditate]=Math.Max((byte)2,f.Priority[(int)Meditate]);
        }
        if(ties.Cases==null)return;
        Dispute? best=null;
        foreach(var d in ties.Cases){
            if(!d.Active)continue;
            if(d.Next>Tick||d.Master!=0&&!a.KnowsDeath(d.Master)){
                f.Stakes??=(d.Master!=0?"师嘱":"旧事")+" · "+Who(d.Target)+d.Title+"，"+(d.Master!=0&&!a.KnowsDeath(d.Master)?"尚未收到师父的确讯，待日后再议。":"且待时机。");
                f.Stops[(int)Revenge]=f.Stops[(int)Reconcile]=(byte)Inhibit.WaitingTurn;
                continue;
            }
            if(best==null||best.Severity<d.Severity)best=d;
        }
        if(best==null||a.KnowsDeath(best.Target))return;
        var other=Get(best.Target);
        f.Case=best;
        double thanks=Gratitude(a,best.Target,out var due);
        bool debt=due!=null,weak=other!=null&&CanJudgeRank(a,other)&&a.Rank<other.Rank;
        double anger=25+best.Severity*23+(best.Master!=0?30:0);
        double forgive=28+a.Affinity(best.Target)*.4+thanks*2+
            (a.Left(Tick)<4?65:0)+(best.Severity<=2?60:0);
        if(best.Proof is {} proof){
            // Disposition already blends the actor's axes and acquired temperament in the decision frame.
            // These are circumstantial stakes, including gratitude to the victim and the limits of hearsay.
            int regard=a.Affinity(proof.Victim);
            anger*=Math.Clamp(1+regard/200d+Gratitude(a,proof.Victim)*.015,.35,1.8);
            forgive=Math.Max(10,forgive)+(proof.Route==EvidenceRoute.Seen?0:14)+(weak?16:0)+(regard<0?30:0);
        }
        // Several mutual friends can each be affected, but the same grievance
        // receives a single adjustment. A conciliatory stance opens both options.
        var reaction=best.Reactions?.LastOrDefault();
        int peace=reaction?.Stance.Peace??0;
        anger*=1-peace/100d;
        forgive*=1+peace/100d;
        bool torn=peace>0||debt||best.Severity<=2||best.Attempts!=0||forgive>=65;
        // At the ordinary 3/2 priorities these are two responses to the
        // same incident. Its seriousness controls urgency and the prior
        // odds. A specific pledge still takes precedence over walking away.
        if(torn&&f.Priority[(int)Revenge]>f.Priority[(int)Reconcile])f.Priority[(int)Revenge]--;
        else if(!torn&&best.State!=Response.Pledged&&
                f.Priority[(int)Revenge]==3&&f.Priority[(int)Reconcile]==2)f.Priority[(int)Reconcile]=3;
        Put(f,Revenge,anger,best.State==Response.Mediate?Inhibit.WaitingTurn:Inhibit.Open);
        Put(f,Reconcile,forgive);
        f.Stakes=(best.Cause==Offense.Blood?FeudDetail(a,best):best.Master==0?"亲历":Who(best.Master)+"遗愿")+" · "+Who(best.Target)+best.Title+
            (best.Art<0?"":"《"+Laws[best.Art].Name+"》")+"。"+(debt?"此人亦有"+Owed(a,best.Target)!.Title+"。":"")+
            (reaction==null?"":$"得知{Who(reaction.Friend)}与对方交好，{reaction.Stance.Title}。")+
            (weak?"对方境界更高。":best.Support>0?Who(best.Support)+"愿联名追问。":best.Attempts>0?"已暂忍一回。":"");
    }
    void AnswerDispute(Actor a,MindFrame frame){
        ResolveDispute(a,frame.Case!,frame.Choice);
    }
    void ReachDispute(Actor a){
        var d=a.Ties!.Cases!.First(x=>x.Travelling);
        if(a.Site!=a.Focus){Travel(a,a.Focus,Revenge,a.Why);return;}
        d.Travelling=false;
        CountTrip(a);
        if(Get(d.Target)==null){
            if(a.KnowsDeath(d.Target))Close(a,d,Response.Ended,"已知对方辞世");
            else d.Next=Tick+Year;
            Halt(a,"此行未见其人");return;
        }
        ResolveDispute(a,d,Revenge);
    }
    void ResolveDispute(Actor a,Dispute d,Work k){
        var b=Get(d.Target);
        if(!d.Active||a.KnowsDeath(d.Target)){WaitAfter(a,k,Inhibit.Gone,"旧事已了");return;}
        if(b==null){
            if(k==Reconcile)Close(a,d,Response.Forgiven,"自行放下旧怨");
            else {d.Next=Tick+Year;d.State=Response.Deferred;}
            Set(a,k,Month,k==Reconcile?"不再追究旧事":"未能联系上"+Who(d.Target)+"，改日再寻");return;
        }
        bool face=Free(b)&&b.End>Tick&&(d.Proof!=null&&Wild?
            OnMap(a)>=0&&OnMap(a)==OnMap(b)&&IndoorAt(b)==null&&SeesRobbery(a,b):InConversation(a,b));
        bool wish=d.Master!=0;
        string subject=d.Cause==Offense.Blood?"欲为"+Who(d.Proof!.Victim)+"报仇，":(wish?"遵师嘱，追问":"因")+d.Title+"之事，";
        // Travel to a known place, never to an unseen actor's current coordinates.
        if(k==Revenge&&!face&&d.Severity>1&&a.Site!=d.Site&&(wish||d.Attempts>0)&&Next(a,d.Site)>=0){
            d.Travelling=true;d.Attempts=1;
            string aim=d.Cause==Offense.Blood?"为"+Who(d.Proof!.Victim)+"报仇，赴"+Place(d.Site)+"寻找"+b.Name:
                (wish?"遵师嘱":"循旧事")+"赴"+Place(d.Site)+"，寻"+b.Name+"追问"+d.Title;
            StartJourney(a,d.Site,Revenge,aim);
            if(!a.Moving)d.Travelling=false;
            else React(a,"回当年事发之地，或能找他问个明白。");
            return;
        }
        string why;
        bool confronted=false;
        if(k==Reconcile){
            why=(wish?"再思师嘱，":"")+(face?"与"+b.Name+"当面言和":d.Cause==Offense.Blood?"放下"+d.Title+"，不再追索"+b.Name:"不再追究"+b.Name+d.Title+"之事");
            if(face){
                var bond=Link(a,b);
                bond.Trust=Math.Min(100,bond.Trust+10);
                FactOf(b,Deed.Peace,a.Name+"当面表示不再追究"+d.Title,a.Id,d.Art,personal:true);
                React(b,"旧事能说开，总比一直记恨要好。");
            }
            Close(a,d,Response.Forgiven,face?"当面言和":"不再追究");
            SettledGrudge(a,b,d,face);
        }else{
            bool weak=CanJudgeRank(a,b)&&b.Rank>a.Rank+(d.Support>0?1:0);
            double caution=weak?70:0;
            bool hold=!face||!IsPossessed(a)&&weak&&Chance(PersonalChance(Math.Min(caution,95),50,(a.Temper.Prudence+100-a.Temper.Courage)/2));
            if(hold&&d.Attempts==0){
                d.Attempts++;d.State=Response.Deferred;d.Next=Tick+Year;
                a.Ties!.ResolveUntil=d.Next;
                why=subject+(weak?"境界不及":"未能当面追索")+"，暂忍勤修";
                string help=SeekWitness(a,d);
                FactOf(a,Deed.Redress,b.Name+" · "+why+help,b.Id,d.Art,personal:true);
                React(a,"眼下还不是时候，且把修为提上去。");
                if(!wish&&face&&weak)Shape(a,Experience.Contest,"忍让","面对境界更高的"+b.Name+"，暂忍勤修",other:b.Id);
                Defer(a,Revenge,Inhibit.WaitingTurn,d.Next);
                Set(a,k,Month,why+help);return;
            }
            if(!hold&&d.Cause==Offense.Blood){
                // Visible neighbours may occupy different ground cells. Share the battle address,
                // as for a possessed fighter, without changing the actor's actual foot position.
                int origin=a.Site;
                if(Wild)a.Site=b.Site;
                if(Fight(a,b,DuelMotive.Blood,false,d) is {} duel){
                    if(a.Site!=origin)MoveBattleWards(a);
                    if(Get(a.Id)!=a)return;
                    Reward(a,k);
                    if(!duel.Ongoing&&a.Act!=Heal)Set(a,k,Month,"为"+Who(d.Proof!.Victim)+"寻仇，"+duel.Verdict);
                    return;
                }
                a.Site=origin;
                d.State=Response.Deferred;d.Next=Tick+Month;
                Set(a,k,Month,"尚无交手机会，等候时机");return;
            }
            if(!hold){
                if(d.Cause!=Offense.Blood)Converse(a,b);
                if(wish&&d.Art>=0&&b.History.Any(e=>e.Type==Deed.Restitution&&e.Other==d.Master&&e.Art==d.Art&&e.Tick>=d.Origin)){
                    Close(a,d,Response.Ended,"得知旧法已补还师门");
                    Set(a,k,Month,"已当面核实，师门旧事了结");Reward(a,k);return;
                }
                var n=b.Temper;
                bool repay=!IsPossessed(b)&&d.Art>=0&&d.Cause!=Offense.Preempted&&b.Arts.Contains(d.Art)&&!Laws[d.Art].PrivateTeaching&&
                    CanStudy(a,Laws[d.Art])&&a.Act!=Learn&&
                    Chance(PersonalChance(Math.Clamp(36+b.Affinity(a.Id)*.25+
                        (d.Support>0?28:0)+(a.Rank-b.Rank)*14,5,95),
                        50,(2*n.Fairness+n.Honesty+n.Giving)/4));
                // A non-scripture grievance cannot be paid with an unrelated technique.
                bool apology=!IsPossessed(b)&&!repay&&d.Cause is not (Offense.Absence or Offense.Deceit or Offense.Refused or Offense.Breach)&&
                    Chance(PersonalChance(Math.Clamp(22+b.Affinity(a.Id)*.28
                        +(d.Support!=0?20:0),3,85),
                        50,(2*n.Mercy+n.Honesty+100-n.Authority)/4));
                if(apology){
                    var link=Link(a,b);link.Trust=Math.Min(100,link.Trust+6);
                    FactOf(b,Deed.Redress,a.Name+"当面追问"+d.Title+"，认错致歉",a.Id,d.Art,personal:true);
                    Shape(b,Experience.Bond,b.Rank>a.Rank||HasNature(b,"霸道")?"谦和":"真诚","向"+a.Name+"认错致歉",other:a.Id);
                    Close(a,d,Response.Forgiven,"对方当面致歉，冰释前嫌");
                    Shape(a,Experience.Bond,"宽厚","接受"+b.Name+"的致歉，冰释前嫌",other:b.Id);
                    Set(a,k,Month,"追问"+b.Name+d.Title+"之事，获其致歉");
                    ShowMoment(Gesture.Apology,b,a);
                    Reward(a,k);return;
                }
                FactOf(b,Deed.Redress,a.Name+"当面追问"+d.Title+(repay?"，补授旧法":"，未作补偿"),a.Id,d.Art,personal:true);
                if(repay){
                    ReceiveArt(a,Laws[d.Art],Succession.Restored,b.Id);
                    Shape(b,Experience.Conviction,"坦荡","当面向"+a.Name+"补还旧法",d.Cause==Offense.Deceit?2:1,a.Id);
                    if(wish)FactOf(b,Deed.Restitution,"向"+Who(d.Master)+"门人"+a.Name+"补还旧法",d.Master,d.Art,personal:true);
                    why=subject+"向"+b.Name+"追回《"+Laws[d.Art].Name+"》";
                    Close(a,d,Response.Paid,"讨回《"+Laws[d.Art].Name+"》");
                    Set(a,k,Month,why);
                    ShowMoment(Gesture.Scroll,b,a);
                    Reward(a,k);return;
                }
                confronted=true;
            }
            why=subject+(hold?"追索未成":"质问"+b.Name+"未获补偿");
            if(wish)Close(a,d,Response.Ended,hold?face?"力有不及，不再追究":"未能相见，尽力而止":"已代师质问，不再纠缠");
            else if(d.Cause is Offense.Absence or Offense.Displaced or Offense.Favored or Offense.Preempted or Offense.Abandoned){
                var bond=Link(a,b);bond.Trust=Math.Max(-100,bond.Trust-10);
                Close(a,d,Response.Ended,"往后少些往来");
                why+="，渐疏远";
                if(d.Cause==Offense.Absence&&d.Attempts>0)
                    Shape(a,Experience.Bond,"狭隘","为失约几度追索，疏远"+b.Name,other:b.Id);
            }
            else{
                if(a.Friend==b.Id)a.Friend=0;
                if(!a.KnowsPerson(b.Id)){
                    if(a.Links.TryGetValue(b.Id,out var old))BreakTrust(old);
                    Close(a,d,Response.Severed,"追索未成，今后避开此人");
                    Reward(a,k);Set(a,k,Month,why+"，不愿再见此人");return;
                }
                BreakTrust(Link(a,b));
                Close(a,d,Response.Severed,(hold?face?"势弱未能追索":"久未能追索":"当面质问无果")+"，就此断交");
                why+="，断交";
                if(!hold)Shape(a,Experience.Conviction,"刚烈","当面质问"+b.Name+d.Title+"无果，断交",d.Severity>=3?2:1,b.Id);
            }
        }
        Reward(a,k);Set(a,k,Month,why);
        if(k==Reconcile&&face)ShowMoment(Gesture.Reconcile,a,b);
        else if(confronted)ShowMoment(Gesture.Confront,a,b);
    }
}
