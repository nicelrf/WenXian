using System.Text.Json.Serialization;
using static WenXian.Sim.Skill;

namespace WenXian.Sim;

public partial class Law {
    // Missing entries inherit the world's current setting, including changes made after study.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,double>? SkillValues;
}

public static class SkillRules {
    public sealed record Keys(string Power,string Mana,string Range,string Recovery,string[] All);
    static Keys Make(Skill s){
        string key="rules"+s;
        string power=key+"Power",mana=key+"Mana",range=key+"Range",recovery=key+"Recovery";
        string[] all=s switch{
            Fireball or IceNeedle or Lightning or Inferno or Fist or Charge or Quake or CallPack=>[power,mana,range,recovery],
            Ward=>[power,mana],
            Focus or Stride or Evasion or Rapport=>[],
            _=>[power]
        };
        return new(power,mana,range,recovery,all);
    }
    static readonly Keys[] table=Enum.GetValues<Skill>().Select(Make).ToArray();
    public static Keys For(Skill skill)=>table[(int)skill];
    public static readonly IReadOnlyDictionary<string,Skill> Owners=Enum.GetValues<Skill>()
        .SelectMany(s=>For(s).All.Select(key=>(key,s))).ToDictionary(x=>x.key,x=>x.s);

    public static void Validate(Law? f,Dictionary<string,double>? values,Rules rules){
        if(f==null||f.Skills==null||f.InitialPower is <1 or >100||f.InitialCost is <0 or >100)
            throw new InvalidDataException("功法原始参数异常");
        if(values==null)return;
        foreach(var (key,x) in values)
            if(!Owners.TryGetValue(key,out var skill)||!f.Skills.Contains(skill)||!rules.ById[key].Allows(x))
                throw new InvalidDataException($"《{f.Name}》招式不符或数值越界 · {key}");
    }
}

public sealed partial class World {
    [JsonIgnore] internal Rules skillSchema=null!;
    // Beast encounters use cells and their own base intervals. Preserve those
    // defaults, converting only changes to the actual attack's reach and recovery.
    internal void BeastMoveRules(Actor p,ref int reach,ref int delay){
        BeastMoveRules(ResolveArmedStrike(p,false,false).Source,ref reach,ref delay);
    }
    void BeastMoveRules(int source,ref int reach,ref int delay){
        if(source<0)return;
        var f=Laws[source];var keys=SkillRules.For(f.Skills[0]);
        double ratio=SkillValue(f,keys.Range)/skillSchema.ById[keys.Range].Value;
        reach=Math.Clamp((int)Math.Round(reach*ratio,MidpointRounding.AwayFromZero),1,12);
        int extra=(int)(SkillValue(f,keys.Recovery)-skillSchema.ById[keys.Recovery].Value);
        delay=Math.Clamp(delay+extra,4,42);
    }
    public double SkillValue(Law f,string key)=>f.SkillValues!=null&&f.SkillValues.TryGetValue(key,out var x)?x:C(key);
    public void ApplySkills(Rules schema,Dictionary<int,Dictionary<string,double>?> replacements){
        foreach(var (id,values) in replacements){
            if((uint)id>=Laws.Count)throw new InvalidDataException("功法已不存在");
            SkillRules.Validate(Laws[id],values,schema);
        }
        foreach(var (id,values) in replacements)Laws[id].SkillValues=values is {Count:>0}?new(values):null;
    }
    double Coefficient(Law f,Skill skill)=>SkillValue(f,SkillRules.For(skill).Power)/100;
    int ManaUse(Law f,Skill skill)=>(int)SkillValue(f,SkillRules.For(skill).Mana);
    MoveSpec SchoolSpec(Law f){
        var skill=f.Skills[0];var keys=SkillRules.For(skill);
        double reach=SkillValue(f,keys.Range);
        int recovery=(int)SkillValue(f,keys.Recovery);
        return skill switch{
            CallPack=>new(CastKind.Bolt,reach,16,4,recovery,18),
            Fist=>new(CastKind.Melee,reach,15,3,recovery,0),
            Charge=>new(CastKind.Melee,reach,14,4,recovery,0),
            Quake=>new(CastKind.Ground,reach,24,6,recovery,0),
            Inferno=>new(CastKind.Ground,reach,27,8,recovery,0),
            Lightning=>new(CastKind.Ground,reach,17,6,recovery,0),
            IceNeedle=>new(CastKind.Bolt,reach,10,3,recovery,27),
            Fireball=>new(CastKind.Bolt,reach,14,4,recovery,23),
            _=>throw new InvalidDataException("功法没有主动招式")
        };
    }

    public string SkillText(Law f,Skill s,Func<string,double>? preview=null){
        if(f.School==Discipline.None)return $"运转时{f.Effect}提高 {f.Power}%。";
        var keys=SkillRules.For(s);
        double Read(string key)=>preview==null?SkillValue(f,key):preview(key);
        double effect=Read(keys.Power)/100*(s==King?1:Might(f));
        if(s==CallPack)return $"耗灵 {Read(keys.Mana)}，在 {Read(keys.Range)} 步内令存活灵狼出战。每狼咬击伤害 × {effect:0.###}，咬击间隔在出招基准上增加 {Read(keys.Recovery)} 刻。";
        if(keys.All.Length==4)
            return $"伤害 × {effect:0.###}，耗灵 {Read(keys.Mana)}，射程 {Read(keys.Range)} 步，追加冷却 {Read(keys.Recovery)} 刻";
        return s switch{
            Ward=>$"遇袭消耗 {Read(keys.Mana)} 灵力，抵挡防御 × {effect:0.###} 的伤害。",
            Concentrate=>$"术法威力提高 {effect*100:0.#}%。",Conserve=>$"施术耗灵降低 {effect*100:0.#}%。",
            PackBond=>$"狼群出战上限增加 {effect:0.###} 只，与唤狼合计后取整。",
            Fangs=>$"群狼伤害提高 {effect*100:0.#}%。",Hide=>$"护主时灵狼气血提高 {effect*100:0.#}%。",
            King=>$"首狼领群作战，出击威力额外提高 {effect*100:0.#}%。",
            Iron=>$"防御提高 {effect*100:0.#}%。",Strength=>$"伤害提高 {effect*100:0.#}%。",
            Vitality=>$"血量与体力提高 {effect*100:0.#}%。",
            _=>""
        };
    }
}
