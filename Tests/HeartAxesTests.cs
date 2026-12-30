using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckHeartAxes(Rules rules,Action<bool,string> check,string output){
        var fields=Enum.GetValues<Experience>();
        World Reload(World w)=>Storage.Decode(Storage.Encode(w),rules);
        World Case(int type,int[]? axes=null){
            var w=new World(71,0,rules);
            var plan=new BirthPlan{Name="沈照川",Type=type,Goal=0,NatureIds=[19],Roots=1};
            if(axes!=null)plan.Values=axes;
            w.SpawnOnLand(0,plan);
            foreach(var name in new[]{"许渡","顾望舒","陆知微","叶清秋"})w.SpawnOnLand(0,new BirthPlan{Name=name});
            return w;
        }
        bool Refused(string key,double value){
            try{rules.Validate(new(rules.Default){[key]=value});}catch(InvalidDataException){return true;}
            return false;
        }
        foreach(string key in new[]{"heartFeeling","heartResolve"})
            check(rules.Default[key]==100&&Refused(key,-1)&&Refused(key,2.5)&&Refused(key,101),key+" default and bounds");
        using var log=new StreamWriter(Path.Combine(output,"十六人格与五类经历.csv"),false,new System.Text.UTF8Encoding(true));
        log.WriteLine("人格,别称,"+string.Join(",",Dims)+",稳固,门槛,人情,信念,见识,利害,胜负,人情次数,信念次数,见识次数,利害次数,胜负次数,一次救回岸上,普通救治次数");
        var profiles=new HashSet<string>();
        var roster=new World(71,0,rules);
        int prompt=0,slow=0;
        for(int type=0;type<Types.Length;type++){
            var w=Case(type);var p=w.Get(1)!;
            var values=(int[])p.Values.Clone();var origin=p.Origin;
            roster.SpawnOnLand(0,new BirthPlan{Type=type,Goal=0,NatureIds=[19],Roots=1,Values=values});
            var gains=fields.Select(f=>w.Feeling(p,f)).ToArray();
            int stable=w.Steadiness(p),need=w.HeartNeed(p,18);
            string key=stable+","+string.Join(",",gains);
            profiles.Add(key);
            var trials=new List<int>();
            // Isolate the five channels with identical starting disposition, no intervening RNG or world time.
            foreach(var field in fields){
                var test=Reload(w);var actor=test.Get(1)!;var rng=test.State;
                int times=0;
                while(!HasNature(actor,"重情")&&times<5){
                    test.Shape(actor,field,"重情","同一方向，独立测试第"+(++times)+"次");
                }
                var trace=actor.History.Single(h=>h.Change!=null).Change!.Trace!;
                int gain=gains[(int)field];
                if(times<2||times>4||trace.Moments.Length!=times||trace.Total!=times*gain||trace.Need!=need||
                    trace.Moments.Any(e=>e.Field!=field||e.Strength!=1||e.Gain!=gain)||
                    (times-1)*gain>=need||times*gain<need||rng!=test.State)throw new Exception(Types[type]+field);
                trials.Add(times);
            }
            // Exercise the actual completed-rescue settlement, including the rescuer, remembered debt and history.
            var landing=Reload(w);var rescued=landing.Get(1)!;
            landing.RescueOutcome(landing.Get(2)!,rescued,true,false);
            bool changed=HasNature(rescued,"重情");
            if(changed)prompt++;else slow++;
            var flight=changed?rescued.History.Single(e=>e.Change!=null).Change!.Trace:Mark(rescued,18)?.Trace;
            check(Owed(rescued,2)?.Kind==Grace.Rescue&&changed==(2*gains[0]>=need)&&
                flight is {Events:1,Moments:[{Field:Experience.Bond,Strength:2} hit]}&&hit.Gain==2*gains[0]&&flight.Need==need,
                $"{Types[type]} actual rescue settlement, bond {gains[0]} x 2 vs {need}, changed={changed}");
            w.RescueOutcome(w.Get(2)!,p,false,false);
            var twin=Reload(w);
            int treatments=1;
            while(!HasNature(p,"重情")&&treatments<4){
                treatments++;
                foreach(var scene in new[]{w,twin}){
                    scene.Tick++;
                    scene.RescueOutcome(scene.Get(treatments+1)!,scene.Get(1)!,false,false);
                }
            }
            check(trials[0]==treatments&&p.Temper.Name=="重情"&&p.History.Single(e=>e.Change!=null).Other==treatments+1&&
                p.Type==type&&p.Values.SequenceEqual(values)&&p.Origin==origin&&
                Storage.Hash(w)==Storage.Hash(twin)&&Storage.Hash(w)==Storage.Hash(Reload(w)),
                $"{Types[type]} {treatments} treatments from different people, earlier experiences saved, stable personality");
            log.WriteLine($"{Types[type]},{Hearts[type]},{string.Join(",",values)},{stable},{need},{string.Join(",",gains)},{string.Join(",",trials)},{(changed?"转为重情":"仍是薄情")},{treatments}");
        }
        check(profiles.Count==16&&prompt>0&&slow>0,$"16 profiles, same landing changed {prompt}, left evidence for {slow}");
        check(Storage.Hash(roster)==Storage.Hash(Reload(roster))&&roster.People.All(x=>x.Temper.Name=="薄情"&&x.Impressions==null),
            "sixteen-person inspection save, identical starting disposition and no prior events");
        File.WriteAllBytes(Path.Combine(output,"roster.wxs"),Storage.Encode(roster));
        using(var sample=new StreamWriter(Path.Combine(output,"每型二百五十六人.csv"),false,new System.Text.UTF8Encoding(true))){
            sample.WriteLine("人格,别称,稳固均值,稳固最低,稳固最高,人情,信念,见识,利害,胜负,重大人情达标人数,人数");
            for(int type=0;type<Types.Length;type++){
                var scene=new World(418,0,rules);
                for(int i=0;i<256;i++)scene.SpawnOnLand(0,new BirthPlan{Type=type,Goal=0,NatureIds=[19],Roots=1});
                var more=scene.People;
                var strengths=more.Select(scene.Steadiness).ToArray();
                var means=fields.Select(f=>more.Average(x=>scene.Feeling(x,f)).ToString("F1",System.Globalization.CultureInfo.InvariantCulture));
                int enough=more.Count(x=>2*scene.Feeling(x,Experience.Bond)>=scene.HeartNeed(x,18));
                sample.WriteLine(FormattableString.Invariant($"{Types[type]},{Hearts[type]},{strengths.Average():F1},{strengths.Min()},{strengths.Max()},{string.Join(",",means)},{enough},{more.Count}"));
                check(strengths.Distinct().Count()>1&&fields.All(f=>more.Select(x=>scene.Feeling(x,f)).Distinct().Count()>1),
                    Types[type]+" variation in all five responses and steadiness");
            }
        }
        var crossed=Case(1);var witness=crossed.Get(1)!;witness.NatureIds=[15];
        var offender=crossed.Get(2)!;crossed.SeedHistoricalArt(offender);
        crossed.Resent(witness,offender,Offense.Abandoned,0,0,-1);
        var original=Mark(witness,13)!.Total;
        check(original==crossed.Feeling(witness,Experience.Bond)&&witness.Temper.Name=="坦荡","unanswered plea leaves only a social impression");
        var branch=Reload(crossed);
        foreach(var scene in new[]{crossed,branch}){
            scene.Tick++;
            scene.Resent(scene.Get(1)!,scene.Get(2)!,Offense.Deceit,0,0,0);
        }
        var combined=witness.History.Last().Change?.Trace;
        check(witness.Temper.Name=="深沉"&&combined is {Events:2,Moments:[{Field:Experience.Bond,Tick:0},{Field:Experience.Discovery,Tick:1}]}&&
            combined.Total==original+2*crossed.Feeling(witness,Experience.Discovery)&&Storage.Hash(crossed)==Storage.Hash(branch),
            "different real offences point to the same outcome, each scored by its own meaning across reload");
        var trial=Case(1);var a=trial.Get(1)!;int baseline=trial.Steadiness(a);
        var equivalent=Case(8,a.Values.ToArray());var other=equivalent.Get(1)!;
        check(trial.Feeling(a,Experience.Discovery)>trial.Feeling(a,Experience.Bond)&&
            fields.All(f=>trial.Feeling(a,f)==equivalent.Feeling(other,f))&&baseline==equivalent.Steadiness(other),
            "custom identical eight values remove all differences between type labels");
        var mid=Enumerable.Repeat(40,8).ToArray();var equal=Case(1,mid);
        for(int i=0;i<8;i++){
            var vector=mid.ToArray();vector[i]=90;var high=Case(1,vector);
            check(fields.Any(f=>high.Feeling(high.Get(1)!,f)>equal.Feeling(equal.Get(1)!,f)),Dims[i]+" changes sensitivity within a type");
        }
        // Independent settings. Existing evidence is never repriced when changing the rules.
        int first=trial.Feeling(a,Experience.Bond);
        trial.Shape(a,Experience.Bond,"重情","首次受助");
        trial.Apply(rules,new(trial.Config){["heartFeeling"]=0});
        check(trial.Steadiness(a)==baseline&&fields.All(f=>trial.Feeling(a,f)==100)&&Mark(a,18)?.Total==first,
            "uniform sensitivity alone does not rewrite earlier evidence");
        trial.Apply(rules,new(trial.Config){["heartFeeling"]=100,["heartResolve"]=0});
        check(trial.Steadiness(a)==100&&trial.Feeling(a,Experience.Bond)==first&&a.Temper.Name=="薄情",
            "uniform stability alone does not trigger a change");
        var damaged=Reload(trial);
        var item=Mark(damaged.Get(1)!,18)!;item.Trace=item.Trace! with{Total=9999};
        bool rejected=false;
        try{Reload(damaged);}catch(InvalidDataException){rejected=true;}
        check(rejected,"reject impossible stored evidence");
        trial.Shape(a,Experience.Bond,"重情","再次受助",2);
        var history=a.History.Last().Change!.Trace;
        trial.Apply(rules,new(trial.Config){["heartResolve"]=100,["heartFeeling"]=0});
        check(history is {Need:160,Events:2}&&history.Total==3*first&&Storage.Hash(trial)==Storage.Hash(Reload(trial)),
            "history keeps original threshold and ordinary plus major impressions");
        var extreme=Case(8,[100,0,100,0,0,0,0,0]);var hard=extreme.Get(1)!;
        extreme.Apply(rules,new(extreme.Config){["heartThreshold"]=100});
        hard.NatureIds=[4,15,18];
        for(int i=0;i<6;i++)extreme.Shape(hard,Experience.Contest,"执着","验证最慢转变");
        var saved=Reload(extreme);
        check(Mark(hard,40)?.Total==432&&extreme.HeartNeed(hard,40)==504,"six weak impressions persist at full capacity");
        foreach(var scene in new[]{extreme,saved})scene.Shape(scene.Get(1)!,Experience.Contest,"执着","第七次");
        check(HasNature(hard,"执着")&&Storage.Hash(extreme)==Storage.Hash(saved)&&Storage.Hash(extreme)==Storage.Hash(Reload(extreme)),
            "exact threshold on seventh event, no permanent immunity");
    }
}
