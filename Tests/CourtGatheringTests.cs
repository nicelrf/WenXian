namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckCourtGathering(Rules rules,Action<bool,string> check){
        (World w,Actor chief,Sect court,Actor worker) Open(){
            var (w,chief,court)=ForestTrial.Found(rules);
            w.Config["courtFloor"]=6000;
            w.Config["risk"]=0;
            w.Config["medicineEffort"]=0;
            w.Config["produceEffort"]=0;
            w.Config["courtWage"]=0;
            w.SetTreasuryClosed(true);
            var m=w.Maps[0];
            int center=w.Cell(court.Site);
            int cell=court.Land.Where(c=>m.Cells[c]==(byte)Ground.Grass&&!w.PassageCell(0,c)&&
                m.Connected(center,c)&&w.NearbyLoggingTree(0,c,8,c)>=0).OrderBy(c=>m.DistanceSquared(center,c))
                .First(c=>{var pt=m.Point(c);return w.GroundClear(0,pt.X,pt.Y,pt.X,pt.Y);});
            var worker=w.SpawnAt(0,cell,new BirthPlan{Roots=1});
            worker.Until=chief.Until;
            if(!w.Admit(court,worker))throw new InvalidOperationException(w.AdmissionBlock(court,worker));
            return (w,chief,court,worker);
        }
        void Until(World w,Actor worker,Func<bool> ready,string phase,int limit=Year){
            for(int i=0;i<limit&&!ready();i++)w.Advance(1);
            if(!ready()){
                var court=w.Sects.Values.Single();
                throw new InvalidOperationException($"{phase}, tick {w.Tick}: {worker.Action()} {worker.Why}, {worker.GatherLoad}, "+
                    $"{court.BuildWait}, next {w.NextConstruction(court)}, timber {court.Stock.Timber}, work {court.SiteWork?.Timber}");
            }
        }
        void FillSupplies(Sect s){
            s.Stock.Ore=s.Stock.Hide=s.Stock.Sheets=s.Stock.Ink=4;
        }
        {
            var (w,chief,s,p)=Open();
            w.Config["medicineEffort"]=100;
            w.AssignCourtGathering(s);
            check((p.HerbTrip?.Court==s.Id||p.GatherLoad?.Court==s.Id)&&s.Stock.Medicines==null,
                "闭阁时宗门从实际药点派工，出发尚未入库");
            w.Config["medicineEffort"]=0;
            Until(w,p,()=>p.GatherLoad?.Herbs is {Length:>0},"收药");
            var herbs=p.GatherLoad!.Herbs!;
            check(s.Stock.Medicines==null&&p.Bag.Medicines==null&&herbs.All(h=>h.Maker==p.Id),"采得有编号灵植，公货在途");
            var twin=Storage.Decode(Storage.Encode(w),rules);
            check(Storage.Hash(w)==Storage.Hash(twin),"公货在途存读");
            Until(w,p,()=>p.GatherLoad==null,"灵植交库");
            twin.Advance(w.Tick-twin.Tick);
            check(herbs.All(h=>s.Stock.Medicines?.Contains(h)==true)&&Storage.Hash(w)==Storage.Hash(twin),"实到库房只交一次，来源及续推一致");
            var plant=herbs[0];
            var recipe=Array.FindIndex(Medicine.Recipes,f=>f.Needs(plant.Kind)>0);
            check(recipe>=0,"所采灵植有实物丹方用途");
            // Complete the building via the normal survey and the existing handover.
            w.CompleteHouse(s,s.Survey(w.Maps[0],Hall.Alchemy)!);
            w.Config["medicineChance"]=30;
            foreach(var (kind,count) in Medicine.Recipes[recipe].Inputs){
                int add=Math.Max(0,count-s.Stock.Doses(kind));
                w.MakeDrug(s.Stock.Medicines!,chief.Id,kind,0,w.Cell(s.Site),add,-1,"验收补齐辅料");
            }
            check(w.BrewCourtMedicine(s,chief,recipe)=="","以公库中的原物和辅料开炉");
            check(s.Stock.Medicines?.Contains(plant)==false&&chief.Bag.Medicines==null,"开炉扣同一株编号，私囊不扣料");
            var saved=Storage.Decode(Storage.Encode(w),rules);
            var finish=chief.Furnace!.Due-w.Tick;
            w.Advance(finish);saved.Advance(finish);
            int product=Medicine.Recipes[recipe].Product;
            check(s.Stock.Doses(product)==Medicine.Recipes[recipe].Yield&&chief.Bag.Doses(product)==0&&
                Storage.Hash(w)==Storage.Hash(saved),"守炉完成后成丹入宗库，存读续推一致");
            var dose=s.Stock.Medicines!.First(h=>h.Kind==product);
            check(w.MoveDrug(s,chief,dose,false)&&chief.Bag.Medicines?.Contains(dose)==true,"有权领用人可领取同一颗成丹");
        }
        {
            var (w,chief,s,p)=Open();
            FillSupplies(s);
            w.Config["produceEffort"]=100;
            w.AssignCourtGathering(s);
            check(p.ProduceTrip is {Kind:ProduceKind.Timber} trip&&trip.Court==s.Id,"宗门备木有实际林木目的地");
            int tree=w.Cell(p.ProduceTrip!.Site);
            w.Config["produceEffort"]=0;
            Until(w,p,()=>p.GatherLoad is {Supply:-1,Count:TimberPerTree},"林木砍伐");
            check(!w.LoggingTree(0,tree,out _)&&p.Bag.Timber==0&&s.Stock.Timber==0,"伐倒林木后公货在途");
            Until(w,p,()=>s.Stock.Timber==TimberPerTree,"木料交库");
            check(p.GatherLoad==null&&s.Stock.Timber==TimberPerTree,"木料实到并存入公库");
            w.Config["courtFloor"]=rules.Default["courtFloor"];
            s.Stones=w.I("courtFloor")+w.I("expandCost")+w.I("buildWage")-TimberPerTree*TimberValue;
            Until(w,p,()=>s.SiteWork is {Timber:TimberPerTree},"营建用木",2*Year);
            check(s.Stock.Timber==0&&s.SiteWork!.Materials==w.I("expandCost")-TimberPerTree*TimberValue,
                "营建开工扣除公库木料并抵材料费");
        }
        {
            var (w,chief,s,p)=Open();
            s.Stock.Timber=7;
            w.Promote(p,true);
            w.Advance(4*Month);
            w.Config["produceEffort"]=100;
            w.AssignCourtGathering(s);
            check(p.ProduceTrip?.Court==s.Id||p.ProduceWork?.Court==s.Id,
                $"公库缺料时派人去山野取材 · {p.Why}");
            w.Config["produceEffort"]=0;
            Until(w,p,()=>p.GatherLoad is {Supply:>=0},"采得材料");
            int item=p.GatherLoad!.Supply;
            long personal=Supply(p.Bag,item);
            Until(w,p,()=>Supply(s.Stock,item)>0,"材料交库");
            check(Supply(p.Bag,item)==personal&&Supply(s.Stock,item)>0,"收来的"+SupplyNames[item]+"归公库");
            w.CompleteHouse(s,s.Survey(w.Maps[0],Hall.Forge)!);
            Design design=item<2?Design.Needle:Design.Fire;
            s.Stock.Ore=Math.Max(BatchCost(design),s.Stock.Ore);
            s.Stock.Sheets=Math.Max(BatchCost(design),s.Stock.Sheets);
            s.Stock.Hide=Math.Max(1,s.Stock.Hide);
            s.Stock.Ink=Math.Max(1,s.Stock.Ink);
            chief.Shop.Job=Formula.All[(int)design].Job;
            long held=Supply(s.Stock,item);
            check(w.SupplyOrder(s,chief,new(){Recipe=design},true)==""&&Supply(s.Stock,item)<held&&s.Orders.ContainsKey(chief.Id),
                "闭阁仍可用采回的公料开百工公单");
        }
        {
            var (w,chief,s,_)=Open();
            w.CompleteHouse(s,s.Survey(w.Maps[0],Hall.Forge)!);
            chief.Shop.Job=Vocation.Scribe;
            int sheets=BatchCost(Design.Fire);
            s.Stock.Ore=s.Stock.Hide=s.Stock.Ink=1;s.Stock.Sheets=sheets;
            check(w.SupplyOrder(s,chief,new(){Recipe=Design.Fire},true)==""&&s.Stock.Brushes==1&&
                s.Stock.Ore==0&&s.Stock.Hide==0&&s.Stock.Sheets==0&&s.Stock.Ink==0,
                "闭阁制符以一铁一皮扎公用笔，并消耗公库纸墨");
        }
    }
}
