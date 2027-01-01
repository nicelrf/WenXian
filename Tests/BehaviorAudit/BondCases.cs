using static WenXian.Sim.Work;

namespace WenXian.Sim;
public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        void BondCases(){
            RunCase("18","道侣同址，但一人正与他人交战",()=>{
                const int k=128*64+64;
                bool Reunion(bool combat){
                    var w=Field(tweaks:new(){["familyReturn"]=0});
                    var a=w.SpawnAt(0,k,new(){Woman=false});
                    var b=w.SpawnAt(0,k,new(){Woman=true});
                    var opponent=w.SpawnAt(0,k);
                    foreach(var p in w.People)p.Until=5*Year;
                    Meet(w,a,b);
                    Require(w.EditTie(a,b,DivineTie.Pair)==""&&a.Family?.Mate==b.Id,"未能建立道侣关系");
                    w.PlaceAt(b,w.Locate(0,k+28));
                    w.Advance(7*Month);
                    w.PlaceAt(b,a.Site);
                    if(combat){
                        a.X=opponent.X-20;a.Y=opponent.Y;
                        Require(w.Challenge(a,opponent,DuelMotive.Spar)!=null&&a.Encounter!=null,"未产生交战");
                    }
                    long before=a.Family.LastTogether;
                    w.Monthly(a);
                    var fact=a.History.LastOrDefault(f=>f.Type==Deed.Meet&&f.Tick==w.Tick&&f.Text.Contains("重逢"));
                    Record(new{combat,w.Tick,before,a.Family.LastTogether,a.Family.StayUntil,encounter=a.Encounter!=null,fact.Text});
                    return fact.Id>0&&a.Family.LastTogether==w.Tick;
                }
                Require(Reunion(false),"正常重逢对照未触发");
                Inspect(Reunion(true),"同址触发重逢与下次停留安排，即使一人仍在交战。应区分同地与真正相处。","交战期间不会直接按重逢结算。");
            });
            RunCase("19","受伤求援时亲近程度与到达时间",()=>{
                const int k=128*64+12;
                bool Call(bool preferFar){
                    var w=Field();
                    var patient=Person(w,k,1);var near=Person(w,k);var far=Person(w,k);
                    Meet(w,patient,near,65,65);Meet(w,patient,far,preferFar?95:45,preferFar?95:45);
                    w.PlaceAt(near,w.Locate(0,k+4));w.PlaceAt(far,w.Locate(0,k+90));
                    w.Attune(patient,Plea,1);w.Attune(near,Aid,1);w.Attune(far,Aid,1);
                    w.Set(patient,Heal,5*Month,"负伤调养");long end=patient.Until;
                    var etaNear=w.ArrivalForAid(near,patient);var etaFar=w.ArrivalForAid(far,patient);
                    w.WoundAlert(patient);
                    var call=patient.Mind.Request;
                    Require(call!=null,"没有发出求援信");
                    w.Advance(call.Delivered-w.Tick);
                    Record(new{preferFar,w.Seed,end,near=near.Id,far=far.Id,etaNear,etaFar,call,after=patient.Mind.Request,near.Moving});
                    Require(etaNear>0&&etaNear+call.Delivered<end-1&&(etaFar<0||etaFar>=end-1),"近处和远处均能赶上或均来不及");
                    if(!preferFar)Require(call.Helper==near.Id&&near.Moving,"近处优先对照没有回应");
                    return call.Helper==far.Id&&patient.Mind.Request==null&&!near.Moving;
                }
                Call(false);
                Inspect(Call(true),"有能赶到的近友，却先向赶不及的亲友求助。收信时撤销，近友没有同时启程。","可行救援未因首选无法赶上而落空。");
            });
            RunCase("20","追索途中收到死讯，与暂不知情的区别",()=>{
                const int k=128*64+12;
                bool Chase(bool informed){
                    var w=Field();var a=Person(w,k);var b=Person(w,k);var witness=Person(w,k);
                    Meet(w,a,b,0,0);Meet(w,a,witness);
                    w.PlaceAt(b,w.Locate(0,k+24));w.PlaceAt(witness,b.Site);
                    var d=new Dispute{Target=b.Id,Site=b.Site,Attempts=1,Cause=Offense.Robbery};
                    Require(AddCase(a,d),"没有创建争端");
                    w.ResolveDispute(a,d,Revenge);
                    Require(a.Moving&&d.Travelling,"未启程追索");
                    w.Die(b,"寿尽");
                    if(informed)w.LearnDeath(a,w.Past[b.Id],witness.Id,"传来死讯");
                    bool knew=a.KnowsDeath(b.Id);
                    bool continues=a.Moving&&d.Travelling;
                    long arrival=a.Until;
                    if(continues)w.Advance(arrival-w.Tick);
                    Record(new{informed,knew,continues,arrival,w.Tick,a.Trips,a.Why,active=d.Active,closed=d.Closed});
                    Require(knew==informed,"死亡消息对照未隔离");
                    if(knew)Require(!d.Active,"到场后仍未结束已知死讯的争端");
                    return continues;
                }
                Require(Chase(false),"未得消息的对照未继续查访");
                Inspect(Chase(true),"已经收到死讯仍走到原目标处才结案。未获消息时继续查访是合理对照。","收到确认消息后停止追索。");
            });
        }
    }
}
