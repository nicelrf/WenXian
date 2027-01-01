using System.Collections;
using System.Numerics;

namespace WenXian.Sim;

// Map-local cell ids. Keep the ascending iteration order (including the
// JSON array), but store consecutive holdings as bits instead of tree nodes.
public sealed class Parcels : ICollection<int> {
    const int Limit=Region.MaxSize*Region.MaxSize;
    ulong[] words=[];
    int offset;
    public int Count {get;private set;}
    public long Revision {
        get;
        private set{
            field=value;
            if(coverage!=null){coverage.Courts=-1;coverage=null;}
        }
    }
    // Only registered land titles participate, never claims. Combine sparse
    // non-empty words instead of allocating a 5000 x 5000 owner table.
    // The first edit invalidates the union, even on a transfer of equal size.
    Coverage? coverage;
    internal sealed class Coverage {
        readonly Dictionary<(int Map,int Word),ulong> words=[];
        internal int Courts=-1;
        internal void Clear()=>words.Clear();
        internal void Add(int map,Parcels titles){
            if(titles.coverage is {} old&&old!=this)old.Courts=-1;
            titles.coverage=this;
            for(int i=0;i<titles.words.Length;i++){
                ulong mask=titles.words[i];
                if(mask==0)continue;
                var key=(map,titles.offset+i);
                words[key]=words.GetValueOrDefault(key)|mask;
            }
        }
        internal bool Contains(int map,int cell)=>(words.GetValueOrDefault((map,cell>>6))&(1UL<<cell))!=0;
    }
    public bool IsReadOnly=>false;
    public int Min {
        get {
            if(Count!=0)for(int i=0;i<words.Length;i++)if(words[i]!=0)
                return (offset+i)*64+BitOperations.TrailingZeroCount(words[i]);
            return 0;
        }
    }
    public int Max {
        get {
            if(Count!=0)for(int i=words.Length-1;i>=0;i--)if(words[i]!=0)
                return (offset+i)*64+63-BitOperations.LeadingZeroCount(words[i]);
            return 0;
        }
    }
    internal ulong Word(int w)=>(uint)(w-offset)<words.Length?words[w-offset]:0;
    internal ulong At(int first){
        int w=first>>6,n=first&63;
        return n==0?Word(w):(Word(w)>>n)|(Word(w+1)<<(64-n));
    }
    public bool Contains(int cell)=>(Word(cell>>6)&(1UL<<cell))!=0;
    internal bool TouchesSquare(Region m,int center,int radius){
        int cx=center%m.Width,cy=center/m.Width;
        for(int y=Math.Max(0,cy-radius);y<=Math.Min(m.Height-1,cy+radius);y++){
            int first=y*m.Width+Math.Max(0,cx-radius),last=y*m.Width+Math.Min(m.Width-1,cx+radius);
            for(int i=first;i<=last;i+=64)
                if((At(i)&(ulong.MaxValue>>(63-Math.Min(63,last-i))))!=0)return true;
        }
        return false;
    }
    internal void ClipSquare(Region m,int center,int radius,bool keepInside){
        int x=center%m.Width,y=center/m.Width;
        foreach(int k in this)
            if((Math.Abs(k%m.Width-x)<=radius&&Math.Abs(k/m.Width-y)<=radius)!=keepInside)Remove(k);
    }
    // Clip horizontal neighbours at row ends, even for widths not divisible
    // by 64. Only boundary cells leave this loop.
    internal void Boundary(Region m,Action<int,int> emit){
        if(Count==0)return;
        int width=m.Width,last=Max;
        for(int row=Min/width*width;row<=last;row+=width){
            for(int x=0;x<width;x+=64){
                int c=row+x;
                ulong cells=At(c);
                if(cells==0)continue;
                int size=Math.Min(64,width-x);
                cells&=ulong.MaxValue>>(64-size);
                ulong left=cells&~(At(c-1)&(x==0?~1UL:ulong.MaxValue));
                ulong right=cells&~(At(c+1)&(x+size==width?~(1UL<<(size-1)):ulong.MaxValue));
                ulong up=cells&~At(c-width),down=cells&~At(c+width);
                for(ulong edges=left|right|up|down;edges!=0;edges&=edges-1){
                    int bit=BitOperations.TrailingZeroCount(edges);
                    ulong mask=1UL<<bit;
                    emit(c+bit,((left&mask)!=0?1:0)|((right&mask)!=0?2:0)|
                        ((up&mask)!=0?4:0)|((down&mask)!=0?8:0));
                }
            }
        }
    }
    internal int FarthestSquared(Region m,int center){
        // In each row the farthest plot must be an endpoint.
        int best=0,top=Max;
        for(int row=Min/m.Width*m.Width;row<=top;row+=m.Width){
            int last=row+m.Width-1;
            for(int first=row;first<=last;first+=64){
                ulong bits=At(first);
                if(last-first<63)bits&=ulong.MaxValue>>(63-(last-first));
                if(bits==0)continue;
                best=Math.Max(best,m.DistanceSquared(first+BitOperations.TrailingZeroCount(bits),center));
                best=Math.Max(best,m.DistanceSquared(first+63-BitOperations.LeadingZeroCount(bits),center));
            }
        }
        return best;
    }
    void Grow(int w){
        // The initial grant is small even on a 5000 x 5000 map. Do not
        // allocate every row north of the sect just to hold its first cell.
        if((uint)w>=(Limit+63)/64)throw new InvalidDataException("宗地坐标越界");
        int first=words.Length==0?w:Math.Min(offset,w);
        int end=words.Length==0?w+1:Math.Max(offset+words.Length,w+1);
        int size=Math.Max(end-first,Math.Max(16,2*words.Length));
        first=Math.Max(0,first-(size-(end-first))/2);
        var next=new ulong[size];
        if(words.Length>0)words.CopyTo(next,offset-first);
        offset=first;words=next;
    }
    internal void Include(int w,ulong mask){
        if(mask==0)return;
        if((uint)(w-offset)>=words.Length)Grow(w);
        ref ulong item=ref words[w-offset];
        mask&=~item;
        if(mask==0)return;
        Count+=BitOperations.PopCount(mask);item|=mask;Revision++;
    }
    internal void Exclude(int w,ulong mask){
        mask&=Word(w);
        if(mask==0)return;
        Count-=BitOperations.PopCount(mask);words[w-offset]^=mask;Revision++;
    }
    public bool Add(int cell){
        if((uint)cell>=Limit)throw new InvalidDataException("宗地坐标越界");
        int n=Count;Include(cell>>6,1UL<<cell);return n!=Count;
    }
    void ICollection<int>.Add(int cell)=>Add(cell);
    public bool Remove(int cell){
        int n=Count;Exclude(cell>>6,1UL<<cell);return n!=Count;
    }
    public void Clear(){
        if(Count==0)return;
        Array.Clear(words);Count=0;Revision++;
    }
    public void UnionWith(IEnumerable<int> cells){
        if(cells is Parcels other){
            for(int i=0;i<other.words.Length;i++)Include(i+other.offset,other.words[i]);
        }else foreach(int cell in cells)Add(cell);
    }
    public void ExceptWith(IEnumerable<int> cells){
        if(cells is Parcels other){
            int end=Math.Min(offset+words.Length,other.offset+other.words.Length);
            for(int w=Math.Max(offset,other.offset);w<end;w++)Exclude(w,other.Word(w));
        }else foreach(int cell in cells)Remove(cell);
    }
    public bool Overlaps(Parcels other){
        if(Count==0||other.Count==0)return false;
        int end=Math.Min(offset+words.Length,other.offset+other.words.Length);
        for(int w=Math.Max(offset,other.offset);w<end;w++)
            if((words[w-offset]&other.Word(w))!=0)return true;
        return false;
    }
    // A separate set keeps the disputed cells stable while a transaction
    // consumes the claims and moves title to another owner.
    internal Parcels Intersection(Parcels other){
        var result=new Parcels();
        if(Count==0||other.Count==0)return result;
        int end=Math.Min(offset+words.Length,other.offset+other.words.Length);
        for(int w=Math.Max(offset,other.offset);w<end;w++)
            result.Include(w,words[w-offset]&other.Word(w));
        return result;
    }
    public void CopyTo(int[] array,int index){
        foreach(int cell in this)array[index++]=cell;
    }
    public IEnumerator<int> GetEnumerator(){
        if(Count==0)yield break;
        for(int i=0;i<words.Length;i++){
            for(ulong bits=words[i];bits!=0;bits&=bits-1)
                yield return (i+offset)*64+BitOperations.TrailingZeroCount(bits);
        }
    }
    IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
}
