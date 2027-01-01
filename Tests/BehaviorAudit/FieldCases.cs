namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        void FieldCases(){
            RunCase("02","取材途中观战，能否恢复采集单",()=>{
                bool Trip(bool watch){
                    var w=MeetFixture.Create(rules);
                    var meet=w.Meets.Single();w.Advance(meet.OpenAt);
                    var m=w.Maps[0];int c=w.Cell(meet.Site),start=c+2+8*m.Width;
                    var p=Person(w,start);p.MeetWatchAfter=watch?0:w.Tick+Year;
                    var patch=Enumerable.Range(0,m.Cells.Length)
                        .Where(k=>m.DistanceSquared(k,start) is >=36 and <=144)
                        .Select(k=>w.CurrentProduce(0,k,start)).OfType<ProduceSpot>()
                        .First(h=>h.Ready(w.Tick));
                    string problem=w.TravelToProduce(p,patch,start);
                    Require(problem==""&&p.ProduceTrip!=null&&p.Moving,"没有有效的取材行程 "+problem);
                    var order=p.ProduceTrip;
                    if(watch)Snapshot(w,"before");
                    string reason=p.Why;
                    bool allowed=w.InviteMeetVisitor(p,false),watched=false;
                    for(int i=0;i<4*Month&&w.MeetVisitors.ContainsKey(p.Id);i++){
                        w.Advance(1);watched|=p.MeetWatching;
                    }
                    bool resumed=p.Moving&&p.Target==order.Site&&p.Why==reason;
                    bool retained=order==p.ProduceTrip;
                    if(resumed)w.Advance(p.Until-w.Tick);
                    bool ready=w.CurrentProduce(0,patch.Cell,patch.Cell) is {} h&&h.Ready(w.Tick)&&h.Kind==patch.Kind;
                    Record(new{watch,w.Seed,p.Id,w.Tick,order,allowed,watched,reason,resumed,retained,p.Site,p.Why,ready,working=p.ProduceWork!=null});
                    Require((!allowed||watched)&&resumed&&p.Site==order.Site&&ready,"无法确认原路径恢复、人物抵达和资源仍可采");
                    if(!watch)Require(!allowed&&retained&&p.ProduceWork!=null,"未观战的对照未能开采");
                    return watched&&!retained&&p.ProduceWork==null;
                }
                Trip(false);
                Test(Trip(true),"取材路上接受观战，恢复了原路线与文案，采集单被清空。抵达时资源仍在却没有采制。","没有因观战丢失采集单。");
            });
            RunCase("03","地形中断追杀时存活者的伤势",()=>{
                var w=new World(418,0,rules,new(rules.Default){
                    ["visitors"]=0,["insight"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,
                    ["risk"]=0,["concede"]=0,["raidKill"]=100,["feudKill"]=100,["disabilityRate"]=100,
                    ["fleePace"]=150,["mindPRevenge"]=4,["take"]=1,["evadeWill"]=0
                });
                var a=w.SpawnOnLand(0,new BirthPlan{Roots=1});a.Until=30*Year;
                w.PlanPath(a,Discipline.Body);w.Promote(a,true);w.RefreshOffers(a);
                var b=w.SpawnOnLand(0,new BirthPlan{Roots=1});b.Until=30*Year;w.RefreshOffers(b);
                a.X=b.X-96;a.Y=b.Y;
                var d=BattleClock.Pursuit(w,w.Challenge(a,b,DuelMotive.Wealth)!);
                Require(d.Chase!=null&&d.Attack.Loss>0&&d.Winner==a.Id,"未形成有伤势的追杀");
                Snapshot(w,"chase");
                bool Injured(bool blocked){
                    var copy=Storage.Decode(Storage.Encode(w),rules);
                    var p=copy.Get(b.Id)!;var q=copy.Get(a.Id)!;
                    var chase=p.Encounter!.Chase!;
                    var map=copy.Maps[0];
                    int At(Actor actor,long tick){
                        var point=chase.At(actor,d.Winner,tick);
                        return map.CellAt(point.X,point.Y);
                    }
                    int cut=At(blocked?p:q,chase.End);
                    Record(new{blocked,cut,runnerFrom=At(p,copy.Tick),runnerTo=At(p,chase.End),
                        hunterFrom=At(q,copy.Tick),hunterTo=At(q,chase.End)});
                    Require(cut>=0&&map.Land(cut)&&At(p,chase.End)!=At(q,chase.End),"两人终点无法独立编辑");
                    var other=blocked?q:p;
                    var now=chase.At(other,d.Winner,copy.Tick);var end=chase.At(other,d.Winner,chase.End);
                    var pixels=map.Cells.ToArray();pixels[cut]=(byte)Ground.Sea;
                    copy.Reshape(0,pixels);
                    bool otherBlocked=!copy.Maps[0].LandSegment(now.X,now.Y,end.X,end.Y);
                    Record(new{blocked,otherBlocked,changed=copy.Maps[0].Cells[cut],why=copy.Duels.LastOrDefault()?.Result});
                    if(blocked)Require(!otherBlocked,"改动逃方路径时同时截断了追方");
                    bool wound=p.History.Any(f=>f.Type==Deed.Injured&&f.Tick==copy.Tick);
                    Record(new{w.Seed,copy.Tick,blocked,runner=p.Id,hunter=q.Id,d.Attack.Loss,wound,alive=copy.Get(p.Id)!=null,injury=p.InjuryUntil,p.Why});
                    Require(copy.Get(p.Id)==p&&p.Encounter==null&&copy.Duels.Count==1,"追杀没有中断或有人身故");
                    return wound;
                }
                bool pursuer=Injured(false),runner=Injured(true);
                Test(pursuer&&!runner,"同一段追杀，以逃方路径受阻进入地形中断分支时，仍活着的逃方跳过了已受伤势。","两种中断对已经受到的同一伤害结算一致。");
            });
            RunCase("05","募捐大会散场后的赴会者",()=>{
                const int k=52*128+27;
                bool Visit(bool cancel){
                    var w=Field(207);var host=Person(w,k,1);host.Stones=1500;
                    var f=w.ArrangeFounding(host);
                    Require(f?.Assembly?.Open==true,"未开设募捐棚");
                    var guest=Person(w,k+6);guest.Stones=0;guest.Mood=0;
                    Require(w.TravelToAssembly(f,guest)&&f.Assembly.Travellers.ContainsKey(guest.Id),"访客未启程");
                    if(cancel)Require(w.PackAssembly(f,host),"募捐大会没有散场");
                    string route=guest.Why;
                    int before=guest.Trips;
                    w.Advance(guest.Until-w.Tick);
                    Record(new{w.Seed,w.Tick,cancel,guest.Id,route,guest.Why,guest.Site,before,guest.Trips,guest.Mood,active=f.PublicCall});
                    if(!cancel)Require(guest.Why.Contains("募捐")||f.Assembly?.Visited.Contains(guest.Id)==true,"仍有大会的对照未接待访客");
                    return guest.Trips>before&&!f.PublicCall;
                }
                Visit(false);
                Inspect(Visit(true),"散场没有撤回在途目标。旅客未获散场信息，到场无接待并按游历结算。","无会可赴时未记入一般云游。");
            });
            RunCase("24","已获救时另一名接应者是否仍在空岸等候",()=>{
                const int n=128,k=64*n+64;
                var w=Field();var victim=Person(w,k);var quick=Person(w,k+5,2);var late=Person(w,k+40,2);
                var pixels=(byte[])w.Maps[0].Cells.Clone();
                for(int i=0;i<pixels.Length;i++)if(w.Maps[0].DistanceSquared(i,k)<25)pixels[i]=0;
                w.Reshape(0,pixels);
                Require(victim.Water!=null,"未触发溺水救援");
                victim.Water.Stamina=0;victim.Water.Health=5000;
                victim.Water.Help=[new(quick.Id,1,quick.Site),new(late.Id,1,quick.Site)];
                w.Advance(1);
                Require(late.Moving&&late.RescueBank==quick.Site&&victim.Rescue?.Helper==quick.Id,"没有一人先起飞、另一人在途");
                long landing=victim.Rescue.Land,eta=late.Until;
                Require(landing<eta,"第二人没比实际救起更晚");
                w.Advance(eta-w.Tick);
                Record(new{w.Seed,w.Tick,victim=victim.Id,first=quick.Id,second=late.Id,landing,eta,late.Site,late.Why,until=late.Until});
                Require(w.Get(victim.Id)==victim&&victim.Rescue==null&&victim.Water==null,"落水者没有安全落地");
                Inspect(late.Act==Work.Rest&&late.Until-w.Tick==Month&&late.Why.Contains("接应"),"第一人已救起，后一人到岸仍要等整月，未复核现场。","到岸后能识别救援已结束。");
            });
            MountainCases();
        }
    }
}
