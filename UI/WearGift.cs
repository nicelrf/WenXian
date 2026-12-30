using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    Wearable? presenting;
    Actor[] giftChoices=[];
    string giftFilter="";
    int giftOrigin;
    static string GiftRelation(Actor p,Actor q){
        if(p.Family?.Mate==q.Id)return "道侣";
        if(p.Family?.Father==q.Id||p.Family?.Mother==q.Id)return "父母";
        if(q.Family?.Father==p.Id||q.Family?.Mother==p.Id)return "子女";
        if(q.Teacher==p.Id)return "弟子";
        if(p.Teacher==q.Id)return "师父";
        if(p.Links.ContainsKey(q.Id))return "相识";
        return "同地";
    }
    void OpenGift(Actor p,Wearable item){
        if(!World.OpenShop(p)){wearMessage="须等赠予人在地点休息、打坐或论道，且没有约定。";return;}
        presenting=item;giftOrigin=index;ResetFields();FilterRecipients(p,"");
    }
    void FilterRecipients(Actor p,string query){
        giftFilter=query;index=0;
        string s=query.Trim();
        giftChoices=world.People.Where(q=>world.CanReceiveWear(p,q)&&(s==""||q.Name.Contains(s)||GiftRelation(p,q).Contains(s)))
            .OrderByDescending(q=>GiftRelation(p,q) is not ("同地" or "相识"))
            .ThenByDescending(q=>p.Affinity(q.Id)).ThenBy(q=>q.Id).ToArray();
    }
    void CloseGift(Actor p,string message=""){
        presenting=null;giftChoices=[];ResetFields();
        ListOwned(p,oneSlot);index=giftOrigin;wearMessage=message;
    }
    void GiftPage(Actor p,Wearable item){
        var d=item.Info;
        Panel(117,55,1206,790,true);
        PieceIcon(d.Slot,d,182,118,87);
        T(239,111,"赠予  ·  "+d.Name,28,jade,382,0,true);
        T(239,149,$"{p.Name} 持有 · {Ranks[d.Rank]} · 编号 {item.Id} · {item.Grade}阶 · 耐久 {item.Durability}/{item.Capacity}   "+WearSummary(item.Bonus),17,mute,850);
        Btn(1117,92,158,42,"返回随身装备",()=>CloseGift(p),5,16);
        Fill(149,182,1142,628,page);
        T(181,232,world.Place(p.Site)+"  ·  可赠予 "+giftChoices.Length+" 人",21,jade,344,0,true);
        T(541,229,"姓名或关系",16,mute);
        Entry("wearGift",giftFilter,644,202,196,q=>FilterRecipients(p,q),16,16);
        Pager(giftChoices.Length,8,1111,203);
        Fill(174,256,1091,38,paperInset);
        T(201,282,"修士",16,ink);T(422,282,"关系",16,ink);T(556,282,d.Slot==BodySlot.Weapon?"境界与流派":"境界",16,ink);
        T(744,282,"当前"+Armory.Slots[(int)d.Slot],16,ink);T(964,282,"接收后",16,ink);
        for(int n=index*8;n<Math.Min(giftChoices.Length,index*8+8);n++){
            var q=giftChoices[n];int y=299+(n%8)*55;
            T(201,y+32,q.Name,19,jade,205,0,true);T(422,y+32,GiftRelation(p,q),16,ink);
            T(556,y+32,world.RealmName(q)+(d.Slot==BodySlot.Weapon&&q.Rank>0?" · "+World.PathName(q.Path):""),16,ink,171);
            if(q.Wearing(d.Slot)?.Info is {} current){
                PieceIcon(d.Slot,current,761,y+26,43);
                T(788,y+32,current.Name,17,ink,161);
            }else T(744,y+32,"空位",17,mute,200);
            T(964,y+32,q.Rank<d.Rank?"境界未到，保管":!Armory.Allows(q,d)?"流派不合，保管":q.ManualWear?"手动穿戴，保管":"由本人择装",15,mute,162);
            Btn(1140,y+7,111,36,"赠予",()=>Ask($"将{d.Name}（编号 {item.Id}）赠予{q.Name}？",()=>{
                bool sent=world.GiveWear(p,q,item);
                CloseGift(p,sent?$"已把{d.Name}赠予{q.Name}，双方生平均有记录。":"人或物已不符合赠予条件。");
            }),1,16);
            Line(175,y+52,1090,line);
        }
        if(giftChoices.Length==0)T(720,495,giftFilter==""?"此地暂无可接收装备的修士。":"没有符合条件的修士。",21,mute,870,1);
        T(193,783,(d.Slot==BodySlot.Weapon?Armory.Restriction(d)+"，不合流派也可代为保管。":"")+"双方须成年、同地且空闲。赠予后实物归对方，制作者与编号不变。",16,mute,1040);
    }
}
