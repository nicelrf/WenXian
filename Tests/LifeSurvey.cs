using WenXian.Sim;

static class LifeSurvey {
    public static void Run(Rules rules,int years,int seed){
        var w=new World(seed,300,rules,maps:[Region.Generate(seed,0,64,64)]);
        Dictionary<string,int> counts=[];
        void Add(string key)=>counts[key]=counts.GetValueOrDefault(key)+1;
        w.DuelResolved+=d=>{
            if(d.Guided||d.Motive==DuelMotive.War)return;
            Add(d.Title);
            if(d.Motive==DuelMotive.Spar)Add(d.Winner!=0?"比试分胜负":d.Result);
            if(d.Motive==DuelMotive.Wealth){
                if(d.Winner==0)Add(d.Rounds.Count==0?"争财未出手":d.Rounds.All(x=>x.Miss)?"争财全落空":d.Attack.Loss==0&&d.Reply.Loss==0?"争财全化解":"争财同伤");
                else Add("争财分胜负");
                if(d.Chase!=null)Add("争财追击");
                if(d.Fallen!=0){
                    Add("争财击杀");
                    Console.WriteLine($"自然争财 {seed} {1+d.Tick/World.Year}年{1+d.Tick/World.Month%12}月 · {d.Challenger} 对 {d.Opponent} · {d.Result} · {d.Property}");
                }
                if(d.Property!="")Add("遗物 · "+(d.Property.Contains("未能")||d.Property.StartsWith("无")?"未取得":"取得"));
                if(d.Result.Contains("交出"))Add("求饶交付");
            }
        };
        for(int i=1;i<=years;i++){
            w.Advance(World.Year);
            foreach(var p in w.People.Where(p=>p.Act==Work.Talk||p.TalkWith!=0)){
                if(p.TalkWith==0||w.Get(p.TalkWith) is not {Act:Work.Talk} q||q.TalkWith!=p.Id||p.Focus!=q.Id||
                    q.Focus!=p.Id||p.Until!=q.Until||p.Site!=q.Site)throw new Exception("unpaired talk at "+w.Tick+" actor "+p.Id);
            }
            if(i%5==0||i==years)Console.WriteLine($"{seed} year {i} pop {w.People.Count} "+string.Join("  ",counts.Select(x=>x.Key+" "+x.Value)));
        }
    }
}
