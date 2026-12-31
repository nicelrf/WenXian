using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    enum MarketTab { Goods, Silks, Garments, Caves }
    MarketTab marketTab;
    readonly List<World.PublicQuote> marketLines=[];
    bool myListings,exchangeDirty,localOnly,pickingTrader;
    (Page Page,int Index,int Sub,string Filter) marketOrigin;
    Func<int>? pendingQuote;
    int traderId,traderMap,priorMarketPage;
    string marketQuery="",traderQuery="";
    World.RobeListing? fittingOrder;
    Actor[] traders=[];
    const int SideX=990,SideW=320;

    void OpenExchange(Actor? initial=null){
        var person=world.Get(world.PossessedId)??initial??world.Get(selected);
        marketOrigin=(view,index,sub,filter);
        Open(Page.Exchange);
        marketTab=MarketTab.Goods;
        pickingTrader=false;toastLife=0;
        SetTrader(person);
    }
    void CloseExchange(){
        if(pickingTrader){CloseTraderPicker();return;}
        hits.Clear();traders=[];marketLines.Clear();silks.Clear();consignments.Clear();
        caveQuotes.Clear();garmentQuotes.Clear();
        Open(marketOrigin.Page);
        (index,sub,filter)=(marketOrigin.Index,marketOrigin.Sub,marketOrigin.Filter);
    }
    void SetTrader(Actor? p){
        traderId=p is {Child:false}?p.Id:0;
        localOnly=traderId!=0&&world.MarketOf(p!)>=0;
        ChangeMarketTab(marketTab);
    }
    void ChangeMarketTab(MarketTab tab){
        pendingQuote=null;myListings=false;marketTab=tab;marketQuery="";caveDraft=default;marketChoice=0;silkDye=0;
        exchangeDirty=true;index=0;ResetFields();
    }
    void PickTrader(int map=-1,World.RobeListing? garment=null){
        if(world.PossessedId!=0){Notice("附身期间只可使用本人的灵石");return;}
        fittingOrder=garment;traderMap=map;traderQuery="";priorMarketPage=index;
        pickingTrader=true;FindTraders("");ResetFields();
    }
    void CloseTraderPicker(){
        pickingTrader=false;index=priorMarketPage;traders=[];ResetFields();hits.Clear();
    }
    void FindTraders(string query){
        traderQuery=query;index=0;
        string term=query.Trim();
        traders=world.People.Where(a=>!a.Child&&
            (traderMap<0||world.MarketOf(a)==traderMap)&&
            (fittingOrder is not {} lot||a.Id!=lot.Owner&&world.OutfitOf(a).Body==lot.Body&&!a.OwnsRobe(lot.Number)&&
                world.CanFitRobe(a,lot.Number,0))&&
            (term==""||a.Name.Contains(term)||a.Id.ToString()==term||LocationOf(a.Site).Contains(term)))
            .OrderByDescending(World.OpenShop).ThenBy(a=>a.Id).ToArray();
    }
    string LocationOf(int site)=>world.Place(site);
    string MarketName(int site)=>world.Maps[world.Area[site]].Name;
    void TraderPicker(){
        string scope=traderMap>=0?world.Maps[traderMap].Name:"各界";
        Modal("选择修士",scope+(fittingOrder!=null?"   ·   仅列出合身且尚未拥有此款的买家。":"   ·   只指定本次交易的收付款人，地图选择保持不变。"),155,54,1130,793);
        Entry("market-trader",traderQuery,557,79,397,FindTraders,28,17).PlaceholderText="姓名、编号或所在地";
        T(1029,106,$"共 {traders.Length:N0} 人",17,jade,126,1);
        Fill(194,184,1052,42,paperInset);
        T(217,212,"修士",17,jade);T(425,212,"所在地",17,jade);
        T(829,212,"可用灵石",17,jade,147,2);T(941,212,"行止",17,jade);
        if(traders.Length==0)T(720,428,"没有符合条件的成年修士",19,mute,928,1);
        Pager(traders.Length,9,720,774);
        for(int i=0;i<9&&index*9+i<traders.Length;i++){
            var a=traders[index*9+i];int y=229+i*58;
            bool hot=Hit(194,y,1052,57,()=>{
                int tint=silkDye;
                var restore=SelectedQuote();
                CloseTraderPicker();SetTrader(a);
                pendingQuote=restore;silkDye=tint;
            });
            if(hot||a.Id==traderId)Fill(194,y,1052,57,celadon);
            T(216,y+35,a.Name,19,jade,182,0,true);
            T(425,y+35,LocationOf(a.Site),17,ink,275);
            T(829,y+35,a.Available.ToString("N0"),18,ink,150,2);
            T(941,y+35,a.Moving?"赶路中":World.OpenShop(a)?"得闲":"忙碌",17,mute);
            T(1161,y+35,"选择  ›",18,jade,108,1,true);Line(194,y+57,1052,line);
        }
    }
    bool MatchesMarket(string value)=>marketQuery.Length==0||value.Contains(marketQuery.Trim(),StringComparison.OrdinalIgnoreCase);
    void Traded(bool ok,string message){
        exchangeDirty=true;
        Notice(ok?message:"报价、余货或交易条件已变，未扣款");
    }
    void ExchangePage(){
        if(pickingTrader){TraderPicker();return;}
        var p=world.Get(traderId);
        string hint=marketTab switch{
            MarketTab.Caves=>"洞府按所在界交易。成交时交割洞府并支付灵石。",
            MarketTab.Garments=>"衣冠为带属性的装备。按 F7 到「随身 → 整备」挂牌，同一小世界内均可交易。",
            MarketTab.Silks=>world.TreasuryClosed?"宝阁已关闭。仍可向本界修士购买合身的霓裳。":
                world.ClosedShelves.Contains("霓裳")?"宝阁已停售霓裳。仍可向本界修士购买合身的霓裳。":
                "霓裳可换色，不加属性。本界寄售由原主收款，宝阁供应按全界余量出售。",
            _=>"每个小世界独立报价。同界可隔海交易，卖家赶路时仍可收款。"
        };
        Modal("交易行",hint,90,45,1260,810);
        string[] tabs=["物品","霓裳","衣冠","洞府"];
        string[] icons=["储物","衣橱","衣冠","洞府"];
        for(int i=0;i<tabs.Length;i++){
            var tab=(MarketTab)i;
            ArchiveTab(365+i*147,69,139,44,tabs[i],()=>ChangeMarketTab(tab),marketTab==tab,19,icons[i]);
        }
        if(marketTab==MarketTab.Goods&&p!=null)
            ArchiveTab(1034,69,176,44,"我的寄售",()=>myListings=!myListings,myListings,18,"卷宗");
        Entry("market-query",marketQuery,129,174,341,v=>{marketQuery=v;index=0;marketChoice=0;exchangeDirty=true;},32,17)
            .PlaceholderText=marketTab==MarketTab.Silks?"查款号、衣名或卖家":marketTab==MarketTab.Goods?"查物品或界名":"查物品、界名或地点";
        Btn(481,174,72,38,"清空",()=>{marketQuery="";index=marketChoice=0;exchangeDirty=true;ResetFields();});
        void Scope(bool local){localOnly=local;index=marketChoice=0;exchangeDirty=true;}
        ArchiveTab(676,174,143,38,"各界行情",()=>Scope(false),!localOnly);
        string localLabel=marketTab==MarketTab.Caves?"本界":"本界寄售";
        if(p!=null&&world.MarketOf(p)>=0)
            ArchiveTab(836,174,116,38,localLabel,()=>Scope(true),localOnly);
        else T(894,199,localLabel,17,mute,112,1);
        Fill(969,174,1,637,line);
        MarketAccount(p);
        if(marketTab==MarketTab.Caves)CaveExchange(p);
        else if(marketTab==MarketTab.Garments)WearExchange(p);
        else if(marketTab==MarketTab.Silks)SilkExchange(p);
        else GoodsExchange(p);
        exchangeDirty=false;
    }
    void MarketAccount(Actor? p){
        Line(1007,344,286,line);
        T(1010,207,"交易修士",16,jade);
        if(world.PossessedId==0)
            Btn(1176,186,118,35,p==null?"选择修士":"更换修士",()=>PickTrader(),5,16);
        if(p==null){
            T(1010,262,"只看行情",24,ink,275,0,true);
            T(1010,307,"买卖前，先选择一位成年修士。",16,mute,289);
            return;
        }
        T(1010,258,p.Name,22,ink,187,0,true);
        T(1290,256,p.Moving?"赶路中":World.OpenShop(p)?"得闲":"忙碌",16,mute,97,2);
        T(1010,292,LocationOf(p.Site),16,mute,283);
        T(1010,324,$"可用  {p.Available:N0} 灵石",18,jade,288);
    }
    void PostingControls(Actor? p){
        if(p==null){
            T(SideX,401,"查看各界报价",22,jade,-1,0,true);
            Paragraph(SideX,448,"点「选买家」查看同界修士。也可以点上方「选择修士」，按姓名、编号或地点查找。",17,18,5,mute,10);
            return;
        }
        T(SideX,399,"本人寄售",22,jade,-1,0,true);
        Btn(1185,368,122,42,p.Withhold?"恢复寄售":"停止寄售",()=>{
            if(world.SetConsignment(p,p.Withhold)){
                index=0;exchangeDirty=true;
                Notice(p.Withhold?"已暂停寄售和见面赠礼，仍可买入":"已恢复寄售和见面赠礼");
            }
        },p.Withhold?1:0,17);
        Line(SideX,430,SideW,line);
        T(SideX,471,p.Withhold?"寄售和见面赠礼已暂停":$"在售余货  {p.Asks?.Count??0} 笔",18,ink);
        if(world.MarketOf(p)>=0&&marketTab==MarketTab.Goods){
            var (count,orders,mature)=world.LocalOrders(p.Site);
            T(SideX,511,$"本界 {count:N0} 人 · {orders:N0} 单 · 满月 {mature:N0} 单",16,mute,SideW);
        }
        T(SideX,548,$"累计售出  {p.Shop.Sales:N0} 笔",17,mute);
        T(SideX,585,$"累计收入  {p.Shop.Revenue:N0} 灵石",17,mute);
        T(SideX,622,$"累计支出  {p.Shop.Spent:N0} 灵石",17,mute);
        Line(SideX,646,SideW,line);
        Paragraph(SideX,686,"本界通售余货。跨界时撤单，落地后重新挂牌。暂停期间也不会主动赠出材料或丹药。衣冠和霓裳保留原价，恢复时重新上架。洞府需单独撤单。",16,19,5,mute,10);
    }
    // Choosing a buyer can narrow the list or reorder it. Match the lot by identity.
    Func<int>? SelectedQuote(){
        int id=marketChoice;
        if(marketTab==MarketTab.Silks&&id<silks.Count){
            var robe=silks[id];
            return ()=>silks.FindIndex(q=>q.Number==robe.Number&&q.Order==robe.Order);
        }
        if(marketTab==MarketTab.Caves&&id<caveQuotes.Count){
            var cave=caveQuotes[id];
            return ()=>caveQuotes.IndexOf(cave);
        }
        if(marketTab==MarketTab.Garments&&id<garmentQuotes.Count){
            var wear=garmentQuotes[id];
            return ()=>garmentQuotes.IndexOf(wear);
        }
        if(marketTab==MarketTab.Goods&&id<marketLines.Count){
            var (site,item)=marketLines[id];
            return ()=>marketLines.FindIndex(q=>world.Area[q.Site]==world.Area[site]&&q.Item.Product==item.Product);
        }
        return null;
    }
    void BuyOption(Actor? p,int site,string block,Action buy){
        const int y=699;
        if((p==null||world.MarketOf(p)!=world.Area[site])&&world.PossessedId==0)
            Btn(824,y+10,105,39,"选买家",()=>PickTrader(world.Area[site]),0,16);
        else if(block=="")Btn(824,y+10,105,39,"买入",buy,1,17);
        else T(875,y+35,block,15,mute,142,1);
    }
    static string OrderCondition(string block)=>block switch{
        "自有"=>"此处仅有本人寄售的货物。","忙碌"=>"待修士得闲后再交易。",
        "不足"=>"可用灵石不足。","预留"=>"须预留修行所需的灵石。","已购"=>"本刻已购买，继续推演后可再询价。",
        "已满"=>"储物袋中这种材料已达上限。","异界"=>"须在同一小世界才能买入。","选买家"=>"先选一位本界修士。",
        "不需"=>"已有足够存货，或此物不符合当前需要。",_=>block
    };
    void GoodsExchange(Actor? p){
        if(myListings)PostingControls(p);
        if(exchangeDirty){
            world.ReadExchange(p,localOnly,marketLines);
            if(marketQuery.Length!=0)marketLines.RemoveAll(q=>!MatchesMarket(q.Item.Name)&&!MatchesMarket(MarketName(q.Site)));
            static int Group(World.MarketLine quote)=>quote.IsManual?1:quote.IsSupply?2:quote.Product/32>=Exchange.Pill?0:3;
            marketLines.Sort(static (a,b)=>{
                int group=Group(a.Item).CompareTo(Group(b.Item));
                if(group!=0)return group;
                int item=a.Item.Product.CompareTo(b.Item.Product);
                if(item!=0)return item;
                int cost=a.Item.Price.CompareTo(b.Item.Price);
                return cost!=0?cost:a.Site.CompareTo(b.Site);
            });
        }
        MarketPages(marketLines.Count,"暂无符合条件的物品挂单");
        if(marketLines.Count==0){
            if(!myListings)T(1150,499,"尚无可选货物",19,mute,300,1);
            return;
        }
        for(int id=index*MarketPerPage;id<Math.Min(marketLines.Count,(index+1)*MarketPerPage);id++){
            var (site,q)=marketLines[id];
            if(MarketSlot(id,q.Name,q.Total,q.Price))Hint(q.Name,MarketName(site)+$"  ·  在售 {q.Total:N0}  ·  每件 {q.Price:N0} 灵石\n"+OrderCondition(q.Blocked));
        }
        var (place,offer)=marketLines[marketChoice];
        int dy=marketLines.Count<=8?-88:marketLines.Count<=16?-44:0;
        Line(139,697+dy,807,line);
        T(263,741+dy,world.PostedSource(place,offer.Product,p),19,ink,237,1,true);
        T(263,768+dy,MarketName(place),15,mute,237,1);
        Emblem("前往",411,734+dy,25,jade);
        T(545,741+dy,offer.Name+" × 1",18,ink,205,1,true);
        Emblem("前往",681,734+dy,25,jade);
        T(824,741+dy,p==null||world.MarketOf(p)!=world.Area[place]?"待选本界买家":p.Name,18,jade,222,1,true);
        if(myListings)return;
        if(!ItemIcon(offer.Name,1065,444,106,offer.IsManual||offer.Name.StartsWith("抄本·"),grid:true))Emblem("储物",1065,444,64,jade);
        T(1137,429,offer.Name,21,ink,170,0,true);
        T(1137,466,$"在售 {offer.Total:N0}",17,mute,170);
        if(offer.Mine>0)T(1137,496,$"本人 {offer.Mine:N0}",16,mute,170);
        Line(1007,536,286,line);
        T(1012,582,"数量",18,mute);
        T(1288,582,"每次 1 件",19,ink,200,2);
        T(1012,634,"合计",18,mute);
        T(1288,634,$"{offer.Price:N0} 灵石",22,jade,201,2,true);
        if(offer.Blocked!="")Paragraph(1012,679,OrderCondition(offer.Blocked),16,17,2,mute);
        if((p==null||world.MarketOf(p)!=world.Area[place])&&world.PossessedId==0)
            Btn(1010,725,281,54,"选本界买家",()=>PickTrader(world.Area[place]),1,20);
        else if(p!=null&&offer.Blocked=="")
            Btn(1010,725,281,54,"买 入",()=>Traded(world.MarketOf(p)==world.Area[place]&&world.BuyPosted(p,offer.Product,offer.Price),
                $"已买入{offer.Name}，支付 {offer.Price:N0} 灵石"),1,21);
        else T(1150,760,"暂不可买",20,mute,261,1,true);
    }
}
