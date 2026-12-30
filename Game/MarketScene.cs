using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    readonly List<V> counterSites=[];
    readonly List<FairCounter> pitches=[];
    readonly Dictionary<int,List<FairCounter>> streets=[];
    void PlaceFairs(){
        counterSites.Clear();pitches.Clear();streets.Clear();
        if(!world.Wild)return;
        foreach(var f in world.Fairs){
            if(!f.Open||world.Area[f.Site]!=current||!world.FairSite(f.Site))continue;
            busySites.Add(f.Site);
            var row=streets[f.Site]=world.CountersFor(f);
            foreach(var at in row){
                if(world.Get(at.Seller) is not {} a||a.Moving||a.Site!=f.Site||a.BusyField||a.Child||
                   a.Encounter!=null||a.Cargo.Count>0||!world.HasFairGoods(a))continue;
                sellers[a.Id]=at;
                counterSites.Add(new(at.X,at.Y));pitches.Add(at);
            }
        }
    }
    // Only visitors already resting at this address can stop to look at
    // goods. Pick a free shoulder beside a table, never the walking lanes.
    bool Browse(Actor a,out V spot,out Facing facing){
        spot=default;facing=a.Facing;
        if(a.Act!=Work.Rest||a.Child||a.Moving||a.BusyField||a.Encounter!=null||a.Cargo.Count!=0||
            a.OnDuty||a.Plan!=null||a.Guardian!=0||world.IndoorAt(a)!=null||!streets.TryGetValue(a.Site,out var row)||row.Count==0)return false;
        uint h=Mix(a.Id,a.Site);
        int start=(int)(h%row.Count);
        if(a.Moment.Kind==Gesture.Trade&&a.Id==a.Moment.Peer&&world.TryMoment(a,out var sale))
            for(int k=0;k<row.Count;k++)if(row[k].Seller==sale.Lead){start=k;break;}
        var m=world.Maps[current];
        for(int j=0;j<row.Count;j++){
            var pt=row[(start+j)%row.Count];
            if(!sellers.ContainsKey(pt.Seller))continue;
            int side=(h&256)==0?1:-1;
            for(int pass=0;pass<2;pass++,side=-side){
                V p=new(pt.X+side*(24+(int)((h>>10)%7)),pt.Middle+(pt.North?1:-1)*(43+(int)((h>>16)%6)));
                if(!Vacant(p)||ObstructsMarket(p,true)||!m.Connected(world.Cell(a.Site),m.CellAt(p.X,p.Y))||
                    !world.GroundClear(current,p.X,p.Y,p.X,p.Y))continue;
                spot=p;facing=Motion.Direction(pt.X-p.X,pt.Y-p.Y);return true;
            }
        }
        return false;
    }
    void StallShadows(){
        if(zoom<.34f)return;
        foreach(var pt in pitches){
            V v=Screen(pt.X,pt.Y);
            if(!VisibleFigure(v))continue;
            V baseAt=v+new V(4*pt.Side,pt.North?-11:11)*PersonSize;
            batch.Draw(art.Shade,baseAt,PersonSize*pt.Size*1.18f,new Godot.Color("30231772"));
        }
    }
    void ClearForecourt(Region m,int cell,int width,int behind,int ahead){
        if((uint)cell>=m.Cells.Length)return;
        int r=(width+2*ahead+63)/64+1;
        for(int y=Math.Max(0,cell/m.Width-r);y<=Math.Min(m.Height-1,cell/m.Width+r);y++)
        for(int x=Math.Max(0,cell%m.Width-r);x<=Math.Min(m.Width-1,cell%m.Width+r);x++){
            int dx=x-cell%m.Width,dy=y-cell/m.Width;
            if(Math.Abs(dx-dy)*32>width||(dx+dy)*16< -behind||(dx+dy)*16>ahead)continue;
            int k=y*m.Width+x;
            if((dx+dy)*16<=64||m.Cells[k]==3)clearedYards.Add(k);
        }
    }
}
