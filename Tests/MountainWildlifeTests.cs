namespace WenXian.Sim;

public sealed partial class World {
    public static void TestMountainWildlife(Rules rules,Action<bool,string> check){
        const int side=80;
        Region Land(int seed,int map,bool sea=false){
            var cells=new byte[side*side];
            if(!sea){
                Array.Fill<byte>(cells,1);
                for(int y=14;y<66;y++)
                for(int x=12;x<67;x++)
                    if(x is 14 or 15 or 36 or 37 or 54 or 55||y is 23 or 53&&x%5<3)cells[y*side+x]=3;
            }
            return Region.Generate(seed,map,side,side,pixels:cells);
        }
        World Make(int seed,int population=0,bool great=false)=>
            new(seed,population,rules,new(rules.Default){["visitors"]=0,["risk"]=0},
                [Land(seed,0),Land(seed,1),Land(seed,2,true)],greatWild:great);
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
            intervals.Add((int)(survey.MountainLife.Brood[0]-survey.Tick)/Month);
        }
        check(maps.SetEquals([0,1,3])&&survey.People.Count==0,
            "无人时各山地照常繁育，空海无妖兽，十万大山也有山野批次");
        check(species.Count==10&&broodSizes.Count>=3&&intervals.Count>=4,
            $"十种小怪、不同批量与间隔，已见 {string.Join("、",species.Order().Select(k=>WildKinds[k].Name))}");
        check(survey.MountainLife!.Beasts.All(b=>OnFoothill(survey.Maps[b.Map],peaksByMap[b.Map],b.MountainHome)),
            "群山中的兽群只从实际山峰附近落脚");
        check(survey.MountainLife.Beasts.Where(b=>!survey.IsGreatWild(b.Map)).All(b=>
            OnFoothill(survey.Maps[b.Map],peaksByMap[b.Map],b.Cell)&&OnFoothill(survey.Maps[b.Map],peaksByMap[b.Map],b.From)),
            "人界本地妖兽的巡逻起步与落脚都贴近山地");
        var copy=Load(survey);
        check(Storage.Hash(copy)==Storage.Hash(survey),"山兽、原生巡山队及补生时序同档读回");
        copy.Advance(Year);survey.Advance(Year);
        check(Storage.Hash(copy)==Storage.Hash(survey),"多个地图续推一致");

