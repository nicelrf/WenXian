using WenXian.Sim;
using static WenXian.Sim.World;

internal static class LeagueTests {
    const int N=128,Mid=64*N+64;
    static int[] Nature(params string[] names)=>names.Select(name=>Array.FindIndex(Natures,n=>n.Name==name)).Order().ToArray();
    internal static World SetUp(Rules rules){
        var map=Region.Generate(315,0,N,N,pixels:Enumerable.Repeat((byte)1,N*N).ToArray());
        var config=new Dictionary<string,double>(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["risk"]=0,
            ["insight"]=0,["warKill"]=0,["warParty"]=2,["leagueCall"]=1,["warMuster"]=4,["warDuration"]=6,
            ["duelForce"]=1,["evadeWill"]=0,["splitYears"]=1
        };
        var w=new World(761,0,rules,config,[map]);
        foreach(int cell in new[]{Mid-28,Mid+28,Mid+25*N,Mid-25*N,Mid+28*N+28}){
            var p=Born(w,cell,6);p.Stones=5000;
            if(!w.FoundSect(p))throw new Exception("league court");
            var s=w.Leads(p)!;
            if(!w.MoveMaterial(s,p,5,true,3000))throw new Exception("league vault");
            for(int j=0;j<2;j++){
                var q=Born(w,cell+1,5);
                if(!w.Admit(s,q))throw new Exception("league elder");
                s.Elders.Add(q.Id);
            }
        }
        w.Reindex();return w;
    }
    static Actor Born(World w,int cell,int type){
        var p=w.SpawnAt(0,cell,new BirthPlan{Type=type,NatureIds=Nature(type==6?"真诚":"深沉"),Roots=1,Goal=0});
        w.PlanPath(p,Discipline.Body);w.Promote(p,true);
        p.Until=Year*5;w.SetConsignment(p,false);return p;
    }
    public static void RepeatedWars(Rules rules,Action<bool,string> check){
        var w=SetUp(rules);
        w.Pact(w.CourtById(2)!,w.CourtById(3)!,true);
        w.Pact(w.CourtById(2)!,w.CourtById(4)!,true);
        w.Pact(w.CourtById(1)!,w.CourtById(5)!,true);
        for(int i=0;i<5;i++){
            var a=w.CourtById(1)!;var b=w.CourtById(2)!;
            if(w.Treaty(a,b) is {} edge&&edge.PeaceUntil>w.Tick)w.Advance(edge.PeaceUntil-w.Tick);
            check(w.DeclareWar(a,b,"争地",w.Locate(0,Mid)),"legal declaration after previous truce");
            var war=w.Campaigns.Single(c=>c.Attacker==a.Id);
            w.Advance(30);
            var clone=Storage.Decode(Storage.Encode(w),rules);
            w.Advance(war.End-w.Tick+Year);clone.Advance(w.Tick-clone.Tick);
            check(w.WarOf(b)==null&&Storage.Hash(w)==Storage.Hash(clone),"real settlement and a year of recovery agree after reload");
            var outcome=w.Annals.Single(e=>e.Campaign==war.Id&&e.War!=null).War!;
            Console.WriteLine($"war {war.Id} sent {outcome.Attackers} vs {outcome.Defenders} allies {outcome.Aid.Length} bouts {war.Bouts}");
            w=Storage.Decode(Storage.Encode(w),rules);
        }
        check(w.Annals.Count(e=>e.War?.Aid.Length>0)>=2,"the same alliance can redeploy after a war");
    }
    public static void Run(Rules rules,Action<bool,string> check){
        World Clone(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Reject(World w){
            try{Clone(w);return false;}catch(InvalidDataException){return true;}
        }
        var template=SetUp(rules);
        {
            var w=Clone(template);
            var a=w.CourtById(1)!;var b=w.CourtById(2)!;var c=w.CourtById(3)!;
            check(w.Pact(a,b,true)&&w.Pact(a,c,true)&&w.LeaveLeague(a),"three courts elect a new head after a departure");
            int elected=w.Annals.Count(e=>e.Category=="盟主");
            check(elected==1&&new[]{b.Id,c.Id}.All(id=>w.Chronicle(court:id).Count(e=>e.Category=="盟主")==1),
                "both remaining allies see the first election");
            foreach(int person in b.Roster.OrderBy(i=>i==b.Leader).ToArray())w.Die(w.Get(person)!,"寿元已尽");
            var saved=Clone(w);
            bool Once(int id,string tag)=>saved.Chronicle(court:id).Count(e=>e.ForeignAffair()&&e.Category==tag)==1;
            check(saved.CourtById(b.Id)==null&&new[]{b.Id,c.Id}.All(id=>Once(id,"入盟")&&Once(id,"退盟")&&Once(id,"盟主")&&Once(id,"盟散")),
                "surviving and extinct members retain the same four treaty events across load");
            check(!saved.Chronicle(court:a.Id).Any(e=>e.Category=="盟主")&&!saved.Chronicle(court:4).Any(e=>e.Category=="退盟")&&saved.Annals.Count(e=>e.Category=="退盟")==1,
                "league history uses membership at the time without duplicates or unrelated courts");
        }
        {
            var w=Clone(template);var a=w.CourtById(1)!;var b=w.CourtById(2)!;
            var chief=w.Get(a.Leader)!;chief.Type=2;
            double[] Votes()=>Enum.GetValues<Policy>().Select(k=>w.Opinion(a,chief,b,k)).ToArray();
            chief.NatureIds=Nature("善良");var kind=Votes();
            chief.NatureIds=Nature("邪恶");var cruel=Votes();
            check(kind[(int)Policy.War]<0&&cruel[(int)Policy.War]>0&&kind[(int)Policy.Peace]>cruel[(int)Policy.Peace],
                "same chief and same courts, mercy reverses the war vote and increases the willingness to make peace");
            var proposal=Clone(w);var home=proposal.CourtById(a.Id)!;var target=proposal.CourtById(b.Id)!;
            var sponsor=proposal.Get(home.Leader)!;
            sponsor.NatureIds=Nature("善良");
            check(!proposal.Suggest(home,target,Policy.War,"旧怨")&&home.Debate==null,"a merciful chief declines to open a war proposal");
            sponsor.NatureIds=Nature("邪恶");
            check(proposal.Suggest(home,target,Policy.War,"旧怨")&&home.Debate?.Author==sponsor.Id,"a cruel chief brings the same grievance to a vote");
            var ids=Nature("邪恶","贪婪","霸道");
            var separate=ids.Select(id=>{chief.NatureIds=[id];return Votes();}).ToArray();
            chief.NatureIds=ids;
            var combined=Votes();
            check(combined[(int)Policy.War]>separate.Max(v=>v[(int)Policy.War])&&
                combined[(int)Policy.Peace]<separate.Min(v=>v[(int)Policy.Peace]),
                "the combination reinforces the strongest individual case for war and weakens the case for peace");
            w.Apply(rules,new(w.Config){["natureWeight"]=0});var byType=Votes();
            chief.NatureIds=Nature("善良","深沉","好胜");
            check(byType.SequenceEqual(Votes()),"zero nature leaves all six votes independent of nature");
            chief.NatureIds=ids;
            w.Apply(rules,new(w.Config){["natureWeight"]=100});var byNature=Votes();
            chief.Type=14;
            check(byNature.SequenceEqual(Votes())&&combined.Select((score,i)=>Math.Abs(score-.6*byType[i]-.4*byNature[i])<1e-8).All(x=>x),
                "all six default opinions interpolate personality while retaining the exact political situation");
        }
        {
            var w=Clone(template);var a=w.CourtById(1)!;var b=w.CourtById(2)!;
            var chief=w.Get(a.Leader)!;var elders=a.Elders.Select(id=>w.Get(id)!).ToArray();
            check(chief.Belonging==80&&elders.All(p=>p.Belonging==60),"independent founding and admission loyalty");
            int before=elders[0].Belonging;
            a.Stones=0;w.ReviewLoyalty(a);
            check(elders[0].Belonging==before,"austerity is not arrears");
            a.Due[elders[0].Id]=5;w.ReviewLoyalty(a);
            check(elders[0].Belonging<before&&elders[1].Belonging==before,"only actual debts affect the unpaid elder");
            var patterns=new HashSet<string>();
            for(int i=0;i<16;i++){
                chief.Type=i;
                patterns.Add(string.Join(",",Enum.GetValues<Policy>().Select(k=>w.Opinion(a,chief,b,k))));
            }
            check(patterns.Count==16,"six diplomatic choices have sixteen distinct personality profiles");
            chief.Type=2;chief.NatureIds=Nature("好胜");chief.Goal=3;
            check(w.Opinion(a,chief,b,Policy.War)>0&&elders.All(p=>w.Opinion(a,p,b,Policy.War)<0),"chief and elders can disagree on the same facts");
            int[] loyalty=elders.Select(p=>p.Belonging).ToArray();
            check(w.DeclareWar(a,b)&&w.EndWar(w.WarOf(a)!)&&elders.Select(p=>p.Belonging).SequenceEqual(loyalty),
                "direct mandate bypasses votes and resentment");
            check(!w.DeclareWar(a,b),"a mandate still respects the truce");
        }
        foreach(var policy in Enum.GetValues<Policy>()){
            var w=Clone(template);var a=w.CourtById(1)!;var b=w.CourtById(2)!;var c=w.CourtById(3)!;
            int opposite=policy switch{Policy.Invite or Policy.Accept=>1,Policy.Leave=>6,Policy.War=>5,_=>14};
            int pro=policy switch{Policy.Leave=>14,Policy.Peace=>4,Policy.War=>2,_=>6};
            var chief=w.Get(a.Leader)!;chief.Type=pro;
            chief.NatureIds=Nature(policy switch{Policy.Leave=>"薄情",Policy.Peace=>"善良",Policy.War=>"邪恶",_=>"真诚"});
            foreach(int id in a.Elders){
                var elder=w.Get(id)!;elder.Type=opposite;
                elder.NatureIds=Nature(policy switch{Policy.Leave=>"忠义",Policy.Aid=>"自私",Policy.War=>"善良",Policy.Peace=>"邪恶",_=>"深沉"});
            }
            if(policy==Policy.Aid||policy==Policy.Leave)w.Pact(b,a,true);
            if(policy==Policy.Leave)w.Treaty(a,b)!.Trust=-60;
            if(policy==Policy.Aid){
                check(w.DeclareWar(c,b,"争地",w.Locate(0,Mid)),"allied vote fixture");w.Advance(25);
                check(w.WarOf(a)?.Aid.ContainsKey(a.Id)==true,"urgent aid decides without a monthly delay");
            }else{
                check(policy==Policy.Accept?w.Suggest(b,a,Policy.Invite,"守望相助"):w.Suggest(a,b,policy,"旧怨"),"open "+policy);
                w.Advance(w.I("schemeMonths")*Month);
            }
            check(a.Elders.Count==2&&a.Elders.All(id=>w.Get(id)!.Belonging==50),"unanimous penalty applies once to "+policy);
        }
        for(int mode=0;mode<5;mode++){
            var w=Clone(template);var a=w.CourtById(1)!;var b=w.CourtById(2)!;
            var chief=w.Get(a.Leader)!;var elders=a.Elders.Select(id=>w.Get(id)!).ToArray();
            if(mode==1)a.Elders.Remove(elders[1].Id);
            if(mode is 2 or 3){elders[1].Type=6;elders[1].NatureIds=Nature("真诚");}
            if(mode==3)chief.Type=1;
            check(w.Suggest(a,b,Policy.Invite,"共御外敌")&&a.Debate?.Author==(mode==3?elders[1].Id:chief.Id),"chief or elder initiates a real proposal");
            if(mode==4)w.Die(chief,"宗主更替");
            w.Advance(Month);w=Clone(w);a=w.CourtById(1)!;
            check(a.LeagueId==0,"pending motion cannot act prematurely");
            w.Advance(Month*(w.I("schemeMonths")-1));
            check((a.LeagueId!=0)==(mode<3)&&a.Debate==null&&elders.All(e=>w.Get(e.Id)?.Belonging==(mode==0?50:a.Leader==e.Id?68:60)),
                "only enacted unanimous dissent costs ten once, case "+mode);
            w.Advance(Month);check(w.Get(elders[0].Id)?.Belonging==(mode==0?50:a.Leader==elders[0].Id?68:60),"no repeated monthly penalty");
        }
        {
            var w=Clone(template);var a=w.CourtById(1)!;var b=w.CourtById(2)!;var c=w.CourtById(3)!;
            var d=w.CourtById(4)!;var e=w.CourtById(5)!;
            check(w.Pact(b,c,true)&&w.Pact(d,c,true)&&w.Pact(a,e,true)&&!w.Pact(a,b,true)&&!w.DeclareWar(b,d),
                "exclusive multi-court alliances protect every member");
            var l=w.LeagueOf(c)!;
            check(l.Head==b.Id&&l.Members.Count==3&&w.Treaty(c,d)!.Allied,"initiator presides over all peers");
            l.Members[c.Id]=10;
            w.Die(w.Get(b.Leader)!,"换任");
            check(l.Head==c.Id&&l.Members.Count==3,"chief death triggers a fresh alliance election");
            check(w.LeaveLeague(c)&&l.Head!=c.Id&&l.Members.Count==2&&w.LeaveLeague(b)&&w.LeagueOf(d)==null,"leader exit reelects and last pair dissolves");
            var broken=Clone(w);broken.CourtById(1)!.LeagueId=0;check(Reject(broken),"reject contradictory alliance ownership");
            broken=Clone(w);broken.Get(a.Leader)!.Belonging=101;check(Reject(broken),"reject invalid belonging");
        }
        {
            var w=Clone(template);var a=w.CourtById(1)!;var b=w.CourtById(2)!;var c=w.CourtById(3)!;
            var d=w.CourtById(4)!;var e=w.CourtById(5)!;
            w.Pact(b,c,true);w.Pact(b,d,true);w.Pact(a,e,true);
            w.Get(d.Leader)!.Type=14;w.Treaty(b,d)!.Trust=-80;
            foreach(int id in d.Elders)w.Get(id)!.Type=14;
            check(w.DeclareWar(a,b,"争地",w.Locate(0,Mid)),"start defensive call");
            var war=w.WarOf(b)!;
            for(int n=0;n<35&&(war.Aid.Count==0||war.Declined.Count==0);n++)w.Advance(1);
            check(war.Aid.ContainsKey(c.Id)&&war.Declined.Contains(d.Id)&&!war.Participates(e.Id)&&w.Treaty(b,c)!.Trust>35&&w.Treaty(b,d)!.Trust< -80,
                "individual responses, real trust, no offensive ally call");
            check(w.SendAid(d,war)&&!w.SendAid(d,war)&&d.Elders.All(id=>w.Get(id)!.Belonging==60),"direct aid bypasses opposition exactly once");
            check(!w.LeaveLeague(c)&&w.WarOf(c)==war&&!w.DeclareWar(c,e)&&war.SideB.Count==4&&war.AlliedCount()==2,"independent quotas and one war per sect");
            int ally=war.Aid[c.Id].Fighters.Single();
            check(w.MemberOf(w.Get(ally)!)==c&&war.HomeCourt(ally)==c.Id&&w.Get(ally)!.Moving,"ally walks from the original court");
            var bad=Clone(w);bad.Campaigns[0].Aid[c.Id].Fighters.Add(ally);check(Reject(bad),"duplicated support rejected");
            var restored=Clone(w);
            bool contact=false;
            for(int i=0;i<400&&w.Campaigns.Count>0;i++){
                w.Advance(1);
                if(w.ActiveDuels.Any(x=>x.First==ally)){contact=true;break;}
            }
            restored.Advance(w.Tick-restored.Tick);
            check(contact&&Storage.Hash(restored)==Storage.Hash(w),"allied fighters join real field combat identically after reload");
            w=Clone(w);war=w.Campaigns.Single();w.EndWar(war);
            var record=w.Annals.Where(x=>x.Campaign==war.Id).ToArray();
            check(record.Length==2&&record.Last().War?.Aid.Length==2&&record.Last().War?.Defenders==4&&
                w.Chronicle(court:c.Id).Any(x=>x.Campaign==war.Id),"one opening, one settlement, per-court and aggregate totals");
            check(Storage.Hash(w)==Storage.Hash(Clone(w)),"postwar allied results survive reload");
        }
        {
            var w=Clone(template);var s=w.CourtById(1)!;
            var elder=w.Get(s.Elders.First())!;var friend=w.Get(s.Elders.Last())!;
            // Keep personal wealth constant. Accepting paid building work would
            // mix a construction wage into the branch-fee assertion below.
            elder.Act=Work.Calm;
            elder.Goal=3;elder.Belonging=1;elder.Stones=1000;
            friend.PreviouslyMet(elder);
            check(w.EditTie(elder,friend,DivineTie.Teach)==""&&w.EditBond(friend,elder,new(90,90,90,90))=="","elder has a known, trusted pupil in the same court");
            w.Advance(Month);
            check(s.Circle?.Friends.SetEquals([friend.Id])==true&&s.Rival==0,"private recruitment asks willing followers first");
            w=Clone(w);s=w.CourtById(1)!;w.Advance(Month*w.I("schemeMonths"));
            check(s.Rival==elder.Id&&s.Circle==null&&w.Get(elder.Id)!.Stones==1000,"private plan feeds existing paid branch rules, no premature charge");
        }
    }
}
