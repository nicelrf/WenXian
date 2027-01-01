using System.Text.Json.Serialization;
namespace WenXian.Sim;

public sealed record Pledge(int Person,int Fee,int Extra){
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Partner {get;init;}
}
public sealed record Purchase(int Site,int Seller,int Price,bool Cave);
public sealed partial class Fund {
    public int Site,Leader;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Autonomous;
    // Zero until the first failed foundation check. A negative value means
    // this group has already used its one alternative to a crowded site.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long RecheckPlot;
    public List<int> Founders=[];
    public List<Pledge> Promises=[];
    public List<Purchase> Purchases=[];
    [JsonIgnore] public int Short{
        get{
            int pledged=0;
            foreach(var p in Promises)pledged=checked(pledged+p.Fee);
            return World.FoundingCost-Received-pledged;
        }
    }
    [JsonIgnore] public int LandShort{
        get{
            int price=0,extra=0;
            foreach(var sale in Purchases)price=checked(price+sale.Price);
            foreach(var p in Promises)extra=checked(extra+p.Extra);
            return price-extra;
        }
    }
}
public sealed partial class Sect {
    public bool WildCourt,Broken;
    public SortedSet<int> Elders=[],Roster=[],Permits=[],Trail=[];
    public Parcels Land=[],Claims=[];
    public Dictionary<int,MineNews> Intel=[];
    [JsonIgnore] public bool Declining=>WildCourt&&!Has(Hall.Main);
    [JsonIgnore] public int Disciples=>WildCourt?Roster.Count-Elders.Count-(Leader==0?0:1):Used(Hall.Dorm);
    public bool InYard(Region m,int cell)=>Land.Contains(cell)&&m.Cells[cell]!=0;
}
public sealed partial class World {
    public List<Fund> Funds=[];
    public List<Border> Borders=[];
    public double Power(Actor p)=>(p.Rank switch{0=>1,1=>20,2=>800,3=>64000,_=>10240000})*(1+.15*(Stage(p)-1));
    public double SectPower(Sect s){
        double power=0;
        foreach(int id in s.Roster)if(Get(id) is {Child:false} p)power+=Power(p);
        return power;
    }
    double Might(Actor p){
        var v=Stats(p);
        return Power(p)*(1+Bonus(p,0))*(v.Health+v.Damage+v.Defense)*(p.DisabledByWound?1-C("disabilityLoss")/100:1)*CombatStep(p)*(1+(p.Wolves?.Count??0)*.1);
    }
    static int Calling(Actor p)=>(p.Goal==3?20:0);
    double Ambition(Actor p){
        var nature=p.Temper;
        // Both dispositions contribute 0..42. A calling or trait remains independent.
        double initiative=BlendNature((Lore.Types[p.Type][0]=='E'?12:0)+p.Values[5]*.3,
            nature.Drive*.22+nature.Courage*.08+nature.Authority*.12);
        return Calling(p)+initiative;
    }
    // An offer of labour is different from an order in an empty treasury.
    double ServiceWill(Actor p,double basis){
        var n=p.Temper;
        return PersonalChance(basis,50+.15*(p.Values[7]-50),
            .40*n.Loyalty+.25*n.Discipline+.15*n.Giving+.20*(100-n.Independence));
    }
    double ExitWill(Actor p,double basis){
        var n=p.Temper;
        return PersonalChance(basis,50+.15*(p.Values[6]-50),
            .50*(100-n.Loyalty)+.30*n.Independence+.20*(100-n.Family));
    }
    public Fund? StartFund(Actor p){
        if(!Wild||p.Rank<1||!Free(p)||MemberOf(p)!=null||HasFoundingCommitment(p)||!CanBuild(p,p.Site))return null;
        var f=new Fund{Site=p.Site,Leader=p.Id,Founders=[p.Id]};Funds.Add(f);
        return f;
    }
    public bool PledgeTo(Fund f,Actor p,int fee,int extra=0,bool founder=false){
        if(!Funds.Contains(f)||p.Child||Get(p.Id)!=p||fee<0||extra<0||fee>f.Short||extra>f.LandShort||
            fee+(long)extra>p.Available||!f.Founders.Contains(p.Id)&&!f.Founders.Any(id=>Get(id) is {} a&&Friendly(a,p)))return false;
        if(founder&&!f.Founders.Contains(p.Id)){
            if(p.Rank<1||MemberOf(p)!=null||f.Founders.Count>=5||HasFoundingCommitment(p))return false;
            f.Founders.Add(p.Id);
            if(commitmentTick==Tick)fundFounders.Add(p.Id);
        }
        if(fee==0&&extra==0)return founder;
        f.Promises.Add(new(p.Id,fee,extra));p.Reserved+=fee+extra;RefreshOffers(p);return true;
    }
    public void Withdraw(Fund f,Actor p){
        if(!Funds.Contains(f))return;
        indexedFunds=-1;
        foreach(var d in f.Promises.Where(d=>d.Person==p.Id))p.Reserved-=d.Fee+d.Extra;
        f.Promises.RemoveAll(d=>d.Person==p.Id);f.Founders.Remove(p.Id);ReleaseOrganizer(f,p);RefreshOffers(p);
        if(f.RecheckPlot>0)f.RecheckPlot=0;
        if(f.Founders.Count==0)CloseFund(f,false);
        else f.Leader=Elect(f);
    }
    void WithdrawPledges(Actor p){
        foreach(var f in Funds.Where(f=>f.Founders.Contains(p.Id)||f.Promises.Any(a=>a.Person==p.Id)).ToArray())Withdraw(f,p);
    }
    void CloseFund(Fund f,bool pay){
        if(!Funds.Remove(f))return;
        indexedFunds=-1;
        EndAssembly(f,false);
        if(!pay)RefundGifts(f);
        foreach(var d in f.Promises)if(Get(d.Person) is {} p){
            p.Reserved-=d.Fee+d.Extra;
            if(pay)p.Stones-=d.Fee+d.Extra;
            RefreshOffers(p);
        }
    }
    public int Elect(Fund f){
        if(f.Founders.Count==1)return f.Founders[0];
        int count=f.Founders.Count;
        if(count==0)throw new InvalidOperationException("开宗人选为空");
        // Within one ballot strength and pledges are fixed. Keep the exact
        // addition order and the first nominee on an equal individual vote.
        Span<(double Might,double Influence,double Pledge,int Votes)> ballot=count<=16?
            stackalloc (double,double,double,int)[count]:new (double,double,double,int)[count];
        for(int i=0;i<count;i++){
            int id=f.Founders[i],fee=0;
            foreach(var a in f.Promises)if(a.Person==id)fee=checked(fee+a.Fee);
            double might=Might(Get(id)!);
            ballot[i]=(might,Math.Log10(1+might)*3,fee*.03,0);
        }
        foreach(int id in f.Founders){
            var v=Get(id)!;
            int choice=0;
            double highest=double.NegativeInfinity;
            for(int i=0;i<count;i++){
                int nominee=f.Founders[i];
                double value=id==nominee?Ambition(v):v.Affinity(nominee)*.55+(v.Links.GetValueOrDefault(nominee)?.Trust??0)*.45;
                double score=value+ballot[i].Influence+ballot[i].Pledge;
                if(score>highest){highest=score;choice=i;}
            }
            ballot[choice].Votes++;
        }
        int winner=0;
        for(int i=1;i<count;i++){
            ref var a=ref ballot[i];ref var b=ref ballot[winner];
            if(a.Votes>b.Votes||a.Votes==b.Votes&&(a.Might>b.Might||
                a.Might==b.Might&&f.Founders[i]<f.Founders[winner]))winner=i;
        }
        return f.Founders[winner];
    }
    public bool Negotiate(Fund f,int site,int seller,int price,bool cave){
        if(!Funds.Contains(f)||!ValidSite(site)||price<0||price>1000000||f.Purchases.Any(d=>d.Site==site)||Area[site]!=Area[f.Site]||
            Distance(f.Site,site)>10||!SaleValid(new(site,seller,price,cave)))return false;
        f.Leader=Elect(f);f.Purchases.Add(new(site,seller,price,cave));return true;
    }
    // A voluntary transfer cannot strand the seller's own halls or sell a
    // paid approach to an active construction site. War can still cut roads.
    static bool SalePlot(Sect s,Region m,int k)=>s.Land.Contains(k)&&!m.OccupiedPlots.Contains(k)&&
        !s.Trail.Contains(k)&&s.WorkSteps?.Contains(k)!=true;
    bool SaleValid(Purchase deal)=>!deal.Cave&&
        Sects.TryGetValue(deal.Seller,out var s)&&Area[s.Site]==Area[deal.Site]&&s.Has(Hall.Store)&&
        SalePlot(s,Maps[Area[deal.Site]],Cell(deal.Site));
    public bool CompleteFund(Fund f){
        if(!Funds.Contains(f)||f.Assembly!=null||f.Short!=0||f.LandShort!=0||f.Purchases.Any(d=>!SaleValid(d))||
            f.Founders.Any(id=>Get(id) is not {Rank:>=1} p||MemberOf(p)!=null))return false;
        f.Leader=Elect(f);
        if(f.Autonomous&&!FoundingRoom(Area[f.Site],Cell(f.Site),f))return false;
        return OpenCourt(Get(f.Leader)!,f);
    }
    bool OpenCourt(Actor p,Fund? f=null,Sect? parent=null,Actor[]? followers=null){
        int site=f?.Site??p.Site;
        if(!Free(p)||p.Plan!=null||p.Site!=site||p.End<=Tick||MemberOf(p)!=parent||
            f==null&&p.Available<1000||parent!=null&&AtSect(p,parent))return false;
        bool blocked=!CanBuild(p,site)||Sects.ContainsKey(site);
        if(blocked&&f==null)return false;
        var s=new Sect{WildCourt=true,Site=site,Leader=p.Id,Founder=f?.Founders[0]??p.Id,
            OriginId=parent?.Id??0,Name=p.Name[..1]+(parent!=null?"氏别宗":p.Goal==3?"氏传道宗":"氏仙宗"),Founded=Tick,Started=Tick,Appearance=FoundingLook(Seed,p.Id,site)};
        var m=Maps[Area[site]];
        LayClaim(s,10,-1);
        foreach(var other in Sects.Values)if(other.Permits.Contains(p.Id)&&Area[other.Site]==Area[site]){
            int[] granted=s.Claims.Where(other.Land.Contains).ToArray();
            s.Claims.ExceptWith(granted);s.Land.UnionWith(granted);
        }
        foreach(var d in f?.Purchases??[]){s.Land.Add(Cell(d.Site));s.Claims.Remove(Cell(d.Site));}
        bool Obstructed(){
            if(f!=null)ResurveyCourt(f,p,s);
            return false;
        }
        if(blocked||!s.Land.Contains(Cell(site)))return Obstructed();
        s.Buildings.Add(new(Hall.Main,1,0,0));
        foreach(var kind in new[]{Hall.Store,Hall.Dorm}){
            if(s.Survey(m,kind) is not {} building)return Obstructed();
            s.Buildings.Add(building);
        }
        if(s.Buildings.Any(b=>!PlotFree(s,b)))return Obstructed();
        // Only a surveyed, paid branch may release its members from the old roster.
        if(f==null)p.Stones-=FoundingCost;
        else{
            CloseFund(f,true);
            foreach(var d in f.Purchases){
                var other=Sects[d.Seller];other.Stones+=d.Price;other.Land.Remove(Cell(d.Site));PostVault(other,d.Price,"开宗售地",p.Id);
            }
        }
        if(parent!=null)Depart(parent,p);
        s.Id=NextSectId++;
        AssignSectFlag(s);
        Sects.Add(site,s);courtsById.Add(s.Id,s);courtLand.Courts=-1;Register(s,p,null,founding:true);
        if(parent!=null)foreach(var follower in followers!){
            Depart(parent,follower);
            Register(s,follower,s.Vacancy(Hall.Dorm));
            FactOf(follower,Deed.Membership,"随"+p.Name+"离开"+parent.Name+"，入"+s.Name+"门下",p.Id,personal:true);
        }
        foreach(int id in f?.Founders??[])if(id!=p.Id){
            var elder=Get(id)!;s.Elders.Add(id);Register(s,elder,s.Vacancy(Hall.Dorm),founding:true);
            LifeEvent(elder,Deed.Membership,"合创"+s.Name+"，任创始长老，暂居弟子房",
                "既然一起把山门立了起来，自己也该担起门中的事务。",p.Id);
        }
        foreach(var commitment in f?.Promises??[]){
            if(!commitment.Partner||Get(commitment.Person) is not {} partner)continue;
            Register(s,partner,s.Vacancy(Hall.Dorm),founding:true);
            LifeEvent(partner,Deed.Membership,$"认缴的{commitment.Fee}枚灵石交割，与同道共创{s.Name}，获开山弟子席及住处",
                "山门终于立下，有了自己的落脚处。",p.Id);
        }
        foreach(var b in s.Buildings)m.OccupiedPlots.Add(b.Cell(m,site));
        bool solo=f==null||f.Gifts.Count==0&&f.Founders.Count==1&&f.Promises.All(a=>a.Person==p.Id);
        string opening=parent!=null?$"率{followers!.Length}人自{parent.Name}分宗，出资千枚灵石开创{s.Name}":
            (solo?"出资":"与同道筹得")+"一千灵石，开创"+s.Name+"，大殿、库房与弟子房落成";
        FactOf(p,Deed.FoundSect,opening,major:true,personal:true);
        EncourageGoal(p,Aspiration.FoundCourt,"亲自筹资开立一宗",18);
        if(parent!=null)Shape(p,Experience.Conviction,"桀骜","率众脱离"+parent.Name+"，另立"+s.Name,2,parent.Leader);
        else if(f!=null)Shape(p,Experience.Conviction,"进取",(solo?"独自出资开创":"与同道筹资开创")+s.Name,2);
        TurningPoint(p,VoiceTopic.Found,s.Name);
        CourtEvent(s,p.Name+opening,p.Id,parent,parent==null?"开宗":"分宗");
        StructureChanged(Area[site],addedCourts:1);RebuildPaths(Area[site]);ProtectFeet(Area[site]);MeetOwners(s,p);PruneFairs();
        CheckMeetCalendar(Area[site]);return true;
    }
    // A paid-up group may revisit an unsigned location after a full year of
    // obstruction. Preview the original three-building plan at a new centre.
    // No new address, payment, land grant or movement until the checks pass.
    void ResurveyCourt(Fund f,Actor p,Sect original){
        if(f.Purchases.Count!=0||f.RecheckPlot<0||Tick<f.RecheckPlot)return;
        bool first=f.RecheckPlot==0;f.RecheckPlot=Tick+Year;
        if(first)return;
        int map=Area[f.Site],origin=Cell(f.Site);var m=Maps[map];
        var houses=Houses(map);
        int start=m.CellAt(p.X,p.Y);
        if(houses!=null)start=houses.Approach(m,start,p.X,p.Y,true);
        if(start<0)return;
        static Building Standard(Hall kind){
            var (x,y)=Sect.Plot(kind,1);return new(kind,1,x,y);
        }
        Building[] layout=[Standard(Hall.Main),Standard(Hall.Store),Standard(Hall.Dorm)];
        bool Clear(int cell,int appearance){
            var (u,v)=m.Point(cell);
            foreach(var b in layout){
                int col=cell%m.Width+b.X,row=cell/m.Width+b.Y;
                if((uint)col>=m.Width||(uint)row>=m.Height)return false;
                int k=col+row*m.Width;
                if(!m.OpenGround(k)||m.OccupiedPlots.Contains(k)||!m.Connected(cell,k)||
                   HasCourtLand(map,k)||
                   m.Addresses.TryGetValue(k,out int site)&&HasBuilder(site)||
                   !PlotFree(map,new HouseBase(appearance,b,u,v)))return false;
            }
            return true;
        }
        // Sixteen bounded choices, all within the original ten-cell survey.
        for(int radius=7;radius>=4;radius-=3)
        for(int dx=-radius;dx<=radius;dx+=radius)
        for(int dy=-radius;dy<=radius;dy+=radius){
            int col=origin%m.Width+dx,row=origin/m.Width+dy;
            if(dx==0&&dy==0||(uint)col>=m.Width||(uint)row>=m.Height)continue;
            int k=col+row*m.Width;
            if(f.Autonomous&&(!FoundingRoom(map,k,f)||!FreeCourtSquare(map,k)))continue;
            if(k==start||!original.Land.Contains(k)||!m.Connected(origin,k))continue;
            int id=m.Addresses.GetValueOrDefault(k,Sites.Count);
            var (x,y)=m.Point(k);
            if(Funds.Any(g=>g.Site==id)||houses!=null&&houses.Approach(m,k,x,y,false)!=k||
               !Clear(k,FoundingLook(Seed,p.Id,id))||landSearch.Find(m,start,k,0,256,houses)==null)continue;
            f.Site=Locate(map,k);f.RecheckPlot=-1;
            FactOf(p,Deed.FoundSect,"原址地基久被占用，在附近另择山门，筹款仍留待开宗",tag:FactTag.Routine);
            return;
        }
    }
    public void LayClaim(Sect s,int radius,int quadrant){
        if(s.Declining&&Exists(s))return;
        ClaimSquare(s,radius);
    }
    bool CanFinance(Sect s,int cost,out int shortfall){
        shortfall=(int)Math.Max(0,cost-s.Stones);
        if(Get(s.Leader) is not {} p||shortfall>p.Available)return false;
        if(shortfall>0){
            var n=p.Temper;
            double basis=65+Calling(p)/2;
            if(!Chance(PersonalChance(basis,50+.15*(p.Values[5]-50),.55*n.Giving+.25*n.Loyalty+.20*n.Drive)))return false;
        }
        return true;
    }
    bool Pay(Sect s,int cost,string reason="修桥开路"){
        if(!CanFinance(s,cost,out int shortfall))return false;
        var p=Get(s.Leader)!;
        s.Stones-=cost-shortfall;p.Stones-=shortfall;
        PostVault(s,shortfall-cost,reason);
        if(shortfall>0)RefreshOffers(p);return true;
    }
    void CompleteHouse(Sect s,Building b){
        var kind=b.Kind;
        s.Buildings.Add(b);s.Progress=0;s.Started=Tick;
        if(kind is Hall.Store or Hall.Library)DeliverSpoils(s);
        if(kind==Hall.Elder)foreach(int id in s.Elders){
            var p=Get(id)!;if(Residence(p)?.Kind==Hall.Elder)continue;
            Residence(p)?.Residents.Remove(id);b.Residents.Add(id);members[id]=(s,b);p.CaveHome=false;SyncHome(p);break;
        }
        if(kind==Hall.Main){
            ruinedHalls.Remove(s.Id);s.DeclinedAt=-1;
            SyncHome(Get(s.Leader)!);
            CourtEvent(s,s.Name+"重建大殿，复宗开门",s.Leader,category:"复宗");
            if(Get(s.Leader) is {} chief)
                LifeEvent(chief,Deed.FoundSect,$"任{s.Name}宗主期间重建大殿，复宗开门","山门终能再开，接下来要让门中诸事重新走上正轨。");
        }
        Rehouse(s);
        StructureChanged(Area[s.Site]);RebuildPaths(Area[s.Site]);
    }
    double Excess(Sect s)=>I("disciples")==0?0:Math.Max(0,s.Disciples/(double)I("disciples")-1);
    bool Recruit(Sect s,Actor p)=>p.LeftSectUntil<=Tick&&!s.Declining&&Chance(100/(1+Excess(s)*3));
    void Depart(Sect s,Actor p){
        if(p.Id==s.Leader)return;
        members.Remove(p.Id,out var e);e.room?.Residents.Remove(p.Id);ForgetOffice(s,p,false);
        p.LeftSectUntil=Tick+5*Year;p.CaveHome=p.Cave>=0;SyncHome(p);
        FactOf(p,Deed.Membership,"离开"+s.Name,tag:FactTag.Milestone);
    }
    // Use a sparse list of the people Friendly can match, including the
    // reverse teacher relation, then visit them in the original population
    // order. The council does not add or remove people or change teachers.
    readonly Dictionary<int,int> councilOrder=[];
    readonly List<int> councilInvitees=[];
    readonly Dictionary<int,int> councilPupilHead=[];
    int[] councilNextPupil=[];
    List<int> Invitees(Fund fund,Actor leader){
        var indices=councilInvitees;indices.Clear();
        if(fund.Short==0&&fund.LandShort==0)return indices;
        void Include(int id){
            if(id!=0&&councilOrder.TryGetValue(id,out int index))indices.Add(index);
        }
        foreach(int id in fund.Founders)Include(id);
        Include(leader.Teacher);Include(leader.Friend);
        for(int next=councilPupilHead.GetValueOrDefault(leader.Id);next>0;next=councilNextPupil[next-1])
            indices.Add(next-1);
        if(leader.Family is {} kin){
            Include(kin.Father);Include(kin.Mother);Include(kin.Mate);
            foreach(int id in kin.Children)Include(id);
        }
        foreach(int id in leader.Links.Keys)Include(id);
        indices.Sort();
        return indices;
    }
    void Council(){
        if(Tick%Year!=0)return;
        councilOrder.Clear();councilPupilHead.Clear();
        if(Funds.Count!=0){
            if(councilNextPupil.Length<People.Count)councilNextPupil=new int[Math.Max(2*councilNextPupil.Length,People.Count)];
            for(int i=0;i<People.Count;i++){
                var person=People[i];councilOrder[person.Id]=i;
                if(person.Teacher==0)continue;
                councilNextPupil[i]=councilPupilHead.GetValueOrDefault(person.Teacher);
                councilPupilHead[person.Teacher]=i+1;
            }
        }
        foreach(var f in Funds.ToArray()){
            foreach(int id in f.Founders.Concat(f.Promises.Select(d=>d.Person)).Distinct().ToArray()){
                var a=Get(id)!;
                if(IsPossessed(a)||id==f.Organizer&&f.Assembly!=null&&MemberOf(a)==null)continue;
                double hardship=(a.Left(Tick)<5?22:0)+(a.Available==0?3:0)+(a.Goal==1?3:0);
                if(f.Founders.Contains(id)&&MemberOf(a)!=null||Chance(PersonalChance(hardship,50,100-a.Temper.Score(Work.Keep))))Withdraw(f,a);
            }
            if(!Funds.Contains(f))continue;
            f.Leader=Elect(f);var p=Get(f.Leader)!;
            if(f.Autonomous&&!FoundingRoom(Area[f.Site],Cell(f.Site),f)){
                // A new neighbour or a changed setting may invalidate the
                // destination while the founders are still on the road.
                if(f.Purchases.Count!=0){CloseFund(f,false);continue;}
                if(!Free(p)||p.Plan!=null||IsPossessed(p))continue;
                int next=ChooseCourtSite(p,f);
                if(next<0){CloseFund(f,false);continue;}
                f.Site=next;f.RecheckPlot=0;
                FactOf(p,Deed.FoundSect,"原址距别宗过近，改择"+Place(next)+"，筹款不变",tag:FactTag.Routine);
            }
            if(f.Organizer!=0&&!f.Held&&!f.PublicCall&&f.Short>0)continue;
            int previous=-1;
            foreach(int index in Invitees(f,p)){
                if(index==previous)continue;
                previous=index;
                var q=People[index];
                if(IsPossessed(q)||!f.Founders.Contains(q.Id)&&(!Friendly(p,q)||!CanMessage(p,q.Site)))continue;
                if(f.Short==0&&f.LandShort==0)break;
                if(f.Organizer==q.Id&&f.Assembly!=null||PublicPartnerOf(f,q))continue;
                bool founder=f.Founders.Contains(q.Id);
                if(!founder&&!WillTell(q,p)||f.Short==0&&!Chance(60+Ambition(q)/3))continue;
                int n=Math.Min(q.Available,founder?FoundingCost:q.Available/3);
                if(n<=0)continue;
                int fee=Math.Min(n,f.Short);
                bool join=!founder&&q.Rank>0&&MemberOf(q)==null&&f.Founders.Count<5&&
                    !HasFoundingCommitment(q)&&Chance(Ambition(q));
                PledgeTo(f,q,fee,Math.Min(n-fee,f.LandShort),join);
            }
            f.Leader=Elect(f);p=Get(f.Leader)!;
            if(f.Purchases.Any(d=>!SaleValid(d))){CloseFund(f,false);continue;}
            if(f.Short!=0)continue;
            EndAssembly(f,false);
            if(IsPossessed(p))continue;
            if(!BeforeOpening(f,p))continue;
            if(f.LandShort==0){
                if(p.Site==f.Site)CompleteFund(f);
                else if(!p.ReconsiderRoad&&p.Cargo.Count==0)Go(p,f.Site,"筹足开宗灵石，赴约开山");
            }
        }
        foreach(var s in Sects.Values.ToArray()){
            if(Get(s.Leader) is not {} p)continue;
            ReviewLoyalty(s);ReviewCourt(s,p);
            ReviewDirect(s,p);
            foreach(int id in s.Roster.ToArray())if(Get(id) is {} a&&!IsPossessed(a)&&id!=p.Id&&!s.Elders.Contains(id)){
                if(Chance(ExitWill(a,(s.Declining?12:0)+Math.Min(75,Excess(s)*9)+Disaffection(a)))&&Free(a)&&!InCampaign(a)&&a.Plan==null)Depart(s,a);
                else if(a.Cave>=0&&Chance(PersonalChance(9,50,a.CaveHome?100-a.Temper.Independence:a.Temper.Independence)))MoveResidence(a,!a.CaveHome);
            }
            if(IsPossessed(p))continue;
            if(s.Broken||s.Declining)RepairAccess(s,p);
            if(!Exists(s)||s.Declining)continue;
            Rehouse(s);
        }
    }
    // Each permanent court id has a fixed annual turn. Avoid synchronising
    // all border disputes, war proposals and mine reports on New Year's Day.
    void ReviewHoldings(){
        if(Tick<Year)return;
        int turn=(int)(Tick%Year);
        foreach(var s in Sects.Values){
            if((s.Id-1L)*137%Year!=turn||s.Declining||Get(s.Leader) is not {} p||IsPossessed(p))continue;
            var m=Maps[Area[s.Site]];int c=Cell(s.Site);
            int limit=CourtReach(s);
            // Let distant *demands* lapse. No holding, shared title, mine,
            // building or paid bridge changes hands as a result.
            if(s.Land.Count>(2*limit+1)*(2*limit+1))s.Claims.ClipSquare(m,c,limit,true);
            if(limit>s.SquareRadius&&WarOf(s)==null&&s.SiteWork==null&&s.BuildWait==NoConstructionPlot&&
                RequiredConstruction(s) is {} housing&&(housing is Hall.Dorm or Hall.Elder)&&s.Survey(m,housing)==null){
                LayClaim(s,s.SquareRadius+1,-1);
                foreach(var neighbor in Sects.Values)
                    if(neighbor!=s&&Area[neighbor.Site]==Area[s.Site]&&m.DistanceSquared(c,Cell(neighbor.Site))<=(limit+10)*(limit+10))
                        s.Claims.ClipSquare(m,Cell(neighbor.Site),10,false);
            }
            ResolveBorders(s,p);MeetOwners(s,p);
            GovernMines(s,p);
        }
    }
    void RestoreCourt(Sect s,int site){
        var m=Maps[Area[site]];
        if(s.Land.Max>=m.Cells.Length||s.Claims.Max>=m.Cells.Length)throw new InvalidDataException("宗地坐标越界");
        s.Claims.ExceptWith(s.Land);
        if(s.Site!=site||!s.WildCourt||!ValidSectStock(s)||!BooksInOrder(s)||!ValidRights(s)||s.Elders.Count>4||!s.Elders.IsSubsetOf(s.Roster)||
            (s.Leader!=0&&!s.Roster.Contains(s.Leader))||s.Elders.Contains(s.Leader)||(uint)s.Appearance>=Sect.Looks)
            throw new InvalidDataException("山门职务或库存异常");
        var rooms=new Dictionary<int,Building>();
        foreach(var b in s.Buildings){
            if(!s.InYard(m,b.Cell(m,site))||!m.OccupiedPlots.Add(b.Cell(m,site))||b.Residents.Count>b.Beds)throw new InvalidDataException("建筑地基异常");
            foreach(int id in b.Residents)if(!s.Roster.Contains(id)||!rooms.TryAdd(id,b))throw new InvalidDataException("床位异常");
        }
        foreach(int id in s.Roster)if(Get(id) is not {Child:false}||!members.TryAdd(id,(s,rooms.GetValueOrDefault(id))))throw new InvalidDataException("门人异常");
        RestoreSite(s,m);
    }
}
