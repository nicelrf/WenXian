namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        void MountainCases(){
            RunCase("22","十万大山访客能否主动选择山野妖兽",()=>{
                const int home=12*WildSide+34;
                // A strongly interested hunter, no urgent duties. The comparison
                // without the visit marker is an unreachable diagnostic control.
                int seed=Enumerable.Range(418,1000).First(s=>(IdentityRoll(s,1,0x32569e)>>12)%100<4);
                bool Hunt(bool visiting){
                    var w=Field(seed,mountain:true);
                    var p=Person(w,128*64+64,2);
                    int origin=p.Site,dest=w.Locate(w.GreatWildMap,home+10);
                    w.PlaceAt(p,dest);
                    w.WildArrival(p,new Crossing(1,p.Id,origin,dest,Way.Road,0,0,0,0));p.Home=origin;
                    w.Set(p,Work.Rest,Year,"山中寻迹");
                    var life=w.MountainLife!;
                    var b=new WildBeast{Mountain=true,Id=MountainIdStart+(++life.Serial),Kind=17,Grade=1,Size=100,
                        Map=w.GreatWildMap,MountainHome=home,Cell=home,From=home,Scout=new(){Team=-1},End=Year,NextStep=20,Title="山野"};
                    life.Beasts.Add(b);
                    Require(w.CanHunt(p)&&w.HuntStrength(p,b)&&w.Mountains!.Visits.ContainsKey(p.Id),"访客不具备狩猎条件");
                    if(!visiting)w.Mountains!.Visits.Remove(p.Id);
                    bool acted=w.MountainChoice(p);
                    Record(new{seed,visiting,acted,p.MountainQuarry,p.NextHunt,p.Why,b.Kind,b.Id,b.Map,b.Cell});
                    return acted&&p.MountainQuarry==b.Id;
                }
                bool visit=Hunt(true);
                Require(Hunt(false),"诊断对照未能选择妖兽");
                Inspect(!visit,"正常登记入山后，山野妖兽主动择猎分支提前返回。仅删除访问登记才命中。同一世界另有本土妖兽狩猎和自卫。","入山登记不妨碍择猎。");
            });
            RunCase("23","无可达界门的修士是否评估遁空行程",()=>{
                const int n=256,seed=418;
                var pixels=Enumerable.Repeat((byte)Ground.Grass,n*n).ToArray();
                for(int i=0;i<n*n;i++)if(i%n%36>=26)pixels[i]=(byte)Ground.Sea;
                var w=Field(seed,maps:[Region.Generate(seed,0,n,n,pixels:pixels)],mountain:true,tweaks:new(){["medicineEffort"]=0});
                var m=w.Maps[0];
                var p=Person(w,Enumerable.Range(0,n*n).First(c=>m.OpenGround(c)&&w.HumanMountainGates.All(k=>!m.Connected(c,w.Cell(k)))),2);
                p.Stones=1000;
                int gate=w.ClosestMountainGate(p,false);
                double cost=w.MountainTripCost(p,gate),onsite=w.MountainTripCost(p,p.Site);
                var target=w.Mountains!.Dens.First(d=>w.CanReachByFlight(p,w.GreatWildMap,d.Cell));
                int dest=w.Locate(w.GreatWildMap,target.Cell);
                Require(gate<0&&w.Go(p,dest,"赴十万大山寻觅妖兽遗材")&&p.Mode==Way.Flight,"未形成无门直飞的可行路线");
                Record(new{seed,gate,cost,onsite,p.Id,p.Site,dest,p.Until,p.End});
                Inspect(cost==onsite&&p.Until>w.Tick,"无门直飞时出发评分与已在门口相同，实际仍需飞行 "+(p.Until-w.Tick)+" 刻。","出发评分区别了无门飞行与已到界门。");
            });
            RunCase("26","会合排队的截止、迟到和退队",()=>{
                (long eta,long deadline,bool stopped) Wait(bool mountain,bool far){
                    const int seed=554;
                    var w=Field(seed,mountain:true,tweaks:new(){["wildsRenew"]=120,["mountainBroodMonths"]=24});
                    foreach(var beast in w.Mountains!.Beasts)beast.NextAttack=long.MaxValue/2;
                    foreach(var beast in w.MountainLife!.Beasts)beast.NextAttack=long.MaxValue/2;
                    int gate=w.HumanMountainGates[0],door=w.Cell(gate);
                    var map=w.Maps[0];
                    int remote=Enumerable.Range(0,map.Cells.Length).MaxBy(c=>map.DistanceSquared(c,door));
                    int close=Enumerable.Range(0,map.Cells.Length).First(c=>map.DistanceSquared(c,door) is >=16 and <=25);
                    var a=Person(w,door,1);var b=Person(w,far?remote:close);Meet(w,a,b);
                    w.Attune(b,Work.Keep,1);w.Groups();
                    if(mountain)Require(w.TryMountainOuting(a,w.MountainGates[0]),"真实入山邀约没有发出");
                    else w.SendOuting(a,new Outing{Kind=OutingKind.Ramble,Leader=a.Id,Origin=gate,Destination=gate,Asked=[b.Id]},
                        new MindFrame{Choice=Work.Invite});
                    var o=a.Party;
                    Require(o!=null&&o.Asked.Contains(b.Id)&&o.Stage==OutingStage.Letters,"邀约未送达");
                    long letters=o.Deadline;
                    w.Advance(letters-w.Tick);
                    Record(new{seed,mountain,far,letters,o.Origin,o.Destination,stage=o.Stage.ToString(),a.Why,answer=b.Why,accepted=b.Party==o});
                    Require(b.Moving&&b.Party==o&&a.Party==o&&o.Stage==OutingStage.Gather,"没有真实应邀并前往会合");
                    long eta=b.Until;
                    w.Advance(1);
                    bool entered=w.Mountains.Visits.ContainsKey(a.Id);
                    long limit=o.GraceLimit;
                    if(mountain){
                        Require(entered&&a.Site==o.Destination&&w.MountainGates.Contains(a.Site)&&b.Target==gate,"没有形成先入山和赶往界门的两人");
                        var copy=Storage.Decode(Storage.Encode(w),rules);
                        long step=far?limit-w.Tick+2:eta-w.Tick+2;
                        w.Advance(step);copy.Advance(step);
                        Require(Storage.Hash(copy)==Storage.Hash(w),"会合途中读档续推不一致");
                    }
                    bool stopped=a.Party==null&&b.Party==null;
                    Record(new{mountain,far,entered,eta,limit,w.Tick,a.Site,bSite=b.Site,a.Why,guest=b.Why,
                        stopped,still=b.Moving,visit=w.Mountains.Visits.ContainsKey(b.Id)});
                    if(mountain&&far&&eta>limit)Require(stopped&&a.Site==gate&&!b.Moving,"入山会合超时后未返还或迟到者仍在赶路");
                    if(mountain&&!far)Require(!stopped&&w.Mountains.Visits.ContainsKey(b.Id),"近程对照没有会合");
                    return(eta-letters,limit-letters,stopped);
                }
                var normal=Wait(false,true);var late=Wait(true,true);var near=Wait(true,false);
                Require(normal.deadline>=normal.eta&&normal.eta>Year&&near.eta<near.deadline,"无效的近处或普通同行对照");
                Inspect(late.eta>late.deadline&&late.stopped,$"真实入山邀约已接受。队友尚需 {late.eta} 刻，先入山者只等 {late.deadline} 刻，超时返还。普通长途会合和近门对照均留有时间。","会合期限覆盖了本次预计行程。");
            });
        }
    }
}
