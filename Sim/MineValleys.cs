namespace WenXian.Sim;

public sealed partial class Region {
    // A patch of open ground enclosed by rock is not the outside of a range.
    // Flood only 2x2 grass/wood squares linked by a full edge, starting at
    // shores and map boundaries. Keep the result fixed while painting valleys.
    internal sealed class Foothills {
        readonly int width,height;
        readonly byte[] squares;
        internal Foothills(Region m){
            width=m.Width;height=m.Height;
            var tiles=m.Cells;
            squares=new byte[tiles.Length];
            static bool Plain(byte t)=>t is (byte)Ground.Grass or (byte)Ground.Wood;
            var queue=new Queue<int>();
            for(int y=0;y<height-1;y++)for(int x=0;x<width-1;x++){
                int k=y*width+x;
                if(!Plain(tiles[k])||!Plain(tiles[k+1])||!Plain(tiles[k+width])||!Plain(tiles[k+width+1]))continue;
                squares[k]=1;
                if(x==0||y==0||x==width-2||y==height-2||
                   tiles[k-1]==0||tiles[k+width-1]==0||tiles[k+2]==0||tiles[k+width+2]==0||
                   tiles[k-width]==0||tiles[k-width+1]==0||tiles[k+2*width]==0||tiles[k+2*width+1]==0){
                    squares[k]=2;queue.Enqueue(k);
                }
            }
            void Visit(int k){
                if((uint)k>=squares.Length||squares[k]!=1)return;
                squares[k]=2;queue.Enqueue(k);
            }
            // Last column and row never hold a square, so rows cannot wrap.
            while(queue.TryDequeue(out int k)){
                Visit(k-1);Visit(k+1);Visit(k-width);Visit(k+width);
            }
        }
        internal bool Outside(int topLeft)=>squares[topLeft]==2;
        internal bool Edge(int peak){
            const int reach=6;
            int x=peak%width,y=peak/width;
            int left=Math.Max(0,x-reach-1),right=Math.Min(width-2,x+reach);
            for(int j=Math.Max(0,y-reach-1);j<=Math.Min(height-2,y+reach);j++)
                if(squares.AsSpan(j*width+left,right-left+1).Contains((byte)2))return true;
            return false;
        }
    }

    // Move a 2x2 square one edge at a time. Even at a bend consecutive
    // squares share a full pair of cells. A corner contact cannot join them.
    bool TraceMineValley(int peak,int door,bool paint,Foothills? foothills=null){
        const int minRun=4;
        int reach=foothills==null?16:40,side=2*reach+2;
        int x0=door%Width,y0=door/Width;
        bool Clear(int c)=>c!=peak&&IsOpen(Cells[c])&&!OccupiedPlots.Contains(c)&&!Steps.Contains(c);
        bool Square(int c)=>Clear(c)&&Clear(c+1)&&Clear(c+Width)&&Clear(c+Width+1);
        bool Clearing(int x,int y){
            if(x<1||y<1||x+2>=Width||y+2>=Height)return false;
            if(x<x0+minRun&&x+1>x0-minRun&&y<y0+minRun&&y+1>y0-minRun)return false;
            // Either pair may be the exit. Each of its two feet must have
            // all eight neighbours clear, including the outer shoulders.
            int c=y*Width+x;
            bool top=Clear(c-Width)&&Clear(c-Width+1),bottom=Clear(c+2*Width)&&Clear(c+2*Width+1);
            bool left=Clear(c-1)&&Clear(c+Width-1),right=Clear(c+2)&&Clear(c+Width+2);
            return left&&right&&(top&&Clear(c-Width-1)&&Clear(c-Width+2)||
                              bottom&&Clear(c+2*Width-1)&&Clear(c+2*Width+2))||
                   top&&bottom&&(left&&Clear(c-Width-1)&&Clear(c+2*Width-1)||
                                right&&Clear(c-Width+2)&&Clear(c+2*Width+2));
        }

        // Only inspect the immediate hillside, regardless of the map size.
        // Queue entries store the top left cell and their predecessor index.
        Span<(int Cell,int Parent)> queue=stackalloc (int,int)[side*side];
        Span<byte> seen=stackalloc byte[side*side];
        seen.Clear();
        ReadOnlySpan<(int X,int Y)> starts=[(0,0),(-1,0),(0,-1),(-1,-1)];
        ReadOnlySpan<(int X,int Y)> steps=[(-1,0),(1,0),(0,-1),(0,1)];
        int count=0;
        for(int head=-1;head<count;head++){
            int cell=head<0?door:queue[head].Cell;
            int x=cell%Width,y=cell/Width;
            // Both lanes must reach an open landing at least four cells
            // from the mouth. Never fill a shore or flatten another peak.
            if(head>=0&&(foothills==null||foothills.Outside(cell))&&Clearing(x,y)){
                if(paint)for(int j=head;j>=0;j=queue[j].Parent){
                    int k=queue[j].Cell;
                    Cells[k]=Cells[k+1]=Cells[k+Width]=Cells[k+Width+1]=(byte)Ground.Valley;
                }
                return true;
            }
            // Start from the squares containing the door, then walk along edges.
            foreach(var (dx,dy) in head<0?starts:steps){
                int a=x+dx,b=y+dy;
                if((uint)a>=Width-1||(uint)b>=Height-1)continue;
                // A diagonal opening needs a second tile against the mountain.
                if(head<0&&(peak%Width<a||peak%Width>a+1)&&(peak/Width<b||peak/Width>b+1))continue;
                int u=a-x0+reach+1,v=b-y0+reach+1;
                if((uint)u>=side||(uint)v>=side||seen[u+v*side]!=0)continue;
                seen[u+v*side]=1;
                int next=b*Width+a;
                if(!Square(next))continue;
                queue[count++]=(next,head);
            }
        }
        return false;
    }
}
