namespace WenXian.Sim;

public sealed partial class World {
    public static void CheckLivelihood(Rules rules,Action<bool,string> check){
        World New(int seed=418)=>new(seed,0,rules,new(rules.Default){
            ["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,
            ["mineWill"]=100,["settle"]=100,["wildsVisit"]=0,["meetAgain"]=100
        },[Region.Generate(seed,0,128,128)],greatWild:true);
        void Continue(World field,string label){
            var copy=Storage.Decode(Storage.Encode(field),rules);
            check(Storage.Hash(copy)==Storage.Hash(field),label+" · 存读一致");
            copy.Advance(Year);field.Advance(Year);
            check(Storage.Hash(copy)==Storage.Hash(field),label+" · 续推一年一致");
        }
        foreach(string key in new[]{"stoneFloor","mineWill"}){
            bool rejected=false;
            try{rules.Validate(new(rules.Default){[key]=rules.ById[key].Max+1});}
            catch(InvalidDataException){rejected=true;}
            check(rejected,"拒绝超界数值 "+key);
        }
        check(!rules.ById.ContainsKey("stipend"),"没有全员年收入规则");
        var quiet=New();
        var wanderer=quiet.SpawnOnLand();
        wanderer.Until=Year*7;
        int purse=quiet.I("purse");
        check(wanderer.Stones==purse,"散修只在入世时获得一次盘缠");
        quiet.Advance(Year-1);
        Continue(quiet,"无收入的散修跨年");
        check(wanderer.Stones==purse&&wanderer.NextYear>quiet.Tick,"跨年不发灵石");
        wanderer.Stones=0;
        quiet.Advance(Year*3);
        check(wanderer.Stones==0&&wanderer.LeanYears==-1,"三年没有收入，仍然身无分文并记下拮据经历");
        var w=New();
        var mine=w.Mines.Values.First();
        var p=w.SpawnAt(0,w.Cell(mine.Mouth),new(){Roots=7});
        p.Stones=280;
        var poor=w.CultivationNeeds(p);
        check(poor.Housing==100&&poor.Stones>0&&poor.Stones<=100&&poor.Time is >=0 and <=100,"露宿和灵石不足分别形成压力");
        p.Stones=poor.Target;
        var paid=w.CultivationNeeds(p);
        check(paid.Stones==0&&paid.Housing==100&&paid.Total<poor.Total,"备足灵石只消除灵石缺口");
        p.Stones=280;
        check(w.TrainingBill(p)==w.PillOffer.Price*5&&w.TrainingBill(p)>p.Available,"三灵根按五颗筑基丹筹款，超过一颗的价钱仍须采矿");
        p.Bag.Pills=2;
        check(w.CultivationNeeds(p).Stones<poor.Stones,"已有部分丹药可降低灵石压力");
        check(w.TrainingBill(p)==w.PillOffer.Price*3,"已备的丹药不再计入目标");
        w.Apply(rules,new(w.Config){["mineWill"]=0});
        check(!w.HandleMineIntent(p)&&p.QueueMine<0,"关闭个人主动采矿，不会下矿");
        w.Apply(rules,new(w.Config){["mineWill"]=100});
        check(w.HandleMineIntent(p)&&p.QueueMine==mine.Site&&p.Stones==280,"从亲眼所见的矿口候班，未开工不发钱");
        w.Advance(Month);
        check(p.InMine==mine.Site&&p.Worked>0&&p.Stones==280,"真实入洞并按刻累计工时");
        Continue(w,"矿内");
        check(p.Stones>280,"出洞后实收灵石");
        w=New();
        mine=w.Mines.Values.First();
        var crew=Enumerable.Range(0,mine.Capacity).Select(_=>w.SpawnAt(0,w.Cell(mine.Mouth))).ToArray();
        check(crew.All(a=>w.QueueShift(a,mine,true)),"整班矿工同刻到门前");
        w.Advance(1);
        check(mine.Queue.Count==0&&crew.All(a=>a.InMine==mine.Site&&a.Worked==1),"同刻入洞，不分批放行");
        var late=w.SpawnAt(0,w.Cell(mine.Mouth));
        check(!w.QueueShift(late,mine,true)&&late.QueueMine<0&&late.Stones==purse,"满班直接返回，不候矿也不领收入");
        var working=Storage.Decode(Storage.Encode(w),rules);
        working.Advance(3*Month-1);w.Advance(3*Month-1);
        check(Storage.Hash(working)==Storage.Hash(w)&&crew.All(a=>a.InMine<0&&a.Worked==3*Month&&a.Stones>purse)&&
            crew.Select(a=>(a.X,a.Y)).Distinct().Count()==1,"同刻重叠出洞，各自只结算一季，存读续推一致");
        w=New();
        p=w.SpawnOnLand();
        int survey=w.SurveyGround(p,true);
        check(survey>=0&&w.ErrandTrip(p,survey,FieldErrand.Prospect,"沿山势探寻灵石矿"),"勘矿要亲自出发");
        var surveyCopy=Storage.Decode(Storage.Encode(w),rules);
        while(p.Moving&&w.Tick<Year*3){w.Advance(1);surveyCopy.Advance(1);}
        check(Storage.Hash(surveyCopy)==Storage.Hash(w)&&p.Site==survey&&p.Errand==FieldErrand.None&&p.Until==w.Tick+1,
            "勘矿途中可存读，抵达后下一刻即可另作安排");
        w=New();
        int gate=w.HumanMountainGates.First();
        p=w.SpawnAt(0,w.Cell(gate));
        var q=w.SpawnAt(0,w.Cell(gate),new(){Woman=!w.Woman(p.Id)});
        check(w.Converse(p,q),"在青玉界门当面相识");
        w.Link(p,q).Like=w.Link(q,p).Like=w.Link(p,q).Trust=w.Link(q,p).Trust=80;
        w.RememberMeeting(p,q);
        check(p.Appointment==null&&q.Appointment==null&&!w.CanLodge(gate,p,q),"不占用界门约会或安家");
        check(w.ClearPassage(p)&&p.Moving&&p.Site==gate&&w.Maps[0].DistanceSquared(w.Cell(p.Target),w.Cell(gate))>9,"离门让路要实际走到清静处");
        w.Apply(rules,new(w.Config){["wildsVisit"]=100,["crossChance"]=100});
        q.Xp=w.Need(q);
        check(!w.WildChoice(q),"冲关在即不再入山");
        q.Xp=0;w.Attune(q,Work.Invite,2);
        check(w.WildChoice(q)&&q.Mode==Way.Gate,"炼气仍可独自经门入山");
        Continue(w,"过门与让路");
        w=New(831);
        var land=w.Maps[0];
        int cell=Enumerable.Range(0,land.Cells.Length).First(k=>land.OpenGround(k)&&land.Qi(k,0)>1&&
            !w.NearHumanGate(0,k)&&!w.AtMineMouth(0,k)&&w.GroundClear(0,land.Point(k).X,land.Point(k).Y,land.Point(k).X,land.Point(k).Y));
        p=w.SpawnAt(0,cell,new(){Goal=(int)Aspiration.Home});
        w.Promote(p,true);p.Stones=100;
        check(w.HousingBill(p)==100&&w.Appraise(p).FundsForGoods()==0&&p.Available==100,"开府款足额后不再拿去普通购物，也不冻结手中灵石");
        check(w.ConsiderHousing(p)&&p.BuildingUntil>w.Tick&&p.Available==0,"先花百枚开辟洞府");
        check(w.CultivationNeeds(p) is {Housing:50,Stones:100,Target:30},"在建居所只缓解部分压力，尚需日用周转");
        w.Advance(w.I("caveBuildMonths")*Month);
        check(p.Cave==p.Site&&w.Efficiency(p)==.7&&w.HousingBill(p)==200,"落成后享有七成效率，开始攒下一阶费用");
        check(w.CultivationNeeds(p) is {Housing:30,Target:200},"一级洞府缓解居所压力，按下一阶费用筹资");
        p.Stones=200;
        check(w.CultivationNeeds(p).Stones==0,"存够扩建费用后不再缺灵石");
        check(w.Upgrade(p)&&w.Efficiency(p)==.8&&w.HousingBill(p)==300,"扩建后修炼效率与下一阶费用同步");
        check(w.CultivationNeeds(p) is {Housing:20,Stones:100,Target:300},"扩建令居所压力继续下降，已花的灵石不重复计入");
        p.Stones=700;
        check(w.Upgrade(p)&&w.Upgrade(p)&&w.CultivationNeeds(p) is {Housing:0,Target:30},"四级洞府解决长期居所需求");
        w.Apply(rules,new(w.Config){["stoneFloor"]=0});
        check(w.CultivationNeeds(p) is {Stones:0,Target:0},"无支出且关闭日用目标时没有灵石压力");
        Continue(w,"居所");
        w=New(831);
        var seller=w.SpawnAt(0,cell);w.Promote(seller,true);seller.Stones=0;
        int customerCell=Enumerable.Range(0,land.Cells.Length).First(k=>land.OpenGround(k)&&land.DistanceSquared(cell,k) is >=4 and <=9&&
            !w.PassageCell(0,k)&&land.Connected(cell,k)&&w.GroundClear(0,land.Point(cell).X,land.Point(cell).Y,land.Point(k).X,land.Point(k).Y));
        var buyer=w.SpawnAt(0,customerCell,new(){Roots=1});
        seller.Until=Year*3;buyer.Stones=1000;buyer.Until=Year*3;
        seller.Bag.Pills=30;seller.Values=[50,50,0,100,0,100,50,50];
        w.RefreshOffers(seller);w.RefreshOffers(buyer);
        int home=seller.Site;
        check(home!=buyer.Site&&seller.Asks!=null&&!seller.Moving&&buyer.Bag.Pills==0&&seller.Stones==0,"散修直接在本界寄售，挂牌不等于成交");
        while(buyer.Bag.Pills==0&&w.Tick<Year*2)w.Advance(1);
        check(seller.Site==home&&seller.Site!=buyer.Site&&seller.Stones>0&&buyer.Stones+seller.Stones==1000&&buyer.Bag.Pills>0&&
            seller.Bag.Pills+buyer.Bag.Pills==30,"异地自动成交无需赶路，灵石和丹药守恒");
        var natural=new World(418,140,rules,maps:[Region.Generate(418,0,128,128)],greatWild:true);
        natural.Advance(Year*5+13);
        var hash=Storage.Hash(natural);
        foreach(var actor in natural.People){
            natural.SavingFor(actor);
            natural.CultivationNeeds(actor);
            natural.Observe(actor,new MindFrame());
        }
        check(Storage.Hash(natural)==hash,"查看筹资目标和识海不改变世界");
        Continue(natural,"山野多人自然推演");
    }
}
