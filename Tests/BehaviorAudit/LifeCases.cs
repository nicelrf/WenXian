using static WenXian.Sim.Work;
namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        static void Meet(World w,Actor a,Actor b,int like=70,int trust=60){
            a.PreviouslyMet(b);
            w.Link(a,b).Like=w.Link(b,a).Like=like;
            w.Link(a,b).Trust=w.Link(b,a).Trust=trust;
        }
        (World world,Actor master,Actor pupil) School(bool studied=false){
            var w=new World(714,0,rules,new(rules.Default){["risk"]=0,["insight"]=0,["take"]=100},[Grass(714,0,128)]);
            var a=w.SpawnOnLand();var b=w.SpawnOnLand();a.Until=10000;
            Require(w.SeedHistoricalArt(a)&&w.Apprentice(a,b,true),"师承未成立");
            if(studied)w.Study(b,w.Laws[a.Arts.Single()],Succession.Lesson,a.Id);
            Require(w.Send(b,w.Locate(0,w.Cell(a.Site)+12),false),"弟子未离开");
            while(b.Moving&&b.Until>w.Tick&&b.Until<Year)w.Advance(b.Until-w.Tick);
            Require(!b.Moving&&b.Site!=a.Site,"弟子没有到达远处");
            b.Until=10000;w.Attune(b,Keep,1);w.Attune(a,Summon,1);
            a.Until=w.Tick+1;a.ReconsiderRoad=true;w.Advance(1);
            return(w,a,b);
        }
        void LifeCases(){
            RunCase("01","召徒传信及应召途中解除师承",()=>{
                bool TryUnbind(int step){
                    var (w,a,b)=School();
                    Require(a.Invitation is {Purpose:Summon,Depart:0},"没有在途召令");
                    if(step==0)w.StopJoint(a,a.Invitation,"撤回邀约");
                    if(step==2)w.Advance(a.Until-w.Tick);
                    Require(step==0?a.Invitation==null:step==1?!b.Moving:b.Moving&&b.Act==Keep,"没有进入要求的召令阶段");
                    _=Storage.Decode(Storage.Encode(w),rules);
                    var error=w.EditTie(a,b,DivineTie.Unbind);
                    string? failure=null;
                    try{_=Storage.Decode(Storage.Encode(w),rules);}
                    catch(InvalidDataException e) when(e.Message.Contains("邀约")||e.Message.Contains("约定")||e.Message.Contains("归门")){
                        failure=e.Message;
                        Snapshot(w,"unbound-"+step);
                    }
                    Record(new{step,w.Seed,w.Tick,master=a.Id,pupil=b.Id,teacherAfter=b.Teacher,error,b.Moving,a.Invitation,failure});
                    Require(error==""&&b.Teacher==0||error!=""&&b.Teacher==a.Id,"解除师承的操作结果不一致");
                    return failure!=null;
                }
                Require(!TryUnbind(0),"已撤回召令的对照存档也失败");
                bool pending=TryUnbind(1),travelling=TryUnbind(2);
                Test(pending||travelling,$"解除前读回正常，解除后在途传信读档失败={pending}，应召路上读档失败={travelling}。","拒绝无效操作或同步取消召令，存档可读。");
            });
            RunCase("17","有书却无可传内容，是否仍以授业召徒",()=>{
                bool Lesson(bool studied){
                    var (w,a,b)=School(studied);
                    bool promised=a.Act==Summon&&a.Why.Contains("受业");
                    var request=a.Why;
                    if(a.Invitation!=null){
                        w.Advance(a.Until-w.Tick);
                        if(b.Moving)w.Advance(b.Until-w.Tick);
                    }
                    bool taught=a.Act==Teach&&b.Act==Learn;
                    Record(new{studied,w.Tick,promised,request,a.Why,taught,books=a.Arts.ToArray(),learned=b.Arts.ToArray(),
                        met=a.History.Any(f=>f.Type==Deed.Reunion)});
                    if(!studied)Require(promised&&taught,"有课可教的对照没有开始授课");
                    return promised&&!taught;
                }
                Lesson(false);
                Test(Lesson(true),"弟子已经学过唯一功法，仍以受业为由召回，抵达只重聚。","无课时未承诺授业，或确实开始了新课。");
            });
            RunCase("04","注定迟到的约会和失约后继续赶路",()=>{
                const int cell=128*63+15;
                bool Departure(bool late){
                    var w=Field();
                    var a=w.SpawnAt(0,cell,new BirthPlan{Woman=false});
                    var b=w.SpawnAt(0,cell,new BirthPlan{Woman=true});b.Until=10*Year;
                    Meet(w,a,b);w.PlaceAt(a,w.Locate(0,cell+5));
                    w.Attune(a,Keep,1);
                    w.AgreeDate(a,b,b.Site,true);
                    var d=a.Appointment!;
                    long leftAt=late?d.Until-1:d.Due;
                    w.Set(a,Heal,leftAt-w.Tick,"重伤休养");
                    w.Advance(leftAt-w.Tick-1);
                    Record(new{late,d,leftAt,w.Tick,a.Why,bSite=b.Site,a.Site,active=a.Appointment!=null});
                    Require(a.Appointment==d&&b.Appointment?.Peer==a.Id,"到出发时约定已解除");
                    var replay=Storage.Decode(Storage.Encode(w),rules);
                    Require(Storage.Hash(replay)==Storage.Hash(w),"约定起点未通过同版存读");
                    w.Advance(1);
                    bool left=a.Moving&&a.Target==d.Site;
                    long arrival=a.Until;
                    if(late)w.Advance(1);
                    bool expired=a.Appointment==null&&a.Moving;
                    Record(new{late,left,leftAt,arrival,d,w.Tick,active=a.Appointment!=null,a.Moving,a.Why});
                    if(!late)Require(left&&arrival<=d.Until,"守约对照没有按时出发");
                    if(left&&arrival>w.Tick)w.Advance(arrival-w.Tick);
                    Record(new{late,w.Tick,a.Site,destination=d.Site,a.Moving,a.Why,stillAgreed=a.Appointment!=null,
                        missed=a.History.Any(f=>f.Tag==FactTag.MissedDate)});
                    return left&&arrival>d.Until&&expired&&a.Site==d.Site;
                }
                Departure(false);
                Inspect(Departure(true),"同一场已改期的约会，只剩一刻仍启程。宽限结束双方约定清空，修士继续赶到原约址。","没有观察到已失约仍走完全程。");
            });
            RunCase("09","回住处修炼是否被按出游结算",()=>{
                const int cell=128*64+64;
                (int trips,int mood) ComeHome(bool practice){
                    var w=Field();var p=Person(w,cell,2);p.Stones=100;
                    Require(w.BuildCave(p),"未开始建造住处");
                    w.Advance(Month);Require(p.Settled&&p.Home==p.Cave,"未定居");
                    w.PlaceAt(p,w.Locate(0,cell+30));p.InjuryUntil=w.Tick+Year;p.Stones=0;
                    p.Mood=0;int before=p.Trips;
                    if(practice){
                        for(int i=0;i<30&&!p.Moving;i++)w.ReturnForPractice(p);
                    }else w.Travel(p,p.Home,Work.Return,"沿途返乡");
                    Require(p.Moving&&p.Target==p.Home,"未踏上返家路线");
                    string why=p.Why,act=p.Act.ToString();
                    w.Advance(p.Until-w.Tick);
                    Record(new{practice,why,act,w.Tick,p.Site,p.Home,before,p.Trips,p.Mood,p.Journey,travel=w.I("travel"),homeReward=w.I("home")});
                    Require(p.Site==p.Home,"没有回到住处");
                    return(p.Trips-before,p.Mood);
                }
                var home=ComeHome(false);var practice=ComeHome(true);
                Require(home.trips==0,"普通返乡对照异常");
                Test(practice.trips>home.trips,$"同一归程，回家修炼多记 {practice.trips} 次游历，心情增量为 {practice.mood}，普通返家为 {home.mood}。","两种返家都未额外记游历。");
            });
            RunCase("10","元婴五行不足且满修为，是否还会谋生",()=>{
                bool Check(bool full,bool roots){
                    const int k=128*64+64;
                    var w=Field(maps:[Grass(714,0,128,(k+6,3))],tweaks:new(){["mineWill"]=100});
                    var p=Person(w,k,3);p.Stones=0;p.Roots=roots?31:1;p.Xp=w.Need(p)-(full?0:1);
                    Know(w,p,w.Mines.Values.Single());
                    w.Groups();var frame=new MindFrame();w.Observe(p,frame);
                    w.watching=new BehaviorLog();bool started=w.FieldChoice(p);
                    Record(new{w.Seed,full,roots,p.Xp,p.Rank,p.Roots,retreat=frame.Block(Retreat).ToString(),started,p.Why,choice=w.watching.Last});
                    if(!roots)Require(frame.Block(Retreat)==Inhibit.Roots,"未触发五行缺失");
                    if(roots)Require(frame.Block(Retreat)!=Inhibit.Roots,"五行齐全对照异常");
                    return started;
                }
                Require(Check(false,false),"尚欠一点修为的对照未启动生计");
                Check(true,true);
                Inspect(!Check(true,false),"既不能再突破，又因修为已满退出生计选择，即使身无分文、已知可采极品矿。","满修为受阻者仍考虑谋生。");
            });
            TradeCases();
        }
    }
}
