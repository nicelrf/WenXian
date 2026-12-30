namespace WenXian.Sim;

public sealed partial class World {
    public string CombatFlightHint=>$"未到结丹后期，须先彻底脱战，或与最近的交战敌人相距至少 {I("combatFlightGap")} 格才能起飞";
    bool CombatFlightRank(Actor p)=>p.Rank>2||p.Rank==2&&Stage(p)>=3;

    // Use the feet on the current simulation tick. A battle address, a
    // selected target and the destination of a retreat can all be elsewhere.
    public bool CombatFlightBlocked(Actor p){
        if(CombatFlightRank(p))return false;
        var duel=p.Encounter;
        if(duel==null&&Mountains==null&&MountainLife==null)return false;
        int map=Area[p.Site];
        var at=MotionAt(p);
        double gap=C("combatFlightGap");
        bool Near(double x,double y)=>CellsApart(x-at.X,y-at.Y)+1e-8<gap;
        bool CloseOpponent(Actor other){
            var pos=MotionAt(other);
            return Near(pos.X,pos.Y);
        }
        if(duel is {Unit:{} unit,Live:not null}){
            if(!unit.Disengaged&&!unit.Escaped)foreach(var other in ActiveDuels){
                if(other.Site!=duel.Site||other.CampaignId!=duel.CampaignId||other.RaidLeader!=duel.RaidLeader||
                   other.Unit is not {} enemy||enemy.Red==unit.Red||other.Live is not {} live||
                   enemy.Out&&live.A.Cast is not {Resolved:0})continue;
                if(Near(live.A.X,live.A.Y))return true;
            }
        }else if(duel!=null){
            if(Get(p.Id==duel.First?duel.Second:duel.First) is {} foe&&CloseOpponent(foe))return true;
            if(duel.Second==p.Id&&duel.RaidRun!=null)
                foreach(var run in duel.RaidRun.Fugitives)if(Get(run.First) is {} runner&&CloseOpponent(runner))return true;
        }
        // A hunter can still be attacking while the quarry chases an ally.
        // Old wound records and harmless bystanders never prolong combat.
        var hunter=WildFighters?.GetValueOrDefault(p.Id);
        int target=hunter!=null&&(hunter.NextAttack>Tick||hunter.Pack!=null||hunter.Attack!=null||
            AuraOf(p) is {Untargeted:false,Art:SecretArt.Swords or SecretArt.WolfGod})?hunter.LastTarget:0;
        foreach(var beast in BeastsOn(map)){
            if(beast.Dead>=0||beast.Target!=p.Id&&beast.Id!=target&&
                !(beast.Boss&&beast.Strike>0&&UnderBossArt(beast,p)))continue;
            var pos=BeastPosition(Maps[map],beast,Tick);
            if(Near(pos.X,pos.Y))return true;
        }
        return false;
    }

    // Validate the vehicle, range and launch point before releasing anyone.
    // Settlement still records wounds, personal grudges and the war report.
    bool FlyOutOfFight(Actor p,Way way,PilotFlight flight){
        var d=p.Encounter!;
        if(d.MeetPriority!=0||d.Next<=Tick||d.Unit is {Loss:>=1}&&d.Chase==null||
           d is {Unit:null,Chase:null}&&(d.Attack.Loss>=1||d.Reply.Loss>=1||d.Attack.Escaped||d.Reply.Escaped))return false;
        var lead=LeadingHunt(d);
        if(lead==null&&!ActiveDuels.Contains(d))return false;
        var war=d.CampaignId==0?null:Campaigns.Find(c=>c.Id==d.CampaignId);
        if(d.CampaignId!=0&&war==null)return false;
        if(lead==null&&d.Chase!=null&&d.Winner!=p.Id&&
           BeginAirPursuit(d,p,Get(d.Winner)!,way,flight))return true;
        string note=p.Name+WayName(way)+"飞离战圈";
        p.Step=null;
        p.Pilot=flight;
        if(lead!=null)FinishEscape(lead.RaidRun!,d,note);
        else if(d.Unit==null||d.Chase!=null){
            var a=Get(d.First)!;var b=Get(d.Second)!;
            ActiveDuels.Remove(d);
            if(d.Unit==null){
                SetBattleSite(a,WarSite(a));SetBattleSite(b,WarSite(b));
            }
            // The projected ground interception never happens once the
            // pursuit is broken off in the air.
            Settle(d with{Winner=0,Chase=d.Chase is {} route?route with{Caught=false}:null},a,b,note);
        }else if(war!=null){
            var field=FieldOf(war,d.Site);
            var row=field.Single(r=>r.Person==p);
            LeaveWarRanks(war,d.Site,[row],note);
        }else LeaveRaidByAir(d,p,note);
        p.Pilot=null;
        SetBattleSite(p,WarSite(p));
        StartPilot(p,way,flight);
        return true;
    }

    // An NPC only tries this after deciding to retreat. Pick a clear landing
    // outside the ordinary battle radius, or keep retreating on foot.
    void TryFlyingRetreat(Actor p){
        if(p.Encounter is {Chase:{Airborne:false}} route&&p.Id!=route.Winner&&!IsPossessed(p)){
            FlyAfterDefeat(route,p);
            return;
        }
        if(IsPossessed(p)||p.Encounter is not {Live:{} live} d||!FreeToSteer(p,true)||
           !LocalFlight(p)||OwnBody(p)?.Cast is {Resolved:0}||ControlCharging(p)||CombatFlightBlocked(p))return;
        var at=MotionAt(p);
        if(!CanTouchDown(p,at.X,at.Y))return;
        var foe=d.First==p.Id?live.B:live.A;
        double away=Math.Atan2((at.Y-foe.Y)*2,at.X-foe.X);
        double distance=Math.Ceiling(DisengageGap/CellSpan)+1;
        var mode=FlightInRange(p,distance);
        if(mode==Way.Road)return;
        var f=FlightAt(p,mode,at);
        if(RetreatLanding(p,f,away,distance))FlyOutOfFight(p,mode,f);
    }
    void FlyWithdrawingFighters(){
        // Departures can retarget a whole field. Only retain actor identities
        // between decisions, then read the current fight again.
        List<Actor>? retreating=null;
        foreach(var d in ActiveDuels){
            if(d.Chase is {Airborne:false} chase&&chase.Start==Tick){
                if(Get(d.First==d.Winner?d.Second:d.First) is {} runner&&!IsPossessed(runner)&&CombatFlightRank(runner))
                    (retreating??=[]).Add(runner);
                continue;
            }
            if(d.Live is not {} f||d.MeetPriority!=0)continue;
            bool withdrawing=d.Unit is {Out:true}?d.Unit is {Fleeing:true,Loss:<1}:f.A.Withdrawing;
            if(withdrawing&&Get(d.First) is {} a&&!IsPossessed(a))(retreating??=[]).Add(a);
            if(d.Unit==null&&f.B.Withdrawing&&Get(d.Second) is {} b&&!IsPossessed(b))(retreating??=[]).Add(b);
        }
        if(retreating!=null)foreach(var p in retreating)TryFlyingRetreat(p);
    }
}
