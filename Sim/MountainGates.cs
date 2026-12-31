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
        IsGreatWild(map)&&(EdgeDistance(Maps[map],cell)>10||
        kind>=8&&Scouts[kind-8].Rank==0&&grade==0);
    bool MountainBeastGround(WildBeast beast,int cell)=>
        MountainBeastGround(beast.Map,beast.Kind,beast.Grade,cell)&&
        (!beast.Mountain||Maps[beast.Map].OpenGround(cell)&&!AtMineMouth(beast.Map,cell));
    bool WildlifeSpawnGround(int map,int cell)=>IsGreatWild(map)&&
        Maps[map].OpenGround(cell)&&Maps[map].NearMountainPeak(cell);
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
                // The ring at depth 12 is always grass. Avoid cutting off
                // water and favour a dry, open landing close to the rim.
                int stride=side switch{0=>1,1=>m.Width,2=>-1,_=>-m.Width};
                int across=side%2==0?m.Width:1;
                int score=-Math.Abs(k-desired);
                for(int d=-9;d<=2;d++)for(int j=-1;j<=1;j++)
                    if(m.Cells[inland+stride*d+across*j]==0)score-=5;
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
    static int MountainGateSpace(Region m,int c){
        if(EdgeDistance(m,c)<3)return 0;
        int open=0;
        for(int dy=-3;dy<=3;dy++)for(int dx=-3;dx<=3;dx++){
            int k=c+dy*m.Width+dx;
            if(m.OpenGround(k)&&m.Connected(c,k))open++;
            else if(Math.Abs(dx)<=1&&Math.Abs(dy)<=1)return 0;
        }
        return open;
    }
    // Test a real return walk, including the shoulders outside the teleport
    // radius. A peak on the horizon is preferable to one in the doorway.
    int GateApproaches(int map,int c){
        var m=Maps[map];var a=m.Point(c);
        int clear=0;
        for(int side=0;side<8;side++){
            int k=c;
            for(int n=0;n<(side<4?7:5);n++){
                k=m.Step(k,side);
                if(!m.OpenGround(k)||m.Steps.Contains(k)){k=-1;break;}
            }
            if(k<0)continue;
            var b=m.Point(k);
            if(m.LandSegment(a.X,a.Y,b.X,b.Y)&&GroundClear(map,a.X,a.Y,b.X,b.Y))clear++;
        }
        return clear;
    }
    void SeedHumanMountainGates(int map){
        var m=Maps[map];
        if(m.Habitable==0)return;
        int target=1+(m.Cells.Length>=256*256?1:0)+(m.Cells.Length>=768*768?1:0);
        int sample=Math.Max(1,m.Cells.Length/19000);
        var choices=new List<(int Cell,int Land,int Access,int Quality)>();
        for(int start=0;start<m.Cells.Length;start+=sample){
            // Vary the offset so an imported map whose row length is a
            // multiple of the stride does not always sample the same columns.
            int c=start+(int)(IdentityRoll(Seed,map,start)%(uint)Math.Min(sample,m.Cells.Length-start));
            if(!m.OpenGround(c)||m.Steps.Contains(c)||EdgeDistance(m,c)<3)continue;
            int land=m.LandSize(c);
            if(land<Math.Min(32,m.Habitable))continue;
            var a=m.Point(c);
            if(!GroundClear(map,a.X,a.Y,a.X,a.Y)&&m.Cells[c]!=(byte)Ground.Wood)continue;
            int open=MountainGateSpace(m,c),access=0,exits=0;
            if(open>=40){
                exits=GateApproaches(map,c);
                access=exits>=6&&open>=46?3:exits>=4?2:1;
                foreach(var point in MineCandidates(map,c%m.Width,c/m.Width,18))
                    if(m.DistanceSquared(c,Cell(point.Ore.Mouth))<=16*16){access=1;break;}
            }
            int quality=exits*64+open*8+(m.NearMountainPeak(c,10)?90:0)+(int)(IdentityRoll(Seed,map,c)%41);
            choices.Add((c,land,access,quality));
        }
        var selected=new List<int>(target);
        int span=Math.Min(m.Width,m.Height),largest=choices.Count==0?0:choices.Max(q=>q.Land);
        for(int i=0;i<target;i++){
            int landing=-1;
            long best=long.MinValue;
            foreach(var q in choices){
                if(i==0&&q.Land!=largest)continue;
                int nearest=int.MaxValue,same=0;
                foreach(int prior in selected){
                    nearest=Math.Min(nearest,m.DistanceSquared(q.Cell,prior));
                    if(m.Connected(prior,q.Cell))same++;
                }
                if(nearest<span*span/144)continue;
                // Cover substantial islands first. On a single continent put
                // the first gate inland and distribute the rest around it.
                long coverage=1000L*q.Land/Math.Max(1,largest)/(1+same);
                int spread=i==0?Math.Min(250,1000*EdgeDistance(m,q.Cell)/span):
                    (int)Math.Min(1400,2400L*nearest/(span*span));
                long score=coverage*3+q.Access*1800+q.Quality+spread;
                if(score<=best)continue;
                best=score;landing=q.Cell;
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
    // Only a journey through this gate can trigger it. Visitors to nearby
    // landmarks and walks ending on the same map keep their normal route.
    bool MountainApproach(Actor p){
        if(p.Mode!=Way.Field||p.Target<0||!ValidSite(p.Focus)||Area[p.Target]==Area[p.Focus])return false;
        if(p.Party is {} o)return o is {Kind:OutingKind.Mountain,Stage:OutingStage.Gather}&&p.Target==o.Origin;
        return p.Act is Wander or Away&&IsMountainGateCrossing(p.Target,p.Focus)&&
            (IsGreatWild(Area[p.Focus])||Mountains!.Visits.ContainsKey(p.Id));
    }
    bool AtMountainDoor(Actor p,WalkingStep step){
        var door=Sites[p.Target];
        double x=step.NextX,y=step.NextY;
        int map=Area[p.Site];
        return CellsApart(x-door.X,y-door.Y)<=3&&Maps[map].LandSegment(x,y,door.X,door.Y)&&
            GroundClear(map,x,y,door.X,door.Y)&&!ArrayWall(map,x,y,door.X,door.Y,p);
    }
    // If terrain leaves a narrow entrance impassable, a solo traveller may
    // walk to a wider one on the same landmass. Never change an agreed gate,
    // a player's choice, the mountain destination, or the return address.
    bool TryWiderMountainGate(Actor p){
        if(p.Party!=null||IsPossessed(p)||p.MountainEntry!=0||p.Act!=Wander||
           !HumanMountainGates.Contains(p.Target))return false;
        var m=Maps[Area[p.Site]];
        if(MountainGateSpace(m,Cell(p.Target))>=40)return false;
        int other=HumanMountainGates.Where(g=>g!=p.Target&&SameLand(p.Site,g)&&MountainGateSpace(m,Cell(g))>=40)
            .OrderBy(g=>m.DistanceSquared(Cell(p.Site),Cell(g))).FirstOrDefault(-1);
        return other>=0&&TryCrossCountry(p,other,Wander,"山路拥堵，改走"+MountainGateName(other)+"入山",true,JourneyPurpose.Routine);
    }
    // Returning travellers still own the original gate address. Land them
    // on its clear outer apron so they don't have to push through arrivals.
    (double X,double Y) MountainReturnFoot(Actor p,int gate){
        var door=Sites[gate];
        int map=Area[gate],cell=Cell(gate);
        var m=Maps[map];
        int start=(int)(IdentityRoll(Seed,p.Id,(int)Tick)&15);
        var lanes=m.NarrowGround();
        for(int ring=7;ring>=4;ring--)for(int i=0;i<16;i++){
            var (sin,cos)=Math.SinCos((start+i)*Math.PI/8);
            int x=cell%m.Width+(int)Math.Round(ring*cos),y=cell/m.Width+(int)Math.Round(ring*sin);
            if((uint)x>=m.Width||(uint)y>=m.Height)continue;
            int c=y*m.Width+x;
            if(!m.OpenGround(c)||m.Steps.Contains(c)||m.OccupiedPlots.Contains(c)||!m.Connected(cell,c)||
               lanes.Spans.Contains(c)||lanes.Ends.Contains(c))continue;
            var at=m.Point(c);
            if(m.LandSegment(door.X,door.Y,at.X,at.Y)&&GroundClear(map,door.X,door.Y,at.X,at.Y)&&
               !ArrayWall(map,door.X,door.Y,at.X,at.Y,p))return at;
        }
        return Outside(gate);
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
            if(p.Party is {Kind:OutingKind.Mountain,Stage:OutingStage.Gather} o&&o.Destination==dest)
                return p.Site==o.Origin?dest:SameLand(p.Site,o.Origin)?o.Origin:-1;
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
