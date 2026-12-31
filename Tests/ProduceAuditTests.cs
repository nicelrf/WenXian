using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace WenXian.Sim;

public sealed partial class World {
    // The observer never places orders or asks the AI to choose a plan. Count
    // posted units for diagnostics, but never add them to the seller's stock.
    sealed class ProduceLedger {
        const int Kinds=Exchange.SupplyCount+Medicine.Spring;
        public static readonly string[] Names=[..SupplyNames,..Medicine.Names[..Medicine.Spring]];
        public sealed class Flow {
            public long WorkNeed,WorkLack,DrugNeed,DrugLack,HurtNeed,HurtLack;
            public long Born,Gift,Sale,Recovered,New,Spent,Bought,Miss,Waiting,Plans,First=-1;
            public readonly Dictionary<(string type,string name),long> Detail=[];
            public void Record(long tick,int delta,string source){
                string type;
                if(delta==0){Miss++;type="缺料尝试";}
                else if(source=="交易"){Sale+=delta;type="交易";}
                else if(delta<0){Spent-=delta;type="消耗";}
                else switch(source){
                    case "初始":Born+=delta;type="配给";break;
                    case "天赐":Gift+=delta;type="天赐";break;
                    case "宝阁":Bought+=delta;type="宝阁";break;
                    case "回炉":Recovered+=delta;type="回炉";break;
                    default:New+=delta;type="新产";if(First<0)First=tick;break;
                }
                var key=(type,source);
                Detail[key]=Detail.GetValueOrDefault(key)+(delta==0?1:Math.Abs((long)delta));
            }
        }
        public sealed class Snapshot(World w){
            public readonly long Tick=w.Tick;
            public readonly int Living=w.People.Count,Dead=w.Past.Count,Births=w.Seq,Victims=w.Mountains?.Victims??0;
            public readonly long[] Bags=new long[Kinds],Sects=new long[Kinds],Lost=new long[Kinds],
                Listed=new long[Kinds],Stale=new long[Kinds];
            public long Total(int i)=>Bags[i]+Sects[i]+Lost[i];
            static void Add(Satchel b,long[] target){
                for(int i=0;i<Exchange.SupplyCount;i++)target[i]+=Supply(b,i);
                if(b.Medicines is {} medicines)foreach(var m in medicines)
                    if(m.Kind<Medicine.Spring)target[Exchange.SupplyCount+m.Kind]++;
            }
            public static Snapshot Take(World w){
                var s=new Snapshot(w);
                foreach(var p in w.People){
                    Add(p.Bag,s.Bags);
                    if(p.GatherLoad is {} load){
                        if(load.Herbs is {} herbs){
                            foreach(var herb in herbs)if(herb.Kind<Medicine.Spring)s.Sects[Exchange.SupplyCount+herb.Kind]++;
                        }else if((uint)load.Supply<Exchange.SupplyCount)s.Sects[load.Supply]+=load.Count;
                    }
                    if(p.Asks==null)continue;
                    foreach(var lot in p.Asks){
                        int c=lot.Product/32;
                        int index=Exchange.IsSupply(c)?c-Exchange.FirstSupply:
                            c>=Exchange.FirstMedicine&&c<Exchange.FirstMedicine+Medicine.Spring?Exchange.SupplyCount+c-Exchange.FirstMedicine:-1;
                        if(index<0)continue;
                        s.Listed[index]+=lot.Units;
                        if(w.Tick-lot.Since>=Year)s.Stale[index]+=lot.Units;
                    }
                }
                foreach(var court in w.Sects.Values){
                    Add(court.Stock,s.Sects);
                    foreach(var x in court.InTransit)Add(x.Bag,s.Sects);
                }
                foreach(var drops in w.Estates.Values)foreach(var e in drops)Add(e.Bag,s.Lost);
                return s;
            }
        }
        public readonly Flow[] Items=Enumerable.Range(0,Kinds).Select(_=>new Flow()).ToArray();
        public long HurtMonths,ActorMonths,ForgeOK,ScribeOK,ForgeFail,ScribeFail,ForgeMonths,ScribeMonths;
        public long HealDue,HealCovered,RestoreDue,RestoreCovered,Heating;
        public void Complete(int f,int s,int ff,int sf){
            ForgeOK+=f;ScribeOK+=s;ForgeFail+=ff;ScribeFail+=sf;
        }
        public void MonthEnd(Actor p,MaterialCheck needs){
            ActorMonths++;
            if(needs.Injured)HurtMonths++;
            if(needs.Heal){HealDue++;if(needs.HealReady)HealCovered++;}
            if(needs.Restore){RestoreDue++;if(needs.RestoreReady)RestoreCovered++;}
            if(p.Furnace!=null)Heating++;
            if(p.Shop.Job==Vocation.Forge)ForgeMonths++;
            if(p.Shop.Job==Vocation.Scribe)ScribeMonths++;
            int demand=needs.Work|needs.Drug,missing=needs.WorkLack|needs.DrugLack;
            while(demand!=0){
                int i=System.Numerics.BitOperations.TrailingZeroCount((uint)demand),bit=1<<i;
                demand&=demand-1;
                var f=Items[i];f.Plans++;
                if((missing&bit)!=0)f.Waiting++;
                if((needs.Work&bit)!=0)f.WorkNeed++;
                if((needs.WorkLack&bit)!=0)f.WorkLack++;
                if((needs.Drug&bit)!=0){
                    f.DrugNeed++;
                    if(needs.Treatment)f.HurtNeed++;
                }
                if((needs.DrugLack&bit)!=0){
                    f.DrugLack++;
                    if(needs.Treatment)f.HurtLack++;
                }
            }
        }
        public const string Header="起始刻,期末刻,材料,期初,新产,成年配给,天赐,宝阁,回炉,消耗,交易,期末,随身,宗门含运送,地面遗物,在售,寄售满年,缺料尝试,需求人月,缺料人月,首次新产刻,账差,百工需求人月,百工缺料人月,药方需求人月,药方缺料人月,伤病药方需求人月,伤病药方缺料人月";
        public long Difference(Snapshot a,Snapshot b,int i){
            var f=Items[i];
            return b.Total(i)-(a.Total(i)+f.Born+f.New+f.Gift+f.Bought+f.Recovered-f.Spent);
        }
        public void Write(StreamWriter file,Snapshot a,Snapshot b,StreamWriter? detail=null){
            for(int i=0;i<Kinds;i++){
                var f=Items[i];
                file.WriteLine($"{a.Tick},{b.Tick},{Names[i]},{a.Total(i)},{f.New},{f.Born},{f.Gift},{f.Bought},{f.Recovered},{f.Spent},{f.Sale},{b.Total(i)},{b.Bags[i]},{b.Sects[i]},{b.Lost[i]},{b.Listed[i]},{b.Stale[i]},{f.Miss},{f.Plans},{f.Waiting},{f.First},{Difference(a,b,i)},{f.WorkNeed},{f.WorkLack},{f.DrugNeed},{f.DrugLack},{f.HurtNeed},{f.HurtLack}");
                if(detail!=null)foreach(var (key,n) in f.Detail.OrderBy(x=>x.Key.type,StringComparer.Ordinal).ThenBy(x=>x.Key.name,StringComparer.Ordinal))
                    detail.WriteLine($"{a.Tick},{b.Tick},{Names[i]},{key.type},{key.name},{n}");
            }
        }
    }

