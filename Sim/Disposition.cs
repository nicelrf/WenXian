using System.Text.Json.Serialization;
using static WenXian.Sim.Lore;

namespace WenXian.Sim;

// From/To index the same 42 entries as placement, preferences and search.
public sealed record HeartChange(int? From,int? To,string Cause,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] HeartTrace? Trace=null);

public sealed class Impression {
    public int Kind,Points,Events;
    public long Since;
    public string FirstCause="";
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public HeartTrace? Trace;
    [JsonIgnore] public long LastAt=>Trace?.Moments[^1].Tick??Since;
    [JsonIgnore] public int Total=>Trace?.Total??Points*100;
}
public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<Impression>? Impressions;
}

public sealed partial class World {
    public string NatureSource(Actor p,int id){
        for(int i=p.History.Count-1;i>=0;i--){
            var fact=p.History[i];
            if(fact.Change is {To:{} gained} change&&gained==id)
                return $"{1+fact.Tick/Year}年{1+fact.Tick/Month%12}月 · {change.Cause}";
        }
        return "入世时已有";
    }
    void CountTrip(Actor p){
        p.Trips++;p.Depth++;if(p.Site==p.Home)p.Journey=0;
    }
    // Initialized on demand, after the 42 profiles and conflict table have loaded.
    static class HeartIndex {
        internal static readonly Dictionary<string,int> ByName=Natures.Select((n,i)=>(n.Name,i)).ToDictionary(x=>x.Name,x=>x.i);
    }
    internal static int HeartId(string name)=>HeartIndex.ByName[name];
    internal static bool HasNature(Actor p,string name)=>p.NatureKeys.Contains(HeartId(name));
    internal static bool ValidHeart(Actor p,long now){
        if(p.Impressions is {} marks){
            if(marks.Count>Natures.Length)return false;
            long seen=0;
            foreach(var m in marks){
                if(m==null||(uint)m.Kind>=Natures.Length||(seen&(1L<<m.Kind))!=0||
                    m.Since<0||m.Since>now||m.Points is <0 or >6||m.Events<0||m.Events>m.Points||
                    2*m.Events<m.Points||(m.Points==0)!=p.NatureKeys.Contains(m.Kind)||
                    m.Points>0&&string.IsNullOrWhiteSpace(m.FirstCause))return false;
                if(m.Trace is {} t){
                    if(!t.Valid(m.Since,now)||t.Total>=t.Need||t.Events!=m.Events||
                        t.Total<72*m.Points||t.Total>140*m.Points)return false;
                }else if(m.Points>3)return false;
                seen|=1L<<m.Kind;
            }
        }
        foreach(var e in p.History)if(e.Change is {} h){
            if(e.Type!=Deed.Tempered||e.Tick<p.Start||e.Tick>now||h.From==h.To||string.IsNullOrWhiteSpace(h.Cause)||
               h.From is {} a&&(uint)a>=Natures.Length||h.To is {} b&&(uint)b>=Natures.Length||
               h.Trace is {} t&&(!t.Valid(p.Start,e.Tick)||t.Moments[^1].Tick!=e.Tick||t.Total<t.Need))return false;
        }
        return true;
    }

    static Impression? Mark(Actor p,int id){
        if(p.Impressions!=null)foreach(var m in p.Impressions)if(m.Kind==id)return m;
        return null;
    }
    // Positive points are evidence, never a hidden preference multiplier.
    // At zero, Since is the last time this existing disposition was reinforced.
    internal void Shape(Actor p,Experience field,string name,string why,int strength=1,int other=0){
        int id=HeartId(name);
        if(strength is <1 or >2||string.IsNullOrWhiteSpace(why))throw new ArgumentException("心性变化须有事由");
        var marks=p.Impressions??=new(3);
        for(int i=marks.Count-1;i>=0;i--){
            var pending=marks[i];
            if(pending.Points==0)continue;
            if(conflicts[pending.Kind,id]||CurrentMark(pending) is not {} active)marks.RemoveAt(i);
            else marks[i]=active;
        }
        if(Mark(p,id) is not {} m){
            m=new(){Kind=id,Since=Tick};marks.Add(m);
        }
        if(p.NatureKeys.Contains(id)){m.Since=Tick;return;}
        if(m.Events==0)m.FirstCause=why;
        int gain=strength*Feeling(p,field),need=HeartNeed(p,id);
        var moment=new HeartMoment(Tick,field,strength,gain,why);
        var trace=new HeartTrace(m.Total+gain,need,m.Events+1,m.Trace is {} previous?[..previous.Moments,moment]:[moment]);
        m.Points+=strength;m.Events++;
        if(trace.Total<need){
            m.Trace=trace;
            return;
        }
        var old=p.NatureKeys;

        // Never allow a contradictory combination, even for a single decision.
        // A full, unrelated set requires twice the evidence. Keep recent convictions.
        var kept=new List<int>(3);var removed=new List<int>(3);
        foreach(int prior in old){
            if(conflicts[prior,id])removed.Add(prior);else kept.Add(prior);
        }
        if(kept.Count==3){
            int least=old[0];
            foreach(int prior in old)
                if((Mark(p,prior)?.Since??p.Start)<(Mark(p,least)?.Since??p.Start))least=prior;
            removed.Add(least);kept.Remove(least);
        }
        kept.Add(id);p.NatureIds=kept.ToArray();
        foreach(int prior in removed)if(Mark(p,prior) is {} past)marks.Remove(past);
        string cause=why;
        if(m.Events==2&&m.FirstCause!=why&&m.FirstCause.Length+why.Length<=20)
            cause="先"+m.FirstCause+"，后"+why;
        else if(m.Events>1)cause+=$"（相关经历{m.Events}次）";
        m.Since=Tick;m.Points=m.Events=0;m.FirstCause="";
        m.Trace=null;
        void Record(int? from,int? to){
            string result=from is {} a
                ?to is {} b?$"由「{Natures[a].Name}」转为「{Natures[b].Name}」":$"「{Natures[a].Name}」消退"
                :$"养成「{name}」";
            FactOf(p,Deed.Tempered,cause+"，"+result,other,personal:true,change:new(from,to,cause,trace));
        }
        for(int i=1;i<removed.Count;i++)Record(removed[i],null);
        Record(removed.Count==0?null:removed[0],id);
        if(p.Voice?.Tick!=Tick)
            React(p,other>0?$"经了与{Who(other)}这一番往来，才发觉自己对这类事的看法已经变了。":
                "如今再碰上同样的事，我大概会作出不同的选择。",ThoughtKind.TurningPoint);
        if(NatureWeight>0)ReconsiderGoal(p,"经历"+cause+"，心性养成「"+name+"」");
        RefreshOffers(p);
    }
}
