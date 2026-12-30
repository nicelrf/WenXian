using WenXian.Sim;

// Observe the committed positions without consulting the traffic solver's
// candidate lists. Stopped and already arrived actors stay in every sweep.
internal sealed class NarrowSweep(int count) {
    const double Eps=1e-6,Width=17.5-Eps,Depth=15-Eps;
    internal struct Segment {
        public double X,Y,EndX,EndY;
        public int Map,Id,Next;
    }
    readonly Segment[] feet=new Segment[count];
    internal ref readonly Segment At(int i)=>ref feet[i];
    readonly int[] changed=new int[count];
    readonly int[] heads=new int[256*256];
    long? lastTick;
    public long Collisions,Jumps,Wet,Air,Walls;
    public double MaxStride;
    string? first;
    public override string ToString()=>
        $"collisions={Collisions} jumps={Jumps} wetOrBlocked={Wet} walls={Walls} air={Air} maxStride={MaxStride:F4}px{first}";

    // Separating axes of the relative line segment and the open footprint
    // rectangle. The third axis is perpendicular to relative motion.
    static bool Hit(in Segment a,in Segment b){
        double x=a.X-b.X,u=a.EndX-b.EndX;
        if(x>=Width&&u>=Width||x<=-Width&&u<=-Width)return false;
        double y=a.Y-b.Y,v=a.EndY-b.EndY;
        if(y>=Depth&&v>=Depth||y<=-Depth&&v<=-Depth)return false;
        double dx=u-x,dy=v-y;
        return dx==0&&dy==0||Math.Abs(x*dy-y*dx)<Width*Math.Abs(dy)+Depth*Math.Abs(dx);
    }

    // Traverse every diamond intersected by the foot, even when a short
    // diagonal clips a sliver of sea between two dry endpoints. At a corner
    // Region.CellAt assigns the exact point to the higher row and column.
    static bool Dry(Region m,in Segment s){
        double x=s.X/64+s.Y/32+m.Width*.5,y=s.Y/32-s.X/64+m.Height*.5;
        double u=s.EndX/64+s.EndY/32+m.Width*.5,v=s.EndY/32-s.EndX/64+m.Height*.5;
        int a=(int)Math.Floor(x),b=(int)Math.Floor(y),c=(int)Math.Floor(u),d=(int)Math.Floor(v);
        if((uint)a>=m.Width||(uint)b>=m.Height||(uint)c>=m.Width||(uint)d>=m.Height||!m.Land(a+b*m.Width))return false;
        if(a==c&&b==d)return true;
        if(!m.Land(c+d*m.Width))return false;
        int sx=Math.Sign(c-a),sy=Math.Sign(d-b);
        double dx=Math.Abs(u-x),dy=Math.Abs(v-y);
        while(a!=c||b!=d){
            double crossX=a==c?double.PositiveInfinity:(sx>0?a+1-x:x-a)*dy;
            double crossY=b==d?double.PositiveInfinity:(sy>0?b+1-y:y-b)*dx;
            if(crossX==crossY&&sx!=sy&&!m.Land(Math.Max(a,a+sx)+Math.Max(b,b+sy)*m.Width))return false;
            if(crossX<=crossY)a+=sx;
            if(crossY<=crossX)b+=sy;
            if((a!=c||b!=d)&&!m.Land(a+b*m.Width))return false;
        }
        return true;
    }

    // The empty test field has no trees or structures. Check that property
    // once for the terrain and every tick for buildings, otherwise perform
    // the game's continuous wall, peak and trunk sweep as well.
    Region? terrain;
    int revision,suppressed;
    bool clear;
    bool EmptyField(World w){
        if(w.Maps.Length!=1||w.Sects.Count!=0||w.Caves.Count!=0||w.Realm!=null||w.Fairs.Count!=0)return false;
        var m=w.Maps[0];
        if(terrain==m&&revision==m.Revision&&suppressed==m.SuppressedTrees.Count)return clear;
        terrain=m;revision=m.Revision;suppressed=m.SuppressedTrees.Count;
        clear=suppressed==m.Cells.Length&&!m.Cells.AsSpan().Contains((byte)Ground.Peak);
        if(clear)for(int c=0;c<m.Cells.Length;c++)if(!m.SuppressedTrees.Contains(c)){clear=false;break;}
        return clear;
    }