    // These are month-end snapshots, not an estimate of suppressed demand.
    // Preferred recipes include preventive care. Count unmet treatment
    // separately, and never ask a lit furnace for a second set of ingredients.
    readonly record struct MaterialCheck(int Work,int WorkLack,int Drug,int DrugLack,bool Treatment,
        bool Injured,bool Heal,bool HealReady,bool Restore,bool RestoreReady);
    MaterialCheck MeasurePendingOrders(Actor p){
        int work=0,missing=0,drugs=0,lacking=0;
        var j=p.Shop;var bag=p.Bag;
        if(j.Job!=Vocation.None&&!j.Paused&&j.SkillOf(j.Job).Batch==null){
            // WorkNeed includes the last unfilled MaterialBill, even if the
            // trade selected it automatically (e.g. penning a forge book).
            bool brush=j.Job==Vocation.Scribe&&bag.Brushes==0;
            for(int i=0;i<Exchange.SupplyCount;i++){
                int units=WorkNeed(p,i);
                if(brush&&i<2)units=Math.Max(1,units);
                if(units<=0)continue;
                work|=1<<i;
                if(Supply(bag,i)<units)missing|=1<<i;
            }
            if((j.Project??j.Order) is {} d&&Formula.All[(int)d].Law is {} law){
                int alt=Alternate(bag,law,p);
                foreach(int k in ForgeLaw.Herbs){
                    int units=law.Need(k,alt);if(units==0)continue;
                    work|=1<<(5+k);
                    if(bag.Doses(k)<units+SavedForDose(p,k))missing|=1<<(5+k);
                }
            }
        }
        bool injured=p.InjuryUntil>Tick,heal=injured&&!p.WoundDosed,restore=NeedsRestoring(p);
        bool healReady=heal&&bag.Doses(Medicine.Spring)+bag.Doses(Medicine.Marrow)>0;
        bool restoreReady=restore&&bag.Doses(Medicine.Restore)>0;
        int recipe=p.Furnace==null?DesiredRecipe(p):-1;
        bool treatment=false;
        if(recipe>=0){
            var plan=Medicine.Recipes[recipe];
            treatment=plan.Product switch{
                Medicine.Spring or Medicine.Marrow=>heal&&!healReady,
                Medicine.Restore=>restore&&!restoreReady,
                _=>false
            };
            foreach(var (kind,n) in plan.Inputs){
                drugs|=1<<(5+kind);
                if(bag.Doses(kind)<n)lacking|=1<<(5+kind);
            }
        }
        return new(work,missing,drugs,lacking,treatment,injured,heal,healReady,restore,restoreReady);
    }

