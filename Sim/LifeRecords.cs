using System.Text.Json.Serialization;

namespace WenXian.Sim;

// Each run starts at an offset in this person's append-only history. This
// remains unambiguous when a name changes twice in a tick, or a crossing
// finishes with an older serial number. The text and IDs stay in Fact.
public readonly record struct LifeMark(int First,string Name,int Rank,int Stage,Discipline Path,
    bool Child,int Court,string Sect,string Office){
    [JsonIgnore] public string Realm=>Child?"幼年":World.RealmName(Rank,Stage)+(Path==Discipline.None?"":" · "+World.PathName(Path));
    [JsonIgnore] public string Station=>Court==0?Child?"尚未入宗":"散修":Sect+" · "+Office;
    public bool BeginsChapter(LifeMark last)=>Name!=last.Name||Rank!=last.Rank||Child!=last.Child||
        Court!=last.Court||Sect!=last.Sect||Office!=last.Office;
}

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public long? TeacherSince;
    public List<LifeMark> LifeMarks=[];
    // Only records with several *explicit* parties need this sparse side table.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Dictionary<int,int[]>? LifePeers;
    public LifeMark? LifeAt(int source){
        if((uint)source>=History.Count||LifeMarks.Count==0)return null;
        int lo=0,hi=LifeMarks.Count;
        while(lo<hi){
            int mid=lo+(hi-lo)/2;
            if(LifeMarks[mid].First<=source)lo=mid+1;else hi=mid;
        }
        return lo>0?LifeMarks[lo-1]:null;
    }
    internal string[]? PastNames(){
        if(LifeMarks.Count<2)return null;
        var names=LifeMarks.Select(m=>m.Name).Where(n=>n!=Name).Distinct().ToArray();
        return names.Length==0?null:names;
    }
    public bool Mentions(int source,int person)=>person>0&&person!=Id&&
        (History[source].Other==person||LifePeers?.GetValueOrDefault(source)?.Contains(person)==true);
    public IEnumerable<int> Parties(int source){
        int id=History[source].Other;
        if(id>0&&id!=Id)yield return id;
        if(LifePeers?.GetValueOrDefault(source) is {} others)foreach(int peer in others)yield return peer;
    }
}

public sealed partial class World {
    void RecordLifeContext(Actor p,int other=0,int also=0,List<int>? companions=null){
        int pos=p.History.Count;
        var s=MemberOf(p);
        var mark=new LifeMark(pos,p.Name,p.Rank,Stage(p),p.Path,p.Child,s?.Id??0,s?.Name??"",s==null?"":PositionInSect(p));
        var marks=p.LifeMarks;
        if(pos==0) {marks.Clear();p.LifePeers=null;}
        if(marks.Count==0||marks[^1] with{First=pos}!=mark)marks.Add(mark);
        if(also!=0||companions is {Count:>0}){
            var peers=(companions??[]).Append(also).Where(id=>id!=p.Id&&id!=other&&KnownId(id)).Distinct().ToArray();
            if(peers.Length!=0)(p.LifePeers??=[])[pos]=peers;
        }
    }

    public string LifePlace(Fact e){
        if(!ValidSite(e.Where))return "地点未详";
        return PlaceAt(e.Where,e.Tick,e.Type==Deed.Cross&&e.Other==0?0:e.Id);
    }

    // No surname matching by biography text. A former name can only belong
    // to a living actor or to the identity attached to an actual book.
    public string PreviousName(int person,string query){
        if(query.Length==0)return "";
        if(Get(person) is {} p){
            foreach(var m in p.LifeMarks)
                if(m.Name!=p.Name&&m.Name.Contains(query,StringComparison.OrdinalIgnoreCase))return m.Name;
        }else if(Past.GetValueOrDefault(person)?.FormerNames is {} names){
            foreach(var n in names)if(n.Contains(query,StringComparison.OrdinalIgnoreCase))return n;
        }
        return "";
    }
    public bool LifeNameMatches(int person,string query){
        if(!Traceable(person))return false;
        if(query.StartsWith('#'))return query=="#"+person;
        return Who(person).Contains(query,StringComparison.OrdinalIgnoreCase)||PreviousName(person,query)!="";
    }

    internal void ValidateLifeRecords(){
        static void Require(bool ok){
            if(!ok)throw new InvalidDataException("人物篇章、姓名或师门次序异常");
        }
        var books=Books.Select(b=>b.Id).ToHashSet();
        void CheckSeats(int master,IReadOnlyList<int> seats){
            Require(seats.Count<=PupilLimit);
            long prior=-1;
            for(int i=0;i<seats.Count;i++){
                int id=seats[i];
                Require(id!=master&&TeacherOf(id)==master);
                for(int j=0;j<i;j++)Require(seats[j]!=id);
                if((Get(id)?.TeacherSince??Past.GetValueOrDefault(id)?.TeacherSince) is long t){
                    Require(t>=prior);prior=t;
                }
            }
        }
        foreach(var d in Past.Values){
            if(d.TeacherSince is long since)Require(since>=0&&since<=d.Tick&&d.Master>0&&KnownId(d.Master));
            if(d.FormerNames is {} names)
                Require(books.Contains(d.Id)&&names.Length>0&&names.All(n=>!string.IsNullOrWhiteSpace(n)&&n!=d.Name)&&
                    names.Distinct().Count()==names.Length);
            if(d.Pupils is {} seats)CheckSeats(d.Id,seats);
        }
        foreach(var a in People){
            CheckSeats(a.Id,a.Pupils??throw new InvalidDataException("师门名册缺失"));
            if(a.TeacherSince is long since)Require(since>=a.Start&&since<=Tick&&a.Teacher>0&&KnownId(a.Teacher));
            int previous=-1;
            foreach(var mark in a.LifeMarks??throw new InvalidDataException("人物篇章缺失")){
                Require(mark.First>previous&&mark.First<a.History.Count&&mark.Rank is >=0 and <=4&&
                    mark.Stage>=1&&mark.Stage<=StageCount(mark.Rank)&&Enum.IsDefined(mark.Path)&&
                    !string.IsNullOrWhiteSpace(mark.Name)&&mark.Court>=0&&mark.Sect!=null&&mark.Office!=null&&
                    (mark.Court==0?mark.Sect==""&&mark.Office=="":Dynasties.ContainsKey(mark.Court)));
                previous=mark.First;
            }
            if(a.LifePeers==null)continue;
            foreach(var (source,ids) in a.LifePeers)
                Require((uint)source<a.History.Count&&ids is {Length:>0}&&ids.Distinct().Count()==ids.Length&&
                    ids.All(id=>KnownId(id)&&id!=a.Id&&id!=a.History[source].Other));
        }
    }
}
