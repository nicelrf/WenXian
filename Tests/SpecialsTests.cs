namespace WenXian.Sim;

public sealed partial class World
{
    public static void CheckSpecials(Rules rules,Action<bool,string> check)
    {
        World Build(int seed,int n,int size,int visitors=30,int ceiling=70,int start=0,bool wild=true){
            var maps=Enumerable.Range(0,n).Select(i=>Region.Generate(seed,i,128,128,
                pixels:Enumerable.Repeat((byte)1,128*128).ToArray())).ToArray();
            var config=new Dictionary<string,double>(rules.Default){
                ["visitors"]=visitors,["visitorLine"]=100,["population"]=ceiling};
            return new World(seed,size,rules,config,maps,start,greatWild:wild);
        }
        static bool Blocked(Action act){
            try{act();return false;}
            catch(InvalidOperationException){return true;}
            catch(InvalidDataException){return true;}
        }
        static bool Residents(World w)=>w.People.All(p=>
            !w.IsGreatWild(w.Area[p.Birthplace])&&!w.IsGreatWild(w.Area[p.Home]));
        var plain=Build(428,1,2,wild:false);
        plain.Advance(Year);
        check(plain.Visitors==30&&plain.HumanMaps==1&&plain.Mountains==null,"未启用大山时人界照常迁入");
        var none=Build(428,1,0);
        none.Advance(Year*2);
        check(none.People.Count==0&&none.Seq==0&&none.Visitors==0&&none.Mountains!.Beasts.Count>0,
            "未投放时不补员，妖兽仍然存在");
        var stopped=Build(112,1,2,0);
        stopped.Advance(Year);
        check(stopped.Visitors==0,"补员设为零时无他乡客");
        var full=Build(918,5,5,30,5,4);
        full.Advance(Year);
        check(full.Visitors==0&&Residents(full),"满员时无人迁入");
        check(Blocked(()=>Build(418,1,0,start:1)),"不能将十万大山设为修士开局地图");
        var denied=Build(831,1,4);
        int cell=denied.Mountains!.Dens[0].Cell, site=denied.Locate(1,cell);
        check(Blocked(()=>denied.SpawnAt(1,cell))&&Blocked(()=>denied.Spawn(site))&&denied.Seq==4,
            "在有效山地格拒绝两种投放入口，不消耗人物编号");
        // Simulate the land availability reported by a map edit at the annual boundary.
        var fallback=Build(754,5,1);
        foreach(var m in fallback.Maps.Take(5))m.Habitable=0;
        fallback.NewYear();
        check(fallback.Visitors==0&&fallback.Seq==1,"全部人界无落脚地时不能回退至大山");
        fallback.Maps[4].Habitable=fallback.Maps[4].Cells.Length;
        fallback.NewYear();
        check(fallback.Visitors==30&&fallback.People.Where(p=>p.Origin==Origin.Visitor).All(p=>fallback.Area[p.Birthplace]==4),
            "只剩一张可住人界时补员全部落在该界");
        int visitors=0,cases=0;
        foreach(int n in new[]{1,5})foreach(int seed in new[]{7,418,1207,92361,30759}){
            var w=Build(seed,n,3,start:n-1);
            if(w.Maps.Length!=n+1||w.HumanMaps!=n||w.GreatWildMap!=n||w.Maps[n].Name!="十万大山"||
                !Residents(w)||w.Mountains!.Beasts.Count==0||w.Mountains.Beasts.Any(b=>b.Map!=n))
                throw new Exception($"大山分图或初始人口异常 {n}/{seed}");
            w.Advance(Year);
            var again=Storage.Decode(Storage.Encode(w),rules);
            w.Advance(Year);again.Advance(Year);
            if(again.Visitors!=60||!Residents(w)||!Residents(again)||again.GreatWildMap!=n||
                again.People.Any(p=>p.Origin==Origin.Visitor&&again.Area[p.Birthplace]>=n))
                throw new Exception($"读回续推后补员或住所越界 {n}/{seed}");
            if(Storage.Hash(w)!=Storage.Hash(again))
                throw new Exception($"读回续推分歧 {n}/{seed}");
            visitors+=again.Visitors;cases++;
        }
        check(cases==10&&visitors==600,$"{cases} 组单界或五界加独立大山，{visitors} 名迁入者均由人界接纳，存读续推一致");
        var travel=Build(418,1,0,0);
        var actor=travel.SpawnAt(0,64*128+64);
        int id=actor.Id,origin=actor.Site,den=travel.Mountains!.Dens[0].Cell;
        check(travel.Possess(actor)&&travel.ControlMove(1,den)!=""&&actor.Site==origin,
              "炼气修士不得无条件入山");
        actor.Rank=2;actor.Path=Discipline.Body;
        travel.Apply(rules,new(travel.Config){["escape2"]=3000});
        string order=travel.ControlMove(1,den);
        check(order==""&&actor.CrossingId!=0,"已有修士通过遁空前往兽巢 "+order);
        void Land(int map){
            for(int step=0;step<Year*4&&travel.OnMap(actor)!=map;step++)travel.Advance(1);
            if(travel.OnMap(actor)!=map)throw new Exception("遁空未正常抵达 "+map);
        }
        void Reload(){
            travel=Storage.Decode(Storage.Encode(travel),rules);
            actor=travel.Get(id)??throw new Exception("入山者身份丢失");
            if(travel.PossessedId!=id||!Residents(travel))throw new Exception("入山者附身或住所异常");
        }
        Reload();Land(1);Reload();
        check(travel.Mountains!.Visits.TryGetValue(id,out var record)&&record.Origin==origin&&travel.People.Count==1&&
              travel.Visitors==0&&actor.Birthplace==origin,"入山途中和到达后读档，沿用本人、原籍和附身状态");
        string gathered=travel.GatherWild(actor);
        check(gathered==""&&travel.GatherWild(actor)!=""&&record!.Collected==1,"同一兽巢只可取材一次 "+gathered);
        check(actor.Bag.Doses(Medicine.Bone)==1&&actor.Bag.Medicines!.Single().Map==1,
            "兽巢皮骨只入炼丹库存，保留采集地点");
        var herbs=new List<HerbSpot>();
        travel.NearbyHerbs(0,64*128+64,80,herbs);
        check(herbs.Count>0&&herbs.All(h=>h.Kind!=Medicine.WildLotus),"普通人界不产大山特有灵植");
        travel.NearbyHerbs(1,den,50,herbs);
        var lotus=herbs.First(h=>h.Kind==Medicine.WildLotus&&h.Ready(travel.Tick));
        check(lotus.Map==1,"兽巢周边能找到已成熟的玄霜莲");
        // Supply the other ingredients via the actual harvest and monster inventory paths.
        travel.MakeDrug(actor,lotus.Kind,lotus.Map,lotus.Cell,1);
        travel.WildGift(actor,1,1);travel.WildGift(actor,2,1);
        var beast=travel.Mountains.Beasts.First(b=>b.Map==1);
        travel.Apply(rules,new(travel.Config){["disabilityRate"]=100});
        travel.WildBody(actor).Loss=.6;
        travel.BeastWound(actor,beast.Name);
        check(actor.Disability is {Striker:0} scar&&scar.Cause.Contains(beast.Name),"妖兽重创留下实伤，不将罪责归于修士");
        beast.Target=id;
        check(travel.BrewMedicine(actor,6)!=""&&actor.Bag.Doses(Medicine.Core)==1,"受妖兽威胁时禁止开炉且不扣料");
        DropTarget(beast);
        Reload();
        order=travel.ControlWildReturn();
        check(order==""&&actor.CrossingId!=0,"已在山中的修士能折返人界 "+order);
        Reload();Land(0);Reload();
        check(actor.Site==origin&&travel.Mountains!.Visits.Count==0&&travel.Mountains.Returned==1&&travel.Seq==1&&
            travel.Visitors==0,"回到原址后清除入山记录，未生成替代人物");
        check(travel.BrewMedicine(actor,6)==""&&actor.Bag.Doses(Medicine.Core)==0&&
            actor.Bag.Doses(Medicine.WildLotus)==0&&actor.Bag.Doses(Medicine.Blood)==0,
            "回到人界后以玄霜莲、妖丹和精血开炉，耗材一次");
        Reload();
        travel.Advance(travel.BrewTime(6)+1);Reload();
        check(actor.Bag.Doses(Medicine.Restore)==2&&actor.DisabledByWound,"跨越存读和炼丹，伤残不自行消失");
        travel.RoadWound(actor);long rest=actor.Until;
        check(travel.UseMedicine(actor,Medicine.Restore)==""&&!actor.DisabledByWound&&
            travel.UseMedicine(actor,Medicine.Restore)!=""&&actor.Bag.Doses(Medicine.Restore)==1&&actor.Until==rest,
            "复原丹仅治旧患，无伤残不重复扣丹，新伤仍须休养");
        Reload();
    }
}

