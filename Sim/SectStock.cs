namespace WenXian.Sim;

public sealed partial class Sect {
    // The library owns all written copies. Stock.Drawings stays empty.
    public Satchel Stock=new();
    public long Stones;
    public long[] Drawings=new long[Formula.All.Length];
    public Dictionary<int,int> Scrolls=new(); // technique -> original copyist
    public List<int> Biographies=new();
}

public sealed partial class World {
    bool ValidSectStock(Sect s){
        var bag=s.Stock;
        if(bag.Pills!=0||s.Scrolls==null||s.Biographies==null||s.Drawings==null||s.Drawings.Length!=Formula.All.Length||
            s.Stones<0||bag.Drawings.Any(n=>n!=0)||s.Drawings.Any(n=>n<0||n>1L<<50))return false;
        if(!s.Has(Hall.Store)&&(s.Pills!=0||s.Stones!=0||bag.Ore+bag.Hide+bag.Sheets+bag.Ink+bag.Brushes+bag.Timber!=0||
            bag.Gear.Count+bag.Papers.Count+bag.Boats.Count+bag.Swords.Count!=0||bag.AttireItems is {Count:>0}||bag.Medicines is {Count:>0}||bag.SkyStones is {Count:>0}))return false;
        if(!s.Has(Hall.Library)&&(bag.Copies.Count!=0||s.Scrolls.Count!=0||s.Biographies.Count!=0||s.Drawings.Any(n=>n!=0)))return false;
        return s.Biographies.Distinct().Count()==s.Biographies.Count&&s.Biographies.All(id=>Books.Any(b=>b.Id==id))&&
            s.Scrolls.All(kv=>(uint)kv.Key<Laws.Count&&kv.Value>0&&!Laws[kv.Key].PrivateTeaching&&
                Laws[kv.Key].Editions?.Any(e=>e.Sect==s.Id&&e.Scribe==kv.Value&&e.Site==s.Site&&e.Written>=s.Founded)==true);
    }

