namespace WenXian.Sim;

// A street is derived from the site, like the collision grid. Station
// coordinates are real walk nodes, in order from left to right on screen.
internal sealed record BankStreet(int Site,int Deck,int Shore,int[] Doors,int[] Stops,int Depth) {
    internal const int HalfWidth=15,BranchHalf=14,Turn=32;
    internal int Offset=>32*Depth+Turn/2;
    internal int Bend(Region m,int stop)=>stop+Depth*(m.Width+1);
    internal int Lane(Region m,int stop,bool right)=>m.Adjacent(Bend(m,stop),right?1:3);

    internal static BankStreet? Survey(World world,Region m,int map,Sect s,int deck,HashSet<int> frontage){
        int shore=m.BridgeLanding(deck);
        if(shore<0||!s.Trail.Contains(shore)||m.Point(shore).Y<=m.Point(deck).Y)return null;
        var (sx,sy)=m.Point(shore);
        var (ox,oy)=m.Point(m.Center(s.Site));
        var row=s.Buildings.Where(b=>b.Kind!=Hall.Main&&Math.Abs(oy+b.Anchor.y-sy)<=6&&
            m.Point(b.Cell(m,s.Site)).Y==sy&&Math.Abs(ox+b.Anchor.x-sx)<=384).OrderBy(b=>b.Anchor.x).ToArray();
        if(row.Length<2||ox+row[0].Anchor.x>=sx||ox+row[^1].Anchor.x<=sx)return null;
        var doors=row.Select(b=>b.Cell(m,s.Site)).ToArray();
        var stops=doors.Append(shore).OrderBy(k=>m.Point(k).X).ToArray();
        // Account for the rotated corner, the entire width of the paving
        // and a strip of clear ground in front of the outer stone sill.
        double edge=row.Max(b=>CourtPlinth.Wide(s.Appearance,b).FrontY)+oy;
        int depth=Math.Max(1,(int)Math.Ceiling((edge+HalfWidth*.5+6-sy-Turn/2)/32));
        if(depth>2)return null;
        var street=new BankStreet(s.Site,deck,shore,doors,stops,depth);
        var checkedCells=new HashSet<int>();
        bool Free(int x,int y){
            int k=m.CellAt(x,y);
            if(!m.OpenGround(k))return false;
            if(!checkedCells.Add(k))return true;
            if(m.OccupiedPlots.Contains(k)&&!doors.Contains(k))return false;
            // Use an unclaimed public verge without extending the holding.
            if(!s.Land.Contains(k)&&(s.Claims.Contains(k)||world.Sects.Values.Any(other=>
               other!=s&&world.Area[other.Site]==map&&other.Land.Contains(k))))return false;
            return true;
        }
        int left=m.Point(stops[0]).X,right=m.Point(stops[^1]).X,roadY=sy+street.Offset;
        // Include the outermost lip and the flared shoulders of the turns.
        for(int x=left-HalfWidth;x<=right+HalfWidth;x+=2)
            for(int y=roadY-Turn/2;y<=roadY+(HalfWidth+1)/2;y+=2)
                if(!Free(x,y))return null;
        foreach(int stop in stops){
            int x=m.Point(stop).X,k=stop;
            for(int i=0;i<depth;i++){
                k=m.Step(k,5);
                if(!m.OpenGround(k))return null;
            }
            for(int y=sy;y<roadY;y+=4)
                if(!Free(x,y)||!Free(x-BranchHalf,y)||!Free(x+BranchHalf,y))return null;
        }
        int first=street.Lane(m,stops[0],true),last=street.Lane(m,stops[^1],false);
        if(!m.OpenGround(first)||!m.OpenGround(last))return null;
        for(int k=first;k!=last;){
            k=m.Step(k,7);
            if(!m.OpenGround(k))return null;
        }
        // An unrelated staggered wing or a worksite may occupy the strip
        // even when its address is outside the road.
        foreach(var b in s.Footprints){
            var pad=CourtPlinth.Wide(s.Appearance,b);
            if(!row.Contains(b)){
                for(int x=left;x<=right;x+=4)if(pad.Clearance(x-ox,roadY-oy)<HalfWidth+4)return null;
            }
            foreach(int stop in stops){
                if(b.Cell(m,s.Site)==stop)continue;
                int x=m.Point(stop).X;
                for(int y=sy;y<=roadY;y+=4)
                    if(pad.Clearance(x-ox,y-oy)<(stop==shore&&y<sy+20?9:BranchHalf))return null;
            }
        }
        // Occupying one of these plots could invalidate this street and
        // allow a later street with overlapping doors to be selected.
        frontage.UnionWith(checkedCells);
        return street;
    }

    // Replace only the local part of a valid route. Keep the crossing,
    // the door endpoints, and the normal fallback for a blocked street.
    internal int[] Guide(Region m,HouseGrid grid,int[] path){
        int first=0,last=path.Length-1;
        bool start=Doors.Contains(path[first]),end=Doors.Contains(path[last]);
        if(!start&&!end)return path;
        if(!start){
            first=Array.LastIndexOf(path,Shore);
            if(first<1||path[first-1]!=Deck)return path;
        }
        if(!end){
            last=Array.IndexOf(path,Shore);
            if(last<0||last+1>=path.Length||path[last+1]!=Deck)return path;
        }
        if(first>=last||path[first]==path[last])return path;
        int a=path[first],b=path[last],stride=m.Width+1;
        var cells=new List<int>{a};
        for(int i=1;i<=Depth;i++)cells.Add(a+i*stride);
        // Turn through a half-grid step. Even adjacent doors share the
        // same bend, rather than doubling back over a square junction.
        bool right=b<a;
        int entry=Lane(m,a,right),exit=Lane(m,b,!right);
        cells.Add(entry);
        int step=right?1-m.Width:m.Width-1;
        for(int k=entry;k!=exit;k+=step)cells.Add(k+step);
        cells.Add(Bend(m,b));
        for(int i=Depth-1;i>=0;i--)cells.Add(b+i*stride);
        if(!grid.OpenTrail(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(cells)))return path;
        return [..path.AsSpan(0,first),..cells,..path.AsSpan(last+1)];
    }
}
