using WenXian.Sim;
using static WenXian.Sim.World;

static class BowTests {
    static bool Near(double a,double b)=>Math.Abs(a-b)<=1e-9*Math.Max(1,Math.Abs(b));

    // A same-realm spell cultivator with no spirit, ward or armour still has a needle
    // for a legal spar. Delay that attack to isolate just the first incoming arrow.
    static (World World,Duel Duel,Actor Archer,Actor Target) Pair(Rules rules,Pattern bow,DuelMotive motive,double x,double y){
        var w=new World(418,0,rules,new(rules.Default){
            ["evadeWill"]=0,["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,
            ["insight"]=0,["findWear"]=0,["duelForce"]=1,["strikeSpread"]=25
        });
        Actor Fighter(Discipline path,double px,double py){
            var p=w.SpawnOnLand();p.Until=Year;p.Stones=500;
            w.PlanPath(p,path);
            for(int i=0;i<bow.Rank;i++)w.Promote(p,true);
            p.X=p.FromX=p.ToX=px;p.Y=p.FromY=p.ToY=py;
            p.Spirit=0;p.Bag.Papers.Clear();w.RefreshOffers(p);
            return p;
        }
        var a=Fighter(Discipline.Body,0,0);
        var b=Fighter(Discipline.Spell,x,y);
        if(!w.AcquireWear(a,bow,true))throw new Exception(bow.Name+" equip");
        var d=w.Challenge(a,b,motive)??throw new Exception(w.DuelBlock(a,b,motive));
        d.Live!.A.Ready=w.Tick+1;d.Live.B.Ready=d.Live.Deadline;
        return (w,d,a,b);
    }

    public static void Run(Rules rules,Action<bool,string> check,string output){
        var bows=Armory.All.Where(p=>p.Slot==BodySlot.Weapon&&p.Style==Armory.Bow).ToArray();
        var specs=bows.Select(BowSpec.For).ToArray();
        check(bows.Length==17&&bows.Single(p=>p.Myth).Name=="金乌逐日弓"&&
            Enumerable.Range(1,4).All(r=>bows.Count(p=>p.Rank==r&&!p.Myth)==4)&&
            specs.All(s=>s.DrawTicks==8)&&BowSpec.LockTicks==3&&Near(BowSpec.LockSeconds,.3)&&
            specs.Select(s=>s.Range).Distinct().Count()==bows.Length&&
            specs.Select(s=>s.PowerPercent).Distinct().Count()==bows.Length,
            "17 bows share a 0.8 s draw and a 0.3 s locked bearing, with distinct ranges and power multipliers");
        var rows=new List<string>{"name,realm,focus,draw_seconds,draw_ticks,range,speed_per_tick,power_percent,"+
            "attack,opponent_hp,spar_power,spar_loss_fraction,wealth_swing_percent,wealth_power,wealth_loss_fraction,duel_force"};
        foreach(var bow in bows){
            var spec=BowSpec.For(bow);
            void Require(bool pass,string stage){
                if(!pass)throw new Exception($"{bow.Name}: {stage}");
            }
            Require(spec.DrawTicks>0&&Near(spec.Seconds*TickRate,spec.DrawTicks)&&spec.Speed>0&&spec.PowerPercent>0,"bow values");
            // At opposite limits of their walking radii neither fighter can close the gap.
            // Moving the target by a fraction of a unit isolates the inclusive range test.
            var edge=Pair(rules,bow,DuelMotive.Spar,spec.Range+.125,0);
            var live=edge.Duel.Live!;
            live.A.HomeX=live.A.X-225;live.B.HomeX=live.B.X+225;
            edge.World.Advance(1);
            Require(live.A.Cast==null&&live.B.X-live.A.X>spec.Range,"must not start outside range");
            live.B.X-=.125;live.B.HomeX-=.125;
            edge.World.Advance(1);
            Require(live.A.Cast is {IsArrow:true}&&live.B.X-live.A.X==spec.Range,"can draw at exact range");

            // Make the first lateral step land exactly on the lock tick. Only
            // that step may change the aim, never the three steps after it.
            var cross=Pair(rules,bow,DuelMotive.Spar,100,0);
            var sim=cross.World;var moving=cross.Duel.Live!;
            sim.Advance(1);
            var sight=moving.A.Cast!;
            sim.Advance(sight.Release-BowSpec.LockTicks-1-sim.Tick);
            var before=sight.AimY;
            Require(sim.DodgeToward(cross.Target,moving.B.X,moving.B.Y+60),"dodge before bearing lock");
            var adjusting=Storage.Decode(Storage.Encode(sim),rules);
            sim.Advance(1);
            Require(sight.AimY>before&&moving.B.Y>moving.B.PrevY&&sight.Release-sim.Tick==3,"last adjustment at release minus 0.3 s");
            var fixedPoint=(sight.AimX,sight.AimY);
            var locked=Storage.Decode(Storage.Encode(sim),rules);
            while(sim.Tick<sight.End){
                sim.Advance(1);
                Require((sight.AimX,sight.AimY)==fixedPoint,"lock survives lateral movement through release and flight");
            }
            Require(cross.Duel.Rounds.First() is {Dodged:true,Miss:true,Attack.Loss:0},"continuing sideways exits the locked lane");
            foreach(var copy in new[]{adjusting,locked}){
                copy.Advance(sim.Tick-copy.Tick);
                Require(Storage.Hash(copy)==Storage.Hash(sim),"restore before or on bearing lock");
            }

            // 3-4-5 diagonal after accounting for the map's 0.6 vertical scale.
            var gap=spec.Range*.72;
            var (w,d,a,b)=Pair(rules,bow,DuelMotive.Spar,gap*.8,gap*.36);
            double attack=w.FightingStats(a).Damage,basePower=attack*spec.PowerPercent/100d,hp=w.Stats(b).Health;
            var preview=w.PreviewStrike(a);
            Require(preview.Name==bow.Name&&Near(preview.Power,basePower),"preview power");
            w.Advance(1);
            var shot=d.Live!.A.Cast??throw new Exception(bow.Name+" missing draw");
            Require(shot.IsArrow&&shot.Kind==CastKind.Bolt&&shot.Reach==spec.Range&&shot.Release-shot.Start==spec.DrawTicks&&
                shot.Blow.Move==bow.Name&&shot.Start==w.Tick&&w.DodgeBlock(a)!="","bow schedule");
            w.Advance(spec.DrawTicks-1);
            Require(shot.Power==0&&shot.X==shot.FromX&&shot.Y==shot.FromY&&d.Rounds.Count==0,"no damage or motion while drawing");
            var draw=Storage.Decode(Storage.Encode(w),rules);
            if(bow.Myth){
                bool Rejected(Action<SkillCast> tamper){
                    var copy=Storage.Decode(Storage.Encode(w),rules);
                    tamper(copy.ActiveDuels.Single().Live!.A.Cast!);
                    try{Storage.Decode(Storage.Encode(copy),rules);return false;}
                    catch(InvalidDataException){return true;}
                }
                Require(Rejected(s=>s.Reach++)&&Rejected(s=>s.AimY++)&&Rejected(s=>s.End++)&&
                    Rejected(s=>{s.Release++;s.End++;}),"reject altered range, endpoint, flight or draw duration");
            }
            w.Advance(1);
            Require(w.Tick==shot.Release&&shot.Blow.Swing==0&&Near(shot.Power,basePower)&&shot.Resolved==0&&
                d.Rounds.Count==0&&a.Spirit==0&&w.DodgeBlock(a)=="","release without mana or early impact");
            var side=Storage.Decode(Storage.Encode(w),rules);
            var lane=side.ActiveDuels.Single();
            var arrow=lane.Live!.A.Cast!;
            var target=lane.Live.B;
            Require(side.DodgeToward(side.Get(b.Id)!,target.X-60,target.Y+48),"post-release dodge");
            var aim=(shot.AimX,shot.AimY);
            Require(Near(shot.AimX-shot.FromX,spec.Range*.8)&&Near(shot.AimY-shot.FromY,spec.Range*.36)&&
                shot.End-shot.Release==spec.FlightTicks&&Near(spec.Speed*spec.FlightTicks,spec.Range),"flight length and duration");
            side.Advance(1);
            Require(arrow.Resolved==0&&arrow.X>shot.FromX&&target.Y>target.PrevY,"target and arrow both moved");
            var flight=Storage.Decode(Storage.Encode(side),rules);
            while(side.Tick<=shot.End){
                double t=(side.Tick-shot.Release)/(double)(shot.End-shot.Release);
                Require((arrow.AimX,arrow.AimY)==aim&&Near(arrow.X,shot.FromX+t*(shot.AimX-shot.FromX))&&
                    Near(arrow.Y,shot.FromY+t*(shot.AimY-shot.FromY)),"unchanged straight flight after target moved");
                if(side.Tick==shot.End)break;
                side.Advance(1);
            }
            Require(arrow.Resolved==shot.End&&lane.Rounds.Single() is {Miss:true,Dodged:true,Attack.Loss:0},"sidestep clears the entire trajectory");
            flight.Advance(side.Tick-flight.Tick);
            Require(Storage.Hash(flight)==Storage.Hash(side),"reload in flight");
            // A dash along the same line grants no immunity.
            var forward=Storage.Decode(Storage.Encode(w),rules);
            var rush=forward.ActiveDuels.Single();
            Require(forward.DodgeToward(forward.Get(b.Id)!,shot.FromX,shot.FromY),"step into arrow");
            forward.Advance(shot.End-forward.Tick);
            Require(rush.Rounds.First() is {Miss:false,Attack.Loss:>0},"forward dodge still takes damage");
            while(shot.Resolved==0&&w.Tick<shot.End)w.Advance(1);
            var hit=d.Rounds.Single();
            Require(!hit.Miss&&hit.Launched-hit.CastAt==spec.DrawTicks&&Near(hit.Attack.Loss,basePower/hp)&&
                hit.Tick<shot.End&&a.Spirit==0,"same arrow hits a target that stays on the line");
            draw.Advance(w.Tick-draw.Tick);
            Require(Storage.Hash(draw)==Storage.Hash(w),"reload during draw");

            foreach(var (counter,follow) in new[]{(false,false),(true,false),(false,true)}){
                var battle=Pair(rules,bow,DuelMotive.Wealth,gap*.8,gap*.36);
                var body=battle.Duel.Live!.A;
                if(counter)body.CounterUntil=battle.World.Tick+1;
                if(follow)body.FollowUntil=battle.World.Tick+1;
                battle.World.Advance(1);
                var strike=body.Cast??throw new Exception(bow.Name+" missing attack");
                Require(strike.Counter==counter&&strike.FollowUp==follow&&strike.Release-strike.Start==spec.DrawTicks,"full draw even on counter or follow-up");
                battle.World.Advance(strike.End-battle.World.Tick);
                var result=battle.Duel.Rounds.First().Attack;
                double power=basePower*(1+result.Swing/100d)*(follow?.72:1);
                Require(Near(strike.Power,power)&&Near(result.Loss,power/hp)&&battle.Archer.Spirit==0,"real damage after swing and follow-up");
                if(!counter&&!follow){
                    string label=$"{bow.Name},{Lore.Ranks[bow.Rank]},{Armory.Focuses[(int)bow.Focus]}";
                    string stats=FormattableString.Invariant($"{spec.Seconds:F1},{spec.DrawTicks},{spec.Range},{spec.Speed},{spec.PowerPercent}");
                    rows.Add(FormattableString.Invariant($"{label},{stats},{attack:R},{hp:R},{shot.Power:R},{hit.Attack.Loss:R},{result.Swing},{strike.Power:R},{result.Loss:R},{w.I("duelForce")}"));
                }
            }
            check(true,bow.Name+" range boundary, charge, direct hit, dodge, draw/flight reload, counter and follow-up");
        }
        File.WriteAllLines(Path.Combine(output,"bows.csv"),rows,new System.Text.UTF8Encoding(true));
    }
}
