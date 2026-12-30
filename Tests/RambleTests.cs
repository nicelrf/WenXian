using R=WenXian.Sim.RambleAct;

namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckRambles(Rules rules,Action<bool,string> check){
        const int c=32*64+32;
        World Make(bool plain=false){
            var land=Enumerable.Repeat((byte)Ground.Grass,4096).ToArray();
            if(!plain){land[c+1]=0;land[c-1]=(byte)Ground.Wood;land[c+64]=(byte)Ground.Peak;}
            var w=new World(418,0,rules,new(rules.Default){
                ["visitors"]=0,["plunder"]=0,["risk"]=0,["sectChance"]=0,["shopChance"]=0,
                // The scenery peak must not become a mine mouth with a no-stopping zone.
                ["mineDensity"]=1000000,["artisanRate"]=0,["disciples"]=0,["expandCost"]=10000,["courtFloor"]=0
            },[Region.Generate(418,0,64,64,pixels:land)]);
            return w;
        }
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        (World,Outing,Actor,Actor) Stop(R kind,bool visit=false){
            var w=Make(visit);
            Actor? host=null;
            if(visit){
                host=w.SpawnAt(0,c);host.Until=Year;host.Stones=1000;host.Shop.Next=Year;
                w.Promote(host,true);
                if(!w.FoundSect(host))throw new Exception("游山开宗失败");
            }
            var a=w.SpawnAt(0,c);var b=w.SpawnAt(0,c);
            a.Shop.Next=b.Shop.Next=Year;
            if(kind is R.Spell or R.Guard){
                w.PlanPath(a,Discipline.Spell);
                w.Promote(a,true);
            }
            if(kind==R.Guard)a.Xp=w.Need(a);
            if(kind==R.Arts)w.SeedHistoricalArt(a);
            if(kind==R.Race){w.GiveSword(a);w.GiveSword(b);}
            var o=new Outing{Kind=OutingKind.Ramble,Stage=OutingStage.Walk,Leader=a.Id,Origin=w.Locate(0,c-4),
                Destination=a.Site,Members=[a.Id,b.Id],Route=[a.Site],Stops=[kind],Stop=1,
                Host=host?.Id??0};
            w.Outings.Add(o);a.Party=b.Party=o;a.Focus=b.Focus=a.Site;
            a.PreviouslyMet(b);w.Link(a,b).Like=w.Link(b,a).Like=62;
            w.Groups();
            w.BeginRamble(o);
            return (w,o,a,b);
        }
        byte[] retired=[17,22,23,24,26,27];
        check(Enum.GetValues<R>().Length==22&&retired.All(i=>!Enum.IsDefined((R)i))&&
            (byte)R.Spell==18&&(byte)R.Guard==25,"游山保留二十二种活动，退役编号留空，其余编号不变");
        foreach(R kind in Enum.GetValues<R>()){
            var (w,o,a,b)=Stop(kind);
            if(o.Activity!=kind||!w.ValidRamble(o))throw new Exception("未能开始"+kind+" "+o.ActivityText);
            w.Advance(Month-1);
            if(o.Stage!=OutingStage.Pause||o.Memories!=null)throw new Exception("游山提前结算 "+kind);
            var copy=Copy(w);
            long span=o.Deadline-w.Tick;
            w.Advance(span);for(int i=0;i<span;i++)copy.Advance(1);
            bool effect=kind switch{
                R.Cultivate=>a.Xp>0&&b.Xp>0,
                R.Chase or R.Skim or R.Chess=>o.Winner>0,
                R.Race=>o.Winner>0&&o.SkyRace,
                R.Spell=>a.Spirit<w.Stats(a).Spirit&&b.Xp>0,
                R.Guard=>a.Act==Work.Retreat&&b.Xp>0,
                R.Fish or R.Splash=>o.ViewCell==c+1,
                R.Flowers or R.Shade=>o.ViewCell==c-1,
                _=>true
            };
            check(effect&&w.Outings.Count==0&&o.Memories?.Count==1&&Storage.Hash(copy)==Storage.Hash(w)&&
                a.Party==null&&b.Party==null&&a.History.Count(e=>e.Type==Deed.Meet&&e.Text.Contains("结伴游山"))==1&&
                b.Affinity(a.Id)>62,kind+" · "+o.ActivityText+" 停留满期、现场结算一次且续推一致");
        }
        foreach(byte code in retired){
            var (w,o,a,b)=Stop(R.Tea);
            o.Activity=o.Stops![0]=(R)code;
            if(code==23){w.SeedHistoricalArt(a);o.Relic=0;}
            if(code==27)o.ForgeSect=1;
            if(code is 17 or 26)o.Winner=o.Showman;
            if(code is 24 or 26)o.ViewCell=c-1;
            a.Why=b.Why="旧活动";
            var loaded=Copy(w);var visit=loaded.Outings.Single();var replay=Copy(loaded);
            bool changed=visit.Activity==R.View&&visit.Stops![0]==R.View&&visit.ViewCell==-1&&visit.Winner==0&&
                visit.Deadline==o.Deadline&&visit.Relic==-1&&visit.ForgeSect==0&&loaded.People.All(p=>p.Why.Contains("远眺"));
            loaded.Advance(visit.Deadline);replay.Advance(visit.Deadline);
            check(changed&&Storage.Hash(loaded)==Storage.Hash(replay)&&visit.Memories is {Count:1}&&
                visit.Memories[0]==RambleName(R.View)&&loaded.Get(a.Id)!.Bag.Hide==a.Bag.Hide&&loaded.Get(b.Id)!.Bag.Hide==b.Bag.Hide&&
                loaded.Get(a.Id)!.Xp==a.Xp&&loaded.Get(a.Id)!.Stones==a.Stones&&loaded.Get(b.Id)!.Arts.Count==b.Arts.Count,
                $"旧{code}号停留转为远眺，保留时间、不发实物或修为、再存读续推一致");
        }
        {
            var (w,o,a,b)=Stop(R.Tea);
            o.Destination=w.Locate(0,c+4);o.Route.Add(o.Destination);o.Stops!.Add((R)24);
            var loaded=Copy(w).Outings.Single();
            check(loaded.Activity==R.Tea&&loaded.Stops!.SequenceEqual([R.Tea,R.View]),
                "后续旧站只替换原计划，不改当前活动");
            o.Stops[1]=(R)255;
            bool rejected=false;
            try{Copy(w);}catch(InvalidDataException){rejected=true;}
            check(rejected,"其余未知游山编号仍拒绝读入");
        }
        {
            var (w,o,a,b)=Stop(R.Talk,true);
            check(o.Memories==null&&a.Party==null&&b.Party==null,"游山队伍不进外宗领地借地论道");
        }
        {
            var (w,o,a,b)=Stop(R.Tea);
            o.Route.Insert(0,w.Locate(0,c+4));o.Stops!.Insert(0,R.View);
            o.Memories=["共赏落霞"];o.Stop=2;
            w.Die(b,"寿尽");
            check(a.Party==null&&a.History.Any(e=>e.Text.Contains("共赏落霞，中途散去")&&!e.Text.Contains("品茗")),
                "第二站失去唯一同伴时仍保留第一站，并跳过未完成的停留");
        }
        {
            var (w,o,a,b)=Stop(R.Race);
            var secret=Storage.Hash(w);
            for(int i=0;i<20;i++){w.OutingInfo(o);w.RambleDetail(o);}
            check(Storage.Hash(w)==secret&&!w.RambleDetail(o).Contains("胜出"),"反复查看行程不改变判定，不提前公布胜负");
        }
        {
            var (w,o,a,b)=Stop(R.Cultivate);
            w.Advance(Month/2);b.Mind.Interrupted=true;
            w.Advance(o.Deadline-w.Tick);
            check(a.Party==null&&b.Party==null&&a.Xp==0&&b.Xp==0&&o.Memories==null,"共修遇急事、不满一站不授修为");
        }
        {
            var (w,o,a,b)=Stop(R.Tea);
            o.Winner=int.MaxValue;
            bool rejected=false;
            try{Copy(w);}catch(InvalidDataException){rejected=true;}
            check(rejected,"拒收停留时指向陌生胜者的存档");
        }
        {
            var w=Make(true);
            var a=w.SpawnAt(0,c);var b=w.SpawnAt(0,c);
            int dest=w.Locate(0,c+8);
            var o=new Outing{Leader=a.Id,Origin=a.Site,Members=[a.Id,b.Id],Stage=OutingStage.Walk,
                Route=[dest],Stops=[R.Tea],Stop=1,Destination=dest};
            w.Outings.Add(o);a.Party=b.Party=o;w.Groups();w.TravelTogether(o);w.Advance(16);
            var s=a.Step!;var end=(a.Target,a.ToX,a.ToY);long limit=o.GraceLimit;
            s.Wait=w.walking.MayWait=true;s.Delayed=Month;s.Missed=40;
            check(w.YieldStreet(a,s)&&s.StreetTries==1&&s.YieldSteps>0,"受阻的游山队员可先让路");
            var copy=Copy(w);
            int wait=s.YieldSteps;
            w.Advance(wait);copy.Advance(wait);
            check(a.Party==o&&a.Step is {StreetTries:1,YieldSteps:0}&&a.Leg is {Style:Gait.Stroll}&&a.Since==w.Tick&&
                end==(a.Target,a.ToX,a.ToY)&&o.Deadline<=o.GraceLimit&&
                o.GraceLimit==Math.Max(limit,a.Until+(w.I("messageGrace")+2)*Month)&&Storage.Hash(w)==Storage.Hash(copy),
                "游山让路中存读一致，首次改道保留脚程和终点，按新抵达时间等候");
            limit=o.GraceLimit;
            s=a.Step!;s.Wait=w.walking.MayWait=true;s.Delayed=Month;s.Missed=40;
            if(!w.YieldStreet(a,s))throw new Exception("未能再次让路");
            w.Advance(s.YieldSteps);
            check(a.Since==w.Tick&&end==(a.Target,a.ToX,a.ToY)&&o.GraceLimit==limit,"第二次改道不再延长同行者的等候上限");
            check(a.Step is {StreetTries:2} last&&!w.YieldStreet(a,last)&&last.YieldSteps==0,"同一路段最多让路重寻两次");
        }
        {
            var w=Make();
            var a=w.SpawnAt(0,c);var b=w.SpawnAt(0,c);
            HashSet<R> choices=[];HashSet<int> routeLengths=[];
            for(int i=0;i<64;i++){
                var o=new Outing{Leader=a.Id,Origin=a.Site,Members=[a.Id,b.Id]};
                if(!w.ChooseScenery(o))throw new Exception("空地无路可游");
                if(o.Stops!.Any(k=>!Enum.IsDefined(k)))throw new Exception("路线含未定义的活动");
                choices.Add(o.Stops![0]);routeLengths.Add(o.Route.Count);
            }
            check(choices.Count>=8&&routeLengths.SetEquals([2,3,4]),"同一组人可选多种首站及二至四站行程");
        }
    }

    internal static void SurveyRambles(Rules rules,Action<bool,string> check,int years,int seed,int population){
        var w=new World(seed,population,rules,maps:[Region.Generate(seed,0,96,96)]);
        Dictionary<Outing,int> seen=[];
        int longStops=0,shortStops=0,intervals=0;
        for(int t=0;t<years*Year;t++){
            w.Advance(1);
            foreach(var o in w.Outings){
                if(o.Kind!=OutingKind.Ramble||o.Route.Count==0)continue;
                int count=seen.GetValueOrDefault(o);
                if(!seen.ContainsKey(o))seen.Add(o,0);
                if(o.Stage!=OutingStage.Pause||o.Stop<=count)continue;
                seen[o]=o.Stop;
                if(o.Deadline-o.PauseStart==Month)shortStops++;
                else if(o.Deadline-o.PauseStart==Month*2)longStops++;
                else throw new Exception("停留过短或过长");
            }
            if(t%Year!=Year/2)continue;
            var copy=Storage.Decode(Storage.Encode(w),rules);
            if(Storage.Hash(copy)!=Storage.Hash(w))throw new Exception("游山存读不一致 "+w.Tick);
            intervals++;
        }
        var tours=seen.Keys;
        var entries=tours.SelectMany(o=>(o.Memories??[]).Select((text,i)=>(kind:o.Stops![i],text))).ToList();
        var active=w.Outings.Where(o=>seen.ContainsKey(o)).ToHashSet();
        int done=tours.Count(o=>o.Memories?.Count==o.Route.Count&&!o.Memories[^1].Contains("争执"));
        Console.WriteLine($"seed={seed} years={years} initial={population} alive={w.People.Count} tours={tours.Count} complete={done} unfinished={active.Count} interrupted_or_disputed={tours.Count-done-active.Count}");
        Console.WriteLine("planned distances "+string.Join(" ",tours.GroupBy(o=>o.Stops!.Count).OrderBy(g=>g.Key).Select(g=>g.Key+" stops="+g.Count())));
        Console.WriteLine($"pauses of 1/2 month(s) {shortStops}/{longStops}, settled={entries.Count}, kinds={entries.Select(x=>x.kind).Distinct().Count()}");
        foreach(var k in Enum.GetValues<R>()){
            var stats=entries.Where(x=>x.kind==k).ToList();
            Console.WriteLine($"{k}={stats.Count} {stats.FirstOrDefault().text}");
        }
        foreach(string text in new[]{"登门拜访","相邀看日出","共赏落霞","御剑竞速","争执","鲜鱼"})
            Console.WriteLine($"{text}={entries.Count(e=>e.text.Contains(text))}");
        check(intervals==years&&entries.Count<=shortStops+longStops&&tours.All(o=>o.Route.Count<=4&&
            o.Route.Count==o.Stops!.Count&&(o.Memories?.Count??0)<=seen[o]),"自然游山逐年存读，逐站只结算一次");
    }
}
