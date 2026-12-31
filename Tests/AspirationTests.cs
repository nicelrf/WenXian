using static WenXian.Sim.Lore;

namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckAspirations(Rules rules,Action<bool,string> check){
        var neutral=new Dictionary<string,double>(rules.Default){
            ["visitors"]=0,["artisanRate"]=0,["sectChance"]=0,["natureWeight"]=0,
            ["risk"]=0,["shopChance"]=0
        };
        var w=new World(418,0,rules,neutral);
        Actor Add(Aspiration aim)=>w.SpawnOnLand(0,new BirthPlan{Goal=(int)aim,NatureIds=[HeartId("平和")],
            Roots=1,Type=0,Values=Enumerable.Repeat(50,8).ToArray()});
        check(AspirationChoices.Length==11&&AspirationChoices.Select(aim=>Add(aim).Aim).SequenceEqual(AspirationChoices)&&
            w.CheckPlan(new BirthPlan{Goal=RetiredAspiration})!="",
            "the eleven remaining goals can be selected; the retired goal is rejected");
        var p=w.People[0];p.Until=20*Year;
        int[] Draws()=>Enumerable.Range(0,1000).Select(i=>w.FirstGoal(p,i*1000+500)).ToArray();
        var first=Draws();
        p.NatureIds=[HeartId("善良"),HeartId("无私")];
        check(first.Distinct().Count()==11&&!first.Contains(RetiredAspiration)&&first.SequenceEqual(Draws()),
            "all remaining goals can arise naturally; at 0% nature does not affect the draw");
        p.Values=Enumerable.Repeat(93,8).ToArray();
        check(!first.SequenceEqual(Draws()),"personality changes the distribution at 0% nature");
        p.Values=Enumerable.Repeat(50,8).ToArray();
        w.Apply(rules,new(neutral){["natureWeight"]=100});
        p.NatureIds=[HeartId("忠义")];
        double loyal=w.GoalPreference(p,Aspiration.GuardCourt);
        p.NatureIds=[HeartId("薄情")];
        check(loyal>w.GoalPreference(p,Aspiration.GuardCourt),"nature changes the preference when enabled");
        w.Apply(rules,neutral);

        var isolated=new World(418,0,rules,neutral);
        var a=isolated.SpawnOnLand(0,new BirthPlan{Goal=0,Values=Enumerable.Repeat(50,8).ToArray()});
        a.Until=20*Year;
        isolated.Advance(3*Year);
        isolated.FactOf(a,Deed.Aid,"为同道疗伤",tag:FactTag.Tended);
        check(a.GoalExperiences==null,"a completed rescue no longer adds aspiration evidence");
        isolated.FactOf(a,Deed.Spar,"与同道切磋");
        isolated.FactOf(a,Deed.Spar,"当日再与另一位同道切磋");
        check(a.Goal==0&&a.GoalExperiences is [{Points:7}],"routine actions on the same day do not turn into a new goal");
        isolated.Advance(Year);
        isolated.FactOf(a,Deed.Spar,"再次与同道切磋");
        var replay=Storage.Decode(Storage.Encode(isolated),rules);
        check(a.Goal==0&&Storage.Hash(isolated)==Storage.Hash(replay),"pending goal experience round trips without an early change");
        foreach(var world in new[]{isolated,replay}){
            world.Advance(Year);
            world.FactOf(world.Get(a.Id)!,Deed.Spar,"再度与同道切磋");
        }
        check(a.Aim==Aspiration.Duel&&a.Intent.Contains("切磋")&&a.History.Count(f=>f.Type==Deed.Vow)==1&&
            Storage.Hash(isolated)==Storage.Hash(replay),"years of sparring change the current goal, with a biography and identical replay");
        isolated.EncourageGoal(a,Aspiration.FoundCourt,"亲自筹资",32);
        isolated.ReconsiderGoal(a);
        check(a.Aim==Aspiration.Duel&&a.GoalChangedAt==5*Year,"a major event cannot switch the goal again immediately");
        var preview=new MindFrame();isolated.Observe(a,preview);
        check(preview.Valid(isolated.Tick)&&preview.Goal==(int)Aspiration.Duel,"decision history can carry the last ambition id");

        var founder=w.People.Single(person=>person.Aim==Aspiration.FoundCourt);
        founder.Stones=1000;
        check(w.FoundingMotive(founder),"founding aspiration supplies a founding motive at 0% nature");
        var challenger=w.People.Single(person=>person.Aim==Aspiration.Duel);
        double challenge=w.SparInterest(challenger);
        challenger.Goal=(int)Aspiration.Longevity;
        check(challenge>w.SparInterest(challenger),"the duelling aspiration raises sparring interest");

        p.Goal=RetiredAspiration;
        p.GoalExperiences=[new((Aspiration)RetiredAspiration,13,w.Tick,"过去曾出手救人")];
        check(w.Possess(p),"the existing save can contain a suspended retired goal");
        var restored=Storage.Decode(Storage.Encode(w),rules);
        var recovered=restored.Get(p.Id)!;
        check(recovered.Aim==Aspiration.Friends&&recovered.GoalExperiences==null&&
            restored.Control?.Goal==(int)Aspiration.Friends&&restored.Get(founder.Id)?.Aim==Aspiration.FoundCourt,
            "only the retired goal is reassigned; possession and the other saved goals stay valid");
        check(Storage.Hash(Storage.Decode(Storage.Encode(restored),rules))==Storage.Hash(restored),
            "the updated save reloads with the same remaining aspirations");

        CheckCraftAspirations(rules,neutral,check);
    }

    static void CheckCraftAspirations(Rules rules,Dictionary<string,double> config,Action<bool,string> check){
        var world=new World(420,0,rules,config,[Region.Generate(420,0,64,64,
            pixels:Enumerable.Repeat((byte)Ground.Grass,64*64).ToArray())]);
        var apprentice=world.SpawnOnLand(0,new BirthPlan{Goal=0,Values=Enumerable.Repeat(50,8).ToArray()});
        var shop=apprentice.Shop;
        world.ChooseTrade(apprentice,Vocation.Scribe);
        shop.Known|=1UL<<(int)Design.Fire;
        apprentice.Bag.Sheets=200;apprentice.Bag.Ink=200;
        for(int year=0;year<5;year++){
            world.Set(apprentice,Work.Rest,2*Year,"百工试验");
            shop.Next=world.Tick;shop.Order=Design.Fire;
            world.WorkAtBench(apprentice);
            shop.Next=world.Tick+2*Year;
            world.Advance(Year);
        }
        check(shop.WorkTurns>=5&&apprentice.Aim==Aspiration.Longevity&&apprentice.GoalExperiences==null,
            "real bench shifts over five years keep production and the original aspiration");

        void Brew(Actor brewer){
            world.Halt(brewer,"炼丹试验");
            world.MakeDrug(brewer,Medicine.Dew,0,world.Cell(brewer.Site),2);
            if(world.BrewMedicine(brewer,0)!="")throw new InvalidOperationException("spring draught did not start");
            // Let the furnace settle on its normal tick before the next travel decision.
            brewer.Until++;
            world.Advance(world.BrewTime(0));
            world.Halt(brewer,"炼丹试验收炉");
        }
        var brewer=world.SpawnOnLand(0,new BirthPlan{Goal=0,Values=Enumerable.Repeat(50,8).ToArray()});
        for(int i=0;i<3;i++)Brew(brewer);
        check(brewer.Bag.Doses(Medicine.Spring)==6&&brewer.MedicineSkill==9&&brewer.GoalExperiences==null,
            "routine alchemy makes medicines and builds skill without aspiration evidence");

        apprentice.GoalExperiences=[
            new(Aspiration.Craft,25,world.Tick,"经年在百工炉台磨练"),
            new(Aspiration.Duel,7,world.Tick,"仍惦记论剑")
        ];
        brewer.GoalExperiences=[new(Aspiration.Craft,20,world.Tick,"多年守炉炼药")];
        world=Storage.Decode(Storage.Encode(world),rules);
        apprentice=world.Get(apprentice.Id)!;brewer=world.Get(brewer.Id)!;
        check(apprentice.GoalExperiences is [{Aim:Aspiration.Duel}]&&brewer.GoalExperiences==null&&
            apprentice.Aim==Aspiration.Longevity&&brewer.Aim==Aspiration.Longevity,
            "load discards only pending routine craft evidence and retains other evidence and vows");

        var maker=new CraftBatch{Recipe=Design.Fire,Chance=100,Roll=0,Total=1};
        var failure=new CraftBatch{Recipe=Design.Fire,Chance=0,Roll=0,Total=1};
        apprentice.Shop.Scribe.Skill=79;
        world.FinishBatch(apprentice,Design.Fire,apprentice.Bag,failure);
        check(apprentice.Shop.Scribe.Skill==80&&apprentice.CraftMasteries==0&&
            apprentice.GoalExperiences is [{Aim:Aspiration.Duel}],
            "a failed batch may raise skill to eighty, but the milestone still awaits a usable product");
        world.FinishBatch(apprentice,Design.Fire,apprentice.Bag,maker);
        check(apprentice.CraftMasteries==(byte)CraftMastery.Scribe&&apprentice.Aim==Aspiration.Craft&&
            apprentice.History.Any(f=>f.Type==Deed.Vow&&f.Text.Contains("制符技艺大成")),
            "the first successful product after mastery can change the aspiration with a concrete reason");

        brewer.MedicineSkill=77;
        Brew(brewer);
        check(brewer.CraftMasteries==(byte)CraftMastery.Medicine&&
            brewer.GoalExperiences is [{Aim:Aspiration.Craft,Points:18}],
            "a real completed brew at mastery records the alchemy milestone once");

        var reload=Storage.Decode(Storage.Encode(world),rules);
        foreach(var sim in new[]{world,reload}){
            var artisan=sim.Get(apprentice.Id)!;
            artisan.Goal=(int)Aspiration.Longevity;
            artisan.GoalExperiences=null;
            sim.FinishBatch(artisan,Design.Fire,artisan.Bag,maker);
            sim.Advance(2*Month);
        }
        check(world.Get(apprentice.Id)!.Aim==Aspiration.Longevity&&world.Get(apprentice.Id)!.GoalExperiences==null&&
            Storage.Hash(world)==Storage.Hash(reload),
            "saved mastery does not award duplicate evidence and continues identically after loading");
    }
}
