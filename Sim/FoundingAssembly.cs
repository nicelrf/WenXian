using System.Text.Json.Serialization;

namespace WenXian.Sim;

// One site per session. Closing and reopening the same tent never revives old letters.
public sealed class FoundingAssembly {
    public long Id,Started,LastGift,LastVisitor;
    public int Host,Site;
    public bool Open;
    public SortedSet<int> Heard=[],Visited=[];
    public SortedDictionary<int,int> Travellers=[];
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
        foreach(var p in People){
            if(p==host||OnMap(p)!=map||p.InMine>=0||p.InRealm)continue;
            var foot=MotionAt(p);
            if(!foot.Airborne&&Math.Abs(foot.X-x)<19&&Math.Abs(foot.Y-y)<12)return false;
        }
        return PlotFree(map,tent);
    }

    int FindAssemblySite(Actor host){
        int map=Area[host.Site],origin=ActualCell(host);
        var m=Maps[map];
        if(!m.Land(origin))return -1;
        int sense=Sense(host);
        // Only observed feet and known mine mouths are evidence of footfall.
        List<int> nearby=[];
        foreach(var p in People){
            if(p==host||p.Child||OnMap(p)!=map||p.InRealm||p.InMine>=0)continue;
            int cell=ActualCell(p);
            if(cell>=0&&m.DistanceSquared(origin,cell)<=sense*sense&&
               (!p.Hidden||host.Pierced.GetValueOrDefault(p.Id)||m.DistanceSquared(origin,cell)<=1))nearby.Add(cell);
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
        foreach(int c in candidates.Where(c=>m.OpenGround(c)&&m.Connected(origin,c))
                    .OrderByDescending(Rating).ThenBy(c=>c)){
            if(!TentFits(host,map,c,true))continue;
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
        houseMaps.Remove(Area[a.Site]);
        ConstructionRevision++;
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
        foreach(var f in Funds){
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
            }
            if(!f.PublicCall||f.Assembly is not {} a||f.Founders.Contains(p.Id)||a.Visited.Contains(p.Id)||
               a.Travellers.ContainsKey(p.Id)||Get(a.Host) is not {} host)continue;
            if(!a.Heard.Contains(p.Id)&&!SenseAssembly(a,p))continue;
            a.Heard.Add(p.Id);
            if(OnMap(p)!=Area[a.Site]||Shuns(p,a.Host)||Shuns(host,p.Id))continue;
            if(FoundingVisitBlock(f,p)==""){RespondAtTent(f,p);return true;}
            if(!Chance(PersonalChance(Friendly(p,host)?72:36,50+.15*(p.Values[0]-50),
                (p.Temper.Curiosity+p.Temper.Giving+p.Temper.Social)/3))){
                a.Visited.Add(p.Id);continue;
            }
            if(TravelToAssembly(f,p))return true;
            a.Visited.Add(p.Id);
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
            if(a.Travellers.ContainsValue(spot)||spot==p.Site||
               People.Any(q=>q!=p&&!q.Moving&&q.Site==spot&&q.HostingAssembly==0))continue;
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
        int map=Area[a.Site];
        if(OnMap(p)!=map||p.InRealm||p.Child)return false;
        int k=ActualCell(p),r=Sense(p);
        return k>=0&&Maps[map].DistanceSquared(k,Cell(a.Site))<=r*r;
    }
    void ObserveAssembly(FoundingAssembly a){
        foreach(var p in People)if(!a.Heard.Contains(p.Id)&&SenseAssembly(a,p))a.Heard.Add(p.Id);
    }
    long AssemblyReport(Actor p,Actor q){
        foreach(var f in Funds)if(f.PublicCall&&f.Assembly is {} a&&a.Heard.Contains(p.Id)&&!a.Heard.Contains(q.Id))return a.Id;
        return 0;
    }
    void ReadAssemblyReport(Actor p,FieldLetter letter){
        foreach(var f in Funds)if(f.PublicCall&&f.Assembly is {} a&&a.Id==letter.Assembly&&a.Heard.Add(p.Id)){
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
    void ReviewFoundingCalls(){
        foreach(var f in Funds){
            var a=f.Assembly;
            if(a==null)continue;
            if(Get(a.Host) is not {} host||host.End<=Tick||!f.Founders.Contains(host.Id)||f.Short<=0){
                EndAssembly(f,false);continue;
            }
            if(!a.Open){
                if(!host.Moving&&host.Site==a.Site)OpenAssembly(f,host);
                else if(!host.Moving||host.Focus!=a.Site)EndAssembly(f,false);
                continue;
            }
            if(!PresentHost(a,host)){EndAssembly(f,false);continue;}
            foreach(var (id,spot) in a.Travellers.ToArray())
                if(Get(id) is not {Moving:true} p||p.Focus!=spot)a.Travellers.Remove(id);
            ObserveAssembly(a);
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
            if(Chance(Math.Clamp(urge*Math.Pow(2,(50-patience)/30),.25,88)))EndAssembly(f,true);
        }
    }
}
