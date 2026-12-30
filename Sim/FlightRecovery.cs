using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class Actor {
    // Missing distance, in cells. One li of escape counts as one cell.
    [field:JsonInclude,JsonPropertyName("toolSpent"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    [JsonIgnore,JsonPropertyName(nameof(ToolSpent))] public double ToolSpent {get;set{field=value;Wake();}}
    [field:JsonInclude,JsonPropertyName("escapeSpent"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    [JsonIgnore,JsonPropertyName(nameof(EscapeSpent))] public double EscapeSpent {get;set{field=value;Wake();}}
    [JsonIgnore] internal long FlightSpentAt=-1;
}

public sealed partial class World {
    internal static readonly string[] FlightRecoveryKeys=["flightRecovery0","flightRecovery1","flightRecovery2","flightRecovery3","flightRecovery4"];
    public int FlightPerYear(Actor p)=>I(FlightRecoveryKeys[p.Rank]);
    public int FlightCapacity(Actor p,Way way)=>way switch{
        Way.Sword=>I("swordRange"),Way.Boat=>I("boatRange"),Way.Escape=>Range(p),_=>0
    };
    static double AvailableRange(Actor p,Way way,int capacity){
        if(capacity==int.MaxValue)return capacity;
        double left=capacity-(way==Way.Escape?p.EscapeSpent:p.ToolSpent);
        return left<1e-8?0:left;
    }
    public double FlightLeft(Actor p,Way way)=>AvailableRange(p,way,FlightCapacity(p,way));
    internal Way FlightForDistance(Actor p,double length)=>CombatFlightBlocked(p)?Way.Road:FlightInRange(p,length);
    Way FlightInRange(Actor p,double length){
        if(p.Rank>=2&&FlightLeft(p,Way.Escape)+1e-8>=length)return Way.Escape;
        bool sword=p.Sword>0&&length<=FlightLeft(p,Way.Sword)+1e-8;
        bool boat=p.Boat>0&&length<=FlightLeft(p,Way.Boat)+1e-8;
        return boat&&(!sword||p.PreferBoat)?Way.Boat:sword?Way.Sword:Way.Road;
    }
    void SpendFlight(Actor p,Way way,double distance,int capacity){
        if(capacity is 0 or int.MaxValue||distance<=0)return;
        p.FlightSpentAt=Tick;
        if(way==Way.Escape)p.EscapeSpent+=distance;
        else p.ToolSpent+=distance;
    }
    void RecoverFlight(Actor p){
        if(p.FlightSpentAt==Tick)return;
        double amount=(double)FlightPerYear(p)/Year;
        p.ToolSpent=p.ToolSpent<=amount+1e-8?0:p.ToolSpent-amount;
        p.EscapeSpent=p.EscapeSpent<=amount+1e-8?0:p.EscapeSpent-amount;
    }
    static bool NeedsReturnRange(Actor p,FootLeg leg)=>leg.FlightCapacity>0&&
        leg.Flight/p.AirRatio>AvailableRange(p,p.Mode,leg.FlightCapacity)+1e-8;
    bool WaitingForFlight(Actor p)=>p.Act==Work.Rejoin&&p.AirStep>=0&&p.Leg is {Flight:>0} leg&&
        leg.Passage(p).Start-Tick is >=0 and <1&&NeedsReturnRange(p,leg);
    // A trail can contain two long walks and a single airborne segment.
    // Use the same clock as the moving foot, including shorelines and holds.
    void StepFlightBalance(Actor p){
        if(p.Pilot!=null||p.CrossingId!=0||p.Rescuing!=0||p.Rescue!=null||p.Water!=null||
           p.Party is {SkyRace:true,Stage:OutingStage.Pause})return;
        if(p.Leg is {Flight:>0} leg&&p.OwnJourney){
            var pass=leg.Passage(p);
            if(Tick>pass.Start&&Tick-1<pass.End){
                if(p.Step is {Wait:true} held&&held.Matches(p,Tick-1))return;
                double span=leg.Flight/p.AirRatio;
                // A guided round trip reverses its trail without a new route
                // search. Wait at the return bank if the outward leg used it up.
                if(p.Act==Work.Rejoin&&Tick-1<=pass.Start&&NeedsReturnRange(p,leg)){
                    DelayFootClock(p);
                    if(p.Wards!=null)foreach(var child in p.Wards)if(child.Passenger)child.Until=p.Until;
                    RecoverFlight(p);
                    return;
                }
                double Along(long tick){
                    double t=pass.Sample(tick,p.AirRatio).Along;
                    return leg.Water?.Position(t)??t;
                }
                SpendFlight(p,p.Mode,span*(Along(Tick)-Along(Tick-1)),leg.FlightCapacity);
                return;
            }
        }
        RecoverFlight(p);
    }
}
