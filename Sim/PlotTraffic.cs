namespace WenXian.Sim;

// Bounds in projected map coordinates, including both ends of every segment.
// A shared trail is immutable. The walk from the actor to the first cell and
// from the last cell to the actual destination is specific to each traveller.
internal readonly record struct TrailExtent(int Width,int Left,int Top,int Right,int Bottom) {
    internal static TrailExtent Measure(int[] cells,int width){
        if(width<=0||cells.Length==0)return default;
        int left=int.MaxValue,top=int.MaxValue,right=int.MinValue,bottom=int.MinValue;
        foreach(int c in cells){
            int u=c%width,v=c/width;
            int x=32*(u-v),y=16*(u+v);
            left=Math.Min(left,x);right=Math.Max(right,x);
            top=Math.Min(top,y);bottom=Math.Max(bottom,y);
        }
        return new(width,left,top,right,bottom);
    }
}

public sealed partial class World {
    readonly record struct PlotRange(double Left,double Top,double Right,double Bottom) {
        internal PlotRange(HouseBase plot):this(0,0,0,0){
            var a=plot.Corner(0);var b=plot.Corner(1);
            double rx=Math.Max(Math.Abs(a.x-plot.X),Math.Abs(b.x-plot.X));
            double ry=Math.Max(Math.Abs(a.y-plot.Y),Math.Abs(b.y-plot.Y));
            Left=plot.X-rx;Right=plot.X+rx;Top=plot.Y-ry;Bottom=plot.Y+ry;
        }
        // Include the unrotated apron around the tent entrance as well as its walls.
        internal PlotRange Apron(double x,double y)=>new(Math.Min(Left,x-19),Math.Min(Top,y-12),
            Math.Max(Right,x+19),Math.Max(Bottom,y+12));
        internal bool Contains(double x,double y)=>x>=Left&&x<=Right&&y>=Top&&y<=Bottom;
        internal bool MayCross(Region m,Actor p,Trail route){
            ref readonly var box=ref route.Extent;
            if(box.Width!=m.Width)return true;
            int dx=16*(m.Width-m.Height),dy=8*(m.Width+m.Height-2);
            return !(box.Left-dx>Right&&p.FromX>Right&&p.ToX>Right||
                box.Right-dx<Left&&p.FromX<Left&&p.ToX<Left||
                box.Top-dy>Bottom&&p.FromY>Bottom&&p.ToY>Bottom||
                box.Bottom-dy<Top&&p.FromY<Top&&p.ToY<Top);
        }
    }

    // The scratch list belongs to a single read-only search. A later action,
    // even on the same tick, must collect the current feet and routes again.
    // Blocks write disjoint slices. Consume them in population order.
    sealed class PlotTraffic {
        const int Block=256;
        World world=null!;
        int map;
        PlotRange range;
        bool apron;
        int[] counts=[];
        (int Index,Motion Foot)[] nearby=[];
        int blocks;
        readonly Action<int> filter;
        internal PlotTraffic(){filter=Filter;}
        internal void Collect(World w,int at,PlotRange bounds,Actor? organizer){
            world=w;map=at;range=bounds;apron=organizer!=null;
            blocks=(w.People.Count+Block-1)/Block;
            if(blocks>counts.Length){
                counts=new int[blocks+4];
                nearby=new (int,Motion)[counts.Length*Block];
            }
            if(blocks>=8&&WorkParallelism>1)SimulationBlocks(blocks,filter);
            else for(int i=0;i<blocks;i++)Filter(i);
        }
        void Filter(int block){
            var w=world;var m=w.Maps[map];
            int start=block*Block,end=Math.Min(start+Block,w.People.Count),next=start;
            bool indexed=w.rowCount==w.People.Count&&w.rowSeq==w.Seq;
            for(int i=start;i<end;i++){
                if(indexed&&(w.activity.Dirty[i>>6]&(1UL<<i))==0&&!w.rows[i].Special){
                    ref readonly var row=ref w.rows[i];
                    if(row.Map!=map)continue;
                    if(row.GroundFoot(w.Tick,out var at)){
                        if(range.Contains(at.X,at.Y)||(!row.Moving?range.Contains(row.X,row.Y):
                           row.Person.Route is {} trail&&range.MayCross(m,row.Person,trail)))
                            nearby[next++]=(i,at);
                        continue;
                    }
                }
                var p=w.People[i];
                // A child's offset can consult lazily built terrain masks.
                // Do that on the owner thread for the extra tent apron only.
                if(p.Guardian!=0||p.CrossingId!=0){
                    if(apron||p.Guardian==0&&p.Target>=0&&w.Area[p.Target]==map&&range.Contains(p.ToX,p.ToY))
                        nearby[next++]=(i,default);
                    continue;
                }
                if(w.Area[p.Site]!=map)continue;
                var foot=w.MotionAt(p);
                if(p.Encounter!=null||range.Contains(foot.X,foot.Y)||
                    (!p.Moving?range.Contains(p.X,p.Y):p.Route is {} route&&range.MayCross(m,p,route)))
                    nearby[next++]=(i,foot);
            }
            counts[block]=next-start;
        }
        internal bool Free(HouseBase house,PlotRange box,Cave? decaying,Actor? organizer,double x,double y){
            for(int b=0;b<blocks;b++){
                int end=b*Block+counts[b];
                for(int i=b*Block;i<end;i++){
                    var (id,foot)=nearby[i];var p=world.People[id];
                    if(organizer!=null&&p!=organizer&&p.InMine<0&&!p.InRealm&&world.OnMap(p)==map){
                        if(p.Guardian!=0||p.CrossingId!=0)foot=world.MotionAt(p);
                        if(!foot.Airborne&&Math.Abs(foot.X-x)<19&&Math.Abs(foot.Y-y)<12)return false;
                    }
                    if(world.ObstructsPlot(map,p,foot,house,box,decaying))return false;
                }
            }
            return true;
        }
    }
    readonly PlotTraffic plotTraffic=new();

