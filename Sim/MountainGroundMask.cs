namespace WenXian.Sim;

public sealed partial class Region {
    // A single mass of rock can cover hundreds of cells on a large map.
    // Cut shallow, meandering passes across it before filling the gaps
    // between nearby opposing ridges. Never paint across water or a map edge.
    internal void CarveValleys(int rim=1){
        const byte peak=(byte)Ground.Peak,valley=(byte)Ground.Valley;
        var rng=new Random(Seed^0x712ca5);
        var passes=new Noise(rng,Width,Height,13);
        var bend=new Noise(rng,Width,Height,5);
        int w=Width;
        // Trace level curves through cell corners. A curve that leaves one
        // cell always enters its neighbour, including on the turn of a pass.
        float HeightAt(int x,int y)=>passes.At(x,y)+.18f*bend.At(x,y);
        using var cuts=new Scratch<byte>(Cells.Length,true);
        for(int y=rim;y<Height-rim;y++)for(int x=rim;x<w-rim;x++){
            int k=y*w+x;
            if(Cells[k]!=peak)continue;
            if((Cells[k-1]!=peak||Cells[k+1]!=peak)&&(Cells[k-w]!=peak||Cells[k+w]!=peak))continue;
            float a=HeightAt(x,y),b=HeightAt(x+1,y),c=HeightAt(x,y+1),d=HeightAt(x+1,y+1);
            if(Math.Min(Math.Min(a,b),Math.Min(c,d))<.045f&&Math.Max(Math.Max(a,b),Math.Max(c,d))>-.045f)
                cuts.Data[k]=valley;
        }
        for(int k=0;k<Cells.Length;k++)if(cuts.Data[k]==valley)Cells[k]=valley;
        ReadOnlySpan<(int X,int Y,int Span)> axes=[(1,0,16),(0,1,16),(1,1,10),(-1,1,10)];
        for(int start=0;start<Cells.Length;start++){
            if(Cells[start]!=peak)continue;
            int x=start%w,y=start/w;
            foreach(var (dx,dy,span) in axes){
                int stride=dx+dy*w;
                for(int step=1;step<=span;step++){
                    if((uint)(x+dx*step)>=w||y+dy*step>=Height)break;
                    int end=start+step*stride;
                    if(Cells[end]==(byte)Ground.Sea)break;
                    if(Cells[end]!=peak)continue;
                    for(int c=start+stride;c<end;c+=stride)Cells[c]=valley;
                    break;
                }
            }
        }
    }
}
