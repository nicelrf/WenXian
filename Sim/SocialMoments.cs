using System.Text.Json.Serialization;

namespace WenXian.Sim;

// A brief reaction to something that has already happened. These never own
// a decision, hold a traveller, grant a benefit or consume a random draw.
public enum Gesture : byte {
    None, Visit, Ally, Couple, Decline, Newborn, Apprentice, Reunion, Farewell,
    Learned, Gift, Pills, Scroll, Trade, Tend, Reconcile, Apology, Confront,
    Explore, Introduce, Spar, Rescue, Refuse
}
public readonly record struct SocialMoment(Gesture Kind,int Lead,int Peer,long Start,int Duration,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool AtTent=false);

public sealed partial class Actor {
    [field:JsonInclude,JsonPropertyName("moment"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    [JsonIgnore,JsonPropertyName(nameof(Moment))] public SocialMoment Moment {get;set{field=value;Wake();}}
}

public sealed partial class World {
    // Times are animation lengths in ticks, never added to the work deadline.
    static int MomentLength(Gesture kind)=>kind switch {
        Gesture.Tend or Gesture.Couple or Gesture.Newborn=>Month,
        Gesture.Farewell or Gesture.Apprentice or Gesture.Explore=>30,
        Gesture.Trade or Gesture.Spar=>16,
        _=>22
    };
    // Several events can resolve in one tick. A purchase or a new friendship
    // should not displace the gift or the lesson that brought this pair here.
    static int MomentOrder(Gesture kind)=>kind switch {
        Gesture.Trade=>1,
        Gesture.Visit or Gesture.Explore=>2,
        Gesture.Ally=>3,
        Gesture.Couple or Gesture.Newborn or Gesture.Tend or Gesture.Farewell=>5,
        _=>4
    };
    bool CanPerform(Actor p,Gesture kind,bool lead){
        if(p.Child||p.Moving||p.End<=Tick||p.Encounter!=null||p.BusyField||p.Cargo.Count!=0||
            p.TalkWith!=0||p.Party!=null||p.Plan!=null||p.Mind.Interrupted||p.Refining||p.Unloading!=null||
            p.TaskMine>=0||p.RescueBank>=0||AtBench(p)||InCampaign(p))return false;
        return p.Act switch {
            Work.Rest or Work.Meditate=>true,
            Work.Aid=>lead&&kind==Gesture.Tend,
            Work.Heal=>lead?kind==Gesture.Refuse:kind is Gesture.Tend or Gesture.Rescue,
            Work.Court=>lead&&kind==Gesture.Couple,
            Work.Raise=>lead&&kind==Gesture.Newborn,
            Work.Reconcile=>lead&&kind==Gesture.Reconcile,
            Work.Revenge=>lead?kind==Gesture.Confront:kind is Gesture.Apology or Gesture.Scroll,
            Work.Share=>lead&&kind==Gesture.Scroll,
            Work.Hoard=>kind==Gesture.Explore,
            _=>false
        };
    }
    public bool TryMoment(Actor p,out SocialMoment m){
        m=p.Moment;
        if(m.Kind is Gesture.None or >Gesture.Refuse||m.Start<0||Tick<m.Start||Tick-m.Start>=m.Duration||
            m.Duration!=MomentLength(m.Kind)||
            m.Lead==m.Peer||Get(p.Id)!=p)return false;
        bool lead=p.Id==m.Lead;
        return (lead||p.Id==m.Peer)&&Get(lead?m.Peer:m.Lead) is {} q&&q.Moment==m&&
            (m.AtTent?OnMap(p)==OnMap(q)&&(lead?AtFoundingTent(p,q):AtFoundingTent(q,p)):p.Site==q.Site)&&
            CanPerform(p,m.Kind,lead)&&CanPerform(q,m.Kind,!lead);
    }
    void EndMoment(Actor p){
        var m=p.Moment;
        if(m.Kind==Gesture.None)return;
        p.Moment=default;
        if(Get(m.Lead==p.Id?m.Peer:m.Lead) is {} q&&q.Moment==m)q.Moment=default;
    }
    internal void ShowMoment(Gesture kind,Actor lead,Actor peer,bool atTent=false){
        if(kind==Gesture.None||lead==peer||!atTent&&lead.Site!=peer.Site||Get(lead.Id)!=lead||Get(peer.Id)!=peer||
            !CanPerform(lead,kind,true)||!CanPerform(peer,kind,false))return;
        bool Busy(Actor p)=>TryMoment(p,out var prior)&&MomentOrder(prior.Kind)>=MomentOrder(kind);
        if(Busy(lead)||Busy(peer))return;
        EndMoment(lead);EndMoment(peer);
        lead.Moment=peer.Moment=new(kind,lead.Id,peer.Id,Tick,MomentLength(kind),atTent);
    }
}
