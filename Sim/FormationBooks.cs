using System.Text.Json.Serialization;
namespace WenXian.Sim;

// Identity follows the volume, not its current owner's name or inventory slot.
public sealed class ArrayBook {
    public int WorkId,Author,Grade;
    public string By="";
    public bool Copy,Copied;
    [JsonIgnore] public string Title=>By+"一二三四五六七八九十"[Grade-1]+"级阵法书";
    [JsonIgnore] public string Label=>"《"+Title+"》"+(Copy?"抄本":Copied?"原本·已抄":"原本");
    [JsonIgnore] public int Price=>Grade<=5?50*Grade:250+(Grade-5)*150;
    [JsonIgnore] internal int ProductId=>checked(-2*WorkId-(Copy?1:0));
    internal ArrayBook? Transcribe(){
        if(Copy||Copied)return null;
        Copied=true;
        return new(){WorkId=WorkId,Author=Author,By=By,Grade=Grade,Copy=true,Copied=true};
    }
}
public sealed partial class Satchel {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<ArrayBook>? Arrays;
}
public sealed class ArrayEntry {
    public ArrayBook Book=new();
    public int Donor,Creditor,Due;
    public long Received;
}
public sealed partial class Sect {
    public SortedList<int,ArrayEntry> ArrayLibrary=new();
}
public sealed partial class World {
    public int ArraySeq;
    public long ArrayYear=-1;
    internal static readonly string[] ArrayOdds=Enumerable.Range(1,10).Select(n=>"arrayOdds"+n).ToArray();
    internal ArrayBook WriteArray(Actor p,int grade){
        var book=new ArrayBook{WorkId=++ArraySeq,Author=p.Id,By=p.Name,Grade=grade};
        (p.Bag.Arrays??=[]).Add(book);
        LifeEvent(p,Deed.Craft,"参悟阵理，著《"+book.Title+"》",$"《{book.Title}》终于写成，这些阵理有了可供后来者翻检的去处。",chronicle:true);
        return book;
    }
    internal void ArrayInsight(){
        long year=Tick/Year;
        if(ArrayYear==year)return;
        ArrayYear=year;
        int cap=I("arrayCap");
        double chance=C("arrayChance");
        if(cap==0||chance==0)return;
        // Reservoir sampling keeps late entries as likely as the first five.
        var chosen=new List<Actor>(cap);
        int n=0;
        foreach(var p in People){
            if(p.Child||p.End<=Tick||!Chance(chance))continue;
            if(++n<=cap)chosen.Add(p);
            else {int slot=Pick(n);if(slot<cap)chosen[slot]=p;}
        }
        foreach(var p in chosen){
            int roll=Pick(10000),grade=1;
            while(grade<10&&(roll-=(int)Math.Round(C(ArrayOdds[grade-1])*100))>=0)grade++;
            WriteArray(p,grade);
        }
    }
    public bool CopyArray(Actor p,ArrayBook original){
        if(!HasKit(p)||!OpenShop(p)||p.Bag.Arrays?.Contains(original)!=true||original.Transcribe() is not {} copy)return false;
        p.Bag.Arrays.Add(copy);
        FactOf(p,Deed.Craft,"誊抄《"+original.Title+"》，此书已达誊抄上限",personal:true);
        return true;
    }
    public bool CanDonateArray(Actor p,Sect s,ArrayBook book)=>p.Bag.Arrays?.Contains(book)==true&&
        (book.Copy||!book.Copied)&&!s.ArrayLibrary.ContainsKey(book.Grade)&&s.Has(Hall.Library)&&StockBlock(s,p)=="";
    public bool DonateArray(Actor p,Sect s,ArrayBook book){
        if(!CanDonateArray(p,s,book))return false;
        ArrayBook copy;
        if(book.Copy){p.Bag.Arrays!.Remove(book);copy=book;}
        else copy=book.Transcribe()!;
        s.ArrayLibrary.Add(copy.Grade,new(){Book=copy,Donor=p.Id,Creditor=p.Id,Due=copy.Price,Received=Tick});
        string line=p.Name+"献《"+book.Title+"》抄本入藏书阁，酬"+copy.Price+"灵石";
        LifeEvent(p,Deed.Membership,line,$"《{book.Title}》的抄本进了藏书阁，门中后来的人也能参详。",chronicle:true);
        CourtEvent(s,line,p.Id);
        PayArrayDues(s);
        return true;
    }
    internal void PayArrayDues(Sect s){
        if(s.ArrayLibrary.Count==0||!s.Has(Hall.Store))return;
        long cash=Surplus(s);
        if(cash<=0)return;
        foreach(var entry in s.ArrayLibrary.Values.Where(e=>e.Due>0).OrderBy(e=>e.Received)){
            if(Get(entry.Creditor) is not {} p||p.End<=Tick)continue;
            int n=(int)Math.Min(Math.Min(cash,entry.Due),int.MaxValue-p.Stones);
            if(n<=0)continue;
            cash-=n;s.Stones-=n;p.Stones+=n;entry.Due-=n;
            PostVault(s,-n,"献书酬金·"+entry.Book.Title,p.Id);
            FactOf(p,Deed.Membership,s.Name+"付《"+entry.Book.Title+"》酬金"+n+"灵石，尚欠"+entry.Due,personal:true);
            RefreshOffers(p);
            if(cash==0)break;
        }
    }
    void TransferArrayDebt(Actor lost){
        if(ArraySeq==0)return;
        // At most ten grades. Walk the sorted values without allocating
        // an iterator for every court on every death.
        foreach(var s in Sects.Values)for(int i=0;i<s.ArrayLibrary.Count;i++){
            var entry=s.ArrayLibrary.GetValueAtIndex(i);
            if(entry.Due==0||entry.Creditor!=lost.Id)continue;
            var k=lost.Family;
            IEnumerable<int> relatives=new[]{k?.Mate??0}.Concat(k?.Children??[]).Append(k?.Father??0).Append(k?.Mother??0)
                .Concat(People.Where(q=>q!=lost&&Related(lost.Id,q.Id)).Select(q=>q.Id));
            var heir=relatives.Select(Get).FirstOrDefault(q=>q!=null&&q!=lost&&q.End>Tick);
            if(heir==null){
                CourtEvent(s,lost.Name+"无人继承，注销献书余款"+entry.Due+"灵石");
                entry.Due=entry.Creditor=0;
            }else{
                entry.Creditor=heir.Id;
                FactOf(heir,Deed.Inherit,"承继"+lost.Name+"在"+s.Name+"的献书余款"+entry.Due+"灵石",lost.Id,personal:true);
            }
        }
    }
    public bool ArrayOffer(Actor p,ArrayBook book)=>CanList(p)&&!Locked(p,FirstCopy)&&
        (book.Copied&&!book.Copy||MemberOf(p) is not {} s||s.ArrayLibrary.ContainsKey(book.Grade));
    int ArrayOffers(Actor buyer,List<MarketLine> lines){
        if(ArraySeq==0||MarketOf(buyer)<0)return 0;
        int before=lines.Count;
        foreach(var seller in People)if(seller.Bag.Arrays is {Count:>0} volumes&&MarketOf(seller)==MarketOf(buyer))
            foreach(var book in volumes)if(ArrayOffer(seller,book)){
                string reason=seller==buyer?"自有":!OpenShop(buyer)?"忙碌":buyer.Shop.LastPurchase==Tick?"已购":buyer.Available<book.Price?"不足":"";
                lines.Add(new(book.ProductId,book.Label,1,book.Price,seller==buyer?1:0,reason=="",reason));
            }
        return lines.Count-before;
    }
    bool BuyArray(Actor p,int product,int expected,Actor? seller=null){
        if(!HasKit(p)||!OpenShop(p)||p.Available<expected||p.Shop.LastPurchase==Tick)return false;
        if(seller==null)seller=People.Find(q=>q.Bag.Arrays?.Exists(x=>x.ProductId==product)==true);
        if(seller==null||seller==p||MarketOf(seller)!=MarketOf(p)||seller.Bag.Arrays?.Find(x=>x.ProductId==product) is not {} book||
           book.Price!=expected||seller.Stones>int.MaxValue-expected||!ArrayOffer(seller,book))return false;
        seller.Bag.Arrays.Remove(book);(p.Bag.Arrays??=[]).Add(book);
        SettleSale(seller,p,expected,book.Label,FirstCopy,true);
        return true;
    }
    // A listing fixes the buyer roster for this review. Workers only
    // screen the same snapshot. Money, books and purchase limits remain
    // live, and sellers still choose the first eligible buyer in order.
    int[] bookMarkets=[];
    void CheckBookMarkets(int block){
        int end=Math.Min(People.Count,(block+1)*256);
        for(int i=block*256;i<end;i++){
            var q=People[i];
            bookMarkets[i]=!IsPossessed(q)&&OpenShop(q)&&MemberOf(q)!=null?MarketOf(q):-2;
        }
    }
    Dictionary<int,List<Actor>> BookShoppers(){
        int n=People.Count;
        if(bookMarkets.Length<n)bookMarkets=new int[n+256];
        int blocks=(n+255)/256;
        if(n>=2048&&WorkParallelism>1)SimulationBlocks(blocks,CheckBookMarkets);
        else for(int b=0;b<blocks;b++)CheckBookMarkets(b);
        Dictionary<int,List<Actor>> markets=[];
        for(int i=0;i<n;i++){
            int map=bookMarkets[i];
            if(map==-2)continue;
            if(!markets.TryGetValue(map,out var buyers))markets.Add(map,buyers=[]);
            buyers.Add(People[i]);
        }
        return markets;
    }
    void ArrayBookMonth(){
        if(ArraySeq==0)return;
        Dictionary<int,List<Actor>>? shoppers=null;
        foreach(var p in People){
            if(p.Bag.Arrays is not {Count:>0} books||p.Child||IsPossessed(p))continue;
            if(!p.Moving&&MemberOf(p) is {} s&&AtSect(p,s)){
                var t=BehaviorNature(p);
                double willingness=Math.Clamp(.5*p.Belonging+.2*t.Giving+.2*t.Loyalty+.1*(100-t.Independence),1,99);
                foreach(var book in books){
                    if(!CanDonateArray(p,s,book))continue;
                    if(IdentityRoll(Seed,p.Id,unchecked(38771+book.WorkId*31+s.Id*13+(int)(Tick/Year)))%100<willingness){
                        DonateArray(p,s,book);break;
                    }
                }
            }
            if(!CanList(p))continue;
            foreach(var book in books){
                if(!ArrayOffer(p,book)||book.Copied&&!book.Copy)continue;
                // Build a small-world buyer index only in months with an
                // actual listing. Keep actor order for deterministic replays.
                shoppers??=BookShoppers();
                if(!shoppers.TryGetValue(MarketOf(p),out var candidates))break;
                var buyer=candidates.Find(q=>q!=p&&q.Shop.LastPurchase!=Tick&&
                    MemberOf(q) is {} home&&!home.ArrayLibrary.ContainsKey(book.Grade)&&
                    q.Bag.Arrays?.Any(b=>b.Grade==book.Grade)!=true&&Appraise(q).FundsForGoods()>=book.Price);
                if(buyer!=null&&BuyArray(buyer,book.ProductId,book.Price,p))break;
            }
        }
    }
}
