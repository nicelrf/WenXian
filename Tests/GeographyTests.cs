using WenXian.Sim;

static class GeographyTests
{
    public static void Run(Rules rules,Action<bool,string> check){
        var sizes=new List<int>();var layouts=new HashSet<int>();
        long ground=0,served=0;
        for(int seed=1;seed<=96;seed++){
            int w=seed%4==0?48:128,h=seed%5==0?85:w;
            var m=Region.Generate(seed,0,w,h);
            var s=new World(seed,0,rules,maps:[m]);
            m=s.Maps[0];
            sizes.Add(m.Cells.Count(x=>x>0)*100/m.Cells.Length);
            layouts.Add(m.Habitable);
            if(!m.Wild||m.Habitable==0||s.Sects.Count!=0||s.Gates.Count!=0||m.Bridges.Count!=0||m.Steps.Count!=0)
                throw new Exception($"seed {seed} invalid empty world");
            ground+=m.Habitable;
            for(int i=0;i<w*h;i++){
                var (x,y)=m.Point(i);
                if(m.CellAt(x,y)!=i)throw new Exception("projection drift");
                if(m.OpenGround(i))served++;
            }
            if(seed%8==0&&Storage.Hash(s)!=Storage.Hash(Storage.Decode(Storage.Encode(s),rules)))
                throw new Exception("wilderness changed on load");
        }
        check(sizes.Max()-sizes.Min()>=18&&layouts.Count>=3,$"96 wilderness layouts, land {sizes.Min()}–{sizes.Max()}%");
        check(ground>0&&served==ground,"exact projection and habitable land count");
        var dry=Region.Generate(418,0,128,128,25,forest:0,mountains:0);
        var flooded=Region.Generate(418,0,128,128,78,forest:100,mountains:0);
        check(dry.Habitable>flooded.Habitable*2&&dry.Cells.All(x=>x is 0 or 1)&&flooded.Cells.All(x=>x is 0 or 2),
            "independent sea and vegetation controls");
        var plain=Region.Generate(418,0,128,128,50,roughness:0);
        var bays=Region.Generate(418,0,128,128,50,roughness:100);
        check(plain.Cells.Zip(bays.Cells).Count(p=>(p.First==0)!=(p.Second==0))>2000,"roughness reshapes coastline");
        var world=new World(418,0,rules,new(rules.Default){["population"]=1,["visitors"]=0},maps:[plain,bays],start:1,linkMaps:true);
        world.Advance(World.Year*10);
        check(world.People.Count==0&&world.Seq==0&&world.Past.Count==0,"empty worlds never self-seed");
        var here=world.Maps[1];
        string before=Storage.Hash(world);
        foreach(int bad in new[]{-1,Array.IndexOf(here.Cells,(byte)0),Array.IndexOf(here.Cells,(byte)3),here.Cells.Length}){
            try{world.SpawnAt(1,bad);throw new Exception("spawn accepted non-land");}catch(InvalidOperationException){}
        }
        check(Storage.Hash(world)==before,"rejected drops consume no ids or random draws");
        int cell=here.FindLand(here.Cells.Length/2);
        var actor=world.SpawnAt(1,cell);
        check(world.OnMap(actor)==1&&actor.Birthplace==world.Locate(1,cell)&&world.Where(actor)==here.Point(cell)&&
            actor.Rank==0&&actor.Age(world.Tick)==world.I("adult"),"first actor stands on clicked cell in chosen map");
        try{world.SpawnAt(0,world.Maps[0].FindLand(0));throw new Exception("cap exceeded");}catch(InvalidOperationException){}
        check(world.People.Count==1&&world.Seq==1,"manual brush uses shared population limit");
        var restored=Storage.Decode(Storage.Encode(world),rules);
        check(Storage.Hash(restored)==Storage.Hash(world)&&restored.Where(restored.People[0])==world.Where(actor),"manual placement restores exactly");
        world.Advance(50);restored.Advance(50);
        check(Storage.Hash(restored)==Storage.Hash(world),"manual placement continues deterministically");
        world.Die(actor,"寿尽");world.Advance(1000);
        check(world.People.Count==0&&world.SpawnAt(1,cell).Id==2,"extinction waits for explicit placement with a fresh identity");
    }
}
