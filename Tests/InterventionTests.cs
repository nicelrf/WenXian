using WenXian.Sim;
using static WenXian.Sim.World;
using static WenXian.Sim.DuelMotive;
using static WenXian.Sim.Work;

static class InterventionTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World New()=>new(418,0,rules,new(rules.Default){
            ["visitors"]=0,["insight"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,
            ["risk"]=0,["concede"]=0,["raidKill"]=100,["feudKill"]=100,["disabilityRate"]=100,
            ["fleePace"]=10,["mindPRevenge"]=4,["take"]=1,["stipend"]=0,["evadeWill"]=0
        });
        static Actor Add(World w,int rank=0,Discipline path=Discipline.Body){
            var p=w.SpawnOnLand(0,new BirthPlan{Roots=1});p.Until=30*Year;
            if(rank>0)w.PlanPath(p,path);
            for(int i=0;i<rank;i++)w.Promote(p,true);
            w.RefreshOffers(p);return p;
        }
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Same(World w)=>Storage.Hash(w)==Storage.Hash(Round(w));
        bool Bad(World w){try{Round(w);return false;}catch(InvalidDataException){return true;}}
        World Ambush(){
            // Keep the projectile and the foot chase on open ground.
            var field=Region.Generate(315,0,96,96,pixels:Enumerable.Repeat((byte)Ground.Grass,96*96).ToArray());
            var sim=new World(418,0,rules,new(New().Config){["socialWalk"]=0},maps:[field]);
            var aggressor=Add(sim,1,Discipline.Spell);var target=Add(sim);
            // Leave real ground between the two when the projectile connects.
            aggressor.X=target.X-125;aggressor.Y=target.Y;
            target.Stones=500;aggressor.Until=1;
            sim.Apply(rules,new(sim.Config){["mindPMalice"]=4,["harmChance"]=10,["raidRate"]=100});
            sim.Haunt(aggressor,10,"实测");
            return sim;
        }
        var w=Ambush();var a=w.Get(1)!;var b=w.Get(2)!;
        w.Star(b);
        var exact=Round(w);
        w.Advance(1);
        var clash=a.Encounter!;
        check(w.Tick==1&&clash is {Guided:false,Motive:Wealth,Chase:null,Rounds.Count:0}&&w.DuelDeaths==0&&b.Encounter==clash,
            "autonomous raid records the same live encounter for both sides before impact");
        check(Same(w),"a raid before first impact survives a round trip");
        var copy=Round(w);
        check(copy.StayDuel(clash)==null&&Storage.Hash(copy)==Storage.Hash(w),"a stale UI reference cannot cancel a restored encounter");
        var predicted=BattleClock.Pursuit(copy,copy.Get(1)!.Encounter!);
        long interception=predicted.Chase!.End;
        w.Advance(interception-w.Tick);
        check(predicted.Chase.Caught&&w.Tick==interception&&
            w.DuelDeaths==1&&w.Books.Single().Id==b.Id,
            "autonomous raid through interception writes one biography for the favorite");
        exact.Advance(w.Tick-exact.Tick);
        check(Storage.Hash(w)==Storage.Hash(exact)&&w.Duels.Single().Fallen==b.Id&&
            w.Past[b.Id].Tick==interception&&b.History.Count==0&&w.Books.Single().Story.Contains("，卒于"),
            "single batch and stepped pursuit agree on the battle result and the biography");
        w=copy;a=w.Get(1)!;b=w.Get(2)!;clash=a.Encounter!;
        w.Advance((interception-w.Tick)/2);
        clash=a.Encounter!;
        var position=w.MotionAt(b);
        check(clash.Chase is {} path&&w.Tick>path.Start&&w.Tick<path.End&&position.X!=b.X&&position.X!=path.RunnerX,
            "stop is tested strictly between departure and interception");
        var mana=a.Spirit;int purse=b.Stones;
        var held=w.StayDuel(clash)!;
        check(held is {Stayed:true,Winner:0,Fallen:0,Ongoing:false}&&a.Encounter==null&&b.Encounter==null&&
            w.ActiveDuels.Count==0&&b.X==position.X&&b.Y==position.Y,"truce releases both at current coordinates, not the projected end");
        check(b.SevereWound&&b.Act==Heal&&b.DisabledByWound&&a.Spirit==mana&&b.Stones==purse&&
            b.Ties!.Cases!.Any(g=>g.Cause==Offense.Robbery)&&w.Chases==1&&w.Escapes==0&&w.DuelDeaths==0&&w.Estates.Count==0,
            "injury, cooldown, robbery and spent mana stand; no death, loot, ransom or fake escape");
        string hash=Storage.Hash(w);
        check(w.StayDuel(clash)==null&&w.StayDuel(held)==null&&Storage.Hash(w)==hash&&Same(w),"stop is idempotent, including a save in the middle of the original chase");
        var bad=Round(w);bad.Duels[0]=held with{Winner=1};check(Bad(bad),"a stopped pursuit cannot declare a winner");
        copy=Round(w);w.Advance(interception+50-w.Tick);copy.Advance(interception+50-copy.Tick);
        check(Storage.Hash(w)==Storage.Hash(copy)&&w.Past.Count==0&&w.Raids==1&&w.Duels.Count==1,"no delayed kill or second settlement after loading a truce");
        w=Ambush();w.Star(w.Get(2)!);w.Advance(120);
        check(w.Tick==120&&w.DuelDeaths==1&&w.Books.Single().Id==2&&Same(w),
            "batch completes all ticks through a favorite's death and preserves the biography");
        w=Ambush();w.Advance(120);
        check(w.Tick==120&&w.DuelDeaths==1&&w.Books.Count==0&&w.Past.ContainsKey(2)&&Same(w),
            "unstarred victim is retained in death records without a biography");
        w=New();a=Add(w);b=Add(w);
        w.Apply(rules,new(w.Config){["sparRate"]=100});check(w.BeginTalk(a,b,1),"paired conversation before intervention");
        w.Advance(10);
        check(a.Encounter is {Motive:Spar}&&w.Tick==10&&Same(w),
            "a spar in progress survives a batched update and reload");
        w=New();a=Add(w,1);b=Add(w,1);
        w.Apply(rules,new(w.Config){["duelForce"]=3,["roundTicks"]=9,["rounds"]=4});
        w.Star(a);w.Star(b);clash=w.Challenge(a,b,Wealth)!;
        var next=BattleClock.Until(w,clash,d=>d.Attack.Loss>0&&d.Reply.Loss>0,"both blows before truce");
        check(next.Ongoing&&next.Rounds.Count>=2&&w.StayDuel(clash)==null&&w.ActiveDuels.Count==1,
            "stale windup cannot interrupt the current live encounter");
        var strikes=next.Rounds.ToArray();
        mana=a.Spirit;held=w.StayDuel(next)!;
        check(held.Rounds.SequenceEqual(strikes)&&a.Spirit==mana&&w.DuelRounds==strikes.Length&&w.LongDuels==1&&
            a.Act==Heal&&b.Act==Heal&&Same(w),"truce settles exactly the recorded blows without another cast");
        check(w.Duels.Single() is {Rounds.Count:0} linked&&linked.Started==held.Started&&linked.Stayed&&
            a.History.Count(f=>f.Type==Deed.Duel&&f.Other==b.Id)==1&&b.History.Count(f=>f.Type==Deed.Duel&&f.Other==a.Id)==1,
            "one truce result and a personal record for each participant");
        var student=Add(w);var teacher=Add(w);w.Star(student);w.Star(teacher);
        w.Apprentice(teacher,student,true);
        check(student.Teacher==teacher.Id&&teacher.Pupils.Contains(student.Id)&&teacher.Star&&student.Star&&Same(w),
            "teacher and pupil retain separate favorites and reciprocal links");
        w.Star(student);w.Promote(student,true);
        check(!student.Star&&teacher.Star&&Same(w),"removing a favorite does not affect the teacher");
        w.Promote(student,true);w.Promote(student,true);
        check(student.Star&&student.Auto&&Same(w),"first soul ascension still marks a favorite");
        w.Star(student);w.Die(student,"实测");
        check(!w.Books.Any(bk=>bk.Id==student.Id)&&Same(w),"an unstarred former favorite has no biography");
        w=new World(418,0,rules,maps:[Region.Generate(418,0,64,64),Region.Generate(418,1,64,64)]);
        var traveler=Add(w,2);w.Star(traveler);int dest=w.LandSpot(1);
        check(w.Send(traveler,dest,true)&&!traveler.History.Any(f=>f.Type==Deed.Cross),"no premature crossing entry at departure");
        w.Advance(traveler.Until-w.Tick);
        check(traveler.History.Count(f=>f.Type==Deed.Cross&&f.Where==dest&&f.Text.Contains("抵达"))==1&&Same(w),"arrival points at the flight destination exactly once");

        w=New();teacher=Add(w);a=Add(w);student=Add(w);
        w.Star(teacher);w.SeedHistoricalArt(teacher);w.SeedHistoricalArt(teacher);
        string original=Storage.Hash(w);
        check(!w.GuideLesson(teacher,teacher,1)&&!w.GuideLesson(teacher,student,900)&&!w.GuideLesson(teacher,student,-2)&&
            Storage.Hash(w)==original,"invalid art and self-teaching are rejected before any change");
        student.Act=Heal;
        check(!w.GuideLesson(teacher,student,0)&&student.Teacher==0&&teacher.Pupils.Count==0,"a busy candidate can't accidentally become an apprentice");
        student.Act=Rest;
        check(w.GuideLesson(teacher,student,1)&&teacher.Pupils.SequenceEqual(new[]{student.Id})&&student.Pending==1&&
            a.Teacher==0&&w.Laws[1].Holders==1&&student.Arts.Count==0&&student.History.Any(f=>f.Type==Deed.Teacher&&f.Text.Contains("天道")),
            "targeted intervention names the pupil and the chosen law, not the first in either list");
        w.Advance(1);copy=Round(w);exact=Round(w);
        w.Die(teacher,"身故");w.Advance(w.I("lesson")*Month);
        check(student.Arts.Count==0&&w.Laws[1].Holders==0&&w.Laws[1].Shrine==teacher.Site&&!student.History.Any(f=>f.Type==Deed.Learn)&&Same(w),
            "death during teaching leaves the unique art at its shrine without a false acquisition");
        w=copy;teacher=w.Get(1)!;student=w.Get(3)!;
        w.Advance(teacher.Until-w.Tick);while(exact.Tick<w.Tick)exact.Advance(1);
        check(student.Arts.SequenceEqual(new[]{1})&&w.Laws[1].Holders==2&&w.Laws[1].Lineage[^1] is {Source:1,Person:3,Kind:Succession.Lesson}
            &&Storage.Hash(w)==Storage.Hash(exact),"in-progress lesson resumes, exactly one real acquisition with source");
        // A teacher may immediately set out after completing a lesson. Exercise repeat teaching
        // with both parties actually at rest, without overriding their next autonomous decision.
        w=New();teacher=Add(w);student=Add(w);
        w.SeedHistoricalArt(teacher);w.SeedHistoricalArt(student);w.GuideLesson(teacher,student,-1);
        check(!w.GuideLesson(teacher,student,1)&&!w.GuideLesson(student,teacher,-1)&&w.GuideLesson(teacher,student,0)&&teacher.Pupils.Count==1,
            "existing disciple can be taught another art without repeating initiation or reversing the lineage");
        w=New();teacher=Add(w,1);student=Add(w);
        check(!w.GuideLesson(teacher,student,0)&&student.Teacher==0&&w.LessonBlock(teacher,student,0).Contains("筑基"),
            "failing the rank requirement cannot create a partial apprenticeship");
        var spell=w.SpawnOnLand();w.PlanPath(spell,Discipline.Spell);w.Promote(spell,true);
        check(!w.GuideLesson(teacher,spell,0)&&spell.Teacher==0&&w.LessonBlock(teacher,spell,0).Contains("体修"),
            "cross-school mismatch explains the restriction and leaves both free");
        check(w.GuideLesson(teacher,student,-1)&&student.Teacher==teacher.Id&&student.Arts.Count==0&&student.Act!=Learn&&Same(w),
            "apprenticeship alone is possible with no eligible technique");
        for(int i=0;i<5;i++)w.GuideLesson(teacher,Add(w),-1);
        check(teacher.Pupils.Count==6&&!w.GuideLesson(teacher,Add(w),-1),"guided and autonomous teaching share the pupil limit");
    }
}
