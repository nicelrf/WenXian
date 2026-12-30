using WenXian.Sim;
using static WenXian.Sim.World;

static class LineageObservation {
    public static void Run(World w,Rules rules,int years,int start,string output){
        string FileName(string name)=>Path.Combine(output,name);
        using var report=new StreamWriter(FileName("years.csv"));
        using var stress=new StreamWriter(FileName("events.tsv"));
        report.WriteLine("years,living,laws,holders,triple,urgent,dark,stable,lost,recovered,lessons,shared,restitutions");
        stress.WriteLine("tick\tperson\tname\ttype\tevent");
        var seen=new Dictionary<int,int>();
        World? replay=null;
        for(int y=1;y<=years;y++){
            for(int month=1;month<=12;month++){
                w.Advance(Month);
                foreach(var p in w.People){
                    if(p.Arts.Count==0)continue;
                    for(int j=seen.GetValueOrDefault(p.Id);j<p.History.Count;j++){
                        var e=p.History[j];
                        if(e.Type is Deed.Ease or Deed.Devil or Deed.Relapse or Deed.Lucid or Deed.Clean)
                            stress.WriteLine($"{e.Tick}\t{p.Id}\t{p.Name}\t{e.Type}\t{e.Text}");
                    }
                    seen[p.Id]=p.History.Count;
                }
            }
            replay?.Advance(Year);
            var all=w.Laws.SelectMany(f=>f.Lineage).ToArray();
            int N(Succession s)=>all.Count(x=>x.Kind==s);
            int count=w.People.Sum(p=>p.Arts.Count+(p.SealedArts?.Count??0));
            int scrollRecoveries=w.Laws.Sum(l=>l.Lineage.Zip(l.Lineage.Skip(1)).Count(pair=>
                pair.First.Kind==Succession.Lost&&pair.Second.Kind==Succession.Treasury));
            int publicLosses=w.Laws.Count(l=>!l.PrivateTeaching&&l.Lineage[^1].Kind==Succession.Lost);
            if(count!=w.Laws.Sum(l=>l.Holders)||publicLosses!=w.Laws.Count(l=>l.Shrine>=0))
                throw new Exception("Inconsistent ownership or relic count");
            report.WriteLine($"{y},{w.People.Count},{w.Natural},{count},{w.People.Count(p=>p.Slots==3)},{w.People.Count(p=>p.Devil)},{w.People.Count(p=>p.DarkPath&&!p.Devil)},{w.People.Count(p=>p.Scar&&!p.DarkPath)},{N(Succession.Lost)},{N(Succession.Ruin)+scrollRecoveries},{N(Succession.Lesson)},{N(Succession.Shared)},{N(Succession.Restored)}");
            if(y==start||y==start+10||y==years||y is 150 or 500){
                var data=Storage.Encode(w);var restored=Storage.Decode(data,rules);
                var hash=Storage.Hash(w);
                if(Storage.Hash(restored)!=hash||replay!=null&&Storage.Hash(replay)!=hash)throw new Exception("Replay diverged");
                Console.WriteLine($"year={y} actors={w.People.Count} new={w.Natural} size={data.Length} hash={hash}");
                if(y==start)File.WriteAllBytes(FileName("before.wxs"),data);
                replay=restored;
            }
        }
        File.WriteAllLines(FileName("lineage.tsv"),w.Laws.SelectMany(f=>f.Lineage.Select(e=>$"{f.Id}\t{f.Name}\t{e.Tick}\t{e.Generation}\t{e.Kind}\t{e.Person}\t{e.Name}\t{e.Source}\t{e.SourceName}\t{w.Place(e.Site)}")));
        using var study=new StreamWriter(FileName("study.tsv"));
        study.WriteLine("功法编号\t功法\t修士编号\t修士\t来源\t最近受卷刻\t学成刻\t累计研习刻\t所需年数");
        foreach(var law in w.Laws)foreach(var row in law.Lineage){
            if(row.Receipt is not {} receipt)continue;
            // This run has no manual interventions, so every successor has to finish the full course.
            if(row.StudyTicks!=receipt.Years*Year)throw new Exception("Autonomous study completed early");
            study.WriteLine($"{law.Id}\t{law.Name}\t{row.Person}\t{row.Name}\t{row.Kind}\t{receipt.Tick}\t{row.Tick}\t{row.StudyTicks}\t{receipt.Years}");
        }
    }
}
