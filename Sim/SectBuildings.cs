using System.Text.Json.Serialization;

namespace WenXian.Sim;

public enum Hall { Main, Store, Forge, Alchemy, Library, Elder, Dorm }

public sealed record Building(Hall Kind,int Number,int X,int Y){
    public const int DormBeds=20;
    public List<int> Residents=new();
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int WarDamage;
    [JsonIgnore] public int Beds=>Kind switch{Hall.Dorm=>DormBeds,Hall.Elder=>1,_=>0};
    [JsonIgnore] public string Title=>Sect.Title(Kind)+(Beds>0?" · "+Lore.CN(Number):"");
    // The same land cell anchors the picture, the door, and the housing simulation.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool Shallow {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int OffsetX {get;init;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int OffsetY {get;init;}
    [JsonIgnore] public (int x,int y) Anchor=>Shallow&&Sect.ShallowAnchor(Kind,Number) is {} wing?wing:
        (X,Y)==Sect.Plot(Kind,Number)?Sect.Layout(Kind,Number):(32*(X-Y)+OffsetX,16*(X+Y)+OffsetY);
    public int Cell(Region m,int site){
        int c=m.Center(site),x=c%m.Width+X,y=c/m.Width+Y;
        return (uint)x<m.Width&&(uint)y<m.Height?x+y*m.Width:-1;
    }
}

public sealed partial class Sect {
    public const int ElderLimit=4;
    public const int Styles=3,Tones=10,Looks=Styles*Tones;
    // Stable, zero-based catalogue index. One choice belongs to the entire sect.
    public int Appearance {get;init;}=-1;
    public List<Building> Buildings=new();
    public int Progress;
    public long Started;
    public static string Title(Hall kind)=>kind switch{
        Hall.Main=>"宗门大殿",Hall.Store=>"库房",Hall.Forge=>"炼器房",Hall.Alchemy=>"炼丹房",
        Hall.Library=>"藏书阁",Hall.Elder=>"长老房",Hall.Dorm=>"弟子房",_=>throw new ArgumentOutOfRangeException()
    };
    public int Count(Hall kind)=>Buildings.Count(b=>b.Kind==kind);
    public bool Has(Hall kind){
        foreach(var b in Buildings)if(b.Kind==kind)return true;
        return false;
    }
    public int Used(Hall kind)=>Buildings.Where(b=>b.Kind==kind).Sum(b=>b.Residents.Count);
    public Building? Vacancy(Hall kind)=>Buildings.Find(b=>b.Kind==kind&&b.Residents.Count<b.Beds);

    // The store is delivered with the main hall, never a second construction job.
    static readonly Hall[] plan=[Hall.Main,Hall.Store,Hall.Dorm,Hall.Alchemy,Hall.Forge,Hall.Library,
        Hall.Elder,Hall.Dorm,Hall.Elder,Hall.Dorm,Hall.Elder,Hall.Dorm,Hall.Elder,Hall.Dorm,Hall.Dorm];
    public static Hall NextKind(int i)=>i<plan.Length?plan[i]:Hall.Dorm;
    [JsonIgnore] internal Hall? NextLegacyBuilding=>Buildings.Count<plan.Length||Vacancy(Hall.Dorm)==null?NextKind(Buildings.Count):null;

