namespace WenXian.Sim;

public sealed partial class Region {
    // The open end of a straight run is the normal way on and off.
    // A one-tile crossing, bend or fork has no unique forward edge.
    internal int BridgeLanding(int deck){
        int exit=-1;
        for(int d=0;d<4;d++){
            if(!Bridges.Contains(Adjacent(deck,d)))continue;
            if(exit>=0)return -1;
            exit=d^1;
        }
        if(exit<0)return -1;
        int shore=Adjacent(deck,exit);
        return OpenGround(shore)&&!OccupiedPlots.Contains(shore)?shore:-1;
    }
}

public sealed partial class Sect {
    // The door can face a single wet pocket inside the main hall's
    // stone apron. Keep the paid footing walkable, including after load.
    internal bool ApronStep(Region m,int cell){
        int centre=m.Center(Site);
        if(WorkSteps?.Contains(cell)!=true||m.DistanceSquared(centre,cell)!=1||
           Buildings.Find(b=>b.Kind==Hall.Main) is not {} hall)return false;
        var pad=CourtPlinth.Facing(Appearance,hall,true,1);
        var (x,y)=m.Point(centre);
        bool Covered(int k){
            var (px,py)=m.Point(k);
            return pad.Clearance(px-x,py-y)<=0;
        }
        if(!Covered(cell))return false;
        for(int d=0;d<4;d++){
            int k=m.Adjacent(cell,d);
            if(m.Bridges.Contains(k)||Trail.Contains(k)&&!Covered(k))return false;
        }
        return true;
    }

