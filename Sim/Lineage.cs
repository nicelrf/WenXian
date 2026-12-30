using static WenXian.Sim.Work;

namespace WenXian.Sim;
public enum LawCondition { Any, Home, Travel, Contact }
public enum Succession { Founder, Lesson, Lost, Ruin, Shared, Restored, Archive, Treasury, SectLibrary, PersonalCopy, Soul }
public sealed record LibraryEdition(int Sect,int Scribe,int Site,long Written);
public partial class Law {
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<LibraryEdition>? Editions;
}
public sealed record Transmission(Succession Kind,int Person,string Name,int Source,string SourceName,
    long Tick,int Site,int Generation){
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Edition {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int GeoEdition {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ArtReceipt? Receipt {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int StudyTicks {get;init;}
}

// Each successful acquisition appends once. An interruption is a separate event.
// Generation follows the actual source of this technique, not the apprentice tree.
public sealed partial class World
{
    static int GenerationOf(Law law,int person){
        for(int i=law.Lineage.Count-1;i>=0;i--)
            if(law.Lineage[i].Person==person)return law.Lineage[i].Generation;
        return 0;
    }
    void Study(Actor a,Law law,Succession kind,int source=0,int edition=0,ArtReceipt? receipt=null,int studyTicks=0){
        if(!CanStudy(a,law)||law.TimedStudy&&kind!=Succession.Founder&&receipt==null)
            throw new InvalidOperationException("不符合功法学习条件");
        int generation=GenerationOf(law,source);
        law.Lineage.Add(new(kind,a.Id,a.Name,source,source==0?"":Who(source),Tick,a.Site,
            kind==Succession.Founder?1:generation==0?0:generation+1){Edition=edition,GeoEdition=GeoEdits.Count,Receipt=receipt,StudyTicks=studyTicks});
        a.Arts.Add(law.Id);law.Holders++;
        if(law.Shrine>=0){law.Shrine=-1;law.ShrineRoute="";law.RuinReaders=0;shrines.Remove(law);}
        if(!a.ManualArts&&a.Path!=Discipline.None&&a.Arts.Count>1)ConsiderArt(a,a.Arts.Count-1);
        ClampArtSpirit(a);
    }
    void LoseLaw(Actor a,Law law,string where){
        if(--law.Holders!=0)return;
        law.Lineage.Add(new(Succession.Lost,a.Id,a.Name,0,"",Tick,a.Site,GenerationOf(law,a.Id)){GeoEdition=GeoEdits.Count});
        if(law.PrivateTeaching)return;
        Abandon(law,a.Site);
        law.ShrineRoute=a.Moving?where:"";
    }

    internal void RestoreLineage(){
        int[] counts=new int[Laws.Count];
        foreach(var law in Laws)if(law!=null)law.RuinReaders=0;
        foreach(var p in People){
            CheckSealedArts(p,counts);
            CheckStudies(p);
            foreach(int id in p.Arts){
                if(Laws[id] is not {} law||!Qualified(p,law))throw new InvalidDataException("所习功法与流派或境界不符");
                counts[id]++;
            }
            if(p.Act is Teach or Learn){
                if((uint)p.Pending>=Laws.Count||Get(p.Focus) is not {} other||other.Focus!=p.Id||other.Pending!=p.Pending||
                    (p.Act==Learn?other.Act!=Teach||!CanStudy(p,Laws[p.Pending])||
                        Laws[p.Pending].TimedStudy&&!(p.Studying(p.Pending) is {NeedsTeacher:true} item&&item.Source==p.Focus)
                        :other.Act!=Learn||!p.Arts.Contains(p.Pending)))
                    throw new InvalidDataException("研习中的功法或师徒记录异常");
            }
            if(p.LastSpellForm>Actor.SpellForms)throw new InvalidDataException("施法动作序号异常");
            ValidateWolves(p);
            if(p.Stress is <0 or >100||!double.IsFinite(p.Stress)||p.Devil&&!p.DarkPath||p.DarkPath&&!p.Scar||
                p.SteadyMonths is <0 or >=120||p.SteadyMonths>0&&(!p.DarkPath||p.Devil)||
                p.Suspended is {} stop&&(stop.Count>3||stop.Distinct().Count()!=stop.Count||stop.Any(id=>!p.Slotted(id))))
                throw new InvalidDataException("心魔或功法运转状态异常");
        }
        foreach(var f in Laws){
            if(f==null||!ValidSkills(f)||(uint)f.Id>=Laws.Count||Laws[f.Id]!=f||!ValidSite(f.Site)||f.Shrine!=-1&&!ValidSite(f.Shrine)||
               f.Holders!=counts[f.Id]||(!f.PrivateTeaching&&f.Holders==0)!=(f.Shrine>=0)||f.PrivateTeaching&&f.Editions!=null||
               f.Up is <0 or >7||f.Down is <0 or >7||f.Kind is <0 or >3||f.Need is <0 or >4||
               f.Cost is <0 or >100||f.Power is <1 or >100||!Enum.IsDefined(f.Condition)||f.Lineage==null)
                throw new InvalidDataException("功法持有记录不符");
            CheckLineage(f);
        }
    }
    void CheckLineage(Law f){
        const string error="功法授受记录不符";
        if(f.Heirs!=null||f.Lineage.Count==0||f.Lineage[0] is not {Kind:Succession.Founder})
            throw new InvalidDataException(error);
        var known=new Dictionary<int,int>();
        // A later flood or extinction cannot invalidate a lesson from an earlier copy.
        // Keep the copyist and court identity, not a second physical manuscript.
        if(f.Editions!=null)foreach(var e in f.Editions){
            if(e==null||Dynasties==null||!Dynasties.TryGetValue(e.Sect,out var court)||court==null||e.Written<court.Founded||
                !ValidSite(e.Site)||e.Written<f.Born||e.Written>Tick||
                !f.Lineage.Any(t=>t!=null&&t.Person==e.Scribe&&t.Kind!=Succession.Lost&&t.Tick<=e.Written)||
                Past.TryGetValue(e.Scribe,out var scribe)&&scribe.Tick<e.Written)throw new InvalidDataException(error);
        }
        Transmission? lost=null;
        long time=-1;int living=0;
        foreach(var t in f.Lineage){
            if(t==null||!Enum.IsDefined(t.Kind)||f.PrivateTeaching&&t.Kind is not (Succession.Founder or Succession.Lesson or Succession.Lost or Succession.Soul)||
                t.Kind!=Succession.SectLibrary&&t.Edition!=0||t.Tick>Tick||t.Tick< -1||t.StudyTicks<0||
                t.StudyTicks>(t.Receipt?.Years??0)*Year||t.StudyTicks>0&&t.StudyTicks>t.Tick-f.Born||
                t.Tick>=0&&(t.Tick<time||!ValidSite(t.Site)))throw new InvalidDataException(error);
            if(t.Tick>=0)time=t.Tick;
            var p=Get(t.Person);
            bool legacyLoss=t is {Kind:Succession.Lost,Person:0,Tick:-1,Generation:0};
            if(!legacyLoss&&(string.IsNullOrEmpty(t.Name)||p==null&&!Past.ContainsKey(t.Person)||
                Past.TryGetValue(t.Person,out var dead)&&dead.Tick<t.Tick))
                throw new InvalidDataException(error);
            if(t.Kind==Succession.Lost){
                if(lost!=null||!ValidSite(t.Site)||t.Source!=0||t.Receipt!=null||!legacyLoss&&
                    (p!=null||Past[t.Person].Tick!=t.Tick||Past[t.Person].Site!=t.Site||
                     !known.TryGetValue(t.Person,out var last)||last!=t.Generation))throw new InvalidDataException(error);
                lost=t;continue;
            }
            int prior=known.GetValueOrDefault(t.Source);
            bool correct=t.Receipt is {} r?
                known.ContainsKey(t.Source)&&ValidReceipt(f,r,t.Kind,t.Person,t.Source,t.Edition,t.Tick):
                t.Kind switch{
                Succession.Founder=>known.Count==0&&t.Person==f.Author&&t.Tick==f.Born&&t.Tick>=0&&t.Site==f.Site&&t.Source==0,
                Succession.Archive=>t.Tick==-1&&t.Site==-1&&t.Source==0,
                Succession.PersonalCopy=>t.Tick>=f.Born&&known.ContainsKey(t.Source),
                Succession.Treasury=>t.Source==f.Author&&known.ContainsKey(t.Source)&&t.Tick>=f.Born,
                Succession.SectLibrary=>t.Tick>=0&&known.ContainsKey(t.Source)&&f.Editions!=null&&t.Edition>0&&
                    t.Edition<=f.Editions.Count&&f.Editions[t.Edition-1] is {} copy&&copy.Scribe==t.Source&&
                    copy.Written<=t.Tick&&Area[t.Site]==Area[copy.Site],
                Succession.Ruin=>lost!=null&&t.Source==lost.Person&&t.Site==lost.Site&&t.Tick>=0,
                _=>t.Tick>=0&&known.ContainsKey(t.Source)&&(!Past.TryGetValue(t.Source,out var origin)||origin.Tick>=t.Tick)
            };
            int gen=t.Kind==Succession.Founder?1:prior==0?0:prior+1;
            if(!correct||lost!=null&&t.Receipt==null&&t.Kind is not (Succession.Ruin or Succession.Treasury or Succession.SectLibrary or Succession.PersonalCopy)||t.Generation!=gen||!known.TryAdd(t.Person,gen))
                throw new InvalidDataException(error);
            lost=null;
            if(p!=null){
                if(!p.Arts.Contains(f.Id)&&p.SealedArts?.Contains(f.Id)!=true)throw new InvalidDataException(error);
                living++;
            }
        }
        if(living!=f.Holders||(f.PrivateTeaching?-1:lost?.Site??-1)!=f.Shrine)throw new InvalidDataException(error);
    }
}
