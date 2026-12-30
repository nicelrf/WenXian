using static WenXian.Sim.DuelMotive;
namespace WenXian.Sim;

public sealed partial class World {
    internal static void TestSpellSeals(Rules rules,Action<bool,string> check){
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        World Pair(bool manual){
            var w=new World(3871,0,rules,new(rules.Default){
                ["evadeWill"]=0,["visitors"]=0,["duelForce"]=1,["raidKill"]=0,["risk"]=0,["concede"]=0
            });
            var a=w.SpawnOnLand();var b=w.SpawnOnLand();
            a.Until=b.Until=Year;a.X=a.FromX=a.ToX=0;b.X=b.FromX=b.ToX=85;
            a.Y=a.FromY=a.ToY=b.Y=b.FromY=b.ToY=0;
            w.PlanPath(a,Discipline.Spell);w.Promote(a,true);
            a.Bag.Papers.Clear();b.Bag.Papers.Clear();w.RefreshOffers(a);w.RefreshOffers(b);
            if(manual&&!w.Possess(a))throw new Exception(w.PossessionNote);
            if(w.Challenge(a,b,Wealth)==null)throw new Exception("无法开始施法对照");
            var f=a.Encounter!.Live!;f.A.Ready=1;f.B.Ready=50;
            return w;
        }
        foreach(bool manual in new[]{false,true}){
            var w=Pair(manual);var p=w.Get(1)!;var other=w.Get(2)!;
            var d=p.Encounter!;var f=d.Live!;
            // Hold the combatants in place, accelerate cooldowns and isolate the
            // actual StartCast/Launch pair from movement, damage and death.
            for(int i=1;i<=21;i++){
                w.Tick++;p.Spirit=w.Stats(p).Spirit;f.A.Ready=w.Tick;f.A.Cast=null;
                if(manual&&w.PlayerStrike(p,85,0)!="")throw new Exception("未能手动排招");
                w.StartCast(d,p,f.A,f.B,other);
                var c=f.A.Cast??throw new Exception("没有蓄势 "+p.Why);
                int expected=(i-1)%10+1;
                if(c.SpellForm!=expected||p.LastSpellForm!=(i==1?0:(i-2)%10+1)||
                   other.LastSpellForm!=0||c.Manual!=manual||c.Release-c.Start is not (3 or 4))
                    throw new Exception("循环次序、前摇或旁人状态异常 "+i);
                w.Tick=c.Release;w.Launch(d,p,f.A);
                if(c.Power<=0||p.LastSpellForm!=expected)throw new Exception("施法未生效 "+i);
            }
            check(true,(manual?"附身":"自主")+"同一法术连续 21 次，顺序两轮后从第一式开始");
        }
        {
            var w=Pair(false);var p=w.Get(1)!;p.LastSpellForm=9;
            w.Advance(1);
            var saved=Copy(w);var p2=saved.Get(1)!;
            var cast=p2.Encounter!.Live!.A.Cast!;
            check(cast.SpellForm==10&&p2.LastSpellForm==9&&Storage.Hash(w)==Storage.Hash(saved),
                "第十式蓄势中保存读回，施法序号未提前改变");
            saved.Advance(cast.Release-saved.Tick);
            var after=Copy(saved);
            check(cast.Power>0&&after.Get(1)!.LastSpellForm==10&&after.Get(1)!.SpellFormFor(0)==1&&
                  after.Get(1)!.Encounter!.Live!.A.Cast!.SpellForm==10,"出手后招式保持，读回后下次接第一式");
            saved.Advance(3);after.Advance(3);
            check(Storage.Hash(saved)==Storage.Hash(after),"读回续推结果一致");
            p.Spirit=0;w.Advance(cast.Release-w.Tick);
            check(p.LastSpellForm==9&&p.Encounter!.Live!.A.Cast==null,"灵力不足导致施法中止，不消耗动作");
        }
        {
            var w=Pair(false);var p=w.Get(1)!;p.Spirit=0;p.LastSpellForm=6;
            w.Advance(1);var cast=p.Encounter!.Live!.A.Cast!;
            w.Advance(cast.Release-w.Tick);
            check(cast.Power>0&&cast.SourceLaw==null&&cast.SpellForm==0&&p.LastSpellForm==6&&
                w.Get(2)!.SpellFormFor(0)==0,"法器和其他流派不占用法修动作");
        }
    }
}