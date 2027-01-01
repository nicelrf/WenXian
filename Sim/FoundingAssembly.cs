using System.Text.Json;
using System.Text.Json.Serialization;

namespace WenXian.Sim;

// One site per session. Closing and reopening the same tent never revives old letters.
public sealed class FoundingAssembly {
    public long Id,Started,LastGift,LastVisitor;
    public int Host,Site;
    public bool Open;
    // The live question is membership, thousands of times per tick.
    // Keep ID order for persistence and world comparisons only.
    [JsonConverter(typeof(AudienceConverter))]
    public HashSet<int> Heard=[];
    public SortedSet<int> Visited=[];
    public SortedDictionary<int,int> Travellers=[];
    sealed class AudienceConverter : JsonConverter<HashSet<int>> {
        public override HashSet<int>? Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)=>
            JsonSerializer.Deserialize<HashSet<int>>(ref reader,options);
        public override void Write(Utf8JsonWriter writer,HashSet<int> value,JsonSerializerOptions options){
            writer.WriteStartArray();
            foreach(int id in value.Order())writer.WriteNumberValue(id);
            writer.WriteEndArray();
        }
    }
}

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long HostingAssembly;
}

public sealed partial class World {
    public long AssemblySerial;
    internal static HouseBase AssemblyBase(double x,double y)=>new(x,y-25,150,54,9);
    internal HouseBase AssemblyBase(int site)=>AssemblyBase(Sites[site].X,Sites[site].Y);

    public bool CanArrangeFounding(Actor p)=>Wild&&Get(p.Id)==p&&p.End>Tick&&p.Rank>=1&&Free(p)&&
        p.Plan==null&&p.TalkWith==0&&MemberOf(p)==null&&!HasFoundingCommitment(p)&&
        !IsGreatWild(Area[p.Site])&&CanBuild(p,p.Site);
    public Fund? ArrangeFounding(Actor p){
        if(!CanArrangeFounding(p)||StartFund(p) is not {} f)return null;
        f.Organizer=p.Id;
        PublishFoundingCall(f,p);
        return f;
    }

    // Public ground has to fit the tent, including its two poles, without
    // obstructing a doorway, an existing journey or the apron where visitors stop.
    bool TentFits(Actor host,int map,int cell,bool checkTraffic){
        var m=Maps[map];
        if(!m.OpenGround(cell)||m.OccupiedPlots.Contains(cell)||m.Steps.Contains(cell))return false;
        var (x,y)=m.Point(cell);
        if(!AllowsLeisure(host,map,x,y)||!GroundClear(map,x,y,x,y)||
            Houses(map) is {} grid&&!grid.HasWayOut(m,cell))return false;
        var tent=AssemblyBase(x,y);
        for(int j=-1;j<=1;j++){
            var a=tent.Inside(-1,j);var b=tent.Inside(1,j);
            if(!m.LandSegment(a.X,a.Y,b.X,b.Y)||!GroundClear(map,a.X,a.Y,b.X,b.Y))return false;
            for(int i=-2;i<=2;i++){
                var (u,v)=tent.Inside(i*.5,j);
                int k=m.CellAt(u,v);
                if(!m.OpenGround(k)||m.OccupiedPlots.Contains(k)||m.Steps.Contains(k)||!AllowsLeisure(host,map,u,v))return false;
            }
        }
        if(!checkTraffic)return true;
        return CheckPlot(map,tent,host:host,x:x,y:y);
    }