    public string StockBlock(Sect s,Actor? p){
        if(!Exists(s)||!s.Has(Hall.Store))return s.WildCourt?"库房已毁，待重建":"大殿落成后获赠库房";
        if(p==null||MemberOf(p)!=s)return "请选本宗成员";
        if(!AtSect(p,s)||!HasKit(p)||!Free(p)||p.Plan!=null)return "需门人在本地且空闲";
        return "";
    }
    // Only an explicit, completed withdrawal changes public property into private goods.
    public bool MovePill(Sect s,Actor p,bool deposit){
        if(deposit&&StockBlock(s,p)!="")return false;
        if(deposit){
            if(p.Bag.Pills==0||s.Pills>=I("sectStock"))return false;
            p.Bag.Pills--;s.Pills++;s.ReceivedPills++;
        }else{
            if(s.Pills==0||p.Bag.Pills==int.MaxValue||!Permission(s,p,"丹药","筑基丹一颗"))return false;
            s.Pills--;ReceivePills(p,1);
        }
        p.Shop.Note(Tick,(deposit?"存入":"领自")+s.Name+" · 筑基丹一颗");
        RefreshOffers(p);return true;
    }
    public bool MoveCopy(Sect s,Actor p,Manuscript copy,bool deposit){
        if(!s.Has(Hall.Library)||!deposit&&(!s.Stock.Copies.Contains(copy)||!Permission(s,p,"抄本","功法抄本"))||deposit&&StockBlock(s,p)!="")return false;
        var from=deposit?p.Bag:s.Stock;var to=deposit?s.Stock:p.Bag;
        if(!from.Copies.Remove(copy))return false;
        to.Copies.Add(copy);RefreshOffers(p);return true;
    }
    public bool IssuePills(Sect s,Actor p){
        if(RefiningBlock(p)!=""||s.Pills<PillCount(p)||!Permission(s,p,"丹药",$"筑基丹{PillCount(p)}颗"))return false;
        s.Pills-=PillCount(p);
        return RefineDose(p,true,$"从{s.Name}库房领取筑基丹{PillCount(p)}颗");
    }
    public bool CopyScroll(Sect s,Actor p,int law){
        if(StockBlock(s,p)!=""||!s.Has(Hall.Library)||!p.Arts.Contains(law))return false;
        var art=Laws[law];
        if(art.CopiesLeft==0||!s.Scrolls.TryAdd(law,p.Id))return false;
        (art.Editions??=[]).Add(new(s.Id,p.Id,s.Site,Tick));
        art.RecordCopies(1);
        FactOf(p,Deed.Membership,$"抄录《{art.Name}》，收入{s.Name}藏书阁",art:law);
        return true;
    }
    public bool CopyBook(Sect s,Actor p,int id){
        if(StockBlock(s,p)!=""||!s.Has(Hall.Library)||s.Biographies.Contains(id)||!Books.Any(b=>b.Id==id))return false;
        s.Biographies.Add(id);return true;
    }
    public bool StudyScroll(Sect s,Actor p,int law){
        if(StockBlock(s,p)!=""||!s.Has(Hall.Library)||!s.Scrolls.TryGetValue(law,out int source)||!CanStudy(p,Laws[law])||
            p.Act==Work.Learn&&p.Pending==law)return false;
        var f=Laws[law];
        int edition=f.Editions!.FindLastIndex(e=>e.Sect==s.Id&&e.Scribe==source&&e.Site==s.Site)+1;
        ReceiveArt(p,f,Succession.SectLibrary,source,edition);
        if(s.WildCourt)Attach(p,3);
        FactOf(p,Deed.Learn,$"在{s.Name}藏书阁读{Who(source)}所抄《{f.Name}》",source,law);
        return true;
    }
    public string SectForgeBlock(Sect s,Actor? p,Design design){
        if(!s.Has(Hall.Forge))return "炼器房尚未落成";
        string block=StockBlock(s,p);
        if(block!="")return block;
        if(!Enum.IsDefined(design)||Formula.All[(int)design].Job!=Vocation.Forge)return "需要法器图样";
        if(ForgeLaw.Is(design)){
            if(!s.WildCourt)return "高阶器须在山门工坊炼造";
            var issue=ForgeBlock(p!,design);if(issue!="")return issue;
        }
        if(design!=Design.Needle&&!p!.Shop.Knows(design)&&s.Drawings[(int)design]==0)return "需本人掌握或阁中备有图纸";
        if(s.WildCourt){
            if(s.Orders.ContainsKey(p!.Id))return "已有宗门在制品";
            if(p.Shop.Job!=Vocation.Forge||p.Shop.Paused)return "需在业炼器师";
            return SupplyOrder(s,p,new(){Recipe=design},false);
        }
        if(s.Stock.Ore<BatchCost(design)||s.Stock.Hide<1)return "请先将玄铁和兽皮存入库房";
        return "";
    }
    public bool SectForge(Sect s,Actor p,Design design){
        if(SectForgeBlock(s,p,design)!="")return false;
        if(s.WildCourt)return SupplyOrder(s,p,new(){Recipe=design},true)=="";
        s.Stock.Ore-=BatchCost(design);s.Stock.Hide--;AuditSupply(0,-BatchCost(design),"公单");AuditSupply(1,-1,"公单");
        p.Shop.Shifts++;
        return FinishBatch(p,design,s.Stock);
    }

