using System.Text.Json.Serialization;
namespace WenXian.Sim;
public sealed partial class World{
    public const int FirstSupplyTrade=GarmentTradeCode+1;
    // Session statistics only. The audit hook is off during timing.
    public sealed class MarketStats {
        public long Sales,Turnover,Between,LastTick;
        public int LastPrice;
        public string LastItem="";
        public readonly long[] Count=new long[FirstSupplyTrade+Exchange.SupplyCount],Value=new long[FirstSupplyTrade+Exchange.SupplyCount];
        public Action<Actor,Actor,int,int>? Audit;
    }
    [JsonIgnore] public readonly MarketStats Trades=new();
    void CountTrade(Actor seller,Actor buyer,int price,string item,int code){
        if(Exchange.IsSupply(code))code=FirstSupplyTrade+(code-Exchange.FirstSupply);
        Trades.Sales++;Trades.Turnover+=price;
        if(Tick%Month!=0)Trades.Between++;
        Trades.Count[code]++;Trades.Value[code]+=price;
        Trades.LastItem=item;Trades.LastTick=Tick;Trades.LastPrice=price;
        Trades.Audit?.Invoke(seller,buyer,price,code);
    }
}
