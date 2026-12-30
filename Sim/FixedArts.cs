using System.Text.Json.Serialization;
using static WenXian.Sim.Lore;

namespace WenXian.Sim;

public enum ArtAttribute : byte { None, Health, Damage, Defense, Stamina, Spirit }

public partial class Law {
    public const int CopyLimit=5;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public ArtAttribute Attribute;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public double FixedGain;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool PrivateTeaching;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public int? CopiesWritten;
    [JsonIgnore] public bool HasFixedGain=>Attribute!=ArtAttribute.None;
    [JsonIgnore] public int CopiesLeft=>PrivateTeaching?0:CopyLimit-CopiesWritten.GetValueOrDefault();
    internal void RecordCopies(int count)=>CopiesWritten=CopiesWritten.GetValueOrDefault()+count;
    [JsonIgnore] public string BenefitText=>HasFixedGain?$"{World.AttributeName(Attribute)} +{World.ArtAmount(FixedGain)}":$"{Effect} +{Power}%";
}

public sealed partial class World {
    public bool CenturyInsight;
    static readonly ArtAttribute[] artAttributes=[ArtAttribute.Health,ArtAttribute.Damage,ArtAttribute.Defense,ArtAttribute.Stamina,ArtAttribute.Spirit];
    public static string AttributeName(ArtAttribute attribute)=>attribute switch{
        ArtAttribute.Health=>"气血",ArtAttribute.Damage=>"基础伤害",ArtAttribute.Defense=>"基础防御",
        ArtAttribute.Stamina=>"体力",ArtAttribute.Spirit=>"灵力上限",_=>"无"
    };
    public static string ArtAmount(double value)=>value is >=.001 and <1e12?value.ToString("#,0.###"):value.ToString("G4");
    static double AttributeValue(BaseStats s,ArtAttribute attribute)=>attribute switch{
        ArtAttribute.Health=>s.Health,ArtAttribute.Damage=>s.Damage,ArtAttribute.Defense=>s.Defense,
        ArtAttribute.Stamina=>s.Stamina,ArtAttribute.Spirit=>s.Spirit,_=>0
    };
    public static bool InsightRealm(int rank)=>rank is >=1 and <=3;

    void TryNaturalInsight(){
        int chances=I("insight");
        if(chances==0)return;
        long year=Tick/Year-1;
        int within=(int)(year%100);
        int period=within*chances/100;
        int start=(100*period+chances-1)/chances;
        int end=(100*(period+1)+chances-1)/chances;
        int margin=(end-start)/4;
        uint offset=IdentityRoll(Seed,unchecked((int)(year/100)),51793+period)%(uint)(end-start-2*margin);
        if(within!=start+margin+offset)return;

        Actor? founder=null;
        int eligible=0;
        foreach(var person in People){
            if(person.Child||!InsightRealm(person.Rank)||person.End<=Tick||person.Act==Work.Heal||
                IsPossessed(person)&&person.Act!=Work.Meditate)continue;
            if(Pick(++eligible)==0)founder=person;
        }
        if(founder!=null)Awaken(founder,false);
    }

    internal void RestoreArtCirculation(){
        if(!Laws.Any(law=>!law.PrivateTeaching&&law.CopiesWritten==null))return;
        int[] extant=new int[Laws.Count];
        void Count(Satchel bag){foreach(var copy in bag.Copies)extant[copy.Law]++;}
        foreach(var person in People){
            Count(person.Bag);
            if(person.Studies!=null)foreach(var item in person.Studies)
                if(item.Kind==Succession.PersonalCopy)extant[item.Law]++;
        }
        foreach(var sect in Sects.Values){
            Count(sect.Stock);
            foreach(int id in sect.Scrolls.Keys)extant[id]++;
            foreach(var delivery in sect.InTransit)Count(delivery.Bag);
        }
        foreach(var estate in Estates.Values)foreach(var legacy in estate)Count(legacy.Bag);
        foreach(var law in Laws){
            if(law.PrivateTeaching||law.CopiesWritten!=null)continue;
            long copies=extant[law.Id]+law.Lineage.Count(record=>record.Kind==Succession.PersonalCopy);
            copies=Math.Max(copies,Math.Max(law.Editions?.Count??0,Sales.GetValueOrDefault("scroll."+law.Id)));
            law.CopiesWritten=(int)Math.Min(Law.CopyLimit,copies);
        }
    }

    bool ComposeFixedArt(Actor founder,Law law){
        int rank=founder.Rank,last=StageCount(rank)-1,reference=Stage(founder)-1;
        if(reference==last)reference=0;
        Span<ArtAttribute> candidates=stackalloc ArtAttribute[artAttributes.Length];
        int count=0;
        double GainLimit(ArtAttribute attribute){
            double peak=AttributeValue(stageStats[rank,last],attribute);
            double growth=peak-AttributeValue(stageStats[rank,reference],attribute);
            double gap=AttributeValue(stageStats[rank+1,0],attribute)-peak;
            return Math.Min(growth,Math.BitDecrement(gap));
        }
        foreach(var attribute in artAttributes)
            if(GainLimit(attribute)>0)
                candidates[count++]=attribute;
        if(count==0)return false;
        law.Attribute=candidates[Pick(count)];
        double baseline=AttributeValue(stageStats[rank,reference],law.Attribute);
        double limit=GainLimit(law.Attribute),firstStep=0;
        Span<double> thresholds=stackalloc double[3];
        int steps=0;
        for(int stage=reference+1;stage<=last;stage++){
            double gain=AttributeValue(stageStats[rank,stage],law.Attribute)-baseline;
            if(gain<=0)continue;
            if(firstStep==0)firstStep=gain;
            if(gain<=limit)thresholds[steps++]=gain;
        }
        int roll=Pick(100);
        int target=roll<I("earthArt")?2:roll<I("earthArt")+I("blackArt")?1:0;
        target=Math.Min(target,steps);
        double max=target<steps?thresholds[target]:limit;
        double min=target==0?Math.Min(firstStep,max)*.5:thresholds[target-1];
        int strength=Pick(100);
        law.FixedGain=target==2&&strength==99?max:min+(max-min)*strength/100d;
        int reached=0;
        while(reached<steps&&law.FixedGain>=thresholds[reached])reached++;
        law.Grade=reached==0?Grade.Yellow:reached==1?Grade.Black:Grade.Earth;
        law.Need=rank;
        return true;
    }

    BaseStats FixedArtStats(Actor p,BaseStats stats){
        for(int i=0;i<p.Slots;i++){
            var law=Laws[p.Arts[i]];
            if(law.HasFixedGain&&law.Active(p))return AddFixedArtStats(p,stats);
        }
        return stats;
    }
    BaseStats AddFixedArtStats(Actor p,BaseStats stats){
        Span<Contribution> rows=stackalloc Contribution[3];
        return new(stats.Health+Contributions(p,ArtAttribute.Health,rows),stats.Damage+Contributions(p,ArtAttribute.Damage,rows),
            stats.Defense+Contributions(p,ArtAttribute.Defense,rows),stats.Stamina+Contributions(p,ArtAttribute.Stamina,rows),
            stats.Spirit+Contributions(p,ArtAttribute.Spirit,rows));
    }
    void ClampArtSpirit(Actor p)=>p.Spirit=Math.Min(p.Spirit,Stats(p).Spirit);
}
