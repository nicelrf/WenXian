using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    public Duel? RobberyOf(Actor p)=>p.Encounter is {Motive:DuelMotive.Wealth,Live:not null}
        ?ActiveDuels.Find(d=>d.Relief!=null&&(d.Stake?.Owner??d.Second)==p.Id):null;
    public Actor? ControlRequest(Actor p){
        if(!IsPossessed(p)||p.Child||p.Encounter!=null)return null;
        if(p.Alert is {} a&&a.Delivered<=Tick&&p.Act!=Aid)return Get(a.Patient);
        if(Control!.AwaitReply>Tick&&p.Incoming is {} m)return Get(m.Guest);
        if(Outings.Find(o=>o.PendingGuest==p.Id) is {} group)return Get(group.Leader);
        foreach(var d in ActiveDuels){
            if(d.Relief is not {} aid||Get(d.Stake?.Owner??d.Second) is not {} mark||aid.Answered.Contains(p.Id))continue;
            var call=aid.Letters.Find(n=>n.Helper==p.Id);
            if(call!=null?call.Due<=Tick&&!call.Accepted:Protects(p,mark)&&FreeToDefend(p,mark,false)&&Armed(p)&&SeesRobbery(p,mark))return mark;
        }
        return null;
    }
    bool SendRaidCall(Duel lead,Actor mark,Actor p,bool seen){
        var aid=lead.Relief!;
        if(aid.Answered.Contains(p.Id)||aid.Letters.Exists(n=>n.Helper==p.Id))return false;
        if(!seen&&(p.Moving||p.Site==mark.Site||Shuns(mark,p.Id)||!CanMessage(mark,p.Site)||!SameLand(mark.Site,p.Site)))return false;
        long delay=seen||Distance(p.Site,mark.Site)<=Sense(p)?1:HelpDelay(mark,p);
        long limit=lead.Live!.Deadline-delay;
        if(Tick>=limit)return false;
        if(!seen&&(EstimateArrival(p,mark.Site,limit,true) is var eta&&(eta<0||eta>=limit)))return false;
        aid.Letters.Add(new(p.Id,Tick+delay));
        FactOf(mark,Deed.Petition,"遭"+lead.Challenger+"拦劫，传讯向"+p.Name+"求救",p.Id,personal:true);
        return true;
    }
    public string ControlPlea(Actor? helper=null){
        if(Get(PossessedId) is not {} p||!HasKit(p)||Solitary(p))return "须成年且神志清醒";
        if(helper!=null&&(helper==p||!HasKit(helper)))return "请选择另一位成年修士";
        if(p.Encounter is {CampaignId:>0} war)return helper==null?ControlAlarm(p,war):"宗战请用传讯求援，按本宗职司传警";
        if(CoolUntil(p,Plea)>Tick||RetryAfter(p,Plea)>Tick)return "刚刚求助过，稍后再试";
        if(RobberyOf(p) is {Live:{} live} lead){
            if(Tick+1>=live.Deadline||p.Encounter!.Unit?.Out==true||lead.Unit==null&&
                (live.A.Withdrawing||lead.Attack.Loss>=1||lead.Reply.Loss>=1))return "交锋即将结束，传讯已迟";
            bool sent=false;
            IEnumerable<int> ids=helper!=null?[helper.Id]:RaidConnections(p).Concat(NearRaid(p).Select(t=>t.Id)).Distinct().Order();
            foreach(int id in ids){
                if(Get(id) is not {} q||!FreeToDefend(q,p,false)||!Protects(q,p)||!Armed(q)||Shuns(p,id))continue;
                sent|=SendRaidCall(lead,p,q,SeesRobbery(q,p));
            }
            return sent?"":"没有尚未通知且来得及赶到的亲友或同门";
        }
        if(p.Act!=Heal||p.Moving||p.RestAfterEscape>0||p.Mind.Tended||p.Until<=Tick+2)return "须有待救护的伤势，或正在遭劫";
        if(p.Mind.Request!=null||Claimed(p,p))return "已经发出求救或有人在赶来";
        Span<int> contacts=stackalloc int[12];int count=Contacts(p,contacts);
        Actor? best=null;long delivery=0,soonest=long.MaxValue;
        for(int i=0;i<count;i++){
            if(Get(contacts[i]) is not {} q||helper!=null&&helper!=q||!HasKit(q)||!CanRespond(q)||Shuns(p,q.Id)||
               InCampaign(q)||!CanMessage(p,q.Site))continue;
            long delay=HelpDelay(p,q),arrival=EstimateArrival(q,p.Site,p.Until-1-delay,true);
            if(arrival<0||arrival+delay>=Math.Min(p.Until-1,soonest))continue;
            delivery=Tick+delay;soonest=arrival+delay;best=q;
        }
        if(best==null)return "没有在传讯范围内且能及时赶来的亲友";
        var note=new Appeal(p.Id,best.Id,Tick,delivery,p.Site);
        best.Alert=p.Mind.Request=note;p.Mind.Rescuer=best.Id;
        appeals.Enqueue(note,(delivery,p.Id));
        FactOf(p,Deed.Petition,"负伤，传讯向"+best.Name+"求援",best.Id);
        return "";
    }
    public string ControlRespond(Actor mark,bool agree=true){
        if(Get(PossessedId) is not {} p||!HasKit(p)||mark==p||!HasKit(mark))return "请先指定求助的成年修士";
        if(!agree){
            if(p.Alert is {} note&&note.Patient==mark.Id&&note.Delivered<=Tick&&mark.Mind.Request==note&&!p.Moving)
                Dismiss(mark,false);
            else if(RobberyOf(mark)?.Relief is {} aid&&!aid.Answered.Contains(p.Id)&&
                (aid.Letters.Exists(n=>n.Helper==p.Id&&!n.Accepted&&n.Due<=Tick)||ControlRequest(p)==mark)){
                aid.Answered.Add(p.Id);aid.Letters.RemoveAll(n=>n.Helper==p.Id);
            }else return "没有可婉拒的求援";
            FactOf(p,Deed.Refusal,"未应"+mark.Name+"的求援",mark.Id,personal:true);
            return "";
        }
        if(ControlReady(p,Aid) is {Length:>0} busy)return busy;
        if(Solitary(mark)||Shuns(p,mark.Id))return "独行或深仇未解，无法相助";
        if(RobberyOf(mark) is {Live:{} live,Relief:{} relief} raid){
            if(!FreeToDefend(p,mark,false)||!Protects(p,mark)||!Armed(p)||relief.Answered.Contains(p.Id)||
                Tick+1>=live.Deadline||mark.Encounter!.Unit?.Out==true)return "不符合援战条件或交锋已近尾声";
            var letter=relief.Letters.Find(l=>l.Helper==p.Id);
            bool seen=SeesRobbery(p,mark);
            if(letter?.Accepted==true)return "已经答应援战";
            if(!seen&&(letter==null||letter.Due>Tick))return "尚未亲见劫掠，也未收到求救";
            if(!seen&&(!SameLand(p.Site,mark.Site)||EstimateArrival(p,mark.Site,live.Deadline,true) is var eta&&
                (eta<0||eta+1>=live.Deadline)))return "无法及时赶到";
            // Conversion of a duel into a field happens on its normal combat tick.
            // This leaves no half-linked views in a paused save.
            if(letter!=null)relief.Letters.Remove(letter);
            relief.Letters.Add(new(p.Id,Tick+1,true));
            Control!.Order="援战";Control.DirectFlight=false;
            return "";
        }
        if(mark.Act!=Heal||mark.RestAfterEscape!=0||mark.Mind.Tended||mark.Until<=Tick+1||Claimed(mark,p))
            return "此人暂无须救护，或已有同道相助";
        if(p.Site!=mark.Site){
            if(p.Alert is not {} a||a.Patient!=mark.Id||a.Delivered>Tick||mark.Mind.Request!=a)return "异地施救须先收到求援";
            long arrival=ArrivalForAid(p,mark);
            if(arrival<0||arrival>=mark.Until-1)return "来不及赶到伤者身旁";
        }
        ActOn(p,new MindFrame{Choice=Aid,Guided=true,Patient=mark.Id});
        if(p.Act!=Aid){if(mark.Mind.Rescuer==p.Id)Dismiss(mark,false);return p.Why;}
        Control!.Order="救护";return "";
    }
}
