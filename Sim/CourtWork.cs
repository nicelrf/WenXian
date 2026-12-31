namespace WenXian.Sim;

public sealed partial class Sect {
    // Material is consumed once, when the public job starts. Wages are paid on each actual shift.
    public SortedDictionary<int,CraftBatch> Orders=[];
    public long LabourPaid,PublicShifts;
}
public sealed partial class World {
    bool ValidWorkOrders(Sect s){
        if(s.Orders==null||s.LabourPaid<0||s.PublicShifts<0||s.LabourPaid>s.Expense)return false;
        foreach(var (id,b) in s.Orders){
            if(!s.Roster.Contains(id)||b==null||b.Started<s.Founded||b.Started>Tick||b.LastPublicShift<0||b.LastPublicShift>Tick||b.Done<0||b.Total<=b.Done||
                b.Total>1000||b.Roll is <0 or >=100||b.QualityRoll is <0 or >=60||b.Chance is <0 or >100||
                (b.WearKey==null)==(b.Recipe==null)||b.Recipe is {} d&&!Enum.IsDefined(d)||
                b.WearKey is int k&&((uint)k>=Armory.All.Count||Armory.All[k].Myth))return false;
        }
        return true;
    }
    // Quote the complete shortfall before touching any stock or consuming a limited listing.
    string SupplyOrder(Sect s,Actor p,CraftBatch b,bool commit){
        bool forge=b.Recipe is not {} d||Formula.All[(int)d].Job==Vocation.Forge;
        Span<int> needs=stackalloc int[5];needs.Clear();
        needs[forge?0:2]=b.Units;needs[forge?1:3]=b.Extra;if(!forge)needs[4]=1;
        ForgeLaw? law=null;
        if(b.Recipe is {} high&&ForgeLaw.Is(high)){
            var block=ForgeBlock(p,high);if(block!="")return block;
            law=PatternOf(high);b.Alternative=Alternate(s.Stock,law,null);
            string missing=MissingForge(s.Stock,law,b.Alternative,null);if(missing!="")return missing;
        }
        var goods=Catalogue();long bill=law?.Fee??0;
        bool makeBrush=!forge&&s.Stock.Brushes==0&&s.Stock.Ore>0&&s.Stock.Hide>0;
        if(makeBrush)needs[4]=0;
        for(int i=0;i<5;i++){
            int n=needs[i]=(int)Math.Max(0,needs[i]-Supply(s.Stock,i));
            if(n==0)continue;
            var offer=OfferFor(goods[SupplyKey(i)]);
            if(!offer.Available(n))return TreasuryClosed?"宝阁已关闭，库房尚缺"+SupplyNames[i]:SupplyNames[i]+"缺货";
            bill+=n*(long)offer.Price;
        }
        if(Spendable(s)<bill+I("courtWage"))return "公款不足，先留营建费";
        if(!commit)return "";
        for(int i=0;i<5;i++)if(needs[i]>0){
            string key=SupplyKey(i);RecordSale(key,OfferFor(goods[key]),needs[i]);
            Supply(s.Stock,i)+=needs[i];AuditSupply(i,needs[i],"宝阁");
        }
        if(makeBrush){
            s.Stock.Ore--;s.Stock.Hide--;s.Stock.Brushes++;
            AuditSupply(0,-1,"公库制笔");AuditSupply(1,-1,"公库制笔");AuditSupply(4,1,"公库制笔");
            LogCourt(s.Ledger,p.Name,"用公库玄铁和兽皮各一份，扎成符笔");
        }
        if(law!=null)SpendForge(s.Stock,law,b.Alternative);
        s.Stones-=bill;PostVault(s,-bill,"百工备料",p.Id);
        Supply(s.Stock,forge?0:2)-=b.Units;Supply(s.Stock,forge?1:3)-=b.Extra;
        AuditSupply(forge?0:2,-b.Units,"公单");AuditSupply(forge?1:3,-b.Extra,"公单");
        b.Started=Tick;b.Total=b.WearKey is int k?ForgeTurns(Armory.All[k]):BatchTurns(b.Recipe!.Value);
        b.Chance=b.WearKey is int index?ForgeChance(p,Armory.All[index]):MakeChance(p,b.Recipe!.Value);
        b.Roll=ShopRoll(p,331,100);b.QualityRoll=ShopRoll(p,332,60);
        s.Orders.Add(p.Id,b);
        if(law!=null)TraceForge(p,b.Recipe!.Value,"公库开炉");
        LogCourt(s.Ledger,p.Name,$"受领公单 · {b.Name}，需{b.Total}工时");
        p.Shop.Note(Tick,"宗门委制"+b.Name+" · 材料由公库支付");
        return "";
    }
    static Vocation JobFor(CraftBatch batch)=>batch.Recipe is {} recipe?Formula.All[(int)recipe].Job:Vocation.Forge;
    bool SelectPublicOrder(Sect s,Actor p){
        var j=p.Shop;
        if(j.Job==Vocation.None||j.Order!=null||j.WearOrder!=null||j.SkillOf(j.Job).Batch!=null||
            s.Leader==0||p.Id==s.Leader||Spendable(s)<I("courtWage"))return false;
        if(!Austerity(s)){
            if(s.Elders.Contains(p.Id))return false;
            if(s.Direct.ContainsKey(p.Id)&&!Chance(ServiceWill(p,35+p.Affinity(s.Leader)/2)))return false;
        }
        bool smith=j.Job==Vocation.Forge;
        // A stalled commission can pass to another qualified worker without a second
        // purchase, roll or fee. Never supersede a worker who is still making progress.
        foreach(var (artisan,batch) in s.Orders){
            if(JobFor(batch)!=j.Job||batch.Recipe is {} advanced&&ForgeLaw.Is(advanced)&&ForgeBlock(p,advanced)!="")continue;
            var holder=Get(artisan)!;
            if(holder.Shop.Job==j.Job&&Tick-Math.Max(batch.Started,batch.LastPublicShift)<=3L*Month*I("craftMonths"))return false;
            if(batch.WearKey is int key&&Armory.All[key].Rank>CraftTier(p,j.Forge)||
                batch.Recipe is {} known&&known is not (Design.Needle or Design.Fire)&&!j.Knows(known)&&s.Drawings[(int)known]==0)return false;
            s.Orders.Remove(artisan);s.Orders.Add(p.Id,batch);
            LogCourt(s.Ledger,p.Name,"接办"+holder.Name+"的公单 · "+batch.Name);
            return true;
        }
        if(s.Orders.Count>=2)return false;
        var bag=s.Stock;
        if(smith)foreach(var (kind,book) in ForgeBooks){
            if(!j.Knows(kind)||bag.Gear.Any(g=>g.Kind==kind)||ForgeBlock(p,kind)!="")continue;
            if(SupplyOrder(s,p,new(){Recipe=kind},true)=="")return true;
        }
        int target=Math.Clamp(2+s.Roster.Count/40,3,18);
        if(smith&&(bag.AttireItems?.Count??0)<target&&
            (bag.Gear.Count>=target||(bag.AttireItems?.Count??0)<=bag.Gear.Count)){
            int tier=CraftTier(p,j.Forge);
            int slot=Enumerable.Range(tier==0?1:0,tier==0?9:10).MinBy(i=>bag.AttireItems?.Count(w=>(int)w.Info.Slot==i)??0);
            var design=Armory.Get(tier,(BodySlot)slot,(Affinity)ShopRoll(p,336,4),ShopRoll(p,337,slot==0?Armory.WeaponCount:10));
            return SupplyOrder(s,p,new(){WearKey=design.Key},true)=="";
        }
        if(smith?bag.Gear.Count>=target:bag.Papers.Sum(a=>a.Count)>=target*3)return false;
        int best=int.MaxValue;double preferred=double.NegativeInfinity;Design? recipe=null;
        for(int i=smith?0:(int)Design.Fire;i<(smith?(int)Design.Fire:(int)Design.WindNail);i++){
            var d=(Design)i;
            if(!j.Knows(d)&&s.Drawings[i]==0&&d is not (Design.Needle or Design.Fire))continue;
            int count=smith?bag.Gear.Count(a=>a.Kind==d):(int)bag.Papers.Where(a=>a.Kind==d).Sum(a=>a.Count);
            if(count>best)continue;
            double motive=DesignPreference(p,d);
            if(count<best||motive>preferred){best=count;preferred=motive;recipe=d;}
        }
        return recipe!=null&&SupplyOrder(s,p,new(){Recipe=recipe},true)=="";
    }
    internal bool PublicShift(Sect s,Actor p){
        if(!s.Has(Hall.Forge)||!s.Has(Hall.Store)||!AtSect(p,s)||!OpenShop(p)||p.Shop.Paused||InCampaign(p)||
            p.Shop.LastWork==Tick||p.Shop.Next>Tick)return false;
        int wage=I("courtWage");
        if(Spendable(s)<wage||p.Stones>int.MaxValue-wage)return false;
        if(!s.Orders.ContainsKey(p.Id)&&!SelectPublicOrder(s,p))return false;
        var b=s.Orders[p.Id];
        if(JobFor(b)!=p.Shop.Job)return false;
        b.LastPublicShift=Tick;
        s.Stones-=wage;p.Stones+=wage;s.PublicShifts++;s.LabourPaid+=wage;
        PostVault(s,-wage,"百工工钱",p.Id);
        p.Shop.Note(Tick,$"公单 · {b.Name} {b.Done+1}/{b.Total}，工钱{wage}枚");
        RefreshOffers(p);
        if(++b.Done<b.Total)return true;
        s.Orders.Remove(p.Id);
        if(b.Recipe is {} d)FinishBatch(p,d,s.Stock,b);
        else{
            var skill=p.Shop.Forge;skill.Skill=Math.Min(100,skill.Skill+(b.Succeeded?3:1));
            if(b.Succeeded){
                skill.Made++;
                (s.Stock.AttireItems??=[]).Add(MakeWear(p,Armory.All[b.WearKey!.Value],WearSource.Crafted));
            }else skill.Failed++;
            FactOf(p,Deed.Craft,"为"+s.Name+"打造"+b.Name+(b.Succeeded?"，成品入库":"，未能制成"));
            if(b.Succeeded)RecognizeCraftMastery(p,CraftMastery.Forge,skill.Skill);
        }
        LogCourt(s.Ledger,p.Name,b.Name+(b.Succeeded?"制成入库":"试制失败，已付工钱"));
        return true;
    }
}
