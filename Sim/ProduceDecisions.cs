using System.Text.Json.Serialization;

namespace WenXian.Sim;

// Retain the last unfilled bill even when the bench chose the pattern itself.
// It is not an order to buy, and is discarded on starting work or changing trade.
public sealed record MaterialBill(bool Forge,int Units,int Extra,bool Brush){
    public int Amount(int i)=>i==(Forge?0:2)?Units:i==(Forge?1:3)?Extra:i==4&&Brush?1:0;
}
public sealed partial class Workshop {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public MaterialBill? NeedMaterials;
}
public sealed partial class World {
    public int DoseReserve(Actor p,int kind)=>SavedForDose(p,kind);
    static int WorkNeed(Actor p,int i){
        var j=p.Shop;
        if(j.Job==Vocation.None||j.Paused||j.SkillOf(j.Job).Batch!=null)return 0;
        if(j.NeedMaterials is {} bill&&bill.Amount(i)>0)return bill.Amount(i);
        if(j.WearOrder is int k){
            var cost=ForgeCost(Armory.All[k]);
            return i==0?cost.Ore:i==1?cost.Hide:0;
        }
        if(j.Job==Vocation.Scribe&&i==4)return 1;
        if((j.Project??j.Order) is {} d){
            var f=Formula.All[(int)d];
            bool forge=f.Job==Vocation.Forge;
            return i==(forge?0:2)?BatchCost(d):i==(forge?1:3)?f.Law?.Hide??1:0;
        }
        return 0;
    }
    public string ProduceNeeds(Actor p){
        var notes=new List<string>();
        for(int i=0;i<5;i++){
            long n=WorkNeed(p,i)-Supply(p.Bag,i);
            if(n>0)notes.Add(SupplyNames[i]+"缺"+n);
        }
        for(int k=0;k<Medicine.Spring;k++){
            int held=p.Bag.Doses(k),reserve=SavedForDose(p,k),need=ForgeNeed(p,k);
            if(need>0&&reserve>0)notes.Add($"{Medicine.Names[k]}有{held}·留药{reserve}·炼器缺{Math.Max(0,need-Math.Max(0,held-reserve))}");
            else if(need+reserve>held)notes.Add(Medicine.Names[k]+"缺"+(need+reserve-held));
        }
        return notes.Count>0?string.Join("，",notes):"暂无缺料";
    }
    bool BuyNearbySupply(Actor p,int i,int reserved){
        if(!desks.TryGetValue(MarketOf(p),out var desk)||desk.Prices.Supplies[i]<=0||IsPossessed(p))return false;
        int price=desk.Prices.Quote(Exchange.FirstSupply+i,I(supplyPrices[i]));
        if(p.Available-reserved<price)return false;
        var offer=OfferFor(Catalogue()[SupplyKey(i)]);
        if(offer.Available(1)&&offer.Price<price)return false;
        return SeekGoods(p,Exchange.FirstSupply+i);
    }
    bool ConsiderProduce(Actor p){
        if(!Wild||Tick<p.NextProduce||IsPossessed(p)||I("produceEffort")==0||
            p.Act is not (Work.Rest or Work.Meditate or Work.Calm)||ProduceBlockReason(p)!="")return false;
        var j=p.Shop;
        bool brush=j.Job==Vocation.Scribe&&p.Bag.Brushes==0&&!j.Paused;
        Span<int> lack=stackalloc int[4];int total=0;
        int fee=j.Project is {} d?Formula.All[(int)d].Law?.Fee??0:0;
        for(int i=0;i<4;i++){
            int n=WorkNeed(p,i);
            if(brush&&i<2)n=Math.Max(1,n);
            lack[i]=(int)Math.Max(0,n-Supply(p.Bag,i));
            total+=lack[i];
        }
        bool personal=total>0||brush;
        uint roll=IdentityRoll(Seed,p.Id,unchecked((int)(Tick/Month)+57181));
        int pressure=StonePressure(p,StoneTarget(p));
        p.NextProduce=Tick+Month*(personal?1:pressure>0?4:9);
        if(!personal){
            // Only take a speculative gathering trip with room to sell a
            // surplus. Never keep taking a loss on an already full satchel.
            if(p.Withhold||j.Paused||pressure==0&&p.Available>Math.Max(30,I("pillCost"))||
                p.Shop.Project!=null||p.SavedRecipe!=0||NeedsRestoring(p))return false;
            if(HasSurplusSupplies(p.Bag)&&(pressure==0||Enumerable.Range(0,4).Count(i=>SupplyStock(p,i).Selling)>=2))return false;
        }
        int willingness=personal?90:pressure==0?6:20+pressure/3+(p.Aim==Aspiration.Trade?20:0);
        if(roll%100>=willingness*I("produceEffort")/100)return false;
        if(brush&&BuyNearbySupply(p,4,fee))return false;
        if(brush&&p.Bag.Ore>0&&p.Bag.Hide>0)return MakeBrush(p)=="";
        if(personal){
            for(int i=0;i<4;i++)if(lack[i]>0){
                if(BuyNearbySupply(p,i,fee))return false;
                if(MemberOf(p) is {WildCourt:true} s&&AtSect(p,s)&&Supply(s.Stock,i)>0&&
                    MoveMaterial(s,p,i,false,Math.Min(lack[i],Supply(s.Stock,i))))return false;
            }
        }
        int map=OnMap(p),here=ActualCell(p);
        KnownProduce(p,localProduce);
        int best=int.MaxValue,index=-1;
        for(int n=0;n<localProduce.Count;n++){
            var h=localProduce[n];int i=h.Supply;
            if(!h.Ready(Tick)||PassageCell(map,h.Cell)||personal&&lack[i]==0||!personal&&
                (h.Distance2>64||Locked(p,Exchange.FirstSupply+i)||SupplyStock(p,i).Selling||Supply(p.Bag,i)>=SupplyTarget(p,i)+3)||
                h.Distance2>Math.Max(24*24,ProduceRange(p)*ProduceRange(p)*4))continue;
            int cost=h.Distance2+(h.Seen<Tick?25:0)+(h.Kind>=ProduceKind.Grass?36:0)
                -12*Math.Min(h.Yield,personal?lack[i]:h.Yield);
            if(cost>=best||!Maps[map].Connected(here,h.Cell)&&!LocalFlight(p))continue;
            best=cost;index=n;
        }
        if(index>=0&&TravelToProduce(p,localProduce[index],here)=="")return true;
        // Only revisit a known location, never look up stock at an unseen site.
        if(!personal||p.Sights.Count==0||(roll>>10)%4!=0||IsGreatWild(map))return false;
        int goal=-1,score=int.MaxValue;
        var region=Maps[map];
        foreach(var note in p.Sights.Values){
            if(note.Map!=map||note.Seen+Year*5<Tick||!region.OpenGround(note.Cell))continue;
            int dist=region.DistanceSquared(here,note.Cell);
            if(dist<=64||dist>900||dist>=score||!region.Connected(here,note.Cell))continue;
            score=dist;goal=note.Cell;
        }
        if(goal<0||!Go(p,Locate(map,goal),"循旧闻寻访百工材料"))return false;
        p.NextProduce=Tick+Month;return true;
    }
}