        var plain=Enumerable.Repeat((byte)1,side*side).ToArray();
        var summit=(byte[])plain.Clone();
        summit[40*side+20]=(byte)WenXian.Sim.Ground.Peak;
        var diagonal=Region.Generate(418,0,side,side,pixels:summit);
        check(diagonal.MountainChaseGround(40*side+36)&&!diagonal.MountainChaseGround(45*side+35),
            "追击距离从可落脚的山地边缘计算，斜向也不能越过八格");
        var coast=(byte[])plain.Clone();
        for(int y=0;y<side;y++)for(int x=0;x<side;x++){
            if(x%9==0)coast[y*side+x]=0;
            else if(x%9==5&&y%9<4)coast[y*side+x]=3;
            else if(y%11 is 1 or 2)coast[y*side+x]=2;
        }
        var shore=new World(577,0,rules,new(rules.Default){["visitors"]=0,["mountainBroodMonths"]=1},
            [Region.Generate(577,0,side,side,pixels:plain),Region.Generate(577,1,side,side,pixels:coast)]);
        shore.Advance(Month*6);
        var wildlife=shore.MountainLife!;
        check(wildlife.Beasts.Count>0&&wildlife.Beasts.All(b=>b.Map==1)&&
            wildlife.Beasts.All(b=>shore.Maps[b.Map].OpenGround(b.Cell)&&!shore.AtMineMouth(b.Map,b.Cell)&&
                HabitatWeight(b.Kind,BeastHabitat(shore.Maps[b.Map],b.MountainHome),false)>0),
            "无山平原与无山地图不补生，山脚苇岸按对应栖地补生");
        var departure=new World(418,0,rules,new(rules.Default){["visitors"]=0},
            [Region.Generate(418,0,side,side,pixels:plain),Region.Generate(418,1,side,side)],greatWild:true);
        departure.WildRoam();
        var emigrant=departure.Mountains!.Beasts.Single(b=>b.RoamUntil>0);
        check(emigrant.Map==1&&OnFoothill(departure.Maps[1],PeakCells(departure.Maps[1]),emigrant.Cell),
            "离山妖兽跳过无山人界，在现行生成山野的山脚落地");
        int landing=emigrant.Cell;
        var host=departure.Maps[1];var hostPeaks=PeakCells(host);
        var midVisit=Load(departure);
        var route=new HashSet<int>();
        bool stayedNear=true;
        while(departure.Tick<6*Month){
            if(emigrant.Map==1){
                route.Add(emigrant.Cell);
                stayedNear&=emigrant.MountainHome==landing&&host.DistanceSquared(landing,emigrant.Cell)<=49&&
                    OnFoothill(host,hostPeaks,emigrant.Cell)&&OnFoothill(host,hostPeaks,emigrant.From);
            }
            departure.Advance(1);midVisit.Advance(1);
        }
        check(stayedNear&&route.Count>1&&emigrant.Map==departure.GreatWildMap&&Storage.Hash(departure)==Storage.Hash(midVisit),
            "离山妖兽在落脚点周围巡逻半年，未游入平原，存读续推和归巢一致");
        var bank=shore.Maps[1];
        List<ProduceSpot> plots=[];
        shore.NearbyProduce(1,side*40+40,80,plots,readyOnly:true);
        var reed=plots.First(h=>h.Kind==ProduceKind.Reed);
        var clueBeast=new WildBeast{Mountain=true,Map=1,Cell=reed.Cell,Kind=10};
        string stateBefore=Storage.Hash(shore);
        check(shore.BeastClue(clueBeast).Contains($"({reed.Cell%side},{reed.Cell/side})")&&
            World.BeastYield(clueBeast).Contains("灵墨")&&Storage.Hash(shore)==stateBefore,
            "灯喉蟾线索指向真实苇丛，查看产地与猎获不推进随机数或开设地址");
        check(!HeldReeds(bank,reed.Cell,[reed],reed.Ripe+Month-1)&&HeldReeds(bank,reed.Cell,[reed],reed.Ripe+Month),
            "苇丛成熟满一月才引蟾");
        int CountToads(){
            int sum=0;
            for(int i=1;i<=256;i++){
                wildlife.Beasts.Clear();wildlife.Random=IdentityRoll(577,i,2441)|1u;
                if(!shore.SpawnAtHabitat(1,HabitatOrigin(bank,reed.Cell),-1))throw new Exception("水岸补生落点为空");
                if(wildlife.Beasts.Single().Kind==10)sum++;
            }
            return sum;
        }
        int retained=CountToads();
        foreach(var h in plots)if(h.Kind==ProduceKind.Reed)shore.ProduceRegrowth[ProduceKey(1,bank,h.Cell)]=shore.Tick+Month;
        check(!shore.BeastClue(clueBeast).Contains('('),"苇丛收割后线索不再指向未成熟产地");
        int cut=CountToads();
        check(retained>cut&&cut>0,$"同一水岸同一组补生随机数，留苇见蟾 {retained}/256，割苇后 {cut}/256");

        World? encounter=null;
        int successes=0,empty=0;
        for(int seed=418;seed<423;seed++){
            var trial=Make(seed);
            trial.Advance(100*Year-1);
            check(trial.MountainLife!.Beasts.All(b=>!b.Boss),"百年之前没有百年小首领 "+seed);
            trial.Advance(1);
            var chief=trial.MountainLife.Beasts.SingleOrDefault(b=>b.Boss);
            if(chief==null)empty++;
            else{successes++;encounter??=trial;}
        }
        check(successes>0&&empty>0,"百年节点有出现也有落空，无一世重复");
        var live=encounter!;
        var boss=live.MountainLife!.Beasts.Single(b=>b.Boss);
        check(live.Mountains==null&&live.Annals.Count(e=>e.Category=="百年小首领")==1&&boss.Map<2,
            "未开启十万大山仍会在一处人界山地现身并入编年");

