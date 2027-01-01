namespace WenXian.Sim;

// Solid walls of the baked Blender models, in map coordinates before zoom.
// Anchor is the foot of the stairs. Neither the stairs nor roof overhangs
// block the ground. Undo the 2:1 projection before testing a rotated wall.
public readonly struct HouseBase {
    public readonly double X,Y;
    readonly double u,v,hw,hd;
    internal bool SameWall(in HouseBase h)=>X==h.X&&Y==h.Y&&u==h.u&&v==h.v&&hw==h.hw&&hd==h.hd;
    internal (double X,double Y) GroundAxis=>(u,-v);
    public static float Scale(Hall kind)=>kind switch{
        Hall.Main=>1.18f,Hall.Library=>1.01f,Hall.Elder=>.92f,Hall.Dorm=>.96f,
        Hall.Forge or Hall.Alchemy=>.94f,_=>1
    };
    public HouseBase(double centerX,double centerY,double width,double depth,double degrees){
        X=centerX;Y=centerY;hw=width/2;hd=depth/2;
        double radians=degrees*Math.PI/180;
        u=Math.Cos(radians);v=Math.Sin(radians);
    }
    public HouseBase(int appearance,Building b,double siteX,double siteY){
        int row=Math.Max(0,b.Number-1)/2;
        var (x,y)=b.Anchor;
        var (w,d,angle,dy)=b.Kind switch{
            Hall.Main=>(appearance/Sect.Tones) switch{
                1=>(108,54,-15,-23),2=>(116,54,-12,-22),_=>(115,56,-11,-22)},
            Hall.Store=>(57,33,24,-10),Hall.Forge=>(49,32,24,-9),
            Hall.Alchemy=>(43,36,24,-10),Hall.Library=>(49,34,24,-10),
            Hall.Elder when row%2!=0=>(53,32,25,-9),Hall.Elder=>(52,35,24,-10),
            Hall.Dorm when row%3==1=>(57,28,32,-10),
            Hall.Dorm when row%3==2=>(63,32,12,-9),_=>(68,29,18,-9)
        };
        double scale=Scale(b.Kind);
        int sign=x>0&&b.Kind!=Hall.Main?-1:1;
        X=siteX+x+(b.Kind==Hall.Main?0:-7*sign*scale);Y=siteY+y+dy*scale;
        double radians=sign*angle*Math.PI/180;
        u=Math.Cos(radians);v=Math.Sin(radians);
        hw=w*scale/2;hd=d*scale/2;
    }
    internal static bool Slab(double x,double dx,double extent,ref double lo,ref double hi){
        if(Math.Abs(dx)<1e-10)return Math.Abs(x)<=extent;
        double a=(-extent-x)/dx,b=(extent-x)/dx;
        lo=Math.Max(lo,Math.Min(a,b));hi=Math.Min(hi,Math.Max(a,b));
        return lo<=hi;
    }
    bool Clip(double x,double y,double dx,double dy,double pad,ref double lo,ref double hi){
        return Slab(u*x-2*v*y,u*dx-2*v*dy,hw+pad,ref lo,ref hi)&&
            Slab(v*x+2*u*y,v*dx+2*u*dy,hd+pad,ref lo,ref hi);
    }
    internal (double x,double y) Corner(int i,double clearance=9){
        double a=(i%2==0?1:-1)*(hw+clearance),b=(i<2?1:-1)*(hd+clearance);
        return (X+u*a+v*b,Y+(-v*a+u*b)/2);
    }
    public double? Front(double x){
        double lo=-100,hi=100;
        return Clip(x-X,0,0,1,0,ref lo,ref hi)?Y+hi:null;
    }
    public bool Contains(double x,double y)=>Entry(x,y,x,y,0)<=1;
    // Local room coordinates range from -1 to 1 on each wall axis.
    internal (double X,double Y) Inside(double across,double depth){
        double a=across*hw,b=depth*hd;
        return (X+u*a+v*b,Y+(-v*a+u*b)/2);
    }
    internal double Entry(double x,double y,double tx,double ty,double pad=3){
        double lo=0,hi=1;
        return Clip(x-X,y-Y,tx-x,ty-y,pad,ref lo,ref hi)?lo:double.PositiveInfinity;
    }
}

