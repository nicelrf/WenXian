using Godot;
using System.Runtime.InteropServices;
using WenXian.Sim;
using static WenXian.Sim.Lore;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main
{
    float Measure(string str,int px)=>body.GetStringSize(str,HorizontalAlignment.Left,-1,px).X;
    void T(float x,float y,string s,int size,Color color,float width=-1,int align=0,bool literary=false){
        Typeset(literary?serif:body,x,y,s,size,color,width,align);
    }
    void SolidPolygon(ReadOnlySpan<V> points,Color color)=>DrawColoredPolygon(points,color,default,null);
    void Fill(float x,float y,float w,float h,Color c)=>DrawRect(new Rect2(x,y,w,h),c);
    void Border(float x,float y,float w,float h,Color c,float weight=1)=>DrawRect(new Rect2(x,y,w,h),c,false,weight);
    void Line(float x,float y,float w,Color c)=>DrawLine(new V(x,y),new V(x+w,y),c,1);
    void Panel(float x,float y,float w,float h,bool night=false)=>Frame(x,y,w,h,night);
    bool Hit(float x,float y,float w,float h,Action cb){
        var r=new Rect2(x,y,w,h);hits.Add((r,cb));return r.HasPoint(pointer);
    }
    void Btn(float x,float y,float w,float h,string label,Action cb,int look=0,int fs=16)=>FolioButton(x,y,w,h,label,cb,look,fs);
    void Bar(int x,int y,int w,float value,Color c){
        Fill(x,y,w,6,new Color("d8d8bf"));if(value>0)Fill(x,y,w*Math.Clamp(value,0,1),6,c);
    }
    static string Short(string s,int count)=>s.Length>count?s.Substring(0,count-1)+"…":s;
    static IEnumerable<string> Wrap(string text,int limit){
        if(text.Length==0){yield return "";yield break;}
        for(int i=0;i<text.Length;){
            int end=Math.Min(text.Length,i+limit);
            if(end<text.Length){
                while(end>i+1 && ("，。？！、：；」』）】》…".Contains(text[end])||"「『（【《".Contains(text[end-1])))end--;
            }
            yield return text[i..end];i=end;
        }
    }
    void Paragraph(float x,float y,string text,int size,int max,int lines,Color c,int gap=7){
        int n=0;
        foreach(var s in text.Split('\n')){
            int offset=0;
            foreach(string row in Wrap(s,max)){
                if(n>=lines)return;
                var txt=n==lines-1&&offset+row.Length<s.Length?row[..Math.Max(0,row.Length-1)]+"…":row;
                T(x,y+n++*(size+gap),txt,size,c);
                offset+=row.Length;
            }
        }
    }
    void Modal(string title,string subtitle,float x=220,float y=76,float w=1000,float h=748){
        PanelHeading(title,subtitle,x,y,w,h);
    }
    void Pager(int count,int per,int x=765,int y=750){
        int pages=Math.Max(1,(count+per-1)/per);index=Math.Clamp(index,0,pages-1);
        if(pages==1)return;
        if(index>0)Btn(x-140,y,82,36,"上一页",()=>index--);
        T(x,y+25,$"{index+1} / {pages}",16,ink,92,1);
        if(index+1<pages)Btn(x+58,y,82,36,"下一页",()=>index++);
    }
    V Screen(double x,double y)=>LayoutCenter+(new V((float)x,(float)y)-camera)*zoom;
    readonly List<Rect2> mapLabelBounds=[];
    readonly List<V> mapLine=[];
    static bool OverlapsLabel(List<Rect2> taken,Rect2 bounds){
        foreach(var prior in taken)if(prior.Intersects(bounds))return true;
        return false;
    }
    void MapAir(){
        if(world.IsGreatWild(current)&&terrainBrush==null&&!Arena)DrawMountainAir();
        else DrawTextureRect(art.Air,displayBounds,false);
    }
    void Map(){
        pinCount=0;overPin=false;pendingLegend=null;
        var region=terrainBrush?.Draft??world.Maps[current];
        largeRun?.Mark(0);
        GatherPeople();
        largeRun?.Mark(1);
        Terrain(region);
        largeRun?.Mark(2);
        if(world.IsGreatWild(current)&&terrainBrush==null&&!Arena)DrawWildBeds(region);
        if(!Arena)Indicators(region);
        if(view==Page.Game&&world.Get(selected) is {OwnJourney:true} traveler&&world.OnMap(traveler)==current){
            var xy=world.MotionAt(traveler,Math.Min(carry,1));
            V from=Screen(xy.X,xy.Y),to=Screen(traveler.ToX,traveler.ToY);
            if(world.Passage(traveler)?.Route is {} route&&world.Tick<=route.ExitAt)
                to=Screen(route.ExitX,route.ExitY);
            var cells=traveler.Route?.Cells;
            if(cells is {Length:>1}){
                mapLine.Clear();
                mapLine.Add(from);
                for(int i=Math.Max(0,xy.NextCell);i<cells.Length;i++){
                    var pt=region.Point(cells[i]);mapLine.Add(Screen(pt.X,pt.Y));
                }
                mapLine.Add(to);
                var path=CollectionsMarshal.AsSpan(mapLine);
                DrawPolyline(path,new Color("20342dd0"),4,true);
                DrawPolyline(path,new Color("ffe89e"),2,true);
            }else{
                DrawDashedLine(from,to,new Color("5d461edd"),5,10,true);
                DrawDashedLine(from,to,new Color("ffdf8d"),2.5f,10,true);
            }
            DrawCircle(to,9,new Color("18312aaa"));
            DrawCircle(to,3,gold);
            DrawArc(to,10,0,Mathf.Tau,24,new Color("fff6af"),2,true);
        }
        largeRun?.Mark(3);
        DrawScene();
        largeRun?.Mark(4);
        if(region.Wild&&!Arena&&terrainBrush==null)ArrayDevices(region);
        if(drawingLayer!=mapLayer)MapAir();
        bool showWild=world.Wild&&view==Page.Game&&!placing&&!Arena&&terrainBrush==null;
        if(showWild)DrawWildEffects();
        if((placing||terrainBrush!=null)&&region.Wild&&!Arena&&zoom<=Math.Max(.18f,Fit(region))){
            CollectMines(region);
            for(int i=0;i<pinCount;i++)Pictograph(resourcePins[i].Sign,resourcePins[i].Center,22);
        }
        if(view==Page.Home||placing||terrainBrush!=null||Arena)return;
        var taken=mapLabelBounds;
        taken.Clear();
        if(view==Page.Game&&world.Get(following) is {CrossingId:>0} flier&&
            world.Passage(flier) is {Route:{} flight} trip&&world.OnMap(flier)<0){
            // Keep normal map controls available while waiting for the person
            // being followed. Only that person's entry can move this camera.
            int origin=world.Area[trip.From],destination=world.Area[trip.To];
            string toward=Compass.At((int)world.HeadingBetween(origin,destination)+1).Label;
            float progress=(float)Math.Clamp((world.Tick+Math.Min(1,carry)-flight.ExitAt)/(flight.EnterAt-flight.ExitAt),0,1);
            int x=720-FollowOffset;
            Frame(x-181,389,362,93,true);
            T(x,422,$"{flier.Name}向{toward}飞往{world.Maps[destination].Name}",20,ink,332,1,true);
            Line(x-147,444,294,line);
            Line(x-147,444,294*progress,jade);
            Rhombus(x-147+294*progress,444,5,jade);
            T(x,469,$"跨界途中   ·   {trip.Distance*progress:0} / {trip.Distance} 里",16,mute,329,1);
            taken.Add(new Rect2(x-181,389,362,93));
        }
        if(view==Page.Game){
            if(Inspecting)taken.Add(new Rect2(ProfileLeft-4,ProfileTop,ProfileRight-ProfileLeft+8,ProfileBottom-ProfileTop));
            taken.Add(new Rect2(0,804,1440,96));
            if(AtlasShown){
                taken.Add(new Rect2(18,96,437,86));
                taken.Add(new Rect2(466,96,339,86));
            }else taken.Add(new Rect2(20,104,158+region.Name.Length*17,39));
            if(barMenu)taken.Add(new Rect2(695,96,225,198));
        }
        (V v,int id,bool tiny) which=default;
        if(selected!=0)foreach(var item in rendered)if(item.id==selected){which=item;break;}
        var person=world.Get(which.id);
        var nameAt=which.v-new V(0,PersonSize*PersonHeight(person)+26);
        bool showName=person!=null&&which.id!=world.PossessedId&&!world.HostileToControl(person)&&
            which.v.X>=ViewLeft&&which.v.X<ProfileLeft&&which.v.Y is >=84 and <822;
        string captionName=showName?world.Who(selected):"";
        bool tracking=following==selected;
        float nameWidth=showName?Math.Clamp(TextWidth(serif,captionName,17)+(tracking?56:30),110,202):0;
        if(showName){
            if(world.Get(which.id) is {} miner&&Swings(miner)){
                float dx=(FacesLeft(world.Mines[miner.InMine])?-1:1)*(PersonSize*26+57);
                nameAt=new(which.v.X+dx,which.v.Y-PersonSize*34);
            }
            if(beastBounds.Count>0){
                var title=new Rect2(nameAt.X-nameWidth*.5f,nameAt.Y-21,nameWidth,44);
                foreach(var box in beastBounds.Values)if(box.Intersects(title)){
                    nameAt.X=which.v.X+(box.GetCenter().X>which.v.X?-1:1)*(nameWidth*.5f+32*zoom);
                    break;
                }
            }
            // At maximum zoom a shared flight can put the name underneath the map toolbar.
            if(nameAt.Y<192){
                float reach=64+PersonSize*14;
                nameAt.X+=which.v.X+reach+60<ProfileLeft?reach:-reach;
                nameAt.Y=Math.Max(195,which.v.Y-PersonSize*29);
            }
            nameAt.X=Math.Clamp(nameAt.X,ViewLeft+6+nameWidth/2,ProfileLeft-6-nameWidth/2);
            taken.Add(new Rect2(nameAt.X-nameWidth*.5f-3,nameAt.Y-21,nameWidth+6,44));
        }
        if(region.Wild&&view==Page.Game){
            if(AtlasShown)taken.Add(new Rect2(466,185,world.IsGreatWild(current)?161:339,45));
            if(world.Mountains!=null){
                if(rateMenu)taken.Add(new Rect2(235,96,309,60));
                if(compassOpen)taken.Add(new Rect2(99,174,480,326));
                if(world.PossessedId!=0&&!CompactControl)taken.Add(new Rect2(20,614,900,179));
                if(!barMenu&&!rateMenu&&(!AtlasShown||!world.IsGreatWild(current)))
                    taken.Add(new Rect2(AtlasShown?328:188+region.Name.Length*17,AtlasShown?189:104,134,39));
            }
            DrawHostileNames(taken);
            if(showWild)DrawWildStatus(taken);
            ResourcePins(region,taken);
            if(world.Mountains!=null)MountainGateLabels(taken);
            FieldLabels(region,taken);
            ProduceLabels(region,taken);
            HerbLabels(region,taken);
            GeoLabels(region,taken);
            WoodlandPins(region,taken);
            HoverHideTracks(region,taken);
        }
        if(view==Page.Game){
            if(showName){
                var p=nameAt;
                float width=nameWidth;
                Fill(p.X-width/2,p.Y-19,width,33,new Color(jade,.96f));
                Border(p.X-width/2,p.Y-19,width,33,jade);
                SolidPolygon([new(p.X-6,p.Y+14),new(p.X+6,p.Y+14),new(p.X,p.Y+20)],jade);
                if(tracking)Emblem("全景",p.X-width/2+20,p.Y-3,18,white);
                T(p.X+(tracking?11:0),p.Y+4,captionName,17,white,width-(tracking?37:12),1,true);
            }
            if(drawingLayer!=mapLayer)MapHover(showWild);
        }
    }
    void MapHover(bool showWild){
        if(panning)return;
        if(!overPin&&!GuidingDodge&&!compassOpen&&OverMap&&pointer.Y>90&&pointer.Y<800&&!InToolStrip(pointer)){
            int id=ActorAt(pointer,out var target);
            if(id!=0)target=null;
            if(target is {Site:>=0} hit){
                var sect=world.Sects[hit.Site];var b=hit.House;
                string detail=hit.Gate?"山门总览":b==null?"大殿营建中":b.Beds>0?$"入住 {b.Residents.Count}/{b.Beds} 人":b.Title;
                float x=Math.Min(pointer.X+16,Inspecting?ProfileLeft-240:1190),y=pointer.Y-60;
                Frame(x,y,234,58);T(x+12,y+23,sect.Name+"  ·  "+(hit.Gate?"山门":b?.Title??"大殿地基"),16,jade,213);
                T(x+12,y+46,(b==null||b.Beds>0?detail+"   ":"")+"点击查看宗门",15,ink);
            }
            if(target is {Site:<0} prop){
                string name=prop.MeetProp==3?"点击查看开山募捐大会":prop.MeetProp!=0?"双击查看斗法大会":
                    prop.Mark?.Hint??(prop.Market>=0?"临时集市 · 查看摊主":prop.Ore?.Name??"个人洞府");
                float x=Math.Min(pointer.X+16,Inspecting?ProfileLeft-240:1190);
                Frame(x,pointer.Y-39,234,32);T(x+12,pointer.Y-16,name,16,ink,212);
            }
            if(id!=selected&&id!=world.PossessedId&&world.Get(id) is {} a){
                MapGlimpse(a);
            }
        }
        if(showWild&&OverMap&&!GuidingDodge&&!compassOpen&&!InToolStrip(pointer)&&WildAtPointer() is {} beast)
            WildHoverHint(beast);
    }
}
