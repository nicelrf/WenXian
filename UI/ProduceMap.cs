using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    int produceMark=-1,produceMarkMap=-1;
    readonly List<ProduceSpot> mapProduce=[],pinProduce=[];
    void GoToProduce(ProduceSpot h){
        Open(Page.Game);following=0;
        if(current!=h.Map)SwitchMap(h.Map);
        var point=world.Maps[current].Point(h.Cell);
        zoom=2.1f;camera=new(point.X+(Inspecting?TrackOffset/zoom:0),point.Y-16);
        produceMark=h.Cell;produceMarkMap=h.Map;showResources=true;
        toastLife=0;
    }
    bool SupplyPin(Region m,int cell,int stride,List<Rect2> taken){
        world.NearbyProduce(current,cell,Math.Min(7,stride/2),pinProduce,false,true);
        if(pinProduce.Count==0)return false;
        var h=pinProduce[0];
        foreach(var other in pinProduce)if(other.Distance2<h.Distance2)h=other;
        var pos=CellScreen(m,h.Cell);
        if(OverlapsLabel(taken,new Rect2(pos-V.One*23,V.One*46)))return false;
        var pin=AddPin(MapSign.Produce,h.Cell,pos);
        pin.Supply=h;
        DrawPin(pin,m,taken,32);
        return true;
    }
    void DrawMapProduce(Region m){
        mapProduce.Clear();
        if(!live||view!=Page.Game||placing||zoom<(showResources?.55f:1.35f))return;
        world.NearbyProduce(current,HerbCenter(m,camera),Math.Min(78,(int)(38/zoom)+4),mapProduce,false,true);
        DrawProduceSprites(m,false);
    }
    void DrawProduceSprites(Region m,bool tracks){
        if(mapProduce.Count==0)return;
        produceBatch.Begin(GetCanvasItem(),ProduceAtlas());
        float scale=Math.Min(3,zoom);
        foreach(var h in mapProduce){
            if(HideTracks(h.Kind)!=tracks)continue;
            var pos=CellScreen(m,h.Cell);
            if(pos.X< -34||pos.X>1474||pos.Y<0||pos.Y>960)continue;
            if(showResources&&current==produceMarkMap&&h.Cell==produceMark)GroundRing(pos,15*zoom,gold,2);
            int slot=h.Kind==ProduceKind.Grass?GrassSlot((int)(Mix(h.Cell,m.Seed)%GrassVariants)):(int)h.Kind;
            produceBatch.Draw(produceSprites[slot],pos,scale,Colors.White);
        }
        produceBatch.Flush();
    }
    static string ProduceUnit(int supply)=>supply==2?"张":supply==4?"支":"份";
    string ProduceWait(ProduceKind kind){
        int ticks=world.ProduceTime(kind);
        return ticks==World.Month?"一月":ticks==World.Month/2?"半月":ticks+"刻";
    }
    string ReedClue(ProduceSpot h)=>h.Kind!=ProduceKind.Reed?"":
        h.Ripe+World.Month<=world.Tick?"留苇已满一月，附近更易有灯喉蟾。":"成熟的青苇保留一月，更易引来灯喉蟾。";
    void ProduceHint(ProduceSpot h,bool far){
        string detail=h.Ready(world.Tick)?$"{h.Action} · {ProduceWait(h.Kind)}得{World.SupplyNames[h.Supply]} {h.Yield} {ProduceUnit(h.Supply)}":
            Lore.Date(h.Ripe)+" 后再来";
        string mode=world.PossessedId==0?"双击":"按住 Alt 双击";
        Hint(h.Habitat,detail+$"\n采后约 {h.Months} 个月再生。"+ReedClue(h)+"\n"+mode+(far?"近看产地":"查看物产和安排采制"));
    }
    void HoverHideTracks(Region m,List<Rect2> taken){
        if(overPin||GuidingDodge||compassOpen||!OverMap||pointer.Y is <=90 or >=800||InToolStrip(pointer))return;
        float scale=Math.Min(3,zoom);
        V reach=new(Math.Max(10,9*scale),Math.Max(8,5*scale));
        foreach(var h in mapProduce){
            if(!HideTracks(h.Kind))continue;
            var center=CellScreen(m,h.Cell)-V.Down*(2*scale);
            var box=new Rect2(center-reach,reach*2);
            if(!box.HasPoint(pointer)||OverlapsLabel(taken,box))continue;
            Hit(box.Position.X,box.Position.Y,box.Size.X,box.Size.Y,()=>OpenProduce(mark:h.Cell,choice:h.Supply));
            overPin=true;
            ProduceHint(h,false);
            return;
        }
    }
    void ProduceLabels(Region m,List<Rect2> taken){
        if(!showResources||zoom<.55f)return;
        // Give the marked point first choice of label position. Every marker
        // is anchored on the actual cell, even if the canopy hides the sprite.
        int marked=produceMarkMap==current&&produceMark>=0?mapProduce.FindIndex(h=>h.Cell==produceMark):-1;
        if(marked>=0)ProduceLabel(m,mapProduce[marked],taken,true);
        else if(produceMarkMap==current&&produceMark>=0&&produceMark<m.Cells.Length){
            world.NearbyProduce(current,produceMark,0,pinProduce);
            if(pinProduce.Count==1)ProduceLabel(m,pinProduce[0],taken,true);
        }
        for(int i=0;i<mapProduce.Count;i++)if(i!=marked)ProduceLabel(m,mapProduce[i],taken,false);
    }
    void ProduceLabel(Region m,ProduceSpot h,List<Rect2> taken,bool marked){
        V pos=CellScreen(m,h.Cell);
        if(pos.Y<110||pos.Y>802||pos.X<47||pos.X>1393||world.PossessedId!=0&&pos.Y>614&&pos.X<925&&!CompactControl)return;
        int w=marked?124:88;
        float x=pos.X-w*.5f,y=pos.Y-22*Math.Min(3,zoom)-28;
        if(y<90||x<0||x+w>1440)return;
        var box=new Rect2(x,y,w,24);
        if(OverlapsLabel(taken,box))return;
        taken.Add(box);
        bool hot=Hit(x,y,w,24,()=>OpenProduce(mark:h.Cell,choice:h.Supply));
        Fill(x,y,w,24,hot?jade:new Color("172c2ce9"));
        if(marked)Border(x,y,w,24,gold);
        string name=h.Ready(world.Tick)?World.SupplyNames[h.Supply]:"休养中";
        if(marked)T(pos.X,y+18,h.Habitat+" · "+name,15,gold,w-5,1);
        else{
            ProducePlate(h.Kind,new V(x+15,y+10),27);
            T(x+54,y+18,name,15,white,54,1);
        }
        if(hot)ProduceHint(h,false);
    }
}
