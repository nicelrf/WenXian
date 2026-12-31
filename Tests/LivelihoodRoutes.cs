namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckLivelihoodRoutes(Rules rules,Action<bool,string> check){
        const int seed=207,n=96;
        World New()=>new(seed,0,rules,new(rules.Default){
            ["risk"]=0,["visitors"]=0,["wildsVisit"]=0,["artisanRate"]=0,["shopChance"]=0,["sectChance"]=0
        },[Region.Generate(seed,0,n,n)],greatWild:true);
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        var w=New();var m=w.Maps[0];
        var cells=Enumerable.Range(0,m.Cells.Length).Where(m.OpenGround).ToArray();
        int rock=cells.First(c=>m.LandSize(c)==9&&m.NarrowGround().Ends.Contains(c)&&
            !cells.Any(k=>m.Connected(c,k)&&w.RestingGround(null,0,k)));
        var p=w.SpawnAt(0,rock);
        check(p.Stranded&&w.Cell(p.Site)==rock&&p.FieldAction=="孤岛呼救"&&p.BusyField,"玩家指定的无落脚点狭岛保留原位，开始呼救");
        var copy=Copy(w);
        w.Advance(2*Year);copy.Advance(2*Year);
        check(Storage.Hash(copy)==Storage.Hash(w)&&p.Stranded&&!p.Moving&&p.Step==null&&p.Xp==0&&
            p.Why.Contains("呼救")&&w.Cell(p.Site)==rock,"孤岛两年无人救，不空走、不白送法器或修为，存读续推一致");
        int shore=Shore(m,rock,k=>!m.Connected(rock,k)&&w.RestingGround(p,0,k));
        check(shore>=0&&w.ArrivalGround(0,rock)!=rock,"自动投放避开禁停的狭岛");
        var helper=w.SpawnAt(0,shore);
        helper.Until=w.Tick+10*Year;
        w.GiveSword(helper);
        check(!w.Go(helper,p.Site,"自主远行")&&!helper.Moving,"即使持有飞剑也不把无处安身的小岛选为远行目的地");
        for(int i=0;i<5*Year&&p.Rescue==null;i++)w.Advance(1);
        check(p.Rescue is {Mode:Way.Sword}&&helper.Rescuing==p.Id&&w.Cell(p.Site)==rock,"呼救由附近有往返余程的飞剑持有者响应");
        copy=Copy(w);
        long fly=p.Rescue!.Land-w.Tick;
        w.Advance(fly);copy.Advance(fly);
        check(!p.Stranded&&p.Rescue==null&&p.Site==helper.Site&&w.Cell(p.Site)==shore&&helper.ToolSpent>0&&p.Sword==0&&
            p.History.Any(e=>e.Tag==FactTag.Saved)&&Storage.Hash(copy)==Storage.Hash(w),"接返消耗施救者余程，乘客平安上岸，空中存读一致");
        w=New();p=w.SpawnAt(0,rock);
        long lifespan=p.End;
        w.Advance(lifespan-w.Tick);
        Console.WriteLine($"island start=0 lifespan={lifespan} actual={p.End} alive={w.Get(p.Id)!=null} age={p.Age(w.Tick)}");
        check(w.Get(p.Id)==null&&w.Past.ContainsKey(p.Id),"完全无人接应时寿尽自然死亡");
        // Import just the current generator's narrow island. There is no
        // fallback continent, so a failed immigration must not count as one.
        var ocean=new byte[n*n];
        foreach(int k in cells)if(m.Connected(rock,k))ocean[k]=m.Cells[k];
        var alone=new World(seed,0,rules,new(rules.Default){["visitors"]=3},
            [Region.Generate(seed,0,n,n,pixels:ocean)]);
        alone.SpawnAt(0,rock);
        alone.Advance(Year);
        check(alone.Seq==1&&alone.Visitors==0&&alone.People.Single().Stranded,
            "全界都没有合法落脚点时跳过迁入，不虚增人口");
        w=New();w.SpawnAt(0,shore);
        w.Apply(rules,new(w.Config){["visitors"]=3});
        w.Advance(5*Year);
        check(w.Visitors>0&&w.People.Where(a=>a.Origin==Origin.Visitor).All(a=>!a.Stranded&&
            w.RestingGround(a,0,w.Cell(a.Birthplace))),"逐年外来客只落在允许正常停留的地块");

        w=New();m=w.Maps[0];int gate=w.Cell(w.HumanMountainGates[0]);
        int here=cells.Where(k=>w.RestingGround(null,0,k)&&!m.Connected(k,gate)&&
            !w.Mines.Values.Any(v=>v.Mouth>=0&&m.Connected(k,w.Cell(v.Mouth)))).OrderByDescending(m.LandSize).First();
        p=w.SpawnAt(0,here,new(){Roots=7,Goal=0});
        p.Until=20*Year;
        w.SetOffer(SwordKey,new(73,1));w.SetOffer(BoatKey,new(92,1));
        check(!w.ConsiderCrossing(p)&&p.CrossingGoal==null,"未摸清矿情不凭空知道此地无矿");
        foreach(int k in cells.Where(k=>m.Connected(here,k)&&m.DistanceSquared(here,k)<=18*18&&w.RestingGround(null,0,k))
            .DistinctBy(k=>(k%n/8,k/n/8)).Take(6)){
            w.Advance(1);w.PlaceAt(p,w.Locate(0,k));w.CompleteOreSurvey(p);
        }
        w.PlaceAt(p,w.Locate(0,here));w.RefreshOffers(p);
        check(w.BelievesOreScarce(p)&&w.ClosestMountainGate(p,false)<0&&!w.ConsiderCrossing(p)&&
            p.CrossingGoal is {Price:73,Boat:false}&&w.SavingFor(p).Contains("渡海购飞剑")&&w.CultivationNeeds(p).Target==73,
            "无矿共识、隔水界门和真实报价形成飞剑筹资目标");
        p.Stones=72;
        check(w.Appraise(p).FundsForGoods()<=7&&!w.ConsiderCrossing(p)&&p.Stones==72&&!p.Moving&&p.Sword==0,
            "积攒旅费期间只留少量周转钱，差一枚也不能出发");
        copy=Copy(w);
        check(Storage.Hash(copy)==Storage.Hash(w)&&copy.Get(p.Id)!.CrossingGoal==p.CrossingGoal,"渡海筹资目标存读一致");
        var b=copy.Get(p.Id)!;
        copy.SetTreasuryClosed(true);copy.Advance(Month);copy.ConsiderCrossing(b);
        check(b.CrossingGoal is {Price:<0}&&copy.SavingFor(b).Contains("潜修")&&b.Stones==72,"宝阁关停又无人寄售，解除购置预留并转向修炼");
        copy.Promote(b,true);copy.Promote(b,true);
        check(copy.ConsiderCrossing(b)&&b.Moving&&b.Sword==0&&b.Boat==0&&b.Stones==72,"已经结丹，可凭自己的遁术跨水");
        w.SetOffer(SwordKey,new(73,0));w.Advance(Month);w.ConsiderCrossing(p);
        check(p.CrossingGoal is {Boat:true,Price:92}&&w.SavingFor(p).Contains("渡海购飞舟"),"售罄时改按飞舟实价筹措");
        p.Stones=92;
        check(w.ConsiderCrossing(p)&&p.Moving&&p.Boat>0&&p.Stones==0&&w.Sales[BoatKey]==1&&
            w.RestingGround(p,0,w.Cell(p.Focus)),"买舟扣款与扣库存后启程，目的地可安身");
        copy=Copy(w);
        w.Advance(Year*3);copy.Advance(Year*3);
        check(Storage.Hash(copy)==Storage.Hash(w)&&p.CrossingGoal==null&&p.History.Any(e=>e.Text.Contains("在彼岸另寻生计")),
            "自主渡海落地后重估生计，路上存读再推三年一致");
    }
}
