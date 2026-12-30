using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

public enum LastingInjury : byte { Channels=1, Chest, Leg }
public sealed record Disability(LastingInjury Kind,long Since,int Site,int Striker,string Cause,int Therapy,int Months=0) {
    [JsonIgnore] public string Title=>Kind switch{
        LastingInjury.Channels=>"经脉受损",LastingInjury.Chest=>"肺腑受创",_=>"腿筋损伤"
    };
    [JsonIgnore] public string Penalty=>Kind switch{
        LastingInjury.Channels=>"修行效率",LastingInjury.Chest=>"气血上限",_=>"战中步幅"
    };
    [JsonIgnore] public bool Adapted=>Months>=Therapy;
}
public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Disability? Disability;
    [JsonIgnore] public bool DisabledByWound=>Disability!=null;
}

public sealed partial class World {
    // One roll per severe surviving wound. A second hit never replaces a disability or resets its treatment.
    bool LastingWound(Actor p,int striker,string beast=""){
        if(p.DisabledByWound||!HasKit(p)||!Chance(C("disabilityRate")))return false;
        var kind=(LastingInjury)(1+IdentityRoll(Seed,p.Id,unchecked((int)Tick+striker*43+9543))%3);
        string cause=beast!=""?"遭"+beast+"重创":striker>0?"与"+Who(striker)+"交手重伤":"交战重伤";
        p.Disability=new(kind,Tick,p.Site,striker,cause,I("fateTherapy"));
        return true;
    }
    void InjuryVoice(Actor p){
        if(p.Disability!.Kind==LastingInjury.Channels)TurningPoint(p,VoiceTopic.Scar);
        else React(p,p.Disability.Title+"，只怕寻常调养难以痊愈。",ThoughtKind.TurningPoint);
    }
    // Only called at the severe threshold of the separate monster combat health pool.
    internal void BeastWound(Actor p,string beast){
        if(string.IsNullOrWhiteSpace(beast)||!LastingWound(p,0,beast))return;
        FactOf(p,Deed.Injured,p.Disability!.Cause+"，留下"+p.Disability.Title+"的伤残",personal:true);
        InjuryVoice(p);
    }
    void EditDisability(Actor p,bool disabled){
        if(p.DisabledByWound==disabled)return;
        if(disabled){
            p.Disability=new(LastingInjury.Channels,Tick,p.Site,0,"天道改命",I("fateTherapy"));
            FactOf(p,Deed.Injured,"天道改命，经脉受损，留下伤残",personal:true);
        }else RestoreBody(p,"天道改命");
    }
    void RestoreBody(Actor p,string action){
        string injury=p.Disability!.Title;
        p.Disability=null;
        FactOf(p,Deed.Recover,action+"，"+injury+"的旧患痊愈"+(p.Act==Heal?"，眼下伤势仍须调养":""),personal:true);
    }
    public bool NeedsRestoration(Actor p)=>p.Disability!=null&&HasKit(p);
    // The apothecary owns the pill and consumes it only on success.
    public bool HealDisability(Actor p){
        if(!NeedsRestoration(p)||p.Encounter!=null)return false;
        RestoreBody(p,"服下复原丹");
        return true;
    }
    void Rehabilitate(Actor p,Disability injury){
        if(injury.Adapted||p.Moving||p.Act is not (Rest or Meditate or Calm)||p.OnDuty||p.SevereWound||
            Tick-injury.Since<Month)return;
        p.Disability=injury with{Months=injury.Months+1};
        if(p.Disability.Adapted)
            FactOf(p,Deed.Recover,"调养满"+injury.Therapy+"月，"+injury.Title+"的妨碍减半，仍有旧患",personal:true);
    }
    public double InjuryLoss(Disability injury)=>C("fateScarLoss")*(injury.Adapted?.5:1);
    double InjuryFactor(Actor p,LastingInjury kind)=>p.Disability is {} injury&&injury.Kind==kind?1-InjuryLoss(injury)/100:1;
    double CombatStep(Actor p)=>InjuryFactor(p,LastingInjury.Leg);
    void ValidateDisabilities(){
        foreach(var p in People)if(p.Disability is {} injury&&
            (p.Child||!Enum.IsDefined(injury.Kind)||injury.Since<p.Start||injury.Since>Tick||!ValidSite(injury.Site)||
             injury.Striker==p.Id||injury.Striker!=0&&!KnownId(injury.Striker)||string.IsNullOrWhiteSpace(injury.Cause)||
             injury.Therapy is <1 or >60||injury.Months<0||injury.Months>injury.Therapy||injury.Months*Month>Tick-injury.Since))
            throw new InvalidDataException("永久伤残的成因、时间或调养进度异常");
    }
}
