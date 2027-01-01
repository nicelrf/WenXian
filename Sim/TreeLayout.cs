namespace WenXian.Sim;

public readonly record struct TreeRoot(int X,int Y,float Scale,int Species,bool Garden);

// Natural trees are evaluated on demand. Never allocate one record per
// tile of a 5000 x 5000 realm. Only cleared land and planted trees are sparse.
public sealed class TreeLayout {
    readonly Region m;
    // A 32x32 patch has one word per row. The low half excludes wild
    // trunks, the high half also excludes planting. Only occupied patches
    // need storage. Keep each allocation small even on a 5000x5000 map.
    const ulong ClearBit=1,ReserveBit=1UL<<32;
    readonly int patchColumns;
    readonly ushort[] patches;
    readonly List<ulong[]> cover=[];
    bool[]? sharedPages;
    int patchCount;
    void Mark(int x,int y,ulong bit){
        ref ushort id=ref patches[(y>>5)*patchColumns+(x>>5)];
        if(id==0){
            if((patchCount&255)==0)cover.Add(new ulong[Math.Min(256,patches.Length-patchCount)*32]);
            id=checked((ushort)++patchCount);
        }
        int patch=id-1;
        if(sharedPages is {} shared&&(patch>>8)<shared.Length&&shared[patch>>8]){
            cover[patch>>8]=(ulong[])cover[patch>>8].Clone();
            shared[patch>>8]=false;
        }
        cover[patch>>8][(patch&255)*32+(y&31)]|=bit<<(x&31);
    }
    void Mark(int cell,ulong bit){
        if((uint)cell<m.Cells.Length)Mark(cell%m.Width,cell/m.Width,bit);
    }
    bool Covered(int cell,ulong mask){
        int y=cell/m.Width,x=cell-y*m.Width;
        int patch=patches[(y>>5)*patchColumns+(x>>5)]-1;
        return patch>=0&&(cover[patch>>8][(patch&255)*32+(y&31)]&(mask<<(x&31)))!=0;
    }
    readonly record struct Planting(TreeRoot Root,Cave? Home,int Level);
    readonly Dictionary<int,Planting>?[] gardens=new Dictionary<int,Planting>?[32];
    static int Garden(int cell)=>(cell^(cell>>5))&31;
    internal readonly Dictionary<int,BankStreet> StreetsByDoor=[];
    internal readonly List<BankStreet> Streets=[];
    readonly HashSet<int> frontage=[];
    // Rebuilding a court's paths can replace dry trails after its worksite
    // was indexed, without changing the number of steps or bridges. Land
    // transfers also affect yards and gates without moving a building.
    // Validate these dependencies when replacing a full rebuild by a patch.
    readonly record struct CourtSource(Sect Court,SortedSet<int> Trail,Parcels Land,long Title,
        Parcels Claims,long Claim);
    readonly List<CourtSource> courts=[];
    internal bool CourtsUnchanged(){
        foreach(var source in courts){
            var s=source.Court;
            if(s.Trail!=source.Trail||s.Land!=source.Land||s.Land.Revision!=source.Title||
                m.Bridges.Count>0&&(s.Claims!=source.Claims||s.Claims.Revision!=source.Claim))return false;
        }
        return true;
    }
    // Both candidate trees are registered when the cave opens. TryGet
    // reads the actual level. Share the immutable sets, but give collision
    // masks a fresh identity so they discard any old visibility verdict.
    internal TreeLayout AfterLevelChange()=>(TreeLayout)MemberwiseClone();
    internal static readonly int[][] Groves=[
        [0,2,4,13,21,26,32],[1,3,14,22,34],[6,7,15,23,27,30],
        [11,20,31],[9,19,28],[8,18,29],[5,10,16,25,33],[12,17,24,35]];
    static uint Mix(int cell,int seed){
        uint h=unchecked((uint)(cell*15485863+seed));
        h=(h^(h>>16))*0x7feb352du;
        h=(h^(h>>15))*0x846ca68bu;
        return h^(h>>16);
    }
    public static int Species(int x,int y,int seed,uint h,bool shore){
        int patch=((x+(int)(h&3))>>3)+((y+(int)(h>>15&3))>>3)*997;
        uint climate=Mix(patch,seed);
        uint species=((h>>6)%5<3?climate:(h>>9))%32;
        int group=shore&&(h>>21)%3!=0?5:species switch{
            <9=>0,<15=>1,<21=>2,<25=>3,<28=>4,<29=>5,<31=>6,_=>7};
        var choices=Groves[group];
        return choices[(h>>17)%choices.Length];
    }
    // In the unprojected plane the permitted offsets are (20,8) and
    // (8,20). Axial clearance >= 8, diagonal clearance >= 12 / sqrt(2).
    // Use the same offset family on both sides of a shared cell edge so
    // opposite trees cannot end up just four pixels apart on that edge.
    (int X,int Y) Root(int cell,int sx,int sy){
        int n=cell+(sx==sy?sx:sy*m.Width);
        bool wide=(Mix(Math.Min(cell,n),m.Seed)>>(sx==sy?3:12)&1)==0;
        var p=m.Point(cell);
        return (p.X+sx*(wide?20:8),p.Y+sy*(wide?4:10));
    }
    public bool TryGet(int cell,out TreeRoot root)=>TryGet(cell,out root,true);
    internal bool TryCollisionRoot(int cell,out TreeRoot root,bool ignoreFelling=false)=>TryGet(cell,out root,false,ignoreFelling);
    bool TryGet(int cell,out TreeRoot root,bool species,bool ignoreFelling=false){
        root=default;
        if(!m.OpenGround(cell))return false;
        if(gardens[Garden(cell)] is {} garden&&garden.TryGetValue(cell,out var planted)){
            if(m.SuppressedTrees.Contains(cell)||planted.Home!=null&&planted.Home.Level<planted.Level)return false;
            root=planted.Root;return true;
        }
        uint h=Mix(cell,m.Seed);
        int tile=m.Cells[cell];
        if(tile==(byte)Ground.Valley||tile==1&&h%17!=0)return false;
        if(Covered(cell,ClearBit|ReserveBit)||m.SuppressedTrees.Contains(cell)||
            !ignoreFelling&&m.FelledTrees?.ContainsKey(cell)==true)return false;
        int width=m.Width,x=cell%width;
        bool shore=x>0&&m.Cells[cell-1]==0||x<width-1&&m.Cells[cell+1]==0||
            cell>=width&&m.Cells[cell-width]==0||cell+width<m.Cells.Length&&m.Cells[cell+width]==0;
        if(tile==2&&h%100>=(shore?40:56)&&
           (x>0&&m.Cells[cell-1]==2||x<width-1&&m.Cells[cell+1]==2||
            cell>=width&&m.Cells[cell-width]==2||cell+width<m.Cells.Length&&m.Cells[cell+width]==2))return false;
        if(shore&&x>0&&x+1<width&&cell>=width&&cell+width<m.Cells.Length&&
            m.Cells[cell+width+1]==0&&m.Cells[cell+width]==0&&m.Cells[cell+1]==0&&
            (m.Cells[cell-1]==3||m.Cells[cell-width]==3||m.Cells[cell-width-1]==3))return false;
        var at=Root(cell,(h&0x200)==0?-1:1,(h&0x400)==0?-1:1);
        root=new(at.X,at.Y,.84f+.063f*((h>>4)%7),species?Species(x,cell/width,m.Seed,h,shore):0,false);
        return true;
    }

