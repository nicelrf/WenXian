using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class Actor {
    public int Demon,HauntedMonths,QuietMonths;
}
public sealed partial class World {
    const int MaxDemon=10;
    static bool ForsakesBonds(Actor p)=>p.Demon==MaxDemon;
    public static bool Solitary(Actor a)=>a.Devil||ForsakesBonds(a);
    static bool NeedsCompany(Work k)=>k is Talk or Seek or Teach or Learn or Visit or Aid or Keep or Summon or Plea or Invite or Court or Raise;

    // Cancel the social purpose, never teleport a walker or rebuild a live
    // crossing. Finish just the current leg, then take a fresh decision.
    static void WalkAlone(Actor p,string why){
        p.Act=Away;p.Focus=p.Target;p.VisitWho=0;p.Concern="";
        p.Why=why+"，独自走到前方落脚";
    }
    void LeaveCompany(Actor a){
        CancelDate(a);a.CallingOn=0;a.MarketVisit=false;
        if(a.Party!=null)LeaveOuting(a);
        if(Fairs.Find(f=>!f.Open&&f.Host==a.Id) is {} pending)EndFair(pending);
        for(int i=Outings.Count-1;i>=0;i--){
            var o=Outings[i];
            if(o.Stage==OutingStage.Letters&&o.Asked.Remove(a.Id)&&o.Asked.Count==0)
                Disband(o,a.Name+"不愿同行，改日再聚");
        }
        if(a.Plan is {} plan)BreakPromise(plan,a,a.Name+"心魔缠身，暂不见人");
        foreach(int id in a.Pupils)if(Get(id) is {Invitation:{Extra:true} extra} pupil&&extra.Host==a.Id){
            pupil.Invitation=null;
            if(pupil.Moving)WalkAlone(pupil,"师父已撤回召令");
        }
        if(Get(a.Mind.Rescuer) is {Act:Aid,Moving:true} helper&&helper.VisitWho==a.Id)
            WalkAlone(helper,a.Name+"已撤回求援");
        if(a.Act==Aid&&Get(a.VisitWho) is {} patient&&patient.Mind.Rescuer==a.Id)patient.Mind.Rescuer=0;
        ReleaseAppeal(a);a.Mind.Rescuer=0;
        if(!NeedsCompany(a.Act)||a.Encounter!=null||a.BusyField)return;
        if(a.Moving){WalkAlone(a,"心魔缠身，不愿与人同行");return;}
        if(a.Act is Teach or Learn&&Get(a.Focus) is {} other&&other.Focus==a.Id)
            Halt(other,"对方心魔缠身，授业中断");
        a.VisitWho=0;
        Halt(a,"心魔缠身，暂且独处");
    }
    // Losing restraint during robbery doesn't rewrite the family tree or
    // change how a relative on the other side feels about the attacker.
    static int RobberyAffinity(Actor p,int id)=>ForsakesBonds(p)?Math.Min(0,p.Affinity(id)):p.Affinity(id);
    public int HarmChance(Actor a)=>a.Demon*I("harmChance");
    public int DemonCooldown(int layer)=>(coolMonths[(int)Malice]*(11-Math.Max(1,layer))+9)/10;
    internal void Haunt(Actor a,int count,string cause){
        if(a.Child)return;
        int old=a.Demon;
        a.Demon=Math.Clamp(old+count,0,MaxDemon);
        a.HauntedMonths=a.QuietMonths=0;
        if(old==a.Demon)return;
        if(a.Demon==MaxDemon&&!a.Devil)LeaveCompany(a);
        int key=(int)Malice;
        if(a.Demon==0){
            a.Mind.Ready[key]=0;
            if(a.Act==Malice)Set(a,Rest,Math.Max(1,a.Until-Tick),"压下杂念，暂且休息");
            FactOf(a,Deed.Obsession,cause+"，识海中的心魔消散",tag:FactTag.Milestone);
            React(a,VoiceTopic.Released);
            return;
        }
        if(a.Mind.Ready[key]>Tick&&a.Demon>old)
            a.Mind.Ready[key]=Math.Max(Tick,a.Mind.Ready[key]-(DemonCooldown(old)-DemonCooldown(a.Demon))*Month);
        FactOf(a,Deed.Obsession,cause+(old==0?"，心魔初生":count>0?"，心魔加深":"，心魔渐退")+$"（{a.Demon} 层）",
            personal:old>0,tag:old==0||a.Demon==MaxDemon?FactTag.Milestone:FactTag.Routine);
        if(old==0)React(a,"这念头隔些日子便回来，已经不像寻常烦恼。",ThoughtKind.TurningPoint);
    }
    void TendMind(Actor a){
        bool quiet=a.Act==Calm&&!a.Devil;
        if(!quiet&&(a.Devil||a.Stress>70||a.Mood<=-30||a.DarkPath&&a.Stress>C("releaseStress"))){
            a.QuietMonths=0;
            if(++a.HauntedMonths>=I("demonMonths"))Haunt(a,1,a.Mood<=-30?"积怨日久":"心神久受煎熬");
        }else{
            a.HauntedMonths=0;
            if(quiet||a.Stress<=C("releaseStress")&&a.Mood>=-19){
                a.QuietMonths+=quiet?3:1;
                if(a.QuietMonths>=I("purifyMonths"))Haunt(a,-1,quiet?"静心自省":"心境安定");
            }else a.QuietMonths=0;
        }
    }
    // Choose only at execution. The inspector and history never draw targets or consume RNG.
    void YieldToMalice(Actor a,MindFrame f){
        Actor? victim=null;
        if(Chance(HarmChance(a))){
            var here=Local[a.Site];
            int start=Pick(here.Count);
            for(int n=0;n<here.Count;n++){
                var b=here[(start+n)%here.Count];
                if(a==b||b.Site!=a.Site||b.Act is not (Rest or Meditate)||!Free(b)||b.Plan!=null||
                   b.Mind.Interrupted||b.Until<=Tick||b.End<=Tick)continue;
                victim=b;break;
            }
        }
        string why;
        if(victim is {} p){
            if(C("raidRate")>0&&p.Stones>a.Stones&&HasRansom(p)&&(ForsakesBonds(a)||!ImmediateKin(a,p.Id))&&a.DuelReady<=Tick&&p.DuelReady<=Tick&&
                TemperedRoll(a,"raidRate",0)&&
                Fight(a,p,DuelMotive.Wealth,false) is {} fight){
                f.Motive="心魔作祟，向"+p.Name+"争财，"+fight.Verdict;
                if(Get(a.Id)!=a)return;
                FactOf(a,Deed.Malice,f.Motive,p.Id,personal:true);
                if(!fight.Ongoing&&a.Act!=Heal)Set(a,Malice,Month,f.Motive);
                Reward(a,Malice);return;
            }
            why=KitAssault(a,p);
        }else{
            string thought=a.Demon switch{
                >=7=>"若能毁了旁人的道途，或许我心里就能痛快些。",
                >=4=>"旁人凭什么先我一步？真想夺走他们的机缘。",
                _=>"若他们也尝过我的苦楚，还能这般从容么？"
            };
            why=$"心魔 {a.Demon} 层，邪念丛生，未曾出手";
            // An unacted impulse on the same tick must not erase the setback
            // which caused it. The biography records the incident, not a quote.
            if(PastOf(a).Failures>0)Think(a,VoiceTopic.Haunted);
            else Think(a,thought);
            FactOf(a,Deed.Malice,why,personal:true);
        }
        f.Motive=why;
        if(a.Encounter==null)Set(a,Malice,Month,why);
        Reward(a,Malice);
    }
}
