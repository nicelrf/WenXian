using WenXian.Sim;
using static WenXian.Sim.World;

internal static class CombatWeaponTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World New(int force=1)=>new(418,0,rules,new(rules.Default){
            ["duelForce"]=force,["evadeWill"]=0,["visitors"]=0,["concede"]=0,
            ["shopChance"]=0,["artisanRate"]=0,["insight"]=0,["sectChance"]=0,["strikeSpread"]=30
        });
        World Load(World world)=>Storage.Decode(Storage.Encode(world),rules);
        Actor Spawn(World world,Discipline path,int x){
            var p=world.SpawnOnLand();p.Until=Year;
            p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=0;
            if(path!=Discipline.None){world.PlanPath(p,path);world.Promote(p,true);}
            p.Bag.Papers.Clear();world.RefreshOffers(p);
            return p;
        }
        foreach(int style in Enumerable.Range(0,Armory.WeaponCount).Where(i=>i!=Armory.Staff)){
            var sim=New();var a=Spawn(sim,Discipline.Body,0);var b=Spawn(sim,Discipline.Body,34);
            var weapon=Armory.Weapon(1,style);
            sim.AcquireWear(a,weapon,true);a.Spirit=0;
            var fight=sim.Challenge(a,b,DuelMotive.Wealth)!;
            fight.Live!.A.Ready=1;fight.Live.B.Ready=30;
            var round=BattleClock.Until(sim,fight,d=>d.Rounds.Count>0,"weapon release").Rounds[0];
            check(!round.SecondLeads&&round.Attack.Move==weapon.Name&&round.Kind==(style==Armory.Bow?CastKind.Bolt:CastKind.Melee)&&
                a.Spirit==0&&a.Bag.Gear[0].Charge==100,"normal attack without mana or relic "+weapon.Name);
        }
        {
            var sim=New();var a=Spawn(sim,Discipline.Spirit,0);var b=Spawn(sim,Discipline.Body,58);
            var staff=Armory.Weapon(1,Armory.Staff);
            sim.AcquireWear(a,staff,true);
            double mana=a.Spirit;
            var fight=sim.Challenge(a,b,DuelMotive.Wealth)!;
            fight.Live!.A.Ready=1;fight.Live.B.Ready=48;
            var records=BattleClock.Until(sim,fight,d=>d.Rounds.Count>=2,"two wolf contacts").Rounds;
            check(records.All(r=>r.Attack.Move==WolfBite&&r.Kind==CastKind.Melee)&&fight.Live.A.Casts==0&&
                a.Spirit<=mana-8&&a.Bag.Gear[0].Charge==100,"the staff assists, both offensive contacts come from the deployed wolves");
        }
        {
            var sim=New(100);var a=Spawn(sim,Discipline.Body,0);var b=Spawn(sim,Discipline.Spirit,34);
            sim.Promote(a,true);sim.Promote(a,true);
            sim.AcquireWear(a,Armory.Weapon(3,0),true);sim.AcquireWear(b,Armory.Weapon(1,Armory.Staff),true);
            var patient=b.Wolves![1];patient.Health=.25;
            var fight=sim.Challenge(a,b,DuelMotive.Wealth)!;
            var live=fight.Live!;
            live.A.Ready=live.Deadline;live.B.Ready=2;
            for(int i=0;i<16&&live.B.HealRelease==0&&b.Encounter!=null;i++)sim.Advance(1);
            long release=live.B.HealRelease;
            check(release>sim.Tick&&live.B.HealWolf==patient.Number&&live.B.LastHeal==0&&
                b.Spirit==92&&b.Why.Contains("举杖为灵狼"),"wolf healing underway after the summoning cost");
            var before=Load(sim);
            check(sim.StayDuel(b.Encounter!) is {Stayed:true}&&before.StayDuel(before.Get(b.Id)!.Encounter!) is {Stayed:true},
                "ending a bout while the staff is raised cancels the pending healing order");
            var recovery=Load(sim);
            check(Storage.Hash(sim)==Storage.Hash(recovery),"post-interruption reload");
            sim.Advance(release-sim.Tick);
            before.Advance(release-before.Tick);recovery.Advance(release-recovery.Tick);
            string hash=Storage.Hash(sim);
            check(b.Encounter==null&&b.Spirit==92&&patient.Health==.25&&hash==Storage.Hash(Load(sim))&&
                hash==Storage.Hash(before)&&hash==Storage.Hash(recovery),
                "no delayed wolf heal and same world after either reload");
        }
        {
            var sim=New();var a=Spawn(sim,Discipline.Spell,0);var b=Spawn(sim,Discipline.Body,65);
            a.Spirit=0;
            var fight=sim.Challenge(a,b,DuelMotive.Wealth)!;
            fight.Live!.A.Ready=1;fight.Live.B.Ready=48;
            // Ready is the earliest allowed start. Automatic spacing can postpone it.
            for(int i=0;i<16&&fight.Live.A.Cast==null&&a.Encounter!=null;i++)sim.Advance(1);
            check(fight.Live.A.Cast is {Resolved:0} pending&&pending.Release>sim.Tick,
                "exhausted caster begins a real wind-up after opening movement");
            var cast=fight.Live.A.Cast!;
            var relic=a.Bag.Gear[0];
            sim.Advance(cast.Release-sim.Tick);
            check(cast.Blow.Move==relic.Info.Name&&cast.Power*sim.I("duelForce")==relic.FixedPower&&cast.Blow.Swing==0&&
                relic.Charge==75&&a.Spirit==0,"exhausted caster pays one charge and ignores strike variation");
            sim.Advance(17);
            check(fight.Live.A.Withdrawing&&fight.Live.A.Casts==1&&fight.Live.A.Cast==null&&a.Spirit==0,
                "no free spell or second use on cooldown");
        }
        FieldRetreat(rules,check);
    }

    static void FieldRetreat(Rules rules,Action<bool,string> check){
        const int n=96,cell=48*n+48;
        var map=Region.Generate(315,0,n,n,pixels:Enumerable.Repeat((byte)1,n*n).ToArray());
        foreach(var (first,last) in TerrainBrush.Rows(map,cell,7))
            for(int i=first;i<=last;i++)map.SuppressedTrees.Add(i);
        var w=new World(322,0,rules,new(rules.Default){
            ["visitors"]=0,["warParty"]=2,["duelForce"]=1,["evadeWill"]=0,
            ["warKill"]=0,["risk"]=0,["shopChance"]=0,["artisanRate"]=0,["insight"]=0
        },[map]);
        int site=w.Locate(0,cell);
        Sect Team(int direction){
            int baseCell=cell+direction*12;
            var chief=w.SpawnAt(0,baseCell,new BirthPlan{Roots=1});
            w.PlanPath(chief,Discipline.Body);w.Promote(chief,true);chief.Stones=1500;chief.Until=Year;
            if(!w.FoundSect(chief))throw new Exception("field foundation");
            var court=w.Leads(chief)!;chief.DuelReady=Month*6;
            var p=w.SpawnAt(0,baseCell,new BirthPlan{Roots=1});
            p.Until=Year;p.Friend=chief.Id;
            if(!w.Admit(court,p))throw new Exception(w.AdmissionBlock(court,p));
            p.Site=site;
            w.PlanPath(p,direction<0?Discipline.Spell:Discipline.Body);w.Promote(p,true);
            p.Bag.Papers.Clear();w.SetConsignment(p,false);w.RefreshOffers(p);
            (p.X,p.Y)=map.Point(cell);p.X+=direction*58;
            p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
            return court;
        }
        var red=Team(-1);var blue=Team(1);
        w.Reindex();
        if(!w.DeclareWar(red,blue,"撤退演练",site))throw new Exception("war");
        var war=w.Campaigns.Single();
        war.SideA.AddRange(red.Roster.Where(id=>id!=red.Leader));
        war.SideB.AddRange(blue.Roster.Where(id=>id!=blue.Leader));
        w.Advance(1);
        var mage=w.Get(war.SideA[0])!;var enemy=w.Get(war.SideB[0])!;
        var live=mage.Encounter!.Live!;
        mage.Spirit=0;mage.Bag.Gear[0].Ready=w.Tick+Month;live.A.Ready=w.Tick+1;
        // The opposite unit stays within normal engagement distance of its own
        // starting point but cannot approach. A withdrawing caster can get clear.
        live.B.HomeX=live.B.X+225;
        w.Advance(2);
        check(live.A.Withdrawing&&live.A.Casts==0&&!w.OrderWar(mage,enemy.Id),"depleted war caster leaves escort and attack orders");
        var copy=Storage.Decode(Storage.Encode(w),rules);
        for(int i=0;i<40&&mage.Encounter!=null;i++)w.Advance(1);
        copy.Advance(w.Tick-copy.Tick);
        check(mage.Encounter==null&&w.Tick<live.Deadline&&mage.Spirit==0&&live.A.Casts==0&&
            Storage.Hash(copy)==Storage.Hash(w)&&Storage.Hash(Storage.Decode(Storage.Encode(w),rules))==Storage.Hash(w),
            "field withdrawal settles before deadline and replays mid-retreat");
    }
}
