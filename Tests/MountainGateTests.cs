using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    public static void CheckMountainGates(Rules rules,Action<bool,string> check){
        World Build(int seed,int maps=2,int size=80)=>new(seed,0,rules,new(rules.Default){
            ["risk"]=0,["visitors"]=0,["wildsVisit"]=0,["wildsLimit"]=24},
            Enumerable.Range(0,maps).Select(i=>Region.Generate(seed,i,size,size,
                pixels:Enumerable.Repeat((byte)1,size*size).ToArray())).ToArray(),greatWild:true);
        void Until(World w,Func<bool> done,string label,int max=3200){
            for(int t=0;t<max&&!done();t++){
                if(w.I("wildsRenew")==120&&t%10==0)HoldAttacks(w);
                w.Advance(1);
            }
            if(!done())Console.WriteLine(string.Join("; ",w.People.Select(p=>
                $"{p.Id}: {p.Act}, map={w.OnMap(p)}, site={p.Site}, target={p.Target}, focus={p.Focus}, until={p.Until}, {p.Why}"))+
                $" tick={w.Tick}, dead={w.Past.Count}");
            check(done(),label);
        }
        World Reload(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void HoldAttacks(World w){
            // Passage and routing checks isolate geometry from random fights.
            // Spawned beasts keep their legal cells, patrol identities and loot.
            foreach(var beast in w.Mountains!.Beasts)beast.NextAttack=long.MaxValue/2;
            foreach(var beast in w.MountainLife!.Beasts)beast.NextAttack=long.MaxValue/2;
        }
        void QuietCrossing(World w){
            HoldAttacks(w);
            w.Apply(rules,new(w.Config){["wildsRenew"]=120,["mountainBroodMonths"]=24});
        }
        for(int seed=30;seed<42;seed++){
            var survey=Build(seed,1+seed%5);
            var m=survey.Maps[survey.GreatWildMap];int first=survey.Cell(survey.MountainGates[0]);
            check(survey.MountainGates.Count is >=4 and <=8&&survey.HumanMountainGates.Count==survey.HumanMaps&&
                survey.MountainGates.All(g=>EdgeDistance(m,survey.Cell(g))==0&&m.Connected(first,survey.Cell(g))),
                $"种子 {seed} · 边缘门数、每界入口及全山步行连通");
        }
        // An imported plain has no peak in the old three-cell sample.
        // Both continents need an entrance, even if neither has a mountain.
        var plain=Enumerable.Repeat((byte)Ground.Grass,320*256).ToArray();
        for(int y=0;y<256;y++)Array.Clear(plain,y*320+156,8);
        var islands=new World(84,0,rules,maps:[Region.Generate(84,0,320,256,pixels:plain)],greatWild:true);
        var cells=islands.HumanMountainGates.Select(islands.Cell).ToArray();
        check(cells.Length==2&&!islands.Maps[0].Connected(cells[0],cells[1])&&
            cells.All(c=>islands.GateApproaches(0,c)==8),"无山峰的两片大岛各有可步行抵达、八方畅通的入口");
        var valley=new World(418,0,rules,maps:[Region.Generate(418,0,512,512)],greatWild:true);
        foreach(int site in valley.HumanMountainGates){
            int c=valley.Cell(site);
            int routes=valley.GateApproaches(0,c);
            check(routes>=6&&MountainGateSpace(valley.Maps[0],c)>=46&&
                valley.Mines.Values.All(v=>valley.Maps[0].DistanceSquared(c,valley.Cell(v.Mouth))>256),
                $"山野 418 · 青玉门 ({c%512},{c/512}) 有 {routes} 条开阔进出方向，避开矿口");
        }
        var rush=new World(418,0,rules,new(rules.Default){["gateTime"]=1200,["visitors"]=0},
            maps:[Region.Generate(418,0,128,128)],greatWild:true);
        int entrance=rush.HumanMountainGates[0],gate=rush.MountainGates[0];
        var crowd=Enumerable.Range(0,100).Select(_=>rush.SpawnAt(0,rush.Cell(entrance))).ToArray();
        foreach(var member in crowd)rush.Halt(member,"到达青玉界门");
        check(crowd.All(p=>rush.Go(p,gate,"入山")&&rush.Passage(p) is {Mode:Way.Gate,GateId:0} c&&
            c.Start==rush.Tick&&c.Due==rush.Tick+1),"百人同刻抵达同门，普通跨界耗时设到上限也全部立即过门");
        var wave=Reload(rush);
        rush.Advance(1);wave.Advance(1);
        check(crowd.All(p=>p.Site==gate&&rush.Mountains!.Visits[p.Id].Origin==entrance)&&
            rush.Crossings.Count(c=>c.From==entrance&&c.To==gate&&c.End==c.Start+1)==100&&
            Storage.Hash(rush)==Storage.Hash(wave),"百人同抵山界，全员过门与读档续推一致");

        // Exercise the actual approaches, with return traffic already on
        // the road. At tick 400 a return detour may be about to replan.
        var mixed=new World(418,0,rules,new(rules.Default){["risk"]=0,["visitors"]=0,["wildsVisit"]=0},
            maps:[Region.Generate(418,0,128,128)],greatWild:true);
        var land=mixed.Maps[0];
        int door=mixed.HumanMountainGates[0],point=mixed.Cell(door),sent=0;
        foreach(int c in Enumerable.Range(0,land.Cells.Length).Where(k=>land.DistanceSquared(k,point) is >=100 and <=900&&
            land.OpenGround(k)&&land.Connected(k,point)).OrderBy(k=>land.DistanceSquared(k,point))){
            var walker=mixed.SpawnAt(0,c);mixed.Halt(walker,"备好行装");
            if(!mixed.Go(walker,mixed.MountainGates[sent%mixed.MountainGates.Count],"前往界门，赴十万大山历练"))continue;
            if(++sent==100)break;
        }
        mixed.Advance(400);
        var traffic=Reload(mixed);
        mixed.Advance(1);traffic.Advance(1);
        check(Storage.Hash(mixed)==Storage.Hash(traffic),"入山与返程交错时，读回首刻的实际脚程和绕路一致");
        mixed.Advance(99);traffic.Advance(99);
        check(Storage.Hash(mixed)==Storage.Hash(traffic)&&sent==100&&
            mixed.Crossings.Where(c=>c.From==door&&c.Mode==Way.Gate&&c.End==c.Start+1).Select(c=>c.Person).Distinct().Count()==sent,
            "百人分散出发后经同门入山，往返交错中读档续推两个月一致");

        var bank=Enumerable.Repeat((byte)Ground.Grass,80*80).ToArray();
        int shore=40*80+40;
        bank[shore+1]=0;
        var river=new World(447,0,rules,maps:[Region.Generate(447,0,80,80,pixels:bank)],greatWild:true);
        int pier=river.Locate(0,shore);
        river.HumanMountainGates[0]=pier;
        var across=river.SpawnAt(0,shore+2);var bystander=river.SpawnAt(0,shore-2);
        river.Halt(across,"往对岸");river.Halt(bystander,"路过");
        check(river.Go(across,river.MountainGates[0],"绕过水面")&&river.Go(bystander,pier,"只到门口"),
            "同岸路人与隔水入山者均可步行前往界门");
        river.Advance(2);
        check(across.Target==pier&&bystander.Target==pier&&river.Crossings.Count==0,
            "相隔两格也不能隔水过门，普通路过不触发传送");

        var late=Build(554,1);
        QuietCrossing(late);
        var m0=late.Maps[0];
        int near=late.HumanMountainGates[0],far=Enumerable.Range(0,m0.Cells.Length).MaxBy(c=>m0.DistanceSquared(c,late.Cell(near)));
        var firstIn=late.SpawnAt(0,late.Cell(near));var lastIn=late.SpawnAt(0,far);
        var delayed=new Outing{Kind=OutingKind.Mountain,Stage=OutingStage.Gather,Origin=near,Destination=late.MountainGates[0],
            Leader=firstIn.Id,Members=[firstIn.Id,lastIn.Id]};
        late.Outings.Add(delayed);firstIn.Party=lastIn.Party=delayed;
        late.TravelTogether(delayed);
        late.Advance(1);
        check(firstIn.Site==delayed.Destination&&lastIn.Target==near&&lastIn.Until>late.Tick+6*Month&&
            delayed.GraceLimit<=late.Tick+6*Month,"队友仍在远处，先到者在山界最多等半年");
        var resumedLate=Reload(late);
        late.Advance(6*Month+2);resumedLate.Advance(6*Month+2);
        check(firstIn.Party==null&&lastIn.Party==null&&firstIn.Site==near&&!lastIn.Moving&&
            !late.Mountains!.Visits.ContainsKey(firstIn.Id)&&Storage.Hash(late)==Storage.Hash(resumedLate),
            "会合到期，山中队员经原门返程，迟到者在真实脚下结束赶路，读档续推一致");

        var w=Build(418);
        QuietCrossing(w);
        int home=w.HumanMountainGates[0],map=w.GreatWildMap;
        int east=w.MountainGates[1];
        int north=w.MountainGates.Where(g=>g!=east).MinBy(g=>w.Maps[map].DistanceSquared(w.Cell(g),w.Cell(east)));
        var adult=w.SpawnAt(0,w.Cell(home)+3);
        int id=adult.Id;
        check(adult.Rank==0&&w.Possess(adult)&&w.ControlMountainGate(east,home)=="","炼气附身，选择人界门和山界落点");
        Until(w,()=>w.Passage(adult) is {Mode:Way.Gate,GateId:0},"真实步行到人界门后过门");
        var mid=Reload(w);var loaded=mid.Get(id)!;
        check(Storage.Hash(mid)==Storage.Hash(w),"过门途中存读一致");
        Until(mid,()=>mid.OnMap(loaded)==map&&loaded.Site==east,"读回接续落在所选山界门");
        check(mid.Next(loaded,mid.HumanMountainGates[1])<0,"山门无法借道去另一人界");
        check(mid.ControlMountainGate(north)=="","选择另一座山界门还界");
        Until(mid,()=>mid.OnMap(loaded)==0,"炼气从另一座山界门返回",9000);
        check(loaded.Site==home&&mid.Crossings[^1].From==north,"返程落在当初进山的青玉门");

        var flight=Build(422);int origin=flight.Locate(0,1025);
        QuietCrossing(flight);
        var flyer=flight.SpawnAt(0,flight.Cell(origin));
        check(flight.EditVital(flyer,new(flyer.Name,flyer.Roots,2,Discipline.Spell,0,120,100,100,false))==""&&flight.Possess(flyer),
            "结丹遁空入山夹具");
        int arrival=flight.MountainGates[0];
        int foot=flight.Cell(arrival)+(flight.MountainGateSide(arrival) switch{
            0=>3,1=>3*WildSide,2=>-3,_=>-3*WildSide
        });
        check(flight.ControlMove(flight.GreatWildMap,foot)==""&&flight.Passage(flyer)?.Mode==Way.Flight,"直接遁空依旧可用");
        Until(flight,()=>flight.OnMap(flyer)==flight.GreatWildMap,"遁空抵达十万大山");
        check(flight.ControlMountainGate(flight.MountainGates[0])=="","遁空者可以走门还界");
        Until(flight,()=>flight.OnMap(flyer)==0,"遗失遁术需求后仍能从界门回去");
        check(flight.Cell(flyer.Site)==flight.Cell(origin),"遁空者返程落在起飞格");

        var trip=Build(555);int start=trip.HumanMountainGates[0],landing=trip.MountainGates[0];
        QuietCrossing(trip);
        var group=Enumerable.Range(0,3).Select(i=>trip.SpawnAt(0,trip.Cell(start)+i)).ToArray();
        foreach(var p in group)trip.Halt(p,"约好入山");
        foreach(var p in group.Skip(1)){
            group[0].Links[p.Id]=new(){Like=95,Trust=90};
            p.Links[group[0].Id]=new(){Like=95,Trust=90};
            group[0].PreviouslyMet(p);
        }
        check(trip.Possess(group[0])&&trip.ControlOuting(OutingKind.Mountain,group[1..],landing:landing)=="","附身为炼气小队发出结伴邀约");
        var outing=group[0].Party!;
        // Three accepted letters isolate the real route from willingness rolls.
        outing.Members.AddRange(group.Skip(1).Select(p=>p.Id));outing.Asked.Clear();
        foreach(var p in group)p.Party=outing;
        outing.Stage=OutingStage.Gather;trip.TravelTogether(outing);
        check(trip.Passage(group[0]) is {Mode:Way.Gate}&&group.Skip(1).Any(p=>p.Target==start),
            "领队到门立即通过，不占人界门等候同行者");
        var reeled=Reload(trip);
        check(Storage.Hash(reeled)==Storage.Hash(trip),"三人跨界途中存读一致");
        trip.Advance(1);reeled.Advance(1);
        check(Storage.Hash(reeled)==Storage.Hash(trip)&&group[0].Site==landing&&group[0].Party==outing,
            "一个世界刻抵山，先到者在山界会合，续推一致");
        Until(trip,()=>group.All(p=>trip.OnMap(p)==trip.GreatWildMap&&p.Site==landing),"小队抵达同一山界门");
        check(trip.Crossings.Count(c=>c.Mode==Way.Gate&&c.From==start&&c.To==landing&&c.End==c.Start+1)==3,
            "三人各走同一对界门，独立到达");
        trip.NearbyHerbs(trip.GreatWildMap,trip.Cell(landing),24,trip.expeditionHerbs,readyOnly:true);
        var herb=trip.expeditionHerbs.First() with {Yield=1};
        outing.ShareNext=0;
        foreach(var p in group)p.Bag.Medicines?.Clear();
        trip.Harvest(group[0],herb);
        trip.WildGift(group[0],0,1);
        trip.WildGift(group[0],1,1);
        check(group[0].Bag.Doses(herb.Kind)==1&&group[1].Bag.Doses(Medicine.Bone)==1&&
            group[2].Bag.Doses(Medicine.Blood)==1&&outing.ShareNext==0,"采药、遗材和猎获共用轮次");
        var whileThere=Reload(trip);
        check(Storage.Hash(whileThere)==Storage.Hash(trip),"分配顺序和实物随档保存");
        // A close attack during a stop may move a member without changing
        // the leader's itinerary, splitting the party or skipping a turn.
        var keeper=whileThere.Get(group[1].Id)!;
        whileThere.PlanPath(keeper,Discipline.Spirit);whileThere.Promote(keeper,true);
        var party=keeper.Party!;
        int mountain=whileThere.GreatWildMap;
        var terrain=whileThere.Maps[mountain];
        int here=whileThere.ActualCell(keeper);
        int rival=Enumerable.Range(0,8).Select(i=>terrain.Step(here,i)).First(c=>terrain.OpenGround(c));
        var life=whileThere.MountainLife!;
        var attacker=new WildBeast{Mountain=true,Map=mountain,Kind=8,Size=100,Scout=new(){Team=-1},
            MountainHome=rival,Cell=rival,From=rival,Target=keeper.Id,Id=MountainIdStart+(++life.Serial),
            End=whileThere.Tick+Year,NextStep=whileThere.Tick+20};
        life.Beasts.Add(attacker);
        foreach(int memberId in party.Members)whileThere.WildBody(whileThere.Get(memberId)!).NextAttack=whileThere.Tick+12;
        whileThere.WildReaction(attacker);
        check(keeper.Moving&&keeper.Focus==party.Target&&keeper.Party==party&&
            terrain.DistanceSquared(whileThere.Cell(keeper.Target),rival)>1,
            "结伴灵修被近身时移步，保留队伍与共同行程");
        var midStep=Reload(whileThere);
        whileThere.Advance(40);midStep.Advance(40);
        check(Storage.Hash(midStep)==Storage.Hash(whileThere),"结伴队员战中移步存读与后续行程一致");
        // The party disbands in the mountains. Verify each return on the
        // actual arrival tick, without requiring early arrivals to camp there.
        var backAtGate=new HashSet<int>();
        var deadlines=new Dictionary<int,long>();
        Until(trip,()=>{
            if(outing.Stage==OutingStage.Walk&&group[0].Party==outing&&
                !deadlines.TryAdd(outing.Stop,outing.GraceLimit)&&outing.GraceLimit>deadlines[outing.Stop])
                throw new Exception("同一站因战斗或绕路反复延长了等待期限");
            foreach(var p in group)
                if(trip.OnMap(p)==0&&p.Site==start&&!trip.Mountains!.Visits.ContainsKey(p.Id)&&
                    trip.Crossings.Any(t=>t.Person==p.Id&&t.Mode==Way.Gate&&t.To==start))backAtGate.Add(p.Id);
            return backAtGate.Count==group.Length;
        },"历练结束后每名队员均经原界门返回人界",16*Year);
        Console.WriteLine($"三人小队在第 {trip.Tick} 刻前全部返程，途中步行站数 {deadlines.Count}");

        var ecology=Build(870);
        for(int mark=0;mark<1000;mark+=10){
            ecology.Advance(10);
            if(ecology.BeastsOn(ecology.GreatWildMap).Any(b=>b.Dead<0&&!ecology.MountainBeastGround(b,b.Cell)))
                throw new InvalidOperationException("较强妖兽进入最外缘");
        }
        check(true,"大山原生与额外山野妖兽巡游均遵守外缘战力");

        var natural=Build(553);
        natural.Apply(rules,new(natural.Config){["wildsVisit"]=100,["crossChance"]=100});
        int entry=natural.HumanMountainGates[0];
        var resident=natural.SpawnAt(0,natural.Cell(entry));
        natural.Halt(resident,"整备行囊");
        Until(natural,()=>natural.Crossings.Any(c=>c.Person==resident.Id&&c.Mode==Way.Gate&&
            natural.Area[c.To]==natural.GreatWildMap),"炼气修士随自主决策使用界门",6000);

        // Force one yield on the approach, independently of how often the
        // generator now provides a wide, completely unobstructed entrance.
        var detour=Build(555);
        QuietCrossing(detour);
        int originGate=detour.HumanMountainGates[0],gateCell=detour.Cell(originGate);
        var guide=detour.SpawnAt(0,gateCell);
        var partner=detour.SpawnAt(0,gateCell+(gateCell%80<40?10:-10));
        var partyRoad=new Outing{Kind=OutingKind.Mountain,Stage=OutingStage.Gather,Origin=originGate,
            Destination=detour.MountainGates[0],Leader=guide.Id,Members=[guide.Id,partner.Id]};
        detour.Outings.Add(partyRoad);guide.Party=partner.Party=partyRoad;
        detour.TravelTogether(partyRoad);detour.Advance(1);
        check(partner.Step is {} path&&partner.Target==originGate&&detour.YieldStreet(partner,path)&&path.YieldSteps>0,
            "先到者已过门，同行者在原路让行");
        var resumeRoad=Reload(detour);
        check(Storage.Hash(detour)==Storage.Hash(resumeRoad),"界门前让路时可存读");
        detour.Advance(2*Month);resumeRoad.Advance(2*Month);
        check(Storage.Hash(detour)==Storage.Hash(resumeRoad),"绕路读档后续推两个月与原世界一致");
        Until(detour,()=>partyRoad.Stop>=2&&partyRoad.Stage==OutingStage.Pause&&
            partyRoad.Members.Count==2&&partyRoad.Members.All(id=>detour.Mountains!.Visits[id].Origin==originGate&&
                detour.Get(id) is {Moving:false} p&&p.Site==partyRoad.Target&&p.Party==partyRoad),
            "绕路后仍经原门入山，两人在山中会合并同行至下一站");

        // Default settings, no possession or forced acceptance. Follow the
        // original outing object, not just two people who visit the same map.
        const int side=128;
        for(int seedId=418;seedId<=425;seedId++){
            var field=new World(seedId,0,rules,maps:[Region.Generate(seedId,0,side,side)],greatWild:true);
            var random=new Random(seedId);
            for(int i=0;i<100;i++)field.SpawnAt(0,field.Maps[0].FindLand(random.Next(side*side)));
            var departed=new HashSet<Outing>();
            bool passed=false;
            for(int t=0;t<Year*30&&!passed;t++){
                field.Advance(1);
                foreach(var o in field.Outings){
                    if(o.Kind!=OutingKind.Mountain)continue;
                    if(o.Stage!=OutingStage.Letters)departed.Add(o);
                    if(o.Stage==OutingStage.Gather){
                        foreach(int memberId in o.Members){
                            var walker=field.Get(memberId)!;
                            if(walker.Step is not {StreetTries:>0} step)continue;
                            if(step.StreetTries>2||walker.Target!=o.Origin)throw new Exception("入山绕路次数或目标异常");
                        }
                    }
                    if(o.Stop>=2&&o.Stage==OutingStage.Pause&&o.Members.Count>=2&&
                       o.Members.All(id=>field.Mountains!.Visits.TryGetValue(id,out var v)&&v.Origin==o.Origin&&
                           field.Get(id) is {Moving:false} p&&p.Site==o.Target&&p.Party==o))passed=true;
                }
            }
            Console.WriteLine($"种子 {seedId} · 赴约 {departed.Count} 队，抵山 {departed.Count(o=>o.Stop>0)} 队");
            if(!passed)continue;
            var replay=Reload(field);
            replay.Advance(Month*2);
            for(int i=0;i<Month*2;i++)field.Advance(1);
            check(Storage.Hash(field)==Storage.Hash(replay),$"种子 {seedId} · 自然结伴的修士经同一人界门出发，在山中会合并同行至下一站，读档后续推两个月一致");
            return;
        }
        check(false,"八个种子内未复现会合并继续进山的自然结伴行程");
    }
}
