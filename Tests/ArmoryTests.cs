using System.Diagnostics;
using System.Text;
using WenXian.Sim;
using static WenXian.Sim.World;
using static WenXian.Sim.BodySlot;
using static WenXian.Sim.Affinity;

static class ArmoryTests {
    static bool Near(double a,double b)=>Math.Abs(a-b)<1e-7*Math.Max(1,Math.Abs(a));
    public static void Run(Rules rules,Action<bool,string> check,string output){
        var all=Armory.All;
        check(all.Count==1993&&all.Select(d=>d.Name).Distinct().Count()==1993&&all.Select(d=>d.Key).SequenceEqual(Enumerable.Range(0,1993)),
            "1993 distinct names and stable keys");
        var groups=all.Where(d=>!d.Myth).GroupBy(d=>(d.Rank,d.Slot,d.Focus)).ToList();
        check(groups.Count==196&&groups.All(g=>g.Count()==(g.Key.Slot==Weapon?9:10)&&
            g.Select(d=>d.Bonus).Distinct().Count()==g.Count()&&g.Select(d=>d.Style).Distinct().Count()==g.Count()),
            "196 groups with distinct bonuses, nine weapon styles, ten styles in other slots");
        check(all.Count(d=>d.Slot==Weapon&&!d.Myth)==144&&all.Count(d=>d.Slot==Weapon&&d.Myth)==4&&
            !all.Any(d=>d.Slot==Weapon&&d.Rank==0),"144 regular and 4 myth weapons, no qi weapons");
        check(all.All(d=>{
            var b=d.Bonus;
            int[] stats=[b.Attack,b.Defense,b.Mana,b.Months];
            return d.Myth?stats.All(n=>n>0):stats.Count(n=>n>0)==2&&stats[(int)d.Focus]>0;
        }),"two bonuses including the focus on regular gear, all four on every myth piece");
        string CraftColumns(Pattern d){
            if(d.Myth)return "不可打造,,,,";
            var (ore,hide)=ForgeCost(d);
            return $"炼器师,{d.Rank*20},{ore},{hide},{rules.Default["craftTurns"]+d.Rank}";
        }
        File.WriteAllLines(Path.Combine(output,"五境装备全录.csv"),
            all.Select(d=>$"{d.Key},{Lore.Ranks[d.Rank]},{Armory.Slots[(int)d.Slot]},{Armory.Focuses[(int)d.Focus]},"+
                $"{(d.Myth?Armory.Sets[d.Rank]:"")},{d.Name},{d.Bonus.Attack/100m:0.##}%,{d.Bonus.Defense/100m:0.##}%,"+
                $"{d.Bonus.Mana},{d.Bonus.Months},{(d.Myth?"奇遇或天赐":d.Price.ToString())},{CraftColumns(d)}")
            .Prepend("图鉴编号,境界,部位,主属性,神话套装,名称,攻击,防御,灵力上限,延寿（月）,基价（灵石）,手艺,最低熟练度,玄铁,兽皮,默认工时"),new UTF8Encoding(true));
        World Make(Region[]? maps=null)=>new(418,0,rules,new(rules.Default){["findWear"]=0,["visitors"]=0,["artisanRate"]=0,["shopChance"]=0,
            ["sectChance"]=0,["strikeSpread"]=0,["duelForce"]=10,["evadeWill"]=0},maps:maps);
        World Round(World z)=>Storage.Decode(Storage.Encode(z),rules);
        bool Bad(World z){try{Round(z);return false;}catch(InvalidDataException){return true;}}
        var w=Make();var a=w.SpawnOnLand();var b=w.SpawnOnLand();
        var blade=Armory.Weapon(1,Armory.Staff);
        check(!w.AcquireWear(a,blade,true)&&w.WearSeq==0,"even gifted weapons require a discipline");
        w.PlanPath(a,Discipline.Spirit);w.Promote(a,true);
        long end=a.End;var needle=a.Bag.Worn(GearSlot.Attack)!;
        var priorStats=w.Stats(a);
        a.Stones=blade.Price-1;
        check(!w.AcquireWear(a,blade,false)&&a.Stones==blade.Price-1&&w.WearSeq==0&&
            !w.AcquireWear(a,Armory.Get(0,Ring,Myth),false)&&!w.GrantSet(a,2),"price, gift and realm gate before changing money or equipment");
        a.Stones=blade.Price;
        check(w.AcquireWear(a,blade,false)&&a.Stones==0&&!w.AcquireWear(a,blade,true)&&w.WearSeq==1&&
            a.Bag.Worn(GearSlot.Attack)==needle&&Near(w.StrikeWithKit(a)!.Value.Power*10,needle.FixedPower),"pay once, attack relic power ignores the staff");
        var sword=a.Wearing(Weapon)!;
        check(!w.ChangeWear(b,sword)&&!w.ChangeWear(a,new Wearable{Key=sword.Key,Id=sword.Id}),"borrowed and forged instances rejected");
        check(w.ChangeWear(a,sword)&&w.Stats(a)==priorStats&&a.End==end,"remove all effects");
        var profile=w.OutfitOf(a);
        check(w.AcquireWear(a,Armory.Get(0,Necklace,Life,9),true)&&w.OutfitOf(a)==profile,"non-weapon leaves visual costume unchanged");
        var chain=a.Wearing(Necklace)!;
        long extended=end+chain.Info.Bonus.Months*Month;
        for(int n=0;n<200;n++)if(!w.ChangeWear(a,chain)||a.End!=end||!w.ChangeWear(a,chain)||a.End!=extended)
            throw new Exception("lifespan drift");
        check(a.End==extended&&Round(w).Get(a.Id)!.End==extended,"200 unequip/reequip cycles and reload add lifespan exactly once");
        a.NaturalEnd=w.Tick;
        check(!w.ChangeWear(a,chain)&&!w.AcquireWear(a,Armory.Get(0,Necklace,Attack),true)&&a.Wearing(Necklace)==chain,
            "no fatal removal, no purchase when replacement would exhaust lifespan");
        w.Promote(a,true);
        check(a.NaturalEnd==w.Tick+(w.I("life2")+a.ExtraLife)*Year&&a.End==a.NaturalEnd+extended-end&&w.ChangeWear(a,sword),
            "promotion rebases once and permits lower-realm gear");
        check(w.GrantSet(a,1)&&!w.GrantSet(a,1)&&a.Bag.AttireItems!.Count==12&&a.Bag.AttireItems.Count(i=>i.Equipped)==10,
            "one piece per slot, reusing a complete set creates no copies");
        var copy=Round(w);
        check(Storage.Hash(w)==Storage.Hash(copy)&&a.Benefits==copy.Get(a.Id)!.Benefits,"rebuild derived stats and indexes on load");
        w.Advance(313);copy.Advance(313);
        check(Storage.Hash(w)==Storage.Hash(copy),"identical simulation after restoring a fully equipped owner");
        chain.Equipped=true;
        check(Bad(w),"duplicate worn slot rejected");
        chain.Equipped=false;long serial=chain.Id;chain.Id=sword.Id;
        check(Bad(w),"duplicate item serial rejected");
        chain.Id=serial;int key=chain.Key;chain.Key=1993;
        check(Bad(w),"unknown catalogue key rejected");
        chain.Key=key;
        int weaponKey=a.Wearing(Weapon)!.Key;
        a.Wearing(Weapon)!.Key=Armory.Get(4,Weapon,Myth).Key;
        check(Bad(w),"higher realm cannot be worn in a save");
        a.Wearing(Weapon)!.Key=weaponKey;
        for(int r=0;r<5;r++){
            var z=Make();var p=z.SpawnOnLand();var keeper=z.SpawnOnLand();
            z.PlanPath(p,Discipline.Body);z.PlanPath(keeper,Discipline.Spirit);
            for(int n=0;n<r;n++)z.Promote(keeper,true);
            for(int n=0;n<r;n++)z.Promote(p,true);
            foreach(var d in all.Where(d=>d.Rank==r)){
                var owner=d.Slot==Weapon&&d.Style==Armory.Staff?keeper:p;
                var initial=z.Stats(owner);long life=owner.End;
                if(!z.AcquireWear(owner,d,true))throw new Exception(d.Name);
                var stats=z.Stats(owner);
                if(!Near(stats.Damage,initial.Damage*(1+d.Bonus.Attack/10000d))||
                    !Near(stats.Defense,initial.Defense*(1+d.Bonus.Defense/10000d))||
                    !Near(stats.Spirit,initial.Spirit+d.Bonus.Mana)||owner.End!=life+d.Bonus.Months*Month||
                    !z.ChangeWear(owner,owner.Wearing(d.Slot)!)||z.Stats(owner)!=initial||owner.End!=life)throw new Exception("effect "+d.Name);
            }
            check(z.GrantSet(p,r)&&z.WearSeq==(r==0?369:406)&&Round(z).Get(p.Id)!.Benefits==p.Benefits,
                $"realm {r} all applicable pieces applied and removed, myth pieces reused, totals {p.Benefits}");
        }
        w=Make();a=w.SpawnOnLand();b=w.SpawnOnLand();
        w.AcquireWear(a,Armory.Get(0,Ring,Mana,9),true);
        w.AcquireWear(b,Armory.Get(0,Robe,Defense,9),true);
        a.Act=Work.Meditate;a.Until=Year;b.Until=Year;
        w.Advance(3*Month);
        check(a.Spirit>3&&a.Spirit<=w.Stats(a).Spirit&&Near(w.DefendWithKit(b,1).Remaining,1-(w.Stats(b).Defense-1)),
            "qi can recover equipment mana and armor protects even without a shield");
        w.PlanPath(a,Discipline.Body);w.Promote(a,true);w.Promote(b,true);
        w.AcquireWear(a,Armory.Weapon(1,0,Mana),true);sword=a.Wearing(Weapon)!;
        a.Bag.Gear.Clear();a.Bag.Papers.Clear();w.RefreshOffers(a);
        b.Bag.Gear.Clear();b.Bag.Papers.Clear();w.RefreshOffers(b);
        double mana=a.Spirit;
        var duel=w.Challenge(a,b,DuelMotive.Wealth)!;
        check(duel.Ongoing&&duel.Rounds.Count==0&&duel.Attack.Loss==0&&!w.ChangeWear(a,sword)&&!w.GrantSet(a,0),
            "equipment is locked throughout windup before the first damage");
        duel=BattleClock.Until(w,duel,d=>d.Rounds.Any(h=>!h.SecondLeads),"first sword strike");
        check(duel.Attack.Move==sword.Info.Name&&Near(a.Spirit,mana)&&duel.Attack.Swing==0&&
            (!duel.Ongoing||!w.ChangeWear(a,sword)&&!w.GrantSet(a,0)),"normal sword strike, no mana expense, no mid-fight swap");
        copy=Round(w);BattleClock.Finish(w,duel);copy.Advance(w.Tick-copy.Tick);
        check(Storage.Hash(w)==Storage.Hash(copy),"equipped fight roundtrip and replay");
        a.Spirit=0;
        check(w.ChangeWear(a,sword)&&a.Spirit==0&&w.ChangeWear(a,sword)&&a.Spirit==0,"re-equipping cannot refill spirit");
        w=Make();a=w.SpawnOnLand();b=w.SpawnOnLand();
        w.PlanPath(a,Discipline.Spirit);w.PlanPath(b,Discipline.Spirit);w.Promote(a,true);w.GrantSet(a,1);w.Die(a,"斗法",b);
        check(b.Bag.AttireItems?.Count==10&&b.Benefits==default&&w.Estates.Count==0&&Round(w).WearSeq==10,
            "killer receives physical items once but cannot use a higher realm suit");
        w.Promote(b,true);
        check(b.Benefits.Attack>0&&b.Wearing(Weapon)!=null,"holder automatically selects eligible inheritance after promotion");
        w.Die(b,"寿终");var heir=w.SpawnOnLand();var estate=w.FindEstate(heir)!;
        check(estate.Bag.AttireItems?.Count==10&&w.TakeEstate(heir,estate)&&!w.TakeEstate(heir,estate)&&
            Storage.Hash(w)==Storage.Hash(Round(w)),"dropped items unbound and collectible exactly once");
        w=Make();a=w.SpawnOnLand();a.Until=Year*3;w.Promote(a,true);
        a.Stones=5000;
        check(w.FoundSect(a),"create sect for estate test");
        for(int tick=0;tick<Year&&w.StockBlock(w.Leads(a)!,a)!="";tick++)w.Advance(1);
        b=w.Spawn(a.Site);w.GrantSet(b,0);w.Die(b,"测试");
        estate=w.FindEstate(a)!;
        check(estate!=null&&w.StockBlock(w.Leads(a)!,a)=="","estate at the open sect store "+w.StockBlock(w.Leads(a)!,a));
        check(w.Reclaim(w.Leads(a)!,a,estate!)&&w.Leads(a)!.Stock.AttireItems==null&&
            w.FindEstate(a)?.Bag.AttireItems?.Count==9&&!w.Reclaim(w.Leads(a)!,a,w.FindEstate(a)!)&&
            Storage.Hash(w)==Storage.Hash(Round(w))&&w.TakeEstate(a,w.FindEstate(a)!),"sect leaves personal gear and a private claimant can recover it once");
        // Keep the lifespan and annual equipment checks independent of wildlife encounters.
        var flat=Region.Generate(418,0,96,96,pixels:Enumerable.Repeat((byte)1,96*96).ToArray());
        w=Make([flat]);a=w.SpawnOnLand();a.Until=Year*3;a.NaturalEnd=10;
        w.AcquireWear(a,Armory.Get(0,Shirt,Life,0),true);
        long dies=a.End;
        w.Advance(dies-1);copy=Round(w);
        check(w.Get(a.Id)==a&&!w.ChangeWear(a,a.Wearing(Shirt)!)&&copy.Get(a.Id)!.End==dies,"alive only via garment past natural deadline");
        w.Advance(1);copy.Advance(1);
        check(w.Get(a.Id)==null&&w.Past[a.Id].Tick==dies&&Storage.Hash(w)==Storage.Hash(copy),"garment-prolonged lifespan expires at the exact tick after reload");
        w=Make([flat]);a=w.SpawnOnLand();a.Until=Year*3;
        w.Apply(rules,new(w.Config){["findWear"]=100,["mythWear"]=1000});
        w.Advance(Year);
        check(w.WearSeq==1&&a.Bag.AttireItems![0] is {Equipped:true,Info.Myth:true,Source:WearSource.Journey},
            "forced annual discovery and automatic wear");
        w.ChangeWear(a,a.Bag.AttireItems![0]);w.Advance(Year);
        check(a.Benefits==default&&w.FreeWear(a)&&a.Benefits.Attack>0,"manual choice survives annual finds, automatic mode restores best pieces");
        var prior=Storage.Hash(w);
        foreach(string k in new[]{"wearPrice","findWear","mythWear","imbue","wearRegen"}){
            try{w.Apply(rules,new(w.Config){[k]=-1});throw new Exception(k);}catch(InvalidDataException){}
        }
        check(prior==Storage.Hash(w),"invalid armory rules cannot partially apply");
    }

