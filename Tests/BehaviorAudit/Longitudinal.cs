namespace WenXian.Sim;

public sealed partial class World {
    sealed partial class BehaviorLog {
        // One sample per adult AI monthly settlement, including the branches
        // which leave Monthly before practice and emotional recovery.
        readonly Dictionary<string,int> months=[],skips=[],lowSkips=[],travel=[],social=[],endings=[],sources=[];
        readonly HashSet<int> slowActors=[],paused=[],robbing=[],overdue=[],choosers=[];
        readonly Dictionary<int,SpanState> spans=[];
        int adultMonths,flatSpans,lateStarts,moves,appeals,robberies,hires,settled,badChain;
        sealed class SpanState(long tick,int rank,double xp,int site){
            internal readonly long Start=tick;
            internal long Last=tick;
            internal readonly int Rank=rank,Site=site;
            internal readonly double Xp=xp;
            internal readonly Dictionary<string,int> activities=[];
        }
        static string Occupation(Actor a,string branch){
            if(branch=="passage"||branch=="relocate")return branch;
            if(a.Encounter!=null)return "duel";
            if(a.InMine>=0)return "mining";
            if(a.QueueMine>=0)return "queue";
            if(a.ProduceWork!=null)return "gather";
            if(a.Furnace!=null)return "bench";
            if(a.MeetWaiting||a.MeetWatching)return "meet";
            if(a.Rescuing!=0||a.Rescue!=null||a.Water!=null||a.Stranded)return "rescue";
            if(a.BuildingUntil>0||a.Act==Work.Construct)return "build";
            if(a.Pilot!=null)return "pilot";
            return a.Act.ToString();
        }
        internal void MonthStep(World w,Actor a,string branch){
            string use=Occupation(a,branch);
            Add(months,branch);adultMonths++;
            if(branch!="ordinary"){
                Add(skips,use);
                if(a.DarkPath&&!a.Devil&&a.Stress<=w.C("releaseStress")){
                    Add(lowSkips,use);paused.Add(a.Id);
                    Emit(w,a.Id,"low-stress-skip",new{use,branch,a.Stress,a.SteadyMonths,a.Why});
                }
            }
            if(Detail(a))Emit(w,a.Id,"month",new{branch,use,work=a.Act.ToString(),a.BusyField,duel=a.Encounter!=null,
                a.Xp,a.Stress,a.DarkPath,a.SteadyMonths,a.TaskMine,a.InMine,a.Moving,a.Why});
            if(a.Rank<1||a.Rank>=4||a.Xp>=w.Need(a)||a.Child||w.IsPossessed(a)){spans.Remove(a.Id);return;}
            if(!spans.TryGetValue(a.Id,out var s)||s.Last!=w.Tick-Month||s.Rank!=a.Rank||s.Xp!=a.Xp)
                spans[a.Id]=s=new(w.Tick,a.Rank,a.Xp,a.Site);
            s.Last=w.Tick;
            Add(s.activities,use);
            if(s.Last-s.Start==10*Year){
                flatSpans++;slowActors.Add(a.Id);
                // Materialise now. A later sample must not change the saved example.
                Flag(w,a,"连续十年月度抽样境界和修为不变且未满",new{s.Start,s.Site,s.Last,s.Xp,
                    activities=s.activities.ToDictionary(),a.InjuryUntil,a.Why});
            }
        }
        readonly Dictionary<string,int> lateResults=[],partyResults=[];
        readonly Dictionary<int,(long Start,int Goal,long Due,long End,string Why)> delays=[];
        void StopLate(World w,int id,string result,string reason){
            if(!delays.Remove(id,out var d))return;
            Add(lateResults,result);
            Emit(w,id,"late-result",new{d.Start,d.Goal,d.Due,d.End,d.Why,result,reason});
        }
        internal void Landing(World w,Actor a){
            if(delays.TryGetValue(a.Id,out var d)&&a.Site==d.Goal)
                StopLate(w,a.Id,"reached",a.Why);
        }
        internal void Departure(World w,Actor p,int goal,JourneyPurpose purpose,string why){
            if(w.Get(p.Id)!=p||!p.Moving)return;
            moves++;Add(travel,purpose.ToString());
            StopLate(w,p.Id,"next-departure",why);
            if(p.Until>=p.End){
                delays[p.Id]=(w.Tick,goal,p.Until,p.End,why);
                lateStarts++;overdue.Add(p.Id);
                Flag(w,p,"启程时预计抵达不早于寿尽",new{goal,p.Until,p.End,p.Target,p.TaskMine,purpose=purpose.ToString(),why});
            }
            if(p.TaskMine>=0&&jobs.TryGetValue(p.Id,out var job)&&job.Site==p.TaskMine&&job.Move==null){
                job.Move=w.Tick;job.Due=p.Until;
            }
            if(w.Sects.TryGetValue(goal,out var target)&&why=="前往山门，谋求住处与宗门庇护"){
                appeals++;
                // Visible is an upper bound. Do not call Next, Recruit or Admit to test an alternative here.
                var visible=w.Sects.Values.Where(s=>!s.Declining&&s.Leader!=0&&w.SeesHome(p,s.Site))
                    .Select(s=>new{s.Site,s.Id,s.Leader,power=w.SectPower(s),distance=w.Distance(p.Site,s.Site)}).ToArray();
                var dest=visible.FirstOrDefault(t=>t.Site==goal);
                var item=new{who=Person(w,p),goal,p.Until,visible};
                Emit(w,p.Id,"join-trip",item);
                if(dest!=null&&visible.Any(t=>t.power>dest.power&&t.distance<dest.distance))
                    Flag(w,p,"投靠时能看到更近更强的宗门，未核实接纳条件",item);
            }
            if(Detail(p)||w.Area[p.Site]!=w.Area[goal]||p.TaskMine>=0)
                Emit(w,p.Id,"departure",new{p.Site,p.Target,goal,p.Until,p.End,p.TaskMine,purpose=purpose.ToString(),why});
        }
        internal void Plunder(World w,Actor a,Actor b){
            robberies++;robbing.Add(a.Id);
            var item=new{who=Person(w,a),mark=Person(w,b),known=a.KnowsPerson(b.Id),back=b.KnowsPerson(a.Id),
                like=a.Affinity(b.Id),reverse=b.Affinity(a.Id),spare=b.Bag.Gear.Exists(g=>!g.Equipped)};
            Emit(w,a.Id,"plunder",item);
            if(item.reverse>55&&item.back&&!ForsakesBonds(a))
                Flag(w,a,"单人劫掠对方视为好友的修士",item);
            if(!item.spare&&a.Available>100L*b.Available&&b.Available>0)
                Flag(w,a,"攻击者灵石超过目标百倍且未见备用装备",item);
        }

