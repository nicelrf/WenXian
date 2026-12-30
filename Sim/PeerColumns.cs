using System.Numerics;

namespace WenXian.Sim;

public sealed partial class Actor {
    // The shared mask is active only during a batch. Closing the batch
    // disables all slots together, without another population traversal.
    internal sealed class PeerWatch { internal ulong[]? Active; }
    internal PeerWatch? PeerTracker;
    internal ulong[]? PeerChanges=>PeerTracker?.Active;
    internal int PeerSlot;
    void MovedColumn(){
        if(PeerChanges is {} dirty)dirty[PeerSlot>>6]|=1UL<<PeerSlot;
    }
}

public sealed partial class World {
    // A conservative index of projected X, shared only by the decisions of
    // one tick. An integral tick can use the anchor or either end of the
    // committed step. New steps are planned after this batch, never within it.
    sealed class PeerColumns {
        const int Width=1024,Half=128;
        // A direct table for common projected positions. Outliers go on the
        // unconditional live-check row, never outside the search.
        ulong[]?[] columns=[];
        readonly Actor.PeerWatch watch=new();
        int used;
        readonly List<ulong[]> pool=[];
        readonly List<int> contacts=[];
        ulong[] dirty=[],chosen=[];
        ulong[][] footsteps=[];
        ulong[] routeRows=[];
        int count,seq;
        static int Column(double x)=>(int)Math.Floor(x/Width);
        void Add(int map,int column,int index){
            if(column< -Half||column>=Half){dirty[index>>6]|=1UL<<index;return;}
            ref var bits=ref columns[map*(2*Half)+Half+column];
            if(bits==null){
                if(used==pool.Count)pool.Add(new ulong[dirty.Length]);
                bits=pool[used++];Array.Clear(bits);
            }
            bits[index>>6]|=1UL<<index;
        }
        // The same pre-decision pass supplies both the local groups and the
        // conservative peer index. A worker owns whole 256-person ranges and
        // therefore whole bitset words. It never calls Detect or consumes RNG.
        struct Sample {
            public int Site,Map,Anchor,From,To;
            public bool Walking;
        }
        Sample[] samples=[];
        World? reading;
        bool indexed;
        public int LocalSite(int slot)=>samples[slot].Site;
        void Capture(int block){
            var w=reading!;
            int end=Math.Min(count,(block+1)*256);
            for(int i=block*256;i<end;i++){
                var q=w.People[i];
                ref var s=ref samples[i];
                s.Site=q.Moving||q.Child||q.BusyField?-1:q.Site;
                if(q.PeerTracker!=watch||q.PeerSlot!=i){q.PeerTracker=watch;q.PeerSlot=i;}
                if(q.Guardian!=0){
                    dirty[i>>6]|=1UL<<i;
                    s.Map=-1;
                    continue;
                }
                s.Map=w.Area[q.Site];
                s.Anchor=Column(q.X);
                s.Walking=q.Step!=null;
                if(q.Step is {} step){
                    if(w.Maps.Length>1)footsteps[s.Map][i>>6]|=1UL<<i;
                    s.From=Column(step.X);s.To=Column(step.NextX);
                }
            }
        }
        void IndexColumns(){
            for(int i=0;i<count;i++){
                ref readonly var s=ref samples[i];
                if(s.Map<0)continue;
                Add(s.Map,s.Anchor,i);
                if(!s.Walking)continue;
                if(s.From!=s.Anchor)Add(s.Map,s.From,i);
                if(s.To!=s.Anchor&&s.To!=s.From)Add(s.Map,s.To,i);
            }
            indexed=true;
        }
        public void Begin(World w){
            count=w.People.Count;seq=w.Seq;
            int words=(count+63)>>6;
            used=0;
            if(columns.Length<w.Maps.Length*2*Half)columns=new ulong[w.Maps.Length*2*Half][];
            else Array.Clear(columns);
            if(dirty.Length<words){
                pool.Clear();dirty=new ulong[words];chosen=new ulong[words];
            }else Array.Clear(dirty);
            // Store candidate slots, never traffic costs. Starting or abandoning
            // a journey can change the cost between two decisions in this batch.
            bool byMap=w.Maps.Length>1;
            if(byMap){
                if(footsteps.Length!=w.Maps.Length||routeRows.Length<words){
                    footsteps=new ulong[w.Maps.Length][];
                    routeRows=new ulong[words];
                    for(int m=0;m<footsteps.Length;m++)footsteps[m]=new ulong[words];
                }else foreach(var bits in footsteps)Array.Clear(bits);
            }
            indexed=false;
            if(samples.Length<count)Array.Resize(ref samples,words*64);
            reading=w;
            int blocks=(count+255)/256;
            try{
                if(count>=4096&&Environment.ProcessorCount>=4)
                    Parallel.For(0,blocks,fieldWorkers,Capture);
                else for(int i=0;i<blocks;i++)Capture(i);
                watch.Active=dirty;
            }finally{reading=null;}
        }
        public ReadOnlySpan<ulong> Footsteps(World w,int map){
            if(count!=w.People.Count||seq!=w.Seq||w.Maps.Length<=1||footsteps.Length!=w.Maps.Length)return default;
            var bits=footsteps[map];
            for(int i=0;i<bits.Length;i++)routeRows[i]=bits[i]|dirty[i];
            return routeRows;
        }
        public void End(World w)=>watch.Active=null;
        public ReadOnlySpan<ulong> Candidates(World w,Actor p,int map,double x,int limit){
            // A birth or death can change population slots. In that case
            // fall back to the original live traversal for the rest of the tick.
            if(count!=w.People.Count||seq!=w.Seq||p.Pierced.Count>count/8)return default;
            if(!indexed)IndexColumns();
            dirty.CopyTo(chosen,0);
            int last=Math.Min(Half-1,Column(x+limit));
            for(int b=Math.Max(-Half,Column(x-limit));b<=last;b++){
                if(columns[map*(2*Half)+Half+b] is not {} bits)continue;
                for(int i=0;i<bits.Length;i++)chosen[i]|=bits[i];
            }
            // Known contacts on other maps still need their ordinary exit checks.
            if(p.Pierced.Count>0){
                p.Pierced.CopyKeys(contacts);
                foreach(int id in contacts)if(w.Get(id) is {} q)
                    chosen[q.PeerSlot>>6]|=1UL<<q.PeerSlot;
            }
            return chosen;
        }
    }
    readonly PeerColumns peerColumns=new();
    bool batchPeers;
    // Iterate set bits in population order. Empty span means unindexed.
    ref struct PeerRows(List<Actor> people,ReadOnlySpan<ulong> candidates){
        readonly ReadOnlySpan<ulong> rows=candidates;
        int word=-1,index=-1;
        ulong bits;
        public PeerRows GetEnumerator()=>this;
        public Actor Current=>people[index];
        public bool MoveNext(){
            if(rows.IsEmpty)return ++index<people.Count;
            while(bits==0){
                if(++word==rows.Length)return false;
                bits=rows[word];
            }
            index=(word<<6)+BitOperations.TrailingZeroCount(bits);
            bits&=bits-1;return true;
        }
    }
}
