namespace WenXian.Sim;

public sealed partial class World {
    public static void SurveyLivelihood(Rules rules,int seed,int count,int size,int years,bool cluster){
        var land=Region.Generate(seed,0,size,size);
        var w=new World(seed,cluster?0:count,rules,maps:[land],greatWild:true);
        var m=w.Maps[0];
        if(cluster){
            int at=m.FindLand(size*size/2);
            for(int i=0;i<count;i++)w.SpawnAt(0,at);
        }
        Console.WriteLine($"seed={seed} pop={count} map={size} cluster={cluster} mines={w.Mines.Count} seats={w.Mines.Values.Sum(v=>v.Capacity)} gates={string.Join(',',w.HumanMountainGates.Select(w.Cell))}");
        int samples=0,near=0,peak=0,road=0,roadPeak=0,miners=0,work=0,dated=0,dating=0,med=0,inside=0,known=0,talk=0,wait=0;
        Dictionary<string,int> gates=[],trips=[];
        HashSet<int> dug=[];
        for(int month=1;month<=years*12;month++){
            w.Advance(Month);
            int atGate=0,toward=0;
            foreach(var a in w.People){
                if(a.Child)continue;
                samples++;
                if(a.InMine>=0){miners++;dug.Add(a.Id);}
                if(a.TaskMine>=0)work++;
                if(a.QueueMine>=0)wait++;
                if(a.Prospects.Count>0)known++;
                if(a.Appointment!=null)dated++;
                if(a.Why.Contains("赴约")||a.Why.Contains("再会之约"))dating++;
                if(a.Act==Work.Meditate){med++;if(w.Efficiency(a)>.5)inside++;}
                if(a.Act==Work.Talk)talk++;
                if(w.OnMap(a)!=0)continue;
                int foot=w.ActualCell(a);
                string what=a.FieldAction!=""?a.FieldAction:a.Act.ToString();
                if(a.Moving&&w.HumanMountainGates.Contains(a.Target)){
                    toward++;var reason=a.Why[..Math.Min(8,a.Why.Length)];
                    trips[reason]=trips.GetValueOrDefault(reason)+1;
                }
                if(foot>=0&&w.HumanMountainGates.Any(g=>m.DistanceSquared(foot,w.Cell(g))<=64)){
                    atGate++;gates[what]=gates.GetValueOrDefault(what)+1;
                }
            }
            near+=atGate;peak=Math.Max(peak,atGate);road+=toward;roadPeak=Math.Max(roadPeak,toward);
            if(month%60!=0&&month!=years*12&&month!=12)continue;
            string P(int n)=>(100d*n/samples).ToString("F2");
            Console.WriteLine($"Y{month/12} n={w.People.Count} known%={P(known)} mining%={P(miners)} mineTrip%={P(work)} wait%={P(wait)} uniqueMiners={dug.Count} dates%={P(dated)} dating%={P(dating)} talk%={P(talk)} med%={P(med)} housedMed%={P(inside)} rank1+={w.People.Count(p=>p.Rank>0)} caves={w.Caves.Count} settled={w.People.Count(p=>p.Settled)} gate8avg={near/(double)month:F1} peak={peak} roadAvg={road/(double)month:F1} roadPeak={roadPeak} returned={w.Mountains!.Returned} poor={w.People.Count(p=>p.Available<50)}");
        }
        foreach(var hist in new[]{gates,trips})Console.WriteLine(string.Join(" ",hist.OrderByDescending(e=>e.Value).Take(14)));
    }
}
