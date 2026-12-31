using static WenXian.Sim.Medicine;
namespace WenXian.Sim;

public sealed partial class World {
    int SavedForDose(Actor? p,int k){
        if(p==null)return 0;
        int i=p.SavedRecipe-1;
        if(i<0&&NeedsRestoring(p)&&p.Bag.Doses(Restore)==0)i=HasIngredients(p,6)?6:3;
        return i<0?0:Recipes[i].Needs(k);
    }
    int Alternate(Satchel bag,ForgeLaw law,Actor? p){
        if(law.Rank<3)return 0;
        if(bag.Doses(Orchid)-SavedForDose(p,Orchid)>=law.Orchids&&bag.Doses(Stone)-SavedForDose(p,Stone)>=law.Flowers)return 0;
        if(law.Orchids>=4&&law.Flowers>=5&&bag.Doses(Core)>SavedForDose(p,Core))return Core;
        return bag.Doses(WildLotus)>SavedForDose(p,WildLotus)?WildLotus:0;
    }
    int ForgeNeed(Actor p,int k){
        if(p.Shop.Project is not {} d||p.Shop.Job!=Vocation.Forge)return 0;
        var law=PatternOf(d);
        return law.Need(k,Alternate(p.Bag,law,p));
    }
    string MissingForge(Satchel bag,ForgeLaw law,int alt,Actor? p){
        foreach(int k in ForgeLaw.Herbs){
            int need=law.Need(k,alt);
            if(need<=0)continue;
            int n=need-Math.Max(0,bag.Doses(k)-SavedForDose(p,k));
            if(n>0)return "缺"+Medicine.Names[k]+" × "+n;
        }
        return "";
    }
    void SpendForge(Satchel bag,ForgeLaw law,int alt){
        var meds=bag.Medicines!;
        foreach(int k in ForgeLaw.Herbs){
            int n=law.Need(k,alt);
            if(n<=0)continue;
            for(int i=0;i<n;i++)meds.RemoveAt(meds.FindIndex(x=>x.Kind==k));
            AuditHerb(k,-n,"高阶炼器");
        }
    }
    // Commit to a single bill of materials. Only a real harvest or local purchase fills the bag.
    bool FindForgeHerbs(Actor p){
        if(p.Shop.Project is not {} d||p.Shop.Job!=Vocation.Forge||p.Furnace!=null||!Wild||!HasKit(p))return false;
        var law=PatternOf(d);
        if(p.Available<law.Fee)return false;
        int alt=Alternate(p.Bag,law,p);
        bool Missing(int k)=>law.Need(k,alt)>0&&p.Bag.Doses(k)<law.Need(k,alt)+SavedForDose(p,k);
        bool missing=false;
        foreach(int k in ForgeLaw.Herbs){
            if(!Missing(k))continue;
            missing=true;
            if(p.Available>=law.Fee+Price[k]&&SeekGoods(p,Exchange.FirstMedicine+k)){
                return false;
            }
        }
        if(!missing||MedicineBlock(p)!="")return false;
        int map=Area[p.Site];
        ReadHerbGround(p,map,ActualCell(p),HerbRange(p),herbChoices);
        foreach(var h in herbChoices){
            if(!h.Ready(Tick)||!Missing(h.Kind)||GatherMedicine(p,map,h.Cell)!="")continue;
            return true;
        }
        foreach(int k in ForgeLaw.Herbs)if(k<WildLotus&&Missing(k))return SeekHerb(p,k);
        return false;
    }
    Design? ChooseForge(Actor p){
        var j=p.Shop;
        if(j.Order is {} order)return ForgeLaw.Is(order)&&ForgeBlock(p,order)==""?order:null;
        if(j.WearOrder!=null||p.Rank==0||j.Forge.Skill<20||IsPossessed(p))return null;
        if(j.Project is {} pending&&!p.Bag.Gear.Exists(g=>g.Kind==pending))return pending;
        if((j.Known>>(int)Design.WindNail)==0)return null;
        Design? best=null;int priority=int.MinValue;
        foreach(var (d,b) in ForgeBooks){
            if(!j.Knows(d)||ForgeBlock(p,d)!=""||p.Bag.Gear.Exists(g=>g.Kind==d))continue;
            var law=PatternOf(d);
            if(p.Available<law.Fee+2)continue;
            var slot=Formula.All[(int)d].Slot;
            var old=p.Bag.Worn(slot);
            int score=RelativeWorth(p,d,law.Rank,0)-(old==null?0:RelativeWorth(p,old.Kind,old.Tier,old.Quality));
            if(score<=0&&(p.Bag.Gear.Count>10||j.Shifts%4!=0))continue;
            if(score>priority){priority=score;best=d;}
        }
        return best;
    }
    bool TryHighBatch(Actor p,Design d){
        var law=PatternOf(d);var bag=p.Bag;
        int alt=Alternate(bag,law,p);
        if(ForgeBlock(p,d)!=""||MissingForge(bag,law,alt,p)!=""||p.Available<law.Fee)return false;
        if(bag.Ore<law.Ore||bag.Hide<law.Hide){
            if(!Restock(p,true,law.Ore,law.Hide,law.Fee))return false;
            TraceForge(p,d,"购入百工料");return true;
        }
        p.Shop.NeedMaterials=null;
        SpendForge(bag,law,alt);p.Stones-=law.Fee;
        bag.Ore-=law.Ore;bag.Hide-=law.Hide;AuditSupply(0,-law.Ore,"高阶炼器");AuditSupply(1,-law.Hide,"高阶炼器");
        p.Shop.Project=null;
        var batch=new CraftBatch{Recipe=d,Started=Tick,Total=BatchTurns(d),Chance=MakeChance(p,d),
            Roll=ShopRoll(p,3,100),QualityRoll=ShopRoll(p,4,60),Alternative=alt};
        EnrichBatch(p,batch,law.Rank,false);
        p.Shop.Forge.Batch=batch;
        string note=batch.Name+"开炉，投入"+batch.Inputs;
        p.Shop.Note(Tick,note);FactOf(p,Deed.Craft,note,personal:true);TraceForge(p,d,"开炉");
        return WorkBatch(p,p.Shop.Forge,batch);
    }
    public string ForgeDetails(Actor p,Design d){
        var f=Formula.All[(int)d];var law=f.Law!;
        string book=ForgeBooks.TryGetValue(d,out var b)?b.Written>0?
            $"{Who(b.Author)} 著 · 已抄 {b.Copies}/5\n{Lore.Date(b.Written)}":Who(b.Author)+"已悟，尚未著书":"尚无人参悟";
        if(!p.Shop.Knows(d))return book+"\n"+f.Effect+"\n"+(p.Bag.Drawings[(int)d]>0?"持卷，炼器师空闲时研读":"得书研读后方知炉费与用料");
        int alt=Alternate(p.Bag,law,p);
        var needs=new List<string>();long bill=law.Fee;bool shortage=false;
        void Add(int have,int need,int kind){
            if(have>=need)return;
            int price;string name;
            bool shortfall=false;
            if(kind<0){
                int i=-kind-1;
                var offer=OfferFor(Catalogue()[SupplyKey(i)]);
                name=SupplyNames[i];price=offer.Price;
                shortfall=!offer.Available(need-have);
                if(desks.TryGetValue(MarketOf(p),out var market)&&market.Prices.Supplies[i]>=need-have){
                    int quote=market.Prices.Quote(Exchange.FirstSupply+i,I(supplyPrices[i]));
                    price=shortfall?quote:Math.Min(price,quote);
                    shortfall=false;
                }
            }else{
                int code=Exchange.FirstMedicine+kind;
                name=Medicine.Names[kind];price=Price[kind];
                if(!desks.TryGetValue(MarketOf(p),out var desk)||desk.Prices.Stock[code]<need-have)shortfall=true;
                else price=desk.Prices.Quote(code,price);
            }
            shortage|=shortfall;
            needs.Add(name+(need-have));bill+=(long)(need-have)*price;
        }
        Add((int)Math.Min(100,p.Bag.Ore),law.Ore,-1);
        Add((int)Math.Min(100,p.Bag.Hide),law.Hide,-2);
        foreach(int k in ForgeLaw.Herbs)Add(Math.Max(0,p.Bag.Doses(k)-SavedForDose(p,k)),law.Need(k,alt),k);
        return book+"\n"+law.Inputs(alt)+"\n"+(needs.Count==0?"材料备齐":"缺 "+string.Join("、",needs))+
            $"\n{(shortage?"缺货估值":"补齐约需")} {bill}石（含炉费）\n全料及炉费参考 {law.Estimate}石"+
            $"\n所需熟练度 {law.Skill} · {BatchTurns(d)}工时 · 成功{MakeChance(p,d)}%"+
            (law.Rank<3?"":law.Orchids>=4&&law.Flowers>=5?"\n妖丹代兰4花5，或玄霜莲代兰2花2":"\n玄霜莲可代月心兰2、石髓花2");
    }
}
