using System.Text;
using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;

namespace WenXian.Sim;
public sealed partial class World
{
    Bond Link(Actor a,Actor b){
        if(!a.Links.TryGetValue(b.Id,out var l)){l=new Bond();a.Links[b.Id]=l;}
        return l;
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    bool CanMeet(Actor a,Actor? b)=>b!=null&&a!=b&&!Solitary(a)&&a.Site==b.Site&&b.Act is Rest or Meditate&&
        b.Plan==null&&b.Alert==null&&!b.Mind.Interrupted&&b.Cargo.Count==0&&b.End>Tick&&
        (Greeting?.Other!=b.Id||IsPossessed(a))&&Receptive(b,Talk)&&(!Wild||!OutdoorPost(b))&&
        (b.Until>Tick||!DueBeforeTalk(b))&&
        (a.Ties?.Cases==null||!Shuns(a,b.Id))&&(b.Ties?.Cases==null||!Shuns(b,a.Id));
    bool DueBeforeTalk(Actor p){
        if(p.Rank<4&&p.Xp>=Need(p)&&p.Retry<=Tick)return true;
        foreach(var law in shrines)if(law.Shrine==p.Site&&law.RuinOpen&&CanStudy(p,law))return true;
        return false;
    }
    bool PairedTalk(Actor a,Actor? b)=>b!=null&&a!=b&&a.Site==b.Site&&a.Act==Talk&&b.Act==Talk&&
        a.TalkWith==b.Id&&b.TalkWith==a.Id&&a.Focus==b.Id&&b.Focus==a.Id&&a.Since==b.Since&&a.Until==b.Until;
    internal bool BeginTalk(Actor a,Actor b,long span){
        if(!CanMeet(a,b)||a.TalkWith!=0||a.Cargo.Count!=0||a.Moving||a.BusyField||a.Encounter!=null)return false;
        a.Focus=b.Id;b.Focus=a.Id;
        Set(a,Talk,span,"与"+b.Name+"论道，互证所学");
        Set(b,Talk,span,"应"+a.Name+"之邀，一同论道");
        a.TalkWith=b.Id;b.TalkWith=a.Id;
        if(Greeting?.Other==b.Id&&IsPossessed(a))CancelGreeting();
        return true;
    }
    void LeaveTalk(Actor a){
        if(a.TalkWith==0||Get(a.Id)!=a)return; // Travel forecasts use a copy.
        var b=Get(a.TalkWith);
        a.TalkWith=0;a.AfterGreeting=null;
        if(b==null||b.TalkWith!=a.Id)return;
        b.TalkWith=0;
        if(b.Act!=Talk)return;
        b.Focus=0;
        Defer(b,Talk,Inhibit.NoPartner);
        Set(b,Rest,Month,"与"+a.Name+"的论道中断，暂且歇息");
        ResumeAfterTalk(b);
    }
    bool FinishTalk(Actor a){
        var b=Get(a.TalkWith);
        if(!PairedTalk(a,b)||b!.Mind.Interrupted||b.End<=Tick||b.BusyField||b.Encounter!=null||
           Shuns(a,b.Id)||Shuns(b,a.Id)){
            LeaveTalk(a);WaitAfter(a,Talk,Inhibit.NoPartner,"论道中断，改日再叙");return false;
        }
        // Release both before the social effects can start a spar or a lesson.
        a.TalkWith=b.TalkWith=a.Focus=b.Focus=0;
        Set(a,Rest,Month,"与"+b.Name+"论道已毕");
        Set(b,Rest,Month,"与"+a.Name+"论道已毕");
        Social(a,b);Reward(a,Talk);Reward(b,Talk);
        if(a.AfterGreeting==null&&b.AfterGreeting==null)return true;
        ResumeAfterTalk(a);ResumeAfterTalk(b);
        // If the traveller was first in the deadline queue, the next
        // decision must wait for the resumed journey to finish.
        return !a.Moving;
    }
    Actor? Partner(Actor a){
        if(Solitary(a))return null;
        if(a.TalkWith!=0)return Get(a.TalkWith);
        var here=Local[a.Site];
        int start=here.Count>0?(int)((a.Id+Tick/Month)%here.Count):0;
        Actor? free=null;
        for(int i=0;i<here.Count;i++){
            var b=here[start];
            if(++start==here.Count)start=0;
            // At a mass casualty site reject fighters and patients before the full availability check.
            if(b.Act!=Heal&&b.Encounter==null&&CanMeet(a,b)){
                if(b.Until>Tick+3*Month)return b;
                free??=b;
            }
            if(i>=7&&free!=null)break;
        }
        return free;
    }
    static bool FewMeetings(Actor p){
        int n=0;
        foreach(var e in p.History)if(e.Type==Deed.Meet&&++n==5)return false;
        return true;
    }
    // Friend is a preferred social contact. Close friendship is a current,
    // reciprocal bond, separate from invitations and past biographical facts.
    public bool IsCloseFriend(Actor a,int id)=>Get(id) is {} b&&Get(a.Id)==a&&CloseBond(a,b);
    bool CloseBond(Actor a,Actor b){
        int min=I("friendLike");
        if(a==b||a.Affinity(b.Id)<min||b.Affinity(a.Id)<min)return false;
        if(a.Teacher==b.Id||b.Teacher==a.Id||a.Teacher!=0&&a.Teacher==b.Teacher)return false;
        if(a.Guardian==b.Id||b.Guardian==a.Id||a.Family?.Mate==b.Id||b.Family?.Mate==a.Id)return false;
        return !Shuns(a,b.Id)&&!Shuns(b,a.Id)&&!Related(a.Id,b.Id);
    }
    void MarkFriendship(Actor a,Actor b){
        if(!CloseBond(a,b)||PastOf(a).With(b.Id).Ally)return;
        FactOf(a,Deed.Ally,"与"+b.Name+"结为挚友",b.Id);
        FactOf(b,Deed.Ally,"与"+a.Name+"结为挚友",a.Id);
        ShowMoment(Gesture.Ally,a,b);
        Think(a,VoiceTopic.Ally,b.Name,b.Id);
        Think(b,VoiceTopic.Ally,a.Name,a.Id);
    }
    void Social(Actor a,Actor b,bool visit=false){
        if(Wild){ShareField(a,b,true);ShareField(b,a,true);}
        for(int side=0;side<2;side++){
            var p=side==0?a:b;var q=side==0?b:a;
            var l=Link(p,q);
            bool alike=Types[p.Type][1]==Types[q.Type][1];
            var n=p.Temper;var other=q.Temper;
            // A reserved speaker and a sociable listener can meet halfway.
            // A hidden intent to deceive is not observed here.
            double rapport=BlendNature(alike?100:0,(2*n.Social+other.Candor)/3);
            int liking=visit?2+(int)Math.Round(.09*rapport):Pick(18)+3+(int)Math.Round(.11*rapport);
            liking=Math.Max(1,liking+(int)Math.Round(5*RankPreference(p,q)));
            int trust=visit?6:Pick(12)+3;
            trust=Math.Max(1,trust+(int)Math.Round(BlendNature(0,.12*(n.Trust+other.Candor-100))));
            l.Like=Math.Min(100,l.Like+liking);l.Trust=Math.Min(100,l.Trust+trust);
            if(p.Friend==0||p.Affinity(p.Friend)<l.Like){
                p.Friend=q.Id;
            }
            if(visit||p==a||FewMeetings(p))
                FactOf(p,Deed.Meet,visit?(p==a?"在"+Place(p.Site)+"与"+q.Name+"叙旧":"故友"+q.Name+"远来相访"):
                    "于"+Place(p.Site)+"与"+q.Name+"论道",q.Id,tag:visit?FactTag.Visit:FactTag.None);
            if(visit)React(p,VoiceTopic.Visit,q.Name,q.Id);
            else Passing(p,$"与{q.Name}一席话，倒也开了眼界。");
            Change(p,3);
        }
        MarkFriendship(a,b);
        LearnTrade(a,b,CraftEntry.Meeting);LearnTrade(b,a,CraftEntry.Meeting);
        Reveal(a,b,"论道时认出旧卷印记");Reveal(b,a,"论道时认出旧卷印记");
        RememberMeeting(a,b);
        ShareLessonResult(a,b);ShareLessonResult(b,a);
        ShareEvidence(a,b);ShareEvidence(b,a);
        TryMeetingGift(a,b);
        if(visit)return;
        if(IsPossessed(a)||IsPossessed(b))return;
        SparAfterTalk(a,b);
        Actor elder=a.Rank>b.Rank||a.Rank==b.Rank&&a.Xp>b.Xp?a:b;
        Actor junior=elder==a?b:a;
        if((elder.Rank>junior.Rank||elder.Arts.Count>0)&&Chance(35))Apprentice(elder,junior,false);
    }
    const int PupilLimit=6;
    bool WouldCycle(Actor teacher,Actor pupil){
        for(var t=teacher;t!=null;t=Get(t.Teacher))if(t==pupil)return true;
        return false;
    }
    public bool Apprentice(Actor teacher,Actor pupil,bool arranged,bool guided=false){
        if(teacher.Encounter!=null||pupil.Encounter!=null||teacher.Child||pupil.Child||teacher==pupil||Get(teacher.Id)!=teacher||Get(pupil.Id)!=pupil||pupil.Teacher!=0||
            teacher.Moving||pupil.Moving||teacher.Site!=pupil.Site||teacher.Pupils.Count>=PupilLimit||WouldCycle(teacher,pupil))return false;
        if(!arranged){
            if(Solitary(teacher)||Solitary(pupil)||Shuns(teacher,pupil.Id)||Shuns(pupil,teacher.Id))return false;
            // Each side answers separately. A wish to learn does not always
            // imply a wish to submit to a master.
            double prior=Odds(C("accept"),teacher.Affinity(pupil.Id)*.012+(teacher.Goal==3?.8:0));
            double invitation=PersonalChance(prior,teacher,Seek);
            prior=Odds(C("accept"),pupil.Affinity(teacher.Id)*.016+(pupil.Goal==0?.6:0));
            var n=pupil.Temper;
            double consent=(n.Curiosity+n.Trust+200-2*n.Independence)/4+
                n.StatusBias*.25*Math.Clamp(teacher.Rank-pupil.Rank,-2,2);
            Span<int> axes=stackalloc int[8];DecisionAxes(pupil,axes);
            double willing=PersonalChance(prior,Method(Learn,axes[Axis(Learn)]),consent);
            if(!IsPossessed(teacher)&&!Chance(invitation)||!IsPossessed(pupil)&&!Chance(willing))return false;
        }
        teacher.Pupils.Add(pupil.Id);pupil.Teacher=teacher.Id;pupil.TeacherSince=Tick;
        CancelDate(teacher,pupil.Id);ForgetInterest(teacher,pupil.Id);ForgetInterest(pupil,teacher.Id);
        CourtEncounter(teacher,pupil,$"{teacher.Name}收{pupil.Name}为徒",5);
        foreach(var bond in new[]{Link(teacher,pupil),Link(pupil,teacher)})bond.Trust=Math.Min(100,bond.Trust+20);
        string source=guided?"经天道牵线，":"";
        FactOf(teacher,Deed.Pupil,source+"收"+pupil.Name+"为徒",pupil.Id);
        FactOf(pupil,Deed.Teacher,source+"师事"+teacher.Name,teacher.Id);
        ShowMoment(Gesture.Apprentice,pupil,teacher);
        LearnTrade(pupil,teacher,CraftEntry.Teacher);
        Change(teacher,8);Change(pupil,14);
        TurningPoint(pupil,VoiceTopic.Apprentice,teacher.Name,teacher.Id);
        TurningPoint(teacher,VoiceTopic.Pupil,pupil.Name,pupil.Id);
        if(!arranged&&!guided)TakingPupils(teacher,pupil);
        return true;
    }
    public bool BeginLesson(Actor a,Actor b,int id)=>StartLesson(a,b,id,null);
    bool StartLesson(Actor a,Actor b,int id,Actor? deciding,bool guided=true){
        if(a.Encounter!=null||b.Encounter!=null||a.Child||b.Child||a.Devil||b.Devil||a==b||b.Teacher!=a.Id||!Index.ContainsKey(a.Id)||!Index.ContainsKey(b.Id)||a.Moving||b.Moving||a.Site!=b.Site||
            a.Act is Heal or Retreat or Teach or Learn or Aid||b.Act is Heal or Retreat or Teach or Learn or Aid||
            !a.Arts.Contains(id)||!CanStudy(b,Laws[id]))return false;
        if(deciding!=null&&(IsPossessed(a)||IsPossessed(b)))return false;
        if(!guided||deciding!=null){
            if(Solitary(a)||Solitary(b)||Shuns(a,b.Id)||Shuns(b,a.Id))return false;
        }
        LeaveTalk(a);LeaveTalk(b);
        if(deciding!=a)Forced(a,Teach,guided&&deciding==null);
        if(deciding!=b)Forced(b,Learn,guided&&deciding==null);
        if(deciding!=null)LessonRivalry(a,b,id,deciding);
        a.Focus=b.Id;b.Focus=a.Id;a.Pending=b.Pending=id;
        var law=Laws[id];
        if(law.TimedStudy)StartStudy(b,law,Succession.Lesson,a.Id);
        int span=LessonLength(b,law);
        Set(a,Teach,span,"传《"+law.Name+"》于"+b.Name);
        Set(b,Learn,span,"随"+a.Name+"研习《"+law.Name+"》");
        a.Mind.Recent[0].Reason=a.Why;b.Mind.Recent[0].Reason=b.Why;
        return true;
    }
    void CompleteLesson(Actor a,bool instant=false){
        Actor? b=Get(a.Focus);
        if(b==null||b.Focus!=a.Id||a.Pending<0||b.Pending!=a.Pending||a.Site!=b.Site){Halt(a,"授业中断");return;}
        Actor teacher=a.Act==Teach?a:b,pupil=a.Act==Teach?b:a;
        var f=Laws[a.Pending];
        bool voluntary=!teacher.Mind.Guided&&!pupil.Mind.Guided;
        var course=pupil.Studying(f.Id);
        if(course!=null){
            course.NeedsTeacher=false;course.Voluntary=voluntary;
            if(instant||course.Spent>=course.Required)FinishStudy(pupil,course,instant);
            else FactOf(pupil,Deed.Learn,$"听{teacher.Name}讲完《{f.Name}》，此后自行研习",teacher.Id,f.Id);
        }else{
            Study(pupil,f,Succession.Lesson,teacher.Id);
            FactOf(pupil,Deed.Learn,$"从{teacher.Name}学成《{f.Name}》",teacher.Id,f.Id,tag:FactTag.Lesson);
        }
        if(MemberOf(pupil) is {WildCourt:true} school&&MemberOf(teacher)==school)Attach(pupil,4);
        bool learned=pupil.Arts.Contains(f.Id);
        FactOf(teacher,Deed.Pass,learned?$"授《{f.Name}》于{pupil.Name}，亲见其学成":
            $"向{pupil.Name}讲完《{f.Name}》，留待对方自行研习",pupil.Id,f.Id,true,tag:learned?FactTag.Lesson:FactTag.LessonEnded);
        Reward(teacher,Teach);Reward(pupil,Learn);
        if(!Repay(teacher,pupil,"传授《"+f.Name+"》",3))Owe(pupil,teacher,Grace.Lesson,f.Id);
        if(course==null)TurningPoint(pupil,VoiceTopic.Lesson,f.Name,teacher.Id);
        if(learned)TurningPoint(teacher,VoiceTopic.Taught,pupil.Name,pupil.Id);
        else React(teacher,"《"+f.Name+"》已讲给"+pupil.Name+"，往后要靠自己用功了。");
        if(voluntary)LessonLearned(teacher,pupil,f);
        if(course==null)SettleLesson(pupil,f);
        Reveal(teacher,pupil,"受业时见到旧卷题记",f.Id);
        if(teacher.Concern.Contains("未传"))teacher.Concern="";
        Halt(teacher,"授业已毕");Halt(pupil,learned?"学有所成":"面授已毕，自行研习《"+f.Name+"》");
        if(learned)ShowMoment(Gesture.Learned,pupil,teacher);
    }
    void SettleLesson(Actor pupil,Law f){
        if(pupil.Ties?.Cases is {} cases)foreach(var d in cases)
            if(d.Master==0&&d.Art==f.Id&&d.Active&&!d.Travelling&&d.Cause is Offense.Favored or Offense.Preempted)
                Close(pupil,d,Response.Forgiven,"如今已学成此法，不再计较先后");
    }
    public bool Awaken(Actor a,bool prompted){
        if(a.Child||!InsightRealm(a.Rank)||Get(a.Id)!=a)return false;
        var land=Sites[a.Site];int k=a.Trips>=3&&Chance(55)?1:a.Links.Count>=3&&a.History.Any(e=>e.Type==Deed.Meet)&&Chance(50)?3:a.History.Any(e=>e.Type==Deed.Injured)?2:0;
        string motive=k switch{1=>"游历山河",2=>"历险养伤",3=>"与友论道",_=>"凝神体悟"};
        string[] core=k switch{
           1=>["凌波","御风","流云","逐影","蹑空","行远"],2=>["护脉","守元","避尘","照身","归心","回澜"],
           3=>["同心","和弦","问道","知音","闻笙","清言"],_=>["凝真","洗髓","澄明","归元","抱朴","观心"]};
        string[] endings=["篇","诀","法","经","录","真解"];
        var f=new Law{Id=Laws.Count,Site=a.Site,Author=a.Id,Kind=k,Born=Tick,Down=1,Power=1,InitialPower=1,Origin=motive,CopiesWritten=0};
        if(!ComposeFixedArt(a,f))return false;
        f.Name=land.Name[..2]+core[Pick(core.Length)]+endings[(int)((a.Type+f.Id)%endings.Length)];
        if(Laws.Any(g=>g.Name==f.Name))f.Name=a.Name+f.Name;
        Laws.Add(f);Study(a,f,Succession.Founder);if(!prompted)Natural++;
        Change(a,14);
        FactOf(a,Deed.Create,(prompted?"受天道启发，":"")+motive+"，于"+Place(a.Site)+"悟出"+f.Category+"《"+f.Name+"》",art:f.Id,major:true);
        TurningPoint(a,VoiceTopic.Created,f.Name);
        if(!prompted)NewInsight(a,f);
        return true;
    }
    public void Die(Actor a,string reason,Actor? killer=null,Campaign? war=null){
        if(Get(a.Id)!=a)return;
        ushort lastDress=OutfitOf(a).Remember(a.AppearanceShare(Tick)>=.70);
        ReleaseRuins(a);
        if(Greeting?.Other==a.Id){Greeting.Road=null;CancelGreeting();}
        EndCourtships(a);
        if(a.GiftFlight!=null)ReturnGiftBoat(a);
        TransferArrayDebt(a);
        if(Mountains!=null)LeaveWilds(a);
        LeaveMountainLife(a);
        if(IsPossessed(a))EndPossessionOnDeath(a);
        ForgetOpening(a);
        if(a.Party!=null)LeaveOuting(a,a.Party.Kind==OutingKind.Mountain?a.Name+"身亡，同行中断":null);
        LeaveTalk(a);
        if(a.Encounter is {} interrupted)InterruptDuel(interrupted,a);
        if(Wild){RealmDeath(a);FieldDeath(a);}
        var priorCourt=MemberOf(a);
        bool chief=priorCourt?.Leader==a.Id;
        if(killer==a||a.Moving||killer!=null&&(!HasKit(killer)||killer.Moving||killer.Site!=a.Site))killer=null;
        var bereaved=killer==null?null:Bereaved(a,killer);
        var witnesses=killer==null?null:FindWitnesses(a,killer,bereaved!);
        RecordPassing(a,reason,priorCourt,chief,killer,war);
        if(priorCourt!=null&&killer!=null&&killer!=a&&HasKit(killer)&&!a.Moving&&!killer.Moving&&killer.Site==a.Site&&
                MemberOf(killer)==priorCourt&&priorCourt.Direct.ContainsKey(killer.Id))
            DismissDirect(priorCourt,killer,"残害同门");
        // The last member's death closes the war during succession. Credit a
        // real killer's haul before the final roll is sealed, exactly once.
        bool lastSpoils=war!=null&&killer!=null&&priorCourt is {Roster.Count:1}&&
            (priorCourt.Id==war.Attacker||priorCourt.Id==war.Defender);
        if(lastSpoils)LeaveEstate(a,killer,priorCourt,war);
        HandOverSect(a);
        ReleaseAppeal(a);
        if(a.Plan is {} mail)BreakPromise(mail,a,a.Name+"已辞世");
        if(a.Act is Teach or Learn&&Get(a.Focus) is Actor other&&other.Focus==a.Id){
            Defer(other,other.Act,Inhibit.Gone);Halt(other,"授业中断");
        }
        string where=a.Passenger?"随"+Who(a.Guardian)+"同行途中":a.Act==Lodge?"返回"+Lodging(a)+"途中":a.WalkingOut?Place(a.Site)+"附近山野":a.Act==Work.Arrive?"初赴"+Place(a.Site)+"途中":a.Moving?$"{Place(a.Site)}赴{Place(a.Target)}途中（{Progress(a):0%}）":Place(a.Site);
        if(a.CrossingId!=0)Resolve(a,"途中身故");
        FactOf(a,Deed.Die,$"{reason}，卒于{where}，年{CN(a.Age(Tick))}",killer?.Id??0,personal:true);
        var grave=new Dead(a.Id,a.Name,a.Rank,a.Age(Tick),a.Site,a.Teacher,Tick,Stage(a),a.Path){
            LastDress=lastDress,BorrowedBody=a.BodyIdentity==a.Id?0:a.BodyIdentity,
            Pupils=a.Pupils.Count>0?a.Pupils.ToArray():null,TeacherSince=a.TeacherSince,
            FormerNames=a.Star?a.PastNames():null,
            FaceKept=a.FaceKept,Killer=killer?.Id??0,Witnesses=witnesses,Circle=witnesses==null?null:bereaved
        };
        Past.Add(a.Id,grave);
        LeaveDesk(a);windows[a.Id%Month].Remove(a);
        if(!lastSpoils)LeaveEstate(a,killer,priorCourt,war);
        if(a.Star)Books.Add(new Book(a.Id,Biographer.Write(a)));
        foreach(int n in a.Arts)LoseLaw(a,Laws[n],where);
        if(a.SealedArts!=null)foreach(int n in a.SealedArts)LoseLaw(a,Laws[n],where);
        foreach(int id in a.Pupils)if(Get(id) is Actor p)Mourn(p,a);
        EndMoment(a);
        People.Remove(a);Index.Remove(a.Id);Local[a.Site].Remove(a);
        // Omit kin here: FamilyLoss records their own, more specific account.
        int mate=a.Family?.Mate??0;
        FamilyLoss(a);
        if(Get(a.Teacher) is {} master&&master!=killer&&master.Id!=mate&&!ImmediateKin(master,a.Id)){
            FactOf(master,Deed.Grief,"闻弟子"+a.Name+"辞世",a.Id,personal:true);
            TurningPoint(master,VoiceTopic.LostPupil,a.Name);
        }
        foreach(int id in a.Links.Keys)if(Get(id) is Actor q){
            if(q.Friend==a.Id){
                q.Friend=0;if(!ImmediateKin(q,a.Id)&&q.Teacher!=a.Id)Change(q,-9);
            }
            if(q==killer||!CloseBond(q,a))continue;
            FactOf(q,Deed.Grief,"闻挚友"+a.Name+"辞世",a.Id,personal:true);
            TurningPoint(q,VoiceTopic.LostFriend,a.Name);
        }
        ReportKilling(grave);
        // Release even when a view or a finished encounter still holds the actor.
        a.History.Clear();a.History.TrimExcess();a.Recalled=null;
        a.LifeMarks.Clear();a.LifeMarks.TrimExcess();a.LifePeers=null;
    }
}

public static class Biographer
{
    static string? Section(Deed d)=>d switch{
        Deed.Duel=>"交锋",Deed.Evidence=>"闻讣",Deed.Inherit=>"家事",
        Deed.Craft or Deed.Market=>"百工",Deed.Loot or Deed.Equipment=>"器物",
        Deed.Marriage or Deed.Child or Deed.Bereaved=>"家事",Deed.ComingOfAge=>"自立",
        Deed.Grudge or Deed.Redress or Deed.Peace=>"恩怨",Deed.Testament or Deed.Answer=>"遗愿",Deed.Cross=>"渡界",Deed.Teacher=>"从师",Deed.Create=>"悟道",Deed.Pass or Deed.Pupil=>"授业",
        Deed.Purchase or Deed.Win or Deed.Gift=>"进境",Deed.Repaid=>"报恩",Deed.Reunion=>"归门",Deed.Expedition=>"探遗",Deed.FoundSect or Deed.Succession or Deed.Membership=>"宗门",Deed.Treasure=>"得宝",Deed.Boat=>"得舟",Deed.Discipline=>"择道",Deed.Wolf=>"灵契",Deed.Sword=>"得剑",Deed.Obsession or Deed.Malice or Deed.Devil or Deed.Relapse or Deed.Lucid or Deed.Clean=>"心劫",Deed.Relic=>"承遗",Deed.Move=>"迁居",_=>null};
    public static string Write(Actor a){
        // Append order resolves same-tick names. Crossing IDs belong to departure,
        // even if the crossing ended after another event in the same month.
        var list=a.History.DistinctBy(f=>f.Id).OrderBy(f=>f.Tick).ToList();
        var lines=new List<(string title,StringBuilder text)>{("入世",new())};
        int last=-1,journ=0;var chapters=new HashSet<string>{"入世"};
        foreach(var e in list){
            if(e.Tick<a.Start||e.Other==a.Id)continue;
            if(!LifeMilestones.Includes(e)&&!(e.Type is Deed.Roam or Deed.Reach&&++journ<=2))continue;
            string? title=e.Type switch{
                Deed.Spar or Deed.Contest when e.Tag==FactTag.MeetOutcome=>"大会",
                Deed.Meet=>e.Tag==FactTag.MissedDate?"失约":"重逢",Deed.Recover=>"康复",_=>Section(e.Type)
            };
            if(list.Count>5&&title!=null&&chapters.Add(title)&&lines.Count<6){lines.Add((title,new()));last=-1;}
            var year=1+(int)(e.Tick/World.Year);
            string when=year==last?"同年":year==last+1&&last>0?"次年":"太初"+(year==1?"元":CN(year))+"年";
            var text=lines[^1].text;
            if(e.Type is Deed.Start or Deed.Birth)text.Append(a.LifeMarks.Count==0?a.Name:a.LifeMarks[0].Name).Append("，");
            text.Append(when).Append('，').Append(e.Text).Append('。');
            last=year;if(e.Type==Deed.Die)break;
        }
        return string.Join("\n\n",lines.Select((g,i)=>(lines.Count==1?"":CN(i+1)+"、"+g.title+"\n")+g.text));
    }
}
