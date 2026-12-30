using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckNatures(Rules rules,Action<bool,string> check,string output){
        const string names="自私 无私 贪婪 知足 慷慨 吝啬 善良 邪恶 仁慈 残暴 公正 偏私 真诚 深沉 虚伪 坦荡 圆滑 质朴 重情 薄情 忠义 势利 守信 寡信 宽厚 狭隘 刚烈 忍让 好斗 平和 霸道 谦和 桀骜 顺从 独立 依附 进取 安逸 好胜 淡泊 执着 洒脱";
        check(NatureGroups.Length==7&&Natures.Select(n=>n.Name).SequenceEqual(names.Split(' '))&&
            Natures.All(n=>n.Description.Length>0),"42 named natures in seven groups, stable save order");
        var w=new World(418,0,rules);
        int[] counts=new int[4];
        var legal=new HashSet<(int,int,int)>();
        void Test(params int[] ids){
            bool ok=true;
            for(int i=0;i<ids.Length;i++)for(int j=i+1;j<ids.Length;j++){
                bool conflict=ConflictWith([ids[i]],ids[j])>=0;
                if(conflict!=(ConflictWith([ids[j]],ids[i])>=0))throw new Exception("asymmetric conflict");
                ok&=!conflict;
            }
            if(ok!=(w.CheckPlan(new(){NatureIds=ids})==""))throw new Exception("invalid placement gate");
            if(!ok)return;
            counts[ids.Length]++;
            if(ids.Length>1)legal.Add((ids[0],ids[1],ids.Length==3?ids[2]:-1));
            var temp=NatureProfile.Combine(ids);
            foreach(var k in Mind.Nodes){
                double positive=0,negative=0;
                foreach(int id in ids){
                    double delta=Natures[id].Score(k)-50;
                    if(delta>=0)positive+=delta*(1-positive/50);
                    else negative-=delta*(1-negative/50);
                }
                if(temp.Score(k) is <0 or >100||Math.Abs(50+positive-negative-temp.Score(k))>1e-8)
                    throw new Exception($"incorrect weighting for {temp.Name} on {k}");
            }
        }
        for(int i=0;i<42;i++){
            Test(i);
            for(int j=i+1;j<42;j++){
                Test(i,j);
                for(int k=j+1;k<42;k++)Test(i,j,k);
            }
        }
        check(counts[1]==42&&counts[2]==861-36&&combinations[0].Length==counts[2]&&
            combinations[1].Length==counts[3]&&combinations.SelectMany(g=>g).All(x=>legal.Remove(x))&&legal.Count==0,
            $"all 12383 candidates checked, {counts[1]} singles + {counts[2]} pairs + {counts[3]} triples, contextual reinforcement on {Mind.Nodes.Length} actions");
        check(NatureProfile.Combine([1,4,6]).Score(Share)>NatureProfile.Combine([1,4]).Score(Share)&&
            NatureProfile.Combine([1,4]).Score(Share)>Natures[4].Score(Share)&&
            NatureProfile.Combine([0,6]).Score(Share)<50&&NatureProfile.Combine([0,6]).Score(Share)>Natures[0].Score(Share)&&
            Math.Abs(NatureProfile.Combine([1,34]).Score(Share)-Natures[1].Score(Share))<1e-8,
            "related motives reinforce each other, dissonant ones offset and unrelated ones are neutral");
        int[][] expected=[[0,6],[7,18],[13,20],[14,21],[10,30],[1,40],[26,39],[6,13,38],[2,7,30]];
        check(expected.All(x=>w.CheckPlan(new(){NatureIds=x})==""),"mixed motives remain possible");
        // Register the test site once before checking that invalid births are read-only.
        w.LandSpot();
        var before=Storage.Hash(w);
        foreach(int[] invalid in new int[][]{[0,1],[6,9],[6,13,7],[4,4],[-1],[42],[6,13,18,38]}){
            try{w.SpawnOnLand(0,new BirthPlan{NatureIds=invalid});throw new Exception("invalid spawn");}
            catch(InvalidOperationException){}
            try{_ = new Actor{NatureIds=invalid};throw new Exception("invalid actor");}
            catch(InvalidDataException){}
        }
        foreach(double value in new[]{-1,.5,101}){
            try{w.Apply(rules,new(w.Config){["natureWeight"]=value});throw new Exception("invalid settings");}
            catch(InvalidDataException){}
        }
        check(before==Storage.Hash(w)&&w.NatureWeight==40,"reject conflicts, duplicates, bad counts, unknown ids and invalid settings before mutation");

        int[] sizes=new int[4];var seen=new HashSet<int>();
        for(int id=1;id<=30000;id++){
            var chosen=DrawNatures(418,id);
            if(NatureError(chosen,false)!=""||!chosen.SequenceEqual(DrawNatures(418,id)))throw new Exception("unstable identity");
            sizes[chosen.Length]++;seen.UnionWith(chosen);
        }
        check(seen.Count==42&&sizes.Skip(1).All(x=>Math.Abs(x-10000)<400),
            $"30000 deterministic draws, sizes 1 / 2 / 3 = {sizes[1]} / {sizes[2]} / {sizes[3]}");
        int[] selected=[38,6,13];
        var a=w.SpawnOnLand(0,new BirthPlan{Type=1,NatureIds=selected,Woman=false});
        selected[0]=12;a.NatureIds[0]=7;
        var b=w.SpawnOnLand(0,new BirthPlan{Woman=true});
        check(a.NatureIds is [6,13,38]&&a.Temper.Name=="善良、深沉、好胜"&&
            b.NatureIds.SequenceEqual(DrawNatures(w.Seed,b.Id)),"birth profiles before marriage and parenthood");
        a.Links[b.Id]=new(){Like=95,Trust=80};b.Links[a.Id]=new(){Like=95,Trust=80};
        w.Marry(a,b);w.Marry(b,a);w.Advance(1);
        var child=w.NewChild(a,b);var guest=w.Spawn(w.LandSpot(),-1,visitor:true);
        for(int i=0;i<300;i++)w.SpawnOnLand();
        bool MatchesBirth(Actor p){
            var initial=p.NatureIds.ToHashSet();
            foreach(var fact in p.History.AsEnumerable().Reverse()){
                if(fact.Change is not {} change)continue;
                if(change.To is {} to&&!initial.Remove(to))return false;
                if(change.From is {} from&&!initial.Add(from))return false;
            }
            return initial.SetEquals(p==a?[6,13,38]:DrawNatures(w.Seed,p.Id));
        }
        check(child.Child&&guest.Origin==Origin.Visitor&&w.People.All(MatchesBirth)&&
            w.People.Select(p=>p.Type).Distinct().Count()==16,"custom order isolated, all 16 types, default placement, newborns and visitors");
        foreach(int amount in new[]{0,40,100}){
            w.Apply(rules,new(w.Config){["natureWeight"]=amount});
            var saved=Storage.Hash(w);var frame=new MindFrame();w.Observe(a,frame);
            check(frame.NatureWeight==amount&&Storage.Hash(w)==saved&&Mind.Nodes.All(k=>{
                double mix=(frame.Personality[(int)k]*(100-amount)+a.Temper.Score(k)*amount)/100;
                return Math.Abs(frame.Preference(k,a)-mix)<1e-8&&
                    Math.Sign(frame.HeartPercent(k,a))==Math.Sign(mix-50);
            }),$"read-only preview, correct total at {amount}% for all actions");
        }
        w.Apply(rules,rules.Default);
        for(int i=0;i<12&&a.Mind.Recent.Count==0;i++)w.Advance(Month);
        check(a.Mind.Recent.Count>0,"a decision recorded on current terrain");
        w.Apply(rules,new(w.Config){["natureWeight"]=0});
        var copy=Storage.Decode(Storage.Encode(w),rules);
        check(copy.Get(a.Id)!.Mind.Recent[0].NatureWeight==40&&copy.NatureWeight==0&&Storage.Hash(w)==Storage.Hash(copy),
            "save restores all ids and preserves historical share after a rule change");
        w.Advance(Year);copy.Advance(Year);
        check(Storage.Hash(w)==Storage.Hash(copy),"same decisions through one more year");
        CheckDivisionOutcomes(rules,check,output);
    }

    static void CheckDivisionOutcomes(Rules rules,Action<bool,string> check,string output){
        MindFrame Encounter(int seed,int[] ids,int weight=40){
            var w=new World(seed,0,rules,new(rules.Default){["natureWeight"]=weight});
            var maker=w.SpawnOnLand();w.SeedHistoricalArt(maker);w.Die(maker,"寿尽");
            var a=w.SpawnOnLand(0,new BirthPlan{Type=8,Goal=0,Roots=1,NatureIds=ids});
            var b=w.SpawnOnLand(0,new BirthPlan{Type=1,Goal=1,Roots=1});
            a.Links[b.Id]=new(){Like=60,Trust=60};b.Links[a.Id]=new(){Like=60,Trust=60};
            w.Divide(a,b,w.Laws[0],Terms.Unspecified,true);
            var f=a.Mind.Recent[0];
            if(f.Choice is not (Share or Hoard)||!a.Arts.Contains(0)||b.Arts.Contains(0)!=(f.Choice==Share)||
                w.Laws[0].Holders!=(f.Choice==Share?2:1))throw new Exception("decision not reflected in actual holders");
            return f;
        }
        int[] giving=[1,4,6],taking=[0,2,7];
        var left=Encounter(418,giving,0);var right=Encounter(418,taking,0);
        check(left.Draw==right.Draw&&left.Choice==right.Choice&&left.Weight.SequenceEqual(right.Weight),
            "zero weight removes the effect on this division");
        int generous=0,greedy=0;
        using var file=new StreamWriter(Path.Combine(output,"遗法分配对照.csv"),false,new System.Text.UTF8Encoding(true));
        file.WriteLine("种子,人格,共同抽签值,无私慷慨善良_分享权重,无私慷慨善良_独占权重,无私慷慨善良_结果,自私贪婪邪恶_分享权重,自私贪婪邪恶_独占权重,自私贪婪邪恶_结果");
        static string Fields(MindFrame f)=>FormattableString.Invariant($"{f.Weight[(int)Share]:F3},{f.Weight[(int)Hoard]:F3},{(f.Choice==Share?"分享":"独占")}");
        for(int seed=1;seed<=128;seed++){
            var x=Encounter(seed,giving);var y=Encounter(seed,taking);
            if(x.Draw!=y.Draw||x.Weight[(int)Share]<=y.Weight[(int)Share]||x.Weight[(int)Hoard]>=y.Weight[(int)Hoard]||
                x.Choice==Hoard&&y.Choice==Share)throw new Exception($"inconsistent division {seed}");
            if(x.Choice==Share)generous++;
            if(y.Choice==Share)greedy++;
            file.WriteLine($"{seed},{Lore.Types[8]},{x.Draw},{Fields(x)},{Fields(y)}");
        }
        check(generous>greedy&&greedy>0&&generous<128,
            $"128 same-seed ISTJ pairs, real shares {generous} vs {greedy}, both outcomes remain possible");
    }
}
