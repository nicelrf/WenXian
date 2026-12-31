using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

// This clock belongs to the traveller, not to a route, queue leader or retry.
public sealed record IdleFootprint(long From,int Map,double X,double Y);
public sealed record FailedApproach(int Site,long Retry);
public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public IdleFootprint? IdleFoot;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public FailedApproach? FailedRoad;
}

public sealed partial class World {
    // One random draw per arrival as before. A hand-picked landing or a
    // newborn beside its parents must not be silently moved to another island.
    int ArrivalGround(int map,int roll){
        var m=Maps[map];
        int first=m.FindLand(roll);
        if(!Wild||first<0)return first;
        // A completely fragmented imported map may lack a larger patch.
        // Inspect at most one map on the first such arrival per terrain revision.
        var grid=Passages(map);
        if(grid.LastResort is int known&&(known<0||RestingGround(null,map,known)))return known;
        int fallback=-1;
        for(int i=0;i<m.Cells.Length;i++){
            int cell=(first+i)%m.Cells.Length;
            if(!RestingGround(null,map,cell))continue;
            if(fallback<0)fallback=cell;
            if(m.LandSize(cell)<4||NearbyWalk(m,cell,I("radius"))<0||
               Houses(map) is {} h&&!h.HasWayOut(m,cell))continue;
            return cell;
        }
        grid.LastResort=fallback;
        return fallback;
    }

    bool OutingGround(Actor p,int map,int cell){
        var m=Maps[map];
        if(!m.OpenGround(cell)||m.LandSize(cell)<4||m.Addresses.TryGetValue(cell,out int site)&&AvoidRoad(p,site))return false;
        var q=m.Point(cell);
        return AllowsLeisure(p,map,q.X,q.Y)&&GroundClear(map,q.X,q.Y,q.X,q.Y)&&
            (Houses(map) is not {} houses||houses.HasWayOut(m,cell));
    }

    bool AvoidRoad(Actor p,int site)=>p.FailedRoad is {} f&&f.Site==site&&f.Retry>Tick;
    void RememberBlockedRoad(Actor p,int site,long pause=0){
        if(!Wild||!ValidSite(site)||site==p.Site||IsPossessed(p)||p.Act==Heal)return;
        p.FailedRoad=new(site,Tick+pause+I("mindDelay")*Month);
    }

    bool OrdinaryWait(Actor p)=>Wild&&!p.Child&&!p.Passenger&&!p.BusyField&&p.Encounter==null&&
        !p.OnDuty&&p.Plan==null&&p.Party==null&&p.Alert==null&&p.RescueBank<0&&p.CrossingId==0&&
        p.Act is Rest or Away or Wander or Work.Return or Stroll or Rejoin or Visit or Explore or Lodge or Arrive&&
        !IsPossessed(p)&&!OutdoorPost(p);

    // Ignore tiny lateral corrections. Only movement away from the original
    // foot (or genuine work) ends this spell. Since/Until can both slide.
    bool StillWaiting(Actor p,double x,double y,long from){
        int map=Area[p.Site];
        if(p.IdleFoot is not {} saved||saved.Map!=map||CellsApart(x-saved.X,y-saved.Y)>=.5)
            p.IdleFoot=new(from,map,x,y);
        return Tick>=IdleDeadline(p.IdleFoot);
    }
    long IdleDeadline(IdleFootprint foot)=>foot.From+I("idleYears")*Year+1;
    void WatchIdleRest(Actor p){
        if(!OrdinaryWait(p)){p.IdleFoot=null;return;}
        StillWaiting(p,p.X,p.Y,Tick);
    }
    bool StalledJourney(Actor p,WalkingStep step){
        if(!OrdinaryWait(p)){p.IdleFoot=null;return false;}
        return StillWaiting(p,step.NextX,step.NextY,Tick-1);
    }

    // Use ordinary knowledge, route, air range and landing checks. Never
    // relocate a stranded person for free, even if no other land is visible.
    bool LeaveIslet(Actor p){
        if(!LocalFlight(p)||!Willing(p,Wander)||!Free(p))return false;
        int map=Area[p.Site];var m=Maps[map];int start=ActualCell(p);
        // Within a Manhattan radius of two there are at most 13 cells.
        if(!m.Land(start)||m.LandSize(start)>13||NearbyWalk(m,start,I("radius"))>=0)return false;
        int best=-1,dist=int.MaxValue;
        foreach(var (lo,hi) in TerrainBrush.Rows(m,start,Sense(p)))
        for(int k=lo;k<=hi;k++){
            int d=m.DistanceSquared(start,k);
            if(d>=dist||!m.OpenGround(k)||m.Connected(start,k)||!OutingGround(p,map,k)||Barrier(p,k).Error!="")continue;
            best=k;dist=d;
        }
        return best>=0&&Go(p,Locate(map,best),"此处无路可行，飞往对岸另觅落脚处");
    }
    bool IdleActivity(Actor p){
        if(!OrdinaryWait(p)||!Free(p)||p.Cargo.Count>0||p.TaskMine>=0||IsGreatWild(Area[p.Site])||
           p.Appointment!=null||p.Mind.Guided||p.Devil||p.InRealm)return false;
        if(LeaveIslet(p))return true;
        if(Willing(p,Visit)&&TimeForCompany(p)&&VisitPeer(p,false))return true;
        if(C("stroll")<=0||!Willing(p,Stroll))return false;
        if(TryStroll(p))return true;
        Defer(p,Stroll,Inhibit.Road);
        return false;
    }
    bool ReconsiderIdle(Actor p){
        if(p.IdleFoot==null)return false;
        if(!OrdinaryWait(p)){p.IdleFoot=null;return false;}
        if(!StillWaiting(p,p.X,p.Y,Tick))return false;
        p.IdleFoot=null;
        p.ReconsiderRoad=true;
        if(OnPassage(p)&&ClearPassage(p))return true;
        if(IdleActivity(p))return true;
        // Continue into the normal mind draw, including local cultivation.
        return false;
    }
}
