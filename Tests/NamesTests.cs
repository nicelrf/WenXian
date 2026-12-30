using System.Diagnostics;
namespace WenXian.Sim;

public sealed partial class World {
    public static void CheckNames(Rules rules,Action<bool,string> check,int wide){
        const int w=96;
        static int C(int x,int y)=>w*y+x;
        var land=new byte[w*w];
        void Rect(int x0,int y0,int x1,int y1,byte b){
            for(int y=y0;y<=y1;y++)Array.Fill(land,b,C(x0,y),x1-x0+1);
        }
        Rect(5,7,60,77,1);Rect(70,18,88,39,1);
        Rect(12,16,21,25,0);Rect(25,35,28,61,3);Rect(39,13,54,29,2);
        Rect(30,14,35,18,2);Rect(24,20,27,22,0);
        Rect(5,63,47,64,0);land[C(90,55)]=land[C(91,56)]=1;
        var a=Region.Generate(383,0,w,w,pixels:land);var b=a.Copy();b.Name=Region.Titles[1];
        var cfg=new Dictionary<string,double>(rules.Default){["visitors"]=0,["plunder"]=0,["sectChance"]=0};
        var sim=new World(383,0,rules,cfg,[a,b,Region.Generate(383,2,w,w,pixels:new byte[w*w])]);
        var control=new World(383,0,rules,cfg,[a,b,Region.Generate(383,2,w,w,pixels:new byte[w*w])]);
        var map=sim.Maps[0];
        GeoFeature At(int x,int y,bool ground=false)=>sim.GeoAt(0,C(x,y),ground)!;
        var mainland=At(32,31);var isle=At(77,32);
        check(mainland.Kind==GeoKind.Continent&&isle.Kind==GeoKind.Island&&
            At(90,55)==null&&At(91,56)==null&&At(32,16)==mainland&&At(25,21)==null&&
            sim.Landmarks(0).All(f=>f.Area>=GeoFeature.MinimumNamedArea(map)),
            "小屿、水洼不独立取名，零碎林斑使用所在大陆名");
        check(At(13,20).Kind==GeoKind.Lake&&At(6,63).Kind==GeoKind.River&&At(0,0).Kind==GeoKind.Sea&&
            At(26,40).Kind==GeoKind.Ridge&&At(41,17).Kind==GeoKind.Forest&&At(41,17,true)==mainland,
            "内湖、通海河道、外海、山岭和林海确实在格网上，山林归属原陆");
        check(sim.Landmarks(2).Single().Kind==GeoKind.Sea&&sim.GeoAt(-1,0)==null&&sim.GeoName(0,w,1)==""&&sim.GeoName(4,0,0)=="",
            "空海图没有假大陆，坐标越界不会串行或串界");
        check(sim.Landmarks(0).Select(f=>f.Name).SequenceEqual(control.Landmarks(0).Select(f=>f.Name))&&
            sim.Landmarks(0).DistinctBy(g=>g.Name).Count()==sim.Landmarks(0).Count,"同种子重建、同界地名唯一");
        int site=sim.Locate(0,C(77,32)),far=sim.Locate(1,C(77,32));
        var farName=sim.Place(far);ulong state=sim.State;
        string initial=sim.Place(site);
        check(sim.RenameGeo(0,isle.Id,"太 虚")!=""&&sim.RenameGeo(0,isle.Id,"太初宗")!=""&&
            sim.RenameGeo(0,isle.Id,"十万大山")!=""&&sim.RenameGeo(0,isle.Id,mainland.Name)!=""&&sim.RenameGeo(0,isle.Id,"阳")!=""&&sim.GeoEdits.Count==0,
            "拒绝界名、重复地名、宗派名、错字数和夹空格，不写假沿革");
        var person=sim.SpawnAt(0,C(77,32));person.Until=Year;
        sim.FactOf(person,Deed.Meet,"旧事",personal:true);
        var first=person.History[^1];
        sim.RememberEvent(site,"旧日纪事","人物",person.Id,category:"筑基");
        state=sim.State;
        check(sim.RenameGeo(0,isle.Id,"寻鹤岛")==""&&sim.Here(person).Contains("寻鹤岛")&&sim.Place(site)=="中州·寻鹤岛(77,32)"&&
            sim.Place(far)==farName&&farName.StartsWith(b.Name+"·")&&sim.State==state,
            "改名即时更新人物、坐标与界名，跨界同格不受影响，主随机不动");
        sim.FactOf(person,Deed.Meet,"中间往事",personal:true);var second=person.History[^1];
        sim.RememberEvent(site,"中间纪事","人物",person.Id,category:"结丹");
        sim.RenameGeo(0,isle.Id,"问鹤岛");
        sim.FactOf(person,Deed.Meet,"最后往事",personal:true);var last=person.History[^1];
        sim.RememberEvent(site,"最后纪事","人物",person.Id,category:"元婴");
        check(sim.PlaceAt(site,first.Tick,first.Id)==initial&&sim.PlaceAt(site,second.Tick,second.Id).Contains("寻鹤岛")&&
            sim.PlaceAt(site,last.Tick,last.Id).Contains("问鹤岛")&&sim.Chronicle().Any(e=>e.Text.Contains("旧日纪事")&&sim.EventPlace(e)==initial)&&
            sim.Chronicle().Any(e=>e.Text.Contains("中间纪事")&&sim.EventPlace(e).Contains("寻鹤岛"))&&
            sim.Chronicle().Any(e=>e.Text.Contains("最后纪事")&&sim.EventPlace(e).Contains("问鹤岛")),
            "同一刻两次改名，三批个人往事与三条编年各自仍指当时地名");
        int sites=sim.Sites.Count;
        var edits=sim.Chronicle(0).Where(e=>e.Landmark!=null).ToList();
        check(edits.Count==2&&sim.EventPlace(edits[0]).StartsWith("中州·问鹤岛(")&&edits[0].Landmark!.Cell==isle.Anchor&&sim.Chronicle(1).All(e=>e.Landmark==null)&&
            sim.Sites.Count==sites,"手动易名映入世界编年、按界可查，浏览不生成地点");
        string before=Storage.Hash(sim);int bridge=C(60,31);
        var draft=new TerrainBrush(sim,0);
        draft.Stroke(bridge,0,Ground.Grass);draft.Stroke(C(70,31),0,Ground.Grass);draft.End();
        var commit=sim.PrepareReshape(0,draft.Draft.Cells);
        check(Storage.Hash(sim)==before&&sim.State==state&&At(65,31).Kind==GeoKind.Sea,"未确认草稿和异步勘图均不改模拟世界");
        commit();
        check(At(32,31).Id==isle.Id&&At(32,31).Custom&&At(32,31).Kind==GeoKind.Continent&&
            sim.GeoEdits[^1].Changes.Any(c=>c.Event==GeoEvent.Merged&&c.From==mainland.Id&&c.To==isle.Id),
            "填海并陆保留手定名与永久编号，旧陆留并入记录");
        sim.Reshape(0,land);
        check(At(32,31).Id==isle.Id&&At(77,32).Id!=isle.Id&&sim.GeoEdits[^1].Changes.Any(c=>c.Event==GeoEvent.Split)&&
            sim.PlaceAt(site,last.Tick,last.Id).Contains("问鹤岛")&&sim.Place(site)!=sim.PlaceAt(site,last.Tick,last.Id),
            "再断陆桥，最大重叠者续名，分出地获新号，人物往事不漂移");
        int river=At(10,63).Id;
        sim.RenameGeo(0,river,"鸣玉川");
        Rect(5,63,5,64,1);sim.Reshape(0,land);
        check(At(10,63).Id==river&&At(10,63).Name=="鸣玉川"&&At(10,63,true)==At(10,63),"河口封闭，通海河道转为独立水体，原河段仍在");
        Rect(5,63,5,64,0);sim.Reshape(0,land);
        check(At(10,63).Id==river&&At(10,63).Name=="鸣玉川"&&At(10,63,true).Kind==GeoKind.Sea,"河口重开，河道与外海仍有各自地名");
        var oldPeak=At(26,40);var lostSite=sim.Locate(0,C(26,40));
        var peakName=sim.Place(lostSite);
        Rect(25,35,28,61,1);sim.Reshape(0,land);
        check(At(26,40).Kind==GeoKind.Continent&&sim.GeoEdits[^1].Changes.Any(c=>c.From==oldPeak.Id&&c.Event==GeoEvent.Vanished)&&
            sim.PlaceAt(lostSite,0)==peakName,"山脉抹去可查原名与旧址");
        var stable=At(41,17);
        Rect(1,1,2,2,1);sim.Reshape(0,land);
        check(At(41,17)==stable&&sim.Place(far)==farName,"远处一笔不引起无关山林和异界改名");
        Rect(78,49,90,55,1);sim.Reshape(0,land);
        check(At(90,55) is {Kind:GeoKind.Island,Area:91}&&At(91,56)==null&&
            sim.GeoEdits[^1].Changes.Any(c=>c.To==At(90,55).Id&&c.Event==GeoEvent.Appeared),
            "陆块扩到足够面积后获得地名，斜角相接的小屿仍不取名");
        sim.Groups();
        var bytes=Storage.Encode(sim);var reload=Storage.Decode(bytes,rules);
        check(Storage.Hash(reload)==Storage.Hash(sim)&&reload.PlaceAt(site,second.Tick,second.Id).Contains("寻鹤岛")&&
            reload.Place(site)==sim.Place(site),"沿革、地址缓存、地名读回一致");
        sim.Advance(Year);reload.Advance(Year);
        check(Storage.Hash(reload)==Storage.Hash(sim),"读回后一整年逐世界一致");
        void Invalid(Action<World> corrupt,string text){
            var copy=Storage.Decode(bytes,rules);corrupt(copy);bool rejected=false;
            try{Storage.Decode(Storage.Encode(copy),rules);}catch(InvalidDataException){rejected=true;}
            check(rejected,text);
        }
        Invalid(c=>c.Gazetteers![0][1].Name=c.Gazetteers[0][0].Name,"拒绝同图重名坏档");
        Invalid(c=>c.Gazetteers![0][0]=c.Gazetteers[0][0] with{Anchor=100000},"拒绝地名漂出地图坏档");
        Invalid(c=>c.GeoEdits[0].Prior[0].Sites[0]=far,"拒绝旧址串界坏档");
        Invalid(c=>c.GeoEdits[0].Changes[0]=c.GeoEdits[0].Changes[0] with{After="错误岛"},"拒绝断裂的更名沿革");
        var rng1=new World(418,16,rules,cfg,[Region.Generate(418,0,128,128)]);
        var rng2=Storage.Decode(Storage.Encode(rng1),rules);
        var g=rng2.Landmarks(0)[0];rng2.RenameGeo(0,g.Id,"抱青山");
        rng1.Advance(2*Year);rng2.Advance(2*Year);
        check(rng1.State==rng2.State&&rng1.People.Select(p=>(p.Id,p.Site,p.Act,p.Xp)).SequenceEqual(
            rng2.People.Select(p=>(p.Id,p.Site,p.Act,p.Xp))),"同种子两年改名对照，主随机、人物行动、位置、修为均一致");
        for(int i=0;i<6;i++){
            var r=Region.Generate(983+i,0,512,512);
            var sw=Stopwatch.StartNew();var c=new GeoChart(r);sw.Stop();
            var previous=new GeoChart(r,regionalNames:false);
            check(c.Features.All(f=>c.At(f.Anchor)==f||c.At(f.Anchor,true)==f)&&
                c.Features.All(f=>f.Area>=GeoFeature.MinimumNamedArea(r))&&
                c.Features.Count<previous.Features.Count,$"自然地图 {983+i} 具名地貌减少，锚点落在本地貌");
            Console.WriteLine($"seed={983+i} {Geography.Shape(r.Seed)} names={previous.Features.Count}->{c.Features.Count} elapsed={sw.Elapsed.TotalMilliseconds:F1}ms "+
                string.Join(" ",c.Features.GroupBy(f=>f.Kind).Select(k=>k.Key+"="+k.Count())));
        }
        // Repeated tiny edits as well as large strokes. The same stamp
        // intersects both layers and may split, merge and retire together.
        var brushWorld=new World(920,0,rules,cfg,[Region.Generate(920,0,100,100)]);
        var random=new Random(920);
        for(int frame=0;frame<24;frame++){
            var surface=brushWorld.Maps[0];
            var brush=new TerrainBrush(brushWorld,0);
            for(int stroke=0;stroke<6;stroke++){
                int k=random.Next(surface.Cells.Length);brushWorld.Locate(0,k);
                brush.Stroke(k,random.Next(1,12),(Ground)random.Next(4));brush.End();
            }
            brushWorld.Reshape(0,brush.Draft.Cells);
            var again=Storage.Decode(Storage.Encode(brushWorld),rules);
            if(Storage.Hash(again)!=Storage.Hash(brushWorld)||!again.places.SequenceEqual(brushWorld.places))
                throw new InvalidDataException("画笔重勘与读档不一致 "+frame);
            brushWorld=again;
        }
        check(brushWorld.GeoEdits.Count>0,"连续 24 次提交 144 笔后逐轮存读，地址、地名和沿革一致");
        var mountain=new World(383,0,rules,cfg,[a],greatWild:true);
        int wild=mountain.GreatWildMap;
        var terrain=mountain.Maps[wild];
        bool OnlyMountain(World world)=>world.Landmarks(wild).Count==0&&world.Gazetteers![wild].Count==0&&
            Enumerable.Range(0,terrain.Cells.Length).All(c=>world.GeoAt(wild,c)==null&&world.GeoAt(wild,c,true)==null&&
                world.GeoName(wild,c%terrain.Width,c/terrain.Width)=="十万大山");
        check(OnlyMountain(mountain)&&mountain.GeoName(wild,-1,0)==""&&mountain.GeoName(wild,terrain.Width,0)=="",
            "十万大山全图 20736 格只有界名，无山林、水系或陆块地名");
        var local=mountain.GeoAt(0,C(77,32))!;
        check(mountain.RenameGeo(wild,local.Id,"望云岭")!=""&&mountain.GeoEdits.Count==0&&
            mountain.RenameGeo(0,local.Id,"望云岭")==""&&mountain.GeoName(0,77,32)=="望云岭",
            "山中不许另取地名，人界仍能正常更名");
        var dens=mountain.Mountains!.Dens.Select(d=>mountain.Locate(wild,d.Cell)).ToArray();
        bool CorrectAddresses(World world)=>dens.Concat(world.MountainGates).All(s=>{
            int cell=world.Cell(s);
            string expected=$"十万大山({cell%terrain.Width},{cell/terrain.Width})";
            return world.Place(s)==expected&&world.Sites[s].Name==expected&&world.PlaceAt(s,0)==expected;
        });
        check(CorrectAddresses(mountain),"兽巢和界门地址只含十万大山与坐标");
        mountain.RememberEvent(dens[0],"发现兽巢","山野",category:"见闻");
        var continued=Storage.Decode(Storage.Encode(mountain),rules);
        mountain.Advance(Year);continued.Advance(Year);
        check(OnlyMountain(continued)&&CorrectAddresses(continued)&&continued.GeoName(0,77,32)=="望云岭"&&
            Storage.Hash(continued)==Storage.Hash(mountain),"山中单一地名、人界更名和存读续推一年一致");
        check(continued.Chronicle(wild).Any(e=>e.Text==continued.Place(dens[0])+"　发现兽巢"&&continued.EventPlace(e)==continued.Place(dens[0]))&&
            continued.Chronicle(wild).All(e=>e.Landmark==null),"山中编年只记界名和坐标，不产生易名记录");
        if(wide>0)CheckWideNames(wide,check);
    }
    static void CheckWideNames(int n,Action<bool,string> check){
        // Isolate the atlas cost: no unrelated population, mines or artists'
        // resources. Large sheets have curved shores and many small ridges.
        var fixture=new World{Seed=32,State=33,Maps=new Region[5],Bearings=Compass.Arrange(32,5)};
        for(int map=0;map<5;map++){
            byte[] land=new byte[n*n];
            for(int y=0;y<n;y++){
                int x0=n/9+(int)(n*.06*Math.Sin(y*.01+map));
                Array.Fill(land,(byte)1,n*y+x0,n-2*x0);
                if(y%91<59)for(int x=n/4;x<n*3/4;x+=113)
                    Array.Fill(land,(byte)(x%2==0?2:3),n*y+x,32);
            }
            fixture.Maps[map]=new Region{Wild=true,Name=Region.Titles[map],Seed=map,Cells=land,Width=n,Height=n};
        }
        long start=GC.GetTotalMemory(true);
        var watch=Stopwatch.StartNew();fixture.PrepareNames();watch.Stop();
        long retained=GC.GetTotalMemory(true)-start;
        int hits=0;
        var query=Stopwatch.StartNew();
        for(int j=0;j<500000;j++)if(fixture.GeoAt(j%5,(int)((long)j*7139%(n*n)))!=null)hits++;
        query.Stop();
        Console.WriteLine($"5x{n}x{n} terrain_only features={fixture.Gazetteers!.Sum(g=>g.Count)} survey_ms={watch.Elapsed.TotalMilliseconds:F1} retained_MiB={retained/1048576d:F2} queries=500000 elapsed_ms={query.Elapsed.TotalMilliseconds:F1} peak_working_MiB={Process.GetCurrentProcess().PeakWorkingSet64/1048576d:F1}");
        check(hits==500000&&fixture.State==33&&fixture.Sites.Count==0,"五张大图连续勘测、五十万次查地名无地址副作用");
        GC.KeepAlive(fixture);
    }
}