    // During SectMonth the clock is fixed, but earlier courts can dispatch
    // builders or gatherers. A box is useful only for *excluding* untouched
    // actors. Always test current feet and the full route for a possible hit.
    // Combat, crossings and unmeasured routes bypass the boxes.
    sealed class CourtTraffic {
        PlotRange[] bounds=[];
        ulong[] changed=[],candidates=[];
        int[] bins=[],next=[];
        readonly int[] heads=new int[16384];
        int count,seq;
        // Index each route once at a scale large enough to cover its width
        // and height. An intersecting route starts in the queried bucket or
        // the previous one on each axis. Hash collisions only add checks.
        const int Small=9,Large=19;
        static int Bucket(double x,int shift)=>(int)Math.Floor(x/(1<<shift));
        static int Hash(int map,int x,int y,int shift)=>
            unchecked(map*83492791^x*73856093^y*19349663^shift*571)&16383;
        void Gather(World w,int block){
            int end=Math.Min(count,(block+1)*256);
            for(int i=block*256;i<end;i++){
                ref readonly var row=ref w.rows[i];
                bins[i]=-1;
                if(row.Escorted)continue; // never blocks a site without a tent apron
                var p=row.Person;
                if(p.CrossingId!=0||p.Encounter!=null){changed[i>>6]|=1UL<<i;continue;}
                var foot=w.MotionAt(p);
                double left=Math.Min(row.X,foot.X),right=Math.Max(row.X,foot.X);
                double top=Math.Min(row.Y,foot.Y),bottom=Math.Max(row.Y,foot.Y);
                if(row.Moving&&p.Route is {} trail){
                    var m=w.Maps[row.Map];
                    if(trail.Extent.Width!=m.Width){changed[i>>6]|=1UL<<i;continue;}
                    ref readonly var route=ref trail.Extent;
                    int dx=16*(m.Width-m.Height),dy=8*(m.Width+m.Height-2);
                    left=Math.Min(left,Math.Min(route.Left-dx,Math.Min(p.FromX,p.ToX)));
                    right=Math.Max(right,Math.Max(route.Right-dx,Math.Max(p.FromX,p.ToX)));
                    top=Math.Min(top,Math.Min(route.Top-dy,Math.Min(p.FromY,p.ToY)));
                    bottom=Math.Max(bottom,Math.Max(route.Bottom-dy,Math.Max(p.FromY,p.ToY)));
                }
                int shift=Small;
                double extent=Math.Max(right-left,bottom-top);
                while(shift<Large&&extent>1<<shift)shift+=2;
                if(extent>1<<shift){changed[i>>6]|=1UL<<i;continue;}
                bounds[i]=new(left,top,right,bottom);
                bins[i]=Hash(row.Map,Bucket(left,shift),Bucket(top,shift),shift);
            }
        }
        void Begin(World w){
            w.SyncActivity();count=w.People.Count;seq=w.Seq;
            if(bounds.Length<count){
                bounds=new PlotRange[w.rows.Length];
                changed=new ulong[w.rows.Length>>6];candidates=new ulong[changed.Length];
                bins=new int[bounds.Length];next=new int[bounds.Length];
            }else Array.Clear(changed,0,(count+63)>>6);
            Array.Clear(heads);
            int blocks=(count+255)/256;
            if(WorkParallelism>1)SimulationBlocks(blocks,b=>Gather(w,b));
            else for(int i=0;i<blocks;i++)Gather(w,i);
            for(int i=0;i<count;i++){
                int bin=bins[i];if(bin<0)continue;
                next[i]=heads[bin];heads[bin]=i+1;
            }
            w.activity.PlotEdits=changed;
        }
        internal bool Free(World w,int map,HouseBase house,PlotRange plot){
            if(w.activity.PlotEdits==null||w.Seq!=seq||w.People.Count!=count)Begin(w);
            int words=(count+63)>>6;
            Array.Copy(changed,candidates,words);
            for(int shift=Small;shift<=Large;shift+=2){
                int left=Bucket(plot.Left,shift)-1,right=Bucket(plot.Right,shift);
                int top=Bucket(plot.Top,shift)-1,bottom=Bucket(plot.Bottom,shift);
                for(int y=top;y<=bottom;y++)
                for(int x=left;x<=right;x++)
                for(int i=heads[Hash(map,x,y,shift)]-1;i>=0;i=next[i]-1){
                    ref readonly var r=ref bounds[i];
                    if(r.Left>plot.Right||r.Right<plot.Left||r.Top>plot.Bottom||r.Bottom<plot.Top)continue;
                    candidates[i>>6]|=1UL<<i;
                }
            }
            for(int word=0;word<words;word++)
            for(ulong bits=candidates[word];bits!=0;bits&=bits-1){
                int i=(word<<6)+System.Numerics.BitOperations.TrailingZeroCount(bits);
                var p=w.People[i];
                if(p.Guardian!=0||p.CrossingId==0&&w.Area[p.Site]!=map)continue;
                var foot=p.CrossingId==0?w.MotionAt(p):default;
                if(w.ObstructsPlot(map,p,foot,house,plot,null))return false;
            }
            return true;
        }
    }
    bool surveyingPlots;
    readonly CourtTraffic courtPlotsInUse=new();