        readonly Dictionary<int,long> raidEnded=[];
        readonly HashSet<int> shortDeadline=[],timedOut=[],assembled=[];
        internal void PartyChanges(World w,Outing o,string step,int id,Actor? leader){
            if(step=="answered"&&o.Members.Count>1)Add(social,o.Kind+"/joined");
            if(step=="answered"&&leader!=null)
                foreach(int guest in o.Members.Skip(1))if(w.Get(guest) is {} p){
                    Add(social,"accepted");
                    int like=p.Affinity(leader.Id),back=leader.Affinity(p.Id);
                    if(Math.Max(like,back)<=10){
                        Add(social,"both-low");
                        Emit(w,p.Id,"weak-bond",new{id,leader=leader.Id,like,back,kind=o.Kind.ToString(),
                            p.Site,o.Origin,known=p.KnowsPerson(leader.Id),mutual=leader.KnowsPerson(p.Id)});
                    }
                }
            if(step=="waiting"&&o.Stage==OutingStage.Gather&&leader!=null&&!shortDeadline.Contains(id)){
                foreach(int member in o.Members)if(w.Get(member) is {Moving:true} p&&p.Until>o.GraceLimit){
                    shortDeadline.Add(id);Add(social,o.Kind+"/late");
                    Flag(w,p,"已会合者等待上限早于同行者当前预计抵达",new{id,o.Leader,o.Origin,
                        kind=o.Kind.ToString(),o.Deadline,o.GraceLimit,p.Until,p.Target});
                    break;
                }
            }
            if(step=="timeout")timedOut.Add(id);
            if(step=="arrived")assembled.Add(id);
            if(step is "disbanded" or "engaged" or "completed" or "empty"){
                string ending=timedOut.Contains(id)?"timeout":step;
                string state=assembled.Contains(id)?"arrived":"before-meeting";
                string start=shortDeadline.Contains(id)?"late":"other";
                Add(partyResults,$"{o.Kind}/{start}/{state}/{ending}");
            }
            if(o.Kind==OutingKind.Raid&&step is "disbanded" or "engaged" or "completed" or "empty")
                foreach(int member in o.Members)raidEnded[member]=w.Tick;
            if(step=="leisure")
                foreach(int member in o.Members)if(raidEnded.TryGetValue(member,out long previousEnd)&&w.Tick-previousEnd<=Month){
                    Add(social,"raid-to-leisure-within-month");
                    Emit(w,member,"new-party",new{id,previousEnd,activity=o.Activity.ToString()});
                }
        }
        internal void FinishObservation(World w){
            foreach(int id in delays.Keys.ToArray())StopLate(w,id,"end-of-observation","");
            foreach(var j in jobs.Values.ToArray()){
                var a=w.Get(j.Person);
                string why=a==null?"dead-at-end":a.TaskMine==j.Site||a.QueueMine==j.Site||a.InMine==j.Site||
                    a.Cargo.Any(c=>c.Mine==j.Site)?"pending":"lost-contact";
                CloseJob(w,j,why);
            }
        }
        object Paths()=>new{adultMonths,months,skips,lowSkips,pausedPeople=paused.Count,
            flatSpans,flatPeople=slowActors.Count,moves,travel,lateStarts,latePeople=overdue.Count,appeals,
            robberies,robbers=robbing.Count,social,lateResults,partyResults,jobs=new{surveys,messages,hires,people=choosers.Count,settled,endings,sources,badChain}};
    }
}
