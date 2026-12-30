using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    enum KitPage { Workbench, Designs, High }
    KitPage kitView;
    void OpenKit(KitPage page){
        part=8;kitView=page;index=0;
    }
    void ProfileKit(Actor p){
        const int x=DetailX,y=DetailY;
        SealText(x+6,y+54,"百工",29,ink);
        for(int i=0;i<3;i++){
            int left=x+97+i*110;
            var panel=(KitPage)i;
            bool hot=Hit(left,y+12,110,64,()=>OpenKit(panel)),on=kitView==panel;
            T(left+55,y+52,i==0?"工坊":i==1?"研制图谱":"锻造法",19,on?jade:hot?jade:mute,106,1,true);
            if(on)Fill(left+13,y+76,84,3,jade);
        }
        Line(x,y+79,DetailWidth,line);
        if(kitView==KitPage.Workbench)KitTrades(p);else if(kitView==KitPage.High)KitHigh(p);else KitPatterns(p);
    }
    void KitHigh(Actor p){
        const int x=DetailX,end=DetailEnd;
        var j=p.Shop;
        for(int r=1;r<=4;r++){
            int page=r-1;
            Btn(x+page*108,DetailY+92,102,38,Lore.Ranks[r],()=>index=page,index==page?1:0,17);
        }
        for(int i=0;i<3;i++){
            var d=Design.WindNail+index*3+i;
            int k=(int)d,y=DetailY+167+i*112;
            var f=Formula.All[k];
            bool knows=j.Knows(d),book=p.Bag.Drawings[k]>0,ordered=j.Order==d;
            var law=world.ForgeBooks.GetValueOrDefault(d);
            string state=j.Forge.Batch?.Recipe==d?"在炼":j.Project==d?"备料中":j.ToCopy==d?"待抄录":
                knows?"已学":book?"有卷":law==null?"未问世":law.Written==0?"待成书":"未得书";
            ItemIcon(f.Name,x+15,y-6,37);
            T(x+35,y,f.Name,19,jade,93,0,true);
            T(x+130,y,state,16,mute,88);
            T(x,y+29,f.Effect,16,ink,DetailWidth);
            T(x,y+56,knows?f.Law!.Inputs():book?"炼器师研读一工时后知晓用料":"须先取得《"+Formula.PlanNames[k]+"》",15,mute,DetailWidth);
            if(ProfileHover(x,y-22,DetailWidth,101)){
                string detail=world.ForgeDetails(p,d);
                if(knows)foreach(int kind in ForgeLaw.Herbs){
                    int reserve=world.DoseReserve(p,kind);
                    if(reserve>0&&f.Law!.Need(kind)>0)detail+=$"\n{Medicine.Names[kind]}囊中{p.Bag.Doses(kind)} · 留药{reserve}";
                }
                ProfileNote(Formula.PlanNames[k],detail,knows?"工坊点「寻材」查看产地与缺口":"可从交易行、藏书阁或他人处得书。",16);
            }
            if(knows&&law is {Copies:<5})
                Btn(end-181,y-25,82,35,"抄录",()=>Notice(world.QueueForgeCopy(p,d)?"已安排抄录":"需从事炼器，并有抄录余次"),0,16);
            if(ordered||knows||book)Btn(end-91,y-25,91,35,ordered?"取消":knows?"炼制":"研读",()=>{
                if(ordered){world.CancelCommission(p);Notice("已撤去指定安排");return;}
                if(world.Commission(p,d))Notice(knows?"已指定炼制"+f.Name:"已安排研读"+Formula.PlanNames[k]);
                else Notice(world.ForgeBlock(p,d) is {Length:>0} reason?reason:"当前无法安排");
            },ordered?2:1,16);
            Line(x,y+75,DetailWidth,line);
        }
    }
    void KitTrades(Actor p){
        const int x=DetailX,end=DetailEnd,y=DetailY;
        var j=p.Shop;
        for(int i=0;i<3;i++){
            var job=(Vocation)i;
            Btn(x+i*146,y+105,138,38,i==0?"停工":Formula.Jobs[i],()=>{
                if(world.SetVocation(p,job))Notice(job==Vocation.None?"已停工，手艺和在制品保留":"已改为"+Formula.Jobs[(int)job]+"，优先续作在制品");
            },j.Job==job&&(job!=Vocation.None||j.Paused)?1:0);
        }
        string order=j.WearOrder is int key?Armory.All[key].Name:j.Order is {} target?Formula.All[(int)target].Name:"";
        string state=j.Paused?"已停工，选回原手艺即可续作":order!=""?"指定研制 · "+order:j.Job==Vocation.None?"暂未从业":"自主研制";
        T(x,y+184,state,18,ink,DetailWidth,0,true);
        if(ProfileHover(x,y+150,DetailWidth,46))
            ProfileNote("从业经历",world.TradeOrigin(p),$"累计 {j.WorkTurns} 工时，其中 {j.MissedPractice} 次占用打坐");
        for(int i=0;i<2;i++){
            var s=i==0?j.Forge:j.Scribe;int top=y+218+81*i;
            string title=i==0?"炼器":"制符";
            var batch=s.Batch;
            bool active=(int)j.Job==i+1;
            string doing=!active?"暂停":World.OpenShop(p)&&p.Act!=Work.Talk?"在制":"待续";
            string detail=batch!=null?$"{doing} · {batch.Name}   {batch.Done}/{batch.Total} 工时":
                s.Study is {} d?$"研习{Formula.All[(int)d].Name}   {s.Progress}/{world.StudyCost(d)} 次":
                "已学图谱 "+Enumerable.Range(0,Formula.All.Length).Count(k=>(int)Formula.All[k].Job==i+1&&j.Knows((Design)k))+" 份";
            T(x,top,title,19,jade,-1,0,true);
            T(end,top,$"熟练度 {s.Skill} / 100",16,mute,190,2);
            T(x,top+28,detail,16,ink,DetailWidth);
            Bar(x,top+40,DetailWidth,batch!=null?(float)batch.Done/batch.Total:s.Skill/100f,jade);
            if(ProfileHover(x,top-21,DetailWidth,74)){
                string inputs=i==0?$"玄铁 {p.Bag.Ore}    兽皮 {p.Bag.Hide}":$"符纸 {p.Bag.Sheets}    灵墨 {p.Bag.Ink}    符笔 {p.Bag.Brushes}";
                ProfileNote(title,inputs+(batch!=null?"\n已投入"+batch.Inputs:""),$"制成 {s.Made} 次    失败 {s.Failed} 次");
            }
        }
        long due=Math.Max(world.Tick/World.Month+1,(j.Next+World.Month-1)/World.Month);
        string timing=j.Job==Vocation.None?"选定手艺后方可开工":
            !World.OpenShop(p)||p.Act==Work.Talk?"待空闲时继续":"下次开工  "+(due/12+1)+"年"+(due%12+1)+"月";
        T(x,y+398,timing,16,mute,world.Wild?211:278);
        if(world.Wild)Btn(end-211,y+370,100,41,"寻材",()=>OpenProduce(p),1,17);
        Btn(end-103,y+370,103,41,"打造装备",OpenArmory,1,17);
        if(world.FindEstate(p) is {} e){
            T(x,y+466,world.Who(e.Owner)+"的遗物 · 灵石 "+e.Stones,17,ink,285);
            Btn(end-123,y+442,123,36,"收取遗物",()=>Notice(world.TakeEstate(p,e)?"已收下全部遗物":"须在当地空闲时收取，或已被取走"),2);
        }
    }
    void KitPatterns(Actor p){
        const int x=DetailX,end=DetailEnd;
        var j=p.Shop;
        Pager((int)Design.WindNail,4,DetailCenter,829);
        for(int i=index*4;i<Math.Min((int)Design.WindNail,index*4+4);i++){
            var d=(Design)i;var f=Formula.All[i];
            int y=DetailY+127+i%4*88;
            ItemIcon(f.Name,x+16,y-6,39);
            T(x+38,y,f.Name,19,jade,128,0,true);
            string state=j.Knows(d)?"已学":p.Bag.Drawings[i]>0?"有图可学":"待研习";
            T(end-112,y,state,16,mute,120,2);
            string effect=f.Slot==GearSlot.Paper?$"{f.Limit} · {f.Effect}":
                $"{(f.Slot==GearSlot.Attack?"伤害":"抵挡")} {f.Power(0)}–{f.Power(Formula.Grades.Length-1)} · {f.Effect}";
            T(x,y+31,effect,16,ink,321);
            if(ProfileHover(x,y-25,DetailWidth,78)){
                int cost=World.BatchCost(d);
                string use=f.Job==Vocation.Forge?$"玄铁 {cost}，兽皮 1":$"符纸 {cost}，灵墨 1，需符笔";
                ProfileNote(f.Name+" · 存图 "+p.Bag.Drawings[i],effect+"\n"+use+$"\n研习 {world.StudyCost(d)} 次，制作 {world.BatchTurns(d)} 工时，成功率 {world.MakeChance(p,d)}%。",
                    j.Order==d?"撤去安排，已投料的仍会完成":"指定后将转为"+Formula.Jobs[(int)f.Job]);
            }
            Btn(end-93,y-14,93,42,j.Order==d?"取消":f.Job==Vocation.Forge?"炼制":"绘制",()=>{
                if(j.Order==d){world.CancelCommission(p);Notice("已撤去指定安排，已投料的仍会完成");return;}
                if(world.Commission(p,d))Notice("已指定研制"+f.Name);
            },j.Order==d?2:1);
            Line(x,y+53,DetailWidth,line);
        }
    }
}
