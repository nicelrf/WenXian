namespace WenXian.Sim;

public sealed partial class World {
    // Stable keys do not contain display names. The catalogue is rebuilt when laws change.
    static string GearKey(Design d,int tier,int grade)=>$"gear.{(int)d}.{tier}.{grade}";
    static readonly Dictionary<string,(Design d,int tier,int grade)> gearKeys=BuildGearKeys();
    static Dictionary<string,(Design,int,int)> BuildGearKeys(){
        var keys=new Dictionary<string,(Design,int,int)>();
        foreach(var d in Enum.GetValues<Design>()){
            for(int tier=Formula.All[(int)d].Law?.Rank??0;tier<=Formula.All[(int)d].MaxTier;tier++)for(int grade=0;grade<=3;grade++)keys.Add(GearKey(d,tier,grade),(d,tier,grade));
            if(Formula.All[(int)d].Law!=null)continue;
            keys.Add("gear.plan."+(int)d,(d,-1,0));
        }
        return keys;
    }
    partial void AddGearListings(List<Treasure> items){
        foreach(var (key,(d,tier,grade)) in gearKeys){
            var f=Formula.All[(int)d];
            if(tier<0){
                items.Add(new(key,"图谱",f.Name+(f.Job==Vocation.Forge?"图纸":"符谱"),2+f.Difficulty,"持有图谱，一次研习即可掌握。"));
                continue;
            }
            bool paper=f.Slot==GearSlot.Paper;
            string category=paper?"符箓":Formula.Slots[(int)f.Slot]+"法器";
            items.Add(new(key,category,Formula.Title(d,tier,grade),paper?Exchange.BasePrice(tier,grade,f.Difficulty,true):Exchange.GearPrice(d,tier,grade),
                f.Limit+" · "+f.Detail(grade,I("gearCost"))+(paper?"，每张可用一次。":"，每件独立储灵。"),GiftOnly:f.Law!=null));
        }
    }
    partial void CheckGearPurchase(Actor buyer,string key,ref string error){
        if(!gearKeys.TryGetValue(key,out var product)){error="没有这件器物";return;}
        if(!HasKit(buyer)){error="需在世成年修士";return;}
        var f=Formula.All[(int)product.d];
        if(product.tier>=0&&!Fits(buyer,f))error=f.Limit+"，无法佩戴";
    }
    partial void DeliverGear(Actor buyer,string key){
        PutGear(buyer,gearKeys[key],1,true);
        buyer.Shop.Note(Tick,"宝阁购入 · "+Catalogue()[key].Name);
    }
    void PutGear(Actor buyer,(Design d,int tier,int grade) product,int count,bool fit){
        var (d,tier,grade)=product;var f=Formula.All[(int)d];
        if(tier<0)buyer.Bag.Drawings[(int)d]+=count;
        else if(f.Slot==GearSlot.Paper)buyer.Bag.AddPaper(d,tier,grade,count);
        else for(int i=0;i<count;i++){
            var item=new Gear{Kind=d,Id=++GearSeq,Tier=tier,Quality=grade,Charge=f.Capacity(grade)};
            buyer.Bag.Gear.Add(item);
            // All items in this batch have identical stats.
            if(fit&&i==0)FitBest(buyer,item);
        }
    }
    // No catalogue scan. Inspect at most the requested drawing and three exact SKUs.
    partial void ConsiderGear(Actor p,long spare,uint roll,ref bool bought){
        var shop=p.Shop;var bag=p.Bag;
        bool Buy(string key){
            var offer=OfferFor(Catalogue()[key]);
            return offer.Available(1)&&offer.Price<=spare&&BuyTreasure(p,key);
        }
        var study=shop.Order??shop.SkillOf(shop.Job).Study;
        if(shop.Job!=Vocation.None&&study is {} plan&&Formula.All[(int)plan].Law==null&&!shop.Knows(plan)&&bag.Drawings[(int)plan]==0&&
            Buy("gear.plan."+(int)plan)){bought=true;return;}
        var d=bag.Worn(GearSlot.Attack)==null?Design.Needle:
            bag.Worn(GearSlot.Defense)==null?Design.Shield:
            ((roll/10000)%3) switch{0=>Design.Fire,1=>Design.Ward,_=>Design.Spring};
        if(Formula.All[(int)d].Slot==GearSlot.Paper){
            if(!Appraise(p).WantsPaper(d,p.Rank,0))return;
        }
        int tier=Math.Min(p.Rank,Formula.All[(int)d].MaxTier);
        if(Buy(GearKey(d,tier,0))||tier>0&&Buy(GearKey(d,0,0)))bought=true;
    }
}
