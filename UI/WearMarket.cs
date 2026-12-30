using System.Globalization;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    readonly List<World.WearListing> garmentQuotes=[];
    (long Id,int Price) wearDraft;
    string wearAsk="";

    void WearListingControls(Actor p,Wearable item){
        if(item.Info.Myth||item.Info.Slot==BodySlot.Weapon)return;
        int listed=item.ListedBy==p.Id?item.Ask:0;
        if(wearDraft!=(item.Id,listed)){
            wearDraft=(item.Id,listed);
            wearAsk=(listed>0?listed:world.WearPrice(item.Info)).ToString(CultureInfo.InvariantCulture);
        }
        void Post(string raw){
            if(!int.TryParse(raw,NumberStyles.None,CultureInfo.InvariantCulture,out int price)||price<=0){
                wearMessage="请输入大于零的整数售价";return;
            }
            string error=world.SetWearListing(p,item,price);
            wearMessage=error==""?$"已在当地交易行寄售，售价 {price:N0} 灵石":error;
        }
        T(557,735,listed>0?"寄售价":"当地寄售",17,jade,109,0,true);
        Entry($"wear-ask/{item.Id}/{listed}",wearAsk,674,708,140,value=>wearAsk=value,10,17,Post);
        T(828,735,"灵石",16,mute,69);
        Btn(909,708,149,38,listed>0?"修改寄售价":"寄售此件",()=>Post(wearAsk),1,16);
        if(listed>0)Btn(1074,708,152,38,"撤下此件",()=>{
            string error=world.SetWearListing(p,item,0);
            wearMessage=error==""?"已撤下衣冠挂单":error;
        },0,16);
    }
    void WearExchange(Actor? p){
        PostingControls(p);
        if(exchangeDirty){
            world.ReadWearMarket(localOnly&&p!=null?p.Site:World.AllMarkets,garmentQuotes);
            garmentQuotes.RemoveAll(q=>!MatchesMarket(Armory.All[q.Pattern].Name)&&!MatchesMarket(world.Who(q.Owner))&&
                !MatchesMarket(LocationOf(world.Get(q.Owner)!.Site)));
        }
        MarketPages(garmentQuotes.Count,"暂无符合条件的衣冠挂单");
        if(garmentQuotes.Count==0)return;
        for(int id=index*MarketPerPage;id<Math.Min(garmentQuotes.Count,(index+1)*MarketPerPage);id++){
            var lot=garmentQuotes[id];
            var name=Armory.All[lot.Pattern].Name;
            if(MarketSlot(id,name,1,lot.Price))
                Hint(name,$"{lot.Grade} 阶 · 耐久 {lot.Durability} · {world.Who(lot.Owner)} · {LocationOf(world.Get(lot.Owner)!.Site)}");
        }
        var q=garmentQuotes[marketChoice];
        var item=Armory.All[q.Pattern];
        var seller=world.Get(q.Owner)!;
        QuoteDetail(item.Name,$"{q.Grade} 阶 · 耐久 {q.Durability}",LocationOf(seller.Site),seller.Name+" 寄售",q.Price);
        BuyOption(p,seller.Site,p==null?"选买家":world.WearPurchaseBlock(p,q),()=>{
            if(p!=null)Ask($"花费 {q.Price:N0} 灵石买下{seller.Name}寄售的{q.Grade}阶{item.Name}？",
                ()=>Traded(world.BuyWearListing(p,q),"已买入"+item.Name));
        });
    }
}
