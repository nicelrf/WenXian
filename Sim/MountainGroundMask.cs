namespace WenXian.Sim;

public sealed partial class Region {
    // A single mass of rock can cover hundreds of cells on a large map.
    // Cut shallow, meandering passes across it before filling the gaps
    // between nearby opposing ridges. Never paint across water or a map edge.
    internal void CarveValleys(){
        const byte peak=(byte)Ground.Peak,valley=(byte)Ground.Valley;
        var rng=new Random(Seed^0x712ca5);
        var passes=new Noise(rng,Width,Height,13);
        var bend=new Noise(rng,Width,Height,5);
        int w=Width;
        using var cuts=new Scratch<byte>(Cells.Length,true);
        for(int y=1;y<Height-1;y++)for(int x=1;x<w-1;x++){
            int k=y*w+x;
            if(Cells[k]!=peak||Math.Abs(passes.At(x,y)+.18f*bend.At(x,y))>.115f)continue;
            if(Cells[k-1]==peak&&Cells[k+1]==peak||Cells[k-w]==peak&&Cells[k+w]==peak)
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
