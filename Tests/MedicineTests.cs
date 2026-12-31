using static WenXian.Sim.Medicine;
namespace WenXian.Sim;

public sealed partial class World {
    public static void CheckMedicine(Rules rules,Action<bool,string> check,string output){
        const int side=96,mid=48*side+48;
        var pixels=Enumerable.Repeat((byte)1,side*side).ToArray();
        for(int y=3;y<side-3;y++){
            for(int x=8;x<22;x++)pixels[y*side+x]=2;
            pixels[y*side+25]=3;pixels[y*side+63]=0;
        }
        Region Map(int id=0)=>Region.Generate(418,id,side,side,pixels:pixels);
        World Fresh(int chance=30)=>new(418,0,rules,new(rules.Default){
            ["visitors"]=0,["risk"]=0,["sectChance"]=0,["medicineChance"]=chance,
            ["medicineEffort"]=0,["artisanRate"]=0,["shopChance"]=0,["insight"]=0
        },[Map(),Map(1)]);
        Actor Add(World w,int cell=mid){
            var a=w.SpawnAt(0,cell,new BirthPlan{Roots=1});
            a.Stones=5000;a.Until=10*Year;w.RefreshOffers(a);return a;
        }
        World Read(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Bad(World w){try{Read(w);return false;}catch(InvalidDataException){return true;}}
        World Round(World w,string label){
            World copy=Read(w);
            check(Storage.Hash(copy)==Storage.Hash(w),"存读一致 · "+label);
            return copy;
        }
        void Wait(World w,Actor p){
            for(int i=0;i<2*Year&&p.HerbTrip!=null;i++)w.Advance(1);
            if(p.HerbTrip!=null)throw new Exception("采药行程未完成");
        }
        void Seed(World w,Actor p,int kind,int n=1,int recipe=-1){
            w.MakeDrug(p,kind,w.Area[p.Site],w.Cell(p.Site),n,recipe);
            w.RefreshOffers(p);
        }
        var w=Fresh();
        List<HerbSpot> near=[];
        string hash=Storage.Hash(w);int addresses=w.Locations.Count;
        w.NearbyHerbs(0,mid,75,near);
        check(hash==Storage.Hash(w)&&w.Locations.Count==addresses&&w.People.Count==0&&near.All(h=>w.Maps[0].OpenGround(h.Cell))&&
            near.Select(h=>h.Kind).Distinct().Order().SequenceEqual([Dew,Root,Orchid,Stone]),
            "人界四种灵植，山水脚点、查看无副作用、无人世界不增修士");
        check(near.Any(h=>h.Habitat=="山麓"&&h.Kind==Stone)&&near.Any(h=>h.Habitat=="林下"&&h.Kind==Orchid)&&
            near.Any(h=>h.Habitat=="水畔"&&h.Kind==Dew)&&near.Any(h=>!h.Ready(0)),"山麓、林下、水边与成熟期");
        List<HerbSpot> readyHerbs=[];
        w.NearbyHerbs(0,mid,75,readyHerbs,readyOnly:true);
        check(readyHerbs.SequenceEqual(near.Where(h=>h.Ready(w.Tick)))&&Storage.Hash(w)==hash,"只查成熟灵植与完整列表筛选的顺序和数据一致");
        var patch=near.First(h=>h.Kind==Dew&&h.Ready(0)&&h.Distance2 is >0 and <=64);
        var p=Add(w);
        check(w.Possess(p)&&w.GatherMedicine(p,1,patch.Cell)!=""&&w.GatherMedicine(p,0,patch.Cell)==""&&p.Moving&&
            p.Bag.Doses(Dew)==0&&w.BrewMedicine(p,0)!="","附身跨图禁采，起步不发货，途中禁开炉");
        w.Advance(1);var copy=Round(w,"寻药途中");
        Wait(w,p);Wait(copy,copy.Get(p.Id)!);
        check(Storage.Hash(w)==Storage.Hash(copy)&&p.Bag.Doses(Dew)==2&&p.Site==w.Locate(0,patch.Cell)&&
            w.GatherMedicine(p,0,patch.Cell)!=""&&w.Regrowth.Count==1,"亲至采收，扣除野生存量并阻止重复采摘");
        long ripe=w.Regrowth.Values.Single();
        var units=p.Bag.Medicines!.Select(d=>d.Id).ToArray();
        check(w.BrewMedicine(p,0)==""&&p.Furnace!=null&&p.BusyField&&!OpenShop(p)&&p.Bag.Doses(Dew)==0&&
            w.BrewMedicine(p,0)!=""&&w.ControlMove(0,mid)!="","开炉即耗材，禁止重复炼制、移动和交易");
        w.Advance(Month-1);copy=Round(w,"开炉待成");
        check(p.Bag.Doses(Spring)==0&&w.ControlStop()!="","未满工时不出丹，中途禁止借停步跳过炉火");
        w.Advance(1);copy.Advance(1);
        check(Storage.Hash(w)==Storage.Hash(copy)&&p.Bag.Doses(Spring)==2&&p.MedicineSkill==3&&p.Furnace==null&&
            p.Bag.Medicines!.All(x=>x.Maker==p.Id&&x.Formula==0&&!units.Contains(x.Id)),"按期产丹，批次编号与采集原料分离");
        check(w.UseMedicine(p,Spring)!=""&&p.Bag.Doses(Spring)==2,"无伤不扣药");
        w.RoadWound(p);long before=p.Until;
        check(w.UseMedicine(p,Spring)==""&&p.Until-w.Tick==(before-w.Tick)/2&&w.UseMedicine(p,Spring)!=""&&
            p.Bag.Doses(Spring)==1,"回春丹只缩短本次伤势一次");
        Round(w,"服药养伤");
        w.Advance(ripe-w.Tick-1);
        check(w.FindHerb(0,patch.Cell,mid)?.Ready(w.Tick)==false,"再生前一刻仍不可采");
        w.Advance(1);
        check(w.FindHerb(0,patch.Cell,mid)?.Ready(w.Tick)==true,"到期再生");
        w=Fresh(-120);p=Add(w);w.Possess(p);
        Seed(w,p,Dew,2);w.BrewMedicine(p,0);w.Advance(Month);
        check(p.Bag.Doses(Spring)==0&&p.Bag.Doses(Dew)==0&&p.MedicineSkill==2,"炼制失败仍耗原料与时间，并积累经验");
        w=Fresh();p=Add(w);w.Possess(p);
        Seed(w,p,Orchid,4);Seed(w,p,Root,4);Seed(w,p,Stone,2);
        int roots=p.Roots;long end=p.End;
        w.BrewMedicine(p,2);w.Advance(3*Month);
        check(w.UseMedicine(p,Evergreen)==""&&p.FaceKept&&p.End==end&&p.Roots==roots&&
            p.AppearanceShare(end-1)==.5&&p.LifeShare(end-1)>.95,"定颜只影响外观，寿数、根骨与生理年龄照旧");
        w.BrewMedicine(p,3);w.Advance(4*Month);
        check(w.UseMedicine(p,Restore)!=""&&p.Bag.Doses(Restore)==1,"无永久伤残不耗复原丹");
        w.EditDisability(p,true);w.RoadWound(p);before=p.Until;
        check(w.UseMedicine(p,Restore)==""&&!p.DisabledByWound&&p.Until==before&&p.Bag.Doses(Restore)==0,
            "人界续脉方康复永久伤残，不免新伤调养");
        Round(w,"复原与定颜");
        w=Fresh();p=Add(w);w.Possess(p);
        check(!w.TryReceiveWildMaterial(p,3,1)&&!w.TryReceiveWildMaterial(p,0,0)&&
            w.TryReceiveWildMaterial(p,0,1)&&w.TryReceiveWildMaterial(p,1,2)&&w.TryReceiveWildMaterial(p,2,1),"妖兽三种材料入同一行囊，拒绝无效掉落");
        Seed(w,p,Dew);Seed(w,p,WildLotus);
        check(w.BrewMedicine(p,5)=="","精血与皮骨入融骨方");
        w.Advance(2*Month);
        check(w.BrewMedicine(p,6)==""&&p.Bag.Doses(Marrow)==2,"玄霜莲、精血与妖丹入玄霜续脉方");
        w.Advance(2*Month);
        check(p.Bag.Doses(Restore)==2&&p.Bag.Medicines!.All(x=>x.Kind>=Spring),"山中稀材缩短工时，一炉双丹，材料无副本");
        w.RoadWound(p);before=p.Until;
        check(w.UseMedicine(p,Marrow)==""&&p.Until-w.Tick==(before-w.Tick)/10,"玉髓丹保留一成调养时间");
        w=Fresh();p=Add(w);w.Promote(p,true);w.Possess(p);
        p.Spirit=0;Seed(w,p,SpiritDraught,1,1);p.Stress=65;Seed(w,p,CalmDraught,1,4);
        check(w.UseMedicine(p,SpiritDraught)==""&&p.Spirit==w.Stats(p).Spirit/2&&w.UseMedicine(p,CalmDraught)==""&&p.Stress==35,
            "回灵、清心分别恢复灵力和缓解冲突");
        w=Fresh();var seller=Add(w);var buyer=Add(w);var far=Add(w,mid+3);
        Seed(w,seller,Dew,3);Seed(w,seller,Spring,2,0);
        var listed=seller.Bag.Medicines!.First(x=>x.Kind==Spring);
        int key=Exchange.FirstMedicine+Spring;var lines=new List<MarketLine>();
        w.ReadMarket(buyer,lines);var quote=lines.Single(l=>l.Product/32==key);
        int silver=buyer.Stones+seller.Stones;
        w.ReadMarket(far,lines);
        check(quote.Total==1&&lines.Any(q=>q.Product==quote.Product&&q.Price==quote.Price)&&!w.BuyPosted(buyer,quote.Product,quote.Price+1)&&
            buyer.Bag.Doses(Spring)==0,"多余一颗才出售，本界异地看见同价，过期报价被拒");
        Round(w,"药物挂单");
        check(w.SeekGoods(buyer,key)&&buyer.Bag.Medicines!.Single()==listed&&seller.Bag.Doses(Spring)==1&&
            buyer.Stones+seller.Stones==silver&&buyer.Shop.Spent==quote.Price&&w.Trades.Count[key]==1&&
            !w.SeekGoods(buyer,key),"买卖原物交割、灵石守恒、不可重复成交");
        w.Die(buyer,"试验");
        var estate=w.FindEstate(seller)!;
        check(estate.Bag.Medicines!.Single()==listed&&w.TakeEstate(seller,estate)&&!w.TakeEstate(seller,estate)&&
            seller.Bag.Medicines!.Count(t=>t.Id==listed.Id)==1,"遗物只能拾取一次，编号与炼制者不变");
        Round(w,"身故与拾遗");
        seller.Bag.Medicines!.Add(listed);
        check(Bad(w),"读回拒绝重复的药品编号");
        w=Fresh();p=Add(w);w.Promote(p,true);
        check(w.FoundSect(p),"创立宗门用于核对药材库房");
        var court=w.MemberOf(p)!;Seed(w,p,Core);
        var material=p.Bag.Medicines!.Single();
        check(w.MoveDrug(court,p,material,true)&&!w.MoveDrug(court,p,material,true)&&court.Stock.Medicines!.Single()==material&&
            w.MoveDrug(court,p,material,false)&&p.Bag.Medicines!.Single()==material,"宗门按原权限存取原件");
        Round(w,"宗库");
        w=Fresh();p=Add(w);var q=Add(w,patch.Cell);
        check(w.GatherMedicine(p,0,patch.Cell)==""&&w.GatherMedicine(q,0,patch.Cell)=="","两人先后争采同一株");
        Wait(w,p);
        check(q.Bag.Doses(Dew)==2&&p.Bag.Doses(Dew)==0,"先到先采，后到无货");
        w=Fresh();p=Add(w);q=Add(w);
        Seed(w,p,Dew,2);w.BrewMedicine(p,0);w.Die(p,"试验");w.Advance(Month);
        check(w.FindEstate(q)?.Bag.Medicines is {Count:0}&&w.DrugSeq==2,"中途身故不出丹，不退已耗的药材");
        w=Fresh();p=Add(w);
        Seed(w,p,Dew,2);w.BrewMedicine(p,0);w.Halt(p,"中途撤离");
        check(p.Furnace==null&&!p.BusyField&&p.Bag.Doses(Dew)==0&&p.History[^1].Text.Contains("守火中断"),"紧急中断只记一次毁炉");
        Round(w,"守火遭中断");
        w=Fresh();p=Add(w);
        var spouse=w.SpawnAt(0,mid,new BirthPlan{Woman=!w.Woman(p.Id),Roots=1});
        p.Links[spouse.Id]=new(){Like=85,Trust=80};spouse.Links[p.Id]=new(){Like=89,Trust=83};
        w.Marry(p,spouse,true);w.Marry(spouse,p);
        Seed(w,p,Orchid);Seed(w,p,Bone);Seed(w,p,Restore,1,3);
        var ids=p.Bag.Medicines!.Select(t=>t.Id).ToArray();
        w.Die(p,"寿元已尽");
        check(spouse.Bag.Medicines!.Select(t=>t.Id).SequenceEqual(ids)&&spouse.Bag.Medicines!.All(t=>t.Maker==p.Id)&&
            spouse.History.Any(e=>e.Type==Deed.Inherit)&&w.FindEstate(spouse)==null,"同地道侣继承原药材、妖材、丹品与制作者，遗物不再可取");
        Round(w,"亲属继承");
        w=Fresh();p=Add(w);q=Add(w);
        Seed(w,p,Core);Seed(w,p,Core);
        w.ReserveMedicine(q,6);
        check(w.SeekGoods(q,Exchange.FirstMedicine+Core)&&q.Bag.Doses(Core)==1&&p.Bag.Doses(Core)==1&&
            w.MedicineStock(q,Core).Offered==0,"按指定丹方采购妖丹并优先留料");
        w=Fresh();p=Add(w);w.Possess(p);
        Seed(w,p,Dew,2);
        check(w.GatherMedicine(p,0,patch.Cell)==""&&p.HerbTrip!=null,"可中止的采药路程");
        w.Advance(2);
        check(w.ControlStop()==""&&p.HerbTrip==null&&p.Bag.Doses(Dew)==2&&w.Regrowth.Count==0,"停步不远程采摘");
        Round(w,"途中停步");
        foreach(string keyName in rules.Default.Keys.Where(k=>k.StartsWith("medicine"))){
            var config=new Dictionary<string,double>(rules.Default){[keyName]=double.NaN};bool refused=false;
            try{rules.Validate(config);}catch(InvalidDataException){refused=true;}
            check(refused,"规则校验 · "+keyName);
        }
        w=new World(761,120,rules,new(rules.Default){["visitors"]=0},[Region.Generate(761,0,128,128)]);
        w.Advance(4*Year);

        copy=Round(w,"自然推演四年");w.Advance(Year);copy.Advance(Year);
        check(Storage.Hash(w)==Storage.Hash(copy),"五年自然推演与读回续推相同");
        var all=w.People.SelectMany(a=>a.History).ToList();
        int gathers=all.Count(h=>h.Type==Deed.Craft&&h.Text.Contains("采得"));
        int brews=all.Count(h=>h.Type==Deed.Craft&&h.Text.Contains("炼得"));
        int uses=all.Count(h=>h.Type==Deed.Craft&&h.Text.StartsWith("服"));
        long sales=w.Trades.Count.Skip(Exchange.FirstMedicine).Take(Medicine.Count).Sum();
        Console.WriteLine($"自然五年 · 世界 761 初始 120 人，在世 {w.People.Count} 人 · 在世者采收 {gathers} 次，成丹 {brews} 炉，用药 {uses} 次，全体药品成交 {sales} 件");
        check(gathers>0&&brews>0,"修士在无人干预下采药与炼丹");
        Storage.Write(Path.Combine(output,"medicine.wxs"),w);
    }
}
