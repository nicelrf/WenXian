using WenXian.Sim;
using static WenXian.Sim.World;
using static WenXian.Sim.Work;

static class CraftWorkTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World New(int seed=418)=>new(seed,0,rules,new(rules.Default){
            ["artisanRate"]=0,["learnTrade"]=100,["craftMonths"]=1,["craftBase"]=100,
            ["craftTurns"]=2,["forgeWear"]=0,["findWear"]=0,["visitors"]=0,["shopChance"]=0,
            ["sectChance"]=0,["insight"]=0,["copyTurns"]=0,["stipend"]=0
        });
        static Actor Add(World w,int site=0){
            var a=w.SpawnOnLand(site);a.Until=w.Tick+50*Year;return a;
        }
        World Load(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Reject(World w){try{Load(w);return false;}catch(InvalidDataException){return true;}}
        var w=New();var a=Add(w);var b=Add(w);var c=Add(w);
        w.SetVocation(a,Vocation.Forge);
        check(w.Apprentice(a,b,true)&&b.Shop.Job==Vocation.Forge&&b.Shop.Entry==CraftEntry.Teacher&&
            b.Shop.Guide==a.Id&&b.History.Count(f=>f.Type==Deed.Craft&&f.Other==a.Id)==1,
            "apprenticeship records the actual artisan and one entry");
        w.SetVocation(c,Vocation.None);c.Bag.Drawings[(int)Design.Fire]=1;
        w.Apprentice(a,c,true);w.Advance(2*Month);
        check(c.Shop is {Job:Vocation.None,Paused:true,WorkTurns:0}&&Load(w).Get(c.Id)!.Shop.Paused,
            "manual stop survives a teacher, a drawing and reload");
        w=New();a=Add(w);b=Add(w);check(w.BeginTalk(a,b,1),"paired conversation before learning");
        w.SetVocation(b,Vocation.Scribe);b.Shop.Scribe.Skill=15;w.Advance(1);
        check(a.Shop.Entry==CraftEntry.Meeting&&a.Shop.Job==Vocation.Scribe&&a.Shop.Guide==b.Id&&a.Shop.Joined==1,
            "actual social encounter with an experienced scribe opens the vocation");
        w=New();a=Add(w);a.Bag.Drawings[(int)Design.Spring]=1;
        a.Act=Meditate;w.Advance(Month);
        check(a.Shop is {Entry:CraftEntry.Drawing,Job:Vocation.Scribe,MissedPractice:1}&&a.Shop.Knows(Design.Spring)&&a.Xp==0,
            "studying an acquired drawing is a real shift, no parallel meditation");
        w=New();a=Add(w);w.Apply(rules,new(w.Config){["learnTrade"]=0});a.Bag.Drawings[0]=1;
        w.Advance(Month);w=Load(w);a=w.Get(a.Id)!;w.Apply(rules,new(w.Config){["learnTrade"]=100});
        w.Advance(Month*3);
        check(a.Shop.Job==Vocation.None&&a.Shop.Attempts!=0,"unsuccessful drawing contact never rerolls after reload or changed chance");
        b=Add(w);w.SetVocation(b,Vocation.Forge);w.Apprentice(b,a,true);
        check(a.Shop.Entry==CraftEntry.Teacher,"different opportunity still valid after a failed contact");

        var sword=Armory.Get(0,BodySlot.Bracers,Affinity.Attack);
        w=New();a=Add(w);a.Act=Meditate;a.Bag.Ore=0;a.Stones=0;
        w.CommissionWear(a,sword);w.Advance(Month);
        check(a.Xp>0&&a.Shop.WorkTurns==0&&a.Bag.Hide==1&&a.Shop.Forge.Batch==null,
            "unaffordable partial supply leaves both the month and remaining materials intact");
        a.Stones=2;double before=a.Xp;w.Advance(Month);
        check(a.Xp==before&&a.Bag.Ore==2&&a.Stones==0&&a.Shop.WorkTurns==1,"paid restock takes exactly one shift");
        w.Advance(Month);
        check(a.Shop.Forge.Batch is {Done:1,Total:2,Units:2,Extra:1}&&a.Bag.Ore+a.Bag.Hide==0&&w.WearSeq==0&&
            a.Xp==before&&a.Shop.MissedPractice==2,"paid bracer in progress has no saleable ID or double practice");
        var copy=Load(w);var first=copy.Get(a.Id)!;var unfinished=first.Shop.Forge.Batch!;
        unfinished.Done=unfinished.Total;check(Reject(copy),"reject completed work disguised as a pending order");
        unfinished.Done=1;unfinished.WearKey=Armory.Get(0,BodySlot.Bracers,Affinity.Myth).Key;
        check(Reject(copy),"reject mythic production in a save");
        unfinished.WearKey=0;unfinished.Recipe=Design.Needle;
        check(Reject(copy),"reject two outputs from one input");
        copy=Load(w);
        foreach(var z in new[]{w,copy}){
            var maker=z.Get(a.Id)!;
            z.SetVocation(maker,Vocation.None);z.Advance(Month);
            z.Apply(rules,new(z.Config){["craftTurns"]=8,["craftBase"]=5});
            z.SetVocation(maker,Vocation.Forge);maker.Act=Heal;z.RefreshOffers(maker);z.Advance(Month);
            if(maker.Shop.Forge.Batch?.Done!=1||maker.Xp<=before||z.WearSeq!=0)throw new Exception("paused batch advanced");
            maker.Act=Rest;z.RefreshOffers(maker);z.Advance(Month);
        }
        check(Storage.Hash(w)==Storage.Hash(copy)&&w.WearSeq==1&&a.Wearing(BodySlot.Bracers) is {Source:WearSource.Crafted}&&
            a.Shop.Forge.Made==1&&a.Shop.WorkTurns==3&&a.Bag.Ore+a.Bag.Hide==0,
            "reload, pause, injury, change of rules, resume: original time and odds, one bracer");
        var piece=a.Wearing(BodySlot.Bracers)!;b=Add(w);c=Add(w,1);
        check(!w.GiveWear(a,b,piece)&&w.ChangeWear(a,piece)&&!w.GiveWear(a,c,piece)&&
            !w.GiveWear(a,a,piece)&&!w.GiveWear(a,b,new Wearable{Id=piece.Id,Key=piece.Key}),
            "no worn, remote, self or forged gift");
        b.Act=Heal;check(!w.GiveWear(a,b,piece),"a busy recipient cannot be given an item");b.Act=Rest;
        int purse=a.Stones+b.Stones;
        check(w.GiveWear(a,b,piece)&&!w.GiveWear(a,b,piece)&&!w.ChangeWear(a,piece)&&a.Bag.AttireItems!.Count==0&&
            b.Wearing(BodySlot.Bracers)==piece&&piece.FirstOwner==a.Id&&w.WearSeq==1&&a.Stones+b.Stones==purse&&
            a.History[^1].Other==b.Id&&b.History[^1].Other==a.Id,"same physical gift once, provenance retained, both histories and unchanged money");
        w.Die(a,"测试",b);w=Load(w);
        check(w.Get(b.Id)!.Bag.AttireItems?.Single().Id==piece.Id&&w.WearSeq==1,"death of giver cannot pass on the gift twice");
        w=New();a=Add(w);b=Add(w);w.CommissionWear(a,sword);w.Advance(Month);w.Die(a,"测试",b);
        check(w.WearSeq==0&&b.Bag.Ore==2&&b.Bag.Hide==1&&Load(w).WearSeq==0,"unfinished paid inputs are neither inherited anew nor finished by death");

        w=New();a=Add(w);w.PlanPath(a,Discipline.Spell);w.Promote(a,true);a.Spirit=0;a.Act=Meditate;
        var high=Armory.Get(1,BodySlot.Crown,Affinity.Defense);
        check(!w.CommissionWear(a,high)&&!w.CommissionWear(a,Armory.Get(0,BodySlot.Crown,Affinity.Myth))&&
            !w.CommissionWear(a,sword with {Price=0}),"mastery gate, myth restriction and exact catalogue identity");
        w.CommissionWear(a,sword);w.Advance(Month);
        check(a.Spirit==0&&a.Xp==0&&a.Shop.Forge.Batch!=null,"no spirit refill or experience during an actual forge shift");
        a.Shop.Known|=1UL<<(int)Design.Fire;
        w.Commission(a,Design.Fire);w.Advance(Month);w=Load(w);a=w.Get(a.Id)!;
        check(a.Shop.Forge.Batch?.Done==1&&a.Shop.Scribe.Batch?.Done==1&&a.Bag.Brushes==1,"switching benches preserves both unfinished projects");
        w.Advance(Month);w.SetVocation(a,Vocation.Forge);w.Advance(Month);
        check(a.Shop.Forge.Made==1&&a.Shop.Scribe.Made==1&&a.Bag.Papers.Sum(s=>s.Count)==3&&w.WearSeq==1,"each bench produces once");
        w=New();a=Add(w);w.Apply(rules,new(w.Config){["craftBase"]=5});w.CommissionWear(a,sword);
        w.Advance(Month);var failed=a.Shop.Forge.Batch!;
        if(failed.Succeeded)throw new Exception("wrong deterministic failure fixture");
        w.Advance(Month);check(a.Shop.Forge.Failed==1&&a.Bag.Ore+a.Bag.Hide==0&&w.WearSeq==0,"failed work spends one set of inputs and yields no item");
        foreach(string name in new[]{"craftTurns","forgeWear","learnTrade"}){
            var old=Storage.Hash(w);
            try{w.Apply(rules,new(w.Config){[name]=-1});throw new Exception(name);}catch(InvalidDataException){}
            check(old==Storage.Hash(w),"invalid rule rejected without mutation "+name);
        }

        w=New();a=Add(w);b=Add(w);w.PlanPath(a,Discipline.Spell);w.Promote(a,true);
        w.PlanPath(b,Discipline.Body);w.Promote(b,true);a.Shop.Forge.Skill=100;
        var gloves=Armory.Weapon(1,Armory.Gloves);
        (a.Bag.Ore,a.Bag.Hide)=ForgeCost(gloves);
        check(w.CommissionWear(a,gloves)&&!w.CommissionWear(a,Armory.Get(1,BodySlot.Weapon,Affinity.Myth)),
            "spell smith can accept a body weapon order, never a myth recipe");
        w.Advance(Month);copy=Load(w);
        foreach(var sim in new[]{w,copy})sim.Advance((w.ForgeTurns(gloves)-1)*Month);
        var gauntlets=a.Bag.AttireItems!.Single();
        check(!gauntlets.Equipped&&gauntlets.FirstOwner==a.Id&&gauntlets.Source==WearSource.Crafted&&
            w.MarketAt(a.Site).Stock[Armory.MarketCode(gloves)]==1&&Storage.Hash(w)==Storage.Hash(copy),
            "spell smith makes a tradeable pair of gloves and does not equip them after reload");
        b.Stones=10000;
        check(w.SeekGoods(b,Armory.MarketCode(gloves))&&b.Wearing(BodySlot.Weapon)==gauntlets&&
            a.Bag.AttireItems!.Count==0&&w.WearSeq==1&&Storage.Hash(w)==Storage.Hash(Load(w)),
            "the actual crafted weapon is bought and auto-equipped with the smith recorded");
        int total=0;
        for(int rank=0;rank<5;rank++){
            w=New();a=Add(w);a.Shop.Forge.Skill=100;a.ManualWear=true;
            for(int n=0;n<rank;n++)w.Promote(a,true);
            a.NaturalEnd=a.Until=Year*500;
            foreach(var d in Armory.All.Where(d=>d.Rank==rank&&!d.Myth)){
                (a.Bag.Ore,a.Bag.Hide)=ForgeCost(d);
                if(!w.CommissionWear(a,d))throw new Exception("rejected "+d.Name);
                w.Advance(Month*w.ForgeTurns(d));
                if(a.Shop.Forge.Batch!=null||a.Bag.Ore+a.Bag.Hide!=0||a.Bag.AttireItems?[^1] is not {Equipped:false,Source:WearSource.Crafted} last||
                   last.Key!=d.Key||last.FirstOwner!=a.Id||last.Created!=w.Tick)throw new Exception("bad output "+d.Name);
                total++;
            }
            check(w.WearSeq==(rank==0?360:396)&&a.Shop.Forge.Made==w.WearSeq&&Storage.Hash(w)==Storage.Hash(Load(w)),
                $"realm {rank}: {w.WearSeq} regular items, exact material debits, manual wear respected and save replay");
        }
        check(total==1944,"all 1,944 regular wearable recipes produced");
    }
}
