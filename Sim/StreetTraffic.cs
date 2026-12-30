namespace WenXian.Sim;
public sealed partial class World {
    const byte StreetRetryLimit=10;

    // A crowd outside a shared doorway can block both directions. Leave
    // space for oncoming traffic before picking up the same trip on foot.
    bool YieldStreet(Actor p,WalkingStep step){
        var tour=p.Party is {} o&&(o is {Kind:OutingKind.Ramble,Stage:OutingStage.Walk} or
            {Kind:OutingKind.Mountain,Stage:OutingStage.Gather or OutingStage.Walk})&&
            p.Target==(o.Stage==OutingStage.Gather?o.Origin:o.Target)&&
            p.Act==OutingRole(o,p)&&Tick<=o.GraceLimit&&!p.Mind.Interrupted&&!(p.Alert?.Delivered<=Tick)&&
            !Solitary(p)&&!(MemberOf(p) is {} s&&RequiredDuty(s,p))?o:null;
        bool pedestrian=p.AirStep<0?p.Mode==Way.Field:p.GiftFrom!=null;
        bool mining=MineApproachOnFoot(p);
        if(tour==null&&(p.Party!=null||p.Act is not (Work.Wander or Work.Return or Work.Away)||p.Leg is not {Style:Gait.Travel})||
           !pedestrian||
           p.Plan!=null||p.TaskMine>=0&&!mining||p.Cargo.Count!=0||p.Wards is {Count:>0}||
           p.Footpath is not {Length:>0} path||path.Length==1&&p.GiftFrom==null||InCampaign(p)){
            step.YieldSteps=0;return false;
        }
        bool mountain=tour?.Kind==OutingKind.Mountain||p.Party==null&&MountainApproach(p);
        int map=Area[p.Site];var m=Maps[map];
        if(step.YieldSteps==0){
            int limit=tour!=null||mountain||mining?2:p.GiftFrom!=null&&LocalFlight(p)?StreetRetryLimit+1:StreetRetryLimit;
            if(step.StreetTries>=limit||Area[p.Target]!=map)return false;
            if(!mountain&&!mining&&tour==null&&p.GiftFrom==null){
                var doors=Trees(map).StreetsByDoor;
                if(!doors.ContainsKey(m.Center(p.Site))&&!doors.ContainsKey(m.Center(p.Target)))return false;
            }
            step.StreetTries++;
            step.YieldSteps=(byte)(2*TickRate+p.Id%(TickRate+1));
            return true;
        }
        if(--step.YieldSteps>0)return true;
        if(p.GiftFrom!=null)return ResumeGiftRoute(p,step);
        if(Houses(map) is not {} houses)return false;
        int cell=m.CellAt(step.NextX,step.NextY),end=path[^1];
        int start=mountain||mining?-1:houses.Approach(m,cell,step.NextX,step.NextY,true);
        int[]? route;
        if(mountain||mining){
            route=MountainDetour(p,step,path,map,m,houses);
            if(route==null)return false;
        }else if(start<0)return false;
        else if(start==end){
            if(!m.ClearPatch(cell,m.CellAt(p.ToX,p.ToY))||!GroundClear(map,step.NextX,step.NextY,p.ToX,p.ToY))return false;
            route=[start];
        }else if(tour!=null){
            // Keep the landing originally chosen for this walker. Check both
            // short connectors, then vary the route within a local budget.
            // No population scan or unbounded search for another way out.
            var a=m.Point(start);var b=m.Point(end);
            if(!m.LandSegment(step.NextX,step.NextY,a.X,a.Y)||!GroundClear(map,step.NextX,step.NextY,a.X,a.Y)||
                !m.LandSegment(b.X,b.Y,p.ToX,p.ToY)||!GroundClear(map,b.X,b.Y,p.ToX,p.ToY))return false;
            route=landSearch.Find(m,start,end,IdentityRoll(Seed,p.Id,step.StreetTries),384,houses);
            if(route==null)return false;
        }else{
            route=landSearch.Find(m,start,end,0,int.MaxValue,houses,Walkers(m,map));
            if(route==null)return false;
            route=houses.FollowStreet(route);
        }
        p.X=step.AnchorX=step.NextX;p.Y=step.AnchorY=step.NextY;
        string reason=tour is {Kind:OutingKind.Mountain,Stage:OutingStage.Gather}
            ?"避开拥堵，改道前往"+MountainGateName(tour.Origin)+"入山":p.Why;
        var errand=p.Errand;
        FollowField(p,p.Target,p.ToX,p.ToY,route,p.Act,reason,
            purpose:mining?JourneyPurpose.Mining:tour?.Kind==OutingKind.Ramble?JourneyPurpose.Patrol:JourneyPurpose.Routine);
        p.Errand=errand;
        if(tour!=null){
            // Recompute the meeting time on a real change of route. StreetTries
            // stays attached to the traveller and target (at most two detours).
            long eta=p.Until+I("messageGrace")*Month;
            if(step.StreetTries==1&&tour.Kind!=OutingKind.Mountain)
                tour.GraceLimit=Math.Max(tour.GraceLimit,eta+2*Month);
            tour.Deadline=Math.Min(tour.GraceLimit,Math.Max(tour.Deadline,eta));
        }
        step.KeepRight=step.Wait=false;step.NextCell=0;
        step.Stopped=step.Delayed=step.Detours=0;step.Missed=step.Bias=0;
        return true;
    }

    // A gate can be hundreds of cells away. Bypass the local queue, then
    // rejoin the surveyed trail instead of searching to the far end again.
    int[]? MountainDetour(Actor p,WalkingStep step,int[] path,int map,Region m,HouseGrid houses){
        double x=step.NextX,y=step.NextY;
        int cell=m.CellAt(x,y);
        if(!m.Land(cell))return null;
        int join=Math.Clamp(step.NextCell,0,path.Length-1);
        while(join<path.Length-1&&m.DistanceSquared(cell,path[join])<64)join++;
        if(!houses.OpenTrail(path.AsSpan(join)))return null;
        var last=m.Point(path[^1]);
        if(!m.LandSegment(last.X,last.Y,p.ToX,p.ToY)||!GroundClear(map,last.X,last.Y,p.ToX,p.ToY))return null;
        var traffic=Walkers(m,map);
        int goal=path[join],start=-1;
        double best=double.MaxValue;
        foreach(var (first,end) in TerrainBrush.Rows(m,cell,3))for(int k=first;k<=end;k++){
            if(!m.Land(k)||!m.ClearPatch(cell,k))continue;
            var q=m.Point(k);
            double cost=10*(CellsApart(x-q.X,y-q.Y)+Math.Sqrt(m.DistanceSquared(k,goal)))+traffic.GetValueOrDefault(k);
            if(cost>=best||!m.LandSegment(x,y,q.X,q.Y)||!GroundClear(map,x,y,q.X,q.Y)||
               !walking.ClearWalkers(this,map,x,y,q.X,q.Y,p))continue;
            start=k;best=cost;
        }
        if(start<0)return null;
        int[]? detour=start==goal?[start]:landSearch.Find(m,start,goal,IdentityRoll(Seed,p.Id,step.StreetTries),384,houses,traffic);
        if(detour==null||detour.Length+path.Length-join-1>m.Cells.Length)return null;
        if(detour.Length==1&&join==path.Length-1&&
            (!m.LandSegment(x,y,p.ToX,p.ToY)||!GroundClear(map,x,y,p.ToX,p.ToY)))return null;
        return [..detour,..path.AsSpan(join+1)];
    }
}
