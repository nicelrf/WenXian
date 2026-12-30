using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

// The source can disappear or move between receiving the text and mastering it.
// Loss is the one-based index of the particular interruption that left the ruin.
public sealed record ArtReceipt(long Tick,int Site,int Years,int Loss=0,int Partner=0);
public sealed class ArtStudy {
    public int Law,Source,Edition,Spent;
    public long Started;
    public Succession Kind;
    public required ArtReceipt Receipt;
    public bool NeedsTeacher,Voluntary;
    [JsonIgnore] public int Required=>Receipt.Years*World.Year;
}

public sealed partial class Actor {
    [field:JsonInclude,JsonPropertyName("studies"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    [JsonIgnore,JsonPropertyName(nameof(Studies))] public List<ArtStudy>? Studies {get;set{field=value;Wake();}}
    public ArtStudy? Studying(int id){
        if(Studies!=null)foreach(var item in Studies)if(item.Law==id)return item;
        return null;
    }
}

public partial class Law {
    [JsonIgnore] public bool TimedStudy=>HasFixedGain||PrivateTeaching;
    [JsonIgnore] internal int RuinReaders;
    [JsonIgnore] public bool RuinOpen=>Shrine>=0&&RuinReaders==0;
}

public sealed partial class World {
    internal static readonly string[] ArtStudyKeys=["studyYellow","studyBlack","studyEarth"];
    public int StudyYears(Law f)=>f.TimedStudy?I(ArtStudyKeys[(int)f.Grade-1]):0;
    public int LessonLength(Actor p,Law f){
        int span=I("lesson")*Month;
        if(!f.TimedStudy)return span;
        var item=p.Studying(f.Id);
        if(item==null)return Math.Min(span,StudyYears(f)*Year);
        return Math.Max(1,Math.Min(span,item.Required)-item.Spent);
    }
    public bool PrioritizeStudy(Actor p,int id){
        if(Get(p.Id)!=p||p.Studying(id) is not {NeedsTeacher:false} item||!Qualified(p,Laws[id]))return false;
        p.Studies!.Remove(item);p.Studies.Insert(0,item);
        return true;
    }
    // Access to another copy never adds time. Only an unfinished oral lesson
    // can be resumed from a different source, keeping its original time budget.
    ArtStudy StartStudy(Actor p,Law f,Succession kind,int source,int edition=0,int partner=0){
        var item=p.Studying(f.Id);
        int years=item?.Receipt.Years??StudyYears(f);
        int loss=kind is Succession.Ruin or Succession.Shared?f.Lineage.Count:0;
        var receipt=new ArtReceipt(Tick,p.Site,years,loss,partner);
        if(item==null){
            item=new(){Law=f.Id,Started=Tick,Receipt=receipt};
            (p.Studies??=[]).Add(item);
        }
        item.Receipt=receipt;item.Kind=kind;item.Source=source;item.Edition=edition;
        item.NeedsTeacher=kind==Succession.Lesson;
        if(loss>0)f.RuinReaders++;
        return item;
    }
    void ReceiveArt(Actor p,Law f,Succession kind,int source,int edition=0,int partner=0){
        if(!CanStudy(p,f))throw new InvalidOperationException("不能重复研习这门功法");
        if(!f.TimedStudy){Study(p,f,kind,source,edition);return;}
        StartStudy(p,f,kind,source,edition,partner);
    }
    public ArtStudy? CurrentStudy(Actor p){
        if(p.Studies==null||p.Encounter!=null||p.BusyField||p.Moving||p.Devil||p.Mind.Interrupted)return null;
        if(p.Act==Learn)return p.Studying(p.Pending);
        if(p.Act is not (Rest or Meditate)||p.Furnace!=null||p.Plan!=null||
            IsPossessed(p)&&Control!.Order=="百工")return null;
        foreach(var item in p.Studies)if(!item.NeedsTeacher&&Qualified(p,Laws[item.Law]))return item;
        return null;
    }
    // One simulation tick belongs to at most one book, including face-to-face tuition.
    void StudyTick(Actor p){
        if(CurrentStudy(p) is not {} item||item.Receipt.Tick>=Tick||p.Since>=Tick)return;
        if(item.NeedsTeacher){
            if(Get(p.Focus) is {Act:Teach} teacher&&teacher.Focus==p.Id&&teacher.Pending==item.Law&&
                teacher.Site==p.Site&&teacher.End>Tick&&item.Spent<item.Required)item.Spent++;
            return; // Paired actions release each other in CompleteLesson.
        }
        if(p.Shop.LastWork==Tick)return;
        if(++item.Spent==item.Required)FinishStudy(p,item);
    }
    public string InstantArtBlock(Actor p,ArtStudy item){
        if(!HasKit(p)||p.Studying(item.Law)!=item)return "这门功法已不在研习中";
        if(!Qualified(p,Laws[item.Law]))return "境界或流派不符";
        if(item.NeedsTeacher&&(p.Act!=Learn||p.Pending!=item.Law||p.Focus!=item.Source||
            Get(item.Source) is not {Act:Teach} teacher||teacher.End<=Tick||teacher.Focus!=p.Id||
            teacher.Pending!=item.Law||teacher.Site!=p.Site))return "须先恢复师徒面授";
        return "";
    }
    public string InstantArt(Actor p,ArtStudy item){
        string block=InstantArtBlock(p,item);
        if(block!="")return block;
        if(item.NeedsTeacher)CompleteLesson(p,true);
        else FinishStudy(p,item,true);
        return "";
    }
    public string InstantCopy(Actor p,Manuscript copy){
        if((uint)copy.Law>=Laws.Count||!Laws[copy.Law].TimedStudy||!ReadCopy(p,copy))return "须持有抄本、本人空闲且符合修习条件";
        FinishStudy(p,p.Studying(copy.Law)!,true);
        return "";
    }
    void FinishStudy(Actor p,ArtStudy item,bool instant=false){
        var f=Laws[item.Law];
        p.Studies!.Remove(item);
        if(p.Studies.Count==0)p.Studies=null;
        Study(p,f,item.Kind,item.Source,item.Edition,item.Receipt,item.Spent);
        bool lesson=item.Kind==Succession.Lesson;
        string from=item.Kind switch{
            Succession.Lesson=>"从"+Who(item.Source)+"受业，",Succession.PersonalCopy=>"据抄本，",
            Succession.SectLibrary=>"据宗门藏书，",Succession.Treasury=>"据宝阁所得卷册，",
            Succession.Archive=>"据留存卷册，",Succession.Shared=>"与同道共参所得，",_=>""
        };
        string how=instant?"受天道点拨，即刻":$"累计研习{Lore.CN(item.Receipt.Years)}年，";
        FactOf(p,Deed.Learn,$"{from}{how}学成《{f.Name}》",
            item.Source,f.Id,tag:lesson?FactTag.Lesson:FactTag.Milestone,also:item.Receipt.Partner);
        if(!lesson&&!instant)EncourageGoal(p,Aspiration.Study,"累积研习，终于学成",8);
        if(lesson){
            TurningPoint(p,VoiceTopic.Lesson,f.Name,item.Source);
            if(item.Voluntary)PupilLearned(p,f,item.Source);
            SettleLesson(p,f);
            if(Get(item.Source) is {} teacher&&teacher.End>Tick&&
               (p.Act!=Learn||teacher.Act!=Teach||p.Focus!=teacher.Id||teacher.Focus!=p.Id))
                (p.LessonsToReport??=[]).Add(f.Id);
        }else if(item.Kind==Succession.Ruin)Think(p,VoiceTopic.Relic,f.Name);
        else React(p,$"《{f.Name}》已经学成，接下来要在实处试一试所悟。",ThoughtKind.TurningPoint);
        RefreshOffers(p);
    }
    void ShareLessonResult(Actor pupil,Actor teacher){
        if(pupil.LessonsToReport is not {} lessons)return;
        for(int i=0;i<lessons.Count;){
            var law=Laws[lessons[i]];
            if(!law.Lineage.Any(t=>t is {Kind:Succession.Lesson}&&t.Person==pupil.Id&&t.Source==teacher.Id)){i++;continue;}
            lessons.RemoveAt(i);
            FactOf(teacher,Deed.Pass,$"与{pupil.Name}相见，亲闻其在面授后自行学成《{law.Name}》",
                pupil.Id,law.Id,personal:true,tag:FactTag.Lesson);
            TurningPoint(teacher,VoiceTopic.Taught,pupil.Name,pupil.Id);
        }
        if(lessons.Count==0)pupil.LessonsToReport=null;
    }
    void ReleaseRuins(Actor p){
        if(p.Studies==null)return;
        foreach(var item in p.Studies){
            if(item.Receipt.Loss==0)continue;
            var f=Laws[item.Law];
            if(f.Shrine>=0&&item.Receipt.Loss==f.Lineage.Count)f.RuinReaders--;
        }
    }
    bool ValidReceipt(Law f,ArtReceipt r,Succession kind,int person,int source,int edition,long until){
        if(!f.TimedStudy||f.Lineage==null||r.Tick<f.Born||r.Tick>until||!ValidSite(r.Site)||r.Years is <1 or >100||
            source==person||kind!=Succession.SectLibrary&&edition!=0||f.PrivateTeaching&&kind!=Succession.Lesson||
            kind!=Succession.Shared&&r.Partner!=0)return false;
        if(kind is Succession.Ruin or Succession.Shared)
            return r.Loss>0&&r.Loss<=f.Lineage.Count&&f.Lineage[r.Loss-1] is {Kind:Succession.Lost} lost&&
                lost.Person==source&&lost.Site==r.Site&&lost.Tick<=r.Tick&&
                (kind==Succession.Ruin||r.Partner!=person&&r.Partner>0&&KnownId(r.Partner));
        if(r.Loss!=0)return false;
        return kind switch{
            Succession.Lesson or Succession.Restored=>!Past.TryGetValue(source,out var dead)||dead.Tick>=r.Tick,
            Succession.PersonalCopy=>true,
            Succession.Treasury=>source==f.Author,
            Succession.SectLibrary=>edition>0&&f.Editions!=null&&edition<=f.Editions.Count&&
                f.Editions[edition-1] is {} copy&&copy.Scribe==source&&copy.Written<=r.Tick&&
                ValidSite(copy.Site)&&Area[copy.Site]==Area[r.Site],
            _=>false
        };
    }
    void CheckStudies(Actor p){
        if(p.Studies==null)return;
        const string error="功法研习进度或来源异常";
        if(p.Child||p.Studies.Count==0)throw new InvalidDataException(error);
        var seen=new HashSet<int>();
        foreach(var item in p.Studies){
            if(item==null||!seen.Add(item.Law)||(uint)item.Law>=Laws.Count||Laws[item.Law] is not {} f||
                p.Arts.Contains(item.Law)||p.SealedArts?.Contains(item.Law)==true||
                item.Receipt is not {} r||!ValidReceipt(f,r,item.Kind,p.Id,item.Source,item.Edition,Tick)||
                item.Started<f.Born||item.Started>r.Tick||item.Spent<0||item.Spent>=item.Required||item.Spent>Tick-item.Started||
                item.NeedsTeacher&&item.Kind!=Succession.Lesson||
                !f.Lineage.Any(t=>t!=null&&t.Kind!=Succession.Lost&&t.Person==item.Source&&t.Tick<=r.Tick))
                throw new InvalidDataException(error);
            if(r.Loss>0&&f.Shrine>=0&&r.Loss==f.Lineage.Count)f.RuinReaders++;
        }
    }
}
