using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // Archive tabs switch the contents of the current page. Keep them distinct from
    // action buttons, with a marker that remains legible without the selected color.
    void ArchiveTab(int x,int y,int w,int h,string title,Action choose,bool active,int size=18,string icon=""){
        bool hot=Hit(x,y,w,h,choose);
        if(hot)SoftBox(x+4,y+2,w-8,h-4,new Color(celadon,.8f),16);
        int mid=x+w/2;
        if(active)SoftBox(mid-w*.31f,y+h-3,w*.62f,3,jade,1);
        var tint=active||hot?jade:ink;
        if(icon!=""){
            Emblem(icon,mid-title.Length*size/2-2,y+h/2,24,tint);
            mid+=16;
        }
        T(mid,y+h/2+size*.32f-1,title,size,tint,w-(icon==""?4:34),1,true);
    }
    void ArchiveNight(int x,int y,int w,int h,bool moon=false){
        Fill(x,y,w,h,paperInset);
    }
    void ArchiveRow(int x,int y,int width,int height,bool selected,bool hover){
        if(hover||selected)SoftBox(x+2,y+2,width-4,height-4,selected?celadon:new Color(jade,.06f));
        if(selected){
            SoftBox(x+3,y+8,3,height-16,jade,1);

        }else Line(x+14,y+height,width-28,line);
    }
    // A date rail shared by the general chronicle and the four recent sect records.
    void ArchiveDate(int x,int y,int height,long tick,Color hue,bool first,bool last,string place=""){
        if(!first)Fill(x,y-2,1,height/2+2,line);
        if(!last)Fill(x,y+height/2,1,height-height/2+2,line);
        Rhombus(x,y+height/2,5,hue);
        Rhombus(x,y+height/2,2,page);
        T(x+20,y+height/2+(place==""?6:-5),Lore.Date(tick),17,place==""?mute:ink,187);
        if(place!="")T(x+20,y+height/2+17,place,14,mute,187);
    }
    Color ArchiveHue(string kind)=>kind switch{
        "战事" or "宣战" or "战果" or "危局" or "变故" or "辞世" or "追击" or "伤势" or "心魔"=>red,
        "功法" or "师承" or "进境" or "冲关" or "悟道" or "灵根"=>new Color("825511"),
        "跨界" or "行旅" or "远行" or "抵达" or "交游"=>new Color("375974"),
        _=>jade
    };
    void ArchiveTag(int x,int y,int width,string title,Color hue,bool intense=false){
        SoftBox(x+2,y,width-4,30,intense?hue:new Color(hue,.09f),14);
        T(x+width/2,y+21,title,16,intense?white:hue,width-3,1);
    }
    void ArchiveStat(int x,int y,int w,string label,string value,Color color,bool night=false,int size=23){
        T(x,y,label,15,mute,w,1);
        T(x,y+33,value,size,color,w,1,true);
    }
    void ArchivePersonHint(int id){
        if(world.Get(id) is {} p){
            string role=world.MemberOf(p) is {} court?court.Name+" · "+world.PositionInSect(p):p.Child?"幼年":"散修";
            Hint(p.Name+"  ·  "+world.RealmName(p),$"{p.Age(world.Tick)} 岁  ·  {role}\n{CurrentDuty(p)}  ·  {Location(p)}");
        }else if(world.Traceable(id)&&world.Past.TryGetValue(id,out var dead))
            Hint(world.Who(id)+"  ·  已故",$"{Lore.Date(dead.Tick)} 卒于{world.PlaceAt(dead.Site,dead.Tick)}，享年 {dead.Age} 岁。");
    }
}
