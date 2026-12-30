using System.Text.Json.Serialization;
namespace WenXian.Sim;

public sealed class Cave {
    public int Site,Owner,Heir,Level=1,Donated=-1,Decay;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Ask;
    [JsonIgnore] public bool Empty=>Owner==0&&Donated<0;
}
// The room belongs to the world, independent of selection or camera. Site is
// the cave or the court, Room identifies a particular building in that court.
public readonly record struct Interior(int Site,Building? Room,int Seat=0);
public sealed partial class Actor {
    public int Cave=-1;
    public bool CaveHome;
    public long BuildingUntil,LeftSectUntil;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public byte CaveDelays;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long CaveRetryAfter;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public long FoundingYear;
}
public sealed partial class Region {
    [JsonIgnore] internal HashSet<int> OccupiedPlots=[];
}
public sealed partial class World {
    public SortedDictionary<int,Cave> Caves=[];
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
    public Interior? IndoorAt(Actor p){
        if(p.Unloading is {} store)return store;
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
            if(p.Act is not (Work.Rest or Work.Meditate or Work.Retreat or Work.Calm or Work.Heal)&&!p.Corresponding)return null;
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
            return (6+c.Level)/10d;
        return C("wild")/100;
    }
    public bool AtSect(Actor p,Sect s)=>p.Site==s.Site||Wild&&Area[p.Site]==Area[s.Site]&&s.Land.Contains(Cell(p.Site));
    public bool CanBuild(Actor p,int site){
        if(IsGreatWild(Area[site]))return false;
        int c=Cell(site);var m=Maps[Area[site]];
        return m.Cells[c]!=0&&(m.Cells[c]!=3||LocalFlight(p))&&!m.OccupiedPlots.Contains(c)&&
            !People.Any(q=>q.BuildingUntil>0&&q.Site==site&&q!=p)&&
            Sects.Values.All(s=>Area[s.Site]!=Area[site]||!s.Land.Contains(c)||s.Permits.Contains(p.Id)||MemberOf(p)==s);
    }
    public bool BuildCave(Actor p){
        if(!Wild||p.Rank<1||p.Cave>=0||p.Available<100||!Free(p)||p.Plan!=null||!CanBuild(p,p.Site)||Maps[Area[p.Site]].Steps.Contains(Cell(p.Site)))return false;
        p.CaveDelays=0;p.CaveRetryAfter=0;
        p.Stones-=100;p.BuildingUntil=Tick+I("caveBuildMonths")*Month;
        Set(p,Work.Rest,p.BuildingUntil-Tick,"花费百枚灵石，开辟一级洞府");return true;
    }
    public bool Upgrade(Actor p){
        if(p.Cave<0||p.Site!=p.Cave||!Free(p)||p.Plan!=null)return false;
        var c=Caves[p.Cave];int bill=(c.Level+1)*100;
        var at=Sites[c.Site];
        if(c.Level>=4||p.Available<bill||!PlotFree(Area[c.Site],CaveBase(c.Level+1,at.X,at.Y)))return false;
        p.Stones-=bill;c.Level++;ConstructionRevision++;ProtectFeet(Area[c.Site]);FactOf(p,Deed.Move,$"耗资{bill}灵石，将洞府扩为{c.Level}级");return true;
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
        c.Owner=p.Id;c.Heir=c.Decay=0;p.Cave=c.Site;
        if(MemberOf(p)==null)p.CaveHome=true;
        SyncHome(p);FactOf(p,Deed.Move,why+" · "+Place(c.Site),other,major:true,tag:FactTag.Cave);
        if(thought!="")React(p,thought,ThoughtKind.TurningPoint);
    }
    void ClearCaveOwner(Actor p,Cave c){
        WithdrawCaveListing(c);
        p.Cave=-1;p.CaveHome=false;
        c.Owner=c.Heir=c.Decay=0;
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
    void InheritCave(Actor p){
        if(p.Cave<0)return;
        var c=Caves[p.Cave];var k=p.Family;
        int[] heirs=[c.Heir,k?.Mate??0,..k?.Children??[],k?.Father??0,k?.Mother??0,
            ..People.Where(q=>q!=p&&Related(p.Id,q.Id)).Select(q=>q.Id)];
        WithdrawCaveListing(c);
        c.Owner=c.Heir=0;p.Cave=-1;
        foreach(int id in heirs.Distinct()){
            if(Get(id) is not {} q||q==p||q.End<=Tick)continue;
            if(q.Cave>=0){
                double Value(Cave v)=>v.Level*4+Aura(v.Site)-Math.Min(6,Distance(q.Site,v.Site)*.04);
                if(Value(Caves[q.Cave])+(q.Goal==4?5:1)>=Value(c)+q.Affinity(p.Id)*.04)continue;
                Relinquish(q);
            }
            Own(q,c,"承继"+p.Name+"的洞府",p.Id,$"往后住进{p.Name}留下的洞府，难免想起故人。");break;
        }
    }
    // Scratch only. Rebuild from the live post-construction state every tick.
    readonly List<Cave> vacantCaves=[];
    readonly HashSet<int> caveGuests=[];
    bool HasGuest(int site){
        foreach(var p in People)if(p.Site==site&&p.Rank==0&&!p.Moving&&!p.BusyField)return true;
        return false;
    }
    const byte MaxCaveDelays=2;
    void ReturnCaveFee(Actor p){
        p.BuildingUntil=0;p.CaveDelays=0;
        p.Stones=(int)Math.Min(int.MaxValue,(long)p.Stones+100);
    }
    void AgeCaves(bool buildingDue=true){
        if(buildingDue)foreach(var p in People)if(p.BuildingUntil>0&&p.BuildingUntil<=Tick){
            if(p.Cave>=0||!CanBuild(p,p.Site)){ReturnCaveFee(p);continue;}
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
            var c=Caves[p.Site]=new(){Site=p.Site};
            Maps[Area[p.Site]].OccupiedPlots.Add(Cell(p.Site));
            Own(p,c,"开辟一级洞府，安居于此");Set(p,Work.Rest,Month,"洞府落成，安顿行囊");ConstructionRevision++;
            TurningPoint(p,VoiceTopic.Cave);
        }
        if(Caves.Count==0)return;
        // Removing a ruin can change the geometry for the next plot check.
        // Keep the original site order and test each foundation in turn.
        foreach(var c in Caves.Values)if(c.Empty)vacantCaves.Add(c);
        bool indexed=vacantCaves.Count>=8;
        if(indexed){
            caveGuests.Clear();
            foreach(var p in People)if(p.Rank==0&&!p.Moving&&!p.BusyField)caveGuests.Add(p.Site);
        }
        foreach(var c in vacantCaves){
            c.Decay+=(indexed?caveGuests.Contains(c.Site):HasGuest(c.Site))?1:2;
            if(c.Decay<40*Year)continue;
            var at=Sites[c.Site];
            if(c.Level>1&&!PlotFree(Area[c.Site],CaveBase(c.Level-1,at.X,at.Y)))continue;
            c.Decay=0;ConstructionRevision++;
            if(--c.Level==0){
                Caves.Remove(c.Site);Maps[Area[c.Site]].OccupiedPlots.Remove(Cell(c.Site));
            }
        }
        vacantCaves.Clear();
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
            double value=Aura(c.Site)*(6+c.Level)/(1+Distance(p.Site,c.Site)*.08);
            if(value>score){score=value;best=c.Site;}
        }
        Consider(k.Mate);Consider(k.Father);Consider(k.Mother);
        foreach(int child in k.Children)Consider(child);
        return best>=0&&IdentityRoll(Seed,p.Id,unchecked((int)(Tick/Month)+43501))%100<12+BehaviorNature(p).Family*.20&&
            Go(p,best,"前往"+Who(Caves[best].Owner)+"的洞府修行");
    }
    // A year begins at Tick / Year + 1. Both the annual review and an
    // idle traveller looking for a home draw from this same opportunity.
    // Explicit orders, completing a fund and succession do not use it.
    bool ConsiderFounding(Actor p){
        long year=Tick/Year+1;
        if(p.FoundingYear>=year||p.Rank<1||IsPossessed(p)||!Free(p)||p.Plan!=null||
            p.End<=Tick||MemberOf(p)!=null||Funds.Any(f=>f.Founders.Contains(p.Id))||
            C("sectChance")<=0)return false;
        p.FoundingYear=year;
        if(!FoundingMotive(p)||!NeedsCourt(Area[p.Site]))return false;
        var n=p.Temper;
        double basis=C("sectChance")*(1+.5*(p.Rank-1))*(p.Aim==Aspiration.FoundCourt?2.5:p.Goal==3?2:1);
        if(!Chance(PersonalChance(basis,50+.3*(p.Values[5]-50),(n.Drive+n.Authority)/2)))return false;
        int site=ChooseCourtSite(p);
        if(site<0)return false;
        if(site==p.Site&&p.Available>=1000&&FoundSect(p)){
            Shape(p,Experience.Interest,"进取","出资千枚灵石开宗立业",2);
            return true;
        }
        if(!CanBuild(p,site))return false;
        var f=new Fund{Site=site,Leader=p.Id,Founders=[p.Id],Autonomous=true};
        Funds.Add(f);
        if(p.Available>=1000)PledgeTo(f,p,1000);
        FactOf(p,Deed.FoundSect,"选定"+Place(site)+(f.Short==0?"，备足千枚灵石，待亲赴开山":"，着手筹备山门"),tag:FactTag.Routine);
        return true;
    }
    bool ConsiderHousing(Actor p){
        if(VisitFamilyCave(p))return true;
        if(p.Rank==0&&!p.Settled&&Chance(18)){
            foreach(var c in Caves.Values)if(c.Empty&&Area[c.Site]==Area[p.Site]&&Distance(c.Site,p.Site)<=Sense(p)&&Go(p,c.Site,"借无主洞府暂住"))return true;
        }
        var n=p.Temper;
        if(MemberOf(p)==null&&p.LeftSectUntil<=Tick&&Chance(JoinWill(p,C("settle")*(p.Goal==2?3.25:1)))){
            foreach(var s in Sects.Values){
                if(s.Leader==0||s.Declining||Area[s.Site]!=Area[p.Site]||Distance(s.Site,p.Site)>Sense(p))continue;
                if(AtSect(p,s)){
                    if(Recruit(s,p)&&Admit(s,p)){
                        if(p.Cave<0&&HasNature(p,"独立"))Shape(p,Experience.Bond,"依附","散修无府，主动投身"+s.Name+"安居",2,s.Leader);
                        break;
                    }
                }
                else if(Go(p,s.Site,"前往山门，寻求入宗"))return true;
            }
        }
        if(p.Cave>=0){
            if(DisposeSpareHome(p))return false;
            var c=Caves[p.Cave];
            if(c.Heir==0&&p.Friend>0&&p.Affinity(p.Friend)>=60&&p.Links[p.Friend].Trust>=35)c.Heir=p.Friend;
            double roots=50+.4*(n.Family-50)+.25*(n.Discipline-50);
            if(p.Site==p.Cave&&p.Available>=(c.Level+1)*100&&Chance(PersonalChance(p.Goal==1?3:21,50+.25*(p.Values[2]-50),roots))&&Upgrade(p)&&p.Goal==4)
                Shape(p,Experience.Interest,"安逸","为安居扩建洞府至"+c.Level+"级");
            if(p.CaveRetryAfter<=Tick&&c.Ask==0&&MemberOf(p)==null&&p.Site!=p.Cave&&p.Rank>=1&&p.Available>=100&&Aura(p.Site)>Aura(p.Cave)*3&&p.Goal!=4&&
                Chance(PersonalChance(2,50+.25*(p.Values[1]-50),.5*n.Curiosity+.5*(100-n.Family)))&&CanBuild(p,p.Site)){
                Relinquish(p);return BuildCave(p);
            }
        }
        if(p.Rank>=1&&p.Cave<0&&MemberOf(p)==null&&!Funds.Any(f=>f.Founders.Contains(p.Id))){
            if(TakeCave(p))return false;
            if(ConsiderFounding(p))return false;
            double settle=C("settle")/8*(p.Goal switch{1=>1,3=>.6,4=>20,_=>6})*(.1+Math.Min(1.5,Aura(p.Site)));
            if((p.Available>=100||p.Available>0&&HasCaveListings(Area[p.Site]))&&
                Chance(PersonalChance(settle,50+.3*(p.Values[2]-50),(2*n.Independence+n.Prudence)/3))){
                if(SeekCave(p))return false;
                if(p.CaveRetryAfter<=Tick&&AskForPlot(p)&&BuildCave(p)){
                    if(HasNature(p,"依附"))Shape(p,Experience.Conviction,"独立","独自择地，出资自建洞府",2);
                    return true;
                }
            }
        }
        return false;
    }
}
