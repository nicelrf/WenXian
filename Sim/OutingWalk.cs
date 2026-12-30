namespace WenXian.Sim;

public sealed partial class World {
    // A companion waiting for a particular patch of grass may already
    // have joined the gathering. Finish at their actual feet, never across
    // a wall, through a closed gate or on the far bank.
    bool ReachedCompany(Actor p,WalkingStep step){
        var o=p.Party!;
        if(p.Target!=o.Target||p.AirStep>=0||p.Mode!=Way.Field||
           o.Stage!=OutingStage.Gather&&o.Kind is not (OutingKind.Ramble or OutingKind.Raid or OutingKind.Mountain))return false;
        var site=Sites[o.Target];
        if(CellsApart(step.NextX-site.X,step.NextY-site.Y)>2.45)return false;
        int map=Area[o.Target];var m=Maps[map];
        if(o.Kind==OutingKind.Ramble&&!AllowsLeisure(p,map,step.NextX,step.NextY))return false;
        int foot=m.CellAt(step.NextX,step.NextY);
        if(!m.Land(foot)||!m.ClearPatch(foot,Cell(o.Target))||
           !GroundClear(map,step.NextX,step.NextY,site.X,site.Y))return false;
        foreach(int id in o.Members){
            if(Get(id) is not {Moving:false} q||q.Site!=o.Target)continue;
            var near=MotionAt(q);
            if(CellsApart(step.NextX-near.X,step.NextY-near.Y)<=2.5&&
               GroundClear(map,step.NextX,step.NextY,near.X,near.Y))return true;
        }
        return false;
    }

    // Each delay is a real, interruptible wait at the last meeting place.
    // Keep it short in both clock time and the distance covered by the guide.
    int OutingDelay(Actor p,Actor guide,Outing o){
        double speed=WalkingPace(guide)*PaceRatio(o.Kind==OutingKind.Ramble?Gait.Stroll:Gait.Travel);
        int span=Math.Clamp((int)Math.Round(.65*TickRate/speed),1,14);
        uint sample=IdentityRoll(Seed,p.Id,unchecked((int)Tick*83+o.Target*701));
        return 1+(int)(sample%span);
    }

    void StartOutingLeg(Outing o,Actor p){
        bool gathering=o.Stage==OutingStage.Gather;
        // A companion may have stepped aside to let someone pass while
        // waiting. Start from the actual foot, not the original meeting pin.
        if(!p.Moving&&p.Step is {} step&&step.Matches(p,Tick-1)){
            p.X=step.NextX;p.Y=step.NextY;
        }
        p.Journey=1;p.Depth=0;
        string why=gathering?"前往"+Place(o.Target)+"与"+(o.Leader==p.Id?"同伴":Who(o.Leader))+"会合":
            o.Title+(p.Id==o.Leader?"，带路前往":"，随"+Who(o.Leader)+"前往")+Place(o.Target)+
            (o.Kind==OutingKind.Ramble?"，相约"+RambleName(o.Activity):"");
        Travel(p,o.Target,OutingRole(o,p),why,true,
            !gathering&&o.Kind==OutingKind.Ramble?JourneyPurpose.Patrol:JourneyPurpose.Routine);
        if(gathering||p.Party!=o||p.Leg is not {Flight:0} leg)return;

        // Leave room for tired companions without ever making them travel
        // faster than their own terrain, stamina and equipment allow.
        var guide=Get(o.Leader)!;
        if(p==guide){
            foreach(int id in o.Members){
                var q=Get(id)!;
                if(q==p)continue;
                var estimate=PlanLeg(q,leg.Style,leg.Length);
                double ticks=estimate.DurationWeight*TickRate/(WalkingPace(q)*PaceRatio(leg.Style));
                p.Until=Math.Max(p.Until,Tick+(long)Math.Ceiling(ticks));
            }
        }else if(guide.Moving){
            // Faster walkers can draw level or overtake. Stagger their
            // arrival window by less than a stride across a single cell.
            double ticks=TickRate/(WalkingPace(guide)*PaceRatio(leg.Style));
            uint sample=IdentityRoll(Seed,p.Id,unchecked((int)Tick*317+o.Target));
            int offset=(int)Math.Round(((sample%101)/100d-.42)*ticks);
            p.Until=Math.Max(p.Until,guide.Until+offset);
        }
        if(p.Wards!=null)foreach(var child in p.Wards)if(child.Passenger)child.Until=p.Until;
    }

