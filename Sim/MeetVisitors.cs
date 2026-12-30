using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

// The person still owns the actual walk. This is only the reserved view
// and the destination to resume when the short stop is over.
public sealed class MeetVisitor {
    public int Site,Cell,Target;
    public long Started=-1,Until;
    public Work Resume;
    public double X,Y;
    public string Reason="";
    [JsonIgnore] public bool Watching=>Started>=0;
}
public sealed partial class Actor {
    [JsonIgnore] internal bool MeetWatching {get;set{field=value;ChangedActivity();}}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long MeetWatchAfter;
}
public sealed partial class World {
    public SortedDictionary<int,MeetVisitor> MeetVisitors=[];
    public bool MeetOnlooker(Actor p,[NotNullWhen(true)] out MeetVisitor? visitor)=>
        MeetVisitors.TryGetValue(p.Id,out visitor);
    static readonly (int X,int Y)[] MeetViews=[
        (-32,112),(32,112),(-32,80),(32,80),
        (-32,144),(32,144),(-32,176),(32,176)
    ];
    const int MaxMeetVisitors=6;
    readonly List<int> finishedViewers=[];
    bool CanWatchMeet(Actor p)=>p.AirStep<0&&p.Mode==Way.Field&&p.CrossingId==0&&p.MeetWatchAfter<=Tick&&
        !p.BusyField&&!p.Child&&!p.Passenger&&!p.OnDuty&&!p.Devil&&!p.Guard&&!p.Refining&&p.Wards is not {Count:>0}&&
        p.Encounter==null&&p.Plan==null&&p.Party==null&&p.Alert==null&&p.Cargo.Count==0&&p.GiftFrom==null&&
        p.HerbTrip==null&&p.TaskMine<0&&!p.Seize&&p.RescueBank<0&&p.MountainQuarry==0&&p.WarReturn==0&&
        p.Leg is not {Style:Gait.Run}&&(p.Act!=Wander||!HeadingToVault(p))&&
        !IsPossessed(p)&&!MeetTrips.ContainsKey(p.Id)&&!InCampaign(p)&&!OutdoorPost(p);
    bool MeetInSession(int site)=>MeetAt(Area[site]) is {Drawn:true,Announced:true} m&&m.Site==site;

