using System.Text.Json.Serialization;
using System.Runtime.CompilerServices;
namespace WenXian.Sim;

// A coordinate is interned on first use. No town, catchment, named landmark or road
// is needed. Identical map/cell pairs always have the same durable address.
public readonly record struct Address(int Map,int Cell);
public sealed partial class Region {
    public double[] AuraBase=[];
    public HashSet<int> Steps=[];
    public List<Deposit> Manual=[];
    [JsonIgnore] internal readonly Dictionary<int,int> Coordinates=new();
    [JsonIgnore] internal readonly Dictionary<int,int> Addresses=new();
    [JsonIgnore] public int Columns=>(Width+15)/16;
    public int Center(int site)=>Coordinates[site];
    public int Zone(int c)=>c%Width/16+c/Width/16*Columns;
    public bool OpenGround(int c)=>(uint)c<Cells.Length&&IsOpen(Cells[c]);
    public int FindLand(int start){
        for(int c=start;c<Cells.Length;c++)if(IsOpen(Cells[c]))return c;
        for(int c=0;c<start;c++)if(IsOpen(Cells[c]))return c;
        return -1;
    }
    int transferVersion=-1,transferCell;
    internal int TransferCell(){
        if(transferVersion!=LandVersion){
            transferCell=Habitable==0?-1:FindLand(Height/2*Width+Width/2);
            transferVersion=LandVersion;
        }
        return transferCell;
    }
    // Connected components are only needed for maps on which people actually travel.
    // Most cells belong to one of the first few continents. Keep a byte
    // per cell (zero is unvisited), with full IDs in sparse pages for the
    // smaller islands discovered later. Fragmented imports have no ID cap.
    byte[]? islands;
    const int IslandPageShift=8,IslandPageSize=1<<IslandPageShift;
    int[]?[]? extraIslands;
    void SetIslandRun(int id,int left,int right){
        if(id<byte.MaxValue){
            Array.Fill(islands!,(byte)id,left,right-left);
            return;
        }
        extraIslands??=new int[(Cells.Length+IslandPageSize-1)>>IslandPageShift][];
        Array.Fill(islands!,byte.MaxValue,left,right-left);
        while(left<right){
            int slot=left&(IslandPageSize-1),take=Math.Min(right-left,IslandPageSize-slot);
            var page=extraIslands[left>>IslandPageShift]??=new int[IslandPageSize];
            Array.Fill(page,id,slot,take);
            left+=take;
        }
    }
    readonly List<int> sizes=[0];
    internal int LandVersion {get;private set;}
    readonly List<LandHabitat> habitats=[default];
    public void ResetLand(){LandVersion++;islands=null;extraIslands=null;sizes.Clear();sizes.Add(0);habitats.Clear();habitats.Add(default);}
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    int Island(int c){
        if(!Land(c))return 0;
        islands??=new byte[Cells.Length];
        int known=islands[c];
        if(known!=0)return known!=byte.MaxValue?known:extraIslands![c>>IslandPageShift]![c&(IslandPageSize-1)];
        // Flood horizontal runs. Only the rows immediately above and below
        // a run can connect to it, with no diagonal or end-of-row wrapping.
        int id=sizes.Count,n=0;
        LandHabitat ecology=default;
        Queue<(int Left,int Right)> pending=new();
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        int MarkRun(int pos){
            int start=pos-pos%Width,end=start+Width,left=pos,right=pos+1;
            while(left>start&&islands[left-1]==0&&Land(left-1))left--;
            while(right<end&&islands[right]==0&&Land(right))right++;
            SetIslandRun(id,left,right);n+=right-left;
            if(Wild&&AuraBase.Length>0)ecology.Scan(this,start,left,right);
            pending.Enqueue((left,right));
            return right;
        }
        [MethodImpl(MethodImplOptions.AggressiveOptimization)]
        void Visit(int left,int right){
            for(int k=left;k<right;)
                if(islands[k]==0&&Land(k))k=MarkRun(k);else k++;
        }
        MarkRun(c);
        while(pending.TryDequeue(out var run)){
            if(run.Left>=Width)Visit(run.Left-Width,run.Right-Width);
            if(run.Left+Width<Cells.Length)Visit(run.Left+Width,run.Right+Width);
        }
        habitats.Add(ecology);sizes.Add(n);return id;
    }
    public int LandSize(int cell)=>sizes[Island(cell)];
    // Parallel passage lookups can read an existing label, never flood
    // an unvisited island. Overflow labels need the full ID comparison.
    internal bool KnownConnection(int a,int b,out bool connected){
        connected=false;
        if(islands==null||islands[a]==0||islands[b]==0)return false;
        int Label(int c)=>islands[c]!=byte.MaxValue?islands[c]:
            extraIslands![c>>IslandPageShift]![c&(IslandPageSize-1)];
        connected=Label(a)==Label(b);
        return true;
    }
    public bool Connected(int a,int b)=>Land(a)&&Land(b)&&
        (KnownConnection(a,b,out bool connected)?connected:Island(a)==Island(b));
    double Unit(int x,int y,int salt){
        ulong z=unchecked((ulong)(uint)Seed+((ulong)(uint)x<<32)+(uint)y+0x9E3779B97F4A7C15UL*(uint)salt);
        z=(z^(z>>30))*0xBF58476D1CE4E5B9UL;
        z=(z^(z>>27))*0x94D049BB133111EBUL;
        return ((z^(z>>31))>>11)/9007199254740992d;
    }
    double NoiseAt(int x,int y,int span){
        int u=x/span,v=y/span;
        static double Smooth(double f)=>f*f*(3-2*f);
        double dx=Smooth(x%span/(double)span),dy=Smooth(y%span/(double)span);
        double Row(int row)=>Unit(u,row,span)*(1-dx)+Unit(u+1,row,span)*dx;
        return Row(v)*(1-dy)+Row(v+1)*dy;
    }
    internal void PrepareWild(){
        Coordinates.Clear();Addresses.Clear();ResetLand();
        int n=Columns*((Height+15)/16);
        if(AuraBase.Length==n)return;
        var weights=new int[n];
        for(int i=0;i<Cells.Length;i++)if(IsOpen(Cells[i]))weights[Zone(i)]++;
        if(Habitable==0)Array.Fill(weights,1);
        double total=weights.Sum(),sum=0;
        AuraBase=new double[n];
        foreach(int i in Enumerable.Range(0,n).OrderBy(i=>.75*NoiseAt(i%Columns,i/Columns,5)+.25*NoiseAt(i%Columns,i/Columns,2))){
            double q=(sum+weights[i]*.5)/total;sum+=weights[i];
            AuraBase[i]=q<=.2?.01+.15*q:q<=.9?.04+5.96*Math.Pow((q-.2)/.7,2):6+40*(q-.9);
        }
    }
    public double Qi(int c,long tick){
        return ZoneQi(Zone(c),(int)(tick/World.Year));
    }
    internal double ZoneQi(int z,int year)=>Math.Min(10,AuraBase[z]*(year==0?1:.9+.2*Unit(z,year,13)));
}
public sealed partial class World {
    public List<Address> Locations=[];
    [JsonIgnore] public bool Wild=>Maps.Length>0&&Maps[0].Wild;
    // Groups rebuilds this in first-occupant order. Direct spawns between
    // snapshots only need to ensure their site is cleared at the next rebuild.
    readonly List<int> occupied=[];
    // Locate appends in ID order and RestoreLocations rebuilds sites in
    // that same order. No region lookup or hash probe for a known site.
    public int Cell(int site)=>Locations[site].Cell;
    public int ActualCell(Actor p){
        int map=OnMap(p);
        if(map<0)return -1;
        var pos=MotionAt(p);return Maps[map].CellAt(pos.X,pos.Y);
    }
    public double Aura(int site)=>Wild?Maps[Area[site]].Qi(Cell(site),Tick):Sites[site].Qi;
    public static double Absorption(double qi)=>qi<=1?qi:1+(qi-1)*.05;
    public int Locate(int map,int cell){
        var m=Maps[map];
        if((uint)cell>=m.Cells.Length)return -1;
        if(m.Addresses.TryGetValue(cell,out int id))return id;
        Locations.Add(new(map,cell));return IndexAddress(map,cell);
    }
    int IndexAddress(int map,int cell){
        int id=Sites.Count;var m=Maps[map];
        if((uint)cell>=m.Cells.Length||!m.Addresses.TryAdd(cell,id))throw new InvalidDataException("野外坐标重复或越界");
        m.Coordinates.Add(id,cell);
        var (x,y)=m.Point(cell);
        string label=CellLabel(map,cell,GeoAt(map,cell)?.Name??"");
        string name=IsGreatWild(map)?label:$"山野({cell%m.Width},{cell/m.Width})";
        Sites.Add(new(name,"野外",x,y,0));Area.Add(map);Local.Add([]);
        places.Add(label);restText.Add("在"+label+"歇脚");
        reachedText.Add("抵"+label);trainingText.Add("借"+label+"的灵气静修");
        return id;
    }
    void RestoreLocations(){
        foreach(var a in Locations)IndexAddress(a.Map,a.Cell);
    }
    int FieldNext(Actor a,int dest){
        if(a.Site==dest)return dest;
        if(Area[a.Site]==Area[dest])
            return SameLand(a.Site,dest)||LocalFlight(a)&&ToSettlement(a,dest).Error==""?dest:-1;
        if(CanFly(a,dest))return dest;
        // Walk or fly to an actual gate before passing through it.
        Queue<(int site,int first)> search=new();search.Enqueue((a.Site,-1));
        HashSet<int> seen=[a.Site];
        while(search.TryDequeue(out var node)){
            foreach(var g in Gates){
                int near=Area[g.A]==Area[node.site]?g.A:g.B,far=near==g.A?g.B:g.A;
                if(Area[near]!=Area[node.site]||seen.Contains(far)||
                    near!=node.site&&!SameLand(node.site,near)&&!(node.site==a.Site&&LocalFlight(a)&&ToSettlement(a,near).Error==""))continue;
                int first=node.first>=0?node.first:near==a.Site?far:near;
                if(far==dest||SameLand(far,dest))return first;
                seen.Add(far);search.Enqueue((far,first));
            }
        }
        return -1;
    }
    public IEnumerable<int> Destinations(int map)=>
        Sects.Keys.Concat(Caves.Keys).Concat(Gates.SelectMany(g=>new[]{g.A,g.B})).Concat(People.Select(p=>p.Site))
            .Where(i=>Area[i]==map).Distinct();
    int ExploreField(Actor a,bool far){
        var m=Maps[Area[a.Site]];
        if(far&&Maps.Length>1&&(a.Rank>=2||Gates.Count>0)&&Chance(CrossingInterest(a))){
            foreach(var g in Gates)foreach(int k in new[]{g.A,g.B})
                if(Area[k]!=Area[a.Site]&&Next(a,k)>=0)return k;
            // A flyer can explore an uninhabited world. Only register an
            // address for the chosen landing, never for rejected candidates.
            if(a.Rank>=2){
                int start=Pick(Maps.Length);
                for(int i=0;i<Maps.Length;i++){
                    int map=(start+i)%Maps.Length;
                    var other=Maps[map];
                    // Mountain visits have their own decision and gate selection.
                    if(map==Area[a.Site]||IsGreatWild(map)||other.Habitable==0)continue;
                    int cell=other.FindLand(Pick(other.Cells.Length));
                    if(cell>=0&&OutingGround(a,map,cell)&&CanReachByFlight(a,map,cell))return Locate(map,cell);
                }
            }
        }
        int origin=Cell(a.Site);
        if(Chance(PersonalChance(a.Goal==1?38:76,50+(a.Values[2]-50)*.2,(100-a.Temper.Curiosity+a.Temper.Prudence)*.5))){
            foreach(var info in a.Sights.Values.OrderByDescending(o=>o.Qi)){
                if(info.Qi<=Aura(a.Site)*1.02)break;
                // A companion can tell us how rich our current clearing used to be.
                // That older reading cannot be a new destination.
                if(info.Map!=Area[a.Site]||info.Cell==origin||!OutingGround(a,info.Map,info.Cell))continue;
                if(m.Connected(origin,info.Cell)||LocalFlight(a)&&Barrier(a,info.Cell).Error=="")return Locate(info.Map,info.Cell);
            }
        }
        int radius=far?Math.Max(12,Math.Min(72,Sense(a)*2)):8;
        for(int i=0;i<20;i++){
            int x=origin%m.Width+Pick(2*radius+1)-radius,y=origin/m.Width+Pick(2*radius+1)-radius;
            if((uint)x>=m.Width||(uint)y>=m.Height)continue;
            int k=y*m.Width+x;
            if(k!=origin&&OutingGround(a,Area[a.Site],k)&&(m.Connected(origin,k)||LocalFlight(a)&&Barrier(a,k).Error==""))return Locate(Area[a.Site],k);
        }
        return -1;
    }
}
