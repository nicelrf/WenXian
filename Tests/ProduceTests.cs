namespace WenXian.Sim;

public sealed partial class World {
    // Directed fixtures are kept separate from --produce-audit, whose world
    // uses the live rules unmodified and receives no extra stock or orders.
    internal static void CheckProduceResources(Rules rules,Action<bool,string> check){
        const int seed=418,side=96,mid=48*side+48;
        var pixels=Enumerable.Repeat((byte)1,side*side).ToArray();
        for(int y=0;y<side;y++){
            for(int x=5;x<23;x++)pixels[y*side+x]=2;
            pixels[y*side+25]=3;
            // Leave a broad unbridged stretch of shore for gathering. Narrow
            // crossings and both their banks must now remain clear.
            if(y%13!=0||y is >20 and <75)pixels[y*side+63]=0;
            if(y%9==0)pixels[y*side+25]=1;
        }
        World Fresh(byte[]? layout=null,int effort=0){
            var w=new World(seed,0,rules,new(rules.Default){
                ["visitors"]=0,["risk"]=0,["sectChance"]=0,["medicineEffort"]=0,["artisanRate"]=0,
                ["shopChance"]=0,["insight"]=0,["produceEffort"]=effort,["mountainBroodMonths"]=24
            },[Region.Generate(seed,0,side,side,pixels:layout??pixels),Region.Generate(seed,1,side,side,pixels:pixels)]);
            w.SetTreasuryClosed(true);
            Array.Fill(w.MountainLife!.Brood,24*Month);
            return w;
        }
        Actor Add(World w,int cell){
            var p=w.SpawnAt(0,cell);
            p.Until=Year*5;w.RefreshOffers(p);
            return p;
        }
        World Read(World w)=>Storage.Decode(Storage.Encode(w),rules);
        World Round(World w,string label){
            var copy=Read(w);
            check(copy.TreasuryClosed&&Storage.Hash(copy)==Storage.Hash(w),"存档读回一致 · "+label);
            return copy;
        }
        bool Reject(World w){
            try{Read(w);return false;}catch(InvalidDataException){return true;}
        }
        void Paint(World w,int cell,Ground what){
            var brush=new TerrainBrush(w,0);
            if(!brush.Stroke(cell,0,what))throw new Exception("未改变地块");
            w.Reshape(0,brush.Draft.Cells);
        }
        List<ProduceSpot> SitesOf(World w){
            List<ProduceSpot> all=[];w.NearbyProduce(0,mid,75,all);return all;
        }
        void Wait(World w,Actor p){
            for(int i=0;i<Year*2&&(p.ProduceTrip!=null||p.ProduceWork!=null);i++)w.Advance(1);
            if(p.ProduceTrip!=null||p.ProduceWork!=null)throw new Exception("取材未完成 "+p.Why);
        }
        var w=Fresh();
        string hash=Storage.Hash(w);int addresses=w.Locations.Count;
        var plots=SitesOf(w);List<ProduceSpot> ripe=[];
        w.NearbyProduce(0,mid,75,ripe,readyOnly:true);
        check(Storage.Hash(w)==hash&&w.Locations.Count==addresses&&ripe.Count>0&&ripe.Count<plots.Count&&
            ripe.SequenceEqual(plots.Where(h=>h.Ready(w.Tick))),"查看任意地图与成熟筛选不改时序、不登记站点");
        bool Adjacent(int cell,byte type)=>Enumerable.Range(0,8).Any(d=>w.Maps[0].Adjacent(cell,d) is >=0 and var c&&pixels[c]==type);
        check(plots.All(h=>w.Maps[0].OpenGround(h.Cell)&&!w.Maps[0].OccupiedPlots.Contains(h.Cell)&&
            (h.Kind switch{
                ProduceKind.Iron or ProduceKind.Moss=>Adjacent(h.Cell,3),
                ProduceKind.Reed or ProduceKind.Sand=>Adjacent(h.Cell,0),
                ProduceKind.Pine=>pixels[h.Cell]==2,
                >=ProduceKind.PoorIron=>false,
                _=>true})), "水岸、岩壁、林地限定及可达脚点");
        check(plots.Select(h=>h.Kind).Distinct().Count()==8,"混合地貌有八种常规产地");
        foreach(var ground in new[]{Ground.Grass,Ground.Wood}){
            var poor=Fresh(Enumerable.Repeat((byte)ground,side*side).ToArray());
            var land=SitesOf(poor);
            check(land.Select(x=>x.Supply).Distinct().Count()==4&&land.Any(x=>x.Kind>=ProduceKind.PoorIron)&&
                !land.Any(x=>x.Kind is ProduceKind.Iron or ProduceKind.Moss or ProduceKind.Reed or ProduceKind.Sand),
                $"偏科地形 {ground} 四料齐备且无虚构水岸岩层");
            var slow=land.First(x=>x.Ready(0)&&x.Kind>=ProduceKind.PoorIron);
            var worker=Add(poor,slow.Cell);long had=Supply(worker.Bag,slow.Supply);
            check(poor.Possess(worker)&&poor.GatherProduce(worker,0,slow.Cell)==""&&worker.ProduceWork?.Due==Month,
                $"{ground} 贫瘠作业耗时一月");
            Wait(poor,worker);
            check(Supply(worker.Bag,slow.Supply)==had+slow.Yield&&slow.Yield==(slow.Supply==2?2:1),
                $"{ground} 低产量按原物入袋");
        }
        var reed=ripe.First(h=>h.Kind==ProduceKind.Reed&&!w.PassageCell(0,h.Cell));
        var actor=Add(w,reed.Cell);
        long stock=actor.Bag.Sheets;
        check(w.Possess(actor)&&w.GatherProduce(actor,1,reed.Cell)!=""&&w.GatherProduce(actor,0,reed.Cell)==""&&
            actor.BusyField&&!OpenShop(actor)&&actor.ProduceWork?.Due==Month/2&&actor.Bag.Sheets==stock&&
            w.GatherProduce(actor,0,reed.Cell)!=""&&w.ControlMove(0,mid)!="","附身亲采，拒绝跨图和重复开工，开工尚未发货");
        hash=Storage.Hash(w);w.Advance(0);
        check(hash==Storage.Hash(w),"零刻暂停不结算");
        w.Advance(Month/2-1);
        check(actor.Bag.Sheets==stock&&actor.ProduceWork!=null,"收获前一刻无成品");
        var loaded=Round(w,"半月采制尚未完成");
        var invalid=Read(w);invalid.Get(actor.Id)!.ProduceWork=actor.ProduceWork! with{Due=w.Tick};
        check(Reject(invalid),"拒绝伪造的提前完工");
        w.Advance(1);loaded.Advance(1);
        check(Storage.Hash(w)==Storage.Hash(loaded)&&actor.Bag.Sheets==stock+reed.Yield&&w.ProduceRegrowth.Count==1&&
            w.GatherProduce(actor,0,reed.Cell)!="","半个月收一批，读回续推同结果，未再生不能重复采");
        long next=w.ProduceRegrowth.Single().Value;
        check(next==w.Tick+reed.Months*Month,"青苇从收获刻开始再生");
        w.Apply(rules,new(w.Config){["produceGrowth"]=200,["produceDuration"]=200});
        check(w.CurrentProduce(0,reed.Cell,reed.Cell) is {} changed&&changed.Ripe==next&&changed.Months==2*reed.Months,
            "调整再生倍率不改已采期限");
        w.Advance(next-w.Tick-1);
        check(w.CurrentProduce(0,reed.Cell,reed.Cell)?.Ready(w.Tick)==false,"再生前一刻不可采");
        w.Advance(1);
        check(w.GatherProduce(actor,0,reed.Cell)==""&&actor.ProduceWork?.Due==next+Month,"到期可采且新作业延长到一月");
        w.Apply(rules,new(w.Config){["produceDuration"]=100});
        check(actor.ProduceWork?.Due==next+Month,"调工时不追改已开工作业");
        w.Advance(Month);
        next=w.ProduceRegrowth.Single().Value;
        Paint(w,reed.Cell,Ground.Sea);
        check(w.CurrentProduce(0,reed.Cell,reed.Cell)==null,"水淹后产点立即失效");
        Paint(w,reed.Cell,(Ground)pixels[reed.Cell]);
        check(w.CurrentProduce(0,reed.Cell,reed.Cell)?.Ripe==next,"恢复地形保留原再生期限");
        Round(w,"画笔重绘与再生记录");
        w=Fresh();actor=Add(w,reed.Cell);stock=actor.Bag.Sheets;
        check(w.GatherProduce(actor,0,reed.Cell)=="","地貌改变前已开工");
        Paint(w,reed.Cell,Ground.Sea);w.Advance(Month/2);
        check(actor.ProduceWork==null&&actor.Bag.Sheets==stock&&w.ProduceRegrowth.Count==0,"作业中淹没，无货也不消耗产点");
        Paint(w,reed.Cell,(Ground)pixels[reed.Cell]);
        check(w.CurrentProduce(0,reed.Cell,reed.Cell) is {} edit&&edit.Ripe>w.Tick,"画回旧地仍需等待成熟");
        w=Fresh();actor=Add(w,reed.Cell);var rival=Add(w,reed.Cell);
        stock=actor.Bag.Sheets+rival.Bag.Sheets;
        check(w.GatherProduce(actor,0,reed.Cell)==""&&w.GatherProduce(rival,0,reed.Cell)=="","两人同刻争采，订单都开始");
        loaded=Round(w,"两人同刻开工");
        w.Advance(Month/2);loaded.Advance(Month/2);
        check(Storage.Hash(w)==Storage.Hash(loaded)&&w.ProduceRegrowth.Count==1&&actor.Bag.Sheets+rival.Bag.Sheets==stock+reed.Yield&&
            (actor.Bag.Sheets==stock/2) != (rival.Bag.Sheets==stock/2),"同刻只收一次，胜者与再生日存读一致");

        w=Fresh();actor=Add(w,mid);w.Possess(actor);
        var far=ripe.First(h=>h.Distance2>=20*20&&h.Distance2<=29*29&&h.Cell%side is >32 and <60&&w.Maps[0].ClearPatch(mid,h.Cell));
        stock=Supply(actor.Bag,far.Supply);
        check(w.GatherProduce(actor,0,far.Cell)!="","没有见闻，不能隔空锁定神识外产点");
        // The witness saw the plot from nearby. Do not occupy the only
        // landing point in the successful-trip fixture.
        var witness=Add(w,far.Cell+3);
        w.RememberProduce(witness,new(0,far.Cell,far.Kind,far.Ripe,w.Tick));
        var mail=w.FieldReport(witness,actor,true);w.ReadField(mail);
        List<ProduceSpot> known=[];hash=Storage.Hash(w);w.KnownProduce(actor,known);
        check(mail.Produce?.Cell==far.Cell&&known.Count(x=>x.Cell==far.Cell)==1&&hash==Storage.Hash(w),
            "传闻能指向远地，查看不改见闻与世界状态");
        var missed=Read(w);var stopped=Read(w);
        check(w.GatherProduce(actor,0,far.Cell)==""&&actor.Moving&&actor.ProduceTrip!=null&&Supply(actor.Bag,far.Supply)==stock,
            "凭消息长途取材，出发不发货");
        w.Advance(1);loaded=Round(w,"远途取材");
        Wait(w,actor);Wait(loaded,loaded.Get(actor.Id)!);
        check(Storage.Hash(w)==Storage.Hash(loaded),"远途取材读档续推一致");
        check(w.ActualCell(actor)==far.Cell,$"走到远地，实际地块 {w.ActualCell(actor)}，目标 {far.Cell}，{actor.Why}");
        check(Supply(actor.Bag,far.Supply)==stock+far.Yield&&w.ProduceRegrowth.Count==1,
            $"远途到达后采制入袋，{far.Kind} {stock} + {far.Yield}，实得库存 {Supply(actor.Bag,far.Supply)}，再生 {w.ProduceRegrowth.Count}，{actor.Why}");
        var traveler=stopped.Get(actor.Id)!;
        check(stopped.GatherProduce(traveler,0,far.Cell)==""&&stopped.ControlStop()==""&&
            traveler.ProduceTrip==null&&traveler.ProduceWork==null&&Supply(traveler.Bag,far.Supply)==stock,"途中停步不发货也不留取材行程");
        traveler=missed.Get(actor.Id)!;var first=missed.Get(witness.Id)!;
        check(missed.GatherProduce(first,0,far.Cell)=="","另一名修士先采");
        Wait(missed,first);missed.KnownProduce(traveler,known);
        check(known.Single(h=>h.Cell==far.Cell).Ready(missed.Tick)&&missed.GatherProduce(traveler,0,far.Cell)=="",
            "远方传闻不会自动得知他人刚刚采尽");
        Wait(missed,traveler);missed.KnownProduce(traveler,known);
        check(Supply(traveler.Bag,far.Supply)==stock&&known.Single(h=>h.Cell==far.Cell).Ripe>missed.Tick,
            "晚到者空手而归并更新成熟日期");
        invalid=Read(missed);invalid.ProduceRegrowth[long.MaxValue]=invalid.Tick+Month;
        check(Reject(invalid),"拒绝越界再生记录");
        invalid=Read(missed);invalid.Get(traveler.Id)!.Sources=[new(0,far.Cell,far.Kind,0,invalid.Tick+1)];
        check(Reject(invalid),"拒绝未来见闻");
        foreach(string setting in new[]{"produceEffort","produceDuration","produceGrowth"}){
            var f=rules.ById[setting];
            foreach(double v in new[]{f.Min,f.Max})rules.Validate(new(rules.Default){[setting]=v});
            bool blocked=false;
            try{rules.Validate(new(rules.Default){[setting]=f.Max+f.Step});}catch(InvalidDataException){blocked=true;}
            check(blocked,"拒绝越界规则 · "+setting);
        }

        w=Fresh();actor=Add(w,mid);w.Possess(actor);
        actor.Bag.Brushes=0;actor.Bag.Ore=0;actor.Bag.Hide=1;
        check(actor.Shop.Job==Vocation.None&&w.MakeBrush(actor)!=""&&actor.Bag.Hide==1,"缺铁不扣兽皮，普通散修无需图谱");
        actor.Bag.Ore=1;
        check(w.MakeBrush(actor)==""&&actor.ProduceWork?.Kind==ProduceKind.Brush&&w.MakeBrush(actor)!=""&&
            actor.Bag.Brushes==0&&actor.Bag.Hide==1&&actor.Bag.Ore==1,"无笔可扎笔，完成前不重复扣料");
        w.Advance(Month/2-1);loaded=Round(w,"扎笔中");
        w.Advance(1);loaded.Advance(1);
        check(Storage.Hash(w)==Storage.Hash(loaded)&&actor.Bag.Brushes==1&&actor.Bag.Hide==0&&actor.Bag.Ore==0&&
            w.MakeBrush(actor)!=""&&w.Sales.Count==0,"扎笔仅耗一铁一皮，已有笔不再制作");

        w=Fresh(effort:200);
        Actor? seller=null;
        for(int i=0;i<40;i++){
            var worker=Add(w,reed.Cell);
            worker.Stones=0;
            if(!w.ConsiderProduce(worker))continue;
            seller=worker;break;
        }
        check(seller!=null&&seller.Shop.Job==Vocation.None&&seller.ProduceWork?.Kind==ProduceKind.Reed,
            "无副业散修缺钱，自主就近采苇");
        stock=seller!.Bag.Sheets;
        Wait(w,seller);
        check(seller.Bag.Sheets==stock+reed.Yield,$"散修采回纸张，入袋 {seller.Bag.Sheets-stock}，{seller.Why}");
        bool Listed()=>seller.Asks?.Any(x=>x.Product/32==Exchange.FirstSupply+2&&x.Units>0)==true;
        for(int i=0;i<Year&&!Listed();i++)w.Advance(1);
        check(Listed(),$"散修自用之外自动寄售，{seller.Act}，{seller.Why}");
        var buyer=Add(w,w.Cell(seller.Site));w.SetVocation(buyer,Vocation.Scribe);
        buyer.Bag.Sheets=0;buyer.Stones=100;w.RefreshOffers(buyer);
        long balance=seller.Stones;
        check(w.Restock(buyer,false,2,1)&&buyer.Bag.Sheets==1&&seller.Bag.Sheets==stock+reed.Yield-1&&
            seller.Stones>balance&&seller.Stones+buyer.Stones==balance+100&&w.Sales.Count==0,
            "闭阁后制符师向普通散修买纸，货款和余量相符");

        w=Fresh();actor=Add(w,mid);w.SetVocation(actor,Vocation.Forge);
        actor.Bag.Sheets=actor.Bag.Ink=actor.Bag.Brushes=0;
        check(!w.Restock(actor,false,1,1)&&w.MeasurePendingOrders(actor).WorkLack==((1<<2)|(1<<3)),
            "炼器师抄书未备齐的纸墨计入缺料，符笔不计");
        loaded=Round(w,"抄书纸墨账单");
        check(loaded.MeasurePendingOrders(loaded.Get(actor.Id)!).WorkLack==((1<<2)|(1<<3)),
            "读档保留百工账单和缺料");
        w=Fresh();actor=Add(w,mid);
        var needs=w.MeasurePendingOrders(actor);
        check(actor.SavedRecipe==0&&needs.DrugLack==(1<<(5+Medicine.Dew))&&!needs.Treatment,"未指定留药亦统计预备药方");
        actor.InjuryUntil=Month;
        check(w.MeasurePendingOrders(actor) is {Treatment:true,Heal:true,HealReady:false},"受伤无丹，统计疗伤药方缺料");
        w.MakeDrug(actor,Medicine.Spring,0,mid,1,0);
        check(w.MeasurePendingOrders(actor) is {Treatment:false,Heal:true,HealReady:true},"受伤有成丹，补库需求不重复计算为救急");
        w=Fresh();actor=Add(w,mid);
        w.MakeDrug(actor,Medicine.Dew,0,mid,2);
        check(w.BrewMedicine(actor,0)==""&&w.MeasurePendingOrders(actor).Drug==0,"已开炉消耗的原料不重复计为缺料");

        w=Fresh();actor=Add(w,mid);
        w.Promote(actor,true);w.Promote(actor,true);w.SetVocation(actor,Vocation.Forge);
        actor.Shop.Forge.Skill=80;actor.Shop.Known|=1UL<<(int)Design.TideDrum;
        actor.Bag.Ore=8;actor.Bag.Hide=5;actor.Stones=500;
        actor.Shop.Project=Design.TideDrum;
        int[] herbs=[Medicine.Root,Medicine.Orchid,Medicine.Stone];
        foreach(int k in herbs)w.MakeDrug(actor,k,0,mid,2);
        check(w.ReserveMedicine(actor,3)&&!w.TryHighBatch(actor,Design.TideDrum)&&actor.Bag.Ore==8&&actor.Stones==500&&
            herbs.All(k=>actor.Bag.Doses(k)==2),"复原丹三味留料不能被惊潮鼓挪用");
        foreach(int k in herbs)w.MakeDrug(actor,k,0,mid,2);
        check(w.TryHighBatch(actor,Design.TideDrum)&&actor.Bag.Ore==0&&actor.Bag.Hide==0&&actor.Stones==452&&
            herbs.All(k=>actor.Bag.Doses(k)==2),"另采齐一炉才开工，完整保留续脉药材");
    }
}
