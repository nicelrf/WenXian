using System.Globalization;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    readonly List<World.CaveListing> caveQuotes=[];
    (int Owner,int Site,int Ask) caveDraft;
    string cavePrice="";

    void CaveListingControls(Actor? p){
        T(SideX,400,"私人洞府",22,jade,-1,0,true);
        if(p==null||!world.Caves.TryGetValue(p.Cave,out var c)){
            T(SideX,447,p==null?"选择洞主可挂牌、改价或撤单。":"这位修士尚无私人洞府",17,mute,SideW);
            Paragraph(SideX,502,"选一位同界、得闲且尚无私人洞府的成年修士，可按挂牌价买入。",17,18,4,mute,10);
            return;
        }
        T(SideX,449,$"{world.Place(c.Site)}  ·  {c.Level} 级",19,ink,SideW);
        T(SideX,491,c.Ask>0?$"挂牌 {c.Ask:N0} 灵石":"尚未挂牌",17,jade,SideW);
        if(caveDraft!=(p.Id,c.Site,c.Ask)){
            caveDraft=(p.Id,c.Site,c.Ask);
            cavePrice=(c.Ask>0?c.Ask:c.Level*100).ToString(CultureInfo.InvariantCulture);
        }
        void Post(string raw){
            if(!int.TryParse(raw.Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int price)||price<=0){
                Notice("请输入大于零的整数挂牌价");return;
            }
            bool ok=world.SetCaveListing(p,c.Site,price);
            if(ok){index=0;exchangeDirty=true;}
            Notice(ok?$"洞府已挂牌，售价 {price:N0} 灵石":"洞府归属或挂牌条件已变");
        }
        T(SideX,548,"售价",17,mute);
        Entry($"cave/{p.Id}/{c.Site}/{c.Ask}",cavePrice,1047,522,175,value=>cavePrice=value,10,17,Post);
        T(1241,548,"灵石",17,mute);
        Btn(SideX,578,151,43,c.Ask>0?"改价":"挂牌",()=>Post(cavePrice),1,17);
        if(c.Ask>0)Btn(1155,578,150,43,"撤单",()=>{
            bool ok=world.SetCaveListing(p,c.Site,0);
            if(ok){index=0;exchangeDirty=true;}
            Notice(ok?"已撤下洞府挂单":"洞府归属已变");
        },0,17);
        Paragraph(SideX,682,"成交前洞主仍可居住。若洞府易主或损毁，挂牌自动撤下。",16,19,4,mute,10);
    }
    void CaveExchange(Actor? p){
        CaveListingControls(p);
        if(exchangeDirty){
            world.ReadCaveMarket(localOnly&&p!=null?world.OnMap(p):World.AllMarkets,caveQuotes);
            caveQuotes.RemoveAll(q=>!MatchesMarket(LocationOf(q.Site))&&!MatchesMarket(world.Who(q.Owner)));
        }
        MarketPages(caveQuotes.Count,"暂无符合条件的洞府挂牌");
        if(caveQuotes.Count==0)return;
        for(int id=index*MarketPerPage;id<Math.Min(caveQuotes.Count,(index+1)*MarketPerPage);id++){
            var lot=caveQuotes[id];
            if(MarketSlot(id,"洞府",1,lot.Price,caveLevel:lot.Level))
                Hint(LocationOf(lot.Site),$"{world.Maps[world.Area[lot.Site]].Name} · {lot.Level} 级 · {world.Who(lot.Owner)} · 灵气 {world.Aura(lot.Site):F2}");
        }
        var q=caveQuotes[marketChoice];
        string where=LocationOf(q.Site);
        QuoteDetail(where,$"{q.Level} 级  ·  {world.Who(q.Owner)}",world.Maps[world.Area[q.Site]].Name,$"灵气 {world.Aura(q.Site):F2}",q.Price);
        BuyOption(p,q.Site,p==null?"选买家":world.CavePurchaseBlock(p,q),()=>{
            if(p!=null)Ask($"花费 {q.Price:N0} 灵石买下{where}的{q.Level}级洞府？成交后洞府归{p.Name}。",
                ()=>Traded(world.BuyCave(p,q),$"已买入洞府，支付 {q.Price:N0} 灵石"));
        },true);
    }
}