    int FindAssemblySite(Actor host){
        int map=Area[host.Site],origin=ActualCell(host);
        var m=Maps[map];
        if(!m.Land(origin))return -1;
        int sense=Sense(host);
        // Only observed feet and known mine mouths are evidence of footfall.
        List<int> nearby=[];
        bool sampled=People.Count>=2048;
        if(sampled)SampleListeners();
        for(int i=0;i<People.Count;i++){
            var p=People[i];
            int cell;
            if(sampled&&listeners[i].Map!=-1){
                ref readonly var foot=ref listeners[i];
                if(foot.RangeSquared==0||foot.Map!=map)continue;
                cell=foot.Y*m.Width+foot.X;
            }else{
                if(p.Child||p.InRealm||OnMap(p)!=map)continue;
                cell=ActualCell(p);
            }
            if(cell<0||p==host)continue;
            int distance=m.DistanceSquared(origin,cell);
            if(distance<=sense*sense&&p.InMine<0&&(!p.Hidden||distance<=1||host.Pierced.GetValueOrDefault(p.Id)))nearby.Add(cell);
        }
        var candidates=new HashSet<int>{origin};
        void Around(int center){
            int cx=center%m.Width,cy=center/m.Width;
            for(int j=-2;j<=2;j++)
            for(int i=-2;i<=2;i++){
                int u=cx+i*2,v=cy+j*2;
                if((uint)u<m.Width&&(uint)v<m.Height)candidates.Add(v*m.Width+u);
            }
        }
        Around(origin);
        // A cave entrance, a busy street or a narrow shore may cover the whole
        // immediate neighbourhood. Also look for a clearing further inland.
        for(int radius=5;radius<=Math.Min(sense,30);radius+=5)
        for(int d=0;d<16;d++){
            int u=origin%m.Width+(int)(radius*Math.Cos(Math.PI*d/8));
            int v=origin/m.Width+(int)(radius*Math.Sin(Math.PI*d/8));
            if((uint)u<m.Width&&(uint)v<m.Height)candidates.Add(v*m.Width+u);
        }
        foreach(int c in nearby.OrderBy(c=>m.DistanceSquared(c,origin)).Take(24))Around(c);
        var mines=host.Prospects.Values.Where(n=>ValidSite(n.Mouth)&&Area[n.Mouth]==map)
            .Select(n=>Cell(n.Mouth)).OrderBy(c=>m.DistanceSquared(c,origin)).Take(3).ToArray();
        foreach(int c in mines)for(int d=0;d<8;d++){
            int x=c%m.Width+(int)Math.Round(11*Math.Cos(Math.PI*d/4)),y=c/m.Width+(int)Math.Round(11*Math.Sin(Math.PI*d/4));
            if((uint)x<m.Width&&(uint)y<m.Height)candidates.Add(x+y*m.Width);
        }
        double Rating(int c){
            double score=-Math.Sqrt(m.DistanceSquared(origin,c))*.45;
            foreach(int n in nearby)score+=Math.Max(0,14-Math.Sqrt(m.DistanceSquared(c,n)));
            if(mines.Any(k=>m.DistanceSquared(k,c)<=196))score+=6;
            return score;
        }
        // Project the entire search area once, including distant mine
        // mouths. The same read-only crowd serves every attempted site.
        var size=new PlotRange(AssemblyBase(0,0)).Apron(0,0);
        int left=int.MaxValue,top=int.MaxValue,right=int.MinValue,bottom=int.MinValue;
        foreach(int cell in candidates){
            var (x,y)=m.Point(cell);
            left=Math.Min(left,x);right=Math.Max(right,x);
            top=Math.Min(top,y);bottom=Math.Max(bottom,y);
        }
        bool collected=false;
        foreach(int c in candidates.Where(c=>m.OpenGround(c)&&m.Connected(origin,c))
                    .OrderByDescending(Rating).ThenBy(c=>c)){
            // Most proposed sites fail their terrain or access checks.
            // Only project moving routes if there is a real site to test.
            if(!TentFits(host,map,c,false))continue;
            if(!collected){
                plotTraffic.Collect(this,map,new(left+size.Left,top+size.Top,right+size.Right,bottom+size.Bottom),host);
                collected=true;
            }
            var (x,y)=m.Point(c);
            if(!CheckPlot(map,AssemblyBase(x,y),plotTraffic,host:host,x:x,y:y))continue;
            if(c!=origin&&landSearch.Find(m,origin,c,WalkingStyle(host),2048,Houses(map))==null)continue;
            return Locate(map,c);
        }
        return -1;
    }

