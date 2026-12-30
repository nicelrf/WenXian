using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    bool compassOpen,linkMaps=World.GatesEnabled;
    int[] draftBearings=[];

    static V CompassCenter(int bearing){
        var slot=Compass.At(bearing);
        return new V(339+slot.X*142,301+slot.Y*68);
    }
    void CompassGrid(bool creation){
        int[] positions=creation?draftBearings:world.Bearings;
        int focus=creation?pageMap:current;
        if(!creation){
            // Catch clicks in the spaces between cards, above the map's own hits.
            Hit(99,174,480,326,()=>{});
            Panel(99,174,480,326,true);
            DrawTextureRectRegion(art.Atlas,new Rect2(111,185,38,33),art.CompassRose.Region);
            T(160,212,"八方舆图",23,jade,-1,0,true);
            T(275,210,"上北下南    ·    选择一界前往",15,mute);
            Btn(508,186,47,33,"×",()=>compassOpen=false,5,19);
        }
        V shift=creation?V.Zero:new V(0,47);
        var pole=CompassCenter(0)+shift;
        var thread=new Color(jade,.22f);
        for(int b=1;b<=8;b++)
            DrawLine(pole,CompassCenter(b)+shift,thread,1,true);
        DrawArc(pole,96,0,Mathf.Tau,80,thread,1,true);
        DrawArc(pole,100,0,Mathf.Tau,80,thread,1,true);
        for(int b=0;b<=8;b++){
            int id=Array.IndexOf(positions,b);
            var center=CompassCenter(b)+shift;
            float x=center.X-65,y=center.Y-28;
            string label=Compass.At(b).Label;
            if(creation&&id==drafts.Count){
                SoftBox(x,y,130,56,paperInset);
                T(center.X,y+23,"十万大山",18,jade,118,1,true);
                T(center.X,y+45,"妖兽栖境",15,ink,116,1);
                continue;
            }
            if(id<0){
                var tone=mute;
                DrawCircle(center,22,page,true,-1,true);
                DrawArc(center,22,0,Mathf.Tau,42,thread,1,true);
                T(center.X,center.Y+6,label,16,tone,54,1,true);
                continue;
            }
            var m=creation?drafts[id]:world.Maps[id];
            bool hot=Hit(x,y,130,56,()=>{
                if(creation)PickDraft(id);
                else {SwitchMap(id);compassOpen=false;}
            });
            bool active=id==focus, first=creation&&id==origin;
            Color bg=active?jade:paperField;
            if(active||hot)SoftBox(x,y,130,56,jade,15);
            SoftBox(x+2,y+2,126,52,hot?bg.Lightened(.09f):bg,13);
            Color fg=active?white:ink;
            string name=!creation&&world.IsGreatWild(id)?m.Name:id==0&&m.Name=="中州"?"中 州":label+" · "+m.Name;
            T(center.X+(first?6:0),y+23,name,17,fg,114,1,true);
            T(center.X,y+45,!creation&&world.IsGreatWild(id)?$"妖兽 {world.Mountains!.Beasts.Count(o=>o.Map==id&&o.Dead<0)} · 人 {counts[id]}":creation?$"{m.Width} × {m.Height}"+(m.Imported?"  图":""):$"在地 {counts[id]:N0} 人",
                15,active?white:mute,128,1);
            if(first){
                Fill(x-4,y-3,21,23,red);Border(x-2,y-1,17,19,new Color(white,.54f));
                T(x+6.5f,y+14,"初",14,white,21,1,true);
            }
        }
        if(!creation){
            T(132,477,$"当前  {world.Maps[current].Name}    ·    在途 {world.People.Count-counts.Sum()} 人",15,mute,285);
            if(World.GatesEnabled)Btn(421,453,126,33,"通道详情  G",()=>Open(Page.Gates),5,14);
            else Btn(421,453,126,33,"跨界记录",()=>{OpenArchive();chronKind="跨界";},5,14);
        }
    }
    void DraftGeography(){
        CompassGrid(true);
        bool startsHere=origin==pageMap;
        if(startsHere){
            Fill(130,416,World.GatesEnabled?205:419,40,celadon);
            Fill(130,416,4,40,jade);
            T(146,443,"开局  ·  "+Draft.Name,19,jade,182,0,true);
            if(!World.GatesEnabled)T(532,442,drafts.Count>1?"点选方位可切换地图":"当前只有一界",15,mute,226,2);
        }else Btn(130,416,World.GatesEnabled?205:419,40,"设为开局  ·  "+Draft.Name,()=>origin=pageMap,1,18);
        if(!World.GatesEnabled)
            T(132,483,"人界优先分布于中州的正东、正南、正西、正北",15,mute,416);
        else if(drafts.Count>1){
            Btn(345,416,204,40,linkMaps?"随机连通  ·  开":"随机连通  ·  关",()=>linkMaps=!linkMaps,linkMaps?1:0);
            int pairs=Math.Max(0,drafts.Count(d=>d.Habitable>0)-1);
            T(131,482,linkMaps?(drafts[0].Habitable>0?$"中州与外围随机布设 {pairs} 对通道，开局后可撤去。":$"中州无落点，其余可居地图间布设 {pairs} 对通道。"):"只排列方位。开局后按 G 手动布设通道。",15,mute,421);
        }else T(131,482,"增加世界后，其余各界随机分布在中州八方。",15,mute,421);
    }
}
