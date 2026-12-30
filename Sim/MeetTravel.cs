using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

// A lease is keyed by the permanent actor id. Its return trip can outlive
// this edition's bracket. It never occupies an equipment slot or a market lot.
public enum MeetLeg { Called, Outbound, AtMeet, Homeward, Landing, Held, Parked }
public sealed class MeetTrip {
    public int Map,Site,Sect;
    public int Berth=-1;
    public MeetLeg Leg;
    public bool Back,Gift;
    [JsonIgnore] internal MeetEntry? Entry;
}
public sealed partial class Actor {
    [JsonIgnore] public bool MeetWaiting {get;internal set{field=value;ChangedActivity();}}
}
public sealed partial class World {
    public SortedDictionary<int,MeetTrip> MeetTrips=[];
    readonly List<int> closedMeetTrips=[];
    internal const double MeetBoatSpeed=12;

    internal void BeginMeetTrip(MeetEntry e,int map,int site){
        if(Get(e.Person) is not {} p||p.End<=Tick)return;
        // A suspended lease conveys no flight rights. A later appointment
        // in the same sect reuses it rather than issuing a second boat.
        if(MeetTrips.TryGetValue(p.Id,out var old)&&old.Leg!=MeetLeg.Held)return;
        MeetTrips[p.Id]=new(){Map=map,Site=site,Sect=e.Sect,Entry=e,Berth=MeetBerthFor(site,e.Sect,e.Rank)};
        FactOf(p,Deed.Boat,"奉宗门之命赴天下宗门斗法交流大会，领天道临时飞舟",personal:true);
    }
    internal void EndMeetTrip(MeetEntry e){
        if(!MeetTrips.TryGetValue(e.Person,out var trip))return;
        // Closing the edition also settles the boats of early returnees.
        if(trip.Entry!=e&&!(trip.Leg==MeetLeg.Parked&&e.Out&&e.Sect==trip.Sect))return;
        trip.Entry=null;trip.Back=true;
        // Revoking an unused ticket must not divert an unrelated journey.
        if(Get(e.Person) is not {} p||p.End<=Tick||
            e.Departed<0&&MemberOf(p)?.Id==trip.Sect||!StepMeetTrip(p,trip))MeetTrips.Remove(e.Person);
    }
    internal void AdvanceMeetTrips(){
        AdvanceMeetVisitors();
        if(MeetTrips.Count==0)return;
        foreach(var (id,trip) in MeetTrips)
            if(Get(id) is not {} p||p.End<=Tick||!StepMeetTrip(p,trip))closedMeetTrips.Add(id);
        foreach(int id in closedMeetTrips)MeetTrips.Remove(id);
        closedMeetTrips.Clear();
    }
    static bool MeetFlying(MeetTrip t)=>t.Leg is MeetLeg.Outbound or MeetLeg.Homeward or MeetLeg.Landing;
    public bool AboardMeetBoat(Actor p)=>p.Act==Away&&p.Mode==Way.Boat&&p.AirStep==0&&
        MeetTrips.TryGetValue(p.Id,out var trip)&&MeetFlying(trip);
    bool MeetFree(Actor p)=>p.Act is Rest or Meditate or Calm&&Free(p)&&
        p.Party==null&&p.Plan==null&&p.Alert==null&&p.TalkWith==0&&p.GiftFrom==null&&
        p.Cargo.Count==0&&p.TaskMine<0&&p.RescueBank<0&&!p.Refining&&!p.Passenger&&
        !p.Guard&&!p.SevereWound&&p.WarReturn==0&&p.MountainQuarry==0&&!OutdoorPost(p);
    bool AwaitMeetClose(int id,MeetTrip trip)=>MeetAt(trip.Map) is {Announced:true} m&&m.Site==trip.Site&&
        m.Entries.Exists(e=>e.Person==id&&e.Sect==trip.Sect&&e.Out&&e.Departed>=0);

