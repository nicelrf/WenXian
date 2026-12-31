using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;

namespace WenXian.Sim;
public sealed partial class World {
    internal static void CheckFriendships(Rules rules,Action<bool,string> check,string output){
        World New()=>new(418,0,rules);
        World Round(World world)=>Storage.Decode(Storage.Encode(world),rules);
        static void Pair(Actor x,Actor y,int like=100){
            x.Links[y.Id]=new(){Like=like,Trust=75};
            y.Links[x.Id]=new(){Like=like,Trust=75};x.PreviouslyMet(y);
        }
        static bool Rejected(Action action){
            try{action();return false;}catch(InvalidDataException){return true;}
        }
        check(rules.Default["friendLike"]==90&&Rejected(()=>rules.Validate(new(rules.Default){["friendLike"]=0}))&&
            Rejected(()=>rules.Validate(new(rules.Default){["friendLike"]=101})),"friendship default and valid range");
        var w=New();
        var a=w.SpawnOnLand(0,new BirthPlan{Woman=false});var b=w.SpawnOnLand(0,new BirthPlan{Woman=true});
        Pair(a,b,90);b.Links[a.Id].Like=89;
        w.MarkFriendship(a,b);
        check(!w.IsCloseFriend(a,b.Id)&&!w.IsCloseFriend(b,a.Id)&&!a.History.Any(e=>e.Type==Deed.Ally),"90/89 cannot form a reciprocal friendship");
        b.Links[a.Id].Like=90;
        check(w.IsCloseFriend(a,b.Id)&&w.IsCloseFriend(b,a.Id),"90/90 qualifies without a past event");
        w.Apply(rules,new(w.Config){["friendLike"]=91});
        check(!w.IsCloseFriend(a,b.Id)&&Round(w).I("friendLike")==91,"changing the threshold takes immediate effect and persists");
        w.Apply(rules,rules.Default);
        w.MarkFriendship(a,b);w.MarkFriendship(b,a);
        a.Links[b.Id].Like=89;
        check(!w.IsCloseFriend(a,b.Id)&&a.History.Count(e=>e.Type==Deed.Ally)==1&&b.History.Count(e=>e.Type==Deed.Ally)==1,
            "dropping below 90 ends close friendship but preserves the original record");
        w.Marry(a,b);w.Marry(b,a);Pair(a,b);
        var child=w.NewChild(a,b);var sibling=w.NewChild(a,b);
        Pair(a,child);Pair(child,sibling);
        check(!w.IsCloseFriend(a,b.Id)&&!w.IsCloseFriend(a,child.Id)&&!w.IsCloseFriend(child,sibling.Id),"spouses, parents and siblings excluded at 100");
        Pair(a,b,0);Pair(a,child,0);
        check(a.Family!.Mate==b.Id&&a.Family.Children.Contains(child.Id)&&w.Related(a.Id,child.Id),"family and partner identities survive 0 affection");
        var master=w.SpawnOnLand();var pupil=w.SpawnOnLand();
        check(w.Apprentice(master,a,true)&&w.Apprentice(master,pupil,true),"school established at zero affection");
        Pair(a,master);Pair(a,pupil);w.Social(a,pupil,true);
        check(!w.IsCloseFriend(a,master.Id)&&!w.IsCloseFriend(master,a.Id)&&!w.IsCloseFriend(a,pupil.Id)&&
            !pupil.History.Any(e=>e.Type==Deed.Ally),"master and classmates excluded after an actual meeting at full affection");
        w=New();a=w.SpawnOnLand();b=w.SpawnOnLand();
        for(int i=0;i<FriendsAfter;i++)w.MeetChild(a,b);
        check(!w.IsCloseFriend(a,b.Id)&&!PastOf(a).With(b.Id).Ally,"childhood friendship has its own meaning");
        Pair(a,b,86);w.Social(a,b,true);
        check(w.IsCloseFriend(a,b.Id)&&PastOf(a).With(b.Id).Ally&&a.History.Count(e=>e.Type==Deed.Ally)==2,"a later visit may turn playmates into close friends");
        a.Friend=0;w.Die(b,"寿尽");
        check(!w.IsCloseFriend(a,b.Id)&&a.History.Count(e=>e.Type==Deed.Grief&&e.Other==b.Id)==1,"non-primary close friends are mourned once");

        (World w,Actor a,Actor b,Actor c,Dispute d) Triangle(string type,int weight=0){
            var sim=New();
            sim.Apply(rules,new(sim.Config){["natureWeight"]=weight});
            var self=sim.SpawnOnLand(0,new BirthPlan{Type=Array.IndexOf(Types,type)});
            var friend=sim.SpawnOnLand();var enemy=sim.SpawnOnLand(2);
            Pair(self,friend);Pair(friend,enemy);
            sim.Resent(self,enemy,Offense.Assault,sim.Tick,self.Site,-1);
            return (sim,self,friend,enemy,self.Ties!.Cases!.Single());
        }
        var lines=new List<string>{"# 单看十六人格的反应（心性占比调至 0%）","",
            "固定同一桩伤人旧怨，甲与乙、乙与丙均为双向好感 100，甲对乙的信任为 75。下表列甲首次权衡后的实际数值。正负百分数表示化解基础权重的变化，报复基础权重反向变化，并非行动概率。","",
            "| 人格 | 反应 | 对乙好感 | 对乙信任 | 对丙化解权重 | 心声 |","| --- | --- | ---: | ---: | ---: | --- |"};
        var outcomes=new HashSet<(int,int,int)>();
        Actor c;Dispute d;
        foreach(string type in Types){
            (w,a,b,c,d)=Triangle(type);
            var before=Storage.Hash(w);var f=new MindFrame();
            for(int i=0;i<4;i++)w.Observe(a,f);
            check(before==Storage.Hash(w)&&d.Reactions==null,type+" viewing is read-only");
            float anger=f.Weight[(int)Revenge],peace=f.Weight[(int)Reconcile];
            var rng=w.State;
            w.Reconsider(a);check(d.Reactions==null,type+" no reaction before disclosure");
            w.TellFriendship(a,b);w.Observe(a,f);
            var r=d.Reactions!.Single();var s=r.Stance;
            var bond=a.Links[b.Id];
            check(r.Friend==b.Id&&r.Type==a.Type&&r.BeforeLike==100&&r.AfterLike==bond.Like&&r.BeforeTrust==75&&r.AfterTrust==bond.Trust&&
                w.State==rng&&b.Affinity(a.Id)==100&&b.Affinity(c.Id)==100&&c.Affinity(b.Id)==100&&
                a.History.Count(e=>e.Tag==FactTag.FriendConflict&&e.Text.Contains(c.Name)&&e.Other==b.Id)==1&&
                a.Voice!.Text.Contains(s.Thought)&&f.Stakes!.Contains(s.Title),type+" one personal reaction and no third party edits");
            check(Math.Sign(f.Weight[(int)Revenge]-anger)==-Math.Sign(s.Peace)&&
                Math.Sign(f.Weight[(int)Reconcile]-peace)==Math.Sign(s.Peace),type+" appraisal affects both actual mind weights");
            check(w.IsCloseFriend(a,b.Id)==(bond.Like>=90),type+" membership follows the resulting affection");
            outcomes.Add((bond.Like,bond.Trust,s.Peace));
            lines.Add($"| {type} {Hearts[a.Type]} | {s.Title} | {bond.Like} | {bond.Trust} | {s.Peace:+0;-0;0}% | {s.Thought} |");
            string hash=Storage.Hash(w);var replay=Round(w);var again=replay.Get(a.Id)!;
            w.Reconsider(a);replay.Reconsider(again);replay.Observe(again,f);
            check(hash==Storage.Hash(replay)&&hash==Storage.Hash(w),type+" no repeat after preview, reload or another deliberation");
            w.Advance(Year);replay.Advance(Year);
            check(Storage.Hash(w)==Storage.Hash(replay),type+" identical continuation through one year");
        }
        check(outcomes.Count==16,"16 distinct numerical outcomes");
        File.WriteAllLines(Path.Combine(output,"十六种人格.md"),lines);
        (w,a,b,c,d)=Triangle("ESTJ");
        a.Links[b.Id].Like=89;w.TellFriendship(a,b);
        check(d.Reactions==null,"first edge too weak");
        a.Links[b.Id].Like=100;c.Links[b.Id].Like=89;w.TellFriendship(a,b);
        check(d.Reactions==null,"second edge one-sided");
        c.Links[b.Id].Like=100;d.Cause=Offense.Absence;w.TellFriendship(a,b);
        check(d.Reactions==null,"mild offense ignored");
        d.Cause=Offense.Assault;d.Master=b.Id;w.TellFriendship(a,b);
        check(d.Reactions==null,"teacher's request is not a personal feud");
        d.Master=0;w.Close(a,d,Response.Forgiven,"言和");w.TellFriendship(a,b);
        check(d.Reactions==null,"resolved grievance ignored");
        (w,a,b,c,d)=Triangle("ESTJ");b.Teacher=c.Id;w.TellFriendship(a,b);
        check(d.Reactions==null,"school identity on second edge does not propagate");
        b.Teacher=0;w.Die(c,"寿尽");w.TellFriendship(a,b);
        check(d.Reactions==null&&d.Active&&!a.KnowsDeath(c.Id),"a death out of sight is not automatically known");
        (w,a,b,c,d)=Triangle("ENFJ");a.Links[b.Id].Trust=99;
        var other=w.SpawnOnLand();var view=new MindFrame();
        w.TellFriendship(a,b);w.Observe(a,view);
        var once=view.Weight[(int)Reconcile];Pair(a,other);Pair(other,c);
        w.TellFriendship(a,other);w.Observe(a,view);
        check(d.Reactions!.Count==2&&d.Reactions[0] is {BeforeTrust:99,AfterTrust:100}&&a.Links[b.Id].Trust==100&&a.Links[other.Id].Trust==79&&
            once==view.Weight[(int)Reconcile],"distinct mutual friends, capped trust and non-stacking weight");
        w.Attune(a,Reconcile,2);w.Observe(a,view);
        check(view.Block(Reconcile)==Inhibit.Muted,"an inhibited action stays inhibited");
        d.Reactions.Add(d.Reactions[0]);
        check(Rejected(()=>Round(w)),"duplicate reactions rejected on load");
        (w,a,b,c,d)=Triangle("ESTJ");
        a.ReconsiderRoad=true;a.Until=1;w.Advance(1);check(d.Reactions==null,"ordinary decisions cannot spy on friends");w.TellFriendship(a,b);
        check(d.Reactions?.Count==1&&a.Affinity(b.Id)==88&&!w.IsCloseFriend(a,b.Id)&&b.Affinity(a.Id)==100,"a friend's disclosure changes 100 to 88 on one side");
        a.Links[b.Id].Like=100;
        var restored=Round(w);restored.Reconsider(restored.Get(a.Id)!);
        check(restored.Get(a.Id)!.Affinity(b.Id)==100&&restored.Get(a.Id)!.Ties!.Cases![0].Reactions!.Single().AfterLike==88,
            "regaining 100 does not repeat the loss or rewrite the earlier verdict");
        (w,a,b,c,d)=Triangle("ISTJ");
        a.Links[b.Id].Trust=-5;w.TellFriendship(a,b);
        check(a.Affinity(b.Id)==100&&a.Links[b.Id].Trust==-5&&d.Reactions![0].Stance.Peace==0,"personal loyalty can coexist with the feud");

        FriendReaction ReactToEnemy(params string[] names){
            var (world,person,friend,_,dispute)=Triangle("ISTJ",(int)rules.Default["natureWeight"]);
            person.NatureIds=names.Select(name=>Array.FindIndex(Natures,n=>n.Name==name)).ToArray();
            world.TellFriendship(person,friend);
            var reaction=dispute.Reactions!.Single();
            world.Apply(rules,new(world.Config){["natureWeight"]=100});
            var restoredReaction=Round(world).Get(person.Id)!.Ties!.Cases![0].Reactions!.Single();
            check(reaction.NatureWeight==40&&restoredReaction==reaction&&restoredReaction.Stance==reaction.Stance,
                "friend reaction retains the original 40% after a change and reload");
            return reaction;
        }
        var kind=ReactToEnemy("善良","重情","宽厚");var harsh=ReactToEnemy("邪恶","薄情","狭隘");
        check(kind.Stance.Peace>0&&harsh.Stance.Peace<0&&kind.AfterLike>harsh.AfterLike&&kind.AfterTrust>harsh.AfterTrust,
            "same ISTJ hearing about an enemy reacts differently according to all three natures");
        var sample=new World(418,120,rules,maps:[Region.Generate(418,0,128,128)]);
        sample.Advance(20*Year);
        var counts=sample.People.ToDictionary(p=>p.Id,p=>p.Links.Keys.Where(id=>sample.IsCloseFriend(p,id)).ToArray());
        check(counts.All(row=>row.Value.All(id=>counts[id].Contains(row.Key))),
            "current generated world keeps all close friendships reciprocal");
        int triangles=sample.People.Sum(p=>p.Ties?.Cases?.Count(x=>x.PersonalFeud&&x.Active&&counts.TryGetValue(x.Target,out var friends)&&counts[p.Id].Intersect(friends).Any())??0);
        Console.WriteLine($"SAMPLE people={counts.Count} withFriends={counts.Values.Count(f=>f.Length>0)} pairs={counts.Values.Sum(f=>f.Length)/2} max={counts.Values.Max(f=>f.Length)} conflicts={triangles}");
    }
}