    // A returning stroll resumes at its original foot. A casual wanderer
    // continues to the same destination. No duty or flight is redirected.
    bool InviteMeetVisitor(Actor p,bool turn){
        if(Meets.Count==0||p.Act is not (Stroll or Rejoin or Wander)||
            MeetAt(Area[p.Site]) is not {Drawn:true,Announced:true} meet||!CanWatchMeet(p))return false;
        int site=meet.Site,map=meet.Map;
        var center=Sites[site];var pos=MotionAt(p);
        if(CellsApart(pos.X-center.X,pos.Y-center.Y)>12)return false;
        int count=0;
        foreach(var v in MeetVisitors.Values)if(v.Site==site&&++count>=MaxMeetVisitors)return false;
        var m=Maps[map];int start=m.CellAt(pos.X,pos.Y);
        if(!m.Land(start))return false;
        int cell=-1;double best=double.PositiveInfinity;
        foreach(var offset in MeetViews){
            int x=center.X+offset.X,y=center.Y+offset.Y;
            double distance=CellsApart(pos.X-x,pos.Y-y);
            if(distance>4.5||distance<.6)continue;
            double score=distance+(offset.Y>115?5:0);
            if(score>=best)continue;
            int k=m.CellAt(x,y);
            if(k==start||!m.OpenGround(k)||m.OccupiedPlots.Contains(k)&&m.MeetReserve?.Contains(k)!=true||
                !GroundClear(map,x,y,x,y))continue;
            bool reserved=false;
            foreach(var v in MeetVisitors.Values)if(v.Site==site&&v.Cell==k){reserved=true;break;}
            for(int i=0;i<2*meet.SeatPairs;i++){
                var spot=MeetCushion(site,i);
                if(CellsApart(spot.X-x,spot.Y-y)<.85){reserved=true;break;}
            }
            if(reserved)continue;
            best=score;cell=k;
        }
        if(cell<0)return false;
        var path=landSearch.Find(m,start,cell,WalkingStyle(p),64,Houses(map));
        if(path==null||path.Length>7)return false;
        var point=m.Point(cell);
        var visit=new MeetVisitor{Site=site,Cell=cell,Target=turn?p.Site:p.Target,
            Resume=turn?Rejoin:p.Act,X=turn?p.FromX:p.ToX,Y=turn?p.FromY:p.ToY,
            Reason=turn?"看罢斗法，散步归来":p.Why};
        p.Step=null;p.X=pos.X;p.Y=pos.Y;
        FollowField(p,p.Site,point.X,point.Y,path,Stroll,"听见擂台动静，凑近观战");
        visit.Until=p.Until+2*Month;
        MeetVisitors.Add(p.Id,visit);
        return true;
    }
    bool WatchMeetAtTurn(Actor p){
        if(!MeetVisitors.TryGetValue(p.Id,out var visit))return InviteMeetVisitor(p,true);
        if(visit.Watching)return false;
        var foot=MotionAt(p);
        p.Step=null;p.X=p.FromX=p.ToX=foot.X;p.Y=p.FromY=p.ToY=foot.Y;
        p.Mode=Way.Road;p.Target=-1;p.Footpath=null;p.Route=null;p.Entry=p.Exit=0;
        p.MeetWatching=true;
        visit.Started=Tick;visit.Until=Tick+(4+p.Id%6)*TickRate;
        Set(p,Rest,visit.Until-Tick,"驻足场外，观看宗门弟子斗法");
        Passing(p,"场上两人各有章法。正好借这一场，看清自己平日练得如何。");
        var center=Sites[visit.Site];
        p.Facing=Motion.Direction(center.X-p.X,center.Y-p.Y);
        return true;
    }
    void ResumeMeetVisitor(Actor p,MeetVisitor visit){
        p.MeetWatching=false;p.MeetWatchAfter=Tick+Year;
        if(p.BusyField||p.Encounter!=null||IsPossessed(p)||OnMap(p)!=Area[visit.Site]||
            (visit.Watching?p.Act!=Rest:p.Act!=Stroll||p.AirStep>=0))return;
        int map=Area[p.Site];var m=Maps[map];var pos=MotionAt(p);
        int from=m.CellAt(pos.X,pos.Y),to=m.CellAt(visit.X,visit.Y);
        var path=m.Land(from)&&m.Land(to)?landSearch.Find(m,from,to,WalkingStyle(p),4096,Houses(map)):null;
        p.Step=null;p.X=pos.X;p.Y=pos.Y;
        if(path!=null&&path.Length>0&&(path.Length>1||GroundClear(map,p.X,p.Y,visit.X,visit.Y))){
            FollowField(p,visit.Target,visit.X,visit.Y,path,visit.Resume,visit.Reason);
            return;
        }
        // A terrain edit may have closed the original path. Stay on the real
        // foot and let the ordinary decision loop find a new road.
        p.Mode=Way.Road;p.Route=null;p.Footpath=null;p.Entry=p.Exit=0;
        if(from>=0)p.Site=Locate(map,from);
        Halt(p,"观战后旧路受阻，另择去处");
    }
    void AdvanceMeetVisitors(){
        foreach(var (id,v) in MeetVisitors){
            if(Get(id) is {} p){
                if(Tick<v.Until&&MeetInSession(v.Site)&&!IsPossessed(p)&&!MeetTrips.ContainsKey(id)&&
                    (v.Watching?p.MeetWatching&&p.Act==Rest:p.Act==Stroll&&p.AirStep<0))continue;
                ResumeMeetVisitor(p,v);
            }
            finishedViewers.Add(id);
        }
        foreach(int id in finishedViewers)MeetVisitors.Remove(id);
        finishedViewers.Clear();
        // Reuse the existing deterministic monthly buckets. A passer-by is
        // considered once per month in addition to a stroll's turning point.
        if(!Meets.Exists(static m=>m.Drawn&&m.Announced))return;
        foreach(var p in windows[Tick%Month])
            if(p.Act is Rejoin or Wander&&p.Until>Tick&&!MeetVisitors.ContainsKey(p.Id))InviteMeetVisitor(p,false);
    }
    void RestoreMeetVisitors(){
        if(MeetVisitors==null||MeetVisitors.Count>MaxMeetVisitors*HumanMaps)throw new InvalidDataException("大会观礼人数异常");
        foreach(var (id,v) in MeetVisitors){
            if(v==null||Get(id) is not {} p||!ValidSite(v.Site)||!ValidSite(v.Target)||Area[v.Site]!=Area[v.Target]||
                (uint)v.Cell>=Maps[Area[v.Site]].Cells.Length||v.Started< -1||v.Started>Tick||v.Until<0||
                v.Resume is not (Rejoin or Wander)||!double.IsFinite(v.X+v.Y)||v.Reason==null)
                throw new InvalidDataException("大会观礼行程无效");
            p.MeetWatching=v.Watching;
        }
    }
}
