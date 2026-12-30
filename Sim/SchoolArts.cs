using System.Text.Json.Serialization;
using static WenXian.Sim.Lore;
using static WenXian.Sim.Skill;

namespace WenXian.Sim;

public enum Grade { Yellow=1, Black, Earth, Heaven }
public enum Skill {
    Focus, Stride, Evasion, Rapport,
    Fireball, IceNeedle, Lightning, Inferno, Ward, Concentrate, Conserve,
    CallPack, PackBond, Fangs, Hide, King,
    Fist, Charge, Quake, Iron, Strength, Vitality
}

public partial class Law {
    public Discipline School;
    public Grade Grade;
    public Skill[] Skills=[];
    [JsonIgnore] public bool Basic=>School==Discipline.Spell&&Grade==Grade.Yellow;
    [JsonIgnore] public string Category=>HasFixedGain?Lore.Ranks[Need]+" · "+" 黄玄地天"[(int)Grade]+"阶":
        PrivateTeaching?"筑基初悟 · "+World.PathName(School):" 黄玄地天"[(int)Grade]+"阶"+(School==Discipline.None?"通用":World.PathName(School));
    [JsonIgnore] public string SkillNames=>HasFixedGain?World.AttributeName(Attribute):string.Join(" · ",Skills.Select(World.SkillName));
}

public sealed partial class Actor {
    // The first three entries are the equipped set. Later entries are known but dormant.
    [JsonIgnore] public int Slots=>Math.Min(3-LawOffset,Arts.Count);
    public bool Slotted(int id)=>Arts.IndexOf(id,0,Slots)>=0;
    public bool ManualArts;
}

public sealed partial class World {
    public bool Qualified(Actor p,Law f)=>p.Rank>=f.Need&&CanLearn(p,f.School,f.Basic);
    public bool CanStudy(Actor p,Law f)=>Qualified(p,f)&&!p.Arts.Contains(f.Id)&&p.Studying(f.Id) is not {NeedsTeacher:false};
    public bool EquipArt(Actor p,int id,int slot){
        int from=p.Arts.IndexOf(id);
        if(Get(p.Id)!=p||slot<0||slot>=p.Slots+p.LawOffset||from<0||!Qualified(p,Laws[id]))return false;
        if(slot==0&&p.LawOffset==1&&!SelectSecret(p,SecretArt.None))return false;
        slot-=p.LawOffset;
        int prior=p.Arts[slot];
        (p.Arts[from],p.Arts[slot])=(prior,id);
        if(p.Suspended is {} stop){
            if(from>=p.Slots)stop.Remove(prior);
            stop.Remove(id);
            if(stop.Count==0)p.Suspended=null;
        }
        p.ManualArts=true;
        ClampArtSpirit(p);
        return true;
    }
    // Autonomous learners keep their own school ahead of shared support manuals.
    int Merit(Actor p,int id){
        var f=Laws[id];
        if(f.HasFixedGain)return f.Need*320+(int)f.Grade*75;
        return (f.School==p.Path?2000:f.School==Discipline.None?0:1000)+(int)f.Grade*150+f.Power;
    }
    void ConsiderArt(Actor p,int from){
        for(int slot=0;slot<p.Slots&&slot<from;slot++)
            if(Merit(p,p.Arts[from])>Merit(p,p.Arts[slot]))
                (p.Arts[slot],p.Arts[from])=(p.Arts[from],p.Arts[slot]);
    }
    public void AutoArts(Actor p){
        if(Get(p.Id)!=p)return;
        p.ManualArts=false;p.Suspended=null;AutoSecret(p);
        for(int i=1;i<p.Arts.Count;i++)ConsiderArt(p,i);
        ClampArtSpirit(p);
    }

