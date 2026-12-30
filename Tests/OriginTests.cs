using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;

static class OriginTests {
    public static void Run(Rules rules,Action<bool,string> check){
        PillFateTests.Run(rules,check);
        World New()=>new(418,0,rules,new(rules.Default){["visitors"]=0,["insight"]=0});
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        MindFrame Read(World w,Actor p){var f=new MindFrame();w.Observe(p,f);return f;}

        var w=new World(418,0,rules,maps:[Region.Generate(418,0,64,64),Region.Generate(418,1,64,64)]);
        w.Advance(12*Year);
        check(w.Seq==0&&w.People.Count==0&&w.Visitors==0,"empty even after 12 years before first player placement");
        var b=new BirthPlan{Name="殷长歌",Woman=!Female(418,1),Type=5,Values=[0,100,7,30,50,62,71,88],Roots=21,Goal=2};
        var p=w.SpawnAt(0,w.Maps[0].FindLand(0),b);
        check(p.Name==b.Name&&p.Type==5&&p.Goal==2&&p.Roots==21&&p.Values.SequenceEqual(b.Values)&&
            p.OriginTrait=="天道诞生"&&w.Woman(p.Id)==b.Woman,"exact name, root mask, sex, temperament, origin and aspiration");
        string hash=Storage.Hash(w);
        foreach(var invalid in new[]{b,new BirthPlan{Roots=32},new BirthPlan{Type=16},new BirthPlan{Values=[-2]}}){
            try{w.Spawn(p.Site,invalid);throw new Exception("bad custom actor accepted");}catch(InvalidOperationException){}
        }
        check(hash==Storage.Hash(w),"bad or duplicate plans consume neither identity nor RNG");
        w=Copy(w);p=w.Get(1)!;
        check(Storage.Hash(w)==hash&&w.Woman(1)==b.Woman&&p.Origin==Origin.Heaven&&p.Left(w.Tick)==w.I("life0")+100-w.I("adult"),"heaven bonus and custom sex survive reload");
        w.Promote(p,true);w.Promote(p,true);
        check(p.Left(w.Tick)==w.I("life2")+100,"lifespan includes one heaven bonus after multiple breakthroughs");
        w.Die(p,"实测");w.Advance(Year);
        check(w.Visitors==3&&w.People.Count==3&&w.People.All(q=>q.Origin==Origin.Visitor&&q.Rank==0&&q.ExtraLife==0&&q.RootCount<=3),"first opening persists after extinction");
        w.Apply(rules,new(w.Config){["visitors"]=100});
        for(int i=0;i<897;i++)w.Spawn(w.LandSpot(i%2));
        foreach(var q in w.People)q.Until=w.Tick+10*Year;
        check(w.People.Where(q=>q.Origin==Origin.Heaven).All(q=>q.Rank==0&&!q.Child&&q.OriginTrait=="天道诞生"&&q.ExtraLife==100)&&
            w.People.Select(q=>w.Woman(q.Id)).Distinct().Count()==2&&w.People.Select(q=>q.Type).Distinct().Count()==16&&
            w.People.Select(q=>q.OriginTrait).ToHashSet().SetEquals(["天道诞生","他乡客"])&&w.People.Select(q=>q.RootCount).Distinct().Count()>=4,"random placements and migrants only have their own origin attribute");
        w.Advance(Year);
        var arrivals=w.People.Where(q=>q.Origin==Origin.Visitor).ToArray();
        check(w.People.Count==1000&&arrivals.Length==103&&arrivals.All(q=>q.OriginTrait=="他乡客"&&q.History[0].Text.StartsWith("他乡客")&&q.RootCount is >=1 and <=3)&&
            arrivals.Select(q=>q.RootCount).Distinct().Count()==3&&arrivals.Select(q=>w.Area[q.Site]).Distinct().Count()==2,"global visitor gate across two maps and 103 legal visitors");
        foreach(var q in w.People)q.Until=w.Tick+10*Year;
        w.Advance(Year);check(w.Visitors==103,"no visitor at exactly 1000");
        w.Die(w.People[1],"实测");w.Advance(Year);
        check(w.People.Count==1000&&w.Visitors==104,"only one visitor enters at 999");
        w=New();w.Apply(rules,new(w.Config){["population"]=2,["visitors"]=3});
        w.SpawnOnLand();w.Advance(Year);check(w.People.Count==2&&w.Visitors==1,"world maximum overrides visitor target");

        int[] requirements=[1,3,5,10,20];
        long[] core=[6000,7200,8640,10368,12442],soul=[24000,33600,47040,65856,92198];
        for(int n=1;n<=5;n++){
            w=New();p=w.SpawnOnLand(0,new BirthPlan{Roots=(1<<n)-1});p.Stones=5000;
            w.Apply(rules,new(w.Config){["chance0"]=0});
            int count=requirements[n-1];
            check(w.PillCount(p)==count&&p.Xp==0&&w.BuyPills(p)&&!w.BuyPills(p)&&w.Sold==count&&
                w.Sales[World.PillKey]==count&&w.PillOffer.Remaining==-1&&p.Stones==5000-count*250&&p.Until==5*Year&&!w.Send(p,2,false),"one payment for "+count+" pills, "+n+" roots");
            w.Advance(2*Year);var copy=Copy(w);
            w.Advance(3*Year-1);check(p.Refining&&p.Rank==0&&p.Xp==0,"no early promotion for "+n+" roots");
            w.Advance(1);copy.Advance(3*Year);
            check(!p.Refining&&p.Rank==1&&p.Left(w.Tick)==400&&p.History.Count(h=>h.Type==Deed.Purchase)==1&&
                p.History.Count(h=>h.Type==Deed.Win)==1&&Storage.Hash(w)==Storage.Hash(copy),"guaranteed five-year course despite zero chance and mid-course reload "+n);
            foreach(int rank in new[]{1,2}){
                w=New();p=w.SpawnOnLand(0,new BirthPlan{Roots=(1<<n)-1});
                w.Apply(rules,new(w.Config){["chance"+rank]=100});
                while(p.Rank<rank)w.Promote(p,true);
                p.Xp=w.Need(p);p.Until=1;
                long ticks=rank==1?core[n-1]:soul[n-1];
                w.Advance(1);check(p.Act==Retreat&&!p.Refining&&p.Until-w.Tick==ticks,"seclusion rank "+rank+" roots "+n+" ticks "+ticks);
                w.Advance(ticks-1);check(p.Rank==rank,"no early breakthrough rank "+rank+" roots "+n);
                w.Advance(1);check(p.Rank==rank+1,"natural completion rank "+rank+" roots "+n);
            }
        }
        w=New();
        // Start within a rich patch: on a low-aura cell field travel can take
        // precedence over the monthly choice we are exercising.
        var land=w.Maps[0];
        int rich=Enumerable.Range(0,land.Cells.Length).First(c=>land.OpenGround(c)&&land.Qi(c,w.Tick)>=1);
        p=w.SpawnAt(0,rich,new BirthPlan{Roots=1,Goal=0,NatureIds=[World.HeartId("进取")]});p.Stones=250;w.Advance(Month);
        check(p.Refining&&p.Mind.Recent[0].Pill&&w.Sold==1,$"autonomous purchase without manual intervention ({p.Act}, {p.Why}, sold={w.Sold})");
        w=New();p=w.SpawnOnLand(0,new BirthPlan{Roots=1});p.Xp=w.Need(p);
        w.Apply(rules,new(w.Config){["chance0"]=100});w.Advance(Month+Year);
        check(p.Rank==1&&w.Sold==0,"natural qi breakthrough still uses no pill");
        w=New();p=w.SpawnOnLand(0,new BirthPlan{Roots=31});p.Stones=4999;
        check(!w.BuyPills(p)&&w.Sold==0&&p.Stones==4999,"short payment never burns pills");
        p.Stones=5000;w.SetOffer(World.PillKey,new(250,19));hash=Storage.Hash(w);
        check(!w.BuyPills(p)&&hash==Storage.Hash(w),"no partial stock purchase");
        w.SetOffer(World.PillKey,new(250,20));p.End=5*Year;check(!w.BuyPills(p)&&w.Sold==0,"reject insufficient lifetime including death on deadline");
        p.End=100*Year;w.SeedHistoricalArt(p);w.Laws[0].Down=0;w.Laws[0].Cost=100;p.Values[0]=100;p.Stress=99.99;
        w.BuyPills(p);w.Advance(Month);
        check(p.Devil&&p.Refining&&p.Demon>0,"pressure crisis cannot cancel a paid course");
        w.Advance(5*Year-Month);check(p.Rank==1&&!p.Refining&&p.Act==Calm,"urgent care resumes after pill formation");

        w=New();p=w.SpawnOnLand();p.Until=200*Year;
        int key=(int)Malice;
        var f=Read(w,p);
        check(!f.Available(Malice)&&f.Weight[key]==0&&!w.Attune(p,Malice,1),"healthy adult has no usable malice node");
        for(int layer=1;layer<=10;layer++){
            w.Haunt(p,1,"实测");
            var next=Read(w,p);
            check(next.Demon==layer&&next.Available(Malice)&&next.Weight[key]>f.Weight[key]&&next.Harm>f.Harm&&
                (layer==1||next.Cooldown[key]<f.Cooldown[key]),"increasing weight and risk, shorter cooldown at layer "+layer);
            f=next;
        }
        w.Haunt(p,5,"实测");check(p.Demon==10,"ten-layer ceiling");
        w.Haunt(p,-10,"实测");check(p.Demon==0&&!Read(w,p).Available(Malice)&&f.Demon==10,"no residue in live node or change to snapshot");
        p.Mood=-80;w.Haunt(p,1,"实测");w.Advance(Year);
        check(p.Demon==2,"sustained distress grows over time");
        p.Act=Calm;w.Advance(Year);check(p.Demon==1,"a quiet retreat removes one layer");
        p.Mood=0;p.Act=Rest;w.Advance(3*Year);check(p.Demon==0,"stable peace clears the last layer");
        w=New();p=w.SpawnOnLand();p.Xp=w.Need(p);
        w.Apply(rules,new(w.Config){["chance0"]=0});w.SetOffer(World.PillKey,new(250,0));w.Advance(Month+Year);
        check(p.Demon==1&&p.History.Any(h=>h.Type==Deed.Fail),"failed breakthrough awakens malice");
        w=New();p=w.SpawnAt(0,rich);w.Apply(rules,new(w.Config){
            ["mindPMalice"]=4,["harmChance"]=10,["raidRate"]=0,["evadeWill"]=0});
        w.Haunt(p,10,"实测");var other=w.SpawnAt(0,w.Maps[0].FindLand(rich+1));other.Until=Year;
        var meditator=w.SpawnAt(0,rich,new BirthPlan{Roots=1});meditator.Stones=250;w.BuyPills(meditator);
        w.Advance(Month);
        check(p.Act==Malice&&p.History.Any(h=>h.Type==Deed.Malice&&h.Other==0)&&meditator.Refining&&other.Act==Rest,$"no remote harm or interruption of seclusion ({p.Act}, {p.Why}, refining={meditator.Refining})");
        var target=w.SpawnAt(0,rich);target.Until=Year;target.Act=Meditate;
        p.Until=w.CoolUntil(p,Malice);
        check(p.Until-w.Tick==3*Month&&!Read(w,p).Available(Malice),"actual ten-layer cooldown matches the displayed three months");
        var replay=Copy(w);w.Advance(3*Month);replay.Advance(3*Month);
        check(p.Encounter is {Motive:DuelMotive.Assault,Guided:false,Rounds.Count:0}&&p.Encounter==target.Encounter&&
            !target.History.Any(h=>h.Type==Deed.Injured)&&Storage.Hash(w)==Storage.Hash(replay),
            "a real assault starts after cooldown before damage, without disturbing the secluded cultivator");
        var attack=BattleClock.Finish(w,p.Encounter!);replay.Advance(w.Tick-replay.Tick);
        check(attack.Chase==null&&attack.Fallen==0&&attack.Attack.Loss>0&&attack.Reply.Loss==0&&
            attack.Rounds.All(r=>!r.SecondLeads)&&meditator.Refining&&other.Act==Rest,"assault strikes one target, no counterattack or pursuit");
        check(target.Act==Heal&&target.Ties!.Cases!.Any(d=>d.Cause==Offense.Assault&&d.Target==p.Id)&&
            p.History.Any(h=>h.Type==Deed.Malice&&h.Other==target.Id)&&target.History.Any(h=>h.Type==Deed.Injured&&h.Other==p.Id)&&
            Storage.Hash(replay)==Storage.Hash(w)&&Storage.Hash(Copy(w))==Storage.Hash(w),"same-site victim, injury, bilateral history and resentment replay");
        target.Demon=11;
        try{Copy(w);throw new Exception("accepted eleven layers");}catch(InvalidDataException){check(true,"invalid layer rejected on load");}
    }
}
