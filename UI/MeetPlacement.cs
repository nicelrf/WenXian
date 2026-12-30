using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    bool placingMeet;
    int chosenMeetCell=-1,meetHover=-1;
    string meetHoverError="";
    readonly V[] meetOutline=new V[32];

    void BeginMeetPlacement(){
        if(!world.Wild||world.IsGreatWild(current)){Notice("请在人界选择公共会址");return;}
        BeginBrush();
        placingMeet=true;
        chosenMeetCell=meetHover=-1;
        meetHoverError="";
    }
    void FinishMeetPlacement(){
        placingMeet=false;chosenMeetCell=meetHover=-1;
        CloseBrush();
        OpenMeet(current);
    }
    void PickMeetCell(){
        if(!OnCanvas)return;
        int cell=HoverCell();
        if(world.MeetSiteError(current,cell) is {Length:>0} error){Notice(error);return;}
        chosenMeetCell=cell;toastLife=0;QueueRedraw();
    }
    void AcceptMeetPlacement(){
        if(chosenMeetCell<0){Notice("请先单击要安放擂台的位置");return;}
        if(world.PlaceMeetSite(current,chosenMeetCell) is {Length:>0} error){Notice(error);return;}
        var pt=world.Maps[current].Point(chosenMeetCell);
        camera=new V(pt.X,pt.Y);
        FinishMeetPlacement();
    }
    // The paused map and its reserved cells are immutable for this survey.
    // Reuse the last validation while the cursor remains over one cell.
    void MeetPlacementHud(){
        var map=world.Maps[current];
        var venue=world.MeetAt(current);
        bool late=venue?.Announced==true;
        int cell=OnCanvas&&!panning?HoverCell():-1;
        if(cell!=meetHover){
            meetHover=cell;
            meetHoverError=cell<0?"":world.MeetSiteError(current,cell);
        }
        bool valid=meetHoverError=="";
        void Outline(int k,Color tint,string caption){
            if(k<0)return;
            V point=CellScreen(map,k);
            float radius=Math.Max(11,zoom*32*MathF.Sqrt(2*World.MeetPlotLimit));
            if(point.X+radius<ViewLeft||point.X-radius>ViewRight||point.Y+radius<70||point.Y-radius>770)return;
            for(int i=0;i<32;i++)meetOutline[i]=point+V.FromAngle(i*Mathf.Tau/32)*new V(radius,radius*.5f);
            DrawColoredPolygon(meetOutline,new Color(tint,.16f));
            DrawPolyline(meetOutline,dark,4,true);DrawLine(meetOutline[^1],meetOutline[0],dark,4,true);
            DrawPolyline(meetOutline,tint,2,true);DrawLine(meetOutline[^1],meetOutline[0],tint,2,true);
            DrawCircle(point,4,tint);
            if(caption=="")return;
            var center=point+new V(0,radius*.5f+22);
            Fill(center.X-53,center.Y-15,106,30,new Color("102934e8"));
            T(center.X,center.Y+6,caption,16,tint,102,1);
        }
        if(venue is {Site:>=0})Outline(world.Cell(venue.Site),gold,"当前会址");
        if(venue is {ProposedCell:>=0}&&venue.ProposedCell!=chosenMeetCell)Outline(venue.ProposedCell,silver,"原定新址");
        if(chosenMeetCell>=0){
            V at=CellScreen(map,chosenMeetCell);
            batch.Begin(GetCanvasItem(),art.Atlas);
            meetStone.Draw(batch,at,zoom);
            meetStele.Draw(batch,at+new V(0,World.MeetSteleOffset)*zoom,zoom);
            batch.Flush();
            Outline(chosenMeetCell,new Color("92f1d4"),"选址预览");
        }
        if(cell>=0&&cell!=chosenMeetCell)Outline(cell,valid?new Color("b8eee3"):reserveColor,"");
        Panel(18,15,1404,68,true);
        SealText(41,60,"大会选址",29,jade);
        T(196,56,map.Name,20,ink,170,0,true);
        T(379,55,late?"本届仍在原址举行，散会后迁建":"选定公共空地，确认后建造石擂台与大会碑",18,mute,591);
        Btn(1002,30,101,38,"全景",brushOverview!,5);
        Btn(1118,30,106,38,"取消",CancelBrush,5);
        if(chosenMeetCell>=0)Btn(1238,30,160,38,late?"预定新址":"确认落址",AcceptMeetPlacement,4,18);
        else T(1318,56,late?"预定新址":"确认落址",18,mute,156,1);
        Panel(18,763,1404,121,true);
        string readout=chosenMeetCell>=0?$"已选  {chosenMeetCell%map.Width}，{chosenMeetCell/map.Width}":"尚未选址";
        T(48,811,readout,22,jade,265,0,true);
        T(318,810,valid?"请留出擂台、候场和飞舟落点，避开宗门领地、山峰与水面。":meetHoverError,18,valid?ink:red,1050);
        T(48,854,"左键选点预览     ·     中键拖动     ·     滚轮缩放     ·     右键或回车确认     ·     Esc 取消",17,mute,1300);
    }
}
