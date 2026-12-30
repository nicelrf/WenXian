namespace WenXian.Sim;

public sealed partial class Sect {
    // Site is the current address. Identity, seniority and lineage survive moving the court.
    public int Id,OriginId,Heir,Rival;
    public long DeclinedAt=-1,RivalSince=-1;
    public SortedDictionary<int,long> Joined=[];
}

public sealed record HeirChoice(int Person,int Prestige,int Might,int Backing,double Score,bool Willing);

public sealed partial class World {
    public int NextSectId=1;
    readonly SortedDictionary<int,Sect> ruinedHalls=[];

    public long DeclineLeft(Sect s)=>s.Declining?Math.Max(0,s.DeclinedAt+(long)I("declineYears")*Year-Tick):0;

    internal void ExpireDeclines(){
        if(ruinedHalls.Count==0)return;
        // A changed grace period also applies to a decline already underway.
        List<Sect>? lost=null;
        foreach(var s in ruinedHalls.Values)
            if(DeclineLeft(s)==0)(lost??=[]).Add(s);
        if(lost!=null)foreach(var s in lost)Dissolve(s,"重建期限已过，大殿未复");
    }

    void CheckSuccession(Sect s){
        bool Eligible(int id)=>id==0||s.Roster.Contains(id)&&Get(id) is {Rank:>=1};
        if(s.Founded<0||s.Founded>s.Started||s.Started>Tick||string.IsNullOrWhiteSpace(s.Name)||
            Get(s.Founder)==null&&!Past.ContainsKey(s.Founder)||s.Roster.Count==0||
            s.Joined==null||s.Joined.Count!=s.Roster.Count||s.Joined.Any(t=>!s.Roster.Contains(t.Key)||t.Value<s.Founded||t.Value>Tick)||
            !Eligible(s.Heir)||!Eligible(s.Rival)||!Eligible(s.Leader)||s.DeclinedAt< -1||
            s.Declining!=(s.DeclinedAt>=0)||s.Declining&&(s.DeclinedAt<s.Founded||s.DeclinedAt>Tick)||
            s.Leader==0&&(s.Heir!=0||s.Rival!=0)||s.Leader!=0&&(s.Heir==s.Leader||s.Rival==s.Leader)||
            s.RivalSince< -1||s.RivalSince>Tick||s.Rival!=0&&s.RivalSince<s.Founded||(s.Rival!=0)!=(s.RivalSince>=0))
            throw new InvalidDataException("宗门源流、传位或衰败起讫异常");
        if(s.Declining)ruinedHalls.Add(s.Id,s);
    }

    // No rolls or side effects. The same evaluations serve both the panel and the vacancy.
    static int Regard(Actor voter,int candidate){
        var bond=voter.Links.GetValueOrDefault(candidate);
        int regard=((bond?.Like??0)+(bond?.Trust??0))/2;
        return Math.Clamp(regard+(voter.Teacher==candidate?30:0)+(voter.Friend==candidate?15:0),-100,100);
    }
    string Refusal(Actor p){
        if(p.Devil)return "心魔未平，辞谢掌门之位";
        if(p.Left(Tick)<=1)return "自知余寿无几，辞谢掌门之位";
        if(p.Goal==1&&Disaffection(p)>0)return "眷念山河，对本宗归属未深，辞谢掌门之位";
        return "";
    }
    public List<HeirChoice> Heirs(Sect s){
        if(!s.WildCourt||!Exists(s))return [];
        var eligible=new Dictionary<int,(Actor actor,double strength)>();
        int voters=0;
        double best=0;
        foreach(int id in s.Roster){
            if(id==s.Leader||Get(id) is not {Child:false} a||a.End<=Tick)continue;
            voters++;
            if(a.Rank<1)continue;
            double strength=Might(a);
            best=Math.Max(best,strength);eligible.Add(id,(a,strength));
        }
        if(eligible.Count==0)return [];
        // Iterate known ties, never build a quadratic member-by-candidate matrix.
        var backing=new Dictionary<int,int>();
        foreach(int id in s.Roster){
            if(id==s.Leader||Get(id) is not {} voter||voter.End<=Tick)continue;
            void Count(int candidate){
                if(candidate==id||!eligible.ContainsKey(candidate))return;
                backing[candidate]=backing.GetValueOrDefault(candidate)+Regard(voter,candidate);
            }
            foreach(int other in voter.Links.Keys)Count(other);
            if(!voter.Links.ContainsKey(voter.Teacher))Count(voter.Teacher);
            if(voter.Friend!=voter.Teacher&&!voter.Links.ContainsKey(voter.Friend))Count(voter.Friend);
        }
        int wp=I("heirPrestige"),wm=I("heirMight"),wb=I("heirBacking");
        List<HeirChoice> choices=[];
        foreach(var (id,(p,strength)) in eligible){
            int years=(int)Math.Min(40,(Tick-s.Joined[id])/Year);
            int prestige=years+(s.Elders.Contains(id)?30:0)+Math.Min(30,p.Pupils.Count(s.Roster.Contains)*6);
            int support=Math.Max(0,backing.GetValueOrDefault(id))/Math.Max(1,voters-1);
            int power=(int)Math.Round(strength*100/Math.Max(1,best));
            double score=(prestige*wp+power*wm+support*wb)/(double)(wp+wm+wb);
            choices.Add(new(id,prestige,power,support,score,Refusal(p)==""));
        }
        return choices.OrderByDescending(x=>x.Score).ThenBy(x=>s.Joined[x.Person]).ThenBy(x=>x.Person).ToList();
    }
    public bool Designate(Sect s,int person){
        if(!s.WildCourt||!Exists(s)||Get(s.Leader) is not {} leader||s.Heir==person||person==s.Leader||
            person!=0&&(!s.Roster.Contains(person)||Get(person) is not {Rank:>=1} h||h.End<=Tick))return false;
        string decision=person==0?"撤回对"+Who(s.Heir)+"的传位之命":"指定"+Who(person)+"为下任宗主";
        s.Heir=person;
        FactOf(leader,Deed.Membership,decision,person,personal:true);
        CourtEvent(s,s.Name+"宗主"+leader.Name+decision,s.Leader);
        return true;
    }

