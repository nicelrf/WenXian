using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        void Diagnoses(){
            RunCase("D03","宗门公库转账、预留款和账簿",()=>{
                const int side=96,site=48*side+48;
                var w=new World(418,0,rules,new(rules.Default){
                    ["visitors"]=0,["sectChance"]=0,["settle"]=0,["shopChance"]=0,["artisanRate"]=0,["risk"]=0,
                    ["courtAid"]=0,["insight"]=0,["findWear"]=0,["annual"]=5,["splitYears"]=1,
                    ["declineYears"]=1,["buildMonths"]=1
                },[Grass(315,0,side)]);
                Actor Born(int cell){
                    var a=w.SpawnAt(0,cell,new BirthPlan{Type=0,Goal=0});
                    w.Promote(a,true);a.Stones=0;a.Until=Year*5;w.SetConsignment(a,false);return a;
                }
                var head=Born(site);head.Stones=1000;
                Require(w.FoundSect(head),"没有宗门");
                var s=w.Sects[head.Site];
                var worker=Born(site+1);var away=Born(site+1);
                Require(w.Admit(s,worker)&&w.Admit(s,away),"缺少当值和离宗成员");
                w.Apply(rules,new(w.Config){["buildMonths"]=120,["courtShare"]=100,["courtAid"]=10,["courtFloor"]=0});
                Require(w.Send(away,w.Locate(0,site+25),true),"门人未出发");
                w.Advance(away.Until-w.Tick);away.Until=Year*5;
                var plot=s.Survey(w.Maps[0],Hall.Alchemy)!;
                var lot=new HouseBase(s.Appearance,plot,w.Sites[s.Site].X,w.Sites[s.Site].Y);
                var guest=Born(plot.Cell(w.Maps[0],s.Site));guest.X=lot.X;guest.Y=lot.Y;
                int wage=w.I("buildWage"),amount=310+wage;
                head.Stones=320+wage;
                void State(string step)=>Record(new{step,w.Seed,w.Tick,s.Stones,s.Income,s.Expense,
                    headCash=head.Stones,workerCash=worker.Stones,entries=s.Accounts.ToArray(),expected=100+wage,
                    reserve=w.CourtReserve(s),spendable=w.Spendable(s),required=w.RequiredConstruction(s)?.ToString(),
                    timber=TimberDiscount(s,w.I("expandCost")),building=s.SiteWork?.Remaining});
                State("before");
                long cash=s.Stones,income=s.Income,expense=s.Expense;int lines=s.Accounts.Count;
                bool deposit=w.MoveMaterial(s,head,5,true,amount);
                State("deposit");
                bool withdraw=w.MoveMaterial(s,worker,5,false,311);
                State("withdraw");
                Require(deposit,"没有成功入库");
                bool corrupt=s.Stones!=cash+amount-(withdraw?311:0)||s.Income!=income+amount||
                    s.Expense!=expense+(withdraw?311:0)||s.Accounts.Count!=lines+(withdraw?2:1);
                long target=100+wage,reserved=w.CourtReserve(s);
                bool mandatory=w.RequiredConstruction(s)!=null;
                for(int i=0;i<20&&s.Vacancy(Hall.Dorm)!=null;i++)
                    if(!w.Admit(s,Born(site+1)))break;
                State("full-dorm");
                if(corrupt){Conclude(Error,"实际入库、支出与公库收入或账项不符。");return;}
                Require(!withdraw&&s.Expense==0&&s.Accounts.Count==1&&w.RequiredConstruction(s)==Hall.Dorm&&
                    w.CourtReserve(s)==target,"未复现拒付或未能建立必需营建的对照");
                Test(!mandatory&&reserved!=0,"没有必建需求时出现了额外的预留。",$"入库与拒付守恒。原预期预留 {target}，当时无必建需求，实际 {reserved}。住满触发必建宿舍后预留 {w.CourtReserve(s)}。");
            });
            RunCase("D01","好感为九十但没有见过，算不算友人",()=>{
                int seed=Enumerable.Range(1,100).First(n=>!Female(n,1)&&Female(n,2));
                bool Rob(bool met){
                    var w=new World(seed,0,rules,new(rules.Default){
                        ["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["sparRate"]=0,["plunder"]=100,["risk"]=0
                    },[Grass(seed,0,64)]);
                    var a=w.SpawnAt(0,32*64+32);var b=w.SpawnAt(0,32*64+32);w.Advance(1);
                    b.Stones=300;a.NatureIds=[HeartId("善良")];
                    Require(!w.SeekPlunder(a),"善良对照发起劫掠");
                    a.NatureIds=[HeartId("残暴")];
                    if(met)a.PreviouslyMet(b);
                    w.Link(a,b).Like=90;
                    bool knows=a.KnowsPerson(b.Id),friendly=w.Friendly(a,b),protect=w.ProtectedFrom(a,b);
                    var rob=w.SeekPlunder(a);
                    Record(new{seed,met,knows,friendly,protect,rob});
                    Require(knows==met,"相识标记不符");
                    return rob;
                }
                var unknown=Rob(false);var known=Rob(true);
                Require(unknown,"未复现 LifeTen 的单向好感前提，需复查该断言版本");
                Test(known,"已相识且发起方好感九十，仍主动劫掠。","只赋好感且无交谈记录可被劫。补入相识记录后阻止劫掠。");
            });
            RunCase("D02","清醒后低压月数与前面一年的经历",()=>{
                var w=new World(710,0,rules,new(rules.Default){["risk"]=0,["insight"]=0,["take"]=100},[Grass(710,0,128)]);
                var p=w.SpawnOnLand();w.SeedHistoricalArt(p);
                var art=w.Laws[0];art.Down=0;art.Up=1;art.Cost=100;p.Values[0]=100;
                w.Apply(rules,new(w.Config){["calm"]=30,["strain"]=10,["releaseMonths"]=4});
                p.Stress=99.9;w.Attune(p,Calm,2);w.Advance(Month);
                Require(p.Devil&&w.SetActive(p,0,false),"没有入魔或功法未停用");
                for(int i=0;i<30&&p.Devil;i++)w.Advance(Month);
                Require(!p.Devil&&p.DarkPath,"未清醒");
                void State(string phase)=>Record(new{w.Seed,w.Tick,phase,p.Stress,p.SteadyMonths,p.DarkPath,p.Devil,
                    work=p.Act.ToString(),pressure=w.Pressure(p),rate=w.StressRate(p),threshold=w.C("releaseStress")});
                State("lucid");w.Advance(Year);State("year");
                Require(p.DarkPath&&!p.Devil,"未复现 Lineage 的清醒一年状态");
                int before=p.SteadyMonths;
                var log=w.watching=new BehaviorLog(focus:p.Id){Capture=true};
                p.Stress=19;w.Advance(Month);State("one");w.Advance(Month);State("two");
                int counted=p.SteadyMonths;
                Record(log.Timeline);
                Require(log.Timeline.Count(r=>r.GetProperty("kind").GetString()=="month")==2,"未保留两个月的实际结算分支");
                // Force a full high-pressure month, then two low months, independent of earlier recovery.
                var copy=Storage.Decode(Storage.Encode(w),rules);
                var other=copy.Get(p.Id)!;
                other.Stress=35;copy.Advance(Month);
                Require(other.DarkPath&&!other.Devil&&other.SteadyMonths==0,"无法建立清零对照");
                other.Stress=19;copy.Advance(2*Month);
                Record(new{before,counted,resetCounted=other.SteadyMonths,other.DarkPath,other.Stress});
                Require(other.SteadyMonths==2,"未建立连续两次普通结算的有效对照");
                Inspect(counted!=before+2,$"清醒后原有 {before} 月，低压两个月后为 {counted} 月。另起两次普通月结正常，核对被跳过的月份。","两次月结均累计低压月数。");
            });
        }
    }
}
