using System.Diagnostics;
using WenXian.Sim;
using static WenXian.Sim.Discipline;

static class DuelSurvey {
    // Use the very same seeds, both challenge orders and both opponents for
    // every form. Rotating by seed alone conflates matchups with the weapon.
    public static void Weapons(Rules rules,Action<bool,string> check,string output){
        foreach(int style in BodyForms){
            string sub=Path.Combine(output,$"form-{style}");
            Directory.CreateDirectory(sub);
            Matrix(rules,check,sub,forcedForm:style);
        }
    }
    static readonly int[] BodyForms=[0,1,2,3,4,5,6,8];
    public static void Bows(Rules rules,Action<bool,string> check,string output,bool far=false,int firstSeed=418,int seeds=100){
        if(seeds<1||seeds>int.MaxValue/4||firstSeed>int.MaxValue-seeds)throw new ArgumentOutOfRangeException(nameof(seeds));
        foreach(var bow in Armory.All.Where(p=>p.Slot==BodySlot.Weapon&&p.Style==Armory.Bow)){
            string sub=Path.Combine(output,bow.Name);
            Directory.CreateDirectory(sub);
            Matrix(rules,check,sub,forcedForm:Armory.Bow,bow:bow,far:far,firstSeed:firstSeed,seeds:seeds);
        }
    }
    public static void Matrix(Rules rules,Action<bool,string> check,string output,int body=0,int spread=-1,int? forcedForm=null,Pattern? bow=null,bool far=false,int firstSeed=418,int seeds=100,bool freshTerrain=false){
        if(seeds<1||seeds>int.MaxValue/12||firstSeed>int.MaxValue-seeds)throw new ArgumentOutOfRangeException(nameof(seeds));
        // Generate once per seed within this survey only. World copies the pristine
        // region before building its atlas. Never share actors, pathfinding or RNG.
        var terrain=new Dictionary<int,Region[]>();
        Region[]? Terrain(int seed){
            if(freshTerrain||seeds>256)return null;
            if(!terrain.TryGetValue(seed,out var map))terrain.Add(seed,map=[Region.Generate(seed,0,128,128)]);
            return map;
        }
        long started=Stopwatch.GetTimestamp(),allocated=GC.GetTotalAllocatedBytes(true);
        int rank=bow?.Rank??1;
        // Challenge order is an input. Who actually lands a blow is observed separately.
        var rows=new List<string>{"seed,kit,left,right,challenger,winner,strikes,left_loss,right_loss,chase,death,first_contact,duration_ticks,misses,dodges"};
        var strikes=new List<string>{"seed,kit,left,right,challenger,attacker,kind,cast,launch,resolution,miss,dodged,loss,aim_x,aim_y,impact_x,impact_y,target_x,target_y"};
        long attempts=0,misses=0,dodges=0;
        foreach(bool kit in new[]{false,true})
        foreach(var (left,right) in new[]{(Spell,Body),(Spell,Spirit),(Body,Spirit)}){
            if(forcedForm.HasValue&&(!kit||left!=Body&&right!=Body))continue;
            int l=0,r=0,draw=0,challengers=0,oneFirst=0,bothFirst=0,firstWins=0;
            for(int seed=firstSeed;seed<firstSeed+seeds;seed++)foreach(bool flip in new[]{false,true}){
                var w=new World(seed,0,rules,new(rules.Default){["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,
                    ["bodyBoost"]=body==0?rules.Default["bodyBoost"]:body,["strikeSpread"]=spread<0?rules.Default["strikeSpread"]:spread},maps:Terrain(seed));
                Actor Make(Discipline path){
                    var p=w.SpawnOnLand();w.PlanPath(p,path);
                    for(int i=0;i<rank;i++)w.Promote(p,true);
                    p.Until=World.Year;
                    if(kit){
                        if(path!=Spell&&!w.AcquireWear(p,path==Body&&bow!=null?bow:
                            Armory.Weapon(rank,path==Spirit?Armory.Staff:forcedForm??BodyForms[seed%BodyForms.Length]),true))
                            throw new Exception("survey weapon");
                        foreach(var kind in new[]{Design.Shield,Design.Mirror}){
                            var item=new Gear{Id=++w.GearSeq,Kind=kind};p.Bag.Gear.Add(item);
                            if(!w.Wear(p,item))throw new Exception(item.Title);
                        }
                        p.Bag.AddPaper(Design.Ward,0,0);
                    }
                    return p;
                }
                var a=Make(left);var b=Make(right);
                if(far&&bow!=null){
                    a.X=a.FromX=a.ToX=0;b.X=b.FromX=b.ToX=BowSpec.For(bow).Range;
                    a.Y=a.FromY=a.ToY=b.Y=b.FromY=b.ToY=0;
                }
                var attacker=flip?b:a;
                var start=w.Challenge(attacker,flip?a:b,DuelMotive.Wealth);
                if(start==null||!start.Ongoing||start.Rounds.Count!=0)throw new Exception("expected a live engagement");
                var d=BattleClock.Finish(w,start);
                if(w.Duels.Single().Rounds.Count!=0||w.Duels.Single().Winner!=d.Winner||w.ActiveDuels.Count!=0||w.DuelRounds!=d.Rounds.Count||
                    w.Misses!=d.Rounds.Count(t=>t.Miss)||w.Dodges!=d.Rounds.Count(t=>t.Dodged))
                    throw new Exception($"invalid strike counts for seed {seed}");
                attempts+=w.DuelRounds;misses+=w.Misses;dodges+=w.Dodges;
                int firstContact=0;long firstTick=-1;bool simultaneous=false;
                foreach(var t in d.Rounds){
                    var actor=(t.SecondLeads?d.Second:d.First)==a.Id?a:b;
                    var blow=t.SecondLeads?t.Reply:t.Attack;
                    if(!t.Miss){
                        if(firstContact==0){firstContact=actor.Id;firstTick=t.Tick;}
                        else if(firstTick==t.Tick&&firstContact!=actor.Id)simultaneous=true;
                    }
                    if(t.Miss&&blow.Loss>0||t.Dodged&&!t.Miss||t.CastAt<d.Started||t.CastAt>=t.Launched||t.Launched>t.Tick||t.Tick>d.Tick)
                        throw new Exception($"invalid strike from {actor.Id} at tick {t.Tick}, seed {seed}");
                    strikes.Add(FormattableString.Invariant($"{seed},{kit},{left},{right},{attacker.Path},{actor.Path},{t.Kind},{t.CastAt},{t.Launched},{t.Tick},{t.Miss},{t.Dodged},{blow.Loss:F5},{t.AimX:F3},{t.AimY:F3},{t.ImpactX:F3},{t.ImpactY:F3},{t.TargetX:F3},{t.TargetY:F3}"));
                }
                if(d.Winner==a.Id)l++;else if(d.Winner==b.Id)r++;else draw++;
                if(d.Winner==attacker.Id)challengers++;
                // Same-tick impacts are simultaneous even when the challenger
                // happens to have been written into the report first.
                if(simultaneous)bothFirst++;
                else if(firstContact!=0){oneFirst++;if(d.Winner==firstContact)firstWins++;}
                var opener=firstContact==0?"none":simultaneous?"both":firstContact==a.Id?left.ToString():right.ToString();
                var winner=d.Winner==0?"draw":d.Winner==a.Id?left.ToString():right.ToString();
                var (lostA,lostB)=flip?(d.Attack.Loss,d.Reply.Loss):(d.Reply.Loss,d.Attack.Loss);
                rows.Add(FormattableString.Invariant($"{seed},{kit},{left},{right},{attacker.Path},{winner},{d.Rounds.Count},{lostA:F5},{lostB:F5},{d.Chase!=null},{d.Fallen>0},{opener},{d.Tick-d.Started},{w.Misses},{w.Dodges}"));
            }
            Console.WriteLine($"kit={kit} {left} {l} : {right} {r} draw={draw} challenger_wins={challengers} first_contact_wins={firstWins}/{oneFirst} both_first={bothFirst} no_contact={l+r+draw-oneFirst-bothFirst}");
        }
        File.WriteAllLines(Path.Combine(output,"battles.csv"),rows);
        File.WriteAllLines(Path.Combine(output,"strikes.csv"),strikes);
        int expected=seeds*(forcedForm.HasValue?4:12);
        string context=bow!=null?bow.Name+", ":forcedForm.HasValue?$"form {forcedForm}, ":"";
        check(rows.Count==expected+1&&strikes.Count==1+attempts,$"{context}{expected} matched fights at {Lore.Ranks[rank]}, both challengers, every resolved strike recorded");
        Console.WriteLine($"strikes={attempts} contacts={attempts-misses} misses={misses} dodges={dodges}");
        File.WriteAllText(Path.Combine(output,"cost.json"),System.Text.Json.JsonSerializer.Serialize(new {
            firstSeed,seeds,fights=expected,terrainBuilds=terrain.Count==0?expected:terrain.Count,
            elapsedMs=Stopwatch.GetElapsedTime(started).TotalMilliseconds,allocatedBytes=GC.GetTotalAllocatedBytes(true)-allocated
        }));
    }
    public static void Scale(Rules rules,Action<bool,string> check){
        var w=new World(418,0,rules,new(rules.Default){["visitors"]=0,["sectChance"]=0,["shopChance"]=0,
            ["artisanRate"]=0,["duelForce"]=3,["roundTicks"]=9},[Region.Generate(418,0,999,999)]);
        for(int i=0;i<10000;i++){
            var p=w.Spawn(i/2%w.Sites.Count);
            w.PlanPath(p,Body);w.Promote(p,true);p.Until=World.Year;
        }
        var watch=Stopwatch.StartNew();
        for(int i=0;i<10000;i+=2)w.Challenge(w.People[i],w.People[i+1],DuelMotive.Wealth);
        double start=watch.Elapsed.TotalMilliseconds;
        check(w.ActiveDuels.Count==5000,"5000 simultaneous pairs on a single 999 by 999 map");
        var saved=Storage.Encode(w);var replay=Storage.Decode(saved,rules);
        check(Storage.Hash(w)==Storage.Hash(replay),"10000 combatants saved in the first interval");
        long bytes=GC.GetTotalAllocatedBytes(true);
        watch.Restart();
        var timings=new List<double>();
        while(w.ActiveDuels.Count!=0&&w.Tick<World.Year){
            var stamp=Stopwatch.GetTimestamp();w.Advance(1);
            timings.Add(Stopwatch.GetElapsedTime(stamp).TotalMilliseconds);
        }
        double elapsed=watch.Elapsed.TotalMilliseconds;
        long alloc=GC.GetTotalAllocatedBytes(true)-bytes;
        double peak=timings.Max();
        int peakTick=timings.IndexOf(peak)+1;
        timings.Sort();
        Console.WriteLine($"start_ms={start:F2} total_ms={elapsed:F2} tick={w.Tick} mean_tick_ms={timings.Average():F2} p95_tick_ms={timings[(int)Math.Ceiling(timings.Count*.95)-1]:F2} peak_tick_ms={peak:F2} peak_at={peakTick} over_100ms={timings.Count(ms=>ms>100)} alloc_mib={alloc/1048576d:F1} save_bytes={saved.Length}");
        Console.WriteLine($"strikes={w.DuelRounds} contacts={w.DuelRounds-w.Misses} misses={w.Misses} dodges={w.Dodges}");
        check(w.People.Count==10000&&w.ActiveDuels.Count==0&&w.Raids==5000&&w.DuelRounds>=40000&&
            w.People.All(p=>p.Encounter==null&&p.History.Count(f=>f.Type==Deed.Duel)==1)&&
            w.Duels.Count==World.DuelLimit&&w.DuelDeaths==0,"5,000 engagements settle once per combatant, at least 40,000 strikes, bounded report history");
        // Also snapshot the independent run with fighters already moving and
        // many strikes in different stages, outside the timed section.
        replay.Advance(12);
        var mid=Storage.Encode(replay);
        var restored=Storage.Decode(mid,rules);
        check(restored.ActiveDuels.Count==5000&&restored.ActiveDuels.Any(d=>d.Live is {A.Cast:{Resolved:0}})&&
            restored.ActiveDuels.Any(d=>d.Rounds.Count>0)&&Storage.Hash(restored)==Storage.Hash(replay),
            "all 5,000 engagements reload during windups, movement and impact");
        // The production history retains only its latest 100 reports. Keep the
        // independent replay's strike lists to audit all 5,000 settlements.
        var records=restored.ActiveDuels.Select(d=>d.Rounds).ToArray();
        restored.Advance(w.Tick-restored.Tick);
        check(records.Sum(r=>r.Count)==w.DuelRounds&&records.Count(r=>r.Count>1)==w.LongDuels&&
            records.Sum(list=>list.Count(r=>r.Miss))==w.Misses&&records.Sum(list=>list.Count(r=>r.Dodged))==w.Dodges,
            "all 5,000 independent strike logs reconcile with the world's four combat counters");
        check(Storage.Hash(w)==Storage.Hash(restored),"10000 combatants replay identically after load");
    }
}
