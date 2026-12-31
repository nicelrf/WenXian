namespace WenXian.Sim;

public sealed partial class World {
    internal static void TestRangedSpacing(Rules rules,Action<bool,string> check){
        World Reload(World w)=>Storage.Decode(Storage.Encode(w),rules);
        World Pair(Discipline path,Discipline foe=Discipline.Body,int gap=44,bool manual=false,int will=0){
            var w=new World(3871,0,rules,new(rules.Default){
                ["evadeWill"]=will,["visitors"]=0,["duelForce"]=1,["raidKill"]=0,["risk"]=0,["concede"]=0
            },[Region.Generate(3871,0,129,129,pixels:Enumerable.Repeat((byte)Ground.Grass,129*129).ToArray())]);
            var a=w.SpawnOnLand();var b=w.SpawnOnLand();
            w.PlanPath(a,path);w.Promote(a,true);
            w.PlanPath(b,foe);w.Promote(b,true);
            a.Until=b.Until=Year;
            a.X=a.ToX=a.FromX=0;b.X=b.ToX=b.FromX=gap;
            a.Y=a.ToY=a.FromY=b.Y=b.ToY=b.FromY=0;
            if(manual&&!w.Possess(a))throw new Exception(w.PossessionNote);
            if(w.Challenge(a,b,DuelMotive.Spar)==null)throw new Exception("无法开场");
            var f=a.Encounter!.Live!;
            f.A.Ready=1;f.B.Ready=40;
            return w;
        }
        (World World,Actor Hunter,WildBeast Beast) Hunt(Discipline path,int gap=1){
            const int home=12*WildSide+34;
            var w=new World(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0},greatWild:true);
            var a=w.SpawnOnLand();
            // A mountain visit changes the battle location, while home stays in the human realm.
            int origin=a.Home;
            w.Mountains!.Visits.Add(a.Id,new(){Origin=a.Site,Arrived=w.Tick});
            w.PlaceAt(a,w.Locate(w.GreatWildMap,home+gap));a.Home=origin;
            if(path!=Discipline.None){w.PlanPath(a,path);w.Promote(a,true);}
            w.Set(a,Work.Rest,Year,"试招");
            var life=w.MountainLife!;
            var b=new WildBeast{Mountain=true,Id=MountainIdStart+(++life.Serial),Kind=17,Grade=1,Size=100,
                Map=w.GreatWildMap,MountainHome=home,Cell=home,From=home,Scout=new(){Team=-1},End=Year,NextStep=20,Title="山野"};
            life.Beasts.Add(b);
            return (w,a,b);
        }