    // Sample positions in the clearing rather than reserving a numbered
    // spot for each member. The actual door / approach remains the anchor.
    bool OutingFoot(Actor p,Outing o,Region m,HouseGrid houses,int start,ref int end,ref double x,ref double y){
        int map=Area[p.Site],origin=m.CellAt(x,y);
        if(!m.Land(origin))return o.Kind!=OutingKind.Ramble;
        // The outing still has one shared stop. Its ranged hunters stand
        // on the near side of the quarry instead of walking through it.
        // A novice still needs to close on a roaming quarry. Stopping at
        // maximum range before it notices the party lets it walk away.
        if(o.Kind==OutingKind.Mountain&&o.Subject>0&&!IsPossessed(p)&&
           BeastById(o.Subject) is {Dead:<0} quarry&&quarry.Map==map&&
           (quarry.Target>0?RangedHunter(p):RangedFighter(p))){
            int spot=FiringCell(p,quarry,start);
            if(spot>=0){end=spot;(x,y)=m.Point(spot);return true;}
        }
        int range=p.Id==o.Leader?24:o.Members.Count>=5?72:59;
        for(int i=0;i<32;i++){
            uint sample=IdentityRoll(Seed,p.Id,unchecked((int)Tick*113+o.Target*337+i));
            double dx=((sample&65535)/32767.5-1)*range,dy=((sample>>16)/32767.5-1)*range*.5;
            if(dx*dx+4*dy*dy>range*range)continue;
            double px=x+dx,py=y+dy;
            int cell=m.CellAt(px,py);
            if(cell==start||!m.OpenGround(cell)||!m.ClearPatch(origin,cell)||!GroundClear(map,x,y,px,py))continue;
            if(o.Kind==OutingKind.Ramble&&!AllowsLeisure(p,map,px,py))continue;
            var link=m.Point(cell);
            if(!houses.HasWayOut(m,cell)||!GroundClear(map,link.X,link.Y,px,py))continue;
            bool taken=false;
            foreach(int id in o.Members){
                var q=Get(id)!;
                if(p==q||q.Target!=o.Target&&q.Site!=o.Target)continue;
                var at=q.Moving?(q.ToX,q.ToY):Where(q);
                if(Math.Abs(px-at.Item1)<25&&Math.Abs(py-at.Item2)<18){taken=true;break;}
            }
            if(taken)continue;
            end=cell;x=px;y=py;return true;
        }
        // A narrow pass or a crowded front door can force a shared endpoint.
        // Normal foot traffic still checks every step and separates arrivals.
        if(o.Kind!=OutingKind.Ramble||AllowsLeisure(p,map,x,y))return true;
        int anchor=Cell(o.Target);
        var point=m.Point(anchor);
        if(!AllowsLeisure(p,map,point.X,point.Y)||!GroundClear(map,point.X,point.Y,point.X,point.Y))return false;
        int walkLink=houses.WalkLink(m,anchor,point.X,point.Y);
        if(walkLink<0)return false;
        end=walkLink;(x,y)=point;return true;
    }

    // Keep the same side of a lake or mountain on long walks. Short links
    // to and from that path are newly surveyed from each person's own feet.
    int[]? CompanionTrail(Actor p,Outing o,Region m,HouseGrid? houses,int start,int end){
        if(o.Stage!=OutingStage.Walk||p.Id==o.Leader||Get(o.Leader) is not
            {AirStep:<0,Footpath:{Length:>=10} path} guide||guide.Target!=o.Target)return null;
        int join=path[3],split=path[^4];
        int[]? first=start==join?[start]:landSearch.Find(m,start,join,WalkingStyle(p),100,houses);
        if(first==null||first.Length>8)return null;
        int[]? last=split==end?[end]:landSearch.Find(m,split,end,WalkingStyle(p),100,houses);
        if(last==null||last.Length>8)return null;
        for(int i=3;i<path.Length-4;i++){
            int dir=0;
            while(dir<8&&m.Adjacent(path[i],dir)!=path[i+1])dir++;
            if(dir==8||m.Step(path[i],dir)!=path[i+1]||((houses?.BlockedMask(m,path[i])??0)&(1<<dir))!=0)return null;
        }
        return [..first,..path.AsSpan(4,path.Length-8),..last];
    }
}
