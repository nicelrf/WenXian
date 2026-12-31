namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckFounding(Rules rules,Action<bool,string> check){
        const int w=257,k=w*120+50;
        Region Plain(int id)=>Region.Generate(450,id,w,w,pixels:Enumerable.Repeat((byte)1,w*w).ToArray());
        World New()=>new(534,0,rules,new(rules.Default){["sectChance"]=100,["visitors"]=0,["settle"]=0},[Plain(0),Plain(1)]);
        Actor Candidate(World world,int cell,int goal=3){
            var a=world.SpawnAt(0,cell,new BirthPlan{Goal=goal,Type=0,Roots=1,
                NatureIds=[Array.FindIndex(Natures,n=>n.Name=="淡泊")]});
            world.Promote(a,true);a.Stones=1000;
            return a;
        }
        var world=New();
        var quiet=Candidate(world,k+80,0);
        check(!world.ConsiderFounding(quiet)&&quiet.Stones==1000&&world.Funds.Count==0,"有钱但无开宗动机，不立宗也不筹款");
        var teacher=Candidate(world,k);
        check(world.ConsiderFounding(teacher)&&world.Funds is [{PublicCall:true}]&&teacher.Reserved==0&&teacher.Stones==1000,"富裕发起人仍公开办会");
        var first=world.Funds.Single();
        check(world.PackAssembly(first,teacher)&&world.CompleteFund(first)&&world.Sects.Count==1&&teacher.Stones==0,"首宗收摊补款，本人到场才开宗");
        check(!world.FoundingRoom(0,k+63)&&world.FoundingRoom(0,k+64)&&world.FoundingRoom(1,k),"同界六十三格拒绝，六十四格允许，异界互不占位");
        check(!world.FoundingRoom(0,k+45+45*w)&&world.FoundingRoom(0,k+46+46*w),"按欧氏距离判断斜角");
        var next=Candidate(world,k+40);
        for(int i=0;i<82;i++)world.SpawnAt(1,k+i);
        check(!world.NeedsCourt(0)&&!world.ConsiderFounding(next),"异界人口不替本界提供门人");
        for(int i=0;i<90;i++)world.SpawnAt(0,k+20*w+i);
        check(world.NeedsCourt(0)&&!world.ConsiderFounding(next),"需求变化不会让同一修士年内重复判定");
        var copy=Storage.Decode(Storage.Encode(world),rules);
        check(!copy.ConsiderFounding(copy.Get(next.Id)!),"读档不重掷年度开宗机会");
        var pioneer=Candidate(world,k+41);
        int far=k+140;
        world.Remember(pioneer,new(0,far,1,world.Tick));
        check(world.ChooseCourtSite(pioneer)==world.Locate(0,far),"已探明的安全远址优先于近邻");
        check(world.ConsiderFounding(pioneer)&&world.Funds is [{Autonomous:true,Short:1000}]&&
            world.Sects.Count==1&&pioneer.Reserved==0&&pioneer.Stones==1000,"远址先办会，不隔空建宗");
        var fund=world.Funds.Single();
        check(!world.FoundingRoom(0,far+63)&&world.FoundingRoom(0,far+64)&&!world.NeedsCourt(0),"筹建中的山门占用间距与本界需求");
        check(!world.CompleteFund(fund),"本人未到不得动工");
        var snapshot=Storage.Decode(Storage.Encode(world),rules);
        check(snapshot.Funds.Single().Autonomous&&snapshot.Funds.Single().Site==fund.Site,"筹建选址与资金跨存读保留");
        var test=New();var chief=Candidate(test,k);test.FoundSect(chief);
        var sect=test.Leads(chief)!;var m=test.Maps[0];
        var road=sect.Trail.First(cell=>!m.OccupiedPlots.Contains(cell));
        check(!SalePlot(sect,m,road)&&SalePlot(sect,m,k+10),"可转让普通地块，不能把本宗通路当空地售出");
        check(test.CourtReach(sect)==11,"一人宗门仅支持初始领地外再扩一格");
        var cluster=New();var a1=Candidate(cluster,k);cluster.FoundSect(a1);
        var court=cluster.Leads(a1)!;
        for(int i=0;i<30;i++)court.Roster.Add(100+i);
        check(cluster.CourtReach(court)==40,"远离邻宗时仍有拓土上限");
        var future=Candidate(cluster,k+64);
        var proposal=cluster.StartFund(future)!;
        check(proposal!=null&&cluster.CourtReach(court)==30,"距筹建点六十四格，双方各留两格");
        cluster.Withdraw(proposal!,future);
        cluster.FoundSect(future);
        var second=cluster.Leads(future)!;
        for(int i=0;i<30;i++)second.Roster.Add(200+i);
        cluster.LayClaim(court,cluster.CourtReach(court),-1);
        cluster.LayClaim(second,cluster.CourtReach(second),-1);
        check(cluster.CourtReach(second)==30&&court.Claims.Count+second.Claims.Count==0&&
            !court.Land.Overlaps(second.Land)&&!court.Land.Contains(k+32)&&!second.Land.Contains(k+32),"邻宗共同拓土仍保留空隙");
        sect.Claims.Add(k+11);test.LayClaim(sect,11,-1);
        check(sect.Land.Contains(k+11)&&!sect.Claims.Contains(k+11),"取得无主地后撤回自己的旧争地");
        sect.Land.Clear();
        foreach(var b in sect.Buildings)sect.Land.Add(b.Cell(m,sect.Site));
        test.RebuildPaths(0);sect.Stones=500;
        check(sect.Broken&&!test.RepairRoad(sect)&&sect.Stones==500,"孤立房舍无法修路时不扣钱");
        foreach(int width in new[]{48,63,64,65,97,128,257,1000}){
            var rng=new Random(width);var region=new Region{Width=width,Height=61,Cells=new byte[width*61]};
            var set=new Parcels();var expected=new SortedSet<int>();
            for(int i=0;i<region.Cells.Length*2;i++){
                int cell=rng.Next(region.Cells.Length);
                if(i%3==2){set.Remove(cell);expected.Remove(cell);}else{set.Add(cell);expected.Add(cell);}
            }
            int anchor=width*24+7;
            var edges=new Dictionary<int,int>();
            set.Boundary(region,(cell,mask)=>edges.Add(cell,mask));
            check(set.SequenceEqual(expected)&&set.Min==expected.Min&&set.Max==expected.Max&&
                set.FarthestSquared(region,anchor)==expected.Max(c=>region.DistanceSquared(c,anchor))&&
                expected.All(c=>edges.GetValueOrDefault(c)==Enumerable.Range(0,4).Sum(d=>expected.Contains(region.Adjacent(c,d))?0:1<<d)),
                $"宽 {width} 的边界和最远距离与逐格计算一致");
            var before=set.Revision;set.Remove(set.Min);set.Add(expected.Min);
            check(before!=set.Revision&&set.SequenceEqual(expected),"等量交换会刷新边界");
        }
    }
}
