namespace WenXian.Sim;
public sealed partial class Region {
    // A table in another world cannot alter this map's trees or paths.
    [System.Text.Json.Serialization.JsonIgnore] internal int MarketRevision;
}
public sealed partial class World {
    public static bool FairsEnabled=>false;
    int changedMarkets;
    void MarketChanged(Fair fair){
        int map=Area[fair.Site];
        Maps[map].MarketRevision++;
        changedMarkets|=1<<map;
    }
    internal void AddFair(Fair fair){
        if(!FairsEnabled)return;
        Fairs.Add(fair);
        if(fair.Open)MarketChanged(fair);
    }
    // A gathering uses the public ground outside every school's land. A permit
    // to reside there, school membership or an unbuilt lot is no exception.
    public bool FairGround(int map,int cell){
        var m=Maps[map];
        if(!m.Wild||(uint)cell>=m.Cells.Length||m.Cells[cell] is not (1 or 2)||m.Steps.Contains(cell))return false;
        foreach(var s in Sects.Values)if(Area[s.Site]==map&&s.Land.Contains(cell))return false;
        return true;
    }
    public bool FairSite(int site)=>Wild&&(uint)site<Sites.Count&&
        !Sects.ContainsKey(site)&&FairGround(Area[site],Cell(site));

    // An order belongs to one trader at one place and must still be backed
    // by the unspent, private item. Silver and purchasing intentions do not count.
    static bool Backed(Actor p,Consignment lot)=>lot.Owner==p&&lot.Units>0&&Backing(p,lot.Product)>=lot.Units;
    bool SellerPresent(Actor p)=>p.Asks is {Count:>0}&&!p.Withhold&&p.TradingAt==p.Site&&HasKit(p)&&OpenShop(p);
    public bool HasFairGoods(Actor p){
        if(!SellerPresent(p))return false;
        foreach(var lot in p.Asks!)if(Backed(p,lot))return true;
        return false;
    }

    // Count base value, not the scarcity mark-up on a lone item. A trader
    // already at a counter may sell the remainder below this entry threshold.
    internal bool CanSetStall(Actor p){
        if(!SellerPresent(p))return false;
        int left=I("fairValue");
        foreach(var lot in p.Asks!){
            if(!Backed(p,lot))continue;
            left-=(int)Math.Min(left,lot.Units)*BasePriceFor(lot.Product);
            if(left<=0)return true;
        }
        return false;
    }
    bool ReadyForFair(Actor p,long notice=0)=>OpenShop(p)&&HasKit(p)&&(p.Act==Work.Rest||p.Until<=Tick+notice)&&
        p.Alert==null&&!p.Refining&&p.Cargo.Count==0&&p.TaskMine<0&&p.RescueBank<0&&!InCampaign(p)&&
        (p.Rank>=4||p.Xp<Need(p)||p.Retry>Tick)&&!(MemberOf(p) is {} sect&&RequiredDuty(sect,p));
    bool StallAt(int id,int site)=>Get(id) is {} p&&p.Site==site&&p.Act==Work.Rest&&HasFairGoods(p);

