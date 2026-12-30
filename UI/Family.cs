using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    int ancestry;
    void ShowFamily(){part=6;ancestry=index=0;}
    string? FamilyTitle(Actor p,int id){
        if(p.Family is {} k){
            if(k.Mate==id)return "道侣";
            if(k.Father==id)return "父亲";
            if(k.Mother==id)return "母亲";
            if(k.Children.Contains(id))return world.Woman(id)?"女儿":"儿子";
        }
        if(id==p.Guardian)return "监护人";
        if(world.Get(id)?.Guardian==p.Id)return "受护人";
        return null;
    }
    static readonly string[] generations=["家人","父母","祖辈","曾祖","高祖"];
    void ProfileFamily(Actor p){
        const int x=DetailX,end=DetailEnd,y=DetailY;
        T(x,y+37,"家谱与监护",21,jade,-1,0,true);
        Btn(end-96,y+12,96,33,"所有关系",()=>ShowBonds(),0,15);
        Fill(x,y+57,DetailWidth,77,celadon);
        Fill(x,y+57,4,77,jade);
        var kin=p.Family;
        string state=p.Child?p.Guardian==0?"待监护":"监护人  "+world.Who(p.Guardian):
            kin?.Mate>0?"道侣  "+world.Who(kin.Mate)+(world.Get(kin.Mate)==null?"（已故）":""):
            world.Get(p.Beloved) is {} b&&b.Family?.Mate is not >0?"心有所属  "+b.Name:"尚未结缘";
        T(x+15,y+86,state,18,jade,265,0,true);
        T(end-13,y+86,p.Child?$"{(p.MatureAt-p.Born)/World.Year} 岁成年":$"子女 {kin?.Children.Count??0} 人",16,ink,120,2);
        string detail=p.Child?"幼时随监护人生活，成年后自立。":
            kin?.Mate>0?Date(kin.Married)+"  结缘"+(p.History.FirstOrDefault(f=>f.Type==Deed.Marriage) is {Text:not null} fact?"于"+world.Place(fact.Where):""):
            "双亲各溯四代，近亲及直系血亲不能结缘。";
        T(x+15,y+116,detail,15,mute,DetailWidth-25);
        for(int i=0;i<generations.Length;i++){
            int depth=i;
            Btn(x+87*i,y+147,82,34,generations[i],()=>{ancestry=depth;index=0;},ancestry==i?1:0,16);
        }
        var rows=new List<(string Title,int Id)>();
        void AddRelative(int id,string title){
            if(id>0)rows.Add((title,id));
        }
        if(ancestry==0){
            if(kin!=null){
                AddRelative(kin.Mate,"道侣");
                AddRelative(kin.Father,"父亲");AddRelative(kin.Mother,"母亲");
                foreach(var id in kin.Children)AddRelative(id,world.Woman(id)?"女儿":"儿子");
            }
            if(p.Guardian!=kin?.Father&&p.Guardian!=kin?.Mother)AddRelative(p.Guardian,"监护人");
            if(p.Wards!=null)foreach(var ward in p.Wards)
                if(ward.Family?.Father!=p.Id&&ward.Family?.Mother!=p.Id)AddRelative(ward.Id,"受护人");
        }else foreach(var id in world.Ancestors(p.Id,ancestry))
            AddRelative(id,ancestry==1?(world.Woman(id)?"母亲":"父亲"):generations[ancestry]+(world.Woman(id)?" · 女":" · 男"));
        if(rows.Count==0){
            T(DetailCenter,y+288,ancestry==0?"尚无家人记录":"这一代没有可查的亲缘记录",18,mute,DetailWidth,1);
            T(DetailCenter,y+323,"初代修士自入世起记载，生父母不随接养变更。",15,mute,DetailWidth,1);
            return;
        }
        const int per=4;
        Pager(rows.Count,per,DetailCenter,829);
        int top=y+190;
        foreach(var (label,id) in rows.Skip(index*per).Take(per)){
            var q=world.Get(id);bool guardian=id==p.Guardian||q?.Guardian==p.Id;
            if(ProfileHover(x,top,DetailWidth,57)){
                Fill(x-4,top,DetailWidth+8,57,celadon);
                ProfileKinNote(p,id);
            }
            if(q!=null||world.Traceable(id))Hit(x,top,DetailWidth,57,()=>Select(id));
            RelationFace(id,x,top+2,43,53);
            T(x+47,top+23,label,16,jade,71);
            T(x+122,top+24,world.Who(id),18,ink,124,0,true);
            T(end-90,top+23,q==null?"已故":guardian?(id==p.Guardian?"监护人":"照料中"):q.Child?"幼年":world.RealmName(q),15,q==null?red:jade,85,2);
            string where=q!=null?q.Age(world.Tick)+" 岁  ·  "+Location(q):!world.Traceable(id)?"":"享年 "+world.Past[id].Age+" 岁  ·  "+Date(world.Past[id].Tick)+" 卒";
            T(x+47,top+47,Short(where,17),15,mute,DetailWidth-136);
            if(q!=null||world.Books.Any(b=>b.Id==id))
                Btn(end-76,top+8,76,34,q==null?"读传":"查看",()=>Select(id),0,16);
            Line(x,top+58,DetailWidth,line);top+=64;
        }
    }
}
