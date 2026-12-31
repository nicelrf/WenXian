using System.Text.Json.Serialization;

namespace WenXian.Sim;

public enum Ground : byte { Sea, Grass, Wood, Peak, Valley }
public enum Way { Road, RetiredShip, Gate, Flight, Field, Escape, Sword, Boat }
public record Gate(int Id,int A,int B);
public record Crossing(long Id,int Person,int From,int To,Way Mode,long Start,long Due,int GateId,int Distance)
{
    public long End=-1;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int GeoStart,GeoEnd;
    public string Name="";
    public int Sect;
    public string Result="";
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public PilotFlight? BorderPilot;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public RealmFlight? Route;
}

// Wild maps use row-major terrain cells and only record locations that are actually visited.
public sealed partial class Region
{
    public const int MinSize=48,MaxSize=5000;
    public const int DefaultSize=512;
    public static IReadOnlyList<(string Name,int Side)> Sizes {get;}=
        [("一隅",128),("洞天",DefaultSize),("山河",1000),("九州",2500),("大千",MaxSize)];
    // A batch of maps reuses the same scratch space. Never retain a rented
    // array in a draft or iterate beyond the logical number of cells.
    readonly ref struct Scratch<T>
    {
        public readonly T[] Data;
        public Scratch(int count,bool clear=false){
            Data=System.Buffers.ArrayPool<T>.Shared.Rent(count);
            if(clear)Data.AsSpan(0,count).Clear();
        }
        public void Dispose()=>System.Buffers.ArrayPool<T>.Shared.Return(Data);
    }
    public static readonly string[] Titles=["中州","云海界","赤霞界","北辰界","霜华界"];
    public int Width,Height,Seed,Revision;
    public HashSet<int> SuppressedTrees=[];
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SortedDictionary<int,long>? FelledTrees;
    [JsonIgnore] public int ForestRevision;
    public string Name="";
    public byte[] Cells=[];
    public bool Imported,Wild;
    public long Seasons;
    public int Harvest;
    [JsonIgnore] public int Habitable;
    public Region Copy()=>new(){Name=Name,Width=Width,Height=Height,Seed=Seed,Revision=Revision,
        Wild=Wild,AuraBase=AuraBase,SuppressedTrees=[..SuppressedTrees],ForestRevision=ForestRevision,
        FelledTrees=FelledTrees==null?null:new(FelledTrees),Steps=[..Steps],Bridges=[..Bridges],Manual=[..Manual],Cells=(byte[])Cells.Clone(),Imported=Imported,Seasons=Seasons,Harvest=Harvest,Habitable=Habitable};
    public static void Dimensions(int w,int h){
        if(w is <MinSize or >MaxSize||h is <MinSize or >MaxSize)
            throw new InvalidDataException($"每边须为 {MinSize}–{MaxSize} 格");
    }
    public static Region Generate(int seed,int id,int width,int height,int sea=-1,byte[]? pixels=null,int roughness=-1,int forest=-1,int mountains=-1){
        Dimensions(width,height);
        var m=new Region{Wild=true,Name=Titles[id],Width=width,Height=height,Seed=unchecked(seed+104729*id),Imported=pixels!=null};
        if(pixels!=null){
            if(pixels.Length!=width*height||pixels.Any(x=>x>(byte)Ground.Valley))throw new InvalidDataException("地貌数据无效");
            m.Cells=(byte[])pixels.Clone();
        }else m.Sculpt(sea,roughness,forest,mountains);
        m.Settle();
        return m;
    }
    public static byte Classify(byte r,byte g,byte b,byte alpha=255){
        if(alpha<110||b>r+12&&b>=g-12||g>r+25&&b>r+22&&b>g-37)return 0;
        if(g>r+6&&g>b+5)return 2;
        return (byte)(Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))<24&&r>110?3:1);
    }
    public static bool IsOpen(byte tile)=>tile is (byte)Ground.Grass or (byte)Ground.Wood or (byte)Ground.Valley;
    public bool Land(int cell)=>(uint)cell<Cells.Length&&(IsOpen(Cells[cell])||Steps.Contains(cell));
    // The few steps between a resting spot and the gate are a straight
    // interpolation. Only scatter within a clear patch around the gate.
    internal bool ClearPatch(int from,int to){
        int left=Math.Min(from%Width,to%Width),right=Math.Max(from%Width,to%Width);
        int top=Math.Min(from/Width,to/Width),bottom=Math.Max(from/Width,to/Width);
        for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++)if(!Land(y*Width+x))return false;
        return true;
    }
    public (int X,int Y) Point(int cell){
        int x=cell%Width,y=cell/Width;
        return (32*(x-y)-16*(Width-Height),16*(x+y)-8*(Width+Height-2));
    }
    // Opposite edges are paired (side ^ 1). A diagonal needs clearance
    // on BOTH sides of the corner.
    public int Adjacent(int c,int side)=>side switch{
        0=>c%Width>0?c-1:-1,1=>c%Width<Width-1?c+1:-1,
        2=>c>=Width?c-Width:-1,3=>c+Width<Cells.Length?c+Width:-1,
        4=>c>=Width&&c%Width>0?c-Width-1:-1,
        5=>c+Width<Cells.Length&&c%Width<Width-1?c+Width+1:-1,
        6=>c+Width<Cells.Length&&c%Width>0?c+Width-1:-1,
        7=>c>=Width&&c%Width<Width-1?c-Width+1:-1,
        _=>-1};
    internal int Step(int c,int side){
        int n=Adjacent(c,side);
        if(side<4||n<0)return n;
        int x=c+((side&1)==0?-1:1),y=n+c-x;
        return (Land(x)&&Land(y))?n:-1;
    }
    public int DistanceSquared(int a,int b){
        int x=a%Width-b%Width,y=a/Width-b/Width;
        return x*x+y*y;
    }
    public void Settle(){
        Habitable=Cells.Count(IsOpen);
        AuraBase=[];
    }
    public int CellAt(double x,double y){
        int u=(int)Math.Floor(x/64+y/32+Width*.5),v=(int)Math.Floor(y/32-x/64+Height*.5);
        return (uint)u<Width&&(uint)v<Height?u+v*Width:-1;
    }
    public void PrepareTerrain(){
        if(!Wild)throw new InvalidDataException("地图必须使用当前山野地形");
        Dimensions(Width,Height);
        if(Cells.Length!=Width*Height)throw new InvalidDataException("地貌数据长度异常");
        Habitable=0;
        foreach(byte cell in Cells){
            if(cell>(byte)Ground.Valley)throw new InvalidDataException("地貌数据无效");
            if(IsOpen(cell))Habitable++;
        }
        PrepareWild();
    }
}
