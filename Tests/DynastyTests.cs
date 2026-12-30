using WenXian.Sim;
using static WenXian.Sim.World;

static class DynastyTests {
    public static void Run(Rules rules,Action<bool,string> check,string output){
        const int side=96,center=side*48+48;
        var config=new Dictionary<string,double>(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["risk"]=0,
            ["stipend"]=0,["insight"]=0,["warKill"]=0,["warMuster"]=2,["warDuration"]=3,
            ["warParty"]=4,["duelForce"]=rules.Fields.Single(f=>f.Id=="duelForce").Min
        };
        Region Map(int id=0)=>Region.Generate(315,id,side,side,pixels:Enumerable.Repeat((byte)1,side*side).ToArray());
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Bad(World w){try{Round(w);return false;}catch(InvalidDataException){return true;}}
        World Replay(World w,int ticks,string stage){
            var clone=Round(w);
            check(Storage.Hash(clone)==Storage.Hash(w),stage+" save / load full state");
            w.Advance(ticks);for(int n=0;n<ticks;n++)clone.Advance(1);
            check(Storage.Hash(w)==Storage.Hash(clone)&&Storage.Hash(Round(w))==Storage.Hash(w),stage+" exact continuation");
            return clone;
        }
        Actor Born(World w,int k){
            var p=w.SpawnAt(0,k,new BirthPlan{Roots=1});
            w.PlanPath(p,Discipline.Body);w.Promote(p,true);
            p.Stones=1500;p.Until=Year*5;w.SetConsignment(p,false);return p;
        }
        Sect Found(World w,int k){
            var p=Born(w,k);if(!w.FoundSect(p))throw new Exception("court setup");
            var s=w.Leads(p)!;s.Stones=100;
            for(int i=0;i<6;i++){
                var q=Born(w,k);q.Friend=p.Id;
                if(!w.Admit(s,q))throw new Exception("member setup");
            }
            return s;
        }
        var w=new World(322,0,rules,config,[Map()]);
        var a=Found(w,center-9);var b=Found(w,center+9);
        check(a.Id!=b.Id&&w.Dynasties.Count==2&&w.Chronicle(court:a.Id).Any(),"permanent identities on founding");
        var before=Storage.Hash(w);
        check(w.Treaty(a,b)==null&&w.WarBlock(a,b)==""&&w.Heirs(a).Count==6&&w.Chronicle().Any()&&
            Storage.Hash(w)==before,"war, archive and succession previews are read-only");
        check(w.Pact(a,b,true)&&!w.DeclareWar(a,b)&&w.Pact(a,b,false),"alliance prevents a surprise declaration");
        check(!w.MakeAmends(a,b,200)&&w.MakeAmends(a,b,30)&&a.Stones==70&&b.Stones==130&&a.Expense==30&&b.Income==30&&
            !w.DeclareWar(a,b),"real compensation and truce");
        var rel=w.Treaty(a,b)!;rel.PeaceUntil=0;
        check(w.DeclareWar(a,b)&&!w.DeclareWar(b,a)&&!w.Pact(a,b,true)&&w.Campaigns.Count==1,"one battle per pair, no wartime treaty");
        w.Advance(1);var c=w.Campaigns.Single();
        check(c.SideA.Count>=2&&c.SideB.Count>=2&&c.Clash==0&&c.Front<0&&c.Hold==0&&
            c.SideA.Any(id=>w.Get(id)!.Moving)&&w.ActiveDuels.Count==0,
            "the attack starts on foot without a predetermined contact time");
        check(w.Maps[0].DistanceSquared(w.Cell(c.Site),w.Cell(b.Site))<=36&&w.Maps[0].OpenGround(w.Cell(c.Site))&&
            c.Site!=b.Site&&!w.Maps[0].OccupiedPlots.Contains(w.Cell(c.Site))&&w.Sites[c.Site].Y>w.Sites[b.Site].Y,
            "absent a claim, the assault goes to the defending gate");
        var damaged=Round(w);damaged.Campaigns[0].SideB.Add(c.SideA[0]);
        check(Bad(damaged),"reject a fighter assigned twice");
        File.WriteAllBytes(Path.Combine(output,"muster.wxs"),Storage.Encode(w));
        var cease=Round(w);check(cease.EndWar(cease.Campaigns[0])&&cease.Campaigns.Count==0&&
            !cease.Borders.Single().War&&cease.WarDuels==0&&cease.Borders.Single().PeaceUntil>cease.Tick,"truce before first contact");
        check(c.SideA.Concat(c.SideB).All(id=>cease.Get(id) is {} p&&!cease.InCampaign(p)&&
            !(p.Moving&&p.Act==Work.Wander&&p.Focus==c.Site)),"standing down recalls marchers");
        Replay(cease,Month,"withdrawal in transit");
        var lethal=Round(w);
        var outcomes=new List<Duel>();lethal.DuelResolved+=outcomes.Add;
        lethal.Config["duelForce"]=100;lethal.Config["warKill"]=100;lethal.Config["fleePace"]=10;
        foreach(var id in c.SideA)lethal.Promote(lethal.Get(id)!,true);
        Replay(lethal,(int)(c.End-w.Tick+Month),"fatal campaign");
        check(outcomes.Count(d=>d.Fallen!=0)>=2&&lethal.DuelDeaths==outcomes.Count(d=>d.Fallen!=0)&&
            lethal.Campaigns.Count==0&&outcomes.Where(d=>d.Fallen!=0).All(d=>lethal.Get(d.Fallen)==null),
            $"actual kills ({lethal.DuelDeaths}) retain the combat record and remove the fallen");
        var scout=Round(w);
        while(scout.Tick<c.End&&scout.Campaigns.Count>0&&!scout.ActiveDuels.Any(d=>d.CampaignId==c.Id))scout.Advance(1);
        Replay(w,(int)(scout.Tick-w.Tick),"march");
        int site=c.Front;
        check(c.Clash==w.Tick&&site>=0&&c.FocusSite==site&&
            w.ActiveDuels.Any(d=>d.CampaignId==c.Id&&d.Site==site&&c.SideA.Contains(d.First))&&
            w.ActiveDuels.Any(d=>d.CampaignId==c.Id&&d.Site==site&&c.SideB.Contains(d.First)),
            "both sides enter a shared live battle on first contact");
        File.WriteAllBytes(Path.Combine(output,"clash.wxs"),Storage.Encode(w));
        var flood=Round(w);var terrain=(byte[])flood.Maps[0].Cells.Clone();
        terrain[flood.Cell(c.Site)]=0;flood.Reshape(0,terrain);
        check(flood.Campaigns.Count==0&&flood.ActiveDuels.Count==0&&flood.Chronicle(campaign:c.Id).Any(e=>e.Text.Contains("地形突变")),
            "losing the battlefield ends live combat");
        Replay(flood,Month,"flooded battlefield");
        var truce=Round(w);
        check(truce.EndWar(truce.Campaigns.Single())&&truce.ActiveDuels.Count==0&&truce.Duels.Count==0&&truce.Chronicle(campaign:c.Id).Count()==2&&
            truce.Chronicle(campaign:c.Id).Any(e=>e.Text.Contains("天道调停")),"ceasefire stops live duels without adding individual reports");
        Replay(truce,Month,"ceasefire");
        var ruined=Round(w);var lost=ruined.CourtById(a.Id)!;
        foreach(int id in lost.Roster.ToArray())ruined.Die(ruined.Get(id)!,"测试");
        check(ruined.CourtById(a.Id)==null&&ruined.Campaigns.Count==0&&ruined.Borders.Count==0&&
            ruined.Chronicle(court:a.Id).Any(e=>e.Peer==b.Id)&&ruined.Chronicle(court:a.Id).Any(e=>e.Text.Contains("灭宗")),"extinction during combat preserves both histories");
        Replay(ruined,2,"extinction");
        var resolved=new List<Duel>();w.DuelResolved+=resolved.Add;
        // Late contact can leave a live exchange still resolving after muster expires.
        while(scout.Campaigns.Count>0&&scout.Tick<c.End+Year)scout.Advance(1);
        Replay(w,(int)(scout.Tick-w.Tick+1),"engagement");
        check(w.Campaigns.Count==0&&w.WarDuels>=2&&w.WarDuels==c.Bouts&&w.Duels.Count==0&&resolved.Count==c.Bouts&&
            resolved.All(d=>d.CampaignId==c.Id&&w.Area[d.Site]==w.Area[c.Site])&&resolved.Any(d=>d.Site==site)&&
            !w.DeclareWar(a,b),"battle reports retain actual contact locations, cooldown and encounter count");
        int chief=a.Leader;w.SeedHistoricalArt(w.Get(chief)!);int law=w.Laws.Count-1;
        w.Die(w.Get(chief)!,"测试");
        var z=Round(w);
        check(!z.Traceable(chief)&&!z.Chronicle(person:chief).Any()&&z.Chronicle(court:a.Id).Any(e=>e.Person==chief)
            &&z.Chronicle(law:law).Count()==2&&z.Chronicle(campaign:c.Id).Count()==2,"court history survives without exposing an unstarred biography");
        var maps=new World(36,0,rules,config,[Map(),Map(1)]);
        int from=maps.Locate(0,center),to=maps.Locate(1,center);
        var traveller=maps.SpawnAt(0,center);
        check(!maps.AddGate(from,to)&&!maps.Send(traveller,to,false),"no cross-world portals in a wild world");
        maps.Promote(traveller,true);maps.Promote(traveller,true);
        check(maps.Send(traveller,to,false)&&traveller.Mode==Way.Flight,"set up a real crossing");
        maps.Advance(traveller.Until-maps.Tick);
        var x=maps.Chronicle(0,kind:"跨界").Single();var y=maps.Chronicle(1,kind:"跨界").Single();
        check(x==y&&x.Crossing>0&&x.Text.Contains("抵达")&&maps.Chronicle(kind:"跨界").Count()==1,"one event for departure and arrival on both maps");
        Replay(maps,10,"crossing history");
    }
}

