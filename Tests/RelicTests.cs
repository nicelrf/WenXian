using static WenXian.Sim.Lore;
namespace WenXian.Sim;
public sealed partial class World {
    public static void RelicChecks(Rules rules,Action<bool,string> check){
        World Make()=>new(418,0,rules,new(rules.Default){
            ["duelForce"]=1,["evadeWill"]=0,["visitors"]=0,["concede"]=0,
            ["shopChance"]=0,["artisanRate"]=0,["insight"]=0,["sectChance"]=0,["craftBase"]=100});
        Actor Add(World w,int rank,int x,Discipline path=Discipline.Body){
            var p=w.SpawnOnLand();p.Until=Year;
            p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=0;
            w.PlanPath(p,path);
            for(int n=0;n<rank;n++)w.Promote(p,true);
            p.Bag.Papers.Clear();w.RefreshOffers(p);
            return p;
        }
        Gear Give(World w,Actor p,Design d){
            w.PutGear(p,(d,PatternOf(d).Rank,2),1,true);
            return p.Bag.Gear.Single(g=>g.Kind==d);
        }
        bool Near(double a,double b)=>Math.Abs(a-b)<.00001;
        bool Reload(World w,int more=0){
            var other=Storage.Decode(Storage.Encode(w),rules);
            if(Storage.Hash(w)!=Storage.Hash(other))return false;
            if(more==0)return true;
            w.Advance(more);other.Advance(more);
            return Storage.Hash(w)==Storage.Hash(other);
        }
        // Full-health guards decide on a connected hit, before subtracting health.
        {
            var sim=Make();var a=Add(sim,1,0);var enemy=Add(sim,1,39);
            var g=Give(sim,a,Design.TwinFish);
            var duel=sim.Challenge(a,enemy,DuelMotive.Wealth)!;
            double hp=sim.Stats(a).Health; // duelForce is one in this fixture.
            sim.KitGuard(a,hp*.199,true,false,out _);
            check(g.Charge==g.Capacity,"双鱼佩满血时保留轻击储灵");
            sim.KitGuard(a,hp*.201,true,false,out _);
            int charge=g.Charge;
            check(charge==g.Capacity-sim.GearCost(g),"双鱼佩满血预挡两成重击");
            sim.KitGuard(a,hp*.4,true,false,out _);
            check(g.Charge==charge,"双鱼佩连续重击不绕过冷却");
            sim.Tick=g.Ready;
            a.Encounter=duel with{Reply=duel.Reply with{Loss=.43}};
            sim.KitGuard(a,hp*.08,true,false,out _);
            check(g.Charge==charge-sim.GearCost(g),"双鱼佩预挡即将跌过半血的轻击");
        }
        {
            var sim=Make();var a=Add(sim,1,0);
            var g=Give(sim,a,Design.TwinFish);var s=sim.Stats(a);
            double weak=s.Defense*.1,hard=s.Defense*2;
            sim.KitGuard(a,weak,true,false,out _,patrol:true);
            check(g.Charge==g.Capacity&&sim.PatrolLoss(a,s,weak)<.2,"双鱼佩小怪轻击不耗灵");
            sim.KitGuard(a,hard,true,false,out _,patrol:true);
            check(g.Charge<g.Capacity&&sim.PatrolLoss(a,s,hard)>.2,"双鱼佩小怪重击按兽战公式预挡");
        }
        {
            var sim=Make();var a=Add(sim,3,0);var enemy=Add(sim,3,39);
            var g=Give(sim,a,Design.Cicada);
            var duel=sim.Challenge(a,enemy,DuelMotive.Wealth)!;
            double hp=sim.Stats(a).Health;
            sim.KitGuard(a,hp*.4,true,false,out bool escaped);
            check(!escaped&&g.Charge==g.Capacity,"蜕蝉玉未撤且预计余血六成不逃");
            duel.Live!.A.Withdrawing=true;
            sim.KitGuard(a,hp*.34,true,false,out escaped);
            check(!escaped&&g.Charge==g.Capacity,"蜕蝉玉撤退中轻伤不耗灵");
            var hit=sim.KitGuard(a,hp*.36,true,false,out escaped);
            check(escaped&&hit.Remaining==0&&g.Charge==g.Capacity-sim.GearCost(g),"蜕蝉玉撤退中预判险击脱身");
        }
        {
            var sim=Make();var a=Add(sim,3,0);var enemy=Add(sim,3,39);
            var g=Give(sim,a,Design.Cicada);
            sim.Challenge(a,enemy,DuelMotive.Wealth);
            double hp=sim.Stats(a).Health;
            sim.KitGuard(a,hp,true,false,out bool escaped);
            check(escaped&&g.Charge<g.Capacity,"蜕蝉玉不等致命一击结算后再脱身");
        }
        {
            var sim=Make();var a=Add(sim,3,0);var enemy=Add(sim,3,39);
            var g=Give(sim,a,Design.Cicada);
            var duel=sim.Challenge(a,enemy,DuelMotive.Spar)!;
            sim.KitGuard(a,sim.Stats(a).Health,false,false,out bool escaped,duel.Live!.A);
            check(!escaped&&g.Charge==g.Capacity,"蜕蝉玉切磋中不触发");
        }
        foreach(var d in Enum.GetValues<Design>().Where(ForgeLaw.Is)){
            var law=PatternOf(d);var info=Formula.All[(int)d];string name=info.Name;
            var w=Make();var p=Add(w,law.Rank,0);
            w.SetVocation(p,Vocation.Forge);p.Shop.Forge.Skill=100;
            p.Stones=2000;p.Bag.Sheets=p.Bag.Ink=6;
            w.Advance(Month);
            check(!w.Commission(p,d)&&!w.ForgeDetails(p,d).Contains("玄铁"),name+" 无书不能指定且隐藏物料");
            var b=w.ForgeBooks[d]=new(){Insight=w.Tick,Author=p.Id};
            check(w.ForgeStudy(p)&&b.Written==w.Tick&&p.Shop.Knows(d)&&p.Bag.Drawings[(int)d]==1&&
                p.Bag.Sheets==5&&p.Bag.Ink==5,name+" 著书花费及首本");
            for(int j=0;j<5;j++)if(!w.QueueForgeCopy(p,d)||!w.ForgeStudy(p))throw new Exception("抄写");
            var reader=Add(w,0,3);w.SetVocation(reader,Vocation.Forge);
            p.Bag.Drawings[(int)d]--;reader.Bag.Drawings[(int)d]++;
            check(!w.QueueForgeCopy(p,d)&&w.ForgeStudy(reader)&&reader.Shop.Knows(d)&&!w.Commission(reader,d),name+" 五抄上限与低境得书");
            int alt=d==Design.Summit?Medicine.Core:d==Design.StarVeil?Medicine.WildLotus:0;
            p.Bag.Ore=law.Ore;p.Bag.Hide=law.Hide;
            check(w.Commission(p,d)&&!w.TryHighBatch(p,d)&&p.Bag.Ore==law.Ore&&p.Stones==2000,name+" 缺药不扣款");
            foreach(int herb in ForgeLaw.Herbs)if(law.Need(herb,alt)>0)w.MakeDrug(p,herb,0,0,law.Need(herb,alt));
            p.Stones=law.Fee-1;
            check(!w.TryHighBatch(p,d)&&p.Bag.Doses(Medicine.Root)==law.Roots,name+" 欠费不扣料");
            p.Stones=2000;w.WorkAtBench(p);
            check(p.Shop.Forge.Batch is {Done:1} job&&job.Alternative==alt&&p.Stones==2000-law.Fee&&
                p.Bag.Medicines!.Count==0&&p.Bag.Ore==0&&p.Bag.Hide==0,name+" 真实投料开炉，替料 "+alt);
            if(d==Design.WindNail)check(Reload(w,3),"炉中与锻造法抄本保存读回续推");
            w.Promote(p,true);
            for(int n=1;n<w.BatchTurns(d);n++)w.PracticeCraft(p);
            var made=p.Bag.Gear.Single(g=>g.Kind==d);
            check(made.Tier==law.Rank&&made.Maker==p.Id&&made.Equipped&&p.Stones==2000-law.Fee,name+" 成品固定境界，炉费只扣一次");
            if(law.Wind==0){
                var sim=Make();var a=Add(sim,law.Rank,0);var enemy=Add(sim,law.Rank,39);
                var g=Give(sim,a,d);
                var duel=sim.Challenge(a,enemy,DuelMotive.Wealth)!;
                double basis=sim.RelicBasis(a,g.Tier).Defense;
                var body=duel.Live!.A;
                if(d!=Design.StarVeil){
                    sim.KitGuard(a,basis,true,false,out _);
                    check(g.Charge==g.Capacity,name+" 不符条件时保留储灵");
                    duel=duel with{Reply=duel.Reply with{Loss=.87}};a.Encounter=duel;
                }
                var result=sim.KitGuard(a,2*basis,true,false,out bool escaped);
                double expected=d switch{Design.TwinFish=>.65,Design.Scales=>.25,Design.Cicada=>0,_=>1.2};
                check(Near(result.Remaining,basis*expected)&&escaped==(d==Design.Cicada)&&g.Charge==g.Capacity-sim.GearCost(g),name+" 真实护身触发");
                if(d==Design.StarVeil){
                    int before=g.Charge;
                    check(body.VeilUntil==sim.Tick+20&&Near(sim.DefendWithKit(a,basis).Remaining,basis*.6)&&g.Charge==before,"华盖连挡不重复耗灵");
                    check(Reload(sim,2),"华盖中读回续推");
                    sim.Tick=body.VeilUntil;check(Near(sim.DefendWithKit(a,basis).Remaining,basis),"20 刻截止，冷却中不续期");
                }
            }else if(law.Targets>1){
                var sim=Make();var a=Add(sim,law.Rank,0);
                var g=Give(sim,a,d);
                sim.AcquireWear(a,Armory.Weapon(1,0),true);
                var party=Enumerable.Range(0,8).Select(n=>Add(sim,law.Rank,(d==Design.TideDrum?14:62)+n)).ToList();
                a.Bag.Pills=2;
                sim.BeginRaid(party,a,new(a.Id,RaidAsset.Pills,0,RaidPills(1),Stock:2));
                var field=sim.RaidField(party[0].Id);var owner=field.Single(r=>r.Person==a);
                var mark=field.First(r=>r.Person!=a);
                sim.Tick=10;owner.Body.Ready=sim.Tick;
                sim.StartCast(owner.View,a,owner.Body,mark.Body,mark.Person,field);
                var cast=owner.Body.Cast;
                check(cast?.RelicId==g.Id&&g.Charge==g.Capacity,name+" 持武器遭围攻时主动选器，未发不扣");
                sim.Tick=cast!.Release;sim.Launch(owner.View,a,owner.Body);
                sim.ResolveFieldStrike(owner,field,field,[]);
                check(cast.Victims.SequenceEqual(party.Take(law.Targets).Select(r=>r.Id))&&g.Charge==g.Capacity-sim.GearCost(g),
                    name+" 命中最近 "+law.Targets+" 敌，一次耗灵");
            }else{
                foreach(var path in new[]{Discipline.Body,Discipline.Spirit,Discipline.Spell}){
                    var sim=Make();var a=Add(sim,law.Rank,0,path);var foe=Add(sim,law.Rank,125);
                    if(path!=Discipline.Spell)sim.AcquireWear(a,Armory.Weapon(1,path==Discipline.Body?0:Armory.Staff),true);
                    var g=Give(sim,a,d);
                    var battle=sim.Challenge(a,foe,DuelMotive.Wealth)!;
                    battle.Live!.A.Ready=1;battle.Live.B.Ready=35;
                    sim.Advance(1);
                    var cast=battle.Live.A.Cast;
                    Console.WriteLine($"CHOICE {path} {name} -> {cast?.Blow.Move} {a.Why}");
                    if(path!=Discipline.Body)continue;
                    check(cast?.RelicId==g.Id,name+" 体修近兵超距主动改用法器");
                    if(d==Design.SunPin)check(Reload(sim,1),"蓄势中保存读回续推");
                    sim.Advance(cast!.End-sim.Tick);
                    check(cast.Resolved>0&&g.Charge==g.Capacity-sim.GearCost(g),name+" 飞行结束，只扣一次");
                }
            }
        }
        {
            var sim=Make();var a=Add(sim,4,0);var foe=Add(sim,4,42);
            var ward=Give(sim,a,Design.StarVeil);
            check(sim.Possess(a)&&sim.PlayerChallenge(a,foe,DuelMotive.Wealth)=="","附身实战");
            double basis=sim.RelicBasis(a,4).Defense;
            check(Near(sim.DefendWithKit(a,basis).Remaining,basis)&&ward.Charge==ward.Capacity,"附身护身开关关闭时不用华盖");
            check(sim.PlayerGuard(a,true)==""&&Near(sim.DefendWithKit(a,basis).Remaining,basis*.6)&&ward.Charge<ward.Capacity,"附身启用后按需护身");
        }
        {
            var sim=Make();var a=Add(sim,1,0);var foe=Add(sim,1,95);
            var spike=Give(sim,a,Design.WindNail);
            var battle=sim.Challenge(a,foe,DuelMotive.Spar)!;
            battle.Live!.A.Ready=1;battle.Live.B.Ready=35;sim.Advance(1);
            var c=battle.Live.A.Cast!;sim.Advance(c.End-sim.Tick);
            check(c.RelicId==spike.Id&&c.Resolved>0&&spike.Charge==spike.Capacity&&spike.Ready==0,"切磋用器不实耗");
            var sim2=Make();a=Add(sim2,4,0);foe=Add(sim2,4,75);
            spike=Give(sim2,a,Design.SunPin);var other=Give(sim2,a,Design.ThunderFlags);
            check(sim2.Wear(a,spike),"手动锁定攻击槽");
            var duel=sim2.Challenge(a,foe,DuelMotive.Wealth)!;
            duel.Live!.A.Ready=1;duel.Live.B.Ready=35;sim2.Advance(1);
            var shot=duel.Live.A.Cast!;
            check(shot.RelicId==spike.Id&&!sim2.Wear(a,other),"战中不可替换已锁定器物");
            spike.Charge=0;a.Stones=0;
            sim2.Advance(shot.Release-sim2.Tick);
            check(shot.Power==0&&spike.Ready==0&&other.Charge==other.Capacity,"蓄力后灵力不足，不扣不改招");
        }
        check(Near(RelicImpact(Design.SunPin,165,110,0,0,false),230)&&Near(RelicImpact(Design.Gleam,135,1,1,0,true),185)&&
            Near(RelicImpact(Design.VerdictBrush,150,0,1,.65,false),215)&&Near(RelicImpact(Design.Summit,100,0,12,0,false),175)&&
            Near(RelicImpact(Design.Summit,100,0,12.1,0,false),100),"远射、蓄势、残血、落印分圈倍率");
    }
    // Scenario setup stops before the first tick. No player commands, target locks,
    // forced release, scripted damage, or calls to KitGuard/Launch during the fight.
    public static void RelicFights(Rules rules,Action<bool,string> check,bool fresh=false){
        foreach(var d in Enum.GetValues<Design>().Where(ForgeLaw.Is)){
            var law=PatternOf(d);
            if(fresh&&law.Wind!=0)continue;
            int used=0,close=0,total=0;
            foreach(int seed in new[]{418,228,711,335})
            foreach(int enemies in new[]{2,7})
            foreach(var path in new[]{Discipline.Body,Discipline.Spirit,Discipline.Spell}){
                var w=new World(seed,0,rules,new(rules.Default){
                    ["duelForce"]=fresh?rules.Default["duelForce"]:1,["visitors"]=0,["shopChance"]=0,["sectChance"]=0
                });
                Actor Add(int rank,int x,int y,Discipline way){
                    var p=w.SpawnOnLand();p.Until=Year;
                    p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;
                    w.PlanPath(p,way);for(int n=0;n<rank;n++)w.Promote(p,true);
                    p.Bag.Papers.Clear();
                    if(way!=Discipline.Spell)w.AcquireWear(p,Armory.Weapon(1,way==Discipline.Body?0:Armory.Staff),true);
                    w.RefreshOffers(p);return p;
                }
                var a=Add(law.Rank,0,0,path);
                w.PutGear(a,(d,law.Rank,2),1,true);
                var item=a.Bag.Gear.Single(g=>g.Kind==d);
                int gap=law.Wind==0?19:law.Targets==1?131:d==Design.TideDrum?17:72;
                var party=Enumerable.Range(0,enemies)
                    .Select(n=>Add(!fresh&&d==Design.Scales?3:law.Rank,gap+n%2*3,n/2*3-3,Discipline.Body)).ToList();
                a.Bag.Pills=2;
                w.BeginRaid(party,a,new(a.Id,RaidAsset.Pills,0,RaidPills(1),Stock:2));
                if(!fresh)a.Encounter!.Unit!.Loss=d switch{Design.TwinFish=>.52,Design.Cicada=>.86,_=>0};
                var log=new List<string>();
                w.ForgeEvent=(actor,kind,what)=>{if(actor==a&&kind==d)log.Add(w.Tick+" "+what);};
                for(int n=0;n<(fresh?180:47)&&a.Encounter?.Live!=null;n++){
                    w.Advance(1);
                    if(d is not (Design.SandPouch or Design.TideDrum)||a.Encounter?.Live?.A is not {} me||
                        seed!=418||path!=Discipline.Body||n>18)continue;
                    Console.WriteLine($"DETAIL {d} foes={enemies} t={n+1} worn={item.Equipped} ready={me.Ready} cast={me.Cast?.Blow.Move} gap={string.Join(",",party.Select(e=>e.Encounter?.Live?.A is {} b?(int)FightGap(me,b):-1))} {a.Why}");
                }
                bool spent=fresh?log.Any(s=>s.EndsWith(" 护身",StringComparison.Ordinal)):item.Charge<item.Capacity;
                total++;
                if(spent){used++;if(enemies==2)close++;}
                Console.WriteLine($"AI seed={seed} {item.Info.Name} {path} {party.Count} enemies charge={item.Capacity}->{item.Charge} {string.Join(", ",log)}");
            }
            if(fresh)Console.WriteLine($"FRESH {Formula.All[(int)d].Name} {used}/{total} 2 foes={close} 7 foes={used-close}");
            check(used>0,Formula.All[(int)d].Name+$" 自动混战使用 {used}/{total}，两敌 {close}/12，七敌 {used-close}/12");
        }
    }
    public static void NaturalForge(Rules rules,string output,int seed,int population,int years,int side,bool founders=false,bool audit=false,bool carriers=false){
        var w=new World(seed,population,rules,maps:[Region.Generate(seed,0,side,side)]);
        if(carriers){
            // Supplemental free simulation, starting with equipment. No induced combat or injury.
            int i=0;
            foreach(var p in w.People.Where(p=>!p.Child)){
                int rank=i%4+1;
                w.PlanPath(p,(i/4%3) switch{0=>Discipline.Body,1=>Discipline.Spirit,_=>Discipline.Spell});
                for(int j=0;j<rank;j++)w.Promote(p,true);
                w.PutGear(p,(Design.TwinFish+(rank-1)*3,rank,2),1,true);
                if(i/4%2==0){p.Stones=500;p.Bag.Pills=3;}
                w.RefreshOffers(p);i++;
            }
            Console.WriteLine($"controlled initial condition {i} armed adults with rank-matched wards, alternate groups of four with 500 stones and 3 pills");
        }else if(founders){
            int i=0;
            foreach(var p in w.People.Where(p=>!p.Child).Take(80)){
                int rank=i++%4+1;
                w.PlanPath(p,rank%2==0?Discipline.Spell:Discipline.Body);
                for(int j=0;j<rank;j++)w.Promote(p,true);
                w.SetVocation(p,Vocation.Forge);p.Shop.Forge.Skill=100;p.Stones=1500;
            }
            Console.WriteLine($"controlled initial condition {i} adult forgers, ranks 1–4, skill 100, stones 1500, default rules, no granted designs or materials");
        }
        using var events=new StreamWriter(Path.Combine(output,"events.csv"),false,new System.Text.UTF8Encoding(true)){AutoFlush=true};
        events.WriteLine("刻,游戏时间,编号,姓名,境界,法器,行为,余钱,熟练,作战");
        var counts=new Dictionary<string,int>();
        void Trace(Actor p,Design d,string what){
            counts[what]=counts.GetValueOrDefault(what)+1;
            events.WriteLine($"{w.Tick},{Date(w.Tick)},{p.Id},{p.Name},{w.RealmName(p)},{Formula.All[(int)d].Name},{what},{p.Available},{p.Shop.Forge.Skill},{p.Encounter?.Title}");
        }
        Console.WriteLine($"seed={seed} size={side} initial={population} years={years} v{Storage.Version} defaults");
        using var observer=audit?new WardObserver(output):null;
        w.ForgeEvent=Trace;w.wardObserver=observer;
        observer?.Snapshot(w);
        for(int i=1;i<=years;i++){
            if(observer==null)w.Advance(i*Year-w.Tick);
            else for(int m=1;m<=12;m++){
                w.Advance(((i-1)*12+m)*Month-w.Tick);
                observer.Snapshot(w);
            }
            if(i%10==0||i==years){
                var c=w.People;
                Console.WriteLine($"{i}y n={c.Count} promoted={c.Count(p=>p.Rank>=1)} books={w.ForgeBooks.Count} projects={c.Count(p=>p.Shop.Project!=null)} equipped={c.Count(p=>p.Bag.Gear.Any(g=>g.Equipped&&g.Info.Law!=null))} "+string.Join(" ",counts.Select(e=>e.Key+e.Value)));
            }
            if(i==years/2||i==years){
                var data=Storage.Encode(w);
                var copy=Storage.Decode(data,rules);
                Console.WriteLine($"save {data.Length} hashEqual={Storage.Hash(w)==Storage.Hash(copy)}");
                if(i==years){w.ForgeEvent=null;w.wardObserver=null;}
                w.Advance(12);copy.Advance(12);
                if(Storage.Hash(w)!=Storage.Hash(copy))throw new Exception("读回后续推不一致");
                w=copy;w.ForgeEvent=Trace;w.wardObserver=observer;
            }
        }
        foreach(var a in w.People.Where(a=>a.Shop.Project!=null).Take(10))
            Console.WriteLine($"{a.Name} {a.Id} {a.Act} 灵石{a.Available} "+w.ForgeDetails(a,a.Shop.Project!.Value));
    }
}
