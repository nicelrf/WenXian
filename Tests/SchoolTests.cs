using WenXian.Sim;
using static WenXian.Sim.World;

static class SchoolTests {
    public static void Run(Rules rules,Action<bool,string> check){
        CombatWeaponTests.Run(rules,check);
        World New()=>new(418,0,rules,new(rules.Default){
            ["insight"]=0,["visitors"]=0,["shopChance"]=0,["take"]=100,["sectChance"]=0
        });
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        Actor Initiate(World w,Discipline path){
            var a=w.SpawnOnLand();w.PlanPath(a,path);w.Promote(a,true);return a;
        }
        void Reject(Action action,string why){
            try{action();throw new Exception("accepted invalid "+why);}catch(InvalidDataException){check(true,why);}
        }
        void SetGrade(World sim,Grade grade)=>sim.Apply(rules,new(sim.Config){
            ["blackArt"]=grade==Grade.Black?100:0,["earthArt"]=grade==Grade.Earth?100:0,["heavenArt"]=grade==Grade.Heaven?100:0
        });
        Reject(()=>rules.Validate(new(rules.Default){["earthArt"]=100}),"grade probabilities checked");
        foreach(var path in new[]{Discipline.Spell,Discipline.Spirit,Discipline.Body}){
            var sim=New();var a=sim.SpawnOnLand();
            for(int i=0;i<5;i++)sim.SeedHistoricalArt(a);
            sim.PlanPath(a,path);
            check(a.Arts.Count==5&&sim.PreviewSchool(a)==null&&sim.SetActive(a,a.Arts[2],false),"no attack in qi, even preselected "+path);
            sim.Promote(a,true);
            var first=sim.Laws[a.Arts[0]];
            check(a.Arts.Count==6&&first.School==path&&first.Grade==Grade.Yellow&&first.Skills.Length==1&&
                first.Active(a)&&a.Suspended==null&&sim.PreviewSchool(a)!=null,"first yellow primary replaces a full loadout "+path);
            sim.Promote(a,true);sim.Promote(a,true);
            check(a.Arts.Count==6&&sim.Natural==0,"one initial art only "+path);
            sim.AutoArts(a);
            foreach(var grade in Enum.GetValues<Grade>()){
                SetGrade(sim,grade);sim.SeedHistoricalArt(a);
                var f=sim.Laws[^1];
                check(f.Grade==grade&&f.School==path&&f.Skills.Length==(int)grade&&f.Skills.Distinct().Count()==(int)grade,
                    "distinct "+grade+" skills for "+path);
            }
            check(a.Arts[0]==sim.Laws.Count-1&&sim.Laws.Count(l=>l.Active(a))==3,"auto loadout prioritizes top own art "+path);
            var hash=Storage.Hash(sim);var hit=sim.PreviewSchool(a);
            check(hit is {Power:>0}&&hash==Storage.Hash(sim)&&Storage.Hash(Round(sim))==hash,"preview and roundtrip "+path);
            var before=a.Spirit;var strike=sim.SchoolStrike(a,true);
            check(strike==hit&&a.Spirit==before-hit!.Value.Mana,"real strike spends once "+path);
            double incoming=sim.Stats(a).Defense;
            if(path==Discipline.Body){
                check(sim.FightingStats(a).Damage>sim.Stats(a).Damage&&sim.SchoolGuard(a,ref incoming)!=""&&
                    incoming<sim.Stats(a).Defense,"body strengthens active attributes and guards");
            }else if(path==Discipline.Spell){
                check(sim.SchoolGuard(a,ref incoming)=="护体术"&&incoming==0,"spell ward blocks");
            }
            a.Spirit=0;
            check(path==Discipline.Body?sim.PreviewSchool(a) is {Mana:0}:sim.PreviewSchool(a)==null,"empty spirit fallback "+path);
        }

        var w=New();var p=w.SpawnOnLand();
        for(int i=0;i<3;i++)w.SeedHistoricalArt(p);
        w.SetActive(p,2,false);w.SetActive(p,2,true);
        var snap=w.Pressure(p);var baseGain=w.Bonus(p,0);
        for(int i=0;i<67;i++)w.SeedHistoricalArt(p);
        check(p.Arts.Count==70&&w.Pressure(p)==snap&&w.Bonus(p,0)==baseGain&&w.Laws.Count(l=>l.Active(p))==3&&
            !w.SetActive(p,45,true)&&!w.EquipArt(p,3,3),"67 reserve laws cannot affect bonuses, strain or create a fourth slot");
        check(w.EquipArt(p,64,1)&&!w.Laws[1].Active(p)&&w.Laws[64].Active(p)&&w.EquipArt(p,69,0)&&
            w.SetActive(p,69,false)&&w.EquipArt(p,14,0)&&p.Suspended==null&&p.Arts.Distinct().Count()==70&&
            Storage.Hash(w)==Storage.Hash(Round(w)),"manual replacement of suspended primary and auxiliary saved");
        var school=New();var teacher=Initiate(school,Discipline.Spell);var summoner=Initiate(school,Discipline.Spirit);
        var body=Initiate(school,Discipline.Body);var qi=school.SpawnOnLand();
        SetGrade(school,Grade.Black);school.SeedHistoricalArt(teacher);
        var basic=school.Laws[0];var advanced=school.Laws[^1];
        check(!school.CanStudy(qi,basic)&&!school.CanStudy(body,basic)&&!school.CanStudy(teacher,school.Laws[1])&&
            !school.CanStudy(teacher,school.Laws[2])&&!school.CanStudy(summoner,advanced)&&school.CanStudy(summoner,basic),
            "cross school eligibility except basic spells");
        for(int i=0;i<3;i++)school.SeedHistoricalArt(summoner);
        check(school.Apprentice(teacher,summoner,true)&&!school.BeginLesson(teacher,summoner,advanced.Id)&&
            school.BeginLesson(teacher,summoner,basic.Id)&&!school.BuyTreasure(summoner,"scroll.0"),"lesson checks eligibility and blocks duplicate purchase");
        var reload=Round(school);
        school.Advance(Month*school.I("lesson"));reload.Advance(Month*school.I("lesson"));
        check(basic.Holders==1&&summoner.Wolves!.Count==2&&summoner.Studying(basic.Id)?.Spent==Month*school.I("lesson")&&
            Storage.Hash(school)==Storage.Hash(reload),"oral instruction counts towards study without instant mastery");
        // Reserve an uninterrupted study year. Other actors can invite a
        // resting pupil to talk, which legitimately pauses a live lesson.
        foreach(var sim in new[]{school,reload})
            foreach(var actor in sim.People)actor.Until=actor.Shop.Next=2*Year;
        school.Advance(Year-school.Tick);reload.Advance(Year-reload.Tick);
        check(Storage.Hash(school)==Storage.Hash(reload)&&basic.Holders==2&&summoner.Arts.Count==5&&
            basic.Lineage[^1] is {Kind:Succession.Lesson,Generation:2},"fifth learned by transmission with reload");
        int companions=summoner.Wolves!.Count;
        check(school.EquipArt(summoner,basic.Id,0),"completed spell can now be equipped");
        for(int i=1;i<3;i++)school.SetActive(summoner,summoner.Arts[i],false);
        check(school.PreviewSchool(summoner) is {Kind:AttackKind.Spell}&&school.PackLimit(summoner)==0&&
            companions>=2&&summoner.Wolves.Count==companions,
            $"spirit learner casts yellow spell when pack rests · wolves {companions} · mana {summoner.Spirit}");
        school.SetActive(summoner,basic.Id,false);
        check(school.PreviewSchool(summoner)==null,"no attack from shelved or stopped law");
        var buyer=Initiate(school,Discipline.Spell);
        for(int i=0;i<3;i++)school.SeedHistoricalArt(buyer);
        body.Stones=buyer.Stones=100000;
        int price=school.I("scrollPrice"),beforePurchase=buyer.Stones;
        school.Die(teacher,"寿尽");
        string scroll="scroll."+advanced.Id;
        check(advanced.Shrine>=0&&!school.BuyTreasure(body,scroll)&&body.Stones==100000&&
            school.BuyTreasure(buyer,scroll)&&!school.BuyTreasure(buyer,scroll)&&buyer.Stones==beforePurchase-price&&
            advanced.Shrine<0&&advanced.Holders==1&&advanced.Lineage[^1].Kind==Succession.Treasury&&
            Storage.Hash(school)==Storage.Hash(Round(school)),"treasury revives a lost scroll without bypass or double charge");
        advanced.Skills=[Skill.Fist];Reject(()=>Round(school),"reject inconsistent skill count or school");

        w=New();var maker=Initiate(w,Discipline.Spell);var wrong=Initiate(w,Discipline.Body);var right=Initiate(w,Discipline.Spell);
        w.Laws[0].PrivateTeaching=false; // Existing public school art can still leave a ruin.
        w.Die(maker,"寿尽");w.Advance(Month);
        check(!wrong.Arts.Contains(0)&&right.Arts.Contains(0)&&w.Laws[0].Lineage[^1].Kind==Succession.Ruin,"only an eligible seeker can claim the ruin");
        w=New();p=Initiate(w,Discipline.Spirit);p.Until=World.Year*20;
        var pack=p.Wolves!;
        double fresh=w.PreviewSchool(p)!.Value.Power;
        w.Advance(w.I("wolfYears")*Year);
        check(pack.Count==2&&pack.All(x=>x.Level==2)&&w.PreviewSchool(p)!.Value.Power>fresh,"long-term pack growth increases damage");
        double wound=w.WolfHealth(p,pack[0])*.5;
        w.SchoolGuard(p,ref wound);
        check(wound==0&&Math.Abs(pack[0].Health-.5)<.00001&&Storage.Hash(w)==Storage.Hash(Round(w)),"wolf intercept and persistent wound");
        double harm=2*w.WolfHealth(p,pack[0]);w.SchoolGuard(p,ref harm);
        check(harm>0&&pack.Count==1&&pack[0].Number==2&&p.History.Any(h=>h.Type==Deed.Wolf&&h.Text.Contains("战死")),"wolf death permanent and excess passes through");
        reload=Round(w);var spirit=p.Spirit;int ticks=w.I("wolfMonths")*Month;
        w.Advance(ticks-1);check(pack.Count==1,"no early replacement");
        w.Advance(1);reload.Advance(ticks);
        check(pack.Count==2&&pack[1].Number==3&&pack[1].Level==1&&p.Spirit==spirit-w.I("wolfCost")&&
            Storage.Hash(w)==Storage.Hash(reload),"new summon gets new identity and spends mana across reload");
        pack[0].Health=0;Reject(()=>Round(w),"dead wolf cannot remain in pack");

        foreach(var path in new[]{Discipline.Spell,Discipline.Spirit,Discipline.Body}){
            var ground=Region.Generate(315,0,96,96,pixels:Enumerable.Repeat((byte)Ground.Grass,96*96).ToArray());
            var sim=new World(418,0,rules,new(New().Config){["socialWalk"]=0,["plunder"]=0},maps:[ground]);
            sim.Apply(rules,new(sim.Config){["harmChance"]=10,["mindPMalice"]=4,["artisanRate"]=0,
                ["raidRate"]=0,["evadeWill"]=0,["strikeSpread"]=0});
            var attacker=Initiate(sim,path);attacker.Until=Month;var victim=Initiate(sim,Discipline.Spirit);victim.Until=Year;
            var design=Design.Mirror;
            string key=$"gear.{(int)design}.0.0";
            check(sim.SetOffer(key,new Offer(0))&&sim.BuyTreasure(attacker,key),"equip school item "+path);
            var item=attacker.Bag.Gear.Single(g=>g.Kind==design);
            sim.Haunt(attacker,10,"实测");
            string immutable=Storage.Hash(sim);var hit=sim.PreviewSchool(attacker)!.Value;
            check(Storage.Hash(sim)==immutable&&item.Charge==100,"preview spends no gear or spirit "+path);
            var mirror=Round(sim);sim.Advance(Month);mirror.Advance(Month);
            check(attacker.Encounter is {Motive:DuelMotive.Assault,Rounds.Count:0}&&victim.Encounter==attacker.Encounter&&
                victim.Wolves!.Count==2&&Storage.Hash(sim)==Storage.Hash(mirror),"assault reserved before pack interception "+path);
            if(path==Discipline.Body){
                // A rested defender can run out of reach. Check the footwork independently of the hit outcome.
                var rested=Round(sim);var runner=rested.Get(victim.Id)!;
                var start=runner.Encounter!;var legs=start.Live!.B;
                bool ran=false;
                check(runner.Fatigue==0&&start.Live.A.Casts==0,"rested defender before first body assault windup");
                var result=BattleClock.Until(rested,start,d=>{
                    ran|=legs.SpacingStep&&runner.Fatigue>0;
                    return !d.Ongoing;
                },"rested assault settlement");
                check(ran&&legs.Casts==0&&result.Rounds.Count<=1&&result.Chase==null&&result.Fallen==0,
                    "rested defender spends stamina spacing without counterattack or pursuit");

                // The interception case needs a reachable target in both timelines.
                victim.Fatigue=mirror.Get(victim.Id)!.Fatigue=1;
            }
            var assault=BattleClock.Finish(sim,attacker.Encounter!);mirror.Advance(sim.Tick-mirror.Tick);
            bool singleOpening=path==Discipline.Spirit?
                assault.Rounds.Count is >0 and <=2&&assault.Rounds.All(r=>!r.SecondLeads&&!r.Miss&&r.Attack.Move==WolfBite):
                assault.Rounds is [{SecondLeads:false,Miss:false}]&&assault.Attack.Move==hit.Name;
            check(singleOpening&&assault.Chase==null&&assault.Fallen==0,"one assault opening without pursuit "+path);
            check(attacker.History.Count(e=>e.Type==Deed.Malice&&e.Other==victim.Id&&e.Tick==assault.Started)==1&&
                attacker.History.Count(e=>e.Type==Deed.Duel&&e.Other==victim.Id&&e.Tick==assault.Tick)==1&&
                victim.Wolves!.Count==2&&victim.Wolves.All(wolf=>wolf.Health==1)&&
                item.Charge==100&&attacker.Spirit==100-hit.Mana&&Storage.Hash(sim)==Storage.Hash(mirror)&&
                Storage.Hash(sim)==Storage.Hash(Round(sim)),"real malice strike, no relic charge or invisible wolf guard, deterministic replay "+path);
        }
        w=New();p=Initiate(w,Discipline.Spirit);p.Until=Year*2;
        var prior=w.WolfHealth(p,p.Wolves![0]);
        check(w.AcquireWear(p,Armory.Weapon(1,Armory.Staff),true)&&w.PackLimit(p)==2&&w.WolfHealth(p,p.Wolves[0])>prior&&
            w.SchoolStrike(p,true)?.Count==2&&Storage.Hash(w)==Storage.Hash(Round(w)),"staff strengthens existing pack without conjuring extra wolves");
    }
}
