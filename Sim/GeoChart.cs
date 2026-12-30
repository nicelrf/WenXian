using System.Runtime.CompilerServices;
using System.Buffers;
namespace WenXian.Sim;

public enum GeoKind { Continent, Island, Islet, Sea, Lake, River, Ridge, Forest }

public sealed record GeoFeature(GeoKind Kind,int First,int Anchor,int Area){
    public int Id;
    public string Name="";
    public bool Custom;
    public string TypeName()=>Kind switch{
        GeoKind.Continent=>"大陆",GeoKind.Island=>"岛屿",GeoKind.Islet=>"小屿",GeoKind.Sea=>"海域",
        GeoKind.Lake=>"湖泊",GeoKind.River=>"河流",GeoKind.Ridge=>"山岭",_=>"林海"
    };
    internal bool Land=>Kind<=GeoKind.Islet;
    public static int MinimumNamedArea(Region map)=>Math.Max(16,(map.Cells.Length+159)/160);
}

// Physical geography uses the raw terrain, never passability, stairs, bridges,
// faction territory, map projections, simulation randomness or travel caches.
// Keep only sorted runs for named shapes. The large scratch bitmaps belong to
// one survey, not to each saved map.
internal sealed class GeoChart {
    internal readonly List<GeoFeature> Features=[];
    internal readonly bool RegionalNames;
    readonly record struct Run(int Start,ushort Count,ushort Index){
        public int End=>Start+Count;
    }
    readonly record struct Fragment(int Start,int End);
    sealed record Shape(GeoFeature Info,Fragment[] Rows);
    Run[] baseRuns=[],details=[];
    static int Lookup(Run[] rows,int cell){
        int low=0,high=rows.Length-1;
        while(low<=high){
            int middle=(low+high)>>1;
            var row=rows[middle];
            if(cell<row.Start)high=middle-1;
            else if(cell>=row.End)low=middle+1;
            else return row.Index;
        }
        return -1;
    }
    internal GeoFeature? At(int cell,bool ground=false){
        int i=ground?-1:Lookup(details,cell);
        if(i<0)i=Lookup(baseRuns,cell);
        return i<0?null:Features[i];
    }
    // Compare actual intersecting cells in the two surveys. A lost centre,
    // a new winding inlet or a brush stroke on the opposite shore is harmless.
    internal Dictionary<(int Old,int New),int> Intersections(GeoChart next){
        Dictionary<(int,int),int> overlaps=[];
        void Join(Run[] a,Run[] b,bool riverOnly=false){
            int i=0,j=0;
            while(i<a.Length&&j<b.Length){
                var left=a[i];var right=b[j];
                int count=Math.Min(left.End,right.End)-Math.Max(left.Start,right.Start);
                var key=((int)left.Index,(int)right.Index);
                if(count>0){
                    var one=Features[left.Index];var two=next.Features[right.Index];
                    if(riverOnly?one.Kind==GeoKind.River&&two.Kind==GeoKind.River:
                        a==baseRuns?one.Land==two.Land:one.Kind==two.Kind)
                        overlaps[key]=overlaps.GetValueOrDefault(key)+count;
                }
                if(left.End<=right.End)i++;
                if(right.End<=left.End)j++;
            }
        }
        Join(baseRuns,next.baseRuns);Join(details,next.details);
        // A river may become part of a larger body of water (or be cut
        // off from it) while the channel itself remains on the same cells.
        Join(baseRuns,next.details,true);Join(details,next.baseRuns,true);
        var channels=overlaps.Keys.Where(k=>Features[k.Item1].Kind==GeoKind.River&&
            next.Features[k.Item2].Kind==GeoKind.River).ToArray();
        if(channels.Length!=0){
            var from=channels.Select(k=>k.Item1).ToHashSet();var to=channels.Select(k=>k.Item2).ToHashSet();
            foreach(var k in overlaps.Keys)
                if(from.Contains(k.Item1)&&next.Features[k.Item2].Kind!=GeoKind.River||
                    to.Contains(k.Item2)&&Features[k.Item1].Kind!=GeoKind.River)overlaps.Remove(k);
        }
        return overlaps;
    }

