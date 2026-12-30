namespace WenXian.Sim;

public sealed partial class Campaign {
    public SortedDictionary<int,AlliedForce> Wings=[];
    public int WingLimit;
    public bool Consulted;
    public bool Attacks(int court)=>court==Attacker||Wings.ContainsKey(court);
    public int WingCount()=>Wings.Values.Sum(f=>f.Fighters.Count);
    public AlliedForce? Column(int id)=>Wings.GetValueOrDefault(id)??Aid.GetValueOrDefault(id);
    public AidTotal[] OffensiveRoll()=>Wings.Select(k=>new AidTotal(k.Key,k.Value.Fighters.Count,k.Value.Fallen,k.Value.Coins,k.Value.Goods)).ToArray();
}
public sealed partial class World {
    string EnemyBlock(Sect s,Sect enemy){
        if(Bound(s,enemy))return "护宗契约未解";
        var r=Treaty(s,enemy);
        if(r?.Allied==true)return "不可攻打盟宗";
        if(r?.PeaceUntil>Tick)return "与"+enemy.Name+"尚在休兵";
        return "";
    }
    IEnumerable<Sect> Belligerents(Campaign c,bool red){
        if(CourtById(red?c.Attacker:c.Defender) is {} main)yield return main;
        foreach(int id in (red?c.Wings:c.Aid).Keys)if(CourtById(id) is {} s)yield return s;
    }
    string JoinBlock(Sect s,Campaign c,bool red){
        if(!Campaigns.Contains(c)||Tick>=c.End)return "战事已结束";
        if(!Exists(s)||Get(s.Leader) is not {} chief||chief.End<=Tick||s.Declining)return "本宗无力出兵";
        if(WarOf(s)!=null)return "本宗已有战事";
        if(Area[s.Site]!=Area[c.Site])return "相隔异界";
        foreach(var other in Belligerents(c,!red)){
            string block=EnemyBlock(s,other);
            if(block!="")return block;
        }
        return "";
    }
    public string WingBlock(Sect s,Campaign c){
        string block=JoinBlock(s,c,true);if(block!="")return block;
        if(Tick>=c.CallUntil||c.Hold>0)return "已过合兵期";
        if(c.Wings.Count>=c.WingLimit||c.WingCount()>=24)return "协攻名额已满";
        if(s.Charter!=null)return "附庸不得随军征讨";
        if(CourtById(c.Attacker) is not {} main||Get(main.Leader) is not {} first||
            CourtById(c.Defender) is not {} enemy||Get(enemy.Leader)==null)return "须待主战宗主到任";
        if(!CanMessage(first,s.Site))return "主攻宗无法传讯";
        return "";
    }
    public bool SendWing(Sect s,Campaign c)=>DeployWing(s,c,true);
    bool DeployWing(Sect s,Campaign c,bool mandate){
        if(WingBlock(s,c)!="")return false;
        var lead=CourtById(c.Attacker)!;var enemy=CourtById(c.Defender)!;
        if(!mandate&&(I("warWill")==0||!SelfRuled(s)||!ChiefApproves(s,enemy,Policy.War)))return false;
        var unit=new AlliedForce{Limit=I("courtsColumn")};
        foreach(var p in Reinforcements(s,c)){
            if(!mandate&&p.Id!=s.Leader&&!AnswersCall(c,s,p,offensive:true))continue;
            unit.Fighters.Add(p.Id);
            if(unit.Fighters.Count>=Math.Min(24-c.WingCount(),unit.Limit))break;
        }
        if(unit.Fighters.Count==0||!mandate&&Mediate(s,enemy,"受邀合围"))return false;
        var against=mandate?[]:Opposition(s,enemy,Policy.War);
        CancelPair(s,enemy);
        c.Wings.Add(s.Id,unit);c.SideA.AddRange(unit.Fighters);c.Declined.Remove(s.Id);
        RecallGifts(s,"宗门协攻");
        var opposition=Relations(s.Site,enemy.Site);
        if(!mandate)opposition.GrudgeSpent=true;
        AdjustTrust(opposition,-30);AdjustTrust(Relations(s.Site,lead.Site),6);
        RecordColumn(c,s,lead,unit,"协攻"+enemy.Name);
        Overruled(against);return true;
    }
    // One invitation round. Even an ally must have its own dispute and independently approve war.
    void SeekWings(Campaign c,Sect a,Sect b){
        if(c.Consulted||c.WingLimit==0||Tick>=c.CallUntil)return;
        c.Consulted=true;
        if(I("warWill")==0||Get(a.Leader) is not {} leader||IsPossessed(leader)||
            !ChiefApproves(a,b,Policy.War)||SectPower(a)>1.5*Belligerents(c,false).Sum(SectPower))return;
        var candidates=Sects.Values.Where(s=>s!=a&&s!=b&&Area[a.Site]==Area[s.Site]&&
            Treaty(s,b) is {GrudgeSpent:false,Disputes:>0,Trust:<0}&&(Treaty(a,s)?.Trust??0)>=5&&
            Opinion(a,leader,s,Policy.Invite)>=0).OrderByDescending(s=>Treaty(a,s)!.Trust).ThenBy(s=>s.Id);
        foreach(var s in candidates){
            if(c.Wings.Count>=c.WingLimit)break;
            DeployWing(s,c,false);
        }
    }
    void RecordColumn(Campaign c,Sect s,Sect partner,AlliedForce force,string mission){
        string note=$"{s.Name}派{force.Fighters.Count}人，与{partner.Name}合兵{mission}";
        LogCourt(partner.Ledger,s.Name,note);LogCourt(s.Ledger,partner.Name,note);
        foreach(int id in force.Fighters)if(Get(id) is {} p)
            FactOf(p,Deed.Membership,"奉命"+mission+"，赶往"+Place(c.Site),s.Leader==id?0:s.Leader,personal:true);
        if(Get(partner.Leader) is {} chief)FactOf(chief,Deed.Membership,note,s.Leader,personal:true);
    }
    void SettleColumns(Campaign c,Sect defender){
        foreach(var red in Belligerents(c,true))foreach(var blue in Belligerents(c,false)){
            if(red.Id==c.Attacker&&blue.Id==c.Defender)continue;
            var edge=Relations(red.Site,blue.Site);
            edge.Next=edge.PeaceUntil=Math.Max(edge.PeaceUntil,Tick+Year*I("warTruce"));
            edge.Event=red.Name+"与"+blue.Name+"随主军休兵";
        }
        if(defender.Charter is not {} oath||PatronOf(defender) is not {} patron||patron.Id==c.Attacker||defender.Roster.Count==0)return;
        if(!c.Aid.ContainsKey(patron.Id)&&Tick>=c.CallUntil&&c.SideA.Count>0){
            oath.Failed++;AdjustTrust(Treaty(patron,defender)!,-15);
            CourtEvent(defender,$"{defender.Name}遭袭，{patron.Name}未能派兵护山",defender.Leader,patron);
        }
        if(c.HallLoss+c.StoreLoss==0||!defender.Has(Hall.Store)||!patron.Has(Hall.Store)||
            !c.Aid.ContainsKey(patron.Id))return;
        long relief=Math.Min(Surplus(patron),Math.Min(c.HallLoss+c.StoreLoss,Math.Max(0,(1L<<50)-defender.Stones)));
        if(relief==0)return;
        Remit(patron,defender,relief,"战后修缮款");oath.Relief+=relief;c.Recovery=relief;
    }
    internal string RegisterVolunteer(Actor p,Sect s,Campaign c){
        if(!Campaigns.Contains(c)||Tick>=c.End||!c.Participates(s.Id)||MemberOf(p)!=s||
            !IsPossessed(p)||Get(p.Id)!=p||c.Contains(p.Id)||InCampaign(p))return "须为参战宗尚未在册的附身门人";
        bool red=c.Attacks(s.Id);
        var side=red?c.SideA:c.SideB;
        if(c.Column(s.Id) is {} unit){
            if(unit.Fighters.Count>=unit.Limit||(red?c.WingCount():c.AlliedCount())>=24)return "本宗出援名额已满";
            unit.Fighters.Add(p.Id);
        }else{
            var alarm=red?c.AlarmA:c.AlarmB;
            if(Tick>=c.CallUntil||side.Count-(red?c.WingCount():c.AlliedCount())-alarm.Relief.Count>=c.Limit){
                if(alarm.Relief.Count>=c.ReliefLimit)return "主军及增援名额已满";
                alarm.Relief.Add(p.Id);
            }
        }
        side.Add(p.Id);return "";
    }
    bool ValidWings(Campaign c,HashSet<int> used){
        if(c.Aid==null||c.Wings==null||c.WingLimit is <0 or >6||c.Wings.Count>c.WingLimit)return false;
        var ids=new HashSet<int>();int deaths=0;
        foreach(var (id,f) in c.Wings){
            if(!used.Add(id)||!Dynasties.ContainsKey(id)||CourtById(id)?.Charter!=null||f==null||f.Protection||f.Limit is <1 or >12||
                f.Fighters is not {Count:>=1}||f.Fighters.Count>f.Limit||!f.Fighters.All(w=>ids.Add(w)&&c.SideA.Contains(w))||
                f.Fallen<0||f.Fallen>f.Fighters.Count||f.Coins<0||f.Goods<0)return false;
            deaths+=f.Fallen;
        }
        if(ids.Count>24||deaths>c.LostA||c.LostA-deaths>c.SideA.Count-ids.Count)return false;
        foreach(var a in Belligerents(c,true))foreach(var b in Belligerents(c,false))
            if(Area[a.Site]!=Area[c.Site]||Area[b.Site]!=Area[c.Site]||EnemyBlock(a,b)!="")return false;
        return true;
    }
    bool ValidWingReport(Annal e,WarTotals t)=>t.Wings is {Length:<=6}&&
        t.Wings.All(x=>x!=null&&x.Sect!=e.Court&&x.Sect!=e.Peer&&Dynasties.ContainsKey(x.Sect)&&
            !t.Aid.Any(a=>a.Sect==x.Sect)&&x.Sent is >=1 and <=12&&x.Fallen>=0&&x.Fallen<=x.Sent&&x.Coins>=0&&x.Goods>=0)&&
        t.Wings.Select(x=>x.Sect).Distinct().Count()==t.Wings.Length&&t.Wings.Sum(x=>x.Sent)<=Math.Min(24,t.Attackers)&&
        t.Attackers-t.Wings.Sum(x=>x.Sent)<=24&&t.Wings.Sum(x=>x.Fallen)<=t.LostA&&
        t.LostA-t.Wings.Sum(x=>x.Fallen)<=t.Attackers-t.Wings.Sum(x=>x.Sent);
}