// Sparse spatial bins for local sweeps and a cached mask for grid edges.
// Address cells and economic ownership stay intact, even at a front door.
internal sealed class HouseGrid(Region region,TreeLayout trees,HouseGrid? previous=null) {
    readonly Dictionary<(int,int),List<HouseBase>> bins=new();
    // The address is a grid cell. The actual front steps can be half a
    // cell away, and a free address point may be behind the side wall.
    internal readonly Dictionary<int,(int X,int Y)> Doors=new();
    public bool ApproachDoor(Region m,int plot,out int end,out double x,out double y){
        end=-1;x=y=0;
        if(!Doors.TryGetValue(plot,out var at))return false;
        ReadOnlySpan<(int dx,int dy)> places=[(0,6),(-8,7),(8,7),(0,3),(0,12),(-14,10),(14,10)];
        foreach(var (dx,dy) in places){
            x=at.X+dx;y=at.Y+dy;
            int k=m.CellAt(x,y);
            if(!m.Land(k)||!m.ClearPatch(plot,k)||Entry(x,y,x,y)<=1)continue;
            int approach=Approach(m,k,x,y,true);
            if(!m.Land(approach))continue;
            int link=WalkLink(m,approach,x,y);
            var p=m.Point(link);
            if(!m.ClearPatch(k,link)||Entry(p.X,p.Y,x,y)<=1||World.NaturalHit(m,trees,p.X,p.Y,x,y).Cell>=0)continue;
            end=link;return true;
        }
        return false;
    }
    // Overlapping wall neighbourhoods can share an origin. Removing a wall
    // only retires its own contribution, never the neighbour's edge tests.
    readonly Dictionary<int,int> coverage=new(),blocked=new();
    // One bit per 8 cells. Reject distant blocks before probing the
    // sparse wall dictionary on every expansion of a long route.
    readonly uint[] wallBlocks=new uint[(region.Cells.Length+255)>>8];
    // Yes/no results expire with this grid. A prior successful trail is
    // only a candidate after a stall moves. Validate every step against
    // current terrain and walls before reusing it, never a stale verdict.
    readonly Dictionary<(int from,int to),bool> oreRoads=new();
    readonly Dictionary<(int from,int to),int[]> oreTrails=previous?.oreTrails??new();
    internal bool OpenTrail(ReadOnlySpan<int> cells){
        for(int i=1;i<cells.Length;i++){
            int a=cells[i-1],b=cells[i];
            if(!region.Land(a)||!region.Land(b))return false;
            int dir=0;
            while(dir<8&&region.Adjacent(a,dir)!=b)dir++;
            if(dir==8||region.Step(a,dir)!=b||(BlockedMask(region,a)&(1<<dir))!=0)return false;
        }
        return true;
    }
    internal int[] FollowStreet(int[] path){
        if(path.Length<2||trees.StreetsByDoor.Count==0)return path;
        if(trees.StreetsByDoor.TryGetValue(path[0],out var a))path=a.Guide(region,this,path);
        if(trees.StreetsByDoor.TryGetValue(path[^1],out var b)&&a!=b)path=b.Guide(region,this,path);
        return path;
    }
    public bool OreRoad(LandSearch search,int from,int to){
        var key=(from,to);
        if(oreRoads.TryGetValue(key,out bool known))return known;
        if(oreTrails.TryGetValue(key,out var path)&&OpenTrail(path))return oreRoads[key]=true;
        if(search.Find(region,from,to,0,int.MaxValue,this,reachOnly:true) is not {} found)return oreRoads[key]=false;
        if(oreTrails.Count>=512)oreTrails.Clear();
        oreTrails[key]=found;
        return oreRoads[key]=true;
    }
    static int Bin(double n)=>(int)Math.Floor(n/192);
    readonly record struct Wall(HouseBase Shape,int Plot){
        public bool Same(in Wall other)=>Plot==other.Plot&&Shape.SameWall(other.Shape);
    }
    List<Wall> current=[],pending=[];
    readonly HashSet<(int,int)> changed=[];
    readonly Stack<List<HouseBase>> spare=[];
    internal bool Matches(Region m)=>region==m;
    internal int Revision {get;private set;}

