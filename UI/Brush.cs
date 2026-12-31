using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    TerrainBrush? terrainBrush;
    bool brushDirty;
    int toolIndex=1,sizeIndex=2;
    static readonly int[] diameters=[1,3,5,9,17,33,65,129];
    static readonly string[] toolNames=["水域","草地","林地","山峰","山谷","还原"];
    static readonly string[] toolHints=["开河挖湖，阻断陆路","铺设可通行的草地","种下可通行的山林","堆起阻断陆路的山峰","开出可步行的山谷","刷回开笔前的地貌"];
    static readonly Color[] toolColors=[new("60dfe7"),new("bbdf72"),new("57c698"),new("aab9ad"),new("c0b997"),new("ffdb94")];
    int oreGrade=-1,oreSize=-1;bool placeMine;
    static readonly string[] diameterLabels=Array.ConvertAll(diameters,x=>x.ToString());
    static readonly string[] brushHints=diameters.SelectMany(d=>toolHints.Select(h=>$"笔径 {d} 格   ·   {h}")).ToArray();
    static readonly string[] hoverHints=toolNames.Select((name,i)=>name+"   ·   "+toolHints[i]).ToArray();
    Action[]? brushTools,brushSizes;
    Action? brushOverview,brushBack,brushNext,brushCancel,brushApply,brushOre;
    Func<int,V>? brushPoint;
    string brushDimensions="",brushZoom="",brushChanges="";
    int lastChangeCount=-1;
    float lastBrushZoom;
    void BindBrush(){
        // Reuse these callbacks across frames and sessions without retaining a draft.
        brushTools=Enumerable.Range(0,toolNames.Length).Select(i=>(Action)(()=>{placeMine=false;toolIndex=i;})).ToArray();
        brushSizes=Enumerable.Range(0,diameters.Length).Select(i=>(Action)(()=>sizeIndex=i)).ToArray();
        brushOverview=()=>SwitchMap(current);brushBack=()=>UndoBrush(false);brushNext=()=>UndoBrush(true);
        brushCancel=CancelBrush;brushApply=ApplyBrush;brushOre=()=>placeMine=!placeMine;
        brushPoint=k=>CellScreen(terrainBrush!.Draft,k);
    }
    Ground? BrushTool=>toolIndex==toolNames.Length-1?null:(Ground)toolIndex;
    int BrushRadius=>placeMine?0:diameters[sizeIndex]/2;
    bool OnCanvas=>view==Page.Brush&&pointer.X>=ViewLeft&&pointer.X<ViewRight&&pointer.Y>=88&&pointer.Y<760;
    void BeginBrush(){
        if(world.IsGreatWild(current)){Notice("兽巢依山川而生，大山不开放地貌修改");return;}
        terrainBrush=new TerrainBrush(world,current);
        terrainBrush.TileChanged=MarkFieldPage;
        pendingPages.Clear();editedPages.Clear();
        if(brushTools==null)BindBrush();
        brushDimensions=$"{terrainBrush.Draft.Width} × {terrainBrush.Draft.Height}";
        selected=following=0;panning=false;toastLife=0;
        Open(Page.Brush);hits.Clear();
    }
    void CloseBrush(){
        if(fieldRegion==terrainBrush!.Draft){
            fieldRegion=world.Maps[current];
            UpdateFieldPages(fieldRegion,editedPages);
            fieldRoads=fieldRegion.Revision;
        }
        frozenBrush=terrainBrush=null;brushDirty=panning=false;
        pendingPages.Clear();editedPages.Clear();
        Open(Page.Game);hits.Clear();toastLife=0;
    }
    void CancelBrush(){
        if(placingMeet){FinishMeetPlacement();return;}
        terrainBrush!.End();panning=false;toastLife=0;
        if(terrainBrush.Changed==0)CloseBrush();
        else Ask($"放弃本次涂画的 {terrainBrush.Changed:N0} 格地貌，恢复开笔前的山河？",CloseBrush);
    }
    void ApplyBrush(){
        if(placingMeet){AcceptMeetPlacement();return;}
        var session=terrainBrush!;
        session.End();panning=false;
        if(session.Changed==0){CloseBrush();return;}
        try{
            var previousMap=world.Maps[current];
            RunMapJob(previousMap.Cells.Length,"重勘道路",()=>world.PrepareReshape(current,session.Draft.Cells,session.Additions),commit=>{
                commit();
                // The survey can also cut valley floors around mines outside
                // the stroke. Rebuild the committed field from that result.
                if(fieldRegion==previousMap||fieldRegion==session.Draft)ReleaseMapField();
                CloseBrush();
                Notice($"已修改 {session.Changed:N0} 格地貌   ·   陆路已更新");
            });
        }catch(InvalidDataException e){
            Notice(e.Message+"   ·   可撤销或用还原笔修正");
        }
    }
    void BrushStroke(){
        if(placingMeet){PickMeetCell();return;}
        var b=terrainBrush!;
        if(!OnCanvas){b.BreakLine();return;}
        int cell=HoverCell();
        if(placeMine?b.PlaceOre(cell,oreGrade,oreSize):b.Stroke(cell,BrushRadius,BrushTool)){
            brushDirty=true;toastLife=0;QueueRedraw();
        }
    }
    void ChangeDiameter(int delta){
        if(placingMeet)return;
        sizeIndex=Math.Clamp(sizeIndex+delta,0,diameters.Length-1);
    }
    void UndoBrush(bool redo){
        if(terrainBrush!.Undo(redo)){brushDirty=true;toastLife=0;}
    }
    void BrushKey(InputEventKey k){
        if(placingMeet){
            if(k.Keycode==Key.Home)SwitchMap(current);
            if(k.Keycode is Key.Enter or Key.KpEnter)AcceptMeetPlacement();
            return;
        }
        if(k.CtrlPressed&&k.Keycode==Key.Z)UndoBrush(k.ShiftPressed);
        else if(k.CtrlPressed&&k.Keycode==Key.Y)UndoBrush(true);
        else if(k.Keycode is Key.B or Key.Enter or Key.KpEnter)ApplyBrush();
        else if(k.Keycode==Key.Home){terrainBrush!.End();SwitchMap(current);}
        else if(k.Keycode>=Key.Key1&&k.Keycode<=Key.Key6){
            terrainBrush!.End();placeMine=false;toolIndex=(int)k.Keycode-(int)Key.Key1;
        }else if(k.Keycode is Key.F5 or Key.F9)Notice("请先完成或取消地形修改，再存档或读档");
    }

    readonly List<V> rim=new(600);
    static readonly Color reserveColor=new("ff846b");
    void BrushCursor(Region m){
        var dx=new V(32*zoom,0);var dy=new V(0,16*zoom);
        // Show the editable shoreline limit even where the field fades into the sea.
        var north=CellScreen(m,0)-dy;var south=CellScreen(m,m.Cells.Length-1)+dy;
        var west=CellScreen(m,m.Cells.Length-m.Width)-dx;var east=CellScreen(m,m.Width-1)+dx;
        var edge=new Color("d1ecda85");
        // At maximum zoom the uncut rim can run for half a million pixels.
        void BorderSegment(V a,V b){
            if(a.X>=ViewRight||b.X<=ViewLeft||Math.Max(a.Y,b.Y)<ViewTop||Math.Min(a.Y,b.Y)>ViewBottom)return;
            V slope=(b-a)/(b.X-a.X);
            DrawDashedLine(a+slope*Math.Max(0,ViewLeft-a.X),b-slope*Math.Max(0,b.X-ViewRight),edge,1.5f,9);
        }
        BorderSegment(west,north);BorderSegment(north,east);
        BorderSegment(west,south);BorderSegment(south,east);
        int cell=OnCanvas&&!panning?HoverCell():-1;
        if(cell<0)return;
        var tone=placeMine?gold:toolColors[toolIndex];
        var tint=new Color(tone,terrainBrush!.Drawing?.09f:.27f);
        // Join neighboring row ends into an exact outline of the painted cells.
        rim.Clear();
        void Edge(V a,V b){if(a!=b){rim.Add(a);rim.Add(b);}}
        V prevLeft=default,prevRight=default;
        foreach(var (left,right) in TerrainBrush.Rows(m,cell,BrushRadius)){
            V l=CellScreen(m,left),r=CellScreen(m,right);
            diamond[0]=l-dy;diamond[1]=r+dx;diamond[2]=r+dy;diamond[3]=l-dx;
            DrawColoredPolygon(diamond,tint);
            if(rim.Count==0)Edge(l-dy,r+dx);
            else {Edge(prevLeft,l-dy);Edge(prevRight,r+dx);}
            Edge(l-dy,l-dx);Edge(r+dx,r+dy);
            prevLeft=l-dx;prevRight=r+dy;
        }
        Edge(prevLeft,prevRight);
        var points=System.Runtime.InteropServices.CollectionsMarshal.AsSpan(rim);
        DrawMultiline(points,dark,4);DrawMultiline(points,white,1.8f);
        var center=CellScreen(m,cell);
        if(32*zoom*(BrushRadius+1)<10)GroundRing(center,12,white,1.5f);
        DrawCircle(center,3.5f,dark);DrawCircle(center,2.3f,tone);
    }

    // Use the same pixel trees, peaks and grasses as the live map.
    void Swatch(V v,int tool){
        Color top=toolColors[tool];
        var x=new V(23,0);var y=new V(0,10);
        void Tile(V p,Color c){
            diamond[0]=p-x;diamond[1]=p-y;diamond[2]=p+x;diamond[3]=p+y;
            DrawColoredPolygon(diamond,c);
        }
        void Sprite(PixelArt.Sprite s,float dx,float height){
            var size=s.Size*(height/s.Size.Y);
            DrawTextureRectRegion(art.Atlas,new Rect2(v+new V(dx-size.X/2,1-height),size),
                s.Region);
        }
        Tile(v+new V(0,5),top.Darkened(.55f));Tile(v,top.Darkened(.12f));
        switch(tool){
            case 0:
                for(int i=-1;i<=1;i++)Line(v.X-7+i*5,v.Y+3*i,10,white);
                break;
            case 1:Sprite(art.Grass[2],-5,15);Sprite(art.Grass[8],6,11);break;
            case 2:Sprite(art.Trees[3],-6,29);Sprite(art.Trees[1],7,22);break;
            case 3:Sprite(art.Peaks[2],0,32);break;
            case 4:
                Sprite(art.Peaks[1],-11,18);
                Sprite(art.Peaks[4],11,22);
                Sprite(art.ShoreRocks[3],-3,5);
                break;
            case 5:
                V p=v-new V(0,8);
                var arrow=toolIndex==5?dark:white;
                DrawArc(p,10,-Mathf.Pi*.86f,Mathf.Pi*.65f,24,arrow,3,true);
                DrawPolyline(stackalloc V[]{p+new V(-10,-12),p+new V(-10,-3),p+new V(-1,-3)},arrow,3,true);
                break;
        }
    }
    void BrushHud(){
        if(placingMeet){MeetPlacementHud();return;}
        var edit=terrainBrush!;
        var m=edit.Draft;
        BrushCursor(m);
        int losses=0;
        bool lostVenue=false;
        bool noOreSite=false;
        if(m.Wild){
            foreach(var d in edit.Additions)MarkOre(d,brushPoint!);
            if(placeMine&&OnCanvas&&HoverCell()>=0){
                if(edit.Prospect(HoverCell(),oreGrade,oreSize) is {} d)MarkOre(d,brushPoint!);
                else noOreSite=true;
            }
            foreach(int c in world.Maps[current].OccupiedPlots){
                bool venue=world.Maps[current].MeetReserve?.Contains(c)==true;
                if(venue?m.OpenGround(c):m.Cells[c]!=0)continue;
                if(venue)lostVenue=true;else losses++;
                GroundRing(CellScreen(m,c),Math.Max(9,zoom*22),red,3);
            }
        }
        Panel(18,15,1404,68,true);
        SealText(40,60,"地形画笔",29,jade);
        T(181,55,m.Name,20,ink,85,0,true);
        T(268,55,brushDimensions,16,mute,135);
        Fill(403,34,1,30,new Color(mute,.4f));
        Fill(421,40,4,17,jade);Fill(430,40,4,17,jade);
        T(446,55,"已暂停",16,jade);
        if(lastChangeCount!=edit.Changed){lastChangeCount=edit.Changed;brushChanges=$"已改 {edit.Changed:N0} 格";}
        if(lastBrushZoom!=zoom){lastBrushZoom=zoom;brushZoom=$"{zoom*100:0.#}%";}
        T(534,56,brushChanges,18,edit.Changed>0?jade:ink,171);
        T(786,56,brushZoom,16,mute,81,2);
        Btn(806,30,82,38,"全景",brushOverview!,5);
        void History(int x,string label,bool forward,bool enabled){
            if(enabled)Btn(x,30,122,38,label,forward?brushNext!:brushBack!,5);
            else {Border(x,30,122,38,new Color(mute,.22f));T(x+61,55,label,16,new Color(mute,.6f),115,1);}
        }
        History(902,"撤销  Ctrl Z",false,edit.CanUndo);
        History(1034,"重做  Ctrl Y",true,edit.CanRedo);
        Btn(1177,30,89,38,"取消",brushCancel!,5);
        Btn(1277,30,119,38,"完成",brushApply!,losses>0||lostVenue?2:4,18);
        Panel(18,763,1404,121,true);
        string hint=placeMine?"单击放置，白圈为洞口":brushHints[sizeIndex*toolHints.Length+toolIndex];
        for(int i=0;i<toolNames.Length;i++){
            int x=38+i*129;
            bool hot=Hit(x,779,122,56,brushTools![i]),active=!placeMine&&i==toolIndex;
            if(hot)hint=hoverHints[i];
            SoftBox(x,779,122,55,active?celadon:new Color(mute,hot?.14f:.035f),16);
            Swatch(new V(x+29,814),i);
            T(x+56,814,toolNames[i],20,active?jade:ink,54,0,true);
            T(x+105,802,(i+1).ToString(),14,active?jade:mute);
        }
        Fill(815,780,1,54,new Color(mute,.34f));
        if(!placeMine){
            T(835,814,"笔径",19,jade,-1,0,true);
            for(int i=0;i<diameters.Length;i++){
                Btn(891+64*i,786,57,42,diameterLabels[i],brushSizes![i],sizeIndex==i?4:5,17);
            }
        }else{
            T(842,814,"矿山",21,jade,-1,0,true);
            T(915,813,"白圈为洞口，完成后沿山谷留出两格宽的路",17,ink,478);
        }
        if(m.Wild){
            Btn(391,841,131,35,placeMine?"结束放矿":"放置矿山",brushOre!,placeMine?4:5);
            OreOptions(534,841);
        }
        T(41,865,hint,16,jade,338);
        string status=losses>0?$"完成后将淹毁 {losses} 处建筑或洞府":
            OnCanvas&&HoverCell()<0?"地图之外，请在虚线内涂画":noOreSite?"此处无法放矿，请选山脚能留出双向谷路的位置":
            placeMine?$"本次新增 {edit.Additions.Count} 座   ·   完成后重勘陆路":"Ctrl + 滚轮调笔径   ·   中键拖动   ·   右键完成";
        if(lostVenue)status=(world.MeetOpen(current)?"会址将损毁，本届大会取消":"会址将损毁，下届重新选址")+
            (losses>0?$"，另淹毁 {losses} 处建筑或洞府":"");
        T(1395,865,status,16,losses>0||noOreSite||lostVenue?red:mute,514,2);
    }
}