    public bool PublishFoundingCall(Fund f,Actor host){
        if(!Wild||!Funds.Contains(f)||f.Assembly!=null||!f.Founders.Contains(host.Id)||
           (f.Organizer!=0?f.Organizer:f.Leader)!=host.Id||Get(host.Id)!=host||host.End<=Tick||
           f.Short<=0||OnMap(host)!=Area[f.Site]||IsGreatWild(Area[f.Site])||!Free(host)||
           host.Plan!=null||host.Party!=null||host.TalkWith!=0||host.Cargo.Count!=0)return false;
        f.Organizer=host.Id;
        int site=FindAssemblySite(host);
        f.RetryAssembly=Tick+Month;
        if(site<0){
            if(IsPossessed(host))FactOf(host,Deed.FoundSect,"附近没有能搭棚迎客的公共空地，待另择会址",personal:true);
            return false;
        }
        f.Assembly=new(){Id=++AssemblySerial,Host=host.Id,Site=site,Started=Tick};
        if(site==host.Site)return OpenAssembly(f,host);
        if(Go(host,site,"前往"+Place(site)+"摆设建宗募捐大棚"))return true;
        f.Assembly=null;return false;
    }
    bool OpenAssembly(Fund f,Actor p){
        var a=f.Assembly!;
        var center=Sites[a.Site];
        if(p.Site!=a.Site||p.Moving||p.End<=Tick||p.Encounter!=null||p.BusyField||p.Plan!=null||
           CellsApart(p.X-center.X,p.Y-center.Y)>.53||AssemblyBase(a.Site).Contains(p.X,p.Y)||
           !TentFits(p,Area[a.Site],Cell(a.Site),true)){
            f.Assembly=null;f.RetryAssembly=Tick+Month;return false;
        }
        a.Open=true;a.Started=a.LastGift=a.LastVisitor=Tick;
        a.Heard.Add(p.Id);p.HostingAssembly=a.Id;
        Set(p,Work.Rest,Month,"在募捐大棚前拱手相邀，筹集开山灵石");
        p.Facing=Motion.Direction(0,1);
        AssemblyChanged(a);
        FactOf(p,Deed.FoundSect,"在"+Place(a.Site)+"搭起大棚，举办开山募捐大会",personal:true);
        ObserveAssembly(a);
        return true;
    }
    void AssemblyChanged(FoundingAssembly a){
        indexedFunds=-1;
        StructureChanged(Area[a.Site],through:LayoutLayer.Walls);
    }
    bool PresentHost(FoundingAssembly a,Actor p)=>p.HostingAssembly==a.Id&&p.Site==a.Site&&
        !p.Moving&&p.End>Tick&&!p.BusyField&&p.Encounter==null&&p.Act==Work.Rest&&
        CellsApart(p.X-Sites[a.Site].X,p.Y-Sites[a.Site].Y)<.65;
    public bool PackAssembly(Fund f,Actor host){
        if(!Funds.Contains(f)||f.Assembly is not {Open:true} a||a.Host!=host.Id||!PresentHost(a,host))return false;
        EndAssembly(f,true);return true;
    }
    void EndAssembly(Fund f,bool contribute){
        if(f.Assembly is not {} a)return;
        f.Assembly=null;
        f.RetryAssembly=Tick+(a.Open?Year:Month);
        if(!a.Open)return;
        f.Held=true;
        AssemblyChanged(a);
        if(Get(a.Host) is not {} host)return;
        host.HostingAssembly=0;
        if(host.End<=Tick)return;
        int paid=0;
        if(contribute&&f.Short>0&&f.Founders.Contains(host.Id)){
            int offer=Math.Min(f.Short,host.Available);
            if(offer>0&&PledgeTo(f,host,offer))paid=offer;
        }
        if(!host.Moving&&host.Act==Work.Rest&&host.Encounter==null){
            host.Until=Tick+Month/2;
            host.Why=f.Short==0?"开山灵石已足，收起募捐大棚":"暂收大棚，另筹开山灵石";
        }
        FactOf(host,Deed.FoundSect,$"收起募捐大棚{(paid>0?$"，自筹{paid}枚":"")}，开山费已筹{FoundingCost-f.Short}枚",personal:true);
    }
    void ReleaseOrganizer(Fund f,Actor p){
        if(f.Organizer!=p.Id)return;
        EndAssembly(f,false);
        f.Organizer=f.Founders.Count==0?0:Elect(f);
    }
    bool AssemblyChoice(Actor p){
        if(Funds.Count==0||p.Party!=null||p.Plan!=null||p.Cargo.Count>0||p.TalkWith!=0||p.TaskMine>=0||
            p.Alert!=null||p.Appointment!=null||p.Mind.Interrupted||!Free(p)||InCampaign(p))return false;
        // One decision may consider many open tents. A failed attempt to
        // travel or host ends the current position sample as well.
        int here=-2;
        // Only a founder can be the organizer. Everyone else needs just
        // the open calls, still in Funds order. Check news and range live.
        var calls=Funds.Count<8||HasFoundingCommitment(p,foundersOnly:true)?Funds:openCalls;
        foreach(var f in calls){
            if(f.Organizer==p.Id&&f.Assembly==null&&f.Short>0&&Tick>=f.RetryAssembly){
                if(f.Held){
                    if(p.Available>=f.Short){
                        PledgeTo(f,p,f.Short);
                        return false;
                    }
                    f.RetryAssembly=Tick+Year;
                    if(!Chance(PersonalChance(36,p,Work.Keep)))continue;
                }
                if(PublishFoundingCall(f,p))return true;
                here=-2;
            }
            if(f.Assembly is not {Open:true} a||!a.Heard.Contains(p.Id)&&!SenseAssembly(a,p,ref here))continue;
            // Sum pledges only when this actor could actually attend.
            if(f.Founders.Contains(p.Id)||a.Visited.Contains(p.Id)||a.Travellers.ContainsKey(p.Id)||
               Get(a.Host) is not {} host||f.Short<=0)continue;
            a.Heard.Add(p.Id);
            if(OnMap(p)!=Area[a.Site]||Shuns(p,a.Host)||Shuns(host,p.Id))continue;
            if(FoundingVisitBlock(f,p)==""){RespondAtTent(f,p);return true;}
            if(!Chance(PersonalChance(Friendly(p,host)?72:36,50+.15*(p.Values[0]-50),
                (p.Temper.Curiosity+p.Temper.Giving+p.Temper.Social)/3))){
                a.Visited.Add(p.Id);continue;
            }
            if(TravelToAssembly(f,p))return true;
            here=-2;
            a.Visited.Add(p.Id);
        }
        return false;
    }

