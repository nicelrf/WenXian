using WenXian.Sim;
using static WenXian.Sim.World;

internal static class ConstructionTests {
    public static void Run(Rules rules,Action<bool,string> check,int rounds){
        const int n=96,c=n*48+48;
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        for(int round=1;round<=rounds;round++){
            int seed=47510+round*913;
            World Make(int tier,int wage=60,int months=1,int stones=10000,int floor=2000){
                var map=Region.Generate(seed,0,n,n,pixels:Enumerable.Repeat((byte)1,n*n).ToArray());
                var w=new World(seed,0,rules,new(rules.Default){
                    ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["settle"]=0,
                    ["insight"]=0,["findWear"]=0,["courtShare"]=0,["courtAid"]=0,["risk"]=0,
                    ["elderPay"]=0,["directPay"]=0,["robePrice"]=99999,["buildWage"]=wage,["courtFloor"]=floor,
                    ["produceEffort"]=0,["medicineEffort"]=0
                },[map]);
                if(months>0)w.Config["buildMonths"]=months;
                Actor Person(int cell){
                    var p=w.SpawnAt(0,cell,new BirthPlan{Type=0,Goal=0,Roots=3});
                    w.PlanPath(p,Discipline.Body);w.Promote(p,true);
                    p.Until=Year*7;p.Stones=0;w.SetConsignment(p,false);return p;
                }
                var leader=Person(c);leader.Stones=1000;
                if(!w.FoundSect(leader))throw new Exception("found");
                var s=w.Leads(leader)!;s.Stones=stones;
                if(tier>0){
                    var elder=Person(c+1);
                    var room=s.Survey(w.Maps[0],Hall.Elder)??throw new Exception("elder plot");
                    s.Buildings.Add(room);w.Maps[0].OccupiedPlots.Add(room.Cell(w.Maps[0],s.Site));
                    w.ConstructionRevision++;
                    if(!w.Admit(s,elder,true))throw new Exception("elder admission");
                }
                if(tier>1&&!w.Admit(s,Person(c+2)))throw new Exception("admission");
                return w;
            }
            Sect Court(World w)=>w.Sects.Values.Single();
            void Wait(World w,Func<bool> ready,int limit=Year){
                for(int i=0;i<limit&&!ready();i++)w.Advance(1);
                if(!ready()){
                    var s=Court(w);throw new Exception($"round {round} t={w.Tick} wait={s.BuildWait} builder={s.SiteWork?.Builder} done={s.SiteWork?.Done} next={w.NextConstruction(s)} cash={s.Stones} "+string.Join(" | ",w.People.Select(p=>$"{p.Id} {p.Action()} {p.Why} {p.X},{p.Y}")));
                }
            }
            void Same(World w,string tag){
                var copy=Copy(w);
                check(Storage.Hash(w)==Storage.Hash(copy),tag+" roundtrip");
                copy.Advance(37);w.Advance(37);
                check(Storage.Hash(copy)==Storage.Hash(w),tag+" repeatable");
            }
            Console.WriteLine($"BEGIN construction {round:00} seed={seed}");
            for(int tier=0;tier<=2;tier++){
                int wage=round%2==0?60:73;
                var w=Make(tier,wage,0);var s=Court(w);
                int buildings=s.Buildings.Count;
                var p=w.Get(1+tier)!;int fee=tier==0?0:wage;
                w.Advance(Month);
                check(s.SiteWork?.Builder==p.Id&&p.Moving&&p.Act==Work.Construct,$"priority {tier} travels in person ({s.BuildWait})");
                var job=s.SiteWork!;
                check(job.Duration==Year&&w.I("buildMonths")==12&&w.I("caveBuildMonths")==1,
                    "default sect work lasts one year, private cave remains one month");
                var (dx,dy)=job.Plot.Anchor;var site=w.Sites[s.Site];
                var wall=new HouseBase(s.Appearance,job.Plot,site.X,site.Y);
                check(s.Stones==10000-100-fee&&s.Expense==100+fee&&s.Accounts.Last().Balance==s.Stones&&
                    w.CourtReserve(s)==0&&s.Buildings.Count==buildings&&!s.Has(Hall.Alchemy)&&!w.HouseClear(0,wall.X,wall.Y,wall.X,wall.Y),"materials and escrow charged once, uninhabitable footprint");
                var twin=Copy(w);check(Storage.Hash(twin)==Storage.Hash(w),"outbound save");
                Wait(w,()=>!p.Moving);
                check(p.BusyField&&job.Done==0&&p.Stones==0&&Math.Abs(p.X-site.X-dx)<62&&Math.Abs(p.Y-site.Y-dy)<42&&
                    w.IndoorAt(p)==null&&!w.Send(p,s.Site,true),"on site, no travel income, no double duty");
                var seen=new HashSet<int>();
                for(int tick=0;tick<job.Duration;tick++){
                    seen.Add(job.Stage);
                    if(tick==job.Duration/2){
                        twin.Advance(w.Tick-twin.Tick);
                        check(Storage.Hash(twin)==Storage.Hash(w),"travel and half-built continuation");
                        twin=Copy(w);check(Storage.Hash(twin)==Storage.Hash(w),"onsite save");
                    }
                    if(job.Stage!=tick/(2*Month)||s.Has(Hall.Alchemy)||job.Done!=tick||p.Stones!=(int)((long)tick*fee/job.Duration))throw new Exception("premature delivery or wrong wage");
                    w.Advance(1);
                }
                twin.Advance(w.Tick-twin.Tick);
                check(seen.Count==6&&s.SiteWork==null&&s.Has(Hall.Alchemy)&&s.Buildings.Count==buildings+1&&p.Stones==fee&&job.Paid==fee&&s.ConstructionPaid==fee&&s.LabourPaid==0&&
                    s.Stones==10000-100-fee&&job.Builder==0&&!p.BusyField&&Storage.Hash(w)==Storage.Hash(twin),"six stages of two months each, exact pay, single handover and deterministic completion");
            }
            {
                var w=Make(2,61,1,160,0);var s=Court(w);w.Advance(Month);
                check(s.SiteWork==null&&s.Stones==160&&s.Expense==0,"short by one: no start or charge");
                s.Stones++;w.Advance(Month);
                Wait(w,()=>s.SiteWork?.Done>=17);var job=s.SiteWork!;
                var p=w.Get(job.Builder)!;int earned=job.Paid;
                check(earned==p.Stones&&earned==20,"partial earnings");
                w.Die(p,"施工换人测试");
                check(job.Builder==0&&job.Done==17&&s.Stones-s.Income+s.Expense==161,"death releases remaining balance and preserves progress");
                var before=Copy(w);Wait(w,()=>s.Has(Hall.Alchemy));before.Advance(w.Tick-before.Tick);
                check(job.Paid==61&&s.ConstructionPaid==61&&w.Get(2)!.Stones==61-earned&&Storage.Hash(before)==Storage.Hash(w),
                    $"elder finishes without duplicate payment ({job.Paid} paid, {s.ConstructionPaid} total, {w.Get(2)!.Stones} in purse, {earned} to first builder)");
            }
            {
                var w=Make(2,60,1,100);var s=Court(w);var leader=w.Get(1)!;
                var store=s.Buildings.Single(b=>b.Kind==Hall.Store);
                s.Buildings.Remove(store);w.Maps[0].OccupiedPlots.Remove(store.Cell(w.Maps[0],s.Site));w.ConstructionRevision++;
                leader.Stones=60;
                Wait(w,()=>s.SiteWork?.Done>=20,Year*2);
                var job=s.SiteWork!;var builder=w.Get(job.Builder)!;
                check(s.Stones==0&&leader.Stones==0&&s.Expense==100&&job.Advance==60&&
                    builder.Stones==24&&s.ConstructionPaid==24,"chief advance is distinct from treasury and actual pay");
                var land=(byte[])w.Maps[0].Cells.Clone();land[job.Plot.Cell(w.Maps[0],s.Site)]=0;
                w.Reshape(0,land);
                check(s.SiteWork==null&&leader.Stones==36&&s.Stones==0&&builder.Stones==24&&
                    s.ConstructionPaid==24&&Storage.Hash(w)==Storage.Hash(Copy(w)),"unused personal advance returns to the sponsor");
            }
            {
                var w=Make(2);var s=Court(w);Wait(w,()=>s.SiteWork?.Done>=22);
                var job=s.SiteWork!;int k=job.Plot.Cell(w.Maps[0],s.Site);
                var worker=w.Get(job.Builder)!;var foot=w.MotionAt(worker);
                bool submerged=w.Maps[0].CellAt(foot.X,foot.Y)==k;
                var land=(byte[])w.Maps[0].Cells.Clone();land[k]=0;w.Reshape(0,land);
                check(s.SiteWork==null&&!w.Maps[0].OccupiedPlots.Contains(k)&&job.Builder==0&&worker.Act!=Work.Construct&&
                    (submerged?worker.Water!=null:!worker.BusyField)&&worker.Stones==job.Paid&&s.Stones==9900-job.Paid,
                    "flood cancels, only earned wages kept, unused wage returned");
                Same(w,"flood");
            }
            {
                var w=Make(1);var s=Court(w);var worker=w.Get(2)!;
                Wait(w,()=>s.SiteWork?.Done>=20);var job=s.SiteWork!;
                check(w.Designate(s,worker.Id),"designate working elder");
                w.Die(w.Get(1)!,"施工继位测试");
                check(s.Leader==worker.Id&&job.Builder==0&&job.Done==20&&job.Paid==24&&s.Stones==9876&&
                    !worker.BusyField&&w.CourtReserve(s)==0,"promotion ends contract and returns unearned pay immediately");
                var twin=Copy(w);Wait(w,()=>s.Has(Hall.Alchemy));twin.Advance(w.Tick-twin.Tick);
                check(s.Stones==9876&&job.Paid==24&&Storage.Hash(twin)==Storage.Hash(w),"new chief finishes without extra wages or material charge");
            }
            {
                var w=Make(2);var s=Court(w);
                // Place everyone in their quarters so passage traffic cannot interrupt the rest.
                foreach(var a in w.People){
                    a.Act=Work.Calm;a.Site=a.Home;
                    var home=w.Sites[a.Home];a.X=a.FromX=a.ToX=home.X;a.Y=a.FromY=a.ToY=home.Y;
                }
                w.Advance(Month*2);
                check(s.SiteWork==null&&s.BuildWait=="等待门人得闲"&&s.Stones==10000,"no idle member, no bill or automatic construction");
                w.Get(3)!.Act=Work.Rest;Wait(w,()=>s.SiteWork?.Done>=4);
                var job=s.SiteWork!;var p=w.Get(3)!;
                w.Config["buildWage"]=999;w.Config["buildMonths"]=9;w.Config["expandCost"]=900;
                var bad=Copy(w);Court(bad).SiteWork!.Paid++;
                bool rejected=false;try{Copy(bad);}catch(InvalidDataException){rejected=true;}
                check(rejected,"reject overpaid worksite");
                bad=Copy(w);Court(bad).SiteWork=null;
                rejected=false;try{Copy(bad);}catch(InvalidDataException){rejected=true;}
                check(rejected,"reject orphaned stationary builder");
                Wait(w,()=>s.Has(Hall.Alchemy));
                check(p.Stones==60&&job.Paid==60&&s.Stones==9840&&job.Duration==Month,"cost and duration locked at start");
            }
            {
                var w=Make(0);var s=Court(w);
                var t=Copy(w);Wait(w,()=>s.Has(Hall.Library),Year*3);w.Advance(2*Year);t.Advance(w.Tick);
                check(s.Buildings.Count==6&&s.Count(Hall.Dorm)==1&&s.Count(Hall.Elder)==0&&s.SquareRadius==10&&
                    w.NextConstruction(s)==null&&s.Stones==10000+s.Income-s.Expense&&
                    s.Accounts.Where(e=>e.Reason.StartsWith("营建")).Sum(e=>e.Change)==-300&&
                    !s.Accounts.Any(e=>e.Reason.Contains("工钱"))&&Storage.Hash(t)==Storage.Hash(w),"rich solo court builds three facilities and keeps its original dorm and land");
            }
            {
                var w=Make(0,stones:2099);var s=Court(w);
                var chief=w.Get(s.Leader)!;chief.Stones=10000;
                w.Advance(Month);
                check(w.NextConstruction(s)==null&&w.CourtReserve(s)==0&&s.SiteWork==null&&s.Stones==2099&&chief.Stones==10000,
                    "a private fortune and cash just above the operating floor do not fund an optional facility");
                s.Stones++;
                Wait(w,()=>s.Has(Hall.Alchemy));
                check(s.Stones==2000&&w.NextConstruction(s)==null&&s.Count(Hall.Dorm)==1,
                    "a facility starts at the public surplus threshold and leaves the operating floor intact");
            }
            Console.WriteLine($"PASS   ROUND {round:00} seed={seed}");
        }
    }
}