        Actor Add(World w,int map,int cell,int realm){
            var a=w.SpawnAt(map,cell);
            w.PlaceAt(a,w.Locate(map,cell));
            string edit=w.EditVital(a,new(a.Name,a.Roots,realm,realm==0?Discipline.None:Discipline.Spell,0,200,100,100,false));
            if(edit!="")throw new Exception(edit);
            w.Set(a,Work.Rest,Year,"验收");
            return a;
        }
        var ridge=(byte[])plain.Clone();
        for(int y=20;y<60;y++)ridge[y*side+20]=3;
        const int ridgeHome=40*side+28,within=41*side+28,chaseEdge=41*side+36,beyond=41*side+37;
        foreach(bool native in new[]{false,true}){
            var border=new World(418,0,rules,new(rules.Default){["visitors"]=0},
                [Region.Generate(418,0,side,side,pixels:ridge)],greatWild:native);
            WildBeast guard;
            if(native){
                border.WildRoam();
                guard=border.Mountains!.Beasts.Single(b=>b.RoamUntil>0);
            }else{
                border.Advance(6*Month);
                guard=border.MountainLife!.Beasts.First(b=>b.Dead<0&&b.Kind==8);
            }
            guard.Cell=guard.From=guard.MountainHome=ridgeHome;
            guard.NextStep=border.Tick+1;
            var walker=Add(border,0,within+1,2);
            walker.Mind.Guided=true;
            string source=native?"离山妖兽":"当地妖兽";
            border.Advance(1);
            check(guard.Target==0&&guard.Strike==0,source+"巡逻时不会因修士从山外经过而离山");
            border.PlaceAt(walker,border.Locate(0,within));
            for(int i=0;i<25&&guard.Strike==0;i++)border.Advance(1);
            check(guard.Target==walker.Id&&guard.Strike>0,source+"在山脚边界内仍主动攻击");
            border.PlaceAt(walker,border.Locate(0,chaseEdge));
            var borderGround=border.Maps[0];var peaks=PeakCells(borderGround);
            int closeEnough=chaseEdge%side-(int)WildReach(guard);
            bool stayedInRange=true;
            for(int i=0;i<100&&guard.Cell%side<closeEnough;i++){
                border.Advance(1);
                stayedInRange&=borderGround.MountainChaseGround(guard.Cell)&&borderGround.MountainChaseGround(guard.From);
            }
            check(stayedInRange&&guard.Target==walker.Id&&guard.Cell%side>=closeEnough&&
                !OnFoothill(borderGround,peaks,guard.Cell)&&Storage.Hash(border)==Storage.Hash(Load(border)),
                source+"会追入山外八格内的平地，追击在存读后继续");
            border.PlaceAt(walker,border.Locate(0,beyond));
            border.Advance(1);
            check(guard.Target==0&&guard.Strike==0,source+"察觉目标退到山外第九格后立即收招");
            var returning=Load(border);
            int guardId=guard.Id;
            for(int i=0;i<60&&!OnFoothill(borderGround,peaks,guard.Cell);i++){
                border.Advance(1);returning.Advance(1);
            }
            check(OnFoothill(borderGround,peaks,guard.Cell)&&returning.BeastById(guardId)?.Cell==guard.Cell&&
                Storage.Hash(border)==Storage.Hash(returning),source+"沿路回山，返山途中存读续推一致");
            bool onRidge=true;
            for(int i=0;i<2*Month;i++){
                border.Advance(1);
                onRidge&=guard.Target==0&&OnFoothill(borderGround,peaks,guard.Cell)&&
                    (guard.Stepped<border.Tick||OnFoothill(borderGround,peaks,guard.From));
            }
            var resume=Load(border);
            check(onRidge&&Storage.Hash(border)==Storage.Hash(resume),source+"收队后只在山地巡逻，落脚随档保存");
            border.Reshape(0,plain);
            check(!border.BeastsOn(0).Any(),source+"在山地削平后离开原活动区");
        }
        var ambush=Make(418);
        ambush.Advance(6*Month);
        var field=ambush.Maps[0];
        var pack=ambush.MountainLife!.Beasts;
        var pair=(from b in pack where b.Map==0&&b.Dead<0&&b.Kind==8
                  from direction in Enumerable.Range(0,8) let c=field.Step(b.Cell,direction)
                  where ambush.MountainGround(0,c)&&field.ClearPatch(b.Cell,c)
                  select (Beast:b,Cell:c)).First();
        var stranger=Add(ambush,1,pair.Cell,0);
        var passer=Add(ambush,0,pair.Cell,0);
        for(int i=0;i<50&&pair.Beast.Strike==0;i++)ambush.Advance(1);
        check(ambush.PossessedId==0&&pair.Beast.Target==passer.Id&&pair.Beast.Target!=stranger.Id&&pair.Beast.Strike>0,
            "普通修士经过时妖兽主动盯上并起招，同坐标的异界修士不会被锁定");
        var midStrike=Load(ambush);
        for(int i=0;i<85&&(ambush.WildCombat.GetValueOrDefault(passer.Id)?.Loss??0)==0;i++){
            ambush.Advance(1);midStrike.Advance(1);
        }
        check(ambush.WildCombat.GetValueOrDefault(passer.Id)?.Loss>0&&Storage.Hash(ambush)==Storage.Hash(midStrike),
            "主动袭击确实造成伤势，蓄势时存读续推一致");
        var ground=live.Maps[boss.Map];
        int near=Enumerable.Range(0,ground.Cells.Length).First(c=>ground.OpenGround(c)&&
            ground.DistanceSquared(c,boss.Cell) is >=9 and <=16&&ground.ClearPatch(c,boss.Cell));
        var first=Add(live,boss.Map,near,2);
        var second=Add(live,boss.Map,near,2);
        var third=Add(live,boss.Map,near,2);
        var last=Add(live,boss.Map,near,1);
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
        foreach(var a in hunt.People.ToArray()){
            hunt.PlaceAt(a,hunt.Locate(0,48*side+40+a.Id%5));
            hunt.Halt(a,"验收");
            string edit=hunt.EditVital(a,new(a.Name,a.Roots,2,Discipline.Spell,0,130,100,100,false));
            if(edit!="")throw new Exception(edit);
            hunt.Set(a,Work.Rest,1,"验收");
        }
        hunt.Advance(8*Year);
        int hunters=hunt.People.Count(a=>a.History.Any(f=>f.Text.Contains("循山中兽迹")));
        int kills=hunt.People.Sum(a=>a.History.Count(f=>f.Text.StartsWith("猎杀")));
        check(hunters>0&&kills>0&&hunt.People.Any(a=>SupplyTotal(a)>0),$"正常决策出猎，{hunters} 人出猎，{kills} 条斩获记录，百工库存可见");
        check(Storage.Hash(Load(hunt))==Storage.Hash(hunt),"自主狩猎世界可存读");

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

