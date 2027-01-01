using System.Text.Json.Serialization;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
namespace WenXian.Sim;

public readonly record struct Sighting(int Map,int Cell,double Qi,long Seen);
public record MineNews(int Site,int Mouth,int Grade,int Owner,long Seen,int[] Flags,long Revision=0);
public record FieldLetter(int To,long Due,Sighting? Land=null,MineNews? Mine=null,int Report=-1,int Market=-1,int Inviter=0,ProduceNews? Produce=null,
    int From=0,bool InPerson=false,int Obituary=0,int Bulletin=0,bool Relay=true,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] OreSurvey? Survey=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] long Assembly=0);
public sealed partial class Actor {
    public bool Settled,Hidden;
    public SightContacts Pierced=new();
    // Derived inverse index. A stationary observer also needs an exit check
    // when the concealed target moves. It is rebuilt from saved encounters.
    [JsonIgnore] internal SightContacts Observers=new();
    [JsonIgnore] internal int ObservedPass,ObservedCell;
    [JsonIgnore] internal int LastCell=-2,LastMap=-2,LastSense=-1;
    public Dictionary<long,Sighting> Sights=[];
    public Dictionary<int,MineNews> Prospects=[];
    public int Reserved;
    [JsonIgnore] public int Available=>Stones-Reserved;
    [JsonIgnore] public bool BusyField=>Stranded||Pilot!=null||MeetWaiting||MeetWatching||Furnace!=null||ProduceWork!=null||Act==Work.Construct&&Target<0||InRealm||QueueMine>=0||InMine>=0||BuildingUntil>0||Water!=null||Rescuing!=0||Rescue!=null;
    [JsonIgnore] public string FieldAction=>HostingAssembly!=0?"主持募捐大会":ProduceWork is {} job?World.ProduceTypes[(int)job.Kind].Action:ProduceTrip!=null?"前往取材":
        Pilot!=null?World.WayName(Mode):MeetWaiting?"大会候场":MeetWatching?"驻足观战":Furnace!=null?"炼丹":HerbTrip!=null?"采药":InRealm?"秘境历练":Rescuing!=0?"飞行施救":Rescue!=null?"飞行接应中":Stranded?"孤岛呼救":Water!=null?"落水求救":Trapped?"困在矿洞":InMine>=0?"洞内采矿":
        Act==Work.Construct?(Target>=0?"前往工地":"营建宗门"):BuildingUntil>0?"开辟洞府":GiftFrom!=null?"宗门送礼":Cargo.Count>0?"运送灵石":QueueMine>=0?"登记矿班":
        Act!=Work.Wander||!Moving?"":TaskMine>=0?"赶赴矿口":Errand switch{
            FieldErrand.Prospect=>"探矿",FieldErrand.Home=>"寻访居所",FieldErrand.Salvage=>"寻取妖材",_=>""};
}
public sealed class Fair {
    public int Site,Host;
    public long Opens;
    public bool Open;
    public SortedSet<int> Informed=[],Stalls=[];
    public List<FairCounter>? Counters;
}
public sealed partial class World {
    public List<FieldLetter> FieldMail=[];
    public List<Fair> Fairs=[];
    public int Sense(Actor p)=>p.Rank switch{0=>8,1=>30,2=>100,3=>250,_=>999};
    public int DetectChance(Actor p,Actor q)=>DetectChance(p.Rank,Stage(p),q.Rank,Stage(q));
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    static int DetectChance(int rank,int stage,int other,int level)=>rank!=other?rank>other?100:0:
        Math.Clamp(50+(stage-level)*(rank==0?5:15),5,95);
    public bool Within(Actor p,Actor q,int r){
        if(p.InRealm||q.InRealm||p==q)return false;
        int map=OnMap(p);
        if(map<0||OnMap(q)!=map)return false;
        int a=ActualCell(p),b=ActualCell(q);
        return a>=0&&b>=0&&Maps[map].DistanceSquared(a,b)<=r*r;
    }
    public bool Detect(Actor p,Actor q)=>CheckDetection(p,q,Within(p,q,Sense(p)));
    bool CheckDetection(Actor p,Actor q,bool inRange){
        if(!inRange){if(p.Pierced.Remove(q.Id))q.Observers.Remove(p.Id);return false;}
        if(!q.Hidden)return true;
        if(!p.Pierced.TryGetValue(q.Id,out bool ok)){
            p.Pierced[q.Id]=ok=Chance(DetectChance(p,q));q.Observers.Add(p.Id);
        }
        return ok;
    }
    // Read-only inspection never rolls discovery or adds a relationship.
    public string Perceived(Actor p,Actor q){
        bool seen=Within(p,q,Sense(p))&&(!q.Hidden||p.Pierced.GetValueOrDefault(q.Id));
        if(!seen&&!Within(p,q,1))return "";
        var name=p.KnowsPerson(q.Id)?q.Name:"陌生修士";
        return name+" · "+(!seen?"气息难辨":q.Rank>p.Rank||q.Rank==p.Rank&&Stage(q)>Stage(p)?"强于自己":RealmName(q));
    }
    void Remember(Actor a,Sighting l)=>Remember(a,((long)l.Map<<32)+Maps[l.Map].Zone(l.Cell),l);
    static void Remember(Actor a,long key,Sighting l){
        ref var old=ref CollectionsMarshal.GetValueRefOrAddDefault(a.Sights,key,out bool exists);
        if(!exists||old.Seen<l.Seen)old=l;
    }
    void LearnMine(Actor p,MineNews n){
        if(!p.Prospects.TryGetValue(n.Site,out var old)||NewerMineNews(n,old))p.Prospects[n.Site]=n;
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void ObserveField(Actor p,bool monthly=false,bool privateOnly=false){
        int map=OnMap(p);if(map<0)return;
        ObserveFieldAt(p,map,monthly?MonthCell(p):ActualCell(p),privateOnly);
    }
    void ObserveFieldAt(Actor p,int map,int c,bool privateOnly){
        ObserveTerrain(p,map,c);
        ObserveResources(p,map,c,privateOnly);
    }
    // Sights belong to this observer. No mine discovery, report, mail,
    // decision or random draw is allowed in this independent pass.
    void ObserveTerrain(Actor p,int map,int c){
        if(c<0)return;
        var m=Maps[map];int r=Sense(p),x=c%m.Width,y=c/m.Width,radius=r*r;
        int left=Math.Max(0,x-r)/16,right=Math.Min(m.Width-1,x+r)/16;
        int bottom=Math.Min(m.Height-1,y+r)/16,year=(int)(Tick/Year);
        long keyBase=(long)map<<32;
        for(int v=Math.Max(0,y-r)/16;v<=bottom;v++){
            int row=Math.Clamp(y,v*16,v*16+15),rowStart=m.Width*row,zoneStart=v*m.Columns;
            int dy=y-row,horizontal=radius-dy*dy;
            for(int u=left;u<=right;u++){
                int col=Math.Clamp(x,u*16,u*16+15),dx=x-col;
                if(dx*dx>horizontal)continue;
                int k=col+rowStart,zone=u+zoneStart;
                if(m.Cells[k]==0||m.Cells[k]==3&&!LocalFlight(p)){
                    int start=k;k=-1;
                    for(int d=0;d<8;d++){
                        int n=m.Adjacent(start,d);
                        if(m.Land(n)&&m.Zone(n)==zone&&m.DistanceSquared(c,n)<=radius){k=n;break;}
                    }
                    if(k<0)continue;
                }
                Remember(p,keyBase+zone,new(map,k,m.Wild?m.ZoneQi(zone,year):m.Qi(k,Tick),Tick));
            }
        }
    }
    void ObserveResources(Actor p,int map,int c,bool privateOnly){
        if(c<0)return;
        var m=Maps[map];int r=Sense(p),x=c%m.Width,y=c/m.Width,radius=r*r;
        // A vanished peak is only disproved by revisiting its location.
        // Old reports held by people elsewhere do not update remotely.
        if(m.Revision>0&&p.Prospects.Count>0){
            foreach(var known in p.Prospects.Values)
                if(Area[known.Site]==map&&m.DistanceSquared(c,Cell(known.Site))<=radius&&!Mines.ContainsKey(known.Site))
                    p.Prospects.Remove(known.Site);
        }
        foreach(var spot in MineCandidates(map,x,y,r)){
            int dx=x-spot.X,dy=y-spot.Y;
            if(dx*dx+dy*dy>radius)continue;
            var mine=spot.Ore;
            var note=MineObservation(mine);
            LearnMine(p,note);
            if(!privateOnly&&MemberOf(p) is {} sect)ReportMine(p,sect,note);
        }
        if(!privateOnly&&Fairs.Count>0)ObserveFairs(p,map,c,r);
    }
    void ObserveFairs(Actor p,int map,int c,int r){
        var m=Maps[map];
        // A gathering being prepared can be noticed locally, but still
        // needs a direct invitation to start. Only an open fair carries far.
        foreach(var f in Fairs)if(Area[f.Site]==map&&m.DistanceSquared(c,Cell(f.Site))<=(f.Open?r*r:Math.Min(r*r,25)))
            f.Informed.Add(p.Id);
    }
    bool Friendly(Actor p,Actor q)=>p.KnowsPerson(q.Id)&&(ImmediateKin(p,q.Id)||p.Teacher==q.Id||q.Teacher==p.Id||p.Friend==q.Id||p.Affinity(q.Id)>55);
    bool WillTell(Actor p,Actor q){
        if(!Friendly(p,q))return false;
        int trust=p.Links.GetValueOrDefault(q.Id)?.Trust??0;
        var n=p.Temper;
        double basis=10+p.Affinity(q.Id)/3d+trust/3d;
        return Chance(PersonalChance(basis,50+(p.Values[7]-50)*.12,(n.Giving+2*n.Candor+n.Trust)/4));
    }
    void ShareField(Actor p,Actor q,bool here){
        if(!KnownGuest(p,q)||here&&!InConversation(p,q)||Solitary(p)||Solitary(q))return;
        if(here){ExchangeHerbNews(p,q);DiscussSurveys(p,q);}
        if(!WillTell(p,q)||!here&&!CanMessage(p,q.Site))return;
        var letter=FieldReport(p,q,here);
        if(here)ReadField(letter);else FieldMail.Add(letter);
    }
    FieldLetter FieldReport(Actor p,Actor q,bool here){
        // Keep the first entry on ties, including after a dictionary slot is reused.
        MineNews? news=null;
        foreach(var n in p.Prospects.Values)if(news==null||n.Seen>news.Seen)news=n;
        Sighting? sight=null;
        foreach(var o in p.Sights.Values)if(sight==null||o.Qi>sight.Value.Qi)sight=o;
        var f=Fairs.Find(f=>f.Informed.Contains(p.Id));
        return new(q.Id,here?Tick:Tick+HelpDelay(p,q),sight,news,Market:f?.Site??-1,Produce:ShareProduce(p,q),From:p.Id,InPerson:here,Survey:SurveyLetter(p,q),Assembly:AssemblyReport(p,q));
    }
    void ReadField(FieldLetter l){
        if(l.Report>=0){
            if(l.Mine!=null&&Sects.TryGetValue(l.Report,out var s)&&s.Leader==l.To)Broadcast(s,l.Mine,l.Relay);
            return;
        }
        if(Get(l.To) is not {} p)return;
        if(l.Bulletin!=0){
            if(l.Mine!=null&&MemberOf(p) is {} sect&&sect.Id==l.Bulletin&&KnownId(l.From)){
                if(!p.Prospects.ContainsKey(l.Mine.Site))
                    FactOf(p,Deed.Counsel,"收到"+sect.Name+"传来的矿讯，得知"+Place(l.Mine.Mouth)+"附近有矿脉",l.From,personal:true,tag:FactTag.Routine);
                LearnMine(p,l.Mine);
            }
            return;
        }
        if(l.Obituary>0){
            if(p.KnowsPerson(l.From)&&Past.TryGetValue(l.Obituary,out var lost))LearnDeath(p,lost,l.From,"传讯告知");
            return;
        }
        if(l.Assembly>0)ReadAssemblyReport(p,l);
        if(l.From>0&&KnownId(l.From)&&l.From!=p.Id){
            string report="";
            if(l.Land is {} land&&!p.Sights.ContainsKey(((long)land.Map<<32)+Maps[land.Map].Zone(land.Cell)))
                report=CellLabel(land.Map,land.Cell,GeoAt(land.Map,land.Cell)?.Name??"")+"一带的灵地";
            if(l.Mine is {} mine&&!p.Prospects.ContainsKey(mine.Site))
                report+=(report==""?"":"、")+Place(mine.Mouth)+"一带的矿脉";
            if(report!=""){
                string source=Who(l.From);
                FactOf(p,Deed.Counsel,$"{(l.InPerson?"当面":"读传讯时")}从{source}处听闻{report}，尚待查证",
                    l.From,personal:true,tag:FactTag.Routine);
                Think(p,$"{source}提到{report}，有机会可以亲自去查一查。");
            }
        }
        if(l.Land is {} spot)Remember(p,spot);
        if(l.Mine!=null)LearnMine(p,l.Mine);
        if(l.Survey is {} note)LearnSurvey(p,note,l.From,l.InPerson);
        if(l.Produce is {} produceTip)RememberProduce(p,produceTip);
        if(l.Market>=0&&Fairs.Find(f=>f.Site==l.Market) is {} f){
            if(l.Inviter!=0&&(f.Host!=l.Inviter||Solitary(p)))return;
            f.Informed.Add(p.Id);
            // Mail is read inside FieldTick. Let the normal decision pass handle
            // travel, duty, prior promises and the recipient's own willingness.
            if(l.Inviter!=0&&p.Act==Work.Rest&&p.Site!=f.Site&&C("fairVisit")>0&&
                ReadyForFair(p)&&Get(f.Host) is {} host&&FairInterest(p,host)>0&&
                !Fairs.Any(other=>other.Host==p.Id||other.Stalls.Contains(p.Id)))p.Until=Math.Min(p.Until,Tick+1);
        }
    }
    bool Go(Actor p,int dest,string why,JourneyPurpose purpose=JourneyPurpose.Routine){
        if(dest==p.Site||!Free(p)||p.Plan!=null||purpose==JourneyPurpose.Routine&&AvoidRoad(p,dest)||Next(p,dest)<0)return false;
        TraceJourney(p,dest,purpose,why);
        p.Journey=2;p.Focus=dest;Travel(p,dest,Work.Wander,why,true,purpose);
        TraceDeparture(p,dest,purpose,why);
        return p.Moving;
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    Actor? NearbyPeer(Actor p){
        // Keep population order and clear out-of-range contacts exactly as
        // Detect does. Adjacent peers bypass discovery, even if concealed.
        int map=p.InRealm?-1:OnMap(p),c=map<0?-1:ActualCell(p),r=Sense(p);
        var center=c>=0?Maps[map].Point(c):default;
        int xLimit=64*(r+1),yLimit=32*(r+1);
        bool Outside(double x,double y)=>Math.Abs(x-center.X)>xLimit||Math.Abs(y-center.Y)>yLimit;
        var rows=batchPeers&&c>=0?peerColumns.Candidates(this,p,map,center.X,xLimit):default;
        foreach(var q in new PeerRows(People,rows)){
            if(q==p||q.Site==p.Site||q.Moving)continue;
            // A free adult without a guardian is at the anchor or a committed
            // endpoint on an integral tick. The projected square includes
            // the full detection circle plus both half-cell margins. Known
            // contacts still need their exit check even when well outside.
            if(c>=0&&q.Guardian==0&&Outside(q.X,q.Y)&&
               (q.Step is not {} s||Outside(s.X,s.Y)&&Outside(s.NextX,s.NextY))&&
               !p.Pierced.ContainsKey(q.Id))continue;
            if(Solitary(q)||!Free(q)||IndoorAt(q)!=null)continue;
            int distance=int.MaxValue;
            if(c>=0&&!q.InRealm&&OnMap(q)==map){
                int k=ActualCell(q);
                if(k>=0)distance=Maps[map].DistanceSquared(c,k);
            }
            if(distance<=1||CheckDetection(p,q,distance<=r*r))return q;
        }
        return null;
    }
    bool FieldChoice(Actor p){
        // After a sealed approach, let the next ordinary decision run instead
        // of immediately repeating a field order (including prospecting).
        bool reconsider=p.ReconsiderRoad;p.ReconsiderRoad=false;
        if(!Free(p)||p.Mind.Interrupted||p.Plan!=null||p.Alert!=null||p.Act is Work.Teach or Work.Learn||
            p.Refining)return false;
        if(TakePost(p))return true;
        if(p.WarReturn!=0&&p.Cargo.Count==0&&!InCampaign(p)){
            p.WarReturn=0;
            if(p.Site!=p.Home&&Go(p,p.Home,"战事已了，归宗"))return true;
        }
        if(p.Cargo.Count>0){
            foreach(var load in p.Cargo.ToArray())if(DeliverCargo(p,load)&&(p.Moving||p.Rescue!=null))return true;
        }
        if(reconsider)return false;
        var duty=MemberOf(p);
        bool forced=duty!=null&&RequiredDuty(duty,p);
        if(forced&&p.Cargo.Count==0&&FieldDuty(duty!,p))return true;
        bool assigned=p.TaskMine>=0;
        if(!forced&&assigned&&HandleMineIntent(p))return true;
        if(!forced&&!assigned&&AssemblyChoice(p))return true;
        if(!forced&&p.Demon>0&&I("mindPMalice")==4&&Willing(p,Work.Malice))return false;
        // A named grievance can be acted on while the two parties are
        // together. Preserve that choice before optional earning trips.
        if(!forced&&p.Ties?.Cases is {} disputes&&Willing(p,Work.Revenge))
            foreach(var d in disputes)if(d.Active&&d.Next<=Tick&&d.Severity>1&&
                (d.Master==0||p.KnowsDeath(d.Master))&&Get(d.Target) is {} rival&&InConversation(p,rival))return false;
        if(p.Rank==0&&Willing(p,Work.Retreat)&&CanAffordPills(p)&&RefiningBlock(p)=="")return false;
        if(p.Rank<4&&p.Xp>=Need(p)&&p.Retry<=Tick)return false;
        if(!forced&&!assigned&&p.Appointment==null&&ConsiderCrossing(p))return true;
        if(!forced&&p.Cargo.Count==0&&p.Appointment==null&&LeaveIslet(p))return true;
        // A leader is always elected from the founders. Use the same
        // membership index as housing, including earlier pledges this tick.
        if(Funds.Count<8||HasFoundingCommitment(p,foundersOnly:true))
        foreach(var f in Funds)if(f.Leader==p.Id&&f.Short==0&&f.LandShort==0){
            if(p.Site==f.Site&&CompleteFund(f))return false;
            if(p.Site!=f.Site&&p.Id==f.Leader&&Go(p,f.Site,"赴开宗之约"))return true;
        }
        if(!forced&&AccompanyFamily(p))return false;
        if(ConsiderHousing(p))return true;
        if(p.BusyField||p.Moving||IsGreatWild(Area[p.Site]))return false;
        // Give a new or borrowed room a chance to serve its purpose before
        // another optional shift or visit. The mind still chooses the action.
        if(!forced&&p.Mind.Sitting<2&&LodgingAt(p)!=null&&Willing(p,Work.Meditate)&&
           Chance(70+20*TrainingPressure(p)-.3*StonePressure(p,StoneTarget(p))))return false;
        bool shortfall=p.Available<StoneTarget(p);
        if(!forced&&!assigned&&HandleMineIntent(p,allowSurvey:false))return true;
        if(!forced&&shortfall&&!InCampaign(p)){
            // Direct consignment doesn't consume a trip or the rest of this decision.
            if(!p.Withhold)RefreshOffers(p);
            if(SeekPlunder(p))return true;
            if(Mountains!=null&&WildChoice(p))return true;
            bool scout=p.MineRetryAt<=Tick&&duty==null;
            bool oreFirst=p.Shop.NeedMaterials==null&&p.SavedRecipe==0&&
                (p.Rank>0||IdentityRoll(Seed,p.Id,unchecked((int)(Tick/Month)+24621))%100<55);
            if(scout&&oreFirst&&SeekOre(p))return true;
            if(ConsiderProduce(p)){
                Forced(p,p.Moving?Work.Wander:Work.Rest);return true;
            }
            if(scout&&!oreFirst&&SeekOre(p))return true;
        }
        if(!forced&&ClearPassage(p))return true;
        if(!forced&&p.Family?.Mate>0&&TimeForCompany(p)){
            if(FamilyJourney(p))return true;
            if(AccompanyFamily(p))return false;
        }
        if(!forced&&p.SavedRecipe==0&&!NeedsRestoring(p)&&p.Shop.NeedMaterials!=null&&ConsiderProduce(p)){
            Forced(p,p.Moving?Work.Wander:Work.Rest);
            return true;
        }
        if(!forced&&!shortfall&&SeekPlunder(p))return true;
        if(!forced&&ConsiderFair(p))return true;
        // Spring and autumn gatherings share local travel and consent with visits.
        // No stalls or remote introductions. An absent host means no meeting.
        bool gathering=Tick/Month%12 is 2 or 8&&!IsGreatWild(Area[p.Site]);
        if(!forced&&gathering&&VisitPeer(p,true))return true;
        if(!forced&&ConsiderHerbs(p)){
            Forced(p,p.Moving?Work.Wander:Work.Rest);
            return true;
        }
        if(!forced&&ConsiderProduce(p)){
            Forced(p,p.Moving?Work.Wander:Work.Rest);
            return true;
        }
        if(!forced&&!gathering&&VisitPeer(p,false))return true;
        if(Aura(p.Site)<.8&&Chance(PersonalChance(70,p,Work.Explore))&&ExploreField(p,false) is int place&&place>=0&&Go(p,place,"循神识所察，寻访灵地"))return true;
        return false;
    }
    bool VisitPeer(Actor p,bool gathering){
        if(C("socialWalk")==0||!Receptive(p,Work.Talk)||!TimeForCompany(p))return false;
        var sect=MemberOf(p);
        double basis=C("socialWalk")*(p.Goal==2?2:1)*(gathering?1.6:sect!=null&&AtSect(p,sect)?1.3:1);
        if(!Chance(PersonalChance(Odds(basis,-LeisureCost(p)*.65),Lore.Types[p.Type][0]=='E'?56:44,50+.60*(p.Temper.Social-50))))return false;
        if(WriteAcquaintance(p))return true;
        var q=NearbyPeer(p);
        if(q==null||!CanVisitPeer(p,q))return false;
        string purpose=gathering?"赴附近山集，与同道交流见闻":
            sect!=null&&MemberOf(q)==sect?"前去拜会同门":"游山时察觉同道，行近攀谈";
        if(!Go(p,q.Site,purpose))return false;
        p.CallingOn=q.Id;p.MarketVisit=gathering;
        return true;
    }
    bool CanVisitPeer(Actor a,Actor b)=>b.Act is Work.Rest or Work.Meditate&&b.Plan==null&&b.Alert==null&&
        b.BuildingUntil<=Tick&&Receptive(b,Work.Talk)&&!Shuns(a,b.Id)&&!Shuns(b,a.Id)&&!OutdoorPost(b);
    int MonthCell(Actor p){
        if(p.ObservedPass!=sensePass){p.ObservedPass=sensePass;p.ObservedCell=ActualCell(p);}
        return p.ObservedCell;
    }
    // Independent observers can write their own terrain and ore memories.
    // A sect member can sample local terrain too, but reports can broadcast
    // to any member and consume RNG. All of their memories, fairs, concealment
    // and mail stay in the ordered pass.
    // Includes the calling thread. Leave room for the game and rendering
    // threads, and bound fan-out for these short, memory-heavy passes.
    internal static int WorkParallelism=>Math.Clamp(Environment.ProcessorCount-1,1,8);
    static readonly ParallelOptions fieldWorkers=new(){MaxDegreeOfParallelism=WorkParallelism};
    // Work varies greatly between neighbours (rest, a simple stride or
    // a long survey). Claim one disjoint block at a time so an idle core
    // can take the next one. All ordered commits happen after the join.
    internal static void SimulationBlocks(int blocks,Action<int> process){
        int workers=Math.Min(WorkParallelism,blocks);
        if(workers<=1){
            for(int i=0;i<blocks;i++)process(i);
            return;
        }
        int cursor=-1;
        Parallel.For(0,workers,fieldWorkers,_=>{
            int i;
            while((i=Interlocked.Increment(ref cursor))<blocks)process(i);
        });
    }
    bool IndependentObserver(Actor p)=>p.Guardian==0&&p.Encounter==null&&
        (members.Count==0||!members.ContainsKey(p.Id));
    // Per-block scratch, reused by the next month's cohort. A worker can
    // inspect terrain but never see or update another observer's knowledge.
    sealed class LocalSurvey {
        internal readonly List<ProduceSpot> Produce=new(16);
        internal readonly List<HerbSpot> Herbs=new(8);
    }
    readonly List<List<LocalSurvey>> surveyBlocks=[];
    LocalSurvey?[] surveys=[];
    bool[] terrainObserved=[];
    void ObserveRange(int block){
        var pool=surveyBlocks[block];
        int end=Math.Min(People.Count,(block+1)*256),used=0;
        for(int i=block*256;i<end;i++){
            var p=People[i];
            surveys[i]=null;terrainObserved[i]=false;
            if(p.Child||p.BusyField||p.Guardian!=0||p.Encounter!=null)continue;
            int map=OnMap(p);
            if(map<0)continue;
            int cell=MonthCell(p);
            if(cell<0)continue;
            ObserveTerrain(p,map,cell);
            terrainObserved[i]=true;
            if(IndependentObserver(p))ObserveResources(p,map,cell,privateOnly:true);
            if(p.Id%12!=Tick/Month%12||!Wild||p.CrossingId!=0||!houseMaps.ContainsKey(map)||
                !Maps[map].HabitatReady(cell,8))continue;
            if(pool.Count==used)pool.Add(new());
            var sample=pool[used++];
            NearbyProduce(map,cell,Math.Min(8,ProduceRange(p)),sample.Produce);
            NearbyHerbs(map,cell,Math.Min(8,HerbRange(p)),sample.Herbs);
            surveys[i]=sample;
        }
    }
    void FieldMonth()=>FieldMonth(People.Count>=2048&&Environment.ProcessorCount>=4);
    void FieldMonth(bool allowWorkers){
        // Position is fixed through field observation, mail sharing and
        // discovery. Never reuse positions from the preceding movement pass.
        ++sensePass;
        bool split=allowWorkers;
        bool renew=Tick%Year==Month;
        if(split){
            MapOres(0); // Build the shared read-only mine index on the owner thread.
            // Refresh existing collision indexes before any worker reads
            // them. A never-visited map stays on the ordered path.
            for(int map=0;map<Maps.Length;map++)if(houseMaps.ContainsKey(map))Houses(map);
            while(surveyBlocks.Count<(People.Count+255)/256)surveyBlocks.Add([]);
            if(surveys.Length<People.Count){
                surveys=new LocalSurvey?[People.Count+256];
                terrainObserved=new bool[surveys.Length];
            }
            SimulationBlocks((People.Count+255)/256,ObserveRange);
        }
        for(int i=0;i<People.Count;i++){
            var p=People[i];
            if(p.Child||p.BusyField)continue;
            int map=OnMap(p);if(map<0)continue;
            if(p.Id%12==Tick/Month%12){
                // Earlier mail can change these memories even on the same tick.
                if(split&&surveys[i] is {} sample){
                    RecordLocalProduce(p,map,sample.Produce);
                    RecordHerbGround(p,map,p.ObservedCell,Math.Min(8,HerbRange(p)),sample.Herbs);
                }else{NoteLocalProduce(p,map);ObserveLocalHerbs(p);}
            }
            bool ready=split&&IndependentObserver(p);
            if(ready){
                if(Fairs.Count>0&&p.ObservedCell>=0)ObserveFairs(p,map,p.ObservedCell,Sense(p));
                if(!renew)continue;
            }
            bool controlled=IsPossessed(p);
            if(!controlled&&renew){
                var n=p.Temper;
                double risk=10+(p.InjuryUntil>Tick?25:0);
                p.Hidden=Chance(PersonalChance(risk,50+(p.Values[4]-50)*.12,(2*n.Prudence+200-n.Candor-n.Trust)/4));
            }
            if(!ready){
                if(split&&terrainObserved[i])ObserveResources(p,map,p.ObservedCell,privateOnly:false);
                else ObserveField(p,true);
            }
            if(!controlled&&renew&&p.HasContacts(1)){
                int choice=Pick(p.Links.Count);
                foreach(int id in p.Links.Keys){
                    if(choice--!=0)continue;
                    if(Get(id) is {} q)ShareField(p,q,false);
                    break;
                }
            }
        }
        SenseEncounters(split);CheckFairs();Council();PruneFairs();
    }
    // Only concealed targets require a roll. Exact range exits are processed each tick.
    readonly record struct Concealed(SightContacts Observers,int Id,int Map,int X,int Y,int Rank,int Stage,int Index);
    sealed class VisibilityBounds {
        public int MinX=int.MaxValue,MinY=int.MaxValue,MaxX,MaxY;
        public List<int>? ByZone,ByPerson;
        public SightContacts? All;
        public bool Covered(int x,int y,int radius){
            int dx=Math.Max(x-MinX,MaxX-x),dy=Math.Max(y-MinY,MaxY-y);
            return MinX!=int.MaxValue&&dx*dx+dy*dy<=radius*radius;
        }
    }
    readonly List<List<int>> senseBuffers=[];
    // Zones are rebuilt in population order each month. Recycle only their storage,
    // not observations or encounter results.
    readonly List<Concealed> concealedTargets=[];
    readonly Dictionary<(int map,int zone),List<Concealed>> concealedZones=[];
    readonly List<List<Concealed>> concealedBuffers=[];
    readonly Dictionary<(int map,int cell,int r),List<int>> nearbyTargets=[];
    ulong[] inverseBlock=[];
    // A row records one bit per observer, for at most 64 consecutive IDs.
    // Flush before changing the ID block. Each concealed target already
    // received its LastCell/LastMap/LastSense snapshot in the first pass.
    // Only inverse membership is written here. Discovery reads forward
    // membership and still consumes the RNG in the original order.
    void FlushSightBlock(int start,ReadOnlySpan<Concealed> targets){
        for(int i=0;i<targets.Length;i++){
            ulong mask=inverseBlock[i];
            if(mask==0)continue;
            inverseBlock[i]=0;
            var inverse=targets[i].Observers;
            inverse.Prepare(Math.Max(0,Seq-12287),Seq);
            inverse.AddObservers(start,mask);
        }
    }
    ulong[] visitedSightCells=[];
    int[] localSightTargets=[];
    // Short sight checks visit a fixed grid in row-major order. Only the
    // buffer index is cached, never the result of discovery or an RNG draw.
    int[][] sightZoneRows=[];
    // Only build the sorted whole-map traversal when it is actually needed.
    // Keep the LINQ capture out of the per-observer loop.
    void AllSightTargets(VisibilityBounds box,int map,int low){
        box.All=new();box.All.Prepare(low,Seq);
        box.ByZone=[];box.ByPerson=[];
        foreach(var t in concealedTargets)if(t.Map==map){
            box.All.Add(t.Id);box.ByPerson.Add(t.Index);
        }
        foreach(var pair in concealedZones.Where(z=>z.Key.map==map).OrderBy(z=>z.Key.zone))
            foreach(var t in pair.Value)box.ByZone.Add(t.Index);
    }
    // Preserve zone order, then population order within a zone. A full scratch
    // row is never a cut-off: the owner repeats that query without a limit.
    int CloseSightTargets(int map,int x,int y,Region m,int radius,Span<int> row){
        int count=0,range=radius*radius;
        int lastY=Math.Min(m.Height-1,y+radius)/16,lastX=Math.Min(m.Width-1,x+radius)/16;
        for(int v=Math.Max(0,y-radius)/16;v<=lastY;v++)
        for(int u=Math.Max(0,x-radius)/16;u<=lastX;u++){
            int slot=sightZoneRows[map][v*m.Columns+u];
            if(slot==0)continue;
            var group=concealedBuffers[slot-1];
            foreach(ref readonly var target in CollectionsMarshal.AsSpan(group)){
                int dx=target.X-x,dy=target.Y-y;
                if(dx*dx+dy*dy>range)continue;
                if(count==row.Length)return -1;
                row[count++]=target.Index;
            }
        }
        return count;
    }
    // Only coordinates and candidate indices belong to the parallel pass.
    // A short row covers sparse country without reserving a matrix of people.
    // Long sight uses a different traversal. Keep it and dense crowds on the
    // shared whole-map / exact keyed paths below.
    const int SightSlots=8;
    int[] sightCandidates=[];
    sbyte[] sightCounts=[];
    void GatherSight(int block){
        int end=Math.Min(People.Count,(block+1)*128);
        for(int i=block*128;i<end;i++){
            var p=People[i];sightCounts[i]=-1;
            if(p.Child||p.InRealm||p.Guardian!=0||Sense(p)>100)continue;
            int map=OnMap(p);if(map<0)continue;
            int k=MonthCell(p);if(k<0)continue;
            var m=Maps[map];
            sightCounts[i]=(sbyte)CloseSightTargets(map,k%m.Width,k/m.Width,m,Sense(p),
                sightCandidates.AsSpan(i*SightSlots,SightSlots));
        }
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void SenseEncounters(bool split){
        for(int i=0;i<rowCount;i++)rows[i].CheckedCell=-2;
        // Stage, tile and radius are immutable during this pass. Retain the
        // exact order of observers, map zones and occupants for the RNG.
        int low=Math.Max(0,Seq-12287);
        var bounds=new VisibilityBounds[Maps.Length];
        for(int i=0;i<bounds.Length;i++)bounds[i]=new();
        var reserve=firstObservers;firstObservers=null;
        var targets=concealedTargets;targets.Clear();
        var zones=concealedZones;zones.Clear();
        bool dense=People.Count>=1000;
        if(dense){
            if(sightZoneRows.Length!=Maps.Length)sightZoneRows=new int[Maps.Length][];
            for(int i=0;i<Maps.Length;i++){
                var m=Maps[i];int length=m.Columns*((m.Height+15)/16);
                if(sightZoneRows[i]==null||sightZoneRows[i].Length<length)sightZoneRows[i]=new int[length];
                else Array.Clear(sightZoneRows[i]);
            }
        }
        foreach(var q in People){
            if(!q.Hidden||q.Child||q.InRealm)continue;
            int map=OnMap(q);if(map<0)continue;
            int cell=MonthCell(q);if(cell<0)continue;
            var m=Maps[map];var key=(map,m.Zone(cell));
            if(!zones.TryGetValue(key,out var group)){
                if(zones.Count==concealedBuffers.Count)concealedBuffers.Add([]);
                group=concealedBuffers[zones.Count];zones.Add(key,group);
                if(dense)sightZoneRows[map][key.Item2]=zones.Count;
            }
            if(reserve!=null&&q.Observers.Count==0&&reserve.TryPop(out var row))q.Observers=row;
            var target=new Concealed(q.Observers,q.Id,map,cell%m.Width,cell/m.Width,q.Rank,Stage(q),targets.Count);
            var box=bounds[map];
            box.MinX=Math.Min(box.MinX,target.X);box.MaxX=Math.Max(box.MaxX,target.X);
            box.MinY=Math.Min(box.MinY,target.Y);box.MaxY=Math.Max(box.MaxY,target.Y);
            if(q.Observers.Count==0&&q.Pierced.Count==0){
                q.LastCell=cell;q.LastMap=map;q.LastSense=Sense(q);
            }
            group.Add(target);targets.Add(target);
        }
        if(targets.Count==0)return;
        var nearby=nearbyTargets;nearby.Clear();
        var all=CollectionsMarshal.AsSpan(targets);
        int budget=People.Count*64;
        int used=0;
        List<int> Buffer(){
            if(used==senseBuffers.Count)senseBuffers.Add(new());
            var list=senseBuffers[used++];list.Clear();return list;
        }
        var temp=Buffer();
        // Gather inverse links for 64 observers in a contiguous block. The
        // forward rows and RNG still advance immediately in population order.
        int first=low&~63;
        int blocks=targets.Count>100&&People.Count>=1000?((Seq-first)>>6)+1:0;
        bool reuseRow=dense;
        if(reuseRow){
            if(visitedSightCells.Length==0)visitedSightCells=new ulong[1024];
            else Array.Clear(visitedSightCells);
            if(localSightTargets.Length<targets.Count)Array.Resize(ref localSightTargets,Math.Max(targets.Count,localSightTargets.Length*2));
        }
        bool gather=split&&dense&&WorkParallelism>1;
        if(gather){
            if(sightCounts.Length<People.Count){
                sightCounts=new sbyte[People.Count+256];
                sightCandidates=new int[sightCounts.Length*SightSlots];
            }
            SimulationBlocks((People.Count+127)/128,GatherSight);
        }
        int pendingBlock=-1;
        if(blocks>0&&inverseBlock.Length<targets.Count)
            inverseBlock=new ulong[Math.Max(targets.Count,2*inverseBlock.Length)];
        for(int i=0;i<People.Count;i++){
            int found=gather?sightCounts[i]:-1;
            if(found==0)continue;
            var p=People[i];
            int map=OnMap(p);if(p.Child||p.InRealm||map<0)continue;
            var m=Maps[map];int k=MonthCell(p),r=Sense(p);
            if(k<0)continue;
            var key=(map,k,r);
            int x=k%m.Width,y=k/m.Width;
            var box=bounds[map];
            List<int>? local=null;int closeCount=0;
            // Most ordinary observers are alone on their tile. Avoid saving
            // a separate neighbourhood until the tile is queried twice.
            // A hash collision only falls back to the exact keyed cache.
            bool single=false;
            if(found<0&&reuseRow&&r==8){
                ref ulong visited=ref visitedSightCells[(k>>6)&1023];
                ulong bit=1UL<<k;single=(visited&bit)==0;visited|=bit;
            }
            // Large-radius observers can cover all targets on a small map.
            // Even in that case zone-first and population-first scans use
            // different RNG orders. Share the two traversals separately.
            if(found>=0)closeCount=found;
            else if(single)closeCount=CloseSightTargets(map,x,y,m,8,localSightTargets);
            else if(r>=30&&box.Covered(x,y,r)){
                if(box.All==null)AllSightTargets(box,map,low);
                if(p.Pierced.Includes(box.All!,p.Id))continue;
                local=r>100?box.ByPerson!:box.ByZone!;
            }else if(!nearby.TryGetValue(key,out local)){
                temp.Clear();
                void Scan(List<Concealed> group){
                    foreach(ref readonly var t in CollectionsMarshal.AsSpan(group)){
                        int dx=t.X-x,dy=t.Y-y;
                        if(t.Map==map&&dx*dx+dy*dy<=r*r)temp.Add(t.Index);
                    }
                }
                if(r>100)Scan(targets);
                else for(int row=Math.Max(0,y-r)/16;row<=Math.Min(m.Height-1,y+r)/16;row++)
                for(int col=Math.Max(0,x-r)/16;col<=Math.Min(m.Width-1,x+r)/16;col++)
                    if(zones.TryGetValue((map,row*m.Columns+col),out var group))Scan(group);
                local=temp;
                // Avoid caching a separate, potentially huge list for every
                // high-rank observer on an otherwise sparse map.
                if(temp.Count>=12&&temp.Count<=budget&&r<=100){
                    budget-=temp.Count;nearby.Add(key,local);temp=Buffer();
                }
            }
            var indices=found>=0?sightCandidates.AsSpan(i*SightSlots,closeCount):
                single?localSightTargets.AsSpan(0,closeCount):CollectionsMarshal.AsSpan(local);
            if(indices.IsEmpty)continue;
            var seen=p.Pierced;
            if(seen.Count==0&&p.Observers.Count==0){
                p.LastCell=k;p.LastMap=map;p.LastSense=r;
            }
            if(indices.Length>=32||reuseRow&&indices.Length>=8)seen.Prepare(low,Seq);
            int block=(p.Id-first)>>6;
            var links=(uint)block<blocks?inverseBlock.AsSpan(0,targets.Count):default;
            if(pendingBlock>=0&&pendingBlock!=block){
                FlushSightBlock(first+pendingBlock*64,all);
                pendingBlock=-1;
            }
            int prior=seen.Count;
            Discover(p.Id,p.Rank,Stage(p),seen,indices,all,low,links);
            if(!links.IsEmpty&&seen.Count!=prior)pendingBlock=block;
        }
        if(pendingBlock>=0)FlushSightBlock(first+pendingBlock*64,all);
        for(int i=0;i<used;i++)senseBuffers[i].Clear();
        // Release observer objects including those of actors who may die before the next pass.
        foreach(var group in zones.Values)group.Clear();
        targets.Clear();
    }
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void Discover(int observer,int rank,int stage,SightContacts seen,ReadOnlySpan<int> local,ReadOnlySpan<Concealed> all,int low,Span<ulong> links){
        bool fresh=seen.Count==0;
        foreach(int index in local){
            ref readonly var t=ref all[index];
            if(observer==t.Id||!fresh&&seen.ContainsKey(t.Id))continue;
            seen.InsertNew(t.Id,Chance(DetectChance(rank,stage,t.Rank,t.Stage)));
            if(!links.IsEmpty){links[index]|=1UL<<observer;continue;}
            if(t.Observers.Count==32)t.Observers.Prepare(low,Seq);
            t.Observers.InsertNew(observer,false);
        }
    }
    readonly List<int> senseIds=new();
    // Encounter exits are checked before movement decisions for this tick.
    // A traveller's position is shared by all observers in this pass only.
    int sensePass;
    // For populous regions reserve dense rows over the preceding ticks.
    // Never pre-roll discoveries or reuse earlier coordinates for a check.
    readonly Dictionary<(int,int),int> zoneLoad=new();
    // Only for the first month in a dense start. Concealment is decided
    // at month end, so reserve empty rows without assigning them to actors.
    // Unused rows are released after that pass.
    Stack<SightContacts>? firstObservers;
    int firstRows;
    void PrepareSightRows(){
        if(People.Count<1000)return;
        int slot=(int)((Tick-1)%Month);
        if(slot!=0&&zoneLoad.Count==0)return;
        SyncActivity();
        int ZoneAt(in ActivityRow row,out int map){
            map=row.Special?OnMap(row.Person):row.Map;
            if(map<0||row.Child||row.Special&&row.Person.InRealm){map=-1;return -1;}
            return Maps[map].Zone(row.FootCell(this));
        }
        if(slot==0){
            zoneLoad.Clear();bool dense=false;
            for(int i=0;i<rowCount;i++){
                int zone=ZoneAt(in rows[i],out int map);
                if(map<0)continue;
                ref int load=ref CollectionsMarshal.GetValueRefOrAddDefault(zoneLoad,(map,zone),out _);
                if(++load>=32)dense=true;
            }
            // This table sizes contact storage only. If no zone needs
            // dense rows, there is no allocation work for the whole month.
            if(!dense){zoneLoad.Clear();return;}
        }
        for(int i=slot;i<rowCount;i+=Month){
            int zone=ZoneAt(in rows[i],out int map);
            if(map<0||zoneLoad.GetValueOrDefault((map,zone))<32)continue;
            int low=Math.Max(0,Seq-12287);
            rows[i].Person.Pierced.Prepare(low,Seq);
            if(Tick<=Month&&++firstRows%6==0){
                var row=new SightContacts();row.Prepare(low,Seq);
                (firstObservers??=new()).Push(row);
            }
        }
    }
    SightContacts.Location[] sightCells=[];
    // Positions remain immutable during observation. Each block owns its
    // output slice and only independent travellers' personal sightings.
    // All inverse contacts, sect reports and fairs stay on the owner thread.
    int[] fieldCells=[];
    // Between observation and planning, a clean row's committed endpoint
    // serves both route costs and beast targeting. Read() drops the flag
    // on changes, and the next walk plan closes the whole snapshot.
    bool fieldEndpoints;
    ulong[] fieldChecks=[];
    void PrepareFieldBlock(int block){
        int end=Math.Min(rowCount,(block+1)*256),watch=(int)(Tick%10);
        for(int start=block*256;start<end;start+=64){
            ulong checks=0;
            int limit=Math.Min(end,start+64);
            for(int i=start;i<limit;i++){
                ref var row=ref rows[i];
                if(row.Child||row.Special){
                    checks|=1UL<<i;continue;
                }
                int c=row.FootCell(this,out row.FieldStep);
                fieldCells[i]=c;
                var p=row.Person;
                if(row.Moving&&row.Id%10==watch){
                    bool independent=IndependentObserver(p);
                    if(independent)ObserveFieldAt(p,row.Map,c,privateOnly:true);
                    else ObserveTerrain(p,row.Map,c);
                    // Revisit observers only for shared reports or gatherings.
                    if(!independent||(Fairs.Count!=0||members.Count!=0&&Funds.Count!=0)&&
                        MayHearGathering(row.Map,c,row.Radius))checks|=1UL<<i;
                }
                if(row.Building||row.NeedsRescue||c!=row.CheckedCell&&
                    (p.Pierced.Count!=0||p.Observers.Count!=0))checks|=1UL<<i;
            }
            fieldChecks[start>>6]=checks;
        }
    }
    // Only open meetings can be heard. The observation pass can exchange
    // reports, but never opens, closes or relocates a tent.
    readonly record struct MeetingPoint(FoundingAssembly Assembly,int Map,int X,int Y);
    readonly List<MeetingPoint> openMeetings=[];
    // Read-only for the field workers. Short-range observers can hear
    // only their own 128-cell block or one of its eight neighbours. The
    // owner still tests each actual radius before granting knowledge.
    bool[][] gatherings=[];
    bool MayHearGathering(int map,int cell,int radius){
        if(cell<0)return false;
        if(radius>1<<HearingShift)return true;
        var m=Maps[map];
        return gatherings[map][((cell/m.Width)>>HearingShift)*HearingWidth(m)+((cell%m.Width)>>HearingShift)];
    }
    void LocateMeetings(){
        openMeetings.Clear();
        if(gatherings.Length!=Maps.Length)gatherings=new bool[Maps.Length][];
        for(int i=0;i<Maps.Length;i++){
            var m=Maps[i];
            int n=HearingWidth(m)*(((m.Height-1)>>HearingShift)+1);
            if(gatherings[i]?.Length!=n)gatherings[i]=new bool[n];
            else Array.Clear(gatherings[i]);
        }
        void Mark(int map,int cell){
            var m=Maps[map];
            int col=(cell%m.Width)>>HearingShift,row=(cell/m.Width)>>HearingShift,cols=HearingWidth(m);
            for(int y=Math.Max(0,row-1);y<=Math.Min(row+1,(m.Height-1)>>HearingShift);y++)
            for(int x=Math.Max(0,col-1);x<=Math.Min(col+1,cols-1);x++)
                gatherings[map][y*cols+x]=true;
        }
        foreach(var f in Fairs)Mark(Area[f.Site],Cell(f.Site));
        foreach(var f in Funds)if(f.Assembly is {Open:true} a){
            int map=Area[a.Site],cell=Cell(a.Site),width=Maps[map].Width;
            openMeetings.Add(new(a,map,cell%width,cell/width));
            Mark(map,cell);
        }
    }
    void HearMeetings(int map,int cell,int radius,Actor p){
        if(cell<0||openMeetings.Count==0||p.InRealm)return;
        int width=Maps[map].Width,x=cell%width,y=cell/width;
        foreach(ref readonly var spot in CollectionsMarshal.AsSpan(openMeetings)){
            if(spot.Map!=map)continue;
            int dx=x-spot.X,dy=y-spot.Y;
            if(dx*dx+dy*dy<=radius*radius)spot.Assembly.Heard.Add(p.Id);
        }
    }
    // ReadField can append a relay and inspect outstanding bulletins. It
    // must see the current letter, but never a previously delivered one.
    // A neutral marker matches neither a mine report nor a bulletin.
    static readonly FieldLetter deliveredLetter=new(-1,0);
    void DeliverFieldMail(){
        int n=FieldMail.Count;
        if(n<128){
            for(int i=n-1;i>=0;i--)if(FieldMail[i].Due<=Tick){ReadField(FieldMail[i]);FieldMail.RemoveAt(i);}
            return;
        }
        // Preserve reverse delivery, then compact the survivors and any new
        // mail in their original order. No copying a large tail per letter.
        bool consumed=false;
        try{
            for(int i=n-1;i>=0;i--){
                var letter=FieldMail[i];
                if(letter.Due>Tick)continue;
                ReadField(letter);
                FieldMail[i]=deliveredLetter;
                consumed=true;
            }
        }finally{
            if(consumed)FieldMail.RemoveAll(static letter=>ReferenceEquals(letter,deliveredLetter));
        }
    }
    void FieldTick(){
        ++sensePass;
        PrepareSightRows();
        int low=Math.Max(0,Seq-12287);
        bool prepared=false,batch=false;
        int Position(Actor a){
            if(batch&&rows[a.ActivitySlot] is {Special:false,Child:false})return fieldCells[a.ActivitySlot];
            if(a.ObservedPass!=sensePass){a.ObservedPass=sensePass;a.ObservedCell=ActualCell(a);}
            return a.ObservedCell;
        }
        // Most contacts remain in range. A regular adult has exactly the
        // already sampled location and sense radius. Avoid chasing both
        // actor objects and the ID dictionary for these surviving links.
        bool InSight(int id,int self,int map,int cell,int radius){
            if(!batch||id==self||cell<0)return false;
            int slot=recentSlots[id&(recentSlots.Length-1)];
            if((uint)slot>=(uint)rowCount)return false;
            ref readonly var other=ref rows[slot];
            if(other.Id!=id||other.Special||other.Child||other.Map!=map)return false;
            int at=fieldCells[slot];
            int r=radius>0?radius:other.Radius;
            return at>=0&&Maps[map].DistanceSquared(cell,at)<=r*r;
        }
        void Candidates(SightContacts links,int map,int cell,int radius,int self){
            if(links.Count<128||People.Count<1000||map<0||cell<0){
                links.CopyKeys(senseIds);return;
            }
            if(!prepared){
                if(sightCells.Length==0)sightCells=new SightContacts.Location[12288];
                else Array.Clear(sightCells);
                foreach(var a in People){
                    if(a.Id<low||a.InRealm)continue;
                    int area=OnMap(a);if(area<0)continue;
                    int pos=Position(a);if(pos<0)continue;
                    int w=Maps[area].Width,s=Sense(a);
                    sightCells[a.Id-low]=new(area+1,pos%w,pos/w,s*s);
                }
                prepared=true;
            }
            int width=Maps[map].Width;
            links.CopyExits(senseIds,sightCells,low,map+1,cell%width,cell/width,radius*radius,self);
        }
        DeliverFieldMail();
        LocateMeetings();
        // Collect rare deadlines in the existing population pass. Mining
        // can finish a shift but cannot create a building order or a rescue.
        bool buildingDue=false,rescueDue=false;
        int watch=(int)(Tick%10);
        SyncActivity();
        batch=rowCount>=2048&&Environment.ProcessorCount>=4;
        if(batch){
            if(fieldCells.Length<rowCount){
                fieldCells=new int[rows.Length];
                fieldChecks=new ulong[rows.Length>>6];
            }
            MapOres(0);
            SimulationBlocks((rowCount+255)/256,PrepareFieldBlock);
            fieldEndpoints=true;
        }
        int word=-1;
        ulong checks=0;
        for(int i=0;i<rowCount;i++){
            if(batch){
                while(checks==0&&++word<fieldChecks.Length)checks=fieldChecks[word];
                if(checks==0)break;
                i=(word<<6)+System.Numerics.BitOperations.TrailingZeroCount(checks);
                if(i>=rowCount)break;
                checks&=checks-1;
            }
            ref var row=ref rows[i];
            var p=row.Person;
            if(row.Building&&p.BuildingUntil<=Tick)buildingDue=true;
            if(row.NeedsRescue&&(p.Stranded||p.Water!=null||p.Trapped||p.Rescue?.Store!=null))rescueDue=true;
            if(row.Child)continue;
            bool watching=row.Moving&&row.Id%10==watch;
            if(!watching&&p.Pierced.Count==0&&p.Observers.Count==0)continue;
            bool preparedRow=batch&&!row.Special;
            int cell=preparedRow?fieldCells[i]:row.FootCell(this);
            if(watching){
                HearMeetings(row.Map,cell,row.Radius,p);
                if(!preparedRow)ObserveField(p);
                else if(!IndependentObserver(p))ObserveResources(p,row.Map,cell,privateOnly:false);
                else if(Fairs.Count!=0&&cell>=0)ObserveFairs(p,row.Map,cell,row.Radius);
            }
            if(!row.Special&&cell==row.CheckedCell)continue;
            if(p.Pierced.Count==0&&p.Observers.Count==0)continue;
            int map=OnMap(p),r=row.Radius;
            p.ObservedPass=sensePass;p.ObservedCell=cell;
            row.CheckedCell=cell;
            bool Nearby(Actor q,int range){
                if(p==q||map<0||cell<0||q.InRealm||p.InRealm||OnMap(q)!=map)return false;
                int other=Position(q);
                return other>=0&&Maps[map].DistanceSquared(cell,other)<=range*range;
            }
            if(map==p.LastMap&&cell==p.LastCell&&r==p.LastSense)continue;
            p.LastMap=map;p.LastCell=cell;p.LastSense=r;
            Candidates(p.Pierced,map,p.InRealm?-1:cell,r,p.Id);
            foreach(int id in senseIds){
                if(preparedRow&&InSight(id,p.Id,map,cell,r))continue;
                var q=Get(id);
                if(q!=null&&Nearby(q,r))continue;
                p.Pierced.Remove(id);q?.Observers.Remove(p.Id);
            }
            if(p.Observers.Count==0)continue;
            Candidates(p.Observers,map,p.InRealm?-1:cell,0,p.Id);
            foreach(int id in senseIds){
                if(preparedRow&&InSight(id,p.Id,map,cell,0))continue;
                var q=Get(id);
                if(q!=null&&Nearby(q,Sense(q)))continue;
                p.Observers.Remove(id);q?.Pierced.Remove(p.Id);
            }
        }
        WorkMines();
        AgeCaves(buildingDue);
        if(rescueDue)RescueTick();
    }
    void FieldDeath(Actor p){
        if(MeetVisitors.Count!=0)MeetVisitors.Remove(p.Id);
        if(MeetTrips.Count!=0)MeetTrips.Remove(p.Id);
        p.MeetWaiting=false;
        LostRescuer(p);
        foreach(int id in p.Observers.Keys)Get(id)?.Pierced.Remove(p.Id);
        foreach(int id in p.Pierced.Keys)Get(id)?.Observers.Remove(p.Id);
        WithdrawPledges(p);LeaveMine(p);
    }
}
