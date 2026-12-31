using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    int silkDye;
    readonly List<World.RobeListing> consignments=[];
    readonly List<(int Number,World.RobeListing? Order,string Label)> silks=[];
    string SilkLabel(Actor? p,int number,char? cut=null){
        char body=cut??(p==null?'B':world.OutfitOf(p).Body);
        string code=$"{body}{number:000}",name=profileArt.RobeName(code);
        return code==name?World.RobeTitle(number):code+"  "+name;
    }
    void GiftSilk(Actor p,int number,int dye){
        if(view!=Page.Treasury||selected!=p.Id)return;
        if(!world.CanFitRobe(p,number,dye))dye=0;
        Notice(world.GiveRobe(p,number,dye)?$"已赐予{p.Name} {world.OutfitOf(p).Title}，已换上":"此款已拥有或暂时无法赐予");
    }
    void TrySilk(Actor? p,int number,int x,int y,int width){
        if(p!=null&&!world.CanFitRobe(p,number,0)){
            T(x+width/2,y+width*2/3,"此款不合身",17,mute,width,1);return;
        }
        if(p!=null&&!world.CanFitRobe(p,number,silkDye))silkDye=0;
        var preview=p==null?new ProfileLook(20,$"B{number:000}",silkDye,0,0,1):
            ProfileLook.Wearing(world,p,world.OutfitOf(p,number,silkDye));
        if(profileArt.Get(preview,true) is {} image)DrawProfilePicture(image,x,y,width);
        else T(x+width/2,y+width*2/3,"暂无试穿图",17,mute,width,1);
    }
    void SilkShades(Actor? p,int number,int x,int y,int step){
        for(int d=0;d<Attire.Silks.Length;d++){
            int dye=d;
            if(p==null||world.CanFitRobe(p,number,d))
                Btn(x+d*step,y,step-4,37,Attire.Silks[d],()=>silkDye=dye,silkDye==d?1:0,16);
            else T(x+d*step+step/2,y+24,"暂缺",15,mute,step-4,1);
        }
    }
    void TreasurySilk(Actor? p,Treasure item,int number){
        TrySilk(p,number,735,312,294);
        T(1053,347,SilkLabel(p,number),19,jade,234,0,true);
        Paragraph(1053,390,item.Detail,16,14,5,mute,10);
        if(p==null){
            Paragraph(1053,570,"图中为示例衣样。选中修士后，按本人体型试穿、赐予或购买。",17,13,6,ink,10);
        }else{
            T(1053,547,$"可用 {p.Available:N0} 灵石",17,ink,232);
            if(p.OwnsRobe(number)){
                bool on=p.WornRobe==number&&p.RobeDye==silkDye;
                T(1053,594,on?"已穿在身上":"衣橱已有此款",18,jade);
                if(!on)Btn(1053,631,228,48,p.RobeAsks?.ContainsKey(number)==true?"撤单并换穿":"免费换穿",
                    ()=>Notice(world.WearRobe(p,number,silkDye)?"已换上 "+world.OutfitOf(p).Title:"此款暂不能换穿"),1,17);
            }else{
                string reason=world.PurchaseBlock(p,item.Key);
                if(world.GiftLimit(p,item.Key)>0)
                    Btn(1053,573,228,47,"直接赐予并换上",()=>GiftSilk(p,number,silkDye),4,18);
                if(reason=="")Btn(1053,639,228,47,"购买并换上",()=>
                    Notice(world.BuyRobe(p,number,silkDye)?"已购入并换上 "+world.OutfitOf(p).Title:"未能购入"),1,18);
                else{
                    T(1053,662,reason,16,red,232);
                    if(world.OfferFor(item).Available(1)&&p.Available<world.OfferFor(item).Price&&
                        !p.Child&&world.CanFitRobe(p,number,0)&&world.MemberOf(p) is {WildCourt:true} s&&world.WithdrawalBlock(s,p,true)=="")
                        Btn(1053,688,228,44,p.Id==s.Leader?"公库补差并购入":"申请补差并购入",()=>
                            Notice(world.RobeGrant(p,number)&&world.BuyRobe(p,number,silkDye)?"已购入并换上":"未获补差，暂未购入"),1,16);
                }
            }
        }
        SilkShades(p,number,735,755,111);
        T(149,808,"每款只需获得一次。天赐不扣灵石，也不占宝阁余量。",16,mute,541);
    }
    void SilkExchange(Actor? p){
        if(exchangeDirty){
            silks.Clear();
            world.ReadRobeMarket(localOnly&&p!=null?p.Site:World.AllMarkets,consignments);
            foreach(var q in consignments){
                string title=SilkLabel(p,q.Number,q.Body);
                if(MatchesMarket(title)||MatchesMarket(World.RobeTitle(q.Number))||MatchesMarket(world.Who(q.Owner))||MatchesMarket(LocationOf(q.Site)))
                    silks.Add((q.Number,q,title));
            }
            foreach(var item in world.Catalogue().Values){
                if(item.Category!="霓裳"||!world.OfferFor(item).Available(1))continue;
                int n=World.RobeNumber(item.Key);
                string title=SilkLabel(p,n);
                if(MatchesMarket(title)||MatchesMarket(item.Name)||MatchesMarket("天道宝阁"))
                    silks.Add((n,null,title));
            }
        }
        MarketPages(silks.Count,world.TreasuryClosed?"宝阁已关闭，暂无符合条件的霓裳寄售":world.ClosedShelves.Contains("霓裳")?"宝阁已停售霓裳，暂无符合条件的寄售":"暂无符合条件的霓裳");
        if(silks.Count==0)return;
        char cut=p==null?'B':world.OutfitOf(p).Body;
        for(int id=index*MarketPerPage;id<Math.Min(silks.Count,(index+1)*MarketPerPage);id++){
            var (n,order,label)=silks[id];
            var terms=world.OfferFor(world.Catalogue()[World.RobeKey(n)]);
            bool owned=p!=null&&p.OwnsRobe(n)&&(order==null||order.Value.Body==cut);
            if(MarketSlot(id,World.RobeTitle(n),order!=null?1:terms.Remaining,order?.Price??terms.Price,order?.Body??cut,owned:owned))
                Hint(label,(order is {} lot?LocationOf(lot.Site)+"  ·  "+world.Who(lot.Owner)+" 寄售":"天道宝阁  ·  按体型裁制")+(owned?"  ·  已拥有":""));
        }
        var (number,listing,name)=silks[marketChoice];
        var supply=world.OfferFor(world.Catalogue()[World.RobeKey(number)]);
        int price=listing?.Price??supply.Price;
        QuoteDetail(name,listing is {} orderInfo?world.Who(orderInfo.Owner)+" 寄售":"按体型裁制",
            listing is {} here?LocationOf(here.Site):"天道宝阁",listing!=null?"仅此一件":
            supply.Remaining<0?"不限量":$"余 {supply.Remaining:N0} 件",price);
        var model=listing is {} row&&(p==null||world.OutfitOf(p).Body!=row.Body)?world.Get(row.Owner):p;
        TrySilk(model,number,1048,361,204);
        T(1150,661,name,17,jade,SideW,1,true);
        SilkShades(model,number,990,676,65);
        if(p==null||listing is {} remote&&world.MarketOf(p)!=world.Area[remote.Site]&&world.PossessedId==0){
            if(world.PossessedId==0)
                Btn(1006,745,288,47,"选择买家",()=>PickTrader(listing is {} sale?world.Area[sale.Site]:-1,garment:listing),1,17);
            else T(1150,777,"成年后可交易",17,mute,SideW,1);
            return;
        }
        string key=World.RobeKey(number);
        string reason=listing is {} quote?world.RobePurchaseBlock(p,quote):world.PurchaseBlock(p,key);
        if(reason!="")T(1150,775,reason,17,mute,SideW,1);
        else Btn(1006,745,288,47,$"买入并换上  ·  {price:N0} 灵石",()=>{
            int dye=silkDye;
            string source=listing is {} lot?world.Who(lot.Owner):"天道宝阁";
            Ask($"{p.Name}花费 {price:N0} 灵石向{source}买入{name}（{Attire.Silks[dye]}）并换上？",()=>{
                bool ok=listing is {} lot?world.BuyRobeListing(p,lot,dye):
                    world.OfferFor(world.Catalogue()[key]).Price==price&&world.BuyRobe(p,number,dye);
                Traded(ok,"已买入并换上 "+name);
            });
        },1,17);
    }
}
