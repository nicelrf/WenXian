namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        void ResponsibilityCases(){
            const int n=128,k=64*n+64;
            RunCase("P09","带幼儿的监护人会回避哪些危险",()=>{
                bool Risk(bool child){
                    var w=Field(418,mountain:true,tweaks:new(){["plunder"]=100});
                    var a=w.SpawnAt(0,k,new BirthPlan{Woman=false,NatureIds=[HeartId("贪婪")]});
                    var b=w.SpawnAt(0,k,new BirthPlan{Woman=true});
                    var mark=Person(w,k);
                    w.Promote(a,true);w.Promote(a,true);a.Until=b.Until=Year*3;
                    a.Stones=500;mark.Stones=600;a.Bag.AddPaper(Design.Fire,0,2,16);w.RefreshOffers(a);
                    Meet(w,a,b);Require(w.EditTie(a,b,DivineTie.Pair)=="","未成道侣");
                    var ward=child?w.NewChild(a,b):null;
                    w.PlaceAt(b,w.Locate(0,k-12));
                    w.Advance(1);w.Groups();
                    bool canLeave=w.FreeForWilds(a);
                    Require((ward==null||ward.Guardian==a.Id&&ward.Site==a.Site)&&canLeave!=child,"未建立带幼儿禁止远征的对照");
                    bool attacked=w.SeekPlunder(a);
                    Record(new{w.Seed,child,canLeave,attacked,a.Id,ward=ward?.Id,guard=ward?.Guardian,foe=mark.Id,
                        markInBattle=mark.Encounter!=null,a.Site,childSite=ward?.Site});
                    if(attacked)Require(mark.Encounter!=null&&mark.Encounter==a.Encounter,"未劫掠预定目标");
                    return attacked;
                }
                Require(Risk(false),"无监护负担时未触发劫掠");
                Inspect(Risk(true),"带幼儿时不能主动进十万大山，却仍可发起本地劫掠。此处提高了劫掠触发率，亲职与冒险动机需要权衡。","带幼儿时未发起本次劫掠。");
            });
            RunCase("P10","维修和自留款、手动择装的冲突",()=>{
                int Repair(bool reserve,bool manual){
                    var w=Field();
                    var a=Person(w,k,1);a.Stones=50000;
                    Require(w.AcquireWear(a,Armory.Get(1,BodySlot.Robe,Affinity.Attack,9),false),"未拿到上身护具");
                    var piece=a.Wearing(BodySlot.Robe);
                    Require(piece!=null,"护具没有穿在身上");
                    piece.Wear=piece.Capacity-2;
                    int price=w.QuoteCare(a,piece,CareAction.Repair).Stones;
                    Require(price>1&&a.Stones>=price,"维修报价无效");
                    if(reserve)a.Reserved=a.Stones-price+1;
                    a.ManualWear=manual;
                    int cash=a.Stones,allowed=w.Appraise(a).FundsForCare();
                    w.ConsiderCare(a);
                    Record(new{w.Seed,a.Id,price,reserve,manual,allowed,cash,a.Stones,piece.Wear,piece.Durability});
                    if(!reserve&&!manual)Require(cash-a.Stones==price&&piece.Wear==0,"足额时没有先修复破损装备");
                    return cash-a.Stones;
                }
                Repair(false,false);
                int held=Repair(true,false),manual=Repair(false,true);
                Test(held!=0||manual!=0,"自动整备动用了预留资金或替手动择装者消费。","有余钱先修护具，可动资金差一枚或改为手动都不自动扣款。");
            });
            RunCase("P11","礼使途中开战，能否撤回礼金",()=>{
                var w=Field(43025);
                var sender=Found(w,k-32);
                var recipient=Found(w,k+32);
                var leader=w.Get(sender.Leader)!;leader.Stones=11500;
                Require(w.MoveMaterial(sender,leader,5,true,6500),"礼金未入公库");
                foreach(int delta in new[]{-5,6,n*6})Require(w.Admit(sender,Person(w,k-32+delta,1)),"使者未入宗");
                w.Reindex();
                long before=sender.Stones,other=recipient.Stones;
                string block=w.SendSectGift(sender,recipient,0);
                var gift=sender.Gift;
                Require(block==""&&gift!=null&&w.AnswerSectGift(recipient,sender,1),"未派出携礼使者 "+block);
                var envoy=w.Get(gift.Envoy)!;
                w.Advance(1);long sent=sender.Stones;
                Require(envoy.Moving&&sender.Gift==gift with{Answer=1}&&before-sent==gift.Amount,"递送或预扣未发生");
                Require(w.DeclareWar(sender,recipient),"开战未触发 "+w.WarBlock(sender,recipient));
                bool clear=sender.Gift==null&&envoy.GiftFrom==null;
                long after=sender.Stones;
                Record(new{w.Seed,envoy.Id,gift.Amount,before,sent,after,clear,other,recipient.Stones,envoy.Moving,envoy.Why});
                Test(!clear||after!=before||recipient.Stones!=other,"开战后旧礼单或礼金仍未结清。","途中开战后撤销礼单并原额退库。继续走到落脚处不代表仍在送礼。");
            });
            RunCase("P15","宗主身故时，实力和明确指定如何影响继任",()=>{
                int Succeed(bool nominate){
                    var w=Field();
                    var s=Found(w,k,2);
                    var head=w.Get(s.Leader)!;
                    var first=Person(w,k,1);var second=Person(w,k,2);
                    first.Goal=second.Goal=0;
                    Require(w.Admit(s,first)&&w.Admit(s,second),"继任候选未入宗");
                    var options=w.Heirs(s);
                    Require(options.Count==2&&options.All(t=>t.Willing)&&options[0].Person==second.Id,"未形成两名有意愿的强弱候选");
                    if(nominate)w.Designate(s,first.Id);
                    int designated=s.Heir;
                    w.Die(head,"寿元已尽");
                    Record(new{w.Seed,first=first.Id,second=second.Id,nominate,options,designated,s.Leader,s.Heir});
                    Require(s.Leader==first.Id||s.Leader==second.Id,"宗主身故后未完成继任");
                    return s.Leader==first.Id?1:2;
                }
                int open=Succeed(false),named=Succeed(true);
                Inspect(open!=2||named!=1,"候选实力或生前指定没有在本次继任生效。","无指定时高分的结丹接任，有明确指定时筑基接任。个人实力和宗门承诺都有作用。");
            });
            SurveyCases();
            RunCase("P12","有能力夺矿的门人，自主选矿能看到几种方案",()=>{
                bool Pick(bool forced){
                    var w=Field(maps:[Grass(714,0,n,(k-5,0),(k+5,3))]);
                    var court=Found(w,k-37,2);var enemy=Found(w,k+37,1);
                    var a=Person(w,k-37,2);
                    Require(w.Admit(court,a),"结丹未入宗");
                    w.PlaceAt(a,w.Locate(0,k));a.Stones=0;
                    var low=w.Mines.Values.Single(m=>m.Grade==0);
                    var high=w.Mines.Values.Single(m=>m.Grade==3);
                    var chief=w.Get(court.Leader)!;var guard=w.Get(enemy.Leader)!;
                    if(!forced){
                        chief.Stones=11500;
                        Require(w.MoveMaterial(court,chief,5,true,6500),"未能解除强制服役");
                    }
                    w.PlaceAt(chief,low.Mouth);w.PlaceAt(guard,high.Mouth);
                    Require(w.RaiseFlag(chief,low)&&w.RaiseFlag(guard,high),"两矿未实际立旗");
                    high.Guards.Add(guard.Id);high.WatchUntil[guard.Id]=Year;
                    Know(w,a,low,high);
                    var choice=ChooseMine(w,a);
                    var option=choice.Options.Single(t=>t.News.Site==high.Site);
                    double attacker=w.Might(a),defender=w.Might(guard);
                    Record(new{w.Seed,forced,treasury=court.Stones,choice,attacker,defender,low=low.Site,high=high.Site,high.Quote,chief=court.Leader,
                        displacement=w.Distance(a.Site,high.Mouth),local=w.Distance(a.Site,low.Mouth),a.Seize});
                    Require(choice.Forced==forced&&attacker*.7>defender&&choice.Options.Length==2&&w.Distance(a.Site,high.Mouth)==w.Distance(a.Site,low.Mouth)&&
                        choice.Selected.HasValue&&a.Moving,"未形成同时已知、同距、优势明显的两座矿");
                    return option.Step=="consider"&&choice.Selected==low.Site&&!a.Seize;
                }
                bool voluntary=Pick(false),required=Pick(true);
                Inspect(voluntary&&required,
                    "同距自家次品与别宗极品同时已知。结丹弟子按矿权先排除只有一名筑基守卫的极品，只能另等宗门共同开采或争夺的决定。",
                    "本次没有在比较前排除别宗极品矿。");
            });
        }
    }
}