    // Sparse clearings use map units, never screen dimensions.
    void Clear(int cell,int width,int behind,int ahead,bool reserve=false){
        if((uint)cell>=m.Cells.Length)return;
        int cx=cell%m.Width,cy=cell/m.Width;
        int radius=(width+2*Math.Max(behind,ahead)+63)/64;
        // In a fixed map row, both projected bounds are intervals in dx.
        // Write their intersection in one mask per touched 32-cell patch.
        int left=Math.Max(-cx,-radius),right=Math.Min(radius,m.Width-1-cx);
        int side=width/32,back=behind/16,front=ahead/16;
        ulong bit=reserve?ReserveBit:ClearBit;
        for(int dy=Math.Max(-cy,-radius);dy<=Math.Min(radius,m.Height-1-cy);dy++){
            int start=cx+Math.Max(left,Math.Max(dy-side,-back-dy));
            int end=cx+Math.Min(right,Math.Min(dy+side,front-dy));
            while(start<=end){
                int n=Math.Min(end-start+1,32-(start&31));
                Mark(start,cy+dy,((1UL<<n)-1)*bit);
                start+=n;
            }
        }
    }
    internal TreeLayout(World world,int map,TreeLayout? prior=null){
        m=world.Maps[map];
        patchColumns=(m.Width+31)>>5;
        patches=new ushort[patchColumns*((m.Height+31)>>5)];
        // Market changes usually affect only a few cells. Size from the
        // previous layout without sharing or mutating its contents.
        if(prior?.m==m){
            for(int i=0;i<gardens.Length;i++)
                if(prior.gardens[i] is {} old)gardens[i]=new(old.Count+4);
        }
        foreach(int k in m.Bridges)Mark(k,ReserveBit);
        foreach(int k in m.Steps)Mark(k,ReserveBit);
        if(world.MeetAt(map) is {Site:>=0} meet&&world.ValidSite(meet.Site)&&world.Area[meet.Site]==map){
            // Public grounds extend to the outer cushions. Clear the same
            // roots for collisions and display, including foreground crowns.
            int radius=(int)Math.Ceiling(World.MeetRadius*32*Math.Sqrt(2));
            Clear(world.Cell(meet.Site),radius+66,radius/2+35,radius/2+77,true);
            if(meet.SideSeats.Count>0&&m.MeetReserve is {} routes){
                // Keep the spokes open between the outer pairs too. Trees
                // beyond the paths, in particular behind the stele, remain.
                int center=world.Cell(meet.Site);
                foreach(int cell in routes)if(m.DistanceSquared(cell,center)>World.MeetPlotLimit)
                    Clear(cell,48,34,72,true);
            }
        }
        foreach(var s in world.Sects.Values)if(world.Area[s.Site]==map){
            courts.Add(new(s,s.Trail,s.Land,s.Land.Revision,s.Claims,s.Claims.Revision));
            foreach(int k in s.Trail)Mark(k,ReserveBit);
            // Keep trunks and foreground crowns out of the turn at the
            // end of a bridge. Use the same clearing for walking and art.
            if(m.Bridges.Count>0)foreach(int deck in s.Trail)if(m.Bridges.Contains(deck)){
                if(BankStreet.Survey(world,m,map,s,deck,frontage) is {} road&&!road.Doors.Any(StreetsByDoor.ContainsKey)){
                    Streets.Add(road);
                    foreach(int k in road.Doors)StreetsByDoor.Add(k,road);
                    foreach(int stop in road.Stops)Clear(stop,35,0,road.Offset,true);
                    int last=road.Lane(m,road.Stops[^1],false);
                    for(int k=road.Lane(m,road.Stops[0],true);k>=last;k-=m.Width-1)Clear(k,38,16,32,true);
                }
                for(int d=0;d<4;d++){
                    int shore=m.Adjacent(deck,d);
                    if(m.OpenGround(shore)&&s.Trail.Contains(shore))Clear(shore,46,12,64,true);
                }
            }
            var t=world.Sites[s.Site];
            if(m.Wild&&world.HasGate(s))Clear(m.CellAt(t.X,t.Y+179),55,12,78,true);
            foreach(var b in s.Footprints){
                var (x,y)=b.Anchor;
                int plot=b.Cell(m,s.Site);
                if(plot<0)continue;
                Clear(plot,b.Kind==Hall.Main?102:54,16,64);
                for(int d=0;d<8;d++)Mark(m.Adjacent(plot,d),ClearBit);
                // Preserve doorways at every angle, including shifted plots.
                Clear(m.CellAt(t.X+x,t.Y+y),b.Kind==Hall.Main?76:43,50,26,true);
                if((b.X,b.Y)!=Sect.Plot(b.Kind,b.Number))Clear(plot,67,0,101,true);
            }
        }
        foreach(var cave in world.Caves.Values)if(world.Area[cave.Site]==map){
            int cell=world.Cell(cave.Site);
            Clear(cell,42,19,134);
            Mark(cell,ReserveBit);
        }
        foreach(var mine in world.Mines.Values)if(world.Area[mine.Site]==map){
            Clear(world.Cell(mine.Site),68,18,64,true);
            if(mine.Mouth>=0)Clear(world.Cell(mine.Mouth),64,16,128,true);
        }
        // Follow the occupied frontage. A pair of stalls should not clear
        // an entire square of forest, and an invitation clears nothing.
        foreach(var fair in world.Fairs)if(fair.Open&&world.Area[fair.Site]==map){
            if(fair.Counters==null){Clear(world.Cell(fair.Site),256,160,194,true);continue;}
            foreach(var pt in fair.Counters){
                int mid=m.CellAt(pt.Bay,pt.Middle);
                Clear(mid,108,pt.North?70:106,pt.North?166:112,true);
            }
        }
        foreach(var gate in world.Gates){
            if(world.Area[gate.A]==map)Clear(world.Cell(gate.A),74,16,64,true);
            if(world.Area[gate.B]==map)Clear(world.Cell(gate.B),74,16,64,true);
        }
        if(world.Realm is {} r&&world.Area[r.Site]==map)Clear(world.Cell(r.Site),84,35,64,true);
        foreach(var s in world.Sects.Values)if(world.Area[s.Site]==map&&s.Buildings.Count>0)
            Court(s,world.Sites[s.Site]);
        foreach(var c in world.Caves.Values)if(world.Area[c.Site]==map){
            PlantHome(world.Sites[c.Site],c);
        }
    }
    void PlantHome(Town t,Cave home){
        Plant(t.X-63,t.Y+4,2,.75f,home:home,level:2);
        Plant(t.X+64,t.Y+8,5,.83f,home:home,level:3);
    }
    internal bool CanAddHome(int cell)=>!frontage.Contains(cell)&&CourtsUnchanged();
    // A new cave reserves one plot and clears a small apron. Share the
    // immutable street survey and untouched storage, never the pages or
    // planting buckets modified here. Existing readers keep their layout.
    internal TreeLayout(TreeLayout old,Town town,int cell,Cave home){
        m=old.m;patchColumns=old.patchColumns;patchCount=old.patchCount;
        StreetsByDoor=old.StreetsByDoor;Streets=old.Streets;frontage=old.frontage;courts=old.courts;
        patches=(ushort[])old.patches.Clone();
        cover.AddRange(old.cover);
        sharedPages=new bool[cover.Count];Array.Fill(sharedPages,true);
        Array.Copy(old.gardens,gardens,gardens.Length);
        void Edit(int k,bool reserve){
            if(!m.OpenGround(k))return;
            int i=Garden(k);
            if(gardens[i] is not {} existing)return;
            if(existing==old.gardens[i])gardens[i]=existing=new(existing);
            // Courts plant before caves. Among caves the lowest site ID
            // gets the spot, regardless of the order of construction.
            if(reserve||existing.TryGetValue(k,out var prior)&&prior.Home is {} c&&c.Site>home.Site)
                existing.Remove(k);
        }
        Edit(cell,true);
        Edit(m.CellAt(town.X-63,town.Y+4),false);
        Edit(m.CellAt(town.X+64,town.Y+8),false);
        Clear(cell,42,19,134);Mark(cell,ReserveBit);
        PlantHome(town,home);
        sharedPages=null;
    }
    void Plant(int x,int y,int species,float scale,Sect? court=null,Cave? home=null,int level=0){
        int cell=m.CellAt(x,y);
        if(!m.OpenGround(cell)||Covered(cell,ReserveBit)||court!=null&&!court.InYard(m,cell))return;
        var garden=gardens[Garden(cell)]??=new();
        if(garden.ContainsKey(cell))return;
        var p=m.Point(cell);
        var at=Root(cell,x>=p.X?1:-1,y>=p.Y?1:-1);
        garden.Add(cell,new(new(at.X,at.Y,scale,species,true),home,level));
        Mark(cell,ClearBit);
    }
    void Court(Sect s,Town t){
        int mid=m.Center(s.Site);
        int beds=s.Count(Hall.Dorm),elders=s.Count(Hall.Elder);
        bool books=s.Has(Hall.Library),fire=s.Has(Hall.Forge),alchemy=s.Has(Hall.Alchemy);
        for(int x=-14;x<=14;x++)for(int y=-14;y<=14;y++){
            int a=(x-y)*32,b=(x+y)*16;
            if(Math.Abs(a)>384||b< -125||b>218)continue;
            int cell=mid+x+m.Width*y;
            if((uint)(mid%m.Width+x)>=m.Width||(uint)cell>=m.Cells.Length||!s.InYard(m,cell))continue;
            int ab=Math.Abs(a),side=a<0?1:2;
            bool rear=a>=0||books,work=a<0?fire:alchemy;
            bool colony=beds>=side&&ab>=76&&ab<=166&&b>=138&&b<=185||
                beds>=side+2&&ab>=185&&ab<=254&&b>=112&&b<=158||
                beds>=side+4&&ab>=270&&ab<=342&&b>=66&&b<=108;
            if(ab<=122&&b<=65||ab<=217&&b<=25&&rear||work&&ab<=220&&b<=115||
                beds>0&&b>=0&&ab<=194||elders>=side&&ab<358&&b<58||
                beds>=side+2&&b>=40||colony)Mark(cell,ClearBit);
        }
        void Add(int group,int x,int y,float scale=1){
            var species=Groves[group];
            int n=species[Mix(x+97*y,s.Site+s.Appearance)%species.Length];
            Plant(t.X+x,t.Y+y,n,scale,s);
        }
        bool gardenCourt=books&&fire&&alchemy;
        if(!gardenCourt&&beds>0){Add(4,18,101,1.02f);Add(0,-73,94,1.02f);}
        foreach(int dir in new[]{-1,1}){
            int first=dir<0?1:2;
            bool rear=dir>0||books,work=dir<0?fire:alchemy;
            if(rear){
                Add(0,dir*103,-58,1.25f);Add(6,dir*193,-64,1.24f);
                if(elders<first){Add(6,dir*240,-22,1.04f);Add(0,dir*244,-54,1.5f);}
            }else{
                Add(4,-121,-28,1.31f);Add(0,-162,-3,1.04f);
                Add(0,-173,-56,1.61f);Add(1,-207,-12,1.32f);
            }
            Add(1,dir*71,-87,1.4f);
            if(work)Add(6,dir*209,17,.83f);else if(rear)Add(4,dir*213,34);
            if(elders>=first){
                Add(4,dir*337,-64,1.06f);Add(1,dir*261,-97,1.43f);Add(1,dir*222,-90,1.5f);
                if(elders>=first+2){Add(0,dir*352,10,1.05f);Add(0,dir*340,-19,1.3f);}
                else Add(6,dir*286,22);
            }
            if(beds<first)continue;
            if(gardenCourt)Add(6,dir*69,128,.81f);
            if(beds>=first+2){
                Add(4,dir*165,110,.84f);Add(0,dir*292,182,1.1f);
                if(beds>=first+4){Add(4,dir*361,68,1.02f);Add(0,dir*240,67,.91f);}
            }else{Add(0,dir*187,153,1.19f);Add(1,dir*189,174,1.1f);}
        }
        foreach(var room in s.Buildings)if(room.Kind==Hall.Dorm&&room.Number>6){
            var (x,y)=room.Anchor;
            Add(6,x+Math.Sign(x)*56,y-30,.97f);
            Clear(room.Cell(m,s.Site),96,32,96);
        }
    }
}