    // A failed downgrade is tried again next tick. Keep only a hint about
    // which edge to test first, never permission to build or a blocked flag.
    bool StillObstructed(int map,HouseBase house,Cave cave){
        if(cave.BlockingActor==0||Get(cave.BlockingActor) is not {} p||p.Guardian!=0||
            p.CrossingId!=0||Area[p.Site]!=map||!p.Moving||p.Route is not {} route)return false;
        int i=cave.BlockingEdge;
        if((uint)i>=route.Cells.Length||i>0&&i-1==p.AirStep)return false;
        var m=Maps[map];var to=m.Point(route.Cells[i]);
        (double x,double y)=i==0?(p.FromX,p.FromY):m.Point(route.Cells[i-1]);
        return house.Entry(x,y,to.X,to.Y)<=1;
    }

    bool ObstructsPlot(int map,Actor p,Motion pos,HouseBase house,PlotRange box,Cave? decaying){
        bool Hit(double x,double y,double tx,double ty)=>
            !(x<box.Left&&tx<box.Left||x>box.Right&&tx>box.Right||
              y<box.Top&&ty<box.Top||y>box.Bottom&&ty>box.Bottom)&&house.Entry(x,y,tx,ty)<=1;
        if(p.Guardian!=0)return false;
        if(p.CrossingId!=0)return p.Target>=0&&Area[p.Target]==map&&Hit(p.ToX,p.ToY,p.ToX,p.ToY);
        if(!pos.Airborne&&Hit(pos.X,pos.Y,pos.X,pos.Y))return true;
        if(!p.Moving&&Hit(p.X,p.Y,p.X,p.Y))return true;
        if(p.Encounter?.Live!=null&&LengthOf(pos.X-house.X,pos.Y-house.Y)<145)return true;
        if(!pos.Airborne&&p.Encounter is {Chase:{} chase} d){
            var end=chase.At(p,d.Winner,chase.End);
            if(Hit(pos.X,pos.Y,end.X,end.Y))return true;
        }
        var m=Maps[map];
        if(!p.Moving||p.Route is not {} route||!box.MayCross(m,p,route))return false;
        double x=p.FromX,y=p.FromY;
        for(int i=0;i<route.Cells.Length;i++){
            var (tx,ty)=m.Point(route.Cells[i]);
            if((i==0||i-1!=p.AirStep)&&Hit(x,y,tx,ty)){
                if(decaying!=null){decaying.BlockingActor=p.Id;decaying.BlockingEdge=i;}
                return true;
            }
            x=tx;y=ty;
        }
        return Hit(x,y,p.ToX,p.ToY);
    }
}
