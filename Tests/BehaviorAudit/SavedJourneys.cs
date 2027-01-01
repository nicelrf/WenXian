using System.Text.Json;
using System.Text;

namespace WenXian.Sim;

// Existing saves do not have decision traces. A receipt proves work, not the
// reason for travelling. History indexes (not today's attributes) give rank and office.
internal static class SavedJourneys {
    internal sealed record Receipt(int Actor,int Index,long Tick,int Door,int? GradeToday,string? MineToday,
        int? Rank,string? Realm,int? Court,string? Office,int? Gross,string Text);
    internal sealed record Leg(int Actor,long Outbound,long Return,long Start,long Arrive,long Leave,long Back,
        int SectOut,int SectBack,string Origin,string Stop,string ReturnFrom,string ReturnedTo,int JournalEntries,
        int Shifts,Receipt? Single,bool ExactDoor,bool Immediate,long FlightTicks,long StayTicks);

    static int? ReadGross(string text){
        const string phrase="出洞，采得";
        int start=text.IndexOf(phrase,StringComparison.Ordinal);
        if(start<0)return null;
        start+=phrase.Length;
        int end=text.IndexOf("枚灵石",start,StringComparison.Ordinal);
        return end>start&&int.TryParse(text.AsSpan(start,end-start),out int amount)?amount:null;
    }

