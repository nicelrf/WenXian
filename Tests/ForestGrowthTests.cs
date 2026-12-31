namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckForestGrowth(Rules rules,Action<bool,string> check,string output){
        var (w,chief,court)=ForestTrial.Found(rules);
        w.Config["produceEffort"]=0;court.Stones=0;
        var m=w.Maps[0];
        int tree=w.NearbyLoggingTree(0,w.ActualCell(chief),16,w.ActualCell(chief));
        check(w.LoggingTree(0,tree,out var root),"现行山野上找到实际成树");
        var p=w.SpawnAt(0,tree,new BirthPlan{Roots=1});
        check(w.Possess(p)&&w.CutTree(p,0,tree)==""&&p.ProduceWork?.Kind==ProduceKind.Timber,"手动伐木在树旁开工");
        long cut=p.ProduceWork!.Due;
        w.Advance(cut-w.Tick);
        long due=m.FelledTrees![tree];
        check(due-cut>=36*Month&&due-cut<61*Month&&!m.SuppressedTrees.Contains(tree)&&
            w.GroundClear(0,root.X,root.Y,root.X,root.Y),"砍伐单独记补生日期，默认三至五年，期间根部可通行");
        int permanent=w.NearbyLoggingTree(0,tree,8,tree);
        m.SuppressedTrees.Add(permanent);
        var groundEdit=Storage.Decode(Storage.Encode(w),rules);
        var cells=(byte[])m.Cells.Clone();cells[tree]=(byte)Ground.Grass;
        groundEdit.Reshape(0,cells);
        check(groundEdit.Maps[0].FelledTrees==null,"林地改作草地后清除该处补生记录");
        void Park(Actor a,int x,int y){
            a.X=a.FromX=a.ToX=x;a.Y=a.FromY=a.ToY=y;a.Step=null;
            a.Until=due+4*Month;
        }
        check(!p.Moving&&p.Site==w.Locate(0,tree),"测试占位前修士仍在伐木地点");
        w.Set(p,Work.Rest,due-w.Tick+4*Month,"等候林地补生");
        Park(p,root.X,root.Y);
        var twin=Storage.Decode(Storage.Encode(w),rules);
        w.Advance(due-w.Tick-1);twin.Advance(due-twin.Tick-1);
        check(!w.LoggingTree(0,tree,out _)&&Storage.Hash(w)==Storage.Hash(twin),"未到期不补生，等候过程中存读一致");
        w.Advance(1);twin.Advance(1);
        check(m.FelledTrees?[tree]==due+Month&&w.GroundClear(0,root.X,root.Y,root.X,root.Y)&&
            Storage.Hash(w)==Storage.Hash(twin),"树根被修士占用时顺延一月，不生成碰撞");
        var point=m.Point(tree);
        Park(p,point.X,point.Y);Park(twin.Get(p.Id)!,point.X,point.Y);
        w.Advance(Month);twin.Advance(Month);
        check(w.LoggingTree(0,tree,out var grown)&&grown==root&&!w.GroundClear(0,root.X,root.Y,root.X,root.Y)&&
            !w.LoggingTree(0,permanent,out _)&&Storage.Hash(w)==Storage.Hash(twin),"离开树根后原树补生并恢复碰撞，永久清障树木不复生");
        check(w.CutTree(p,0,tree)=="","自然补生的林木可再次开工");

        ReserveLimit(rules,check);
        ReserveStress(rules,check,output);
    }

    static void ReserveLimit(Rules rules,Action<bool,string> check){
        var w=new World(ForestTrial.Seed,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0},
            [Region.Generate(ForestTrial.Seed,0,ForestTrial.Side,ForestTrial.Side)]);
        var m=w.Maps[0];var trees=w.Trees(0);
        int[] patch=Enumerable.Range(0,m.Cells.Length).Where(c=>m.Cells[c]==(byte)Ground.Wood&&
            trees.TryCollisionRoot(c,out var root)&&!root.Garden).GroupBy(c=>ForestPatch(m,c))
            .Where(g=>g.Count()==2&&g.All(c=>w.LoggingTree(0,c,out _))).Select(g=>g.ToArray()).First();
        var first=w.SpawnAt(0,patch[0],new BirthPlan{Roots=1});
        var second=w.SpawnAt(0,patch[1],new BirthPlan{Roots=1});
        check(w.CutTreeForCourt(first,0,patch[0],0)==""&&w.CutTreeForCourt(second,0,patch[1],0)==""&&
            first.ProduceWork?.KeepForest==true&&second.ProduceWork?.KeepForest==true,
            "自然小林的两份营建采伐差事都在同刻开工");
        long due=first.ProduceWork!.Due;
        w.Advance(due-w.Tick);
        check(m.FelledTrees is {Count:1}&&patch.Count(c=>w.LoggingTree(0,c,out _))==1&&
            first.Bag.Timber+second.Bag.Timber==TimberPerTree&&patch.All(c=>!w.ForestCanHarvest(0,c)),
            "同刻结算也只能砍一株，达到留林上限后下一份差事停止");
    }

    static void ReserveStress(Rules rules,Action<bool,string> check,string output){
        var (w,chief,court)=ForestTrial.Found(rules);
        var m=w.Maps[0];
        w.Config["courtFloor"]=6000;w.Config["medicineEffort"]=0;w.Config["courtWage"]=0;
        w.Config["risk"]=0;w.Config["produceEffort"]=100;
        w.SetTreasuryClosed(true);
        court.Stock.Ore=court.Stock.Hide=court.Stock.Sheets=court.Stock.Ink=16;
        int center=w.Cell(court.Site);
        foreach(int cell in court.Land.Where(c=>m.Cells[c]==(byte)Ground.Grass&&!w.PassageCell(0,c)&&
            m.Connected(center,c)&&w.NearbyLoggingTree(0,c,10,c,sustainable:true)>=0)
            .OrderBy(c=>m.DistanceSquared(center,c)).Take(4)){
            var worker=w.SpawnAt(0,cell,new BirthPlan{Roots=1});
            w.Promote(worker,true);
            if(!w.Admit(court,worker))throw new InvalidOperationException(w.AdmissionBlock(court,worker));
        }
        check(court.Roster.Count>1,"以真实入宗和闭阁派工开始长期推演");
        var patches=Enumerable.Range(0,m.Cells.Length).Where(c=>m.Cells[c]==(byte)Ground.Wood&&
            w.Trees(0).TryCollisionRoot(c,out var root)&&!root.Garden).GroupBy(c=>ForestPatch(m,c))
            .ToDictionary(g=>g.Key,g=>g.Count());
        var seen=new Dictionary<int,long>();
        var cutCounts=new Dictionary<int,int>();
        int cuts=0,returned=0,harvested=0,peak=0;
        var csv=new List<string>{"year,felled_total,regrown_total,trees_resting,timber_delivered,limited_patches"};
        World? mirror=null;
        const int years=30;
        static void KeepCrewAvailable(World world,Sect sect){
            // A standing forestry crew keeps this a load test even if the sandbox
            // would otherwise send all the available workers off to do other jobs.
            foreach(int id in sect.Roster){
                if(id==sect.Leader||world.Get(id) is not {} worker||worker.GatherLoad!=null||
                    !world.AtSect(worker,sect)||!Free(worker)||worker.Act is not (Work.Rest or Work.Meditate))continue;
                if(worker.Until<=world.Tick+1)worker.Until=world.Tick+Month;
            }
        }
        for(int month=1;month<=years*12;month++){
            // Sustained demand even after the court's original buildings are complete.
            // Only the demand is driven by the test. Dispatch, travel, felling and delivery are normal simulation.
            harvested+=(int)court.Stock.Timber;
            court.Stock.Timber=0;
            if(mirror!=null)mirror.Sects[court.Site].Stock.Timber=0;
            for(int tick=0;tick<Month;tick++){
                KeepCrewAvailable(w,court);w.Advance(1);
                if(mirror!=null){KeepCrewAvailable(mirror,mirror.Sects[court.Site]);mirror.Advance(1);}
            }
            if(month==15*12)mirror=Storage.Decode(Storage.Encode(w),rules);
            var current=m.FelledTrees;
            if(current!=null)foreach(var (cell,due) in current){
                if(seen.ContainsKey(cell))continue;
                cuts++;cutCounts[cell]=cutCounts.GetValueOrDefault(cell)+1;
            }
            foreach(int cell in seen.Keys)if(current?.ContainsKey(cell)!=true&&w.LoggingTree(0,cell,out _))returned++;
            seen.Clear();if(current!=null)foreach(var (cell,due) in current)seen.Add(cell,due);
            peak=Math.Max(peak,seen.Count);
            int limited=0;
            foreach(var patch in seen.Keys.GroupBy(c=>ForestPatch(m,c))){
                int baseline=patches[patch.Key],cleared=patch.Count();
                if(cleared*2>baseline)throw new Exception($"第 {month} 月，林地 {patch.Key} 超过采伐上限 {cleared}/{baseline}");
                if(baseline/2==cleared)limited++;
            }
            if(month%12==0)csv.Add($"{month/12},{cuts},{returned},{seen.Count},{harvested},{limited}");
        }
        File.WriteAllLines(Path.Combine(output,"forest-years.csv"),csv);
        check(cuts>5&&returned>5&&cutCounts.Values.Any(n=>n>1),$"30 年持续缺木压力下，自动砍伐 {cuts} 株次、自然补生 {returned} 株次，至少一株轮伐");
        check(harvested>=cuts*TimberPerTree-TimberPerTree,$"每月复查各片林地留量，最多同时休养 {peak} 株，累计入库 {harvested} 根");
        check(mirror!=null&&Storage.Hash(w)==Storage.Hash(mirror),"第 15 年存读后续推至第 30 年，林地、宗门及人物完整状态一致");
    }
}