    static readonly string[] skillNames=[
        "凝神","行云","避险","同心",
        "火球术","冰锥术","落雷术","焚天火雨","护体术","聚元","节流",
        "唤狼","群契","裂风爪","霜甲","狼王令",
        "重拳","冲锋","震地","铁骨","撼山","淬体"
    ];
    public static string SkillName(Skill id)=>skillNames[(int)id];
    static readonly Skill[] spellExtra=[Ward,Concentrate,Conserve];
    static readonly Skill[] packExtra=[PackBond,Fangs,Hide,King];
    static readonly Skill[] bodyExtra=[Iron,Strength,Vitality];
    static Skill[] Extras(Discipline path)=>path switch{
        Discipline.Spell=>spellExtra,Discipline.Spirit=>packExtra,Discipline.Body=>bodyExtra,_=>[]
    };
    static bool ValidSkills(Law f){
        if(f.CopiesWritten is <0 or >Law.CopyLimit||f.PrivateTeaching&&f.CopiesWritten!=null)return false;
        if(f.HasFixedGain)return Enum.IsDefined(f.Attribute)&&double.IsFinite(f.FixedGain)&&f.FixedGain>0&&
            f.School==Discipline.None&&InsightRealm(f.Need)&&f.Grade is >=Grade.Yellow and <=Grade.Earth&&
            f.Skills is {Length:0}&&!f.PrivateTeaching&&f.Cost==0&&f.InitialCost==0&&f.Condition==LawCondition.Any;
        if(f.FixedGain!=0||f.PrivateTeaching&&(f.School==Discipline.None||f.Need!=1||f.Grade!=Grade.Yellow||f.Origin!="筑基择道"))return false;
        if(!Enum.IsDefined(f.School)||!Enum.IsDefined(f.Grade)||f.Skills==null||f.Skills.Length!=(int)f.Grade||
            f.Skills.Distinct().Count()!=f.Skills.Length||f.Skills.Skip(1).Any(s=>!Extras(f.School).Contains(s)))return false;
        Skill first=f.Skills[0];
        if(f.School==Discipline.None)return f.Grade==Grade.Yellow&&first==(Skill)f.Kind;
        if(f.Need<1)return false;
        return f.School switch{
            Discipline.Spell=>f.Basic?first is Fireball or IceNeedle:first is Lightning or Inferno,
            Discipline.Spirit=>first==CallPack&&(!f.Skills.Contains(King)||f.Grade>=Grade.Earth),
            Discipline.Body=>first is Fist or Charge or Quake,
            _=>false
        };
    }
    void FirstArt(Actor p){
        // No extra world RNG roll for taking a path. All three advancement routes meet here.
        uint roll=IdentityRoll(Seed,p.Id,465);
        var first=p.Path switch{Discipline.Spirit=>CallPack,Discipline.Body=>Fist,_=>roll%2==0?Fireball:IceNeedle};
        string root=first switch{CallPack=>"灵狼契",Fist=>"磐石拳",Fireball=>"赤焰诀",_=>"寒锥诀"};
        int up=Stacks[p.Type][0]-'0';
        var f=new Law{Id=Laws.Count,Author=p.Id,Site=p.Site,Born=Tick,School=p.Path,Grade=Grade.Yellow,Skills=[first],
            Name=p.Name+root,Origin="筑基择道",Need=1,Up=up,Down=(up+1+(int)(roll%7))%8,
            Power=I("weak"),Cost=I("costMin"),Kind=2,PrivateTeaching=true};
        f.InitialPower=f.Power;f.InitialCost=f.Cost;
        Laws.Add(f);Study(p,f,Succession.Founder);
        int index=p.Arts.IndexOf(f.Id);
        p.Arts.RemoveAt(index);p.Arts.Insert(0,f.Id);
        if(p.Suspended is {} stop){stop.RemoveAll(id=>!p.Slotted(id));if(stop.Count==0)p.Suspended=null;}
        FactOf(p,Deed.Create,$"筑基择道，初悟{f.Category}《{f.Name}》，习得{f.SkillNames}",art:f.Id);
        if(p.Path==Discipline.Spirit)FoundPack(p);
    }
}
