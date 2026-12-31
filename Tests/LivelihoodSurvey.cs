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
        int surveying=0,blocked=0,peakMouth=0;
        Dictionary<string,int> gates=[],trips=[];
        HashSet<int> dug=[],sellers=[],rich=[],aspirants=[],earners=[],housed=[],routes=[],prospectors=[];
        Dictionary<string,int> time=[],stranded=[],badRoutes=[];
        Dictionary<int,int> pay=[],previous=[],taskAge=[];
        Dictionary<int,long> oreSpent=[];
        int dry=0,informed=0,connected=0,reachable=0,miningMonths=0,retries=0,longest=0;
        Dictionary<string,int> isolation=[];
        HashSet<int> saving=[],crossed=[],found=[],inland=[],isolated=[],plannedSellers=[],flightOwners=[],buyers=[];
        long between=0,fromRich=0,fromMines=0;
        int rareSales=0,rareConsumed=0;
        long tripSpent=0;
        Dictionary<string,int> journey=[];
        HashSet<int> bought=[],left=[],landedAfterPurchase=[];
        w.ProduceAudit=(i,delta,_)=>{if(i>=5&&Medicine.Mountain(i-5)&&delta<0)rareConsumed-=delta;};
        w.VoyageAudit=(p,step,paid)=>{
            Add(journey,step);
            if(step=="筹资")saving.Add(p.Id);
            if(step is "宝阁" or "交易行"){bought.Add(p.Id);tripSpent+=paid;}
            if(step=="启程")left.Add(p.Id);
            if(step=="到岸"){
                crossed.Add(p.Id);
                if(bought.Contains(p.Id))landedAfterPurchase.Add(p.Id);
            }
        };
        bool OreAt(Actor a)=>w.Mines.Values.Any(v=>v.Mouth>=0&&w.SameLand(a.Site,v.Mouth));
        foreach(var a in w.People)if(!OreAt(a))isolated.Add(a.Id);
        w.Trades.Audit=(s,b,price,code)=>{
            sellers.Add(s.Id);
            if(s.CrossingGoal!=null)plannedSellers.Add(s.Id);
            if(w.Area[s.Site]==w.Area[b.Site]&&!w.SameLand(s.Site,b.Site)){
                between++;
                if(w.Area[b.Site]==0&&OreAt(b)&&!OreAt(s)){fromRich+=price;fromMines++;}
            }
            if(code>=Exchange.FirstMedicine&&code<Exchange.FirstMedicine+Medicine.Count&&Medicine.Mountain(code-Exchange.FirstMedicine))rareSales++;
        };
        static void Add(Dictionary<string,int> counts,string label)=>counts[label]=counts.GetValueOrDefault(label)+1;
        string Activity(Actor a){
            if(a.InMine>=0)return "下矿";
            if(a.QueueMine>=0)return "报名";
            if(a.BuildingUntil>0)return "开府";
            if(a.Cargo.Count>0)return "运矿";
            if(a.TaskMine>=0)return "赴矿";
            if(a.ProduceTrip!=null||a.ProduceWork!=null)return "采制";
            if(w.OnMap(a)==w.GreatWildMap)return "山中";
            if(a.Moving&&a.Why.Contains("探寻灵石矿"))return "探矿";
            if(a.Moving&&(a.Why.Contains("开府")||a.Why.Contains("山门")))return "择居";
            if(a.Step?.Passage!=null&&!a.Moving)return "让行";
            if(a.FieldAction!="")return a.FieldAction;
            if(a.Moving&&w.HumanMountainGates.Contains(a.Target))return "去界门";
            return a.Act.ToString();
        }
        foreach(var v in w.Mines.Values)Console.WriteLine($"ore={v.Site} mouth={w.Cell(v.Mouth)} grade={v.Grade} capacity={v.Capacity} reserve={v.Remaining} connectedStart={w.People.Count(a=>w.SameLand(a.Site,v.Mouth))}");
        for(int month=1;month<=years*12;month++){
            foreach(var v in w.Mines.Values)oreSpent[v.Site]=v.Remaining;
            w.Advance(Month);
            foreach(var v in w.Mines.Values)miningMonths+=(int)Math.Max(0,oreSpent.GetValueOrDefault(v.Site)-v.Remaining);
            int atGate=0,toward=0;
            foreach(var a in w.People){
                if(a.Child)continue;
                samples++;
                string label=Activity(a);Add(time,label);
                if(isolated.Contains(a.Id)){
                    Add(isolation,label);
                    if(OreAt(a))inland.Add(a.Id);
                }
                if(a.CrossingGoal is {Price:>0})saving.Add(a.Id);
                if(a.Sword>0||a.Boat>0)flightOwners.Add(a.Id);
                if(a.Surveys!=null&&w.BelievesOreScarce(a))found.Add(a.Id);
                if(saving.Contains(a.Id)&&(a.Sword>0||a.Boat>0))buyers.Add(a.Id);
                if(a.Stones>=100)rich.Add(a.Id);
                if(a.Stones>previous.GetValueOrDefault(a.Id,a.Stones))earners.Add(a.Id);
                previous[a.Id]=a.Stones;
                if(a.Rank>0&&a.Available>=100)aspirants.Add(a.Id);
                if(a.Cave>=0||w.Residence(a)!=null)housed.Add(a.Id);
                if(a.LastSurvey>0)prospectors.Add(a.Id);
                if(a.TaskMine>=0){
                    routes.Add(a.Id);int age=taskAge[a.Id]=taskAge.GetValueOrDefault(a.Id)+1;
                    longest=Math.Max(longest,age);
                    if(age>12)Add(badRoutes,a.Mode+"/"+(a.Step?.Wait==true?"等候":"在途")+"/"+a.Action());
                }else taskAge.Remove(a.Id);
                if(a.InMine>=0)pay[a.Id]=pay.GetValueOrDefault(a.Id)+1;
                if(a.Available<50&&w.OnMap(a)==0){
                    dry++;
                    if(a.MineRetryAt>w.Tick)retries++;
                    if(a.Prospects.Count>0){
                        informed++;
                        if(a.Prospects.Values.Any(n=>n.Mouth>=0&&w.SameLand(a.Site,n.Mouth))){
                            connected++;Add(stranded,label);
                        }
                    }
                    if(w.Mines.Values.Any(v=>v.Mouth>=0&&w.SameLand(a.Site,v.Mouth)))reachable++;
                }
                if(a.InMine>=0){miners++;dug.Add(a.Id);}
                if(a.TaskMine>=0)work++;
                if(a.QueueMine>=0)wait++;
                if(a.Moving&&a.Why.Contains("沿山势探寻"))surveying++;
                if(a.Prospects.Count>0)known++;
                if(a.Appointment!=null)dated++;
                if(a.Why.Contains("赴约")||a.Why.Contains("再会之约"))dating++;
                if(a.Act==Work.Meditate){med++;if(w.Efficiency(a)>.5)inside++;}
                if(a.Act==Work.Talk)talk++;
                if(w.OnMap(a)!=0)continue;
                int foot=w.ActualCell(a);
                string what=a.FieldAction!=""?a.FieldAction:a.Act.ToString();
                if(a.Moving&&w.HumanMountainGates.Contains(a.Target)){
                    if(a.Step is {Wait:true})blocked++;
                    toward++;var reason=a.Why[..Math.Min(8,a.Why.Length)];
                    trips[reason]=trips.GetValueOrDefault(reason)+1;
                }
                if(foot>=0&&w.HumanMountainGates.Any(g=>m.DistanceSquared(foot,w.Cell(g))<=64)){
                    atGate++;gates[what]=gates.GetValueOrDefault(what)+1;
                }
            }
            near+=atGate;peak=Math.Max(peak,atGate);road+=toward;roadPeak=Math.Max(roadPeak,toward);
            peakMouth=Math.Max(peakMouth,w.Mines.Values.Sum(v=>v.Queue.Count));
            if(month%60!=0&&month!=years*12&&month!=12)continue;
            string P(int n)=>(100d*n/samples).ToString("F2");
            Console.WriteLine($"Y{month/12} n={w.People.Count} known%={P(known)} mining%={P(miners)} mineTrip%={P(work)} wait%={P(wait)} uniqueMiners={dug.Count} dates%={P(dated)} dating%={P(dating)} talk%={P(talk)} med%={P(med)} housedMed%={P(inside)} rank1+={w.People.Count(p=>p.Rank>0)} caves={w.Caves.Count} settled={w.People.Count(p=>p.Settled)} gate8avg={near/(double)month:F1} peak={peak} roadAvg={road/(double)month:F1} roadPeak={roadPeak} returned={w.Mountains!.Returned} poor={w.People.Count(p=>p.Available<50)}");
        }
        Console.WriteLine($"survey={100d*surveying/samples:F2}% gateWait={blocked/(double)(years*12):F2} peakMineQueue={peakMouth} couples={w.People.Count(a=>a.Family?.Mate>0)/2} childrenBorn={w.Seq-w.Visitors-count} levels={string.Join(',',w.Caves.Values.GroupBy(v=>v.Level).Select(g=>g.Key+"x"+g.Count()))}");
        foreach(var hist in new[]{gates,trips})Console.WriteLine(string.Join(" ",hist.OrderByDescending(e=>e.Value).Take(14)));
        var advanced=w.People.Where(a=>a.Rank>=1).ToArray();
        Console.WriteLine($"wilds={w.Mountains!.Returned} kills={w.Mountains.Slain} forage={w.Mountains.Foraged} raids={w.Raids} funds={w.Funds.Count} members={w.People.Count(p=>w.MemberOf(p)!=null)}");
        static string Breakdown(Dictionary<string,int> hist)=>string.Join(" ",hist.OrderByDescending(e=>e.Value).Take(25).Select(e=>$"{e.Key}={100d*e.Value/hist.Values.Sum():F2}%"));
        Console.WriteLine($"time={samples} {Breakdown(time)}");
        Console.WriteLine($"initialWithoutMines={isolated.Count} reachedOreLand={inland.Count} {Breakdown(isolation)}");
        Console.WriteLine($"oreDoubt80={found.Count} saving={saving.Count} sellersWithPlan={plannedSellers.Count} flightOwners={flightOwners.Count} ownedAfterSaving={buyers.Count} crossedObserved={crossed.Count} stranded={w.People.Count(a=>a.Stranded)}");
        Console.WriteLine($"differentLandTrades={between} oreLandBuyingFromNoOre={fromMines} paid={fromRich} mountainSales={rareSales}");
        Console.WriteLine($"journeys={string.Join(' ',journey.Select(e=>e.Key+"="+e.Value))} paid={tripSpent} buyers={bought.Count} left={left.Count} arrivedAfterPurchase={landedAfterPurchase.Count} mountainGathered={w.Mountains!.RaritiesGathered} hunted={w.Mountains.RaritiesHunted} consumed={rareConsumed}");
        Console.WriteLine($"poorHuman={dry} oreSameLand={reachable} informed={informed} informedSameLand={connected} afterJam={retries} {Breakdown(stranded)}");
        Console.WriteLine($"prospectors={prospectors.Count} sent={routes.Count} miners={dug.Count} peakTripMonths={longest} workYears={miningMonths/(double)Year:F1} onceOnly={pay.Count(k=>k.Value<=3)} stalled={badRoutes.Values.Sum()} {Breakdown(badRoutes)}");
        Console.WriteLine($"earners={earners.Count} ever100={rich.Count} ever100Advanced={aspirants.Count} housedEver={housed.Count} sellers={sellers.Count} sales={w.Trades.Sales} turnover={w.Trades.Turnover} sects={w.Sects.Count} cash={w.People.Sum(a=>(long)a.Stones)}");
        foreach(var v in w.Mines.Values)Console.WriteLine($"ore={v.Site} left={v.Remaining} workers={v.Workers.Count} task={w.People.Count(p=>p.TaskMine==v.Site)}");
        foreach(var a in w.People.Where(p=>taskAge.GetValueOrDefault(p.Id)>12).Take(6))
            Console.WriteLine($"onRoad={a.Id} months={taskAge[a.Id]} {a.Mode} wait={a.Step?.MineWait} left={a.Until-w.Tick} site={a.Site} target={a.Target} task={a.TaskMine} {a.Why}");
        foreach(var a in advanced.OrderByDescending(a=>a.Stones).Take(5))Console.WriteLine($"example={a.Id} rank={a.Rank} cash={a.Stones} act={a.Action()} reason={a.Why} job={a.Shop.Job} ore={a.Prospects.Count} shiftsMonths={pay.GetValueOrDefault(a.Id)} shelter={a.Settled} history="+string.Join("|",a.History.Where(f=>f.Type is Deed.Purchase or Deed.Craft or Deed.Market or Deed.Blocked or Deed.Move).TakeLast(6).Select(f=>f.Text)));
        Console.WriteLine($"advanced={advanced.Length} funded={advanced.Count(a=>a.Available>=100)} knowMine={advanced.Count(a=>a.Prospects.Count>0)} pledged={advanced.Count(a=>w.Funds.Any(f=>f.Founders.Contains(a.Id)))} ongoing={advanced.Count(a=>a.BuildingUntil>0)} sheltered={advanced.Count(a=>w.CultivationNeeds(a).Housing<100)}");
    }
}
