using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    Treasure? focusItem;
    string treasurePrice="",treasureCount="",treasureFilter="",giftAmount="";
    bool unlimited,offerListed;
    int treasureRecipient;
    bool supplyMode;
    bool ManagingSupply=>view==Page.Treasury&&supplyMode;
    Treasure[] shelf=[];
    void OpenTreasury()=>OpenTreasury("");
    void OpenTreasury(string category){
        if(StoneGiftOpen)CloseStoneGift();
        supplyMode=false;
        Open(Page.Treasury);
        toastLife=0;
        FilterTreasury(category);
    }
    void OpenFlightGift(string key){
        OpenTreasury(world.Catalogue()[key].Name);
        PickTreasure(world.Catalogue()[key]);
    }
    void ToggleSupply(){
        if(view!=Page.Treasury)return;
        var previousItem=focusItem;
        supplyMode=!supplyMode;
        hits.Clear();ResetFields();toastLife=0;
        FilterTreasury(supplyMode&&previousItem is {GiftOnly:true}?"":treasureFilter);
        int position=Array.IndexOf(shelf,previousItem);
        if(position>=0){index=position/treasuryGrid.Capacity;EditOffer(previousItem);}
    }
    void PickTreasure(Treasure item){
        hits.Clear();ResetFields();EditOffer(item);
        if(ManagingSupply||item.Key==World.PillKey||World.RobeNumber(item.Key)!=0||world.Get(selected) is not {} p)return;
        treasureRecipient=p.Id;giftAmount="1";
    }
    bool GrantItem(Actor p,Treasure item,int count=1){
        if(selected!=p.Id||world.Get(p.Id)!=p)return false;
        if(!world.GiveTreasure(p,item.Key,count)){
            int limit=world.GiftLimit(p,item.Key);
            Notice(limit==0?"无法再接收此物":$"本次最多可赐予 {limit:N0} 件，请调整数量");
            return false;
        }
        Notice($"已赐予{p.Name} {item.Name}"+(count>1?$" × {count:N0}":""));
        return true;
    }
    void CustomTreasure(Actor p,Treasure item){
        if(item.Key==World.PillKey||World.RobeNumber(item.Key)>0)return;
        if(treasureRecipient!=p.Id){
            T(149,804,"点选物品后，可在此填写数量并确认赐予。",16,mute,535);
            return;
        }
        int limit=world.GiftLimit(p,item.Key);
        if(limit<=0){T(149,804,"当前无法赐予此物",17,red,535);return;}
        int field=used;
        void Submit(string value){
            if(view!=Page.Treasury||ManagingSupply||treasureRecipient!=p.Id||focusItem!=item||field>=fields.Count||!fields[field].Visible)return;
            if(!int.TryParse(value.Trim(),System.Globalization.NumberStyles.None,null,out int n)||n<1){
                Notice($"请输入正整数，本次最多可赐予 {world.GiftLimit(p,item.Key):N0} 件");return;
            }
            if(!GrantItem(p,item,n))return;
            // TextChanged can still arrive after an immediate Enter in the same frame.
            handlers.Remove(field);
            treasureRecipient=0;giftAmount="";hits.Clear();ResetFields();
        }
        SoftBox(148,770,548,53,paperInset,14);
        T(161,803,"数量",16,mute,48);
        GiftQuantity($"gift-{p.Id}-{item.Key}",giftAmount,212,778,472,limit,"确认赐予",v=>giftAmount=v,Submit);
    }
    void FilterTreasury(string value){
        treasureFilter=value;index=0;silkDye=0;
        string key=value.Trim();
        shelf=world.Catalogue().Values.Where(t=>!ManagingSupply||!t.GiftOnly).Where(t=>(t.Category+t.Name).Contains(key,StringComparison.OrdinalIgnoreCase)||
            key=="材料"&&t.Category=="工具"||
            t.Category=="霓裳"&&SilkLabel(ManagingSupply?null:world.Get(selected),World.RobeNumber(t.Key)).Contains(key,StringComparison.OrdinalIgnoreCase)||
            t.Category is "攻击法器" or "防御法器"&&(key=="炼气法器"||key=="炼气"+t.Category)).ToArray();
        EditOffer(shelf.FirstOrDefault());
    }
    void EditOffer(Treasure? item){
        focusItem=item;giftAmount="";treasureRecipient=0;
        if(!ManagingSupply||item==null||item.GiftOnly)return;
        var terms=world.ShelfOffer(item);
        offerListed=terms.Listed;
        treasurePrice=terms.Price.ToString();unlimited=terms.Remaining<0;
        treasureCount=unlimited?"1":terms.Remaining.ToString();
    }
    void ApplyOffer(Treasure item){
        if(!ManagingSupply||item.GiftOnly)return;
        if(!int.TryParse(treasurePrice,out int price)||price is <0 or >1000000){
            Notice("单价须为 0 至 1,000,000 的整数");return;
        }
        int count=-1;
        if(!unlimited&&(!int.TryParse(treasureCount,out count)||count<0)){
            Notice("请输入非负整数作为全界剩余数量");return;
        }
        var next=new Offer(price,count,offerListed);
        if(next==world.ShelfOffer(item)){Notice("这件货品的供应没有变化");return;}
        string stock=count<0?"不限量":$"剩余 {count:N0} 件";
        Ask($"确认更改「{item.Name}」的全界供应？\n{(next.Listed?"上架":"下架")}，单价 {price:N0} 灵石，{stock}。",()=>{
            if(!ManagingSupply||!world.SetOffer(item.Key,next)){Notice("货品已变动，未应用");return;}
            EditOffer(item);ResetFields();Notice("已调整 "+item.Name+"，全界即时生效");
        });
    }
    void ToggleTreasury(){
        bool closing=!world.TreasuryClosed;
        Ask(closing?"关闭本世界的天道宝阁？\n修士和宗门将停止向宝阁采购，交易行和天赐照常。\n重新开启时保留各货品的价格、余量和上下架状态。":
            "重新开启本世界的天道宝阁？\n修士和宗门可按现有价格、余量和上下架设置采购。",()=>{
            world.SetTreasuryClosed(closing);
            ResetFields();
            Notice(closing?"天道宝阁已关闭，交易行和天赐照常":"天道宝阁已开启");
        });
    }
    void SupplyCategories(){
        T(735,316,"按品类售卖",19,jade,174,0,true);
        T(1288,316,"点选切换，不改变单件上下架和余量",15,mute,370,2);
        for(int i=0;i<World.TreasuryCategories.Length;i++){
            string category=World.TreasuryCategories[i];
            bool stopped=world.ClosedShelves.Contains(category);
            Btn(735+i%4*141,331+i/4*49,131,38,category+(stopped?" · 停":" · 售"),()=>{
                Ask(stopped?$"恢复「{category}」售卖？\n按单件原有上下架、价格和余量供应。":
                    $"暂停出售「{category}」？\n全界宝阁暂停供应此类货品，私人寄售不受影响。",()=>{
                    if(ManagingSupply&&world.SetShelfClosed(category,!stopped))
                        Notice(category+(stopped?"已恢复售卖":"已停售")+(world.TreasuryClosed?"，全阁仍关闭":""));
                });
            },stopped?2:0,15);
        }
    }
    void TreasuryPage(){
        bool manage=ManagingSupply;
        bool closed=world.TreasuryClosed;
        var p=manage?null:world.Get(selected);
        bool hasOffers=shelf.Any(item=>!item.GiftOnly);
        string hint=manage?(closed?"全阁已关闭，仍可编辑货架。开启后按品类和单件设置供应。":
            "仅影响当前世界，切换货品会放弃未应用的单件修改。"):
            closed?"宝阁已关闭，天赐及修士之间的交易照常。":
            treasureFilter=="霓裳"?"点图标试穿，已入衣橱的款式可免费换色。":
            p==null?"点图标查看详情，选中修士后可赐物或代购。":
            "点物品选择赐予数量，右侧可代购。抄本共用抄录额度，筑基丹仅可购买。";
        Modal(manage?"宝阁供应":"天道宝阁",hint,112,55,1216,790);
        Btn(969,123,152,34,manage?"‹ 返回宝阁":"管理货架",ToggleSupply,manage?0:1,16);
        Btn(1136,123,155,34,closed?"开启天道宝阁":"关闭天道宝阁",ToggleTreasury,closed?1:2,16);
        if(p!=null)T(315,108,"修士  "+p.Name,19,jade,175,0,true);
        const int x=148,left=735,right=1290;
        // The search box and the shortcuts share a single active filter.
        string[] categories=["霓裳","丹药","法器","符箓","图谱","功法抄本","秘籍","材料"];
        int tab=496;
        foreach(string term in categories){
            if(manage&&term=="秘籍")continue;
            int span=term.Length>2?110:83;
            bool active=treasureFilter==term;
            ArchiveTab(tab,81,span,39,term,()=>{
                FilterTreasury(active?"":term);
                ResetFields();
            },active,17);
            tab+=span+5;
        }
        T(x,206,"查找",17,mute);
        Entry("shopSearch",treasureFilter,x+55,180,330,FilterTreasury,30,17).PlaceholderText="品名或类别，如炼气法器";
        Btn(544,180,65,38,"清空",()=>{FilterTreasury("");ResetFields();});
        T(694,206,$"{shelf.Length} 项",15,mute,82,2);
        int per=treasuryGrid.Capacity;
        Pager(shelf.Length,per,554,728);
        int first=index*per;
        if(shelf.Length>0&&Array.IndexOf(shelf,focusItem,first,Math.Min(per,shelf.Length-first))<0)
            EditOffer(shelf[first]);
        if(shelf.Length==0)T(422,398,"没有符合条件的物品",18,mute,450,1);
        char cut=p==null?'B':world.OutfitOf(p).Body;
        for(int i=0;i<per&&first+i<shelf.Length;i++){
            var item=shelf[first+i];
            int robe=World.RobeNumber(item.Key);
            var sale=item.GiftOnly?default:world.ConfiguredOffer(item);
            bool hot=PricedSlot(treasuryGrid,i,item.Name,sale.Remaining,item.GiftOnly?null:sale.Price,
                item==focusItem,()=>PickTreasure(item),sale.Listed,item.Category=="功法抄本",cut,
                owned:robe>0&&p!=null&&p.OwnsRobe(robe),stopped:world.ClosedShelves.Contains(item.Category));
            if(hot&&GetViewport().GuiGetFocusOwner() is not LineEdit){
                string label=robe>0?SilkLabel(p,robe):item.Name;
                string supply=item.GiftOnly?"仅天赐":world.ClosedShelves.Contains(item.Category)?"品类停售":!sale.Listed?"已下架":sale.Remaining<0?"不限量":$"余 {sale.Remaining:N0} 件";
                long held=p==null?0:World.TreasureHeld(p,item.Key);
                Hint(label,item.Category+"  ·  "+supply+(held>0?$"  ·  持有 {held:N0}":"")+"\\n"+item.Detail);
            }
        }
        Fill(715,179,1,628,line);
        if(manage)SupplyCategories();
        if(focusItem is not {} t)return;
        if(p!=null&&World.RobeNumber(t.Key)==0){
            string action=t.Key==World.PillKey?"仅可购买":world.ScrollLaw(t.Key)?.CopiesLeft==0?"抄录已满":t.Name;
            T(149,752,action,16,jade,171,0,true);
            T(400,752,"持有 "+SlotNumber(World.TreasureHeld(p,t.Key)),14,mute,112,2);
        }else if(p==null&&hasOffers)T(149,752,"单价以灵石计    ·    ∞ 不限量",15,mute,252);
        ItemIcon(t.Name,left+17,198,46,t.Category=="功法抄本",cut);
        T(left+42,207,t.Name,26,jade,505,0,true);
        if(t.GiftOnly){
            Paragraph(left,250,t.Detail,17,29,4,ink,6);
            T(left,355,"宝阁仅可天赐，持有人可在交易行寄售余货",18,jade,540,0,true);
            bool manual=World.SecretKey(t.Key,out var secret);
            if(manual){
                T(left,391,"左侧赐卷后照常研习，重复赐卷不会加快进度。",17,ink,540);
                T(left,416,"在修士的储物袋里点开秘籍，即可选择「瞬间学习」。",17,ink,540);
            }
            if(p!=null){
                CustomTreasure(p,t);
                if(manual&&p.Bag.CopiesOf(secret)>0)
                    Btn(left,444,220,46,"在储物袋中查看  ›",()=>OpenHeldManual(p,secret),1,18);
            }
            else T(left,475,manual?"选中修士后即可赐卷。":"选中修士后即可赐予。",17,mute,512);
            return;
        }
        var offer=world.ConfiguredOffer(t);
        bool stopped=world.ClosedShelves.Contains(t.Category);
        var art=world.ScrollLaw(t.Key);
        SoftBox(left,236,right-left,48,paperInset,14);
        string stock=stopped&&!manage?"品类停售":!offer.Listed?"已下架":offer.Remaining<0?"无限":offer.Remaining==0?"售罄":offer.Remaining.ToString("N0");
        T(left+12,266,"现价",15,mute);
        T(left+57,268,offer.Price.ToString("N0")+" 石",19,jade,134,0,true);
        T(left+203,266,"已售",15,mute);
        T(left+245,268,world.Sales.GetValueOrDefault(t.Key).ToString("N0"),19,ink,116,0,true);
        T(left+365,266,"余量",15,mute);
        T(right-12,268,stock,19,stopped&&!manage||!offer.Listed||offer.Remaining==0?red:ink,131,2,true);
        if(!manage&&World.RobeNumber(t.Key) is >0 and var number){TreasurySilk(p,t,number);return;}
        if(manage){
            SoftBox(left,493,right-left,315,paperInset,14);
            T(756,533,"单件供应",21,jade,-1,0,true);
            T(1263,532,t.Category+(stopped?"已停售":closed?" · 全阁关闭":""),16,stopped||closed?red:mute,303,2);
            T(756,584,"单价",17,ink);Entry("shopPrice"+t.Key,treasurePrice,848,557,172,v=>treasurePrice=v,7);
            T(1034,584,"灵石",16,mute);
            T(756,639,art==null?"余量":"货架限量",17,ink);
            Btn(848,612,89,38,"无限",()=>{unlimited=true;ResetFields();},unlimited?1:0);
            Btn(946,612,89,38,"限量",()=>{unlimited=false;ResetFields();},unlimited?0:1);
            if(!unlimited)Entry("shopCount"+t.Key,treasureCount,1048,612,194,v=>treasureCount=v,10);
            T(756,694,"出售",17,ink);
            Btn(848,667,89,38,"上架",()=>offerListed=true,offerListed?1:0);
            Btn(946,667,89,38,"下架",()=>offerListed=false,offerListed?0:2);
            T(756,748,art==null?"限量售完后不会自动补货。":"货架供应仍受抄录额度限制。",16,mute);
            T(756,778,"下架不影响天赐和已有物品。",16,mute);
            Btn(1092,736,171,46,"应用供应",()=>ApplyOffer(t),1);
            return;
        }
        Paragraph(left,333,t.Detail,18,28,4,ink,8);
        if(art!=null)T(left,463,$"本法尚可抄录 {art.CopiesLeft}/{Law.CopyLimit} 次，宗门、修士与宝阁共用。",16,mute);
        SoftBox(left,509,right-left,284,paperInset,14);
        if(closed||stopped){
            T(left+19,551,closed?"天道宝阁已关闭":t.Category+"已停售",20,ink,510,0,true);
            T(left+19,615,"宝阁暂停供应，已有物品仍可使用和寄售。",17,ink,515);
            T(left+19,653,"在「管理货架」中可调整品类和单件供应。",17,mute,515);
            if(p!=null&&art?.CopiesLeft!=0)CustomTreasure(p,t);
            return;
        }
        T(left+19,551,p==null?"代为购置":"代购  ·  "+p.Name+"  "+world.RealmName(p),20,ink,315,0,true);
        if(p!=null)T(right-19,551,(p.Reserved>0?"可用 ":"持有 ")+$"{p.Available:N0} 灵石",18,jade,205,2);
        bool pill=t.Key==World.PillKey;
        bool storable=pill||t.Key.StartsWith("scroll.");
        int amount=pill&&p!=null?world.MissingPills(p):1;
        string order=pill&&p!=null?$"{p.RootCount} 灵根需 {world.PillCount(p)} 颗，随身 {p.Bag.Pills} 颗，炼化 {world.I("refineYears")} 年":t.Category+"    ·    "+t.Name;
        T(left+19,604,order,17,ink,512);
        if(pill)T(left+19,633,"一至五灵根分别需 "+string.Join("、",Enumerable.Range(1,5).Select(i=>world.I("pills"+i)))+" 颗。",16,mute,515);
        if(storable&&!pill)T(left+19,633,"收入行囊后可以转卖，直接研读需符合流派与境界。",16,mute,515);
        string block=world.PurchaseBlock(p,t.Key);
        string total=pill?$"补购 {amount} 颗并炼化    {offer.Price*amount:N0} 灵石":$"合计    {offer.Price:N0} 灵石";
        if(storable&&block!="")T(left+19,676,block,17,red,515);
        else T(left+19,680,total,21,jade,512,0,true);
        if(storable&&p!=null&&!p.Child&&offer.Available(1)&&p.Stones>=offer.Price)
            Btn(754,714,206,55,pill?"买一颗入行囊":"买一卷入行囊",()=>{
                if(!world.BuyForBag(p,t.Key)){Notice("当前无法购入");return;}
                EditOffer(t);ResetFields();
                Notice(t.Name+"已收入行囊");
            },0,17);
        if(block=="")Btn(storable?972:924,714,storable?287:335,55,pill?amount==0?"用随身丹药炼化":"补足并炼化":storable?"购买并研读":"确认购置",()=>{
            if(p==null||!world.BuyTreasure(p,t.Key)){Notice(world.PurchaseBlock(p,t.Key));return;}
            Back();part=0;Notice(pill?"已服用筑基丹，开始炼化":p.Name+"已购得"+t.Name);
        },1,19);
        else if(!storable)Paragraph(left+19,733,block,18,27,2,red,8);
        if(p!=null&&art?.CopiesLeft!=0)CustomTreasure(p,t);
    }

    void SectPage(){
        Modal("天下宗门",world.Wild?"筑基后可开宗。一千灵石可建大殿、库房和弟子房。点宗名查看营建、居所与公产。":
            "筑基后可在合适的地界开宗。大殿落成时获赠库房，点宗名查看营建进度与公产。");
        var p=world.Get(selected);
        if(p!=null&&world.Wild&&world.CanArrangeFounding(p))Btn(817,100,289,38,"指引"+p.Name+"筹建宗门",()=>{
            if(world.ArrangeFounding(p) is {} fund){OpenFoundingDetail(fund);Notice("已选定山门，择地举办募捐大会");}
        },1);
        else if(p!=null&&!world.Wild&&world.CanFound(p))Btn(817,100,289,38,"指引"+p.Name+"在此开宗",()=>{
            if(world.FoundSect(p)){index=0;OpenSect(world.Leads(p)!);Notice(world.Wild?"开宗礼成，大殿、库房与弟子房已建成":"开宗礼成，宗门大殿已动工");}
        },1);
        if(world.Wild)Btn(437,199,193,38,"宗门风云    F8",()=>OpenDynasty(),1);
        T(257,227,$"在世  {world.Sects.Count} 宗",22,jade,-1,0,true);
        T(1174,227,"选中修士，再进入山门，可安排入门与任职",16,mute,605,2);
        if(world.Sects.Count==0)T(720,431,"暂无宗门。选中筑基及以上散修，在合适空地筹建宗门。",20,mute,866,1);
        Pager(world.Sects.Count,5,720,755);
        int y=253;
        foreach(var s in world.Sects.Values.OrderByDescending(s=>s.Founded).Skip(index*5).Take(5)){
            var leader=world.Get(s.Leader);
            bool hover=Hit(258,y,687,80,()=>OpenSect(s));
            if(hover)SoftBox(261,y+2,681,76,celadon,14);
            var main=s.Has(Hall.Main)?art.Courts[s.Appearance].Halls[0]:art.Foundation;
            float scale=Math.Min(86/main.Size.X,68/main.Size.Y);
            var pos=new Vector2(302,y+40)-main.Size*scale*.5f;
            batch.Begin(GetCanvasItem(),art.Atlas);batch.Draw(main,pos+main.Pivot*scale,scale,Colors.White);batch.Flush();
            T(358,y+29,s.Name+"  ›",21,hover?jade:ink,193,0,true);
            T(358,y+61,world.Place(s.Site),16,mute,190);
            if(leader!=null&&Hit(551,y,180,80,()=>Select(leader.Id))){
                SoftBox(554,y+2,174,76,celadon,14);ArchivePersonHint(leader.Id);
            }
            T(561,y+29,leader==null? "宗主空缺":"宗主  "+leader.Name,18,leader==null?red:jade,173);
            T(561,y+61,leader==null?"开山  "+world.Who(s.Founder):world.RealmName(leader),15,mute,173);
            T(750,y+29,$"长老 {(s.WildCourt?s.Elders.Count:s.Used(Hall.Elder))}   弟子 {s.Disciples}",18,ink,194);
            T(750,y+61,s.SiteWork!=null?BuildStatus(s):s.Declining?"大殿被毁":s.Broken?"山路已断":world.NextConstruction(s) is {} k?"待建  "+Sect.Title(k):$"已建 {s.Buildings.Count} 栋",15,s.Declining||s.Broken?red:mute,192);
            Btn(975,y+15,175,44,"定位山门",()=>ShowCompound(s));
            Line(257,y+85,921,line);y+=97;
        }
    }
}
