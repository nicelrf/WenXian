using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed class Construction(Building plot,int duration,int materials,int wage) {
    public Building Plot=plot;
    public int Duration=duration,Materials=materials,Wage=wage;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Timber;
    public int Builder,Done,Received,Paid,Patron,Advance;
    public double X,Y;
    public bool Funded;
    [JsonIgnore] public int Stage=>Math.Min(5,6*Done/Duration);
    [JsonIgnore] public int Percent=>100*Done/Duration;
    [JsonIgnore] public string Phase=>Stage switch{0=>"放线",1=>"筑台",2=>"立柱",3=>"上梁",4=>"砌墙",_=>"覆瓦"};
    // Cumulative rounding keeps a change of builder from creating a second wage.
    public int Portion(int ticks)=>(int)((long)Wage*ticks/Duration);
    [JsonIgnore] public int Remaining=>Wage-Portion(Done);
}

public sealed partial class Sect {
    // Actual earnings, including any portion advanced by the chief. Keep
    // separate from both escrow and workshop wages charged to the treasury.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long ConstructionPaid;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Construction? SiteWork;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public string? BuildWait;
    // Only the mountain steps and bridge spans actually added to reach a job.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SortedSet<int>? WorkSteps;
    // Only physical obstacles include the worksite. No beds, workshops or stores until handover.
    [JsonIgnore] public IEnumerable<Building> Footprints=>SiteWork is {} w?Buildings.Append(w.Plot):Buildings;
}

public sealed partial class World {
    const string NoConstructionPlot="等待空地";
    static bool Facility(Hall kind)=>kind is Hall.Alchemy or Hall.Forge or Hall.Library;
    internal Hall? MissingFacility(Sect s){
        if(!s.Has(Hall.Alchemy))return Hall.Alchemy;
        if(!s.Has(Hall.Forge))return Hall.Forge;
        return s.Has(Hall.Library)?null:Hall.Library;
    }
    long FacilityBudget(Sect s)=>s.Stones-CourtObligations(s)-(s.Broken?I("expandCost"):0);
    static int TimberDiscount(Sect s,int fee)=>(int)Math.Min(s.Stock.Timber,fee/(2*TimberValue))*TimberValue;
    public Hall? NextConstruction(Sect s){
        if(s.SiteWork is {} job)return job.Plot.Kind;
        if(s.Leader==0)return null;
        if(!s.WildCourt)return s.NextLegacyBuilding;
        if(RequiredConstruction(s) is {} needed)return needed;

        int materials=I("expandCost");
        int cost=materials-TimberDiscount(s,materials)+(s.Roster.Count>1?I("buildWage"):0);
        return MissingFacility(s) is {} kind&&FacilityBudget(s)>=cost?kind:null;
    }

    Hall? RequiredConstruction(Sect s){
        if(!s.Has(Hall.Main))return Hall.Main;
        if(!s.Has(Hall.Store))return Hall.Store;

        int elderRooms=s.Count(Hall.Elder);
        if(s.Elders.Count>elderRooms)return Hall.Elder;
        if(s.Vacancy(Hall.Dorm)==null)return Hall.Dorm;
        // Founding elders have a claim to quarters. Open further posts only
        // when there are enough disciples and someone qualified to fill one.
        if(elderRooms<Sect.ElderLimit&&s.Vacancy(Hall.Elder)==null&&
            s.Disciples>=(elderRooms+1)*Building.DormBeds&&s.Buildings.Any(b=>b.Kind==Hall.Dorm&&
                b.Residents.Any(id=>!s.Elders.Contains(id)&&Get(id) is {Rank:>=1} p&&p.End>Tick)))return Hall.Elder;

        return null;
    }

