using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
namespace WenXian.Sim;

// Immutable so a later change of plans cannot rewrite a recalled decision.
// Depart == 0 means the answer is still in transit. Only an accepted plan reserves time.
public sealed record Invitation(int Guest,int Host,int Site,long Reply,string Study,
    long Depart=0,long Meet=0,long Expires=0,Work Purpose=Visit,int Art=-1,bool Last=false,bool Extra=false,Terms Terms=Terms.Unspecified,bool Received=false);

public sealed partial class World {
    public bool CanMessage(Actor a,int destination){
        if(!ValidSite(destination))return false;
        if(Area[a.Site]!=Area[destination])return a.Rank>=3;
        if(a.Rank>=2||a.Site==destination)return true;
        return SameLand(a.Site,destination)&&(a.Rank>=1||Distance(a.Site,destination)<=I("messageNear"));
    }
    public string ReachText(int rank)=>rank switch{
        0=>"同陆 "+I("messageNear")+" 里内",1=>"同一大陆或岛屿",2=>"本界山海之内",_=>"可跨界传讯"
    };
    public string PromiseText(Actor a,Invitation m,long tick){
        bool guest=a.Id==m.Guest;
        string peer=Who(guest?m.Host:m.Guest);
        if(m.Purpose!=Visit)return (m.Purpose==Summon?"师门相召":"相邀探遗 · "+Agreement(m.Terms))+" · "+peer+" · "+Place(m.Site);
        if(m.Depart==0)return guest?$"已传讯给{peer}，{MonthsLeft(m.Reply,tick)}后听回音":$"{peer}来讯，相邀叙旧";
        return (guest?"与"+peer+"相约":"候"+peer+"来访")+" · "+Place(m.Site)+" · "+
            (m.Meet>tick?MonthsLeft(m.Meet,tick)+"后相见":"已至约期");
    }
    public static string MonthsLeft(long due,long tick){
        long n=Math.Max(0,due-tick);
        return n<Month?n+" 刻":n%Month==0?n/Month+" 月":$"{n/Month}月{n%Month}刻";
    }
    void RestoreInvitation(Actor a){
        foreach(var f in a.Mind.Recent){
            if(f.Plan is {} old&&(!ValidSite(old.Site)||old.Guest==old.Host||
                old.Guest!=a.Id&&old.Host!=a.Id||old.Reply<=0||old.Meet<0))
                throw new InvalidDataException("识海里的约定异常");
        }
        if(a.Invitation is not {} m){
            if(a.Party==null&&(a.Corresponding||a.Act is Summon or Invite&&!a.Moving))throw new InvalidDataException("传讯缺少收信人");
            return;
        }
        if(m.Purpose!=Visit){RestoreJoint(a,m);return;}
        var host=Get(m.Host);
        if(m.Guest!=a.Id||!KnownId(m.Host)||!a.KnowsPerson(m.Host)||host==a||
            m.Depart>0&&(host==null||host.Plan!=null||host.Moving||host.Site!=m.Site)||
            !ValidSite(m.Site)||a.VisitWho!=m.Host||m.Reply<=0||
            m.Study is not ("温习功法" or "凝神吐纳" or "整理见闻" or "调息养神")||
            (m.Depart==0?m.Meet!=0||m.Expires!=0||!a.Corresponding||!a.Mind.Interrupted&&m.Reply!=a.Until||m.Reply<=Tick:
             m.Reply>Tick||m.Depart<m.Reply||m.Meet<=m.Depart||m.Expires<m.Meet||
             (a.Corresponding?!a.Mind.Interrupted&&m.Depart!=a.Until||m.Depart<=Tick:a.Act!=Keep||a.Focus!=m.Site||m.Depart>Tick)))
            throw new InvalidDataException("传讯或约期异常");
        if(m.Depart>0)host!.Incoming=m;
    }

