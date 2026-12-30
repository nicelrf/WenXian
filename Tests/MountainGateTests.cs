using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    public static void CheckMountainGates(Rules rules,Action<bool,string> check){
        World Build(int seed,int maps=2,int size=80)=>new(seed,0,rules,new(rules.Default){
            ["risk"]=0,["visitors"]=0,["wildsVisit"]=0,["wildsRoam"]=0,["wildsLimit"]=24},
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
        }
        check(trip.Possess(group[0])&&trip.ControlOuting(OutingKind.Mountain,group[1..],landing:landing)=="","附身为炼气小队发出结伴邀约");
        var outing=group[0].Party!;
        // Three accepted letters isolate the real route from willingness rolls.
        outing.Members.AddRange(group.Skip(1).Select(p=>p.Id));outing.Asked.Clear();
        foreach(var p in group)p.Party=outing;
        outing.Stage=OutingStage.Gather;trip.TravelTogether(outing);
        Until(trip,()=>group.All(p=>trip.Passage(p) is {Mode:Way.Gate}),"三人在同一人界门会合再一起过门");
        var reeled=Reload(trip);
        check(Storage.Hash(reeled)==Storage.Hash(trip),"三人跨界途中存读一致");
        Until(trip,()=>group.All(p=>trip.OnMap(p)==trip.GreatWildMap&&p.Site==landing),"小队抵达同一山界门");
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
        Until(trip,()=>group.All(p=>trip.OnMap(p)==0&&p.Site==start),"历练结束后整队返原人界门",9000);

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

        // Default settings, no possession or forced acceptance. Follow the
        // original outing object, not just two people who visit the same map.
        const int side=128;
        for(int seedId=418;seedId<=425;seedId++){
            var field=new World(seedId,0,rules,maps:[Region.Generate(seedId,0,side,side)],greatWild:true);
            var random=new Random(seedId);
            for(int i=0;i<100;i++)field.SpawnAt(0,field.Maps[0].FindLand(random.Next(side*side)));
            var rerouted=new HashSet<Outing>();
            World? replay=null;
            bool resumed=false,passed=false;
            for(int t=0;t<Year*30&&!(passed&&resumed);t++){
                field.Advance(1);
                if(!resumed&&replay?.Tick==field.Tick){
                    check(Storage.Hash(field)==Storage.Hash(replay),"读档后续推两个月与原世界逐刻推进一致");
                    resumed=true;
                }
                foreach(var o in field.Outings){
                    if(o.Kind!=OutingKind.Mountain)continue;
                    if(o.Stage==OutingStage.Gather){
                        foreach(int memberId in o.Members){
                            var walker=field.Get(memberId)!;
                            if(walker.Step is not {StreetTries:>0} step)continue;
                            if(step.StreetTries>2||walker.Target!=o.Origin)throw new Exception("入山绕路次数或目标异常");
                            if(step.YieldSteps>0&&replay==null){
                                replay=Reload(field);
                                check(Storage.Hash(field)==Storage.Hash(replay),"界门前让路时可存读");
                                replay.Advance(Month*2);
                            }
                            if(step.YieldSteps==0&&step.Delayed==0&&walker.Moving)rerouted.Add(o);
                        }
                    }
                    if(rerouted.Contains(o)&&o.Stop>=2&&o.Stage==OutingStage.Pause&&o.Members.Count>=2&&
                       o.Members.All(id=>field.Mountains!.Visits.TryGetValue(id,out var v)&&v.Origin==o.Origin&&
                           field.Get(id) is {Moving:false} p&&p.Site==o.Target&&p.Party==o))passed=true;
                }
            }
            if(!resumed||!passed)continue;
            check(true,$"种子 {seedId} · 自然结伴的修士绕路后仍在原门会合，并进入山中同行至下一站");
            return;
        }
        check(false,"八个种子内未复现绕路会合并继续进山的自然结伴行程");
    }
}
