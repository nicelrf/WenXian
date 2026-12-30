using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    bool placing,stroking;
    int dropSize=1,lastCell=-1,lastArrival;
    readonly HashSet<int> touched=new();
    readonly List<int> landingCells=new(100);
    readonly HashSet<int> searched=new();
    readonly V[] diamond=new V[4],outline=new V[5];
    void EndStroke(){
        stroking=false;lastCell=-1;touched.Clear();
    }
    void EndPlacement(){
        EndStroke();placing=false;lastArrival=0;pendingBirth=null;
    }
    void TogglePlacement(){
        if(world.IsGreatWild(current)){EndPlacement();Notice("山中不生修士，请从人界遁空入山");return;}
        if(placing){EndPlacement();return;}
        selected=following=0;compassOpen=panning=false;toastLife=0;
        placing=true;EndStroke();
    }
    bool OnGround(){
        if(compassOpen||pointer.X<ViewLeft||pointer.X>=ViewRight||pointer.Y<86||pointer.Y>=747)return false;
        // Use the current toolbar hitboxes for both the ghost and continuous painting.
        // The toolbar may change when switching between one or several maps.
        for(int i=terrainHitCount;i<hits.Count;i++)if(hits[i].r.HasPoint(pointer))return false;
        return true;
    }
    int HoverCell(){
        var p=camera+(pointer-new V(720,450))/zoom;
        return world.Maps[current].CellAt(p.X,p.Y);
    }
    V CellScreen(Region m,int cell){
        var pt=m.Point(cell);return Screen(pt.X,pt.Y);
    }
    // Both ghost and click use this same flood. No jumping to the next island,
    // no invisible scatter and no simulation RNG in the hover path.
    void Footprint(Region m,int cell){
        landingCells.Clear();searched.Clear();
        int count=Math.Min(dropSize,world.I("population")-world.People.Count);
        if(count<=0||!m.OpenGround(cell))return;
        landingCells.Add(cell);searched.Add(cell);
        for(int head=0;head<landingCells.Count&&landingCells.Count<count;head++)
            for(int d=0;d<4&&landingCells.Count<count;d++){
                int next=m.Adjacent(landingCells[head],d);
                if(m.OpenGround(next)&&searched.Add(next))landingCells.Add(next);
            }
    }
    string Obstacle(Region m,int cell)=>world.People.Count>=world.I("population")?"已达世界人口上限":
        cell<0?"地图之外":m.Cells[cell] switch{
            0=>"水面无法落脚",3=>"山峰无法落脚",_=>"请选择可落脚的陆地"};
    void PaintPeople(){
        if(!OnGround()){lastCell=-1;return;}
        int cell=HoverCell();
        if(cell<0||cell==lastCell){lastCell=cell;return;}
        var m=world.Maps[current];
        // Fill gaps between mouse events even when the cursor crosses many
        // small tiles per frame. Once per cell until the mouse is released.
        if(pendingBirth is {} plan){
            if(!m.OpenGround(cell)||world.People.Count>=world.I("population")){Notice(Obstacle(m,cell));EndStroke();return;}
            string error=world.CheckPlan(plan);
            if(error!=""){Open(Page.Custom);Notice(error);return;}
            int id=world.SpawnAt(current,cell,plan).Id;
            EndPlacement();Select(id);toastLife=0;return;
        }
        int from=lastCell<0?cell:lastCell;
        int dx=cell%m.Width-from%m.Width,dy=cell/m.Width-from/m.Width;
        int steps=Math.Max(1,Math.Max(Math.Abs(dx),Math.Abs(dy)));
        for(int i=1;i<=steps;i++){
            int center=from+(int)Math.Round(i*dx/(double)steps)+m.Width*(int)Math.Round(i*dy/(double)steps);
            if(touched.Contains(center))continue;
            Footprint(m,center);
            if(landingCells.Count==0){
                if(lastCell<0)Notice(Obstacle(m,center));
                continue;
            }
            foreach(int c in landingCells)if(touched.Add(c))lastArrival=world.SpawnAt(current,c).Id;
            toastLife=0;
        }
        lastCell=cell;
    }
    void PlacementHud(){
        var m=world.Maps[current];
        Panel(18,748,1404,65,true);
        SealText(39,790,"投放修士",25,jade);
        Fill(163,762,1,37,new Color(mute,.32f));
        T(187,787,m.Name,20,ink,84,0,true);
        T(277,787,$"在地  {counts[current]:N0} 人",16,mute,128);
        T(462,787,"每次",16,jade,51,2);
        int x=483;
        foreach(int n in new[]{1,5,20,100}){
            Btn(x,762,76,37,n+" 人",()=>{pendingBirth=null;dropSize=n;},pendingBirth==null&&dropSize==n?4:5);x+=84;
        }
        Btn(824,762,113,37,pendingBirth==null?"定制一人":"修改定制",()=>{
            birth=pendingBirth??new();Open(Page.Custom);
        },pendingBirth==null?5:4);
        string name=pendingBirth?.Name.Trim()??"";
        T(957,787,pendingBirth==null?"点放或拖动  ·  随机炼气":name==""?"定制一人  ·  点选草地或林地":Short(name,8)+"  ·  选点",16,mute,247);
        Btn(1210,762,93,37,"看上一位",()=>{
            if(world.Get(lastArrival) is {} a)Select(a.Id);else Notice("本次还没有在世的新修士");
        },5);
        Btn(1313,762,89,37,"完成",EndPlacement,4);
        Panel(992,824,430,60,true);
        int limit=world.I("population"),total=world.People.Count;
        T(1018,856,"世界人口",16,mute,101);
        T(1394,857,$"{total:N0}  /  {limit:N0}",21,total>=limit?red:jade,250,2,true);
        Fill(1018,868,376,4,new Color(mute,.21f));
        if(total>0)Fill(1018,868,Math.Clamp(376f*total/Math.Max(1,limit),2f,376f),4,total>=limit?red:jade);
        if(!OnGround())return;
        int cell=HoverCell();Footprint(m,cell);
        bool ok=landingCells.Count>0;
        string caption=ok?$"{toolNames[m.Cells[cell]]}  {cell%m.Width},{cell/m.Width}   ·   灵气 {m.Qi(cell,world.Tick):F2}   ·   +{landingCells.Count} 人":Obstacle(m,cell);
        Color tone=ok?new Color("fff4a9"):new Color("ff9981");
        if(ok){
            foreach(int c in landingCells){
                var center=CellScreen(m,c);
                if(zoom<.18f)DrawCircle(center,2,tone);
                else{
                    var dx=new V(32*zoom,0);var dy=new V(0,16*zoom);
                    diamond[0]=center-dx;diamond[1]=center-dy;diamond[2]=center+dx;diamond[3]=center+dy;
                    diamond.CopyTo(outline,0);outline[4]=diamond[0];
                    DrawColoredPolygon(diamond,new Color("ffe87a46"));
                    DrawPolyline(outline,tone,1.35f,true);
                }
            }
        }
        var p=cell<0?pointer:CellScreen(m,cell);
        GroundRing(p,Math.Max(10,14*zoom),tone,2.2f);
        if(!ok){
            DrawLine(p-new V(5,5),p+new V(5,5),tone,2);
            DrawLine(p-new V(-5,5),p+new V(-5,5),tone,2);
        }
        float width=Measure(caption,16)+28;
        float cx=Math.Clamp(p.X,15+width/2,1425-width/2),y=p.Y-48-18*zoom;
        if(y<190)y=p.Y+30+14*zoom;
        y=Math.Clamp(y,99,708);
        Frame(cx-width/2,y,width,32);
        T(cx,y+22,caption,16,ok?jade:red,width-8,1);
    }
}
