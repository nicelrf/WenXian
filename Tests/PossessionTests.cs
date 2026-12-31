using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;

static class PossessionTests {
    public static void Run(Rules rules,Action<bool,string> check){
        const int w=96,cell=w*48+48;
        byte[] land=Enumerable.Repeat((byte)1,w*w).ToArray();
        Region Map(int id)=>Region.Generate(418,id,w,w,pixels:land);
        World New()=>new(418,0,rules,new(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["risk"]=0,
            ["insight"]=0,["chance0"]=100,["accept"]=100,["consent"]=100
        },[Map(0),Map(1)]);
        Actor Add(World world,int at=cell)=>world.SpawnAt(0,at,new BirthPlan{Roots=1});
        World Read(World x)=>Storage.Decode(Storage.Encode(x),rules);
        World Round(World x,string label){
            var y=Read(x);
            check(Storage.Hash(x)==Storage.Hash(y),"附身读回一致 · "+label);
            return y;
        }

        var a=New();var pupil=Add(a);var teacher=Add(a);
        a.Promote(pupil,true);a.Promote(pupil,true);a.Promote(pupil,true);
        check(a.Apprentice(teacher,pupil,true),"原有师承");
        check(a.Send(teacher,a.Locate(0,cell+13),false),"先师离乡");
        a.Advance(teacher.Until-a.Tick);
        teacher.Until=a.Tick+10*Year;
        pupil.Until=a.Tick+Year;pupil.Goal=2;pupil.Mood=12;
        pupil.Links[teacher.Id].Like=96;
        pupil.Stones=1400;
        a.PrepareMasterVisit(pupil,teacher);
        a.Advance(2);
        int id=pupil.Id,master=teacher.Id;
        var voice=pupil.Voice;long when=a.Tick;
        check(pupil.Moving&&pupil.Act==Visit&&pupil.VisitWho==master,"原定访师正在途中");
        var position=a.MotionAt(pupil);
        check(a.Possess(pupil)&&a.Tick==when&&a.PossessedId==id&&!a.Possess(teacher)&&pupil.Stones==1400&&
              !pupil.Moving&&pupil.X==position.X&&pupil.Y==position.Y,"暂停接管，停在实际落脚处，免费且不能重复接管");
        check(a.ControlMove(1,cell)==""&&pupil.CrossingId>0,"附身跨界");
        a.Advance(1);
        var b=Round(a,"跨界途中");
        long flight=pupil.Until-a.Tick;
        a.Advance(flight);b.Advance(flight);
        check(Storage.Hash(a)==Storage.Hash(b)&&a.OnMap(pupil)==1&&pupil.CrossingId==0&&!pupil.Moving,"飞越只结算一次");
        int price=a.PillOffer.Price;long sold=a.Sold;
        check(a.BuyForBag(pupil,PillKey)&&pupil.Stones==1400-price&&pupil.Bag.Pills==1&&a.Sold==sold+1&&
            pupil.History.Any(f=>f.Type==Deed.Treasure&&f.Text.Contains("天道附身")),"附身购买丹药，记录实际价格和来源");
        a.Die(teacher,"试验");
        a.Advance(2*Year);
        check(pupil.Mood==12&&pupil.Goal==2&&pupil.Voice==null&&a.OnMap(pupil)==1&&!pupil.Moving&&pupil.Stones==1400-price&&
            !pupil.KnowsDeath(master)&&!pupil.History.Any(f=>f.Type==Deed.Grief&&f.Other==master),"无人跨界报丧，未闻死讯不哀悼、不代购、不返乡");
        b=Round(a,"未闻死讯");
        a.Advance(Month);for(int i=0;i<Month;i++)b.Advance(1);
        check(Storage.Hash(a)==Storage.Hash(b),"分批与逐刻推进相同");
        check(b.ReleasePossession()&&!b.PossessionNote.Contains("已故")&&b.PossessedId==0,"退出附身也不泄漏师亡");
        var q=b.Get(id)!;
        check(q.Mood==12&&q.Goal==2&&q.Voice==voice&&q.VisitWho==0&&q.Act!=Visit,"只恢复原志向、心情和心声");
        check(!b.ReleasePossession()&&b.Possess(q)&&b.ReleasePossession(),"重复退出接管无副作用");
        b=Round(b,"反复进出后");
        q=b.Get(id)!;
        check(q.Stones==1400-price&&q.Bag.Pills==1&&!q.History.Any(f=>f.Type==Deed.Grief&&f.Other==master)&&
            q.History.Count(f=>f.Type==Deed.Cross)==1&&q.Mood==12&&b.Sold==sold+1,"无重复扣费、渡界、悲伤和讣告");
        // A gathering trip can precede a weighted choice. Exercise both paths from the same save.
        var noHerbs=Read(b);
        noHerbs.Apply(rules,new(noHerbs.Config){["medicineEffort"]=0});
        b.Advance(1);
        check(q.VisitWho!=master&&(q.Mind.Recent.FirstOrDefault()?.Tick==b.Tick||
            q.HerbTrip is {} trip&&q.Moving&&q.Since==b.Tick&&q.Target==trip.Site||
            q.BuildingUntil>b.Tick&&q.Since==b.Tick&&q.Stones==1400-price-100),"退出后能自主决断、动身采药或出资开府");
        // Force reconsideration after a blocked field route to exercise a weighted decision too.
        b=noHerbs;q=b.Get(id)!;q.ReconsiderRoad=true;b.Advance(1);
        check(q.Mind.Recent.Count>0&&q.Mind.Recent[0].Tick==b.Tick&&q.VisitWho!=master,"退出后自主决断重新生效");

        var life=New();var p=Add(life);var friend=Add(life);friend.Until=10*Year;
        check(life.Possess(p)&&life.ControlTalk(friend)==""&&friend.TalkWith==p.Id,"主动论道需双方在场");
        life=Round(life,"论道途中");life.Advance(3*Month);
        p=life.Get(p.Id)!;friend=life.Get(friend.Id)!;
        check(p.TalkWith==0&&p.Affinity(friend.Id)>0&&p.Voice==null&&p.Mood==0,"交往结果保留");
        check(life.ControlWork(Meditate)=="","手动打坐");
        life.Advance(Month);check(p.Xp>0,"打坐有实际修为");
        check(life.ControlStop()==""&&life.ControlWork(Retreat)!="","修为不足不能强行冲关");
        p.Xp=life.Need(p);p.Spirit=life.Stats(p).Spirit;
        check(life.ControlWork(Retreat)==""&&p.Act==Retreat,"手动闭关");
        var retreat=Round(life,"闭关途中");long duration=p.Until-life.Tick;
        life.Advance(duration);retreat.Advance(duration);
        check(Storage.Hash(life)==Storage.Hash(retreat)&&p.Rank==1&&p.Mood==0,"闭关正常晋境，心情不变化");
        check(life.ControlMove(0,cell+19)==""&&p.Moving,"手动行走");
        life.Advance(2);var resumed=Round(life,"行走途中");
        var walker=resumed.Get(p.Id)!;
        check(p.Moving&&walker.Moving&&life.Cell(p.Target)==cell+19,"存读时尚未抵达，保留原定目的地");
        // Traffic can extend Until while this actor crosses a shared starting point.
        // Compare the actual path, then require both to arrive within the bound.
        long deadline=p.Until+Month;
        while(p.Moving&&life.Tick<deadline){
            life.Advance(1);resumed.Advance(1);
            if(p.Moving!=walker.Moving||life.MotionAt(p)!=resumed.MotionAt(walker)||p.Target!=walker.Target)
                throw new Exception($"读回后行走轨迹分叉，刻 {life.Tick}");
        }
        check(!p.Moving&&!walker.Moving&&life.Cell(p.Site)==cell+19&&resumed.Cell(walker.Site)==cell+19&&
            Storage.Hash(life)==Storage.Hash(resumed),"行至选定格，读回不折返");
        p.Star=true;life.Die(p,"试验");life.Die(p,"重复调用");
        check(life.PossessedId==0&&!life.ReleasePossession()&&life.Books.Count(x=>x.Id==p.Id)==1,"附身身故只结算一次");
        Round(life,"附身者身故");

        var family=New();var parent=family.SpawnAt(0,cell,new BirthPlan{Woman=true});
        // Isolate stationary family and crafting orders from random battles.
        // Leave the next brood within the valid save window throughout.
        static void AdvanceStationary(World scene,long duration){
            long until=scene.Tick+duration;
            while(scene.Tick<until){
                Array.Fill(scene.MountainLife!.Brood,scene.Tick+24*Month);
                scene.Advance(Math.Min(Year,until-scene.Tick));
            }
        }
        var mate=family.SpawnAt(0,cell,new BirthPlan{Woman=false});
        family.Apply(rules,new(family.Config){["consentChild"]=100});
        parent.Links[mate.Id]=new(){Like=100,Trust=100};mate.Links[parent.Id]=new(){Like=100,Trust=100};parent.PreviouslyMet(mate);
        mate.Until=50*Year;
        check(family.Possess(parent)&&family.ControlSocial(mate,Court)==""&&parent.Family?.Mate==mate.Id&&mate.Family?.Mate==parent.Id,
            "主动结缘须对方同意");
        check(family.ControlSocial(mate,Raise)!="","育子间隔依旧有效");
        AdvanceStationary(family,family.NextChild(parent.Family!)-family.Tick);
        check(family.PossessedId==parent.Id&&family.ControlSocial(mate,Raise)==""&&parent.Family!.Children.Count==1,"约满后双方育子");
        var child=family.Get(parent.Family!.Children.Single())!;
        family.ReleasePossession();
        parent.Until=50*Year;
        check(family.Possess(child)&&family.ControlMove(1,cell)!=""&&family.ControlWork(Meditate)!="","幼年不能独行或提前启蒙");
        AdvanceStationary(family,family.I("tutorAge")*Year);
        check(family.ControlWork(Meditate)==""&&child.Pastime==Pastime.Breathe,"成年前随监护人吐纳");
        family.Advance(Month);
        check(child.Xp>0&&child.Voice==null,"幼年受教积累修为");
        family=Round(family,"幼年接管");
        AdvanceStationary(family,child.MatureAt-family.Tick);
        check(!family.Get(child.Id)!.Child&&family.PossessedId==child.Id&&family.ControlWork(Meditate)=="","成年持续接管");
        Round(family,"成年");

        var craft=New();var artisan=Add(craft);artisan.Stones=4500;
        craft.Promote(artisan,true);
        check(craft.Possess(artisan)&&craft.SetVocation(artisan,Vocation.Forge),"安排炼器");
        AdvanceStationary(craft,Year);
        check(artisan.Stones==4500&&artisan.Shop.LastWork==0,"未下令不会自动开工或备料");
        var pattern=Armory.Get(0,BodySlot.Bracers,Affinity.Attack);
        var (ore,hide)=ForgeCost(pattern);
        artisan.Bag.Ore=ore;artisan.Bag.Hide=hide;
        check(craft.CommissionWear(artisan,pattern),"备齐材料并指定打造护腕");
        check(craft.ControlLivelihood("百工")=="","按令开工");
        AdvanceStationary(craft,Year);
        check(artisan.Shop.WorkTurns>0&&artisan.Shop.LastWork>Year&&artisan.Bag.Ore==0&&artisan.Bag.Hide==0,"真实百工进度及材料消耗");
        Round(craft,"百工");
        check(craft.ControlLivelihood("筑洞府")==""&&artisan.BuildingUntil>craft.Tick,"实际出资筑府");
        AdvanceStationary(craft,artisan.BuildingUntil-craft.Tick);
        check(artisan.Cave>=0,"洞府落成");
        Round(craft,"洞府");

        var market=New();var seller=Add(market);var buyer=Add(market);
        seller.Until=50*Year;buyer.Stones=1000;
        market.Promote(seller,true);seller.Bag.Pills=1;
        seller.Bag.Drawings[(int)Design.Fire]=12;
        market.SetVocation(buyer,Vocation.None);market.RefreshOffers(seller);
        List<MarketLine> listings=[];
        market.ReadMarket(buyer,listings);
        var design=Exchange.Plan(Design.Fire);
        check(listings.Any(x=>x.Product/32==design&&!x.Wanted),"未入行时自主购买不会买图谱");
        check(market.Possess(buyer),"接管买家");
        market.ReadMarket(buyer,listings);
        var listing=listings.First(x=>x.Product/32==design);
        int income=seller.Stones;
        check(listing.Wanted&&!market.BuyPosted(buyer,listing.Product,listing.Price+1)&&
            market.BuyPosted(buyer,listing.Product,listing.Price)&&buyer.Bag.Drawings[(int)Design.Fire]==1&&
            seller.Bag.Drawings[(int)Design.Fire]==11&&buyer.Stones==1000-listing.Price&&seller.Stones==income+listing.Price,
            "附身本人可买下非本行图谱，按现价只交割一件");
        Round(market,"当面交易");

        var sect=New();var founder=Add(sect);founder.Stones=5000;sect.Promote(founder,true);
        check(sect.Possess(founder)&&sect.ControlLivelihood("开宗")==""&&sect.Funds is [{PublicCall:true}],"开宗先发起募捐大会");
        check(sect.ControlLivelihood("开宗")==""&&sect.Funds.Single().Short==0&&
            sect.ControlLivelihood("开宗")==""&&sect.Leads(founder)!=null,"收摊补足后到山门开宗");
        Round(sect,"宗主");
        var refining=New();var alchemist=Add(refining);alchemist.Stones=10000;
        check(refining.Possess(alchemist)&&refining.BuyPills(alchemist)&&alchemist.Refining&&refining.ControlStop()!="","不得用停步退还或抹消炼化");
        int costPaid=alchemist.Stones;
        refining=Round(refining,"丹药已支付");
        refining.Advance(alchemist.Until-refining.Tick);
        check(refining.Get(alchemist.Id) is {Rank:1,Refining:false} promoted&&promoted.Stones==costPaid,"炼化只付一次钱");

        var mining=New();var miner=Add(mining);var ground=mining.Maps[0];
        ground.Cells[cell-1]=3;ground.ResetLand();
        mining.AddOre(0,new Deposit(cell-1,cell,0,0));
        check(mining.Possess(miner)&&mining.ControlLivelihood("采矿")=="","亲自入矿");
        int cash=miner.Stones;mining.Advance(2);
        mining=Round(mining,"矿洞内");mining.Advance(3*Month);
        check(mining.Get(miner.Id)!.Stones>cash,"采矿实际结算");

        var invalid=New();var x=Add(invalid);
        invalid.Possess(x);invalid.Control!.Id=invalid.Seq+1;
        bool rejected=false;try{Read(invalid);}catch(InvalidDataException){rejected=true;}
        check(rejected,"拒绝无效附身者");
    }
}

namespace WenXian.Sim {
    public sealed partial class World {
        internal void PrepareMasterVisit(Actor pupil,Actor teacher){
            pupil.VisitWho=teacher.Id;
            StartJourney(pupil,teacher.Site,Visit,"欲往访师");
        }
    }
}