    // Screen-plane coordinates before zoom. Extra dorms extend the two outer wings.
    public static (int x,int y) Layout(Hall kind,int number){
        int side=number%2==1?-1:1;
        if(kind==Hall.Dorm){
            int tier=(number-1)/6;
            var (x,y)=((number-1)/2%3) switch{0=>(117,164),1=>(219,135),_=>(303,87)};
            return (side*x,y+96*tier);
        }
        return kind switch{
            Hall.Main=>(0,0),Hall.Store=>(149,-27),Hall.Library=>(-149,-27),
            Hall.Forge=>(-138,52),Hall.Alchemy=>(138,52),
            Hall.Elder=>number<3?(side*260,-54):(side*272,20),
            _=>throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }
    public static (int x,int y) Plot(Hall kind,int number){
        var (x,y)=Layout(kind,number);
        return ((int)Math.Floor((x+2*y+32)/64d),(int)Math.Floor((2*y-x+32)/64d));
    }
    // On shallow sites with land on both sides, stagger the wings instead
    // of progressively filling the blind spot behind the main hall.
    internal static (int x,int y)? ShallowAnchor(Hall kind,int number){
        int side=number%2==1?-1:1;
        return kind switch{
            Hall.Store=>(222,-32),Hall.Library=>(-222,-32),
            Hall.Alchemy=>(128,-64),Hall.Forge=>(-128,-64),
            Hall.Dorm when number<=2=>(161*side,-4),
            Hall.Dorm when number<=4=>(118*side,80),
            Hall.Dorm when number<=6=>(186*side,50),
            Hall.Elder when number<=2=>(56*side,107),
            Hall.Elder when number<=4=>(56*side,-107),
            _=>null
        };
    }
    static (int x,int y)? ShallowPlot(Hall kind,int number){
        if(ShallowAnchor(kind,number) is not {} anchor)return null;
        var (x,y)=anchor;
        return ((int)Math.Floor((x+2*y+32)/64d),(int)Math.Floor((2*y-x+32)/64d));
    }
    public Building? Survey(Region m,Hall kind,HashSet<int>? blocked=null){
        int n=1;while(Buildings.Any(b=>b.Kind==kind&&b.Number==n))n++;
        var (u,v)=Plot(kind,n);
        if(kind==Hall.Main&&!m.Wild)return new(kind,n,u,v);
        int c=m.Center(Site);
        int radius=Math.Max(10,3+(int)Math.Ceiling(Math.Sqrt(Buildings.Count)*2));
        if(kind is Hall.Dorm or Hall.Elder)radius=Math.Max(radius,SquareRadius);
        int extent=Math.Max(radius,Math.Max(Math.Abs(u),Math.Abs(v)));
        var banks=kind==Hall.Main?null:PlanBanks(m,extent);
        bool BlocksLanding(Building b)=>banks?.Blocks(b.Cell(m,Site),CourtPlinth.Wide(Appearance,b))==true;
        var reserved=Buildings.Select(b=>CourtPlinth.Reserve(Appearance,b)).ToArray();
        var fixedWings=Buildings.Where(b=>b.Kind!=Hall.Main&&(b.X,b.Y)==Plot(b.Kind,b.Number))
            .Select(b=>CourtPlinth.InCourt(Appearance,b)).ToArray();
        bool Available(Building candidate){
            var pad=CourtPlinth.Reserve(Appearance,candidate);
            foreach(var other in reserved)if(!pad.Clears(other,3))return false;
            foreach(var wing in fixedWings)if(!pad.Clears(wing,3))return false;
            return true;
        }
        bool Local(int x,int y)=>(uint)(c%m.Width+x)<m.Width&&InYard(m,c+x+y*m.Width)&&!m.OccupiedPlots.Contains(c+x+y*m.Width)&&blocked?.Contains(c+x+y*m.Width)!=true;
        if(m.Wild&&ShallowPlot(kind,n) is {} wing&&Local(wing.x,wing.y)){
            var staggered=new Building(kind,n,wing.x,wing.y){Shallow=true};
            bool Dry((int x,int y) q)=>(uint)(c%m.Width+q.x)<m.Width&&InYard(m,c+q.x+q.y*m.Width);
            if(!Dry(Plot(Hall.Dorm,1))&&!Dry(Plot(Hall.Dorm,2))&&
               Dry((4,2))&&Dry((2,4))&&Dry((2,-4))&&Dry((-4,2))&&
               Buildings.All(b=>b.Kind==Hall.Main||b.Shallow)&&Available(staggered)&&!BlocksLanding(staggered))
                return staggered;
        }
        // Keep all approved positions on open land. An earlier displaced building may
        // already occupy that space, in which case search for a nearby clear plot.
        if(Local(u,v)&&Buildings.All(b=>(b.X,b.Y)==Plot(b.Kind,b.Number))&&!BlocksLanding(new(kind,n,u,v)))return new(kind,n,u,v);
        int best=int.MaxValue;Building? plot=null;
        void Consider(Building proposed,int score){
            var (px,py)=proposed.Anchor;
            if(Math.Abs(px)<91&&py>0&&py<218){
                var (cx,cy)=m.Point(c);
                if(py<185||InYard(m,m.CellAt(cx,cy+125)))score+=220;
            }
            foreach(var b in Buildings){
                if(b.X==proposed.X&&b.Y==proposed.Y)return;
                var (bx,by)=b.Anchor;
                int dx=Math.Abs(px-bx),dy=Math.Abs(py-by);
                int width=b.Kind==Hall.Main?135:97;
                if(dx<width&&dy<70)score+=10+(width-dx)*(70-dy)/4;
                // A displaced plot can clear the walls yet disappear under
                // the roof in front of it. Protect both doors when surveying
                // either side of an existing row. A tight island can still
                // use the least obstructed site at the normal building scale.
                var front=py>=by?kind:b.Kind;
                int across=front==Hall.Main?104:front==Hall.Dorm?((py>=by?n:b.Number)-1)/2%3==2?54:46:44;
                int depth=front switch{
                    Hall.Main=>144,Hall.Library=>108,Hall.Elder or Hall.Forge or Hall.Alchemy=>94,_=>60
                };
                if(dx<across&&dy<depth)score+=900+(across-dx)*(depth-dy);
                if(b.Kind==Hall.Main&&dx<77&&py is >-140 and <75)score+=12000;
                if(dy<34&&dx+2*dy<(b.Kind==Hall.Main?123:80))score+=30000;
                if(dx<width-16&&dy<36)score+=1800;
                if(score>=best)return;
            }
            if(!Available(proposed))return;
            if(BlocksLanding(proposed))score+=3000;
            if(score>=best)return;
            best=score;plot=proposed;
        }
        for(int x=-radius;x<=radius;x++)for(int y=-radius;y<=radius;y++){
            if(!Local(x,y))continue;
            int score=(x-u)*(x-u)+(y-v)*(y-v);
            if(score<best)Consider(new(kind,n,x,y),score);
            if(best==0)return plot;
        }
        if(!m.Wild||plot!=null&&(banks==null||best<900))return plot;
        // At the end of a narrow strip a centre can be too close to an
        // existing sill even when the outer half of its cell is clear.
        // Stay inside the same diamond, with room for a foot at the door.
        ReadOnlySpan<(int dx,int dy)> offsets=[(18,0),(-18,0),(0,-9),(0,9),
            (14,7),(-14,7),(14,-7),(-14,-7),(28,0),(-28,0),(0,-14),(0,14)];
        for(int x=-radius;x<=radius;x++)for(int y=-radius;y<=radius;y++){
            if((x,y)==(u,v)||!Local(x,y))continue;
            int score=(x-u)*(x-u)+(y-v)*(y-v);
            if(score>=best)continue;
            foreach(var (dx,dy) in offsets){
                Consider(new(kind,n,x,y){OffsetX=dx,OffsetY=dy},score+60);
            }
        }
        return plot;
    }
}

public sealed partial class World {
    [JsonIgnore] public int ConstructionRevision;
    // Keep the global revision for UI deadlines and bulk terrain edits.
    // A known single-map change only invalidates that map's houses, trees
    // and passage bins. Unknown edits always fall back to a global rebuild.
    readonly record struct LayoutStamp(int Revision,int Courts,int Homes);
    // A tent affects only walls. A foundation or a cave upgrade also
    // changes the clearing, but does not move a permanent entrance.
    enum LayoutLayer { Walls,Ground,Doors }
    (LayoutStamp Walls,LayoutStamp Ground,LayoutStamp Doors)[] localLayouts=[];
    LayoutStamp lastLayout;
    LayoutStamp LayoutAt(int map,LayoutLayer layer=LayoutLayer.Walls){
        var current=new LayoutStamp(ConstructionRevision,Sects.Count,Caves.Count);
        if(localLayouts.Length!=Maps.Length||lastLayout!=current)return current;
        ref readonly var local=ref localLayouts[map];
        return layer switch {LayoutLayer.Doors=>local.Doors,LayoutLayer.Ground=>local.Ground,_=>local.Walls};
    }
    // Recheck only maps where clearing a plot or moving a market can
    // expose a trunk. An unlocalized edit advances every layout stamp.
    bool NeedsFootProtection(int map,int before)=>LayoutAt(map).Revision>before||(changedMarkets&(1<<map))!=0;
    void StructureChanged(int map,int addedCourts=0,int addedHomes=0,LayoutLayer through=LayoutLayer.Doors){
        var before=new LayoutStamp(ConstructionRevision,Sects.Count-addedCourts,Caves.Count-addedHomes);
        if(localLayouts.Length!=Maps.Length||lastLayout!=before){
            if(localLayouts.Length!=Maps.Length)localLayouts=new (LayoutStamp,LayoutStamp,LayoutStamp)[Maps.Length];
            Array.Fill(localLayouts,(before,before,before));
        }
        lastLayout=new(++ConstructionRevision,Sects.Count,Caves.Count);
        ref var local=ref localLayouts[map];
        local.Walls=lastLayout;
        if(through!=LayoutLayer.Walls)local.Ground=lastLayout;
        if(through==LayoutLayer.Doors)local.Doors=lastLayout;
    }
    void SectMonth(){
        if(Sects.Count==0)return;
        // A commissioned builder may start a journey while another court
        // is choosing a plot. Never share the snapshot outside this loop.
        surveyingPlots=Wild&&People.Count>=2048&&Sects.Count>=8;
        try{DevelopCourts();}
        finally{activity.PlotEdits=null;surveyingPlots=false;}
    }
    void DevelopCourts(){
        foreach(var s in Sects.Values){
            if(s.WildCourt){
                if(s.Leader==0)ElectSuccessor(s);
                ExpandHouse(s);FillDirect(s);
                CourtAlchemy(s);AssignCourtGathering(s);
                continue;
            }
            if(s.Leader==0||s.NextLegacyBuilding is not {} kind||Tick-s.Started<Month)continue;
            if(++s.Progress<I("buildMonths"))continue;
            var m=Maps[Area[s.Site]];
            if(s.Survey(m,kind) is not {} b){s.Progress=I("buildMonths");continue;}
            s.Buildings.Add(b);
            if(kind==Hall.Main){
                if(s.Survey(m,Hall.Store) is not {} store){
                    s.Buildings.RemoveAt(0);s.Progress=I("buildMonths");continue;
                }
                s.Buildings.Add(store);
            }
            StructureChanged(Area[s.Site]);
            s.Progress=0;s.Started=Tick;
        }
        // A personal apprenticeship and a place to live are distinct.
        // Only present apprentices join, and a full house leaves others waiting.
        foreach(var p in People){
            if(IsPossessed(p)||p.Teacher==0||members.ContainsKey(p.Id)||!members.TryGetValue(p.Teacher,out var teacher)||
                !AtSect(p,teacher.sect)||!Free(p))continue;
            if(!Wild||Recruit(teacher.sect,p))Admit(teacher.sect,p);
        }
    }
    bool WalkHome(Actor p){
        if(Wild)return false;
        if(p.Site!=p.Home||p.Plan!=null||!Free(p)||p.Mind.Guided||MemberOf(p) is not {} s||!s.Has(Hall.Main))return false;
        var m=Maps[Area[s.Site]];
        var (x,y)=LodgingOrSpot(p,s.Site);
        int start=m.CellAt(p.X,p.Y),end=m.CellAt(x,y);
        if(start==end)return false;
        var path=landSearch.Find(m,start,end,WalkingStyle(p),512);
        if(path==null)return false;
        FollowField(p,s.Site,x,y,path,Work.Lodge,"回"+s.Name+"的"+Lodging(p)+"歇息");
        return true;
    }
    (double x,double y) LodgingOrSpot(Actor p,int site){
        if(Wild||!members.TryGetValue(p.Id,out var entry)||entry.sect.Site!=site)return Spot(site);
        var b=entry.room??entry.sect.Buildings.FirstOrDefault();
        if(b==null)return Spot(site);
        var t=Sites[site];
        int seat=b.Residents.IndexOf(p.Id);
        var m=Maps[Area[site]];
        var (x,y)=b.Anchor;
        int px=t.X+x-8+Math.Max(0,seat)%5*4,py=t.Y+y+5+Math.Max(0,seat)/5;
        return m.CellAt(px,py)==b.Cell(m,site)?(px,py):(t.X+x,t.Y+y);
    }
}
