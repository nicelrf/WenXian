using System.Text.Json.Serialization;
namespace WenXian.Sim;

public sealed record CaveSuccession(int Site,int Heir);
public sealed class Cave {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Inlaid;
    [JsonIgnore] public double Efficiency=>(6+Level)/10d+(Inlaid?.10:0);
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int AwaitingEstate;
    public int Site,Owner,Heir,Level=1,Donated=-1,Decay;
    internal int BlockingActor,BlockingEdge;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Ask;
    [JsonIgnore] public bool Empty=>Owner==0&&Donated<0;
}
// The room belongs to the world, independent of selection or camera. Site is
// the cave or the court, Room identifies a particular building in that court.
public readonly record struct Interior(int Site,Building? Room,int Seat=0);
public sealed partial class Actor {
    public int Cave=-1;
    public bool CaveHome;
    [field:JsonInclude,JsonPropertyName("buildingUntil")]
    [JsonIgnore,JsonPropertyName(nameof(BuildingUntil))] public long BuildingUntil {
        get;
        set{
            if(Activity is {} w&&(value>0)!=(field>0)){
                if(value>0)w.Builders.Add(this);else w.Builders.Remove(this);
            }
            field=value;ChangedActivity();
        }
    }
    public long LeftSectUntil;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public byte CaveDelays;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long CaveRetryAfter;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public long FoundingYear;
}
public sealed partial class Region {
    [JsonIgnore] internal HashSet<int> OccupiedPlots=[];
}
public sealed partial class World {
    // Vacancies, neighbours and construction repeatedly walk the same
    // addresses. Additions are rare. Keep the same ascending site order
    // for all three passes and the saved world.
    public SortedList<int,Cave> Caves=[];
    public bool AtBench(Actor p)=>p.Shop.LastWork>0&&Tick>=p.Shop.LastWork&&Tick-p.Shop.LastWork<Month&&
        p.Since<=p.Shop.LastWork&&p.Act is Work.Rest or Work.Meditate&&p.Shop.Job!=Vocation.None;
    // Access follows the current owner. It never creates a second property title.
    internal bool CaveAccess(Actor p,Cave c)=>c.Owner>0?c.Owner==p.Id||ImmediateKin(p,c.Owner):
        c.Empty?p.Rank==0:MemberOf(p)?.Site==c.Donated;
    int CaveSeat(Actor p,Cave c){
        if(c.Owner==p.Id||Get(c.Owner)?.Family is not {} k)return 0;
        if(k.Mate==p.Id)return 1;
        if(k.Father==p.Id)return 2;
        if(k.Mother==p.Id)return 3;
        return 4+Math.Max(0,k.Children.IndexOf(p.Id));
    }
    // A conservative, read-only rejection for unescorted adults. A cave
    // belongs to a site, not just its owner (kin and guests can share it).
    // A lesson can also take place in the other participant's residence.
    // Guardians, unloading and construction are handled by the callers.
    bool MayUseCourt(int id,Work action)=>
        members.Count!=0&&(action is Work.Teach or Work.Learn||members.ContainsKey(id));
    internal bool MayUseLodging(int site,int id,Work action)=>
        Caves.Count!=0&&Caves.ContainsKey(site)||MayUseCourt(id,action);
    Interior? LodgingAt(Actor p){
        if(Caves.TryGetValue(p.Site,out var c)&&CaveAccess(p,c))return new(p.Site,null,CaveSeat(p,c));
        if(p.Site!=p.Home||Residence(p) is not {} room)return null;
        var s=MemberOf(p)!;
        // The wilderness assigns one address per room. In a town all
        // buildings share an address, so check which door was reached.
        if(!Wild){
            var m=Maps[Area[p.Site]];
            if(m.CellAt(p.X,p.Y)!=room.Cell(m,s.Site))return null;
        }
        return new(s.Site,room,Math.Max(0,room.Residents.IndexOf(p.Id)));
    }
    bool OutdoorPost(Actor p){
        if(p.HostingAssembly!=0)return true;
        if(InCampaign(p))return true;
        if(!Wild)return false;
        foreach(var fair in Fairs)
            if(fair.Open&&fair.Site==p.Site&&fair.Stalls.Contains(p.Id)&&HasFairGoods(p))return true;
        // A guard's standing order also uses Rest. Check only adjacent peaks.
        if(p.Act==Work.Rest&&Mines.Count>0){
            int map=Area[p.Site],cell=Cell(p.Site);var m=Maps[map];
            for(int i=0;i<8;i++){
                int k=m.Adjacent(cell,i);
                if(k>=0&&m.Cells[k]==3&&MineAt(map,k) is {} mine&&mine.Mouth==p.Site&&mine.Guards.Contains(p.Id))return true;
            }
        }
        return false;
    }
    public Interior? IndoorAt(Actor p)=>IndoorAt(p,eligible:false);
    Interior? IndoorAt(Actor p,bool eligible){
        if(p.Unloading is {} store)return store;
        if(!eligible&&p.Guardian==0&&!MayUseLodging(p.Site,p.Id,p.Act))return null;
        if(p.Furnace!=null&&!p.Moving&&p.Encounter==null&&LodgingAt(p) is {} hearth)return hearth;
        if(p.Moving||p.Encounter!=null||p.BusyField||p.Cargo.Count>0||p.Pastime is Pastime.Play or Pastime.Chat||DirectFoot(p))return null;
        if(p.Guardian!=0){
            if(Get(p.Guardian) is not {Guardian:0} guardian||guardian.Site!=p.Site)return null;
            if(LodgingAt(p) is {Room:null} familyRoom)return familyRoom;
            return IndoorAt(guardian);
        }
        Interior? place;
        if(p.Act is Work.Teach or Work.Learn&&Get(p.Focus) is {} other&&other.Focus==p.Id&&other.Site==p.Site){
            // A private lesson takes place at the host's home, if either
            // participant lives here. An outdoor meeting stays outdoors.
            place=p.Act==Work.Teach?LodgingAt(p)??LodgingAt(other):LodgingAt(other)??LodgingAt(p);
        }else{
            if(p.Act is not (Work.Rest or Work.Meditate or Work.Retreat or Work.Calm or Work.Heal or Work.Talk)&&!p.Corresponding)return null;
            if(AtBench(p)&&MemberOf(p) is {} s&&s.Orders.TryGetValue(p.Id,out var order)&&
                order.LastPublicShift==p.Shop.LastWork&&AtSect(p,s)&&s.Buildings.Find(b=>b.Kind==Hall.Forge) is {} forge)
                place=new(s.Site,forge);
            else place=LodgingAt(p);
        }
        return place!=null&&!OutdoorPost(p)?place:null;
    }
    public HouseBase InteriorBase(Interior place){
        var site=Sites[place.Site];
        return place.Room is {} room?new HouseBase(Sects[place.Site].Appearance,room,site.X,site.Y)
            :CaveBase(Caves[place.Site].Level,site.X,site.Y);
    }
    public (double X,double Y) IndoorPoint(Interior place){
        var wall=InteriorBase(place);
        // Keep the central aisle in front of the door clear. In a shared
        // dorm the twenty residents occupy four rows of five places each.
        if(place.Room==null&&place.Seat>0){
            int seat=place.Seat-1;
            return wall.Inside((seat%4-1.5)*.37,(seat/4) switch {0=>.05,1=>.49,_=>-.72+.86*((seat*.61803398875)%1)});
        }
        return place.Room?.Kind==Hall.Dorm?wall.Inside((place.Seat%5-2)*.25,place.Seat/5*.25-.56)
            :wall.Inside(.23,-.44);
    }
    public double Efficiency(Actor p){
        if(InResidence(p))return 1;
        if(!p.Moving&&Caves.TryGetValue(p.Site,out var c)&&CaveAccess(p,c))
            return c.Efficiency;
        return C("wild")/100;
    }
    public bool AtSect(Actor p,Sect s)=>p.Site==s.Site||Wild&&Area[p.Site]==Area[s.Site]&&s.Land.Contains(Cell(p.Site));
    // A builder can change site, finish or cancel during this very tick.
    // Read the live site. Before the roster is indexed use the full check.
    bool HasBuilder(int site,Actor? except=null){
        if(rowCount!=People.Count||rowSeq!=Seq){
            foreach(var p in People)if(p.BuildingUntil>0&&p.Site==site&&p!=except)return true;
        }else{
            foreach(var p in activity.Builders)if(p.Site==site&&p!=except)return true;
        }
        return false;
    }
    public bool CanBuild(Actor p,int site){
        if(IsGreatWild(Area[site]))return false;
        int c=Cell(site);var m=Maps[Area[site]];
        return m.Cells[c]!=0&&(m.Cells[c]!=3||LocalFlight(p))&&!m.OccupiedPlots.Contains(c)&&
            !HasBuilder(site,p)&&
            (!HasCourtLand(Area[site],c)||
             Sects.Values.All(s=>Area[s.Site]!=Area[site]||!s.Land.Contains(c)||s.Permits.Contains(p.Id)||MemberOf(p)==s));
    }
    public bool BuildCave(Actor p){
        if(!Wild||p.Rank<1||p.Cave>=0||p.Available<100||!Free(p)||p.Plan!=null||!CanBuild(p,p.Site)||Maps[Area[p.Site]].Steps.Contains(Cell(p.Site)))return false;
        if(PassageCell(Area[p.Site],Cell(p.Site))||OnPassage(p))return false;
        p.CaveDelays=0;p.CaveRetryAfter=0;
        p.Stones-=100;p.BuildingUntil=Tick+I("caveBuildMonths")*Month;
        Set(p,Work.Rest,p.BuildingUntil-Tick,"花费百枚灵石，开辟一级洞府");return true;
    }
    public bool Upgrade(Actor p){
        if(p.Cave<0||p.Site!=p.Cave||!Free(p)||p.Plan!=null)return false;
        var c=Caves[p.Cave];int bill=(c.Level+1)*100;
        var at=Sites[c.Site];
        if(c.Level>=4||p.Available<bill||!PlotFree(Area[c.Site],CaveBase(c.Level+1,at.X,at.Y)))return false;
        p.Stones-=bill;c.Level++;CaveLevelChanged(Area[c.Site]);ProtectFeet(Area[c.Site]);
        bool inlay=!c.Inlaid&&SpendMountainGood(p.Bag,Medicine.VeinEssence,"洞府聚灵");
        if(inlay){c.Inlaid=true;RefreshOffers(p);}
        FactOf(p,Deed.Move,$"耗资{bill}灵石，将洞府扩为{c.Level}级"+(inlay?"，嵌入地脉灵髓，修炼效率提高十个百分点":""));return true;
    }
    void SyncHome(Actor p){
        var s=MemberOf(p);p.Settled=p.Cave>=0||s!=null;
        p.Home=s==null?p.Cave>=0?p.Cave:WildHome(p):p.CaveHome&&p.Cave>=0?p.Cave:
            Residence(p) is {} b?Locate(Area[s.Site],b.Cell(Maps[Area[s.Site]],s.Site)):s.Site;
        if(p.Act==Work.Return&&p.Target>=0&&p.Home!=p.Target&&p.CrossingId==0){
            p.Act=Work.Wander;p.Focus=p.Target;
        }
        if(p.Site==p.Home||!p.Settled)p.Journey=0;
    }
    void Own(Actor p,Cave c,string why,int other=0,string thought=""){
        c.Owner=p.Id;c.AwaitingEstate=c.Heir=c.Decay=0;p.Cave=c.Site;
        if(MemberOf(p)==null)p.CaveHome=true;
        SyncHome(p);FactOf(p,Deed.Move,why+" · "+Place(c.Site),other,major:true,tag:FactTag.Cave);
        if(thought!="")React(p,thought,ThoughtKind.TurningPoint);
    }
    void ClearCaveOwner(Actor p,Cave c){
        WithdrawCaveListing(c);
        p.Cave=-1;p.CaveHome=false;
        c.Owner=c.Heir=c.Decay=0;
        vacantAt=-1;
        SyncHome(p);
    }
    public bool Relinquish(Actor p,Actor? buyer=null,int price=0,Sect? donation=null){
        if(p.Cave<0||price!=0||buyer!=null&&(buyer.Cave>=0||Get(buyer.Id)!=buyer)||
            donation!=null&&(MemberOf(p)!=donation||buyer!=null))return false;
        var c=Caves[p.Cave];ClearCaveOwner(p,c);c.Donated=donation?.Site??-1;
        if(buyer!=null)Own(buyer,c,"受"+p.Name+"相赠得洞府",p.Id,
            $"{p.Name}肯把洞府赠我，往后总有一处可以落脚。");
        string land=Place(c.Site);
        LifeEvent(p,Deed.Move,donation!=null?"将"+land+"的洞府捐入"+donation.Name:
            buyer!=null?$"将{land}的洞府赠予{buyer.Name}":$"放弃{land}的洞府",
            buyer!=null?$"洞府交给{buyer.Name}了，往后去那里便是作客。":$"往后不再住{land}那处洞府，该重新安顿了。",buyer?.Id??0);
        return true;
    }
    public bool TakeCave(Actor p){
        if(!Free(p)||p.Rank<1||p.Cave>=0||!Caves.TryGetValue(p.Site,out var c)||!c.Empty)return false;
        Own(p,c,"接管无主洞府",thought:"这处洞府如今有了归属，总算可以在此落脚。");return true;
    }
    CaveSuccession? CaveHeir(Actor p){
        if(p.Cave<0)return null;
        var c=Caves[p.Cave];var k=p.Family;
        int[] heirs=[c.Heir,k?.Mate??0,..k?.Children??[],k?.Father??0,k?.Mother??0,
            ..People.Where(q=>q!=p&&Related(p.Id,q.Id)).Select(q=>q.Id)];
        foreach(int id in heirs.Distinct()){
            if(Get(id) is not {} q||q==p||q.End<=Tick)continue;
            return new(c.Site,id);
        }
        return null;
    }
    void VacateCave(Actor p,Dead lost){
        if(p.Cave<0)return;
        var c=Caves[p.Cave];
        WithdrawCaveListing(c);
        c.Owner=c.Heir=0;p.Cave=-1;vacantAt=-1;
        c.AwaitingEstate=lost.Bequest==null?0:p.Id;
    }
    void ClaimBequest(Actor heir,Dead lost){
        if(lost.Bequest is not {} title||title.Heir!=heir.Id||
            !Caves.TryGetValue(title.Site,out var c)||!c.Empty||c.AwaitingEstate!=lost.Id)return;
        c.AwaitingEstate=0;
        if(heir.Cave>=0){
            double Value(Cave v)=>v.Level*4+Aura(v.Site)-Math.Min(6,Distance(heir.Site,v.Site)*.04);
            if(Value(Caves[heir.Cave])+(heir.Goal==4?5:1)>=Value(c)+heir.Affinity(lost.Id)*.04)return;
            Relinquish(heir);
        }
        Own(heir,c,"承继"+lost.Name+"的洞府",lost.Id,$"往后住进{lost.Name}留下的洞府，难免想起故人。");
    }
    // A tick-local ordered shortlist. New vacancies invalidate it. A
    // potential visitor must still check the live owner after every action.
    long vacantAt=-1;
    readonly List<Cave> vacantCaves=[];
    List<Cave> Vacancies(){
        if(vacantAt!=Tick){
            vacantCaves.Clear();
            foreach(var c in Caves.Values)if(c.Empty)vacantCaves.Add(c);
            vacantAt=Tick;
        }
        return vacantCaves;
    }
    // Mortal guests include children. Track counts separately from the
    // adult social groups so leaving one guest behind preserves the decay.
    readonly Dictionary<int,int> guestCounts=[];
    void AddGuest(int site)=>guestCounts[site]=guestCounts.GetValueOrDefault(site)+1;
    void RemoveGuest(int site){
        if(guestCounts[site]==1)guestCounts.Remove(site);
        else guestCounts[site]--;
    }
    bool HasGuest(int site){
        foreach(var p in People)if(p.Site==site&&p.Rank==0&&!p.Moving&&!p.BusyField)return true;
        return false;
    }
    const byte MaxCaveDelays=2;
    void ReturnCaveFee(Actor p){
        p.BuildingUntil=0;p.CaveDelays=0;
        p.Stones=(int)Math.Min(int.MaxValue,(long)p.Stones+100);
    }
    readonly List<Actor> caveBuilders=[];
    List<Actor> PendingCaveBuilders(){
        if(rowCount!=People.Count||rowSeq!=Seq||People.Count<2048||activity.Builders.Count>rowCount/8)return People;
        // Completion can remove a builder from the set and block another
        // foundation, so snapshot the due builders in population order.
        caveBuilders.Clear();
        foreach(var p in activity.Builders)if(p.BuildingUntil<=Tick)caveBuilders.Add(p);
        caveBuilders.Sort(static (a,b)=>a.ActivitySlot.CompareTo(b.ActivitySlot));
        return caveBuilders;
    }
    void AgeCaves(bool buildingDue=true){
        if(buildingDue)foreach(var p in PendingCaveBuilders())if(p.BuildingUntil>0&&p.BuildingUntil<=Tick){
            if(p.Cave>=0||!CanBuild(p,p.Site)||PassageCell(Area[p.Site],Cell(p.Site))){ReturnCaveFee(p);continue;}
            var at=Sites[p.Site];
            if(!PlotFree(Area[p.Site],CaveBase(1,at.X,at.Y))){
                if(p.CaveDelays>=MaxCaveDelays){
                    ReturnCaveFee(p);
                    p.CaveRetryAfter=Tick+Year;
                    Set(p,Work.Rest,Month,"洞府地基久被占用，停工退还百枚灵石");
                    FactOf(p,Deed.Move,"洞府地基久被占用，停工收回百枚灵石，另择时地",personal:true);
                    continue;
                }
                p.CaveDelays++;
                p.BuildingUntil=Tick+Month;
                Set(p,Work.Rest,Month,"洞府前有人经过，暂缓落成");continue;
            }
            p.BuildingUntil=0;p.CaveDelays=0;
            int homeMap=Area[p.Site];
            var before=TreeKey(homeMap);
            var c=Caves[p.Site]=new(){Site=p.Site};
            Maps[Area[p.Site]].OccupiedPlots.Add(Cell(p.Site));
            Own(p,c,"开辟一级洞府，安居于此");Set(p,Work.Rest,Month,"洞府落成，安顿行囊");
            CaveOpened(homeMap,c,before);
            TurningPoint(p,VoiceTopic.Cave);
        }
        if(Caves.Count==0)return;
        // Removing a ruin can change the geometry for the next plot check.
        // Keep the original site order and test each foundation in turn.
        vacantAt=-1;
        bool indexed=Vacancies().Count>0&&People.Count>=2048;
        if(indexed){
            // The mine shift and construction just ended. Refresh their
            // edited rows before counting guests, including mortal children.
            SyncActivity();
        }
        foreach(var c in vacantCaves){
            c.Decay+=(indexed?guestCounts.ContainsKey(c.Site):HasGuest(c.Site))?1:2;
            if(c.Decay<40*Year)continue;
            var at=Sites[c.Site];
            if(c.Level>1&&!CheckPlot(Area[c.Site],CaveBase(c.Level-1,at.X,at.Y),decaying:c))continue;
            c.Decay=0;
            if(--c.Level==0){
                Caves.Remove(c.Site);Maps[Area[c.Site]].OccupiedPlots.Remove(Cell(c.Site));vacantAt=-1;
            }
            if(c.Level==0)StructureChanged(Area[c.Site],addedHomes:-1);
            else CaveLevelChanged(Area[c.Site]);
        }
    }
    bool AcceptsCave(Actor p)=>p.Cave>=0&&(p.Goal is 0 or 4||Caves[p.Cave].Level>=3);
    public bool MoveResidence(Actor p,bool cave){
        if(MemberOf(p) is not {} s||p.CaveHome==cave||cave&&p.Cave<0)return false;
        var room=cave||p.Id==s.Leader?null:s.Elders.Contains(p.Id)?s.Vacancy(Hall.Elder)??s.Vacancy(Hall.Dorm):s.Vacancy(Hall.Dorm);
        if(!cave&&room==null&&(p.Id!=s.Leader||!s.Has(Hall.Main)))return false;
        Residence(p)?.Residents.Remove(p.Id);members[p.Id]=(s,room);room?.Residents.Add(p.Id);
        p.CaveHome=cave;SyncHome(p);return true;
    }
    double JoinWill(Actor p,double offer){
        var n=p.Temper;
        return PersonalChance(offer,50+.3*(p.Values[7]-50),.55*(100-n.Independence)+.30*n.Social+.15*n.Trust);
    }
    bool VisitFamilyCave(Actor p){
        if(p.Family is not {} k||p.Settled||p.Cave>=0||p.Moving||p.Cargo.Count!=0||p.TaskMine>=0||
           Caves.TryGetValue(p.Site,out var here)&&CaveAccess(p,here))return false;
        int best=-1;
        double score=0;
        void Consider(int id){
            if(id==0||Get(id) is not {Cave:>=0} q||Area[q.Cave]!=Area[p.Site]||!Caves.TryGetValue(q.Cave,out var c)||
               !CaveAccess(p,c)||Shuns(p,id)||Shuns(q,p.Id)||Next(p,c.Site)<0)return;
            double value=Aura(c.Site)*c.Efficiency/(1+Distance(p.Site,c.Site)*.08);
            if(value>score){score=value;best=c.Site;}
        }
        Consider(k.Mate);Consider(k.Father);Consider(k.Mother);
        foreach(int child in k.Children)Consider(child);
        return best>=0&&IdentityRoll(Seed,p.Id,unchecked((int)(Tick/Month)+43501))%100<26+BehaviorNature(p).Family*.30&&
            Go(p,best,"前往"+Who(Caves[best].Owner)+"的洞府修行");
    }
    // A year begins at Tick / Year + 1. Both the annual review and an
    // idle traveller looking for a home draw from this same opportunity.
    // Explicit orders, completing a fund and succession do not use it.
    bool ConsiderFounding(Actor p,bool?[]? demand=null){
        long year=Tick/Year+1;
        if(p.FoundingYear>=year||p.Rank<1||IsPossessed(p)||!Free(p)||p.Plan!=null||
            p.End<=Tick||MemberOf(p)!=null||HasFoundingCommitment(p)||
            C("sectChance")<=0)return false;
        p.FoundingYear=year;
        if(!FoundingMotive(p))return false;
        int map=Area[p.Site];
        if(!(demand==null?NeedsCourt(map):demand[map]??=NeedsCourt(map)))return false;
        var n=p.Temper;
        double basis=C("sectChance")*(1+.5*(p.Rank-1))*(p.Aim==Aspiration.FoundCourt?2.5:p.Goal==3?2:1)*
            (1+HousingPressure(p)/100d+(p.Available>=FoundingCost?2:0));
        if(!Chance(PersonalChance(basis,50+.3*(p.Values[5]-50),(n.Drive+n.Authority)/2)))return false;
        int site=ChooseCourtSite(p);
        if(site<0)return false;
        if(!CanBuild(p,site))return false;
        var f=new Fund{Site=site,Leader=p.Id,Founders=[p.Id],Autonomous=true,Organizer=p.Id};
        Funds.Add(f);
        FactOf(p,Deed.FoundSect,"选定"+Place(site)+"为山门，筹办募捐大会",tag:FactTag.Routine);
        PublishFoundingCall(f,p);
        return true;
    }
    bool ReturnForPractice(Actor p){
        if(!p.Settled||p.Site==p.Home||!Willing(p,Work.Return)||p.Cargo.Count>0||
           AccompanyFamily(p)||InCampaign(p)||p.TaskMine>=0)return false;
        double shelter=Residence(p)!=null?1:p.Cave==p.Home?Caves[p.Cave].Efficiency:0;
        if(shelter<=0)return false;
        int bill=HousingBill(p);
        bool expand=bill>0&&p.Available>=bill;
        double gain=shelter*Absorption(Aura(p.Home))-Efficiency(p)*Absorption(Aura(p.Site));
        if(!expand&&gain<=0&&p.InjuryUntil<=Tick)return false;
        double intent=expand?80:Math.Clamp(25+60*gain+(p.InjuryUntil>Tick?30:0),5,90);
        if(!expand&&p.Worked==0&&p.Prospects.Count>0&&p.Available<TrainingBill(p))intent*=.4;
        return Chance(PersonalChance(intent,p,Work.Return))&&Go(p,p.Home,expand?"灵石已足，回府扩建":"回住处安心修炼，免受侵扰");
    }
    // Same-map walking distance is rounded up to a whole cell. For an
    // integral sight radius the squared comparison has the same boundary.
    bool SeesHome(Actor p,int site){
        int map=Area[p.Site];
        if(Area[site]!=map)return false;
        int radius=Sense(p);
        return Wild?Maps[map].DistanceSquared(Cell(site),Cell(p.Site))<=radius*radius:Distance(site,p.Site)<=radius;
    }
    bool ConsiderHousing(Actor p){
        if(VisitFamilyCave(p))return true;
        if(!p.Settled&&LodgingAt(p)==null&&Caves.Count>0&&Chance(42)){
            foreach(var c in Vacancies())if(c.Empty&&SeesHome(p,c.Site)&&
                Go(p,c.Site,p.Rank==0?"借无主洞府暂住":"前往查看无主洞府"))return true;
        }
        var n=p.Temper;
        int housing=HousingPressure(p);
        if(MemberOf(p)==null&&p.LeftSectUntil<=Tick&&Sects.Count>0&&
            !HasFoundingCommitment(p)&&Chance(JoinWill(p,C("settle")*((p.Goal==2?2.25:1)+housing/65d+
                (housing==100?StonePressure(p,StoneTarget(p))/100d:0))))){
            foreach(var s in Sects.Values){
                if(s.Leader==0||!SeesHome(p,s.Site)||s.Declining||
                   !AcceptsCave(p)&&s.Vacancy(Hall.Dorm)==null)continue;
                if(AtSect(p,s)){
                    if(Recruit(s,p)&&Admit(s,p)){
                        if(p.Cave<0&&HasNature(p,"独立"))Shape(p,Experience.Bond,"依附","散修无府，主动投身"+s.Name+"安居",2,s.Leader);
                        break;
                    }
                }
                else if(ErrandTrip(p,s.Site,FieldErrand.Home,"前往山门，谋求住处与宗门庇护"))return true;
            }
        }
        if(p.Cave>=0){
            if(DisposeSpareHome(p))return false;
            var c=Caves[p.Cave];
            if(c.Heir==0&&p.Friend>0&&p.Affinity(p.Friend)>=60&&p.Links[p.Friend].Trust>=35)c.Heir=p.Friend;
            double roots=50+.4*(n.Family-50)+.25*(n.Discipline-50);
            if(p.Site==p.Cave&&c.Level<4&&p.Available>=(c.Level+1)*100&&Chance(PersonalChance(p.Goal==1?20:65,50+.25*(p.Values[2]-50),roots))&&Upgrade(p)&&p.Goal==4)
                Shape(p,Experience.Interest,"安逸","为安居扩建洞府至"+c.Level+"级");
            if(p.CaveRetryAfter<=Tick&&c.Ask==0&&MemberOf(p)==null&&p.Site!=p.Cave&&p.Rank>=1&&p.Available>=100&&Aura(p.Site)>Aura(p.Cave)*3&&p.Goal!=4&&
                Chance(PersonalChance(2,50+.25*(p.Values[1]-50),.5*n.Curiosity+.5*(100-n.Family)))&&
                !PassageCell(Area[p.Site],Cell(p.Site))&&!OnPassage(p)&&CanBuild(p,p.Site)){
                Relinquish(p);return BuildCave(p);
            }
        }
        if(p.Rank>=1&&p.Cave<0&&MemberOf(p)==null&&!HasFoundingCommitment(p,foundersOnly:true)){
            if(TakeCave(p))return false;
            if(ConsiderFounding(p))return p.Moving||p.HostingAssembly!=0;
            double settle=C("settle")*(p.Goal switch{1=>.8,3=>1,4=>2.5,_=>1.5})*(1+housing/50d)*(.65+Math.Min(.9,Aura(p.Site)));
            if((p.Available>=100||p.Available>0&&HasCaveListings(Area[p.Site]))&&
                Chance(PersonalChance(settle,50+.3*(p.Values[2]-50),(2*n.Independence+n.Prudence)/3))){
                if(SeekCave(p))return false;
                int map=Area[p.Site],cell=Cell(p.Site);
                bool passage=PassageCell(map,cell)||OnPassage(p);
                bool blocked=passage||Maps[map].OccupiedPlots.Contains(cell)||Maps[map].Steps.Contains(cell);
                if(p.Available>=100&&(blocked||Aura(p.Site)<.8||p.CaveRetryAfter>Tick)){
                    int next=SurveyGround(p,false,true);
                    if(next>=0&&(blocked||p.CaveRetryAfter>Tick||Absorption(Aura(next))>Absorption(Aura(p.Site))+.1)&&
                       ErrandTrip(p,next,FieldErrand.Home,"另择清静灵地，准备开府"))return true;
                }
                if(!passage&&p.CaveRetryAfter<=Tick&&AskForPlot(p)&&BuildCave(p)){
                    if(HasNature(p,"依附"))Shape(p,Experience.Conviction,"独立","独自择地，出资自建洞府",2);
                    return true;
                }
            }
        }
        return ReturnForPractice(p);
    }
}
