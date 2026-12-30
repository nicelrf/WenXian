namespace WenXian.Sim;

public sealed partial class World {
    bool RangedFighter(Actor p)=>p.Path is Discipline.Spell or Discipline.Spirit&&GiantTime(p)==0;
    // Before choosing a school, hunters already fight with needles, talismans
    // and ranged qi. Keep their tactics independent of the rules for duels.
    public bool RangedHunter(Actor p)=>RangedFighter(p)||
        p is {Rank:0,Path:Discipline.None,Child:false}&&GiantTime(p)==0;
    JourneyPurpose BeastEscape(Actor p)=>RangedHunter(p)?JourneyPurpose.Escape:JourneyPurpose.Urgent;
    static double BeastSpacing(WildBeast b,double reach)=>
        Math.Min(reach,Math.Max(reach*2/3,WildReach(b)+.5));

    // Approach from the nearest visible part of the outer firing band.
    // A narrower clearing is usable when no such tile is reachable.
    int FiringCell(Actor p,WildBeast b,int from){
        var m=Maps[b.Map];var foe=m.Point(b.Cell);
        var (melee,range,_)=BeastAttack(p,b);
        if(melee)range=MeleeFooting(b,range);
        double near=BeastSpacing(b,range);
        int radius=(int)range,best=-1;
        double bestGap=0,bestCost=double.PositiveInfinity;
        bool fly=LocalFlight(p);
        for(int dy=-radius;dy<=radius;dy++)for(int dx=-radius;dx<=radius;dx++){
            int x=b.Cell%m.Width+dx,y=b.Cell/m.Width+dy;
            int gap=dx*dx+dy*dy;
            if(gap==0||gap>range*range||(uint)x>=m.Width||(uint)y>=m.Height)continue;
            int cell=y*m.Width+x;
            double separation=Math.Min(gap,near*near);
            int cost=m.DistanceSquared(from,cell);
            if(cell==from||separation<bestGap||separation==bestGap&&cost>=bestCost||
               !MountainGround(b.Map,cell)||!m.ClearPatch(cell,b.Cell)||!fly&&!m.Connected(from,cell))continue;
            var at=m.Point(cell);
            if(!Sight(b.Map,at.X,at.Y,foe.X,foe.Y))continue;
            if(p.Party is {} party&&party.Members.Any(id=>id!=p.Id&&Get(id) is {Moving:true} q&&
                q.Target==party.Target&&m.CellAt(q.ToX,q.ToY)==cell))continue;
            best=cell;bestCost=cost;bestGap=separation;
        }
        return best;
    }

    // A quarry can advance into a previously safe destination. Only cut
    // short the hunter's own approach, never a flight, escape or other trip.
    void CheckHuntApproach(Actor p,WildBeast b){
        if(p.MountainQuarry!=b.Id||p.Act!=Work.Wander||p.Leg is not {Style:Gait.Travel}||
           p.CrossingId!=0||p.AirStep>=0||p.Plan!=null||p.Party!=null||p.Mind.Guided||
           p.TaskMine>=0||p.Cargo.Count!=0||p.HerbTrip!=null||!RangedHunter(p))return;
        var m=Maps[b.Map];var foot=MotionAt(p);
        int here=m.CellAt(foot.X,foot.Y);
        if(!m.Land(here))return;
        int gap=m.DistanceSquared(here,b.Cell),end=m.DistanceSquared(Cell(p.Target),b.Cell);
        double range=BeastAttack(p,b).Reach;
        double near=BeastSpacing(b,range);
        if(end>=gap||end>=near*near||gap>range*range||!m.ClearPatch(here,b.Cell)||!WildLine(b,p))return;
        StandAtFoot(p,b.Map,here,foot);
        p.Focus=0;
        Set(p,Work.Rest,8,"止步迎击"+b.Name);
    }

    bool PartyFootwork(Actor p,Outing o)=>o.Kind==OutingKind.Mountain&&
        o.Stage is OutingStage.Walk or OutingStage.Pause&&Tick<o.Deadline&&
        !IsPossessed(p)&&!p.Mind.Guided&&p.Plan==null&&p.Act==OutingRole(o,p)&&
        (!p.Moving||p.Leg is {Flight:0,Style:Gait.Travel or Gait.Run}&&
            p.AirStep<0&&p.CrossingId==0&&p.Mode==Way.Field&&!p.Passenger);

