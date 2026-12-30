namespace WenXian.Sim;

public enum Policy { Invite,Accept,Leave,War,Aid,Peace }
public sealed record Proposal(Policy Action,int Author,int Target,long Started,string Reason,int Site=-1);

public sealed partial class World {
    // Each row follows Lore.Types. An elder can sponsor an idea the chief dislikes.
    static readonly int[,] Bent={
        // 邀盟  应邀 退盟 宣战 援盟 议和
        {  10,   8,  -5,   6,   3,   7 }, // INTJ
        { -15, -10,  13, -16,  -8,  12 },
        {  22,   9,  -3,  27,  12, -15 },
        {  16,   5,  17,  14,  -3,   3 },
        {  14,  19, -14, -23,  17,  29 },
        {  -4,   6,   4, -28,  12,  24 },
        {  26,  24, -20, -12,  30,  16 },
        {  25,  20,   6,   1,  14,   8 },
        {   3,   9, -23,  -8,  24,   9 },
        {   7,  14, -18, -27,  20,  19 },
        {  12,   8,  -8,  17,  15,   1 },
        {  23,  25, -21, -14,  27,  18 },
        { -12,  -6,   9,  10,  -6,   5 },
        {  -9,   2,   5, -22,   4,  15 },
        {   2,  -2,  19,  30,  -9, -21 },
        {  17,  18,   8,   5,  19,   6 }
    };
    public static string PolicyName(Policy kind)=>kind switch{
        Policy.Invite=>"结盟",Policy.Accept=>"应邀",Policy.Leave=>"退盟",Policy.War=>"宣战",Policy.Aid=>"援战",_=>"议和"
    };
    IEnumerable<Actor> CouncilSeats(Sect s)=>s.Elders.Order().Select(Get).OfType<Actor>()
        .Where(e=>e.Id!=s.Leader&&e.End>Tick&&MemberOf(e)==s);
    // Use the same -30..30 scale as Bent, with neutral temperaments near the
    // centre of each policy column. Trust in this particular court is separate.
    static double PolicyBent(Actor p,Policy kind){
        var n=p.Temper;
        return kind switch{
            Policy.Invite=>  7+.30*(n.Social-50)+.16*(n.Trust-50),
            Policy.Accept=>  9+.26*(n.Trust-50)+.16*(50-n.Independence),
            Policy.Leave=>  -2-.28*(n.Loyalty-50)-.12*(n.Trust-50)+.16*(n.Independence-50),
            Policy.War=>    -3+.12*(n.Courage-50)+.12*(n.Drive-50)+.06*(n.Authority-50)-.24*(n.Mercy-50),
            Policy.Aid=>    10+.16*(n.Giving-50)+.14*(n.Loyalty-50)+.06*(n.Courage-50)+.04*(n.Honesty-50),
            _=>              8+.28*(n.Mercy-50)-.16*(n.Drive-50)
        };
    }
    public double Opinion(Sect s,Actor p,Sect other,Policy kind){
        var edge=Treaty(s,other);
        double affinity=Math.Clamp((edge?.Trust??0)*.25+Regard(p,other.Leader)*.20,-32,32);
        double duty=(p.Belonging-60)*.16;
        double ambition=(Ambition(p)-30)*.28;
        double distance=Math.Min(23,Math.Sqrt(Maps[Area[s.Site]].DistanceSquared(Cell(s.Site),Cell(other.Site)))/5);
        double stress=(s.Declining?22:0)+(Austerity(s)?7:0)+Math.Min(6,s.Due.Count);
        var threat=kind==Policy.Aid&&WarOf(other) is {} c?CourtById(c.Attacker)??other:other;
        double balance=kind is Policy.War or Policy.Aid or Policy.Peace?
            Math.Clamp(9*Math.Log2((1+SectPower(s))/(1+SectPower(threat))),-19,19):0;
        return BlendNature(Bent[p.Type,(int)kind],PolicyBent(p,kind))+(kind switch{
            Policy.Invite=>affinity+stress*.4-distance*.4-10,
            Policy.Accept=>affinity+stress*.3-distance*.3-4,
            Policy.Leave=>-affinity-duty-14,
            Policy.War=>ambition+balance-affinity-stress+Math.Min(16,(edge?.Disputes??0)*4)-distance*.3-12+(C("warWill")-100)*.32,
            Policy.Aid=>affinity+duty+balance-distance-stress+Math.Min(6,s.Roster.Count)-3,
            _=>affinity*.4-balance+stress-ambition-6
        });
    }
    bool ChiefApproves(Sect s,Sect other,Policy kind)=>Get(s.Leader) is {} p&&p.End>Tick&&Opinion(s,p,other,kind)>=0;
    // Snapshot opinions before the treaty, payment or mobilization changes the facts.
    Actor[] Opposition(Sect s,Sect other,Policy kind){
        var elders=CouncilSeats(s).ToArray();
        return elders.Length>=2&&elders.All(p=>Opinion(s,p,other,kind)<0)?elders:[];
    }
    void Overruled(Actor[] elders){
        foreach(var p in elders){
            Attach(p,-I("dissentLoss"));
            React(p,"诸位长老都已劝过，宗主终究还是一意孤行。",ThoughtKind.TurningPoint);
        }
    }
    internal bool Suggest(Sect s,Sect target,Policy kind,string why,int site=-1){
        if(s.Debate!=null||Get(s.Leader) is not {} chief||chief.End<=Tick||Get(target.Leader)==null||
            s==target||Area[s.Site]!=Area[target.Site]||kind==Policy.War&&(I("warWill")==0||WarBlock(s,target)!="")||
            kind==Policy.Invite&&(Treaty(s,target)?.InviteAfter>Tick||LeagueBlock(s,target)!=""))return false;
        var author=CouncilSeats(s).Prepend(chief).OrderByDescending(p=>Opinion(s,p,target,kind)).First();
        if(Opinion(s,author,target,kind)<0)return false;
        s.Debate=new(kind,author.Id,target.Id,Tick,why,site);
        React(author,kind switch{
            Policy.Invite=>"若与"+target.Name+"结盟，往后守山也有个照应。",
            Policy.Leave=>"与"+target.Name+"同在一盟，怕是难再同心了。",
            Policy.War=>"与"+target.Name+"的争端拖不得，我想请同门备战。",
            _=>"再争下去只会伤了门人，该与"+target.Name+"讲和了。"
        });
        return true;
    }
    internal bool ResolveProposal(Sect s){
        if(s.Debate is not {} d||Tick-d.Started<Month*I("schemeMonths"))return false;
        s.Debate=null;
        if(CourtById(d.Target) is not {} t||Get(t.Leader)==null||Get(d.Author) is not {} author||
            author.End<=Tick||author.Id!=s.Leader&&!s.Elders.Contains(author.Id)||Opinion(s,author,t,d.Action)<0||
            !ChiefApproves(s,t,d.Action))return false;
        var against=Opposition(s,t,d.Action);
        Actor[] remote=[];
        bool done;
        switch(d.Action){
            case Policy.Invite:
                if(LeagueBlock(s,t)!="")return false;
                // The league head must approve an application or sponsor an invitation.
                var host=LeagueOf(s)??LeagueOf(t);
                var head=host==null?null:CourtById(host.Head);
                if(Treaty(s,t)?.InviteAfter>Tick)return false;
                if(head!=null&&head!=s&&head!=t&&!ChiefApproves(head,s.LeagueId==0?s:t,Policy.Accept)){
                    DeclineInvite(s,t,head);return false;
                }
                if(!ChiefApproves(t,s,Policy.Accept)){DeclineInvite(s,t,t);return false;}
                remote=Opposition(t,s,Policy.Accept);
                var consent=head!=null&&head!=s&&head!=t?Opposition(head,s.LeagueId==0?s:t,Policy.Accept):[];
                done=Pact(s,t,true);
                if(done)Overruled(consent);
                break;
            case Policy.Leave:done=s.LeagueId!=0&&s.LeagueId==t.LeagueId&&LeaveLeague(s);break;
            case Policy.War:
                if(I("warWill")==0||WarBlock(s,t)!=""||d.Reason==OldGrudge&&!CanReopen(Treaty(s,t)))return false;
                if(d.Reason=="边界重叠"&&!s.Claims.Overlaps(t.Land))return false;
                if(d.Site>=0&&!Mines.Values.Any(m=>m.Mouth==d.Site&&m.Flags.Contains(t.Site)))return false;
                if(Mediate(s,t,d.Reason))return false;
                done=DeclareWar(s,t,d.Reason,d.Site);break;
            case Policy.Peace:
                if(!ChiefApproves(t,s,Policy.Peace))return false;
                remote=Opposition(t,s,Policy.Peace);
                if(WarOf(s) is {} war&&war.Attacker==s.Id&&war.Defender==t.Id){
                    var edge=Treaty(s,t)!;edge.Disputes=0;AdjustTrust(edge,15);
                    CloseWar(war,"两宗议和，各自撤兵");done=true;
                }else done=MakeAmends(s,t,30);
                break;
            default:return false;
        }
        if(!done)return false;
        Overruled(against);Overruled(remote);return true;
    }
    internal void ReviewPolicies(){
        if(Tick%Year==0)EaseDisputes();
        ReviewCharters();
        foreach(var s in Sects.Values.ToArray()){
            if(Get(s.Leader) is not {} leader||leader.End<=Tick||IsPossessed(leader))continue;
            ReviewCircle(s,leader);
            if(s.Declining&&s.LeagueId==0&&s.Debate==null&&Tick%Year==0&&WarOf(s)==null){
                var friend=Sects.Values.Where(t=>t!=s&&Area[t.Site]==Area[s.Site]&&CanMessage(leader,t.Site)&&LeagueBlock(s,t)=="")
                    .MaxBy(t=>Regard(leader,t.Leader)+(Treaty(s,t)?.Trust??0));
                if(friend!=null)Suggest(s,friend,Policy.Invite,"山门待复");
            }
            if(s.Debate!=null){ResolveProposal(s);continue;}
            if(WarOf(s) is {} c&&s.Id==c.Attacker&&Tick>c.CallUntil&&(c.LostA>0||c.WinsB>c.WinsA))
                Suggest(s,CourtById(c.Defender)!,Policy.Peace,"鏖战不利");
        }
    }
}
