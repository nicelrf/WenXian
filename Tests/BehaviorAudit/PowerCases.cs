namespace WenXian.Sim;

public sealed partial class World {
    internal sealed partial class BehaviorAudit {
        (World world,Actor scout,Mine[] mines,Actor[] guards) MiningMission(int nearRank){
            const int n=128,at=64*n+38;
            var w=Field(maps:[Grass(714,0,n,(at+16,2),(at+31,2))]);
            var court=Found(w,at,2);var chief=w.Get(court.Leader)!;
            var scout=Person(w,at,2);
            Require(w.Admit(court,scout),"出征弟子未能加入宗门 "+w.AdmissionBlock(court,scout));
            var mines=w.Mines.Values.OrderBy(m=>w.Distance(court.Site,m.Site)).ToArray();
            Actor[] guards=[w.Get(Found(w,22*n+90).Leader)!,w.Get(Found(w,104*n+88).Leader)!];
            for(int i=0;i<2;i++){
                var g=guards[i];var m=mines[i];w.PlaceAt(g,m.Mouth);
                Require(w.RaiseFlag(g,m),"守方未能立旗");
                m.Guards.Add(g.Id);m.WatchUntil[g.Id]=Year;
            }
            var state=w.State;
            while(guards[0].Rank<nearRank)w.Promote(guards[0],true);
            // Same roll sequence for the alternatives. Repeated calls only obtain a
            // positive assignment, never an estimate of its frequency in natural play.
            w.State=state;
            Know(w,chief,mines);Know(w,scout,mines);
            court.Intel.Clear();
            foreach(var m in mines)w.Broadcast(court,w.MineObservation(m),false);
            int pass=0;
            for(;pass<32&&scout.TaskMine<0;pass++)w.GovernMines(court,chief);
            Record(new{w.Seed,pass,nearRank,scout.TaskMine,scout.Seize,scout.Guard,scout.Id,might=w.Might(scout),
                mines=mines.Select((m,i)=>new{m.Site,m.Grade,guard=guards[i].Id,rank=guards[i].Rank,might=w.Might(guards[i]),distance=w.Distance(court.Site,m.Site)})});
            return(w,scout,mines,guards);
        }
        void PowerCases(){
            RunCase("P01","境界、抽成与矿品的取舍",()=>{
                const int n=128,at=64*n+40;
                (int grade,double ratio) PickGrade(int rank,int quote,int dx){
                    var w=Field(maps:[Grass(714,0,n,(at-4,0),(at+dx,2))]);
                    var ore=w.Mines.Values.Single(m=>m.Grade==2);
                    var low=w.Mines.Values.Single(m=>m.Grade==0);
                    var owner=Found(w,n*25+26);
                    var holder=w.Get(owner.Leader)!;
                    w.PlaceAt(holder,ore.Mouth);
                    Require(w.RaiseFlag(holder,ore),"高品矿未立旗");
                    ore.Quote=quote;
                    var p=Person(w,at,rank);p.Stones=0;
                    Know(w,p,low,ore);
                    var decision=ChooseMine(w,p);
                    Require(decision.Options.Length==2&&decision.Options.All(t=>t.Step=="scored")&&p.Moving,"没有同时比较次品与上品并启程");
                    var cheap=decision.Options.Single(t=>t.News.Site==low.Site);
                    var rich=decision.Options.Single(t=>t.News.Site==ore.Site);
                    double ratio=rich.Score/cheap.Score;
                    var grade=w.Mines[decision.Selected!.Value].Grade;
                    Record(new{w.Seed,rank,quote,dx,grade,ratio,decision,p.Type,nature=p.Temper.Name,
                        power=w.Power(p),owner=w.SectPower(owner),actualMode=p.Mode.ToString(),p.Until});
                    return(grade,ratio);
                }
                var weak=PickGrade(0,50,28);
                var strong=PickGrade(2,50,28);
                var light=PickGrade(2,10,28);
                var close=PickGrade(2,50,4);
                Require(light.grade==2&&close.grade==2,"低抽成或等距离对照没有转向上品");
                Inspect(weak.grade==0&&strong.grade==0&&Math.Abs(weak.ratio-strong.ratio)<1e-8,
                    "境界从炼气变到结丹，计价倍数完全抵消。对方只一名筑基，仍只比较照价交款和换矿，没有竞争方案。",
                    "境界变化改变了相对排序或选择。");
            });
            RunCase("P02","强势散修能否取得弱者控制的极品矿",()=>{
                bool Attempt(bool member,int rival){
                    var (w,m,p,g,owner)=Contested(2,rival,member);
                    double attacker=w.Might(p),defender=w.Might(g);
                    Require(p.Site==m.Mouth&&g.Site==m.Mouth&&Free(p)&&m.Remaining>0&&m.Guards.Contains(g.Id),"夺矿前提不成立");
                    bool taken=w.RaiseFlag(p,m,true);
                    bool challenged=p.Encounter!=null;
                    if(!member&&!taken&&!challenged)
                        Require(w.QueueShift(p,m,true),"散修对照未能在同一座矿按价登记");
                    Record(new{member,rival,attacker,defender,w.Seed,p.Id,defending=g.Id,ownerSize=owner.Roster.Count,taken,challenged,
                        p.QueueMine,m.Quote,flags=m.Flags.ToArray()});
                    if(rival==1)Require(attacker>defender/.7,"未构成明显实力优势");
                    return taken||challenged;
                }
                bool independent=Attempt(false,1);
                bool member=Attempt(true,1);
                bool strongRival=Attempt(false,3);
                Require(member,"宗门一方没有能够夺矿的阳性对照");
                Inspect(!independent&&!strongRival,"同为结丹、面对同一名筑基守卫。有宗门能换旗，散修只能议价开工或离开，强弱都没有个人夺矿入口。","可按实力和身份选择竞争或回避。");
            });
            RunCase("P03","宗门派谁争哪一座矿，是否考虑守方实力",()=>{
                (bool left,bool seized) Assign(bool reinforce){
                    var (w,scout,mines,guards)=MiningMission(reinforce?3:1);
                    var g1=guards[0];var g2=guards[1];
                    Require(scout.TaskMine>=0&&w.Might(scout)>w.Might(g2)&&reinforce==(w.Might(g1)>w.Might(scout)),"未形成有效强弱和派遣对照");
                    return(scout.TaskMine==mines[0].Site,scout.Seize);
                }
                var weak=Assign(false);
                var strong=Assign(true);
                Inspect(weak.left&&strong.left&&weak.seized&&strong.seized,
                    "只把近矿守卫从筑基升到元婴，目标和派令不变。矿讯不含守方战力，需区分没侦察与侦察也记不住。","守卫实力影响了出征安排。");
            });
        }
    }
}