    // A ranged relic can open the fight, but must not set a swordsman's
    // stopping distance. Check the animated feet as well as the grid.
    static double MeleeFooting(WildBeast b,double reach)=>Math.Min(reach,1.2+BossCore(b)/WildTileSpan);
    bool InMelee(Actor p,WildBeast b,int cell,double reach){
        var m=Maps[b.Map];
        if(cell<0||m.DistanceSquared(cell,b.Cell)>reach*reach||!m.ClearPatch(cell,b.Cell)||!WildLine(b,p))return false;
        var foot=MotionAt(p);var at=BeastPosition(m,b,Tick);
        return LengthOf(foot.X-at.X,foot.Y-at.Y)<=MeleeFooting(b,reach)*WildTileSpan;
    }
    void EngageHunter(Actor p,Outing o,WildBeast b,int cell){
        if(!PartyFootwork(p,o)||p.Moving&&p.Leg?.Style!=Gait.Travel)return;
        var m=Maps[b.Map];
        if(!m.Land(cell))return;
        if(InMelee(p,b,cell,BeastAttack(p,b).Reach)){
            if(p.Moving)StandAtFoot(p,b.Map,cell,MotionAt(p));
            if(!p.Why.StartsWith("贴身迎击",StringComparison.Ordinal))Set(p,OutingRole(o,p),6,"贴身迎击"+b.Name);
            return;
        }
        if(p.Moving||WildCombat.GetValueOrDefault(p.Id)?.Attack?.Shot is {Kind:CastKind.Melee})return;
        int next=FiringCell(p,b,cell);
        if(next>=0)TryCrossCountry(p,Locate(b.Map,next),OutingRole(o,p),"跟进迎击"+b.Name,true,JourneyPurpose.Routine);
    }

    // Between casts, step clear of the chase lane or close a growing gap.
    // Only consider adjacent ground. Keep a good position until the fight moves.
    void ShiftCover(Actor p,Outing o,WildBeast b,int cell,double reach){
        if(!Maps[b.Map].Wild||p.Fatigue>=1||Get(b.Target) is not {} runner)return;
        var m=Maps[b.Map];int mark=ActualCell(runner);
        if(mark<0)return;
        int x=b.Cell%m.Width,y=b.Cell/m.Width;
        int dx=mark%m.Width-x,dy=mark/m.Width-y;
        double length=Math.Max(1,Math.Sqrt(dx*dx+dy*dy));
        double ideal=Math.Min(reach*.72,WildReach(b)+1.7);
        double Cost(int c){
            int u=c%m.Width-x,v=c/m.Width-y;
            double side=Math.Abs(u*dy-v*dx)/length;
            double distance=Math.Sqrt(u*u+v*v);
            double cost=Math.Abs(distance-ideal);
            if(u*dx+v*dy>=0)cost+=Math.Max(0,1.8-side);
            foreach(int id in o.Members){
                if(id==p.Id||Get(id) is not {} ally||OnMap(ally)!=b.Map)continue;
                int near=ActualCell(ally);
                if(near<0)continue;
                int gap=m.DistanceSquared(c,near);
                if(ally.Leg is {CoverBeast:>0})gap=Math.Min(gap,m.DistanceSquared(c,m.CellAt(ally.ToX,ally.ToY)));
                if(gap==0)cost+=5;
                if(gap<4)cost+=1;
            }
            return cost;
        }
        int best=-1;
        double score=Cost(cell)-.55;
        var foe=m.Point(b.Cell);
        for(int side=0;side<8;side++){
            int next=m.Step(cell,side);
            if(next<0||next==b.Cell||m.DistanceSquared(next,b.Cell)>reach*reach)continue;
            double cost=Cost(next);
            if(cost>=score||!MountainGround(b.Map,next)||!m.ClearPatch(next,b.Cell))continue;
            var pt=m.Point(next);
            if(!m.LandSegment(p.X,p.Y,pt.X,pt.Y)||!GroundClear(b.Map,p.X,p.Y,pt.X,pt.Y)||
               !BossPassage(p.X,p.Y,pt.X,pt.Y)||!Sight(b.Map,pt.X,pt.Y,foe.X,foe.Y))continue;
            best=next;score=cost;
        }
        if(best<0)return;
        int site=Locate(b.Map,best);
        if(site==p.Site)return;
        var to=m.Point(best);
        var at=BeastPosition(m,b,Tick);
        bool back=(to.X-p.X)*(at.X-p.X)+4*(to.Y-p.Y)*(at.Y-p.Y)<0;
        // A single waypoint starts at the actual foot, without first backing
        // up to the centre of the current tile. Use normal walking and fatigue.
        FollowField(p,site,to.X,to.Y,[best],OutingRole(o,p),"移步掩护同伴");
        p.Leg=p.Leg! with{CoverBeast=b.Id,Backstep=back};
    }

