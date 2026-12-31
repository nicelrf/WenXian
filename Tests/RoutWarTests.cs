using WenXian.Sim;
using static WenXian.Sim.World;

internal static class RoutWarTests {
    const int Width=96,Center=Width*48+48;
    // Actors begin in the field. Two founding members give the defenders a
    // real elected leader and elder without inventing offices in the save.
    internal static World Battle(Rules rules,int[] attack,int[] defense,int limit=2,int aid=2,
        int strong=0,int force=25,int goal=0,int seed=761,bool elder=true,int pursuit=100,int retreat=75){
        var map=Region.Generate(315,0,Width,Width,pixels:Enumerable.Repeat((byte)1,Width*Width).ToArray());
        var config=new Dictionary<string,double>(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["risk"]=0,
            ["insight"]=0,["warMuster"]=3,["warDuration"]=6,["warParty"]=limit,
            ["warKill"]=pursuit,["duelForce"]=force,["evadeWill"]=0
        };
        config["warRelief"]=aid;
        config["warRetreat"]=retreat;
        var w=new World(seed,0,rules,config,[map]);
        Sect Court(int sign,int[] offsets){
            int home=Center+sign*29;
            Actor Born(){
                var p=w.SpawnAt(0,home,new BirthPlan{Roots=1});
                w.PlanPath(p,Discipline.Body);w.Promote(p,true);
                if(sign==strong)w.Promote(p,true);
                p.Until=Year*5;p.Stones=1500;return p;
            }
            var people=new List<Actor>{Born()};
            if(sign==1&&elder&&offsets.Length>=2){
                var cofounder=Born();
                var fund=w.StartFund(people[0])!;
                people[0].PreviouslyMet(cofounder);
                people[0].Friend=cofounder.Id;cofounder.Friend=people[0].Id;
                if(!w.PledgeTo(fund,people[0],500,founder:true)||!w.PledgeTo(fund,cofounder,500,founder:true)||
                    !w.CompleteFund(fund))throw new Exception("joint court setup");
                people.Add(cofounder);
            }else if(!w.FoundSect(people[0]))throw new Exception("court setup");
            var court=w.MemberOf(people[0])!;
            if(court.Leader!=people[0].Id)people.Reverse();
            while(people.Count<offsets.Length){
                var member=Born();member.Friend=court.Leader;
                if(!w.Admit(court,member))throw new Exception("member setup");
                people.Add(member);
            }
            for(int i=0;i<offsets.Length;i++){
                var p=people[i];int cell=Center+offsets[i];
                p.Site=w.Locate(0,cell);
                (p.X,p.Y)=map.Point(cell);
                p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
                w.SetConsignment(p,false);
            }
            return court;
        }
        var a=Court(-1,attack);var b=Court(1,defense);
        w.Reindex();
        if(!w.DeclareWar(a,b,"山道告急",w.Locate(0,Center+goal)))throw new Exception("war setup");
        return w;
    }
    static double Gap((double X,double Y) a,(double X,double Y) b){
        double x=a.X-b.X,y=(a.Y-b.Y)/.6;
        return Math.Sqrt(x*x+y*y);
    }
    public static void Run(Rules rules,Action<bool,string> check,string output){
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Save(World w,string name)=>File.WriteAllBytes(Path.Combine(output,name+".wxs"),Storage.Encode(w));
        void Replay(World w,int ticks,string note){
            var clone=Copy(w);
            check(Storage.Hash(clone)==Storage.Hash(w),note+" keeps state on load");
            w.Advance(ticks);
            for(int n=0;n<ticks;n++)clone.Advance(1);
            check(Storage.Hash(clone)==Storage.Hash(w)&&Storage.Hash(Copy(w))==Storage.Hash(w),note+" resumes identically");
        }
        bool Invalid(World w){try{Copy(w);return false;}catch(InvalidDataException){return true;}}
        var capped=Battle(rules,[-3,-4],[1,2,3],limit:23,aid:23);
        check(capped.Campaigns.Single().ReliefLimit==1,"the per-side limit includes reserves even with the largest request");
        var off=Battle(rules,[-3,-4,-13,-17],[24,17,0,1,9,10,14],2,0);
        var small=off.Campaigns.Single();
        off.Advance(3*Month);
        check(small.AlarmB.Relief.Count==0&&small.AlarmA.Relief.Count==0&&
            small.SideA.Count<=small.Limit&&small.SideB.Count<=small.Limit,"zero relief slots leave the initial force cap intact");
        bool Until(World w,Func<bool> reached,int ticks=280){
            for(int step=0;step<ticks&&w.Campaigns.Count>0&&!reached();step++)w.Advance(1);
            return reached();
        }
        var alarm=Battle(rules,[23,22,-15,-18],[8,10,26,27+Width,12,13,14],2,3,goal:23,pursuit:0);
        var call=alarm.Campaigns.Single();
        var court=alarm.CourtById(call.Defender)!;
        var signal=call.AlarmB;
        alarm.Advance(1);
        int[] opening=call.SideB.ToArray();
        check(opening.Length==call.Limit&&call.ReliefLimit==3&&court.Elders.Count==1&&
            !opening.Contains(court.Leader)&&!opening.Contains(court.Elders.Single()),
            "a local detachment fights while the elected chief and elder remain at the rear");
        check(Until(alarm,()=>signal.Pending)&&opening.Contains(signal.Messenger)&&signal.Recipient==court.Leader&&
            signal.Sent==alarm.Tick&&signal.Due>signal.Sent&&signal.Received==0,
            "a retreating defender warns the rear commander with a real delay");
        check(alarm.Chronicle(campaign:call.Id).Single().Category=="宣战"&&!call.Contains(court.Leader),"no remote response before the warning arrives");
        Save(alarm,"alarm-on-the-road");
        var invalid=Copy(alarm);var broken=invalid.Campaigns.Single();
        broken.AlarmB.Recipient=broken.SideA.First();
        check(Invalid(invalid),"reject an enemy as the alarm recipient");
        invalid=Copy(alarm);broken=invalid.Campaigns.Single();
        broken.AlarmB.Received=broken.AlarmB.Sent;
        check(Invalid(invalid),"reject an alarm received before it could travel");
        var recall=Copy(alarm);var recalled=recall.Campaigns.Single().AlarmB;
        check(recall.EndWar(recall.Campaigns.Single())&&recall.Campaigns.Count==0&&recall.ActiveDuels.Count==0,
            "a truce also recalls the active pursuit and pending relief");
        Replay(recall,Month,"truce while the warning travels");
        check(recalled.Received==0&&recalled.Relief.Count==0&&recall.Chronicle(campaign:call.Id).Count()==2,
            "a recalled warning cannot summon reinforcements after peace");
        var fallback=Copy(alarm);var command=fallback.Campaigns.Single();
        int successor=court.Elders.Single();
        fallback.Die(fallback.Get(court.Leader)!,"测试");
        check(Until(fallback,()=>command.AlarmB.Received>0)&&command.AlarmB.Recipient==successor&&
            command.AlarmB.Received>command.AlarmB.Sent,
            "a dead recipient is replaced by a surviving officer");
        Replay(fallback,Month,"redirected alarm");
        var twin=Copy(alarm);
        var prior=alarm.People.ToDictionary(p=>p.Id,p=>alarm.Where(p));
        while(signal.Pending&&alarm.Tick<=signal.Due&&alarm.Campaigns.Count>0)alarm.Advance(1);
        twin.Advance(alarm.Tick-twin.Tick);
        check(Storage.Hash(twin)==Storage.Hash(alarm)&&signal.Received==alarm.Tick&&signal.Received>signal.Sent&&
            signal.Recipient==court.Leader,
            "the same officer receives the warning on the same tick after reload");
        check(signal.Relief.Count==call.ReliefLimit&&signal.Relief.Contains(court.Leader)&&
            signal.Relief.Contains(court.Elders.Single())&&!opening.Intersect(signal.Relief).Any()&&
            signal.Relief.All(call.SideB.Contains)&&call.SideB.Distinct().Count()==call.Limit+call.ReliefLimit,
            "chief and elder lead a separate, bounded relief column");
        check(alarm.Chronicle(campaign:call.Id).Count()==1&&
            signal.Relief.Any(id=>alarm.Get(id) is {Moving:true,Encounter:null} p&&Gap(prior[id],alarm.Where(p))<.001),
            "reserves leave on foot from their own current locations");
        Save(alarm,"relief-marches");
        invalid=Copy(alarm);var called=invalid.Campaigns.Single().AlarmB.Relief;
        called[0]=called[1];
        check(Invalid(invalid),"reject a repeated relief assignment");
        var joined=Until(alarm,()=>signal.Relief.Any(id=>alarm.Get(id)?.Encounter?.Live!=null),(int)(call.End-alarm.Tick));
        check(joined&&alarm.Tick>signal.Received,"reinforcements have to travel before entering live combat");
        Replay(alarm,Month,"arrival under fire");

        var visible=Battle(rules,[-1,-2],[1,2,3,4,5,6],1,3);
        var gate=visible.Campaigns.Single();
        visible.Advance(1);
        check(gate.AlarmB.Sent==0&&gate.AlarmB.Received==0&&gate.AlarmB.Relief.Count==3&&gate.SideB.Count==4&&
            gate.AlarmB.Relief.All(gate.SideB.Contains),
            "nearby armed defenders respond to a visible invasion without waiting for a messenger");
        check(gate.Hold==0&&visible.ActiveDuels.Any(d=>gate.AlarmB.Relief.Contains(d.First)),
            "a nearby reserve may defend the gate immediately");
        Replay(visible,Month,"local alarm without a messenger");

        // With running melee approaches, the third defender in the line
        // arrives too late. Flank by two rows for the protected escape.
        World Chase(int kill,int wing=2-2*Width)=>Battle(rules,[-4,-5,-6],[0,1,wing],3,0,force:16,pursuit:kill,retreat:35,seed:827);
        var exposed=Chase(100,2);
        var unguarded=new List<Duel>();exposed.DuelResolved+=unguarded.Add;
        var line=exposed.Campaigns.Single();
        check(Until(exposed,()=>line.AlarmB.Pending)&&
            Until(exposed,()=>unguarded.Any(d=>d.First==line.AlarmB.Messenger&&d.Chase is {Caught:true}&&d.Fallen==d.First),25),
            "a teammate outside the pursuit lane cannot shield a fleeing fighter");
        var fight=Chase(100);
        var resolved=new List<Duel>();fight.DuelResolved+=resolved.Add;
        var war=fight.Campaigns.Single();
        check(Until(fight,()=>war.AlarmB.Pending)&&war.AlarmB.Recipient==fight.CourtById(war.Defender)!.Elders.Single(),
            "the chief under attack can call an elder for help");
        int runner=war.AlarmB.Messenger;
        var fleeing=fight.Get(runner)!;
        check(fleeing.Encounter?.Unit is {Out:true,Fleeing:true,Loss:>0 and <1} u&&u.FledAt==fight.Tick&&
            fight.Chronicle(campaign:war.Id).Single().Category=="宣战",
            "a wounded fighter breaks away before losing all health");
        var from=fight.Where(fleeing);
        var reload=Copy(fight);
        fight.Advance(1);reload.Advance(1);
        check(Gap(from,fight.Where(fleeing))>1&&Storage.Hash(reload)==Storage.Hash(fight)&&
            war.AlarmB.Received==war.AlarmB.Sent+1,"the runner moves away while a nearby officer hears the call");
        check(Until(fight,()=>fleeing.Encounter?.Chase!=null,8),"a hunter peels off from the live battle");
        var trail=fleeing.Encounter!;
        int hunter=trail.Second;
        check(trail.Unit!.Hunter==hunter&&trail.Winner==hunter&&fight.Get(hunter)!.Encounter==trail&&
            fight.ActiveDuels.Any(d=>d.Live!=null)&&fight.ActiveDuels.All(d=>d.Live==null||d.First!=runner&&d.First!=hunter)&&
            fight.Chronicle(campaign:war.Id).Count()==1,
            "one pursuit owns both actors while their teammates keep fighting");
        Save(fight,"running-pursuit");
        invalid=Copy(fight);invalid.Get(runner)!.Encounter!.Unit!.Hunter=runner;
        check(Invalid(invalid),"reject a pursuit with the wrong hunter");
        var peace=Copy(fight);
        check(peace.EndWar(peace.Campaigns.Single())&&peace.ActiveDuels.Count==0&&peace.Get(runner)?.Encounter==null&&
            peace.Get(hunter)?.Encounter==null&&peace.Get(runner)!=null,"truce interrupts a chase without killing the runner");
        Replay(peace,Month,"interrupted pursuit");
        var twinFight=Copy(fight);
        bool protectedRunner=Until(fight,()=>resolved.Any(d=>d.First==runner&&d.Chase!=null),25);
        twinFight.Advance(fight.Tick-twinFight.Tick);
        check(protectedRunner&&resolved.Any(d=>d.First==runner&&d.Chase is {Caught:false}&&d.Fallen==0)&&
            resolved.Any(d=>d.First==runner&&d.Result.Contains("掩护"))&&
            fight.Get(runner)!=null&&Storage.Hash(twinFight)==Storage.Hash(fight),
            "an ally cuts off the pursuit and saves the retreating fighter");
        check(fight.Get(hunter)?.Encounter?.Live!=null||war.Marching(hunter),
            "a fit hunter can return to the fight after losing the quarry");
        var toSafety=Copy(fight);
        var injured=toSafety.Get(runner)!;
        int span=injured.RestAfterEscape,target=injured.Target;
        long arrives=injured.Until;
        check(span>0&&injured.Act==Work.Heal&&injured.Moving&&injured.Action()=="撤离"&&
            injured.Mind.Request==null&&injured.Encounter==null&&injured.Focus==target&&
            injured.Footpath is {Length:>2} path&&path.Skip(1).All(k=>
                toSafety.Maps[0].OpenGround(k)&&!toSafety.Maps[0].OccupiedPlots.Contains(k)),
            "a saved runner exits on an actual route before asking for treatment");
        var initial=toSafety.Where(injured);
        for(int step=0;step<3;step++){
            if(injured.Step?.Wait==true)arrives++;
            toSafety.Advance(1);
        }
        check(Gap(initial,toSafety.Where(injured))>1&&injured.RestAfterEscape==span&&injured.Until==arrives,
            "withdrawal advances the feet without consuming treatment time");
        Save(toSafety,"wounded-on-the-road");
        invalid=Copy(toSafety);invalid.Get(runner)!.RestAfterEscape=Month*73;
        check(Invalid(invalid),"reject a corrupted treatment duration on the escape route");
        var repaint=Copy(toSafety);
        var land=(byte[])repaint.Maps[0].Cells.Clone();land[5]=0;
        repaint.Reshape(0,land);
        check(repaint.Get(runner) is {Moving:true} calm&&calm.RestAfterEscape==span&&calm.Until==arrives&&
            calm.Footpath!.SequenceEqual(injured.Footpath!)&&Gap(repaint.Where(calm),toSafety.Where(injured))<.001,
            "a distant terrain edit preserves the route, feet and arrival time");
        // Count the exact pauses on the route. None can count as treatment.
        var escortClock=Copy(toSafety);
        while(escortClock.Tick<arrives&&arrives-toSafety.Tick<3*Month){
            var escort=escortClock.Get(runner)!;
            if(escort.RestAfterEscape!=span||!escort.Moving)throw new Exception("care started before arrival");
            if(escort.Step?.Wait==true)arrives++;
            escortClock.Advance(1);
        }
        check(escortClock.Tick==arrives,"withdrawal through traffic reaches shelter in time");
        Replay(toSafety,(int)(arrives-toSafety.Tick),"withdrawal and arrival at shelter");
        check(injured.Site==target&&injured.Act==Work.Heal&&!injured.Moving&&injured.RestAfterEscape==0&&
            injured.Until==arrives+span&&injured.Footpath==null,
            "the full treatment starts once, after the injured fighter reaches shelter");
        Replay(fight,5*Month,"pursuit, rescue and re-entry");
        check(fight.Campaigns.Count==0&&war.Deaths>0&&resolved.Count(d=>d.Fallen!=0)==war.Deaths&&
            resolved.Where(d=>d.Fallen!=0).All(d=>d.Chase is {Caught:true}&&fight.Past[d.Fallen].Killer==d.Winner&&
                fight.Past[d.Fallen].Site==d.Site&&fight.Past[d.Fallen].Tick==d.Tick),
            "fatal pursuit and the death record agree on place, time and killer");
        // With traffic the light blows in this skirmish produce only minor wounds.
        // Use the fixture's standard impact for a real severe withdrawal.
        var flood=Battle(rules,[-4,-5,-6],[0,1,2],3,0,pursuit:0,retreat:35,seed:782);
        check(Until(flood,()=>flood.People.Any(p=>p.SevereWound&&p.RestAfterEscape>0)),
            "an unpursued but gravely wounded fighter also seeks shelter");
        var patient=flood.People.First(p=>p.SevereWound&&p.RestAfterEscape>0);
        var pathOut=patient.Footpath!;
        var beforeFlood=flood.Where(patient);
        int rest=patient.RestAfterEscape;
        foreach(int tile in new[]{pathOut[pathOut.Length/2],pathOut[^1]}){
            var flooded=Copy(flood);
            var person=flooded.Get(patient.Id)!;
            var cells=(byte[])flooded.Maps[0].Cells.Clone();cells[tile]=0;
            flooded.Reshape(0,cells);
            check(person.SevereWound&&person.Act==Work.Heal&&Gap(flooded.Where(person),beforeFlood)<.001&&
                (person.Moving?person.RestAfterEscape==rest&&!person.Footpath!.Contains(tile):
                    person.RestAfterEscape==0&&person.Until==flooded.Tick+rest),
                "flooding the way ahead preserves the wound and the fighter's actual position");
            Replay(flooded,Month,"flooded retreat");
        }
        // Only the casualty's current tile changes. All responses below run
        // through the normal rescue rules and the same saved recovery deadline.
        World InWater(bool sword=false,int bank=-1){
            var scene=Copy(flood);
            var person=scene.Get(patient.Id)!;
            if(sword&&!scene.GiveSword(person))throw new Exception("ferry setup");
            if(bank>=0)for(int n=0;n<3;n++){
                var helper=scene.SpawnAt(0,bank);
                helper.Friend=person.Id;helper.Until=Year;
                scene.GiveSword(helper);
            }
            var cells=(byte[])scene.Maps[0].Cells.Clone();cells[pathOut[0]]=0;
            scene.Reshape(0,cells);
            return scene;
        }
        var swim=InWater();
        var swimmer=swim.Get(patient.Id)!;
        check(swimmer.Water!=null&&swimmer.RestAfterEscape==rest&&!swimmer.Moving&&swimmer.SevereWound,
            "a flooded casualty keeps the treatment pending while swimming");
        var rescue=InWater(bank:swimmer.Water!.Shore);
        Replay(swim,TickRate,"swimming ashore");
        bool ReceivingCare(World scene)=>scene.Get(patient.Id) is
            {Water:null,Rescue:null,SevereWound:true,Moving:false,RestAfterEscape:0,Act:Work.Heal} a&&a.Until==scene.Tick+rest;
        check(ReceivingCare(swim),"swimming stops at the bank and the full course of care starts there");
        var flight=InWater(true);
        check(ReceivingCare(flight),"emergency flight preserves the injury and starts treatment at the landing");
        Replay(flight,5,"safe emergency landing");
        rescue.Advance(1);
        var rescued=rescue.Get(patient.Id)!;
        check(rescued.Rescue!=null&&rescued.SevereWound&&rescued.RestAfterEscape==rest,
            "a helper lifts the wounded fighter without curing them mid-flight");
        Replay(rescue,(int)(rescued.Rescue!.Land-rescue.Tick),"returning with a wounded passenger");
        check(ReceivingCare(rescue),"the passenger receives the original treatment on landing");
        var restrained=Chase(0);
        var withdrawals=new List<Duel>();restrained.DuelResolved+=withdrawals.Add;
        restrained.Advance(3*Month);
        check(withdrawals.Any(d=>d.Unit is {Fleeing:true,Loss:<1})&&withdrawals.All(d=>d.Chase==null)&&
            restrained.DuelDeaths==0,"turning off pursuit still lets wounded fighters escape");
    }
}
