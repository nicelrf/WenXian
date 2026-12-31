using static WenXian.Sim.Medicine;
namespace WenXian.Sim;

public sealed partial class World {
    public static void CheckMountainGoods(Rules rules,Action<bool,string> check){
        const int side=96,mid=48*side+48;
        World Fresh(int seed=418,bool plain=false)=>new(seed,0,rules,new(rules.Default){
            ["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0,["wildsVisit"]=0,
            ["medicineChance"]=30,["natureWeight"]=0
        },[Region.Generate(seed,0,side,side,pixels:plain?Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray():null)],greatWild:true);
        World Reload(World world){
            var copy=Storage.Decode(Storage.Encode(world),rules);
            if(Storage.Hash(copy)!=Storage.Hash(world))throw new Exception("山货存读分歧");
            return copy;
        }
        Actor Resident(World world,int cell,int cash=20000){
            var p=world.SpawnAt(0,cell,new BirthPlan{Roots=1});
            world.Halt(p,"准备");p.Stones=cash;p.Until=Year*5;world.RefreshOffers(p);return p;
        }
        int[] kinds=[Lingzhi,SunFruit,WildLotus,GoldSand,AgedBlood,ThunderBone,BloodRoot,VeinEssence,DragonScale,WoodHeart];
        int[] prices=[20,35,50,65,100,180,300,500,800,1500],shelf=[30,50,75,100,150,270,450,750,1200,2250];
        string Key(int kind)=>mountainKeys.Single(x=>x.Value==kind).Key;
        var seedWorld=Fresh();
        var locations=new Dictionary<int,int>();
        List<HerbSpot> near=[];
        for(int seed=418;seed<426;seed++){
            var world=seed==418?seedWorld:Fresh(seed);
            world.NearbyHerbs(0,mid,80,near);
            if(near.Any(h=>h.Specialty>=0))throw new Exception("人界越界产出");
            int map=world.GreatWildMap;
            world.NearbyHerbs(map,72*WildSide+72,80,near);
            foreach(var spot in near)if(spot.Specialty>=0)
                locations[spot.Specialty]=locations.GetValueOrDefault(spot.Specialty)+1;
        }
        Console.WriteLine("八个种子实际山货点数 "+string.Join("、",locations.Select(s=>Medicine.Names[s.Key]+s.Value)));
        check(new[]{Lingzhi,SunFruit,GoldSand,BloodRoot,VeinEssence,WoodHeart,WildLotus}.All(locations.ContainsKey)&&
            locations[WoodHeart]<locations[Lingzhi],"现行山野生成八组，大山七种采材可见，稀木少于外围灵芝，人界不产");
        var w=Fresh(419,true);
        var trader=Resident(w,mid);
        var market=new Exchange();
        foreach(int kind in kinds){
            int i=Array.IndexOf(kinds,kind),code=Exchange.FirstMedicine+kind;
            var item=w.Catalogue()[Key(kind)];int start=trader.Stones;
            market.Traders=1000;market.Stock[code]=1;
            int scarce=market.Quote(code,Price[kind]);market.Stock[code]=10000;
            int abundant=market.Quote(code,Price[kind]);
            check(item.Price==shelf[i]&&Price[kind]==prices[i]&&scarce<shelf[i]&&abundant>=prices[i]*3/4&&
                w.BuyTreasure(trader,item.Key)&&trader.Stones==start-shelf[i]&&TreasureHeld(trader,item.Key)==1&&
                trader.Bag.Medicines!.Last().Formula==-2,w.Catalogue()[Key(kind)].Name+" · 行价基准 "+Price[kind]+"，宝阁 "+item.Price+"，实收实扣");
        }
        check(w.SetShelfClosed("材料",true)&&!w.BuyTreasure(trader,Key(Lingzhi))&&
            w.GiveTreasure(trader,Key(Lingzhi),2)&&TreasureHeld(trader,Key(Lingzhi))==3&&
            trader.Bag.Medicines!.Last().Formula==-3,"停售不阻天赐，购买与天赐来源可辨");
        w.SetShelfClosed("材料",false);
        var loaded=Reload(w);
        w.Advance(Month);loaded.Advance(Month);
        check(Storage.Hash(w)==Storage.Hash(loaded),"十种实物与来源、宝阁销量存读续推一致");

        w=Fresh(418,true);
        var farmer=Resident(w,mid,0);
        var buyer=Resident(w,mid+1);
        w.GiveTreasure(farmer,Key(SunFruit));
        var fruit=farmer.Bag.Medicines!.Single();
        int silver=buyer.Stones+farmer.Stones;
        check(w.SeekGoods(buyer,Exchange.FirstMedicine+SunFruit)&&buyer.Bag.Medicines!.Single()==fruit&&
            farmer.Bag.Doses(SunFruit)==0&&farmer.Stones>0&&buyer.Stones+farmer.Stones==silver,
            "缺钱者寄售，异地有钱修士自主购买赤霞灵果，唯一编号与双方灵石守恒");
        check(w.Possess(buyer)&&w.BrewMedicine(buyer,FruitRecipe)==""&&buyer.Bag.Doses(SunFruit)==0,"开炉即耗赤霞灵果");
        w.Advance(w.BrewTime(FruitRecipe));double before=buyer.Xp;
        check(w.UseMedicine(buyer,GrowthPill)==""&&buyer.Xp>before&&buyer.Xp<=w.Need(buyer)&&
            buyer.NextGrowthPill==w.Tick+Year,"朝元丹实际增加修为，有一年药限，不越瓶颈");
        foreach(int recipe in new[]{DewRecipe,RootRecipe,HealRecipe}){
            var formula=Recipes[recipe];int raw=formula.Inputs[0].Kind;
            w.GiveTreasure(buyer,Key(raw));
            check(w.BrewMedicine(buyer,recipe)==""&&buyer.Bag.Doses(raw)==0,formula.Name+"开炉扣料");
            w.Advance(w.BrewTime(recipe));
            check(buyer.Bag.Doses(formula.Product)==formula.Yield,formula.Name+"实得"+Medicine.Names[formula.Product]+"×"+formula.Yield);
        }
        Reload(w);

        w=Fresh(418,true);
        var artisan=Resident(w,mid);
        w.Promote(artisan,true);w.SetVocation(artisan,Vocation.Forge);artisan.Shop.Forge.Skill=40;
        artisan.Bag.Ore=10;artisan.Bag.Hide=10;
        w.GiveTreasure(artisan,Key(GoldSand));bool boat=artisan.PreferBoat;
        check(w.PracticeCraft(artisan)&&artisan.Bag.Doses(GoldSand)==0&&
            (boat?artisan.Boat:artisan.Sword)>0&&artisan.Bag.Ore==(boat?8:6)&&artisan.Bag.Hide==(boat?7:9),
            "炼器师实际耗砂、铁、皮，得到带编号的飞行法器");
        foreach(var (kind,design,tier) in new[]{(ThunderBone,Design.Needle,1),(AgedBlood,Design.Fire,1),(DragonScale,Design.Summit,3)}){
            w.GiveTreasure(artisan,Key(kind));
            var batch=new CraftBatch{Recipe=design,Chance=50,QualityRoll=0};
            w.EnrichBatch(artisan,batch,tier,kind==AgedBlood);
            check(batch.Chance>50&&batch.QualityRoll>=30&&artisan.Bag.Doses(kind)==0,
                Medicine.Names[kind]+"投入即消耗，实际改变成率与品质判定");
        }
        check(w.Possess(artisan)&&w.BuildCave(artisan),"普通开府不需稀材");
        w.Advance(w.I("caveBuildMonths")*Month+1);
        w.GiveTreasure(artisan,Key(VeinEssence));
        check(w.Upgrade(artisan)&&artisan.Bag.Doses(VeinEssence)==0&&w.Caves[artisan.Cave].Inlaid&&
            Math.Abs(w.Efficiency(artisan)-.9)<.0001,"二级洞府嵌入地脉灵髓，聚灵效率从80%升至90%");
        Reload(w);

        w=Fresh(418,true);var leader=Resident(w,mid);
        w.Promote(leader,true);
        if(!w.FoundSect(leader))throw new Exception("开宗失败");
        var sect=w.MemberOf(leader)!;sect.Stones=20000;var land=w.Maps[0];
        foreach(var hall in new[]{Hall.Store,Hall.Library})if(!sect.Has(hall)){
            var room=sect.Survey(land,hall)!;
            w.CompleteHouse(sect,room);land.OccupiedPlots.Add(room.Cell(land,sect.Site));
        }
        w.RebuildPaths(0);w.GiveTreasure(leader,Key(WoodHeart));
        check(w.DonateArray(leader,sect,w.WriteArray(leader,5)),"宗主献阵法书");
        for(int m=0;m<13;m++)w.ArrayMonth(sect);
        check(sect.Formation is {Rooted:true,Alive:4} f&&Math.Abs(f.Yield-1.14)<.0001&&leader.Bag.Doses(WoodHeart)==0,
            "布阵完工耗万年青木心，五阶聚灵增益由9%升至14%");
        Reload(w);

        int visits=0;
        for(int seed=418;seed<436&&visits==0;seed++){
            w=seed==418?seedWorld:Fresh(seed);
            int map=w.GreatWildMap;
            if(w.HumanMountainGates.Count==0)continue;
            foreach(int gate in w.MountainGates){
                w.NearbyHerbs(map,w.Cell(gate),8,near,readyOnly:true);
                if(!near.Any(h=>h.Specialty>=0&&w.Maps[map].Connected(w.Cell(gate),h.Cell)))continue;
                int home=w.HumanMountainGates[0];
                var traveller=Resident(w,w.Cell(home),0);
                if(!w.Go(traveller,gate,"入山取材"))throw new Exception("未能前往界门");
                w.Advance(1);
                for(int i=0;i<Year*3&&w.OnMap(traveller)!=0&&w.Get(traveller.Id)!=null;i++)w.Advance(1);
                var loot=traveller.Bag.Medicines?.FirstOrDefault(u=>Mountain(u.Kind));
                if(loot==null)break;
                visits++;
                Console.WriteLine($"种子 {seed} · 炼气采材 第{w.Tick}刻，境界 {traveller.Rank} 来源 {loot.Map} 所在 {w.OnMap(traveller)} 归来 {w.Mountains!.Returned} 采集 {w.Mountains.RaritiesGathered} 寄售 {w.MedicineStock(traveller,loot.Kind).Selling} 行动 {traveller.Why}");
                check(traveller.Rank==0&&loot.Map==map&&w.OnMap(traveller)==0&&w.Mountains!.Returned==1&&
                    w.MedicineStock(traveller,loot.Kind).Selling,"炼气散修经界门自主采材、返回人界出售 "+Medicine.Names[loot.Kind]);
                var again=Reload(w);
                again.NearbyHerbs(map,loot.Cell,0,near);
                check(near.Single().Ripe>w.Tick,"采后再生时刻随档保留");
                break;
            }
        }
        check(visits>0,"外围至少一趟完整出入，未用飞行或补发材料");
        HashSet<int> hunted=[];
        for(int seed=418;seed<438&&hunted.Count<3;seed++){
            w=Fresh(seed,true);
            var hunter=Resident(w,w.Cell(w.HumanMountainGates[0]),0);
            if(!w.Go(hunter,w.MountainGates[0],"猎妖"))throw new Exception("未能入山");
            w.Advance(1);
            foreach(var beast in w.Mountains!.Beasts.ToArray()){
                w.HurtBeast(hunter,beast,1e12,true);
                long made=w.DrugSeq;
                w.HurtBeast(hunter,beast,1e12,true);
                if(made!=w.DrugSeq)throw new Exception("重复猎获");
            }
            var materials=hunter.Bag.Medicines!.Where(u=>Mountain(u.Kind)).ToList();
            if(materials.Any(u=>u.Map!=w.GreatWildMap||u.Formula!=-1)||materials.Count!=w.Mountains.RaritiesHunted)
                throw new Exception("斩妖材料来源或份数异常");
            hunted.UnionWith(materials.Select(u=>u.Kind));
        }
        check(hunted.SetEquals([AgedBlood,ThunderBone,DragonScale]),"受控击杀实际生成的妖兽可得血、骨和鳞，每头只结算一次");
    }
}
