namespace WenXian.Sim;

public sealed partial class World {
    public string ControlEnlist(){
        if(Get(PossessedId) is not {} p||!HasKit(p))return "请先附身成年门人";
        if(MemberOf(p) is not {} s||!s.Roster.Contains(p.Id))return "须为本宗门人";
        if(WarOf(s) is not {} c||!c.Participates(s.Id)||Tick>=c.End)return "本宗当前没有参战";
        if(c.Contains(p.Id)||InCampaign(p))return "已经在出征名册上";
        if(ControlBlock() is {Length:>0} busy)return busy;
        if(!OpenShop(p)||p.Mind.Interrupted||p.Alert!=null||p.Guard||p.Wards is {Count:>0}||
           p.TaskMine>=0||p.Cargo.Count>0||p.SevereWound||p.Refining||p.TalkWith!=0)return "须放下差事，安顿幼子，伤愈后方可出征";
        if(p.DuelReady>Tick||!Armed(p))return "须调息完毕且有可用招式、器符或兵器";
        if(Area[p.Site]!=Area[c.Site])return "先返回战场所在的一界";
        int post=WarPost(c,p);
        if(p.Site!=post){
            var probe=p.TravelPreview(forecastMind);
            if(TravelLeg(probe,post,Work.Wander,"",true,true)!=""||probe.Target!=post||probe.Until>=c.End)
                return "前往据点的去路已断，或来不及赶到";
        }
        string error=RegisterVolunteer(p,s,c);
        if(error!="")return error;
        string order="自请出征，随"+s.Name+(c.SideA.Contains(p.Id)?"进攻":"驰援")+Place(c.Site);
        if(p.Site==post)Set(p,Work.Rest,Month,order);
        else Go(p,post,order);
        Control!.Order="参战";Control.DirectFlight=false;
        FactOf(p,Deed.Membership,order,personal:true);
        Groups();
        return "";
    }
    string ControlAlarm(Actor p,Duel d){
        if(d.Unit is not {Out:false} unit||d.Live==null||Campaigns.Find(w=>w.Id==d.CampaignId) is not {} c||
            Tick>=c.End||c.Column(c.HomeCourt(p.Id))!=null)return "当前无法发出本宗增援令";
        var alarm=unit.Red?c.AlarmA:c.AlarmB;
        if(alarm.Sent!=0)return "同门已传警，不必重复求援";
        if(alarm.Relief.Count>=c.ReliefLimit)return "本宗增援名额已满";
        RaiseAlarm(c,new FieldRow(ActiveDuels.IndexOf(d),d,p));
        if(alarm.Sent==0)return "暂无同门可以接应";
        FactOf(p,Deed.Petition,"临阵向"+Who(alarm.Recipient)+"传警，请同门驰援",alarm.Recipient,personal:true);
        return "";
    }
}
