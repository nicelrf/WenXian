namespace WenXian.Sim;

internal static class LoggingTests {
    internal static void Run(Rules rules,Action<bool,string> check){
        var (w,chief,court)=ForestTrial.Found(rules);
        var m=w.Maps[0];
        int start=w.ActualCell(chief);
        check(m.Cells[start]==(byte)Ground.Grass,"宗主从现行生成山野的草地出发");
        for(int i=0;i<2*World.Month&&chief.ProduceTrip==null;i++)w.Advance(1);
        check(chief.ProduceTrip is {Kind:ProduceKind.Timber}&&chief.Moving,"宗门无木料时，修士自己动身进林");
        int tree=w.Cell(chief.ProduceTrip!.Site);
        check(w.LoggingTree(0,tree,out var root)&&!w.GroundClear(0,root.X,root.Y,root.X,root.Y),"目的地是带碰撞的实际林木");
        var obstruction=World.NaturalHit(m,w.Trees(0),chief.FromX,chief.FromY,chief.ToX,chief.ToY);
        Console.WriteLine($"AUTO straight-line obstruction={(obstruction.Tree?"trunk":obstruction.Cell<0?"clear":"mountain")} cell={obstruction.Cell}");
        var loaded=Storage.Decode(Storage.Encode(w),rules);
        CheckPath(w,chief,check);
        CheckPath(loaded,loaded.Get(chief.Id)!,(_,_)=>{});
        check(Storage.Hash(w)==Storage.Hash(loaded),"在赴林途中存读后，同刻抵达、状态一致");
        check(chief.Bag.Timber==0&&w.LoggingTree(0,tree,out _),"到场作业时树干和木料尚未变化");
        loaded=Storage.Decode(Storage.Encode(w),rules);
        long work=chief.ProduceWork!.Due-w.Tick;
        w.Advance(work);loaded.Advance(work);
        check(!w.LoggingTree(0,tree,out _)&&w.GroundClear(0,root.X,root.Y,root.X,root.Y)&&
            chief.Bag.Timber+(chief.GatherLoad?.Count??0)+court.Stock.Timber==World.TimberPerTree,
            $"完工后目标树和碰撞移除，木料准确到账 · {chief.Bag.Timber} 根随身 / {chief.GatherLoad?.Count??0} 根待交 / {court.Stock.Timber} 根入库");
        check(Storage.Hash(w)==Storage.Hash(loaded),"在伐木途中存读后，树和木料结算一致");
        for(int i=0;i<4*World.Month&&court.SiteWork==null;i++)w.Advance(1);
        check(court.SiteWork is {Timber:World.TimberPerTree} job&&
            job.Materials==w.I("expandCost")-World.TimberPerTree*World.TimberValue&&court.Stock.Timber+chief.Bag.Timber==0,
            "开工时实际耗用木料，并按数量抵扣材料费");
        var project=court.SiteWork!.Plot.Kind;
        loaded=Storage.Decode(Storage.Encode(w),rules);
        for(int i=0;i<2*World.Year&&!court.Has(project);i++){w.Advance(1);loaded.Advance(1);}
        check(court.Has(project)&&chief.Bag.Timber==0&&Storage.Hash(w)==Storage.Hash(loaded),"营建正常落成，存读续推不重复扣料");
        Console.WriteLine($"AUTO seed={m.Seed} start=({start%m.Width},{start/m.Width}) tree=({tree%m.Width},{tree/m.Width}) completion={w.Tick}");

        (w,_,_)=ForestTrial.Found(rules);
        w.Sects.Values.Single().Stones=0;
        (start,tree)=ForestTrial.ObstructedWalk(w);
        var walker=w.SpawnAt(0,start,new BirthPlan{Roots=1});
        walker.Until=10*World.Year;
        check(w.CutTree(walker,0,tree)==""&&walker.Moving,"直线被另一棵树挡住时仍能规划林间陆路");
        CheckPath(w,walker,check);
        m=w.Maps[0];
        check(w.ActualCell(walker)==tree,"绕树后抵达所选林地");
        Console.WriteLine($"DETOUR seed={m.Seed} start=({start%m.Width},{start/m.Width}) tree=({tree%m.Width},{tree/m.Width}) arrival={w.Tick}");
        w.Advance(walker.ProduceWork!.Due-w.Tick);
        check(walker.Bag.Timber==World.TimberPerTree&&!w.LoggingTree(0,tree,out _),"个人伐木准确入袋，同一株树不可重砍");
    }
    static void CheckPath(World w,Actor p,Action<bool,string> check){
        bool pass=true;
        var last=w.MotionAt(p);
        for(int t=0;t<World.Year&&p.Moving;t++){
            for(int i=1;i<8;i++){
                var next=w.MotionAt(p,i/8d);
                pass&=!next.Airborne&&w.GroundClear(0,last.X,last.Y,next.X,next.Y);
                last=next;
            }
            w.Advance(1);
            var current=w.MotionAt(p);
            pass&=!current.Airborne&&w.GroundClear(0,last.X,last.Y,current.X,current.Y);
            last=current;
        }
        check(pass&&p.ProduceWork?.Kind==ProduceKind.Timber,"沿途逐段检查无穿树，陆路抵达后开始伐木");
    }
}
