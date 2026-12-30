using System.Text.Json.Serialization;
using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public enum NoticeKind : byte { Wish, Warning, Pledge, Release, Admission, Witness }
public sealed record Notice(NoticeKind Kind,int From,int To,int Target,Offense Cause,int Art,int Site,long Origin,long Due,long Serial,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] int Victim=0);

public sealed partial class World {
    // Heap order is transient. Save the immutable letters in delivery order.
    readonly PriorityQueue<Notice,(long,long)> notices=new();
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Notice[]? Letters {
        get=>notices.Count==0?null:notices.UnorderedItems.OrderBy(x=>x.Priority).Select(x=>x.Element).ToArray();
        set{
            notices.Clear();
            if(value!=null)foreach(var n in value){
                if(n==null)throw new InvalidDataException("空白传讯");
                notices.Enqueue(n,(n.Due,n.Serial));
            }
        }
    }
    bool KnownId(int id)=>id>0&&(Index.ContainsKey(id)||Past.ContainsKey(id));
    bool ValidCause(Offense kind,int art,int site,long origin)=>Enum.IsDefined(kind)&&ValidSite(site)&&origin>=0&&origin<=Tick&&
        (kind.HasLaw()?art>=0&&art<Laws.Count:art==-1);
    internal void ValidateNotices(){
        var ids=new HashSet<long>();
        foreach(var item in notices.UnorderedItems){
            var n=item.Element;
            if(!Enum.IsDefined(n.Kind)||n.Due<=Tick||!KnownId(n.From)||!KnownId(n.To)||!KnownId(n.Target)||
                n.To==n.From||n.To==n.Target||
                (n.Kind==NoticeKind.Admission?n.Target!=n.From||n.Cause is not (Offense.Absence or Offense.Abandoned or Offense.Forsaken):
                    n.Target==n.From||n.Kind!=NoticeKind.Release&&n.Cause.Weight()<3)||n.Serial<=0||n.Serial>Serial||!ids.Add(n.Serial)||
                !ValidCause(n.Cause,n.Art,n.Site,n.Origin))throw new InvalidDataException("遗愿或示警传讯异常");
        }
    }
    void ValidateLedger(Actor a){
        if(a.Act==Revenge&&a.Moving&&(a.Ties?.Cases?.Count(d=>d!=null&&d.Travelling)!=1||
            !a.Ties.Cases.Any(d=>d!=null&&d.Travelling&&d.Site==a.Focus)))throw new InvalidDataException("追索行程异常");
        if(a.Ties is not {} t)return;
        if(t.Cases?.Any(d=>d==null)==true||t.Cases?.Count(d=>d.Cause!=Offense.Blood)>6||t.Secrets?.Count>3||t.Told?.Count>6||
            t.Told?.Any(id=>!a.Pupils.Contains(id))==true||t.ResolveUntil<0)
            throw new InvalidDataException("恩怨记录异常");
        if(t.Cases!=null)foreach(var d in t.Cases){
            if(d==null||d.Refusals>15||d.Travelling&&(!d.Active||a.Act!=Revenge||!a.Moving)||!KnownId(d.Target)||d.Target==a.Id||!Enum.IsDefined(d.State)||d.Master!=0&&d.Master!=a.Teacher||
                d.Next<0||d.Origin>d.Known||d.Known>Tick||d.Attempts is <0 or >1||d.Support!=0&&!KnownId(d.Support)||
                !ValidCause(d.Cause,d.Art,d.Site,d.Origin)||d.Closed>Tick||(d.Active?d.Closed!=0:d.Closed<d.Known))
                throw new InvalidDataException("旧事与当事人不符");
            if(d.Reactions is not {} reactions)continue;
            var seen=new HashSet<int>();
            long last=d.Known;
            foreach(var r in reactions){
                if(!d.PersonalFeud||r==null||!seen.Add(r.Friend)||r.Friend==a.Id||r.Friend==d.Target||!KnownId(r.Friend)||
                    r.Type<0||r.Type>=Types.Length||r.Tick<last||r.Tick>(d.Active?Tick:d.Closed)||
                    r.NatureWeight is <0 or >100||!double.IsFinite(r.Forbearance)||r.Forbearance is <0 or >100||
                    r.BeforeLike is <1 or >100||r.AfterLike is <-100 or >100||
                    r.BeforeTrust is <-100 or >100||r.AfterTrust is <-100 or >100)
                    throw new InvalidDataException("挚友与仇人的关系记录异常");
                last=r.Tick;
            }
        }
        if(t.Secrets!=null)foreach(var s in t.Secrets)
            if(s==null||s.Peer==a.Id||!KnownId(s.Peer)||!Enum.IsDefined(s.Terms)||!ValidSite(s.Site)||
                (!a.Arts.Contains(s.Art)&&a.SealedArts?.Contains(s.Art)!=true&&a.Studying(s.Art)?.Kind!=Succession.Ruin)||s.Tick>Tick||s.Tick<0)throw new InvalidDataException("藏卷记录异常");
    }
    void Dispatch(Actor a,Actor b,Dispute d,NoticeKind kind,long earliest=0,int victim=0){
        long due=Tick+(I("messageWait")+(Area[a.Site]==Area[b.Site]?0:1))*Month+LetterLag(a,b,Tick);
        due=Math.Max(earliest,due);
        var n=new Notice(kind,a.Id,b.Id,d.Target,d.Cause,d.Art,d.Site,d.Origin,due,++Serial,d.Proof?.Victim??victim);
        notices.Enqueue(n,(due,n.Serial));
    }
    void DeliverNotices(){
        while(notices.TryPeek(out var n,out _)&&n.Due<=Tick){
            notices.Dequeue();
            if(Get(n.To) is not {} recipient||recipient.End<=Tick)continue;
            // Address and range were checked at dispatch. A sealed last letter may outlive the writer.
            var d=new Dispute{Target=n.Target,Cause=n.Cause,Art=n.Art,Origin=n.Origin,Site=n.Site,Known=Tick};
            if(n.Kind==NoticeKind.Witness){
                if(MatchesDeath(n.Victim,n.From,n.Target,n.Origin,n.Site))
                    HearKilling(recipient,Past[n.Victim],n.From,EvidenceRoute.Letter);
                continue;
            }
            if(n.Kind==NoticeKind.Admission){
                if(Get(n.From) is {} writer)HearAdmission(recipient,writer,d);
            }
            else if(n.Kind==NoticeKind.Wish)HearWish(recipient,n.From,d,"收到遗书");
            else if(n.Kind==NoticeKind.Release)Withdraw(recipient,n.From,d);
            else if(n.Kind==NoticeKind.Warning)HearWarning(recipient,n.From,d,n.Victim);
            else if(PendingSupport(recipient,d,n.Victim) is {} open){
                open.Support=n.From;
                string matter=d.Cause==Offense.Blood?Who(n.Victim)+"遇害":Who(d.Target)+d.Title;
                FactOf(recipient,Deed.Counsel,Who(n.From)+"回讯，答应为"+matter+"一事联名追问",n.From,d.Art,personal:true);
            }
        }
    }
    static Dispute? PendingSupport(Actor a,Dispute d,int victim)=>a.Ties?.Cases?.FirstOrDefault(x=>
        x.Active&&x.Asked&&x.Cause==d.Cause&&(x.Proof?.Victim??0)==victim&&x.Target==d.Target&&x.Origin==d.Origin&&x.Art==d.Art&&x.Support==0);
    string SeekWitness(Actor a,Dispute d){
        if(d.Asked||d.Master!=0||d.Severity<3)return "";
        Span<int> contacts=stackalloc int[12];int n=Contacts(a,contacts);
        for(int i=0;i<n;i++){
            if(contacts[i]==d.Target||Get(contacts[i]) is not {} b||b==a||Shuns(a,b.Id)||
                !CanMessage(a,b.Site)||b.Moving||b.End<=Tick)continue;
            d.Asked=true;
            if(InConversation(a,b))HearWarning(b,a.Id,d,d.Proof?.Victim??0);
            else Dispatch(a,b,d,NoticeKind.Warning);
            return (InConversation(a,b)?"，当面":"，传讯")+"提醒"+b.Name+"并求助";
        }
        return "";
    }
    void HearWarning(Actor listener,int from,Dispute d,int victim=0){
        // Second-hand news may cause caution, never a revenge case or another warning.
        if(!KnownId(d.Target)||!listener.KnowsPerson(from))return;
        bool trusts=listener.Affinity(from)>=35||listener.Teacher==from||listener.Pupils.Contains(from);
        var n=listener.Temper;
        bool help=trusts&&!Shuns(listener,from)&&Owed(listener,d.Target)==null&&!listener.Devil&&
            listener.Mind.Bias[(int)Aid]!=2&&listener.Act is not (Heal or Retreat)&&
            Chance(PersonalChance(Math.Clamp(48+listener.Affinity(from)*.25,5,97),
                50,(2*n.Loyalty+n.Courage+n.Trust)/4));
        HearOf(listener,d.Target,from,ReportKind.Warning,trusts?Tick+MemorySpan:0);
        var report=d.Cause==Offense.Blood?"听"+Who(from)+"指认"+Who(d.Target)+"杀害"+Who(victim):"听"+Who(from)+"诉"+Who(d.Target)+d.Title;
        FactOf(listener,Deed.Counsel,report+(help?"，答应联名追问":"，存疑未应"),from,d.Art,personal:true,also:d.Target);
        if(!help||Get(from) is not {} sender||PendingSupport(sender,d,victim) is not {} open)return;
        if(InConversation(listener,sender))open.Support=listener.Id;
        else if(CanMessage(listener,sender.Site))Dispatch(listener,sender,d,NoticeKind.Pledge,victim:victim);
    }
    void Withdraw(Actor p,int master,Dispute source){
        if(p.Ties?.Cases is not {} matters)return;
        foreach(var d in matters)
            if(d.Master==master&&d.Target==source.Target&&d.Origin==source.Origin&&d.Active&&!d.Travelling)
                Close(p,d,Response.Ended,"师父传来口信，旧怨已解");
    }
    void RecallWord(Actor master,Dispute d){
        if(master.Ties?.Told is not {} sent)return;
        foreach(int id in sent){
            if(Get(id) is not {} p||!CanMessage(master,p.Site))continue;
            if(InConversation(master,p))Withdraw(p,master.Id,d);
            // A correction must follow, never race, an earlier undelivered wish.
            if(p.Ties?.Cases?.Any(x=>x.Master==master.Id&&!x.Active)==true)continue;
            long earliest=0;
            foreach(var item in notices.UnorderedItems){
                var n=item.Element;
                if(n.Kind==NoticeKind.Wish&&n.From==master.Id&&n.To==id)earliest=n.Due+1;
            }
            Dispatch(master,p,d,NoticeKind.Release,earliest);
        }
    }
    static bool HasWord(Actor teacher,Actor p)=>teacher.Ties?.Told?.Contains(p.Id)==true;
    void LeaveWord(Actor teacher,Actor? visiting=null){
        if(teacher.Ties?.Cases is not {} cases||teacher.Devil||teacher.Moving||!Dying(teacher))return;
        Dispute? d=null;
        foreach(var x in cases)if(x.Master==0&&x.Severity>=3&&x.Cause!=Offense.Blood&&
            (x.Active||x.State==Response.Severed)&&!teacher.KnowsDeath(x.Target)&&(d==null||x.Severity>d.Severity))d=x;
        if(d==null)return;
        foreach(int id in teacher.Pupils){
            if(!teacher.KnowsPerson(id)||id==d.Target||Get(id) is not {} pupil||visiting!=null&&pupil!=visiting||HasWord(teacher,pupil)||
                pupil.End<=Tick||Shuns(teacher,id))continue;
            bool face=InConversation(pupil,teacher)&&pupil.Act is not (Retreat or Heal);
            if(!face&&(!CanMessage(teacher,pupil.Site)||teacher.Mind.Bias[(int)Summon]==2))continue;
            (teacher.Ties.Told??=new(6)).Add(id);
            FactOf(teacher,Deed.Testament,(face?"当面嘱托":"寄书嘱托")+pupil.Name+"，盼追问"+Who(d.Target)+d.Title+(d.Art>=0?"《"+Laws[d.Art].Name+"》":"（"+Place(d.Site)+"）")+"之事",id,d.Art,personal:true);
            if(face){
                ShowMoment(Gesture.Farewell,teacher,pupil);
                HearWish(pupil,teacher.Id,new(){Target=d.Target,Origin=d.Origin,Site=d.Site,Cause=d.Cause,Art=d.Art,Known=Tick},"当面受嘱");
            }
            else Dispatch(teacher,pupil,d,NoticeKind.Wish);
        }
    }
    void HearWish(Actor pupil,int master,Dispute d,string mode){
        if(pupil.Teacher!=master||pupil.Id==d.Target||pupil.Ties?.Cases?.Any(x=>x.Master==master)==true)return;
        HearOf(pupil,d.Target,master,ReportKind.LastWish);
        d.Master=master;
        if(!AddCase(pupil,d))return;
        FactOf(pupil,Deed.Testament,mode+"，师父"+Who(master)+"盼我追问"+Who(d.Target)+d.Title+(d.Art>=0?"《"+Laws[d.Art].Name+"》":"（"+Place(d.Site)+"）")+"之事",master,d.Art,personal:true,also:d.Target);
        if(pupil.KnowsDeath(d.Target)){Close(pupil,d,Response.Ended,"对方已逝，遗愿了结");return;}
        if(Get(d.Target)==null)return;
        DecideWish(pupil,d,false);
    }
    void DecideWish(Actor p,Dispute d,bool again){
        var other=Get(d.Target)!;
        bool own=false,against=false;
        foreach(var x in p.Ties!.Cases!)if(x.Master==0&&(x.Active||x.State==Response.Severed)){
            if(x.Target==d.Target)own=true;
            if(x.Target==d.Master)against=true;
        }
        bool stronger=CanJudgeRank(p,other)&&p.Rank<other.Rank;
        bool danger=stronger||p.Left(Tick)<=3||p.Act is Heal or Retreat||p.Devil;
        var favor=Owed(p,d.Target);
        var n=p.Temper;
        double commitment=PersonalChance(50,50,(2*n.Loyalty+n.Honesty+100-n.Independence)/4)-50;
        double loyalty=18+commitment+p.Affinity(d.Master)*.36+Gratitude(p,d.Master)+
            (own?40:0)-(against?50:0);
        double doubt=p.Affinity(d.Target)*.4+2*Gratitude(p,d.Target)+(favor?.Kind==Grace.Rescue?30:0)+(danger?15:0);
        double resolve=loyalty-doubt+Pick(25)-12;
        string why=against?"与师父亦有芥蒂":favor!=null?"对方有"+favor.Title:own?"我亦曾受其害":
            danger?"眼下力有不逮":Owed(p,d.Master)!=null?"师恩深重":resolve>=23?"愿替师父问个明白":"不愿承接旧怨";
        if(resolve< -8||p.Mind.Bias[(int)Revenge]==2&&p.Mind.Bias[(int)Reconcile]==2){
            d.State=Response.Declined;d.Closed=Tick;
        }else if(resolve<23||p.Mind.Bias[(int)Revenge]==2||again&&danger){
            d.State=p.Mind.Bias[(int)Reconcile]==2?Response.Declined:Response.Mediate;
            if(!d.Active)d.Closed=Tick;
        }else if(!again&&danger){
            d.State=Response.Deferred;d.Next=Tick+Year;p.Ties.ResolveUntil=d.Next;
            if(stronger)Shape(p,Experience.Contest,"忍让","对方境界更高，暂缓"+Who(d.Master)+"所嘱",other:d.Master);
        }else d.State=Response.Pledged;
        string answer=(again?"再思":"听罢")+Who(d.Master)+"所嘱，"+why+"，"+d.Status;
        FactOf(p,Deed.Answer,answer+" · "+other.Name,other.Id,d.Art,personal:true);
        React(p,answer+"。");
    }
}
