namespace WenXian.Sim;

public sealed partial class World {
    public static void TestWilds(Rules rules,Action<bool,string> check,string output){
        Region[] Lands(int count)=>Enumerable.Range(0,count).Select(i=>Region.Generate(418,i,64,64,pixels:Enumerable.Repeat((byte)(i==0?1:0),4096).ToArray())).ToArray();
        World Make(int n=1,int maps=1,int visitor=0,int pop=30)=>new(418,n,rules,
            new(rules.Default){["visitors"]=visitor,["population"]=pop,["visitorLine"]=pop,
                ["risk"]=0,["crossChance"]=100,["wildsVisit"]=100,["wildsRenew"]=1},Lands(maps),greatWild:true);
        void Ok(string reason){if(reason!="")throw new Exception(reason);}
        World Reload(World a)=>Storage.Decode(Storage.Encode(a),rules);
        void Continue(World a,int ticks,string label){
            var b=Reload(a);
            check(Storage.Hash(a)==Storage.Hash(b),"读回一致 · "+label);
            a.Advance(ticks);b.Advance(ticks);
            check(Storage.Hash(a)==Storage.Hash(b),"续推一致 · "+label);
        }
        Actor Pilot(World w,int rank=2){
            var p=w.People[0];check(w.Possess(p),"附身成功");
            Ok(w.ControlStop());w.ReleasePossession();Ok(w.EditVital(p,new(p.Name,p.Roots,rank,Discipline.Spell,0,200,100,100,false)));
            w.Possess(p);return p;
        }
        static bool Rejected(Action action){
            try{action();return false;}catch(InvalidOperationException){return true;}catch(InvalidDataException){return true;}
        }
        BossChecks(rules,check);
        BossArtChecks(rules,check);
        var zero=Make(0,5,5,20);var z=zero.Mountains!;
        check(zero.Maps.Length==6&&zero.GreatWildMap==5&&zero.Bearings.Distinct().Count()==6&&zero.Gates.Count==0,"五人界另加山界，六方互异，无传送门");
        check(z.Beasts.Count==48&&z.Beasts.Select(b=>b.Kind).Distinct().Count()==13&&
            z.Beasts.Count(b=>b.Boss)==3&&z.Beasts.All(b=>b.Kind is 1 or 4 or 6 or >=8 and <=17),"三首领和十种巡山妖怪");
        var former=Reload(zero);var oldCountry=former.Mountains!;
        int[] oldDens=[0,2,2,0,5,0, 2,3,1,3,2,5, 5,0,3,4,5,2, 3,6,7,3,2,5];
        for(int i=0;i<oldDens.Length;i++)oldCountry.Dens[i].Kind=oldDens[i];
        foreach(var old in oldCountry.Beasts.Where(b=>b.Scout is {Team:-1})){
            old.Scout=null;old.Kind=oldDens[old.Den];
        }
        var updated=Reload(former);var residents=updated.Mountains!;
        check(residents.Beasts.Count==39&&residents.Beasts.All(b=>WildKinds.ContainsKey(b.Kind))&&
            residents.Beasts.Select(b=>b.Id).SequenceEqual(z.Beasts.Where(b=>b.Boss||b.Scout is {Team:>=0}).Select(b=>b.Id))&&
            residents.Dens.Select(d=>d.Cell).SequenceEqual(z.Dens.Select(d=>d.Cell)),"上一版山图清除旧兽，保留首领、巡山队和据点");
        updated.Advance(Year);
        check(residents.Beasts.Count==48&&residents.Beasts.All(b=>WildKinds.ContainsKey(b.Kind)),"清除后仅补回现行妖兽");
        Continue(updated,Month,"已清理的山界");
        foreach(int removed in new[]{0,2,3,5,7}){
            var corrupt=Reload(zero);corrupt.Mountains!.Beasts[^1].Kind=removed;
            check(!WildKinds.ContainsKey(removed)&&Rejected(()=>Reload(corrupt)),"拒读废弃种类 "+removed);
        }
        zero.Advance(Year*4);
        check(zero.People.Count==0&&zero.Seq==0&&z.Departures==0&&z.Beasts.All(b=>zero.IsGreatWild(b.Map))&&z.Beasts.Any(b=>b.Cell!=z.Dens[b.Den].Cell),"从未投放修士，山中妖兽照常演化、留在山界");
        Continue(zero,Year,"无人世界和山中妖兽");
        check(Rejected(()=>zero.SpawnAt(5,z.Dens[0].Cell))&&Rejected(()=>zero.Spawn(zero.Locate(5,z.Dens[0].Cell))),"按格、按地点投放均拒绝");
        var low=Make(1,5,3,6);
        low.Apply(rules,new(low.Config){["wildsVisit"]=0,["crossChance"]=0,["court"]=0,["plunder"]=0});
        low.Advance(Year);
        check(low.Visitors==3&&low.People.Count==4&&low.People.All(p=>low.Area[p.Birthplace]==0),"四张空人界回退至可居人界，低人口正常补员");
        low.Advance(2*Year);
        check(low.Visitors==5+low.Past.Count&&low.People.Count==6&&low.People.All(p=>!low.IsGreatWild(low.Area[p.Birthplace])),
            $"满人口停止补员，他乡客均生在人界（迁入 {low.Visitors}，在世 {low.People.Count}，后代 {low.Natural}，身故 {low.Past.Count}）");
        int visitors=low.Visitors,dead=low.Past.Count;
        low.Die(low.People[^1],"验收");low.Advance(Year);
        check(low.Visitors-visitors==low.Past.Count-dead&&low.People.Count==6&&
            low.People.All(p=>!low.IsGreatWild(low.Area[p.Birthplace])),"死亡空位仅在人界补齐");
        var barren=Make(1,2,3);
        barren.Die(barren.People[0],"验收");barren.Reshape(0,new byte[4096]);barren.Advance(Year);
        check(barren.Visitors==0&&barren.People.Count==0,"无人界可落脚时不向大山回退");
        var no=Make(1,1,0);no.Advance(Year*3);check(no.Visitors==0,"迁入上限为零");
        var normal=new World(501,1,rules,new(rules.Default){["visitors"]=3},Lands(1));normal.Advance(Year);
        check(normal.GreatWildMap==-1&&normal.Visitors==3,"关闭山界时人界原补员规则");
        var w=Make(1,5,0);var t=w.Mountains!;int gate=t.Dens[0].Cell;
        // This case isolates flight range. The other four maps are all sea
        // and cannot provide stopovers, so the mountain must be due north.
        w.Bearings=[0,2,4,6,8,1];
        check(w.DirectRealmLeg(0,5)&&w.DirectRealmLeg(5,0),"入山与返程各有直达航向");
        var p=Pilot(w,1);
        check(w.ControlMove(5,gate)!=""&&w.Crossings.Count==0,"筑基不可跨界");
        w.ReleasePossession();Ok(w.EditVital(p,new(p.Name,p.Roots,2,Discipline.Spell,0,200,100,100,false)));w.Possess(p);
        w.Apply(rules,new(w.Config){["escape2"]=1});
        check(w.ControlMove(5,gate)!=""&&w.Crossings.Count==0,"遁术距离不足不可入山");
        w.Apply(rules,new(w.Config){["escape2"]=400});
        int home=p.Site;Ok(w.ControlMove(5,gate));
        Continue(w,1,"遁空中");
        w.Advance(p.Until-w.Tick);
        check(t.Visits[p.Id].Origin==home&&w.OnMap(p)==5&&w.Area[p.Home]==0&&w.Area[p.Birthplace]==0&&w.Visitors==0,"同一在世修士入山，保留出发地、出生地与人界住所");
        check(!w.CanBuild(p,p.Site)&&!w.BuildCave(p)&&!w.CanFound(p)&&!w.NeedsCourt(5)&&!w.FoundingRoom(5,gate)&&
            w.FamilyBlock(p,null,Work.Raise)==Inhibit.NoGround,"山中不可开宗、开府、筹资选址或育子");
        Ok(w.GatherWild(p));check(w.GatherWild(p)!=""&&t.Visits[p.Id].Collected==1,"采材实物一次入袋，巢穴独立冷却");
        string atDen=$"十万大山({gate%WildSide},{gate/WildSide})";
        check(w.Here(p)==atDen&&w.LifePlace(p.History[^1])==atDen&&p.History[^1].Text.Contains("在十万大山的兽巢旁拾得")&&
            p.History.Any(f=>f.Type==Deed.Cross&&f.Text.Contains("→ "+atDen)),"入山行程、修士位置和拾取生平仅用十万大山与坐标");
        Storage.Write(Path.Combine(output,"入山.wxs"),w);
        Continue(w,2,"山中采材后");
        for(int i=0;i<100&&w.WildThreat(p)?.Strike is null or 0;i++)w.Advance(1);
        var b=w.WildThreat(p)!;
        check(b!=null&&b.Strike>w.Tick,"妖兽锁定足下，先预警再结算");
        long strike=b!.Strike;
        Continue(w,1,"蓄势中");
        if(w.Tick<strike-2)w.Advance(strike-2-w.Tick);
        Ok(w.WildEvade(p));check(w.WildEvade(p)!="","连续闪避受限");
        w.Advance(strike-w.Tick);
        check(t.Fighters[p.Id].Loss==0,"闪避免去已预警一击");
        for(int i=0;i<10&&b.Dead<0;i++){
            double before=b.Hp;
            Ok(w.StrikeBeast(p,b));
            check(b.Hp==before&&t.Fighters[p.Id].Attack!=null,"蓄势不扣妖兽气血");
            if(i==0){
                var shot=t.Fighters[p.Id].Attack!.Shot;
                check(p.LastSpellForm==0&&shot.SpellForm==1,"起手预留第一式，尚未推进手诀");
                Continue(w,(int)(shot.Release-w.Tick),"猎妖蓄势至出手");
                var read=Reload(w);
                check(p.LastSpellForm==1&&read.Get(p.Id)!.LastSpellForm==1&&
                    read.Mountains!.Fighters[p.Id].SpellBearing is float yaw&&float.IsFinite(yaw),
                    "山中施法从第一式开始，读档保留招式和朝向");
            }
            if(b.Dead<0)w.Advance(t.Fighters[p.Id].NextAttack-w.Tick);
        }
        check(b.Dead>=0&&t.Slain==1&&t.Visits[p.Id].Collected>=3&&w.StrikeBeast(p,b)!="","斩妖掉落皮骨精血，不能重复领取");
        Continue(w,1,"斩妖实物");
        // Another beast is still in pursuit. Check both routes from this save.
        var walk=Reload(w);var early=walk.Get(p.Id)!;
        check(walk.CombatFlightBlocked(early)&&!walk.CanFly(early,home),"仍被近处妖兽追击，结丹初期不能直接遁回");
        Ok(walk.ControlWildReturn());
        check(walk.Passage(early)==null&&walk.MountainGates.Contains(early.Target),"战中起飞受限，先步行至山界门");
        long expected=early.Until;
        while(walk.Tick<expected&&walk.Passage(early)==null)walk.Advance(1);
        check(walk.Passage(early) is {Mode:Way.Gate} pass&&pass.Start==walk.Tick&&pass.Due==walk.Tick+1,
            "进入山界门范围即过门，下一刻还界");
        walk.Advance(early.Until-walk.Tick);
        check(early.Site==home&&walk.Mountains!.Returned==1&&walk.Crossings.Count==2,"界门携物还界只结算一次");
        p.Xp=w.Need(p)*2/StageCount(p.Rank);
        Ok(w.ControlWildReturn());
        check(w.Stage(p)==3&&w.Passage(p)?.Mode==Way.Flight,"同一处追击下，结丹后期可直接遁回");
        w.Advance(p.Until-w.Tick);
        check(w.OnMap(p)==0&&p.Site==home&&t.Visits.Count==0&&w.Crossings.Count==2&&t.Returned==1,"携物遁回原址，两程均入史");
        w.Advance(2*Month);
        check(t.Broods>=1&&t.Beasts.Count==48,"巢穴补生至上限");
        Continue(w,Year,"离山返回与补生");
        var doomed=Make();var q=Pilot(doomed);
        var guardPost=doomed.Mountains!.Dens.Single(o=>o.Kind==1);
        Ok(doomed.ControlMove(1,guardPost.Cell));doomed.Advance(Year);
        check(doomed.Get(q.Id)==null&&doomed.Mountains.Victims==1&&doomed.PossessedId==0&&doomed.Mountains.Visits.Count==0,"小首领可杀死附身者，清除控制与行程");
        Continue(doomed,Year,"山中阵亡");
        var ai=Make(0,3);
        int start=ai.Cell(ai.HumanMountainGates[0]);
        for(int i=0;i<8;i++){
            int k=ai.Maps[0].Adjacent(start,i);
            var actor=ai.SpawnAt(0,k>=0?k:start);
            Ok(ai.EditVital(actor,new(actor.Name,actor.Roots,2,Discipline.Spell,0,80,100,100,false)));
        }
        ai.Advance(3*Year);
        if(ai.Mountains!.Returned==0)foreach(var a in ai.People){
            var v=ai.Mountains.Visits.GetValueOrDefault(a.Id);
            Console.WriteLine($"#{a.Id} {a.Act} {a.Why} 脚下 {ai.ActualCell(a)} 站点 {a.Site} 目标 {a.Target} 到期 {a.Until} 入山 {v?.Arrived} 采 {v?.Collected} 斩 {v?.Slain} 组队 {a.Party?.Stage} 可选 {ai.FreeForWilds(a)}");
        }
        Console.WriteLine($"AI 已还界 {ai.Mountains!.Returned}，采巢 {ai.Mountains.Foraged}，斩妖 {ai.Mountains.Slain}，阵亡 {ai.Mountains.Victims}");
        check(ai.Mountains.Returned>0&&ai.Mountains.Foraged>0&&ai.Crossings.Any(c=>ai.IsGreatWild(ai.Area[c.To])),"修士自主入山、采材并返回");
        var intoWilds=ai.Crossings.Where(c=>ai.IsGreatWild(ai.Area[c.To])).ToArray();
        check(intoWilds.All(c=>c.Mode==Way.Gate&&ai.HumanMountainGates.Contains(c.From)&&ai.MountainGates.Contains(c.To)),
            $"连通陆地自主入山 {intoWilds.Length} 程，结丹修士均经界门通行");
        Continue(ai,2*Year,"自主历练");
        var ecology=Make(0,1,0,10);
        var e=ecology.Mountains!;
        for(int year=0;year<100;year++){
            ecology.Advance(Year);
            if(e.Beasts.Count>48||e.Beasts.Count(b=>b.Boss)>3||e.Beasts.Any(b=>!WildKinds.ContainsKey(b.Kind))||e.Beasts.Any(b=>!ecology.Maps[b.Map].Land(b.Cell)))
                throw new Exception("妖兽越界、超额或出现废案或重复首领");
        }
        check(ecology.Seq==0&&ecology.People.Count==0&&e.Aged>=30&&e.Broods>=30&&e.Departures==0&&e.Beasts.All(b=>ecology.IsGreatWild(b.Map)),
            $"百年无人演化，老死 {e.Aged}、补生 {e.Broods}、离山 {e.Departures}、现存 {e.Beasts.Count(b=>b.Dead<0)}");
        Continue(ecology,Year,"无人百年生态");
        var kin=Make(0,1);
        var wt=kin.Mountains!;
        kin.Apply(rules,new(kin.Config){["wildsLimit"]=60,["wildsRenew"]=1});
        kin.Advance(Year);
        check(wt.Beasts.Count==60,"上调兽群上限后依期繁育");
        kin.Apply(rules,new(kin.Config){["wildsLimit"]=16});
        kin.Advance(Year);
        check(wt.Beasts.Count==60,"下调上限不抹去现有妖兽");
        var visit=Make(1,2,3,4);var vip=Pilot(visit,3);
        Ok(visit.ControlMove(2,visit.Mountains!.Dens[0].Cell));
        visit.Advance(vip.Until-visit.Tick);
        Ok(visit.GatherWild(vip));
        var visit2=Reload(visit);
        Ok(visit2.ControlWildReturn());visit2.Advance(Year);
        check(visit2.People.Count==4&&visit2.Visitors==3&&visit2.People.All(a=>visit2.Area[a.Birthplace]==0),
            "入山读回带物还界后年度补员仍只投放普通人界");
        (World,Actor,WildBeast) Incursion(int rank){
            var a=Make(0);
            var actor=a.SpawnAt(0,32*64+32);
            if(rank>0)Ok(a.EditVital(actor,new(actor.Name,actor.Roots,rank,Discipline.Spell,0,150,100,100,false)));
            var m=a.Maps[a.GreatWildMap];
            int site=Enumerable.Range(0,m.Cells.Length).First(c=>c%m.Width>=10&&c%m.Width<m.Width-10&&
                c/m.Width>10&&c/m.Width<m.Height-10&&m.ClearPatch(c-5,c+5*m.Width+3)&&
                a.GroundClear(a.GreatWildMap,m.Point(c).X,m.Point(c).Y,m.Point(c-5).X,m.Point(c-5).Y));
            a.Mountains!.Visits.Add(actor.Id,new(){Origin=actor.Site});
            actor.Site=a.Locate(a.GreatWildMap,site);
            (actor.X,actor.Y)=m.Point(site);
            var visitor=a.Mountains.Beasts.First(b=>b.Scout is {Team:-1});
            visitor.Cell=visitor.From=site-1;visitor.NextStep=1;
            return (a,actor,visitor);
        }
        {
            var (hunt,hunter,prey)=Incursion(0);
            check(hunt.Possess(hunter),"附身试射");
            prey.Cell=prey.From=hunt.Cell(hunter.Site)-5;prey.NextStep=100;
            Ok(hunt.StrikeBeast(hunter,prey));
            var fighter=hunt.WildCombat[hunter.Id];var shot=fighter.Attack!.Shot;
            check(shot.Kind==CastKind.Bolt&&shot.End>shot.Release&&prey.Hp==1,"飞针起手不造成伤害");
            var stopped=Reload(hunt);stopped.Die(stopped.Get(hunter.Id)!,"蓄势中断");
            stopped.Advance(shot.End-hunt.Tick+1);
            check(stopped.LastShots==null&&stopped.BeastById(prey.Id)!.Hp==1,"未离手即阵亡的招式不造成伤害");
            Continue(hunt,(int)(shot.Release-hunt.Tick+1),"蓄势到离手");
            check(prey.Hp==1&&shot.Resolved==0&&shot.X!=shot.FromX,"飞行中不提前扣血");
            var miss=Reload(hunt);var escapedBeast=miss.BeastById(prey.Id)!;
            var corruptShot=Reload(hunt);
            corruptShot.WildCombat[hunter.Id].Attack!.Shot.End=corruptShot.Tick;
            check(Rejected(()=>Reload(corruptShot)),"拒读已到时却未结算的猎妖攻击");
            escapedBeast.Cell=escapedBeast.From=prey.Cell+5*WildSide;
            int left=(int)(shot.End-hunt.Tick);
            var after=Reload(hunt);after.Die(after.Get(hunter.Id)!,"试验离手后的飞针");
            check(after.LastShots?.Count==1&&!after.WildCombat.ContainsKey(hunter.Id),"施术者阵亡只保留已离手的攻击");
            Continue(after,left,"修士阵亡后飞针继续飞行");
            check(after.BeastById(prey.Id)!.Hp<1&&after.LastShots![0].Shot.Resolved>shot.Release,"已离手飞针仍能命中");
            miss.Advance(left);
            check(escapedBeast.Hp==1&&miss.WildCombat[hunter.Id].Contact?.Shot.Miss==true,"离开弹道后落空，不扣血");
            Continue(hunt,left,"飞行中到命中");
            check(prey.Hp<1&&shot.Resolved==prey.Hit&&shot.Resolved>shot.Release&&
                fighter.Contact?.Shot==shot&&Math.Abs(shot.Blow.Loss+prey.Hp-1)<1e-9,"伤害仅在碰撞当刻结算一次");
            double hp=prey.Hp;
            Continue(hunt,4,"命中后收势");
            check(prey.Hp==hp&&fighter.Contact==null,"收势结束不重复扣血");
        }
        {
            var (trial,body,visitor)=Incursion(0);
            trial.PlanPath(body,Discipline.Body);trial.Promote(body,true);
            body.Manuals=new(){Known=1<<(int)SecretArt.Giant};
            check(trial.SelectSecret(body,SecretArt.Giant)&&trial.StrikeBeast(body,visitor)==""&&visitor.Hp==1&&
                trial.Mountains!.Fighters[body.Id].Move==Stomp,"巨灵对妖兽抬脚时未提前造成伤害");
            var extra=trial.Mountains!.Beasts.First(b=>b.Scout is {Team:-1}&&b!=visitor);
            extra.Cell=extra.From=visitor.Cell+1;
            extra.NextStep=visitor.NextStep=9;
            var loaded=Reload(trial);
            var escaped=Reload(trial);
            var straggler=escaped.Mountains!.Beasts.First(b=>b.Id==visitor.Id);
            straggler.Cell=straggler.From+=3;
            escaped.Advance(2);
            check(straggler.Hp==1&&escaped.Mountains.Beasts.First(b=>b.Id==extra.Id).Hp<1,"巨灵锁定落脚点，妖兽躲开后仍伤及圈内另一只");
            trial.Advance(2);loaded.Advance(2);
            check(visitor.Hp<1&&extra.Hp<1&&Storage.Hash(trial)==Storage.Hash(loaded),"巨灵同一脚命中两只妖兽，变身中读档与连续推演一致");
        }
        check(Enumerable.Range(0,zero.HumanMaps).All(map=>!zero.BeastsOn(map).Any()),"全部人界均无离山妖兽");
        int naturalTrips=0,naturalDeaths=0,naturalKills=0,naturalGathers=0;
        // Some expeditions only bring back kills or herbs. Sample several
        // independent worlds before judging autonomous den foraging.
        int[] wildSeeds=[131,418,907,132,133,134,135,136];
        foreach(int seed in wildSeeds){
            // The cohort is prepared. Entry intent, ecology and harm retain the normal F3 values.
            var field=new World(seed,0,rules,new(rules.Default){["visitors"]=0},
                [Region.Generate(seed,0,96,96)],greatWild:true);
            var human=field.Maps[0];
            for(int i=0;i<18;i++){
                var hero=field.SpawnAt(0,human.FindLand(i*397));
                Ok(field.EditVital(hero,new(hero.Name,hero.Roots,2,i%2==0?Discipline.Body:Discipline.Spell,0,150,100,100,false)));
            }
            field.Advance(Year*15);
            var nat=field.Mountains!;
            naturalTrips+=nat.Returned;naturalDeaths+=nat.Victims;naturalKills+=nat.Slain;naturalGathers+=nat.Foraged;
            check(field.People.All(a=>field.Area[a.Birthplace]==0&&field.Area[a.Home]==0)&&field.Sects.Keys.All(i=>field.Area[i]==0)&&field.Caves.Keys.All(i=>field.Area[i]==0),
                $"种子 {seed} · 十五年无山中出生或定居，回界 {nat.Returned}，阵亡 {nat.Victims}");
            Continue(field,Month,"十五年默认入山参数 "+seed);
        }
        check(naturalTrips>0&&naturalGathers>0,$"{wildSeeds.Length} 局合计回界 {naturalTrips}，拾材 {naturalGathers}，斩妖 {naturalKills}，阵亡 {naturalDeaths}");
        var bad=Reload(w);bad.Mountains!.Beasts[0].Cell=-1;
        check(Rejected(()=>Reload(bad)),"拒读越界兽群");
    }
}
