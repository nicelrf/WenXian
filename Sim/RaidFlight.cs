namespace WenXian.Sim;

public sealed partial class World {
    // A fleeing attacker owns their own route but has no second copy of the
    // defender. Stopping any one of these views stops the same engagement.
    Duel? LeadingHunt(Duel d){
        if(d.RaidLeader==0||d.Chase==null||d.RaidRun!=null)return null;
        var lead=Get(d.Second)?.Encounter;
        return lead?.RaidRun?.Fugitives.Any(x=>ReferenceEquals(d,x))==true?lead:null;
    }

    void ReleaseEscapes(RaidAftermath group){
        for(int i=group.Fugitives.Count-1;i>=0;i--){
            var run=group.Fugitives[i];
            if(run.Next<=Tick)FinishEscape(group,run,"趁追兵未及，脱身离去");
        }
    }
    void FinishEscape(RaidAftermath group,Duel run,string? outcome){
        group.Fugitives.Remove(run);
        var p=Get(run.First)!;
        ReleaseFighter(p);
        if(outcome==null||p.End<=Tick)return;
        SetBattleSite(p,WarSite(p));
        FactOf(p,Deed.Duel,(run.SoloRaid?"争财，":"合伙夺宝，")+outcome,run.Second,personal:true);
        RecoverRaider(p,run.Unit!.LastHit,run.Unit.Loss,outcome);
        if(p.Act==Work.Heal)WoundAlert(p);
    }

    // The runner has been moving since the group broke. Find the earliest
    // reachable point on the remaining path, including changes of pace from
    // fatigue. Nothing resets the escape clock when the hunter turns.
    Pursuit? Intercept(Actor hunter,Duel fleeing){
        var p=Get(fleeing.First)!;
        var path=fleeing.Chase!;
        int map=Area[hunter.Site];
        var m=Maps[map];
        var here=path.At(p,hunter.Id,Tick);
        if(!Sight(map,hunter.X,hunter.Y,here.X,here.Y))return null;
        double speed=WalkingPace(hunter)*PaceRatio(Gait.Run);
        var leg=PlanLeg(hunter,Gait.Run,0);
        for(long end=Tick+1;end<=path.End;end++){
            var dest=path.At(p,hunter.Id,end);
            double dx=dest.X-hunter.X,dy=dest.Y-hunter.Y;
            double distance=CellsApart(dx,dy);
            double budget=StepClock(end-Tick,GiantTime(hunter))*speed/TickRate;
            double reach=Math.Min(budget,leg.Limit)+Math.Max(0,budget-leg.Limit)/leg.Slowdown;
            bool caught=distance<=reach+.55;
            if(!caught&&end<path.End)continue;
            double f=distance<=.55?0:Math.Min(distance-.55,reach)/distance;
            double x=hunter.X+f*dx,y=hunter.Y+f*dy;
            if(!ClearRun(m,hunter,x,y)||!GroundClear(map,hunter.X,hunter.Y,x,y)||
               caught&&!Sight(map,x,y,dest.X,dest.Y))continue;
            return new(Tick,end,x,y,dest.X,dest.Y,caught);
        }
        return null;
    }
    Duel? ResumeHunt(Duel prior,Actor hunter){
        var group=prior.RaidRun!;
        var paths=group.Fugitives.Where(f=>f.Next>Tick&&Get(f.First) is {} p&&HasKit(p))
            .Select(f=>(run:f,route:Intercept(hunter,f))).Where(x=>x.route!=null)
            .OrderByDescending(x=>x.route!.Caught).ThenBy(x=>x.route!.End).ThenBy(x=>x.run.First);
        var (view,path)=paths.FirstOrDefault();
        if(path==null)return null;
        var p=Get(view.First)!;
        group.Fugitives.Remove(view);
        ReleaseFighter(p);
        // The site is the common field address. Both actors keep their actual
        // feet and spent stamina, including the distance to the previous catch.
        SetBattleSite(hunter,view.Site);
        var d=view with{Tick=Tick,Next=path.End,Chase=path,RaidRun=group,Stake=prior.Stake,
            Result=hunter.Name+"转身追击"+p.Name};
        return Schedule(d,p,hunter);
    }
    bool VerifiedFallen(IEnumerable<int> ids,long start,long end,int killer){
        var distinct=new HashSet<int>();
        foreach(int id in ids){
            if(!distinct.Add(id)||!Past.TryGetValue(id,out var dead)||dead.Killer!=killer||
                dead.Tick<start||dead.Tick>end)return false;
            start=dead.Tick;
        }
        return true;
    }
    bool ValidRaidCasualties(Duel d)=>d.RaidFallen==null||
        d.RaidLeader>0&&d.Motive==DuelMotive.Wealth&&d.CampaignId==0&&
        d.RaidFallen.Length>0&&(d.Fallen==0||d.RaidFallen[^1]==d.Fallen)&&
        Past.TryGetValue(d.RaidFallen[0],out var dead)&&(dead.Killer==d.First||dead.Killer==d.Second)&&
        (d.Winner==0||d.Winner==dead.Killer)&&VerifiedFallen(d.RaidFallen,d.Started,d.Tick,dead.Killer);

    void RestoreFugitives(Duel active){
        var group=active.RaidRun!;
        var runners=active.Unit!.Red?group.Attackers:group.Defenders;
        if(group.Fugitives==null||group.Killed==null||group.Spoils==null||active.RaidFallen!=null||
           group.Completed<group.Killed.Count||group.Completed+group.Fugitives.Count>=runners.Length||
           group.Spoils!=""&&(active.Unit.Red||active.First==active.Stake!.Owner)||
           !VerifiedFallen(group.Killed,active.Started,Tick,active.Second)||
           group.Killed.Any(id=>!runners.Contains(id)))
            throw new InvalidDataException("合抢追击人数与死者不符");
        foreach(var view in group.Fugitives){
            if(view==null||view.RaidLeader!=active.RaidLeader||view.First==active.First||
               !runners.Contains(view.First)||view.Second!=active.Second||
               view.Unit is not {Loss:1}||view.Unit.Red!=active.Unit.Red||view.SoloRaid!=active.SoloRaid||
               !(active.Unit.Red?group.Defenders:group.Attackers).Contains(view.Unit.LastHit)||
               view.Started!=active.Started||view.Site!=active.Site||view.Live!=null||view.Next<=Tick||
               view.Chase is not {Caught:false,Airborne:false} c||view.RaidRun!=null||view.Stake!=null||view.RaidFallen!=null||
               view.Fallen!=0||view.Guided||view.Result==null||view.Property!=""||!ValidSortie(view,true)||
               Get(view.First) is not {} p||p.Encounter!=null||p.Child||p.Moving||p.Act!=Work.Rest||
               p.DuelReady>Tick||p.Site!=view.Site||p.Until!=c.End||p.Since!=c.Start||p.Plan!=null||
               p.Leg is not {Style:Gait.Run}||string.IsNullOrWhiteSpace(view.Challenger)||view.Opponent!=active.Opponent||
               !ClearRun(Maps[Area[p.Site]],p,c.RunnerX,c.RunnerY))
                throw new InvalidDataException("合抢败退路线或身份异常");
            p.Encounter=view;
        }
    }
}
