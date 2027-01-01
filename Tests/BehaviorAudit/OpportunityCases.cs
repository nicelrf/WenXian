using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        void OpportunityCases(){
            const int size=128,k=64*size+64;
            RunCase("P04","结丹劫一枚灵石与一袋灵石",()=>{
                bool Rob(int cash,int rank=0,bool friend=false){
                    var w=Field(418,tweaks:new(){["plunder"]=100});
                    var a=w.SpawnAt(0,k,new BirthPlan{NatureIds=[HeartId("贪婪")]});
                    w.Promote(a,true);w.Promote(a,true);
                    var b=Person(w,k,rank);
                    a.Until=b.Until=Year*3;a.Stones=10000;b.Stones=cash;
                    a.Bag.AddPaper(Design.Fire,0,2,16);w.RefreshOffers(a);
                    if(friend)Meet(w,a,b,90);
                    w.Advance(1);w.Groups();
                    Require(Free(a)&&Free(b)&&w.Armed(a)&&b.Available==cash&&!b.Bag.Gear.Exists(g=>!g.Equipped),"受害人另有财物或未形成相遇");
                    bool protectedTarget=w.ProtectedFrom(a,b);
                    bool attacked=w.SeekPlunder(a);
                    Record(new{w.Seed,a.Id,a.Rank,a.Stones,victim=b.Id,targetRank=rank,cash,friend,protectedTarget,attacked,
                        wealthFight=a.Encounter is {Motive:DuelMotive.Wealth,Guided:false}});
                    return attacked;
                }
                bool empty=Rob(0),poor=Rob(1),rich=Rob(30000),strong=Rob(30000,3),friend=Rob(30000,0,true);
                Require(!empty&&rich&&!strong&&!friend,"贫富、强弱或已结识好友保护对照不成立");
                Inspect(poor,"触发率拉满后，已有一万灵石的结丹仍会为一枚灵石劫炼气。只说明候选门槛，不能据此推算平常出手率。","微薄财物没有触发出手。");
            });
            RunCase("P05","同一位宗主面对强敌与弱敌的战和态度",()=>{
                var w=Field();
                var court=Found(w,k-29,2);var rival=Found(w,k+27,1);
                var chief=w.Get(court.Leader)!;var defender=w.Get(rival.Leader)!;
                (double war,double peace) OpinionAt(){
                    var war=w.Opinion(court,chief,rival,Policy.War);var peace=w.Opinion(court,chief,rival,Policy.Peace);
                    Record(new{w.Seed,chief.Id,defender.Rank,self=w.SectPower(court),other=w.SectPower(rival),war,peace});
                    return(war,peace);
                }
                var weak=OpinionAt();
                w.Promote(defender,true);w.Promote(defender,true);
                var strong=OpinionAt();
                Require(w.SectPower(rival)>w.SectPower(court),"未改变强弱关系");
                Inspect(weak.war<=strong.war||weak.peace>=strong.peace,"实力逆转，战和倾向未相应调整。","对手从筑基升至元婴，宣战分下降，议和分上升。此处有实力权衡。");
            });
            RunCase("P06","散修在两座山门之间投靠谁",()=>{
                (bool far,int rank) Approach(int farRank){
                    var w=Field(tweaks:new(){["settle"]=100});
                    var far=Found(w,k-45,farRank);var near=Found(w,k+14,2);
                    var a=Person(w,k,2);a.Stones=0;
                    Require(w.SeesHome(a,far.Site)&&w.SeesHome(a,near.Site)&&w.MemberOf(a)==null&&
                        (w.AcceptsCave(a)||far.Vacancy(Hall.Dorm)!=null&&near.Vacancy(Hall.Dorm)!=null),
                        "没能同时看到两个有住处的宗门");
                    int draws=0;
                    for(;draws<40&&!a.Moving;draws++)w.ConsiderHousing(a);
                    Record(new{w.Seed,a.Id,a.Rank,farRank,draws,near=near.Site,far=far.Site,nearPower=w.SectPower(near),
                        farPower=w.SectPower(far),nearDistance=w.Distance(a.Site,near.Site),farDistance=w.Distance(a.Site,far.Site),
                        a.Target,action=a.Act.ToString()});
                    Require(a.Moving&&(a.Target==far.Site||a.Target==near.Site),"未实际启程投靠");
                    return(a.Target==far.Site,farRank);
                }
                var weak=Approach(1);var strong=Approach(3);
                Inspect(weak.far==strong.far,"远方宗主从筑基升至元婴，投靠目标没变。当前找住处时遍历可见山门，先能出发就停止，未比较庇护能力。","投靠目标随对方实力切换。");
            });
            RunCase("P07","自家次品矿有守卫，谁去普通开采",()=>{
                var w=Field(maps:[Grass(714,0,size,(k+27,0))]);
                var s=Found(w,k,2);var chief=w.Get(s.Leader)!;
                var junior=Person(w,k);var senior=Person(w,k,2);
                Require(w.Admit(s,junior)&&w.Admit(s,senior),"两名弟子未能入宗");
                var m=w.Mines.Values.Single();w.PlaceAt(chief,m.Mouth);
                Require(w.RaiseFlag(chief,m),"自家矿未立旗");
                m.Guards.Add(chief.Id);m.WatchUntil[chief.Id]=Year;
                w.Broadcast(s,w.MineObservation(m),false);
                Require(Free(junior)&&Free(senior)&&w.Next(junior,m.Mouth)>=0&&w.Next(senior,m.Mouth)>=0&&
                    !s.Elders.Contains(junior.Id)&&!s.Elders.Contains(senior.Id),"两名弟子未能同时应役");
                int draws=0;
                for(;draws<32&&junior.TaskMine<0&&senior.TaskMine<0;draws++)w.GovernMines(s,chief);
                var chosen=new[]{junior,senior}.SingleOrDefault(p=>p.TaskMine==m.Site);
                Record(new{w.Seed,m.Site,m.Grade,m.Manager,draws,selected=chosen?.Id,
                    available=new[]{junior,senior}.Select(p=>new{p.Id,p.Rank,p.Xp,required=w.RequiredDuty(s,p),yield=w.MineYield(p,m),power=w.Power(p)})});
                Require(chosen!=null&&!chosen.Guard&&!chosen.Seize,"未实际派发普通采矿任务");
                Inspect(chosen==senior,"已有守卫的自家次品矿也先选最强弟子。高阶产量更大，有经济理由，仍需比较该弟子的突破或守山机会成本。","并未把此次普通差事交给最强者。");
            });
            RunCase("P08","余寿能否撑到抵达矿口",()=>{
                bool GoForOre(bool dying){
                    var w=Field(maps:[Grass(714,0,size,(k+58,2))]);
                    var m=w.Mines.Values.Single();var p=Person(w,k-55,2);p.Stones=0;Know(w,p,m);
                    if(dying)p.End=w.Tick+Month;
                    var choice=ChooseMine(w,p);
                    bool go=p.Moving&&p.Target==m.Mouth;
                    Record(new{w.Seed,p.Id,p.Rank,p.End,p.Until,go,choice});
                    if(!dying)Require(go&&p.Until>w.Tick+Month,"一般余寿对照未形成长途");
                    bool late=go&&p.Until>=p.End;
                    if(dying&&late){
                        w.Advance(p.End-w.Tick+1);
                        Record(new{w.Tick,survived=w.Get(p.Id)!=null,p.Site,arrived=p.Site==m.Mouth});
                    }
                    return late;
                }
                GoForOre(false);
                Inspect(GoForOre(true),"只剩一个月寿元，也会主动启程去连矿口都赶不到的地方。无证据显示该趟为延寿或另有承诺。","余寿不足时未安排这趟长途采矿。");
            });
            ResponsibilityCases();
            Diagnoses();
        }
    }
}