    // Move the exact physical objects. Worn and in-use items stay with their owner.
    public bool MoveGear(Sect s,Actor p,Gear g,bool deposit){
        if(g.Equipped||!deposit&&(!s.Stock.Gear.Contains(g)||!Permission(s,p,"法器",g.Title+" #"+g.Id))||deposit&&StockBlock(s,p)!="")return false;
        var from=deposit?p.Bag:s.Stock;var to=deposit?s.Stock:p.Bag;
        if(!from.Gear.Remove(g))return false;
        to.Gear.Add(g);if(!deposit&&s.WildCourt&&p.Encounter==null)FitBest(p,g);RefreshOffers(p);return true;
    }
    public bool MovePaper(Sect s,Actor p,PaperStack stack,bool deposit,long? quantity=null){
        var from=deposit?p.Bag:s.Stock;var to=deposit?s.Stock:p.Bag;
        long count=quantity??stack.Count;
        if(!from.Papers.Contains(stack)||count<=0||count>stack.Count||to.Papers.Any(h=>h.Kind==stack.Kind&&h.Quality==stack.Quality&&h.Tier==stack.Tier&&h.Count>(1L<<50)-count))return false;
        if(deposit?StockBlock(s,p)!="":!Permission(s,p,"符箓",stack.Title+" × "+count))return false;
        if((stack.Count-=count)==0)from.Papers.Remove(stack);
        to.AddPaper(stack.Kind,stack.Tier,stack.Quality,count);RefreshOffers(p);return true;
    }
    public bool MoveFlight(Sect s,Actor p,int id,bool boat,bool deposit){
        if(deposit&&StockBlock(s,p)!="")return false;
        var vault=boat?s.Stock.Boats:s.Stock.Swords;
        var spare=boat?p.Bag.Boats:p.Bag.Swords;
        if(deposit){
            if(!spare.Remove(id))return false;
            vault.Add(id);
        }else{
            if(!vault.Contains(id)||!Permission(s,p,"飞行",(boat?"飞舟":"飞剑")+" #"+id))return false;
            vault.Remove(id);
            if(boat&&p.Boat==0)p.Boat=id;
            else if(!boat&&p.Sword==0)p.Sword=id;
            else spare.Add(id);
        }
        RefreshOffers(p);return true;
    }
    public bool MoveDrawing(Sect s,Actor p,Design d,bool deposit){
        if(!Enum.IsDefined(d)||!s.Has(Hall.Library)||deposit&&StockBlock(s,p)!="")return false;
        var from=deposit?p.Bag.Drawings:s.Drawings;var to=deposit?s.Drawings:p.Bag.Drawings;
        if(from[(int)d]==0||to[(int)d]>=1L<<50||!deposit&&!Permission(s,p,"图谱",Formula.All[(int)d].Name+"图谱"))return false;
        from[(int)d]--;to[(int)d]++;RefreshOffers(p);return true;
    }
    public bool MoveMaterial(Sect s,Actor p,int type,bool deposit,long count,string purpose="领用"){
        if(deposit&&StockBlock(s,p)!=""||count<=0)return false;
        var from=deposit?p.Bag:s.Stock;var to=deposit?s.Stock:p.Bag;
        bool Move(ref long src,ref long dst){
            string name=type==6?"木料":SupplyNames[type];
            if(src<count||dst>(1L<<50)-count||!deposit&&!Permission(s,p,"材料",name+" × "+count))return false;
            src-=count;dst+=count;RefreshOffers(p);return true;
        }
        switch(type){
            case 0:return Move(ref from.Ore,ref to.Ore);
            case 1:return Move(ref from.Hide,ref to.Hide);
            case 2:return Move(ref from.Sheets,ref to.Sheets);
            case 3:return Move(ref from.Ink,ref to.Ink);
            case 4:return Move(ref from.Brushes,ref to.Brushes);
            case 6:return Move(ref from.Timber,ref to.Timber);
            case 5:
                if(deposit?count>p.Available:count>(s.WildCourt?Spendable(s):s.Stones)||count>int.MaxValue-p.Stones||
                    !Permission(s,p,"灵石",purpose+" "+count+" 灵石",true))return false;
                s.Stones+=deposit?count:-count;p.Stones+=deposit?-(int)count:(int)count;
                PostVault(s,deposit?count:-count,deposit?"门人交存":PositionInSect(p)+purpose,p.Id);
                RefreshOffers(p);return true;
            default:return false;
        }
    }

