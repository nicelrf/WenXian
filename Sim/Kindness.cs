using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public enum Grace : byte { Rescue, Lesson, SharedLaw, Discovery, Absence }
public sealed record Kindness(Grace Kind,long Tick,int Site,int Art=-1,long Returned=0){
    public string Title=>Kind switch{
        Grace.Rescue=>"救命之恩",Grace.Lesson=>"授业之恩",Grace.SharedLaw=>"赠法之恩",
        Grace.Discovery=>"引路之恩",_=>"失约"
    };
    public int Importance=>Kind switch{Grace.Rescue=>4,Grace.Lesson or Grace.SharedLaw=>3,Grace.Discovery=>2,_=>1};
}
public sealed partial class World {
    public static Kindness? Owed(Actor a,int id){
        if(id==0||a.Links.GetValueOrDefault(id)?.Memories is not {} history)return null;
        Kindness? result=null;
        foreach(var e in history)if(e.Returned==0&&e.Kind!=Grace.Absence&&(result==null||e.Importance>result.Importance))result=e;
        return result;
    }
    double Gratitude(Actor a,int other)=>Gratitude(a,other,out _);
    double Gratitude(Actor a,int other,out Kindness? due){
        due=Owed(a,other);
        if(due==null)return 0;
        double personality=BlendNature(Types[a.Type][2]=='F'?1.15:.9,.25+.015*a.Temper.Loyalty);
        return due.Importance*6*personality*C("gratitude")/100;
    }
    double Doubt(Actor a,int id){
        double reported=a.Heard?.GetValueOrDefault(id)?.CautionUntil>Tick?25:0;
        if(!a.Links.TryGetValue(id,out var b))return reported;
        double caution=b.WarnedUntil>Tick?25:reported;
        if(b.Memories!=null)foreach(var note in b.Memories)
            if(note.Kind==Grace.Absence&&note.Returned==0&&note.Tick+MemorySpan>Tick){caution+=22;break;}
        return caution;
    }
    static void Remember(Bond b,Kindness note){
        var notes=b.Memories??=new(6);
        if(notes.Count>=6){
            int drop=notes.FindLastIndex(e=>e.Returned!=0||e.Kind==Grace.Absence);
            if(drop<0){
                drop=notes.Count-1;
                for(int i=drop-1;i>=0;i--)if(notes[i].Importance<notes[drop].Importance)drop=i;
                if(note.Importance<notes[drop].Importance)return;
            }
            notes.RemoveAt(drop);
        }
        notes.Insert(0,note);
    }
    bool KnownBeforeRescue(Actor helper,Actor patient)=>
        helper.KnowsPerson(patient.Id)&&patient.KnowsPerson(helper.Id);
    void RescueOutcome(Actor helper,Actor patient,bool flight,bool known){
        SharedExperience(helper,patient);
        CourtEncounter(helper,patient,flight?$"{helper.Name}救{patient.Name}返岸":$"{helper.Name}为{patient.Name}疗伤",6,rescue:true);
        // Returning a debt is still a real rescue. Do not create a circular debt.
        if(!Repay(helper,patient,flight?"接应脱险":"赶来救护",4))Owe(patient,helper,Grace.Rescue);
        int strength=flight||patient.SevereWound?2:1;
        string whom=patient.Name;
        bool urgent=helper.Left(Tick)<=I("legacy")||flight&&helper.Rank<4&&helper.Xp>=Need(helper)*.88;
        Shape(helper,Experience.Bond,urgent?"无私":known?"重情":"善良",
            (helper.Left(Tick)<=I("legacy")?"余寿不多仍":urgent?"临近破境仍":"")+(flight?"将"+whom+"救回岸上":"亲手为"+whom+"疗伤"),strength,patient.Id);
        Shape(patient,Experience.Bond,"重情",flight?"被"+helper.Name+"救回岸上":"受伤后蒙"+helper.Name+"救治",strength,helper.Id);
    }
    void Owe(Actor a,Actor other,Grace kind,int art=-1){
        var note=new Kindness(kind,Tick,a.Site,art);
        Remember(Link(a,other),note);
        if(kind==Grace.Absence)Resent(a,other,Offense.Absence,Tick,a.Site,-1);
        string text=kind==Grace.Absence?other.Name+"曾失约，心有芥蒂":"铭记"+other.Name+"的"+note.Title;
        if(art>=0)text+=" · 《"+Laws[art].Name+"》";
        FactOf(a,kind==Grace.Absence?Deed.PromiseLost:Deed.Gratitude,text,other.Id,art,personal:true);
    }
    bool Repay(Actor a,Actor other,string act,int value){
        if(Owed(a,other.Id) is not {} note||value<note.Importance)return false;
        var notes=a.Links[other.Id].Memories!;
        notes[notes.IndexOf(note)]=note with{Returned=Tick};
        FactOf(a,Deed.Repaid,act+"，报答"+other.Name+"的"+note.Title,other.Id,note.Art);
        React(a,VoiceTopic.Repay,other.Name,other.Id);
        return true;
    }
    internal void RestoreKindness(Actor a){
        foreach(var pair in a.Links)if(pair.Value.Memories is {} entries){
            if(entries.Count>6||entries.Any(e=>e==null||!Enum.IsDefined(e.Kind)||!ValidSite(e.Site)||
                e.Tick<0||e.Tick>Tick||e.Returned!=0&&(e.Returned<e.Tick||e.Returned>Tick)||e.Art< -1||e.Art>=Laws.Count))
                throw new InvalidDataException("人情往来异常");
        }
    }
}
