using DoorList=System.Collections.Generic.List<(int X,int Y,int Court)>;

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
    readonly record struct PassageVersion(Region Map,int Land,int Terrain,LayoutStamp Layout,
        int Mines,int Gates,int Mountain,int Human,int Steps,int Realm,int Radius);
    // The isometric projection is centred on the origin. A 512-pixel bin
    // covers many cells. Index it directly for the moving crowd, retaining
    // an exact fallback for overhanging structures on the outer boundary.
    sealed class DoorBins {
        int width,offset;
        DoorList?[] grid=[];
        readonly Dictionary<(int,int),DoorList> fringe=[];
        public void Reset(Region map){
            int half=(map.Width+map.Height+31)/32+4;
            offset=half;width=half*2;
            if(grid.Length<width*width)grid=new DoorList?[width*width];
            else Array.Clear(grid);
            fringe.Clear();
        }
        public DoorList? this[(int X,int Y) key] {
            get{
                int x=key.X+offset,y=key.Y+offset;
                return (uint)x<width&&(uint)y<width?grid[y*width+x]:fringe.GetValueOrDefault(key);
            }
            set{
                int x=key.X+offset,y=key.Y+offset;
                if((uint)x<width&&(uint)y<width)grid[y*width+x]=value;
                else if(value!=null)fringe[key]=value;
                else fringe.Remove(key);
            }
        }
    }
    // Only the simulation owner refreshes the tables, between read phases.
    // A walking step remembers whether its bin was empty at the time of
    // the check. It must never look up an old position in a reused table.
    sealed class PassageDoors {
        internal PassageVersion Version;
        internal readonly HashSet<int> Homes=[],NearHomes=[],Banks=[];
        internal readonly DoorBins Bins=new();
        // Terrain alone can contribute tens of thousands of bank entries.
        // Keep those bins untouched. A door in the same bin replaces it
        // temporarily and keeps the old list as its ordered suffix.
        internal sealed class BankBin : DoorList {}
        readonly List<((int,int) Key,BankBin? Bank)> overlays=[];
        readonly List<List<(int X,int Y,int Court)>> pool=[];
        HashSet<int>? ends;
        internal bool Reset(PassageVersion version,HashSet<int> narrow){
            if(Version.Map!=version.Map||Version.Land!=version.Land||Version.Terrain!=version.Terrain){
                Homes.Clear();NearHomes.Clear();
            }
            bool rebuild=ends!=narrow||Version.Radius!=version.Radius;
            if(rebuild)Bins.Reset(version.Map);
            else foreach(var (key,bank) in overlays)Bins[key]=bank;
            ends=narrow;overlays.Clear();
            Version=version;Banks.Clear();
            return rebuild;
        }
        internal void IncludeHome(int site){
            if(!Homes.Add(site))return;
            // Only the 5x5 search for candidate addresses is shared.
            // Ownership, access and exact doorway distances stay live.
            var m=Version.Map;
            int cell=m.Center(site),x=cell%m.Width,y=cell/m.Width;
            for(int j=Math.Max(0,y-2);j<=Math.Min(m.Height-1,y+2);j++)
            for(int i=Math.Max(0,x-2);i<=Math.Min(m.Width-1,x+2);i++)
                NearHomes.Add(i+j*m.Width);
        }
        internal List<(int X,int Y,int Court)> Open((int,int) key,BankBin? bank,bool afterBanks){
            int used=overlays.Count;
            if(used==pool.Count)pool.Add([]);
            var list=pool[used];list.Clear();
            overlays.Add((key,bank));
            if(afterBanks&&bank!=null)list.AddRange(bank);
            return Bins[key]=list;
        }
        internal void AppendBanks(){
            for(int i=0;i<overlays.Count;i++)if(overlays[i].Bank is {} bank)pool[i].AddRange(bank);
        }
    }
    sealed class PassageGrid(World world,int map,PassageVersion version,PassageDoors doors) {
        public readonly PassageVersion Version=version;
        public readonly HashSet<int> NoRefuge=[];
        public readonly PassageDoors Doors=doors;
        public readonly HashSet<int> Homes=doors.Homes,NearHomes=doors.NearHomes;
        public int? LastResort;
        public readonly (HashSet<int> Spans,HashSet<int> Ends) Narrow=version.Map.NarrowGround();
        readonly DoorBins bins=doors.Bins;
        readonly double range2=2048d*version.Radius*version.Radius;
        static int Bin(double x)=>(int)Math.Floor(x/512);
        // A door added or removed on the other side of the world does not
        // invalidate an empty bin. Populated bins also depend on island
        // connectivity and refuges, so always re-evaluate those on edits.
        public void Remember(WalkingStep step,double x,double y){
            step.CheckedPassage=this;
            step.CheckedEmpty=bins[(Bin(x),Bin(2*y))]==null;
        }
        public bool StillEmpty(WalkingStep step,double x,double y){
            if(!step.CheckedEmpty||step.CheckedPassage is not PassageGrid prior||
               Version.Map!=prior.Version.Map||Version.Land!=prior.Version.Land||
               Version.Terrain!=prior.Version.Terrain||Version.Steps!=prior.Version.Steps||
               Version.Radius!=prior.Version.Radius)return false;
            return bins[(Bin(x),Bin(2*y))]==null;
        }
        public void Add(int x,int y,int court=-1,bool natural=false){
            double r=(Version.Radius+4)*CellSpan;
            for(int j=Bin(2*y-r);j<=Bin(2*y+r);j++)
            for(int i=Bin(x-r);i<=Bin(x+r);i++){
                var list=bins[(i,j)];
                if(natural)list??=bins[(i,j)]=new PassageDoors.BankBin();
                else if(list==null||list is PassageDoors.BankBin)
                    list=Doors.Open((i,j),list as PassageDoors.BankBin,court==-2);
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
                if(bins[(Bin(pt.X),Bin(2*pt.Y))] is {} entries)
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
            if(bins[(Bin(x),Bin(2*y))] is {} list)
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
        // Workers read only fully labelled islands. An unvisited label is
        // resolved on the owner, before inserting this foot in the grid.
        public bool SampleEntry(double x,double y,out bool pending){
            pending=false;
            var list=bins[(Bin(x),Bin(2*y))];
            if(list is null or PassageDoors.BankBin)return false;
            var m=Version.Map;
            foreach(var at in list){
                if(at.Court==-2)continue;
                double dx=x-at.X,dy=2*(y-at.Y);
                if(dx*dx+dy*dy>range2+1e-7)continue;
                int a=m.CellAt(x,y),b=m.CellAt(at.X,at.Y);
                if(a==b||!m.Land(a)||!m.Land(b))return true;
                if(!m.KnownConnection(a,b,out bool connected)){pending=true;return true;}
                if(connected)return true;
            }
            return false;
        }
        public bool SharedEntry(double x,double y,bool proximityOnly=false){
            var list=bins[(Bin(x),Bin(2*y))];
            if(list is null or PassageDoors.BankBin)return false;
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
                s.Trail.Contains(k)||Narrow.Spans.Contains(k)||bins[(Bin(x),Bin(y*2))] is not {} list)return false;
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
        var version=new PassageVersion(m,m.LandVersion,m.Revision,LayoutAt(map),
            Mines.Count,Gates.Count,MountainGates.Count,HumanMountainGates.Count,m.Steps.Count,Realm?.Site??-1,I("passageRadius"));
        if(passageMaps[map] is {} current&&current.Version==version)return current;
        return passageMaps[map]=IndexPassages(map,version);
    }
    PassageGrid IndexPassages(int map,PassageVersion version){
        var m=version.Map;
        var doors=passageMaps[map]?.Doors??new PassageDoors();
        var fixedLayout=version with {Layout=LayoutAt(map,LayoutLayer.Doors)};
        // Refresh island refuges and per-step permissions even for a tent
        // or foundation. Only unchanged entrance positions are shared.
        if(doors.Version==fixedLayout)return new PassageGrid(this,map,version,doors);
        var grid=new PassageGrid(this,map,version,doors);
        if(doors.Reset(fixedLayout,grid.Narrow.Ends))
            foreach(int cell in grid.Narrow.Ends){
                var at=m.Point(cell);grid.Add(at.X,at.Y,-2,natural:true);
            }
        void Site(int site){
            if(site<0||Area[site]!=map)return;
            var at=Sites[site];grid.Add(at.X,at.Y);
        }
        foreach(var mine in Mines.Values)Site(mine.Mouth);
        int homes=0;
        foreach(var cave in Caves.Values){
            int site=cave.Site;
            if(site<0||Area[site]!=map)continue;
            Site(site);
            doors.IncludeHome(site);homes++;
        }
        // The set now contains old and new addresses. A larger union
        // means at least one ruin vanished, even with simultaneous builds.
        if(doors.Homes.Count!=homes){
            doors.Homes.Clear();doors.NearHomes.Clear();
            foreach(var cave in Caves.Values)if(cave.Site>=0&&Area[cave.Site]==map)
                doors.IncludeHome(cave.Site);
        }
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
        doors.AppendBanks();
        var banks=doors.Banks;
        foreach(int step in m.Steps){
            int shore=m.BridgeLanding(step);
            if(shore>=0){banks.Add(shore);continue;}
            for(int d=0;d<4;d++){
                int k=m.Adjacent(step,d);
                if(m.OpenGround(k)&&!m.Steps.Contains(k))banks.Add(k);
            }
        }
        foreach(int cell in banks)if(!grid.Narrow.Ends.Contains(cell)){
            var at=m.Point(cell);grid.Add(at.X,at.Y,-2);
        }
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
        if(!checkNeighbours)return true;
        bool indexed=rowCount==People.Count&&rowSeq==Seq;
        for(int i=0;i<People.Count;i++){
            // The entrance is shared, so an empty collision bucket does
            // not imply an empty court. Reject distant committed feet only.
            // Changed, unplanned and exceptional actors take the live path.
            if(indexed&&(activity.Dirty[i>>6]&(1UL<<i))==0){
                ref readonly var r=ref rows[i];
                if(r.Map!=map)continue;
                if(!r.Special&&r.Step is {} step&&step.Start==Tick&&step.Site==r.Site&&step.Target==r.Target&&
                   step.AnchorX==r.X&&step.AnchorY==r.Y&&
                   (Math.Abs(step.X-at.X)>2*CellSpan||Math.Abs(step.Y-at.Y)>CellSpan))continue;
            }
            var other=People[i];
            if(other==p||Area[other.Site]!=map||other.InMine>=0||other.InRealm||other.CrossingId!=0||
                other.Guardian!=0||UnderRoof(other))continue;
            var foot=MotionAt(other);
            if(!foot.Airborne&&CellsApart(foot.X-at.X,foot.Y-at.Y)<=2)return false;
        }
        return true;
    }
}
