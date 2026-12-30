using System.Text.Json.Serialization;
using static WenXian.Sim.Skill;

namespace WenXian.Sim;

// A wolf belongs to its summoner. Position, travel and map crossings follow the owner.
// Store a fraction so a change of defense or grade cannot heal a wounded wolf.
public sealed class SpiritWolf {
    public int Number,Level=1,Training;
    public long Born;
    public double Health=1;
    public string Name(int owner){
        uint roll=World.IdentityRoll(owner,Number,807);
        return ""+"霜雪松岳川朔夜风苍白赤墨"[(int)(roll%12)]+"牙影爪月岚星锋翎云尾啸山"[(int)(roll/12%12)];
    }
}

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<SpiritWolf>? Wolves;
    public int WolfSerial;
    public long NextWolf;
}

public readonly record struct SchoolHit(AttackKind Kind,string Name,double Power,double Mana,int Count,int Source=-1);
public sealed partial class World {
    static double Might(Law f)=>1+.2*((int)f.Grade-1);
    double StrengthOf(Law f,int i)=>Might(f)*(i==0?1:C("sub")/100);
    // Repeated copies of a named combat technique cannot trigger extra attacks or costs.
    double Best(Actor p,Skill skill){
        double best=0;
        for(int i=0;i<p.Slots;i++){
            var f=Laws[p.Arts[i]];
            if(!f.Active(p)||Array.IndexOf(f.Skills,skill)<0)continue;
            double scale=StrengthOf(f,i+p.LawOffset);
            if(scale<=0)continue;
            best=Math.Max(best,skill==CallPack?scale:Coefficient(f,skill)*(skill==King?1:scale));
        }
        return best;
    }
    public BaseStats FightingStats(Actor p){
        var s=Stats(p);
        if(p.DisabledByWound)s=s with{Damage=s.Damage*(1-C("disabilityLoss")/100)};
        if(p.Path!=Discipline.Body)return s;
        double force=1;
        for(int i=0;i<p.Slots;i++){
            var f=Laws[p.Arts[i]];
            if(f.School==Discipline.Body&&f.Active(p))force=Math.Max(force,StrengthOf(f,i+p.LawOffset));
        }
        double vigor=1+Best(p,Vitality),boost=C("bodyBoost")/100*force;
        double giant=AuraOf(p)?.Art==SecretArt.Giant?2:1;
        return s with{Health=s.Health*vigor,Stamina=s.Stamina*vigor,
            Damage=giant*s.Damage*(1+boost+Best(p,Strength)),Defense=giant*s.Defense*(1+boost+Best(p,Iron))};
    }
    // Keep cost and strength paired. A cheaper copy cannot subsidize a more powerful one.
    (double Scale,int Cost,int Source) SelectSkill(Actor p,Skill skill){
        double best=0;int cost=0,source=-1;
        for(int i=0;i<p.Slots;i++){
            var f=Laws[p.Arts[i]];
            if(!f.Active(p)||!f.Skills.Contains(skill))continue;
            double scale=StrengthOf(f,i+p.LawOffset)*Coefficient(f,skill);
            int mana=ManaUse(f,skill);
            if(scale<=0||mana>p.Spirit||scale<best||scale==best&&mana>=cost)continue;
            best=scale;cost=mana;source=f.Id;
        }
        return (best,cost,source);
    }
    int NaturalPack(Actor p){
        if(WolfPresent(p))return 0;
        double call=Best(p,CallPack);
        if(call<=0)return 0;
        double capacity=2*call;
        if(p.Rank>1||p.Rank==1&&Stage(p)>=2)capacity=Math.Max(3,capacity);
        return Math.Max(1,(int)Math.Round(capacity+Best(p,PackBond)));
    }
    public int PackLimit(Actor p)=>NaturalPack(p);
    public static bool HasStaff(Actor p)=>p.Path==Discipline.Spirit&&p.UsableWeapon?.Style==Armory.Staff;
    double StaffFactor(Actor p)=>HasStaff(p)?1+C("staffBoost")/100:1;
    public double WolfHealth(Actor p,SpiritWolf w)=>StaffFactor(p)*Stats(p).Defense*(1+.1*(w.Level-1))*(1+Best(p,Hide));
    void AddWolf(Actor p){
        var wolf=new SpiritWolf{Number=++p.WolfSerial,Born=Tick};
        (p.Wolves??=[]).Add(wolf);
        p.NextWolf=Tick+I("wolfMonths")*Month;
    }
    void FoundPack(Actor p){
        AddWolf(p);AddWolf(p);
        LifeEvent(p,Deed.Wolf,$"初结灵契，{p.Wolves![0].Name(p.Id)}与{p.Wolves[1].Name(p.Id)}相随",
            "灵契有了回应。此后的山路，有两条灵狼与我同走。");
    }
    void TendWolves(Actor p){
        if(p.Wolves is not {} pack)return;
        foreach(var wolf in pack){
            wolf.Health=Math.Min(1,wolf.Health+.05);
            if(wolf.Level==10||++wolf.Training<12*I("wolfYears"))continue;
            wolf.Level++;wolf.Training=0;
            if(wolf.Level==10)LifeEvent(p,Deed.Wolf,$"灵狼{wolf.Name(p.Id)}随行历练，升至十级",
                $"{wolf.Name(p.Id)}随我走了这些年，灵力又进了一步。");
            else if(wolf.Level==2)FactOf(p,Deed.Wolf,$"灵狼{wolf.Name(p.Id)}随行历练，升至二级",personal:true);
        }
        if(p.Devil||Tick<p.NextWolf||p.Spirit<I("wolfCost")||pack.Count>=PackLimit(p))return;
        bool alone=pack.Count==0;
        p.Spirit-=I("wolfCost");AddWolf(p);
        FactOf(p,Deed.Wolf,$"消耗{I("wolfCost")}灵力，新召灵狼{pack[^1].Name(p.Id)}，自此相随",personal:true);
        if(alone)React(p,$"又有灵狼应契而来。{pack[^1].Name(p.Id)}，往后一同走吧。",ThoughtKind.TurningPoint);
    }
    void ValidateWolves(Actor p){
        if(p.Path!=Discipline.Spirit){
            if(p.Wolves!=null||p.WolfSerial!=0||p.NextWolf!=0)throw new InvalidDataException("未结灵契却拥有灵狼");
            return;
        }
        if(p.Wolves is not {} pack||p.WolfSerial<2||p.NextWolf<0||p.NextWolf>Tick+120*Month||
            pack.Any(w=>w==null||w.Number<1||w.Number>p.WolfSerial||w.Level is <1 or >10||w.Training is <0 or >=600||
                w.Born<0||w.Born>Tick||!double.IsFinite(w.Health)||w.Health is <=0 or >1)||
            pack.Select(w=>w.Number).Distinct().Count()!=pack.Count)throw new InvalidDataException("灵狼归属或状态异常");
    }

