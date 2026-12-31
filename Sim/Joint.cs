using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public sealed partial class World {
    // Bound the contact list. No map-wide search and no per-tick social update.
    static int Contacts(Actor a,Span<int> ids){
        int count=0;
        if(a.Teacher>0)ids[count++]=a.Teacher;
        foreach(int id in a.Pupils)if(count<7)ids[count++]=id;
        if(a.Friend>0&&!ids[..count].Contains(a.Friend))ids[count++]=a.Friend;
        if(a.Family is {} family){
            foreach(int id in (ReadOnlySpan<int>)[family.Mate,family.Father,family.Mother])
                if(id!=0&&count<ids.Length&&!ids[..count].Contains(id))ids[count++]=id;
        }
        int inspected=0;
        foreach(var (id,b) in a.Links){
            if(count==ids.Length||inspected++>=16)break;
            if((b.Trust>=30||b.Like>=45||b.Memories!=null)&&!ids[..count].Contains(id))ids[count++]=id;
        }
        int known=0;
        for(int i=0;i<count;i++)if(a.KnowsPerson(ids[i]))ids[known++]=ids[i];
        return known;
    }
    bool Dying(Actor a)=>a.Left(Tick)<=Math.Min(3,I("legacy"));
    bool PossibleStudent(Actor master,Actor pupil){
        foreach(int id in master.Arts)
            if(CanStudy(pupil,Laws[id]))return true;
        return false;
    }
    bool CanCall(Actor a,Actor p)=>KnownGuest(a,p)&&!Shuns(a,p.Id)&&!InConversation(a,p)&&CanMessage(a,p.Site);
    bool ExpeditionCandidate(Actor a,Actor p,int site)=>KnownGuest(a,p)&&p!=a&&!Shuns(a,p.Id)&&CanMessage(a,p.Site);
    void SocialChoices(Actor a,MindFrame f,Actor? patient,Inhibit trip){
        var m=a.Mind;
        if(patient!=null){
            if(a.Alert?.Patient==patient.Id)f.Priority[(int)Aid]=Math.Max(f.Priority[(int)Aid],(byte)4);
            double thanks=Gratitude(a,patient.Id,out var due);
            if(thanks>0){
                f.Weight[(int)Aid]*=(float)(1+thanks/45);
                f.Motive=patient.Name+"曾有"+due!.Title+"，想趁此报答。";
            }
        }
        bool wound=a.Act==Heal&&!Solitary(a)&&!m.Tended&&a.Until>Tick+1;
        double want=wound?48+Math.Min(30,(a.Until-Tick)/Month*3)+
            (a.Teacher>0?10:0)+(a.Mood<0?6:0):0;
        Put(f,Plea,want,wound?Inhibit.Open:Inhibit.NoDistress);
        bool ready=a.Plan==null&&!Solitary(a)&&!a.Moving;
        double best=-1;
        bool last=a.Pupils.Count>0&&Dying(a);
        if(ready&&a.Pupils.Count!=0&&f.Student==0){
            // First choice among equally suitable students is still by
            // seniority unless a closer bond justifies inviting a junior.
            int gap=a.Pupils.Count>1?PreferenceGap(a):0;
            bool teaching=false;
            foreach(int id in a.Pupils){
                if(Get(id) is not {} p||!CanCall(a,p))continue;
                bool lesson=a.Arts.Count>0&&a.Mind.Bias[(int)Teach]!=2;
                double score=(lesson?250:0)+a.Affinity(id)+Gratitude(a,id)-Doubt(a,id);
                if(score<0||teaching&&!lesson)continue;
                if(f.Disciple==0||lesson&&!teaching||score>best+(teaching?gap:0)){
                    teaching=lesson;best=score;f.Disciple=id;
                }
            }
        }
        Put(f,Summon,last?280:best>=200?100:14,f.Disciple==0?Inhibit.NoDisciple:Inhibit.Open);
        if(f.Disciple>0){
            if(last)f.Priority[(int)Summon]=4;
            else if(best<200)f.Priority[(int)Summon]=1;
        }
        best=-1;
        if(ready&&f.Relic>=0&&trip==Inhibit.Open&&m.Bias[(int)Explore]!=2&&
            RetryAfter(a,Explore)<=Tick&&m.Ready[(int)Explore]<=Tick){
            Span<int> ids=stackalloc int[12];int count=Contacts(a,ids);
            for(int i=0;i<count;i++){
                var p=Get(ids[i]);if(p==null||!ExpeditionCandidate(a,p,f.Ruin))continue;
                double score=10+a.Affinity(p.Id)+(CanJudgeRank(a,p)?p.Rank*8:0)+Gratitude(a,p.Id)-Doubt(a,p.Id);
                if(score>best){best=score;f.Companion=p.Id;}
            }
        }
        Put(f,Invite,best<0?0:35+best*.5+(a.Goal==2?30:0),
            f.Relic<0?Inhibit.NoTrace:f.Companion==0?Inhibit.NoAlly:Inhibit.Open);
        if(ready&&CouldInvite(a))
            Put(f,Invite,Math.Max(f.Weight[(int)Invite],34+(a.Goal==2?34:0)));
        if(a.Incoming is {Purpose:Summon or Invite,Depart:>0} task){
            int peer=task.Guest;
            double thanks=Gratitude(a,peer,out var due);
            Put(f,Keep,160+thanks*4+a.Affinity(peer));
            if(task.Last)f.Priority[(int)Keep]=4;
            if(thanks>0)f.Motive=Who(peer)+"有"+due!.Title+"，我当如约而至。";
        }
    }

    bool RelicOpen(Invitation m)=>m.Art>=0&&m.Art<Laws.Count&&Laws[m.Art].RuinOpen&&Laws[m.Art].Shrine==m.Site;
    void RestoreJoint(Actor a,Invitation m){
        var b=Get(m.Host);
        if(m.Guest!=a.Id||a.Id==m.Host||!ValidSite(m.Site)||m.Purpose is not (Summon or Invite)||
            m.Reply<=0||m.Depart<0||m.Expires<0||m.Meet<0||m.Art< -1||m.Art>=Laws.Count||
            !Enum.IsDefined(m.Terms)||m.Purpose==Invite&&m.Art<0)throw new InvalidDataException("邀约记录异常");
        if(m.Extra){
            if(!m.Last||m.Purpose!=Summon||a.Act!=Keep||!a.Moving||a.Teacher!=m.Host||a.Focus!=m.Site)
                throw new InvalidDataException("归门记录异常");
            return;
        }
        if(!a.KnowsPerson(m.Host)||!KnownId(m.Host))throw new InvalidDataException("邀约双方未相识");
        if(m.Depart==0&&!m.Received){
            if(a.Act!=m.Purpose||m.Reply<=Tick||a.Moving||m.Purpose==Summon&&(a.Site!=m.Site||b!=null&&b.Teacher!=a.Id))
                throw new InvalidDataException("在途邀约不符");
            return;
        }
        if(b==null||b.Plan!=null||a.Act!=m.Purpose||m.Purpose==Summon&&(a.Site!=m.Site||b.Teacher!=a.Id)||
            (m.Depart==0?m.Reply<=Tick||a.Moving||b.Moving:
                m.Depart>Tick||m.Meet<m.Depart||m.Expires<m.Meet||b.Act!=Keep||b.Focus!=m.Site))
            throw new InvalidDataException("同行约定不符");
        b.Incoming=m;
    }
    void StartJoint(Actor a,MindFrame f,Work purpose,Terms? terms=null){
        bool summon=purpose==Summon;
        var b=Get(summon?f.Disciple:f.Companion)!;
        if(Solitary(a)||!KnownGuest(a,b)){Halt(a,"此番未能相邀");return;}
        int site=summon?a.Site:f.Ruin;
        int delay=a.Site==b.Site?1:(I("messageWait")+(Area[a.Site]!=Area[b.Site]?1:0))*Month+LetterLag(a,b,Tick);
        bool last=summon&&Dying(a);
        string task=a.Arts.Count>0?"温习功法":"凝神吐纳";
        var note=new Invitation(a.Id,b.Id,site,Tick+delay,task,Purpose:purpose,Art:summon?-1:f.Relic,Last:last,Terms:summon?Terms.Unspecified:terms??Offer(a,b));
        a.Invitation=f.Plan=note;
        a.Target=-1;a.Focus=site;
        string reason=summon?(last?"余寿将尽，传讯召弟子归来":a.Arts.Count>0?"召"+b.Name+"归来受业":
            "挂念弟子，召"+b.Name+"归来一叙"):"邀"+b.Name+"同探"+Place(site)+"，"+Agreement(note.Terms);
        Set(a,purpose,delay,reason+"，先"+task);
        FactOf(a,Deed.Petition,reason,b.Id,note.Art);
        if(summon&&last)React(a,VoiceTopic.Farewell,b.Name);
        else React(a,summon?"许久未见，不知"+b.Name+"修行如何了。":
            "一人参悟难免疏漏，与"+b.Name+"同去或有所得。");
    }
    void CancelJoint(Invitation m,Actor cause,string reason,bool breach=false){
        var a=Get(m.Guest);var b=Get(m.Host);
        if(m.Extra){if(a!=null)a.Invitation=null;return;}
        ClearInvitation(m);
        if(a==null||b==null)return;
        if(breach&&m.Depart>0)Owe(a==cause?b:a,cause,Grace.Absence);
        Defer(a,m.Purpose,Inhibit.Broken);
        if(m.Depart>0)Defer(b,Keep,Inhibit.Broken);
        foreach(var p in new[]{a,b}){
            if(p==cause||p==b&&m.Depart==0&&!m.Received)continue;
            if(p.OnDuty)Halt(p,"未能如约会合，另作打算");
            React(p,"未能如约会合，这次相约只好作罢。");
        }
    }
    void StopJoint(Actor a,Invitation m,string reason){
        CancelJoint(m,a,reason);Halt(a,reason);React(a,reason+"。");
    }
    bool WillJoin(Actor a,Actor b,Invitation m){
        if(Solitary(a)||!Receptive(b,Keep)||b.Mind.Interrupted||b.Alert!=null||b.End<=Tick||!CanMessage(a,b.Site)||
            b.Site!=m.Site&&Next(b,m.Site)<0)return false;
        if(Shuns(b,a.Id)){Decline(b,a,m.Purpose==Invite?"同行":"归门");return false;}
        if(m.Purpose==Invite&&!Receptive(b,Explore))return false;
        if(b.Mind.Bias[(int)Keep]==1)return true;
        double score=66+b.Affinity(a.Id)*.16+(b.Links.GetValueOrDefault(a.Id)?.Trust??0)*.08+
            Gratitude(b,a.Id)*.5-Doubt(b,a.Id)+(m.Last?18:0)-(b.Rank<4&&b.Xp>=Need(b)?40:0);
        score=Math.Clamp(score,5,97);
        if(m.Purpose==Invite)return Chance(PersonalChance(score,b,Invite));
        var n=b.Temper;
        return Chance(PersonalChance(score,50,(2*n.Loyalty+n.Discipline+100-n.Independence)/4));
    }
    void AnswerJoint(Actor a,Invitation m,bool answered=false){
        var b=Get(m.Host);
        if(a.Mind.Interrupted||Solitary(a)){CancelJoint(m,a,"另有急事");a.Act=Rest;Decide(a);return;}
        if(b!=null&&b.Plan==null&&b.Party==null&&b.Alert==null&&!b.Moving&&Free(b)&&CanMessage(a,b.Site)&&CanMessage(b,a.Site)){
            a.Invitation=b.Incoming=m=m with{Received=true};
            PackStall(b);
        }
        if(b==null||b.Incoming!=m||!IsPossessed(a)&&a.Mind.Bias[(int)m.Purpose]==2||
            m.Purpose==Invite&&(!RelicOpen(m)||!IsPossessed(a)&&a.Mind.Bias[(int)Explore]==2||!CanStudy(a,Laws[m.Art]))){
            StopJoint(a,m,m.Purpose==Invite?"遗迹或行程已有变化":"此次召集未成");return;
        }
        if(!answered&&IsPossessed(b)&&HoldReply(a,b,m))return;
        if(!answered&&!WillJoin(a,b,m)){StopJoint(a,m,b.Name+"暂不便赴约");return;}
        long left=m.Purpose==Summon?Tick:EstimateArrival(a,m.Site);
        long right=EstimateArrival(b,m.Site);
        long meet=Math.Max(left,right);
        if(left<0||right<0||meet>=Math.Min(a.End,b.End)){
            StopJoint(a,m,"行程不及，未能成行");return;
        }
        m=m with{Depart=Tick,Meet=meet,Expires=meet+I("messageGrace")*Month};
        a.Invitation=b.Incoming=m;
        if(!AcceptJourney(b,m)){
            StopJoint(a,m,b.Name+"另有要事");return;
        }
        if(m.Purpose==Summon){
            Set(a,Summon,m.Expires-Tick+1,"等待"+b.Name+"归来，先"+m.Study);
            if(m.Last)CallOthers(a,b,m);
        }else{
            StartJourney(a,m.Site,Invite,"与"+b.Name+"相约同探"+Place(m.Site));
        }
    }
    MindFrame response=new();
    bool AcceptJourney(Actor p,Invitation m){
        // Only commit the new decision if the response wins the ordinary priority draw.
        var frame=response;Observe(p,frame);
        bool player=IsPossessed(p);
        if(!player&&Choose(frame)!=Keep)return false;
        var f=player?frame:p.Mind.Accept(ref response);f.Choice=Keep;
        if(!player)p.Mind.Guided=false;
        p.Focus=m.Site;p.Target=-1;
        string reason=m.Purpose==Summon?"应师父"+Who(m.Guest)+"召，赶往"+Place(m.Site):
            "应"+Who(m.Guest)+"之邀，同探"+Place(m.Site);
        if(p.Site==m.Site)Set(p,Keep,m.Expires-Tick+1,"已在遗迹附近，边吐纳边等候");
        else StartJourney(p,m.Site,Keep,reason);
        f.Reason=p.Why;
        if(p.Act!=Keep)return false;
        React(p,f.Motive??(m.Last?"师父时日无多，我得尽快赶回去。":
            m.Purpose==Summon?"师父相召，且回去听听教诲。":"此番同去，相互也有个照应。"));
        return true;
    }
    // A final summons is the only broadcast. Additional travelers own a one-way
    // return order. They do not reserve the teacher or receive a second lesson.
    void CallOthers(Actor a,Actor main,Invitation first){
        foreach(int id in a.Pupils){
            // An extra summons only owns a real journey. Different rooms at
            // the same address are not an outbound leg and cannot land later.
            if(id==main.Id||Get(id) is not {} p||p.Teacher!=a.Id||p.Site==first.Site||
                p.Plan!=null||p.Party!=null||!CanCall(a,p)||!WillJoin(a,p,first))continue;
            long eta=EstimateArrival(p,a.Site,a.End);
            if(eta<0||eta>=a.End)continue;
            var order=first with{Guest=p.Id,Host=a.Id,Meet=eta,Expires=a.End-1,Extra=true};
            var signal=first with{Host=p.Id,Meet=eta,Expires=a.End-1};
            p.Incoming=signal;
            if(AcceptJourney(p,signal)){
                p.Invitation=order;
                FactOf(a,Deed.Petition,"临别亦召"+p.Name+"归来",p.Id);
            }
            p.Incoming=null;
        }
    }
    void FinishDuty(Actor a){
        if(a.Plan is not {} m){Halt(a,"约定已解除");return;}
        if(m.Depart==0){AnswerJoint(a,m);return;}
        if(a.Mind.Interrupted||Solitary(a)){
            CancelJoint(m,a,"有急事须先处置");a.Act=Rest;Decide(a);return;
        }
        StopJoint(a,m,"已过约期，未能相见");
    }
    void JointArrival(Actor p,Invitation m){
        if(Tick>m.Expires||m.Purpose==Invite&&!RelicOpen(m)){
            StopJoint(p,m,Tick>m.Expires?"约期已过":"遗迹已被他人参悟");return;
        }
        if(p.Site!=m.Site){Travel(p,m.Site,p.Act,p.Why);return;}
        CountTrip(p);
        var a=Get(m.Guest);var b=Get(m.Host);
        if(m.Extra){
            p.Invitation=null;
            if(b==null||Solitary(b)||Solitary(p)||b.Moving||b.End<=Tick||b.Site!=p.Site){Defer(p,Keep,Inhibit.Gone);Halt(p,"未能见到师父");return;}
            Reward(p,Keep);Reunite(b,p,true,false);return;
        }
        if(a==null||b==null||a.Invitation!=m||b.Incoming!=m||Solitary(a)||Solitary(b)||a.End<=Tick||b.End<=Tick){
            StopJoint(p,m,"对方已无法赴约");return;
        }
        if(m.Purpose==Invite){
            var other=p==a?b:a;
            if(other.Moving){
                Set(p,p.Act,m.Expires-Tick+1,"先到遗迹，凝神吐纳等候"+other.Name);
                React(p,"尚未会合，先在此调息。");return;
            }
            if(other.Site!=p.Site||!other.OnDuty){StopJoint(p,m,"同伴已离开");return;}
        }
        ClearInvitation(m);
        Reward(b,Keep);Reward(a,m.Purpose);
        if(m.Purpose==Summon)Reunite(a,b,m.Last,true);
        else Examine(a,b,Laws[m.Art],m.Terms);
    }
    void Reunite(Actor teacher,Actor p,bool last,bool primary){
        FactOf(teacher,Deed.Reunion,(last?"临别见到弟子":"召回弟子")+p.Name,p.Id);
        FactOf(p,Deed.Reunion,"应召归来，见到师父"+teacher.Name,teacher.Id);
        var bond=Link(teacher,p);bond.Trust=Math.Min(100,bond.Trust+7);
        if(primary)Halt(teacher,"弟子"+p.Name+"已归来");
        Halt(p,"归来拜见师父"+teacher.Name);
        if(last)ShowMoment(Gesture.Farewell,teacher,p);
        else ShowMoment(Gesture.Reunion,p,teacher);
        if(last){
            LeaveWord(teacher,p);
            if(!HasWord(teacher,p))EncourageGoal(p,Aspiration.Teach,"临别受师父嘱托，愿续师门薪火",18);
            if(!HasWord(teacher,p))React(p,"师父的嘱托，我定会记在心上。");
            React(teacher,"能再见到"+p.Name+"，便少了一桩心事。");
        }else React(p,"许久未见，师父待我一如往昔。");
        Repay(p,teacher,"应召归门",last?4:2);
        if(last)Shape(p,Experience.Bond,"忠义","赶回师门与"+teacher.Name+"诀别",2,teacher.Id);
        else Shape(p,Experience.Conviction,"顺从","听从"+teacher.Name+"召唤归门",other:teacher.Id);
        if(!primary)return;
        int art=CanPass(teacher,p);
        if(art>=0&&Receptive(teacher,Teach)&&Receptive(p,Learn)&&
            Math.Min(teacher.End,p.End)>Tick+LessonLength(p,Laws[art]))StartLesson(teacher,p,art,null,false);
    }
    void Examine(Actor a,Actor b,Law law,Terms terms){
        Reward(a,Explore);Reward(b,Explore);
        Halt(a,"与"+b.Name+"共探遗迹");Halt(b,"与"+a.Name+"共探遗迹");
        ShowMoment(Gesture.Explore,a,b);
        bool eligible(Actor p)=>CanStudy(p,law);
        bool success=(eligible(a)||eligible(b))&&Chance(Math.Min(100,C("take")+C("jointInsight")));
        foreach(var p in new[]{a,b}){
            var q=p==a?b:a;var bond=Link(p,q);
            bond.Like=Math.Min(100,bond.Like+6);bond.Trust=Math.Min(100,bond.Trust+8);
            FactOf(p,Deed.Expedition,"与"+q.Name+"同探"+Place(p.Site)+(success?"，共参古卷":"，尚未参透"),q.Id,law.Id);
            React(p,success?"古卷尚存，总算没有白跑一趟。":"这卷古法实在艰深，须再琢磨。");
        }
        MarkFriendship(a,b);RememberMeeting(a,b);
        if(!success)return;
        Actor lead=!eligible(a)||eligible(b)&&b.Rank>a.Rank?b:a;
        Actor peer=lead==a?b:a;
        if(eligible(peer)){
            Divide(lead,peer,law,terms,peer==a);return;
        }
        Claim(lead,law);
        FactOf(lead,Deed.Relic,"与"+peer.Name+"参悟《"+law.Name+"》",peer.Id,law.Id,true);
        React(peer,"眼下还学不得此法，能见其奥妙也好。");
        if(lead==b)Owe(b,a,Grace.Discovery,law.Id);
    }

}
