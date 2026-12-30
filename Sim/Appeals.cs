using System.Text.Json.Serialization;
using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
namespace WenXian.Sim;

// A plea runs alongside healing. Never replace the patient's recovery deadline.
public sealed record Appeal(int Patient,int Helper,long Sent,long Delivered,int Site);
public sealed partial class World {
    readonly PriorityQueue<Appeal,(long,int)> appeals=new();
    void RestoreAppeal(Actor patient){
        if(patient.Mind.Request is not {} r)return;
        var helper=Get(r.Helper);
        if(r.Patient!=patient.Id||helper==null||helper==patient||helper.Alert!=null||
            patient.Act!=Heal||patient.RestAfterEscape>0||patient.Site!=r.Site||patient.Mind.Rescuer!=helper.Id||
            r.Sent>Tick||r.Delivered<=r.Sent||r.Delivered>=patient.Until)
            throw new InvalidDataException("求援传讯异常");
        helper.Alert=r;
        if(r.Delivered>Tick)appeals.Enqueue(r,(r.Delivered,r.Patient));
    }
    void Dismiss(Actor patient,bool success){
        var r=patient.Mind.Request;
        patient.Mind.Request=null;patient.Mind.Rescuer=0;
        if(r==null)return;
        if(Get(r.Helper) is {} helper&&helper.Alert==r)helper.Alert=null;
        if(success)Reward(patient,Plea);else Defer(patient,Plea,Inhibit.Gone);
    }
    void ReleaseAppeal(Actor a){
        if(a.Mind.Request!=null)Dismiss(a,false);
        if(a.Alert is {} r&&Get(r.Patient) is {} p&&p.Mind.Request==r)Dismiss(p,false);
    }
    bool Claimed(Actor patient,Actor viewer){
        var p=Get(patient.Mind.Rescuer);
        return p!=null&&p!=viewer&&(patient.Mind.Request!=null||p.Act==Aid&&p.VisitWho==patient.Id||
            p.Mind.Interrupted&&p.Until<=Tick+1&&Receptive(p,Aid));
    }
    Actor? Wounded(Actor a,out Inhibit reason){
        if(Solitary(a)){reason=Inhibit.Solitary;return null;}
        Inhibit stop=Inhibit.NoPatient;
        Actor? Check(int id){
            if(id==0||Get(id) is not {Act:Heal,RestAfterEscape:0} b||b.Until<=Tick+1||b==a||Solitary(b))return null;
            if(b.Site!=a.Site&&(a.Alert is not {} note||note.Patient!=id||note.Delivered>Tick)&&
                !(a.Act==Aid&&a.VisitWho==id))return null;
            if(Shuns(a,b.Id)){stop=Inhibit.Distrust;return null;}
            if(b.Mind.Tended||Claimed(b,a)){stop=Inhibit.Claimed;return null;}
            if(b.Site==a.Site)return b;
            if(a.Moving)return null;
            long arrival=ArrivalForAid(a,b);
            if(arrival<0){stop=Inhibit.Road;return null;}
            if(arrival>=b.Until-1){stop=Inhibit.TooFar;return null;}
            return b;
        }
        Actor? target=a.Alert is {} request?Check(request.Patient):null;
        target??=Check(a.Teacher);
        if(target==null)foreach(int id in a.Pupils)if((target=Check(id))!=null)break;
        target??=Check(a.Friend);
        if(target==null&&a.Family is {} kin)target=Check(kin.Mate)??Check(kin.Father)??Check(kin.Mother);
        if(target==null&&a.Mind.Interrupted){
            foreach(var id in a.Links.Keys)if(Get(id) is {} p&&p.Mind.Rescuer==a.Id&&(target=Check(id))!=null)break;
        }
        reason=target==null?stop:Inhibit.Open;return target;
    }
    static int LetterLag(Actor a,Actor b,long tick)=>(int)(unchecked((uint)a.Id*2654435761u+(uint)b.Id*733u+(uint)tick)%Month);
    long HelpDelay(Actor a,Actor b)=>a.Site==b.Site?1:
        (I("messageWait")*Month+(Area[a.Site]==Area[b.Site]?0:Month)+LetterLag(a,b,Tick))/2;
    bool CanRespond(Actor p)=>p.Alert==null&&!p.Mind.Interrupted&&(Receptive(p,Aid)||RestingForLetter(p,Aid))&&p.Act is Rest or Meditate or Talk or Visit or Summon or Invite or Keep;
    void NotifyWound(Actor patient){
        patient.Mind.Rescuer=0;
        if(IsPossessed(patient)||Solitary(patient))return;
        int k=(int)Plea;
        var f=patient.Mind.Recent[0];
        bool enabled=f.Available(Plea);
        // At most the teacher, six disciples, a friend and four other close bonds.
        Span<int> known=stackalloc int[12];int n=Contacts(patient,known);
        Actor? first=null;long delivery=0;double best=double.MinValue;
        for(int i=0;i<n;i++){
            var p=Get(known[i]);
            if(p==null||!CanRespond(p)||Shuns(patient,p.Id))continue;
            bool local=p.Site==patient.Site;
            if(!local&&(!enabled||!CanMessage(patient,p.Site)||first?.Site==patient.Site))continue;
            long delay=HelpDelay(patient,p);
            if(Tick+delay>=patient.Until-1)continue;
            long arrival=local?Tick:EstimateArrival(p,patient.Site,patient.Until-1-delay,true);
            if(arrival<0||arrival+delay>=patient.Until-1)continue;
            double score=(local?100000:0)+patient.Affinity(p.Id)+
                (patient.Links.GetValueOrDefault(p.Id)?.Trust??0)+p.Rank*12+Gratitude(p,patient.Id)-
                (arrival+delay-Tick)*.7;
            if(score>best){first=p;delivery=Tick+delay;best=score;}
        }
        if(first==null){if(enabled)f.Stops[k]=(byte)Inhibit.TooFar;return;}
        if(first.Site==patient.Site&&!IsPossessed(first)){
            if(Shuns(first,patient.Id)){Decline(first,patient,"救护");return;}
            // A local appeal is an encounter. The patient may know the
            // responder only through a one-sided contact. Wounded must be
            // able to find the patient when the interrupted responder wakes.
            Link(first,patient);
            patient.Mind.Rescuer=first.Id;
            LeaveTalk(first);first.Until=Tick+1;first.Mind.Interrupted=true;
            f.Stops[k]=(byte)Inhibit.NoDistress;return;
        }
        // This is a concurrent yes/no decision during mandatory healing.
        // The final weight includes independence and trust. Compare it with
        // waiting for recovery instead of clipping high values at 100%.
        double willingness=100d*f.Weight[k]/(f.Weight[k]+28+(3-f.Priority[k])*12);
        if(patient.Mind.Bias[k]!=1&&!Chance(willingness)){
            f.Motive="决意自行养伤";React(patient,"我尚能调息，何必再让旁人奔波。");return;
        }
        var call=new Appeal(patient.Id,first.Id,Tick,delivery,patient.Site);
        first.Alert=patient.Mind.Request=f.Request=call;
        patient.Mind.Rescuer=first.Id;
        appeals.Enqueue(call,(delivery,patient.Id));
        FactOf(patient,Deed.Petition,"负伤，传讯向"+first.Name+"求援",first.Id);
        React(patient,VoiceTopic.Asked,first.Name);
    }
    void DeliverAppeals(){
        while(appeals.TryPeek(out var note,out var due)&&due.Item1<=Tick){
            appeals.Dequeue();
            if(Get(note.Patient) is not {} patient||patient.Mind.Request!=note)continue;
            var p=Get(note.Helper);
            if(p==null||p.Alert!=note||patient.Act!=Heal||Solitary(patient)||patient.Mind.Tended||!(Receptive(p,Aid)||RestingForLetter(p,Aid))||p.Mind.Interrupted||
                p.End<=Tick||patient.Until<=Tick+1||p.Site!=patient.Site&&!CanMessage(patient,p.Site)||
                ArrivalForAid(p,patient) is var eta&&(eta<0||eta>=patient.Until-1)){
                Dismiss(patient,false);React(patient,"救援怕是赶不及了，先稳住伤势。");continue;
            }
            if(Shuns(p,patient.Id)){Decline(p,patient,"救护");Dismiss(patient,false);continue;}
            if(IsPossessed(p)){
                FactOf(p,Deed.Petition,patient.Name+"负伤传讯求救",patient.Id,personal:true);
                continue;
            }
            LeaveTalk(p);p.Mind.Interrupted=true;p.Until=Tick;
        }
    }
}