    // Survey the bank before adding another house. A later wing must
    // leave the same landing clear whether the bridge is built yet or not.
    internal sealed class BridgePlan {
        internal const int FootRoom=8;
        internal readonly HashSet<int> Deck=[];
        internal readonly List<(int x,int y)> Ends=[];
        internal readonly Dictionary<int,(int x,int y)?> Vacant=[];
        internal bool Blocks(int plot,CourtPlinth pad){
            foreach(var p in Ends)if(pad.Clearance(p.x,p.y)<FootRoom)return true;
            return Vacant.TryGetValue(plot,out var entry)&&(entry is not {} front||pad.Clearance(front.x,front.y)<FootRoom);
        }
    }
    internal BridgePlan? PlanBanks(Region m,int surveyRadius=0,HashSet<int>? reachable=null){
        if(!m.Wild||Buildings.Count==0)return null;
        int origin=m.Center(Site);
        if(!InYard(m,origin))return null;
        var plots=Footprints.Select(b=>b.Cell(m,Site)).ToHashSet();
        var pending=new HashSet<int>(plots);
        if(reachable!=null)pending.IntersectWith(reachable);
        // Reserve future landings for actual candidate plots, never for
        // every remote island in a centuries-old shared territory. The bank
        // search itself may still leave this square to find a dry detour.
        if(surveyRadius>0){
            int x=origin%m.Width,y=origin/m.Width;
            for(int row=Math.Max(0,y-surveyRadius);row<=Math.Min(m.Height-1,y+surveyRadius);row++)
                for(int col=Math.Max(0,x-surveyRadius);col<=Math.Min(m.Width-1,x+surveyRadius);col++){
                    int k=row*m.Width+col;
                    if(InYard(m,k)&&!m.OccupiedPlots.Contains(k))pending.Add(k);
                }
        }
        var visited=new HashSet<int>();
        var queue=new Queue<int>();
        List<int> Bank(int seed){
            var bank=new List<int>();
            queue.Enqueue(seed);visited.Add(seed);
            while(queue.TryDequeue(out int c)){
                bank.Add(c);pending.Remove(c);
                if(seed==origin&&pending.Count==0)break;
                for(int d=0;d<4;d++){
                    int k=m.Adjacent(c,d);
                    if(k<0||visited.Contains(k)||m.Cells[k]==0)continue;
                    // A one-cell public corner can join two parts of a
                    // shore, but cannot itself be a bridge site.
                    if(!Land.Contains(k)&&(!Land.Contains(c)||!m.OpenGround(k)||m.OccupiedPlots.Contains(k)||Claims.Contains(k)))continue;
                    visited.Add(k);queue.Enqueue(k);
                }
            }
            return bank;
        }
        var home=Bank(origin);
        if(pending.Count==0)return null;
        var mainland=home.ToHashSet();
        var pads=Footprints.Select(b=>CourtPlinth.Wide(Appearance,b)).ToArray();
        var (ox,oy)=m.Point(origin);
        (int x,int y) Local(int k){var (x,y)=m.Point(k);return (x-ox,y-oy);}
        bool Blocked(int k){
            var (x,y)=Local(k);
            foreach(var pad in pads)if(pad.Clearance(x,y)<BridgePlan.FootRoom)return true;
            return false;
        }
        bool BehindRoof(int k){
            var (x,y)=Local(k);
            foreach(var b in Footprints){
                var (bx,by)=b.Anchor;
                if(Math.Abs(bx-x)<(b.Kind==Hall.Main?91:48)&&by>y&&by-y<(b.Kind==Hall.Main?134:77))return true;
            }
            return false;
        }
        var plan=new BridgePlan();
        while(pending.Count>0){
            int seed=pending.Min();
            if(!InYard(m,seed)){pending.Remove(seed);continue;}
            var shore=Bank(seed);
            bool active=plots.Overlaps(shore);
            int best=int.MaxValue,from=-1,to=-1,step=0;
            foreach(int far in shore){
                if(!Land.Contains(far)||!m.OpenGround(far))continue;
                for(int d=0;d<4;d++){
                    int k=m.Adjacent(far,d),cost=0;
                    bool built=true;
                    while(k>=0&&Land.Contains(k)&&m.Cells[k]==0){
                        if(!m.Bridges.Contains(k)){cost+=10;built=false;}else cost++;
                        k=m.Adjacent(k,d);
                    }
                    if(cost==0||!mainland.Contains(k)||!Land.Contains(k)||!m.OpenGround(k))continue;
                    // Prefer a little more wood over landing on someone's
                    // stairs. Existing paid decks survive later surveys.
                    if(!built){
                        cost+=(Blocked(far)?24:0)+(Blocked(k)?24:0);
                        // When several crossings fit, prefer one whose
                        // ramps and planks can be seen from the map camera.
                        int delta=m.Adjacent(far,d)-far;
                        for(int p=far;p!=k+delta;p+=delta)if(BehindRoof(p))cost+=2;
                    }
                    if(cost>=best)continue;
                    best=cost;from=far;to=k;step=m.Adjacent(far,d)-far;
                }
            }
            if(!active){
                // Even the first house needs somewhere to step ashore.
                // Don't reserve the near bank for a hypothetical crossing.
                if(from>=0){
                    bool closed=Blocked(to);
                    foreach(int k in shore)plan.Vacant[k]=closed?null:Local(from);
                }
                continue;
            }
            if(from<0)continue;
            plan.Ends.Add(Local(from));plan.Ends.Add(Local(to));
            for(int k=from+step;k!=to;k+=step)plan.Deck.Add(k);
        }
        return plan.Ends.Count==0&&plan.Vacant.Count==0?null:plan;
    }
}

