using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int MountainEntry;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int MountainExit;
}

public sealed partial class World {
    // These are landing sites, with no persistent link from one human world to another.
    public List<int> MountainGates=[];
    public List<int> HumanMountainGates=[];

    public static int EdgeDistance(Region m,int cell){
        int x=cell%m.Width,y=cell/m.Width;
        return Math.Min(Math.Min(x,m.Width-1-x),Math.Min(y,m.Height-1-y));
    }
    bool MountainBeastGround(int map,int kind,int grade,int cell)=>
        !IsGreatWild(map)||EdgeDistance(Maps[map],cell)>10||
        kind>=8&&Scouts[kind-8].Rank==0&&grade==0;
    bool MountainBeastGround(WildBeast beast,int cell)=>
        MountainBeastGround(beast.Map,beast.Kind,beast.Grade,cell)&&
        BeastTerritory(beast,cell)&&
        (!beast.Mountain&&beast.RoamUntil==0||Maps[beast.Map].OpenGround(cell)&&!AtMineMouth(beast.Map,cell));
    bool BeastPatrolGround(WildBeast beast,int cell){
        if(IsGreatWild(beast.Map))return true;
        var m=Maps[beast.Map];
        return m.OpenGround(cell)&&m.NearMountainPeak(cell);
    }
    bool BeastTerritory(WildBeast beast,int cell){
        if(IsGreatWild(beast.Map))return true;
        var m=Maps[beast.Map];
        const int limit=12+Region.MountainChaseMargin;
        return m.OpenGround(cell)&&m.DistanceSquared(beast.MountainHome,cell)<=limit*limit&&m.MountainChaseGround(cell);
    }
    public int MountainGateSide(int site){
        var m=Maps[Area[site]];int c=Cell(site),x=c%m.Width,y=c/m.Width;
        return x==0?0:y==0?1:x==m.Width-1?2:3;
    }
    public string MountainGateName(int site){
        var m=Maps[Area[site]];int c=Cell(site);
        if(!IsGreatWild(Area[site])){
            string geo=GeoAt(Area[site],c)?.Name??"";
            return (geo.Length==0?m.Name:geo)+"·青玉界门";
        }
        return new[]{"西","北","东","南"}[MountainGateSide(site)]+
            (MountainGates.IndexOf(site)+1)+"·太古界门";
    }
    static void OpenMountainGateGround(Region m,int cell,int side){
        // Keep the threshold on the outermost tile and open several walking
        // lanes through the ridge. The surrounding wall stays intact.
        for(int step=0;step<=14;step++){
            int x=cell%m.Width+(side==0?step:side==2?-step:0);
            int y=cell/m.Width+(side==1?step:side==3?-step:0);
            for(int across=-1;across<=1;across++){
                int c=(y+(side%2==0?across:0))*m.Width+x+(side%2==1?across:0);
                m.Cells[c]=(byte)Ground.Grass;m.SuppressedTrees.Add(c);
            }
        }
    }
    readonly List<int> newMountainGateCells=[];
    void CarveMountainGates(Region m,WildCountry w){
        int[] sides=[0,1,2,3,0,1,2,3];
        int target=4+w.Roll(5);
        int rotation=w.Roll(4);
        for(int slot=0;slot<target;slot++){
            int side=(sides[slot]+rotation)%4, length=side%2==0?m.Height:m.Width;
            int desired=slot<4?length/3:2*length/3;
            desired+=w.Roll(13)-6;
            int along=desired,best=int.MinValue;
            for(int k=desired-12;k<=desired+12;k++){
                int inland=side switch{0=>k*m.Width+12,1=>12*m.Width+k,
                    2=>k*m.Width+m.Width-13,_=>(m.Height-13)*m.Width+k};
                int score=(m.Cells[inland] is 1 or 2?24:0)-Math.Abs(k-desired);
                if(score>best){best=score;along=k;}
            }
            int cell=side switch{0=>along*m.Width,1=>along,2=>along*m.Width+m.Width-1,
                _=>(m.Height-1)*m.Width+along};
            OpenMountainGateGround(m,cell,side);newMountainGateCells.Add(cell);
        }
    }
    void SeedMountainGates(){
        foreach(int cell in newMountainGateCells)MountainGates.Add(Locate(GreatWildMap,cell));
        newMountainGateCells.Clear();
        for(int map=0;map<HumanMaps;map++)SeedHumanMountainGates(map);
    }
    void SeedHumanMountainGates(int map){
        var m=Maps[map];
        if(m.Habitable==0)return;
        int target=Math.Min(3,1+(m.Cells.Length>=256*256?1:0)+(m.Cells.Length>=768*768?1:0));
        int sample=Math.Max(1,m.Cells.Length/19000),start=Math.Abs(m.Seed%sample);
        var selected=new List<int>(target);
        for(int i=0;i<target;i++){
            long best=long.MinValue;int landing=-1;
            for(int c=start;c<m.Cells.Length;c+=sample){
                if(!m.Land(c)||EdgeDistance(m,c)<3||
                    selected.Any(prior=>m.DistanceSquared(c,prior)<Math.Min(m.Width,m.Height)*Math.Min(m.Width,m.Height)/144))continue;
                int land=m.LandSize(c);
                if(land<Math.Min(32,m.Habitable))continue;
                int x=c%m.Width,y=c/m.Width,peaks=0;
                for(int dy=-3;dy<=3;dy+=3)for(int dx=-3;dx<=3;dx+=3)
                    if(m.Cells[(y+dy)*m.Width+x+dx]==3)peaks++;
                if(i>0&&peaks==0)continue;
                long score=Math.Min(land,1000000)*(i==0?18L:3L)+peaks*240L;
                if(selected.Count>0)score+=selected.Min(prior=>m.DistanceSquared(c,prior))/4L;
                score+=(long)(IdentityRoll(Seed,map,c)%91);
                if(score<=best)continue;
                var (px,py)=m.Point(c);
                if(!GroundClear(map,px,py,px,py)&&m.Cells[c]!=(byte)Ground.Wood)continue;
                best=score;landing=c;
            }
            if(landing<0){
                if(i!=0)break;
                landing=m.FindLand(m.Cells.Length/2);
            }
            if(landing<0)break;
            m.SuppressedTrees.Add(landing);
            selected.Add(landing);HumanMountainGates.Add(Locate(map,landing));
        }
    }
    int ClosestMountainGate(Actor p,bool inMountain){
        int map=Area[p.Site],cell=Cell(p.Site);
        var m=Maps[map];
        return (inMountain?MountainGates:HumanMountainGates).Where(g=>Area[g]==map&&m.Connected(cell,Cell(g)))
            .OrderBy(g=>m.DistanceSquared(cell,Cell(g))).FirstOrDefault(-1);
    }
    int[]? MountainEdgeTrail(Region m,int start,int end){
        if(!m.Land(start)||!m.Land(end)||EdgeDistance(m,start)>14)return null;
        var previous=new int[m.Cells.Length];
        Array.Fill(previous,-1);
        var queue=new Queue<int>();
        previous[start]=start;queue.Enqueue(start);
        while(queue.TryDequeue(out int cell)){
            if(cell==end){
                var trail=new List<int>();
                for(int at=end;at!=start;at=previous[at])trail.Add(at);
                trail.Add(start);trail.Reverse();
                return trail.ToArray();
            }
            for(int side=0;side<4;side++){
                int next=m.Adjacent(cell,side);
                if(!m.Land(next)||previous[next]>=0||EdgeDistance(m,next)>14)continue;
                var a=m.Point(cell);var b=m.Point(next);
                if(!GroundClear(GreatWildMap,a.X,a.Y,b.X,b.Y))continue;
                previous[next]=cell;queue.Enqueue(next);
            }
        }
        return null;
    }
    int MountainReturnSite(WildVisit visit){
        int map=Area[visit.Origin];var m=Maps[map];int origin=Cell(visit.Origin);
        if(m.Land(origin))return visit.Origin;
        int cell=m.FindLand(origin);
        return cell>=0?Locate(map,cell):-1;
    }
    int MountainGateNext(Actor p,int dest){
        if(Mountains==null||p.Child||p.Wards is {Count:>0})return -1;
        if(!IsGreatWild(Area[p.Site])&&MountainGates.Contains(dest)){
            if(p.MountainEntry>0&&HumanMountainGates.Contains(p.MountainEntry-1)&&SameLand(p.Site,p.MountainEntry-1))
                return p.Site==p.MountainEntry-1?dest:p.MountainEntry-1;
            if(HumanMountainGates.Contains(p.Site))return dest;
            return ClosestMountainGate(p,false);
        }
        if(IsGreatWild(Area[p.Site])&&Mountains.Visits.TryGetValue(p.Id,out var visit)&&dest==MountainReturnSite(visit)){
            if(p.MountainExit==0&&!HumanMountainGates.Contains(visit.Origin)&&CanReachByFlight(p,Area[dest],Cell(dest)))return -1;
            if(p.MountainExit>0&&MountainGates.Contains(p.MountainExit-1)&&SameLand(p.Site,p.MountainExit-1))
                return p.Site==p.MountainExit-1?dest:p.MountainExit-1;
            if(MountainGates.Contains(p.Site))return dest;
            return ClosestMountainGate(p,true);
        }
        return -1;
    }
    bool IsMountainGateCrossing(int from,int to)=>
        HumanMountainGates.Contains(from)&&MountainGates.Contains(to)||
        MountainGates.Contains(from)&&!IsGreatWild(Area[to]);

