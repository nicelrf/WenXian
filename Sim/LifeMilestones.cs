namespace WenXian.Sim;

public static class LifeMilestones {
    public static bool Includes(Fact fact){
        if(fact.Change!=null||fact.Tag is FactTag.Milestone or FactTag.WildEntry or FactTag.Covered or
            FactTag.UrgentGift or FactTag.FirstBrush or FactTag.DualReady or FactTag.MeetOutcome or FactTag.MissedDate or
            FactTag.FirstStrongHunt)return true;
        if(fact.Tag is FactTag.Routine or FactTag.MeetingGift)return false;
        return fact.Type switch{
            Deed.Start or Deed.Birth or Deed.ComingOfAge or Deed.Die or Deed.Rename or
            Deed.Win or Deed.Gift or Deed.Vow or Deed.Discipline or Deed.Create or Deed.Teacher or
            Deed.Pupil or Deed.FoundSect or Deed.Succession or Deed.Marriage or Deed.Child or
            Deed.Bereaved or Deed.Grief or Deed.Devil or Deed.Clean or Deed.Lucid or Deed.Relapse or
            Deed.Exposed or Deed.Redress or Deed.Testament or Deed.Repaid or Deed.Peace or Deed.Relic or
            Deed.Inherit or Deed.Grudge or Deed.Ward or Deed.Reunion=>true,
            Deed.Aid=>fact.Tag is FactTag.Saved or FactTag.Airlift,
            Deed.Cross=>fact.Tag==FactTag.Crossed,
            Deed.Injured=>fact.Tag==FactTag.TrialHurt,
            Deed.Move=>fact.Tag is FactTag.Cave or FactTag.Flooded,
            Deed.Membership or Deed.Equipment or Deed.Evidence=>fact.Other>0,
            Deed.Treasure=>fact.Other>0||fact.Tag==FactTag.HeavenGrant,
            Deed.Duel=>fact.Tag is FactTag.Kill or FactTag.Avenged,
            Deed.Learn or Deed.Pass=>fact.Tag==FactTag.Lesson,
            Deed.Ally=>fact.Tag!=FactTag.ChildhoodFriend,
            _=>false
        };
    }
}

public sealed partial class World {
    void LifeEvent(Actor person,Deed kind,string fact,string thought,int other=0,int art=-1,
        List<int>? companions=null,bool chronicle=false,FactTag tag=FactTag.Milestone){
        FactOf(person,kind,fact,other,art,major:chronicle,personal:!chronicle,tag:tag,companions:companions);
        React(person,thought,ThoughtKind.TurningPoint);
    }
}