    // A companion plants their feet for the next shot. If the quarry moves
    // out of reach, follow it only as far as the firing band.
    void CoverHunter(Actor p,Outing o,WildBeast b,int cell,WildFighter? f){
        if(!PartyFootwork(p,o)||b.Target==p.Id)return;
        var m=Maps[b.Map];
        double reach=BeastAttack(p,b).Reach;
        bool inRange=BeastInRange(p,b,cell,ref reach,out _);
        if(inRange&&!p.Moving){
            // Let the release animation finish. Score the ground once per
            // recovery and stop walking as soon as another shot is ready.
            if(f==null||f.LastTarget!=b.Id||f.NextAttack-Tick<3)return;
            var shot=(f.Attack??f.Contact)?.Shot;
            long released=shot?.Release??f.AttackAt;
            if(Tick!=Math.Max(f.NextAttack-5,released+3))return;
        }
        foreach(var other in BeastsOn(b.Map))
            if(other!=b&&other.Dead<0&&other.Target==p.Id)return;
        if(p.Moving){
            if(inRange&&p.Leg?.CoverBeast==b.Id&&f?.NextAttack>Tick)return;
            if(!inRange&&p.Leg is {Style:Gait.Travel,CoverBeast:0}){
                int end=m.CellAt(p.ToX,p.ToY);
                if(m.DistanceSquared(end,b.Cell)<m.DistanceSquared(cell,b.Cell))return;
            }
            var foot=MotionAt(p);
            if(!m.Land(cell))return;
            StandAtFoot(p,b.Map,cell,foot);
            Set(p,OutingRole(o,p),6,"停步掩护同伴");
            if(inRange)return;
        }
        if(inRange){ShiftCover(p,o,b,cell,reach);return;}
        int next=FiringCell(p,b,cell);
        if(next>=0)TryCrossCountry(p,Locate(b.Map,next),OutingRole(o,p),"跟进掩护同伴",true,JourneyPurpose.Routine);
    }

    // Grid combat allows attacks while running. Pick a short dry route that
    // still gives a clear shot, rather than issuing a full retreat order.
    bool SpaceFromBeast(Actor p,WildBeast b){
        if(!RangedHunter(p)||IsPossessed(p)||p.Mind.Guided||p.Party is {} party&&
           (b.Target!=p.Id||!PartyFootwork(p,party)))return false;
        // Only interrupt a party's normal ground approach. Never redirect an
        // escape, another sidestep, a crossing, or an unrelated errand.
        if(p.Moving&&(p.Party==null||p.Leg is not {Style:Gait.Travel}))return false;
        var m=Maps[b.Map];int start=ActualCell(p);
        if(start<0)return false;
        double reach=BeastAttack(p,b).Reach;
        double preferred=Math.Min(reach,Math.Max(reach*5/6,WildReach(b)+1));
        double near=BeastSpacing(b,reach);
        int gap=m.DistanceSquared(start,b.Cell);
        if(gap>=near*near)return false;
        // React to active pursuers only. A second attacker should rule out
        // a route straight into its jaws, even if the first is farther away.
        List<int>? others=null;
        int closest=gap;
        foreach(var other in BeastsOn(b.Map)){
            if(other==b||other.Dead>=0||other.Target!=p.Id)continue;
            int d=m.DistanceSquared(start,other.Cell);
            if(d>4*reach*reach||!WildLine(other,p))continue;
            (others??=[]).Add(other.Cell);
            closest=Math.Min(closest,d);
        }
        var at=MotionAt(p);var foe=m.Point(b.Cell);
        int best=-1;double cost=double.PositiveInfinity;
        for(int side=0;side<8;side++){
            int cell=start;
            for(int n=1;n<=4;n++){
                cell=m.Step(cell,side);
                if(!m.OpenGround(cell)||m.OccupiedPlots.Contains(cell))break;
                int distance=m.DistanceSquared(cell,b.Cell);
                if(distance<=gap||distance>reach*reach)break;
                var pt=m.Point(cell);
                if(!m.LandSegment(at.X,at.Y,pt.X,pt.Y)||!GroundClear(b.Map,at.X,at.Y,pt.X,pt.Y)||
                   !MountainBossPassage(b.Map,at.X,at.Y,pt.X,pt.Y)||
                   IsGreatWild(b.Map)&&!BossPassage(at.X,at.Y,pt.X,pt.Y))break;
                int clearance=distance;
                if(others!=null)foreach(int other in others)
                    clearance=Math.Min(clearance,m.DistanceSquared(cell,other));
                if(clearance<=closest)break;
                double score=Math.Abs(Math.Sqrt(clearance)-preferred);
                score+=.05*Math.Sqrt(m.DistanceSquared(start,cell));
                if(score>=cost||!m.ClearPatch(cell,b.Cell)||!Sight(b.Map,pt.X,pt.Y,foe.X,foe.Y))continue;
                if(b.Strike>Tick&&b.Boss){
                    bool unsafePoint=false;
                    for(int i=0;i<ZoneCount(BossArt(b));i++)
                        if(BossZone(m,b,b.Cast!.Wave,i).Contains(pt.X,pt.Y))unsafePoint=true;
                    if(unsafePoint)continue;
                }
                cost=score;best=cell;
            }
        }
        if(best<0||!p.Moving&&best==Cell(p.Site)&&p.Party==null)return false;
        int site=Locate(b.Map,best);
        string why="与"+b.Name+"拉开距离，寻找出手机会";
        if(p.Party is {} o){
            // Retain the party's common focus and role throughout the sidestep.
            if(p.Moving){
                StandAtFoot(p,b.Map,start,at);
                Set(p,OutingRole(o,p),1,"止步迎击"+b.Name);
            }
            return TryCrossCountry(p,site,OutingRole(o,p),why,true,JourneyPurpose.Support);
        }
        return Go(p,site,why,JourneyPurpose.Support);
    }

