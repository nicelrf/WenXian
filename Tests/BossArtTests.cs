namespace WenXian.Sim;
public sealed partial class World {
    static void BossArtChecks(Rules rules,Action<bool,string> check){
        World Read(World w)=>Storage.Decode(Storage.Encode(w),rules);
        static bool Same(double a,double b)=>Math.Abs(a-b)<1e-9;
        static WildBeast One(World w,int kind)=>w.Mountains!.Beasts.Single(x=>x.Kind==kind);
        static double Lost(World w)=>w.Mountains!.Fighters.GetValueOrDefault(w.PossessedId)?.Loss??0;
        World Trial(int kind,int move=0,bool pair=false){
            var w=new World(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["escape2"]=400},
                [Region.Generate(418,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray())],greatWild:true);
            var p=w.SpawnAt(0,32*64+32,new BirthPlan{Name="试招",Roots=1});
            if(w.EditVital(p,new(p.Name,p.Roots,2,Discipline.Spell,0,200,100,100,false))!=""||!w.Possess(p))throw new Exception("未能附身");
            var b=One(w,kind);int start=w.Mountains!.Dens[b.Den].Cell;
            foreach(var o in w.Mountains.Beasts)o.NextStep=2000;
            int end=start+4-(int)Math.Floor(Math.Sqrt(Math.Pow(WildReach(b),2)-16))*w.Maps[1].Width;
            if(pair){
                var q=w.SpawnAt(0,32*64+32,new BirthPlan{Name="同游",Roots=1});
                if(w.EditVital(q,new(q.Name,q.Roots,2,Discipline.Spell,0,200,100,100,false))!=""||
                   !w.Go(q,w.Locate(1,end+1),"结伴入山"))throw new Exception("不能结伴");
            }
            if(w.ControlMove(1,end)!="")throw new Exception("未能入山");
            w.Advance(p.Until-w.Tick);
            if(pair){
                var q=w.Get(2)!;
                if(q.Moving)w.Advance(q.Until-w.Tick);
                if(w.OnMap(q)!=1)throw new Exception("同伴未入山");
                w.Set(q,Work.Rest,50,"稍候");
            }
            p.Bag.Gear.Clear();p.Bag.Papers.Clear();
            b.Cell=b.From=start;b.NextStep=w.Tick+1;
            if(move>0)b.Cast=new(){Index=move-1,Origin=start,Focus=end};
            w.Advance(1);
            if(b.Strike<=w.Tick||b.Cast?.Index!=move||b.Aim!=end||w.Stats(p)!=w.stageStats[2,0]||(p.Bag.Gear.Any(g=>g.Equipped)||p.Bag.Papers.Count>0||p.EquippedSlots?.Any(x=>x!=null)==true))
                throw new Exception($"未形成裸装对战 {kind} {b.Aim-end} {b.Strike-w.Tick} {w.Stats(p)} {(p.Bag.Gear.Any(g=>g.Equipped)||p.Bag.Papers.Count>0||p.EquippedSlots?.Any(x=>x!=null)==true)}");
            return w;
        }
        var baseWorld=Trial(1);
        check(baseWorld.Mountains!.Beasts.Where(b=>b.Boss).All(b=>baseWorld.BeastForce(b)==baseWorld.Stats(baseWorld.People[0]).Damage&&
            baseWorld.BeastHealth(b)==4*baseWorld.stageStats[2,2].Health),
            $"小首领基础伤害 {baseWorld.BossPower:F5}，结丹后期气血 {baseWorld.stageStats[2,2].Health:F3}，小首领气血 {baseWorld.BossVitality:F2}");
        var mod=Read(baseWorld);
        mod.Apply(rules,new(mod.Config){["health0"]=120,["damage0"]=3,["step2"]=2,["duelForce"]=20,["wildsHarm"]=50,["wildsWarning"]=150});
        var altered=One(mod,1);
        mod.Advance(altered.Strike-mod.Tick);
        check(mod.BeastHealth(altered)==mod.stageStats[2,0].Health*16&&mod.BeastForce(altered)==mod.stageStats[2,0].Damage&&
            Same(Lost(mod),3*20*1.1*.5/120)&&mod.BossWind(BossArt(altered))==18,
            "自定义境界、妖伤、斗法倍率与蓄势同步，已发招不改倒计时");
        check(baseWorld.Mountains.Beasts.All(b=>b.Boss||b.Scout!=null)&&WildKinds.Count==13,
            "仅三种小首领和十种已确认的小怪");
        check(baseWorld.Mountains.Beasts.Where(b=>b.Scout!=null).Select(b=>b.Kind).Distinct().Count()==10&&
            baseWorld.Mountains.Beasts.Where(b=>b.Scout!=null).All(b=>baseWorld.BeastHealth(b)>0&&baseWorld.BeastForce(b)<baseWorld.BossPower*.04),
            "巡山十种单独按炼气筑基档位换算");
        foreach(int k in new[]{1,4,6}){
            var play=Trial(k);
            var resident=One(play,k);double total=0;
            for(int idx=0;idx<3;idx++){
                var w=Trial(k,idx);var b=One(w,k);var p=w.People[0];
                var art=BossArt(b);
                total+=art.Waves*art.Force;
                long delay=b.Strike-w.Tick;
                w.Advance(delay-2);
                var avoid=Read(w);var guard=avoid.People[0];
                if(avoid.WildEvade(guard)!="")throw new Exception("未能闪身");
                avoid.Advance(2);
                check(Same(Lost(avoid),0),art.Name+" · 闪身避开首段");
                for(int j=0;j<art.Waves;j++){
                    long left=b.Strike-w.Tick;
                    var twin=Read(w);
                    w.Advance(left);twin.Advance(left);
                    check(Storage.Hash(w)==Storage.Hash(twin)&&Same(Lost(w),.25*(j+1)*art.Force),
                        $"{art.Name} · 第 {j+1} 段存读同轨，累计伤害 {Lost(w)*100:F2}%");
                    if(j>0&&art.Waves>1){
                        avoid.Advance(left);
                        check(Same(Lost(avoid),.25*j*art.Force),art.Name+" · 一次闪身不能抵消后续段 "+(j+1));
                    }
                }
                if(art.Move==BeastMove.Fang)check(p.Spirit<w.Stats(p).Spirit,"夺灵吻 · 命中才扣灵力");
                if(art.Move==BeastMove.Bristle)check(p.Fatigue>=.119,"燎鬃扫 · 耗损体力");
                if(art.Move==BeastMove.Bell){
                    var z=BossZone(w.Maps[1],b,0);
                    check(!z.Contains(z.X+BossCore(b)+18,z.Y)&&z.Contains(z.X+z.Inner+1,z.Y)&&!z.Contains(z.X+z.Radius+1,z.Y),
                        "回山钟 · 贴壳和环外安全");
                }
                if(art.Move==BeastMove.Stone){
                    var m=w.Maps[1];var z=BossZone(m,b,0,0);var center=BossZone(m,b,0,1);
                    check(!z.Contains(center.X,center.Y)&&z.Contains(z.X,z.Y),"碎岩锥 · 分离三处落石");
                }
                if(art.Move==BeastMove.Carapace){
                    var armored=Trial(k,idx);var active=One(armored,k);
                    var exposed=Read(w);var plain=One(exposed,k);
                    check(armored.StrikeBeast(armored.People[0],active)==""&&exposed.StrikeBeast(exposed.Get(p.Id)!,plain)==""&&plain.Hp==1&&active.Hp==1,
                        "伏甲震 · 发招瞬间不扣血");
                    for(int i=0;i<16&&(plain.Hp==1||active.Hp==1);i++){armored.Advance(1);exposed.Advance(1);}
                    check(plain.Hp<1&&Same(1-plain.Hp,2*(1-active.Hp)),
                        "伏甲震 · 仅蓄势时减伤一半");
                }
                check(b.Strike==0&&b.Aim==-1&&b.NextAttack>w.Tick,art.Name+" · 完整收招");
            }
            check(Same(total,3),resident.Name+" · 三式伤害总和为三倍结丹前期裸装基础攻击");
            int last=-1;var order=new List<string>();
            for(int step=0;step<420&&play.Get(1)!=null;step++){
                if(resident.Strike>0&&resident.Cast!.Index!=last){
                    last=resident.Cast.Index;order.Add(BossArt(resident).Name);
                }
                play.Advance(1);
            }
            check(order.Take(4).SequenceEqual(BossArts(k).ToArray().Select(x=>x.Name).Append(BossArts(k)[0].Name))&&
                play.Get(1)==null&&play.Mountains!.Victims==1&&Storage.Hash(Read(play))==Storage.Hash(play),
                resident.Name+" · 正常轮转、击杀、载入 "+string.Join(" → ",order));
        }
        var moving=Trial(6,2);var pilot=moving.People[0];var snake=One(moving,6);int origin=snake.Aim;
        var destination=origin+6;
        if(moving.ControlMove(1,destination)!="")throw new Exception("未能走出毒瘴");
        long end=snake.Strike+16;
        moving.Advance(snake.Strike-moving.Tick-2);
        var dodged=Read(moving);
        if(dodged.WildEvade(dodged.People[0])!="")throw new Exception("移动闪身失败");
        moving.Advance(end-moving.Tick);dodged.Advance(end-dodged.Tick);
        check(snake.Cast!.Focus==origin&&moving.ActualCell(pilot)!=origin&&Same(Lost(moving),.1)&&Same(Lost(dodged),0),
            $"毒瘴三段锁定旧落点，普通步速损失 {Lost(moving):P1}，同时闪身损失 {Lost(dodged):P1}");
        foreach(int kind in new[]{1,6}){
            var flank=Trial(kind);var guard=One(flank,kind);int to=guard.Aim+5*flank.Maps[1].Width+2;
            if(flank.ControlMove(1,to)!="")throw new Exception("侧移失败");
            flank.Advance(guard.Strike-flank.Tick);
            check(Same(Lost(flank),0),guard.Name+" · 侧移实避直线技");
        }
        var pair=Trial(6,2,true);
        var lead=One(pair,6);var ally=pair.Get(2)!;
        if(lead.Target!=1||!pair.ReleasePossession()||!pair.Possess(ally))throw new Exception("未能附身同伴");
        pair.Advance(lead.Strike-pair.Tick-2);
        check(pair.WildThreat(ally)==lead&&lead.Target!=ally.Id,"同游者身处毒圈也能看到预警");
        var sidestep=Read(pair);
        if(sidestep.WildEvade(sidestep.Get(2)!)!="")throw new Exception("同游者不能闪避");
        pair.Advance(2);sidestep.Advance(2);
        check(Same(Lost(pair),.10)&&Same(Lost(sidestep),0),"同游者按自己的位置与闪身独立结算");
        foreach(int k in new[]{1,4,6}){
            var fight=Trial(k,k==4?2:0);
            var beast=One(fight,k);var hero=fight.Get(1)!;
            var art=BossArt(beast);
            long time=beast.Strike-fight.Tick;
            var before=fight.MotionAt(hero);
            var line=BossZone(fight.Maps[1],beast,0);
            var block=Read(fight);One(block,k).Cast!.Drive=0;
            block.Advance(time);
            check(line.Contains(before.X,before.Y)&&Same(Lost(block),0),art.Name+" · 落在预警内但冲程受阻不扣血");
            fight.Advance(time-1);
            double advance=DriveAt(beast,fight.Tick);
            fight.Advance(1);
            double thrust=DriveAt(beast,fight.Tick);
            check(advance>0&&thrust>advance&&Lost(fight)>0&&fight.Mountains!.Fighters[1].Struck==fight.Tick,
                $"{art.Name} · 连续推进到命中，末两步 {advance:F2} → {thrust:F2}");
            var mark=fight.Mountains!.Scars.Single(x=>x.Move==art.Move);
            fight.Advance(1);
            var saved=Read(fight);var previous=fight.MotionAt(hero);
            double travel=0;
            for(int j=0;j<4;j++){
                fight.Advance(1);saved.Advance(1);
                var next=fight.MotionAt(hero);
                if(!fight.GroundClear(1,previous.X,previous.Y,next.X,next.Y))throw new Exception("击退穿障碍");
                travel+=Math.Sqrt(Math.Pow(next.X-previous.X,2)+4*Math.Pow(next.Y-previous.Y,2));
                previous=next;
            }
            var after=fight.MotionAt(hero);
            double push=Math.Sqrt(Math.Pow(after.X-before.X,2)+4*Math.Pow(after.Y-before.Y,2));
            check(push>0&&push<=40&&travel>0&&Same(DriveAt(beast,fight.Tick),0)&&Storage.Hash(fight)==Storage.Hash(saved),
                $"{art.Name} · 击退 {push:F2}，连扫地形、收身与途中读档一致");
            check(beast.Cast!.Flanked&&beast.Cell!=beast.Cast.Origin,beast.Name+" · 出招后确实换位");
            beast.NextStep=fight.Tick+200;
            fight.Advance(64+mark.At-fight.Tick);
            bool visible=fight.Mountains.Scars.Contains(mark);
            fight.Advance(1);
            check(visible&&!fight.Mountains.Scars.Contains(mark),art.Name+" · 65 刻后清除落点地痕");
        }
        // Release a real visitor during the wind-up. The only variable here is
        // the saved wildlife RNG stream. No movement or evasion order is sent.
        int circled=0,cleared=0,evaded=0,countered=0;
        var late=Read(baseWorld);
        late.Advance(One(late,1).Strike-late.Tick-3);
        for(int seed=1;seed<=12;seed++){
            var npc=Read(baseWorld);
            if(!npc.ReleasePossession())throw new Exception("未解除附身");
            var foe=One(npc,1);
            var traveler=npc.Get(1)!;
            var startAt=npc.MotionAt(traveler);
            npc.Mountains!.Random=unchecked((uint)(seed*2654435761L));
            npc.WildReaction(foe);
            bool sidestepped=traveler.Moving;
            npc.Advance(foe.Strike-npc.Tick-1);
            var endAt=npc.MotionAt(traveler);
            if(sidestepped&&(Math.Abs(startAt.X-endAt.X)>1||Math.Abs(startAt.Y-endAt.Y)>1))circled++;
            if(!npc.UnderBossArt(foe,traveler))cleared++;
            if(foe.Hp<1)countered++;
            // A caster already outside the warning will not spend a dodge.
            // Release control with only three ticks left to test that reaction.
            var lastChance=Read(late);
            if(!lastChance.ReleasePossession())throw new Exception("未解除附身");
            lastChance.Mountains!.Random=unchecked((uint)(seed*2654435761L));
            lastChance.WildReaction(One(lastChance,1));
            if(lastChance.Mountains.Fighters[1].Evade>lastChance.Tick)evaded++;
        }
        check(circled==12&&cleared>0&&countered==12,$"入山法修 · 12 组主动移步 {circled}，走出预警 {cleared}，主动还击 {countered}");
        check(evaded>0&&evaded<12,$"首领落招前三刻仍在预警内，12 组主动闪身 {evaded}");
        var broken=Trial(6,2);One(broken,6).Cast!.Wave=9;
        bool refused=false;
        try{Read(broken);}catch(InvalidDataException){refused=true;}
        check(refused,"拒绝非法首领连击段数");
    }
}
