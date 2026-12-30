namespace WenXian.Sim;

// World geography is independent of both terrain generation and actor RNG.
// Index 0 is the central plain. North is up on the world chart.
public static class Compass
{
    static readonly (int X,int Y,string Label)[] slots=[
        (0,0,"中"),(0,-1,"北"),(1,-1,"东北"),(1,0,"东"),(1,1,"东南"),
        (0,1,"南"),(-1,1,"西南"),(-1,0,"西"),(-1,-1,"西北")];
    public static (int X,int Y,string Label) At(int bearing)=>slots[bearing];
    public static bool Cardinal(int bearing)=>bearing is 1 or 3 or 5 or 7;
    public static int[] Arrange(int seed,int humans,bool greatWild=false){
        if(humans is <1 or >5)throw new InvalidDataException("人界数量须在 1 至 5 之间");
        int[] order=[0,1,3,5,7,2,4,6,8];
        var rng=new Random(unchecked(seed^0x52b4951));
        for(int i=1;i<5;i++){
            int j=rng.Next(i,5);
            (order[i],order[j])=(order[j],order[i]);
        }
        if(greatWild&&humans==5)order[5]=order[rng.Next(5,order.Length)];
        return order[..(humans+(greatWild?1:0))];
    }
}

public sealed partial class World
{
    public int[] Bearings=[];
    public string Direction(int map)=>Compass.At(Bearings[map]).Label;

    // This is a one-time player action at creation. Rebuilding paths, loading
    // a save or deleting a gate must never recreate a previously chosen pair.
    void LinkAtCreation(){
        var rng=new Random(unchecked(Seed^0x1734bb7d));
        int hub=Array.FindIndex(Maps,m=>m.Habitable>0);
        if(hub<0)return;
        int PickSite(int i)=>Locate(i,Maps[i].FindLand(rng.Next(Maps[i].Cells.Length)));
        for(int i=hub+1;i<Maps.Length;i++){
            if(Maps[i].Habitable==0)continue;
            Gates.Add(new(++GateSeq,PickSite(hub),PickSite(i)));
        }
        if(Gates.Count>0)Connect();
    }

    // Local positions span half a compass step, leaving sea between neighbors.
    // A common scale keeps a 48-cell import comparable to a 5000-cell map.
    (double X,double Y) WorldPoint(int site){
        int id=Area[site];var m=Maps[id];
        return WorldPoint(id,m.Center(site));
    }
    (double X,double Y) WorldPoint(int id,int c){
        var m=Maps[id];var slot=Compass.At(Bearings[id]);
        return (slot.X+.5*((c%m.Width+.5)/m.Width-.5),slot.Y+.5*((c/m.Width+.5)/m.Height-.5));
    }
    double[,] distances=new double[0,0];
    void PrepareDistances(){
        int n=Sites.Count;
        distances=new double[n,n];
        for(int i=0;i<n;i++){
            var p=WorldPoint(i);
            for(int j=0;j<i;j++){
                var q=WorldPoint(j);
                double dx=p.X-q.X,dy=p.Y-q.Y;
                distances[i,j]=distances[j,i]=Math.Sqrt(dx*dx+dy*dy);
            }
        }
    }
    public int Distance(int from,int to){
        if(!Wild)return (int)Math.Ceiling(C("gap")*distances[from,to]);
        if(Area[from]==Area[to])return (int)Math.Ceiling(SpanLength(Cell(from),Cell(to),Maps[Area[from]].Width));
        return FlightDistance(from,Area[to],Cell(to));
    }
    int FlightDistance(int from,int map,int cell)=>FlightDistance(Area[from],Cell(from),map,cell);
    int FlightDistance(int origin,int start,int map,int cell){
        var p=WorldPoint(origin,start);var q=WorldPoint(map,cell);
        return (int)Math.Ceiling(C("gap")*Math.Sqrt(Math.Pow(p.X-q.X,2)+Math.Pow(p.Y-q.Y,2)));
    }
}
