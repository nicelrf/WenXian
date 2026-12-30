using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    Wearable? carePiece;
    int careOrigin;
    void OpenCare(Wearable item){
        carePiece=item;careOrigin=index;wearMessage="";
        ResetFields();
    }
    void CloseCare(Actor p){
        carePiece=null;ResetFields();ListOwned(p,oneSlot);index=careOrigin;
    }
    void AskCare(Actor p,Wearable item,CareQuote quote){
        string what=$"{item.Info.Name}（编号 {item.Id}）";
        string question=quote.Action switch{
            CareAction.Upgrade=>$"花 {quote.Stones} 枚灵石强化{what}至 {item.Grade+1} 阶？失手率 {quote.FailurePerThousand/10d:0.#}%，失手不退费。",
            CareAction.Repair=>$"花 {quote.Stones} 枚灵石维修{what}？耐久将恢复至 {item.Capacity} 点。",
            _=>$"回收 {item.Grade} 阶{what}，得 {quote.Stones} 枚灵石？实物将永久销毁，无法找回。"
        };
        Ask(question,()=>{
            if(world.ApplyCare(p,item,quote,out wearMessage)&&quote.Action==CareAction.Recycle)CloseCare(p);
        });
    }
    void CarePage(Actor p,Wearable item){
        var d=item.Info;
        var upgrade=world.QuoteCare(p,item,CareAction.Upgrade);
        var repair=world.QuoteCare(p,item,CareAction.Repair);
        var recycle=world.QuoteCare(p,item,CareAction.Recycle);
        bool max=item.Grade==Wearable.LastGrade;
        bool low=item.Durability*10<item.Capacity*3;
        var rule=line;
        Panel(116,54,1208,792,true);
        T(164,122,"装备整备",32,jade,205,0,true);
        T(349,121,p.Name+"   ·   "+world.RealmName(p),20,ink,348);
        T(1076,121,$"可用  {p.Available:N0}  灵石",19,jade,315,2);
        Btn(1112,90,158,44,"返回随身装备",()=>CloseCare(p),5,16);
        Line(164,159,1108,rule);

        if(d.Slot==BodySlot.Weapon){
            float turn=pointer.X is >=177 and <=469&&pointer.Y is >=169 and <=339?(pointer.X-323)*Mathf.Pi/146:0;
            Sky.InspectWeapon(GetCanvasItem(),d,new(323,252),turn,186,true);
            T(323,352,"横移鼠标  ·  环视兵器",14,mute,292,1);
        }else PieceIcon(d.Slot,d,323,267,158);
        T(323,390,d.Name,29,d.Myth?jade:ink,305,1,true);
        T(323,428,$"{Ranks[d.Rank]} · {Armory.Slots[(int)d.Slot]} · {Armory.Focuses[(int)d.Focus]}   /   "+(item.Equipped?"已穿戴":"随身备用"),17,mute,314,1);
        T(170,488,"强化",17,ink);T(476,488,$"{item.Grade} / {Wearable.LastGrade} 阶",18,jade,216,2);
        for(int i=0;i<Wearable.LastGrade;i++)Fill(171+i*31,504,26,7,i<item.Grade?jade:rule);
        T(170,556,item.Broken?"耐久 · 破损":"耐久",17,ink);
        T(476,556,$"{item.Durability} / {item.Capacity}",18,low?red:jade,195,2);
        Bar(171,573,305,(float)item.Durability/item.Capacity,low?red:jade);
        Line(170,618,306,rule);
        T(170,659,$"{Armory.Origins[(int)item.Source]}    ·    编号 {item.Id}",17,mute,306);
        T(170,695,(item.Source==WearSource.Crafted?"制作者":"初主")+"    "+world.Who(item.FirstOwner),17,mute,306);
        T(170,753,p.ManualWear?"手动穿戴 · 暂停自主整备":world.IsPossessed(p)?"附身期间暂停自主整备":"由修士自主择装与整备",16,jade,308);

        Fill(517,184,758,617,page);
        T(551,232,"单件加成",23,jade,196,0,true);
        T(1239,231,item.Broken?"耐久归零，延寿仍然有效":max?"已达十阶":"十阶约为一阶的 2.4 倍",16,item.Broken?red:mute,445,2);
        Fill(548,254,695,38,paperInset);
        int Column(int n)=>706+148*n;
        for(int i=0;i<4;i++)T(Column(i),280,i==2?"灵力上限":Armory.Focuses[i],16,ink,136,1);
        void Values(int y,string label,WearBonus b,Color color){
            T(562,y,label,17,color,105);
            for(int i=0;i<4;i++)T(Column(i),y,WearStat(b,i),17,color,140,1);
        }
        Values(323,$"当前 {item.Grade} 阶",item.Bonus,ink);
        if(item.Broken)Values(362,"修复后",item.AtGrade(item.Grade),jade);
        else if(!max)Values(362,$"升至 {item.Grade+1} 阶",item.AtGrade(item.Grade+1),jade);
        else Values(362,"初始一阶",d.Bonus,mute);
        Line(550,387,692,line);

        void ActionRow(int y,string action,string cost,string note,CareQuote q){
            bool enabled=q.Block=="";
            T(557,y+29,action,21,jade,108,0,true);
            T(661,y+28,cost,17,ink,382);
            T(557,y+63,note,16,mute,490);
            if(enabled)Btn(1063,y+10,166,47,action,()=>AskCare(p,item,q),q.Action==CareAction.Recycle?3:1,17);
            else Paragraph(1062,y+27,q.Block,15,11,2,mute,4);
            Line(550,y+85,692,line);
        }
        ActionRow(403,"强化",upgrade.Stones>0?$"{upgrade.Stones} 灵石    成功率 {(1000-upgrade.FailurePerThousand)/10d:0.#}%":"",
            "每次升一阶。失手照常扣费，保留原阶。",upgrade);
        ActionRow(503,"维修",repair.Stones>0?$"{repair.Stones} 灵石    恢复 {item.Wear} 点耐久":"",
            "实战出招磨损兵器，受击磨损衣饰。切磋无损。",repair);
        ActionRow(603,"回收",item.Equipped?"仅限已卸下的装备":$"收回 {recycle.Stones} 灵石    永久销毁此件",
            item.Source==WearSource.Gift?"天赐装备回收不返灵石，赠予后也一样。":"按取得价、现价、成功强化费及剩余耐久折算。",recycle);
        WearListingControls(p,item);
        if(wearMessage!="")Paragraph(557,776,wearMessage,17,38,1,jade);
        else if(d.Myth||d.Slot==BodySlot.Weapon)
            T(557,750,"每次操作都需确认。维修只恢复装备加成，不补充当前灵力。",16,mute,682);
    }
}
