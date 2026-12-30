using System.Text.Json.Serialization;

namespace WenXian.Sim;

// Distinguish outcomes that share a biography heading. A note is part of
// the original fact, so wording, renames and matching timestamps don't matter.
public enum FactTag : byte {
    None, Attempt, Interrupted, Pill, Tended, Saved, Visit, Lesson, Forgiven,
    Crossed, Flooded, Cave, Kill, Avenged, TrialHurt, TrialWon, TrialLeft, ChildhoodFriend, FriendConflict, Airlift,
    HeavenGrant, MeetingGift, Milestone, Routine, LessonEnded, WildEntry, Covered, UrgentGift, FirstBrush, DualReady,
    MeetOutcome, MissedDate, FirstStrongHunt
}

public sealed partial class Actor {
    [JsonIgnore] internal VoicePast? Recalled;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<int>? LessonsToReport;
}

// The biography is append-only. Fold only unseen facts, lazily, including
// after reload. Never copy prose, pre-render future thoughts or consult another
// actor's private history. A traveller needs no per-contact table until a
// relevant event names another person.
internal sealed class VoicePast {
    internal struct Tie {
        public int Visits,Helped,SavedBy,Grudges,Repaid,Wounds,Lessons;
        public long LastVisit,PreviousVisit,LastCover;
        public bool Forgiven,Ally,LetDown,Teacher,Pupil,Child,DualReady,Covered;
    }
    Dictionary<int,Tie>? ties;
    internal Tie With(int id)=>id>0&&ties!=null?ties.GetValueOrDefault(id):default;
    public int Read,Failures,Overcame,Setbacks,Lessons,FirstLesson=-1,LastLesson=-1,LastTaught=-1,Passed,Created,Relics;
    public int Children,LostChildren,LostKin,LostPupils,LastLostPupil,LastMate,LostMate,Grief,LastGrief;
    public int Injuries,RoadInjuries,Rescued,Helped,Kills,Demons,Clean,Crossings,Caves,TrialWins,TrialMisses,TrialRecovered;
    public bool Flooded,MasterLost,Gift,StrongHunt;
    public FactTag Promotion,LastKill,LastTrial;
    public HashSet<int>? FromMaster,Taught;

    internal void ReadNew(List<Fact> history){
        for(;Read<history.Count;Read++){
            var f=history[Read];
            switch(f.Type){
                case Deed.Fail:
                    // Earlier volumes wrote the interruption immediately after
                    // the demonic episode, before there were explicit tags.
                    if(f.Tag==FactTag.Interrupted||f.Tag==FactTag.None&&Read>0&&
                        history[Read-1].Tick==f.Tick&&history[Read-1].Type is Deed.Devil or Deed.Relapse)break;
                    Failures++;Setbacks++;break;
                case Deed.Win:case Deed.Gift:
                    Overcame=Failures;Failures=0;Promotion=f.Tag;Gift=f.Type==Deed.Gift;break;
                case Deed.Create:Created++;break;
                case Deed.Relic:Relics++;break;
                case Deed.Child:Children++;break;
                case Deed.Marriage:LastMate=f.Other;break;
                case Deed.Bereaved:
                    LostKin++;
                    if(f.Other==LastMate)LostMate=f.Other;
                    if(With(f.Other).Child)LostChildren++;
                    break;
                case Deed.Grief:
                    Grief++;LastGrief=f.Other;
                    var relation=With(f.Other);
                    if(relation.Teacher)MasterLost=true;
                    if(relation.Pupil){LostPupils++;LastLostPupil=f.Other;}
                    break;
                case Deed.Learn when f.Tag==FactTag.Lesson:
                    if(Lessons++==0)FirstLesson=f.Art;
                    LastLesson=f.Art;
                    (FromMaster??=new()).Add(f.Art);
                    break;
                case Deed.Pass when f.Tag==FactTag.Lesson:Passed++;LastTaught=f.Art;(Taught??=[]).Add(f.Art);break;
                case Deed.Injured:
                    Injuries++;
                    if(f.Other==0&&f.Tag==FactTag.None)RoadInjuries++;
                    break;
                case Deed.Devil:case Deed.Relapse:Demons++;break;
                case Deed.Clean:Clean++;break;
            }
            switch(f.Tag){
                case FactTag.FirstStrongHunt:StrongHunt=true;break;
                case FactTag.Tended:case FactTag.Airlift:Helped++;break;
                case FactTag.Saved:Rescued++;break;
                case FactTag.Kill:case FactTag.Avenged:Kills++;LastKill=f.Tag;break;
                case FactTag.Crossed:Crossings++;break;
                case FactTag.Cave:Caves++;break;
                case FactTag.Flooded:Flooded=true;break;
                case FactTag.TrialHurt:case FactTag.TrialLeft:
                    TrialMisses++;LastTrial=f.Tag;break;
                case FactTag.TrialWon:
                    TrialWins++;TrialRecovered=TrialMisses;TrialMisses=0;LastTrial=f.Tag;break;
            }
            if(f.Other<=0)continue;
            var b=With(f.Other);
            switch(f.Type){
                case Deed.Expedition when f.Tag==FactTag.Covered:b.Covered=true;b.LastCover=f.Tick;break;
                case Deed.Learn when f.Tag==FactTag.DualReady:b.DualReady=true;break;
                case Deed.Pupil:b.Pupil=true;break;
                case Deed.Teacher:b.Teacher=true;break;
                case Deed.Child:b.Child=true;break;
                case Deed.Meet when f.Tag==FactTag.Visit:
                    b.Visits++;b.PreviousVisit=b.LastVisit;b.LastVisit=f.Tick;break;
                case Deed.Aid when f.Tag is FactTag.Tended or FactTag.Airlift:b.Helped++;break;
                case Deed.Aid when f.Tag==FactTag.Saved:b.SavedBy++;break;
                case Deed.Injured:b.Wounds++;break;
                case Deed.Pass when f.Tag==FactTag.Lesson:b.Lessons++;break;
                case Deed.Repaid:b.Repaid++;break;
                case Deed.Ally:
                    // The bundled worlds predate the explicit childhood tag.
                    if(f.Tag==FactTag.ChildhoodFriend||f.Text.EndsWith("结为儿时好友",StringComparison.Ordinal))continue;
                    b.Ally=true;break;
                case Deed.Grudge:b.Grudges++;break;
                case Deed.PromiseLost:b.LetDown=true;break;
                case Deed.Peace when f.Tag==FactTag.Forgiven:b.Forgiven=true;break;
                default:continue;
            }
            (ties??=new())[f.Other]=b;
        }
    }
}
public sealed partial class World {
    internal static VoicePast PastOf(Actor p){
        var past=p.Recalled;
        if(past==null||past.Read>p.History.Count)p.Recalled=past=new();
        past.ReadNew(p.History);
        return past;
    }
}
