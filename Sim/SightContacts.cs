using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WenXian.Sim;

// A failed search is still a remembered encounter. Use separate presence and
// result bits, so leaving the radius is the only thing that clears either.
// Dense neighbourhoods share one bounded ID window. Old IDs and sparse worlds
// keep a short sorted list instead of allocating by lifetime population.
[JsonConverter(typeof(SightContacts.Codec))]
public sealed class SightContacts {
    struct Word { public ulong Present,Success; }
    Word[] window=[];
    int first;
    SortedList<int,bool>? sparse;
    public int Count {get;private set;}
    internal void Prepare(int low,int high){
        if(window.Length!=0||high<low||high-low>16383)return;
        first=low&~63;
        window=new Word[((high-first)>>6)+1];
        if(sparse==null)return;
        for(int i=sparse.Count-1;i>=0;i--){
            int id=sparse.GetKeyAtIndex(i);
            if((uint)((id-first)>>6)>=window.Length)continue;
            bool success=sparse.GetValueAtIndex(i);
            sparse.RemoveAt(i);Count--;this[id]=success;
        }
        if(sparse.Count==0)sparse=null;
    }
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public bool ContainsKey(int id){
        int i=(id-first)>>6;
        return (uint)i<window.Length?(window[i].Present&(1UL<<id))!=0:sparse?.ContainsKey(id)==true;
    }
    public bool GetValueOrDefault(int id)=>TryGetValue(id,out bool ok)&&ok;
    public bool TryGetValue(int id,out bool ok){
        int i=(id-first)>>6;
        if((uint)i>=window.Length){ok=false;return sparse?.TryGetValue(id,out ok)==true;}
        ref var w=ref window[i];ulong bit=1UL<<id;
        ok=(w.Success&bit)!=0;
        return (w.Present&bit)!=0;
    }
    public bool this[int id] {
        get=>TryGetValue(id,out bool ok)?ok:throw new KeyNotFoundException();
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        set {
            int i=(id-first)>>6;
            if((uint)i>=window.Length){
                sparse??=new();
                int n=sparse.Count;sparse[id]=value;Count+=sparse.Count-n;return;
            }
            ref var w=ref window[i];ulong bit=1UL<<id;
            if((w.Present&bit)==0)Count++;
            w.Present|=bit;
            w.Success=(w.Success&~bit)|(value?bit:0);
        }
    }
    internal void Add(int id)=>this[id]=true;
    // The caller has already ruled out a previous encounter on the forward
    // side. Inverse rows store presence only and never drive an RNG roll.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    internal void InsertNew(int id,bool success){
        int i=(id-first)>>6;
        if((uint)i>=window.Length){this[id]=success;return;}
        ref var w=ref window[i];
        w.Present|=1UL<<id;
        if(success)w.Success|=1UL<<id;
        Count++;
    }
    internal void AddObservers(int start,ulong mask){
        int word=(start-first)>>6;
        if((uint)word<window.Length){
            ref var w=ref window[word];
            Count+=BitOperations.PopCount(mask&~w.Present);
            w.Present|=mask;
        }else for(;mask!=0;mask&=mask-1)Add(start+BitOperations.TrailingZeroCount(mask));
    }
    internal bool Includes(SightContacts other,int self){
        int offset=(other.first-first)>>6;
        if(other.sparse!=null||offset<0||offset+other.window.Length>window.Length)return false;
        int word=(self-other.first)>>6;
        for(int k=0;k<other.window.Length;k++){
            ulong missing=other.window[k].Present&~window[k+offset].Present;
            if(missing!=0&&(k!=word||missing!=(1UL<<self)))return false;
        }
        return true;
    }
    public bool Remove(int id){
        int i=(id-first)>>6;
        if((uint)i>=window.Length){
            if(sparse?.Remove(id)!=true)return false;
        }else{
            ref var w=ref window[i];ulong bit=1UL<<id;
            if((w.Present&bit)==0)return false;
            w.Present&=~bit;w.Success&=~bit;
        }
        Count--;return true;
    }
    public void Clear(){sparse=null;window=[];Count=0;}
    internal readonly record struct Location(int MapTag,int X,int Y,int Radius2);
    // Produce only contacts whose other endpoint lies outside the exact circle.
    // Dense rows use a bounded, per-pass snapshot of the same cell positions.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    internal void CopyExits(List<int> ids,Location[] cells,int low,int mapTag,int x,int y,int range2,int self){
        ids.Clear();
        int k=0;
        if(sparse!=null)while(k<sparse.Count&&sparse.GetKeyAtIndex(k)<first)ids.Add(sparse.GetKeyAtIndex(k++));
        for(int i=0;i<window.Length;i++){
            int start=first+(i<<6);
            for(ulong bits=window[i].Present;bits!=0;bits&=bits-1){
                int id=start+BitOperations.TrailingZeroCount(bits);
                if(id!=self&&(uint)(id-low)<cells.Length){
                    ref readonly var pos=ref cells[id-low];
                    int dx=x-pos.X,dy=y-pos.Y;
                    if(pos.MapTag==mapTag&&dx*dx+dy*dy<=(range2==0?pos.Radius2:range2))continue;
                }
                ids.Add(id);
            }
        }
        // Uncached IDs and sparse keys still receive the original scalar check.
        if(sparse!=null)while(k<sparse.Count)ids.Add(sparse.GetKeyAtIndex(k++));
    }
    // Snapshot before erasing either end of these contacts.
    internal void CopyKeys(List<int> ids){
        ids.Clear();
        int k=0;
        if(sparse!=null)while(k<sparse.Count&&sparse.GetKeyAtIndex(k)<first)ids.Add(sparse.GetKeyAtIndex(k++));
        if(ids.Count<Count)for(int i=0;i<window.Length;i++){
            for(ulong bits=window[i].Present;bits!=0;bits&=bits-1)
                ids.Add(first+(i<<6)+BitOperations.TrailingZeroCount(bits));
        }
        if(sparse!=null)while(k<sparse.Count)ids.Add(sparse.GetKeyAtIndex(k++));
    }
    public IEnumerable<int> Keys {get{var ids=new List<int>(Count);CopyKeys(ids);return ids;}}
    // Keep the same ordered JSON object as the old sorted list. Rebuild
    // acceleration data only when needed, never persist it in world state.
    public sealed class Codec : JsonConverter<SightContacts> {
        public override SightContacts Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options){
            var map=JsonSerializer.Deserialize<SortedList<int,bool>>(ref reader,options)??throw new JsonException();
            var set=new SightContacts{sparse=map,Count=map.Count};
            if(map.Count>=32)set.Prepare(map.GetKeyAtIndex(0),map.GetKeyAtIndex(map.Count-1));
            return set;
        }
        public override void Write(Utf8JsonWriter writer,SightContacts value,JsonSerializerOptions options){
            writer.WriteStartObject();
            foreach(int id in value.Keys)writer.WriteBoolean(id.ToString(System.Globalization.CultureInfo.InvariantCulture),value[id]);
            writer.WriteEndObject();
        }
    }
}
