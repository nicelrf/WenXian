using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class Actor {
    // Missing distance, in cells. One li of escape counts as one cell.
    [field:JsonInclude,JsonPropertyName("toolSpent"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    [JsonIgnore,JsonPropertyName(nameof(ToolSpent))] public double ToolSpent {get;set{field=value;WakeBalance();}}
    [field:JsonInclude,JsonPropertyName("escapeSpent"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    [JsonIgnore,JsonPropertyName(nameof(EscapeSpent))] public double EscapeSpent {get;set{field=value;WakeBalance();}}
    // Range recovery wakes the balance check but cannot move an existing
    // ground trail. Any hold or change to the actual leg still drops it.
    void WakeBalance(){
        if(Activity is {} watch)watch.Due[ActivitySlot]=0;
    }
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
    double FlightDistance(Actor p,FootLeg leg,SwordPass pass){
        double Along(long tick){
            double t=pass.Sample(tick,p.AirRatio).Along;
            return leg.Water?.Position(t)??t;
        }
        return leg.Flight/p.AirRatio*(Along(Tick)-Along(Tick-1));
    }
    // A flight or an outstanding range debt normally wakes the full service
    // pass every tick. Workers may sample uncomplicated legs, but never spend
    // a balance, delay a flight or edit another actor. Wake() and a roster
    // rebuild both clear the marker if an earlier event changed the journey.
    const long SampledFlight=long.MinValue;
    readonly record struct FlightSample(double Distance,double Fatigue,int Capacity);
    FlightSample[] flightSamples=[];
    void SampleFlights(int block){
        int end=Math.Min(rowCount,(block+1)*256);
        for(int i=block*256;i<end;i++){
            if(activity.Due[i]!=0)continue;
            ref readonly var r=ref rows[i];
            if(r.Special||r.Child||r.Building||r.End<=Tick)continue;
            var p=r.Person;
            var leg=p.Leg;
            if(p.ToolSpent<=0&&p.EscapeSpent<=0&&leg is not {Flight:>0})continue;
            if(p.Until<=Tick||p.NaturalEnd==Tick||p.Moment.Lead==p.Id||
               p.BusyField||p.Party!=null||p.Studies!=null||p.Manuals!=null||
               p.IdleFoot!=null&&p.Act==Work.Rest||p.Id==PossessedId||
               r.Step is {Wait:true}||leg?.Water!=null||leg!=null&&!p.OwnJourney)continue;
            double distance=-1,fatigue=-1;
            if(leg is {Flight:>0}){
                var pass=leg.Passage(p);
                if(Tick>pass.Start&&Tick-1<pass.End){
                    if(p.Act==Work.Rejoin&&Tick-1<=pass.Start)continue;
                    distance=FlightDistance(p,leg,pass);
                }
            }
            if(leg is {Style:not Gait.Stroll}){
                ref readonly var planned=ref activity.Stamina[i];
                fatigue=planned.At==Tick&&r.Ground&&activity.Trail[i].At==Tick?
                    planned.Value:leg.Spent(LegDistance(p,leg,Tick));
            }
            flightSamples[i]=new(distance,fatigue,leg?.FlightCapacity??0);
            activity.Due[i]=SampledFlight;
        }
    }
    void ApplyFlight(int slot,Actor p,double recovery){
        ref readonly var sample=ref flightSamples[slot];
        activity.Due[slot]=0;
        if(sample.Distance<0)RecoverFlight(p);
        else SpendFlight(p,p.Mode,sample.Distance,sample.Capacity);
        if(sample.Fatigue>=0)p.Fatigue=sample.Fatigue;
        else if(p.Fatigue>0)StepStamina(p,recovery);
    }
    // A trail can contain two long walks and a single airborne segment.
    // Use the same clock as the moving foot, including shorelines and holds.
    void StepFlightBalance(Actor p){
        if(p.Pilot!=null||p.CrossingId!=0||p.Rescuing!=0||p.Rescue!=null||p.Water!=null||
           p.Party is {SkyRace:true,Stage:OutingStage.Pause})return;
        if(p.Leg is {Flight:>0} leg&&p.OwnJourney){
            var pass=leg.Passage(p);
            if(Tick>pass.Start&&Tick-1<pass.End){
                if(p.Step is {Wait:true} held&&held.Matches(p,Tick-1))return;
                // A guided round trip reverses its trail without a new route
                // search. Wait at the return bank if the outward leg used it up.
                if(p.Act==Work.Rejoin&&Tick-1<=pass.Start&&NeedsReturnRange(p,leg)){
                    DelayFootClock(p);
                    if(p.Wards!=null)foreach(var child in p.Wards)if(child.Passenger)child.Until=p.Until;
                    RecoverFlight(p);
                    return;
                }
                SpendFlight(p,p.Mode,FlightDistance(p,leg,pass),leg.FlightCapacity);
                return;
            }
        }
        RecoverFlight(p);
    }
}
