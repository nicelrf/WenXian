using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckDispositionField(Rules rules,Action<bool,string> check){
        World Reload(World w)=>Storage.Decode(Storage.Encode(w),rules);
        static int Changes(Actor p)=>p.History.Count(h=>h.Type==Deed.Tempered);
        static bool Stable(Actor p,Actor before)=>p.Type==before.Type&&p.Values.SequenceEqual(before.Values)&&
            p.Origin==before.Origin;

        // Flood the same cell twice. In one branch the victim has a sword of
        // their own. In the other, a volunteer actually flies the round trip.
        const int side=64,cell=32*side+32,bank=cell+5;
        var grass=Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray();
        var map=Region.Generate(418,0,side,side,pixels:grass);
        var pool=(byte[])grass.Clone();
        for(int i=0;i<pool.Length;i++)if(i!=bank&&map.DistanceSquared(i,cell)<=25)pool[i]=0;
        bool launched=false;
        for(int seed=1;seed<=32&&!launched;seed++){
            var w=new World(seed,0,rules,new(rules.Default){["swordRange"]=20},[map.Copy()]);
            int detached=Array.FindIndex(Natures,n=>n.Name=="薄情"),devoted=Array.FindIndex(Natures,n=>n.Name=="重情");
            var victim=w.SpawnAt(0,cell,new BirthPlan{Type=5,NatureIds=[detached]});
            var helper=w.SpawnAt(0,bank,new BirthPlan{Type=8,Goal=1,Roots=1,NatureIds=[1,6,8]});
            w.GiveSword(helper);helper.Until=Year;
            var solo=Reload(w);
            w.Reshape(0,(byte[])pool.Clone());
            w.Advance(1);
            if(victim.Rescue is not {Mode:Way.Sword} flight)continue;
            // Give the isolated gratitude test enough time for the slower sword.
            victim.Water!.Health=500;
            launched=true;
            var self=solo.Get(victim.Id)!;
            solo.GiveSword(self);solo.Reshape(0,(byte[])pool.Clone());solo.Advance(flight.Land);
            check(self.Water==null&&self.Rescue==null&&solo.Cell(self.Site)==bank&&
                self.History.Any(h=>h.Type==Deed.Reach)&&Changes(self)==0&&self.Origin==Origin.Heaven&&
                self.Temper.Name=="薄情"&&Owed(self,helper.Id)==null,
                "escaping on one's own sword creates no gratitude or change of heart");
            w.Advance(flight.Aboard-w.Tick);
            check(victim.Rescue==flight&&victim.Origin==Origin.Heaven&&Changes(victim)==0&&Owed(victim,helper.Id)==null,
                "boarding a rescue flight is not yet a completed rescue");
            var copy=Reload(w);
            long remaining=flight.Land-w.Tick;
            w.Advance(remaining-1);
            check(victim.Rescue!=null&&Changes(victim)==0&&victim.Temper.Name=="薄情"&&Owed(victim,helper.Id)==null,
                "no gratitude or change of heart one tick before reaching the bank");
            w.Advance(1);copy.Advance(remaining);
            check(victim.Water==null&&victim.Rescue==null&&victim.Site==helper.Site&&
                victim.Temper.Name=="重情"&&Changes(victim)==1&&victim.History.Any(h=>h.Type==Deed.Tempered&&
                    h.Tick==flight.Land&&h.Other==helper.Id&&h.Change?.From==detached&&h.Change.To==devoted)&&
                Owed(victim,helper.Id)?.Kind==Grace.Rescue&&Stable(victim,self)&&Storage.Hash(w)==Storage.Hash(copy),
                $"sword landing records gratitude once with the actual helper, replay from mid-flight (seed {seed})");
            check(w.Disposition(victim,Aid)>solo.Disposition(self,Aid),
                "being saved, compared with self-rescue, changes the same person's disposition toward helping");
        }
        check(launched,"a volunteer answered the call without a scripted rescue");

        // Same lesson and participants. An actual crisis interrupts one
        // branch. The other must wait for the last tick to count as teaching.
        var lessonGround=Region.Generate(710,0,64,64,pixels:Enumerable.Repeat((byte)Ground.Grass,64*64).ToArray());
        var school=new World(710,0,rules,new(rules.Default){["insight"]=0,["risk"]=0},[lessonGround]);
        var master=school.SpawnOnLand(0,new BirthPlan{Values=Enumerable.Repeat(100,8).ToArray()});
        var pupil=school.SpawnOnLand();
        check(school.SeedHistoricalArt(master)&&school.Apprentice(master,pupil,true)&&school.BeginLesson(master,pupil,0),
            "master and pupil begin the same lesson");
        school.Laws[0].Cost=100;
        var interrupted=Reload(school);
        var ill=interrupted.Get(master.Id)!;ill.Stress=99.99;
        interrupted.Advance(Month);
        check(ill.Devil&&ill.Pending<0&&interrupted.Get(pupil.Id)!.Arts.Count==0&&
            Changes(ill)==0&&ill.History.All(h=>h.Tag!=FactTag.Lesson),
            "a lesson interrupted by loss of control records neither a transmission nor a change of heart");
        school.Advance(school.I("lesson")*Month-1);
        check(Changes(master)==0&&master.History.All(h=>h.Tag!=FactTag.Lesson)&&pupil.Arts.Count==0,
            "no transmission until the pupil completes the lesson");
        var finalTick=Reload(school);
        school.Advance(1);finalTick.Advance(1);
        check(master.History.Any(h=>h.Tag==FactTag.Lesson&&h.Other==pupil.Id&&h.Tick==school.Tick)&&
            pupil.Arts.Contains(0)&&Owed(pupil,master.Id)?.Kind==Grace.Lesson&&Changes(master)==0&&Changes(pupil)==0&&
            Stable(master,ill)&&master.NatureKeys.SequenceEqual(ill.NatureKeys)&&Storage.Hash(school)==Storage.Hash(finalTick),
            "a completed lesson leaves a real debt and named history without granting any automatic disposition");

        // Pressure comes from a conflicting active art. Suspend it, finish the
        // low-pressure interval, and resume it to force a genuine relapse.
        var trial=new World(710,0,rules,new(rules.Default){["risk"]=0,["insight"]=0,["releaseMonths"]=4,["strain"]=10});
        var actor=trial.SpawnOnLand(0,new BirthPlan{Values=Enumerable.Repeat(100,8).ToArray()});
        trial.SeedHistoricalArt(actor);trial.Laws[0].Cost=100;
        // Avoid an unfinished trip delaying the first calming action after relapse.
        foreach(var k in new[]{Away,Wander,Seek,Calm})trial.Attune(actor,k,2);
        var start=Reload(trial).Get(actor.Id)!;
        actor.Stress=99.9;trial.Advance(Month);
        check(actor.Devil&&actor.Act==Calm&&Changes(actor)==0&&trial.SetActive(actor,0,false),
            "first loss of control does not by itself change disposition");
        actor.Stress=19;trial.Advance(Month);
        check(!actor.Devil&&actor.DarkPath&&actor.SteadyMonths==0&&Changes(actor)==0,
            "lucidity alone does not change disposition");
        trial.Advance((trial.I("releaseMonths")-1)*Month);
        check(actor.DarkPath&&actor.SteadyMonths==trial.I("releaseMonths")-1&&Changes(actor)==0,
            "the stability interval must be complete");
        var saved=Reload(trial);
        trial.Advance(Month);saved.Advance(Month);
        check(!actor.DarkPath&&actor.NatureKeys.SequenceEqual(start.NatureKeys)&&Changes(actor)==0&&
            actor.History.Any(h=>h.Type==Deed.Clean&&h.Tick==trial.Tick)&&Storage.Hash(saved)==Storage.Hash(trial),
            "release is recorded on the final saved month without automatically changing disposition");
        var resting=saved.Get(actor.Id)!;resting.Act=Calm;
        double recovery=saved.StressRate(resting);
        check(recovery==-saved.C("calm"),"release gives no hidden bonus while calming down");
        check(trial.SetActive(actor,0,true)&&trial.Pressure(actor)>0,"reactivating the same art restores pressure");
        actor.Stress=99.9;
        var beforeRelapse=Reload(trial);
        trial.Advance(Month);beforeRelapse.Advance(Month);
        check(actor.Devil&&Changes(actor)==0&&Stable(actor,start)&&actor.NatureKeys.SequenceEqual(start.NatureKeys)&&
            actor.History.Any(h=>h.Type==Deed.Relapse&&h.Tick==trial.Tick)&&
            actor.Act==Calm&&trial.StressRate(actor)==recovery&&
            Storage.Hash(trial)==Storage.Hash(beforeRelapse),
            "relapse changes only the actual demonic state, preserving personality, disposition and origin");
    }
}
