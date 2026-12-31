namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckOreFields(Rules rules,Action<bool,string> check,string output){
        const int seed=56872898,side=5000;
        var draft=Region.Generate(seed,0,side,side);
        World Fresh(int density)=>new(seed,0,rules,new(rules.Default){["mineDensity"]=density},[draft]);
        var w=Fresh(3200);
        var field=new Region.OreField(draft);
        var hills=new Region.Foothills(draft);
        int Band(int k)=>field.Richness(k%side,k/side) switch{0=>0,<.45f=>1,_=>2};
        int[] sites=new int[3],counts=new int[3];
        HashSet<int> empty=[];
        int bare=-1;
        for(int k=0;k<draft.Cells.Length;k++){
            if(draft.Cells[k]!=(byte)Ground.Peak||draft.MineValley(k,empty,false,foothills:hills)<0)continue;
            int band=Band(k);
            sites[band]++;
            if(band==0)bare=k;
        }
        var cells=w.Mines.Values.Select(v=>w.Cell(v.Site)).ToArray();
        var inside=w.Mines.Values.Where(v=>!hills.Edge(w.Cell(v.Site))).ToArray();
        foreach(var v in inside){
            int k=w.Cell(v.Site),door=w.Cell(v.Mouth);
            Console.WriteLine($"interior ({k%side},{k/side}) grade={v.Grade} door=({door%side},{door/side})");
        }
        check(inside.Length>0&&inside.Length*20<cells.Length&&inside.All(v=>v.Grade>=2),
            $"山缘 {cells.Length-inside.Length}，山腹 {inside.Length}，山腹只有上品、极品");
        check(w.Mines.Values.All(v=>HasTwoLaneExit(w.Maps[0],w.Cell(v.Mouth),hills)),
            "所有矿口均有连续两格宽的实地谷路直达山外，拐弯也不会缩成一格");
        foreach(int k in cells)counts[Band(k)]++;
        Console.WriteLine($"seed={seed} size={side} habitable={draft.Habitable} eligible={string.Join('/',sites)} actual={string.Join('/',counts)} mines={cells.Length}");
        check(sites.All(n=>n>0)&&counts[0]==0&&counts[1]>0&&counts[2]>0,"有合格岩壁的无矿区保持空白，贫矿区和富矿区均有天然矿");
        check(counts[2]*1d/sites[2]>2d*counts[1]/sites[1],"按可用峰格计，富矿区出矿率高于贫矿区两倍");
        var distances=cells.Select(k=>Math.Sqrt(cells.Where(p=>p!=k).Min(p=>draft.DistanceSquared(p,k)))).ToArray();
        var sorted=distances.Order().ToArray();
        double median=(sorted[(sorted.Length-1)/2]+sorted[sorted.Length/2])/2;
        check(sorted[0]>=30&&median>40,$"间距最小 {sorted[0]:F2} 里，中位 {median:F2} 里，35 里内有邻矿 {sorted.Count(d=>d<=35)} 座");
        check(w.Mines.Values.All(v=>v.Mouth>=0&&!v.Placed)&&w.Mines.Values.Select(v=>v.Mouth).Distinct().Count()==cells.Length,"矿口可用且不重叠");
        File.WriteAllLines(Path.Combine(output,"ores.csv"),new[]{"x,y,nearest,richness,band,interior,grade"}.Concat(cells.Select((k,i)=>
            FormattableString.Invariant($"{k%side},{k/side},{distances[i]:F2},{field.Richness(k%side,k/side):F4},{Band(k)},{!hills.Edge(k)},{w.MineAt(0,k)!.Grade}"))));
        static Deposit[] Ores(World a)=>a.Mines.Values.Select(v=>new Deposit(a.Cell(v.Site),a.Cell(v.Mouth),v.Grade,v.Size)).ToArray();
        var actual=Ores(w);
        check(Ores(Fresh(3200)).SequenceEqual(actual),"重新创世的矿位、矿口、品级和规模一致");
        var low=Ores(Fresh(6400));var high=Ores(Fresh(1600));
        check(low.Length<actual.Length&&actual.Length<high.Length&&low.SequenceEqual(actual.Take(low.Length))&&
            actual.SequenceEqual(high.Take(actual.Length))&&high.All(v=>Band(v.Peak)>0),
            $"调密度保持原有矿位和无矿区，半密度 {low.Length}、默认 {actual.Length}、双倍 {high.Length}");
        foreach(var v in inside){
            int mouth=w.Cell(v.Mouth),outside=ValleyExit(w.Maps[0],mouth,hills);
            var down=w.SpawnAt(0,mouth);
            var up=w.SpawnAt(0,outside);
            up.TaskMine=v.Site;
            bool started=w.Go(down,up.Site,"出山")&&w.HandleMineIntent(up)&&up.Moving;
            bool walked=started,arrived=false,entered=false;
            Console.WriteLine($"mouth={mouth} outside={outside} started={started} {down.Why} / {up.Why}");
            int waits=0;
            for(int t=0;t<4*Year&&(!arrived||!entered);t++){
                walked&=(entered||!w.MotionAt(up).Airborne)&&(arrived||!w.MotionAt(down).Airborne);
                if(!entered&&up.Step?.Wait==true||!arrived&&down.Step?.Wait==true)waits++;
                w.Advance(1);
                arrived|=!down.Moving&&w.Cell(down.Site)==outside;
                entered|=up.InMine==v.Site;
                if(t%(Month*3)==Month*3-1)Console.WriteLine($"t={w.Tick} out={w.ActualCell(down)} {down.Why} in={w.ActualCell(up)} {up.Why} waits={waits}");
            }
            check(walked&&arrived&&entered,
                $"山腹矿实走，修士同时从矿口和山外相向步行，一人入矿、一人出山，tick={w.Tick} waits={waits}");
        }
        var placed=draft.SurveyMine(bare,2,1)!;
        draft.Manual.Add(placed);
        check(Ores(Fresh(3200)).First()==placed,"无矿区仍可手放指定品级的矿山");
        var small=new World(418,0,rules,maps:[Region.Generate(418,0,512,512)],greatWild:true);
        check(small.Mines.Count>0&&small.Mines.Values.All(v=>small.Area[v.Site]==0),"十万大山不布天然矿");
        small.SpawnAt(0,small.Cell(small.Mines.Values.First().Mouth));
        var loaded=Storage.Decode(Storage.Encode(small),rules);
        check(Storage.Hash(small)==Storage.Hash(loaded),"存读不重排矿脉与谷路");
        foreach(var sim in new[]{small,loaded})sim.Advance(Year);
        check(Storage.Hash(small)==Storage.Hash(loaded),"有修士的世界续推一年一致");
    }

    // Inspect only the finished valley tiles, independently of the generator's
    // search and predecessor links. Two squares must share an entire edge.
    static bool HasTwoLaneExit(Region m,int door,Region.Foothills original)=>ValleyExit(m,door,original)>=0;
    static int ValleyExit(Region m,int door,Region.Foothills original){
        int width=m.Width;
        bool Valley(int k)=>m.Cells[k]==(byte)Ground.Valley;
        var seen=new HashSet<int>();
        var pending=new Queue<int>();
        void Visit(int k){
            if(k<0||k%width==width-1||k+width>=m.Cells.Length||!seen.Add(k))return;
            if(Valley(k)&&Valley(k+1)&&Valley(k+width)&&Valley(k+width+1))pending.Enqueue(k);
        }
        Visit(door);Visit(door-1);Visit(door-width);Visit(door-width-1);
        while(pending.TryDequeue(out int k)){
            if(original.Outside(k)&&m.DistanceSquared(door,k)>=16)return k;
            Visit(k-width);Visit(k+width);Visit(k-1);Visit(k+1);
        }
        return -1;
    }
}
