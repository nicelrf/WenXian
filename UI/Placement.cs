using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    const int PlacementStrokeLimit=100;
    const float PlacementSpacing=24;
    bool placing,stroking;
    int dropSize=1,lastArrival,strokeCount;
    V? lastDropPointer;
    readonly HashSet<int> touched=new();
    readonly List<int> landingCells=new(100);
    readonly HashSet<int> searched=new();
    readonly V[] diamond=new V[4],outline=new V[5];
    void EndStroke(){
        stroking=false;strokeCount=0;lastDropPointer=null;touched.Clear();
    }
    void EndPlacement(){
        EndStroke();placing=false;lastArrival=0;pendingBirth=null;
    }
    void TogglePlacement(){
        if(world.IsGreatWild(current)){EndPlacement();Notice("山中不生修士，请从人界遁空入山");return;}
        if(placing){EndPlacement();return;}
        selected=following=0;compassOpen=panning=false;toastLife=0;
        placing=true;dropSize=1;EndStroke();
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
        int count=Math.Min(pendingBirth==null?dropSize:1,world.PopulationSlots);
        if(stroking)count=Math.Min(count,PlacementStrokeLimit-strokeCount);
        if(count<=0||!m.OpenGround(cell))return;
        if(stroking&&(touched.Contains(cell)||lastDropPointer is {} last&&
            pointer.DistanceSquaredTo(last)<PlacementSpacing*PlacementSpacing))return;
        landingCells.Add(cell);searched.Add(cell);
        for(int head=0;head<landingCells.Count&&landingCells.Count<count;head++)
            for(int d=0;d<4&&landingCells.Count<count;d++){
                int next=m.Adjacent(landingCells[head],d);
                if(m.OpenGround(next)&&searched.Add(next))landingCells.Add(next);
            }
        if(stroking)landingCells.RemoveAll(touched.Contains);
    }
    string Obstacle(Region m,int cell)=>world.PopulationFull?"已达世界人口上限":
        cell<0?"地图之外":m.Cells[cell] switch{
            0=>"水面无法落脚",3=>"山峰无法落脚",_=>"请选择可落脚的陆地"};
    void PaintPeople(bool first=false){
        if(!OnGround()||strokeCount>=PlacementStrokeLimit)return;
        int cell=HoverCell();
        var m=world.Maps[current];
        if(pendingBirth is {} plan){
            if(!m.OpenGround(cell)||world.PopulationFull){Notice(Obstacle(m,cell));EndStroke();return;}
            string error=world.CheckPlan(plan);
            if(error!=""){Open(Page.Custom);Notice(error);return;}
            int id=world.SpawnAt(current,cell,plan).Id;
            EndPlacement();Select(id);toastLife=0;return;
        }
        // Stamp only at the cursor. A single mouse event may cross hundreds of tiles.
        Footprint(m,cell);
        if(landingCells.Count==0){
            if(first)Notice(Obstacle(m,cell));
            return;
        }
        foreach(int c in landingCells){
            lastArrival=world.SpawnAt(current,c).Id;
            touched.Add(c);
        }
        strokeCount+=landingCells.Count;
        lastDropPointer=pointer;toastLife=0;
    }
    string WorldPopulationText()=>world.UnlimitedPopulation?$"{world.People.Count:N0}  ·  不限":
        $"{world.People.Count:N0}  /  {world.PopulationLimit:N0}";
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
        string hint=pendingBirth!=null?(name==""?"定制一人  ·  点选草地、林地或山谷":Short(name,8)+"  ·  选点"):
            !stroking?$"点放或拖放  ·  每笔限 {PlacementStrokeLimit} 人":
            strokeCount>=PlacementStrokeLimit?$"本笔已满 {PlacementStrokeLimit} 人  ·  松开再投":$"本笔已投 {strokeCount} / {PlacementStrokeLimit} 人";
        T(957,787,hint,16,strokeCount>=PlacementStrokeLimit?jade:mute,247);
        Btn(1210,762,93,37,"看上一位",()=>{
            if(world.Get(lastArrival) is {} a)Select(a.Id);else Notice("本次还没有在世的新修士");
        },5);
        Btn(1313,762,89,37,"完成",EndPlacement,4);
        Panel(992,824,430,60,true);
        bool full=world.PopulationFull;
        T(1018,856,"世界人口",16,mute,101);
        T(1394,857,WorldPopulationText(),21,full?red:jade,250,2,true);
        if(!world.UnlimitedPopulation){
            Fill(1018,868,376,4,new Color(mute,.21f));
            if(world.People.Count>0)Fill(1018,868,Math.Clamp(376f*world.People.Count/world.PopulationLimit,2f,376f),4,full?red:jade);
        }
        if(!OnGround()||panning)return;
        int cell=HoverCell();Footprint(m,cell);
        bool ok=landingCells.Count>0;
        if(stroking&&!ok&&m.OpenGround(cell)&&!full)return;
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