    void ForgetOffice(Sect s,Actor p,bool deceased){
        if(s.Gift?.Envoy==p.Id)ReturnGift(s,deceased?"使者身故":"使者离宗");
        if(s.SiteWork?.Builder==p.Id)StandDown(s,p,deceased);
        p.Belonging=0;p.WarReturn=0;
        if(s.Debate?.Author==p.Id)s.Debate=null;
        if(s.Circle?.Elder==p.Id)s.Circle=null;
        s.Circle?.Friends.Remove(p.Id);
        EndSeat(s,p,deceased?"身故":"离宗");
        s.Excluded.Remove(p.Id);s.Due.Remove(p.Id);s.Refusals.Remove(p.Id);s.Orders.Remove(p.Id);
        s.Roster.Remove(p.Id);s.Elders.Remove(p.Id);s.Joined.Remove(p.Id);s.Service.Remove(p.Id);
        if(p.Id==s.Heir){
            CourtEvent(s,s.Name+"原定继承人"+p.Name+(deceased?"先故":"离宗")+"，传位之命失效",p.Id);
            s.Heir=0;
        }
        if(p.Id==s.Rival)ClearDispute(s);
        if(p.TaskMine>=0){p.TaskMine=-1;p.Guard=p.Seize=false;}
        foreach(var v in Mines.Values)if(v.Guards.Remove(p.Id))v.WatchUntil.Remove(p.Id);
    }
    void LostMember(Sect s,Actor p){
        ForgetOffice(s,p,true);
        bool lostHead=p.Id==s.Leader;
        if(lostHead){
            s.Leader=0;ClearDispute(s);
        }
        if(s.Roster.Count==0){Dissolve(s,"门人尽逝");return;}
        if(lostHead&&!ElectSuccessor(s)){
            if(s.SiteWork is {Builder:>0} job&&Get(job.Builder) is {} worker)StandDown(s,worker);
            NewChancellor(s);CourtEvent(s,s.Name+"暂无愿意接掌的筑基门人，暂缓营建",category:"空位");
        }
    }
    bool ElectSuccessor(Sect s){
        var choices=Heirs(s);
        int designated=s.Heir;s.Heir=0;
        var named=choices.FirstOrDefault(c=>c.Person==designated);
        if(designated!=0&&named is not {Willing:true}){
            if(named!=null&&Get(designated) is {} p){
                string text=Refusal(p);
                FactOf(p,Deed.Refusal,text,personal:true);
                if(!p.Devil&&p.Left(Tick)>1)Shape(p,Experience.Conviction,"淡泊","宁愿远游，辞谢"+s.Name+"掌门之位",2);
                CourtEvent(s,s.Name+"继承人"+p.Name+text,p.Id);
            }else CourtEvent(s,s.Name+"原定继承人"+Who(designated)+"已无法继位",designated);
        }
        var choice=named is {Willing:true}?named:choices.FirstOrDefault(c=>c.Willing);
        if(choice==null)return false;
        var leader=Get(choice.Person)!;
        SeatLeader(s,leader,choice==named?"奉先命":"经门人推举");
        if(s.Roster.Count<3)return true;
        // Tally all the disputed candidacies in a single pass over existing links.
        // The same preference test is repeated later, before anyone leaves.
        var support=new Dictionary<int,int>();
        foreach(int id in s.Roster){
            if(id==s.Leader||Get(id) is not {} voter||voter.End<=Tick||voter.Devil)continue;
            void Vote(int candidate){
                if(candidate==id||candidate==s.Leader||candidate<=0||!s.Roster.Contains(candidate))return;
                if(Preference(voter,candidate,s.Leader)>0)
                    support[candidate]=support.GetValueOrDefault(candidate)+1;
            }
            foreach(int other in voter.Links.Keys)Vote(other);
            if(!voter.Links.ContainsKey(voter.Teacher))Vote(voter.Teacher);
        }
        foreach(var c in choices){
            if(c==choice||!c.Willing||Get(c.Person) is not {} other||!Dissents(other,leader))continue;
            if(support.GetValueOrDefault(other.Id)<RequiredFollowers(s))continue;
            s.Rival=other.Id;s.RivalSince=Tick;
            FactOf(other,Deed.Membership,"不服"+leader.Name+"接掌"+s.Name+"，欲另立门户",leader.Id,personal:true);
            CourtEvent(s,s.Name+"门人"+other.Name+"不服"+leader.Name+"继位，门内生隙",other.Id);
            break;
        }
        return true;
    }
    static void ClearDispute(Sect s){s.Rival=0;s.RivalSince=-1;}
    bool Dissents(Actor challenger,Actor leader){
        var n=challenger.Temper;
        double dissent=Ambition(challenger)+Disaffection(challenger)-Regard(challenger,leader.Id)
            +BlendNature(0,.20*(50-n.Loyalty)+.12*(n.Independence-50));
        return dissent>=40&&challenger.End>Tick;
    }
    static int RequiredFollowers(Sect s)=>Math.Clamp((s.Roster.Count+3)/4,1,20);
    int Preference(Actor voter,int claimant,int leader){
        int regard=Regard(voter,claimant),preference=regard-Regard(voter,leader)+Disaffection(voter);
        double threshold=15+BlendNature(0,.20*(voter.Temper.Loyalty-50));
        return regard>=30&&preference>=threshold?preference:0;
    }
    List<Actor> Followers(Sect s,Actor challenger){
        var supporters=new List<(Actor person,int preference)>();
        foreach(int id in s.Roster){
            if(id==challenger.Id||id==s.Leader||Get(id) is not {} p||p.End<=Tick||p.Devil)continue;
            int preference=Preference(p,challenger.Id,s.Leader);
            if(preference>0)supporters.Add((p,preference));
        }
        return supporters.OrderByDescending(x=>x.preference).ThenBy(x=>x.person.Id).Select(x=>x.person).ToList();
    }
    void ReviewCourt(Sect s,Actor leader){
        if(s.Heir==0&&(leader.Left(Tick)<=10||leader.Goal==3)){
            // Only personal nominations are subject to favouritism. Vacancy
            // scores, refusal reasons and an explicit designation stay intact.
            var next=Heirs(s).Where(c=>c.Willing)
                .MaxBy(c=>c.Score+Patronage(leader)*(Regard(leader,c.Person)*.2+(leader.Pupils.Contains(c.Person)?10:0)));
            if(next!=null)Designate(s,next.Person);
        }
        if(s.Rival==0)return;
        var challenger=Get(s.Rival)!;
        var willing=Followers(s,challenger);
        if(!Dissents(challenger,leader)||willing.Count<RequiredFollowers(s)){
            CourtEvent(s,s.Name+"门内争位之议渐息，"+challenger.Name+"放弃另立门户",s.Rival);
            ClearDispute(s);return;
        }
        if(IsPossessed(challenger)||Tick-s.RivalSince<I("splitYears")*Year||!Free(challenger)||InCampaign(challenger)||challenger.Plan!=null||challenger.Available<1000)return;
        var group=willing.Where(p=>!IsPossessed(p)&&Free(p)&&!InCampaign(p)&&p.Plan==null&&CanMessage(challenger,p.Site)).Take(20).ToArray();
        if(group.Length<RequiredFollowers(s))return;
        if(FoundingRoom(Area[challenger.Site],Cell(challenger.Site))&&FreeCourtSquare(Area[challenger.Site],Cell(challenger.Site))&&
           OpenCourt(challenger,parent:s,followers:group))return;
        int site=ChooseCourtSite(challenger);
        if(site>=0)Go(challenger,site,"与同道相约，另觅山门");
    }
}
