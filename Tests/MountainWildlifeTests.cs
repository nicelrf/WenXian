namespace WenXian.Sim;

public sealed partial class World {
    public static void TestMountainWildlife(Rules rules,Action<bool,string> check){
        World Make(int seed,int population=0,bool great=false)=>
            new(seed,population,rules,new(rules.Default){["visitors"]=0,["risk"]=0},
                Enumerable.Range(0,3).Select(map=>Region.Generate(seed,map,128,128)).ToArray(),greatWild:great);
        World Load(World w)=>Storage.Decode(Storage.Encode(w),rules);
        long SupplyTotal(Actor p)=>Enumerable.Range(0,5).Sum(i=>Supply(p.Bag,i));
        int[] PeakCells(Region m)=>Enumerable.Range(0,m.Cells.Length).Where(c=>m.Cells[c]==(byte)WenXian.Sim.Ground.Peak).ToArray();
        bool OnFoothill(Region m,int[] peaks,int cell)=>peaks.Any(peak=>m.DistanceSquared(cell,peak)<=64);

        var survey=Make(418,great:true);
        var peaksByMap=survey.Maps.Select(PeakCells).ToArray();
        HashSet<int> broodSizes=[],intervals=[],species=[],maps=[];
        for(int i=0;i<60;i++){
            survey.Advance(Month);
            foreach(var b in survey.MountainLife!.Beasts){
                maps.Add(b.Map);species.Add(b.Kind);
            }
            foreach(var wave in survey.MountainLife.Beasts.Where(b=>b.Born==survey.Tick).GroupBy(b=>b.Map))
                broodSizes.Add(wave.Count());
            intervals.Add((int)(survey.MountainLife.Brood[survey.GreatWildMap]-survey.Tick)/Month);
        }
        check(maps.SetEquals([survey.GreatWildMap])&&survey.People.Count==0,
            "十万大山无人时照常繁育，三座人界无山野批次");
        check(species.Count==10&&broodSizes.Count>=3&&intervals.Count>=4,
            $"十种小怪、不同批量与间隔，已见 {string.Join("、",species.Order().Select(k=>WildKinds[k].Name))}");
        check(survey.MountainLife!.Beasts.All(b=>OnFoothill(survey.Maps[b.Map],peaksByMap[b.Map],b.MountainHome)),
            "群山中的兽群只从实际山峰附近落脚");
        check(survey.Mountains!.Beasts.All(b=>survey.IsGreatWild(b.Map))&&survey.Mountains.Departures==0,
            "原生妖兽全部留在十万大山");
        var copy=Load(survey);
        check(Storage.Hash(copy)==Storage.Hash(survey),"山兽、原生巡山队及补生时序同档读回");
        copy.Advance(Year);survey.Advance(Year);
        check(Storage.Hash(copy)==Storage.Hash(survey),"多个地图续推一致");

        var human=Make(577);
        human.Apply(rules,new(human.Config){["mountainBroodMonths"]=1,["mountainChiefChance"]=100});
        human.Advance(100*Year);
        check(human.MountainLife!.Serial==0&&human.MountainLife.Beasts.Count==0&&
              human.Annals.All(e=>e.Category!="百年小首领")&&Storage.Hash(human)==Storage.Hash(Load(human)),
              "只建人界时，按月补生和百分之百的百年小首领均无法生成");
        var live=Make(418,great:true);
        live.Apply(rules,new(live.Config){["mountainChiefChance"]=100});
        live.Advance(100*Year-1);
        check(!live.MountainLife!.Beasts.Any(b=>b.Boss),"百年之前没有百年小首领");
        live.Advance(1);
        var boss=live.MountainLife.Beasts.Single(b=>b.Boss);
        check(live.Annals.Count(e=>e.Category=="百年小首领")==1&&live.IsGreatWild(boss.Map)&&
            live.Mountains!.Beasts.Concat(live.MountainLife.Beasts).All(b=>live.IsGreatWild(b.Map))&&
            live.Mountains.Departures==0,"百年小首领入编年，百年间无人界补生或离山");
        check(!live.SpawnAtHabitat(0,0,-1)&&!live.MountainChiefSpawn(0,0,out _),
            "直接请求人界刷新小怪和百年小首领也会被拦截");

        Actor Add(World w,int map,int cell,int realm){
            var a=w.SpawnAt(0,w.IsGreatWild(map)?w.Maps[0].FindLand(0):cell);
            if(w.IsGreatWild(map)){
                w.Mountains!.Visits.Add(a.Id,new(){Origin=a.Site,Arrived=w.Tick});
                a.Site=w.Locate(map,cell);
                (a.X,a.Y)=w.Maps[map].Point(cell);
            }
            string edit=w.EditVital(a,new(a.Name,a.Roots,realm,realm==0?Discipline.None:Discipline.Spell,0,200,100,100,false));
            if(edit!="")throw new Exception(edit);
            w.Set(a,Work.Rest,Year,"验收");
            return a;
        }
        var ground=live.Maps[boss.Map];
        var clearShots=Enumerable.Range(0,ground.Cells.Length).Where(c=>ground.OpenGround(c)&&
            ground.DistanceSquared(c,boss.Cell) is >=9 and <=25&&ground.ClearPatch(c,boss.Cell)&&
            live.MountainGround(boss.Map,c)&&live.Sight(boss.Map,ground.Point(c).X,ground.Point(c).Y,
                ground.Point(boss.Cell).X,ground.Point(boss.Cell).Y)).Take(4).ToArray();
        check(clearShots.Length==4,"四名出战修士分别从视线畅通的落脚点出手");
        var first=Add(live,boss.Map,clearShots[0],2);
        var second=Add(live,boss.Map,clearShots[1],2);
        var third=Add(live,boss.Map,clearShots[2],2);
        var last=Add(live,boss.Map,clearShots[3],1);
        double Hit(double fraction)=>fraction*live.BeastHealth(boss)/live.C("duelForce");
        live.HurtBeast(first,boss,Hit(.38),false);
        live.HurtBeast(second,boss,Hit(.29),false);
        live.HurtBeast(third,boss,Hit(.24),false);
        // The first attacker remains the boss target. Keep their recovery
        // active until a weaker fourth hit lands, irrespective of boss kind.
        live.WildBody(first).NextAttack=live.Tick+Month;
        check(boss.Contribution?.Count==3&&live.StrikeBeast(last,boss)=="","实战出招可命中在野首领并累计伤害");
        check(!boss.Contribution!.ContainsKey(last.Id),"未命中前不记战功");
        for(int i=0;i<16&&boss.Dead<0&&!boss.Contribution!.ContainsKey(last.Id);i++)live.Advance(1);
        check(boss.Dead<0&&boss.Contribution!.ContainsKey(last.Id),"命中后第四人也记入战功账");
        var state=Load(live);
        check(Storage.Hash(state)==Storage.Hash(live),"首领交战、气血与四条贡献读回一致");
        live.Die(first,"验收阵亡");
        state.Die(state.Get(first.Id)!,"验收阵亡");
        long secondBefore=SupplyTotal(second),thirdBefore=SupplyTotal(third),lastBefore=SupplyTotal(last);
        int coinsSecond=second.Stones,coinsThird=third.Stones,coinsLast=last.Stones;
        var savedBoss=state.BeastById(boss.Id)!;
        live.HurtBeast(last,boss,Hit(20),false);
        state.HurtBeast(state.Get(last.Id)!,savedBoss,Hit(20),false);
        live.HurtBeast(last,boss,Hit(20),false);
        check(boss.Dead==live.Tick&&boss.Contribution==null&&Storage.Hash(state)==Storage.Hash(live),
            "末击溢出按实际气血封顶，首领奖励只结算一次");
        var estate=live.Estates[live.Past[first.Id].Site].Single(e=>e.Owner==first.Id);
        int chiefMain=boss.Kind==6?2:NativeSpecialty(boss.Kind);
        check(Supply(estate.Bag,chiefMain)>10&&second.Stones-coinsSecond>third.Stones-coinsThird&&third.Stones>coinsThird&&
            SupplyTotal(second)>secondBefore&&SupplyTotal(third)>thirdBefore&&SupplyTotal(last)==lastBefore&&last.Stones==coinsLast,
            "前三按六成五、两成五、一成分配，阵亡者有遗物份额，第四名末击无分成");
        check(live.Annals.Count(a=>a.Category=="小首领奖励")==1&&Storage.Hash(Load(live))==Storage.Hash(live),
            "结算入编年，遗物、材料及灵石可以存读");

        var hunt=Make(611,24);
        hunt.Advance(8*Year);
        check(!hunt.People.Any(a=>a.MountainQuarry!=0)&&hunt.MountainLife!.Serial==0&&
            Storage.Hash(Load(hunt))==Storage.Hash(hunt),"有人居住的人界不产生猎物或本地围猎");
        var drops=Make(821,1);
        var owner=drops.People[0];int stones=0,material=0;
        for(int i=0;i<5;i++)Supply(owner.Bag,i)=0;
        long audited=0;
        drops.ProduceAudit=(index,delta,source)=>{if(source=="山野猎获")audited+=delta;};
        for(int i=0;i<500;i++){
            var mob=new WildBeast{Mountain=true,Kind=8+i%10,Grade=1};
            int purse=owner.Stones;long stock=SupplyTotal(owner);
            drops.MinorSpoils(owner,mob);
            if(owner.Stones>purse)stones++;
            if(SupplyTotal(owner)>stock)material++;
        }
        check(material==500&&stones is >50 and <135&&Enumerable.Range(0,4).All(i=>Supply(owner.Bag,i)>0)&&
            audited==SupplyTotal(owner),$"500 次结算均有百工材料，另得灵石 {stones} 次，实发与审计一致");
        for(int n=0;n<250&&owner.Bag.Brushes==0;n++)drops.MinorSpoils(owner,new(){Mountain=true,Kind=13,Grade=1});
        check(owner.Bag.Brushes>0&&Enumerable.Range(0,10).All(i=>(beastSupplies[i].Secondary==4)==(i==5)),
            "仅提灯傀偶留旧符笔");
        foreach(var k in new[]{1,4,6}){
            int main=NativeSpecialty(k);
            long stock=SupplyTotal(owner),before=Supply(owner.Bag,main);
            drops.MinorSpoils(owner,new(){Kind=k,Grade=3});
            check(Supply(owner.Bag,main)>before&&SupplyTotal(owner)-stock==Supply(owner.Bag,main)-before,
                "山界原生"+WildKinds[k].Name+"另出"+SupplyNames[main]);
            int[] chiefAwards=new int[5];
            drops.ProduceAudit=(index,delta,source)=>{if(source=="百年首领")chiefAwards[index]+=delta;};
            drops.ChiefSpoils(new(){Map=0,Cell=drops.Cell(owner.Site),Mountain=true,Kind=k,Contribution=new(){{owner.Id,1}}},owner.Name);
            int high=k==6?2:main,low=k switch{1=>0,4=>1,_=>3};
            check(chiefAwards.Sum() is >=63 and <=103&&chiefAwards[high]>chiefAwards[low]&&chiefAwards[low]>0&&
                chiefAwards.Count(q=>q>0)==2,"百年"+WildKinds[k].Name+"按原总量分配"+SupplyNames[high]+"与"+SupplyNames[low]);
        }
        drops.ProduceAudit=null;
        drops.Halt(owner,"验收");
        owner.Stones=0;
        owner.Shop.Known|=1UL<<(int)Design.Fire;
        long paper=owner.Bag.Sheets,ink=owner.Bag.Ink,brush=owner.Bag.Brushes;
        drops.Commission(owner,Design.Fire);
        drops.WorkAtBench(owner);
        check(owner.Bag.Sheets==paper-BatchCost(Design.Fire)&&owner.Bag.Ink==ink-1&&
            owner.Bag.Brushes==brush&&owner.Stones==0,
            "小怪所得符纸、灵墨和符笔可直接开工制符，无需买料");

        var altered=Make(562,great:true);
        altered.Apply(rules,new(altered.Config){
            ["mountainBroodMonths"]=1,["mountainBroodSize"]=1,["mountainStoneChance"]=0,["mountainChiefChance"]=0
        });
        altered.Advance(6*Month);
        check(altered.MountainLife!.Beasts.Count>0&&altered.MountainLife.Beasts.GroupBy(b=>(b.Map,b.Born)).All(g=>g.Count()==1)&&
            altered.MountainLife.Brood[altered.GreatWildMap]==altered.Tick+Month&&
            altered.MountainLife.Brood.Take(altered.HumanMaps).All(next=>next==0),"刷新批量和间隔服从当前规则");
        altered.Reshape(1,Region.Generate(125,1,128,128,mountains:35).Cells);
        altered.Advance(6*Month);
        check(altered.BeastsOn(1).Count()==0&&Storage.Hash(Load(altered))==Storage.Hash(altered),
            "重绘人界为群山后仍无妖兽，存读一致");
        var tracked=Make(472,3);
        var people=tracked.People;
        tracked.WildBody(people[0]);
        tracked.WildBody(people[1]);
        tracked.WildFighters!.Remove(people[0].Id);
        var restored=Load(tracked);
        tracked.WildBody(people[2]);
        restored.WildBody(restored.Get(people[2].Id)!);
        check(Storage.Hash(tracked)==Storage.Hash(restored),"旧交战记录回收后，新交战者的处理次序与读档续推一致");
        var gateWorld=Make(418,great:true);
        int gateHome=gateWorld.HumanMountainGates[0],gateCell=gateWorld.Cell(gateHome);
        var novice=gateWorld.SpawnAt(0,gateCell);
        var hunter=Add(gateWorld,0,gateCell,1);
        var master=Add(gateWorld,0,gateCell,2);
        var mixed=new Outing{Leader=hunter.Id,Members=[hunter.Id,novice.Id]};
        int entrance=gateWorld.HuntingGate(hunter,gateWorld.MountainGates[0]);
        int from=gateWorld.Cell(entrance);
        int Ground(double strength,bool blood=true,int reach=0)=>gateWorld.WildHuntingGround(from,strength,reach,blood,null,out _);
        check(Ground(gateWorld.WildStrength(novice))<0&&Ground(gateWorld.OutingStrength(mixed))<0,
            "炼气初学者独行或跟随高阶同伴均不贸然闯巢");
        int target=Ground(gateWorld.WildStrength(hunter));
        var country=gateWorld.Mountains!;
        check(country.Dens.Any(d=>d.Cell==target&&d.Kind is 8 or 9)&&gateWorld.Maps[gateWorld.GreatWildMap].Connected(from,target),
            "能胜任的筑基修士择门赴可达的低险兽巢");
        check(country.Dens.Any(d=>d.Cell==Ground(gateWorld.WildStrength(master))&&d.Depth>=2)&&
            country.Dens.Any(d=>d.Cell==Ground(gateWorld.WildStrength(master),false)&&d.Depth<2),
            "有余力者缺精血时优先循深巢，不缺时就近历练");
        var landmark=country.Dens.Single(d=>d.Cell==target);
        landmark.Fresh=Month;
        check(Ground(gateWorld.WildStrength(hunter))==target&&Ground(gateWorld.WildStrength(hunter),true,64)!=target,
            "远处只知兽巢地标，接近后才能察觉已被取走");
        int returned=0,bloodRuns=0;
        List<string> outcomes=[];
        for(int seed=418;seed<=422;seed++){
            var tour=Make(seed,great:true);
            var guest=Add(tour,0,tour.Cell(tour.HumanMountainGates[0]),1);
            int gate=tour.HuntingGate(guest,tour.MountainGates[0]);
            if(!tour.Go(guest,gate,"赴十万大山历练"))throw new Exception("无法从人界门启程");
            for(int i=0;i<Year*3&&tour.Get(guest.Id)!=null&&tour.Mountains!.Returned==0;i++)tour.Advance(1);
            string result=tour.Past.TryGetValue(guest.Id,out var died)?"身故于"+tour.Place(died.Site)+"，当时"+guest.Why:guest.Why;
            outcomes.Add($"{seed} {tour.Mountains!.Returned}次返回、{tour.Mountains.Slain}只原生猎获：{result}");
            if(tour.Mountains!.Returned==0)continue;
            returned++;
            if(guest.Bag.Doses(Medicine.Blood)>0&&tour.Mountains.Slain>0)bloodRuns++;
        }
        check(bloodRuns>0&&returned>=3,$"五次筑基入山自行择路和交战，{returned} 次返乡，{bloodRuns} 次猎得精血还界。{string.Join("；",outcomes)}");
    }
}
