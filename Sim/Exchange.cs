namespace WenXian.Sim;

// A quotation has no custody. Everything offered stays on the seller until settlement.
// A read-only snapshot for inspection and explicit small-world purchases.
public sealed class Exchange {
    const int Count=(int)Design.ThunderFlags+1;
    public const int Sword=Count*2, Boat=Sword+1, FirstMedicine=Boat+1, FirstWeapon=FirstMedicine+Medicine.Count,Pill=FirstWeapon+4*4*Armory.WeaponCount;
    // The interval above Pill contains a variable number of authored scrolls.
    // Allocate supplies just below the manuals, keeping every existing product ID stable.
    internal const int FirstManual=int.MaxValue/32-(int)SecretArt.Giant+1;
    public const int SupplyCount=5,FirstSupply=FirstManual-SupplyCount;
    public static bool IsSupply(int code)=>code is >=FirstSupply and <FirstManual;
    public readonly long[] Supplies=new long[SupplyCount];
    public readonly long[] Stock=new long[Pill+1];
    public readonly int[] Lowest=new int[Pill+1];
    public readonly Dictionary<int,long> Copies=new();
    readonly long[] manuals=new long[(int)SecretArt.Giant];
    readonly Dictionary<int,int> personalCopies=new();
    public int Traders;
    // Result for the most recent contributor, never a persistent inventory flag.
    internal bool Offered {get;private set;}
    public static int Plan(Design d)=>Count+(int)d;
    public static string Label(int i)=>i switch{
        >=FirstSupply and <FirstManual=>World.SupplyNames[i-FirstSupply],
        Pill=>"筑基丹",Sword=>"青锋剑",Boat=>"渡云舟",>=FirstWeapon=>Armory.Tradable[i-FirstWeapon].Name,>=FirstMedicine=>Medicine.Names[i-FirstMedicine],>=Count=>Formula.PlanNames[i-Count],_=>Formula.All[i].Name
    };
    public static int BasePrice(int tier,int grade,int difficulty,bool paper)=>paper?1+tier+grade:2+2*tier+grade+difficulty;
    public static int GearPrice(Design kind,int tier,int grade){
        var f=Formula.All[(int)kind];
        return f.Law is {} law?law.Estimate*(120+grade*15)/100+law.Rank*2:BasePrice(tier,grade,f.Difficulty,false);
    }
    public int StaplePremium=100,DiagramPremium=100;
    public void ReadRates(World world){
        StaplePremium=world.I("staplePremium");
        DiagramPremium=world.I("diagramPremium");
    }
    // Only damp the markup above the base price. Surplus discounts are unchanged.
    public int Quote(int i,int basis){
        if(IsSupply(i))return Price(Supplies[i-FirstSupply],basis);
        if(i is >=FirstMedicine and <FirstWeapon&&Medicine.Mountain(i-FirstMedicine))
            return Math.Clamp(Price(Stock[i],basis),Math.Max(1,basis*3/4),basis*5/4);
        int rate=i>=(int)Design.Fire&&i<=(int)Design.Escape&&basis<=2?StaplePremium:
            i>=Count&&i<Sword&&Formula.All[i-Count].Difficulty<=2?DiagramPremium:100;
        return Price(Stock[i],basis,rate);
    }
    public int CopyQuote(int id,int basis)=>Price(Copies.GetValueOrDefault(id),basis);
    internal int ManualQuote(SecretArt art,int basis)=>Price(manuals[(int)art-1],basis);
    internal void CountManual(SecretArt art,long units)=>manuals[(int)art-1]=checked(manuals[(int)art-1]+units);
    int Price(long stock,int basis,int premium=100){
        double demand=(Traders+4d)/(4*Math.Max(1d,stock));
        double ratio=Math.Clamp(demand,.3,12);
        if(ratio>1&&premium!=100)ratio=1+(ratio-1)*premium/100d;
        return Math.Max(1,(int)Math.Round(basis*ratio,MidpointRounding.AwayFromZero));
    }
    public void Reset(){
        Traders=0;Array.Clear(Stock);Array.Clear(Lowest);Copies.Clear();Array.Clear(manuals);Array.Clear(Supplies);
    }
    void Add(int i,long stock,int basis){
        if(stock<=0)return;
        Offered=true;
        Stock[i]+=stock;
        if(Lowest[i]==0||Lowest[i]>basis)Lowest[i]=basis;
    }
    public void List(Actor p,World world){
        Traders++;Offered=false;
        var b=p.Bag;
        var appraisal=world.Appraise(p);
        if(World.HasSurplusSupplies(b))for(int i=0;i<SupplyCount;i++){
            long units=world.SupplyStock(p,i).Offered;
            if(units>0){Offered=true;Supplies[i]=checked(Supplies[i]+units);}
        }
        if(b.Pills>0)Add(Pill,appraisal.Pills().Offered,world.I("pillCost"));
        if(b.Medicines is {Count:>0})for(int i=0;i<Medicine.Count;i++)
            Add(FirstMedicine+i,world.MedicineStock(p,i).Offered,Medicine.Price[i]);
        if(b.Copies.Count>0){
            personalCopies.Clear();
            foreach(var c in b.Copies)personalCopies[c.Law]=personalCopies.GetValueOrDefault(c.Law)+1;
            foreach(var (id,owned) in personalCopies){
                long offered=appraisal.Copies(id,owned).Offered;
                if(offered>0){Offered=true;Copies[id]=Copies.GetValueOrDefault(id)+offered;}
            }
        }
        if(b.SecretCopies!=null)foreach(var book in World.Manuscripts){
            long units=world.OfferedManuals(p,book.Art);
            if(units>0){Offered=true;CountManual(book.Art,units);}
        }
        foreach(var g in b.Gear)if(!g.Equipped&&appraisal.Equipment(g).Selling)Add((int)g.Kind,1,GearPrice(g.Kind,g.Tier,g.Quality));
        foreach(var s in b.Papers)Add((int)s.Kind,appraisal.Paper(s).Offered,BasePrice(s.Tier,s.Quality,0,true));
        if(b.Drawings.AsSpan().ContainsAnyExcept(0L))
        for(int i=0;i<Count;i++)if(b.Drawings[i]>0){
            Add(Count+i,appraisal.Drawing((Design)i,b.Drawings[i]).Offered,2);
        }
        if(b.AttireItems!=null)foreach(var item in b.AttireItems)
            if(world.SellWeapon(p,item))Add(Armory.MarketCode(item.Info),1,world.WearPrice(item.Info));
        if(p.Sword>0||b.Swords.Count>0)Add(Sword,appraisal.Flight(false).Offered,100);
        if(p.Boat>0||b.Boats.Count>0)Add(Boat,appraisal.Flight(true).Offered,100);
    }
}
public sealed partial class World {
    public Exchange MarketAt(int site){
        var e=new Exchange();e.ReadRates(this);
        if(!ValidSite(site))return e;
        int map=Area[site];
        foreach(var p in People)if(MarketOf(p)==map&&MarketParticipant(p)&&HasKit(p)){
            if(p.Withhold)e.Traders++;else e.List(p,this);
        }
        return e;
    }
}
