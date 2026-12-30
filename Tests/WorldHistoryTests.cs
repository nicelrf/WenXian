using WenXian.Sim;
using static WenXian.Sim.World;

static class WorldHistoryTests {
    public static void Run(Rules rules,Action<bool,string> check){
        const int side=96,center=48*side+48;
        var config=new Dictionary<string,double>(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["risk"]=0,
            ["settle"]=0,["insight"]=0,["stipend"]=0,["warMuster"]=2,["warDuration"]=3
        };
        Region Board(int index=0,bool ore=false){
            var cells=Enumerable.Repeat((byte)1,side*side).ToArray();
            if(ore)cells[center]=3;
            var map=Region.Generate(315,index,side,side,pixels:cells);
            if(ore)map.Manual.Add(new(center,center+1,1,1));
            return map;
        }
        Actor Born(World w,int cell,int rank=1){
            var p=w.SpawnAt(0,cell,new BirthPlan{Roots=1,Type=0,Goal=0});
            if(rank>0)w.PlanPath(p,Discipline.Body);
            for(int i=0;i<rank;i++)w.Promote(p,true);
            p.Stones=1500;p.Until=5*Year;w.SetConsignment(p,false);
            return p;
        }
        Sect Found(World w,int cell,int rank=1){
            var p=Born(w,cell,rank);
            if(!w.FoundSect(p))throw new Exception("history fixture could not open a court");
            return w.Leads(p)!;
        }
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Replay(World w,string name){
            string before=Storage.Hash(w);
            var rows=w.Chronicle().ToArray();
            var copy=Round(w);
            check(rows.Length>0&&rows.All(e=>e.Category.Length==2)&&Storage.Hash(w)==before&&Storage.Hash(copy)==before,
                name+" · querying two-character labels is read-only and preserves the entire save");
            check(rows.Select(r=>(r.Tick,r.Category,r.Text)).SequenceEqual(copy.Chronicle().Select(r=>(r.Tick,r.Category,r.Text))),
                name+" · reload preserves the same public events in the same order");
            w.Advance(7);for(int i=0;i<7;i++)copy.Advance(1);
            check(Storage.Hash(w)==Storage.Hash(copy),name+" · identical continuation with single and batched ticks");
        }
        {
            var w=new World(322,0,rules,config,[Board()]);
            var sect=Found(w,center,3);
            var leader=w.Get(sect.Leader)!;
            check(leader.Rank==3&&leader.Star&&w.Chronicle().Any(e=>e.Category=="开宗"&&e.Court==sect.Id&&e.Person==leader.Id&&e.Text.Contains(sect.Name)),
                "opening a real court records its permanent identity and founder");
            var heir=Born(w,center+1);
            check(w.Chronicle().Count(e=>e.Category=="筑基")==1&&w.Chronicle().Single(e=>e.Category=="筑基").Person==leader.Id,
                "the second promotion does not duplicate the world's first foundation");
            check(w.Admit(sect,heir)&&w.Designate(sect,heir.Id),"join and designate an eligible successor");
            var killer=Born(w,center,0);
            w.Advance(1);
            check(killer.Site==leader.Site&&killer.Rank<leader.Rank,"lower-realm killer present at the court");
            w.Die(leader,"遭"+killer.Name+"击杀",killer);
            // The same death may separately end a technique's living lineage.
            var death=w.Chronicle().Where(e=>e.Tick==w.Tick&&e.Person==leader.Id&&e.Kind!="功法").ToArray();
            check(w.Past[leader.Id].Killer==killer.Id&&death.Length==1&&death[0].Court==sect.Id&&death[0].Second==killer.Id&&
                death[0].Category=="陨落"&&death[0].Text.Contains("越境击杀")&&death[0].Text.Contains("元婴")&&death[0].Text.Contains("宗主")&&
                death[0].Text.Contains(leader.Name)&&death[0].Text.Contains(killer.Name)&&death[0].Text.Contains(sect.Name),
                "a favorited soul-stage founder killed by a lower realm has a single death with court and killer");
            bool SameDeath(Annal e)=>e.Category=="陨落"&&e.Kind=="人物"&&e.Court==sect.Id&&
                e.Person==leader.Id&&e.Second==killer.Id&&e.Tick==w.Tick;
            check(w.Chronicle(person:killer.Id).Any(SameDeath)&&w.Chronicle(court:sect.Id).Any(SameDeath)&&
                w.Chronicle(person:leader.Id).Any(SameDeath),"death can be found from the victim, killer and surviving court");
            check(sect.Leader==heir.Id&&w.Chronicle().Count(e=>e.Category=="继位"&&e.Court==sect.Id&&e.Person==heir.Id&&e.Text.Contains("接掌"))==1,
                "succession records the actual incoming leader exactly once");
            Replay(w,"founding and succession");
        }
        {
            var w=new World(322,0,rules,config,[Board()]);
            var elder=Born(w,center,3);
            elder.End=w.Tick+1;w.Advance(1);
            check(w.Past[elder.Id].Killer==0&&w.Chronicle().Count(e=>e.Category=="坐化"&&e.Person==elder.Id&&e.Tick==w.Tick&&e.Text.Contains("坐化"))==1,
                "natural expiry produces one death by age without an attacker");
            Replay(w,"natural expiry");
        }
        {
            var w=new World(36,0,rules,config,[Board(),Board(1)]);
            var p=Born(w,center,2);
            int to=w.Locate(1,center);
            check(w.Send(p,to,false)&&p.Mode==Way.Flight&&p.CrossingId>0,"first real interworld flight departs");
            long id=p.CrossingId,arrival=p.Until;
            check(!w.Chronicle().Any(e=>e.Crossing==id),"flight in progress is not an arrival");
            var copy=Round(w);
            w.Advance(arrival-w.Tick);copy.Advance(arrival-copy.Tick);
            var trips=w.Chronicle().Where(e=>e.Crossing==id).ToArray();
            check(trips.Length==1&&trips[0].Category=="首渡"&&trips[0].Tick==arrival&&trips[0].Person==p.Id&&trips[0].Text.Contains("抵达")&&
                w.Chronicle(0,kind:"跨界").Single().Crossing==id&&w.Chronicle(1,kind:"跨界").Single().Crossing==id,
                "both maps refer to one arrival stamped at completion");
            check(Storage.Hash(w)==Storage.Hash(copy),"reloading during a crossing does not duplicate its arrival");
            var back=w.SpawnAt(1,center);
            w.Promote(back,true);w.Promote(back,true);
            check(w.Send(back,w.Locate(0,center),false)&&back.Mode==Way.Flight,"a second traveller flies in the reverse direction");
            w.Advance(back.Until-w.Tick);
            check(w.Chronicle(kind:"跨界").Count()==2&&w.Chronicle().Single(e=>e.Category=="首渡").Crossing==id,
                "the return journey remains in crossing details without a second first arrival");
            Replay(w,"cross-world history");
        }
        {
            var w=new World(710,0,rules,new(rules.Default){["risk"]=0,["insight"]=0,["take"]=100});
            var teacher=w.SpawnOnLand();var junior=w.SpawnOnLand();
            w.SeedHistoricalArt(teacher);
            check(w.Apprentice(teacher,junior,true)&&w.BeginLesson(teacher,junior,0),"ordinary teaching starts");
            w.Advance(w.I("lesson")*Month);
            var law=w.Laws[0];
            check(law.Holders==2&&law.Lineage[^1].Kind==Succession.Lesson&&
                w.Chronicle(law:law.Id).Any(e=>e.Person==junior.Id&&e.Second==teacher.Id)&&
                !w.Chronicle().Any(e=>e.Law==law.Id&&e.Person==junior.Id)&&!w.Chronicle().Any(e=>e.Kind=="近闻"),
                "a completed lesson stays in the lineage and ordinary news stays out of the public timeline");
            teacher.End=junior.End=w.Tick+1;
            w.Advance(1);long lost=w.Tick;
            check(law.Holders==0&&law.Shrine==junior.Site&&w.Chronicle().Count(e=>e.Category=="失传"&&e.Law==law.Id&&e.Tick==lost)==1,
                "death of the last two bearers leaves one loss of the technique");
            var finder=w.SpawnOnLand();w.SpawnOnLand();w.Advance(Month);
            check(law.Holders==1&&law.Lineage[^1].Kind==Succession.Ruin&&
                w.Chronicle().Count(e=>e.Category=="续传"&&e.Law==law.Id&&e.Person==finder.Id&&e.Tick>lost)==1&&
                w.Chronicle(law:law.Id).Count()==law.Lineage.Count,
                "recovering a real relic records one revival and retains the full transmission history");
            Replay(w,"lost and recovered law");
        }
        {
            var w=new World(322,0,rules,config,[Board(ore:true)]);
            var mine=w.Mines.Values.Single();
            var first=Found(w,center-22);
            void Claim(Sect sect,bool seize){
                var leader=w.Get(sect.Leader)!;
                check(w.Send(leader,mine.Mouth,true,out var reason),"claimant leaves for the actual mine entrance "+reason);
                for(int i=0;i<2*Year&&leader.Moving;i++)w.Advance(1);
                check(leader.Site==mine.Mouth&&w.RaiseFlag(leader,mine,seize),"claim made at the mine itself");
            }
            Claim(first,false);
            // Found the challenger at departure. During the first journey an idle
            // second leader can otherwise commit to a real construction job.
            var next=Found(w,center+22);
            Claim(next,true);
            check(mine.Flags.SequenceEqual([next.Site])&&w.Chronicle().Any(e=>e.Category=="夺矿"&&e.Court==next.Id&&e.Peer==first.Id&&
                e.Text.Contains(first.Name)&&e.Text.Contains(next.Name)),
                "mine seizure names both the new and the displaced claimant");
            Replay(w,"mine flags");
        }
        {
            var w=new World(322,0,rules,config,[Board()]);
            var a=Found(w,center-9);var b=Found(w,center+9);
            check(w.Pact(a,b,true),"two courts sign an alliance");
            string league=w.LeagueOf(a)!.Name;
            check(!w.DeclareWar(a,b)&&w.Pact(a,b,false)&&w.Leagues.Count==0&&w.DeclareWar(a,b),
                "alliance prevents war until the pact is dissolved");
            var c=w.Campaigns.Single();
            check(w.Chronicle().Any(e=>e.Category=="结盟"&&e.Text.Contains(league))&&w.Chronicle().Any(e=>e.Category=="盟散"&&e.Text.Contains(league)&&e.Text.Contains("解散")),
                "both the formation and dissolution remain on the public timeline");
            check(w.Chronicle(campaign:c.Id).Single().Category=="宣战"&&w.Chronicle().Count(e=>e.Campaign==c.Id)==1,
                "one real declaration can be retrieved by campaign");
            check(w.EndWar(c)&&w.Chronicle(campaign:c.Id).Count()==2&&w.Chronicle().Count(e=>e.Campaign==c.Id&&e.Category=="战果")==1,
                "a truce closes the same campaign with one result");
            Replay(w,"alliance and war");
        }
    }
}