    bool SendLetter(Actor a,Actor host,MindFrame choice){
        if(!KnownGuest(a,host)||Solitary(a)||InConversation(a,host)||!CanMessage(a,host.Site))return false;
        int i=(int)Keep;
        if(!IsPossessed(a)&&a.Mind.Bias[i]==2||a.Mind.Ready[i]>Tick||a.Mind.Again[i]>Tick)return false;
        int months=I("messageWait")+(Area[a.Site]==Area[host.Site]?0:1);
        string task=a.Stress>40||a.Rank>0&&a.Spirit<4?"调息养神":a.Arts.Count>0?"温习功法":
            a.Goal is 1 or 2?"整理见闻":"凝神吐纳";
        a.Target=-1;a.VisitWho=host.Id;
        // Disperse replies within the delivery month even for a whole wave of
        // simultaneous requests. This consumes no random draw or global queue.
        int delay=months*Month+LetterLag(a,host,Tick);
        var mail=new Invitation(a.Id,host.Id,a.Site,Tick+delay,task);
        // In transit only the sender knows. The recipient may leave or take another job.
        choice.Plan=a.Invitation=mail;
        Set(a,Visit,delay,$"已传讯给{host.Name}，边{task}边等回音");
        React(a,task switch{
            "温习功法"=>"拜帖已发，正好温习前几日的功课。",
            "整理见闻"=>"趁回信未至，且理一理沿途见闻。",
            "调息养神"=>"等回音的工夫，先养足精神。",
            _=>"拜帖已发，且静下心来吐纳。"
        });
        return true;
    }
    // Monthly settlement is shared with all other activities. A partial practice session
    // grants neither a completed meditation nor a phantom visit.
    void StudyWhileWaiting(Actor a,Invitation m){
        if(CanMeditateHere(a))Practice(a,Rate(a)/12*(m.Study=="凝神吐纳"?1:.75),m.Study=="调息养神"?2:1);
        if(m.Study=="调息养神")a.Stress=Math.Max(0,a.Stress-1);
        if(m.Study=="整理见闻")Change(a,1);
    }
    void ClearInvitation(Invitation mail){
        if(Get(mail.Guest) is {} guest&&guest.Invitation==mail)guest.Invitation=null;
        if(Get(mail.Host) is {} host&&host.Incoming==mail){
            if(IsPossessed(host))Control!.AwaitReply=0;
            host.Incoming=null;
        }
    }
    void BreakPromise(Invitation m,Actor cause,string reason){
        if(m.Purpose!=Visit){CancelJoint(m,cause,reason);return;}
        ClearInvitation(m);
        var guest=Get(m.Guest);var host=Get(m.Host);
        if(guest==null)return;
        Defer(guest,Visit,Inhibit.Broken);
        if(m.Depart!=0)Defer(guest,Keep,Inhibit.Broken);
        if(guest.Act!=Keep){
            guest.VisitWho=0;
            if(guest!=cause&&guest.Corresponding){
                Set(guest,Rest,1,"未能如约相见，暂缓拜访");
            }
        }
        if(guest!=cause)React(guest,"未能如约相见，改日再寄一封信吧。");
        if(host!=null&&host!=cause&&m.Depart>0)React(host,"这回未能如约相聚。");
    }
    void CheckCommitment(Actor a,Work next){
        if(a.Plan is not {} m)return;
        if(m.Purpose!=Visit){
            if(next==m.Purpose||next==Keep||m.Depart==0&&a.Incoming!=null&&next is Rest or Meditate or Talk)return;
            CancelJoint(m,a,a.Name+"另有要事",next is Away or Wander or Stroll);return;
        }
        if(a.Invitation!=null&&(next==Keep||next==Visit&&a.Target<0))return;
        if(a.Incoming!=null&&next is Rest or Meditate or Talk)return;
        WalkAway(a,m,next);
        BreakPromise(m,a,a.Name+(next switch{
            Aid=>"赶去救人",Heal=>"负伤休养",Calm=>"心神不稳",Retreat=>"闭关在即",
            Teach or Learn=>"另有课业",_=>"另有行程"
        }));
    }
    // No second scheduler. The sender's ordinary deadline delivers the response or
    // ends the agreed delay. The host continues the current activity throughout.
    void ReadReply(Actor a){
        var m=a.Invitation!;
        var b=Get(m.Host);
        // Only the reply discloses the meeting place.
        if(b!=null&&m.Depart==0&&b.Plan==null&&b.Party==null&&b.Alert==null&&Free(b)&&!IsPossessed(b)&&
            !Solitary(b)&&CanMessage(b,a.Site)&&CanMessage(a,b.Site)){
            a.Invitation=b.Incoming=m=m with{Site=b.Site,Received=true};
        }
        string? no=null;var inhibit=Inhibit.Broken;
        if(a.Mind.Interrupted||Solitary(a))no="眼下另有急事，改日再聚";
        else if(b==null||b.Incoming!=m||b.Site!=m.Site||!Free(b))no="未等到会面的回音，改日再约";
        else if(m.Depart!=0&&Tick>m.Expires)no="已误约期，改日再聚";
        else if(!IsPossessed(a)&&(a.Mind.Bias[(int)Visit]==2||!Receptive(a,Keep))||!Receptive(b,Keep))no="暂不便应约，改日再聚";
        else if(Shuns(b,a.Id)){Decline(b,a,"拜访");no=b.Name+"不愿再见";inhibit=Inhibit.Declined;}
        else if(Next(a,m.Site)<0){no="去路已断，改日再聚";inhibit=Inhibit.Road;}
        else if(m.Depart==0){
            int trust=b.Links.GetValueOrDefault(a.Id)?.Trust??0;
            double welcome=76+b.Affinity(a.Id)*.14+trust*.08+
                (b.Goal==2?6:0)+b.Mood*.12+Gratitude(b,a.Id)*.5-Doubt(b,a.Id);
            var n=b.Temper;
            double hospitality=(n.Social+n.Loyalty+n.Trust)/3;
            bool breakthrough=b.Rank<4&&b.Xp>=Need(b);
            if(breakthrough||b.Mind.Bias[(int)Keep]!=1&&!Chance(PersonalChance(Math.Clamp(welcome,10,97),Types[b.Type][0]=='E'?57:43,hospitality))){
                inhibit=Inhibit.Declined;
                no=breakthrough?b.Name+"将要闭关，约我出关后再叙":b.Name+"想独处几日，此番不便相见";
                React(b,breakthrough?"只差一步便可破境，出关再与故友论道。":"近日想清静些，改日再与"+a.Name+"相见吧。");
            }else{
                long leave=Tick;
                if(b.Act==Talk&&b.Until>Tick)leave=b.Until;
                else if(b.Act==Meditate&&b.Until>Tick&&b.Until-Tick<=2*Month&&b.Affinity(a.Id)<45)leave=b.Until;
                // A direct departure already calculates its exact deadline below in
                // StartJourney. Only deferred trips and multi-leg trips need a forecast.
                bool direct=leave==Tick&&Next(a,m.Site,out var transfer)==m.Site&&transfer==null;
                long arrival=direct?Tick+1:EstimateArrival(a,m.Site);
                if(arrival<=Tick){no="去路已断，改日再聚";inhibit=Inhibit.Road;}
                else{
                    arrival+=leave-Tick;
                    m=m with{Depart=leave,Meet=direct?0:arrival,Expires=direct?0:arrival+I("messageGrace")*Month};
                    a.Invitation=b.Incoming=m;PackStall(b);
                    React(b,leave>Tick?$"待这番功课做完，再与{a.Name}相叙。":$"{a.Name}要来，近日便不远行了。");
                    if(leave>Tick){
                        Set(a,Visit,leave-Tick,$"{b.Name}另约稍后相见，先{m.Study}");
                        React(a,$"{b.Name}还有功课，我也趁这会儿再练一练。");return;
                    }
                }
            }
        }
        a.Act=Rest;a.Mind.Interrupted=false;
        if(no!=null){
            ClearInvitation(m);a.VisitWho=0;Defer(a,Visit,inhibit);
            if(IsPossessed(a)){ControlIdle(a);a.Why=no;return;}
            Decide(a);if(a.Act is not (Aid or Calm))React(a,no+"。");return;
        }
        if(IsPossessed(a)){ActOn(a,new MindFrame{Choice=Keep,Guided=true,Plan=m});return;}
        Decide(a);
    }

    static readonly Work[] Conflicts=[Away,Wander,Work.Return,Visit,Explore,Stroll,Seek,Teach,Learn,Retreat,Summon,Invite,Revenge,Reconcile,Court,Raise];
    void HonorPromise(Actor a,MindFrame f){
        if(f.Bias[(int)Keep]==2||f.Plan!.Expires>0&&f.Plan.Expires<Tick)return;
        int rank=f.Priority[(int)Keep];
        var alternative=Temptation(a,f,f.Plan);
        // Retain ordinary local choices for the host. Emergencies and higher-priority
        // decisions may break the agreement. The guest still has to choose to set off.
        foreach(var k in Conflicts)
            if(k!=alternative&&f.Available(k)&&f.Priority[(int)k]<=rank)f.Stops[(int)k]=(byte)Inhibit.Promised;
    }
}