    public static void SampleAndScale(Rules rules,Action<bool,string> check){
        var sample=Storage.Decode(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Sample.wxs")),rules);
        var items=sample.People.SelectMany(a=>a.Bag.AttireItems??[]).ToList();
        int myth=items.Count(i=>i.Info.Myth);
        Console.WriteLine($"sample: {sample.People.Count} living, {sample.WearSeq} items, {items.Count} held, {items.Count(i=>i.Equipped)} worn, {myth} myth held, {sample.People.Count(p=>p.Wearing(Weapon)!=null)} armed, {sample.People.Max(p=>p.Bag.AttireItems?.Count??0)} largest collection");
        // The M5 armory realm can award ordinary items after three gates.
        Console.WriteLine($"realm rewards in sample: {items.Count(i=>i.Source==WearSource.Realm)}");
        check(items.Any(i=>i.Source==WearSource.Journey)&&items.Any(i=>i.Source==WearSource.Crafted)&&
            items.All(i=>i.Source is WearSource.Journey or WearSource.Purchase||(i.Source is WearSource.Crafted or WearSource.Realm)&&!i.Info.Myth)&&sample.Tick==450*Year,
            "bundled sample has discoveries, crafted wearables and only ordinary realm rewards");
        var resumed=Storage.Decode(Storage.Encode(sample),rules);
        sample.Advance(Year);resumed.Advance(Year);
        check(Storage.Hash(resumed)==Storage.Hash(sample),"sample replay with unfinished benches and news after another year");
        var w=new World(418,0,rules);
        for(int i=0;i<10000;i++){
            var a=w.Spawn(i%w.Sites.Count);w.PlanPath(a,Discipline.Body);w.Promote(a,true);w.Promote(a,true);w.GrantSet(a,2);
        }
        double Read(){
            double sum=0;
            foreach(var p in w.People)sum+=w.Stats(p).Damage+p.End+p.Wearing(Weapon)!.Key;
            return sum;
        }
        double expected=Read(),total=0;
        for(int i=0;i<20;i++)Read();
        var sw=Stopwatch.StartNew();
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<100;i++)total+=Read();
        bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
        sw.Stop();
        Console.WriteLine($"100 x 10000 actors, 100000 items: {sw.Elapsed.TotalMilliseconds:0.00} ms, allocated {bytes} bytes in reads");
        check(w.WearSeq==100000&&Near(total,100*expected)&&bytes==0,"allocation-free cached stats, weapon and lifespan reads");
    }
}
