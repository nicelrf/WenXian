using System.Text.Json;
using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class World {
    // This field and all the hook bodies exist only in Tests. No calls to
    // route-finding, world RNG, AI selection, Locate or UI preview functions here.
    [JsonIgnore] BehaviorLog? watching;
    partial void TraceDecision(Actor actor,MindFrame frame)=>watching?.Decision(this,actor,frame);
    partial void TraceAction(Actor actor,Work next,long span,string reason)=>watching?.Action(this,actor,next,span,reason);
    partial void TraceMonth(Actor actor,string branch)=>watching?.MonthStep(this,actor,branch);
    partial void TraceFact(Actor actor,Fact fact)=>watching?.Fact(this,actor,fact);
    partial void TraceSurvey(Actor actor,bool local,bool following,bool skipped,uint roll)=>watching?.Survey(this,actor,local,following,skipped,roll);
    partial void TraceInquiry(Actor actor,Actor contact,MineNews news)=>watching?.Inquiry(this,actor,contact,news);
    partial void TraceOreOption(Actor actor,MineNews news,string step,double income,double score)=>watching?.Option(actor,news,step,income,score);
    partial void TraceOreChoice(Actor actor,MineNews? chosen,int pressure,bool forced)=>watching?.Choice(this,actor,chosen,pressure,forced);
    partial void TraceMineStage(Actor actor,Mine mine,string stage)=>watching?.Stage(this,actor,mine,stage);
    partial void TraceCargo(Actor actor,Cargo cargo)=>watching?.Deliver(this,actor,cargo);
    partial void TraceOrePayment(Actor actor,Mine mine,int gross,int owed,int wage,int withheld)=>watching?.Pay(this,actor,mine,gross,owed,wage,withheld);
    partial void TraceParty(Outing party,string step,string detail)=>watching?.Party(this,party,step,detail);
    partial void TraceLanding(Actor actor)=>watching?.Landing(this,actor);
    partial void TraceDeparture(Actor actor,int goal,JourneyPurpose purpose,string reason)=>watching?.Departure(this,actor,goal,purpose,reason);
    partial void TracePlunder(Actor attacker,Actor target)=>watching?.Plunder(this,attacker,target);
    partial void TraceJourney(Actor actor,int goal,JourneyPurpose purpose,string reason)=>watching?.Journey(this,actor,goal,purpose,reason);

    sealed partial class BehaviorLog(StreamWriter? stream=null,int? focus=null,bool detailed=false) {
        internal sealed record OreOption(MineNews News,string Step,double Income,double Score);
        internal sealed record OreChoice(long Tick,int Person,int? Selected,int Pressure,bool Forced,OreOption[] Options);
        readonly Dictionary<int,List<OreOption>> alternatives=[];
        internal OreChoice? Last,FocusedChoice;
        internal readonly List<JsonElement> Timeline=[];
        internal bool Capture;
        internal long? Exit,PaidAt;
        internal int? Income;
        internal readonly List<JsonElement> examples=[];
        internal readonly Dictionary<string,int> signals=new();
        internal readonly Dictionary<string,int> errors=new();
        readonly Dictionary<string,int> stages=new(),trips=new(),parties=new(),bands=new();
        readonly Dictionary<Outing,int> outings=new();
        readonly Dictionary<int,(int Mine,long Start)> queued=[],working=[];
        readonly Dictionary<(int Actor,int Mine),long> previous=[];
        readonly HashSet<int> participants=[];
        readonly Dictionary<Work,int> starts=[],choices=[],open=[];
        readonly Dictionary<Deed,int> facts=[];
        readonly Dictionary<Aspiration,int> aims=[];
        readonly Dictionary<OutingKind,int> initiated=[];
        readonly HashSet<int> sampled=[];
        int sequence,orders,withOptions,paid,unmatched,chosen,raised,seen;
        long waitingTicks,workTicks;
        static void Add<T>(Dictionary<T,int> d,T key) where T:notnull=>d[key]=d.GetValueOrDefault(key)+1;
        bool Detail(Actor a)=>detailed||a.Id==focus;
        static object Person(World w,Actor a){
            var s=w.MemberOf(a);
            return new{a.Id,a.Rank,a.Site,a.Home,a.Settled,a.Type,nature=a.Temper.Name,aim=a.Aim.ToString(),a.Mood,a.Stones,a.Available,
                remaining=a.End-w.Tick,a.Xp,sect=s?.Id,leader=s?.Leader==a.Id,controlled=w.IsPossessed(a),a.Teacher,a.Worked};
        }
        void Emit(World w,int actor,string kind,object details){
            if(Capture&&actor==focus)Timeline.Add(JsonSerializer.SerializeToElement(new{w.Tick,actor,kind,details},BehaviorAudit.compact));
            if(stream!=null)stream.WriteLine(JsonSerializer.Serialize(new{w.Tick,actor,kind,details},BehaviorAudit.compact));
        }
        void Flag(World w,Actor a,string code,object evidence,bool error=false){
            var counts=error?errors:signals;Add(counts,code);
            var item=new{w.Tick,code,error,who=Person(w,a),evidence};
            if(counts[code]<=3)examples.Add(JsonSerializer.SerializeToElement(item,BehaviorAudit.compact));
            Emit(w,a.Id,"finding",item);
        }
        internal void Decision(World w,Actor a,MindFrame frame){
            if(w.Get(a.Id)!=a)return;
            Add(choices,frame.Choice);seen++;
            foreach(var k in Mind.Nodes)if(frame.Available(k))Add(open,k);
            if(frame.Choice!=Work.Rest&&!frame.Available(frame.Choice))
                Flag(w,a,"选择已被阻止的脑图行动",new{choice=frame.Choice.ToString(),stop=frame.Block(frame.Choice).ToString()},true);
            if(Detail(a))Emit(w,a.Id,"decision",new{who=Person(w,a),choice=frame.Choice.ToString(),frame.Draw,
                options=Mind.Nodes.Select(k=>new{node=k.ToString(),reason=frame.Block(k).ToString(),weight=frame.Weight[(int)k],priority=frame.Priority[(int)k]})});
        }
        internal void Action(World w,Actor a,Work next,long span,string reason){
            if(w.Get(a.Id)!=a)return; // ignore travel previews on copies
            Add(starts,next);Add(aims,a.Aim);sampled.Add(a.Id);
            if(Detail(a))Emit(w,a.Id,"set",new{from=a.Act.ToString(),to=next.ToString(),span,reason,who=Person(w,a),a.Focus,a.Target,
                a.TaskMine,a.InMine,party=a.Party?.Kind.ToString(),a.Trips,a.ProduceTrip});
        }
        internal void Fact(World w,Actor a,Fact f){
            if(w.Get(a.Id)!=a)return;
            Add(facts,f.Type);
            if(f.Type==Deed.Die)StopLate(w,a.Id,"death-before-landing",f.Text);
            if(Detail(a))Emit(w,a.Id,"fact",new{type=f.Type.ToString(),f.Id,f.Other,f.Where,f.Text,a.Rank});
        }
        internal void Journey(World w,Actor a,int goal,JourneyPurpose purpose,string why){
            if(w.Get(a.Id)!=a)return;
            Add(trips,purpose.ToString());
            if(Detail(a)||w.Area[a.Site]!=w.Area[goal]||a.TaskMine>=0)
                Emit(w,a.Id,"intent",new{who=Person(w,a),goal,purpose=purpose.ToString(),why,a.TaskMine,a.Guard,a.Seize,a.ProduceTrip});
        }
        internal void Option(Actor a,MineNews n,string step,double income,double score){
            if(!alternatives.TryGetValue(a.Id,out var batch))alternatives[a.Id]=batch=[];
            var record=new OreOption(n,step,income,score);
            if(step=="consider")batch.Add(record);
            else if(batch.Count>0&&batch[^1].News==n)batch[^1]=record;
            else unmatched++;
        }
        internal void Choice(World w,Actor a,MineNews? picked,int pressure,bool forced){
            alternatives.Remove(a.Id,out var batch);
            var all=batch?.ToArray()??[];
            var options=all.Where(t=>t.Step=="scored").ToArray();
            Last=new(w.Tick,a.Id,picked?.Site,pressure,forced,all);
            if(focus==a.Id)FocusedChoice??=Last;
            orders++;if(options.Length>1)withOptions++;
            if(all.Length==0&&picked==null&&!Detail(a))return;
            var selected=options.FirstOrDefault(t=>t.News.Site==picked?.Site);
            var context=new{who=Person(w,a),pressure,forced,selected=picked?.Site,etaEvaluated=false,
                options=all.Select(t=>{
                    var n=t.News;var m=w.Mines.GetValueOrDefault(n.Site);
                    return new{news=n,t.Step,t.Income,t.Score,reason=Filter(w,a,t,forced),live=m==null?null:new{m.Remaining,m.Mouth,m.Grade,m.Manager,m.Quote,
                        banned=m.Banned.Contains(a.Id),m.Capacity,workers=m.Workers.Count,queued=m.Queue.Count,
                        approaching=w.countedApproaches==w.Tick?(int?)m.Approaching:null,guards=m.Guards.ToArray(),
                        distance=n.Mouth>=0&&n.Mouth<w.Area.Count?w.Distance(a.Site,n.Mouth):(int?)null}};
                }).ToArray()};
            Emit(w,a.Id,"ore-choice",context);
            if(picked==null)return;
            if(selected==null){unmatched++;return;}
            chosen++;participants.Add(a.Id);
            bool remote=w.Area[picked.Mouth]!=w.Area[a.Site];
            bool better=options.Any(t=>t.News.Grade>picked.Grade);
            bool local=options.Any(t=>t.News.Grade>=picked.Grade&&w.Area[t.News.Mouth]==w.Area[a.Site]&&t.Income>=selected.Income);
            if(remote&&local)Flag(w,a,"跨界且本界有同等或更高年收入的候选矿",context);
            if(a.Rank>=2&&better&&!forced)
                Flag(w,a,"高阶修士放弃可参与评分的更高品矿",context);
            if(a.Rank>=2&&picked.Grade==0&&pressure==0&&!forced)
                Flag(w,a,"结丹以上无灵石缺口仍选次品矿",context);
            if(previous.TryGetValue((a.Id,picked.Site),out long exit)&&remote)
                Flag(w,a,"再次跨界选择已采过的矿",new{exit,context});
            if(better)raised++;
            BeginJob(w,a,w.Mines[picked.Site],forced?"duty":"self",pressure,all);
        }
        internal void Stage(World w,Actor a,Mine m,string stage){
            Add(stages,stage);
            JobStage(w,a,m,stage);
            if(stage=="queue")queued[a.Id]=(m.Site,w.Tick);
            if(stage is "work" or "full"){
                if(queued.Remove(a.Id,out var t)&&m.Site==t.Mine)waitingTicks+=w.Tick-t.Start;
                if(stage=="work")working[a.Id]=(m.Site,w.Tick);
            }
            Emit(w,a.Id,"ore-"+stage,new{who=Person(w,a),m.Site,m.Mouth,m.Grade,m.Remaining,m.Capacity,a.Percent,a.Employer,
                workers=m.Workers.Count,queued=m.Queue.Count,flags=m.Flags.ToArray()});
        }
        internal void Pay(World w,Actor a,Mine m,int gross,int due,int wage,int kept){
            if(Capture&&focus==a.Id&&Exit==null&&FocusedChoice?.Selected==m.Site){
                Exit=w.Tick;
                if(a.Employer<0){Income=gross-due+kept;PaidAt=w.Tick;}
            }
            JobPay(w,a,m,gross,due,wage,kept);
            paid++;previous[(a.Id,m.Site)]=w.Tick;
            if(working.Remove(a.Id,out var t)&&t.Mine==m.Site)workTicks+=w.Tick-t.Start;
            var bill=new{who=Person(w,a),m.Site,m.Grade,gross,due,wage,kept,a.Shift,a.Employer,
                personalNow=a.Employer<0?gross-due+kept:0,owedAtVault=due-kept};
            Add(bands,$"{a.Rank}/{m.Grade}/"+(a.Employer<0?"散修":w.MemberOf(a)?.Leader==a.Id?"宗主":"门人"));
            if(kept<0||kept>due||due<0||due>gross||wage<0||a.Employer>=0&&wage+due!=gross)
                Flag(w,a,"矿款分配超出毛产",bill,true);
            Emit(w,a.Id,"payment",bill);
        }
        internal void Deliver(World w,Actor a,Cargo load){
            if(Capture&&focus==a.Id&&Exit.HasValue&&PaidAt==null&&FocusedChoice?.Selected==load.Mine){
                PaidAt=w.Tick;Income=load.Wage;
            }
            JobDeliver(w,a,load);
            Add(stages,"deliver");
            Emit(w,a.Id,"delivered",new{load.Mine,load.Recipient,load.Amount,load.Wage,load.Missing,a.Stones,a.OreCredit});
        }
        internal void Party(World w,Outing o,string step,string detail){
            Add(parties,o.Kind+"/"+step);
            if(!outings.TryGetValue(o,out var id))outings[o]=id=++sequence;
            if(step=="sent")Add(initiated,o.Kind);
            var a=w.Get(o.Leader);
            PartyChanges(w,o,step,id,a);
            var item=new{id,kind=o.Kind.ToString(),step,detail,stage=o.Stage.ToString(),o.Origin,o.Destination,o.Subject,o.Leader,
                members=o.Members.ToArray(),asked=o.Asked.ToArray(),o.Deadline,
                relations=o.Asked.Select(w.Get).OfType<Actor>().Select(p=>new{p.Id,p.Site,p.Rank,accepted=o.Members.Contains(p.Id),
                    known=a?.KnowsPerson(p.Id),knows=p.KnowsPerson(o.Leader),like=a?.Affinity(p.Id),back=p.Affinity(o.Leader)}).ToArray()};
            if(a!=null&&step=="leisure"&&o.Kind!=OutingKind.Ramble)Flag(w,a,"非游山队实际进入游山文娱",item,true);
            if(a!=null&&step=="answered"&&item.relations.Any(r=>r.accepted&&(!r.knows||r.known==false)))
                Flag(w,a,"双方未互识却已结伴",item);
            Emit(w,o.Leader,"party",item);
            if(step is "disbanded" or "completed" or "empty" or "engaged")outings.Remove(o);
        }
        internal bool Found(int id)=>sampled.Contains(id);
        internal bool Complete=>alternatives.Count==0&&unmatched==0&&badChain==0;
        internal int Decisions=>seen;
        internal object Summary()=>new{
            actors=sampled.Count,decisions=seen,
            actions=Enum.GetValues<Work>().ToDictionary(k=>k.ToString(),k=>starts.GetValueOrDefault(k)),
            mind=Mind.Nodes.ToDictionary(k=>k.ToString(),k=>new{eligible=open.GetValueOrDefault(k),chosen=choices.GetValueOrDefault(k)}),
            aspirations=Enum.GetValues<Aspiration>().ToDictionary(k=>k.ToString(),k=>aims.GetValueOrDefault(k)),
            outings=Enum.GetValues<OutingKind>().ToDictionary(k=>k.ToString(),k=>initiated.GetValueOrDefault(k)),
            deeds=Enum.GetValues<Deed>().ToDictionary(k=>k.ToString(),k=>facts.GetValueOrDefault(k)),parties,trips,
            mining=new{attempts=orders,withOptions,chosen,people=participants.Count,lowerThanAvailable=raised,paid,waitingTicks,workTicks,bands,stages,unmatched},
            paths=Paths(),settlements=Settlements(),signals,errors,examples,zero="0 表示此次没观察到，不能据此判定行为正确。行动按实际调用 Set，志向按这些时刻的志向，脑图按自主抽选，同行按发信，矿班按出洞交割。"
        };
    }
}
