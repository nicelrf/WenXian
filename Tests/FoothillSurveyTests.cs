namespace WenXian.Sim;

public sealed partial class World {
    public static void CheckFoothillSurvey(Rules rules,Action<bool,string> check){
        const int size=256,seed=207;
        var rulesForTest=new Dictionary<string,double>(rules.Default){
            ["mineDensity"]=1000000,["visitors"]=0,["sectChance"]=0,["shopChance"]=0,
            ["artisanRate"]=0,["risk"]=0,["settle"]=0,["findSword"]=0,["findBoat"]=0
        };
        var w=new World(seed,0,rules,rulesForTest,[Region.Generate(seed,0,size,size)],greatWild:true);
        var m=w.Maps[0];
        var edges=m.FoothillEdges();
        var spawn=edges.Around(size*size/2+size/2,size)
            .Where(x=>!w.PassageCell(0,x.Cell))
            .First(spot=>edges.Around(spot.Cell,20).Any(a=>a.Ridge==spot.Ridge&&
                m.DistanceSquared(a.Cell,spot.Cell) is >49 and <256&&m.Connected(a.Cell,spot.Cell)));
        var p=w.SpawnAt(0,spawn.Cell);
        w.Advance(1);
        w.Set(p,Work.Rest,1,"准备勘矿");
        check(w.FollowFoothills(p)&&p.RidgeSearch is {Ridge:>=0,Target:>=0}&&
            p.Moving&&p.Errand==FieldErrand.Prospect,"缺钱时以目力可见的外围地貌选定山脉");
        var active=p.RidgeSearch!;
        int first=active.Target,ridge=active.Ridge;
        check(p.Prospects.Count==0&&p.Surveys==null,"选择山脚不会得知矿口或写入勘察结果");
        var saved=Storage.Decode(Storage.Encode(w),rules);
        check(Storage.Hash(saved)==Storage.Hash(w),"保存前往山脚的行程和目标");
        while(p.Moving&&w.Tick<2*Year){w.Advance(1);saved.Advance(1);}
        check(w.ActualCell(p)==first&&active.Last==first&&active.Target==-1&&active.Stops.SequenceEqual([first])&&
            p.Surveys?.Count==1,"第一段实地抵达才记一次勘察");
        check(Storage.Hash(saved)==Storage.Hash(w),"存档读回后完成同一段勘察");
        check(w.FollowFoothills(p)&&active.Ridge==ridge&&active.Target!=first&&
            m.DistanceSquared(active.Target,first)<19*19,"选择同一片山脉外围的另一段");
        int before=p.Surveys!.Count;
        w.Halt(p,"测试行路中断");
        check(p.Surveys.Count==before&&!p.Moving,"行程中断没有产生贫矿证据");
        check(w.FollowFoothills(p)&&p.Surveys.Count==before&&p.RidgeSearch!.Target!=first,
            "从受阻地点另选勘察点，保留实地勘察记录");
        w.Halt(p,"结束本次巡山");
        int retired=active.Ridge;
        check(retired>=0,"旧山脉的多段计划仍然在册");
        w.RetireRidge(active);
        w.FollowFoothills(p);
        check(active.Passed.Any(e=>e.Ridge==retired&&e.Until>w.Tick)&&active.Ridge!=retired,
            "一处山脉找完后记下旧去处并换地方");
        w.Halt(p,"重新勘察地形");
        var change=(byte[])m.Cells.Clone();
        change[spawn.Cell]=(byte)(m.Cells[spawn.Cell]==(byte)Ground.Grass?Ground.Wood:Ground.Grass);
        int revision=m.Revision;
        w.Reshape(0,change);
        check(w.Maps[0].Revision>revision,"实际地形修订");
        w.FollowFoothills(p);
        check(p.RidgeSearch!=active&&p.RidgeSearch?.Revision==w.Maps[0].Revision,"改地后使用当前山脚与地形缓存");
        // A separate real map has natural ore. Put the actor outside the
        // observation circle first, then approach on actual land.
        var rich=new World(418,0,rules,new(rules.Default){["visitors"]=0},[Region.Generate(418,0,128,128)]);
        var terrain=rich.Maps[0];
        var mine=rich.Mines.Values.First();
        int crest=rich.Cell(mine.Site),mouth=rich.Cell(mine.Mouth);
        int hidden=Enumerable.Range(0,terrain.Cells.Length).First(c=>terrain.Connected(c,mouth)&&
            rich.Mines.Values.All(v=>terrain.DistanceSquared(c,rich.Cell(v.Site))>64));
        var seeker=rich.SpawnAt(0,hidden);
        rich.ObserveField(seeker);
        check(seeker.Prospects.Count==0,"神识外的真实矿脉尚未知");
        rich.PlaceAt(seeker,rich.Locate(0,mouth));
        rich.ObserveField(seeker);
        check(terrain.DistanceSquared(mouth,crest)<=64&&seeker.Prospects.TryGetValue(mine.Site,out var news)&&
            news.Mouth==mine.Mouth,"本人抵近实际矿峰后才知道具体矿口");
    }
}
