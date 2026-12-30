using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

// The victim is the case identity even when the killer, tick and site coincide.
public enum LostBond : byte { Master=1, Pupil, Mate, Father, Mother, Son, Daughter, Friend }
public enum EvidenceRoute : byte { Seen=1, Told, Letter }
public readonly record struct Mourner(int Person,LostBond Role);
public sealed record BloodProof(int Victim,LostBond Role,int Source,EvidenceRoute Route) {
    [JsonIgnore] public string Relation=>Role switch{
        LostBond.Master=>"师父",LostBond.Pupil=>"弟子",LostBond.Mate=>"道侣",LostBond.Father=>"父亲",
        LostBond.Mother=>"母亲",LostBond.Son=>"儿子",LostBond.Daughter=>"女儿",_=>"挚友"
    };
    [JsonIgnore] public string Title=>Role switch{
        LostBond.Master=>"杀师之仇",LostBond.Pupil=>"杀徒之仇",LostBond.Mate=>"道侣之仇",
        LostBond.Father=>"杀父之仇",LostBond.Mother=>"杀母之仇",LostBond.Son=>"丧子之仇",
        LostBond.Daughter=>"丧女之仇",_=>"挚友之仇"
    };
}
public sealed partial class Actor {
    public int Testimony; // Teacher's source only. All decisions use the proof on the individual case.
    [JsonIgnore] internal List<int>? Unidentified;
}

