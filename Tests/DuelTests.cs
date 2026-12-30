using WenXian.Sim;
using static WenXian.Sim.World;
using static WenXian.Sim.DuelMotive;
using static WenXian.Sim.Work;
using static BattleClock;

static class DuelTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World New()=>new(418,0,rules,new(rules.Default){
            ["visitors"]=0,["insight"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,
            ["risk"]=0,["concede"]=0,["raidKill"]=100,["feudKill"]=100,["disabilityRate"]=100,
            ["fleePace"]=10,["mindPRevenge"]=4,["take"]=1,["evadeWill"]=0
        });
        static Actor Add(World w,int rank=0,int site=0,Discipline path=Discipline.Body){
            var p=w.SpawnOnLand(site,new BirthPlan{Roots=1});p.Until=30*Year;
            if(rank>0)w.PlanPath(p,path);
            for(int i=0;i<rank;i++)w.Promote(p,true);
            w.RefreshOffers(p);return p;
        }
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Bad(World w){try{Round(w);return false;}catch(InvalidDataException){return true;}}
        bool Same(World w)=>Storage.Hash(Round(w))==Storage.Hash(w);
        static int Count(World w,long id)=>w.People.Sum(p=>p.Bag.Gear.Count(g=>g.Id==id))+
            w.Estates.Values.SelectMany(l=>l).Sum(e=>e.Bag.Gear.Count(g=>g.Id==id));
        var w=New();var a=Add(w,2);var b=Add(w,1,0,Discipline.Spirit);var remote=Add(w,0,1);
        // Start within striking distance to test the decisive spar settlement
        // even when the spirit cultivator runs to open the gap.
        a.X=b.X-20;a.Y=b.Y;
        string before=Storage.Hash(w);
        check(w.Challenge(a,a,Spar)==null&&w.Challenge(a,remote,Wealth)==null&&w.Challenge(a,b,Blood)==null&&
            w.DuelBlock(a,b,Spar)==""&&Storage.Hash(w)==before,"reject self, remote and unproven revenge without changing RNG or property");
        var spirit=a.Spirit;long inventory=b.Bag.Gear[0].Id;
        var duel=w.Challenge(a,b,Spar)!;
        check(duel.Ongoing&&a.Encounter==duel&&b.Encounter==duel&&duel.Rounds.Count==0&&w.Spars==0&&w.Duels.Count==0,
            "spar starts live with no instant hit or result");
        duel=Finish(w,duel);
        check(!duel.Ongoing&&duel.Fallen==0&&duel.Rounds.Count>0&&
            b.Act==Rest&&b.Wolves!.Count==2&&b.Wolves[0].Health==1&&a.Spirit==spirit&&Count(w,inventory)==1&&
            b.Bag.Gear[0].Charge==100&&w.Estates.Count==0,"stop at decisive spar without mana, wolf, item or injury cost");
        check(w.Challenge(b,a,Wealth)==null&&Same(w),"cooldown covers both initiators and survives save");
        var copy=Round(w);w.Advance(Year);for(int i=0;i<Year;i++)copy.Advance(1);
        check(w.DuelDeaths==0&&w.Get(b.Id)!=null&&Storage.Hash(copy)==Storage.Hash(w),"no delayed spar death, identical single tick replay");
        w=New();a=Add(w);b=Add(w);b.Bag.AddPaper(Design.Escape,0,0);
        // Both carry loaded needles. At this range and start time the first
        // projectile reaches its target before the second one can launch.
        a.X=b.X-20;a.Y=b.Y;w.Advance(1);
        duel=Finish(w,w.Challenge(a,b,Wealth)!);
        check(duel.Rounds is [{SecondLeads:false,Miss:false}]&&duel.Attack.Escaped&&duel.Reply==new ExchangeBlow("未出招","",0,false)&&duel.Winner==0&&
            b.Bag.Papers.All(x=>x.Kind!=Design.Escape)&&a.Bag.Gear[0].Charge==75&&b.Bag.Gear[0].Charge==100&&
            a.Stones==10&&b.Stones==10&&Same(w),"escape ends the clash after one real attack with no counter or payment");
        w=New();a=Add(w);b=Add(w);b.Bag.AddPaper(Design.Escape,0,0);
        var crossing=w.Challenge(a,b,Wealth)!;
        Until(w,crossing,d=>d.Live is {A.Cast:{Power:>0,Resolved:0},B.Cast:{Power:>0,Resolved:0}},"two projectiles crossing");
        var crossingCopy=Round(w);
        duel=Finish(w,crossing);crossingCopy.Advance(w.Tick-crossingCopy.Tick);
        check(duel.Rounds is [{SecondLeads:true,Reply.Loss:>0},{SecondLeads:false,Attack.Escaped:true}]&&
            a.Act==Heal&&b.Bag.Papers.All(p=>p.Kind!=Design.Escape)&&a.Bag.Gear[0].Charge==75&&b.Bag.Gear[0].Charge==75&&
            a.Stones==10&&b.Stones==10&&duel.Winner==0&&Storage.Hash(w)==Storage.Hash(crossingCopy)&&Same(w),
            "crossing projectiles replay to the actual first impact and a later escape preserves the earlier injury");
        w=New();a=Add(w,1);b=Add(w);b.Stones=37;
        w.Apply(rules,new(w.Config){["concede"]=100});
        var replay=Round(w);int money=a.Stones+b.Stones;var damage=w.FightingStats(b).Damage;
        duel=w.Challenge(a,b,Wealth)!;replay.Challenge(replay.Get(a.Id)!,replay.Get(b.Id)!,Wealth);
        check(duel.Ongoing&&duel.Rounds.Count==0&&a.Stones==10&&b.Stones==37&&w.Duels.Count==0,
            "wealth challenge reserves the combatants without extracting a ransom");
        duel=Finish(w,duel);replay.Advance(w.Tick-replay.Tick);
        check(duel.Fallen==0&&duel.Result.Contains("求饶获准")&&b.Stones==17&&a.Stones==30&&
            w.Challenge(a,b,Wealth)==null&&a.Stones+b.Stones==money&&w.Estates.Count==0&&
            Storage.Hash(w)==Storage.Hash(replay),"accepted surrender pays once, conserves stones and cancels lethal pursuit");
        check(b.SevereWound&&b.DisabledByWound&&b.Act==Heal&&b.Until==duel.Tick+w.I("heal")*Month*2&&
            b.Ties!.Cases!.Single().Cause==Offense.Robbery&&w.FightingStats(b).Damage<damage&&Same(w),"separate severe injury, disability and grievance");
        w.Advance(b.Until-w.Tick);
        check(!b.SevereWound&&b.DisabledByWound&&b.History.Count(f=>f.Type==Deed.Recover)==1&&Same(w),"healing clears acute wound but not permanent disability");
        w=New();a=Add(w,1);b=Add(w);b.Stones=37;
        b.Links[a.Id]=new(){Like=-25,Trust=-92};
        w.Apply(rules,new(w.Config){["concede"]=100});
        duel=Finish(w,w.Challenge(a,b,Wealth)!);
        check(duel.Fallen==0&&b.Stones==17&&b.Links[a.Id] is {Like:-52,Trust:-100}&&Same(w),
            "robbery lowers negative affection and caps distrust at minus one hundred");
        w=New();a=Add(w,1);b=Add(w);b.Stones=0;
        var spare=new Gear{Id=++w.GearSeq,Kind=Design.Shield,Charge=32,Maker=b.Id};
        // Give the defender a working shield so the second one stays spare.
        b.Bag.Gear.Add(new Gear{Id=++w.GearSeq,Kind=Design.Shield,Charge=100,Maker=b.Id,Equipped=true});
        b.Bag.Gear.Add(spare);w.RefreshOffers(b);
        w.Apply(rules,new(w.Config){["concede"]=100});
        duel=Finish(w,w.Challenge(a,b,Wealth)!);
        check(duel.Result.Contains("玄龟盾")&&a.Bag.Gear.Contains(spare)&&!b.Bag.Gear.Contains(spare)&&
            Count(w,spare.Id)==1&&spare.Charge==32&&spare.Maker==b.Id&&b.Asks==null&&Same(w),"handover of one spare artifact preserves maker, charge and serial, withdraws seller");
        w=New();a=Add(w);b=Add(w,1);
        duel=Finish(w,w.Challenge(a,b,Wealth)!);
        check(duel.Fallen==a.Id&&w.Get(b.Id)==b&&w.Past[a.Id].Killer==b.Id&&Same(w),"defender can counter and defeat the instigator");

        var training=Region.Generate(315,0,96,96,pixels:Enumerable.Repeat((byte)Ground.Grass,96*96).ToArray());
        w=new World(418,0,rules,new(New().Config){["plunder"]=0,["raidRate"]=0,["socialWalk"]=0},maps:[training]);
        a=Add(w,1);b=Add(w);var pupil=Add(w,2);w.Apprentice(b,pupil,true);w.SeedHistoricalArt(b);w.Star(b);
        pupil.Links[a.Id]=new(){Like=42,Trust=-35};
        w.GiveSword(b);inventory=b.Bag.Gear[0].Id;int sword=b.Sword;money=a.Stones+b.Stones;
        duel=Finish(w,w.Challenge(a,b,Wealth)!);w.Die(b,"重复",a);
        check(duel.Fallen==b.Id&&w.DuelDeaths==1&&w.Past.Count==1&&w.Books.Count==1&&b.History.Count==0&&w.Books[0].Story.Split("，卒于").Length==2&&
            a.Stones==money&&a.Sword==sword&&Count(w,inventory)==1&&a.History.Count(h=>h.Type==Deed.Loot)==1&&
            w.Laws[b.Arts[0]].Shrine==w.Past[b.Id].Site&&w.Estates.Count==0&&duel.Property.Contains("遗物"),"one lethal resolution, one biography, one loot transfer, matching ruin location");
        check(pupil.Voice is {Topic:VoiceTopic.Blood} known&&known.Text.Contains(a.Name)&&
            pupil.Testimony==pupil.Id&&HasFeud(pupil,a.Id)&&pupil.History.Count(f=>f.Type==Deed.Grief)==1&&
            pupil.History.Count(f=>f.Type==Deed.Evidence)==1&&Same(w),"local eyewitness distinguishes death from identification");
        check(pupil.Links[a.Id] is {Like:0,Trust:-35},"witnessing a teacher's murder removes goodwill without improving distrust");
        var corrupted=Round(w);corrupted.Get(pupil.Id)!.Testimony=a.Id;
        check(Bad(corrupted),"invalid identification source rejected");
        corrupted=Round(w);corrupted.Duels[0]=duel with{Winner=b.Id};
        check(Bad(corrupted),"forged lethal duel rejected");
        a.Until=a.DuelReady+Month;w.Advance(a.DuelReady-w.Tick);copy=Round(w);
        duel=Finish(w,w.Challenge(pupil,a,Blood)!);
        check(duel.Fallen==a.Id&&!HasFeud(pupil,a.Id)&&pupil.History.Any(f=>f.Text.Contains("亲手报了"))&&Same(w),"verified feud closes only after the avenger kills the named target");
        // Isolate the witnessed grievance from an independent field robbery.
        var avenger=copy.Get(pupil.Id)!;avenger.Until=copy.Tick+1;copy.Attune(avenger,Revenge,1);copy.Attune(avenger,Reconcile,2);
        copy.Advance(1);var autonomous=Finish(copy,avenger.Encounter??throw new Exception($"Expected revenge, got {avenger.Act} {avenger.Why}"));
        check(copy.Feuds==1&&!autonomous.Guided&&copy.Past[a.Id].Killer==avenger.Id&&Same(copy),$"autonomous feud motive={autonomous.Motive} feuds={copy.Feuds} guided={autonomous.Guided} result={autonomous.Result} replay={Same(copy)}");

        World AwayPupil(bool trusted){
            var z=new World(418,0,rules,new(New().Config){["plunder"]=0,["raidRate"]=0,["socialWalk"]=0},maps:[training]);
            var killer=Add(z,1);var teacher=Add(z);var student=Add(z);var witness=Add(z);
            z.Apprentice(teacher,student,true);
            student.PreviouslyMet(witness);
            student.Links[witness.Id].Trust=trusted?80:0;
            z.Send(student,z.Locate(0,z.Maps[0].FindLand(z.Cell(student.Site)+20)),false);Finish(z,z.Challenge(killer,teacher,Wealth)!);return z;
        }
        w=AwayPupil(false);pupil=w.Get(3)!;
        var notice=w.FieldMail.Single(n=>n.To==pupil.Id&&n.Obituary==2);
        check(!pupil.KnowsDeath(2),"a remote pupil has to wait for the obituary");
        w.Advance(notice.Due-w.Tick);
        check(pupil.Voice is {Topic:VoiceTopic.Loss} loss&&!loss.Text.Contains(w.Who(1))&&
            pupil.Moving&&pupil.Testimony==0&&!HasFeud(pupil,1)&&w.Letters==null&&
            pupil.History.Last(h=>h.Type==Deed.Grief).Other==2&&Same(w),"absent pupil without a trusted witness hears only the death");
        w=AwayPupil(true);pupil=w.Get(3)!;var message=w.Letters!.Single();
        check(message.Kind==NoticeKind.Witness&&message.From==4&&message.To==3&&pupil.Testimony==0&&
            !HasFeud(pupil,1)&&pupil.History.All(f=>f.Type!=Deed.Evidence),"testimony remains unknown until the letter arrives");
        w.Advance(message.Due-w.Tick-1);copy=Round(w);w.Advance(1);copy.Advance(1);
        check(pupil.Voice is {Topic:VoiceTopic.Blood} report&&report.Text.Contains(w.Who(1))&&
            pupil.Testimony==4&&HasFeud(pupil,1)&&pupil.History.Single(h=>h.Type==Deed.Evidence).Text.Contains("相告")&&
            pupil.Ties!.Cases!.Single(d=>d.Cause==Offense.Blood).Known==message.Due&&
            Storage.Hash(copy)==Storage.Hash(w)&&Same(w),"one delayed report, sourced identification and replay on the delivery tick");
        w=AwayPupil(true);w.Die(w.Get(1)!,"寿尽");w.Advance(w.Letters!.Single().Due-w.Tick);
        var absent=w.Get(3)!;
        check(w.Past[1].Killer==0&&HasFeud(absent,1)==!absent.KnowsDeath(1)&&
            !absent.History.Any(h=>h.Text.Contains("亲手报了"))&&Same(w),
            "an absent pupil resolves only a known death and never claims personal revenge for a natural death");
        w=new World(418,0,rules,new(New().Config){["socialWalk"]=0},maps:[training]);
        a=Add(w,1);b=Add(w);b.Stones=500;a.Until=1;
        w.Apply(rules,new(w.Config){["mindPMalice"]=4,["harmChance"]=10,["raidRate"]=100});
        // Even a slow voluntary withdrawal ends targeting. Keep pursuit
        // at 100% to catch accidental treatment as a combat defeat.
        w.Config["pace"]=.5;w.Config["runSpeed"]=105;
        w.Haunt(a,10,"实测");w.Advance(1);
        var raid=a.Encounter??throw new Exception($"Expected raid, got {a.Act} {a.Why}");
        check(!raid.Guided&&raid.Motive==Wealth&&w.Possess(b)&&w.PlayerWithdraw(b)=="",
            "voluntary withdrawal requested during a live autonomous raid");
        Finish(w,raid);
        check(w.Raids==1&&!w.Duels[0].Guided&&w.DuelDeaths==0&&w.Chases==0&&
            b.Stones==500&&w.Duels[0].Result.Contains("脱离战圈")&&Same(w),
            $"a slow voluntary escape stops even an autonomous raid ({w.Raids} raids, {w.DuelDeaths} deaths, {w.Duels[0].Result})");
        w=New();a=Add(w);b=Add(w);check(w.BeginTalk(a,b,1),"paired pre-spar conversation");
        w.Apply(rules,new(w.Config){["sparRate"]=100});w.Advance(1);
        check(a.Encounter is {Guided:false,Motive:Spar}&&a.Encounter==b.Encounter&&w.Spars==0,"social spar reserves both participants before contact");
        Finish(w,a.Encounter!);
        check(w.Spars==1&&w.Duels[0].Guided==false&&Same(w),"social encounter initiates an autonomous spar");
        w=New();a=Add(w);b=Add(w);b.Act=Retreat;
        check(w.Challenge(a,b,Wealth)==null,"a secluded cultivator is not an available opponent");
        b.Act=Rest;b.Until=a.Until=100*Year;
        var reports=new List<long>();
        for(int i=0;i<103;i++){
            b.Until=a.Until=w.Tick+Year;
            var spar=Finish(w,w.Challenge(a,b,Spar)!);
            reports.Add(spar.Tick);
            if(spar.Tick<=spar.Started||a.DuelReady!=spar.Tick+w.I("duelWait")*Month||a.DuelReady!=b.DuelReady)
                throw new Exception("spar recovery period must start on settlement");
            // Leave the fixture at rest, without drawing new voluntary actions during recovery.
            b.Until=a.Until=a.DuelReady+1;
            w.Advance(a.DuelReady-w.Tick);
        }
        check(w.Spars==103&&w.Duels.Count==DuelLimit&&w.Duels.Select(d=>d.Tick).SequenceEqual(reports.TakeLast(DuelLimit))&&Same(w),
            "bounded combat reports preserve aggregate counts and exactly the last 100 timestamps");
        w=New();a=Add(w);b=Add(w);
        foreach(var p in new[]{a,b}){
            var ward=new Gear{Id=++w.GearSeq,Kind=Design.Shield,Quality=3,Maker=p.Id};
            p.Bag.Gear.Add(ward);w.Wear(p,ward);
        }
        a.X=b.X-20;a.Y=b.Y;w.Advance(1);
        var guarded=Finish(w,w.Challenge(a,b,Spar)!);
        var hits=guarded.Rounds.Where(r=>!r.Miss).Select(r=>(r.SecondLeads?r.Reply:r.Attack)).ToList();
        check(hits.Any(h=>h.Guard.Contains("玄龟盾")&&h.Loss==0)&&hits.Any(h=>h.Loss>0)&&
            a.Bag.Worn(GearSlot.Defense) is {Ready:0,Charge:100}&&b.Bag.Worn(GearSlot.Defense) is {Ready:0,Charge:100}&&Same(w),
            "trial shields block once per cooldown and retain their real charge");
        w=new World(418,0,rules,new(New().Config){["plunder"]=0,["raidRate"]=0,["socialWalk"]=0},maps:[training]);
        a=Add(w,2);b=Add(w,1);var master=Add(w);w.Apprentice(master,a,true);
        Finish(w,w.Challenge(b,master,Wealth)!);w.Attune(a,Revenge,1);w.Attune(a,Reconcile,2);
        a.Until=b.Until=b.DuelReady;w.Advance(a.Until-w.Tick);Finish(w,a.Encounter??throw new Exception($"Expected same-deadline feud, got {a.Act} {a.Why}"));
        check(w.Get(b.Id)==null&&w.Past.Count==2&&b.History.Count==0&&w.Past[b.Id].Tick==w.Tick&&b.Mind.Recent.Count==0&&Same(w),
            "same deadline victim is removed before its pending decision");

        w=New();a=Add(w,1);b=Add(w,1);var third=Add(w,1);
        w.Apply(rules,new(w.Config){["duelForce"]=3,["roundTicks"]=9,["rounds"]=4});
        spirit=a.Spirit;double otherMana=b.Spirit;
        var clash=w.Challenge(a,b,Wealth)!;
        check(clash.Ongoing&&clash.Next==w.Tick+1&&a.Encounter==b.Encounter&&w.Duels.Count==0&&
            !OpenShop(a)&&a.Asks==null&&!w.Send(b,1,false)&&w.Challenge(third,a,Wealth)==null&&Same(w),
            "busy fighters cannot travel, trade or join a second fight");
        var bad=Round(w);bad.ActiveDuels.Add(bad.ActiveDuels[0]);
        check(Bad(bad),"duplicate pending battle refused");
        bad=Round(w);bad.ActiveDuels[0]=clash with{Attack=clash.Attack with{Loss=.99}};
        check(Bad(bad),"changed cumulative health rejected");
        var winding=Until(w,clash,d=>d.Live?.A.Cast!=null||d.Live?.B.Cast!=null,"windup");
        check(winding.Rounds.Count==0&&winding.Attack.Loss==0&&winding.Reply.Loss==0&&w.DuelRounds==0&&w.Duels.Count==0,
            "windup produces no early damage or partial report");
        copy=Round(w);
        var exchanged=Until(w,clash,d=>d.Attack.Loss>0&&d.Reply.Loss>0,"both contacts");
        check(exchanged.Rounds.Any(r=>!r.SecondLeads&&r.Reply.Move=="未出招")&&
            exchanged.Rounds.Any(r=>r.SecondLeads&&r.Attack.Move=="未出招")&&
            a.Spirit<spirit&&b.Spirit<otherMana&&w.DuelRounds==0,"both independently timed casts spend actual mana");
        duel=Finish(w,clash);copy.Advance(w.Tick-copy.Tick);
        check(duel.Rounds.Count(r=>r.SecondLeads)>=4&&duel.Rounds.Count(r=>!r.SecondLeads)>=4&&
            w.LongDuels==1&&w.DuelRounds==duel.Rounds.Count&&clash.Live!.Deadline==duel.Started+30*w.I("rounds")&&
            w.Tick==Math.Max(clash.Live.Deadline,duel.Rounds[^1].Tick+3)&&duel.Rounds.All(r=>r.CastAt<clash.Live.Deadline&&r.Tick>=r.Launched)&&
            duel.Rounds.Select(r=>r.Tick).SequenceEqual(duel.Rounds.Select(r=>r.Tick).Order())&&
            Math.Abs(duel.Attack.Loss-duel.Rounds.Sum(r=>r.Attack.Loss))<1e-9&&
            Math.Abs(duel.Reply.Loss-duel.Rounds.Sum(r=>r.Reply.Loss))<1e-9&&
            w.ActiveDuels.Count==0&&Storage.Hash(w)==Storage.Hash(copy)&&Same(w),
            "full time limit produces one chronological report with exact costs and damage and reproducible replay");

        w=New();a=Add(w,1);b=Add(w,1);
        w.Apply(rules,new(w.Config){["duelForce"]=4});
        clash=w.Challenge(a,b,Wealth)!;
        var prior=Until(w,clash,d=>d.Attack.Loss>0&&d.Reply.Loss>0,"both wounded before escape");
        int priorCount=prior.Rounds.Count;
        a.Bag.AddPaper(Design.Escape,0,0);
        int beforeEscape=a.Stones+b.Stones;
        duel=Finish(w,clash);
        check(duel.Rounds.Count>priorCount&&duel.Reply.Escaped&&duel.Rounds[^1] is {SecondLeads:true,Attack.Move:"未出招",Reply.Escaped:true}&&
            a.Bag.Papers.All(p=>p.Kind!=Design.Escape)&&
            a.Act==Heal&&b.Act==Heal&&w.Chases==0&&a.Stones+b.Stones==beforeEscape&&Same(w),
            "later escape cancels retaliation but keeps prior wounds");
        w=New();a=Add(w,1);b=Add(w);
        w.Apply(rules,new(w.Config){["fleePace"]=150});
        // Same initial spacing as the slow retreat below. At 80 a lunge
        // can leave the runner already inside immediate catching distance.
        a.X=b.X-96;a.Y=b.Y;
        clash=Pursuit(w,w.Challenge(a,b,Wealth)!);
        var chase=clash.Chase!;
        check(clash.Ongoing&&!chase.Caught&&w.DuelDeaths==0&&b.Action()=="奔逃"&&a.Action()=="追击","faster retreat can escape a lethal pursuit");
        w.Advance((chase.End-w.Tick)/2);copy=Round(w);
        check(a.Fatigue>0&&b.Fatigue>0&&w.Footwork(a).Style==Gait.Run&&w.Footwork(b).Style==Gait.Run,
            "pursuer and fleeing fighter both spend stamina running");
        var where=w.MotionAt(b);
        check(where.X>b.X&&where.X<chase.RunnerX&&where==copy.MotionAt(copy.Get(b.Id)!),"mid-chase position restored");
        before=Storage.Hash(w);
        for(int frame=0;frame<100;frame++)w.MotionAt(a,frame*.01);
        check(before==Storage.Hash(w),"rendering pursuit consumes no RNG");
        w.Advance(chase.End-w.Tick);copy.Advance(chase.End-copy.Tick);
        check(w.Escapes==1&&w.Chases==1&&w.DuelDeaths==0&&b.X==chase.RunnerX&&b.Act==Heal&&
            w.Get(b.Id)==b&&w.Estates.Count==0&&Storage.Hash(w)==Storage.Hash(copy)&&Same(w),"safe arrival survives with injuries and no estate");

        w=New();a=Add(w,1);b=Add(w);a.X=b.X-96;a.Y=b.Y;
        clash=Pursuit(w,w.Challenge(a,b,Wealth)!);
        copy=Round(w);
        long deadline=clash.Chase!.End;
        w.Advance(deadline-w.Tick-1);
        check(b.Encounter!=null&&w.Past.Count==0&&a.History.All(f=>f.Type!=Deed.Loot),"no killing or loot until interception");
        w.Advance(1);copy.Advance(deadline-copy.Tick);
        check(w.DuelDeaths==1&&w.Chases==1&&w.Escapes==0&&w.Past[b.Id].Tick==deadline&&
            Storage.Hash(w)==Storage.Hash(copy)&&Same(w),"interception and estate resolve together at the saved deadline");
        w=New();a=Add(w,1);b=Add(w);a.X=b.X-96;a.Y=b.Y;
        clash=Pursuit(w,w.Challenge(a,b,Wealth)!);
        w.Advance((clash.Chase!.End-w.Tick)/2);w.Die(a,"寿尽");w.Advance(clash.Chase.End-w.Tick+1);
        check(w.ActiveDuels.Count==0&&w.Duels.Count==1&&w.DuelDeaths==0&&w.Get(b.Id)==b&&
            b.Encounter==null&&b.Act==Heal&&w.Past[a.Id].Killer==0&&Same(w),"external death stops pursuit without a ghost hit or false bounty");

        w=new World(418,0,rules,new(New().Config),[Region.Generate(418,0,96,96)]);
        a=Add(w,1);b=Add(w);
        var map=w.Maps[0];
        clash=w.Challenge(a,b,Wealth)!;
        bool onLand=true;
        while(w.ActiveDuels.Count>0){
            foreach(var p in new[]{a,b}){
                var xy=w.MotionAt(p);int cell=map.CellAt(xy.X,xy.Y);
                onLand&=map.Land(cell);
            }
            w.Advance(1);
            if(w.Tick>Year)throw new Exception("island pursuit did not settle");
        }
        check(w.Chases==1&&Current(w,clash).Chase==null&&onLand&&Same(w),"both live fighters and chase paths stay on passable land on a generated island");

        w=New();a=Add(w);b=Add(w,1);w.Apply(rules,new(w.Config){
            ["concede"]=100,["disabilityRate"]=0,["craftBase"]=100,["craftMonths"]=1
        });
        a.Shop.Next=Month;a.Shop.Forge.Skill=20;w.Commission(a,Design.Shield);
        w.Advance(Month);
        check(a.Shop.Forge.Progress==1&&a.Bag.Ore==2&&a.Bag.Hide==1,"exactly one batch of materials present during study");
        var assault=w.Challenge(b,a,Wealth)!;copy=Round(w);
        Finish(w,assault);copy.Advance(w.Tick-copy.Tick);
        check(a.Act==Heal&&a.Until>w.Tick&&Storage.Hash(w)==Storage.Hash(copy),"the crafter's injury starts only after the live fight");
        long wait=a.Until-w.Tick;
        w.Advance(wait);copy.Advance(wait);
        check(a.Shop.Forge.Progress==1&&a.Shop.Forge.Made==0&&a.Bag.Ore==2&&a.Bag.Hide==1&&
            Storage.Hash(w)==Storage.Hash(copy),"wound pauses research, no production or debit during recovery");
        // Healing can immediately start a gathering trip. Stop at the real foot
        // before holding this crafter still for the timed production checks.
        if(a.Moving&&(!w.Possess(a)||a.Moving&&w.ControlStop()!=""||!w.ReleasePossession()))
            throw new Exception("制盾人未能在伤愈后停步");
        a.Act=Rest;a.Until=w.Tick+Year;w.RefreshOffers(a);
        w.Advance(2*Month);
        check(a.Shop.Forge is {Made:0,Batch.Done:1}&&a.Bag.Ore==0&&a.Bag.Hide==0&&Same(w),
            "back at work after the duel: exactly one paid unfinished shield");
        w.Advance(Month);
        check(a.Shop.Forge.Made==1&&a.Bag.Ore==0&&a.Bag.Hide==0&&
            a.Bag.Gear.Count(g=>g.Maker==a.Id&&g.Kind==Design.Shield)==1&&Same(w),
            "return to work finishes exactly one shield from the original stock");
        var shield=a.Bag.Gear.Single(g=>g.Kind==Design.Shield);
        var replacement=new Gear{Id=++w.GearSeq,Kind=Design.Shield,Quality=3};
        a.Bag.Gear.Add(replacement);w.Wear(a,replacement);
        // The sale fixture fixes the seller's personality.
        a.Type=14;
        a.Values=[50,50,0,100,0,100,50,50];w.RefreshOffers(a);
        var left=Add(w);var right=Add(w);left.Stones=right.Stones=5000;
        check(a.Asks?.Any(l=>l.Product/32==(int)Design.Shield)==true&&Count(w,shield.Id)==1&&Same(w),
            "the actual crafted shield is listed once after changing equipment");
        foreach(bool sale in new[]{true,false}){
            var z=Round(w);var maker=z.Get(a.Id)!;var first=z.Get(left.Id)!;var rival=z.Get(right.Id)!;
            int purse=maker.Stones+first.Stones+rival.Stones;
            if(sale)check(z.SeekGoods(first,(int)Design.Shield)&&!z.SeekGoods(rival,(int)Design.Shield),
                "two buyers compete for the single crafted shield before the maker dies");
            z.Die(maker,"寿尽");var estate=z.FindEstate(first)!;
            check(!z.SeekGoods(rival,(int)Design.Shield)&&Count(z,shield.Id)==1&&
                estate.Bag.Gear.Any(g=>g.Id==shield.Id)!=sale&&first.Bag.Gear.Any(g=>g.Id==shield.Id&&g.Maker==maker.Id)==sale&&
                estate.Stones+first.Stones+rival.Stones==purse&&Same(z),"crafted serial or proceeds in estate, sale first = "+sale);
        }
        foreach(bool saleFirst in new[]{false,true}){
            w=New();var seller=Add(w,1);var buyer=Add(w);var second=Add(w);
            seller.Type=14;seller.Goal=1;seller.Stones=0;
            seller.Values=[50,50,0,100,0,100,50,50];seller.Bag.Papers.Clear();seller.Bag.Pills=1;
            buyer.Stones=second.Stones=5000;w.RefreshOffers(seller);
            if(saleFirst)check(w.SeekGoods(buyer,Exchange.Pill),"same tick sale succeeds before death");
            w.Die(seller,"寿尽");var drop=w.FindEstate(buyer)!;
            check(!w.SeekGoods(second,Exchange.Pill)&&drop.Bag.Pills+buyer.Bag.Pills==1&&drop.Stones+buyer.Stones==5000&&
                (saleFirst?drop.Stones>0&&drop.Bag.Pills==0:drop.Stones==0&&drop.Bag.Pills==1)&&
                seller.Asks==null&&Same(w),"seller death versus trade, single settlement, sale first = "+saleFirst);
        }
    }
}