    // The crew works on the reserved foundation. It is not yet habitable.
    // Keep the exterior approach for entry, departure and wage validation.
    Interior? WorksiteAt(Actor p){
        if(p.Act==Work.Construct&&!p.Moving&&p.Encounter==null&&MemberOf(p) is {} court&&
            court.SiteWork is {} job&&job.Builder==p.Id&&InPassage(Area[p.Site],p.X,p.Y))return new(court.Site,job.Plot);
        return null;
    }
    bool ReadyToBuild(Actor p,int map)=>!IsPossessed(p)&&p.End>Tick&&Free(p)&&p.Act is Work.Rest or Work.Meditate&&
        p.Plan==null&&p.Party==null&&!InCampaign(p)&&!p.Mind.Guided&&!p.Refining&&!AtBench(p)&&MemberOf(p)?.Orders.ContainsKey(p.Id)!=true&&p.TaskMine<0&&p.Cargo.Count==0&&p.GatherLoad is not {Retry:0}&&!p.Guard&&
        p.Alert==null&&p.RescueBank<0&&p.WarReturn==0&&!OutdoorPost(p)&&OnMap(p)==map;

    // A reachable point just outside the front steps. The path is computed with
    // the new footprint already solid, including its diagonal approach segment.
    int[]? SitePath(Sect s,Construction job,Actor p){
        var town=Sites[s.Site];var (dx,dy)=job.Plot.Anchor;
        int map=Area[s.Site],x=town.X+dx,y=town.Y+dy;
        var m=Maps[map];var grid=Houses(map)!;
        int start=DepartureCell(p,m,grid,m.CellAt(p.X,p.Y));
        if(start<0||!m.Land(start))return null;
        int side=dx>0?-1:1;
        int front=job.Plot.Kind==Hall.Main?17:12;
        // On an island or a mountain stair, the space in front of the
        // door can end at the water. Try the landing and side walls too.
        ReadOnlySpan<(int,int)> positions=[(14,front),(-14,front),(0,front+5),(28,front+6),(-28,front+6),
            (0,28),(40,5),(-40,5),(0,10),(15,6),(-15,6),(8,7),(-8,7),(15,2),(-15,2),
            (32,0),(-32,0),(42,-8),(-42,-8),(48,8),(-48,8),(32,-16),(-32,-16),
            (20,22),(-20,22),(0,32),(0,7),(0,4),(0,1)];
        Span<int> missed=stackalloc int[positions.Length];
        int count=0;
        foreach(var (u,v) in positions){
            int px=x+u*side,py=y+v,cell=m.CellAt(px,py);
            if(!m.Land(cell)||!GroundClear(map,px,py,px,py))continue;
            int end=grid.Approach(m,cell,px,py,true);
            if(end<0||!m.Land(end))continue;
            end=grid.WalkLink(m,end,px,py);
            var pt=m.Point(end);
            if(!GroundClear(map,pt.X,pt.Y,px,py)||!m.ClearPatch(cell,end))continue;
            if(missed[..count].Contains(end)||!m.Connected(start,end))continue;
            if(start==end&&(!m.ClearPatch(m.CellAt(p.X,p.Y),cell)||!GroundClear(map,p.X,p.Y,px,py)))continue;
            int[]? path=start==end?[start]:landSearch.Find(m,start,end,0,int.MaxValue,grid);
            if(path==null||path.Length==0||!grid.Clear(m,path,p.X,p.Y)){missed[count++]=end;continue;}
            job.X=px;job.Y=py;return path;
        }
        return null;
    }
    // Ordinary walking failed. Survey a narrow approach inside the sect's
    // own land. A new bridge is a last resort and costs the usual repair fee.
    // Nothing is added to the map until a worker and the funding are secured.
    int[]? WorkApproach(Sect s,Construction job,Actor p){
        int map=Area[s.Site];var m=Maps[map];var grid=Houses(map)!;
        int start=DepartureCell(p,m,grid,m.CellAt(p.X,p.Y));
        if(!m.Land(start)||!s.Land.Contains(start))return null;
        var startAt=m.Point(start);
        if(!GroundClear(map,p.X,p.Y,startAt.X,startAt.Y))return null;
        var (dx,dy)=job.Plot.Anchor;var t=Sites[s.Site];
        var prev=new Dictionary<int,int>{{start,-1}};
        var open=new PriorityQueue<int,(int cost,int order)>();open.Enqueue(start,(0,0));
        var banks=s.PlanBanks(m);
        var pads=s.Footprints.Select(b=>CourtPlinth.Wide(s.Appearance,b)).ToArray();
        var distance=new Dictionary<int,int>{{start,0}};
        bool ClearEnd(int cell){
            var (x,y)=m.Point(cell);
            foreach(var pad in pads)if(pad.Clearance(x-t.X,y-t.Y)<Sect.BridgePlan.FootRoom)return false;
            return true;
        }
        int best=-1,score=int.MaxValue;
        while(open.TryDequeue(out int c,out var key)&&key.cost<score){
            if(key.cost!=distance[c])continue;
            var pt=m.Point(c);
            int x=pt.X-t.X-dx,y=pt.Y-t.Y-dy;
            if(m.Cells[c]!=0&&y>=-16&&Math.Abs(x)<=56&&Math.Abs(y)<=32&&x*x+4*y*y<=64*64){
                int n=key.cost+Math.Abs(x)/4+Math.Abs(y-12)+(y<0?30:0);
                if(n<score){score=n;best=c;}
            }
            int mask=grid.BlockedMask(m,c);
            for(int d=0;d<4;d++){
                int k=m.Adjacent(c,d);
                if((mask&(1<<d))!=0||k<0||!s.Land.Contains(k))continue;
                if(m.Cells[k]==3&&m.Addresses.TryGetValue(k,out int id)&&(Caves.ContainsKey(id)||Mines.ContainsKey(id)))continue;
                int step=m.Land(k)?1:m.Cells[k]==3?7:banks!=null&&!banks.Deck.Contains(k)?180:120;
                // Cost depends on the edge here. A later approach to this
                // cell may have a clear landing at a neighbouring door.
                if((m.Cells[c]==0)!=(m.Cells[k]==0)){
                    int water=m.Cells[c]==0?c:k,bank=water==c?k:c;
                    // A single wet step under the hall's own stone apron
                    // is part of that apron, not a distant river crossing.
                    if(!m.Land(water)&&m.DistanceSquared(m.Center(s.Site),water)>1&&!ClearEnd(bank))step+=210;
                }
                int cost=key.cost+step;
                if(distance.TryGetValue(k,out int old)&&old<=cost)continue;
                distance[k]=cost;prev[k]=c;
                open.Enqueue(k,(cost,prev.Count));
            }
        }
        if(best<0)return null;
        (job.X,job.Y)=m.Point(best);
        var path=new List<int>();
        for(int k=best;k>=0;k=prev[k])path.Add(k);
        path.Reverse();return path.ToArray();
    }
    void ExpandHouse(Sect s,HashSet<int>? blocked=null){
        if(s.Leader==0||s.SiteWork is {Builder:>0}||Tick==s.Started)return;
        s.BuildWait=null;
        if(NextConstruction(s) is not {} kind||Get(s.Leader) is not {} head)return;
        int map=Area[s.Site];var m=Maps[map];
        bool fresh=s.SiteWork==null;
        int materials=fresh?I(kind==Hall.Main?"hallCost":"expandCost"):0;
        int timberLimit=materials/(2*TimberValue);
        int wage=s.SiteWork?.Remaining??I("buildWage");
        if(materials-timberLimit*TimberValue>s.Stones+head.Available){s.BuildWait="材料费不足";return;}
        var plot=s.SiteWork?.Plot??s.Survey(m,kind,blocked);
        if(plot==null){s.BuildWait=NoConstructionPlot;return;}
        if(fresh&&!PlotFree(s,plot)){s.BuildWait="地基有人经过";return;}
        var job=s.SiteWork??new Construction(plot,I("buildMonths")*Month,materials,wage);
        if(job.Done==job.Duration){HandOverWorks(s,job);return;}
        var town=Sites[s.Site];var (dx,dy)=plot.Anchor;
        // Leave the last local reserves on watch while the main force is away.
        // Surplus workers and non-combatants can still build during a campaign.
        var war=WarOf(s);
        int keep=war==null||war.Column(s.Id)!=null?0:war.ReliefLimit-(war.Attacker==s.Id?war.AlarmA:war.AlarmB).Relief.Count;
        bool watch=war!=null&&keep>0&&s.Roster.Select(Get).OfType<Actor>().Count(p=>ReadyReserve(war,p))<=keep;
        var workers=s.Roster.Select(Get).OfType<Actor>().Where(p=>ReadyToBuild(p,map)&&(p==head||p.Stones<=int.MaxValue-wage)&&(!watch||!ReadyReserve(war!,p)))
            .OrderBy(p=>timberLimit>s.Stock.Timber&&p.Bag.Timber>0?0:1)
            .ThenBy(p=>p.Id==s.Leader?2:s.Elders.Contains(p.Id)?1:0)
            .ThenBy(p=>LengthOf(p.X-town.X-dx,p.Y-town.Y-dy)).ThenBy(p=>p.Id).ToArray();
        s.BuildWait="等待门人得闲";
        if(timberLimit>0&&s.Stock.Timber==0&&!workers.Any(p=>p.Bag.Timber>0)){
            bool logging=s.Roster.Select(Get).OfType<Actor>().Any(p=>
                p.ProduceTrip?.Kind==ProduceKind.Timber||p.ProduceWork?.Kind==ProduceKind.Timber||
                p.GatherLoad is {Supply:<0,Count:>0,Retry:0} load&&load.Court==s.Id);
            if(!logging&&I("produceEffort")>0)foreach(var p in workers){
                if(p.GatherLoad!=null)continue;
                int fee=p==head?0:wage;
                int minimum=materials-Math.Min(timberLimit,TimberPerTree)*TimberValue;
                if(!CanFinance(s,minimum+fee,out _))continue;
                int here=ActualCell(p);
                if(here<0)continue;
                int tree=NearbyLoggingTree(map,here,Math.Min(10,ProduceRange(p)),here,sustainable:true);
                int court=s.Has(Hall.Store)&&!s.Declining?s.Id:0;
                if(tree>=0&&(court==0||CanReturnHarvest(s,p,tree))&&CutTreeForCourt(p,map,tree,court)==""){
                    if(court>0)LogCourt(s.Ledger,p.Name,"派工 · 为营建砍伐木料");
                    logging=true;break;
                }
            }
            if(logging){s.BuildWait="门人在林中备木料";return;}
        }
        bool unreachable=false;
        foreach(var p in workers){
            int fee=p==head?0:wage;
            int stored=(int)Math.Min(timberLimit,s.Stock.Timber);
            int carried=(int)Math.Min(timberLimit-stored,p.Bag.Timber);
            int bill=materials-(stored+carried)*TimberValue;
            // Do not bypass a disciple just because the leader would be cheaper.
            if(bill+fee>s.Stones+head.Available){s.BuildWait="营建款不足";break;}
            if(fresh&&s.SiteWork==null){
                s.SiteWork=job;m.OccupiedPlots.Add(plot.Cell(m,s.Site));StructureChanged(map,through:LayoutLayer.Ground);
                if(m.Cells[plot.Cell(m,s.Site)]==3)RebuildPaths(map);
            }
            var path=SitePath(s,job,p);
            bool approach=path==null;
            path??=WorkApproach(s,job,p);
            if(path==null){unreachable=true;s.BuildWait="工地道路受阻";continue;}
            int bridge=approach&&path.Any(c=>m.Cells[c]==0&&!m.Bridges.Contains(c))?I("expandCost"):0;
            if(fresh&&Facility(kind)&&bill+fee+bridge>FacilityBudget(s)){s.BuildWait="余款不足以营建并修路";break;}
            if(!CanFinance(s,bill+fee+bridge,out int extra)){s.BuildWait="等待宗主补款";break;}
            if(approach){
                foreach(int k in path)if(m.Cells[k] is 3 or 0)(s.WorkSteps??=[]).Add(k);
                StructureChanged(map,through:LayoutLayer.Ground);
                long repair=Math.Min(s.Stones,bridge);
                s.Stones-=repair;PostVault(s,-repair,"工地修桥开路");
            }
            // Buy materials once. Only escrow the unpaid share, including a
            // possible personal advance from the chief. No wage for the chief.
            if(fresh){
                s.Stock.Timber-=stored;p.Bag.Timber-=carried;
                job.Timber=stored+carried;job.Materials=bill;
                if(job.Timber>0)LogCourt(s.Ledger,p.Name,$"营建{plot.Title}投用木料 {job.Timber} 根");
            }
            long cost=Math.Min(s.Stones,bill);
            s.Stones-=cost;PostVault(s,-cost,"营建"+Sect.Title(kind)+"材料");
            job.Advance=Math.Min(fee,extra);job.Patron=job.Advance>0?head.Id:0;
            long reserve=fee-job.Advance;
            s.Stones-=reserve;PostVault(s,-reserve,Sect.Title(kind)+"预留工钱",p.Id);
            if(extra>0){head.Stones-=extra;RefreshOffers(head);}
            job.Builder=p.Id;job.Funded=p!=head;s.BuildWait=null;
            p.Journey=0;p.Focus=Locate(map,m.CellAt(job.X,job.Y));
            FollowField(p,p.Focus,job.X,job.Y,path,Work.Construct,"前往"+s.Name+"，营建"+plot.Title);
            if(fresh||approach)RebuildPaths(map);
            return;
        }
        if(!fresh||s.SiteWork==null)return;
        CancelSite(s);
        if(unreachable&&s.BuildWait=="工地道路受阻"){
            // Do not move a paid foundation or displace a passer-by.
            blocked??=[];
            blocked.Add(plot.Cell(m,s.Site));
            if(blocked.Count<6)ExpandHouse(s,blocked);
        }
    }
    void ArriveAtWorks(Actor p){
        if(MemberOf(p) is not {} s||s.SiteWork is not {} job||job.Builder!=p.Id||s.Leader==0||
           LengthOf(p.X-job.X,p.Y-job.Y)>20){
            Halt(p,"工地有变，暂歇待命");return;
        }
        var t=Sites[s.Site];var (dx,dy)=job.Plot.Anchor;
        p.Facing=Motion.Direction(t.X+dx-p.X,t.Y+dy-p.Y);
        p.Focus=0;p.Step=null;
        Set(p,Work.Construct,job.Duration-job.Done,"正在为"+s.Name+"营建"+job.Plot.Title);
    }
    void ReleaseBuilder(Sect s,Actor p){
        if(s.SiteWork is not {} job||job.Builder!=p.Id)return;
        job.Builder=0;
        if(job.Received>0){
            FactOf(p,Deed.Craft,$"为{s.Name}营建{job.Plot.Title}，领取工钱{job.Received}枚灵石",personal:true);
            job.Received=0;
        }
        // Unworked portions return to their original source, including when
        // the new chief was personally working here before succession.
        int left=job.Funded?job.Remaining:0;
        int back=Math.Min(job.Advance,left);
        if(back>0&&Get(job.Patron) is {} sponsor&&sponsor.End>Tick){
            back=Math.Min(back,int.MaxValue-sponsor.Stones);
            sponsor.Stones+=back;left-=back;RefreshOffers(sponsor);
        }
        job.Advance=job.Patron=0;job.Funded=false;
        if(left>0){s.Stones+=left;PostVault(s,left,"退回未做工钱",p.Id);}
    }
    void StandDown(Sect s,Actor p,bool deceased=false){
        ReleaseBuilder(s,p);
        if(deceased||p.Act!=Work.Construct)return;
        if(p.Moving&&!HaltOnRoad(p))return;
        Halt(p,"营建差事已毕，稍作休整");
    }
    void CancelSite(Sect s){
        if(s.SiteWork is not {} job)return;
        if(Get(job.Builder) is {} worker)StandDown(s,worker);
        var m=Maps[Area[s.Site]];
        m.OccupiedPlots.Remove(job.Plot.Cell(m,s.Site));s.SiteWork=null;
        StructureChanged(Area[s.Site],through:LayoutLayer.Ground);
        if(m.Cells[job.Plot.Cell(m,s.Site)]==3)RebuildPaths(Area[s.Site]);
    }
    void HandOverWorks(Sect s,Construction job){
        // A gate may become legal with this house. Its four posts were not
        // part of the original footprint and a walker may be between them.
        if(!HasGate(s)&&GateBases(s,job.Plot).Any(post=>!PlotFree(Area[s.Site],post))){
            s.BuildWait="等候山门通行";return;
        }
        s.SiteWork=null;s.BuildWait=null;
        CompleteHouse(s,job.Plot);
    }
    void BuildTick(){
        foreach(var s in Sects.Values){
            if(s.SiteWork is not {Builder:>0} job||Get(job.Builder) is not {} p)continue;
            if(p.End<=Tick)continue;
            if(p.Act!=Work.Construct||p.Encounter!=null||p.Water!=null||MemberOf(p)!=s||s.Leader==0||
                job.Funded==(p.Id==s.Leader)){StandDown(s,p);continue;}
            if(p.Moving)continue;
            if(LengthOf(p.X-job.X,p.Y-job.Y)>20){StandDown(s,p);continue;}
            int coin=job.Funded?job.Portion(job.Done+1)-job.Portion(job.Done):0;
            if(p.Stones>int.MaxValue-coin){StandDown(s,p);continue;}
            job.Done++;
            if(coin>0){job.Received+=coin;job.Paid+=coin;s.ConstructionPaid+=coin;p.Stones+=coin;}
            if(job.Done<job.Duration)continue;
            if(job.Plot.Kind==Hall.Main&&p.Id!=s.Leader)
                LifeEvent(p,Deed.Craft,$"负责营建{s.Name}复宗大殿，做完最后一道工序",
                    "重建大殿的活总算做完了，门中又有了议事的地方。");
            else if(!job.Funded&&job.Plot.Kind!=Hall.Main)
                FactOf(p,Deed.Craft,"亲自主持营建"+job.Plot.Title+"，落成后交付"+s.Name,personal:true);
            StandDown(s,p);HandOverWorks(s,job);
        }
    }
    void RestoreSite(Sect s,Region m){
        if(s.ConstructionPaid<0||s.SiteWork is {} site&&site.Paid>s.ConstructionPaid)
            throw new InvalidDataException("宗门营建工钱累计异常");
        if(s.WorkSteps?.Any(k=>(uint)k>=m.Cells.Length||!m.Steps.Contains(k)||m.OpenGround(k)||
            m.Cells[k]==0&&!m.Bridges.Contains(k))==true)throw new InvalidDataException("工地通路异常");
        if(s.SiteWork is not {} job)return;
        var b=job.Plot;
        if(b==null||!Enum.IsDefined(b.Kind)||b.Number<1||b.Residents is not {Count:0}||
            s.Buildings.Any(other=>other.Kind==b.Kind&&other.Number==b.Number)||
            !s.InYard(m,b.Cell(m,s.Site))||!m.OccupiedPlots.Add(b.Cell(m,s.Site))||
            job.Duration<Month||job.Duration>120*Month||job.Duration%Month!=0||job.Done<0||job.Done>job.Duration||
            job.Materials is <0 or >100000||job.Timber<0||job.Timber>job.Materials/TimberValue||
            job.Wage is <1 or >100000||job.Paid<0||job.Paid>job.Portion(job.Done)||
            job.Received<0||job.Received>job.Paid||job.Advance<0||job.Advance>job.Wage||
            job.Patron<0||job.Builder<0||(job.Patron>0)!=(job.Advance>0)||!double.IsFinite(job.X+job.Y)||
            Math.Abs(job.X-Sites[s.Site].X-b.Anchor.x)>56||Math.Abs(job.Y-Sites[s.Site].Y-b.Anchor.y)>32||
            (job.Builder==0?job.Funded||job.Advance!=0||job.Received!=0:
                s.Leader==0||job.Funded==(s.Leader==job.Builder)||job.Done==job.Duration||!s.Roster.Contains(job.Builder)||Get(job.Builder) is not {Act:Work.Construct} p||
                Area[p.Site]!=Area[s.Site]||(!p.Moving&&LengthOf(p.X-job.X,p.Y-job.Y)>20)||
                (p.Moving&&(p.ToX!=job.X||p.ToY!=job.Y))))throw new InvalidDataException("宗门工地、承建人或工钱异常");
    }
}
