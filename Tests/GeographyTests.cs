using WenXian.Sim;

static class GeographyTests
{
    public static void Valleys(Rules rules,Action<bool,string> check){
        const byte valley=(byte)Ground.Valley,peak=(byte)Ground.Peak;
        int passes=0,valleys=0;
        void CheckGaps(Region m){
            int seed=m.Seed;
            int count=m.Cells.Count(b=>b==valley);
            if(count==0)throw new Exception($"种子 {seed} 没有山谷");
            valleys+=count;
            for(int i=0;i<m.Cells.Length;i++){
                if(m.Cells[i]!=peak)continue;
                foreach(int direction in new[]{1,3,5,6}){
                    int c=i;
                    bool clear=true;
                    for(int step=1;step<=(direction<4?16:10);step++){
                        c=m.Adjacent(c,direction);
                        if(c<0||m.Cells[c]==0)break;
                        if(m.Cells[c]==peak){
                            if(step>1)passes++;
                            if(!clear)throw new Exception($"山间缺谷 {seed} {i} {c}");
                            break;
                        }
                        clear&=m.Cells[c]==valley&&m.Land(c);
                    }
                }
            }
        }
        for(int seed=1;seed<=32;seed++){
            var m=Region.Generate(seed,0,127,113,mountains:24);
            if(!m.Cells.SequenceEqual(Region.Generate(seed,0,127,113,mountains:24).Cells))
                throw new Exception("同种子山谷不一致");
            var flat=Region.Generate(seed,0,127,113,mountains:0);
            if(flat.Cells.Contains(valley)||m.Cells.Where((t,i)=>(t==0)!=(flat.Cells[i]==0)).Any())
                throw new Exception("无山生谷或谷地侵占水域");
            CheckGaps(m);
        }
        check(passes>0,$"32 张山野生成图，{passes} 处相向山峰间的旱地均为谷底，共 {valleys} 格山谷，水域未改变");
        passes=valleys=0;
        for(int seed=1;seed<=8;seed++){
            var wild=new World(seed,0,rules,maps:[Region.Generate(seed,0,128,128)],greatWild:true);
            var mountain=wild.Maps[wild.GreatWildMap];
            CheckGaps(mountain);
            if(!wild.MountainGates.All(site=>mountain.Land(wild.Cell(site))))
                throw new Exception("生成山谷后界门无落脚点");
        }
        check(passes>0,$"8 张十万大山，{passes} 处山间旱地均为谷底，界门可落脚");
        var map=Region.Generate(381907,0,127,113);
        var w=new World(381907,0,rules,new(rules.Default){["visitors"]=0},[map]);
        var brush=new TerrainBrush(w,0);
        int center=Enumerable.Range(map.Width*10,map.Cells.Length-20*map.Width)
            .First(k=>k%map.Width>10&&k%map.Width<map.Width-29&&map.OpenGround(k)&&
                !map.OccupiedPlots.Contains(k));
        // Ensure that the exit joins the mainland so the island rescue action does not interrupt the walk.
        brush.Stroke(center+18,11,Ground.Grass);brush.End();
        brush.Stroke(center,5,Ground.Peak);brush.End();
        brush.Stroke(center,0,Ground.Valley);brush.End();
        int end=center+8;
        brush.Stroke(center+2,0,Ground.Valley);brush.Stroke(end,0,Ground.Valley);brush.End();
        var closed=(byte[])brush.Draft.Cells.Clone();
        brush.Stroke(center+1,0,Ground.Valley);brush.End();
        var open=(byte[])brush.Draft.Cells.Clone();
        check(brush.Undo()&&brush.Draft.Cells.SequenceEqual(closed)&&brush.Undo(true)&&brush.Draft.Cells.SequenceEqual(open),
            "单格山谷撤销和重做逐格一致");
        brush.Stroke(map.Cells.Length-1,3,Ground.Valley);brush.End();
        check(brush.Draft.Cells[^1]==valley&&brush.Undo()&&brush.Draft.Cells.SequenceEqual(open),"奇数边长边界笔刷可完整撤销");
        w.Reshape(0,closed);
        var p=w.SpawnAt(0,center);
        check(!w.Maps[0].Connected(center,end)&&w.GuideWalk(p,0,end)!=""&&!p.Moving,"普通山峰封口时炼气修士无法出谷");
        w.Reshape(0,open);
        var painted=w.Maps[0];
        check(painted.Connected(center,end)&&painted.Habitable==open.Count(Region.IsOpen)&&
            w.GuideWalk(p,0,end)==""&&p.AirStep<0&&p.Footpath!.All(k=>open[k]==valley),
            "同一地形开出一格宽山谷后全程步行");
        w.Advance((p.Until-w.Tick)/2);
        var copy=Storage.Decode(Storage.Encode(w),rules);
        check(copy.Maps[0].Cells.SequenceEqual(open)&&Storage.Hash(copy)==Storage.Hash(w),"山谷行走途中存读一致");
        long ticks=p.Until-w.Tick;
        w.Advance(ticks);copy.Advance(ticks);
        check(w.ActualCell(p)==end&&Storage.Hash(w)==Storage.Hash(copy),"修士沿谷底走到另一端，存读续推一致");
        var pilot=new World(381907,0,rules,maps:[Region.Generate(381907,0,map.Width,map.Height,pixels:open)]);
        var player=pilot.SpawnAt(0,center);
        check(pilot.Possess(player)&&pilot.ControlStop()==""&&pilot.ControlStep(-1,-1)!=""&&pilot.ControlStep(1,1)=="",
            "附身向山峰迈步受阻，向山谷迈步成功");
        pilot.Advance(player.Until-pilot.Tick);
        check(pilot.ActualCell(player)==center+1,"附身修士落脚在山谷格");
    }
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
