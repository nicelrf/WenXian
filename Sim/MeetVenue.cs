using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class Region {
    // Public land is not a sect parcel. Rebuild it from the venue on load.
    [JsonIgnore] internal Parcels? MeetReserve;
}
public sealed partial class MeetWorld {
    // One complete arc of six courts is attached to the permanent venue.
    // Each additional twelve cells are the exact feet of another full arc.
    public List<int> SideSeats=[];
    [JsonIgnore] public int SeatRings=>Site<0?0:1+SideSeats.Count/World.MeetRingSeats;
    [JsonIgnore] public int SeatPairs=>SeatRings*World.MeetRingCourts;
    [JsonIgnore] public int OuterRadius=>SeatRings==0?0:World.GalleryRadius(SeatPairs*2-1);
    [JsonIgnore] public readonly List<MeetPlatform> Platforms=[];
    [JsonIgnore] internal readonly HashSet<int> Deck=[];
}
public readonly record struct MeetPlatform(int Berth,int X,int Y,(int X,int Y)[] Path);

public sealed partial class World {
    public const int MeetRadius=6;
    public const int MeetPlotLimit=MeetRadius*(MeetRadius+1);
    public const int MeetStageRadius=126;
    public const int MeetSteleOffset=-84;
    public const int MeetRingCourts=6,MeetRingSeats=MeetRingCourts*2;
    // Angles in units of one sixteenth turn. The two directions behind the
    // inscription are intentionally absent on every ring.
    static readonly (double X,double Y)[] GalleryAxes=
        new[]{9,15,7,1,5,3}.Select(i=>(Math.Cos(i*Math.PI/8),Math.Sin(i*Math.PI/8))).ToArray();
    static readonly (double X,double Y)[] GallerySpokes=
        new[]{8,0,8,0,6,2}.Select(i=>(Math.Cos(i*Math.PI/8),Math.Sin(i*Math.PI/8))).ToArray();
    internal static int GalleryRadius(int berth)=>256+128*(berth/MeetRingSeats);
    // Compute in the plane and squash the vertical coordinate only at the
    // very end. Rounding to cells here would deform both ring and tangent.
    (int X,int Y) GalleryFoot(int site,int berth,int radius,int tangent=0,bool spoke=false){
        var home=Sites[site];
        var axis=(spoke?GallerySpokes:GalleryAxes)[berth%MeetRingSeats/2];
        return (home.X+(int)Math.Round(radius*axis.X-tangent*axis.Y),
            home.Y+(int)Math.Round((radius*axis.Y+tangent*axis.X)*.5));
    }
    (int X,int Y) GallerySeat(int site,int berth,int inward=0)=>
        GalleryFoot(site,berth,GalleryRadius(berth)-inward,(berth&1)==0?-32:32);
    (int X,int Y) GalleryAisle(int site,int berth)=>
        GalleryFoot(site,berth,GalleryRadius(berth)-58,spoke:true);

    int MeetBerthFor(int site,int sect,int rank){
        var used=new HashSet<int>();
        foreach(var t in MeetTrips.Values){
            if(t.Site!=site||t.Back||t.Berth<0)continue;
            if(t.Sect==sect)return (t.Berth&~1)+rank;
            used.Add(t.Berth&~1);
        }
        int berth=0;
        while(used.Contains(berth))berth+=2;
        var meet=MeetAt(Area[site])!;
        if(berth>=2*meet.SeatPairs&&!ExtendMeetSeats(meet))return -1;
        return berth+rank;
    }

