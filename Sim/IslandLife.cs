using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class Actor {
    [field:JsonInclude,JsonPropertyName("stranded"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    [JsonIgnore,JsonPropertyName(nameof(Stranded))] public bool Stranded {get;set{field=value;ChangedActivity();}}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<Rescuer>? IslandCalls;
}

public sealed partial class World {
    const string IslandCry="孤岛上无处安身，向过往修士呼救";
    bool RestingGround(Actor? p,int map,int cell){
        var m=Maps[map];
        if(!m.OpenGround(cell)||m.OccupiedPlots.Contains(cell)||PassageCell(map,cell))return false;
        var q=m.Point(cell);
        if(!GroundClear(map,q.X,q.Y,q.X,q.Y))return false;
        if(p!=null)return AllowsPrivateGround(p,map,q.X,q.Y);
        foreach(var s in Sects.Values)if(Area[s.Site]==map&&s.Land.Contains(cell))return false;
        return true;
    }
    // Transit through a threshold is fine. A remote destination must have
    // somewhere to rest on foot, without requiring another flight.
    bool StrandedOnIslet(Actor p,int map,int cell){
        var m=Maps[map];
        // A visitor held by a sect ward on the mainland must still be able
        // to confront the ward. Use the same islet scope as the passage grid.
        return m.OpenGround(cell)&&m.LandSize(cell)<=256&&!HasRefuge(p,map,cell);
    }
    bool HasRefuge(Actor p,int map,int start){
        var m=Maps[map];
        if(!m.Land(start))return false;
        if(RestingGround(p,map,start))return true;
        var grid=Passages(map);
        if(grid.NoRefuge.Contains(start))return false;
        List<int> queue=[start];
        HashSet<int> seen=[start];
        for(int i=0;i<queue.Count;i++){
            int cell=queue[i];
            var from=m.Point(cell);
            for(int d=0;d<8;d++){
                int k=m.Step(cell,d);
                if(!m.Land(k)||seen.Contains(k))continue;
                var to=m.Point(k);
                if(!m.LandSegment(from.X,from.Y,to.X,to.Y)||!GroundClear(map,from.X,from.Y,to.X,to.Y)||
                    ArrayWall(map,from.X,from.Y,to.X,to.Y,p))continue;
                if(RestingGround(p,map,k))return true;
                seen.Add(k);queue.Add(k);
            }
        }
        // Do not share a conclusion that depends on personal access.
        if(Sects.Count==0&&Caves.Count==0)grid.NoRefuge.UnionWith(seen);
        return false;
    }
    bool UnsafeDestination(Actor p,int site){
        if(!Wild||IsPossessed(p)||!ValidSite(site)||SameLand(p.Site,site))return false;
        if(site==p.Cave||MemberOf(p)?.Site==site||Caves.TryGetValue(site,out var home)&&CaveAccess(p,home))return false;
        return !HasRefuge(p,Area[site],Cell(site));
    }
    void StartDistress(Actor p){
        p.Stranded=true;p.Step=null;p.Why=IslandCry;
        p.Until=p.End;
        LifeEvent(p,Deed.Blocked,IslandCry,"岛上连一处安身之地都没有。有人听得见吗？求道友带我一程！");
    }
    void StopDistress(Actor p){
        p.Stranded=false;p.IslandCalls=null;p.Until=Tick+1;
    }
    void IslandRescue(Actor p,Region m){
        if(p.Rescue!=null){AdvanceFlight(p);return;}
        if(Tick%Month==p.Id%Month){
            int map=Area[p.Site],start=Cell(p.Site);
            if(!StrandedOnIslet(p,map,start)){
                StopDistress(p);p.Why="岛上已有落脚处，停止呼救";return;
            }
            p.Why=IslandCry;
            if(p.IslandCalls is not {Count:>0}){
                int bank=Shore(m,start,k=>!m.Connected(start,k)&&RestingGround(p,map,k));
                if(bank>=0)p.IslandCalls=CallHelp(p,bank,false);
            }
        }
        Respond(p,m,p.IslandCalls);
    }
}