    internal static object Review(World w,string output,int? focus,JsonSerializerOptions json){
        var compact=new JsonSerializerOptions(json){WriteIndented=false};
        var mouths=w.Mines.Values.Where(m=>m.Mouth>=0).ToLookup(m=>m.Mouth);
        var all=new List<Receipt>();
        using(var lines=new StreamWriter(Path.Combine(output,"receipts.jsonl"),false,new UTF8Encoding(false))){
            foreach(var p in w.People)for(int i=0;i<p.History.Count;i++){
                var f=p.History[i];
                if(f.Type!=Deed.Craft||!f.Text.Contains("出洞，采得",StringComparison.Ordinal))continue;
                var mark=p.LifeAt(i);
                var sites=mouths[f.Where];
                var now=sites.Count()==1?sites.First():null;
                var r=new Receipt(p.Id,i,f.Tick,f.Where,now?.Grade,now?.Name,mark?.Rank,mark?.Realm,mark?.Court,mark?.Office,ReadGross(f.Text),f.Text);
                all.Add(r);
                lines.WriteLine(JsonSerializer.Serialize(r,compact));
            }
        }
        var index=all.ToLookup(r=>r.Actor);
        var pairs=new List<Leg>();
        int possible=0,unavailable=0;
        foreach(var group in w.Crossings.GroupBy(t=>t.Person)){
            var actor=w.Get(group.Key);
            Crossing? previous=null;
            foreach(var c in group.OrderBy(t=>t.Start).ThenBy(t=>t.Id)){
                var a=previous;
                previous=c;
                if(a==null||a.Mode!=Way.Flight||c.Mode!=Way.Flight||a.End<0||c.End<0||
                   a.Result!="抵达"||c.Result!="抵达"||a.End>c.Start||
                   w.Area[a.From]!=w.Area[c.To]||w.Area[a.To]!=w.Area[c.From]||
                   w.IsGreatWild(w.Area[a.From])||w.IsGreatWild(w.Area[a.To]))continue;
                possible++;
                if(actor==null){unavailable++;continue;}
                var facts=actor.History.Count(f=>f.Tick>=a.End&&f.Tick<=c.Start);
                var receipts=index[actor.Id].Where(r=>r.Tick>=a.End&&r.Tick<=c.Start).ToArray();
                var same=a.To==c.From&&receipts.Length>0&&receipts.All(r=>r.Door==a.To);
                bool immediate=same&&receipts.Length==1&&c.Start==receipts[0].Tick+1;
                pairs.Add(new(actor.Id,a.Id,c.Id,a.Start,a.End,c.Start,c.End,a.Sect,c.Sect,
                    w.Place(a.From),w.Place(a.To),w.Place(c.From),w.Place(c.To),facts,
                    receipts.Length,receipts.Length==1?receipts[0]:null,same,immediate,a.End-a.Start+c.End-c.Start,c.Start-a.End));
            }
        }
        using(var lines=new StreamWriter(Path.Combine(output,"journeys.jsonl"),false,new UTF8Encoding(false))){
            foreach(var pair in pairs)lines.WriteLine(JsonSerializer.Serialize(pair,compact));
        }
        var confirmed=pairs.Where(p=>p.Immediate).ToArray();
        var durations=confirmed.Select(p=>p.FlightTicks).Order().ToArray();
        var byActor=confirmed.GroupBy(p=>p.Actor).ToArray();
        if(focus.HasValue){
            int id=focus.Value;
            var actor=w.Get(id);
            if(actor==null&&!w.Past.ContainsKey(id))throw new ArgumentException("存档中没有指定编号的修士");
            var crossings=w.Crossings.Where(c=>c.Person==id).OrderBy(c=>c.Start).ToArray();
            var trace=new{
                id,name=actor?.Name??w.Past[id].Name,living=actor!=null,home=actor!=null?w.Place(actor.Home):null,
                age=actor?.Age(w.Tick),action=actor?.Why,
                crossings=crossings.Select(c=>new{c.Id,c.Start,c.Due,c.End,c.Distance,c.Sect,mode=c.Mode.ToString(),from=w.Place(c.From),to=w.Place(c.To),c.Result}),
                journeys=pairs.Where(t=>t.Actor==id),
                facts=actor?.History.Select((f,i)=>new{f.Tick,index=i,realm=actor.LifeAt(i)?.Realm,station=actor.LifeAt(i)?.Station,type=f.Type.ToString(),location=f.Where>=0&&f.Where<w.Sites.Count?w.Place(f.Where):null,f.Text}),
                current=actor==null?null:new{actor.Rank,actor.Stones,actor.TaskMine,actor.InMine,actor.Site,
                    power=w.Power(actor),sect=w.MemberOf(actor)?.Id,actor.End},
                knownNow=actor?.Prospects.Values.Select(n=>{
                    var mine=w.Mines.GetValueOrDefault(n.Site);
                    return new{n.Site,n.Seen,n.Grade,n.Owner,n.Flags,door=n.Mouth>=0&&n.Mouth<w.Sites.Count?w.Place(n.Mouth):null,
                        liveNow=mine==null?null:new{mine.Remaining,mine.Mouth,mine.Grade,mine.Quote,
                            mine.Manager,guards=mine.Guards.ToArray(),flags=mine.Flags.ToArray()}};
                })
            };
            File.WriteAllText(Path.Combine(output,"actor.json"),JsonSerializer.Serialize(trace,json));
        }
        static object[] Distribution(IEnumerable<Receipt> receipts)=>receipts
            .GroupBy(r=>(r.Rank,r.GradeToday,Sect:r.Court>0?"宗门":r.Court==0?"散修":"未知"))
            .OrderBy(g=>g.Key.Rank).ThenBy(g=>g.Key.GradeToday).ThenBy(g=>g.Key.Sect,StringComparer.Ordinal)
            .Select(g=>(object)new{g.Key.Rank,g.Key.GradeToday,g.Key.Sect,count=g.Count(),people=g.Select(t=>t.Actor).Distinct().Count()}).ToArray();
        return new{
            w.Seed,w.Tick,alive=w.People.Count,dead=w.Past.Count,
            maps=w.Maps.Select(m=>new{m.Name,m.Width,m.Height}),crossings=w.Crossings.Count,arrived=w.Crossings.Count(c=>c.End>=0&&c.Result=="抵达"),
            reversePairs=possible,noJournal=unavailable,withJournal=pairs.Count,withJournalPeople=pairs.Select(p=>p.Actor).Distinct().Count(),
            sameDoorWithOre=pairs.Count(p=>p.ExactDoor),immediate=confirmed.Length,people=byActor.Length,
            distinctFlights=confirmed.SelectMany(t=>new[]{t.Outbound,t.Return}).Distinct().Count(),
            atExit=confirmed.GroupBy(t=>(t.Single!.Rank,t.Single.GradeToday,t.Single.Gross)).Select(g=>new{
                g.Key.Rank,g.Key.GradeToday,g.Key.Gross,pairs=g.Count(),people=g.Select(t=>t.Actor).Distinct().Count()}),
            repeatedPeople=byActor.Count(t=>t.Count()>1),sameDoorRepeats=confirmed.GroupBy(t=>(t.Actor,t.Stop)).Count(t=>t.Count()>1),
            overTenYears=durations.Count(t=>t>=10*World.Year),overThirtyYears=durations.Count(t=>t>=30*World.Year),
            medianYears=durations.Length==0?(double?)null:(durations[(durations.Length-1)/2]+durations[durations.Length/2])/(2d*World.Year),
            totalFlightTicks=durations.Sum(),stayTicks=confirmed.Sum(t=>t.StayTicks),singleQuarter=confirmed.Count(t=>t.StayTicks==3*World.Month+2),
            receipts=all.Count,allByRank=Distribution(all),immediateByRank=Distribution(confirmed.Select(t=>t.Single!)),
            note="在世人物生平按出洞时的境界和身份分组。人界相邻两次成功反向飞行可有重叠，核验同址一次采矿出洞、下一刻返飞。只表示返回原界。地名和矿品取自读档时，不能证明出发时的备选项或动机。"
        };
    }
}