    // Compare actual postings against the same need, budget and quote used by
    // SeekGoods. This preview never reserves stock or changes a trader's mind.
    internal int FairInterest(Actor buyer,Actor seller,long notice=0){
        if(buyer==seller||buyer.Available<=0||!ReadyForFair(buyer,notice)||!SellerPresent(seller)||
            notice==0&&buyer.Shop.LastPurchase>=0&&buyer.Shop.LastPurchase/Month==Tick/Month||
            !desks.TryGetValue(seller.Site,out var desk))return 0;
        var a=Appraise(buyer);
        int budget=a.FundsForGoods(),best=0;
        foreach(var lot in seller.Asks!){
            int code=lot.Product/32;
            if(!Backed(seller,lot)||Locked(seller,code))continue;
            int price=PriceFor(desk,lot.Product);
            if(price>(code==Exchange.Pill?buyer.Available:budget)||seller.Stones>int.MaxValue-price||
               !Needs(buyer,lot.Product,in a))continue;
            best=Math.Max(best,desk.ByProduct[lot.Product].Priority);
        }
        return best;
    }
    bool InFairRange(int site,Fair f)=>Area[f.Site]==Area[site]&&
        Maps[Area[site]].DistanceSquared(Cell(f.Site),Cell(site))<=25;
    bool NearbyFair(int site){
        foreach(var f in Fairs)if(InFairRange(site,f))return true;
        return false;
    }
    // Inviting someone to buy a specific lot is a deliberate choice. The
    // separate chance to pass along casual news (WillTell) does not apply.
    public bool PlanFair(Actor p)=>PlanFair(p,false);
    bool PlanFair(Actor p,bool autonomous){
        if(!FairsEnabled||Solitary(p)||MemberOf(p)!=null||!ReadyForFair(p)||!CanSetStall(p)||!FairSite(p.Site)||
           NearbyFair(p.Site)||Fairs.Any(f=>f.Host==p.Id))return false;
        var f=new Fair{Site=p.Site,Host=p.Id,Opens=Tick+3*Month};
        // Start with a friend who actually wants the goods. One friend and
        // the host cannot open a fair by themselves. Include other known,
        // willing buyers without reaching strangers or opponents across the map.
        var guests=new List<Actor>();
        foreach(int id in p.Links.Keys){
            if(Get(id) is not {} q||Solitary(q)||!Friendly(p,q)&&p.Affinity(id)<=0||Shuns(p,id)||Shuns(q,p.Id)||
               !CanMessage(p,q.Site)||FairInterest(q,p,3*Month)==0||
               q.Site!=p.Site&&(C("fairVisit")==0||Next(q,p.Site)<0))continue;
            guests.Add(q);
        }
        if(autonomous&&!guests.Any(q=>Friendly(p,q)))return false;
        foreach(var q in guests){
            int id=q.Id;
            FieldMail.Add(new(id,Tick+HelpDelay(p,q),Market:p.Site,Inviter:p.Id));
        }
        AddFair(f);f.Informed.Add(p.Id);
        // The appointment is three months away, with the existing three
        // months of grace. Do not leave after just the first monthly check.
        long lastCheck=((f.Opens+Month-1)/Month+3)*Month;
        Set(p,Work.Rest,lastCheck+1-Tick,"留在山谷，邀集亲友赶集");return true;
    }
    // Count a person once, even if selling to one neighbour and buying from
    // another. An unrelated posting cannot fill the last place in the group.
    bool EnoughTraders(Actor host,List<Actor> near,int minimum){
        if(near.Count<minimum)return false;
        var traders=new HashSet<int>();
        bool CountCustomers(Actor seller){
            foreach(var q in near){
                if(q==seller||traders.Contains(q.Id)&&traders.Contains(seller.Id))continue;
                if(FairInterest(q,seller)==0||q.Site!=host.Site&&Next(q,host.Site)<0)continue;
                traders.Add(seller.Id);traders.Add(q.Id);
                if(traders.Count>=minimum)return true;
            }
            return false;
        }
        if(CountCustomers(host))return true;
        if(traders.Count==0)return false;
        foreach(var seller in near){
            if(seller==host||seller.Act!=Work.Rest||!CanSetStall(seller))continue;
            if(seller.Site!=host.Site&&Next(seller,host.Site)<0)continue;
            if(CountCustomers(seller))return true;
        }
        return false;
    }
    void JoinStalls(Fair f,IEnumerable<Actor> people){
        foreach(var p in people)
            if(p.Site==f.Site&&p.Act==Work.Rest&&!f.Stalls.Contains(p.Id)&&CanSetStall(p))f.Stalls.Add(p.Id);
        PlaceCounters(f);
    }
    // Keep the same population order within each site and each 16-cell zone.
    // Retain capacities only. New stall locations cannot affect this snapshot.
    sealed class MarketGroups {
        public readonly List<Actor> Ready=[],Near=[];
        public readonly Dictionary<int,List<Actor>> Sites=[];
        public readonly Dictionary<(int map,int zone),List<Actor>> Zones=[];
        readonly List<List<Actor>> buffers=[];
        int used;
        public List<Actor> Group(){
            if(used==buffers.Count)buffers.Add([]);
            return buffers[used++];
        }
        public void Clear(){
            Sites.Clear();Zones.Clear();Ready.Clear();Near.Clear();
            for(int i=0;i<used;i++)buffers[i].Clear();
            used=0;
        }
    }
    readonly MarketGroups marketGroups=new();
    public void CheckFairs(){
        if(!FairsEnabled)return;
        try{CheckFairs(marketGroups);}
        finally{marketGroups.Clear();}
    }
    void CheckFairs(MarketGroups snapshot){
        PruneFairs();
        if(People.Count<3&&Fairs.Count==0)return;
        var ready=snapshot.Ready;
        var local=snapshot.Sites;
        foreach(var p in People){
            if(!ReadyForFair(p))continue;
            ready.Add(p);
            if(!local.TryGetValue(p.Site,out var list))local[p.Site]=list=snapshot.Group();
            list.Add(p);
        }

        foreach(var f in Fairs.ToArray()){
            if(!f.Open){
                if(Tick<f.Opens)continue;
                var host=Get(f.Host)!;
                if(!ReadyForFair(host)||!local.TryGetValue(f.Site,out var guests)||!EnoughTraders(host,guests,3)){
                    if(Tick>=f.Opens+Month*3)EndFair(f);
                    continue;
                }
                f.Open=true;
                JoinStalls(f,guests);
                if(f.Stalls.Count==0)EndFair(f);
                continue;
            }
            JoinStalls(f,local.GetValueOrDefault(f.Site)??[]);
        }
        if(ready.Count<5)return;
        var groups=snapshot.Zones;
        foreach(var p in ready){
            int map=Area[p.Site];
            var key=(map,Maps[map].Zone(Cell(p.Site)));
            if(!groups.TryGetValue(key,out var list))groups[key]=list=snapshot.Group();
            list.Add(p);
        }
        var near=snapshot.Near;
        foreach(var p in ready){
            if(p.Act!=Work.Rest||!CanSetStall(p)||!FairSite(p.Site)||NearbyFair(p.Site))continue;
            int map=Area[p.Site];var m=Maps[map];int c=Cell(p.Site);
            int x=c%m.Width,y=c/m.Width;
            near.Clear();
            for(int row=Math.Max(0,y-5)/16;row<=Math.Min(m.Height-1,y+5)/16;row++)
            for(int col=Math.Max(0,x-5)/16;col<=Math.Min(m.Width-1,x+5)/16;col++)
                if(groups.TryGetValue((map,row*m.Columns+col),out var group))
                foreach(var q in group)
                    if(m.DistanceSquared(c,Cell(q.Site))<=25)near.Add(q);
            if(!EnoughTraders(p,near,5))continue;
            var fair=new Fair{Site=p.Site,Opens=Tick,Open=true};
            foreach(var q in near)fair.Informed.Add(q.Id);
            AddFair(fair);JoinStalls(fair,local[p.Site]);
            if(fair.Stalls.Count==0){EndFair(fair);continue;}
            if(p.Until<=Tick)Set(p,Work.Rest,Month,"山中摆摊，等候买家");
        }
    }
    // Called only at a normal decision point. Learning of a fair never
    // interrupts meditation, conversation, travel or a prior obligation.
    internal bool ConsiderFair(Actor p){
        if(!FairsEnabled||Fairs.Count==0&&p.Links.Count<2||!ReadyForFair(p))return false;
        bool stocked=CanSetStall(p);
        Fair? best=null;double bestChance=0;
        foreach(var f in Fairs){
            if(!f.Open&&Solitary(p))continue;
            bool join=stocked&&f.Open&&InFairRange(p.Site,f);
            if((!join&&!f.Informed.Contains(p.Id))||!FairSite(f.Site))continue;
            if(p.Site==f.Site){
                if(!f.Open){
                    if(Tick>=f.Opens||Get(f.Host) is not {} inviter||FairInterest(p,inviter)==0)return false;
                    Set(p,Work.Rest,f.Opens+Month-Tick,"应邀到场，等候开市");return true;
                }
                if(!SeekGoods(p))return false;
                Set(p,Work.Rest,Month,"山中赶集，与同道当面交易");return true;
            }
            int interest=0;
            if(f.Open){
                foreach(int id in f.Stalls)if(Get(id) is {} seller)interest=Math.Max(interest,FairInterest(p,seller));
            }else if(Get(f.Host) is {} host)interest=FairInterest(p,host);
            if(stocked&&interest==0)
                foreach(var q in Local[f.Site])if(q.Site==f.Site)interest=Math.Max(interest,FairInterest(q,p));
            // Stocked neighbours can share the existing foot traffic even
            // before a customer reaches the row. Never open a rival site here.
            if(join&&interest==0)interest=1;
            if(interest==0)continue;
            int distance=Distance(p.Site,f.Site);
            double chance=C("fairVisit")*(p.Aim==Aspiration.Trade?1.8:p.Goal==2?1.4:1)*(1+interest/8d)*5/(5d+distance);
            if(chance>bestChance&&Next(p,f.Site)>=0){best=f;bestChance=chance;}
        }
        var n=p.Temper;
        if(best!=null){
            double visit=PersonalChance(bestChance,50+.2*(p.Values[3]-50),.40*n.Social+.35*n.Curiosity+.25*n.Courage);
            return Chance(visit)&&Go(p,best.Site,"闻讯赶集，寻访合适的买卖");
        }
        return stocked&&p.Links.Count>=2&&Chance(PersonalChance(p.Goal==2?9:2,50+.2*(p.Values[7]-50),
            .50*n.Social+.25*n.Candor+.25*n.Drive))&&PlanFair(p,true);
    }
    void EndFair(Fair f){
        Fairs.Remove(f);
        if(f.Open)MarketChanged(f);
        FieldMail.RemoveAll(l=>l.Market==f.Site&&l.Land==null&&l.Mine==null&&l.Report<0);
    }
    internal void RetireFairs(){
        if(FairsEnabled)return;
        Fairs.Clear();
        for(int i=FieldMail.Count-1;i>=0;i--){
            var letter=FieldMail[i];
            if(letter.Market<0)continue;
            if(letter.Land==null&&letter.Mine==null&&letter.Report<0)FieldMail.RemoveAt(i);
            else FieldMail[i]=letter with{Market=-1,Inviter=0};
        }
        foreach(var outing in Outings.Where(o=>o.Kind==OutingKind.Market).ToArray())
            Disband(outing,"集市已关闭");
    }
    void PackStall(Actor p){
        if(!Wild||Fairs.Count==0)return;
        var f=Fairs.Find(x=>x.Site==p.TradingAt);
        if(f==null)return;
        if(f.Open){
            if(!f.Stalls.Remove(p.Id))return;
            if(f.Stalls.Count==0)EndFair(f);
            else TrimCounters(f);
        }else if(f.Host==p.Id)EndFair(f);
    }
    internal void PruneFairs(){
        if(Fairs.Count==0)return;
        // Mines and cave entrances stay fixed throughout this pass.
        var obstacles=new MarketSurvey?[Maps.Length];
        for(int i=Fairs.Count-1;i>=0;i--){
            var f=Fairs[i];
            if(!FairSite(f.Site)){EndFair(f);continue;}
            if(!f.Open){
                if(!StallAt(f.Host,f.Site)||!CanSetStall(Get(f.Host)!)||MemberOf(Get(f.Host)!)!=null)EndFair(f);
                continue;
            }
            f.Stalls.RemoveWhere(id=>!StallAt(id,f.Site));
            if(f.Counters==null||f.Counters.Any(at=>at.Seller==0)){f.Counters=null;PlaceCounters(f);}
            else {
                int map=Area[f.Site];
                TrimCounters(f,obstacles[map]??=MarketObstacles(map));
            }
            if(f.Stalls.Count==0)EndFair(f);
        }
    }
}
