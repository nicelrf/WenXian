using static WenXian.Sim.Lore;

namespace WenXian.Sim;

public readonly record struct Choices(double Sit,double Talk,double Near,double Far,double Walk)
{
    public double Total=>Sit+Talk+Near+Far+Walk;
}

public sealed partial class World
{
    // Stable per-person variation. Upgrading a volume consumes no simulation rolls.
    public static bool Female(int seed,int id)=>IdentityRoll(seed,id,1)%2==0;
    public static uint IdentityRoll(int seed,int id,int channel){
        unchecked{
            uint x=(uint)seed*0x85ebca6bu^(uint)id*0x9e3779b9u^(uint)channel*0x27d4eb2du;
            x=(x^(x>>16))*0x7feb352du;
            x=(x^(x>>15))*0x846ca68bu;
            return x^(x>>16);
        }
    }
    long MemorySpan=>(long)I("remember")*Year;
    double Memory(long until)=>until<=Tick?0:C("memory")/100*Math.Min(1,(until-Tick)/(double)MemorySpan);
    public double WalkingPace(Actor a)=>C("pace")*C(movementKeys[a.Rank])/100*(1+Bonus(a,1));
    public double InjuryRisk(Actor a)=>C("risk")*Math.Max(0,1-Bonus(a,2));
    public IEnumerable<string> Concerns(Actor a){
        if(a.DarkPath)yield return a.Devil?"心魔失制，须静心自救":$"神志已清，稳住道心 {a.SteadyMonths}/{I("releaseMonths")} 月";
        if(a.Plan is {} m)yield return PromiseText(a,m,Tick);
        if(a.Ties?.Cases is {} matters)foreach(var d in matters)if(d.Active)
            yield return (d.Master!=0?"师嘱 · ":"旧怨 · ")+Who(d.Target)+" · "+d.Title+" · "+d.Status;
        if(a.Child)yield return a.Guardian==0?"等待同地亲友照料":"随"+Who(a.Guardian)+"生活";
        if(a.Wards is {Count:>0} wards)yield return "照看"+wards[0].Name+(wards.Count>1?"等"+wards.Count+"人":"");
        if(a.Family?.Mate>0&&!a.KnowsDeath(a.Family.Mate))yield return "道侣 "+Who(a.Family.Mate);
        if(a.Concern!="")yield return a.Concern;
        if(a.GriefUntil>Tick&&a.Teacher!=0)yield return "追念先师"+Who(a.Teacher);
        if(a.InjuryUntil>Tick)yield return a.Act==Work.Heal?"伤势未愈，先歇脚":"旧伤初愈，远行需慎重";
        if(a.Site!=a.Home&&a.Goal==4)yield return "挂念故乡"+Place(a.Home);
        if(a.KnowsPerson(a.Friend)&&!a.KnowsDeath(a.Friend)&&a.VisitWho!=a.Friend&&a.Teacher!=a.Friend)yield return "故友 "+Who(a.Friend);
        if(a.Teacher>0&&!a.KnowsDeath(a.Teacher)&&a.VisitWho!=a.Teacher)yield return (a.Teacher==a.Friend?"亦师亦友 ":"师门 ")+Who(a.Teacher);
    }
    public Choices Inclinations(Actor a){
        double outward=BlendNature(Types[a.Type][0]=='E'?100:0,a.Temper.Social)/100;
        double energy=1+outward*(C("out")/100-1);
        double sit=C("farm")*(1+(1-outward)*(C("in")/100-1))*(a.Goal==0?1.5:1)*(1+Memory(a.GriefUntil));
        double talk=C("visit")*energy*(a.Goal==2?2:1)*(1+Bonus(a,3));
        double near=C("short")*energy*(a.Mood<0?2:1);
        double far=C("long")*energy*(a.Goal==1?2.3:1)*(1-Memory(a.InjuryUntil));
        double walk=C("stroll")*(a.Mood<0?1.5:1);
        if(a.Journey!=0||a.Site!=a.Home||a.Left(Tick)<3)far=near=0;
        return new(sit,talk,near,far,walk);
    }
    bool CloseToTeacher(Actor p,int id)=>p.Affinity(id)>=45||p.History.Any(h=>h.Type==Deed.Learn&&h.Other==id);
    int TeacherLoss(Actor p,Actor teacher)=>TeacherLoss(p,teacher.Id);
    int TeacherLoss(Actor p,int id)=>(int)Math.Round(I("sad")*(CloseToTeacher(p,id)?1:.5));
    void Mourn(Actor p,Dead teacher,string source){
        p.GriefUntil=Tick+MemorySpan;
        FactOf(p,Deed.Grief,source+"师父"+teacher.Name+"辞世",teacher.Id);
        bool close=CloseToTeacher(p,teacher.Id);
        if(close&&!ImmediateKin(p,teacher.Id))Haunt(p,1,"恩师离世");
        if(!ImmediateKin(p,teacher.Id))Change(p,(int)Math.Round(I("sad")*(close?1:.5)));
        TurningPoint(p,VoiceTopic.Loss);
        if(!ImmediateKin(p,teacher.Id)&&close)
            Shape(p,Experience.Conviction,Reading(p,(Si,Fi,"忠义"),(Ni,Te,"执着"),(Se,Ti,"独立"),(Fe,Ne,"重情")),
                "恩师"+teacher.Name+"辞世",2,teacher.Id);
        if(close)EncourageGoal(p,MemberOf(p)!=null?Aspiration.GuardCourt:p.Arts.Count>0?Aspiration.Teach:Aspiration.Home,
            "恩师辞世，思及平生所受照拂",18);
    }
}
