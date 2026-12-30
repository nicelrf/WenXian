namespace WenXian.Sim;

public sealed class League {
    public int Id,Head;
    public long Founded;
    public string Name="";
    // Keys are permanent court identities. Values count actual deployments.
    public SortedDictionary<int,int> Members=[];
}

public sealed partial class Sect {
    public int LeagueId;
    public Proposal? Debate;
    public Gathering? Circle;
}

public sealed partial class World {
    public int NextLeagueId=1;
    public SortedDictionary<int,League> Leagues=[];
    public League? LeagueOf(Sect s)=>Leagues.GetValueOrDefault(s.LeagueId);
    public string LeagueBlock(Sect a,Sect b){
        string block=TreatyBlock(a,b);if(block!="")return block;
        if(a.LeagueId!=0&&b.LeagueId!=0)return a.LeagueId==b.LeagueId?"两宗已同盟":"各有所盟，须先退盟";
        if(WarOf(a)!=null||WarOf(b)!=null)return "参战期间暂缓结盟";
        var alliance=LeagueOf(a)??LeagueOf(b);
        if(alliance!=null&&(CourtById(alliance.Head) is not {} head||Get(head.Leader)==null))return "盟主暂缺";
        return "";
    }
    public bool Pact(Sect a,Sect b,bool ally){
        if(!ally)return a!=b&&Exists(b)&&a.LeagueId!=0&&a.LeagueId==b.LeagueId&&LeaveLeague(a);
        if(LeagueBlock(a,b)!="")return false;
        var league=LeagueOf(a)??LeagueOf(b);
        var entrant=a.LeagueId==0&&b.LeagueId!=0?a:b;
        bool founding=league==null;
        if(league==null){
            int id=NextLeagueId++;
            league=new League{Id=id,Name=a.Name[..Math.Min(2,a.Name.Length)]+"同盟·"+id,Head=a.Id,Founded=Tick};
            league.Members.Add(a.Id,0);a.LeagueId=id;Leagues.Add(id,league);
        }
        var peers=league.Members.Keys.Select(id=>CourtById(id)!).ToArray();
        entrant.LeagueId=league.Id;league.Members.Add(entrant.Id,0);
        foreach(var peer in peers){
            var edge=Relations(peer.Site,entrant.Site);
            edge.Allied=true;edge.Next=Tick+Year;edge.Event="同属"+league.Name;
            edge.Disputes=0;edge.InviteAfter=0;
            AdjustTrust(edge,35);
        }
        CancelPair(a,b);
        foreach(var peer in peers)ExchangeIntel(peer,entrant);
        var host=entrant==a?b:a;
        CourtEvent(entrant,founding?$"{a.Name}与{b.Name}缔结{league.Name}，约定守望相助":$"{entrant.Name}加入{league.Name}，盟中已有{league.Members.Count}宗",
            entrant.Leader,host,founding?"结盟":"入盟",peers.Length>1?peers.Where(p=>p!=host).Select(p=>p.Id).ToArray():null);
        if(Get(entrant.Leader) is {} signer)
            LifeEvent(signer,Deed.Membership,founding?$"代表{entrant.Name}与{host.Name}缔结{league.Name}":$"代表{entrant.Name}加入{league.Name}",
                "盟约既已立下，日后有事便要守约。",host.Leader);
        if(Get(host.Leader) is {} counterpart)
            LifeEvent(counterpart,Deed.Membership,founding?$"代表{host.Name}与{entrant.Name}缔结{league.Name}":
                $"代表{host.Name}与{entrant.Name}结为盟友，同属{league.Name}",
                $"盟约中有了{entrant.Name}，守望相助的事也要一同担起来。",entrant.Leader);
        return true;
    }
    public bool LeaveLeague(Sect s)=>Exists(s)&&Get(s.Leader)!=null&&WarOf(s)==null&&RemoveAlly(s);
    bool RemoveAlly(Sect s){
        if(LeagueOf(s) is not {} league)return false;
        league.Members.Remove(s.Id);s.LeagueId=0;
        if(Get(s.Leader) is {} leaving&&leaving.End>Tick)
            LifeEvent(leaving,Deed.Membership,$"代表{s.Name}退出{league.Name}，原有地契不变",
                "盟约已解，从前由盟友分担的事，往后得自己多留意。");
        if(s.Debate?.Action==Policy.Leave)s.Debate=null;
        foreach(int id in league.Members.Keys){
            var peer=CourtById(id)!;
            var edge=Relations(s.Site,peer.Site);edge.Allied=false;edge.Next=Tick+Year;
            edge.Event="盟约已解，原有地契不变";AdjustTrust(edge,-30);
            if(peer.Debate is {Action:Policy.Leave} leave&&leave.Target==s.Id)peer.Debate=null;
        }
        if(league.Members.Count<2){
            foreach(int id in league.Members.Keys)CourtById(id)!.LeagueId=0;
            Leagues.Remove(league.Id);
            var last=CourtById(league.Members.Keys.Single());
            CourtEvent(s,s.Name+"离盟，"+league.Name+"仅余"+last!.Name+"一宗，盟约解散",s.Leader,last,"盟散");
        }else{
            CourtEvent(s,s.Name+"退出"+league.Name+"，盟中尚余"+league.Members.Count+"宗",s.Leader,
                category:"退盟",others:league.Members.Keys.ToArray());
            if(league.Head==s.Id||league.Head==0)ElectHead(league);
        }
        return true;
    }
    void NewChancellor(Sect s){
        s.Debate=null;s.Circle=null;
        foreach(var other in Sects.Values)if(other.Debate?.Target==s.Id)other.Debate=null;
        if(LeagueOf(s) is {} league&&(league.Head==s.Id||league.Head==0))ElectHead(league);
    }
    void ElectHead(League league){
        var peers=league.Members.Keys.Select(id=>CourtById(id)!).ToArray();
        double Score(Sect s){
            var chief=Get(s.Leader)!;
            double prestige=chief.Rank*6+Math.Min(20,(Tick-s.Joined[chief.Id])/Year);
            double trust=peers.Where(p=>p!=s).Average(p=>Treaty(p,s)?.Trust??0);
            return Math.Log2(1+SectPower(s))*6+prestige+trust*.5+Math.Min(40,league.Members[s.Id]*6);
        }
        int former=league.Head;
        var head=peers.Where(s=>Get(s.Leader) is {} p&&p.End>Tick).OrderByDescending(Score).ThenBy(s=>s.Id).FirstOrDefault();
        league.Head=head?.Id??0;
        if(head!=null&&former!=head.Id&&Get(head.Leader) is {} chancellor)
            LifeEvent(chancellor,Deed.Membership,$"受各宗推举，接掌{league.Name}",
                "如今坐在盟主的位置上，各宗有难处，都得耐心听一听。");
        if(head!=null)CourtEvent(head,league.Name+"推举"+head.Name+"宗主"+Who(head.Leader)+"为盟主",head.Leader,
            category:"盟主",others:league.Members.Keys.Where(id=>id!=head.Id).ToArray());
    }
    static void CancelPair(Sect a,Sect b){
        if(a.Debate?.Target==b.Id)a.Debate=null;
        if(b.Debate?.Target==a.Id)b.Debate=null;
    }
    internal void CheckLeagues(){
        static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)]bool ok){
            if(!ok)throw new InvalidDataException("归属感、联盟或议事记录异常");
        }
        Require(NextLeagueId>0&&Leagues!=null);
        foreach(var p in People)Require(p.Belonging is >=0 and <=100&&(p.WarReturn==0||MemberOf(p)?.Id==p.WarReturn)&&
            (p.Belonging==0||MemberOf(p)!=null));
        var names=new HashSet<string>();
        foreach(var (id,l) in Leagues){
            Require(l!=null&&id==l.Id&&id>0&&id<NextLeagueId&&!string.IsNullOrWhiteSpace(l.Name)&&names.Add(l.Name)&&
                l.Founded>=0&&l.Founded<=Tick&&l.Members is {Count:>=2}&&l.Members.Values.All(n=>n>=0));
            var peers=l.Members.Keys.Select(CourtById).OfType<Sect>().ToArray();
            Require(peers.Length==l.Members.Count&&peers.All(s=>s.LeagueId==id&&Area[s.Site]==Area[peers[0].Site])&&
                (l.Head==0?peers.All(s=>s.Leader==0):peers.Any(s=>s.Id==l.Head&&s.Leader!=0)));
            foreach(var a in peers)foreach(var b in peers)if(a.Id<b.Id)Require(Treaty(a,b)?.Allied==true);
        }
        foreach(var edge in Borders.Where(r=>r.Allied))Require(Sects[edge.A].LeagueId!=0&&Sects[edge.A].LeagueId==Sects[edge.B].LeagueId);
        foreach(var s in Sects.Values){
            Require(s.LeagueId==0||LeagueOf(s)?.Members.ContainsKey(s.Id)==true);
            if(s.Debate is {} d)Require(Enum.IsDefined(d.Action)&&d.Action is not (Policy.Accept or Policy.Aid)&&
                d.Started>=s.Founded&&d.Started<=Tick&&d.Target!=s.Id&&CourtById(d.Target)!=null&&
                (d.Author==s.Leader||s.Elders.Contains(d.Author))&&s.Leader>0&&Get(d.Author)!=null&&d.Reason!=null&&(d.Site==-1||ValidSite(d.Site)));
            if(s.Circle is {} g)Require(s.Elders.Contains(g.Elder)&&g.Since>=s.Founded&&g.Since<=Tick&&g.Friends is {Count:<=20}&&
                g.Friends.All(id=>s.Roster.Contains(id)&&id!=g.Elder&&id!=s.Leader));
        }
    }
}
