namespace WenXian.Sim;

public sealed record AidTotal(int Sect,int Sent,int Fallen,long Coins,long Goods);
public sealed class AlliedForce {
    public List<int> Fighters=[];
    public bool Fought,Protection;
    public int Limit;
    public int Fallen;
    public long Coins,Goods;
}
public sealed partial class Campaign {
    public SortedDictionary<int,AlliedForce> Aid=[];
    public SortedSet<int> Declined=[];
    public bool Participates(int court)=>Attacks(court)||court==Defender||Aid.ContainsKey(court);
    public int HomeCourt(int who){
        if(SideA.Contains(who)){
            foreach(var (id,wing) in Wings)if(wing.Fighters.Contains(who))return id;
            return Attacker;
        }
        foreach(var (id,f) in Aid)if(f.Fighters.Contains(who))return id;
        return Defender;
    }
    public int AlliedCount()=>Aid.Values.Sum(f=>f.Fighters.Count);
    public AidTotal[] Allies()=>Aid.Select(k=>new AidTotal(k.Key,k.Value.Fighters.Count,k.Value.Fallen,k.Value.Coins,k.Value.Goods)).ToArray();
}
public sealed partial class World {
    public string AidBlock(Sect s,Campaign c){
        string block=JoinBlock(s,c,false);if(block!="")return block;
        var target=CourtById(c.Defender)!;
        if(target.Charter?.Patron!=s.Id&&(s.LeagueId==0||target.LeagueId!=s.LeagueId))return "只能援助遇袭盟宗或附庸";
        if(c.AlliedCount()>=24)return "援军已满";
        return "";
    }
    IEnumerable<Actor> Reinforcements(Sect s,Campaign c)=>s.Roster.Select(Get).OfType<Actor>()
        .Where(p=>ReadyReserve(c,p)&&OpenShop(p)&&p.Plan==null&&(p.Site==WarPost(c,p)||Next(p,WarPost(c,p))>=0))
        .OrderByDescending(Might).ThenBy(p=>p.Id);
    public bool SendAid(Sect s,Campaign c)=>Deploy(s,c,true);
    bool Deploy(Sect s,Campaign c,bool forced){
        if(AidBlock(s,c)!="")return false;
        var defender=CourtById(c.Defender)!;
        var edge=Treaty(s,defender)!;
        var ready=Reinforcements(s,c).ToArray();
        if(ready.Length==0)return false;
        bool protection=defender.Charter?.Patron==s.Id;
        if(!forced&&(Get(s.Leader) is not {} chief||IsPossessed(chief)||
            Opinion(s,chief,defender,Policy.Aid)<(protection?-24:0))){
            if(c.Declined.Add(s.Id))AdjustTrust(edge,-20);
            return false;
        }
        var against=forced?[]:Opposition(s,defender,Policy.Aid);
        var unit=new AlliedForce{Limit=I("leagueCall"),Protection=protection};
        foreach(var p in ready){
            if(!forced&&p.Id!=s.Leader&&!AnswersCall(c,s,p,true))continue;
            unit.Fighters.Add(p.Id);
            if(unit.Fighters.Count>=Math.Min(24-c.AlliedCount(),I("leagueCall")))break;
        }
        if(unit.Fighters.Count==0){c.Declined.Add(s.Id);return false;}
        c.Aid.Add(s.Id,unit);c.SideB.AddRange(unit.Fighters);c.Declined.Remove(s.Id);
        RecallGifts(s,"宗门援战");
        if(LeagueOf(s) is {} group&&group.Id==defender.LeagueId)group.Members[s.Id]++;
        if(protection)defender.Charter!.Defenses++;
        RecordColumn(c,s,defender,unit,protection?"护卫附庸":"应援守山");
        AdjustTrust(edge,12);
        Overruled(against);
        return true;
    }
    void CallLeague(Campaign c,Sect b){
        var league=LeagueOf(b);
        if(league==null&&b.Charter==null)return;
        var peers=league?.Members.Keys.OrderByDescending(id=>id==league.Head).ThenBy(id=>id).AsEnumerable()??[];
        if(b.Charter is {} oath)peers=peers.Prepend(oath.Patron).Distinct();
        foreach(int id in peers){
            if(id==b.Id||c.Aid.ContainsKey(id)||c.Declined.Contains(id)||CourtById(id) is not {} s||WarOf(s)!=null)continue;
            // A quick message can outrun a courier. Fighters always walk or fly their own route.
            double steps=Math.Sqrt(Maps[Area[b.Site]].DistanceSquared(Cell(b.Site),Cell(s.Site)));
            long delay=Get(b.Leader) is {} chief&&CanMessage(chief,s.Site)?1:1+(long)Math.Ceiling(steps/3);
            if(Tick>=c.Start+delay)Deploy(s,c,false);
        }
    }
    bool ValidSupport(Campaign c,HashSet<int> used){
        if(c.Aid==null||c.Declined==null||c.Aid.Count>24||c.Declined.Any(id=>!Dynasties.ContainsKey(id)||c.Participates(id)))return false;
        var ids=new HashSet<int>();
        int deaths=0;
        foreach(var (id,f) in c.Aid){
            if(!used.Add(id)||!Dynasties.ContainsKey(id)||f==null||f.Fighters is not {Count:>=1 and <=24}||
                f.Fallen<0||f.Fallen>f.Fighters.Count||f.Coins<0||f.Goods<0||
                f.Limit is <1 or >24||f.Fighters.Count>f.Limit||
                CourtById(id) is {} s&&(f.Protection?CourtById(c.Defender)?.Charter?.Patron!=id:
                    s.LeagueId==0||s.LeagueId!=CourtById(c.Defender)?.LeagueId)||
                !f.Fighters.All(who=>ids.Add(who)&&c.SideB.Contains(who)))return false;
            deaths+=f.Fallen;
        }
        return ids.Count<=24&&deaths<=c.Deaths-c.LostA&&c.Deaths-c.LostA-deaths<=c.SideB.Count-ids.Count;
    }
}