public sealed partial class World {
    // Freeze the actual ties before loss, succession or the first testimony can change them.
    Mourner[] Bereaved(Actor victim,Actor? killer){
        var ties=new Dictionary<int,LostBond>();
        void Add(int id,LostBond role){
            if(id!=killer?.Id&&id!=victim.Id&&Get(id) is {} p&&p.End>Tick)ties.TryAdd(id,role);
        }
        foreach(int id in victim.Pupils)if(Get(id)?.Teacher==victim.Id)Add(id,LostBond.Master);
        if(victim.Family is {} k){
            Add(k.Mate,LostBond.Mate);
            var child=Woman(victim.Id)?LostBond.Daughter:LostBond.Son;
            Add(k.Father,child);Add(k.Mother,child);
            foreach(int id in k.Children)Add(id,Woman(victim.Id)?LostBond.Mother:LostBond.Father);
        }
        Add(victim.Teacher,LostBond.Pupil);
        foreach(int id in victim.Links.Keys)
            if(Get(id) is {} q&&CloseBond(q,victim))Add(id,LostBond.Friend);
        return ties.OrderBy(x=>x.Key).Select(x=>new Mourner(x.Key,x.Value)).ToArray();
    }
    int[]? FindWitnesses(Actor victim,Actor killer,Mourner[] ties){
        if(ties.Length==0)return null;
        var ids=new HashSet<int>();
        bool Present(Actor p){
            if(p==victim||p==killer||p.End<=Tick||p.Moving||p.InRealm||p.Devil||
               p.Act is Heal or Retreat||p.SevereWound)return false;
            bool watching=p.Child?p.Age(Tick)>=I("tutorAge"):
                Free(p)&&p.Act is Rest or Meditate or Talk||
                p.Encounter is {Unit:{Out:false},Live:not null};
            if(!watching)return false;
            if(!Wild)return p.Site==victim.Site;
            return Area[p.Site]==Area[victim.Site]&&SeesRobbery(p,victim)&&SeesRobbery(p,killer);
        }
        // Presence is independent of trust. Later meetings can make a real eyewitness credible.
        foreach(var tie in ties){
            if(Get(tie.Person) is not {} p)continue;
            if(Present(p)){ids.Add(p.Id);continue;}
            foreach(int contact in p.Links.Keys)
                if(p.KnowsPerson(contact)&&Get(contact) is {} w&&!w.Child&&Present(w))ids.Add(contact);
        }
        return ids.Count==0?null:ids.Order().ToArray();
    }
    bool Trusted(Actor p,int id)=>p.KnowsPerson(id)&&!Shuns(p,id)&&(ImmediateKin(p,id)||p.Teacher==id||p.Pupils.Contains(id)||
        p.Affinity(id)>=I("fateTrust")||p.Links.GetValueOrDefault(id)?.Trust>=I("fateTrust"));
    void ReportKilling(Dead dead){
        if(dead.Witnesses==null)return;
        foreach(int id in dead.Witnesses){
            if(!Eligible(dead,id)&&Get(id) is {} witness)
                FactOf(witness,Deed.Counsel,"在"+Place(dead.Site)+"亲见"+Who(dead.Killer)+"击杀"+dead.Name,dead.Killer,personal:true);
        }
        foreach(var tie in dead.Circle!){
            if(Get(tie.Person) is not {} p)continue;
            if(dead.Witnesses.Contains(p.Id)){
                HearKilling(p,dead,p.Id,EvidenceRoute.Seen);continue;
            }
            (p.Unidentified??=new()).Add(dead.Id);
            foreach(int id in dead.Witnesses){
                if(Get(id) is not {} witness||witness.Child||!Trusted(p,id)||!CanMessage(witness,p.Site))continue;
                Dispatch(witness,p,new(){Target=dead.Killer,Site=dead.Site,Origin=dead.Tick,Cause=Offense.Blood},
                    NoticeKind.Witness,victim:dead.Id);
                FactOf(witness,Deed.Counsel,"将"+dead.Name+"遇害时的所见传讯告知"+p.Name,p.Id,personal:true);
                break;
            }
        }
    }
    void ShareEvidence(Actor p,Actor witness){
        if(p.Unidentified==null||!InConversation(p,witness)||witness.Child||
            Get(witness.Id)!=witness||witness.End<=Tick||!Trusted(p,witness.Id))return;
        for(int i=p.Unidentified.Count-1;i>=0;i--){
            var dead=Past[p.Unidentified![i]];
            if(dead.Witnesses!.Contains(witness.Id))HearKilling(p,dead,witness.Id,EvidenceRoute.Told);
        }
    }
    static bool Eligible(Dead d,int who)=>d.Circle?.Any(x=>x.Person==who)==true;
    bool MatchesDeath(int victim,int source,int target,long origin,int site)=>
        Past.TryGetValue(victim,out var dead)&&dead.Killer==target&&dead.Tick==origin&&dead.Site==site&&
        dead.Witnesses?.Contains(source)==true;
    void HearKilling(Actor p,Dead dead,int source,EvidenceRoute route){
        if(p.Id==dead.Killer||p.End<=Tick||!Eligible(dead,p.Id)||dead.Witnesses?.Contains(source)!=true||
            (route==EvidenceRoute.Seen)!=(p.Id==source)||source!=p.Id&&!Trusted(p,source)||
            p.Ties?.Cases?.Any(d=>d.Proof?.Victim==dead.Id)==true)return;
        LearnDeath(p,dead,source,route==EvidenceRoute.Seen?"亲见":route==EvidenceRoute.Letter?"传讯告知":"当面告知");
        var role=dead.Circle!.First(x=>x.Person==p.Id).Role;
        var proof=new BloodProof(dead.Id,role,source,route);
        if(route!=EvidenceRoute.Seen)HearOf(p,dead.Killer,source,ReportKind.Witness);
        var killer=Get(dead.Killer);
        var grievance=new Dispute{Target=dead.Killer,Cause=Offense.Blood,Site=dead.Site,Origin=dead.Tick,Known=Tick,Proof=proof};
        if(p.KnowsDeath(dead.Killer)){grievance.State=Response.Ended;grievance.Closed=Tick;}
        AddCase(p,grievance);
        p.Unidentified?.Remove(dead.Id);
        if(p.Unidentified?.Count==0)p.Unidentified=null;
        if(role==LostBond.Master)p.Testimony=source;
        string how=route==EvidenceRoute.Seen?"亲见":Who(source)+(route==EvidenceRoute.Told?"当面":"传讯")+"以亲见之事相告，得知";
        string news=how+proof.Relation+dead.Name+"在"+Place(dead.Site)+"被"+Who(dead.Killer)+"击杀";
        FactOf(p,Deed.Evidence,news+(p.KnowsDeath(dead.Killer)?"，仇家亦已身故":""),dead.Killer,personal:true,also:dead.Id);
        if(killer==null)return;
        if(p.Links.TryGetValue(killer.Id,out var existing))BreakTrust(existing);
        if(role==LostBond.Master)TurningPoint(p,VoiceTopic.Blood,killer.Name);
        else React(p,BloodThought(p,grievance),ThoughtKind.TurningPoint);
    }
    string BloodThought(Actor p,Dispute d){
        string loss=d.Proof!.Relation+Who(d.Proof.Victim),name=Who(d.Target);
        bool peace=Disposition(p,Reconcile)>Disposition(p,Revenge);
        if(Owed(p,d.Target)!=null)return name+"于我有恩，可"+loss+"也确实死在此人手里。";
        if(d.Proof.Route!=EvidenceRoute.Seen){
            string witness=Who(d.Proof.Source);
            return peace?witness+"既然亲眼看见了，我该如何面对"+name+"？":
                witness+"亲见"+name+"下手。"+loss+"的事，我要问个明白。";
        }
        return peace?loss+"死在"+name+"手里。再添一条性命，就能了却遗憾么？":
            "我记住了，夺去"+loss+"性命的是"+name+"。";
    }
    public string EvidenceSource(BloodProof proof)=>proof.Route switch{
        EvidenceRoute.Seen=>"亲见",EvidenceRoute.Told=>Who(proof.Source)+"面告",_=>Who(proof.Source)+"来信"
    };
    public string FeudDetail(Actor p,Dispute d)=>d.Proof is {} proof?
        proof.Relation+Who(proof.Victim)+" · "+EvidenceSource(proof):"";
    public string ForgiveBlood(Actor p,Dispute d){
        if(!IsPossessed(p)||Get(p.Id)!=p||p.Child)return "须附身在世的成年修士";
        if(ControlBlock()!=""||d.Travelling||InCampaign(p))return "请先结束手头的事";
        if(d.Proof==null||!d.Active||p.Ties?.Cases?.Contains(d)!=true)return "此事已经了结或并非本人旧怨";
        Close(p,d,Response.Forgiven,"放下此仇，不再追索");
        return "";
    }
    bool ValidMourner(Dead dead,Mourner m){
        int id=m.Person;
        if(!KnownId(id)||id==dead.Killer||id==dead.Id||Past.TryGetValue(id,out var gone)&&gone.Tick<dead.Tick)return false;
        var kin=Families.GetValueOrDefault(id);
        int master=Get(id)?.Teacher??Past[id].Master;
        return m.Role switch{
            LostBond.Master=>master==dead.Id,LostBond.Pupil=>dead.Master==id,
            LostBond.Mate=>kin?.Mate==dead.Id,LostBond.Father=>kin?.Father==dead.Id,LostBond.Mother=>kin?.Mother==dead.Id,
            LostBond.Son or LostBond.Daughter=>Families.TryGetValue(dead.Id,out var k)&&(k.Father==id||k.Mother==id)&&
                Woman(dead.Id)==(m.Role==LostBond.Daughter),
            LostBond.Friend=>master!=dead.Id&&dead.Master!=id&&kin?.Mate!=dead.Id&&!Related(id,dead.Id),
            _=>false
        };
    }
    internal void ValidateTestimony(){
        foreach(var p in People)p.Unidentified=null;
        foreach(var mail in FieldMail)if(mail.Obituary!=0&&(!Past.ContainsKey(mail.Obituary)||
            mail.From==mail.To||!KnownId(mail.From)||!KnownId(mail.To)||mail.Due<=Tick||
            Get(mail.From) is {} w&&w.DeathSources?.GetValueOrDefault(mail.Obituary)!=w.Id))
            throw new InvalidDataException("讣讯缺少目击者或收信人");
        foreach(var dead in Past.Values){
            if(dead.Witnesses==null){
                if(dead.Circle!=null&&(dead.Circle.DistinctBy(x=>x.Person).Count()!=dead.Circle.Length||
                   dead.Circle.Any(m=>!ValidMourner(dead,m))))throw new InvalidDataException("故人亲友记录异常");
                continue;
            }
            if(dead.Killer==0||dead.Tick<0||dead.Tick>Tick||!ValidSite(dead.Site)||dead.Witnesses is not {Length:>0} ids||dead.Circle is not {Length:>0} ties||
                ids.Distinct().Count()!=ids.Length||ids.Any(id=>id==dead.Id||id==dead.Killer||!KnownId(id)||
                    Past.TryGetValue(id,out var w)&&w.Tick<dead.Tick)||
                ties.DistinctBy(m=>m.Person).Count()!=ties.Length||ties.Any(m=>!ValidMourner(dead,m)))
                throw new InvalidDataException("目击者或亡者关系记录异常");
            foreach(var tie in ties)
                if(Get(tie.Person) is {} q&&q.Ties?.Cases?.Any(d=>d.Proof?.Victim==dead.Id)!=true){
                    if(ids.Contains(q.Id))throw new InvalidDataException("亲见遇害却缺少指认记录");
                    (q.Unidentified??=new()).Add(dead.Id);
                }
        }
        foreach(var p in People){
            if(p.Ties?.Cases==null&&p.Testimony==0)continue;
            var seen=new HashSet<int>();
            int teacherSource=0;
            if(p.Ties?.Cases is {} cases)foreach(var d in cases){
                if(d.Cause!=Offense.Blood){
                    if(d.Proof!=null)throw new InvalidDataException("无关旧事混入血仇证据");
                    continue;
                }
                if(d.Master!=0||d.Proof is not {} proof||!seen.Add(proof.Victim)||!Enum.IsDefined(proof.Route)||
                    (proof.Route==EvidenceRoute.Seen)!=(p.Id==proof.Source)||
                    !MatchesDeath(proof.Victim,proof.Source,d.Target,d.Origin,d.Site)||
                    !Past[proof.Victim].Circle!.Contains(new Mourner(p.Id,proof.Role))||
                    proof.Route!=EvidenceRoute.Seen&&Past[proof.Victim].Witnesses!.Contains(p.Id)||
                    proof.Route==EvidenceRoute.Told&&Past.TryGetValue(proof.Source,out var speaker)&&speaker.Tick<d.Known||
                    proof.Route==EvidenceRoute.Seen&&d.Known!=d.Origin||proof.Route==EvidenceRoute.Letter&&d.Known<=d.Origin)
                    throw new InvalidDataException("血仇指认来源或关系不符");
                if(proof.Role==LostBond.Master)teacherSource=proof.Source;
            }
            if(p.Testimony!=teacherSource)throw new InvalidDataException("师仇证据与旧事不符");
        }
        foreach(var item in notices.UnorderedItems){
            var n=item.Element;
            if(n.Cause!=Offense.Blood){
                if(n.Victim!=0||n.Kind==NoticeKind.Witness)throw new InvalidDataException("证言类型异常");
                continue;
            }
            if(!Past.TryGetValue(n.Victim,out var dead)||dead.Killer!=n.Target||dead.Tick!=n.Origin||dead.Site!=n.Site||
                n.Kind is not (NoticeKind.Witness or NoticeKind.Warning or NoticeKind.Pledge)||
                !Eligible(dead,n.Kind==NoticeKind.Warning?n.From:n.To)||
                n.Kind==NoticeKind.Witness&&dead.Witnesses?.Contains(n.From)!=true)
                throw new InvalidDataException("目击传讯异常");
        }
        foreach(var duel in ActiveDuels.Concat(Duels)){
            if(duel.Motive!=DuelMotive.Blood){
                if(duel.BloodVictim!=0)throw new InvalidDataException("非寻仇交手含亡者指认");
                continue;
            }
            if(!Past.TryGetValue(duel.BloodVictim,out var v)||v.Killer!=duel.Second||v.Tick>duel.Started||
                !Eligible(v,duel.First)||string.IsNullOrWhiteSpace(duel.Evidence)||
                Get(duel.First) is {} a&&a.Ties?.Cases?.Any(d=>d.Proof?.Victim==v.Id&&d.Known<=duel.Started&&
                    (d.Active||!duel.Ongoing&&d.Closed>=duel.Started))!=true)
                throw new InvalidDataException("寻仇交手与知情记录不符");
        }
        ValidateDisabilities();
    }
}
