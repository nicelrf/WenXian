namespace WenXian.Sim;

public sealed partial class World {
    sealed partial class BehaviorLog {
        // An expedition begins at an actual choice or assignment. Registration
        // without either is kept as unattributed. Never join by coordinates alone.
        readonly Dictionary<int,Job> jobs=[];
        readonly Dictionary<string,int> surveys=[],messages=[];
        internal void Survey(World w,Actor p,bool local,bool following,bool skip,uint roll){
            string scope=local?"local":following?"following":"other";
            Add(surveys,$"{p.Rank}/{scope}");
            if(Detail(p))Emit(w,p.Id,"ore-survey",new{p.Rank,local,following,skip,draw=roll%100,known=p.Prospects.Count});
        }
        internal void Inquiry(World w,Actor p,Actor peer,MineNews news){
            Add(messages,$"{p.Rank}/{news.Grade}");
            Emit(w,p.Id,"ore-mail",new{p.Rank,sender=peer.Id,news.Site,news.Grade,news.Seen});
        }
        // Keep delivery feasibility and path failure combined: repeating Next
        // here would warm route caches. This is a label for the last observed gate.
        static string Filter(World w,Actor p,OreOption t,bool forced){
            if(t.Step=="scored")return "scored";
            if(t.Step=="yield")return "nonpositive-yield";
            if(t.Step=="capacity")return "occupied";
            var n=t.News;
            if(n.Mouth<0)return "no-known-door";
            if(w.MemberOf(p) is {} s&&!n.Flags.Contains(s.Site)&&!(forced&&n.Flags.Length==0))return "rights";
            if(!w.Mines.TryGetValue(n.Site,out var m))return "gone";
            if(m.Remaining<=0)return "depleted";
            if(m.Banned.Contains(p.Id))return "banned";
            if(m.Mouth<0)return "closed";
            return "delivery-or-route";
        }
        sealed class Job(Actor p,Mine m,string source,long start,object facts){
            internal readonly int Person=p.Id,Site=m.Site;
            internal readonly string Source=source;
            internal readonly long Start=start;
            internal readonly object Facts=facts;
            internal long? Move,Due,Queue,Work,Exit,Delivered;
            internal int? Gross,Wage,Kept,Share;
        }
        void BeginJob(World w,Actor a,Mine m,string source,int? pressure,OreOption[] options){
            if(jobs.TryGetValue(a.Id,out var prior))CloseJob(w,prior,"superseded");
            var sect=w.MemberOf(a);
            bool own=sect!=null&&m.Flags.Contains(sect.Site);
            var higher=options.Where(t=>t.News.Grade>m.Grade&&t.Step=="scored").ToArray();
            var blocked=options.Where(t=>t.News.Grade>m.Grade&&t.Step!="scored")
                .Select(t=>new{t.News.Site,t.News.Grade,reason=Filter(w,a,t,source=="duty")}).ToArray();
            var facts=new{a.Rank,a.Site,a.Home,a.End,a.Stones,a.Xp,pressure,grade=m.Grade,m.Mouth,a.TaskMine,
                remote=m.Mouth>=0&&w.Area[a.Site]!=w.Area[m.Mouth],own,sect=sect?.Id,leader=sect?.Leader==a.Id,power=w.Power(a),
                known=options.Length,scored=options.Count(t=>t.Step=="scored"),better=higher.Length,blocked,underGuard=m.Guards.Count,controlled=w.IsPossessed(a),
                // Live defensive capacity is for the auditor. The actor may have only flag names and an old quote.
                betterSites=higher.Select(t=>{
                    var ore=w.Mines[t.News.Site];
                    return new{ore.Site,ore.Grade,t.Score,t.Income,mouth=t.News.Mouth,ore.Quote,
                        knownFlags=t.News.Flags,liveFlags=ore.Flags.ToArray(),guards=ore.Guards.ToArray(),
                        livePower=ore.Flags.Where(w.Sects.ContainsKey).Sum(site=>w.SectPower(w.Sects[site]))};
                }).ToArray()};
            jobs[a.Id]=new Job(a,m,source,w.Tick,facts);
            hires++;choosers.Add(a.Id);Add(sources,source);
        }
        void JobStage(World w,Actor a,Mine m,string stage){
            if(stage is "order" or "order-guard" or "order-seize"){
                BeginJob(w,a,m,stage,null,[]);
                return;
            }
            if(stage is not ("queue" or "work" or "full" or "on-guard"))return;
            if(!jobs.TryGetValue(a.Id,out var j)||j.Site!=m.Site){
                BeginJob(w,a,m,"unattributed",null,[]);j=jobs[a.Id];
            }
            if(stage=="queue")j.Queue=w.Tick;
            if(stage=="work")j.Work=w.Tick;
            if(stage is "full" or "on-guard")CloseJob(w,j,stage);
        }
        void JobPay(World w,Actor a,Mine m,int gross,int due,int wage,int theft){
            if(!jobs.TryGetValue(a.Id,out var j)||j.Site!=m.Site){badChain++;return;}
            j.Gross=gross;j.Share=due;j.Wage=wage;j.Kept=theft;j.Exit=w.Tick;
            if(a.Employer<0)CloseJob(w,j,"independent",gross-due+theft);
            else if(due+wage==0)CloseJob(w,j,"no-output",0);
        }
        void JobDeliver(World w,Actor a,Cargo load){
            if(!jobs.TryGetValue(a.Id,out var j)||j.Site!=load.Mine||j.Exit==null)return;
            j.Delivered=w.Tick;
            CloseJob(w,j,"paid",load.Wage);
        }
        void CloseJob(World w,Job j,string outcome,int? amount=null){
            jobs.Remove(j.Person);Add(endings,outcome);
            if(amount.HasValue){
                settled++;
                if(j.Queue==null||j.Work==null||j.Exit==null||j.Start>j.Queue||j.Queue>j.Work||
                    j.Work>j.Exit||j.Exit>w.Tick||j.Delivered!=null&&j.Delivered<j.Exit)badChain++;
            }
            Emit(w,j.Person,"ore-trip",new{j.Site,j.Source,j.Start,j.Facts,j.Move,j.Due,j.Queue,j.Work,
                j.Exit,j.Delivered,j.Gross,j.Share,j.Wage,j.Kept,outcome,amount,
                toQueue=j.Queue-j.Start,wait=j.Work-j.Queue,inMine=j.Exit-j.Work,
                delivery=j.Delivered-j.Exit,total=amount.HasValue?w.Tick-j.Start:(long?)null});
        }
    }
}
