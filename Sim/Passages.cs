namespace WenXian.Sim;

public sealed partial class Region {
    // The same shoulder test as the walking queue, including land bridges
    // formed by the terrain itself. Building a house does not rescan the map.
    (int Land,int Revision,int Steps,HashSet<int> Spans,HashSet<int> Ends)? narrowGround;
    internal (HashSet<int> Spans,HashSet<int> Ends) NarrowGround(){
        if(narrowGround is {} known&&known.Land==LandVersion&&known.Revision==Revision&&known.Steps==Steps.Count)
            return (known.Spans,known.Ends);
        HashSet<int> spans=[],ends=[];
        void Run(int first,int stride,int side){
            if(spans.Contains(first)||!Land(first-stride)||!Land(first+stride))return;
            int end=first+stride;
            while(end>=Width&&end<Cells.Length-Width&&end%Width!=0&&end%Width!=Width-1&&
                !Land(end-side)&&!Land(end+side)&&Land(end+stride))end+=stride;
            // An isolated gap between two individual rocks has shoulders
            // one step further out. Reserve a single neck only in a barrier.
            if(end==first+stride){
                int across=side==1?0:2;
                if(Land(Adjacent(first-side,across))||Land(Adjacent(first+side,across+1)))return;
            }
            ends.Add(first-stride);ends.Add(end);
            for(int k=first;k!=end;k+=stride)spans.Add(k);
        }
        for(int row=1;row<Height-1;row++)
        for(int k=row*Width+1;k<(row+1)*Width-1;k++){
            if(!IsOpen(Cells[k]))continue;
            if(!Land(k-Width)&&!Land(k+Width))Run(k,1,Width);
            else if(!Land(k-1)&&!Land(k+1))Run(k,Width,1);
        }
        narrowGround=(LandVersion,Revision,Steps.Count,spans,ends);
        return (spans,ends);
    }
}

public sealed partial class World {
    const string PassageNotice="这里是通行区域，请走出禁停范围再停留";