public sealed partial class World {
    readonly record struct TreeCacheKey(Region Map,int Revision,int Land,LayoutStamp Layout,int Mines,int Gates,int MarketRevision,int Realm,int Steps,int Bridges);
    readonly Dictionary<int,(TreeCacheKey Key,TreeLayout Trees)> treeMaps=new();
    TreeCacheKey TreeKey(int map){
        var m=Maps[map];
        return new(m,m.Revision,m.LandVersion,LayoutAt(map,LayoutLayer.Ground),Mines.Count,Gates.Count,m.MarketRevision,
            Realm?.Site??-1,m.Steps.Count,m.Bridges.Count);
    }
    void CaveLevelChanged(int map){
        bool current=treeMaps.TryGetValue(map,out var prior)&&prior.Key==TreeKey(map)&&prior.Trees.CourtsUnchanged();
        StructureChanged(map,through:LayoutLayer.Ground);
        if(current)treeMaps[map]=(TreeKey(map),prior.Trees.AfterLevelChange());
    }
    void CaveOpened(int map,Cave cave,TreeCacheKey before){
        StructureChanged(map,addedHomes:1);
        if(!treeMaps.TryGetValue(map,out var prior)||prior.Key!=before)return;
        var key=TreeKey(map);
        int cell=Cell(cave.Site);
        if(key with {Layout=before.Layout}!=before||!prior.Trees.CanAddHome(cell))return;
        treeMaps[map]=(key,new TreeLayout(prior.Trees,Sites[cave.Site],cell,cave));
    }
    public TreeLayout Trees(int map){
        var key=TreeKey(map);
        if(treeMaps.TryGetValue(map,out var prior)&&prior.Key==key)return prior.Trees;
        var next=new TreeLayout(this,map,prior.Trees);
        treeMaps[map]=(key,next);
        return next;
    }
}
