using static WenXian.Sim.Lore;

namespace WenXian.Sim;

public enum AttackKind { Artifact, Talisman, Spell, Wolves, Melee }
public enum Discipline { None, Spell, Spirit, Body }
public readonly record struct BaseStats(double Health,double Damage,double Defense,double Stamina,double Spirit);

public sealed partial class Actor {
    public Discipline Path,PlannedPath;
    public double Spirit;
}

public sealed partial class World {
    // Derive the stage from the same XP used by ordinary retreats. Multipliers
    // are evaluated once per ruleset, without rounding at intermediate stages.
    readonly BaseStats[,] stageStats=new BaseStats[5,10];
    double wearRegen;
    static readonly string[] phases=["前期","中期","后期","圆满"];
    static readonly string[] layers=["一层","二层","三层","四层","五层","六层","七层","八层","九层","圆满"];
    public static int StageCount(int rank)=>rank switch{0=>10,4=>1,_=>4};
    public int Stage(Actor p)=>p.Rank==4?1:
        1+(int)Math.Min(StageCount(p.Rank)-1,p.Xp*StageCount(p.Rank)/Need(p));
    public string RealmName(Actor p)=>p.Child?"幼年":RealmName(p.Rank,Stage(p));
    public static string RealmName(int rank,int stage)=>rank==4?Ranks[4]:
        Ranks[rank]+(rank==0?layers:phases)[stage-1];
    public bool CanLearn(Actor p,Discipline school,bool basic=false)=>!p.Child&&
        (school==Discipline.None||p.Rank>0&&(p.Path==school||
            p.Path==Discipline.Spirit&&school==Discipline.Spell&&basic));
    public bool CanAttackWith(Actor p,AttackKind kind)=>!p.Child&&kind switch{
        AttackKind.Artifact or AttackKind.Talisman=>true,
        AttackKind.Spell=>CanLearn(p,Discipline.Spell,true),
        AttackKind.Wolves=>CanLearn(p,Discipline.Spirit),
        AttackKind.Melee=>CanLearn(p,Discipline.Body),
        _=>false
    };
    public BaseStats Stats(Actor p){
        var b=p.Benefits;
        var s=FixedArtStats(p,stageStats[p.Rank,Stage(p)-1]);
        if(p.Disability?.Kind==LastingInjury.Chest)s=s with{Health=s.Health*InjuryFactor(p,LastingInjury.Chest)};
        return b==default?s:s with{Damage=s.Damage*(1+b.Attack/10000d),
            Defense=s.Defense*(1+b.Defense/10000d),Spirit=s.Spirit+b.Mana};
    }
    public double StageTarget(Actor p)=>Need(p)*Stage(p)/StageCount(p.Rank);
    internal void ReadStageRules(){
        wearRegen=C("wearRegen")/100;
        double scale=1,mana=0;
        for(int rank=0;rank<=4;rank++){
            if(rank>0){
                scale*=C("advance"+rank);
                mana=rank switch{1=>C("spirit1"),4=>mana*C("advance4"),_=>mana*C("advanceMana"+rank)};
            }
            for(int stage=0;stage<StageCount(rank);stage++){
                if(stage>0){
                    scale*=C("step"+rank);
                    if(rank>0)mana*=C("stepMana"+rank);
                }
                stageStats[rank,stage]=new(C("health0")*scale,C("damage0")*scale,C("defense0")*scale,
                    C("stamina0")*scale,mana);
            }
        }
    }
    void Practice(Actor p,double gain,int recovery=1){
        double cap=Stats(p).Spirit;
        if(p.Rank<4)p.Xp=Math.Min(Need(p),p.Xp+gain);
        if(p.Rank==0&&p.Benefits.Mana==0)return;
        double next=Stats(p).Spirit;
        p.Spirit=Math.Min(next,p.Spirit+Math.Max(0,next-cap)+recovery+p.Benefits.Mana*wearRegen);
    }
    public static string PathName(Discipline path)=>path switch{
        Discipline.Spell=>"法修",Discipline.Spirit=>"灵修",Discipline.Body=>"体修",_=>"自选"
    };
    public bool PlanPath(Actor p,Discipline path){
        if(Get(p.Id)!=p||p.Child||p.Rank!=0||!Enum.IsDefined(path))return false;
        p.PlannedPath=path;
        return true;
    }
    void EnterPath(Actor p){
        bool chosen=p.PlannedPath!=Discipline.None;
        p.Path=chosen?p.PlannedPath:(Discipline)(1+IdentityRoll(Seed,p.Id,31)%3);
        p.PlannedPath=Discipline.None;
        FactOf(p,Deed.Discipline,(chosen?"循天道指引":"依本心择道")+"，成为"+PathName(p.Path));
        if(!DivineRestoreArts(p))FirstArt(p);
    }
    internal bool ValidProgression(Actor p){
        if(!double.IsFinite(p.Xp)||p.Xp<0||!double.IsFinite(p.Spirit)||p.Spirit<0||
            !Enum.IsDefined(p.Path)||!Enum.IsDefined(p.PlannedPath)||p.Child&&(p.Rank!=0||p.PlannedPath!=Discipline.None))return false;
        return (p.Rank==0?p.Path==Discipline.None:p.Path!=Discipline.None&&p.PlannedPath==Discipline.None)
            &&p.Spirit<=Stats(p).Spirit;
    }
}

