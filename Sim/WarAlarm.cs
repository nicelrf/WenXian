namespace WenXian.Sim;

public sealed class WarAlarm {
    public int Messenger,Recipient;
    public string RecipientTitle="";
    public long Sent,Received,Due;
    public List<int> Relief=[];
    [System.Text.Json.Serialization.JsonIgnore] public bool Pending=>Sent>0&&Received==0;
}

public sealed partial class World {
    bool ValidAlarm(Campaign c,WarAlarm? alarm,List<int> side){
        if(alarm==null||alarm.Relief==null||alarm.Relief.Count>c.ReliefLimit||
            side.Count>c.Limit+alarm.Relief.Count+(side==c.SideB?c.AlliedCount():c.WingCount())||!alarm.Relief.All(id=>side.Contains(id)&&c.Column(c.HomeCourt(id))==null)||
            alarm.Relief.Count!=alarm.Relief.Distinct().Count())return false;
        if(alarm.Sent==0)return alarm.Messenger==0&&alarm.Recipient==0&&alarm.Received==0&&alarm.Due==0;
        return alarm.Sent>=c.Start&&alarm.Sent<=Tick&&side.Contains(alarm.Messenger)&&
            alarm.Recipient!=alarm.Messenger&&KnownId(alarm.Recipient)&&!((side==c.SideA?c.SideB:c.SideA).Contains(alarm.Recipient))&&
            alarm.RecipientTitle is "掌门" or "长老" or "同门"&&alarm.Due>alarm.Sent&&(alarm.Pending||alarm.Received>alarm.Sent&&alarm.Received<=Tick);
    }
    int WarSite(Actor p){
        int cell=ActualCell(p);
        return cell<0?p.Site:Locate(Area[p.Site],cell);
    }
    double StepsBetween(Actor a,Actor b){
        if(Area[a.Site]!=Area[b.Site])return double.PositiveInfinity;
        var x=MotionAt(a);var y=MotionAt(b);
        return LengthOf(x.X-y.X,x.Y-y.Y);
    }
    Actor? Officer(Sect s,int except,int map){
        // Prefer an officer behind the line. A chief already engaged can
        // still take a nearby report if nobody is commanding in the rear.
        return s.Roster.Where(id=>id!=except).Select(Get).OfType<Actor>()
            .Where(p=>!IsPossessed(p)&&p.End>Tick&&!p.Child&&Area[p.Site]==map&&!p.SevereWound&&
                p.Encounter is not {Chase:not null} and not {Unit:{Out:true}})
            .OrderBy(p=>(p.Id==s.Leader?0:s.Elders.Contains(p.Id)?1:4)+(p.Encounter==null?0:2))
            .ThenByDescending(p=>p.Rank).ThenBy(p=>p.Id).FirstOrDefault();
    }
    string OfficerTitle(Sect s,int id)=>id==s.Leader?"掌门":s.Elders.Contains(id)?"长老":"同门";
    void RaiseAlarm(Campaign c,FieldRow f){
        var warning=f.State.Red?c.AlarmA:c.AlarmB;
        if(c.Column(c.HomeCourt(f.Id))!=null||warning.Sent!=0||Tick>=c.End)return;
        var s=CourtById(f.State.Red?c.Attacker:c.Defender)!;
        var p=f.Person;
        if(Officer(s,p.Id,Area[c.Site]) is not {} q)return;
        warning.Sent=Tick;warning.Messenger=p.Id;warning.Recipient=q.Id;warning.RecipientTitle=OfficerTitle(s,q.Id);
        // A nearby cry is heard next beat. Distant distress messages travel
        // beyond earshot only when the sender has sufficient cultivation.
        warning.Due=CanMessage(p,q.Site)?Tick+Math.Max(1,(long)Math.Ceiling(StepsBetween(p,q)/32)):long.MaxValue;
    }
    bool ReadyReserve(Campaign c,Actor p)=>!IsPossessed(p)&&p.End>Tick&&!c.Contains(p.Id)&&!p.Child&&!p.Guard&&
        p.Encounter==null&&p.DuelReady<=Tick&&!p.Mind.Interrupted&&p.Cargo.Count==0&&
        p.Wards is not {Count:>0}&&p.TaskMine<0&&!p.BusyField&&Area[p.Site]==Area[c.Site]&&
        (OpenShop(p)||IsMarcher(p))&&!InCampaign(p)&&Armed(p);
    void Rally(Campaign c,Sect s,WarAlarm alarm,List<int> side,Actor? officer){
        var map=Maps[Area[c.Site]];
        var goal=Sites[c.Site];
        if(alarm.Relief.Count>=c.ReliefLimit)return;
        // Only a visible breach calls out local guards without a message.
        foreach(var p in s.Roster.Select(Get).OfType<Actor>().Where(p=>ReadyReserve(c,p))
            .OrderBy(p=>p==officer?0:s.Elders.Contains(p.Id)||p.Id==s.Leader?1:2)
            .ThenBy(p=>map.DistanceSquared(ActualCell(p),Cell(c.Site))).ThenByDescending(Might).ThenBy(p=>p.Id)){
            var pos=MotionAt(p);
            if(pos.Airborne||!map.Connected(ActualCell(p),Cell(c.Site))||
                officer==null&&LengthOf(pos.X-goal.X,pos.Y-goal.Y)>230)continue;
            if(p.Moving&&!HaltOnRoad(p))continue;
            side.Add(p.Id);alarm.Relief.Add(p.Id);
            string call=officer==null?"发现来敌，出门截击":p==officer?"亲自率援":"应"+officer.Name+"之命驰援";
            FactOf(p,Deed.Membership,call,officer==p?0:officer?.Id??0,personal:true);
            if(alarm.Relief.Count>=c.ReliefLimit)break;
        }
    }
    void Relay(Campaign c,Sect s,WarAlarm alarm,List<int> side){
        if(!alarm.Pending||Tick<=alarm.Sent)return;
        var messenger=Get(alarm.Messenger);
        if(Tick<alarm.Due&&(messenger==null||Get(alarm.Recipient) is not {} recipient||StepsBetween(messenger,recipient)>65))return;
        var officer=Get(alarm.Recipient);
        if(officer==null||IsPossessed(officer)||MemberOf(officer)!=s||officer.End<=Tick||officer.Encounter is {Unit:{Out:true}}||officer.SevereWound){
            officer=Officer(s,alarm.Messenger,Area[c.Site]);
            if(officer==null)return;
            alarm.Recipient=officer.Id;
        }
        alarm.Received=Tick;alarm.RecipientTitle=OfficerTitle(s,officer.Id);
        Rally(c,s,alarm,side,officer);
    }
}
