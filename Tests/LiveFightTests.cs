using WenXian.Sim;
using static WenXian.Sim.World;

internal static class LiveFightTests {
    public static void Run(Rules rules,Action<bool,string> check,string output){
        World DuelWorld(bool auto=false,bool thunder=false,bool opposed=false,int seed=3871){
            var w=new World(seed,0,rules,new(rules.Default){
                ["evadeWill"]=auto?100:0,["visitors"]=0,["duelForce"]=1,["raidKill"]=0,["risk"]=0,["concede"]=0
            },[Region.Generate(seed,0,129,129,pixels:Enumerable.Repeat((byte)Ground.Grass,129*129).ToArray())]);
            var a=w.SpawnOnLand();var b=w.SpawnOnLand();
            a.Until=b.Until=Year;
            a.X=a.ToX=a.FromX=0;b.X=b.ToX=b.FromX=114;
            a.Y=a.ToY=a.FromY=b.Y=b.ToY=b.FromY=0;
            a.Bag.Papers.Clear();b.Bag.Papers.Clear();
            if(thunder){a.Bag.Gear[0].Ready=Month;a.Bag.AddPaper(Design.Thunder,0,0);}
            if(!opposed){b.Bag.Gear[0].Ready=Month;b.Bag.AddPaper(Design.Iron,0,0);}
            w.RefreshOffers(a);w.RefreshOffers(b);
            if(w.Challenge(a,b,DuelMotive.Wealth)==null)throw new Exception("fixture not ready");
            return w;
        }
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Bad(World w){try{Copy(w);return false;}catch(InvalidDataException){return true;}}
        Duel DuelOf(World w)=>w.ActiveDuels.FirstOrDefault()??w.Duels.Single();
        SkillCast? Shot(World w)=>DuelOf(w).Live?.A.Cast;
        DuelRound FirstResult(World w){
            for(int i=0;i<40&&DuelOf(w).Rounds.Count==0;i++)w.Advance(1);
            return DuelOf(w).Rounds[0];
        }
        var sim=DuelWorld();
        while(Shot(sim)==null)sim.Advance(1);
        var cast=Shot(sim)!;
        check(cast.Blow.Move=="玄铁针"&&cast.Kind==CastKind.Bolt&&cast.AimX==114&&cast.End>cast.Release&&
            DuelOf(sim).Rounds.Count==0&&sim.Get(1)!.Bag.Gear[0].Charge==100,"wind-up predicts a point without charging or damaging");
        var cancel=Copy(sim);
        check(cancel.StayDuel(DuelOf(cancel))!=null&&cancel.Get(1)!.Bag.Gear[0].Charge==100&&cancel.Duels.Single().Rounds.Count==0,
            "cancel before release leaves the needle unused");
        sim.Advance(cast.Release-sim.Tick);
        check(sim.Get(1)!.Bag.Gear[0].Charge==75&&DuelOf(sim).Rounds.Count==0,"pay once on release before contact");
        var stationary=Copy(sim);var side=Copy(sim);var inward=Copy(sim);var stopped=Copy(sim);
        File.WriteAllBytes(Path.Combine(output,"needle.wxs"),Storage.Encode(sim));
        var target=side.Get(2)!;
        var pos=side.Where(target);var initial=Shot(side)!;
        check(side.DodgeToward(target,114,80)&&side.Where(target)==pos&&!side.DodgeToward(target,0,0)&&
              initial.AimX==114&&initial.AimY==0,"paused lateral instruction keeps target and projectile still, respects cooldown");
        check(inward.DodgeToward(inward.Get(2)!,0,0),"directed step into the shot is permitted");
        var savedStep=Copy(side);
        var body=DuelOf(side).Live!.B;
        double travelled=body.RunPixels;
        for(int i=0;i<2;i++){
            side.Advance(1);
            double dx=body.X-body.PrevX,dy=2*(body.Y-body.PrevY);
            travelled+=Math.Sqrt(dx*dx+dy*dy);
        }
        check(travelled>0&&Math.Abs(travelled-body.RunPixels)<1e-8,"duel footwork accumulates the actual dodge distance");
        check(side.Where(target).Y>8&&side.Where(target).X==114&&Shot(side)!.Y==0&&Shot(side)!.X is >0 and <114,
            "body crosses the old aim line while the needle continues straight");
        var flight=Copy(side);
        check(stopped.StayDuel(DuelOf(stopped))!=null&&stopped.Get(1)!.Bag.Gear[0].Charge==75&&
            stopped.Get(2)!.Bag.Papers.Any(p=>p.Kind==Design.Iron),"ceasefire after release keeps actual expenses and stops the incoming projectile");
        var one=FirstResult(stationary);var two=FirstResult(side);var three=FirstResult(inward);
        Console.WriteLine($"needle @ {cast.Start} released {cast.Release} aim ({cast.AimX:f1},{cast.AimY:f1})");
        foreach(var ev in new[]{one,two,three})
            Console.WriteLine($"  tick {ev.Tick} end ({ev.ImpactX:f1},{ev.ImpactY:f1}) opponent ({ev.TargetX:f1},{ev.TargetY:f1}) miss {ev.Miss} loss {ev.Attack.Loss:p2} guard {ev.Attack.Guard}");
        check(!one.Miss&&one.Attack.Guard.Contains("金刚符")&&!stationary.Get(2)!.Bag.Papers.Any(p=>p.Kind==Design.Iron),
            "standing on the line triggers a real defence");
        check(two.Miss&&two.Dodged&&two.Attack.Loss==0&&two.ImpactY==0&&Math.Abs(two.TargetY)>10&&
              side.Get(2)!.Bag.Papers.Any(p=>p.Kind==Design.Iron),"same projectile misses a sidestep without consuming defensive items");
        check(!three.Miss&&three.Tick<one.Tick&&three.ImpactX<one.ImpactX,"moving into the path gets hit earlier, no invincibility frames");
        flight.Advance(side.Tick-flight.Tick);savedStep.Advance(side.Tick-savedStep.Tick);
        check(Storage.Hash(side)==Storage.Hash(savedStep)&&Storage.Hash(side)==Storage.Hash(flight),"restore a queued sidestep and restore a moving shot identically");
        var corrupt=Copy(sim);Shot(corrupt)!.X+=99;
        check(Bad(corrupt),"reject corrupt flight position");
        var auto=DuelWorld(true);
        check(FirstResult(auto) is {Miss:true,Dodged:true},"AI evades incoming fire by moving without a player command");
        var area=DuelWorld(false,true);
        while(Shot(area)==null)area.Advance(1);
        var baseArea=Copy(area);
        check(area.DodgeToward(area.Get(2)!,114,-90)&&FirstResult(area) is {Kind:CastKind.Ground,Miss:true}&&
            !FirstResult(baseArea).Miss,"lightning strikes the original patch after the target leaves it");
        var crossing=new SkillCast{PrevX=0,PrevY=0,X=50,Y=0,Radius=3,Kind=CastKind.Bolt};
        check(World.Touches(crossing,new(){PrevX=25,X=25,PrevY=-20,Y=20},out var t)&&t==.5,
            "continuous collision catches a fast crossing between frames");
        crossing.Kind=CastKind.Melee;
        check(World.Touches(crossing,new(){X=24,Y=1},out _)&&!World.Touches(crossing,new(){X=24,Y=10},out _)&&
            !World.Touches(crossing,new(){X=60,Y=0},out _),"melee reaches its forward path only, with finite range");
        bool simultaneous=false;
        for(int seed=1;seed<=60&&!simultaneous;seed++){
            var duel=DuelWorld(false,false,true,seed);
            var row=FirstResult(duel);var events=DuelOf(duel).Rounds;
            simultaneous=events.Count==2&&row.Tick==events[1].Tick&&row.SecondLeads!=events[1].SecondLeads;
        }
        check(simultaneous,"both attacks can land on exactly the same simulation tick");
        RealmHitTests.Run(rules,check);
    }
}
