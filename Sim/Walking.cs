using static WenXian.Sim.Work;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace WenXian.Sim;

internal readonly record struct LandWard(int X,int Y,int Radius,bool Inside){
    public bool Contains(int x,int y)=>Math.Abs(x-X)<=Radius&&Math.Abs(y-Y)<=Radius;
}
internal sealed class LandWards(int width,List<LandWard> wards){
    public bool Blocks(int cell){
        int y=cell/width,x=cell-y*width;
        foreach(var ward in wards)if((cell>=0&&ward.Contains(x,y))!=ward.Inside)return true;
        return false;
    }
    public bool SameBounds(LandWards other)=>CollectionsMarshal.AsSpan(wards).SequenceEqual(CollectionsMarshal.AsSpan(other.Bounds));
    List<LandWard> Bounds=>wards;
}

// One scratch area per simulation, reused between requests. No flood per actor,
// no dependence on the camera, and no search state in a save.
internal sealed class LandSearch
{
    // Rasterize a clear stretch in eight directions. Refuse a diagonal if
    // either side of its corner is blocked, just like a normal search.
    static bool Line(Region m,int from,int to,List<int> output){
        int x=from%m.Width,y=from/m.Width;
        int dx=to%m.Width-x,dy=to/m.Width-y,n=Math.Max(Math.Abs(dx),Math.Abs(dy));
        int c=from;
        for(int i=1;i<=n;i++){
            int u=x+(dx*i+Math.Sign(dx)*(n/2))/n,v=y+(dy*i+Math.Sign(dy)*(n/2))/n;
            int next=u+v*m.Width;
            if(!m.Land(next)||!m.Land(u+c/m.Width*m.Width)||!m.Land(v*m.Width+c%m.Width))return false;
            output.Add(next);c=next;
        }
        return true;
    }
    // Use the known pass as a guide on long legs. Pick different waypoints
    // for each variant. Only narrow or obstructed stretches need the pass.
    public static Trail Alternative(Region m,Trail road,int variant){
        int[] src=road.Cells;
        var cells=new List<int>(src.Length+32){src[0]};
        uint mix=unchecked((uint)(m.Seed+variant*317+road.A*211+road.B*223));
        for(int i=0;i<src.Length-1;){
            int last=Math.Min(i+18,src.Length-1),count=cells.Count;
            bool ok=false;
            for(int attempt=0;attempt<3&&!ok;attempt++){
                mix=unchecked(mix*1664525+1013904223);
                int middle=src[(i+last)/2],span=Math.Min(6,(last-i)/3);
                int x=middle%m.Width+(int)((mix>>8)%(2*span+1))-span;
                int y=middle/m.Width+(int)((mix>>20)%(2*span+1))-span;
                if((uint)x>=m.Width||(uint)y>=m.Height)continue;
                int pivot=y*m.Width+x;
                ok=Line(m,src[i],pivot,cells)&&Line(m,pivot,src[last],cells);
                if(!ok)cells.RemoveRange(count,cells.Count-count);
            }
            if(!ok)for(int j=i+1;j<=last;j++)cells.Add(src[j]);
            i=last;
        }
        return new Trail(road.A,road.B,Way.Field,cells.ToArray(),m.Width);
    }
    public static int[]? ClearWalk(Region m,int start,int end){
        var cells=new List<int>(16){start};
        return Line(m,start,end,cells)?cells.ToArray():null;
    }
    // Allocate scratch only along explored paths. Even the first short walk
    // would otherwise require two arrays of 25 million integers.
    // A generation identifies the current search. A short walk after a long
    // one never has to clear the previous walk's entire explored area.
    // A predecessor is exactly one of the eight adjacent cells. The two
    // byte fields fit in the old parent slot, keeping each page the same size.
    struct Node { public int Cost,Extra,Generation; public byte Back,Skip; }
    int generation;
    // Recycle pages between walks, even when consecutive paths cross
    // different corners of a large map. Only one frontier is live.
    const int PageSize=256;
    struct Page { public int Generation; public Node[] Data; }
    Page[] pages=[];
    readonly List<Node[]> pool=new();
    int rented;
    Node[] RentPage(ref Page page){
        if(rented==pool.Count)pool.Add(new Node[PageSize]);
        page.Generation=generation;
        return page.Data=pool[rented++];
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    ref Node At(int cell){
        ref var page=ref pages[(uint)cell/PageSize];
        var data=page.Generation==generation?page.Data:RentPage(ref page);
        return ref data[cell&(PageSize-1)];
    }
    // Scores are integral and neighbouring scores are usually very close.
    // Keep a FIFO per score to preserve insertion order, including stale
    // entries, which still count against a bounded search's budget.
    sealed class Frontier {
        const int Limit=131072;
        struct Entry { public int Cell,Cost,Next; }
        Entry[] entries=new Entry[256];
        int[] heads=new int[1024],tails=new int[1024];
        int first=int.MaxValue,last=-1,free,used,count;
        // Extreme detours and dense crowds can exceed any normal map score.
        readonly PriorityQueue<(int Cell,int Cost),long> overflow=new();
        uint order;
        public void Clear(){
            if(count!=0)Array.Clear(heads,first,last-first+1);
            first=int.MaxValue;last=-1;free=used=count=0;
            overflow.Clear();order=0;
        }
        // Keep rare table growth and out-of-range scores out of the
        // inner loop. An overflow entry keeps the original FIFO tie order.
        bool MakeRoom(int cell,int cost,int score){
            if(score>=Limit){
                overflow.Enqueue((cell,cost),((long)score<<32)|order++);
                return false;
            }
            int size=(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)score+1);
            Array.Resize(ref heads,size);Array.Resize(ref tails,size);
            return true;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Add(int cell,int cost,int score){
            if(score>=heads.Length&&!MakeRoom(cell,cost,score))return;
            int slot=free;
            if(slot!=0)free=entries[slot].Next;
            else if((slot=++used)==entries.Length)Array.Resize(ref entries,entries.Length*2);
            entries[slot]=new Entry{Cell=cell,Cost=cost};
            if(heads[score]==0)heads[score]=slot;
            else entries[tails[score]].Next=slot;
            tails[score]=slot;
            first=Math.Min(first,score);last=Math.Max(last,score);count++;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Pop(out (int Cell,int Cost) pending){
            if(count==0)return overflow.TryDequeue(out pending,out _);
            int slot;
            while((slot=heads[first])==0)first++;
            ref var e=ref entries[slot];
            pending=(e.Cell,e.Cost);
            heads[first]=e.Next;e.Next=free;free=slot;
            if(--count==0)first=int.MaxValue;
            return true;
        }
    }
    readonly Frontier queue=new();
    readonly List<int> cells=new();
    readonly Dictionary<(int Start,int End),LandWards> wardMisses=new();
    Region? missMap;
    HouseGrid? missHouses;
    int missTerrain,missRevision,missWalls;
    void PrepareWardMisses(Region m,HouseGrid? houses){
        int walls=houses?.Revision??0;
        if(m==missMap&&houses==missHouses&&walls==missWalls&&m.LandVersion==missTerrain&&m.Revision==missRevision)return;
        missWalls=walls;
        wardMisses.Clear();missMap=m;missHouses=houses;missTerrain=m.LandVersion;missRevision=m.Revision;
    }
    void RememberWardMiss((int Start,int End) trip,LandWards wards){
        if(wardMisses.Count>=1024)wardMisses.Clear();
        wardMisses[trip]=wards;
    }
    // Three adjacent tiles per row. Open ground is exactly Grass (1),
    // Wood (2) or Valley (4): a nonzero power of two below eight. Subtract
    // one per byte to test this in parallel. A zero incurs a borrow and
    // rejects the whole row. Ignore the fourth byte read by the word load.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static bool OpenPatch(byte[] cells,int c,int width,int x){
        if(width<4||(uint)(x-1)>=(uint)(width-3)||c<width||c>=cells.Length-width)return false;
        static uint Closed(byte[] tiles,int start){
            uint row=System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(tiles.AsSpan(start));
            uint previous=unchecked(row-0x010101u);
            return (row&previous&0xFFFFFFu)|((row|previous)&0xF8F8F8u);
        }
        return (Closed(cells,c-width-1)|Closed(cells,c-1)|Closed(cells,c+width-1))==0;
    }
    // Equivalent to eight Region.Step / Land checks. For a diagonal both
    // side tiles must be land; walls are checked on the actual edge only.
    static int GroundMask(Region m,int c,int width,int x){
        int open=0;
        if(x>0&&m.Land(c-1))open|=1;
        if(x<width-1&&m.Land(c+1))open|=2;
        if(m.Land(c-width))open|=4;
        if(m.Land(c+width))open|=8;
        if((open&5)==5&&m.Land(c-width-1))open|=16;
        if((open&10)==10&&m.Land(c+width+1))open|=32;
        if((open&9)==9&&m.Land(c+width-1))open|=64;
        if((open&6)==6&&m.Land(c-width+1))open|=128;
        return open;
    }
    // An enclosed target can be a few tiles away on a very large island.
    // Walk incoming edges backwards. Only an exhausted component proves
    // failure. A full scratch buffer always leaves the usual search intact.
    static bool AcrossWard(LandWards forbidden,int from,int to,int dir,int width)=>
        forbidden.Blocks(to)||dir>=4&&(forbidden.Blocks(from+to%width-from%width)||forbidden.Blocks(to+from%width-to%width));
    int[]? reverseQueue;
    readonly HashSet<int> reverseSeen=new();
    bool SealedEnd(Region m,HouseGrid? houses,int start,int end,LandWards? forbidden,bool deep){
        // Keep short trips on the stack. If the forward search is still
        // running after 16K pops, check a larger pocket with indexed visits.
        Span<int> seen=deep?(reverseQueue??=new int[4096]):stackalloc int[96];
        if(deep){reverseSeen.Clear();reverseSeen.Add(end);}
        seen[0]=end;int count=1;
        for(int i=0;i<count;i++){
            int cell=seen[i];
            for(int dir=0;dir<8;dir++){
                int from=m.Adjacent(cell,dir);
                if(!m.Land(from)||(deep?reverseSeen.Contains(from):seen[..count].Contains(from))||
                    m.Step(from,dir^1)!=cell||
                    ((houses?.BlockedMask(m,from)??0)&(1<<(dir^1)))!=0)continue;
                if(forbidden!=null&&(AcrossWard(forbidden,from,cell,dir^1,m.Width)||
                    from!=start&&forbidden.Blocks(from)))continue;
                if(from==start||count==seen.Length)return false;
                if(deep)reverseSeen.Add(from);
                seen[count++]=from;
            }
        }
        return true;
    }
    public int[]? Find(Region m,int start,int end,uint salt,int budget,HouseGrid? houses=null,FootCosts? occupied=null,
        LandWards? forbidden=null,bool reachOnly=false){
        // An adjusted doorstep or siege approach can lie across a ward even
        // when the requested destination passed the earlier check.
        if(start==end||!m.Land(start)||!m.Land(end)||forbidden?.Blocks(end)==true)return null;
        bool unlimited=budget==int.MaxValue;
        var trip=(start,end);
        if(forbidden!=null){
            if(!m.Connected(start,end))return null;
            if(unlimited){
                PrepareWardMisses(m,houses);
                // Traffic and walking style affect costs only. Reuse a proved
                // failure while the terrain, buildings and ward geometry agree.
                if(wardMisses.TryGetValue(trip,out var prior)&&forbidden.SameBounds(prior))return null;
            }
        }
        queue.Clear();
        int required=(m.Cells.Length+PageSize-1)/PageSize;
        if(pages.Length<required)Array.Resize(ref pages,required);
        rented=0;
        if(++generation==0){
            Array.Clear(pages);pool.Clear();generation=1;
        }
        int width=m.Width,ex=end%width,ey=end/width;
        ReadOnlySpan<int> offsets=[-1,1,-width,width,-width-1,width+1,width-1,1-width];
        ReadOnlySpan<sbyte> cols=[-1,1,0,0,-1,1,-1,1],rows=[0,0,-1,1,-1,1,1,-1];
        // At a child, skip the parent and (only on an open, unrestricted
        // patch) the neighbours the parent can reach directly. One edge
        // costs at most 14 before destination charges, two cost at least
        // 20. These edges cannot improve a cost or affect FIFO ties.
        ReadOnlySpan<byte> overlap=[0xae,0x5d,0x6b,0x97,0x2a,0x15,0x86,0x49];
        ReadOnlySpan<byte> reverse=[2,1,8,4,32,16,128,64];
        int turn=(int)(salt&7);
        At(start)=new Node{Cost=1,Generation=generation};
        queue.Add(start,1,0);
        int expansions=0;
        while(budget-->0&&queue.Pop(out var pending)){
            ++expansions;
            if((expansions==256||expansions==16_384&&unlimited)&&(houses!=null||forbidden!=null)&&
                SealedEnd(m,houses,start,end,forbidden,expansions>256)){
                if(unlimited&&forbidden!=null)RememberWardMiss(trip,forbidden);
                return null;
            }
            int c=pending.Cell;
            // Still charge the same search budget as the original queue.
            ref var current=ref At(c);
            if(current.Cost!=pending.Cost)continue;
            if(c==end){
                cells.Clear();
                while(c!=start){cells.Add(c);c+=offsets[At(c).Back];}
                cells.Add(start);cells.Reverse();
                return cells.ToArray();
            }
            int baseCost=pending.Cost;
            // The weighted estimate can keep reopening an entire valley for
            // tiny improvements. On unusually long unbounded searches finish
            // each cell once from here on. No exit, wall or corner check is
            // skipped, and distinct pending cells retain their full budget.
            bool closing=unlimited&&expansions>16_384;
            if(closing)current.Cost=-baseCost;
            int cy=c/width,cx=c-cy*width;
            bool plain=OpenPatch(m.Cells,c,width,cx);
            int walls=houses?.BlockedMask(m,c)??0;
            int open=(plain?255:GroundMask(m,c,width,cx))&~walls&~current.Skip;
            ReadOnlySpan<byte> skip=plain&&walls==0&&forbidden==null?overlap:reverse;
            // Rotate into the original salted order, including FIFO ties.
            // The open mask already excludes row wrapping and corner cuts.
            uint directions=(uint)((open|open<<8)>>turn)&255;
            bool deck=m.Cells[c]==0;
            while(directions!=0){
                int d=(System.Numerics.BitOperations.TrailingZeroCount(directions)+turn)&7;
                directions&=directions-1;
                int n=c+offsets[d];
                if(forbidden!=null&&AcrossWard(forbidden,c,n,d,width))continue;
                ref var node=ref At(n);
                // A mine's return check asks only whether a road exists.
                // Retain a legal witness for later revalidation. No actor
                // follows it: actual journeys use the weighted search below.
                if(reachOnly){
                    if(node.Generation==generation)continue;
                    node=new Node{Generation=generation,Cost=1,Back=(byte)(d^1),Skip=skip[d]};
                    int u=Math.Abs(cx+cols[d]-ex),v=Math.Abs(cy+rows[d]-ey);
                    queue.Add(n,1,Math.Max(u,v)*10+Math.Min(u,v)*4);
                    continue;
                }
                int next=baseCost+(d<4?10:14);
                bool seen=node.Generation==generation;
                if(seen){
                    if(closing)node.Skip|=reverse[d];
                    next+=node.Extra;
                    // A landing can only add cost. Avoid looking it up for
                    // a closed vertex or a path that is already no better.
                    if(next>=node.Cost)continue;
                }
                // Aim for the ramp in either direction. Keep side access
                // available when a wall or a crowd obstructs the approach.
                if(!plain&&deck!=(m.Cells[n]==0)){
                    int shore=m.BridgeLanding(deck?c:n);
                    if(shore>=0&&shore!=c&&shore!=n)next+=36;
                    if(seen&&next>=node.Cost)continue;
                }
                int x=cx+cols[d],y=cy+rows[d];
                if(!seen){
                    // Both the patch preference and traffic snapshot are
                    // fixed for this query, not across actors or ticks.
                    int extra=occupied?.GetValueOrDefault(n)??0;
                    if(salt!=0){
                        uint patch=unchecked((uint)(x/4+y/4*1024)*2654435761u+salt);
                        extra+=(int)((patch^(patch>>13))%5);
                    }
                    node.Generation=generation;node.Extra=extra;next+=extra;
                }
                node.Cost=next;node.Back=(byte)(d^1);node.Skip=skip[d];
                int dx=Math.Abs(x-ex),dy=Math.Abs(y-ey);
                int score=next+(Math.Max(dx,dy)*10+Math.Min(dx,dy)*4)*13/10;
                queue.Add(n,next,score);
            }
        }
        if(budget>=0&&unlimited&&expansions>=256&&forbidden!=null)RememberWardMiss(trip,forbidden);
        return null;
    }
}

// A tick-local sum of all feet at each cell. At most one distinct
// cell per actor, so an empty slot always terminates a probe. There is
// no enumeration order and no allocation proportional to map area.
internal sealed class FootCosts {
    (int Key,int Cost)[] slots=[];
    int mask;
    // One coarse bit rules out 32 empty cells at once. Only an occupied
    // block needs a hash probe. Small searches need no map-sized table.
    uint[] occupied=[];
    public int Count {get;private set;}
    // At most one contribution per member of the current population.
    public void Reset(int population,int cells=0){
        Count=0;
        int words=population>=2048?(cells+1023)>>10:0;
        if(words==0)occupied=[];
        else if(occupied.Length<words)occupied=new uint[words];
        else Array.Clear(occupied);
        if(slots.Length<=population*2){
            slots=new (int,int)[System.Numerics.BitOperations.RoundUpToPowerOf2((uint)population*2+1)];
            mask=slots.Length-1;
        }else Array.Clear(slots);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    ref (int Key,int Cost) Slot(int cell){
        int index=unchecked(cell*16777619)&mask;
        while(slots[index].Key!=0&&slots[index].Key!=cell+1)index=(index+1)&mask;
        return ref slots[index];
    }
    public void Add(int cell,int cost){
        if(occupied.Length>0)occupied[cell>>10]|=1u<<(cell>>5);
        ref var s=ref Slot(cell);
        if(s.Key==0){Count++;s.Key=cell+1;}
        s.Cost+=cost;
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetValueOrDefault(int cell)=>
        occupied.Length!=0&&(occupied[cell>>10]&(1u<<(cell>>5)))==0?0:Slot(cell).Cost;
}

public sealed partial class World
{
    readonly LandSearch landSearch=new();
    uint WalkingStyle(Actor a)=>unchecked((uint)a.Id*2654435761u+(uint)Tick*2246822519u+(uint)Seed);
    bool SameLand(int from,int to)=>ValidSite(from)&&ValidSite(to)&&Area[from]==Area[to]&&Maps[Area[from]].Connected(Cell(from),Cell(to));

    // Committed footsteps give ordinary travellers a soft preference for
    // less crowded trails. A single pass stays usable, even when busy.
    readonly FootCosts walkersByCell=new();
    long walkedAt=-1;
    int walkerMap=-1;
    FootCosts Walkers(Region m,int map){
        if(walkedAt==Tick&&map==walkerMap)return walkersByCell;
        walkersByCell.Reset(People.Count,m.Cells.Length);walkedAt=Tick;walkerMap=map;
        SyncActivity();
        for(int i=0;i<rowCount;i++){
            ref readonly var q=ref rows[i];
            if(q.Map!=map||q.Step is not {} step)continue;
            int cell=fieldEndpoints&&q.FieldStep?fieldCells[i]:m.CellAt(step.NextX,step.NextY);
            if(cell<0)continue;
            int cost=step.Wait?32:q.Moving?8:25;
            walkersByCell.Add(cell,cost);
        }
        return walkersByCell;
    }
    bool TryCrossCountry(Actor a,int destination,Work act,string why,bool guided,JourneyPurpose purpose){
        if(!SameLand(a.Site,destination))return false;
        var m=Maps[Area[a.Site]];
        int start=m.CellAt(a.X,a.Y);
        var (x,y)=guided?((double)Sites[destination].X,(double)Sites[destination].Y):LodgingOrSpot(a,destination);
        int end=m.CellAt(x,y);
        var outing=a.Party is {} party&&destination==(party.Stage==OutingStage.Gather?party.Origin:party.Target)&&
            act==OutingRole(party,a)?party:null;
        var houses=Houses(Area[a.Site]);
        if(houses!=null){
            start=DepartureCell(a,m,houses,start);
            // Returning residents and directed visits use the front steps.
            // A military rally or an outdoor job still targets its own spot.
            if((guided||destination==a.Home)&&!InCampaign(a)&&end==m.Center(destination)&&
                houses.ApproachDoor(m,end,out int link,out double doorX,out double doorY)){
                end=link;(x,y)=(doorX,doorY);
            }else{
                end=houses.Approach(m,end,x,y,false);
                if(end<0)return false;
                (x,y)=m.Point(end);
                if(start!=end)end=houses.WalkLink(m,end,x,y);
            }
            if(start<0)return TryDirectFlight(a,destination,end,act,why,purpose);
            if(outing!=null&&!OutingFoot(a,outing,m,houses,start,ref end,ref x,ref y))return false;
            if(start==end){
                if(!m.ClearPatch(m.CellAt(a.X,a.Y),m.CellAt(x,y))||!GroundClear(Area[a.Site],a.X,a.Y,x,y))
                    return TryDirectFlight(a,destination,m.CellAt(x,y),act,why,purpose);
                FollowField(a,destination,x,y,[start],act,why,purpose:purpose);
                return true;
            }
        }
        // Large crowds share immutable long trails. The variant depends on
        // the actor and departure tick, never on cache insertion order.
        bool near=Math.Max(Math.Abs(start%m.Width-end%m.Width),Math.Abs(start/m.Width-end/m.Width))<=48;
        bool directOnly=Wild||guided||!m.ClearPatch(end,m.Center(destination));
        if(directOnly||near){
            bool headingToGate=HumanMountainGates.Contains(destination)&&!IsPossessed(a)&&
                (outing?.Kind==OutingKind.Mountain||act==Work.Wander&&MountainGates.Contains(a.Focus));
            uint style=guided&&purpose!=JourneyPurpose.Mining&&!headingToGate?0:WalkingStyle(a);
            var traffic=Wild&&(act is Work.Wander or Work.Away or Work.Return||
                outing is {Kind:OutingKind.Mountain,Stage:OutingStage.Gather})?Walkers(m,Area[a.Site]):null;
            var forbidden=ArrayPath(a,start);
            var path=outing==null||forbidden!=null?null:CompanionTrail(a,outing,m,houses,start,end);
            if(path==null&&a.Rank<=1&&IsGreatWild(Area[a.Site])&&MountainGates.Contains(destination))
                path=MountainEdgeTrail(m,start,end);
            path??=landSearch.Find(m,start,end,style,directOnly?int.MaxValue:240,houses,traffic,forbidden);
            if(path!=null){
                if(forbidden==null&&houses!=null&&outing==null&&!InCampaign(a)&&(guided||destination==a.Home))
                    path=houses.FollowStreet(path);
                FollowField(a,destination,x,y,path,act,why,purpose:purpose);
                return true;
            }
        }
        return TryDirectFlight(a,destination,m.CellAt(x,y),act,why,purpose);
    }

    internal void FollowField(Actor a,int site,double x,double y,int[] path,Work act,string why,Trail? shared=null,
                              JourneyPurpose purpose=JourneyPurpose.Routine){
        a.StrollOrigin=null;
        var m=Maps[Area[a.Site]];
        bool mining=purpose==JourneyPurpose.Mining;
        if((mining||purpose is JourneyPurpose.Urgent or JourneyPurpose.Escape)&&a.AirStep<0&&LocalFlight(a)&&path.Length>=3&&C("airPace")>WalkingPace(a)&&!CombatFlightBlocked(a)){
            // Take off and land on already surveyed, unobstructed waypoints.
            // Keep the last leg on foot for patients. A miner can land at the door.
            int launch=!mining&&path.Length>=6?1:0;
            for(int end=path.Length-(!mining&&path.Length>=5?2:1);end>launch+1;end--){
                double span=SpanLength(path[launch],path[end],m.Width);
                if(span<1.5||!m.OpenGround(path[launch])||!m.OpenGround(path[end]))continue;
                var lift=m.Point(path[launch]);var drop=m.Point(path[end]);
                if(ArrayWall(Area[a.Site],lift.X,lift.Y,drop.X,drop.Y,a))continue;
                var mode=FlightInRange(a,span);
                if(mode==Way.Road||AirSpeed(a,mode)<=WalkingPace(a))continue;
                path=[..path.AsSpan(0,launch+1),..path.AsSpan(end)];
                a.AirStep=launch;a.AirRatio=WalkingPace(a)*PaceRatio(PurposeOf(act,purpose))/AirSpeed(a,mode);
                shared=new Trail(a.Site,site,mode,path,m.Width,launch,a.AirRatio);
                break;
            }
        }
        if(shared==null){
            shared=FootTraffic.Approach(this,Area[a.Site],new Trail(a.Site,site,Way.Field,path,m.Width));
            path=shared.Cells;
        }
        a.Mode=shared.Mode;a.Target=site;a.Footpath=path;
        a.FromX=a.X;a.FromY=a.Y;a.ToX=x;a.ToY=y;
        var length=BindRoute(a,shared);
        Depart(a,act,length,why,purpose);
    }
    // Even a small coastal patch may have only one reachable direction.
    static int NearbyWalk(Region m,int start,int radius){
        if(!m.Land(start))return -1;
        Span<int> seen=stackalloc int[48];
        seen[0]=start;int count=1;
        for(int head=0;head<count;head++){
            for(int d=0;d<4;d++){
                int cell=m.Step(seen[head],d);
                if(!m.Land(cell)||seen[..count].Contains(cell))continue;
                int x=cell%m.Width-start%m.Width,y=cell/m.Width-start/m.Width;
                if(Math.Abs(x)+Math.Abs(y)>=3&&x*x+y*y<=radius*radius)return cell;
                if(count<seen.Length)seen[count++]=cell;
            }
        }
        return -1;
    }
    bool CanStroll(Actor a){
        var m=Maps[Area[a.Site]];
        return NearbyWalk(m,m.CellAt(a.X,a.Y),I("radius"))>=0;
    }
    bool TryStroll(Actor a){
        int map=Area[a.Site];
        var m=Maps[map];
        int start=m.CellAt(a.X,a.Y),radius=I("radius");
        if(!m.Land(start))return false;
        var houses=Houses(Area[a.Site]);
        if(houses!=null&&(start=DepartureCell(a,m,houses,start))<0)return false;
        for(int i=0;i<=12;i++){
            int goal;
            if(i==12)goal=NearbyWalk(m,start,radius);
            else{
                int dx=Pick(2*radius+1)-radius,dy=Pick(2*radius+1)-radius;
                if(dx*dx+dy*dy>radius*radius||Math.Abs(dx)+Math.Abs(dy)<3)continue;
                if((uint)(start%m.Width+dx)>=m.Width)continue;
                goal=start+dx+dy*m.Width;
            }
            if(!m.Land(goal))continue;
            var (x,y)=m.Point(goal);
            if(!AllowsLeisure(a,map,x,y))continue;
            var path=LandSearch.ClearWalk(m,start,goal);
            if(path==null||houses!=null&&!houses.Clear(m,path,a.X,a.Y))path=landSearch.Find(m,start,goal,WalkingStyle(a),64,houses);
            if(path==null||path.Length>radius*3)continue;
            string why=a.Mood<0?"心有郁结，去山间走走":
                m.Cells[goal]==(byte)Ground.Wood?"见远处林深，想去听一听风声":"趁天色尚好，到近郊散步";
            FollowField(a,a.Site,x,y,path,Stroll,why);
            Passing(a,a.Mood<0?"走一走，心里或许会松快些。":"今日不赶路，听凭脚步去吧。");
            return true;
        }
        return false;
    }
    public string GuideWalk(Actor a,int map,int cell){
        if(a.BusyField)return "暂时无法动身";
        if(a.Encounter!=null)return "交手未了，暂时无法动身";
        if(a.Child)return "尚未成年，只能随监护人出行";
        if(Get(a.Id)!=a||OnMap(a)!=map||map<0)return "请先回到修士所在的地图";
        if(a.Moving||a.Act is Teach or Learn or Retreat or Heal or Aid)return "正在赶路、授业、闭关或疗伤，暂时无法动身";
        var m=Maps[map];
        if(!m.Land(cell)&&!(Wild&&(uint)cell<m.Cells.Length&&m.Cells[cell]==3&&LocalFlight(a)))return "请选择可落脚的陆地，登峰需要飞行手段或石阶";
        int start=m.CellAt(a.X,a.Y);
        if(start==cell)return "已在此处";
        var blocked=ArrayPath(a,start);
        if(blocked?.Blocks(cell)==true)return "宗门大阵封锁，无法穿行";
        if(!m.Connected(start,cell)){
            string error=CrossBarrier(a,a.Site,cell,Stroll,"应天道指引，越过山水后原路折返");
            if(error==""){Forced(a,Stroll,true);RemoveLocal(a);}
            return error;
        }
        var houses=Houses(map);
        if(houses!=null){
            var foot=m.Point(cell);
            start=DepartureCell(a,m,houses,start);
            cell=houses.Approach(m,cell,foot.X,foot.Y,false);
            if(start<0||cell<0)return "房屋四周无落脚处";
        }
        var (x,y)=m.Point(cell);
        int end=houses?.WalkLink(m,cell,x,y)??cell;
        int[]? path=start==end&&m.ClearPatch(m.CellAt(a.X,a.Y),cell)&&GroundClear(map,a.X,a.Y,x,y)
            ?[start]:landSearch.Find(m,start,end,WalkingStyle(a),int.MaxValue,houses,forbidden:blocked);
        if(path!=null)FollowField(a,a.Site,x,y,path,Stroll,"应天道指引，前往指定处，随后折返");
        else if(!TryDirectFlight(a,a.Site,cell,Stroll,"应天道指引，越过阻隔后原路折返",JourneyPurpose.Routine))
            return "此处没有可走的陆路";
        Forced(a,Stroll,true);
        RemoveLocal(a);
        return "";
    }
    void TurnAround(Actor a,int outwardCapacity){
        if(Meets.Count!=0&&WatchMeetAtTurn(a))return;
        var m=Maps[Area[a.Site]];
        int[] path=a.Footpath!;
        double x=a.FromX,y=a.FromY;
        a.X=a.ToX;a.Y=a.ToY;
        if(a.AirStep>=0){
            Array.Reverse(path);a.AirStep=path.Length-2-a.AirStep;
            double span=SpanLength(path[a.AirStep],path[a.AirStep+1],m.Width);
            if(FlightLeft(a,a.Mode)+1e-8<span){
                var other=FlightForDistance(a,span);
                if(other!=Way.Road)a.Mode=other;
            }
            a.AirRatio=WalkingPace(a)*PaceRatio(Gait.Stroll)/AirSpeed(a,a.Mode);
            var trail=new Trail(a.Site,a.Site,a.Mode,path,m.Width,a.AirStep,a.AirRatio);
            FollowField(a,a.Site,x,y,path,Rejoin,"已到指定处，沿原路折返",trail);
            // A reduced F3 limit must not strand an already committed round trip.
            if(a.Leg is {} inbound&&inbound.FlightCapacity+1e-8<span&&outwardCapacity+1e-8>=span)
                a.Leg=inbound with{FlightCapacity=outwardCapacity};
            return;
        }
        if(a.StrollOrigin is {} origin){
            int goal=m.CellAt(origin.X,origin.Y);
            var home=landSearch.Find(m,path[^1],goal,WalkingStyle(a),4096,Houses(Area[a.Site]),
                forbidden:ArrayPath(a,path[^1]));
            if(home!=null){
                FollowField(a,a.Site,origin.X,origin.Y,home,Rejoin,"散步已毕，折返"+Place(a.Site));
                return;
            }
        }
        var back=landSearch.Find(m,path[^1],path[0],WalkingStyle(a),256,Houses(Area[a.Site]));
        if(back==null){Array.Reverse(path);back=path;}
        FollowField(a,a.Site,x,y,back,Rejoin,"散步已毕，折返"+Place(a.Site));
    }
    internal bool ValidFootpath(Region m,Actor a){
        if(a.Mode==Way.Boat&&ValidMeetFlight(m,a))return true;
        bool Endpoint(int cell,int site,double x,double y){
            if((uint)cell>=m.Cells.Length||!double.IsFinite(x)||!double.IsFinite(y))return false;
            int pos=m.CellAt(x,y);
            return (m.Land(pos)||m.Wild&&pos>=0&&m.Cells[pos]==3)&&(cell==pos||
                m.Wild&&pos>=0&&m.DistanceSquared(pos,cell)<=12&&m.ClearPatch(pos,cell)&&
                GroundClear(Area[a.Site],x,y,m.Point(cell).X,m.Point(cell).Y)||!a.WalkingOut&&cell==m.Center(site)&&m.ClearPatch(pos,cell));
        }
        if(a.Footpath is not {Length:>=1} cells||cells.Length>m.Cells.Length||
            a.CrossingId!=0||a.FourWayLeg||!Endpoint(cells[0],a.Site,a.FromX,a.FromY)||!Endpoint(cells[^1],a.Target,a.ToX,a.ToY)||
            !m.Land(cells[0])&&!(m.Wild&&m.Cells[cells[0]]==3)||a.X!=a.FromX||a.Y!=a.FromY)return false;
        if(cells.Length==1&&(!m.Wild||a.WalkingOut&&
            (!m.ClearPatch(m.CellAt(a.FromX,a.FromY),m.CellAt(a.ToX,a.ToY))||
             !GroundClear(Area[a.Site],a.FromX,a.FromY,a.ToX,a.ToY))))return false;
        if(a.AirStep<0){
            if(a.Mode!=Way.Field||a.AirStep!=-1||a.AirRatio!=0||!m.Land(cells[0])||!m.Land(cells[^1]))return false;
        }else if(a.AirStep>=cells.Length-1||a.Mode is not (Way.Escape or Way.Sword or Way.Boat)||
            !double.IsFinite(a.AirRatio)||a.AirRatio<=0||a.Mode==Way.Sword&&a.Sword==0||
            a.Mode==Way.Boat&&a.Boat==0&&a.GiftFlight==null||a.Mode==Way.Escape&&a.Rank<2)return false;
        for(int i=1;i<cells.Length;i++){
            if((uint)cells[i]>=m.Cells.Length)return false;
            if(!m.Land(cells[i])&&!(m.Wild&&i==cells.Length-1&&m.Cells[cells[i]]==3))return false;
            if(i-1==a.AirStep)continue;
            int d=0;
            for(;d<8;d++)if(m.Step(cells[i-1],d)==cells[i])break;
            if(d==8)return false;
        }
        return true;
    }
}