    // Return false once the lease is retired. Never turn a change of
    // sect address into a change of allegiance, or give the boat to heirs.
    bool StepMeetTrip(Actor p,MeetTrip trip){
        var home=MemberOf(p);
        if(home?.Id!=trip.Sect){trip.Gift=trip.Back=true;trip.Entry=null;}
        if(trip.Leg==MeetLeg.Parked&&!trip.Gift){
            if(MeetOpen(trip.Map))return true;
            FactOf(p,Deed.Boat,"斗法大会闭幕，已交还封存的临时飞舟",personal:true);
            return false;
        }
        if(p.Encounter!=null||InMeetRite(p))return true;
        if(MeetFlying(trip)){
            if(p.Act==Away&&p.AirStep==0&&p.Mode==Way.Boat){
                if(p.Until<=Tick)return true;
                bool diverted=trip.Back&&trip.Leg==MeetLeg.Outbound||
                    trip.Leg==MeetLeg.Homeward&&(trip.Gift||home?.Site!=p.Target);
                if(diverted||!MeetLandingClear(trip.Map,p.Footpath![1])&&
                    !(trip.Leg==MeetLeg.Outbound&&OnMeetDeck(p,p.Footpath[1]))){
                    if(!trip.Gift&&trip.Back&&home!=null&&Area[home.Site]==trip.Map&&
                        FlyMeetHome(p,trip,home))return true;
                    LandMeetBoat(p,trip);
                }
                return true;
            }
            // A committed terrain edit or a manual stop can invalidate a leg.
            trip.Leg=MeetLeg.Called;
        }
        if(trip.Leg==MeetLeg.AtMeet&&(trip.Gift||trip.Back&&Area[home!.Site]!=trip.Map)&&
            OnMeetDeck(p,Maps[trip.Map].CellAt(p.X,p.Y))){
            LandMeetBoat(p,trip);return true;
        }
        if(trip.Gift){
            p.MeetWaiting=false;
            if(!GiveTreasure(p,BoatKey))return true;
            if(!p.Moving&&!p.BusyField&&trip.Leg==MeetLeg.AtMeet)Halt(p,"已离原宗，天道将大会飞舟赠予本人");
            FactOf(p,Deed.Boat,"已无原宗可归，大会临时飞舟转为自用渡云舟",personal:true);
            return false;
        }
        if(trip.Back){
            p.MeetWaiting=false;
            if(!p.Moving&&p.Water==null&&AtSect(p,home!)){
                if(AwaitMeetClose(p.Id,trip)){
                    trip.Leg=MeetLeg.Parked;
                    FactOf(p,Deed.Return,"提前归宗，临时飞舟封存至斗法大会闭幕",personal:true);
                    return true;
                }
                FactOf(p,Deed.Return,"斗法大会归宗，已交还临时飞舟",personal:true);
                return false;
            }
            if(Area[home!.Site]!=trip.Map||Area[p.Site]!=trip.Map){
                if(trip.Leg==MeetLeg.AtMeet)Halt(p,"宗门已迁往另一界，大会飞舟封存待还");
                trip.Leg=MeetLeg.Held;
                return true;
            }
            // Reshaping the venue can also put the waiting feet in water.
            // Relinquish the berth now even if rescue must precede takeoff.
            if(trip.Leg==MeetLeg.AtMeet)trip.Leg=MeetLeg.Called;
            if(MeetFree(p))FlyMeetHome(p,trip,home);
            return true;
        }
        if(trip.Leg==MeetLeg.AtMeet){
            if(!p.MeetWaiting&&p.Site==trip.Site&&!p.Moving)WaitAtMeet(p,trip);
            return true;
        }
        if(trip.Entry is not {} entry||entry.Out||entry.Rank!=p.Rank||!MeetFree(p))return true;
        if(trip.Berth<0&&(Tick%Month!=0||(trip.Berth=MeetBerthFor(trip.Site,trip.Sect,p.Rank))<0))return true;
        if(OnMap(p)!=trip.Map){
            if(IsGreatWild(Area[p.Site])&&Mountains!.Visits.TryGetValue(p.Id,out var visit)&&
                WildReturnDestination(p,visit) is int dest&&dest>=0&&Area[dest]==trip.Map&&
                Go(p,dest,"应宗门之召，先行出山赴会")&&entry.Departed<0)
                entry.Departed=Tick;
            return true;
        }
        var dock=MeetDock(trip.Site,p.Id);
        int cell=Maps[trip.Map].CellAt(dock.X,dock.Y);
        if(!FlyMeetBoat(p,trip,MeetLeg.Outbound,trip.Site,cell,"乘大会飞舟赴擂台"))return true;
        if(entry.Departed<0)entry.Departed=Tick;
        return true;
    }
    bool MeetLandingClear(int map,int cell){
        var m=Maps[map];
        if(!m.Land(cell))return false;
        var (x,y)=m.Point(cell);
        return GroundClear(map,x,y,x,y);
    }
    // Only rings around an actual landing are surveyed. Do not intern
    // candidate cells while looking for an unobstructed exterior foot.
    int MeetLanding(int map,int start){
        var m=Maps[map];
        if((uint)start>=m.Cells.Length||m.Habitable==0)return -1;
        if(MeetLandingClear(map,start))return start;
        int sx=start%m.Width,sy=start/m.Width;
        for(int r=1;r<Math.Max(m.Width,m.Height);r++){
            for(int d=-r;d<=r;d++){
                int c;
                if((c=Try(sx+d,sy+r))>=0||(c=Try(sx+d,sy-r))>=0||
                   (c=Try(sx+r,sy+d))>=0||(c=Try(sx-r,sy+d))>=0)return c;
            }
        }
        return -1;
        int Try(int x,int y){
            if((uint)x>=m.Width||(uint)y>=m.Height)return -1;
            int c=y*m.Width+x;
            return MeetLandingClear(map,c)?c:-1;
        }
    }
    bool FlyMeetHome(Actor p,MeetTrip trip,Sect s){
        var m=Maps[trip.Map];var (x,y)=Outside(s.Site);
        int cell=MeetLanding(trip.Map,m.CellAt(x,y));
        return FlyMeetBoat(p,trip,MeetLeg.Homeward,s.Site,cell,"斗法大会归程，乘舟返回"+s.Name);
    }
    void LandMeetBoat(Actor p,MeetTrip trip){
        var pos=MotionAt(p);var m=Maps[trip.Map];
        int cell=MeetLanding(trip.Map,m.CellAt(pos.X,pos.Y));
        if(cell>=0&&FlyMeetBoat(p,trip,MeetLeg.Landing,Locate(trip.Map,cell),cell,"大会行程有变，乘舟就近降落"))return;
        // No dry destination remains. The current flight still has a real
        // endpoint, but touchdown can no longer count as arrival at the meet.
        trip.Leg=MeetLeg.Landing;
    }
    bool FlyMeetBoat(Actor p,MeetTrip trip,MeetLeg leg,int site,int cell,string why){
        int map=trip.Map;var m=Maps[map];
        if(Area[site]!=map||OnMap(p)!=map||
            !MeetLandingClear(map,cell)&&!(leg==MeetLeg.Outbound&&OnMeetDeck(p,cell)))return false;
        var start=MotionAt(p);
        if(!start.Airborne&&CombatFlightBlocked(p))return false;
        int from=m.CellAt(start.X,start.Y);
        if(from<0)return false;
        if(!start.Airborne&&!OnMeetDeck(p,from)&&(!m.Land(from)||!GroundClear(map,start.X,start.Y,start.X,start.Y))){
            if(Houses(map) is not {} grid||DepartureCell(p,m,grid,from)<0)return false;
            start=MotionAt(p);from=m.CellAt(start.X,start.Y);
            if(!m.Land(from)||!GroundClear(map,start.X,start.Y,start.X,start.Y))return false;
        }
        var (x,y)=leg==MeetLeg.Outbound?GallerySeat(site,trip.Berth):m.Point(cell);
        double distance=CellsApart(start.X-x,start.Y-y);
        p.MeetWaiting=false;p.Step=null;p.X=start.X;p.Y=start.Y;
        p.Journey=1;p.Depth=0;p.Pending=-1;p.Focus=site;trip.Leg=leg;
        RemoveLocal(p);
        if(distance<1e-6){
            p.Route=null;p.Footpath=null;p.Leg=null;p.Mode=Way.Road;p.AirStep=-1;p.AirRatio=0;
            p.Site=site;p.Target=-1;p.FromX=p.ToX=x;p.FromY=p.ToY=y;
            FinishMeetTrip(p);
            return true;
        }
        // Same two-point route and landing animation as direct flight.
        // Only this leg substitutes the tournament vessel's cruise speed.
        p.AirStep=0;p.AirRatio=WalkingPace(p)/MeetBoatSpeed;
        int[] path=[from,cell];
        FollowField(p,site,x,y,path,Away,why,new Trail(p.Site,site,Way.Boat,path,m.Width,0,p.AirRatio,distance*p.AirRatio));
        return true;
    }
    void WaitAtMeet(Actor p,MeetTrip trip){
        trip.Leg=MeetLeg.AtMeet;p.MeetWaiting=true;
        p.Step=null;p.Focus=0;p.Journey=0;p.Target=p.Pending=-1;
        var (x,y)=MeetDock(trip.Site,p.Id);
        p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;
        var center=Sites[trip.Site];
        p.Facing=Motion.Direction(center.X-x,center.Y-y);
        Set(p,Rest,Month,"已抵大会会址，在擂台旁候场");
    }
    internal bool FinishMeetTrip(Actor p){
        if(MeetTrips.Count==0||!MeetTrips.TryGetValue(p.Id,out var trip))return false;
        if(!MeetFlying(trip))return p.MeetWaiting;
        if(p.Target!=-1||p.Footpath!=null)return false;
        p.Step=null;p.Journey=0;
        if(trip.Leg==MeetLeg.Outbound&&!trip.Back&&trip.Entry is {} e&&p.Site==trip.Site&&
            MemberOf(p)?.Id==trip.Sect&&e.Rank==p.Rank&&!e.Out){
            e.Arrived=Tick;
            WaitAtMeet(p,trip);
            FactOf(p,Deed.Reach,"乘大会飞舟抵达石擂台，在场边候赛",personal:true);
        }else{
            bool returning=trip.Leg==MeetLeg.Homeward;
            trip.Leg=MeetLeg.Called;
            var m=Maps[trip.Map];int foot=m.CellAt(p.X,p.Y);
            if(foot>=0&&!m.Land(foot)&&m.Cells[foot]==0){
                PlaceAt(p,Locate(trip.Map,foot));
                Halt(p,"舟下已无落脚处");
                Fall(p);
                return true;
            }
            Halt(p,returning?"乘大会飞舟归宗":"乘大会飞舟平安落地");
        }
        return true;
    }
    internal void SeatAfterRite(Actor a){
        if(MeetTrips.TryGetValue(a.Id,out var trip)&&!trip.Back&&a.Site==trip.Site&&!a.Moving&&a.Encounter==null)
            WaitAtMeet(a,trip);
    }
    internal void PrepareMeetFighter(Actor a,int site){
        if(a.Site!=site||a.Moving||a.Encounter!=null)return;
        a.MeetWaiting=false;a.Step=null;a.Journey=0;a.Focus=0;
        a.Target=a.Pending=-1;a.Act=Rest;a.DuelReady=Tick;a.Until=Tick+1;
    }
    // ValidJourney runs before the people and sect indices have been rebuilt.
    // Verify the physical route here, then bind its entry after restoration.
    bool ValidMeetFlight(Region m,Actor p){
        if(MeetTrips==null||!MeetTrips.TryGetValue(p.Id,out var trip)||trip==null||!MeetFlying(trip)||
            p.Act!=Away||p.CrossingId!=0||p.Mode!=Way.Boat||p.AirStep!=0||p.Target!=p.Focus||
            !ValidSite(p.Target)||Area[p.Target]!=trip.Map||Area[p.Site]!=trip.Map||
            p.Footpath is not {Length:2} path||p.Leg is not {FlyFrom:0,Flight:>0,Landing:>0} leg||
            p.AirRatio<=0||!double.IsFinite(p.AirRatio+p.FromX+p.FromY+p.ToX+p.ToY)||
            p.FromX!=p.X||p.FromY!=p.Y||(uint)path[0]>=m.Cells.Length||(uint)path[1]>=m.Cells.Length||
            path[0]!=m.CellAt(p.FromX,p.FromY)||path[1]!=m.CellAt(p.ToX,p.ToY))return false;
        if(trip.Leg==MeetLeg.Outbound){
            if(trip.Berth<0||trip.Site!=p.Target||GallerySeat(p.Target,trip.Berth)!=(p.ToX,p.ToY))return false;
        }else if(m.Point(path[1])!=(p.ToX,p.ToY))return false;
        double span=CellsApart(p.FromX-p.ToX,p.FromY-p.ToY);
        return Math.Abs(leg.Flight-span*p.AirRatio)<1e-6&&
            Math.Abs(leg.Landing-.55*MeetBoatSpeed*p.AirRatio)<1e-6&&
            Math.Abs(p.Until-p.Since-(span/MeetBoatSpeed+.55)*TickRate)<1.000001;
    }
    internal void RestoreMeetTrips(){
        RestoreMeetVisitors();
        if(MeetTrips==null||MeetTrips.Count>People.Count)throw new InvalidDataException("大会飞舟数量异常");
        foreach(var (id,trip) in MeetTrips){
            if(trip==null||Get(id) is not {} p||p.Child||!Enum.IsDefined(trip.Leg)||
                trip.Berth< -1||trip.Berth<0&&trip.Leg!=MeetLeg.Called||
                !ValidSite(trip.Site)||Area[trip.Site]!=trip.Map||IsGreatWild(trip.Map)||!Dynasties.ContainsKey(trip.Sect)||
                trip.Gift&&!trip.Back||MeetFlying(trip)&&!ValidMeetFlight(Maps[trip.Map],p)||
                trip.Leg==MeetLeg.Outbound&&(p.Target!=trip.Site||trip.Back)||
                trip.Leg is MeetLeg.Homeward or MeetLeg.Held or MeetLeg.Parked&&!trip.Back||
                trip.Leg==MeetLeg.Parked&&!trip.Gift&&!AwaitMeetClose(id,trip)||
                trip.Leg==MeetLeg.AtMeet&&(p.Site!=trip.Site||p.Moving)||
                !trip.Back&&(MeetSeat(id) is not {} e||e.Sect!=trip.Sect||trip.Berth<0&&e.Departed>=0||
                    trip.Berth>=0&&e.Rank!=(trip.Berth&1)||
                    MeetAt(trip.Map) is not {} m||m.Site!=trip.Site||trip.Berth>=2*m.SeatPairs||
                    trip.Leg==MeetLeg.Outbound&&e.Departed<0||(trip.Leg==MeetLeg.AtMeet)!=(e.Arrived>=0)))
                throw new InvalidDataException("大会借舟、行程或参赛人不符");
            if(!trip.Back)trip.Entry=MeetSeat(id);
            p.MeetWaiting=trip.Leg==MeetLeg.AtMeet&&p.Encounter==null;
        }
        foreach(var m in Meets)if(m.Announced)foreach(var e in m.Entries)
            if(!e.Out&&Get(e.Person)!=null&&MeetTrips.GetValueOrDefault(e.Person)?.Entry!=e)
                throw new InvalidDataException("在册选手缺少大会行程");
    }
}
