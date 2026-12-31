using System.Text.Json.Serialization;
using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

// Unlike an Invitation, a promise for next season does not reserve the next action.
public sealed record Rendezvous(int Peer,int Site,long Due,long Until,bool Postponed=false);
public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Rendezvous? Appointment;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<int>? Interests;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int CallingOn;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool MarketVisit;
}

public sealed partial class World {
    bool EligiblePair(Actor a,Actor b)=>a!=b&&!a.Child&&!b.Child&&a.Family?.Mate is not >0&&b.Family?.Mate is not >0&&
        Woman(a.Id)!=Woman(b.Id)&&a.Teacher!=b.Id&&b.Teacher!=a.Id&&!Solitary(a)&&!Solitary(b)&&
        !Shuns(a,b.Id)&&!Shuns(b,a.Id)&&!Related(a.Id,b.Id);
    double Interest(Actor a,int id){
        var bond=a.Links[id];
        double rank=Get(id) is {} peer&&CanJudgeRank(a,peer)?RankPreference(a,peer):0;
        return bond.Like+bond.Trust*(.3+BehaviorNature(a).Loyalty/200)+20*rank+
            Math.Min(8,bond.Meetings)*2+bond.ChildhoodMeetings+Gratitude(a,id)-Doubt(a,id);
    }
    // Reconsider only people actually known to this actor. Keep a stable order on ties.
    void ReconsiderInterest(Actor a,Actor? met=null){
        if(met!=null&&Fond(a,met)){
            var list=a.Interests??=new(4);
            if(!list.Contains(met.Id))list.Add(met.Id);
        }
        if(a.Interests is not {} ids){
            if(a.Beloved!=0&&(a.KnowsDeath(a.Beloved)||!a.KnowsPerson(a.Beloved)))a.Beloved=0;
            return;
        }
        int best=0,worst=0;
        double high=double.NegativeInfinity,low=double.PositiveInfinity;
        for(int i=0;i<ids.Count;){
            int id=ids[i];
            if(a.KnowsDeath(id)||!a.KnowsPerson(id)||Shuns(a,id)||a.Links[id].Like<I("fond")||
               a.Links[id].Trust<I("trustPair")||met?.Id==id&&!EligiblePair(a,met)){ids.RemoveAt(i);continue;}
            double value=Interest(a,id);
            if(value>high){high=value;best=id;}
            if(value<=low){low=value;worst=id;}
            i++;
        }
        if(ids.Count>3)ids.Remove(worst);
        if(ids.Count==0)a.Interests=null;
        a.Beloved=best;
    }
    void ForgetInterest(Actor a,int id){
        a.Interests?.Remove(id);
        if(a.Beloved==id){a.Beloved=0;ReconsiderInterest(a);}
    }
    void EndCourtships(Actor a,bool deceased=false){
        a.Interests=null;a.Beloved=0;
        if(deceased){a.Appointment=null;return;}
        CancelDate(a);
        foreach(int id in a.Links.Keys)if(Get(id) is {} b&&InConversation(b,a)&&(b.Beloved==a.Id||b.Interests?.Contains(a.Id)==true))
            ForgetInterest(b,a.Id);
    }
    void SharedExperience(Actor a,Actor b){
        if(!a.KnowsPerson(b.Id)||!b.KnowsPerson(a.Id)||a.Site!=b.Site||a.Child||b.Child||Shuns(a,b.Id)||Shuns(b,a.Id))return;
        static void Closer(Bond bond){bond.Like=Math.Min(100,bond.Like+4);bond.Trust=Math.Min(100,bond.Trust+3);}
        Closer(Link(a,b));Closer(Link(b,a));MarkFriendship(a,b);
        RememberMeeting(a,b);
    }
    // Enjoying a conversation takes less trust than committing for life.
    static bool Enjoyed(Bond bond)=>bond.Like>=8&&bond.Trust>=3;
    void RememberMeeting(Actor a,Actor b){
        if(a.Child||b.Child||!a.KnowsPerson(b.Id)||!InConversation(a,b))return;
        var left=Link(a,b);var right=Link(b,a);
        if(left.Meetings>0&&left.LastMet==Tick)return;
        long lastMet=left.LastMet;
        left.Meetings++;right.Meetings++;left.LastMet=right.LastMet=Tick;
        if(!EligiblePair(a,b)){
            ForgetInterest(a,b.Id);ForgetInterest(b,a.Id);return;
        }
        ReconsiderInterest(a,b);ReconsiderInterest(b,a);
        if(a.Appointment is {} d&&d.Peer==b.Id&&d.Site==a.Site&&Tick>=d.Due&&Tick<=d.Until){
            RecordDate(a,b,DateOutcome.Kept,lastMet);CancelDate(a);return;
        }
        if(a.Appointment!=null||b.Appointment!=null||IsGreatWild(Area[a.Site])||
            Wild&&(OnPassage(a)||OnPassage(b))||
            !Enjoyed(left)||!Enjoyed(right)||C("meetAgain")==0)return;
        bool WillMeet(Actor p,Actor q){
            if(IsPossessed(p)||p.Mind.Bias[(int)Keep]==2||
                p.Mind.Again[(int)Court]>Tick||p.Mind.Ready[(int)Court]>Tick)return false;
            double inclination=(p.Temper.Social+p.Temper.Loyalty+100-p.Temper.Independence)/3;
            return Chance(PersonalChance(Odds(C("meetAgain"),(Interest(p,q.Id)-30)/100-LeisureCost(p)*.7),
                Types[p.Type][0]=='E'?57:43,inclination));
        }
        if(WillMeet(a,b)&&WillMeet(b,a))AgreeDate(a,b,a.Site,false);
    }
    // When looking for company, the reserved and loyal are more inclined to
    // follow up with a recent acquaintance than to approach another stranger.
    bool WriteAcquaintance(Actor p){
        if(p.Appointment!=null||p.Links.Count==0||!Receptive(p,Visit)||!Receptive(p,Keep))return false;
        double affinity=(p.Temper.Loyalty+100-p.Temper.Social)/2;
        if(!Chance(PersonalChance(65,Types[p.Type][0]=='I'?60:40,affinity)))return false;
        Actor? guest=null;double best=double.MinValue;
        Span<int> ids=stackalloc int[16];
        int count=OutingCandidates(p,ids);
        for(int i=0;i<count;i++){
            int id=ids[i];
            if(!p.Links.TryGetValue(id,out var bond)||bond.Talked==null||bond.Meetings!=1||!Enjoyed(bond)||
                Tick-bond.LastMet<Month||Tick-bond.LastMet>10*Year||Get(id) is not {} q||InConversation(p,q)||Shuns(p,id))continue;
            double score=Interest(p,q.Id)+(p.Beloved==id?25:0);
            if(score>best){guest=q;best=score;}
        }
        if(guest==null)return false;
        var frame=p.Mind.Begin();Observe(p,frame,null,visitor:guest);
        frame.Guided=p.Mind.Guided=false;frame.Choice=Visit;frame.Draw=-1;
        if(!SendLetter(p,guest,frame))return false;
        frame.Reason=p.Why;
        return true;
    }
    enum DateOutcome { Kept,Missed }
    void AgreeDate(Actor a,Actor b,int site,bool postponed){
        long due=Tick+(6+Pick(7))*Month;
        a.Appointment=new(b.Id,site,due,due+I("dateGrace")*Month,postponed);
        b.Appointment=a.Appointment with{Peer=a.Id};
    }
    void CancelDate(Actor a,int peer=0){
        if(a.Appointment is not {} d||peer!=0&&d.Peer!=peer)return;
        if(Get(d.Peer) is {} b&&b.Appointment?.Peer==a.Id)b.Appointment=null;
        a.Appointment=null;
    }
    bool HereForDate(Actor a,Rendezvous d)=>a.Site==d.Site&&a.Act is Rest or Meditate&&
        !IsPossessed(a)&&ReadyForOuting(a)&&!InCampaign(a)&&a.Mind.Bias[(int)Keep]!=2;
    bool CanExplain(Actor a,Actor b)=>!IsPossessed(a)&&!IsPossessed(b)&&CanMessage(a,b.Site)&&CanMessage(b,a.Site);
    bool Delayed(Actor p)=>p.Act is Heal or Retreat or Aid||p.Encounter!=null||p.BusyField||InCampaign(p)||
        p.Alert!=null||OutdoorPost(p)||p.Cargo.Count>0||p.TaskMine>=0;
    void RecordDate(Actor a,Actor b,DateOutcome result,long lastMet=0){
        var d=a.Appointment!;
        void Account(Actor p,Actor q){
            var bond=Link(p,q);
            if(result==DateOutcome.Kept){
                bond.Trust=Math.Min(100,bond.Trust+4);
                long apart=Tick-lastMet;
                if(apart>=Year||bond.Meetings<=2||d.Postponed)
                    LifeEvent(p,Deed.Meet,$"依约在{Place(d.Site)}与{q.Name}重逢"+(apart>=Month?$"，距上次见面{apart/Month}月":""),
                        d.Postponed?$"上回改了日子，今日总算见到了{q.Name}。":$"隔了这些日子，{q.Name}果然还记得这场约。",q.Id);
                return;
            }
            if(!HereForDate(p,d)||CanExplain(p,q)&&Delayed(q))return;
            int loss=(int)Math.Round(2+BehaviorNature(p).Honesty/20+(100-BehaviorNature(p).Trust)/25);
            if(bond.Trust<=0)return;
            bond.Trust=Math.Max(0,bond.Trust-loss);
            LifeEvent(p,Deed.Meet,$"在{Place(d.Site)}等候{q.Name}赴约，直到约期结束仍未见人，信任渐薄",
                $"约期已过，{q.Name}还没有来。下回若再约，我得先问个清楚。",q.Id,tag:FactTag.MissedDate);
        }
        Account(a,b);Account(b,a);
    }
    // Run once for the pair, including while one party is wounded, at war or in seclusion.
    void CheckDate(Actor a,Rendezvous d){
        var b=Get(d.Peer);
        if(b==null){
            if(a.KnowsDeath(d.Peer)||Tick>=d.Until){
                if(!a.KnowsDeath(d.Peer)&&HereForDate(a,d))
                    FactOf(a,Deed.Meet,"约期已过，未等到"+Who(d.Peer)+"，不知缘故",d.Peer,personal:true,tag:FactTag.MissedDate);
                a.Appointment=null;
            }
            return;
        }
        if(a.Id>d.Peer)return;
        if(InConversation(a,b)&&(!EligiblePair(a,b)||!Enjoyed(a.Links[b.Id])||!Enjoyed(b.Links[a.Id]))){CancelDate(a);return;}
        if(Tick<d.Due)return;
        if(Tick<=d.Until&&InConversation(a,b)&&HereForDate(a,d)&&HereForDate(b,d)){
            Social(a,b,true);
            a.Until=Math.Min(a.Until,Tick+1);b.Until=Math.Min(b.Until,Tick+1);
            return;
        }
        if(!d.Postponed&&(Delayed(a)||Delayed(b))&&CanExplain(a,b)&&
            a.Mind.Bias[(int)Keep]!=2&&b.Mind.Bias[(int)Keep]!=2){
            FactOf(a,Deed.Counsel,"与"+b.Name+"互通消息，改期再会",b.Id,personal:true);
            FactOf(b,Deed.Counsel,"与"+a.Name+"互通消息，改期再会",a.Id,personal:true);
            AgreeDate(a,b,d.Site,true);return;
        }
        if(Tick>=d.Until){
            RecordDate(a,b,DateOutcome.Missed);CancelDate(a);
            ReconsiderInterest(a);ReconsiderInterest(b);
        }
    }
    bool TimeToLeave(Actor a,Rendezvous d){
        if(a.Site==d.Site)return Tick+2*Month>=d.Due;
        if(Tick>=d.Due)return Next(a,d.Site)>=0;
        long arrival=EstimateArrival(a,d.Site,d.Due);
        long margin=Disposition(a,Keep)>55?2*Month:Month;
        return arrival>=0&&arrival+margin>=d.Due;
    }
    bool AttendDate(Actor a){
        if(a.Appointment is not {} d||Tick>d.Until||a.Mind.Bias[(int)Keep]==2||!TimeToLeave(a,d))return false;
        if(a.Site==d.Site){
            bool meditate=CanMeditateHere(a);
            Set(a,meditate?Meditate:Rest,Math.Min(Month,d.Until-Tick+1),
                "在"+Place(d.Site)+(meditate?"静修，等候":"等候")+Who(d.Peer)+"赴约");
            return true;
        }
        return (a.Mind.Bias[(int)Keep]==1||Chance(PersonalChance(90,a,Keep)))&&Go(a,d.Site,"赴与"+Who(d.Peer)+"的再会之约");
    }
}