    bool SurveyMeetPair(MeetWorld meet,int first,HashSet<int> cells,out MeetPlatform? deck){
        int site=meet.Site,map=meet.Map;var m=Maps[map];int radius=GalleryRadius(first);
        var center=GalleryFoot(site,first,radius);
        var row=GalleryFoot(site,first,radius-50);
        var aisle=GalleryAisle(site,first);
        var inner=GalleryFoot(site,first,186,spoke:true);
        bool wet=false;deck=null;
        bool Trace((int X,int Y) a,(int X,int Y) b){
            int dx=b.X-a.X,dy=b.Y-a.Y;
            int steps=1+(Math.Abs(dx)+2*Math.Abs(dy))/6;
            for(int j=0;j<=steps;j++){
                int k=m.CellAt(a.X+(double)dx*j/steps,a.Y+(double)dy*j/steps);
                if((uint)k>=m.Cells.Length||m.Cells[k]==3)return false;
                if(m.Cells[k]==0)wet=true;
                if(!cells.Add(k)||m.MeetReserve!.Contains(k))continue;
                if(m.OccupiedPlots.Contains(k)||m.Cells[k]!=0&&!FairGround(map,k))return false;
            }
            return true;
        }
        var a=GallerySeat(site,first);var b=GallerySeat(site,first+1);
        var exitA=GallerySeat(site,first,50);var exitB=GallerySeat(site,first+1,50);
        if(!Trace(a,b)||!Trace(a,exitA)||!Trace(b,exitB)||!Trace(exitA,exitB)||
            !Trace(exitA,aisle)||!Trace(exitB,aisle)||!Trace(aisle,inner)||
            !Trace(center,row)||!Trace(row,aisle))return false;
        if(wet)deck=new(first,center.X,center.Y,[center,row,aisle,inner]);
        return true;
    }
    // Commit a whole ring at once, including empty paired places and every
    // traversed cell. A failed survey cannot leave a partially built ring.
    bool ExtendMeetSeats(MeetWorld meet,bool restoring=false){
        int site=meet.Site;var m=Maps[meet.Map];
        int start=2*meet.SeatPairs;
        var cells=new HashSet<int>();var decks=new List<MeetPlatform>();
        for(int j=0;j<MeetRingSeats;j+=2){
            if(!SurveyMeetPair(meet,start+j,cells,out var deck))return false;
            if(deck is {} bridge)decks.Add(bridge);
        }
        for(int j=0;j<MeetRingSeats;j++){
            var point=GallerySeat(site,start+j);
            meet.SideSeats.Add(m.CellAt(point.X,point.Y));
        }
        foreach(int k in cells){
            m.MeetReserve!.Add(k);m.OccupiedPlots.Add(k);
            if(m.Cells[k]==0)meet.Deck.Add(k);
        }
        meet.Platforms.AddRange(decks);
        if(!restoring)ConstructionRevision++;
        return true;
    }
    bool OnMeetDeck(Actor p,int cell)=>MeetTrips.TryGetValue(p.Id,out var t)&&MeetAt(t.Map) is {} m&&
        m.Site==t.Site&&m.Deck.Contains(cell);
    static void ClearMeetSeats(MeetWorld meet){
        meet.SideSeats.Clear();meet.Platforms.Clear();meet.Deck.Clear();
    }
    void WithdrawMeetPlatforms(MeetWorld meet){
        if(meet.SideSeats.Count==0||meet.Site<0)return;
        var m=Maps[meet.Map];int center=Cell(meet.Site);
        if(m.MeetReserve is {} slots){
            foreach(int k in slots.Where(k=>m.DistanceSquared(k,center)>MeetPlotLimit).ToArray()){
                slots.Remove(k);m.OccupiedPlots.Remove(k);
            }
        }
        ClearMeetSeats(meet);
        ConstructionRevision++;
    }
    public (int X,int Y) MeetCushion(int site,int berth){
        if(berth<0||!ValidSite(site)||MeetAt(Area[site]) is not {} m||m.Site!=site||berth>=2*m.SeatPairs)
            return (-1,-1);
        return GallerySeat(site,berth);
    }
    public bool TryMeetMirror(int site,int berth,out int mirrorBerth){
        mirrorBerth=-1;
        if(!ValidSite(site)||MeetAt(Area[site]) is not {} m||m.Site!=site||(uint)berth>=2*m.SeatPairs)return false;
        mirrorBerth=(berth&~1)^2;return true;
    }
    public (int X,int Y) MeetDock(int site,int person)=>
        MeetTrips.TryGetValue(person,out var t)&&t.Site==site&&!t.Back
            ?MeetCushion(site,t.Berth):(-1,-1);
    public (int X,int Y) MeetRowExit(int site,int person)=>
        MeetTrips.TryGetValue(person,out var t)&&t.Site==site&&t.Berth>=0
            ?GallerySeat(site,t.Berth,50):(-1,-1);
    public (int X,int Y) MeetAisle(int site,int person)=>
        MeetTrips.TryGetValue(person,out var t)&&t.Site==site&&t.Berth>=0
            ?GalleryAisle(site,t.Berth):(-1,-1);
    public bool OnMeetStage(int site,double x,double y){
        if(!ValidSite(site))return false;
        var t=Sites[site];
        double dx=x-t.X,dy=(y-t.Y)*2;
        return dx*dx+dy*dy<=MeetStageRadius*MeetStageRadius;
    }
    static HouseBase MeetStele(Region m,int cell){
        var p=m.Point(cell);
        return new(p.X,p.Y+MeetSteleOffset,34,15,0);
    }
    internal static bool MeetLand(Region m,int k){
        if(!m.OpenGround(k))return false;
        int col=k%m.Width,row=k/m.Width;
        if(col<MeetRadius||row<MeetRadius||col>=m.Width-MeetRadius||row>=m.Height-MeetRadius)return false;
        foreach(var (l,r) in TerrainBrush.Rows(m,k,MeetRadius))
            for(int i=l;i<=r;i++)if(!m.OpenGround(i))return false;
        return true;
    }
    // A survey never calls Locate. Moving the pointer cannot create addresses,
    // modify terrain or advance the world's random sequence.
    public string MeetSiteError(int map,int cell){
        if((uint)map>=Maps.Length||!Maps[map].Wild||IsGreatWild(map))return "仅可在本界人间陆地选址";
        var m=Maps[map];
        if(!MeetLand(m,cell))return "需一片连续的草地、林地或山谷，请避开水面、山峰与地图边界";
        foreach(var (l,r) in TerrainBrush.Rows(m,cell,MeetRadius))for(int k=l;k<=r;k++){
            if(m.OccupiedPlots.Contains(k)&&m.MeetReserve?.Contains(k)!=true)return "此处已有建筑或洞府";
            if(!FairGround(map,k))return "请在各宗领地之外选择一处公共空地";
        }
        foreach(var gate in HumanMountainGates)
            if(Area[gate]==map&&m.DistanceSquared(cell,Cell(gate))<=(MeetRadius+2)*(MeetRadius+2))return "请避开山界门和门前通道";
        foreach(var a in People)if(a.BuildingUntil>Tick&&Area[a.Site]==map&&m.DistanceSquared(cell,Cell(a.Site))<=MeetPlotLimit)
            return "此处正在开辟洞府";
        foreach(var v in MineCandidates(map,cell%m.Width,cell/m.Width,MeetRadius+2))if(v.Ore.Mouth>=0&&m.DistanceSquared(cell,Cell(v.Ore.Mouth))<=MeetPlotLimit)
            return "请避开矿口";
        if(!PlotFree(map,MeetStele(m,cell)))return "碑座与行人或在途路线重叠，请稍移会址";
        return "";
    }
    void ReserveMeetGround(Region m,int cell){
        var slots=m.MeetReserve=new();
        foreach(var (l,r) in TerrainBrush.Rows(m,cell,MeetRadius))for(int k=l;k<=r;k++){
            if(!m.OccupiedPlots.Add(k))throw new InvalidDataException("大会会址与其他建筑重叠");
            slots.Add(k);
        }
    }
    static void ReleaseMeetGround(Region m){
        if(m.MeetReserve==null)return;
        foreach(int k in m.MeetReserve)m.OccupiedPlots.Remove(k);
        m.MeetReserve=null;
    }
    void BuildMeetSite(MeetWorld meet,int cell){
        var m=Maps[meet.Map];
        ReleaseMeetGround(m);
        ClearMeetSeats(meet);
        meet.Site=Locate(meet.Map,cell);
        meet.ProposedCell=-1;
        ReserveMeetGround(m,cell);
        ConstructionRevision++;
        ProtectFeet(meet.Map);
    }
    public string PlaceMeetSite(int map,int cell){
        string problem=MeetSiteError(map,cell);
        if(problem!="")return problem;
        var meet=EnsureMeet(map);
        if(meet.Announced&&meet.Site>=0)
            meet.ProposedCell=cell==Cell(meet.Site)?-1:cell;
        else BuildMeetSite(meet,cell);
        return "";
    }
    internal bool EnsureMeetSite(MeetWorld meet){
        int map=meet.Map;
        if((uint)map>=Maps.Length||!Maps[map].Wild||IsGreatWild(map))return false;
        if(meet.Site>=0)return true;
        var m=Maps[map];
        if(meet.ProposedCell>=0)MoveMeetSite(meet);
        if(meet.Site>=0)return true;
        long sx=0,sy=0;int n=0;
        foreach(var s in Sects.Values)if(Area[s.Site]==map){
            int c=Cell(s.Site);sx+=c%m.Width;sy+=c/m.Width;n++;
        }
        int x=n>0?(int)(sx/n):m.Width/2,y=n>0?(int)(sy/n):m.Height/2;
        // An outward sweep around the participants' centroid. Reject water and
        // mountain edges first. No allocation proportional to the map area.
        bool Survey(int col,int row){
            if(col<MeetRadius||row<MeetRadius||col>=m.Width-MeetRadius||row>=m.Height-MeetRadius)return false;
            int k=row*m.Width+col;
            if(!m.OpenGround(k)||!m.OpenGround(k-MeetRadius)||!m.OpenGround(k+MeetRadius)||
               !m.OpenGround(k-MeetRadius*m.Width)||!m.OpenGround(k+MeetRadius*m.Width)||
               m.OccupiedPlots.Contains(k)||!FairGround(map,k)||MeetSiteError(map,k)!="")return false;
            BuildMeetSite(meet,k);return true;
        }
        if(Survey(x,y))return true;
        int limit=Math.Max(Math.Max(x,m.Width-x-1),Math.Max(y,m.Height-y-1));
        for(int r=1;r<=limit;r++){
            for(int i=-r;i<r;i++)if(Survey(x+i,y-r)||Survey(x-i,y+r)||Survey(x+r,y+i)||Survey(x-r,y-i))return true;
        }
        return false;
    }
    internal void MoveMeetSite(MeetWorld meet){
        int k=meet.ProposedCell;
        if(k<0)return;
        meet.ProposedCell=-1;
        string issue=MeetSiteError(meet.Map,k);
        if(issue=="")BuildMeetSite(meet,k);
        else{
            string next=meet.Site>=0?"仍沿用原址":"下届另择新址";
            string notice="拟迁会址已不可用，"+next+"。"+issue;
            meet.NewsAt=Tick;meet.News+="　"+notice;
            if(meet.Site>=0)RememberEvent(meet.Site,notice,"宗门",category:"斗法大会");
        }
    }
    void MeetTerrainChanged(int map,Region m){
        if(MeetAt(map) is not {Site:>=0} meet||MeetLand(m,Cell(meet.Site))&&
            m.MeetReserve!.All(k=>m.OpenGround(k)||meet.Deck.Contains(k)&&m.Cells[k]==0))return;
        if(meet.Announced)MeetSiteLost(meet);
        ReleaseMeetGround(m);
        ClearMeetSeats(meet);
        meet.Site=-1;
        ConstructionRevision++;
        MoveMeetSite(meet);
    }
    internal void RestoreMeetSites(){
        foreach(var meet in Meets){
            if((uint)meet.Map>=Maps.Length||IsGreatWild(meet.Map)||meet.ProposedCell< -1||meet.ProposedCell>=Maps[meet.Map].Cells.Length)
                throw new InvalidDataException("大会所属小世界或拟迁址无效");
            if(meet.SideSeats==null||meet.SideSeats.Count%MeetRingSeats!=0||meet.Site==-1&&meet.SideSeats.Count!=0)
                throw new InvalidDataException("大会外圈席位不完整");
            if(meet.Site==-1)continue;
            var m=Maps[meet.Map];
            if(!m.Wild||!ValidSite(meet.Site)||Area[meet.Site]!=meet.Map||!MeetLand(m,Cell(meet.Site)))
                throw new InvalidDataException("大会会址无效");
            ReserveMeetGround(m,Cell(meet.Site));
            var previous=meet.SideSeats;meet.SideSeats=[];
            for(int i=0;i<previous.Count;i+=MeetRingSeats)
                if(!ExtendMeetSeats(meet,true))throw new InvalidDataException("大会外圈通道无效");
            if(!previous.SequenceEqual(meet.SideSeats))throw new InvalidDataException("大会外圈席位错位");
        }
    }
}