    // Collect descriptors in the original order. A tent or a cave typically
    // changes one entry, even when the rest of the map contains 5000 walls.
    internal void Begin(TreeLayout next){
        trees=next;Doors.Clear();pending.Clear();oreRoads.Clear();Revision++;
    }
    internal void Include(HouseBase h,int plot)=>pending.Add(new(h,plot));
    internal void Finish(){
        int first=0,old=current.Count,next=pending.Count;
        while(first<old&&first<next&&current[first].Same(pending[first]))first++;
        if(first==old&&first==next)return;
        while(old>first&&next>first&&current[old-1].Same(pending[next-1])){old--;next--;}
        changed.Clear();
        for(int i=first;i<old;i++)Mark(current[i],-1);
        for(int i=first;i<next;i++)Mark(pending[i],1);
        // Populate only touched bins, but keep insertion order even if a
        // wall was inserted in the middle. Round uses that order for ties.
        foreach(var key in changed)if(bins.Remove(key,out var list)){list.Clear();spare.Push(list);}
        if(first==0&&next==pending.Count){
            foreach(var wall in pending)Insert(wall.Shape,true);
        }else{
            // Most edits affect just one or two bins. Reject disjoint
            // walls without hashing all four corners on the whole map.
            int left=int.MaxValue,right=int.MinValue,top=int.MaxValue,bottom=int.MinValue;
            foreach(var (x,y) in changed){
                left=Math.Min(x,left);right=Math.Max(x,right);
                top=Math.Min(y,top);bottom=Math.Max(y,bottom);
            }
            foreach(var wall in pending){
                var h=wall.Shape;
                if(Bin(h.X+88)<left||Bin(h.X-88)>right||Bin(2*h.Y+88)<top||Bin(2*h.Y-88)>bottom)continue;
                Insert(h,false);
            }
        }
        (current,pending)=(pending,current);
    }
    void Mark(in Wall wall,int delta){
        foreach(var (first,last) in TerrainBrush.Rows(region,wall.Plot,4))
        for(int k=first;k<=last;k++){
            int count=coverage.GetValueOrDefault(k)+delta;
            if(count==0)coverage.Remove(k);
            else{coverage[k]=count;wallBlocks[k>>8]|=1u<<(k>>3);}
            blocked.Remove(k);
        }
        var h=wall.Shape;
        for(int i=Bin(h.X-88);i<=Bin(h.X+88);i++)
        for(int j=Bin(2*h.Y-88);j<=Bin(2*h.Y+88);j++)changed.Add((i,j));
    }
    void Insert(HouseBase h,bool all){
        for(int i=Bin(h.X-88);i<=Bin(h.X+88);i++)
        for(int j=Bin(2*h.Y-88);j<=Bin(2*h.Y+88);j++){
            if(!all&&!changed.Contains((i,j)))continue;
            if(!bins.TryGetValue((i,j),out var list))bins[(i,j)]=list=spare.TryPop(out var old)?old:[];
            list.Add(h);
        }
    }
    public void Add(Region m,HouseBase h,int plot){
        if(region!=m)throw new ArgumentException(nameof(m));
        oreRoads.Clear();Revision++;current.Add(new(h,plot));
        Mark(current[^1],1);Insert(h,true);
    }
    public double Entry(double x,double y,double tx,double ty,double pad=3){
        double first=double.PositiveInfinity;
        int extra=(int)Math.Max(0,pad-3);
        int right=Bin(Math.Max(x,tx)+extra),bottom=Bin(2*Math.Max(y,ty)+extra);
        for(int i=Bin(Math.Min(x,tx)-extra);i<=right;i++)
            for(int j=Bin(2*Math.Min(y,ty)-extra);j<=bottom;j++)
                if(bins.TryGetValue((i,j),out var buildings))
                    foreach(var h in buildings)first=Math.Min(first,h.Entry(x,y,tx,ty,pad));
        return first;
    }
    // A fighter who has lost sight of the opponent rounds the nearer
    // visible corner instead of endlessly strafing against the same wall.
    public bool Round(double x,double y,double tx,double ty,out double dx,out double dy,double pad=3){
        dx=dy=0;
        if(Entry(x,y,tx,ty,pad)>1)return false;
        HouseBase wall=default;double first=double.PositiveInfinity;
        double extra=Math.Max(0,pad-3);
        for(int i=Bin(Math.Min(x,tx)-extra);i<=Bin(Math.Max(x,tx)+extra);i++)
            for(int j=Bin(2*Math.Min(y,ty)-extra);j<=Bin(2*Math.Max(y,ty)+extra);j++)
                if(bins.TryGetValue((i,j),out var list))foreach(var h in list){
                    double t=h.Entry(x,y,tx,ty,pad);
                    if(t<first){first=t;wall=h;}
                }
        static double Gap(double a,double b)=>Math.Sqrt(a*a+4*b*b);
        double best=double.PositiveInfinity;
        for(int i=0;i<4;i++){
            var (cx,cy)=wall.Corner(i,pad+6);
            double dist=Gap(cx-x,cy-y);
            if(dist<6||Entry(x,y,cx,cy,pad)<=1)continue;
            double cost=dist+Gap(tx-cx,ty-cy)+(Entry(cx,cy,tx,ty,pad)<=1?90:0);
            if(cost<best){best=cost;dx=cx-x;dy=cy-y;}
        }
        return double.IsFinite(best);
    }
    public int BlockedMask(Region m,int a){
        if((uint)a>=m.Cells.Length||(wallBlocks[a>>8]&(1u<<(a>>3)))==0)return 0;
        return WallMask(m,a);
    }
    int WallMask(Region m,int a){
        if(blocked.TryGetValue(a,out int known))return known;
        if(!coverage.ContainsKey(a))return 0;
        int mask=0;
        var (x,y)=m.Point(a);
        for(int i=0;i<8;i++){
            int k=m.Adjacent(a,i);
            if(k<0)continue;
            var (tx,ty)=m.Point(k);
            if(Entry(x,y,tx,ty)<=1)mask|=1<<i;
        }
        return blocked[a]=mask;
    }
    // All three inputs belong to the same layout revision. A read-only
    // walking pass can keep the grid instead of looking it up per stride.
    internal bool ClearStep(double x,double y,double tx,double ty)=>
        Entry(x,y,tx,ty)>1&&World.NaturalHit(region,trees,x,y,tx,ty).Cell<0;
    public bool Clear(Region m,int[] path,double x,double y){
        foreach(int k in path){
            var (tx,ty)=m.Point(k);
            if(Entry(x,y,tx,ty)<=1||World.NaturalHit(region,trees,x,y,tx,ty).Cell>=0)return false;
            x=tx;y=ty;
        }
        return true;
    }
    // Two neighbouring walls may cut all eight centre-to-centre edges
    // without closing the passage between them. A visible point on the
    // far side can be walked to as part of the timed entry/exit segment.
    public bool HasWayOut(Region m,int cell){
        int mask=BlockedMask(m,cell);
        if(mask==0)return true;
        for(int d=0;d<8;d++)if((mask&(1<<d))==0&&m.Land(m.Step(cell,d)))return true;
        return false;
    }
    public int WalkLink(Region m,int near,double x,double y){
        if(near<0||HasWayOut(m,near))return near;
        int origin=m.CellAt(x,y);
        if(!m.Land(origin))return near;
        int best=near;double distance=double.MaxValue;
        foreach(var (first,last) in TerrainBrush.Rows(m,origin,3))for(int k=first;k<=last;k++){
            if(k==near||!m.Land(k)||!m.ClearPatch(origin,k)||!HasWayOut(m,k))continue;
            var (px,py)=m.Point(k);
            double d=(px-x)*(px-x)+4*(py-y)*(py-y);
            if(d>=distance||Entry(x,y,px,py)<=1||World.NaturalHit(region,trees,x,y,px,py).Cell>=0)continue;
            best=k;distance=d;
        }
        return best;
    }
    // A footprint can straddle a neighbouring cell. Find the closest usable
    // waypoint for a destination, or a visible connector from the actual feet.
    public int Approach(Region m,int cell,double x,double y,bool leaving){
        if((uint)cell>=m.Cells.Length)return -1;
        var (cx,cy)=m.Point(cell);
        if(Entry(cx,cy,x,y)>1&&(!leaving||(x==cx&&y==cy)||World.NaturalHit(region,trees,cx,cy,x,y).Cell<0))return cell;
        int best=-1;double distance=double.MaxValue;
        foreach(var (first,last) in TerrainBrush.Rows(m,cell,3))for(int k=first;k<=last;k++){
            if(!m.Land(k)||!m.ClearPatch(cell,k))continue;
            var (px,py)=m.Point(k);
            double d=(px-x)*(px-x)+4*(py-y)*(py-y);
            if(d>=distance||Entry(px,py,leaving?x:px,leaving?y:py)<=1||leaving&&World.NaturalHit(region,trees,px,py,x,y).Cell>=0)continue;
            best=k;distance=d;
        }
        return best;
    }
}