    static Region ProduceMap(int seed,int index,int side,string terrain){
        Region.Dimensions(side,side);
        var region=Region.Generate(seed,index,side,side);
        if(terrain=="normal")return region;
        var pixels=region.Cells;
        for(int i=0;i<pixels.Length;i++)pixels[i]=terrain switch{
            "grass"=>1,"wood"=>2,
            "no-mountain"=>pixels[i]==3?(byte)1:pixels[i],
            "no-water"=>pixels[i]==0?(byte)1:pixels[i],
            "no-wood"=>pixels[i]==2?(byte)1:pixels[i],
            _=>throw new ArgumentException("Unknown --terrain: "+terrain)};
        return Region.Generate(seed,index,side,side,pixels:pixels);
    }
    public static void AuditProduction(Rules rules,Dictionary<string,string> options,string output){
        int Opt(string key,int fallback)=>options.TryGetValue("--"+key,out var value)?int.Parse(value,CultureInfo.InvariantCulture):fallback;
        int years=Opt("years",320),interval=Opt("interval",20),seed=Opt("seed",418),side=Opt("size",96),maps=Opt("maps",1);
        int initial=Opt("population",72),great=Opt("great",1);
        if(years<=0||interval<=0||maps is <1 or >5||great is <0 or >1)throw new ArgumentException("Invalid duration, interval or map count");
        string terrain=options.GetValueOrDefault("--terrain","normal");
        bool open=options.ContainsKey("--open"),verify=options.ContainsKey("--verify");
        var watch=Stopwatch.StartNew();
        var assembly=typeof(World).Assembly.ManifestModule.ModuleVersionId;
        var rulesHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"rules.json"))));
        var resume=options.GetValueOrDefault("--resume");
        World w;
        if(resume!=null){
            using var meta=JsonDocument.Parse(File.ReadAllText(resume+".json"));
            if(meta.RootElement.GetProperty("assembly").GetGuid()!=assembly||meta.RootElement.GetProperty("rulesHash").GetString()!=rulesHash)
                throw new InvalidDataException("只能续推同一构建与同一规则的本轮实测存档");
            w=Storage.Read(resume,rules);
            if(Storage.Hash(w)!=meta.RootElement.GetProperty("hash").GetString())throw new InvalidDataException("实测存档不匹配");
            terrain=meta.RootElement.GetProperty("terrain").GetString()!;
            open=!w.TreasuryClosed;
        }else{
            w=new World(seed,initial,rules,maps:Enumerable.Range(0,maps).Select(i=>ProduceMap(seed,i,side,terrain)).ToArray(),greatWild:great!=0);
            w.SetTreasuryClosed(!open);
        }
        long sales=w.Sales.Values.Sum();
        if(!open&&sales!=0)throw new InvalidOperationException("宝阁在初始阶段有成交");
        StreamWriter Table(string path,string header){
            var writer=new StreamWriter(Path.Combine(output,path),false,new UTF8Encoding(true));
            writer.WriteLine(header);return writer;
        }
        using var periods=Table("periods.csv",ProduceLedger.Header);
        using var sources=Table("sources.csv","起始刻,期末刻,材料,类别,来源或去向,数量");
        using var pop=Table("population.csv","起始刻,期末刻,期末人口,成年,筑基及以上,宗门,新增人口,死亡,原生妖兽致死,成年人月,伤病人月,炼器师人月,制符师人月,炼器成,炼器败,制符成,制符败,宝阁销量,未服疗伤丹人月,其中有成丹,伤残人月,其中有复原丹,已开炉人月");
        using var balance=Table("balance.csv",ProduceLedger.Header);
        var start=ProduceLedger.Snapshot.Take(w);var before=start;
        var all=new ProduceLedger();var period=new ProduceLedger();
        var last=new Dictionary<int,(int forge,int scribe,int ff,int sf)>();
        foreach(var a in w.People)last[a.Id]=(a.Shop.Forge.Made,a.Shop.Scribe.Made,a.Shop.Forge.Failed,a.Shop.Scribe.Failed);
        // Start after creation. Opening inventory is measured directly, including
        // starter kits. 后续成年配给 is a flow separate from that opening stock.
        w.ProduceAudit=(i,n,source)=>{
            period.Items[i].Record(w.Tick,n,source);
            all.Items[i].Record(w.Tick,n,source);
        };
        long periodSales=sales;
        Console.WriteLine($"produce seed={w.Seed} years={years} n={w.People.Count} size={w.Maps[0].Width} terrain={terrain} great={w.Mountains!=null} closed={w.TreasuryClosed} build={assembly}");
        int unmatched=0;
        for(int y=1;y<=years;y++){
            for(int m=1;m<=12;m++){
                w.Advance(Month);
                foreach(var p in w.People){
                    if(p.Child)continue;
                    var f=p.Shop.Forge;var s=p.Shop.Scribe;
                    var old=last.GetValueOrDefault(p.Id);
                    if(old!=(f.Made,s.Made,f.Failed,s.Failed)){
                        period.Complete(f.Made-old.forge,s.Made-old.scribe,f.Failed-old.ff,s.Failed-old.sf);
                        all.Complete(f.Made-old.forge,s.Made-old.scribe,f.Failed-old.ff,s.Failed-old.sf);
                        last[p.Id]=(f.Made,s.Made,f.Failed,s.Failed);
                    }
                    var needs=w.MeasurePendingOrders(p);
                    period.MonthEnd(p,needs);
                    all.MonthEnd(p,needs);
                }
            }
            if(y%interval!=0&&y!=years)continue;
            var end=ProduceLedger.Snapshot.Take(w);
            period.Write(periods,before,end,sources);
            periods.Flush();sources.Flush();
            for(int i=0;i<all.Items.Length;i++)if(period.Difference(before,end,i)!=0){
                unmatched++;
                Console.Error.WriteLine($"账差 y={y} {ProduceLedger.Names[i]} {period.Difference(before,end,i)}");
            }
            long sold=w.Sales.Values.Sum();
            if(!open&&(!w.TreasuryClosed||sold!=0))throw new InvalidOperationException("闭阁期间出现采购");
            pop.WriteLine($"{before.Tick},{end.Tick},{end.Living},{w.People.Count(p=>!p.Child)},{w.People.Count(p=>p.Rank>=1)},{w.Sects.Count},{end.Births-before.Births},{end.Dead-before.Dead},{end.Victims-before.Victims},{period.ActorMonths},{period.HurtMonths},{period.ForgeMonths},{period.ScribeMonths},{period.ForgeOK},{period.ForgeFail},{period.ScribeOK},{period.ScribeFail},{sold-periodSales},{period.HealDue},{period.HealCovered},{period.RestoreDue},{period.RestoreCovered},{period.Heating}");
            pop.Flush();
            Console.WriteLine($"y={y} n={end.Living} forge={period.ForgeOK} scribe={period.ScribeOK} new={period.Items.Sum(x=>x.New)} spent={period.Items.Sum(x=>x.Spent)} sold={period.Items.Sum(x=>x.Sale)} diff={unmatched} seconds={watch.Elapsed.TotalSeconds:F1}");
            before=end;periodSales=sold;period=new();
        }
        w.ProduceAudit=null;
        all.Write(balance,start,before);balance.Flush();
        var finalTick=w.Tick;
        var summary=new {
            assembly,rulesHash,storage=Storage.Version,seed=w.Seed,terrain,years,interval,start=start.Tick,end=finalTick,initial=start.Living,
            people=w.People.Count,deaths=before.Dead-start.Dead,great=w.Mountains!=null,closed=w.TreasuryClosed,treasurySales=periodSales-sales,
            maps=w.Maps.Select(r=>new{r.Name,r.Width,r.Height,grass=r.Cells.Count(c=>c==1),wood=r.Cells.Count(c=>c==2),rock=r.Cells.Count(c=>c==3),water=r.Cells.Count(c=>c==0)}).ToArray(),
            wildReturns=w.Mountains?.Returned??0,wildSlain=w.Mountains?.Slain??0,wildForaged=w.Mountains?.Foraged??0,
            rareHarvest=w.Mountains?.RaritiesGathered??0,rareHunt=w.Mountains?.RaritiesHunted??0,
            all.ActorMonths,all.HurtMonths,all.ForgeMonths,all.ScribeMonths,all.ForgeOK,all.ForgeFail,all.ScribeOK,all.ScribeFail,
            all.HealDue,all.HealCovered,all.RestoreDue,all.RestoreCovered,all.Heating,
            unmatched,seconds=watch.Elapsed.TotalSeconds,output=Path.GetFullPath(output)
        };
        var json=new JsonSerializerOptions{WriteIndented=true,Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
        void WriteStatus(bool? continuation)=>File.WriteAllText(Path.Combine(output,"summary.json"),JsonSerializer.Serialize(new{summary,continuation},json));
        WriteStatus(null);
        if(verify||options.ContainsKey("--save")){
            string path=Path.Combine(output,"world.wxs");
            Storage.Write(path,w);
            var hash=Storage.Hash(w);
            File.WriteAllText(path+".json",JsonSerializer.Serialize(new{assembly,rulesHash,terrain,hash},json));
            if(verify){
                var copy=Storage.Read(path,rules);
                if(copy.TreasuryClosed!=w.TreasuryClosed||Storage.Hash(copy)!=hash)
                    throw new InvalidDataException("保存读回状态不一致");
                w.Advance(Year);copy.Advance(Year);
                bool ok=Storage.Hash(w)==Storage.Hash(copy);
                WriteStatus(ok);
                if(!ok)throw new InvalidDataException("读档后续推一年不一致");
                Console.WriteLine("PASS closed/open state and continuation for one extra year outside observation");
            }
        }
        if(unmatched!=0)throw new InvalidOperationException($"{unmatched} 段物产收支不符，请核对来源与去向");
    }
}