public sealed partial class World {
    // Border transfers can leave a house on a tiny parcel surrounded by
    // another sect. Work backwards from the house before flooding the whole
    // continent. This is a superset of legal paths: an exhausted component
    // proves isolation, while any uncertainty retains the full route search.
    bool IsolatedPlot(Region m,Sect s,int start,int goal,bool paid,SortedSet<int> old,bool banks){
        if(start==goal)return false;
        Span<int> visited=stackalloc int[64];
        int count=1;visited[0]=goal;
        for(int i=0;i<count;i++){
            int c=visited[i];
            for(int d=0;d<4;d++){
                int k=m.Adjacent(c,d);
                if(k<0||visited[..count].Contains(k))continue;
                if(k==start)return false;
                if(!s.Land.Contains(k)){
                    if(!banks||!m.OpenGround(k)||m.OccupiedPlots.Contains(k)||s.Claims.Contains(k))continue;
                    bool owned=false;
                    foreach(var other in Sects.Values)
                        if(other!=s&&Area[other.Site]==Area[s.Site]&&other.Land.Contains(k)){owned=true;break;}
                    if(owned)continue;
                }
                if(m.Cells[k]==0&&!paid&&!(banks&&old.Contains(k)&&m.Bridges.Contains(k)))continue;
                if(count==visited.Length)return false;
                visited[count++]=k;
            }
        }
        return true;
    }
    // Finish the dry flood from a landing before considering ANY more
    // water, including equally cheap crossings to the very same bank.
    // Only parent chains actually needed by a building become works.
    Dictionary<int,int> CourtRoutes(Region m,Sect s,int start,HashSet<int> required,
        SortedSet<int> old,bool paid,out int foot){
        var parent=new Dictionary<int,int>{{start,-1}};
        var dry=new Queue<int>();dry.Enqueue(start);
        bool banks=paid||m.Bridges.Count!=0&&old.Overlaps(m.Bridges);
        // Missing plots must remain in the caller's set for the broken-road
        // indicator, but cannot be allowed to keep the search alive forever.
        if(s.Land.Count>1024){
            required=new(required);
            required.RemoveWhere(k=>IsolatedPlot(m,s,start,k,paid,old,banks));
        }
        var plan=paid?s.PlanBanks(m,reachable:required):null;
        var water=banks?new PriorityQueue<(int cell,int prev),(int cost,int bends,int crowded,int approach,int order)>():null;
        int order=0,missing=required.Count-(required.Contains(start)?1:0);
        foot=-1;
        while(true){
            int cost=0,bends=0,crowded=0;
            if(!dry.TryDequeue(out int c)){
                if(water==null||!water.TryDequeue(out var edge,out var rank))break;
                c=edge.cell;
                if(!parent.TryAdd(c,edge.prev))continue;
                cost=rank.cost;bends=rank.bends;crowded=rank.crowded;
            }
            if(foot<0&&m.OpenGround(c))foot=c;
            if(foot>=0&&missing==0)break;
            for(int d=0;d<4;d++){
                int k=m.Adjacent(c,d);
                if(k<0||parent.ContainsKey(k))continue;
                if(!s.Land.Contains(k)&&(!banks||!PublicCorner(c,k,d)))continue;
                if(m.Cells[k]==0){
                    if(water==null||!s.Land.Contains(c)||!paid&&!(old.Contains(k)&&m.Bridges.Contains(k)))continue;
                    bool turn=m.Cells[c]==0&&c-parent[c]!=k-c;
                    int approach=int.MaxValue;
                    foreach(int goal in required)if(!parent.ContainsKey(goal))
                        approach=Math.Min(approach,m.DistanceSquared(k,goal));
                    // Among equally short spans, aim for a door on the
                    // opposite bank without running into the building itself.
                    int near=crowded;
                    if(m.DistanceSquared(k,start)<=5)near+=2;
                    if(m.OccupiedPlots.Contains(c)||approach==1)near++;
                    int price=m.Bridges.Contains(k)?1:plan!=null&&!plan.Deck.Contains(k)?3:2;
                    water.Enqueue((k,c),(cost+price,bends+(turn?1:0),near,approach,order++));
                    continue;
                }
                if(!s.Land.Contains(c)&&!m.OpenGround(k))continue;
                if(m.Cells[k]==3&&m.Addresses.TryGetValue(k,out int id)&&Caves.ContainsKey(id))continue;
                // Walk off the end before branching left or right. Only
                // suppress the side exit if the whole dry corner is usable.
                if(m.Cells[c]==0&&parent[c]>=0&&k-c!=c-parent[c]){
                    int front=c+(c-parent[c]),corner=k+(c-parent[c]);
                    if(m.OpenGround(front)&&m.OpenGround(corner)&&s.Land.Contains(front)&&s.Land.Contains(corner)&&
                       m.DistanceSquared(front,c)==1&&m.DistanceSquared(corner,k)==1&&!m.OccupiedPlots.Contains(front))continue;
                }
                parent.Add(k,c);dry.Enqueue(k);
                if(required.Contains(k))missing--;
            }
        }
        return parent;

        // A circular holding can cut a single dry corner off a continuous
        // shore. Allow walking around it without claiming or building there.
        bool PublicCorner(int c,int k,int d){
            if(!m.OpenGround(c)||!s.Land.Contains(c)||!m.OpenGround(k)||
               m.OccupiedPlots.Contains(k)||s.Claims.Contains(k))return false;
            int across=d<2?2:0;
            for(int side=across;side<across+2;side++){
                int other=m.Adjacent(k,side),inside=m.Adjacent(c,side);
                if(m.OpenGround(other)&&s.Land.Contains(other)&&inside>=0&&m.Cells[inside]==0)
                    return !Sects.Values.Any(t=>t!=s&&Area[t.Site]==Area[s.Site]&&t.Land.Contains(k));
            }
            return false;
        }
    }
}