    static bool Marked(uint[] bits,int k)=>(bits[k>>5]&(1u<<k))!=0;
    static void Mark(uint[] bits,int k)=>bits[k>>5]|=1u<<k;
    // Water has no flow field. Find reaches bracketed by actual banks in at
    // least one axis. A narrow run open at a map edge is not a pair of banks.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    static void Channels(Region m,uint[] channel,int width){
        var cells=m.Cells;int w=m.Width;
        int[] columns=new int[w];
        for(int row=0;row<cells.Length;row+=w){
            int across=0;
            for(int x=0;x<w;x++){
                int k=row+x;
                if(cells[k]==0){across++;columns[x]++;continue;}
                if(across<=width&&across<x)
                    for(int c=k-across;c<k;c++)Mark(channel,c);
                int above=columns[x];
                if(above<=width&&row>above*w)
                    for(int c=k-above*w;c<k;c+=w)Mark(channel,c);
                columns[x]=across=0;
            }
        }
    }
    // Keep an empty map slot for a realm without local names.
    internal GeoChart(){}
    internal GeoChart(Region m,bool regionalNames=true){
        RegionalNames=regionalNames;
        if(!m.Wild)return;
        int count=(m.Cells.Length+31)/32;
        var pool=ArrayPool<uint>.Shared;
        var seen=pool.Rent(count);var channel=pool.Rent(count);
        try{
            int width=Math.Clamp(Math.Min(m.Width,m.Height)/22,3,96);
            Array.Clear(seen,0,count);
            baseRuns=Survey(m,seen,null,width);
            Array.Clear(seen,0,count);Array.Clear(channel,0,count);
            Channels(m,channel,width);
            details=Survey(m,seen,channel,width);
        }finally{pool.Return(channel);pool.Return(seen);}
    }

    // Bounded selection prevents speckles in an imported photo from turning
    // into millions of allocations or labels. Ties favour the earliest cell.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    Run[] Survey(Region m,uint[] seen,uint[]? channel,int width){
        const int limit=512;
        var best=new PriorityQueue<Shape,(int Size,int Order)>();
        int w=m.Width,n=m.Cells.Length;
        int minimumArea=RegionalNames?GeoFeature.MinimumNamedArea(m):1;
        byte[] cells=m.Cells;
        int minRidge=Math.Clamp(n/180000,4,120),minForest=Math.Clamp(n/36000,16,600);
        int minWater=Math.Clamp(n/240000,4,96);
        List<Fragment> rows=[];
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int Class(int k){
            byte t=cells[k];
            if(channel==null)return t==0?0:1;
            if(t==(byte)Ground.Valley)return -1; // Channel class 4 is reserved for rivers.
            if(t>1)return t;
            return t==0&&Marked(channel,k)?4:-1;
        }
        int type=0;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool Free(int k)=>!Marked(seen,k)&&Class(k)==type;
        int area=0,x0=0,x1=0,y0=0,y1=0;
        long sumX=0,sumY=0;
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        int Extend(int k){
            int y=k/w,line=y*w,left=k,right=k+1;
            while(left>line&&Free(left-1))left--;
            while(right<line+w&&Free(right))right++;
            for(int c=left;c<right;c++)Mark(seen,c);
            rows.Add(new(left,right));
            int size=right-left,x=left-line;
            area+=size;sumX+=(long)size*(2*x+size-1)/2;sumY+=(long)y*size;
            x0=Math.Min(x0,x);x1=Math.Max(x1,x+size-1);y1=Math.Max(y1,y);
            return right;
        }
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        void Neighbours(int from,int to){
            for(int c=from;c<to;)c=Free(c)?Extend(c):c+1;
        }
        for(int start=0;start<n;start++){
            if(Marked(seen,start)||(type=Class(start))<0)continue;
            rows.Clear();
            area=x1=0;sumX=sumY=0;x0=w;y0=y1=start/w;
            Extend(start);
            for(int i=0;i<rows.Count;i++){
                var row=rows[i];
                if(row.Start>=w)Neighbours(row.Start-w,row.End-w);
                if(row.Start<n-w)Neighbours(row.Start+w,row.End+w);
            }
            if(area<minimumArea||best.Count>=limit&&best.Peek().Info.Area>=area)continue;
            int dx=x1-x0+1,dy=y1-y0+1,span=Math.Max(dx,dy);
            bool longReach=span>=10&&(long)span*span>=4L*area;
            GeoKind kind;
            if(type==1)kind=area>=n*.14?GeoKind.Continent:area>=Math.Max(16,n/500)?GeoKind.Island:GeoKind.Islet;
            else if(type==0){
                bool edge=x0==0||x1==w-1||y0==0||y1==m.Height-1;
                if(!edge&&area<minWater)continue;
                kind=longReach&&area<=span*width?GeoKind.River:edge?GeoKind.Sea:GeoKind.Lake;
            }else if(type==2){
                if(area<minForest)continue;
                kind=GeoKind.Forest;
            }else if(type==3){
                if(area<minRidge)continue;
                kind=GeoKind.Ridge;
            }else{
                if(!longReach||span<width*2||At(start,true) is not {Kind:GeoKind.Sea or GeoKind.Lake} parent||
                    parent.Area<2*area)continue;
                kind=GeoKind.River;
            }
            // Choose the closest real cell to the centroid. The centroid
            // itself may lie out to sea in a crescent-shaped archipelago.
            int cx=(int)((sumX+area/2)/area),cy=(int)((sumY+area/2)/area);
            int anchor=-1,distance=int.MaxValue;
            foreach(var row in rows){
                int y=row.Start/w,k=Math.Clamp(y*w+cx,row.Start,row.End-1);
                int x=k%w,d=(x-cx)*(x-cx)+(y-cy)*(y-cy);
                if(d<distance||d==distance&&k<anchor){anchor=k;distance=d;}
            }
            // The centre of an outer sea is often in a river mouth, or
            // even inside the mainland. Among balanced runs prefer open
            // water with clearance on all four sides, then the centroid.
            if(kind==GeoKind.Sea&&area>n/25){
                int bestGap=-1;
                int search=Math.Max(6,Math.Min(w,m.Height)/10);
                foreach(var row in rows){
                    int k=(row.Start+row.End-1)/2,x=k%w,y=k/w;
                    int room=Math.Min(search,Math.Min(k-row.Start,Math.Min(y,m.Height-1-y)));
                    if(room<bestGap)continue;
                    int gap=0;
                    while(gap<room&&cells[k-(gap+1)*w]==0&&cells[k+(gap+1)*w]==0)gap++;
                    int d=(x-cx)*(x-cx)+(y-cy)*(y-cy);
                    if(gap>bestGap||gap==bestGap&&d<distance){bestGap=gap;distance=d;anchor=k;}
                }
            }
            if(best.Count>=limit)best.Dequeue();
            best.Enqueue(new(new(kind,start,anchor,area),rows.ToArray()),(area,-start));
        }
        var shapes=best.UnorderedItems.Select(p=>p.Element)
            .OrderByDescending(s=>s.Info.Area).ThenBy(s=>s.Info.First).ToArray();
        Run[] runs=new Run[shapes.Sum(s=>s.Rows.Length)];int offset=0;
        foreach(var s in shapes){
            int index=Features.Count;Features.Add(s.Info);
            foreach(var row in s.Rows)runs[offset++]=new(row.Start,(ushort)(row.End-row.Start),(ushort)index);
        }
        Array.Sort(runs,static(a,b)=>a.Start.CompareTo(b.Start));
        return runs;
    }
}
