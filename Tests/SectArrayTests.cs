namespace WenXian.Sim;
public sealed partial class World {
    internal static void CheckArrayLife(Rules rules,Action<bool,string> check,int runs){
        const int n=96,center=n*48+48;
        int built=0,entries=0,works=0;
        for(int id=418;id<418+runs;id++){
            var m=Region.Generate(id,0,n,n,pixels:Enumerable.Repeat((byte)1,n*n).ToArray());
            var w=new World(id,0,rules,new(rules.Default){["visitors"]=0,["arrayChance"]=100,["risk"]=0,["sectChance"]=0},[m]);
            Actor Born(int k){
                var p=w.SpawnAt(0,k,new BirthPlan{Roots=1});
                w.PlanPath(p,Discipline.Body);w.Promote(p,true);
                p.Stones=2000;p.Until=Year*5;return p;
            }
            m=w.Maps[0];
            var p=Born(center);
            if(!w.FoundSect(p))throw new Exception("无法立宗 "+id);
            var s=w.Leads(p)!;s.Stones=20000;
            var lib=s.Survey(m,Hall.Library)!;
            w.CompleteHouse(s,lib);m.OccupiedPlots.Add(lib.Cell(m,s.Site));w.RebuildPaths(0);
            for(int i=0;i<5;i++){
                var q=Born(center+1);q.Friend=p.Id;
                if(!w.Admit(s,q))throw new Exception("入宗受阻 "+id);
            }
            w.Reindex();
            w.Advance(Year+Month*3);
            var loaded=Storage.Decode(Storage.Encode(w),rules);
            w.Advance(2*Year);loaded.Advance(2*Year);
            check(w.ArraySeq<=15&&w.ArraySeq>0&&Storage.Hash(w)==Storage.Hash(loaded)&&
                (s.Formation is not {Grade:>0} f||s.ArrayLibrary.ContainsKey(f.Grade)),
                $"种子 {id} 著书 {w.ArraySeq}、自愿入阁 {s.ArrayLibrary.Count}、建阵 {s.Formation?.Grade??0} 阶，续推一致");
            works+=w.ArraySeq;entries+=s.ArrayLibrary.Count;
            if(s.Formation is {Alive:4})built++;
        }
        check(built>0&&entries<=works,$"高触发链路 {runs} 组，著书 {works}，入阁 {entries}，成阵 {built}");
    }
    internal static void CheckArrays(Rules rules,Action<bool,string> check,string output){
        World Round(World x)=>Storage.Decode(Storage.Encode(x),rules);
        var source=LeagueTests.SetUp(rules);
        source.Config["arrayChance"]=100;
        source.ArrayInsight();source.ArrayInsight();
        check(source.ArraySeq==5&&source.People.Sum(p=>p.Bag.Arrays?.Count??0)==5,"全世界每年上限五本，同年不重抽");
        var trial=Round(source);trial.ArrayInsight();
        check(trial.ArraySeq==5,"读档保留领悟年度");
        var market=LeagueTests.SetUp(rules);
        int site=market.CourtById(1)!.Site,cell=market.Cell(site)+12;
        var seller=market.SpawnAt(0,cell);var buyer=market.SpawnAt(0,cell);
        seller.Act=buyer.Act=Work.Rest;seller.Until=buyer.Until=Year;
        buyer.Stones=2000;buyer.Shop.LastPurchase=-1;seller.Withhold=false;
        var original=market.WriteArray(seller,7);
        check(original.Title==seller.Name+"七级阵法书"&&market.CopyArray(seller,original)&&!market.CopyArray(seller,original),"作者命名、原著限抄一次");
        var list=new List<MarketLine>();market.ReadMarket(buyer,list);
        var volume=seller.Bag.Arrays!.Single(x=>x.Copy);
        var quote=list.Single(l=>l.Product==volume.ProductId);
        int cash=buyer.Stones+seller.Stones;
        check(market.BuyPosted(buyer,quote.Product,quote.Price)&&buyer.Bag.Arrays!.Contains(volume)&&
            seller.Shop.Revenue==quote.Price&&buyer.Shop.Spent==quote.Price&&!market.BuyPosted(buyer,quote.Product,quote.Price)&&
            !market.CopyArray(buyer,volume)&&buyer.Stones+seller.Stones==cash,"交易行实物交割、灵石守恒、抄本不可再抄");
        var from=market.FamilyOf(buyer);from.Mate=seller.Id;
        market.FamilyOf(seller).Mate=buyer.Id;
        market.Die(buyer,"寿元已尽");
        check(seller.Bag.Arrays!.Contains(volume),"阵法书随遗物转移给道侣");
        // Meet a resident on the open approach, outside the private main hall.
        var friend=market.Get(market.CourtById(1)!.Elders.First())!;
        var giver=market.SpawnAt(0,market.Cell(friend.Site));giver.Friend=friend.Id;giver.Withhold=false;giver.Shop.LastPurchase=-1;
        giver.PreviouslyMet(friend);
        var gift=market.WriteArray(giver,4);
        check(market.FinishGiftVisit(giver,friend)&&friend.Bag.Arrays!.Contains(gift)&&giver.Bag.Arrays!.Count==0,"赴约赠书，原本和誊抄资格一并转移");
        var w=LeagueTests.SetUp(rules);
        var a=w.CourtById(1)!;var b=w.CourtById(2)!;var author=w.Get(b.Leader)!;
        var m=w.Maps[0];
        check(b.SquareRadius==10&&b.Land.Count==441,"完整 21×21 正方形领域");
        var lib=b.Survey(m,Hall.Library)!;
        w.CompleteHouse(b,lib);m.OccupiedPlots.Add(lib.Cell(m,b.Site));w.RebuildPaths(0);
        var debt=Round(w);var patron=debt.CourtById(2)!;
        var donor=debt.Get(patron.Elders.First())!;var spouse=debt.People.First(q=>debt.Woman(q.Id)!=debt.Woman(donor.Id));
        patron.Stones=0;
        check(debt.DonateArray(donor,patron,debt.WriteArray(donor,5)),"长老贡献五阶抄本");
        debt.Depart(patron,donor);
        int before=donor.Stones;
        patron.Stones=5000;patron.Stones-=debt.Surplus(patron)-100;
        debt.PayArrayDues(patron);var note=patron.ArrayLibrary[5];
        check(debt.MemberOf(donor)==null&&note.Due==150&&donor.Stones==before+100,"离宗后领取部分报酬");
        debt.Link(donor,spouse);debt.Link(spouse,donor);debt.Marry(donor,spouse);debt.Marry(spouse,donor);
        debt.Die(donor,"寿元已尽");
        check(note.Creditor==spouse.Id&&note.Due==150&&Round(debt).CourtById(2)!.ArrayLibrary[5].Creditor==spouse.Id,"道侣独自继承欠款，读档保留债权");
        int estate=spouse.Stones;patron.Stones+=1000;debt.PayArrayDues(patron);
        check(note.Due==0&&spouse.Stones==estate+150,"仅向继承人支付剩余酬金");
        var book=w.WriteArray(author,10);
        b.Stones=25;
        check(w.DonateArray(author,b,book)&&b.ArrayLibrary[10].Due==1000&&book.Copied,"十阶直接献书并形成欠款");
        check(!w.DonateArray(author,b,w.WriteArray(author,10))&&w.DonateArray(author,b,w.WriteArray(author,2)),
            "同阶拒收，低阶补录");
        b.Stones=15000;w.PayArrayDues(b);
        check(b.ArrayLibrary.Values.All(x=>x.Due==0),"公库补付");
        for(int i=0;i<=12;i++)w.ArrayMonth(b);
        var f=b.Formation!;
        check(f is {Grade:10,Alive:4}&&f.Yield==1.15&&!w.ArrayActive(b),"合建十阶大阵，平时只滋养");
        var act=author.Act;author.Act=Work.Meditate;
        check(w.ArrayCultivation(author)==1.15,"宗主在自己的大殿修炼获滋养");
        author.Act=Work.Rest;
        check(w.ArrayCultivation(author)==1,"休息没有修炼加成");
        author.Act=act;
        var old=f.Nodes.ToArray();
        w.LayClaim(b,13,1);
        check(b.SquareRadius==13&&b.Land.Count==729&&old.Intersect(f.Nodes).Count()==0,"四边居中扩张并自动迁阵");
        w.Reindex();
        File.WriteAllBytes(Path.Combine(output,"array-peace.wxs"),Storage.Encode(w));
        var rough=Round(w);var land=(byte[])rough.Maps[0].Cells.Clone();land[f.Nodes[0]]=0;land[f.Nodes[1]]=3;
        rough.Reshape(0,land);
        var offset=rough.CourtById(2)!.Formation!;
        check(offset.Hp.SequenceEqual(f.Hp)&&offset.Nodes[0]!=f.Nodes[0]&&offset.Nodes[1]!=f.Nodes[1]&&
            offset.Nodes.All(k=>rough.Maps[0].OpenGround(k))&&offset.Outer.All(k=>!w.InSquare(b,k)),"改绘湖泊山峰后自动避让，保留血量且内外均有落脚点");
        var inside=m.Point(f.Nodes[0]);var outside=m.Point(f.Outer[0]);
        var enemy=w.Get(a.Leader)!;
        check(w.DeclareWar(a,b)&&w.ArrayActive(b),"宣战自动启动大阵");
        var aimed=Round(w);
        var besieged=aimed.CourtById(b.Id)!;
        var assaulting=aimed.CourtById(a.Id)!;
        var attacking=aimed.Get(assaulting.Leader)!;
        var siege=aimed.Campaigns.Single();
        var device=besieged.Formation!;
        const int orderedCorner=2;
        aimed.PlaceAt(attacking,aimed.Locate(0,device.Outer[orderedCorner]));
        aimed.Set(attacking,Work.Rest,Year,"阵外候战");
        foreach(int id in besieged.Roster)aimed.Get(id)!.DuelReady=aimed.Tick+Month;
        check(aimed.Possess(attacking)&&(siege.Contains(attacking.Id)||aimed.RegisterVolunteer(attacking,assaulting,siege)==""),
            "已附身并列入攻方名册");
        aimed.Reindex();
        check(aimed.ControlArray(besieged,0)!=""&&aimed.ControlArray(assaulting,orderedCorner)!="",
            "攻阵拒绝隔空和非守方阵角");
        File.WriteAllBytes(Path.Combine(output,"array-control.wxs"),Storage.Encode(aimed));
        check(aimed.ControlArray(besieged,orderedCorner)==""&&aimed.ArrayAimed(besieged,orderedCorner),"指定可达阵角");
        var aimReplay=Round(aimed);
        check(aimReplay.ArrayAimed(aimReplay.CourtById(b.Id)!,orderedCorner),"阵角指令可存读");
        int[] fullHp=[..device.Hp];
        aimed.Advance(12);aimReplay.Advance(12);
        check(device.Hp[orderedCorner]<fullHp[orderedCorner]&&device.HitAt[orderedCorner]>=siege.Start&&
            Storage.Hash(aimed)==Storage.Hash(aimReplay),"指定阵角沿用战事伤害与节拍，读回续推一致");
        check(w.ArrayWall(0,inside.X,inside.Y,outside.X,outside.Y,enemy)&&
            w.ArrayWall(0,outside.X,outside.Y,inside.X,inside.Y,enemy)&&!w.ArrayWall(0,inside.X,inside.Y,outside.X,outside.Y,author)&&
            !w.Sight(0,outside.X,outside.Y,inside.X,inside.Y),"进出封锁、门人通行、隔阵无法攻击");
        var guest=w.SpawnAt(0,f.Nodes[0]);guest.Act=Work.Rest;
        if(!w.IndexStepWards())throw new Exception("missing active ward");
        var wardOrigin=w.Sites[b.Site];
        var samples=new Random(418);
        foreach(var walker in new[]{enemy,author,guest}){
            for(int k=0;k<2000;k++){
                double x=wardOrigin.X+samples.Next(-2400,2401),y=wardOrigin.Y+samples.Next(-1200,1201);
                double tx=wardOrigin.X+samples.Next(-2400,2401),ty=wardOrigin.Y+samples.Next(-1200,1201);
                if(w.StepHitsWard(w.stepWards[0]!,walker,x,y,tx,ty)!=w.ArrayWall(0,x,y,tx,ty,walker))
                    throw new Exception($"ward mismatch at {walker.Id} segment {k}");
            }
        }
        check(true,"六千条移动线段的阵墙判定与逐阵裁剪一致，含守方、敌方与访客");
        CheckWardPathCache(check);
        string denial=w.GuideWalk(guest,0,f.Outer[0]);
        check(denial.Contains("大阵")&&w.BlockArrayTrip(guest,a.Site),
            $"阵内访客无法奉指引出阵或自行离开，提示「{denial}」，孤岛呼救 {guest.Stranded}");
        var test=Round(w);
        var seat=test.CourtById(b.Id)!;var ward=seat.Formation!;var war=test.Campaigns.Single();
        var red=test.Get(enemy.Id)!;var blue=test.Get(author.Id)!;
        Scout approach=new(red,true,outside.X,outside.Y,ward.Outer[0],500,false);
        Scout guard=new(blue,false,outside.X,outside.Y,ward.Outer[0],500,false);
        int initial=ward.Hp[0];
        test.MarchArray(war,seat,[approach,guard]);
        check(ward.Hp[0]==initial,"阵外遇敌优先停手迎战");
        test.MarchArray(war,seat,[approach,guard with{X=inside.X,Y=inside.Y,Cell=ward.Nodes[0]}]);
        int partial=ward.Hp[0];
        test.MarchArray(war,seat,[approach with{X=inside.X,Y=inside.Y,Cell=ward.Nodes[0]}]);
        check(partial<initial&&ward.Hp[0]<partial,"隔阵守军不干扰，内外两侧共用同一装置血量");
        var center=w.Sites[b.Site];
        check(w.ArrayWall(0,center.X-1200,center.Y,center.X+1200,center.Y,enemy),"外到外直飞不得穿阵");
        w.LayClaim(b,16,-1);check(b.SquareRadius==13,"战时禁止拓地");
        f.Hp[1]=f.Hp[2]=0;f.Hp[3]=15;w.ArrayMonth(b);
        check(w.ArrayReduction(b)==.1&&f.Yield==1.15&&f.Hp[3]==15&&f.Project==0,"残阵按存量减伤，战争禁修");
        w.Reindex();
        File.WriteAllBytes(Path.Combine(output,"array-war.wxs"),Storage.Encode(w));
        var restored=Round(w);
        check(restored.CourtById(b.Id)!.Formation!.Hp.SequenceEqual(f.Hp),"战时读档保留阶数与单座血量");
        w.Advance(16);restored.Advance(16);
        check(Storage.Hash(w)==Storage.Hash(restored),"封阵战中存读续推一致");
        check(w.Campaigns[0].Hold==0,"阵未破不能占点");
        w.EndWar(w.Campaigns[0]);w.ArrayMonth(b);
        check(f.Project==10&&f.Months==12&&f.Hp[3]>15,"战后残损修复，两角合并一年工期");
        w.ArrayMonth(b);
        check(w.DeclareWar(w.CourtById(3)!,b)&&w.ArrayActive(b),"第三宗宣战，残阵重新开启");
        w.ArrayMonth(b);check(f.Months==11,"再战冻结重建进度");
        w.EndWar(w.Campaigns[0]);for(int j=0;j<11;j++)w.ArrayMonth(b);
        check(f.Alive==4&&f.Project==0,"停战继续施工至四角齐备");
        var assault=LeagueTests.SetUp(rules);
        var home=assault.CourtById(1)!;var remote=assault.CourtById(2)!;
        int life=assault.I("arrayLife");
        remote.Formation=new(){Grade=1,MaxHp=life,Hp=[life,life,life,life]};
        check(assault.SiteArray(remote,remote.SquareRadius,remote.Formation),"实际行军装置落点");
        foreach(int id in remote.Roster)assault.Get(id)!.DuelReady=100*Year;
        assault.Config["warDuration"]=rules.Default["warDuration"];assault.Config["warMuster"]=rules.Default["warMuster"];
        check(assault.DeclareWar(home,remote),"无守军攻阵样本开战");
        var campaign=assault.Campaigns.Single();
        int steps=0,broken=0;
        while(assault.Campaigns.Count>0&&steps++<8*Year){
            assault.Advance(1);
            if(broken==0&&remote.Formation.Alive==0)broken=steps;
            if(remote.Formation.Alive>0&&assault.Campaigns.Any(c=>c.Hold>0))throw new Exception("越阵占点");
        }
        Console.WriteLine($"第 {broken} 刻破阵，第 {steps} 刻结束，控制 {campaign.Hold} 刻，余 {remote.Formation.Alive}，"+string.Join(" / ",home.Roster.Select(assault.Get).Select(p=>p!.Why)));
        check(remote.Formation.Alive==0&&assault.Campaigns.Count==0&&campaign.Hold>=assault.HoldRequired(campaign),"默认一阶血量与攻城时限下实走破阵、驻守成功");
    }
    static void CheckWardPathCache(Action<bool,string> check){
        const int width=128,height=64;
        var terrain=new Region{Width=width,Height=height,Cells=new byte[width*height]};
        Array.Fill(terrain.Cells,(byte)1,width*2,width*(height-3));
        int start=20+32*width,end=110+32*width;
        var search=new LandSearch();
        var ward=new LandWards(width,[new(64,32,30,false)]);
        check(terrain.Connected(start,end)&&search.Find(terrain,start,end,0,int.MaxValue,forbidden:ward)==null&&
            search.Find(terrain,start,end,17,int.MaxValue,forbidden:ward)==null,"阵墙隔断同一陆地，重复不可达路线仍被拒绝");
        var smaller=new LandWards(width,[new(64,32,26,false)]);
        check(search.Find(terrain,start,end,0,int.MaxValue,forbidden:smaller)!=null,"阵墙缩小后可从空出的格子绕行");
        Array.Fill(terrain.Cells,(byte)1,0,width*2);
        terrain.ResetLand();
        check(search.Find(terrain,start,end,0,int.MaxValue,forbidden:ward)!=null,"陆地连通变化后重新检查旧路线");
    }
}
