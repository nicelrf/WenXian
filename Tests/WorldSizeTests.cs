using System.Diagnostics;
using WenXian.Sim;

static class WorldSizeTests
{
    public static void Run(Rules rules,Action<bool,string> check,int count){
        if(count is <1 or >5)throw new ArgumentOutOfRangeException(nameof(count));
        var plain=Region.Generate(418,0,5000,48,pixels:Enumerable.Repeat((byte)1,5000*48).ToArray());
        var route=new LandSearch().Find(plain,0,4999,0,int.MaxValue);
        check(route!=null&&route.SequenceEqual(Enumerable.Range(0,5000)),"5000-wide direct walk on open ground");
        var timer=Stopwatch.StartNew();
        void Measure(string label){
            Console.WriteLine($"{label}: {timer.Elapsed.TotalSeconds:F2}s, peak {Process.GetCurrentProcess().PeakWorkingSet64>>20} MiB");
            timer.Restart();
        }
        var maps=new Region[count];
        for(int i=0;i<count;i++){
            var m=maps[i]=Region.Generate(418,i,5000,5000,sea:i==0?78:-1);
            Measure($"map {i} · {m.Habitable} walkable");
            check(m.Cells.Length==25_000_000&&m.Wild&&m.Cells.Contains((byte)3)&&m.Cells.Contains((byte)2),
                "full resolution without settlements, forest and peaks");
            if(i==0)check(m.Cells.Count(c=>c==0) is >17_500_000 and <21_000_000,"78 percent sea on 25 million cells");
        }
        var w=new World(418,0,rules,new(rules.Default){["visitors"]=0},maps,start:count-1,linkMaps:true);
        Measure("seed ore");
        check(w.Gates.Count==0&&w.People.Count==0&&w.StartMap==count-1,"world starts empty on chosen map");
        foreach(var m in w.Maps){
            check(m.Wild&&m.Steps.Count==0&&m.Bridges.Count==0,"no catchments or roads · "+m.Name);
            int cell=Array.FindLastIndex(m.Cells,c=>c==1||c==2);

            check(cell>0&&m.CellAt(m.Point(cell).X,m.Point(cell).Y)==cell,"distant placement and projection · "+m.Name);
            w.SpawnAt(Array.IndexOf(w.Maps,m),cell);
        }
        var home=w.Maps[^1];
        var leader=w.SpawnAt(count-1,home.FindLand(home.Cells.Length/2),new BirthPlan{Roots=1});leader.Stones=1000;int seat=leader.Site;
        w.Promote(leader,true);leader.Until=10*World.Year;
        check(w.FoundSect(leader),"found sect");
        w.Sects[seat].Stones=w.I("courtFloor");w.Advance(14*World.Month);
        var houses=w.Sects[seat].Buildings;
        check(houses.Count==3&&houses.Select(b=>b.Cell(home,seat)).Distinct().Count()==3&&
            houses.All(b=>w.Sects[seat].Land.Contains(b.Cell(home,seat))),"three distinct founding plots without spare funds");
        Measure("settlement and simulation");
        var data=Storage.Encode(w);
        Measure($"save {data.Length} bytes");
        var next=Storage.Decode(data,rules);
        Measure("load");
        check(next.Maps.Zip(w.Maps).All(t=>t.First.Cells.SequenceEqual(t.Second.Cells)&&
            t.First.Habitable==t.Second.Habitable)&&next.Sects[seat].Buildings.Count==3,
            "exact terrain and buildings after load");
        w.Advance(World.Month);next.Advance(World.Month);
        check(Storage.Hash(w)==Storage.Hash(next),"deterministic continuation");
        Measure("replay and compare");
    }
}
