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
        ChangedActivity();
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
        // Build only on the first search. Earlier movers are in the
        // unconditional dirty set even if the row was refreshed in between.
        bool indexed;
        void IndexColumns(World w){
            for(int i=0;i<count;i++){
                ref readonly var row=ref w.rows[i];
                if(row.Escorted){dirty[i>>6]|=1UL<<i;continue;}
                // NearbyPeer excludes travellers before any detection. A
                // change of journey during this batch marks the slot dirty.
                if(row.Moving)continue;
                int ax=Column(row.X);
                Add(row.Map,ax,i);
                if(row.Step is not {} step)continue;
                int from=Column(step.X),to=Column(step.NextX);
                if(from!=ax)Add(row.Map,from,i);
                if(to!=ax&&to!=from)Add(row.Map,to,i);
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
            indexed=false;
            watch.Active=dirty;
        }
        public void Track(Actor p,int i){p.PeerTracker=watch;p.PeerSlot=i;}
        public void End(World w)=>watch.Active=null;
        public ReadOnlySpan<ulong> Candidates(World w,Actor p,int map,double x,int limit){
            // A birth or death can change population slots. In that case
            // fall back to the original live traversal for the rest of the tick.
            if(count!=w.People.Count||seq!=w.Seq||p.Pierced.Count>count/8)return default;
            if(!indexed)IndexColumns(w);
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
