namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        static Region Grass(int seed,int map,int size,params (int mouth,int grade)[] ore){
            var pixels=Enumerable.Repeat((byte)Ground.Grass,size*size).ToArray();
            foreach(var (k,_) in ore)pixels[k-size]=(byte)Ground.Peak;
            var terrain=Region.Generate(seed,map,size,size,pixels:pixels);
            foreach(var (k,g) in ore)terrain.Manual.Add(new(k-size,k,g,0));
            return terrain;
        }
        World Field(int seed=714,int size=128,Region[]? maps=null,bool mountain=false,Dictionary<string,double>? tweaks=null){
            var config=new Dictionary<string,double>(rules.Default){
                ["visitors"]=0,["risk"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["insight"]=0
            };
            if(tweaks!=null)foreach(var (key,value) in tweaks)config[key]=value;
            return new World(seed,0,rules,config,maps??[Grass(seed,0,size)],greatWild:mountain);
        }
        static Actor Person(World w,int cell,int rank=0,int map=0){
            var a=w.SpawnAt(map,cell);
            for(int i=0;i<rank;i++)w.Promote(a,true);
            a.Until=w.Tick+100*Year;
            return a;
        }
        static Sect Found(World w,int cell,int rank=1){
            var leader=Person(w,cell,rank);
            leader.Stones=1000;
            Require(w.FoundSect(leader),"未能在指定位置建立宗门");
            return w.Leads(leader)!;
        }
        static void Know(World w,Actor p,params Mine[] mines){
            p.Prospects.Clear();
            foreach(var m in mines)w.LearnMine(p,w.MineObservation(m));
        }
        // The desire roll is a separate question. Do not keep rolling after
        // the first actual opportunity, even if it yields no eligible option.
        static BehaviorLog.OreChoice ChooseMine(World w,Actor p){
            var log=w.watching=new BehaviorLog();
            for(int i=0;i<32&&log.Last==null;i++)w.HandleMineIntent(p,false);
            Require(log.Last!=null&&log.Complete,"没有进入矿址评分或缺少候选记录");
            return log.Last;
        }
        void ResourceCases(){
            RunCase("06","同品空矿的跨界与本地成本",()=>{
                const int n=256,x=128*n+12;
                int seed=Enumerable.Range(400,100).First(i=>Compass.Arrange(i,2)[1]==3);
                var maps=new[]{Grass(seed,0,n,(x+140,0)),Grass(seed,1,n,(128*n+160,0))};
                (long duration,int map,double income) Run(bool local,bool far){
                    var w=Field(seed,maps:maps);
                    var a=Person(w,x,2);a.Stones=0;
                    var mines=w.Mines.Values.Where(m=>w.Area[m.Site]==0?local:far).ToArray();
                    Know(w,a,mines);
                    if(local&&far)Snapshot(w,"start");
                    var choice=ChooseMine(w,a);
                    var selected=choice.Options.SingleOrDefault(t=>t.News.Site==choice.Selected);
                    Require(selected!=null&&a.Moving&&a.Target==selected.News.Mouth&&choice.Options.All(t=>t.Step=="scored"),"没有实际启程到候选矿口");
                    int map=w.Area[a.Target];long due=a.Until-w.Tick;
                    Record(new{seed,n,local,far,a.Id,a.Rank,a.Type,choice,map,due,route=a.Mode.ToString(),
                        distance=w.Distance(a.Site,a.Target),from=w.Place(a.Site),to=w.Place(a.Target)});
                    long start=w.Tick;
                    w.Advance(due);
                    if(a.Site!=selected.News.Mouth&&a.Moving)
                        for(int t=0;t<Month&&a.Moving;t++)w.Advance(1);
                    bool arrived=a.Site==selected.News.Mouth;
                    long actual=w.Tick-start;
                    w.Advance(3*Month+7);
                    var receipt=a.History.FirstOrDefault(f=>f.Tick>=start&&f.Type==Deed.Craft&&f.Text.Contains("出洞，采得"));
                    Record(new{local,far,arrived,actual,receipt.Tick,receipt.Text,a.InMine,a.Why});
                    Require(arrived&&!string.IsNullOrEmpty(receipt.Text),"未到达对应矿口或未取得首班结算");
                    return(actual,map,selected.Income);
                }
                var both=Run(true,true);var nearby=Run(true,false);var remote=Run(false,true);
                Require(nearby.map==0&&remote.map==1&&nearby.income==remote.income&&remote.duration>nearby.duration,
                    "两条路线未形成同品同收益的时间差");
                Test(both.map==1,$"已知同品空矿，评分优先选了单程 {remote.duration} 刻的跨界矿，本界只需 {nearby.duration} 刻。","两条路都可选时优先近矿，仅知远矿时仍可出发。");
            });
            RunCase("07","守矿人是否占用最后的采掘名额",()=>{
                const int n=128,k=64*n+64;
                bool Room(bool guarding,bool travelling){
                    var w=Field(maps:[Grass(714,0,n,(k,3))]);var m=w.Mines.Values.Single();
                    var s=Found(w,25*n+28);
                    var chief=w.Get(s.Leader)!;
                    var p=Person(w,25*n+28);
                    Require(w.Admit(s,p)&&w.Admit(s,Person(w,25*n+28))&&s.Roster.Count>2,"没有形成可派驻守的宗门");
                    w.PlaceAt(chief,m.Mouth);
                    Require(w.RaiseFlag(chief,m),"宗门没有取得矿权");
                    for(int i=1;i<m.Capacity;i++)Require(w.QueueShift(Person(w,k),m,true),"工人未能登记");
                    w.FillShifts(m);
                    p.Guard=guarding;p.TaskMine=travelling?m.Site:-1;
                    if(travelling)Require(w.Go(p,m.Mouth,"前往山脚矿洞",JourneyPurpose.Mining),"未实际启程");
                    bool room=w.RoomForShift(m);
                    Record(new{guarding,travelling,m.Capacity,workers=m.Workers.Count,m.Approaching,room,p.TaskMine,p.Guard,p.Moving});
                    Require(m.Workers.Count==m.Capacity-1,"没有只剩一个矿位");
                    if(guarding&&travelling){
                        for(int i=0;i<4*Year&&!m.Guards.Contains(p.Id);i++)w.Advance(1);
                        Record(new{w.Tick,atGate=p.Site==m.Mouth,registered=m.Guards.Contains(p.Id),p.InMine,p.QueueMine,p.Why});
                        Require(m.Guards.Contains(p.Id)&&p.InMine<0&&p.QueueMine<0,"没有证实驻守者到场仅驻守");
                    }
                    return room;
                }
                Require(Room(false,false)&&!Room(false,true),"空位和普通在途矿工对照异常");
                Test(!Room(true,true),"驻守者抵达后不入班，却在路上占掉了最后一个开采名额。","驻守与采掘分别占位。");
            });
            RunCase("08","旧矿讯与远端实时库存",()=>{
                const int n=128,k=64*n+64;
                bool Selected(bool depleted,bool known){
                    var w=Field(maps:[Grass(714,0,n,(k,2))]);
                    var a=Person(w,k-35);a.Stones=0;var m=w.Mines.Values.Single();
                    Know(w,a,known?[m]:[]);
                    if(depleted){m.Remaining=0;m.Refill=10*Year;}
                    bool near=w.KnowsNearbyMine(a,0,w.Cell(a.Site));
                    var decision=ChooseMine(w,a);
                    Record(new{depleted,known,near,decision,m.Remaining,a.Site,m.Mouth});
                    Require(near==known&&decision.Options.Length==(known?1:0),"附近矿讯对照不成立");
                    return decision.Selected.HasValue;
                }
                Require(Selected(false,true)&&!Selected(false,false),"知情与不知情对照未区分");
                Inspect(!Selected(true,true),"矿讯未变，远端刚采空便从选择中消失，同一条消息仍会压低附近缺矿判断。","旧消息不会因无通知的库存变化而改变选择。");
            });
            RunCase("25","宗门夺矿战斗来源",()=>{
                var (w,actor,mines,guards)=MiningMission(2);
                Require(actor.TaskMine==mines[0].Site&&actor.Seize&&w.PossessedId==0&&w.HandleMineIntent(actor)&&actor.Moving,
                    "自主派令没有触发实际夺矿行程");
                for(int i=0;i<Year&&actor.Encounter==null;i++)w.Advance(1);
                var duel=actor.Encounter;
                Record(new{w.Tick,actor.Id,defender=guards[0].Id,actor.Assault,guided=duel?.Guided,motive=duel?.Motive.ToString(),possessed=w.PossessedId,actor.Why});
                Require(duel!=null&&duel==guards[0].Encounter&&actor.Assault==mines[0].Site,"夺矿没有转入守矿战");
                BattleClock.Finish(w,duel);
                var fact=actor.History.LastOrDefault(f=>f.Type is Deed.Spar or Deed.Duel&&f.Other==guards[0].Id);
                Require(!string.IsNullOrEmpty(fact.Text),"缺少交战双方与结果记录");
                Record(new{w.Tick,fact.Text,kind=fact.Type.ToString()});
                Test(duel.Guided||fact.Text.Contains("应天道指引"),"无附身、无玩家挑战，宗门自行派令后夺矿战被标成天道指引。","自主夺矿战没有被标成天道指引。");
            });
        }
        // Role, strength and legal possession of the mine are separate variables.
        (World world,Mine ore,Actor challenger,Actor guard,Sect owner) Contested(int rank,int rival,bool member){
            const int n=128,door=64*n+64;
            var w=Field(maps:[Grass(714,0,n,(door,3))]);
            var mine=w.Mines.Values.Single();
            var owner=Found(w,28*n+28,rival);
            var guard=w.Get(owner.Leader)!;
            var a=member?w.Get(Found(w,99*n+99,rank).Leader)!:Person(w,99*n+99,rank);
            w.PlaceAt(guard,mine.Mouth);w.PlaceAt(a,mine.Mouth);
            Require(w.RaiseFlag(guard,mine),"原矿主未能占矿");
            mine.Guards.Add(guard.Id);mine.WatchUntil[guard.Id]=w.Tick+Year;
            Know(w,a,mine);
            return(w,mine,a,guard,owner);
        }
    }
}