    // Keep the chosen casting target. A different enemy can be the one closing
    // in. Use beginning-of-tick positions even if that enemy has moved already.
    bool SpaceFromBody(Duel d,Actor p,CombatBody me,CombatBody foe,Actor opponent,
                       List<FieldRow>? field,double reach,double stride){
        double limit=Math.Min(110,reach*2/3);
        bool Threat(FieldRow row)=>row.State.Red!=d.Unit!.Red&&row.Fighting&&!row.Body.Withdrawing&&
            row.Person.Path==Discipline.Body;
        CombatBody? nearest=null;
        double gap=limit;
        if(field==null){
            if(opponent.Path!=Discipline.Body||foe.Withdrawing)return false;
            gap=LengthOf(me.X-foe.PrevX,me.Y-foe.PrevY);
            if(gap>=limit)return false;
            nearest=foe;
        }else{
            foreach(var row in field){
                if(!Threat(row))continue;
                double distance=LengthOf(me.X-row.Body.PrevX,me.Y-row.Body.PrevY);
                if(distance<gap){nearest=row.Body;gap=distance;}
            }
            if(nearest==null)return false;
        }

        double ux=gap>.001?(me.X-nearest.PrevX)/gap:(p.Id==d.First?-1:1);
        double uy=gap>.001?(me.Y-nearest.PrevY)/(gap*Aspect):0;
        // Run the whole way to casting distance, including a lateral exit.
        double step=RunStride(p,stride*me.Mobility);
        double best=gap,bx=me.X,by=me.Y;
        // Straight back, then diagonals and flanks. At a bank or between
        // fighters, only accept a step that improves the closest distance.
        for(int i=0;i<5;i++){
            double sign=((i+p.Id)&1)==0?1:-1;
            double back=i==0?1:i<=2?Math.Sqrt(.5):0;
            double side=i==0?0:i<=2?sign*back:sign;
            double x=me.X+step*(back*ux-side*uy),y=me.Y+step*Aspect*(back*uy+side*ux);
            double clearance=LengthOf(x-nearest.PrevX,y-nearest.PrevY);
            if(field!=null)foreach(var row in field){
                if(row.Body==nearest||!Threat(row))continue;
                clearance=Math.Min(clearance,LengthOf(x-row.Body.PrevX,y-row.Body.PrevY));
            }
            if(clearance<=best||!MayStep(d,me,x,y))continue;
            best=clearance;bx=x;by=y;
            if(best>=gap+step-.001)break;
        }
        if(best>gap){
            SpendRun(p,bx-me.X,by-me.Y);
            me.X=bx;me.Y=by;me.Steps++;
            me.SpacingStep=true;
            me.OpeningGap=best<limit;
            p.Why=p.Fatigue>=1?"体力耗尽，勉力拉开距离":"疾跑避开体修，拉开距离";
        }
        // Cornered casters can strike immediately instead of following an
        // unrelated approach or guard order back into the threat.
        return true;
    }
}
