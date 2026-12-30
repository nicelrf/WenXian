using Godot;

namespace WenXian.Game;

public partial class Main {
    static readonly ItemGrid treasuryGrid=new(151,236,7,5,79,68,98);
    static readonly ItemGrid exchangeGrid=new(138,232,8,4,103,78,114);
    // A sparse market uses the same selection and price hit areas, with a
    // larger icon and space between sellers. Never draw placeholder goods.
    static ItemGrid GoodsGrid(int count){
        if(count>16)return exchangeGrid;
        int columns=Math.Clamp(count,1,8),step=Math.Min(150,816/columns),size=Math.Min(112,step-17);
        return new(541-((columns-1)*step+size)/2,count<=8?340:270,columns,2,step,size,185);
    }
    static int MarketPerPage=>exchangeGrid.Capacity;
    int marketChoice;

    // The label and the icon select the same offer. Only the separate action can buy it.
    bool PricedSlot(ItemGrid grid,int slot,string title,long amount,int? price,bool active,
                    Action choose,bool listed=true,bool book=false,char cut='B',int caveLevel=0,bool owned=false,bool stopped=false){
        bool names=grid!=treasuryGrid;
        bool large=names&&grid.Size>90;
        int strip=large?60:names?35:24;
        bool hot=ItemSlot(grid,slot,title,amount,active,false,choose,equipped:owned,book:book,cut:cut,
            caveLevel:caveLevel,countText:price==null?"":amount<0?"∞":null,extraHeight:strip);
        var (x,y)=grid.Position(slot);
        int d=grid.Size;
        string label=price==null?"仅天赐":price.Value.ToString();
        int size=large?18:16;
        if(price!=null&&Measure(label+" 石",14)<=d-2)label+=" 石";
        while(size>11&&Measure(label,size)>d-2)size--;
        if(names)T(x+d/2,y+d+(large?26:15),title,large?19:15,active?jade:ink,grid.Step-2,1,true);
        T(x+d/2,y+d+(large?52:names?33:17),label,size,active?jade:mute,d,1);
        if(active&&names)Emblem("银杏",x+8,y+5,25,ochre);
        if(price!=null&&(!listed||amount==0||stopped)){
            SoftBox(x,y+3,39,20,red,8);
            T(x+19,y+18,!listed?"下架":stopped?"停售":"售罄",14,white,38,1);
        }
        return hot;
    }
    void MarketPages(int count,string empty){
        if(pendingQuote is {} restore){
            marketChoice=Math.Max(0,restore());
            index=marketChoice/MarketPerPage;
            pendingQuote=null;
        }
        T(131,801,$"共 {count:N0} 项    ·    单价以灵石计",16,mute,256);
        Pager(count,MarketPerPage,540,776);
        int first=index*MarketPerPage;
        if(marketChoice<first||marketChoice>=Math.Min(count,first+MarketPerPage))marketChoice=first;
        if(count==0)T(539,483,empty,19,mute,735,1);
    }
    bool MarketSlot(int id,string title,long amount,int price,char cut='B',int caveLevel=0,bool owned=false)=>
        PricedSlot(marketTab==MarketTab.Goods?GoodsGrid(marketLines.Count):exchangeGrid,id%MarketPerPage,title,amount,price,id==marketChoice,
            ()=>marketChoice=id,cut:cut,caveLevel:caveLevel,owned:owned);
    void QuoteDetail(string title,string detail,string place,string source,int price){
        Fill(129,694,823,70,celadon);
        Fill(129,694,4,70,jade);
        T(149,722,title,19,jade,244,0,true);
        T(149,748,detail,16,mute,244);
        T(405,722,place,17,ink,236);
        T(405,748,source,16,mute,236);
        T(799,736,$"{price:N0} 石",17,jade,156,2);
    }
}