public sealed partial class World {
    readonly Dictionary<int,(TreeLayout trees,LayoutStamp stamp,HouseGrid grid)> houseMaps=new();
    HouseGrid? Houses(int map){
        if(!Wild)return null;
        var m=Maps[map];
        var trees=Trees(map);
        var stamp=LayoutAt(map);
        if(houseMaps.TryGetValue(map,out var prior)&&prior.trees==trees&&prior.stamp==stamp)
            return prior.grid;
        var grid=prior.grid!=null&&prior.grid.Matches(m)?prior.grid:new HouseGrid(m,trees,prior.grid);
        grid.Begin(trees);
        foreach(var s in Sects.Values){
            if(Area[s.Site]!=map)continue;
            var t=Sites[s.Site];
            foreach(var b in s.Footprints){
                int k=b.Cell(m,s.Site);
                if(k<0||m.Cells[k]==0)continue;
                grid.Include(new(s.Appearance,b,t.X,t.Y),k);
                if(s.SiteWork?.Plot!=b){
                    var (dx,dy)=b.Anchor;grid.Doors[k]=(t.X+dx,t.Y+dy);
                }
            }
        }
        foreach(var h in OtherStructures(map)){
            int plot=m.CellAt(h.X,h.Y);
            if(plot<0){
                // A doorway may be at the boundary of a small island.
                plot=Math.Clamp((int)Math.Round((h.X+2*h.Y)/64+(m.Width-1)*.5),0,m.Width-1)+
                      Math.Clamp((int)Math.Round((2*h.Y-h.X)/64+(m.Height-1)*.5),0,m.Height-1)*m.Width;
            }
            grid.Include(h,plot);
        }
        grid.Finish();
        houseMaps[map]=(trees,stamp,grid);
        return grid;
    }
    // A new foundation must not be poured under an occupant, a skirmish,
    // or a route already committed. A delayed project keeps its progress.
    bool PlotFree(Sect s,Building b){
        int map=Area[s.Site];var t=Sites[s.Site];
        return PlotFree(map,new HouseBase(s.Appearance,b,t.X,t.Y))&&
            (HasGate(s)||GateBases(s,b).All(post=>PlotFree(map,post)));
    }
    internal bool PlotFree(int map,HouseBase h)=>CheckPlot(map,h);
    bool CheckPlot(int map,HouseBase h,PlotTraffic? batch=null,Cave? decaying=null,
                   Actor? host=null,double x=0,double y=0){
        BuildWolfIndex();
        if(solidWolves[map] is {} wolves)foreach(var wolf in wolves){
            if(!wolf.Placed)continue;
            var from=wolf.At(Tick,0);
            if(h.Entry(from.X,from.Y,wolf.X,wolf.Y,wolf.Radius)<=1)return false;
        }
        if(decaying!=null&&StillObstructed(map,h,decaying))return false;
        var box=new PlotRange(h);
        if(surveyingPlots&&batch==null&&decaying==null&&host==null)
            return courtPlotsInUse.Free(this,map,h,box);
        if(batch==null){
            batch=plotTraffic;
            batch.Collect(this,map,host==null?box:box.Apron(x,y),host);
        }
        return batch.Free(h,box,decaying,host,x,y);
    }
    internal double WallHit(int site,SkillCast shot){
        if(!Wild||shot.Kind==CastKind.Ground)return double.PositiveInfinity;
        int map=Area[site];
        double wall=Houses(map)?.Entry(shot.PrevX,shot.PrevY,shot.X,shot.Y,0)??double.PositiveInfinity;
        if(ArrayWall(map,shot.PrevX,shot.PrevY,shot.X,shot.Y)){
            double lo=0,hi=1;
            for(int i=0;i<12;i++){
                double t=(lo+hi)/2;
                if(ArrayWall(map,shot.PrevX,shot.PrevY,shot.PrevX+(shot.X-shot.PrevX)*t,shot.PrevY+(shot.Y-shot.PrevY)*t))hi=t;
                else lo=t;
            }
            wall=Math.Min(wall,hi);
        }
        return Math.Min(wall,NaturalHit(Maps[map],Trees(map),shot.PrevX,shot.PrevY,shot.X,shot.Y,0).Fraction);
    }
    static void HitWall(SkillCast shot,double time){
        shot.X=shot.PrevX+(shot.X-shot.PrevX)*time;
        shot.Y=shot.PrevY+(shot.Y-shot.PrevY)*time;
        shot.Evaded=false;
    }
    // The address of an occupied lot is stable, even if its physical
    // approach lies one tile in front of the wall.
    (double x,double y) Outside(int site){
        int map=Area[site];var m=Maps[map];var t=Sites[site];
        if(Houses(map) is {} houses&&!HouseClear(map,t.X,t.Y,t.X,t.Y)){
            int k=houses.Approach(m,Cell(site),t.X,t.Y,false);
            if(k>=0)return m.Point(k);
        }
        return (t.X,t.Y);
    }
    public bool HouseClear(int map,double ax,double ay,double bx,double by)=>
        Houses(map) is not {} grid||grid.Entry(ax,ay,bx,by)>1;
    // A valid anchor never jumps to a waypoint. If a sidestep has already
    // reached open ground, start from that committed foot. Only an anchor
    // physically inside a wall can need relocation to its exterior.
    int DepartureCell(Actor p,Region m,HouseGrid grid,int cell){
        int start=grid.Approach(m,cell,p.X,p.Y,true);
        if(!m.Wild||p.Moving||p.Encounter!=null||start>=0&&grid.HasWayOut(m,start))return start;
        var foot=MotionAt(p);
        double x=foot.X,y=foot.Y;
        int at=m.CellAt(x,y);
        if(!foot.Airborne&&m.Land(at)&&m.Connected(cell,at)){
            int link=grid.WalkLink(m,grid.Approach(m,at,x,y,true),x,y);
            if(link>=0&&grid.HasWayOut(m,link)){
                if(x!=p.X||y!=p.Y){
                    p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;p.Step=null;
                }
                return link;
            }
        }
        if(grid.Entry(p.X,p.Y,p.X,p.Y)>1)return start;
        start=grid.Approach(m,cell,p.X,p.Y,false);
        if(start<0||!m.Connected(cell,start))return -1;
        (x,y)=m.Point(start);
        if(!GroundClear(Area[p.Site],x,y,x,y))return -1;
        p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;p.Step=null;
        return grid.WalkLink(m,start,x,y);
    }
}
