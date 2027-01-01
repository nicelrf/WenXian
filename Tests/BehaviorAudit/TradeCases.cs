using static WenXian.Sim.Medicine;

namespace WenXian.Sim;
public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        void TradeCases(){
            RunCase("11","缺钱的炼器计划是否排挤备齐的药方",()=>{
                bool Try(bool project,bool reserve){
                    const int k=128*62+60;
                    int seed=Enumerable.Range(714,100).First(s=>IdentityRoll(s,1,76531)%100<40);
                    var w=Field(seed);
                    var p=Person(w,k,2);
                    w.SetVocation(p,Vocation.Forge);
                    p.Shop.Forge.Skill=80;p.Shop.Known|=1UL<<(int)Design.TideDrum;
                    if(project)p.Shop.Project=Design.TideDrum;
                    p.Stones=0;p.Stress=55;
                    foreach(var x in Medicine.Recipes[4].Inputs)w.MakeDrug(p,x.Kind,0,k,x.Count);
                    if(reserve)p.SavedRecipe=5;
                    int plan=w.DesiredRecipe(p);
                    Require(plan==4&&w.HasIngredients(p,plan)&&!w.NeedsRestoring(p),"未形成清心丹原料齐备且不急救的对照");
                    bool acted=w.ConsiderHerbs(p);
                    Record(new{seed,project,reserve,plan,acted,started=p.Furnace?.Formula,p.Stones,p.Stress,p.NextHerbs,p.Why});
                    return p.Furnace?.Formula==4;
                }
                Require(Try(false,false)&&Try(true,true),"普通开炉或显式留方对照未命中");
                Inspect(!Try(true,false),"炼器出不起费用，仍能挡掉已备齐的清心丹并消耗三个月冷却。显式留方可避开。","无力推进炼器时仍评估清心丹。");
            });
            RunCase("12","整段打坐用来做工，是否留下打坐习惯",()=>{
                (int sitting,double xp) MonthAtBench(bool job){
                    var w=Field(418,tweaks:new(){["learnTrade"]=100,["craftMonths"]=1,["craftBase"]=100,["craftTurns"]=2,["forgeWear"]=0,["findWear"]=0,["copyTurns"]=0});
                    var p=w.SpawnOnLand();
                    if(job)p.Bag.Drawings[(int)Design.Spring]=1;
                    w.Set(p,Work.Meditate,Month,"静坐修炼");
                    w.Advance(Month);
                    Record(new{job,p.Shop.LastWork,p.Shop.MissedPractice,p.Mind.Sitting,p.Xp,p.Why,p.Mind.Previous});
                    Require(job?p.Shop.LastWork==Month&&p.Shop.MissedPractice==1&&p.Xp==0:p.Xp>0,"未形成百工替代打坐的对照");
                    return(p.Mind.Sitting,p.Xp);
                }
                var actual=MonthAtBench(false);var bench=MonthAtBench(true);
                Require(actual.sitting>0,"正常打坐没有结算");
                Test(bench.sitting>0,"实际做工一整月且修为无增长，仍增加连续打坐计数，影响下一次出游与静修权重。","未实际打坐的月份不计入连续打坐。");
            });
            RunCase("13","同一笔开府积蓄在交易行与宝阁备料间的保护",()=>{
                bool Buy(int purse){
                    var w=Field(tweaks:new(){["settle"]=100});
                    var p=Person(w,128*64+64,1);w.SetVocation(p,Vocation.Forge);
                    p.Stones=purse;p.Bag.Ore=0;
                    int saving=w.HousingBill(p),spend=w.Appraise(p).FundsForGoods();
                    bool purchased=w.Restock(p,true,2,0);
                    Record(new{purse,saving,spend,purchased,p.Stones,p.Bag.Ore});
                    Require(saving==100&&purchased&&p.Bag.Ore==2,"开府或备料对照未命中");
                    return spend==0&&p.Stones<saving;
                }
                Require(!Buy(150),"富余资金对照失败");
                Inspect(Buy(100),"开府刚好够 100 枚，普通采购预算为零，百工宝阁补铁仍会支出。需要核对生计周转是否优先于开府。","同一笔开府预算未被额外动用。");
            });
        }
    }
}