    // The isometric projection shortens Y by half. Index only the bins
    // touched by a door, then test the continuous foot, including the rim.
    readonly record struct PassageVersion(Region Map,int Land,int Terrain,int Built,int Courts,int Homes,
        int Mines,int Gates,int Mountain,int Human,int Steps,int Realm,int Radius);
    sealed class PassageGrid(World world,int map,PassageVersion version) {
        public readonly PassageVersion Version=version;
        public readonly HashSet<int> NoRefuge=[];
        public int? LastResort;
        public readonly (HashSet<int> Spans,HashSet<int> Ends) Narrow=version.Map.NarrowGround();
        readonly Dictionary<(int,int),List<(int X,int Y,int Court)>> bins=[];
        readonly double range2=2048d*version.Radius*version.Radius;
        static int Bin(double x)=>(int)Math.Floor(x/512);
        public void Add(int x,int y,int court=-1){
            double r=(Version.Radius+4)*CellSpan;
            for(int j=Bin(2*y-r);j<=Bin(2*y+r);j++)
            for(int i=Bin(x-r);i<=Bin(x+r);i++){
                if(!bins.TryGetValue((i,j),out var list))bins[(i,j)]=list=[];
                list.Add((x,y,court));
            }
        }
        // A bank, mine or gate on the far side of an impassable gap cannot
        // require somebody on this island to move out of its way.
        bool SameGround(double x,double y,int tx,int ty){
            var m=Version.Map;
            int a=m.CellAt(x,y),b=m.CellAt(tx,ty);
            return a==b||!m.Land(a)||!m.Land(b)||m.Connected(a,b);
        }
        // On a small island entirely inside the buffer, reserve the most
        // distant piece of open ground for local life. Never use a threshold,
        // bridge, stair or narrow lane. The index expires with the terrain.
        readonly Dictionary<int,int> islandRest=[];
        bool IsIslandRest(int start){
            var m=Version.Map;
            if(!m.OpenGround(start)||m.LandSize(start)>256)return false;
            if(islandRest.TryGetValue(start,out int known))return start==known;
            List<int> cells=[start];
            HashSet<int> seen=[start];
            int best=-1;
            double distance=0;
            for(int i=0;i<cells.Count;i++){
                int cell=cells[i];
                var pt=m.Point(cell);
                for(int d=0;d<8;d++){
                    int next=m.Step(cell,d);
                    if(!m.Land(next)||seen.Contains(next))continue;
                    var to=m.Point(next);
                    if(!m.LandSegment(pt.X,pt.Y,to.X,to.Y)||!world.GroundClear(map,pt.X,pt.Y,to.X,to.Y))continue;
                    seen.Add(next);cells.Add(next);
                }
                if(!m.OpenGround(cell)||m.Steps.Contains(cell)||Narrow.Spans.Contains(cell)||
                    Narrow.Ends.Contains(cell)||m.OccupiedPlots.Contains(cell)||
                    !world.GroundClear(map,pt.X,pt.Y,pt.X,pt.Y))continue;
                double nearest=double.MaxValue;
                if(bins.TryGetValue((Bin(pt.X),Bin(2*pt.Y)),out var entries))
                    foreach(var at in entries){
                        double dx=pt.X-at.X,dy=2d*(pt.Y-at.Y);
                        if(SameGround(pt.X,pt.Y,at.X,at.Y))nearest=Math.Min(nearest,dx*dx+dy*dy);
                    }
                if(nearest>=2048&&(nearest>distance||nearest==distance&&cell<best)){
                    best=cell;distance=nearest;
                }
            }
            if(distance>range2+1e-7)best=-1;
            foreach(int cell in cells)islandRest[cell]=best;
            return best==start;
        }
        public bool Contains(double x,double y,int extra=0){
            double reach2=extra==0?range2:2048d*(Version.Radius+extra)*(Version.Radius+extra);
            if(bins.TryGetValue((Bin(x),Bin(2*y)),out var list))
                foreach(var at in list){
                    double dx=x-at.X,dy=2*(y-at.Y);
                    if(dx*dx+dy*dy<=reach2+1e-7&&SameGround(x,y,at.X,at.Y))
                        return !IsIslandRest(Version.Map.CellAt(x,y));
                }
            var m=Version.Map;
            if(m.Steps.Count==0&&Narrow.Spans.Count==0)return false;
            int cell=m.CellAt(x,y);
            return m.Steps.Contains(cell)||Narrow.Spans.Contains(cell);
        }
        // The threshold is shared, unlike an ordinary bridge or a narrow
        // outdoor trail. The larger no-camping zone remains independent.
        // A worker can reject distant entries by radius alone. The owner
        // resolves the remaining island tests because Connected builds a
        // component lazily after terrain edits or a first visit.
        public bool SharedEntry(double x,double y,bool proximityOnly=false){
            if(!bins.TryGetValue((Bin(x),Bin(2*y)),out var list))return false;
            foreach(var at in list){
                if(at.Court==-2)continue;
                double dx=x-at.X,dy=2*(y-at.Y);
                if(dx*dx+dy*dy<=range2+1e-7&&(proximityOnly||SameGround(x,y,at.X,at.Y)))return true;
            }
            return false;
        }
        // A permit, a neighbouring plot or an overlapping public entrance
        // cannot turn a through route into a place for members to wait.
        public bool CourtSide(Sect s,double x,double y){
            var m=Version.Map;int k=m.CellAt(x,y);
            if(!m.OpenGround(k)||!s.Land.Contains(k)||m.OccupiedPlots.Contains(k)||m.Steps.Contains(k)||
                s.Trail.Contains(k)||Narrow.Spans.Contains(k)||!bins.TryGetValue((Bin(x),Bin(y*2)),out var list))return false;
            bool own=false;
            foreach(var at in list){
                double dx=x-at.X,dy=2*(y-at.Y);
                double d=dx*dx+dy*dy;
                if(d>range2+1e-7||!SameGround(x,y,at.X,at.Y))continue;
                if(at.Court!=s.Site||d<=4*2048||Math.Abs(dx)<CellSpan&&dy>0&&dy<=4*CellSpan)return false;
                own=true;
            }
            return own;
        }
    }
    PassageGrid?[] passageMaps=[];
    PassageGrid Passages(int map){
        if(passageMaps.Length!=Maps.Length)passageMaps=new PassageGrid?[Maps.Length];
        var m=Maps[map];
        var version=new PassageVersion(m,m.LandVersion,m.Revision,ConstructionRevision,Sects.Count,Caves.Count,
            Mines.Count,Gates.Count,MountainGates.Count,HumanMountainGates.Count,m.Steps.Count,Realm?.Site??-1,I("passageRadius"));
        if(passageMaps[map] is {} current&&current.Version==version)return current;
        return passageMaps[map]=IndexPassages(map,version);
    }
    PassageGrid IndexPassages(int map,PassageVersion version){
        var m=version.Map;
        var grid=new PassageGrid(this,map,version);
        void Site(int site){
            if(site<0||Area[site]!=map)return;
            var at=Sites[site];grid.Add(at.X,at.Y);
        }
        foreach(var mine in Mines.Values)Site(mine.Mouth);
        foreach(var cave in Caves.Values)Site(cave.Site);
        foreach(var gate in Gates){Site(gate.A);Site(gate.B);}
        foreach(int gate in MountainGates)Site(gate);
        foreach(int gate in HumanMountainGates)Site(gate);
        if(Realm!=null)Site(Realm.Site);
        foreach(var court in Sects.Values){
            if(Area[court.Site]!=map)continue;
            var at=Sites[court.Site];
            foreach(var b in court.Buildings){
                var (dx,dy)=b.Anchor;
                grid.Add(at.X+dx,at.Y+dy,court.Site);
            }
            if(HasGate(court))grid.Add(at.X,at.Y+179,court.Site);
        }
        // Include both banks, even on a single-tile bridge or a fork.
        // The span itself must stay open even if longer than two radii.
        HashSet<int> banks=[..grid.Narrow.Ends];
        foreach(int step in m.Steps){
            int shore=m.BridgeLanding(step);
            if(shore>=0){banks.Add(shore);continue;}
            for(int d=0;d<4;d++){
                int k=m.Adjacent(step,d);
                if(m.OpenGround(k)&&!m.Steps.Contains(k))banks.Add(k);
            }
        }
        foreach(int cell in banks){var at=m.Point(cell);grid.Add(at.X,at.Y,-2);}
        return grid;
    }
    public bool InPassage(int map,double x,double y)=>Wild&&(uint)map<Maps.Length&&Passages(map).Contains(x,y);
    bool PassageCell(int map,int cell){
        var at=Maps[map].Point(cell);
        return InPassage(map,at.X,at.Y);
    }
    bool OnPassage(Actor p){
        if(!Wild||p.InRealm||p.InMine>=0||p.CrossingId!=0||p.Pilot!=null||p.Water!=null||p.Moving)return false;
        var foot=MotionAt(p);
        return !foot.Airborne&&InPassage(Area[p.Site],foot.X,foot.Y)&&!UnderRoof(p);
    }
    bool CanPauseAtCourt(Actor p,bool checkNeighbours=false){
        if(p.Step?.Passage!=null||p.Step is {CourtPauseUntil:>0} prior&&prior.CourtPauseUntil<=Tick||
            MemberOf(p) is not {} s||Area[s.Site]!=Area[p.Site])return false;
        var at=MotionAt(p);
        int map=Area[p.Site];
        if(!Passages(map).CourtSide(s,at.X,at.Y))return false;
        // The player can issue a command between plans or while paused,
        // before newly arrived neighbours have entered the traffic grid.
        if(checkNeighbours)foreach(var other in People){
            if(other==p||Area[other.Site]!=map||other.InMine>=0||other.InRealm||other.CrossingId!=0||
                other.Guardian!=0||UnderRoof(other))continue;
            var foot=MotionAt(other);
            if(!foot.Airborne&&CellsApart(foot.X-at.X,foot.Y-at.Y)<=2)return false;
        }
        return true;
    }
}
