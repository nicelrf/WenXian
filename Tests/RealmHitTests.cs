using WenXian.Sim;
using static WenXian.Sim.World;

internal static class RealmHitTests {
    static (World Sim,Actor A,Actor B) Pair(Rules rules,int seed,int rank,int stage,int defender,string style,bool isolate=true){
        var w=new World(seed,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0},
            [Region.Generate(seed,0,129,129,pixels:Enumerable.Repeat((byte)Ground.Grass,129*129).ToArray())]);
        var a=w.SpawnOnLand();var b=w.SpawnOnLand();
        bool armed=style is "长弓" or "剑";
        w.PlanPath(a,armed?Discipline.Body:Discipline.Spell);
        for(int r=0;r<rank;r++)w.Promote(a,true);
        if(defender>0)w.PlanPath(b,Discipline.Spell);
        for(int r=0;r<defender;r++)w.Promote(b,true);
        a.Xp=(stage-1)*w.Need(a)/StageCount(rank);b.Xp=0;
        a.Until=b.Until=Year;a.Stones=b.Stones=500;
        a.X=a.FromX=a.ToX=0;b.X=b.FromX=b.ToX=style=="剑"?24+seed%27:68+seed%54;
        a.Y=a.FromY=a.ToY=b.Y=b.FromY=b.ToY=0;
        a.Bag.Papers.Clear();b.Bag.Papers.Clear();
        if(armed){
            a.Spirit=0;
            if(!w.AcquireWear(a,Armory.Weapon(rank,style=="长弓"?Armory.Bow:0),true))throw new Exception("兵器未装备");
        }else if(style=="落雷符"){
            a.Spirit=0;a.Bag.Gear[0].Ready=Month;a.Bag.AddPaper(Design.Thunder,0,0);
        }
        w.RefreshOffers(a);w.RefreshOffers(b);
        var d=w.Challenge(a,b,DuelMotive.Spar)??throw new Exception(w.DuelBlock(a,b,DuelMotive.Spar));
        if(isolate){d.Live!.A.Ready=1;d.Live.B.Ready=d.Live.Deadline;}
        return (w,a,b);
    }

    public static void Run(Rules rules,Action<bool,string> check){
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        var (sim,source,target)=Pair(rules,41,3,1,0,"法术");
        sim.Config["evadeWill"]=100;
        sim.Advance(1);
        var shot=source.Encounter!.Live!.A.Cast!;
        check(shot.Presses&&!shot.Predicted&&sim.PressureChance(target,source)==0&&
            sim.DodgeBlock(target).Contains("境界压制")&&!sim.DodgeToward(target,110,65),"元婴压制炼气，禁止指引闪身，反向无压制");
        var again=Copy(sim);
        sim.Advance(shot.Release+1-sim.Tick);again.Advance(sim.Tick-again.Tick);
        check(shot.Power>0&&shot.Resolved==0&&Storage.Hash(sim)==Storage.Hash(again),"蓄势读回后保持相同弹道与压制状态");
        var flight=Copy(sim);
        sim.Advance(shot.End-sim.Tick);again.Advance(sim.Tick-again.Tick);flight.Advance(sim.Tick-flight.Tick);
        check(!shot.Miss&&!shot.Evaded&&shot.Blow.Loss>0&&Storage.Hash(sim)==Storage.Hash(again)&&
            Storage.Hash(sim)==Storage.Hash(flight),"百分百闪身意愿也须通过境界判定，飞行中存读续推一致");

        var (minor,high,low)=Pair(rules,42,0,1,0,"法术");
        int[] chances=Enumerable.Range(1,10).Select(layer=>{
            high.Xp=(layer-.5)*minor.Need(high)/10;return minor.PressureChance(high,low);
        }).ToArray();
        check(chances[0]==0&&chances[1]==75&&chances[2]==94&&chances.Skip(3).All(n=>n==95)&&
            minor.PressureChance(low,high)==0,"炼气各层按小境处理，低打高没有加成");
        minor.Promote(low,true);
        check(minor.PressureChance(low,high)==95,"筑基前期对炼气圆满按大境处理");
        var (off,upper,lower)=Pair(rules,41,3,1,0,"法术");
        off.Apply(rules,new(off.Config){["rankPressure"]=0,["stagePressure"]=0,["evadeWill"]=100});
        off.Advance(1);
        check(!upper.Encounter!.Live!.A.Cast!.Presses&&off.DodgeToward(lower,109,80),"关闭压制后仍能正常闪身");

        foreach(bool aimed in new[]{false,true}){
            var (w,actor,mark)=Pair(rules,43,3,1,0,"长弓");
            if(!w.Possess(actor))throw new Exception(w.PossessionNote);
            int slot=Array.IndexOf(w.PlayerAttacks(actor),actor.UsableWeapon!.Name);
            string result=w.PlayerStrike(actor,aimed?109:0,aimed?0:90,slot);
            if(result!="")throw new Exception(result);
            w.Advance(1);
            var arrow=actor.Encounter!.Live!.A.Cast!;
            check(arrow.Presses&&arrow.Manual&&w.DodgeBlock(mark).Contains("境界压制")==aimed,"手动射向与压制范围一致 · "+aimed);
            w.Advance(arrow.End-w.Tick);
            check(arrow.Miss!=aimed,"手动射偏不会转向补中，射准仍按实际接触结算 · "+aimed);
        }
    }

    public static void Survey(Rules rules,Action<bool,string> check,string output,int runs){
        if(runs<=0)throw new ArgumentOutOfRangeException(nameof(runs));
        using var csv=new StreamWriter(Path.Combine(output,"hits.csv"));
        csv.WriteLine("attacker,target,style,seed,move,cast,launch,contact,pressed,miss,dodged");
        foreach(string style in new[]{"法术","长弓","剑","落雷符"}){
            int same=0;
            foreach(var (rank,stage,defender) in new[]{(1,1,1),(1,2,1),(2,1,1),(1,1,0),(3,1,0)}){
                int missed=0,dodged=0,pressed=0;
                string pair=RealmName(rank,stage)+" → "+RealmName(defender,1);
                for(int seed=41;seed<41+runs;seed++){
                    var (w,a,b)=Pair(rules,seed,rank,stage,defender,style);
                    var d=a.Encounter!;
                    for(int i=0;i<55&&d.Rounds.Count==0&&a.Encounter!=null;i++)w.Advance(1);
                    if(d.Rounds.Count==0||d.Rounds[0].SecondLeads||d.Live!.A.Cast is not {} cast)
                        throw new Exception($"未按预期出招 {pair} {style} {seed}");
                    var h=d.Rounds[0];
                    if(cast.Presses)pressed++;
                    if(h.Miss)missed++;
                    if(h.Dodged)dodged++;
                    csv.WriteLine($"{w.RealmName(a)},{w.RealmName(b)},{style},{seed},{h.Attack.Move},{h.CastAt},{h.Launched},{h.Tick},{cast.Presses},{h.Miss},{h.Dodged}");
                }
                if(rank==defender&&stage==1)same=missed;
                string note=$"{style} {pair} · 出招 {runs}，压制 {pressed}，落空 {missed}（含闪避 {dodged}），落空率 {100d*missed/runs:F2}%";
                check(runs<256||((rank-defender) switch{
                    0=>stage==1?pressed==0&&same>0:missed*2<same,
                    1=>missed>0&&missed*10<runs,
                    _=>missed==0
                }),note);
            }
        }
        // Let both fighters choose their timing in these bouts. Count all
        // strikes by the challenger, including counterattacks and follow-ups.
        using var exchanges=new StreamWriter(Path.Combine(output,"exchanges.csv"));
        exchanges.WriteLine("attacker,target,style,seed,move,cast,launch,contact,miss,dodged");
        double baseRate=0;
        foreach(var (rank,stage,defender) in new[]{(1,1,1),(1,2,1),(2,1,1),(1,1,0),(3,1,0)}){
            int total=0,missed=0,dodged=0;
            for(int i=0;i<runs;i++){
                string style=(i%4) switch{0=>"法术",1=>"长弓",2=>"剑",_=>"落雷符"};
                int seed=41+i;
                var (w,a,b)=Pair(rules,seed,rank,stage,defender,style,false);
                var result=BattleClock.Finish(w,a.Encounter!);
                foreach(var h in result.Rounds){
                    if(h.SecondLeads)continue;
                    total++;if(h.Miss)missed++;if(h.Dodged)dodged++;
                    exchanges.WriteLine($"{w.RealmName(a)},{w.RealmName(b)},{style},{seed},{h.Attack.Move},{h.CastAt},{h.Launched},{h.Tick},{h.Miss},{h.Dodged}");
                }
            }
            string pair=RealmName(rank,stage)+" → "+RealmName(defender,1);
            double rate=100d*missed/total;
            if(rank==defender&&stage==1)baseRate=rate;
            check(total>0&&(runs<256||((rank-defender) switch{
                0=>stage==1?rate is >0 and <100:rate<baseRate*.5,
                1=>rate is >0 and <10,
                _=>missed==0
            })),$"双方自由出招 {pair} · {runs} 场，出招 {total}，落空 {missed}（含闪避 {dodged}），落空率 {rate:F2}%");
        }
    }
}