        foreach(var path in new[]{Discipline.Spell,Discipline.Spirit}){
            // The keeper's own cast count stays at zero. Count actual wolf contact instead.
            bool Answered(Duel d)=>path==Discipline.Spirit
                ? d.Live!.A.Casts==0&&d.Rounds.Any(r=>r.Attack.Move==WolfBite)
                : d.Live!.A.Casts>0;
            var w=Pair(path);var chased=w.ActiveDuels.Single();var f=chased.Live!;
            w.Advance(1);
            Console.WriteLine($"{path} vs body tick 1: x={f.A.X:F1}, gap={FightGap(f.A,f.B):F1}, casting={f.A.Cast!=null}");
            check(f.A.X<0&&f.B.X<44&&Math.Abs(FightGap(f.A,f.B)-44)<1e-6&&w.Get(1)!.Fatigue>0&&f.A.Cast==null&&!f.A.Withdrawing,
                path+" 贴身时先退步并消耗体力，不受自主闪身开关影响");
            var copy=Reload(w);
            w.Advance(10);copy.Advance(10);
            check(Answered(chased),path==Discipline.Spirit?"持续追击下灵狼已扑咬，灵修本人没有直击":"法修面对持续追击仍能还手");
            check(Storage.Hash(w)==Storage.Hash(copy),path+" 拉距中存档续推一致");

            var run=Pair(path,gap:56);var running=run.ActiveDuels.Single().Live!;
            running.A.Ready=20;
            double lastCost=0,firstStep=0;
            for(int t=1;t<=7;t++){
                run.Advance(1);
                double distance=LengthOf(running.A.X-running.A.PrevX,running.A.Y-running.A.PrevY);
                if(t==1)firstStep=distance;
                if(!running.A.SpacingStep||Math.Abs(firstStep-distance)>1e-6||run.Get(1)!.Fatigue<=lastCost)
                    throw new Exception($"{path} 拉距第 {t} 刻未持续奔跑");
                var fighter=run.Get(2)!;
                double cost=run.CostPerCell(fighter,Gait.Run)*CellsApart(firstStep,0);
                if(!running.B.SpacingStep||Math.Abs(running.B.PrevX-running.B.X-firstStep)>1e-6||
                   Math.Abs(fighter.Fatigue-cost*t)>1e-8)
                    throw new Exception($"{path} 第 {t} 刻体修追击速度或体力消耗不符");
                lastCost=run.Get(1)!.Fatigue;
            }
            var reloaded=Reload(run).ActiveDuels.Single().Live!;
            check(firstStep>4.5&&Math.Abs(FightGap(running.A,running.B)-56)<1e-6&&reloaded.A.SpacingStep&&reloaded.B.SpacingStep,
                $"{path} 与体修连续七刻等速追退，每刻均跑 {firstStep:F1} 步，按路程耗体力，读档保留双方跑姿");
            var spentBody=Pair(path,gap:56);spentBody.Get(2)!.Fatigue=1;
            var slowChase=spentBody.ActiveDuels.Single().Live!;
            slowChase.A.Ready=20;spentBody.Advance(7);
            check(slowChase.B.SpacingStep&&slowChase.B.X<56&&spentBody.Get(2)!.Fatigue==1&&FightGap(slowChase.A,slowChase.B)>60,
                path+" 面对力竭的体修仍能跑开，追击者减速");
            var tired=Pair(path,gap:75);tired.Get(1)!.Fatigue=1;tired.Advance(1);
            var slow=tired.ActiveDuels.Single().Live!.A;
            check(slow.SpacingStep&&-slow.X<firstStep&&slow.X<0&&tired.Get(1)!.Fatigue==1,
                path+" 体力耗尽后按原规则减速");
            var withdrawal=Pair(path,gap:75);var leaving=withdrawal.ActiveDuels.Single().Live!.A;
            leaving.Withdrawing=true;withdrawal.Advance(1);
            check(leaving.SpacingStep&&Math.Abs(-leaving.X-firstStep)<1e-6&&withdrawal.Get(1)!.Fatigue>0,
                path+" 面对体修退出战圈时也保持跑步");

            var far=Pair(path,gap:112);far.Advance(1);
            var ready=far.ActiveDuels.Single().Live!.A;
            check(ready.Steps==0&&(path==Discipline.Spirit
                ? ready.Cast==null&&ready.Pack is {Deployed:false,Called:1}
                : ready.Cast!=null),path+" 已在合适射程内立即起手");
            var clash=Pair(path,gap:35,will:100);var fight=clash.ActiveDuels.Single();var live=fight.Live!;
            live.B.Ready=1;
            double widest=0;
            for(int i=0;i<20&&clash.ActiveDuels.Count>0;i++){
                clash.Advance(1);
                widest=Math.Max(widest,FightGap(live.A,live.B));
            }
            check(Answered(fight)&&live.B.Casts>0&&widest>45,
                $"{path} 实际迎战体修，35 步起手，前 20 刻最大间距 {widest:F1}，灵狼扑咬 {fight.Rounds.Count(r=>r.Attack.Move==WolfBite)} 次，双方直接出招 {live.A.Casts}/{live.B.Casts}");
            var (hunt,hunter,b)=Hunt(path,10);
            var map=hunt.Maps[b.Map];
            check(hunt.BeginMountainHunt(hunter,b,hunt.ActualCell(hunter))&&hunter.Moving&&
                map.DistanceSquared(hunt.Cell(hunter.Target),b.Cell) is >=16 and <=36,path+" 主动围猎从远处进入射程，不走到怪物脚下");
            var foot=hunt.MotionAt(hunter);
            b.Cell=b.From=hunt.Cell(hunter.Target);b.Target=hunter.Id;
            hunt.WildReaction(b);
            var stopped=hunt.MotionAt(hunter);
            check((!hunter.Moving||hunt.Cell(hunter.Target)!=b.Cell)&&stopped.X==foot.X&&stopped.Y==foot.Y&&
                hunt.WildCombat[hunter.Id].AttackAt==hunt.Tick,path+" 猎物迎面逼近时放弃旧落点，在当前脚下还击");

            var (wild,p,beast)=Hunt(path);
            beast.Target=p.Id;wild.WildBody(p).NextAttack=6;
            wild.Advance(1);
            int target=p.Moving?wild.Cell(p.Target):-1;
            check(target>=0&&wild.Maps[beast.Map].DistanceSquared(target,beast.Cell) is >=9 and <=36&&
                wild.Maps[beast.Map].Land(target)&&wild.Footwork(p).Style==Gait.Run,path+" 收招期间受妖兽贴身会向外跑");
            var (injured,wounded,attacker)=Hunt(path);
            attacker.Target=wounded.Id;injured.WildBody(wounded).Loss=.4;
            injured.Advance(1);
            check(wounded.Moving&&injured.Footwork(wounded).Style==Gait.Run,path+" 负伤离开山野妖兽时也用跑步");
            var saved=Reload(wild);
            wild.Advance(12);saved.Advance(12);
            check(wild.WildCombat[p.Id].AttackAt>=6&&wild.Maps[beast.Map].DistanceSquared(wild.ActualCell(p),beast.Cell)>1&&
                Storage.Hash(wild)==Storage.Hash(saved),
                path+" 对怪还击并保持读档续推一致");
        }
        var (forest,novice,foe)=Hunt(Discipline.None);
        foe.Target=novice.Id;forest.WildBody(novice).NextAttack=6;
        forest.Advance(1);
        check(novice.Moving&&forest.Footwork(novice).Style==Gait.Run&&
            forest.Maps[foe.Map].DistanceSquared(forest.Cell(novice.Target),foe.Cell)>1,
            "未定流派的炼气修士在山野收招时会跑开");
        var (controlled,playerHunter,close)=Hunt(Discipline.None);
        check(controlled.Possess(playerHunter)&&!controlled.SpaceFromBeast(playerHunter,close)&&!playerHunter.Moving,
            "附身炼气修士不会被强制拉距");
        var (farWorld,farHunter,distant)=Hunt(Discipline.None,5);
        check(!farWorld.SpaceFromBeast(farHunter,distant)&&!farHunter.Moving,"射程充足时不再后退");
        var (spent,exhausted,pursuer)=Hunt(Discipline.None);
        exhausted.Fatigue=1;
        check(spent.SpaceFromBeast(exhausted,pursuer)&&spent.Footwork(exhausted).Style==Gait.Stroll,
            "耗尽体力的炼气修士拉距时不能继续疾跑");
        // Synthetic change of focus with all three hunters still alive.
        // This is separate from the three unmodified encounters below.
        CheckTrioHunt(rules,check);
        var swap=new Game.HuntTrial(rules,0,_=>{});
        var group=swap.W.Outings.Single();
        swap.W.Advance(18);
        var old=swap.P[0];var replacement=swap.P[1];var back=swap.P[2];
        var before=swap.W.MotionAt(old);
        check(old.Moving&&swap.W.Footwork(old).Style==Gait.Run&&!replacement.Moving&&!back.Moving,
            "三人同处危险距离时只有被追的修士主动拉距");
        swap.B.Target=replacement.Id;
        swap.B.Cell=swap.B.From=swap.W.ActualCell(replacement);
        swap.W.MountainOutingReaction(group,replacement,swap.B);
        var after=swap.W.MotionAt(old);
        check(!old.Moving&&before.X==after.X&&before.Y==after.Y&&replacement.Moving&&
            swap.W.Footwork(replacement).Style==Gait.Run&&!back.Moving,
            "妖兽换人后原目标就地掩护，新目标跑开，不瞬移");
        var chase=new Game.HuntTrial(rules,0,_=>{});
        chase.W.Advance(18);
        var follower=chase.P[1];
        chase.B.Cell=chase.B.From=chase.Mark;
        chase.W.MountainOutingReaction(chase.W.Outings.Single(),chase.P[0],chase.B);
        check(follower.Moving&&chase.W.Footwork(follower).Style==Gait.Travel&&
            chase.W.Maps[1].DistanceSquared(chase.W.Cell(follower.Target),chase.B.Cell)<=36,
            "猎物跑出射程时同伴只跟进至射程内");
        var flank=new Game.HuntTrial(rules,0,_=>{});
        var wing=flank.P[1];var mate=flank.P[2];
        flank.W.Advance(18);
        var wingStart=flank.W.MotionAt(wing);var mateStart=flank.W.MotionAt(mate);
        long fire=flank.W.WildCombat[wing.Id].NextAttack;
        flank.W.Advance(4);
        check(wing.Leg?.CoverBeast==flank.B.Id&&mate.Leg?.CoverBeast==flank.B.Id&&
              flank.W.MotionAt(wing).X<wingStart.X&&flank.W.MotionAt(mate).X>mateStart.X,
            "飞针离手收招后两翼错开，实际脚下位置向两侧移动");
        var midstep=Reload(flank.W);
        var redirect=Reload(flank.W);
        var switched=redirect.Get(wing.Id)!;
        var threat=redirect.BeastById(flank.B.Id)!;
        threat.Target=wing.Id;threat.From=threat.Cell=redirect.ActualCell(switched);
        var switchStart=redirect.MotionAt(switched);
        redirect.MountainOutingReaction(redirect.Outings.Single(),switched,threat);
        var turned=redirect.MotionAt(switched);
        check(switched.Leg is {Style:Gait.Run,CoverBeast:0}&&turned.X==switchStart.X&&turned.Y==switchStart.Y,
            "移步时被近身转追，立即从脚下改为跑动拉距");
        flank.W.Advance(4);midstep.Advance(4);
        check(!wing.Moving&&!mate.Moving&&flank.W.WildCombat[wing.Id].AttackAt==fire&&
              Storage.Hash(flank.W)==Storage.Hash(midstep),
            "移步结束准时停步出手，途中读档续推一致");
        for(int take=0;take<3;take++){
            var film=new Game.HuntTrial(rules,take,_=>{});
            var party=film.W.Outings.Single();
            var ran=new HashSet<int>();var covered=new HashSet<int>();var shifted=new HashSet<int>();
            bool checkedWithdrawal=false,checkedPair=false;
            World? loaded=null;
            while(film.Over<0){
                film.Step();loaded?.Advance(1);
                foreach(var q in film.P){
                    if(q.Leg is {CoverBeast:>0} leg){
                        var archer=film.W.WildCombat[q.Id];
                        if(q.Id==film.B.Target||q.Party!=party||q.Focus!=party.Target||
                           leg.Style!=Gait.Travel||leg.CoverBeast!=film.B.Id||
                           archer.NextAttack<=film.W.Tick||archer.Attack?.Shot.Release>=film.W.Tick||
                           !film.W.Maps[film.B.Map].OpenGround(film.W.Cell(q.Target)))
                            throw new Exception($"第{take+1}场 {q.Name} 移步影响追击、施法或落脚");
                        shifted.Add(q.Id);
                    }
                    if(q.Party==party&&film.B.Target!=0&&film.B.Target!=q.Id&&!q.Moving&&
                       film.W.WildCombat.GetValueOrDefault(q.Id)?.AttackAt==film.W.Tick)covered.Add(q.Id);
                    if(q.Party==party&&q.Moving&&film.B.Target>0&&film.B.Target!=q.Id&&
                       film.W.Footwork(q).Style==Gait.Run&&!film.W.Mountains!.Visits[q.Id].Withdrawing)
                        throw new Exception($"第{take+1}场 {q.Name} 未被追击却跑散");
                    if(q.Party!=party||!q.Moving||film.W.Footwork(q).Style!=Gait.Run||!ran.Add(q.Id))continue;
                    var land=film.W.Maps[film.B.Map];int to=land.CellAt(q.ToX,q.ToY);
                    check(q.Rank==0&&q.Path==Discipline.None&&q.Focus==party.Target&&q.Act==OutingRole(party,q)&&
                        film.B.Target==q.Id&&land.OpenGround(to)&&
                        land.DistanceSquared(to,film.B.Cell)>land.DistanceSquared(film.W.ActualCell(q),film.B.Cell),
                        $"围猎第{take+1}场，{q.Name}赶路遇袭，拉开距离并保留同行身份");
                    loaded??=Reload(film.W);
                }
                if(!checkedWithdrawal&&film.W.Mountains!.Visits.Values.Any(v=>v.Withdrawing)){
                    check(Storage.Hash(Reload(film.W))==Storage.Hash(film.W),"重伤撤退途中保存掩护关系");
                    checkedWithdrawal=true;
                }
                if(!checkedPair&&party.Members.Count==2&&party.Leader!=film.P[0].Id){
                    check(party.Leader==party.Members[0]&&Storage.Hash(Reload(film.W))==Storage.Hash(film.W),
                        "领队阵亡后剩下两人继续结伴，读档仍由新领队带队");
                    checkedPair=true;
                }
            }
            check(shifted.Contains(film.P[1].Id)&&shifted.Contains(film.P[2].Id),
                $"第{take+1}场两名掩护者都在收招时移步");
            check(ran.Count>0&&covered.Count>=2&&film.Landed.All(n=>n>0)&&loaded!=null&&Storage.Hash(film.W)==Storage.Hash(loaded),
                $"第{take+1}场有人引开妖兽，两人停步掩护，三人均有命中，读档续推一致");
        }
        var blocked=Pair(Discipline.Body,Discipline.Spell,90);
        var wall=blocked.ActiveDuels.Single().Live!.A;
        wall.HomeX=-225;blocked.Advance(1);
        check(!wall.SpacingStep&&wall.Steps==0&&blocked.Get(1)!.Fatigue==0,"体修追击受阻没迈步，不扣体力");
        var near=Pair(Discipline.Body,Discipline.Spell,30);
        near.Advance(1);
        check(!near.ActiveDuels.Single().Live!.A.SpacingStep&&near.Get(1)!.Fatigue==0,"拳距内调整站位不按追击耗体力");
        var manualBody=Pair(Discipline.Body,Discipline.Spell,90,manual:true);
        manualBody.Advance(2);
        check(manualBody.ActiveDuels.Single().Live!.A.Steps==0&&manualBody.Get(1)!.Fatigue==0,"附身体修不会自动追击");
        var trapped=Pair(Discipline.Spell);
        var corner=trapped.ActiveDuels.Single().Live!.A;
        corner.HomeX=225;trapped.Advance(1);
        check(corner.Steps==0&&corner.Cast!=null,"背靠战圈边界时直接施法，不穿界或空等");
        var shortRange=Pair(Discipline.Spell,gap:58,will:100);
        var caster=shortRange.Get(1)!;var shortBody=shortRange.ActiveDuels.Single().Live!.A;
        var law=shortRange.Laws[shortRange.ResolveArmedStrike(caster,false,false).Source];
        law.SkillValues=new(){[SkillRules.For(law.Skills[0]).Range]=80};
        shortBody.Ready=20;shortRange.Advance(1);
        check(shortBody.SpacingStep&&shortBody.X<0&&LengthOf(shortBody.X,shortBody.Y)>4.5&&caster.Fatigue>0,
            "短射程法术在常规退步区间也以跑步拉距");
        var crowd=Pair(Discipline.Spell,Discipline.Spirit,gap:120);
        var duel=crowd.ActiveDuels.Single() with {Unit=new(){Red=true}};
        var left=duel.Live!.A;
        var mage=crowd.Get(1)!;var focus=crowd.Get(2)!;
        List<FieldRow> field=[new(0,duel,mage)];
        FieldRow BodyAt(double x,bool ally=false){
            var person=crowd.SpawnOnLand();
            crowd.PlanPath(person,Discipline.Body);crowd.Promote(person,true);
            var d=duel with {First=person.Id,Unit=new(){Red=ally},Live=new(){A=new(){X=x,PrevX=x,HomeX=x}}};
            var row=new FieldRow(field.Count,d,person);field.Add(row);return row;
        }
        var danger=BodyAt(40);var other=BodyAt(-40);BodyAt(-9,true);
        crowd.WalkInFight(duel,mage,left,duel.Live.B,focus,field);
        check(left.SpacingStep&&FightGap(left,danger.Body)>40&&FightGap(left,other.Body)>40&&duel.Second==focus.Id,
            "混战时侧移避开两面夹击的体修，保留原攻击目标");
        var (pack,prey,first)=Hunt(Discipline.Spirit);
        var second=new WildBeast{Mountain=true,Id=MountainIdStart+(++pack.MountainLife!.Serial),Kind=8,Size=100,
            Map=first.Map,MountainHome=first.Cell+2,Cell=first.Cell+2,From=first.Cell+2,Scout=new(){Team=-1},End=Year,NextStep=20};
        pack.MountainLife.Beasts.Add(second);
        first.Target=second.Target=prey.Id;
        pack.WildBody(prey).NextAttack=10;
        pack.Advance(1);
        int exit=pack.Cell(prey.Target);
        check(prey.Moving&&first.Dead<0&&second.Dead<0&&pack.Maps[first.Map].DistanceSquared(first.Cell,exit)>1&&
            pack.Maps[second.Map].DistanceSquared(second.Cell,exit)>1,"两只小怪夹击时不朝另一只怪后退");
        var (small,shortMage,nearby)=Hunt(Discipline.Spell,10);
        var spell=small.Laws[small.ResolveArmedStrike(shortMage,false,false).Source];
        spell.SkillValues=new(){[SkillRules.For(spell.Skills[0]).Range]=80};
        var range=small.BeastAttack(shortMage,nearby).Reach;
        check(range<6&&small.BeginMountainHunt(shortMage,nearby,small.ActualCell(shortMage))&&
            small.Maps[nearby.Map].DistanceSquared(small.Cell(shortMage.Target),nearby.Cell)<=range*range,
            "调短法术射程后围猎落点仍在实际射程内");
        var player=Pair(Discipline.Spell,manual:true);player.Advance(2);
        check(player.ActiveDuels.Single().Live!.A is {Steps:0,Cast:null},"附身仍由玩家决定移动和出招");
        var peer=Pair(Discipline.Spirit,Discipline.Spell);peer.Advance(1);
        check(peer.ActiveDuels.Single().Live!.A is {Steps:0,Cast:null,Pack:{Deployed:false,Called:1}},
            "对手是法修时灵修原地立即唤狼，法杖不直击");
        var (melee,body,mob)=Hunt(Discipline.Body,10);
        check(melee.BeginMountainHunt(body,mob,melee.ActualCell(body))&&
            melee.Maps[mob.Map].DistanceSquared(melee.Cell(body.Target),mob.Cell)<=2,"体修围猎仍然贴近");
    }
    internal static void CheckTrioHunt(Rules rules,Action<bool,string> check){
        var t=new Game.HuntTrial(rules,0,_=>{},true);
        var w=t.W;var guard=t.P[0];var keeper=t.P[2];
        check(t.P.All(a=>a.Rank==1&&w.Stage(a)==2&&a.Bag.Gear.Count(g=>g.Equipped)==2&&
            Enum.GetValues<BodySlot>().Count(s=>a.Wearing(s)!=null)==(a.Path==Discipline.Spell?9:10))&&
            !t.B.Boss&&Scouts[t.B.Kind-8] is {Rank:1,Stage:3},"三修筑基中期满装，普通妖兽筑基后期");
        check(w.PackLimit(keeper)==3&&keeper.Wolves!.Count==3,"筑基中期灵修可养三只狼");
        World? copy=null;
        int calls=0,buffs=0,swings=0;bool moving=false,direct=false;
        var bites=new HashSet<int>();
        var feet=new Dictionary<int,(double X,double Y)>();
        bool segmentsClear=true;
        while(t.Over<0){
            t.Step();copy?.Advance(1);
            if(w.WildCombat.GetValueOrDefault(guard.Id)?.Attack?.Shot is {Kind:CastKind.Melee} sword){
                if(sword.Start==w.Tick)swings++;
                moving|=guard.Moving;
            }
            if(w.WildCombat.GetValueOrDefault(keeper.Id) is not {} f)continue;
            direct|=f.Attack!=null||f.Contact!=null;
            if(f.Pack is not {} pack)continue;
            if(pack.Called==w.Tick)calls++;
            if(pack.Release==w.Tick&&pack.Blessed>w.Tick)buffs++;
            for(int i=0;i<pack.Wolves.Count;i++){
                var pet=pack.Wolves[i];
                if(pet.Placed){
                    var start=pet.At(w.Tick,0);
                    if(feet.TryGetValue(pet.Number,out var previous))segmentsClear&=start==previous;
                    segmentsClear&=w.WolfTerrain(pack.Map,start.X,start.Y,pet.X,pet.Y,pet.Radius);
                    feet[pet.Number]=(pet.X,pet.Y);
                }
                if(pet.Contact==w.Tick&&pet.Loss>0&&pack.Blessed>w.Tick)bites.Add(pet.Number);
            }
            if(pack.Release==w.Tick+1&&copy==null)copy=Storage.Decode(Storage.Encode(w),rules);
        }
        check(swings>0&&!moving,$"体修挥剑期间脚下停稳，挥剑 {swings} 次，移动={moving}，结局 {t.Outcome}");
        check(!direct&&calls==1&&buffs>0&&bites.Count==3,"只召一次，杖不打怪，三只狼分别命中并吃到增伤");
        check(segmentsClear,"围猎中灵狼在已提交的合法落脚之间插值，当前落点衔接上一刻");
        check(copy!=null&&Storage.Hash(copy)==Storage.Hash(w),"狼群追击和举杖中途读档，战果与状态一致");
        var bare=new Game.HuntTrial(rules,0,_=>{},true,true);
        var baseline=new Game.HuntTrial(rules,0,_=>{},true);
        check(bare.Mark==baseline.Mark&&bare.B.Kind==baseline.B.Kind&&bare.W.BeastHealth(bare.B)==baseline.W.BeastHealth(baseline.B)&&
            bare.P.Zip(baseline.P).All(pair=>pair.First.Name==pair.Second.Name&&pair.First.Path==pair.Second.Path&&
                pair.First.X==pair.Second.X&&pair.First.Y==pair.Second.Y&&pair.First.Arts.SequenceEqual(pair.Second.Arts)&&
                pair.First.Rank==1&&bare.W.Stage(pair.First)==2)&&bare.P[2].Wolves?.Count==3,
            "空装与满装保持同一队伍、境界、功法、出发点和猎物");
        int bitesBare=0;bool bareFist=false;
        World? savedBare=null;
        while(bare.Over<0){
            bare.Step();savedBare?.Advance(1);
            if(bare.W.WildCombat.GetValueOrDefault(bare.P[2].Id)?.Pack is {} plain){
                bitesBare+=plain.Wolves.Count(pet=>pet.Contact==bare.W.Tick&&pet.Loss>0);
                if(savedBare==null)savedBare=Storage.Decode(Storage.Encode(bare.W),rules);
            }
            if(bare.W.WildCombat.GetValueOrDefault(bare.P[0].Id)?.Contact?.Shot is {Miss:false,Kind:CastKind.Melee,SourceLaw:not null})bareFist=true;
        }
        check(bareFist&&bitesBare>0,"空装体修徒手使用功法，灵狼无杖扑咬，入战后没有补装");
        check(savedBare!=null&&Storage.Hash(savedBare)==Storage.Hash(bare.W),"空装开战后保存与读回，继续推演一致");
        foreach(bool cancel in new[]{false,true}){
            var care=new Game.HuntTrial(rules,0,_=>{},true);
            var a=care.P[2];var sim=care.W;
            var patient=a.Wolves![1];patient.Health=.28;
            while(care.Over<0&&sim.WildCombat.GetValueOrDefault(a.Id)?.Pack is not {Heal:>0})care.Step();
            var pack=sim.WildCombat[a.Id].Pack!;
            double mana=a.Spirit,hp=patient.Health;
            check(pack.Heal==patient.Number&&pack.Release==sim.Tick+4,"锁定受伤灵狼并蓄势");
            while(sim.Tick<pack.Release-1)care.Step();
            check(patient.Health==hp&&a.Spirit==mana,"举杖时不抢先回血或扣灵");
            if(cancel)a.Wolves.Remove(patient);
            care.Step();
            if(cancel)check(pack.Release==0&&mana==a.Spirit&&a.Wolves.Count==2&&
                a.Wolves.All(x=>x.Health==1),"目标阵亡即中止，不复活、不转移、不扣灵");
            else check(Math.Abs(patient.Health-hp-sim.C("staffHeal")/100)<1e-8&&
                a.Spirit==mana-sim.I("staffCost")&&pack.Restored>0,"命中时按法杖规则治疗并且只扣一次灵力");
        }
        var loss=new Game.HuntTrial(rules,0,_=>{},true);
        var l=loss.W;var b=loss.B;
        b.Hp=.99;b.Hit=l.Tick;b.Target=0;l.BeastTurn(b);
        check(b.Hp==.99,"最后一击当刻不被巡逻回血抵消");
        foreach(var a in loss.P.Take(2))l.WildInjury(b,a,l.WildBody(a),PatrolArt(b),1);
        check(loss.P[2].Party==null&&!loss.P[2].Why.Contains("改日再聚"),"队友阵亡后不再显示和平散队的约定");
    }
}
