using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    // Returning from the treasury or armory restores the gift sheet.
    const int HeavenPart=4,GrantPart=11;
    void LeaveHeavenSection(){
        if(part==GrantPart)CloseStoneGift();
        hits.Clear();
        part=HeavenPart;index=0;
    }
    void HeavenLink(int y,string icon,string title,string detail,Action open,string key=""){
        const int x=DetailX,w=DetailWidth,h=114;
        bool hot=Hit(x,y,w,h,open);
        if(hot)SoftBox(x+3,y+2,w-6,h-4,celadon,14);
        Line(x,y+h+2,w,line);
        y+=15;
        Emblem(icon,x+30,y+42,33,hot?ink:jade);
        T(x+67,y+35,title,22,hot?jade:ink,w-150,0,true);
        T(x+67,y+64,detail,16,hot?ink:mute,w-102);
        if(key!=""){
            Border(DetailEnd-77,y+17,35,23,jade);
            T(DetailEnd-60,y+34,key,15,jade,35,1);
        }
        T(DetailEnd-16,y+50,"›",26,hot?ink:jade,28,1);
    }
    void ProfileHeaven(Actor p){
        const int x=DetailX,w=DetailWidth;
        bool held=world.IsPossessed(p);
        HeavenLink(386,"储物","赐予",p.Child?"灵石、秘籍、霓裳与宝阁藏品":"灵石、材料、秘籍、霓裳与装备",()=>{CloseStoneGift();part=GrantPart;});
        if(p.Child){
            SealText(x+9,533,"童年与启蒙",24,jade);
            Paragraph(x+9,577,$"同地的孩子从{world.I("playAge")}岁起可以踢毽子、聊天，见面{World.FriendsAfter}次成为儿时好友。{world.I("tutorAge")}岁起读书、学吐纳。远行要跟随监护人，满{(p.MatureAt-p.Born)/World.Year}岁自立。",18,22,5,ink,10);
            JadeDivider(x,742,w);
        }else{
            HeavenLink(506,"地名","引路",held?"选择目的地，或右键指定落脚处":
                "选择目的地，或按住 Shift 点地往返",
                ()=>{Open(Page.Places);sub=1;browse=world.Area[p.Site];});
            HeavenLink(626,"战争","斗法","选择对手、观战或查阅战报",OpenDuels,"F6");
        }
        if(held)Btn(x,759,w,36,"附身指令  H",()=>ChooseControl(p),0,17);
        Btn(x,807,208,49,"自定义信息  I",()=>OpenDivine(p),1,19);
        Btn(x+222,807,208,49,held?"退出附身  F":"附身  F",()=>ChangeControl(p),4,19);
    }

    string stoneDraft="";
    int stoneRecipient;
    bool StoneGiftOpen=>Inspecting&&part==GrantPart&&stoneRecipient!=0&&selected==stoneRecipient;
    bool EditingStones=>StoneGiftOpen&&GetViewport().GuiGetFocusOwner() is LineEdit;
    void BackFromGrant(){
        if(StoneGiftOpen)CloseStoneGift();
        else LeaveHeavenSection();
    }
    void CloseStoneGift(){
        stoneRecipient=0;stoneDraft="";
        // A queued TextChanged after Escape must not restore the previous recipient's draft.
        handlers.Remove(0);
        if(fields.Count>0)fields[0].Text="";
        hits.Clear();ResetFields();
    }
    void GrantCustomStones(Actor p){
        if(!StoneGiftOpen||p.Id!=selected||world.Get(p.Id)!=p||fields.Count==0||!fields[0].Visible)return;
        if(!int.TryParse(fields[0].Text.Trim(),System.Globalization.NumberStyles.None,null,out int amount)||amount<=0){
            Notice("请输入大于零的整数，最多可赐予 "+(int.MaxValue-p.Stones).ToString("N0")+" 枚");return;
        }
        if(!world.GiveStones(p,amount)){Notice($"灵石过多，最多还可赐予 {int.MaxValue-p.Stones:N0} 枚");return;}
        CloseStoneGift();
        Notice($"已赐予{p.Name} {amount:N0} 枚灵石，现有 {p.Stones:N0} 枚");
    }
    // Presets select a batch size. Only the final button or Enter commits the transfer.
    void GiftQuantity(string key,string draft,int x,int y,int width,int limit,string label,Action<string> change,Action<string> submit){
        int custom=width-298;
        var edit=Entry(key,draft,x,y,custom,change,0,17,submit);
        edit.PlaceholderText="数量";
        void Preset(string count,int offset){
            Btn(x+custom+offset,y,68,38,"+"+count,()=>{
                edit.ReleaseFocus();edit.Text=count;change(count);
            },draft==count?1:0,17);
        }
        if(limit>=10)Preset("10",10);
        if(limit>=100)Preset("100",88);
        Btn(x+width-132,y,132,38,label,()=>submit(edit.Text),4,17);
    }
    void ProfileGrants(Actor p){
        const int x=DetailX,w=DetailWidth;
        SealText(x,415,"赐予",25,jade);
        Btn(DetailEnd-112,386,112,39,"‹ 返回天道",LeaveHeavenSection,0,17);
        JadeDivider(x,440,w);
        bool hot=Hit(x,451,w,57,()=>{
            if(StoneGiftOpen){CloseStoneGift();return;}
            stoneRecipient=p.Id;stoneDraft="1";hits.Clear();ResetFields();
        });
        if(hot||StoneGiftOpen)SoftBox(x+3,453,w-6,53,celadon,14);
        Emblem("灵石",x+25,480,31,jade);
        T(x+53,487,"灵石",21,ink,-1,0,true);
        T(DetailEnd-45,486,$"现有 {p.Stones:N0} 枚",17,mute,272,2);
        T(DetailEnd-21,486,StoneGiftOpen?"−":"›",21,jade,30,1);
        if(StoneGiftOpen){
            T(x,536,"赐予数量",16,mute);
            GiftQuantity("stones-"+p.Id,stoneDraft,x,550,w,int.MaxValue-p.Stones,"赐灵石",v=>stoneDraft=v,_=>GrantCustomStones(p));
        }else T(x,548,p.OreCredit>0?$"待领矿款 {p.OreCredit:N0} 枚，月末有余额空间时自动入账。":"点选灵石，自定数量后确认赐予。",17,mute,w);
        Line(x,609,w,line);
        T(x,646,"随身物品",21,ink,-1,0,true);
        Btn(x,664,136,44,"赐材料  ›",()=>OpenTreasury("材料"),0,17);
        Btn(x+147,664,136,44,"赐法器  ›",()=>OpenTreasury("法器"),0,17);
        Btn(x+294,664,136,44,"赐符箓  ›",()=>OpenTreasury("符箓"),0,17);
        if(!p.Child){
            if(p.Sword==0)Btn(x,721,136,44,"赐予飞剑  ›",()=>OpenFlightGift(World.SwordKey),1,17);
            else T(x+68,750,"已有飞剑",17,mute,136,1);
            if(p.Boat==0)Btn(x+147,721,136,44,"赐予飞舟  ›",()=>OpenFlightGift(World.BoatKey),1,17);
            else T(x+215,750,"已有飞舟",17,mute,136,1);
            Btn(x+294,721,136,44,"赐予装备  ›",OpenArmory,0,17);
            if(ProfileHover(x+294,721,136,44))ProfileNote("赐予装备","选中合适的装备，点「天赐」直接穿上，不扣灵石。");
        }
        Btn(x,778,136,44,"赐予霓裳  ›",()=>OpenTreasury("霓裳"),0,17);
        Btn(x+147,778,136,44,"赠送秘籍  ›",()=>OpenTreasury("秘籍"),4,17);
        Btn(x+294,778,136,44,"宝阁全录  T",OpenTreasury,1,17);
        T(x,850,p.Child?"年幼时可收存秘籍，成年后方可研习。":"秘籍收入储物袋，点开该卷可选择「瞬间学习」。",16,mute,w);
        if(ProfileHover(x+294,778,136,44))ProfileNote("天道宝阁","点物品后可选择数量或自填，按回车或点「确认赐予」。");
    }
}
