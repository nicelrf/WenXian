using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckSocialNature(Rules rules,Action<bool,string> check,string output){
        const int count=160,firstSeed=82101;
        var options=new Dictionary<string,double>(rules.Default){
            ["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["risk"]=0,["insight"]=0,["pillPrice"]=1000000
        };
        var names=Natures.Select((n,i)=>(n.Name,i)).ToDictionary(x=>x.Name,x=>x.i);
        BirthPlan Plan(int type=8,bool female=false)=>new(){
            Roots=1,Type=type,Goal=0,Woman=female,NatureIds=[names["质朴"]]
        };
        static void Tie(Actor a,Actor b,int like,int trust=30){
            a.Links[b.Id]=new(){Like=like,Trust=trust};b.Links[a.Id]=new(){Like=like,Trust=trust};a.PreviouslyMet(b);
        }
        using var summary=new StreamWriter(Path.Combine(output,"人际行为对照.csv"),false,System.Text.Encoding.UTF8);
        using var detail=new StreamWriter(Path.Combine(output,"人际逐种子.csv"),false,System.Text.Encoding.UTF8);
        summary.WriteLine("情境,统计动作,甲心性,乙心性,心性权重%,配对数,甲次数,乙次数,甲%,乙%,仅甲,仅乙,零权重不一致数");
        detail.WriteLine("情境,统计动作,种子,人物序号,人格,甲心性,乙心性,甲行动,乙行动");
        // Reset to the same world and assign natures only after all births.
        // Vary the type with the seed, keeping it fixed within each pair.
        var terrain=Region.Generate(418,0,64,64,pixels:Enumerable.Repeat((byte)Ground.Grass,4096).ToArray());
        void Pair(string scene,string action,string first,string second,Func<World,Actor,Actor,bool> decide,
            int site=0,bool children=false){
            int[] Ids(string s)=>s.Split('、').Select(x=>names[x]).ToArray();
            int[] left=Ids(first),right=Ids(second);
            var off=new Dictionary<string,double>(options){["natureWeight"]=0};
            int taken=0,other=0,leftOnly=0,rightOnly=0,errors=0;
            int id=0,type=0;
            bool Run(int seed,int[] ids,bool zero=false){
                var w=new World(seed,0,rules,zero?off:options,[terrain]){Tick=1};
                var p=w.SpawnOnLand(0,Plan((seed-firstSeed)%16));var q=w.SpawnOnLand(site,Plan(female:true));
                p.PreviouslyMet(q);p.ReconsiderRoad=q.ReconsiderRoad=true;
                if(children){
                    w.Marry(p,q);w.Marry(q,p);
                    var a=w.NewChild(p,q);var b=w.NewChild(p,q);
                    p=a;q=b;
                }
                id=p.Id;type=p.Type;p.NatureIds=ids;
                return decide(w,p,q);
            }
            for(int i=0;i<count;i++){
                int seed=firstSeed+i;
                bool a=Run(seed,left),b=Run(seed,right);
                if(a)taken++;if(b)other++;
                if(a&&!b)leftOnly++;if(!a&&b)rightOnly++;
                detail.WriteLine($"{scene},{action},{seed},{id},{Lore.Types[type]},{first},{second},{(a?1:0)},{(b?1:0)}");
                if(Run(seed,left,true)!=Run(seed,right,true))errors++;
            }
            summary.WriteLine(FormattableString.Invariant($"{scene},{action},{first},{second},{options["natureWeight"]},{count},{taken},{other},{100d*taken/count:F2},{100d*other/count:F2},{leftOnly},{rightOnly},{errors}"));
            summary.Flush();
            check(taken>other&&errors==0,$"{scene} · {action}  {first} {taken}/{count}，{second} {other}/{count}，关闭心性后差异 {errors}/{count}");
        }

        static bool Answer(World w,Actor a,Actor b){
            b.Act=Heal;b.Until=900;b.Friend=a.Id;
            a.Xp=w.Need(a)*.92;
            if(b.Site==a.Site){
                w.Forced(b,Heal);w.NotifyWound(b);w.Advance(1);
            }else{
                b.Mind.Rescuer=a.Id;b.Mind.Request=new(b.Id,a.Id,w.Tick,w.Tick+5,b.Site);
                w.Reindex();w.Advance(5);
                if(a.Act==Aid&&a.Moving)w.Advance(a.Until-w.Tick);
            }
            bool refusal=a.History.Any(x=>x.Type==Deed.TurnedAway);
            if(b.Mind.Tended==refusal||b.Mind.Request!=null||a.Alert!=null||
                (refusal?b.Until!=900:b.Until>=900))
                throw new Exception($"救护未落实或误记拒救 {w.Seed} {a.Temper.Name} {a.Act} {a.Why} {b.Mind.Tended} {refusal} {b.Until} {a.Alert} {b.Mind.Request}");
            return b.Mind.Tended;
        }
        Pair("异地求援","赶到疗伤","无私","自私",Answer,1);
        Pair("同地求援","停功救护","善良","邪恶",Answer);
        Pair("同遇冲突","赶到疗伤","善良、深沉、好胜","邪恶、贪婪、霸道",Answer,1);
        Pair("同为善良","赶到疗伤","善良、无私","善良、自私",Answer,1);
        Pair("同为邪恶","赶到疗伤","邪恶、重情","邪恶、薄情",Answer,1);
        Pair("受伤自处","传讯求援","依附","独立",(w,a,b)=>{
            a.Act=Heal;a.Until=900;a.Friend=b.Id;w.Forced(a,Heal);w.NotifyWound(a);
            return a.Mind.Request?.Helper==b.Id;
        },1);
        Pair("日常赴约","如期动身","守信","寡信",(w,a,b)=>{
            a.Goal=1;b.Until=4000;
            a.Friend=b.Id;b.Friend=a.Id;w.Attune(b,Keep,1);
            if(!w.SendLetter(a,b,a.Mind.Begin()))throw new Exception("应能传达拜帖");
            w.Advance(a.Until-w.Tick);
            if(a.Act==Keep&&a.Moving)return true;
            if(!a.Moving||a.Plan!=null||b.Plan!=null||!a.History.Any(x=>x.Type==Deed.Reneged))
                throw new Exception($"赴约未落实或误记失约 {w.Seed} {a.Act}");
            return false;
        },1);
        Pair("故友来信","接待来访","重情","薄情",(w,a,b)=>{
            a.Until=4000;a.Friend=b.Id;b.Friend=a.Id;w.Attune(b,Keep,1);
            if(!w.SendLetter(b,a,b.Mind.Begin()))throw new Exception("应能传达拜帖");
            w.Advance(b.Until-w.Tick);
            return a.Incoming?.Guest==b.Id&&b.Act==Keep;
        },1);
        Pair("故友在途","留下待客","守信","寡信",(w,a,b)=>{
            a.Goal=1;a.Until=4000;
            a.Friend=b.Id;b.Friend=a.Id;w.Attune(b,Keep,1);w.Attune(a,Keep,1);
            if(!w.SendLetter(b,a,b.Mind.Begin()))throw new Exception("应能传达拜帖");
            w.Advance(b.Until-w.Tick);w.Attune(a,Keep,0);
            if(b.Act!=Keep||!b.Moving)throw new Exception("来宾应在途中");
            w.Decide(a);
            if(a.Incoming!=null&&!a.Moving)return true;
            if(!a.Moving||b.Plan!=null||!a.History.Any(x=>x.Type==Deed.Reneged))
                throw new Exception($"主人失约应有事实 {w.Seed} {a.Act}");
            return false;
        },1);
        Pair("师门相召","启程归门","顺从","桀骜",(w,a,b)=>{
            int home=b.Site;w.PlaceAt(b,a.Site);
            if(!w.Apprentice(b,a,true))throw new Exception("师门相召前未能拜师");
            w.PlaceAt(b,home);w.Reindex();
            var m=new Invitation(b.Id,a.Id,b.Site,w.Tick,"凝神吐纳",Purpose:Summon);
            b.Act=Summon;b.Invitation=a.Incoming=m;w.AnswerJoint(b,m);
            return a.Act==Keep&&a.Moving;
        },1);
        Pair("受邀探遗","结伴启程","依附","独立",(w,a,b)=>{
            var maker=w.SpawnOnLand(2,Plan());w.SeedHistoricalArt(maker);w.Die(maker,"寿尽");
            var m=new Invitation(b.Id,a.Id,maker.Site,w.Tick,"凝神吐纳",Purpose:Invite,Art:0);
            b.Act=Invite;b.Invitation=a.Incoming=m;w.AnswerJoint(b,m);
            return a.Act==Keep&&a.Moving&&b.Act==Invite&&b.Moving;
        },1);
        Pair("收徒","结为师徒","无私","自私",(w,a,b)=>w.Apprentice(a,b,false));
        Pair("投师","拜入师门","顺从","桀骜",(w,a,b)=>w.Apprentice(b,a,false));
        Pair("师门传法","长徒先学成","公正","偏私",(w,a,b)=>{
            var junior=w.SpawnOnLand(0,Plan());w.Apprentice(a,b,true);w.Apprentice(a,junior,true);
            w.SeedHistoricalArt(a);a.Links[junior.Id].Like=w.Pick(101);
            w.Attune(a,Teach,1);w.Decide(a);
            if(a.Act!=Teach)throw new Exception("授业条件应已具备");
            w.CompleteLesson(a);
            if(b.Arts.Count+junior.Arts.Count!=1)throw new Exception("应仅传一人");
            return b.Arts.Count==1;
        });
        Pair("同为霸道","长徒先受业","霸道、公正","霸道、偏私",(w,a,b)=>{
            var junior=w.SpawnOnLand(0,Plan());w.Apprentice(a,b,true);w.Apprentice(a,junior,true);
            w.SeedHistoricalArt(a);a.Links[junior.Id].Like=w.Pick(101);
            w.Attune(a,Teach,1);w.Decide(a);
            return b.Act==Learn;
        });
        Pair("后辈抢先求授","请后辈稍候","公正","偏私",(w,a,b)=>{
            var junior=w.SpawnOnLand(0,Plan());w.Apprentice(a,b,true);w.Apprentice(a,junior,true);
            w.SeedHistoricalArt(a);a.Links[junior.Id].Like=w.Pick(101);
            junior.ReconsiderRoad=true;w.Attune(junior,Learn,1);w.Decide(junior);
            if(junior.Act==Learn)return false;
            if(junior.Mind.Failure[(int)Learn]!=(byte)Inhibit.WaitingTurn||a.Act==Teach||
                b.Act==Learn||junior.Arts.Count!=0||b.Arts.Count!=0)
                throw new Exception("暂候不得视为已授业");
            return true;
        });
        Pair("师父偏授他人","记下偏授之怨","狭隘","宽厚",(w,a,b)=>{
            var junior=w.SpawnOnLand(0,Plan());w.Apprentice(b,a,true);w.Apprentice(b,junior,true);
            w.SeedHistoricalArt(b);b.Links[junior.Id].Like=95;
            w.Attune(b,Teach,1);w.Decide(b);
            if(junior.Act!=Learn)throw new Exception("偏授情境应已发生");
            return a.Ties?.Cases?.Any(x=>x.Cause==Offense.Favored)==true;
        });
        Pair("师门托付","应承追索","深沉、忠义","虚伪、势利",(w,a,b)=>{
            var target=w.SpawnOnLand(0,Plan());w.Apprentice(b,a,true);
            a.Links[b.Id].Like=w.Pick(101);Tie(a,target,w.Pick(101));
            var d=new Dispute{Target=target.Id,Cause=Offense.Assault,Origin=w.Tick,Known=w.Tick};
            w.HearWish(a,b.Id,d,"当面受嘱");
            return d.State==Response.Pledged;
        });
        Pair("师友示警","联名相助","忠义","势利",(w,a,b)=>{
            var target=w.SpawnOnLand(0,Plan());Tie(a,b,50);
            w.Resent(b,target,Offense.Assault,w.Tick,b.Site,-1);
            var d=b.Ties!.Cases![0];d.Asked=true;w.HearWarning(a,b.Id,d);
            return d.Support==a.Id;
        });
        Pair("当面叙旧","结成挚友","坦荡","深沉",(w,a,b)=>{
            Tie(a,b,w.I("friendLike")-1-w.Pick(11));b.Links[a.Id].Like=100;
            w.Social(a,b,true);return w.IsCloseFriend(a,b.Id);
        });
        Pair("挚友与仇人交好","仍视为挚友","宽厚","狭隘",(w,a,b)=>{
            var friend=w.SpawnOnLand(0,Plan());Tie(a,friend,90+w.Pick(11));Tie(b,friend,98);
            w.Resent(a,b,Offense.Assault,w.Tick,a.Site,-1);w.TellFriendship(a,friend);
            return w.IsCloseFriend(a,friend.Id);
        });
        Pair("亲遭袭击","主动和解","宽厚","狭隘",(w,a,b)=>{
            w.Resent(a,b,Offense.Assault,w.Tick,a.Site,-1);w.Decide(a);return a.Act==Reconcile;
        });
        Pair("势弱追问","暂忍勤修","忍让","刚烈",(w,a,b)=>{
            w.Promote(b,true);w.Resent(a,b,Offense.Assault,w.Tick,a.Site,-1);
            var d=a.Ties!.Cases![0];w.ResolveDispute(a,d,Revenge);return d.State==Response.Deferred;
        });
        static void Seat(World w,Actor a,Actor b,bool rich=true){
            w.Tick=100;b.Until=500;b.Act=Meditate;
            var map=w.Maps[0];
            int cell=Enumerable.Range(0,map.Cells.Length).First(c=>map.OpenGround(c)&&
                (map.Qi(c,w.Tick)>=1.15)==rich&&!w.PassageCell(0,c));
            int spot=w.Locate(0,cell);
            w.PlaceAt(a,spot);w.PlaceAt(b,spot);w.Groups();
            a.Xp=w.Need(a)*.94;b.Xp=w.Need(b)*.96;
            w.Attune(a,Meditate,1);
        }
        // A previously eligible target can become unavailable before the decision runs.
        void Protected(string reason,Action<World,Actor,Actor> change){
            var w=new World(firstSeed,0,rules,options,[terrain]){Tick=1};
            var a=w.SpawnOnLand(0,Plan());var b=w.SpawnOnLand(0,Plan(female:true));
            a.PreviouslyMet(b);Seat(w,a,b);
            var frame=new MindFrame();w.Observe(a,frame);
            if(frame.Partner!=b.Id||!frame.Available(Meditate))throw new Exception("争位前应能相见并吐纳");
            change(w,a,b);ulong state=w.State;long until=b.Until;
            check(!w.ContestSeat(a,frame)&&w.State==state&&!b.Mind.Interrupted&&until==b.Until&&
                b.Ties?.Cases==null&&a.History.All(f=>f.Type!=Deed.Contest),reason+"不触发争位或消耗随机数");
        }
        Protected("灵气不足",(w,a,b)=>Seat(w,a,b,false));
        Protected("同址相隔过远",(w,a,b)=>{
            var map=w.Maps[0];
            int far=(w.Cell(b.Site)+map.Width/2)%map.Cells.Length;
            (b.X,b.Y)=map.Point(far);
            if(w.InConversation(a,b))throw new Exception("应已离开交谈范围");
        });
        Protected("附身中",(w,a,b)=>{if(!w.Possess(a))throw new Exception(w.PossessionNote);});
        Protected("私人洞府内",(w,a,b)=>{
            w.Marry(a,b);w.Marry(b,a);
            var cave=new Cave{Site=b.Site};w.Caves.Add(b.Site,cave);w.Own(b,cave,"安家");
            if(!w.InConversation(a,b)||w.IndoorAt(a)==null)throw new Exception("道侣应在同一间洞府");
        });
        Pair("临近破境","争占吐纳之地","霸道","谦和",(w,a,b)=>{
            Seat(w,a,b);w.Decide(a);
            return b.Mind.Interrupted&&b.Ties?.Cases?.Any(x=>x.Cause==Offense.Sabotaged)==true;
        });
        Pair("遭人追问","当面致歉","仁慈","残暴",(w,a,b)=>{
            w.Resent(b,a,Offense.Assault,w.Tick,b.Site,-1);
            var d=b.Ties!.Cases![0];w.ResolveDispute(b,d,Revenge);return d.State==Response.Forgiven;
        });
        Pair("拒分后索还","补授旧法","公正","偏私",(w,a,b)=>{
            w.SeedHistoricalArt(a);w.Resent(b,a,Offense.Refused,w.Tick,b.Site,0);
            var d=b.Ties!.Cases![0];w.ResolveDispute(b,d,Revenge);
            return d.State==Response.Paid&&b.Arts.Contains(0);
        });
        Pair("相互倾慕","应允结缘","重情","薄情",(w,a,b)=>{
            Tie(a,b,55);w.ChooseFamily(b,new(){CompanionId=a.Id,Choice=Court});
            return a.Family?.Mate==b.Id&&b.Family?.Mate==a.Id;
        });
        Pair("道侣商议","共同育儿","重情","薄情",(w,a,b)=>{
            Tie(a,b,55);w.Marry(a,b);w.Marry(b,a);w.Tick=w.NextChild(a.Family!);
            w.ChooseFamily(b,new(){CompanionId=a.Id,Choice=Raise});
            return a.Family!.Children.Count==1&&b.Family!.Children.Count==1;
        });
        Pair("当地无人监护","接养幼童","无私","自私",(w,a,b)=>{
            var c=w.SpawnOnLand(0,Plan());w.Marry(b,c);w.Marry(c,b);
            var child=w.NewChild(b,c);b.Act=c.Act=Retreat;
            b.Wards!.Remove(child);child.Guardian=0;w.SeekGuardian(child);
            return child.Guardian==a.Id;
        });
        Pair("同龄相处","结伴玩耍","坦荡","深沉",(w,a,b)=>{
            w.Tick+=(w.I("playAge")+1)*Year;w.ChildrenAtHome();return a.Playmate==b.Id&&b.Playmate==a.Id;
        },children:true);
        foreach(int extreme in new[]{0,100}){
            var cfg=new Dictionary<string,double>(options){["accept"]=extreme,["consent"]=extreme,["consentChild"]=extreme};
            var w=new World(firstSeed,0,rules,cfg){Tick=1};
            var a=w.SpawnOnLand(0,Plan());var b=w.SpawnOnLand(0,Plan(female:true));
            a.NatureIds=b.NatureIds=[names[extreme==0?"重情":"薄情"]];
            Tie(a,b,100,100);
            bool expected=extreme==100;
            check(w.Agrees(a,b,Court)==expected&&w.Agrees(a,b,Raise)==expected&&w.Apprentice(a,b,false)==expected,
                $"应允结缘、育子、收徒保留规则边界 {extreme}%");
        }
    }
}