    static int Bin(double x)=>(int)Math.Floor(x/24);
    public void Sample(World w){
        if(w.People.Count!=feet.Length||lastTick.HasValue&&lastTick.Value+1!=w.Tick)
            throw new InvalidOperationException($"Incomplete narrow sweep at tick {w.Tick}");
        Array.Clear(heads);
        bool empty=EmptyField(w);
        int pending=0;
        bool reuse=lastTick.HasValue&&Collisions==0;
        double maxX=0,maxY=0,longest=0;
        for(int i=0;i<feet.Length;i++){
            var p=w.People[i];
            var a=w.MotionAt(p,0);var b=w.MotionAt(p,1);
            ref var s=ref feet[i];
            int map=w.Area[p.Site];
            if(!double.IsFinite(a.X+a.Y+b.X+b.Y)||lastTick.HasValue&&s.Id!=p.Id)
                throw new InvalidOperationException($"Invalid narrow sample at tick {w.Tick} id={p.Id}");
            if(lastTick.HasValue&&(s.Map!=map||Math.Abs(s.EndX-a.X)>Eps||Math.Abs(s.EndY-a.Y)>Eps)){
                Jumps++;
                first??=$" firstJump={w.Tick}/{p.Id} ({s.EndX:F5},{s.EndY:F5})->({a.X:F5},{a.Y:F5})";
            }
            // Reuse only a pair of *identical* stationary segments. Changes
            // smaller than the continuity epsilon still require a new test.
            bool same=reuse&&s.Map==map&&a.X==b.X&&a.Y==b.Y&&
                s.X==a.X&&s.Y==a.Y&&s.EndX==b.X&&s.EndY==b.Y;
            s.Map=map;s.Id=p.Id;s.X=a.X;s.Y=a.Y;s.EndX=b.X;s.EndY=b.Y;
            double dx=b.X-a.X,dy=b.Y-a.Y;
            longest=Math.Max(longest,dx*dx+dy*dy);
            if(a.Airborne||b.Airborne||p.CrossingId!=0||p.Rescue!=null||p.Rescuing!=0){
                Air++;first??=$" firstAir={w.Tick}/{p.Id}";
            }
            bool blocked=!empty&&!w.GroundClear(map,a.X,a.Y,b.X,b.Y);
            if(blocked)Walls++;
            if(!Dry(w.Maps[map],s)||blocked||p.Water!=null){
                Wet++;first??=$" firstTerrain={w.Tick}/{p.Id} ({a.X:F5},{a.Y:F5})->({b.X:F5},{b.Y:F5})";
            }

            // Identical stationary pairs were checked on the last tick.
            // Still index all of them before checking any other segment,
            // including a stopped actor with a larger ID than its visitor.
            // After a collision, fall back to the full sweep on every tick.
            if(!same){changed[pending++]=i;continue;}
            int bucket=((Bin(a.Y)&255)<<8)|(Bin(a.X)&255);
            s.Next=heads[bucket]-1;heads[bucket]=i+1;
        }
        for(int k=0;k<pending;k++){
            int i=changed[k];
            ref var s=ref feet[i];
            double dx=s.EndX-s.X,dy=s.EndY-s.Y;
            // Index each segment by its midpoint. Enlarge the query by both
            // half-strides. Wrapping the grid can add candidates, never omit
            // any. Visit each wrapped bin once, including for anomalous leaps.
            double x=(s.X+s.EndX)*.5,y=(s.Y+s.EndY)*.5,hx=Math.Abs(dx)*.5,hy=Math.Abs(dy)*.5;
            double rx=17.5+hx+maxX,ry=15+hy+maxY;
            int left=Bin(x-rx),top=Bin(y-ry),right=Math.Min(left+255,Bin(x+rx)),bottom=Math.Min(top+255,Bin(y+ry));
            for(int row=top;row<=bottom;row++)
            for(int col=left;col<=right;col++)
            for(int j=heads[((row&255)<<8)|(col&255)]-1;j>=0;j=feet[j].Next){
                ref var q=ref feet[j];
                if(q.Map!=s.Map||!Hit(s,q))continue;
                Collisions++;first??=$" firstContact={w.Tick}/{s.Id}/{q.Id}";
            }
            int key=((Bin(y)&255)<<8)|(Bin(x)&255);
            s.Next=heads[key]-1;heads[key]=i+1;
            maxX=Math.Max(maxX,hx);maxY=Math.Max(maxY,hy);
        }
        MaxStride=Math.Max(MaxStride,Math.Sqrt(longest));lastTick=w.Tick;
    }
}