    public string ControlMountainGate(int gate,int entry=-1){
        if(Get(PossessedId) is not {} p||!MountainGates.Contains(gate))return "请选择山界门";
        if(!IsGreatWild(Area[p.Site])){
            if(entry>=0&&(!HumanMountainGates.Contains(entry)||!SameLand(p.Site,entry)))return "去这座人界门的步行路线受阻";
            p.MountainEntry=entry+1;
            if(MountainGateNext(p,gate)<0){p.MountainEntry=0;return "同陆没有可抵达的青玉界门";}
            string arrival=ControlMove(GreatWildMap,Cell(gate));
            if(arrival!="")p.MountainEntry=0;
            return arrival;
        }
        if(Mountains is not {} w||!w.Visits.TryGetValue(p.Id,out var visit))return "此行没有人界归处";
        if(!SameLand(p.Site,gate))return "去这座界门的步行路线受阻";
        int dest=MountainReturnSite(visit);
        if(dest<0)return "原人界已没有可落脚的陆地";
        p.MountainExit=gate+1;
        string error=ControlMove(Area[dest],Cell(dest));
        if(error!="")p.MountainExit=0;
        return error;
    }
    int WildReturnDestination(Actor p,WildVisit visit){
        int dest=MountainReturnSite(visit);
        if(dest>=0&&MountainGateNext(p,dest)>=0)return dest;
        return WildExit(p,visit);
    }
}