    // Preview is side-effect free. Gear charges and mana are spent only on a committed hit.
    public const string Stomp="巨灵践踏";
    public SchoolHit? PreviewSchool(Actor p)=>SchoolStrike(p,false);
    internal SchoolHit? SchoolStrike(Actor p,bool commit,string? choice=null){
        if(p.Child||p.Rank==0||Get(p.Id)!=p)return null;
        double damage=FightingStats(p).Damage;
        if((choice==null||choice.StartsWith("唤狼",StringComparison.Ordinal))&&
           !WolfPresent(p)&&CanAttackWith(p,AttackKind.Wolves)&&CombatPack(p) is {Count:>0} pack&&
           SelectSkill(p,CallPack) is {Scale:>0} command){
            int count=Math.Min(pack.Count,NaturalPack(p));
            double sum=0;
            for(int i=0;i<count;i++)sum+=(1+.1*(pack[i].Level-1))*(i==0?1+Best(p,King):1);
            if(commit)p.Spirit-=command.Cost;
            return new(AttackKind.Wolves,$"唤狼 · {count} 狼合击",damage*command.Scale*sum*(1+Best(p,Fangs))*StaffFactor(p),command.Cost,count,command.Source);
        }
        AttackKind kind=p.Path==Discipline.Body?AttackKind.Melee:AttackKind.Spell;
        if(!CanAttackWith(p,kind))return null;
        if(AuraOf(p)?.Art==SecretArt.Giant)return choice==null||choice==Stomp?new(kind,Stomp,damage,0,1,-1):null;
        double cost=0,power=0;
        string move="";int source=-1;
        bool spell=kind==AttackKind.Spell;
        double spend=spell?1-Best(p,Conserve):1,boost=spell?1+Best(p,Concentrate):1;
        for(int i=0;i<p.Slots;i++){
            var f=Laws[p.Arts[i]];
            if(f.School!=(spell?Discipline.Spell:Discipline.Body)||!f.Active(p))continue;
            var skill=f.Skills[0];
            if(p.MainSecret==SecretArt.Giant&&skill!=Fist)continue;
            double need=ManaUse(f,skill)*spend;
            double hit=damage*Coefficient(f,skill)*StrengthOf(f,i+p.LawOffset)*boost;
            if(need>p.Spirit||hit<power||hit==power&&need>=cost||choice!=null&&choice!=SkillName(skill))continue;
            power=hit;cost=need;move=SkillName(skill);source=f.Id;
        }
        if(!spell&&power<damage&&choice is null or "近身搏击"){power=damage;cost=0;move="近身搏击";source=-1;}
        if(power<=0)return null;
        if(commit)p.Spirit-=cost;
        return new(kind,move,power,cost,1,source);
    }
    partial void TrySchoolGuard(Actor p,ref double remaining,ref string used){
        string guard=SchoolGuard(p,ref remaining);
        if(guard!="")used+=(used==""?"":"、")+guard;
    }
    internal string SchoolGuard(Actor p,ref double left,bool commit=true){
        if(!double.IsFinite(left)||left<=0||Get(p.Id)!=p)return "";
        var stats=Stats(p);
        if(p.Path==Discipline.Body){
            var buff=FightingStats(p);
            if(buff.Defense==stats.Defense)return "";
            left=Math.Max(0,left-(buff.Defense-stats.Defense));
            // The arena tracks actual enhanced hit points instead of normalizing to base health.
            if(p.Encounter is not {MeetPriority:>0})left=left*stats.Health/buff.Health;
            return "炼体护身";
        }
        if(p.Path==Discipline.Spirit&&OwnBody(p)==null&&NaturalPack(p)>0&&CombatPack(p) is {Count:>0} pack){
            var wolf=pack[0];double cap=WolfHealth(p,wolf),hp=wolf.Health*cap;
            string who=wolf.Name(p.Id);
            if(left>=hp){
                left-=hp;if(!commit)return "灵狼"+who;
                pack.RemoveAt(0);
                if(p.Encounter is {MeetPriority:>0})return "灵狼"+who+"护主退场";
                p.NextWolf=Tick+I("wolfMonths")*Month;
                LifeEvent(p,Deed.Wolf,$"灵狼{who}护主战死，时为{wolf.Level}级，同行{(Tick-wolf.Born)/Month}个月",
                    $"{who}替我挨下这一击，再也起不来了。");
            }else{if(commit)wolf.Health=(hp-left)/cap;left=0;}
            return "灵狼"+who;
        }
        if((!IsPossessed(p)||PlayerGuarding(p))&&SelectSkill(p,Ward) is {Scale:>0} shield){
            if(commit)p.Spirit-=shield.Cost;
            left=Math.Max(0,left-stats.Defense*shield.Scale);return "护体术";
        }
        return "";
    }
}
