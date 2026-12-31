using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckBehavior(Rules rules,Action<bool,string> check,string output){
        CheckDisabledNatures(rules,check);
        CheckBargains(rules,check,output);
        CheckLives(rules,check,output);
    }
    static void CheckDisabledNatures(Rules rules,Action<bool,string> check){
        var options=new Dictionary<string,double>(rules.Default){["visitors"]=0,["natureWeight"]=0};
        var w=new World(418,0,rules,options);
        var p=w.SpawnOnLand(0,new BirthPlan{Goal=2,Roots=1,NatureIds=[HeartId("独立")]});
        p.Bag.Pills=w.PillCount(p);
        (bool Ready,byte Priority) Dose(){
            var frame=new MindFrame();
            w.Observe(p,frame);
            return (frame.Pill,frame.Priority[(int)Retreat]);
        }
        var independent=Dose();
        p.NatureIds=[HeartId("洒脱")];
        check(independent.Ready&&Dose()==independent,"0% nature leaves the next pill-course priority unchanged");
        w.Apply(rules,rules.Default);
        check(Dose().Priority<independent.Priority,"restoring nature influence restores the carefree pill-course preference");

        p.Stones=1000;p.Goal=0;
        p.NatureIds=[HeartId("淡泊")];
        check(!w.FoundingMotive(p),"a wealthy cultivator without a founding motive does not start a court");
        p.NatureIds=[HeartId("进取")];
        check(w.FoundingMotive(p),"initiative can be a founding motive when nature is enabled");
        w.Apply(rules,options);
        check(!w.FoundingMotive(p),"0% nature removes initiative as a standalone founding motive");
        p.Goal=3;
        check(w.FoundingMotive(p),"a teaching aspiration can still motivate a court at 0%");

        p.NatureIds=[HeartId("邪恶")];
        int years=w.StudyYears(p,SecretArt.Yin);
        p.NatureIds=[HeartId("善良")];
        check(w.StudyYears(p,SecretArt.Yin)==years,"0% nature gives the same new study time for opposing dispositions");
        var copy=Storage.Decode(Storage.Encode(w),rules);
        check(copy.NatureWeight==0&&copy.Get(p.Id)!.Temper.Name=="善良"&&copy.StudyYears(copy.Get(p.Id)!,SecretArt.Yin)==years,
            "0% and the original disposition survive a save and load");

        string[] first=["邪恶","洒脱","进取"];
        string[] second=["善良","执着","淡泊"];
        World Start(string[] natures){
            var world=new World(187,0,rules,options,[Region.Generate(187,0,96,96)]);
            for(int i=0;i<36;i++){
                var actor=world.Spawn(world.Locate(0,world.Maps[0].FindLand(i*211)),new BirthPlan{NatureIds=[HeartId(natures[i%3])]});
                if(i%6==0)world.Promote(actor,true);
            }
            return world;
        }
        var left=Start(first);var right=Start(second);
        for(int i=0;i<12;i++){
            left.Advance(Year);right.Advance(Year);
            check(left.State==right.State&&left.People.Select(Behavior).SequenceEqual(right.People.Select(Behavior))&&
                left.Past.Keys.Order().SequenceEqual(right.Past.Keys.Order()),$"0% world behavior matches with opposite dispositions in year {i+1}");
        }
        static object Behavior(Actor p)=>new{p.Id,p.Goal,p.Act,p.Site,p.Home,p.Target,p.Until,p.Rank,p.Xp,p.Stones,p.Friend,p.Beloved,p.Teacher};
    }
    static void CheckBargains(Rules rules,Action<bool,string> check,string output){
        using var csv=new StreamWriter(Path.Combine(output,"分法与承诺.csv"),false,new System.Text.UTF8Encoding(true));
        csv.WriteLine("场景,人格,心性,心性占比,试验数,实际分享,实际分享率%,平均分享概率%,最低概率%,最高概率%");
        int[] giving=[1,4,6],taking=[0,2,7];
        double Scenario(string label,int[] ids,int n=256,int type=8,int weight=40,Terms terms=Terms.Unspecified,
            bool rival=false,bool enemy=false,bool joint=false){
            int shares=0,total=0;double sum=0,min=1,max=0;
            for(int seed=1;seed<=n;seed++){
                var w=new World(seed,0,rules,new(rules.Default){["natureWeight"]=weight});
                var maker=w.SpawnOnLand();w.SeedHistoricalArt(maker);w.Die(maker,"寿尽");
                var a=w.SpawnOnLand(0,new BirthPlan{Type=type,Goal=0,Roots=1,NatureIds=ids});
                var b=w.SpawnOnLand(0,new BirthPlan{Type=1,Goal=rival?0:1,Roots=1});
                a.Links[b.Id]=new(){Like=enemy?-65:60,Trust=enemy?-65:60};b.Links[a.Id]=new(){Like=60,Trust=60};
                if(joint){
                    var offer=w.Offer(a,b);w.Reward(b,Keep);w.Reward(a,Invite);w.Examine(a,b,w.Laws[0],offer);
                    if(!a.Arts.Contains(0))continue;
                }else w.Divide(a,b,w.Laws[0],terms,true);
                var f=a.Mind.Recent[0];
                double p=f.Probability(Share);
                if(!f.Contextual||!f.Rolled||f.Choice is not (Share or Hoard)||b.Arts.Contains(0)!=(f.Choice==Share)||
                    !a.Arts.Contains(0)||w.Laws[0].Holders!=(f.Choice==Share?2:1)||
                    Math.Abs(p+f.Probability(Hoard)-1)>1e-7||(f.Draw/1000000d<p)!=(f.Choice==Share))
                    throw new Exception($"bad choice {type} {seed}");
                if(seed==1&&terms==Terms.Together){
                    w.Apply(rules,new(w.Config){["natureWeight"]=100});
                    var copy=Storage.Decode(Storage.Encode(w),rules);
                    var q=copy.Get(a.Id)!.Mind.Recent[0];
                    if(!q.Rolled||q.DivisionTerms!=terms||q.NatureWeight!=weight||p!=q.Probability(Share)||
                       q.Preference(Share,copy.Get(a.Id)!)!=f.Preference(Share,a))throw new Exception("lost contract");
                }
                total++;if(f.Choice==Share)shares++;
                sum+=p;min=Math.Min(min,p);max=Math.Max(max,p);
            }
            if(total<n*.4)throw new Exception("not enough joint decisions");
            csv.WriteLine(FormattableString.Invariant($"{label},{Types[type]},{NatureProfile.Combine(ids).Name},{weight},{total},{shares},{100d*shares/total:F2},{100*sum/total:F2},{100*min:F2},{100*max:F2}"));
            return sum/total;
        }
        var kind=Scenario("原场景",giving,2048);
        var selfish=Scenario("原场景",taking,2048);
        check(kind is >=.85 and <=.95&&selfish is >=.05 and <=.15,$"2048 pairs, mean share probabilities {kind:P2} vs {selfish:P2}");
        var both=Scenario("双项",[1,4]);
        var good=Scenario("单项",[6]);var conflicted=Scenario("分歧",[0,6]);var greedy=Scenario("单项",[0]);
        check(kind>both&&both>good&&good>conflicted&&conflicted>greedy&&greedy>selfish,"both cooperation and conflicting self-interest have graded effects");
        for(int t=0;t<16;t++){
            double x=Scenario("十六人格",giving,128,t),y=Scenario("十六人格",taking,128,t);
            check(x>.80&&y<.20,$"{Types[t]} distinguishes generosity and self-interest");
        }
        double vow=Scenario("预先约定",[22],terms:Terms.Together);
        double betray=Scenario("预先约定",[23],terms:Terms.Together);
        check(vow>betray+.50&&vow>.88,"a real promise engages fidelity, historical weights survive a settings change");
        double urgent=Scenario("同境竞争",giving,rival:true);
        double danger=Scenario("竞争且敌对",giving,rival:true,enemy:true);
        check(danger<urgent&&urgent<kind,"a credible threat and an aligned ambition affect willingness to teach");
        check(Scenario("不计心性",giving,128,weight:0)==Scenario("不计心性",taking,128,weight:0),"no hidden nature bonus when disabled");
        check(Scenario("共同参悟与自行议约",giving,512,joint:true)>Scenario("共同参悟与自行议约",taking,512,joint:true)+.50,
            "actual joint exploration, terms offered before the art is known, distinct outcomes");
    }
    static void CheckLives(Rules rules,Action<bool,string> check,string output){
        using var csv=new StreamWriter(Path.Combine(output,"日常与交战.csv"),false,new System.Text.UTF8Encoding(true));
        csv.WriteLine("行为,心性甲,心性乙,每组试验数,甲次数,乙次数,甲占比%,乙占比%");
        int[] roam=[32,34,41],home=[3,18,37],bold=[26,28,38],mild=[13,27,29],kind=[1,6,8],cruel=[0,7,9];
        World Start(int seed)=>new(seed,0,rules,new(rules.Default){["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["risk"]=0},
            [Region.Generate(seed,0,64,64,pixels:Enumerable.Repeat((byte)Ground.Grass,64*64).ToArray())]);
        Actor Build(World w,int[] ids,int goal=1){
            var a=w.SpawnOnLand(0,new BirthPlan{Type=8,Roots=1,Goal=goal,NatureIds=ids});
            // Isolate the first weighted decision from housing and income errands.
            a.ReconsiderRoad=true;return a;
        }
        void Pair(string label,int[] x,int[] y,Func<World,int[],bool> fn,int trials=256){
            int u=0,v=0;
            for(int seed=1;seed<=trials;seed++){
                if(fn(Start(seed),x))u++;
                if(fn(Start(seed),y))v++;
            }
            csv.WriteLine(FormattableString.Invariant($"{label},{NatureProfile.Combine(x).Name},{NatureProfile.Combine(y).Name},{trials},{u},{v},{u*100d/trials:F2},{v*100d/trials:F2}"));
            csv.Flush();
            check(u>v&&u>0,$"{label} {u}/{trials} vs {v}/{trials}");
        }
        Pair("入世志向为踏遍山河",roam,home,(w,ids)=>Build(w,ids,-1).Goal==1,512);
        Pair("首次决断远游",roam,home,(w,ids)=>{
            var a=Build(w,ids);w.Advance(Month);
            return a.Mind.Recent.FirstOrDefault()?.Choice==Wander&&a.Moving;
        },512);
        Pair("首次决断打坐",[13,36,40],[16,28,41],(w,ids)=>{
            var a=Build(w,ids,0);w.Advance(Month);
            return a.Act==Meditate;
        },512);
        Pair("与同伴论道",[12,16,18],[13,19,34],(w,ids)=>{
            var a=Build(w,ids,2);Build(w,[34]).Until=Year;w.Advance(Month);
            return a.Act==Talk;
        },512);
        Pair("与好友分享山野情报",[1,12,15],[0,13,14],(w,ids)=>{
            var land=Enumerable.Repeat((byte)Ground.Grass,64*64).ToArray();
            var wild=new World(w.Seed,0,rules,new(w.Config),[Region.Generate(418,0,64,64,pixels:land)]);
            var a=wild.SpawnAt(0,2060,new BirthPlan{Type=8,Goal=1,Roots=1,NatureIds=ids});
            var b=wild.SpawnAt(0,2060);a.Links[b.Id]=new(){Like=60,Trust=60};a.PreviouslyMet(b);
            var news=new Sighting(0,4000,1.4,wild.Tick);
            a.Sights.Clear();b.Sights.Clear();
            wild.Remember(a,news);wild.ShareField(a,b,true);
            return b.Sights.Values.Contains(news);
        },128);
        Pair("响应落水呼救并送回岸边",kind,cruel,(w,ids)=>{
            const int side=64,cell=32*side+32;
            var land=Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray();
            var world=new World(w.Seed,0,rules,new(w.Config){["swordRange"]=20},[Region.Generate(418,0,side,side,pixels:land)]);
            var victim=world.SpawnAt(0,cell);
            var pilot=world.SpawnAt(0,cell+5,new BirthPlan{Type=8,Goal=1,Roots=1,NatureIds=ids});
            world.GiveSword(pilot);pilot.Until=Year;
            var pool=(byte[])land.Clone();
            // Make the launch point the only nearest landing. A helper on the
            // opposite shore otherwise spends the test interval walking there.
            for(int j=0;j<pool.Length;j++)if(j!=cell+5&&world.Maps[0].DistanceSquared(j,cell)<=25)pool[j]=0;
            world.Reshape(0,pool);victim.Water!.Health=5000;
            if(victim.Water.Shore!=cell+5||world.Cell(pilot.Site)!=cell+5)throw new Exception("unexpected bank");
            // The speed of a flying sword follows the pilot's running pace.
            // Exclude swimming to shore, and count only a completed rescue.
            victim.Water.Stamina=0;
            world.Advance(1);
            if(victim.Rescue is not {} lift||lift.Helper!=pilot.Id)return false;
            world.Advance(lift.Land-world.Tick);
            return world.Get(victim.Id)!=null&&victim.Water==null&&victim.Rescue==null&&
                victim.History.Any(f=>f.Other==pilot.Id&&f.Tag==FactTag.Saved);
        },64);
        Pair("论道后主动切磋",bold,mild,(w,ids)=>{
            w.Config["sparRate"]=30;var a=Build(w,ids);var b=Build(w,[34]);
            w.SparAfterTalk(a,b);return a.Encounter?.Motive==DuelMotive.Spar;
        });
        Pair("作祟后争财",cruel,kind,(w,ids)=>{
            w.Config["harmChance"]=10;w.Config["raidRate"]=50;
            var a=Build(w,ids);var b=Build(w,[34]);b.Stones=100;a.Demon=10;
            w.YieldToMalice(a,a.Mind.Begin());return a.Encounter?.Motive==DuelMotive.Wealth;
        });
        Pair("胜出后接受求饶",kind,cruel,(w,ids)=>{
            w.Config["concede"]=50;w.Config["evadeWill"]=0;w.Config["raidKill"]=0;
            var a=Build(w,ids);var b=Build(w,[34]);a.Until=b.Until=Year;
            w.PlanPath(a,Discipline.Body);w.Promote(a,true);w.Promote(a,true);
            var d=BattleClock.Finish(w,w.Challenge(a,b,DuelMotive.Wealth)!);
            return d.Winner==a.Id&&d.Result.Contains("求饶获准");
        },128);
        Pair("胜出后追击",cruel,kind,(w,ids)=>{
            w.Config["concede"]=0;w.Config["evadeWill"]=0;w.Config["raidKill"]=50;
            var a=Build(w,ids);var b=Build(w,[34]);a.Until=b.Until=Year;
            w.PlanPath(a,Discipline.Body);w.Promote(a,true);w.Promote(a,true);
            var d=BattleClock.Until(w,w.Challenge(a,b,DuelMotive.Wealth)!,d=>d.Chase!=null||!d.Ongoing,"chase or spare");
            return d.Chase!=null&&d.Winner==a.Id;
        },128);
        Pair("迎击时主动闪避",mild,bold,(w,ids)=>{
            w.Config["evadeWill"]=50;w.Config["duelForce"]=1;
            var a=Build(w,[34]);var b=Build(w,ids);a.Until=b.Until=Year;
            b.X=b.ToX=b.FromX=a.X+114;
            b.Y=b.ToY=b.FromY=a.Y;
            a.Bag.Papers.Clear();b.Bag.Papers.Clear();b.Bag.Gear[0].Ready=Month;b.Bag.AddPaper(Design.Iron,0,0);
            w.RefreshOffers(a);w.RefreshOffers(b);
            var d=BattleClock.Until(w,w.Challenge(a,b,DuelMotive.Wealth)!,d=>d.Rounds.Count!=0,"approaching shot");
            return d.Rounds[0].Dodged;
        },128);
    }
}
