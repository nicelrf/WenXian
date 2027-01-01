namespace WenXian.Sim;

// Implemented only by Tests. The compiler erases these calls, including their
// arguments, from the game. Pass observed values; never repeat a roll or search.
public sealed partial class World {
    partial void TraceDecision(Actor actor,MindFrame frame);
    partial void TraceMonth(Actor actor,string branch);
    partial void TraceAction(Actor actor,Work next,long span,string reason);
    partial void TraceFact(Actor actor,Fact fact);
    partial void TraceSurvey(Actor actor,bool local,bool following,bool skipped,uint roll);
    partial void TraceInquiry(Actor actor,Actor contact,MineNews news);
    partial void TraceOreOption(Actor actor,MineNews news,string step,double income,double score);
    partial void TraceOreChoice(Actor actor,MineNews? chosen,int pressure,bool forced);
    partial void TraceMineStage(Actor actor,Mine mine,string stage);
    partial void TraceCargo(Actor actor,Cargo cargo);
    partial void TraceOrePayment(Actor actor,Mine mine,int gross,int owed,int wage,int withheld);
    partial void TraceParty(Outing party,string step,string detail);
    partial void TraceLanding(Actor actor);
    partial void TraceDeparture(Actor actor,int goal,JourneyPurpose purpose,string reason);
    partial void TracePlunder(Actor attacker,Actor target);
    partial void TraceJourney(Actor actor,int goal,JourneyPurpose purpose,string reason);
}