        var altered=Make(562);
        altered.Apply(rules,new(altered.Config){
            ["mountainBroodMonths"]=1,["mountainBroodSize"]=1,["mountainStoneChance"]=0,["mountainChiefChance"]=0
        });
        altered.Advance(6*Month);
        check(altered.MountainLife!.Beasts.GroupBy(b=>(b.Map,b.Born)).All(g=>g.Count()==1)&&
            altered.MountainLife.Brood.All(next=>next==altered.Tick+Month),"刷新批量和间隔服从当前规则");
        altered.Reshape(1,plain);
        altered.Advance(6*Month);
        check(altered.BeastsOn(1).Count()==0&&Storage.Hash(Load(altered))==Storage.Hash(altered),
            "削平山地后原兽群退场，平原后续无补生，存读一致");
        var tracked=Make(472,3);
        var people=tracked.People;
        tracked.WildBody(people[0]);
        tracked.WildBody(people[1]);
        tracked.WildFighters!.Remove(people[0].Id);
        var restored=Load(tracked);
        tracked.WildBody(people[2]);
        restored.WildBody(restored.Get(people[2].Id)!);
        check(Storage.Hash(tracked)==Storage.Hash(restored),"旧交战记录回收后，新交战者的处理次序与读档续推一致");
        var crossing=Make(941,great:true);
        crossing.WildRoam();
        var visitor=crossing.Mountains!.Beasts.Single(b=>b.RoamUntil>0);
        visitor.RoamUntil=crossing.Tick+1;
        visitor.Scout!.Focus=visitor.Cell;visitor.Scout.Landed=true;visitor.Scout.Impact=crossing.Tick;
        crossing.Advance(1);
        check(visitor.Map==crossing.GreatWildMap&&visitor.Scout is {Focus:-1,Landed:false,Impact:-100}&&
            Storage.Hash(Load(crossing))==Storage.Hash(crossing),"离山妖兽归巢时清除人界落点与残留命中");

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