    public static bool NoLooseGoods(Estate e){
        var b=e.Bag;
        return b.Medicines is not {Count:>0}&&e.Stones==0&&b.Pills==0&&b.Ore+b.Hide+b.Sheets+b.Ink+b.Brushes+b.Timber==0&&
            b.Gear.Count+b.Papers.Count+b.Swords.Count+b.Boats.Count==0;
    }
    public static bool OnlyDrawings(Estate e)=>NoLooseGoods(e)&&e.Bag.Arrays is not {Count:>0}&&e.Bag.SecretCopies==null&&e.Bag.AttireItems is not {Count:>0}&&e.Bag.SkyStones is not {Count:>0};
    public bool Reclaim(Sect s,Actor p,Estate drop){
        if(StockBlock(s,p)!=""||drop.Site!=s.Site||!Estates.TryGetValue(s.Site,out var here))return false;
        int at=here.FindLastIndex(x=>ReferenceEquals(x,drop));
        if(at<0)return false;
        var b=drop.Bag;var bag=s.Stock;
        if(bag.Timber+b.Timber>1L<<50)return false;
        int take=Math.Min(Math.Max(0,I("sectStock")-s.Pills),b.Pills);
        bool leaveCopies=!s.Has(Hall.Library)&&(b.Copies.Count>0||b.Drawings.Any(n=>n!=0));
        // Personal wearables stay with the estate, not in the public warehouse.
        bool personal=b.Arrays is {Count:>0}||b.SecretCopies!=null||b.AttireItems is {Count:>0}||b.SkyStones is {Count:>0};
        if(leaveCopies||take<b.Pills||personal){
            var left=new Satchel{Pills=b.Pills-take,Arrays=b.Arrays,SecretCopies=b.SecretCopies,AttireItems=b.AttireItems,SkyStones=b.SkyStones};
            if(leaveCopies){left.Drawings=b.Drawings;left.Copies=b.Copies;}
            if(b.Medicines is not {Count:>0}&&take==0&&drop.Stones==0&&b.Ore+b.Hide+b.Sheets+b.Ink+b.Brushes+b.Timber==0&&
                b.Gear.Count+b.Papers.Count+b.Swords.Count+b.Boats.Count==0&&
                (leaveCopies||b.Copies.Count==0&&b.Drawings.All(n=>n==0)))return false;
            here[at]=new Estate(drop.Owner,s.Site,0,left);
        }else{
            here.RemoveAt(at);if(here.Count==0)Estates.Remove(s.Site);
        }
        s.Pills+=take;s.ReceivedPills+=take;
        if(!leaveCopies){
            bag.Copies.AddRange(b.Copies);
            for(int i=0;i<b.Drawings.Length;i++)s.Drawings[i]+=b.Drawings[i];
        }
        if(b.Medicines is {Count:>0} meds)(bag.Medicines??=[]).AddRange(meds);
        bag.Gear.AddRange(b.Gear);bag.Boats.AddRange(b.Boats);bag.Swords.AddRange(b.Swords);
        foreach(var paper in b.Papers)bag.AddPaper(paper.Kind,paper.Tier,paper.Quality,paper.Count);
        bag.Ore+=b.Ore;bag.Hide+=b.Hide;bag.Sheets+=b.Sheets;bag.Ink+=b.Ink;bag.Brushes+=b.Brushes;
        bag.Timber+=b.Timber;
        s.Stones+=drop.Stones;
        PostVault(s,drop.Stones,"遗物入库",p.Id);
        FactOf(p,Deed.Loot,$"为{s.Name}收回{Who(drop.Owner)}的遗物"+(leaveCopies?"，图谱和抄本留在原地":"，按类入藏")+(take<b.Pills?"，余丹留在原地":"")+(personal?"，私物留在原地":""),drop.Owner);
        return true;
    }
}
