namespace WenXian.Sim;

// A paused edit owns its cells. No route searches, world records or simulation
// random numbers until the player commits the complete draft via Reshape.
public sealed partial class TerrainBrush
{
    readonly Region source;
    public Region Draft {get;}
    public int Changed {get;private set;}
    public bool Drawing {get;private set;}
    int last=-1;
    readonly int[] leftEdge,rightEdge;

    public TerrainBrush(World world,int map){
        source=world.Maps[map];
        Draft=source.Copy();Draft.OccupiedPlots=[..source.OccupiedPlots];
        // Preview buildings on the paused draft using the same immutable addresses.
        if(source.Wild)foreach(var s in world.Sects.Values)if(world.Area[s.Site]==map)
            Draft.Coordinates[s.Site]=source.Center(s.Site);
        leftEdge=new int[Draft.Height];rightEdge=new int[Draft.Height];
        columns=(Draft.Width+Side-1)/Side;
        touched=new bool[columns*((Draft.Height+Side-1)/Side)];
        foreach(var v in world.Mines.Values)if(world.Area[v.Site]==map){mouths.Add(world.Cell(v.Site));if(v.Mouth>=0)mouths.Add(world.Cell(v.Mouth));}
    }
    public List<Deposit> Additions=[];
    readonly HashSet<int> mouths=[];
    // The stationary placement cursor often asks for the same survey every frame.
    (int Peak,int Grade,int Size)? lastSurvey;
    Deposit? preview;
    public Deposit? Prospect(int peak,int grade,int size){
        if(lastSurvey==(peak,grade,size))return preview;
        lastSurvey=(peak,grade,size);
        return preview=Draft.Wild&&!source.OccupiedPlots.Contains(peak)&&!Additions.Any(d=>d.Peak==peak)
            ?Draft.SurveyMine(peak,grade,size,mouths.Concat(Additions.Select(d=>d.Entrance))):null;
    }
    public bool PlaceOre(int peak,int grade,int size){
        if(Drawing||Prospect(peak,grade,size) is not {} d)return false;
        Drawing=true;last=peak;lastSurvey=null;
        Remember(peak%Draft.Width,peak/Draft.Width);
        if(Draft.OpenGround(peak))Draft.Habitable--;
        if(Draft.Cells[peak]==source.Cells[peak])Changed++;
        Draft.Cells[peak]=3;Additions.Add(d);return true;
    }
    public void BreakLine()=>last=-1;

    // A null tool restores the original terrain, including mixed coastlines.
    public bool Stroke(int cell,int radius,Ground? tool){
        Drawing=true;
        if((uint)cell>=Draft.Cells.Length){BreakLine();return false;}
        if(last==cell)return false;
        // One segment is monotone and visits edge-adjacent centers. On any
        // row its disk spans touch or overlap, even for a one-cell tip.
        int w=Draft.Width,y0=(last<0?cell:last)/w,y1=cell/w;
        int top=Math.Max(0,Math.Min(y0,y1)-radius),bottom=Math.Min(Draft.Height-1,Math.Max(y0,y1)+radius);
        Array.Fill(leftEdge,int.MaxValue,top,bottom-top+1);
        Array.Fill(rightEdge,-1,top,bottom-top+1);
        foreach(int center in Line(w,last,cell))
        foreach(var (l,r) in Rows(Draft,center,radius)){
            int y=l/w;
            leftEdge[y]=Math.Min(leftEdge[y],l);
            rightEdge[y]=Math.Max(rightEdge[y],r);
        }
        last=cell;
        bool dirty=false;
        for(int y=top;y<=bottom;y++){
            int savedUntil=-1;
            for(int k=leftEdge[y];k<=rightEdge[y];k++){
                byte original=source.Cells[k],before=Draft.Cells[k],after=tool.HasValue?(byte)tool.Value:original;
                if(before==after)continue;
                if(k>savedUntil){
                    int x=k-y*w;
                    Remember(x,y);
                    savedUntil=k+Side-1-x%Side;
                }
                // Only a peak can carry a newly placed mine. Avoid allocating
                // predicates for every cell of a large brush.
                bool removed=false;
                if(before==(byte)Ground.Peak){
                    for(int i=0;i<Additions.Count;i++)if(Additions[i].Peak==k){
                        Additions.RemoveAt(i);removed=true;break;
                    }
                }
                if(before==original&&!removed)Changed++;
                if(after==original)Changed--;
                Draft.Habitable+=(Region.IsOpen(after)?1:0)-(Region.IsOpen(before)?1:0);
                Draft.Cells[k]=after;
                dirty=true;
            }
        }
        if(dirty)lastSurvey=null;
        return dirty;
    }

    // Inclusive spans shared with the cursor, clipped before flattening so
    // a stamp at the right edge cannot wrap around to the next row.
    public static Disk Rows(Region m,int center,int radius)=>new(m,center,radius);
    public struct Disk : IEnumerable<(int left,int right)> {
        readonly int width,x,y,bottom,limit;
        int row;
        internal Disk(Region m,int center,int radius){
            width=m.Width;x=center%width;y=center/width;
            row=Math.Max(0,y-radius)-1;bottom=Math.Min(m.Height-1,y+radius);
            limit=radius>1?radius*(radius+1):radius*radius;
        }
        public readonly Disk GetEnumerator()=>this;
        public bool MoveNext()=>++row<=bottom;
        public readonly (int left,int right) Current {
            get{
                int half=(int)Math.Sqrt(limit-(row-y)*(row-y)),start=row*width;
                return (start+Math.Max(0,x-half),start+Math.Min(width-1,x+half));
            }
        }
        // Query expressions can still enumerate rows through the interface.
        IEnumerator<(int left,int right)> IEnumerable<(int left,int right)>.GetEnumerator(){
            foreach(var span in this)yield return span;
        }
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>
            ((IEnumerable<(int,int)>)this).GetEnumerator();
    }
    // Traverse crossed grid edges in order. At an exact corner include a
    // bridging cell so a one-tile causeway has no impassable diagonal gaps.
    public static Segment Line(int width,int from,int to)=>new(width,from,to);
    public struct Segment {
        readonly int sx,sy,nx,ny;
        int x,y,k;
        bool first;
        internal Segment(int width,int from,int to){
            first=from<0;k=first?to:from;
            int dx=to%width-k%width,dy=to/width-k/width;
            sx=Math.Sign(dx);sy=Math.Sign(dy)*width;nx=Math.Abs(dx);ny=Math.Abs(dy);
        }
        public readonly int Current=>k;
        public readonly Segment GetEnumerator()=>this;
        public bool MoveNext(){
            if(first){first=false;return true;}
            if(x>=nx&&y>=ny)return false;
            int diff=(2*x+1)*ny-(2*y+1)*nx;
            if(diff<0||diff==0&&sx>0){k+=sx;x++;}
            else {k+=sy;y++;}
            return true;
        }
    }
}