    // A visitor may reserve one of five sites. Scan the compact addresses
    // first. A matching row still consults the live host, including a tent
    // opened or closed by the previous decision in this same tick.
    bool VisitorSpotTaken(int site){
        if(People.Count<2048)return People.Any(q=>q.Site==site&&!q.Moving&&q.HostingAssembly==0);
        SyncActivity();
        for(int i=0;i<rowCount;i++){
            ref readonly var row=ref rows[i];
            if(row.Site==site&&!row.Moving&&row.Person.HostingAssembly==0)return true;
        }
        return false;
    }
    public bool TravelToAssembly(Fund f,Actor p){
        if(!Funds.Contains(f)||!f.PublicCall||f.Assembly is not {} a||a.Host==p.Id||p.Plan!=null||
           Get(p.Id)!=p||p.End<=Tick||Get(a.Host) is not {} host||!PresentHost(a,host)||
           p.Cargo.Count!=0||!Free(p)||p.Party!=null||p.TalkWith!=0||OnMap(p)!=Area[a.Site])return false;
        var map=Area[a.Site];var m=Maps[map];var t=Sites[a.Site];
        // Reserve distinct places on the visitor side, not the host's exact foot.
        for(int i=0;i<5;i++){
            var (dx,dy)=i<3?((p.Id+i)%3) switch{0=>(32,16),1=>(-32,16),_=>(0,32)}:i==3?(64,0):(-64,0);
            if(i>=3&&Math.Abs(t.Y-host.Y)>4)continue;
            int x=t.X+dx,y=t.Y+dy,k=m.CellAt(x,y);
            if(!m.OpenGround(k)||m.OccupiedPlots.Contains(k)||!AllowsLeisure(p,map,x,y)||
               CellsApart(x-host.X,y-host.Y)>2||!GroundClear(map,host.X,host.Y,x,y)||
               !GroundClear(map,t.X,t.Y,x,y)||!m.LandSegment(t.X,t.Y,x,y))continue;
            int spot=Locate(map,k);
            if(a.Travellers.ContainsValue(spot)||spot==p.Site||VisitorSpotTaken(spot))continue;
            if(!Go(p,spot,"赴"+Who(a.Host)+"的建宗募捐大会"))continue;
            a.Travellers[p.Id]=spot;
            return true;
        }
        return false;
    }
    bool ArriveAssembly(Actor p){
        foreach(var f in Funds){
            if(f.Assembly is not {} a)continue;
            if(a.Host==p.Id&&!a.Open&&a.Site==p.Site){
                p.Act=Work.Rest;
                if(OpenAssembly(f,p))return true;
                Halt(p,"棚址已被占用，另择空地");return true;
            }
            if(!a.Travellers.TryGetValue(p.Id,out int dest)||p.Site!=dest)continue;
            a.Travellers.Remove(p.Id);
            Set(p,Work.Rest,Month,"在募捐棚前听闻开山计划");
            if(!IsPossessed(p)&&FoundingVisitBlock(f,p)=="")RespondAtTent(f,p,arrived:true);
            return true;
        }
        return false;
    }
    void RespondAtTent(Fund f,Actor p,bool arrived=false){
        var a=f.Assembly!;
        if(!a.Visited.Add(p.Id))return;
        a.Heard.Add(p.Id);
        a.LastVisitor=Tick;
        var host=Get(a.Host)!;
        if(!arrived)Set(p,Work.Rest,Month,"在募捐棚前听闻开山计划");
        var n=p.Temper;
        int affinity=p.Affinity(host.Id);
        double ties=Friendly(p,host)?24:Math.Clamp(affinity*.2,-15,12);
        int offer=FoundingOffer(p,f.Short);
        if(PublicPartnershipBlock(f,p)==""&&offer>=Math.Min(PublicMinimum,f.Short)&&
           Chance(JoinWill(p,24+ties+HousingPressure(p)*.2+
               (p.Aim is Aspiration.FoundCourt or Aspiration.GuardCourt or Aspiration.Teach?20:0)))&&
           JoinFoundingCall(f,p,offer))return;
        int spare=p.Available-Math.Max(I("stoneFloor"),StoneTarget(p));
        double generosity=BlendNature(Lore.Types[p.Type][2]=='F'?65:40,(n.Giving*2+n.Mercy+n.Trust)/4);
        if(spare>0&&Chance(PersonalChance(23+ties+Math.Min(25,spare/30d),generosity,(n.Giving*2+n.Mercy)/3))){
            double fraction=Math.Clamp(.015+generosity*.0017+ties*.004, .01,.45);
            int amount=Math.Min(f.Short,Math.Max(1,(int)(spare*fraction*(.6+Pick(81)*.01))));
            if(DonateFounding(f,p,amount))return;
        }
        ShowMoment(Gesture.Visit,p,host,atTent:true);
    }
    bool SenseAssembly(FoundingAssembly a,Actor p){
        int here=-2;
        return SenseAssembly(a,p,ref here);
    }
    bool SenseAssembly(FoundingAssembly a,Actor p,ref int here){
        int map=Area[a.Site];
        if(OnMap(p)!=map||p.InRealm||p.Child)return false;
        if(here==-2)here=ActualCell(p);
        int r=Sense(p);
        return here>=0&&Maps[map].DistanceSquared(here,Cell(a.Site))<=r*r;
    }
    void ObserveAssembly(FoundingAssembly a){
        // An opening in the middle of the actor pass must see all movement
        // committed since site selection. Never reuse the host's earlier view.
        if(People.Count<2048){
            foreach(var p in People)if(!a.Heard.Contains(p.Id)&&SenseAssembly(a,p))a.Heard.Add(p.Id);
            return;
        }
        SampleListeners();
        int map=Area[a.Site],k=Cell(a.Site),width=Maps[map].Width,x=k%width,y=k/width;
        for(int i=0;i<People.Count;i++)if(Hears(i,a,map,x,y))a.Heard.Add(listeners[i].Id);
    }
    long AssemblyReport(Actor p,Actor q){
        foreach(var f in Funds)if(f.Assembly is {Open:true} a&&a.Heard.Contains(p.Id)&&!a.Heard.Contains(q.Id)&&f.Short>0)return a.Id;
        return 0;
    }
    void ReadAssemblyReport(Actor p,FieldLetter letter){
        foreach(var f in Funds)if(f.Assembly is {Open:true} a&&a.Id==letter.Assembly&&f.Short>0&&a.Heard.Add(p.Id)){
            FactOf(p,Deed.Counsel,$"{(letter.InPerson?"当面得知":"收到传讯")}，{Who(a.Host)}正在{Place(a.Site)}举办开山募捐大会",
                letter.From,personal:true,tag:FactTag.Routine);
            break;
        }
    }
    bool KeepHosting(Actor p){
        if(p.HostingAssembly==0)return false;
        foreach(var f in Funds)if(f.Assembly is {} a&&a.Id==p.HostingAssembly){
            if(!PresentHost(a,p)){EndAssembly(f,false);return false;}
            p.Until=Tick+Month;return true;
        }
        p.HostingAssembly=0;return false;
    }
    // Listener positions belong to one uninterrupted part of a monthly
    // review. Only the simulation owner changes Heard, in People order.
    readonly record struct Listener(int Map,int X,int Y,int RangeSquared,int Id);
    Listener[] listeners=[];
    void SampleListeners(){
        SyncActivity();
        if(listeners.Length<People.Count)listeners=new Listener[People.Count+256];
        int blocks=(People.Count+255)/256;
        if(WorkParallelism>1)SimulationBlocks(blocks,LocateListeners);
        else for(int i=0;i<blocks;i++)LocateListeners(i);
    }
    void LocateListeners(int block){
        int end=Math.Min(People.Count,(block+1)*256);
        for(int i=block*256;i<end;i++){
            // Peer decisions may have changed a foot since FieldTick.
            // SyncActivity clears FieldStep on exactly those changed rows.
            ref readonly var row=ref rows[i];
            listeners[i]=default;
            if(row.Child)continue;
            if(!row.Special&&fieldEndpoints&&row.FieldStep){
                int cell=fieldCells[i],width=Maps[row.Map].Width;
                if(cell>=0)listeners[i]=new(row.Map,cell%width,cell/width,row.Radius*row.Radius,row.Id);
                continue;
            }
            var p=row.Person;
            if(p.InRealm)continue;
            // An escort's offset may consult lazy terrain masks.
            if(p.Guardian!=0){listeners[i]=new(-1,0,0,0,p.Id);continue;}
            int map=OnMap(p);
            if(map<0)continue;
            var pos=MotionAt(p);var m=Maps[map];
            int k=m.CellAt(pos.X,pos.Y),r=Sense(p);
            if(k>=0)listeners[i]=new(map,k%m.Width,k/m.Width,r*r,p.Id);
        }
    }
    bool Hears(int i,FoundingAssembly a,int map,int x,int y){
        ref readonly var p=ref listeners[i];
        if(p.Map==-1)return !a.Heard.Contains(p.Id)&&SenseAssembly(a,People[i]);
        if(p.Map!=map||p.RangeSquared==0)return false;
        int dx=p.X-x,dy=p.Y-y;
        return dx*dx+dy*dy<=p.RangeSquared;
    }
    // One monthly pass may review hundreds of tents. The usual senses reach
    // at most one 128-cell bucket beyond the listener's own. Long-range and
    // escorted observers stay on a separate list, with their exact checks.
    const int HearingShift=7;
    int[][] hearingHeads=[];
    int[] hearingNext=[];
    ulong[] heardBits=[];
    int distant;
    static int HearingWidth(Region m)=>((m.Width-1)>>HearingShift)+1;
    void IndexListeners(){
        if(hearingHeads.Length!=Maps.Length)hearingHeads=new int[Maps.Length][];
        for(int map=0;map<Maps.Length;map++){
            var m=Maps[map];int n=HearingWidth(m)*(((m.Height-1)>>HearingShift)+1);
            if(hearingHeads[map]==null||hearingHeads[map].Length<n)hearingHeads[map]=new int[n];
            else Array.Clear(hearingHeads[map]);
        }
        if(hearingNext.Length<People.Count){
            hearingNext=new int[listeners.Length];heardBits=new ulong[(listeners.Length+63)>>6];
        }
        distant=0;
        for(int i=0;i<People.Count;i++){
            ref readonly var p=ref listeners[i];
            if(p.Map<0||p.RangeSquared>1<<(2*HearingShift)){
                hearingNext[i]=distant;distant=i+1;
            }else if(p.RangeSquared>0){
                int z=(p.Y>>HearingShift)*HearingWidth(Maps[p.Map])+(p.X>>HearingShift);
                ref int head=ref hearingHeads[p.Map][z];
                hearingNext[i]=head;head=i+1;
            }
        }
    }
    void ReviewAudience(FoundingAssembly a,ref bool ready){
        if(People.Count<2048){ObserveAssembly(a);return;}
        if(!ready){
            SampleListeners();IndexListeners();ready=true;
        }
        int map=Area[a.Site],k=Cell(a.Site);var m=Maps[map];
        int x=k%m.Width,y=k/m.Width,cols=HearingWidth(m);
        void Collect(int head){
            for(int i=head-1;i>=0;i=hearingNext[i]-1)
                if(Hears(i,a,map,x,y))heardBits[i>>6]|=1UL<<i;
        }
        Collect(distant);
        int col=x>>HearingShift,row=y>>HearingShift;
        for(int v=Math.Max(0,row-1);v<=Math.Min((m.Height-1)>>HearingShift,row+1);v++)
        for(int u=Math.Max(0,col-1);u<=Math.Min(cols-1,col+1);u++)
            Collect(hearingHeads[map][v*cols+u]);
        // Preserve population order, including a prior listener who heard by mail.
        for(int word=0;word<(People.Count+63)>>6;word++){
            ulong bits=heardBits[word];if(bits==0)continue;
            heardBits[word]=0;
            for(;bits!=0;bits&=bits-1)
                a.Heard.Add(listeners[(word<<6)+System.Numerics.BitOperations.TrailingZeroCount(bits)].Id);
        }
    }
    void ReviewFoundingCalls(){
        // Closing a tent clears the host's assignment and may shorten a
        // rest, but does not move a foot. Escorted positions (which depend
        // on walls) are always checked live by Hears. A pledge can also
        // close a market stall, so keep the conservative refresh for fairs.
        bool ready=false;
        foreach(var f in Funds){
            var a=f.Assembly;
            if(a==null)continue;
            if(Get(a.Host) is not {} host||host.End<=Tick||!f.Founders.Contains(host.Id)||f.Short<=0){
                EndAssembly(f,false);continue;
            }
            if(!a.Open){
                if(!host.Moving&&host.Site==a.Site){
                    if(OpenAssembly(f,host)&&People.Count>=2048){
                        // ObserveAssembly just sampled everyone after Set.
                        IndexListeners();ready=true;
                    }
                }
                else if(!host.Moving||host.Focus!=a.Site)EndAssembly(f,false);
                continue;
            }
            if(!PresentHost(a,host)){EndAssembly(f,false);continue;}
            foreach(var (id,spot) in a.Travellers.ToArray())
                if(Get(id) is not {Moving:true} p||p.Focus!=spot)a.Travellers.Remove(id);
            ReviewAudience(a,ref ready);
            if(IsPossessed(host)||Tick-a.Started<Month)continue;
            // Patience is a propensity, never a deadline. A real payment matters
            // more than a passer-by. Resting on a post is not idle wandering.
            double dry=(Tick-a.LastGift)/(double)Month;
            double elapsed=(Tick-a.Started)/(double)Year;
            double interest=(Tick-a.LastVisitor<=Month?1.8:0)+Math.Min(3,a.Travellers.Count);
            var nature=host.Temper;
            double patience=BlendNature(Lore.Types[host.Type][3]=='J'?65:40,(nature.Discipline+2*nature.Drive)/3);
            double urge=3+dry*.72+elapsed+Math.Max(0,20-host.Left(Tick))*.6-interest;
            urge+=Math.Clamp(TrainingPressure(host),0,1)*3;
            if(host.Available>=f.Short)urge+=2+f.Short/250d;
            else if(f.Short<FoundingCost/5)urge*=.72;
            if(Chance(Math.Clamp(urge*Math.Pow(2,(50-patience)/30),.25,88))){
                if(Fairs.Count!=0)ready=false;
                EndAssembly(f,true);
            }
        }
    }
}
