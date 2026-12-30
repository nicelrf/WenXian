using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class Actor {
    // Self denotes a first-hand observation. Other values name the messenger.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Dictionary<int,int>? DeathSources;
    public bool KnowsDeath(int id)=>DeathSources?.ContainsKey(id)==true;
}

public sealed partial class World {
    bool SawPassing(Actor p,Actor lost){
        if(p==lost||p.End<=Tick||p.InRealm||lost.InRealm||p.Act==Work.Retreat)return false;
        if(p.Guardian==lost.Id||lost.Guardian==p.Id)return true;
        if(p.Child&&p.Age(Tick)<I("tutorAge"))return false;
        if(p.Moving||lost.Moving)return false;
        if(!Wild)return p.Site==lost.Site;
        if(IndoorAt(lost) is {} home)return IndoorAt(p) is {} other&&other.Site==home.Site&&other.Room==home.Room;
        return OnMap(p)==OnMap(lost)&&OnMap(p)>=0&&SeesRobbery(p,lost);
    }
    bool CaresAboutLoss(Actor p,Dead lost)=>lost.Bequest?.Heir==p.Id||p.Teacher==lost.Id||lost.Master==p.Id||
        ImmediateKin(p,lost.Id)||p.Friend==lost.Id||p.Beloved==lost.Id||
        lost.Circle?.Any(m=>m.Person==p.Id)==true||
        p.Ties?.Cases?.Any(d=>d.Active&&d.Target==lost.Id)==true;
    void ReportPassing(Actor a,Dead lost){
        // Only actual acquaintances, family and eyewitnesses can identify the deceased.
        var recipients=new SortedSet<int>(a.Links.Keys);
        if(a.Family is {} kin){
            recipients.Add(kin.Mate);recipients.Add(kin.Father);recipients.Add(kin.Mother);
            recipients.UnionWith(kin.Children);
        }
        recipients.Add(a.Guardian);recipients.Add(a.Teacher);recipients.UnionWith(a.Pupils);
        if(a.Wards!=null)foreach(var ward in a.Wards)recipients.Add(ward.Id);
        if(lost.Bequest is {} claim)recipients.Add(claim.Heir);
        if(lost.Witnesses!=null)recipients.UnionWith(lost.Witnesses);
        if(lost.Killer!=0)recipients.Add(lost.Killer);
        if(Wild&&OnMap(a)>=0&&!a.Moving){
            // Hostility can be one-sided. A nearby eyewitness can know the
            // outcome without appearing in the deceased's own address book.
            foreach(var observer in NearRaid(a))
                if(observer.Ties?.Cases?.Any(d=>d.Active&&d.Target==a.Id)==true)recipients.Add(observer.Id);
        }
        var witnesses=new List<Actor>();
        foreach(int id in recipients){
            if(Get(id) is not {} w||w.End<=Tick||w==a)continue;
            if(lost.Killer!=id&&lost.Witnesses?.Contains(id)!=true&&
                (!SawPassing(w,a)||!w.KnowsPerson(a.Id)&&!CaresAboutLoss(w,lost)&&w.Guardian!=a.Id&&a.Guardian!=id))continue;
            witnesses.Add(w);
        }
        // Determine who was in the same room before changing access to the dwelling.
        if(Wild)VacateCave(a,lost);
        foreach(var w in witnesses)LearnDeath(w,lost,w.Id,"亲见");
        foreach(int id in recipients){
            if(Get(id) is not {} p||p==a||p.End<=Tick||p.KnowsDeath(a.Id)||!CaresAboutLoss(p,lost))continue;
            foreach(var w in witnesses){
                if(w.Child||w.Id==lost.Killer||!KnownGuest(w,p)||Shuns(w,p.Id)||!CanMessage(w,p.Site))continue;
                FieldMail.Add(new(p.Id,Tick+HelpDelay(w,p),From:w.Id,Obituary:a.Id));
                FactOf(w,Deed.Counsel,"传讯将"+a.Name+"的死讯告知"+p.Name,p.Id,personal:true,also:a.Id);
                break;
            }
        }
    }
    void ShareLoss(Actor listener,Actor speaker){
        if(speaker.DeathSources==null||!KnownGuest(listener,speaker)||!InConversation(listener,speaker))return;
        foreach(var (id,source) in speaker.DeathSources)
            if(source==speaker.Id&&!listener.KnowsDeath(id)&&Past.TryGetValue(id,out var lost)&&CaresAboutLoss(listener,lost))
                LearnDeath(listener,lost,speaker.Id,"当面告知");
    }
    void LearnDeath(Actor p,Dead dead,int source,string how){
        int id=dead.Id;
        if(!(p.DeathSources??=[]).TryAdd(id,source))return;
        string news=p.Id==source?how:Who(source)+how+"，";
        if(p.Teacher==id)Mourn(p,dead,news);
        bool favorite=p.Friend==id;
        if(ImmediateKin(p,id)){
            var k=p.Family!;
            string relation=k.Mate==id?"道侣":k.Father==id?"父亲":k.Mother==id?"母亲":Woman(id)?"女儿":"儿子";
            Haunt(p,2,"痛失至亲");
            FactOf(p,Deed.Bereaved,news+relation+dead.Name+"辞世",id,also:source);
            int loss=I(k.Mate==id?"lossMate":k.Father==id||k.Mother==id?"lossParent":"lossChild");
            if(p.Teacher==id)loss=Math.Min(loss,TeacherLoss(p,id));
            if(favorite)loss=Math.Min(loss,-9);
            Change(p,loss);TurningPoint(p,VoiceTopic.KinLoss,relation);
            LostFamily(p,dead,relation);
        }else if(p.Teacher!=id&&p.Id!=dead.Killer){
            if(dead.Master==p.Id){
                FactOf(p,Deed.Grief,news+"弟子"+dead.Name+"辞世",id,personal:true,also:source);
                TurningPoint(p,VoiceTopic.LostPupil,dead.Name);
            }else if(dead.Circle?.Any(t=>t.Person==p.Id&&t.Role==LostBond.Friend)==true){
                FactOf(p,Deed.Grief,news+"挚友"+dead.Name+"辞世",id,personal:true,also:source);
                TurningPoint(p,VoiceTopic.LostFriend,dead.Name);
            }else if(CaresAboutLoss(p,dead))
                FactOf(p,Deed.Counsel,news+dead.Name+"辞世",id,personal:true,also:source);
            if(favorite)Change(p,-9);
        }
        if(dead.Bequest!=null)ClaimBequest(p,dead);
        if(favorite)p.Friend=0;
        if(p.Appointment?.Peer==id)p.Appointment=null;
        if(p.Beloved==id||p.Interests?.Contains(id)==true)ForgetInterest(p,id);
        if(dead.Killer!=p.Id&&p.Ties?.Cases is {} cases)foreach(var d in cases)
            if(d.Active&&d.Target==id&&!d.Travelling)Close(p,d,Response.Ended,"已知对方辞世");
    }
}
