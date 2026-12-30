using WenXian.Sim;
using static WenXian.Sim.World;

// Every test uses a real campaign. Deployment and cast readiness are fixed only
// in the geometry cases, to compare multiple branches of exactly the same shot.
internal static class FreeWarTests {
    internal static World Field(Rules rules,int west,int east,bool blast=false,int force=1,int seed=322,bool rain=false,bool encircle=false,bool stomp=false,bool wolves=false){
        const int n=96,center=n*48+48;
        var map=Region.Generate(315,0,n,n,pixels:Enumerable.Repeat((byte)1,n*n).ToArray());
        // Keep a clear firing range for tests which position targets by hand.
        // WorldCollisionTests covers the same motion against physical cover.
        foreach(var (first,last) in TerrainBrush.Rows(map,center,6))
            for(int k=first;k<=last;k++)map.SuppressedTrees.Add(k);
        var w=new World(seed,0,rules,new(rules.Default){
            ["evadeWill"]=0,["visitors"]=0,["warParty"]=Math.Max(west,east),["duelForce"]=force,
            ["warKill"]=0,["risk"]=0,["shopChance"]=0,["artisanRate"]=0,["insight"]=0
        },[map]);
        int site=w.Locate(0,center);
        Sect Prepare(int cell,int count,bool left){
            var chief=w.SpawnAt(0,cell,new BirthPlan{Roots=1});
            w.PlanPath(chief,Discipline.Body);w.Promote(chief,true);chief.Stones=1500;chief.Until=Year;
            if(!w.FoundSect(chief))throw new Exception("prepare court");
            var court=w.Leads(chief)!;
            chief.DuelReady=Month*6; // The founders do not take part in these geometry cases.
            for(int i=0;i<count;i++){
                var p=w.SpawnAt(0,cell,new BirthPlan{Roots=1});
                p.Until=Year;p.Friend=chief.Id;
                if(!w.Admit(court,p))throw new Exception(w.AdmissionBlock(court,p));
                p.Site=site;
                (p.X,p.Y)=map.Point(center);p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
                p.Bag.Gear[0].Equipped=false;p.Bag.Papers.Clear();
                if(rain&&left&&i==0){
                    w.PlanPath(p,Discipline.Spell);w.Promote(p,true);
                    w.Config["blackArt"]=w.Config["heavenArt"]=0;w.Config["earthArt"]=100;
                    if(!w.SeedHistoricalArt(p))throw new Exception("awaken fire spell");
                }
                if(blast&&left&&i==0){
                    w.PlanPath(p,Discipline.Spell);w.Promote(p,true);p.Spirit=0;
                    p.Bag.Gear.Clear(); // The talisman must be the only available ranged attack.
                    p.Bag.AddPaper(Design.Blast,0,0);
                }
                if(wolves&&left&&i==0){
                    w.PlanPath(p,Discipline.Spirit);w.Promote(p,true);
                    w.AcquireWear(p,Armory.Weapon(1,Armory.Staff),true);
                    p.Xp=w.Need(p)*.375;
                    p.Wolves!.Add(new(){Number=++p.WolfSerial,Born=w.Tick});
                }else if(!((rain||blast)&&left&&i==0)){
                    w.PlanPath(p,Discipline.Body);w.Promote(p,true);
                    if(stomp&&left&&i==0){
                        p.Manuals=new(){Known=1<<(int)SecretArt.Giant};
                        if(!w.SelectSecret(p,SecretArt.Giant))throw new Exception("giant");
                    }else if(encircle&&left){
                        p.Manuals=new(){Known=1<<(int)SecretArt.Swords};
                        if(!w.SelectSecret(p,SecretArt.Swords)||!w.AcquireWear(p,Armory.Weapon(1,0),true))throw new Exception("equip sword");
                    }else if(!w.AcquireWear(p,Armory.Weapon(1,Armory.Bow),true))throw new Exception("equip bow");
                }
                w.SetConsignment(p,false);w.RefreshOffers(p);
            }
            return court;
        }
        var a=Prepare(center-12,west,true);var b=Prepare(center+12,east,false);
        w.Reindex();
        if(!w.DeclareWar(a,b,"援护演练",site))throw new Exception("mobilise");
        var c=w.Campaigns.Single();
        c.SideA.AddRange(a.Roster.Where(id=>id!=a.Leader));
        c.SideB.AddRange(b.Roster.Where(id=>id!=b.Leader));
        // Geometry is authored in this isolated test, never by the live campaign.
        foreach(var side in new[]{c.SideA,c.SideB})for(int i=0;i<side.Count;i++){
            var p=w.Get(side[i])!;
            if(encircle){
                double angle=i*Math.Tau/side.Count,range=side==c.SideA?0:65;
                p.X=p.FromX=p.ToX=p.X+Math.Cos(angle)*range;p.Y=p.FromY=p.ToY=p.Y+Math.Sin(angle)*range*.6;
                continue;
            }
            p.X=p.FromX=p.ToX=p.X+(side==c.SideA?-1:1)*(42+i%2*28);
            p.Y=p.FromY=p.ToY=p.Y+(i-(side.Count-1)*.5)*14+12;
        }
        w.Advance(1);
        return w;
    }
    static Duel View(World w,int id)=>w.Get(id)!.Encounter??throw new Exception($"no engagement for {id} at {w.Tick}");
    static CombatBody Body(World w,int id)=>View(w,id).Live!.A;
    static void Place(World w,int id,double x,double y){
        var b=Body(w,id);var g=w.Sites[w.Campaigns.Single().Site];
        b.X=b.HomeX=b.PrevX=g.X+x;b.Y=b.HomeY=b.PrevY=g.Y+.6*y;
    }
    public static void Run(Rules rules,Action<bool,string> check,string output){
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Replay(World w,int ticks,string stage){
            var clone=Copy(w);
            check(Storage.Hash(w)==Storage.Hash(clone),stage+" restores unchanged");
            w.Advance(ticks);for(int n=0;n<ticks;n++)clone.Advance(1);
            check(Storage.Hash(w)==Storage.Hash(clone)&&Storage.Hash(w)==Storage.Hash(Copy(w)),stage+" continues identically");
        }
        void Order(World w,int id,int target){
            if(!w.OrderWar(w.Get(id)!,target))throw new Exception($"order rejected {id} -> {target} at {w.Tick}");
        }
        bool Shared(World w)=>w.ActiveDuels.All(d=>d.Unit!=null&&d.Live!=null&&
            ReferenceEquals(d,w.Get(d.First)?.Encounter)&&ReferenceEquals(d.Live.B,Body(w,d.Second)));
        SkillCast FirstShot(World w,int id){
            for(int t=0;t<14;t++){
                w.Advance(1);
                if(Body(w,id).Cast is {} s)return s;
            }
            throw new Exception("no shot by "+id);
        }
        void UntilEnd(World w,int id){
            if(Body(w,id).Cast is not {} s)throw new Exception("missing launch");
            while(s.Resolved==0&&w.Tick<s.End)w.Advance(1);
        }
        // Count people, not independent two-person clocks. Every observer must
        // see the same target body, including after save and load.
        var full=Field(rules,6,6);
        var war=full.Campaigns.Single();var a=war.SideA;var b=war.SideB;
        check(full.ActiveDuels.Count==12&&war.Spent.Count==12&&Shared(full)&&
            full.ActiveDuels.Select(d=>d.Live!.A).Distinct().Count()==12,"six per side with twelve distinct bodies and shared targets");
        check(!full.OrderWar(full.Get(a[0])!,full.People[0].Id)&&!full.OrderWar(full.People[0],b[0]),
            "cannot issue orders to or against a spectator");
        foreach(int id in a)Order(full,id,b[0]);
        full.Advance(1);
        check(a.All(id=>View(full,id).Second==b[0])&&Shared(Copy(full)),"six allies focus one enemy with one shared health state");
        Order(full,a[2],b[4]);full.Advance(1);
        check(View(full,a[2]).Second==b[4]&&a.Where(id=>id!=a[2]).All(id=>View(full,id).Second==b[0]),
            "one archer switches targets without breaking the other five orders");
        Order(full,a[2],0);
        check(View(full,a[2]).Unit!.Order==0,"release the order to autonomous targeting");
        Replay(full,Month*5,"six versus six through settlement");
        var uneven=Field(rules,3,1);
        var small=uneven.Campaigns.Single();var lone=small.SideB[0];
        check(uneven.ActiveDuels.Count==4&&small.Spent.Count==4&&small.SideA.All(id=>View(uneven,id).Second==lone),
            "outnumbered defender faces all three enemies without waiting for a free pair");
        uneven.Advance(19);
        var taken=View(uneven,lone);
        var received=taken.Rounds.Where(r=>r.Target==lone&&!r.Miss).ToArray();
        check(received.Select(r=>r.Source).Distinct().Count()>=2&&taken.Reply.Loss>0&&
            Math.Abs(taken.Reply.Loss-received.Sum(r=>r.Reply.Loss))<1e-9,"several attackers damage one shared health pool exactly once per hit");
        Replay(uneven,Month,"unequal parties");

        var reinforcements=Field(rules,2,3);
        var frontLine=reinforcements.Campaigns.Single();
        var home=reinforcements.CourtById(frontLine.Attacker)!;
        var late=reinforcements.SpawnAt(0,reinforcements.Cell(home.Site),new BirthPlan{Roots=1});
        check(reinforcements.Admit(home,late)&&reinforcements.Send(late,frontLine.Site,true),"reinforcement takes the real route to the active battlefield");
        frontLine.SideA.Add(late.Id);
        check(late.Moving&&late.Encounter==null&&!reinforcements.OrderWar(late,frontLine.SideB[0]),"no remote orders or attacks from the road");
        var inTransit=Copy(reinforcements);
        // Different weapon ranges move the front. The real constraint is
        // reaching this same fight before its original deadline.
        long deadline=reinforcements.ActiveDuels.First().Live!.Deadline;
        while(reinforcements.Tick<deadline&&late.Encounter==null)reinforcements.Advance(1);
        check(late.Encounter is {Unit:not null,Live:not null} join&&join.Started>frontLine.Clash&&
            join.Started<deadline&&join.Live.Deadline==deadline&&reinforcements.ActiveDuels.Count==6&&
            reinforcements.ActiveDuels.All(d=>d.Live?.Deadline==deadline),
            "the reinforcement joins the existing clock without restarting combat");
        inTransit.Advance(reinforcements.Tick-inTransit.Tick);
        check(Storage.Hash(inTransit)==Storage.Hash(reinforcements),"in-transit checkpoint restores the same reinforcement arrival");
        Replay(reinforcements,Month*5,"reinforcement alongside the original fighters");
        var guard=Field(rules,2,2);var team=guard.Campaigns.Single();
        int ally=team.SideA[0],helper=team.SideA[1],threat=team.SideB[1],other=team.SideB[0];
        foreach(var d in guard.ActiveDuels)d.Live!.A.Ready=guard.Tick+20;
        Order(guard,threat,ally);Order(guard,other,helper);Order(guard,helper,ally);
        guard.Advance(3);
        check(View(guard,helper).Unit!.Support==ally&&View(guard,helper).Second==threat,
            "aid order prioritises the enemy pressuring the ally");
        Order(guard,threat,helper);Order(guard,other,ally);guard.Advance(3);
        check(View(guard,helper).Second==other&&View(guard,helper).Unit!.Support==ally,
            "escort shifts to a new threat while keeping its ally");
        Replay(guard,23,"escort and threat reassignment");

        var rescue=Field(rules,1,2);
        var escort=rescue.Campaigns.Single();int bow=escort.SideA[0],ward=escort.SideB[0],aid=escort.SideB[1];
        Place(rescue,bow,-63,0);Place(rescue,ward,63,0);Place(rescue,aid,37,32);
        Body(rescue,aid).Ready=Body(rescue,ward).Ready=rescue.Tick+25;
        Order(rescue,bow,ward);Order(rescue,ward,bow);Order(rescue,aid,ward);
        var aimed=FirstShot(rescue,bow);var oldY=Body(rescue,aid).Y;
        UntilEnd(rescue,bow);
        check(Math.Abs(oldY-Body(rescue,aid).Y)>10&&aimed.Intercepted&&aimed.Victims.SequenceEqual([aid])&&
            View(rescue,aid).Reply.Loss>0&&View(rescue,ward).Reply.Loss==0,"an escort actually moves into the lane and takes the hit for an ally");
        var rout=Field(rules,3,2,force:100);
        var battle=rout.Campaigns.Single();int lead=battle.SideB[0],reserve=battle.SideB[1];
        Place(rout,lead,60,0);Place(rout,reserve,60,80);
        Body(rout,lead).Ready=Body(rout,reserve).Ready=rout.Tick+30;
        Order(rout,lead,battle.SideA[0]);Order(rout,reserve,battle.SideA[1]);
        for(int i=0;i<battle.SideA.Count;i++){
            int id=battle.SideA[i];Place(rout,id,-60,(i-1)*40);Order(rout,id,lead);
        }
        for(int i=0;i<26&&View(rout,lead).Unit!.Out==false;i++)rout.Advance(1);
        check(View(rout,lead).Unit!.Out&&battle.SideA.All(id=>View(rout,id).Second==reserve&&View(rout,id).Unit!.Order!=lead),
            "defeating the focus target releases all orders and redirects surviving attackers");
        check(!rout.OrderWar(rout.Get(battle.SideA[0])!,lead)&&!rout.OrderWar(rout.Get(lead)!,battle.SideA[0])&&
            rout.DodgeBlock(rout.Get(lead)!)!="","a defeated fighter cannot be ordered, targeted or moved");
        Replay(rout,Month*5,"defeat while other shots are still in flight");

        // Fire down an unobstructed 126-unit lane with one defender standing
        // between archer and original target. The archer then changes focus.
        var lane=Field(rules,1,3);var line=lane.Campaigns.Single();
        int archer=line.SideA[0],mark=line.SideB[0],next=line.SideB[1],shield=line.SideB[2];
        foreach(int id in line.SideB){Body(lane,id).Ready=lane.Tick+25;Order(lane,id,archer);}
        Place(lane,archer,-63,0);Place(lane,mark,63,0);Place(lane,next,63,72);Place(lane,shield,5,0);
        Order(lane,archer,mark);
        {
            var veteran=Copy(lane);
            var master=veteran.Get(archer)!;
            veteran.Promote(master,true);veteran.Promote(master,true);
            var drawn=FirstShot(veteran,archer);
            Order(veteran,archer,next);
            check(drawn.Presses&&drawn.AimedAt==mark&&veteran.DodgeBlock(veteran.Get(mark)!).Contains("境界压制")&&
                veteran.DodgeBlock(veteran.Get(next)!)==""&&veteran.DodgeBlock(veteran.Get(shield)!)=="",
                "宗战转火保留原招的压制对象，援护者和新目标仍可闪身");
            var saved=Copy(veteran);
            UntilEnd(veteran,archer);UntilEnd(saved,archer);
            check(drawn.Intercepted&&drawn.Victims.SequenceEqual([shield])&&View(veteran,mark).Reply.Loss==0&&
                Storage.Hash(veteran)==Storage.Hash(saved),"高境射出的箭仍先命中挡箭者，读档结果一致");
        }
        var shot=FirstShot(lane,archer);var point=(shot.AimX,shot.AimY);
        check(shot.Kind==CastKind.Bolt&&shot.AimedAt==mark&&shot.Blow.Move.Contains('弓'),"a real bow commits its shot to the requested enemy");
        Order(lane,archer,next);
        var tracking=Copy(lane);
        tracking.Advance(shot.Release-BowSpec.LockTicks-1-tracking.Tick);
        check(StepAside(tracking,mark),"the original enemy can move before the final bearing is set");
        var reload=Copy(tracking);
        tracking.Advance(1);
        var redirected=Body(tracking,archer).Cast!;
        var locked=(redirected.AimX,redirected.AimY);
        check(View(tracking,archer).Second==next&&redirected.AimedAt==mark&&redirected.AimY<point.AimY&&
            redirected.Release-tracking.Tick==3,"the drawn bow follows only the original enemy up to the lock tick");
        tracking.Advance(3);reload.Advance(tracking.Tick-reload.Tick);
        check((redirected.AimX,redirected.AimY)==locked&&Storage.Hash(tracking)==Storage.Hash(reload),
            "a war order and a reload cannot redirect a locked arrow");
        lane.Advance(shot.Release-lane.Tick);
        check(View(lane,archer).Second==next&&shot.AimedAt==mark&&point==(shot.AimX,shot.AimY),"switching targets during wind-up does not steer the arrow");
        // Expiry is processed before the current combat phase. An unrelated
        // death must not advance everyone else's scheduling past this tick.
        var expiry=Field(rules,2,2,seed:777);
        int departed=expiry.Campaigns.Single().SideB[^1];
        expiry.Get(departed)!.End=expiry.Tick+7;
        expiry.Advance(7);
        check(expiry.Get(departed)==null&&expiry.ActiveDuels.Count==3&&Shared(expiry),
            "loss of one fighter to lifespan leaves other combatants engaged");
        Replay(expiry,16,"lifespan expiry during a live shot");
        bool Rejected(World malformed){
            try{Copy(malformed);return false;}catch(InvalidDataException){return true;}
        }
        var forged=Copy(lane);
        Body(forged,archer).Cast!.AimedAt=archer;
        check(Rejected(forged),"reject an invalid friendly attack target in a save");
        forged=Copy(lane);View(forged,archer).Unit!.Support=mark;
        check(Rejected(forged),"reject aid to a member of the opposing army in a save");
        var ray=new SkillCast{Kind=CastKind.Bolt,PrevX=0,X=30,Radius=5};
        var edge=new CombatBody{X=12,PrevX=12,Y=2.94,PrevY=2.94};
        var front=new CombatBody{X=14,PrevX=14};
        check(FirstTouch(ray,edge,out var tangent)&&FirstTouch(ray,front,out var direct)&&
            direct<tangent&&Math.Abs(direct-.3)<1e-10,"entry into a hit radius precedes closest approach for oblique contacts");
        check(FirstTouch(ray,new CombatBody{X=15,PrevX=15,PrevY=-9,Y=9},out var cross)&&
            Math.Abs(cross-(.5-5/Math.Sqrt(1800)))<1e-10,"swept relative trajectories catch a defender crossing between ticks");

        var evade=Copy(lane);var dodge=Copy(lane);var tie=Copy(lane);var halt=Copy(lane);
        File.WriteAllBytes(Path.Combine(output,"war-arrow.wxs"),Storage.Encode(lane));
        UntilEnd(lane,archer);
        var block=View(lane,archer).Rounds.Single();
        check(shot.Intercepted&&shot.Victims.SequenceEqual([shield])&&block.Intercepted&&!block.Miss&&
            block.AimedAt==mark&&block.Source==archer&&block.Target==shield&&block.Targets==1&&
            View(lane,shield).Reply.Loss>0&&View(lane,mark).Reply.Loss==0&&View(lane,next).Reply.Loss==0,
            "front defender intercepts a real arrow and protects the original enemy");
        check(shot.X<shot.AimX&&point==(shot.AimX,shot.AimY),"intercept stops the arrow early without dragging its aim");
        Replay(lane,14,"intercept");
        bool StepAside(World w,int id){
            var body=Body(w,id);
            return w.DodgeToward(w.Get(id)!,body.X,body.Y-70);
        }
        check(StepAside(evade,shield),"an intervening fighter can physically step out of the path");
        var midway=Copy(evade);midway.Advance(1);
        var behind=Copy(midway);
        Replay(midway,8,"loaded sidestep with a flying arrow");
        UntilEnd(evade,archer);
        check(View(evade,archer).Rounds.Single() is {Miss:false,Intercepted:false} through&&through.Target==mark&&
            View(evade,shield).Reply.Loss==0,"the same arrow continues to its original mark when the blocker leaves");
        check(StepAside(dodge,shield)&&StepAside(dodge,mark),"two defenders can move in the same tick");
        UntilEnd(dodge,archer);
        check(View(dodge,archer).Rounds.Single().Miss&&line.SideB.All(id=>View(dodge,id).Reply.Loss==0),
            "the same arrow misses if both defenders leave");
        // The two defenders leave, but a third enemy stands beyond the
        // original target. Even a focus change must not turn the flying arrow.
        Place(behind,next,96,0);
        check(StepAside(behind,mark),"the mark can sidestep after release");
        var flying=Body(behind,archer).Cast!;
        Order(behind,archer,shield);
        var replay=Copy(behind);
        UntilEnd(behind,archer);UntilEnd(replay,archer);
        check(flying.IsArrow&&flying.Intercepted&&flying.Victims.SequenceEqual([next])&&
            flying.AimedAt==mark&&(flying.AimX,flying.AimY)==point&&flying.X>Body(behind,mark).X&&
            View(behind,next).Reply.Loss>0&&View(behind,mark).Reply.Loss==0&&View(behind,shield).Reply.Loss==0&&
            Storage.Hash(behind)==Storage.Hash(replay),"the arrow continues past the vacated target and hits only the next enemy after reload");
        // Two bodies enter one swept segment. The farther one's id and roster
        // position are lower, so returning the first array match is wrong.
        tie.Advance(2);
        var moving=Body(tie,archer).Cast!;
        var start=moving.X-tie.Sites[line.Site].X;
        Place(tie,next,start+23,0);Place(tie,shield,start+10,0);
        tie.Advance(1);
        check(moving.Intercepted&&moving.Victims.SequenceEqual([shield])&&View(tie,next).Reply.Loss==0,
            "nearest contact wins when two bodies overlap one simulation segment");
        check(halt.StayDuel(View(halt,archer))!=null&&halt.ActiveDuels.Count==0&&halt.People.All(p=>p.Encounter==null),
            "truce drops all airborne threats and clears every combatant");
        Replay(halt,Month,"ceasefire in flight");

        // One talisman covers three distinct bodies. A fourth enemy stands
        // beyond the radius and an ally is inside the same impact circle.
        var area=Field(rules,2,4,true);var group=area.Campaigns.Single();
        int caster=group.SideA[0],friend=group.SideA[1],center=group.SideB[0];
        foreach(var d in area.ActiveDuels)if(d.First!=caster)d.Live!.A.Ready=area.Tick+28;
        Place(area,caster,-60,0);Place(area,center,60,0);Place(area,friend,-60,65);
        for(int i=1;i<4;i++)Place(area,group.SideB[i],10+i*45,72);
        Order(area,caster,center);
        var blast=FirstShot(area,caster);
        check(blast.Kind==CastKind.Ground&&blast.Blow.Move.Contains("爆炎符"),"real blast talisman creates one ground warning");
        var scatter=Copy(area);
        check(StepAside(scatter,center),"one enemy may evade an area warning independently");
        var surge=Body(scatter,caster).Cast!;
        scatter.Advance(surge.Release-scatter.Tick-1);
        var edgeX=surge.AimX-scatter.Sites[group.Site].X;
        var edgeY=(surge.AimY-scatter.Sites[group.Site].Y)/.6;
        Place(scatter,group.SideB[1],edgeX-21,edgeY);Place(scatter,group.SideB[2],edgeX+21,edgeY);
        var escape=scatter.Get(group.SideB[1])!;
        escape.Bag.AddPaper(Design.Escape,0,0);scatter.RefreshOffers(escape);
        scatter.Advance(1);
        check(surge.Victims.Length==2&&!surge.Victims.Contains(center)&&View(scatter,center).Reply.Loss==0&&
            View(scatter,escape.Id).Unit!.Escaped&&View(scatter,group.SideB[2]).Reply.Loss>0,
            "original target leaves, a different defender spends an escape seal and a third takes area damage");
        Replay(scatter,Month,"independent defences under one blast");
        area.Advance(blast.Release-area.Tick-1);
        var site=area.Sites[group.Site];double x=blast.AimX-site.X,y=(blast.AimY-site.Y)/.6;
        Place(area,center,x,y);Place(area,group.SideB[1],x,y+24);Place(area,group.SideB[2],x,y-24);
        Place(area,group.SideB[3],x+39,y);Place(area,friend,x-24,y);
        File.WriteAllBytes(Path.Combine(output,"war-blast.wxs"),Storage.Encode(area));
        var before=Copy(area);
        area.Advance(1);
        var victims=group.SideB.Take(3).ToHashSet();
        var hits=View(area,caster).Rounds.Where(r=>r.CastAt==blast.Start).ToArray();
        check(blast.Victims.Length==3&&victims.SetEquals(blast.Victims)&&hits.Length==3&&hits.All(r=>
            !r.Miss&&r.Source==caster&&r.Targets==3&&r.Tick==blast.Release)&&victims.SetEquals(hits.Select(r=>r.Target)),
            "one ground release registers three different enemy contacts on the same tick");
        check(victims.All(id=>View(area,id).Reply.Loss>0)&&View(area,friend).Reply.Loss==0&&
            View(area,group.SideB[3]).Reply.Loss==0,"three real damage recipients, no friendly fire or out-of-radius damage");
        check(!area.Get(caster)!.Bag.Papers.Any(p=>p.Kind==Design.Blast)&&before.Get(caster)!.Bag.Papers.Where(p=>p.Kind==Design.Blast).Sum(p=>p.Count)==1,
            "one talisman spent across multiple victims");
        before.Advance(1);
        check(Storage.Hash(before)==Storage.Hash(area),"reload immediately before a multi-target release reproduces every hit");
        Replay(area,Month*5,"area damage through settlement");
        var fire=Field(rules,1,6,rain:true);
        var circle=fire.Campaigns.Single();int mage=circle.SideA.Single();
        Place(fire,mage,-58,0);
        foreach(int id in circle.SideB){
            int index=circle.SideB.IndexOf(id);
            Body(fire,id).Ready=fire.Tick+25;
            Place(fire,id,index==0?50:36*(index-2),index==0?0:92);
            Order(fire,id,mage);
        }
        Order(fire,mage,circle.SideB[0]);
        double initial=fire.Get(mage)!.Spirit;
        var rain=FirstShot(fire,mage);
        check(rain.Blow.Move=="焚天火雨"&&rain.Kind==CastKind.Ground,"a cultivated mage prepares a real area spell");
        fire.Advance(rain.Release-fire.Tick-1);
        var origin=fire.Sites[circle.Site];var aim=(rain.AimX,rain.AimY);
        for(int i=0;i<6;i++){
            double radians=i*Math.PI/3;
            Place(fire,circle.SideB[i],rain.AimX-origin.X+32*Math.Cos(radians),(rain.AimY-origin.Y)/.6+32*Math.Sin(radians));
        }
        var mana=fire.PreviewSchool(fire.Get(mage)!)!.Value.Mana;
        fire.Advance(1);
        check((rain.AimX,rain.AimY)==aim&&rain.Victims.Length==6&&circle.SideB.All(id=>
            rain.Victims.Contains(id)&&View(fire,id).Reply.Loss>0)&&fire.Get(mage)!.Spirit==initial-mana,
            "fire rain hits six enemies without the talisman's cap and charges mana once");
        Replay(fire,Month,"fire rain with six simultaneous victims");

    }
}
