namespace WenXian.Sim;

public sealed partial class World {
    const int CaptureDistance=34;
    // An army must be able to stop on its actual objective even when a
    // building entrance overlaps it. This grants no control by itself.
    bool HoldingObjective(Actor p,int map,double x,double y){
        foreach(var c in Campaigns){
            if(Area[c.Site]!=map)continue;
            var at=Sites[c.Site];
            if(LengthOf(x-at.X,y-at.Y)<=CaptureDistance&&c.SideA.Contains(p.Id)&&c.Marching(p.Id))return true;
        }
        return false;
    }
    // Sample all feet together, before anyone turns or leaves their route.
    readonly record struct Scout(Actor Person,bool Red,double X,double Y,int Cell,double Goal,bool Fighting){
        public double Gap(Scout other)=>LengthOf(X-other.X,Y-other.Y);
    }
    static bool IsMarcher(Actor p)=>p.Act==Work.Wander&&p.CrossingId==0&&p.Plan==null&&
        p.Cargo.Count==0&&p.RescueBank<0&&p.Wards is not {Count:>0}&&!p.BusyField;
    bool HaltOnRoad(Actor p){
        int map=Area[p.Site];var m=Maps[map];
        var pos=MotionAt(p);int cell=m.CellAt(pos.X,pos.Y);
        if(!m.OpenGround(cell)||pos.Airborne||p.CrossingId!=0)return false;
        if(p.GiftFlight!=null)ReturnGiftBoat(p);
        LeaveTalk(p);LeaveDesk(p);
        p.Leg=null;p.Route=null;p.Footpath=null;p.Entry=p.Exit=p.AirRatio=0;p.FourWayLeg=false;p.Mode=Way.Road;p.AirStep=-1;
        p.Site=Locate(map,cell);p.Facing=pos.Facing;
        p.X=p.FromX=p.ToX=pos.X;p.Y=p.FromY=p.ToY=pos.Y;
        p.Focus=0;p.Target=p.Pending=-1;p.Act=Work.Rest;
        // Demobilisation starts the homeward journey at this exact foot.
        // Do not place a returning soldier as a fresh arrival in the crowd.
        if(p.WarReturn!=0)KeepFoot(p);
        return true;
    }
    bool TakePost(Actor p){
        if(IsPossessed(p))return false;
        Campaign? c=null;
        foreach(var candidate in Campaigns)if(candidate.Marching(p.Id)){c=candidate;break;}
        if(c==null||Tick>=c.End||MemberOf(p)?.Id!=c.HomeCourt(p.Id))return false;
        Set(p,Work.Rest,10,"巡视附近敌情");return true;
    }
    List<Scout> ObserveMarch(Campaign c){
        var all=new List<Scout>(c.SideA.Count+c.SideB.Count);
        int map=Area[c.Site];var m=Maps[map];var goal=Sites[c.Site];
        void Watch(List<int> side,bool red){
            foreach(int id in side){
                if(Get(id) is not {} p||p.End<=Tick||Area[p.Site]!=map||p.BusyField||
                   MemberOf(p)?.Id!=c.HomeCourt(p.Id))continue;
                bool fighting=p.Encounter is {Unit:{Out:false},Live:not null} d&&d.CampaignId==c.Id;
                if(!fighting&&(!c.Marching(id)||p.Encounter!=null||p.DuelReady>Tick||p.Mind.Interrupted||
                    !IsMarcher(p)&&!OpenShop(p)||!Armed(p)))continue;
                var pos=MotionAt(p);int cell=m.CellAt(pos.X,pos.Y);
                if(pos.Airborne||!m.OpenGround(cell))continue;
                double distance=LengthOf(pos.X-goal.X,pos.Y-goal.Y);
                // Nearby across an unfordable bend is not control of the gate.
                if(distance<=105&&(!m.ClearPatch(cell,Cell(c.Site))||!Sight(map,pos.X,pos.Y,goal.X,goal.Y)))distance=double.PositiveInfinity;
                all.Add(new(p,red,pos.X,pos.Y,cell,distance,fighting));
            }
        }
        Watch(c.SideA,true);Watch(c.SideB,false);
        return all;
    }
    void AdvanceMarch(Campaign c,Sect a,Sect b){
        var scouts=ObserveMarch(c);
        if(c.AlarmB.Relief.Count<c.ReliefLimit&&scouts.Any(s=>s.Red&&s.Goal<=112)){
            int prior=c.SideB.Count;
            Rally(c,b,c.AlarmB,c.SideB,null);
            if(c.SideB.Count!=prior)scouts=ObserveMarch(c);
        }
        JoinField(c,a,b,scouts);
        c.Front=ActiveDuels.Where(d=>d.CampaignId==c.Id&&d.Live!=null)
            .GroupBy(d=>d.Site).OrderByDescending(g=>g.Count()).Select(g=>g.Key).FirstOrDefault(-1);
        c.PresentA=c.PresentB=0;
        bool capture=false,contested=false;
        foreach(var s in scouts){
            if(s.Goal<=105||s.Person.Encounter!=null){
                if(s.Red)c.PresentA++;else c.PresentB++;
            }
            if(s.Red&&s.Goal<=CaptureDistance&&s.Person.Encounter==null&&!s.Person.Moving)capture=true;
            if(!s.Red&&s.Goal<=105)contested=true;
        }
        bool sealedCourt=ArrayActive(b);
        if(sealedCourt)capture=false;
        if(capture){
            contested|=ActiveDuels.Any(d=>d.CampaignId==c.Id)||
                scouts.Any(s=>!s.Red&&s.Goal<=230&&(c.AlarmB.Relief.Contains(s.Person.Id)||c.Aid.ContainsKey(c.HomeCourt(s.Person.Id))));
        }
        if(capture&&!contested){
            c.Hold++;
            // Only the surveyed, uncontested approach to this still-standing hall counts.
            c.Breached=c.HallTarget==b.Site&&b.Has(Hall.Main)&&c.Mine<0;
            if(c.Breached)DamageWorks(c,b);
            if(c.Hold>=HoldRequired(c)){CloseWar(c,taken:true);return;}
        }else if(c.Hold>0){
            if(contested)c.Relieved++;
            c.Hold=0;c.Breached=false;
        }
        // A routed army can still send relief while it has open places.
        if(c.SideA.Count>0&&(Tick>=c.CallUntil||c.SideA.Count-c.WingCount()>=c.Limit)&&
            !c.SideA.Any(id=>c.Marching(id)&&Get(id) is {} p&&MemberOf(p)?.Id==c.HomeCourt(id))&&
            !ActiveDuels.Any(d=>d.CampaignId==c.Id)&&!(c.AlarmA.Pending&&c.AlarmA.Due>Tick&&c.AlarmA.Due<c.End)){CloseWar(c);return;}
        if(sealedCourt)MarchArray(c,b,scouts);
        else foreach(var s in scouts)if(s.Person.Encounter==null)MarchToward(c,s,scouts);
    }
    void MarchToward(Campaign c,Scout s,List<Scout> all){
        var p=s.Person;
        if(IsPossessed(p))return;
        // Keep observing the battlefield and joining fights, but respect
        // the short regroup order before trying the same march again.
        if(p.Act==Work.Rest&&p.Until>Tick&&p.Why=="留意来敌，另寻去路")return;
        int map=Area[c.Site];var m=Maps[map];
        int goal=Cell(c.Site),dest=goal;
        int slot=(s.Red?c.SideA:c.SideB).IndexOf(p.Id);
        string why=s.Red?"奔袭敌方据点":"驰援据点";
        // Outriders close on the nearest incursion. The rest stay closer to
        // home until a fight breaks out or the threat reaches the perimeter.
        double best=double.MaxValue;
        foreach(var enemy in all){
            if(s.Red==enemy.Red)continue;
            double gap=s.Gap(enemy);
            bool alarm=enemy.Fighting||enemy.Person.Encounter!=null;
            if(s.Red){
                if(!alarm||gap>340||s.Goal<85&&enemy.Goal>105)continue;
            }else if(!alarm&&enemy.Goal>(slot%3==0?430:245)&&gap>230)continue;
            if(!s.Red&&(c.Hold>0||c.Guard==GuardPlan.Hold)&&enemy.Goal>105)continue;
            double score=gap+(s.Red?0:enemy.Goal*.4);
            if(s.Goal>340&&p.Moving&&m.DistanceSquared(Cell(p.Focus),enemy.Cell)<=2)score-=75;
            if(score>=best||!m.Connected(s.Cell,enemy.Cell))continue;
            dest=enemy.Cell;best=score;
            why=s.Red?"侧击，支援同门":alarm?"驰援交战中的友军":"出门截击来敌";
        }
        if(best==double.MaxValue){
            // A sentry covers unguarded ground around the gate. Destinations
            // are picked on departure and vacated as soon as a threat appears.
            if(!s.Red&&s.Goal<=105){
                if(p.Moving&&p.Until>Tick&&m.DistanceSquared(goal,Cell(p.Focus))<=6)return;
                if(p.Moving&&!HaltOnRoad(p))return;
                if(p.Why!="巡守据点"||p.Until<=Tick+1){
                    int post=PatrolCell(m,goal,s,all);
                    if(post>=0&&Go(p,Locate(map,post),"绕行戒备，巡查据点",JourneyPurpose.Patrol))return;
                }
            }
            if(s.Goal<=(s.Red?CaptureDistance:105)){
                if(p.Moving&&p.Until>Tick&&p.Focus==c.Site)return;
                if(p.Moving&&!HaltOnRoad(p))return;
                if(p.Act!=Work.Rest||p.Until<=Tick+1||p.Why!= (s.Red?"控制据点":"巡守据点"))
                    Set(p,Work.Rest,Month,s.Red?"控制据点":"巡守据点");
                return;
            }
            // Different approach lanes follow the terrain, without assigned places.
            // Keep following a chosen approach across the distance threshold.
            // Rebuilding a route here would send a fighter back to the previous
            // cell centre every few ticks around bends.
            if(p.Moving&&p.Focus==c.Site)return;
            if(s.Goal>230&&(slot%3!=0||s.Red&&c.Assault==AssaultPlan.Enclose)){
                int lane=s.Red&&c.Assault==AssaultPlan.Enclose?(slot*3+c.HomeCourt(p.Id))%8:(int)(IdentityRoll(Seed,p.Id,c.Id)%8);
                int k=m.Adjacent(goal,lane);
                if(m.OpenGround(k)&&!m.OccupiedPlots.Contains(k)&&m.Connected(k,goal))dest=k;
            }
        }
        if(p.Moving){
            // Attackers following a moving relief fight must clear their
            // departure cell. A redirected road starts at its centre.
            if(Cell(p.Focus)==dest||Tick-p.Since<4||p.AirStep>=0||s.Red&&p.Until>Tick&&s.Cell==Cell(p.Site))return;
            if(s.Goal>340&&best!=double.MaxValue&&p.Until>Tick&&m.DistanceSquared(Cell(p.Focus),dest)<=2)return;
            if(!HaltOnRoad(p))return;
        }
        bool reinforcement=(s.Red?c.AlarmA:c.AlarmB).Relief.Contains(p.Id)||c.Column(c.HomeCourt(p.Id))!=null;
        if(s.Red&&best==double.MaxValue&&s.Goal>370){
            if(c.Assault==AssaultPlan.Enclose&&FlankRoute(c,s,dest,slot%2+1))return;
            if(c.Assault!=AssaultPlan.Enclose&&!reinforcement&&slot%3!=0&&FlankRoute(c,s,dest,slot))return;
        }
        var purpose=reinforcement&&s.Goal>230&&LocalFlight(p)?JourneyPurpose.Urgent:
            reinforcement||best!=double.MaxValue||!s.Red?JourneyPurpose.Support:JourneyPurpose.Routine;
        if(s.Cell!=dest&&Go(p,Locate(map,dest),why,purpose))return;
        // A failed Go already called Blocked, which changed the actor to
        // Rest and set a future deadline. Give this rest the regroup order
        // as well, otherwise the next combat tick sends the same order.
        if(p.Act==Work.Rest&&p.Since==Tick&&p.History.Count>0&&
           p.History[^1].Tick==Tick&&p.History[^1].Type==Deed.Blocked)
            Set(p,Work.Rest,Month,"留意来敌，另寻去路");
        else if(p.Act!=Work.Rest||p.Until<=Tick+1)Set(p,Work.Rest,10,"留意来敌，另寻去路");
    }
    int PatrolCell(Region m,int goal,Scout sentry,List<Scout> all){
        int best=-1,score=int.MinValue;
        foreach(var (first,last) in TerrainBrush.Rows(m,goal,2))for(int k=first;k<=last;k++){
            if(!m.OpenGround(k)||m.OccupiedPlots.Contains(k)||!m.ClearPatch(sentry.Cell,k)||
               m.DistanceSquared(sentry.Cell,k)<2)continue;
            int space=8;
            foreach(var friend in all){
                if(friend.Red||friend.Person==sentry.Person)continue;
                int guard=friend.Person.Moving?Cell(friend.Person.Focus):friend.Cell;
                space=Math.Min(space,m.DistanceSquared(k,guard));
            }
            if(space==0)continue;
            int value=space*5+(int)(IdentityRoll(Seed,sentry.Person.Id,unchecked(k+(int)Tick))%18);
            if(value>score){score=value;best=k;}
        }
        return best;
    }
    bool FlankRoute(Campaign c,Scout s,int dest,int slot){
        int map=Area[c.Site];var m=Maps[map];
        int dx=dest%m.Width-s.Cell%m.Width,dy=dest/m.Width-s.Cell/m.Width;
        int n=Math.Max(Math.Abs(dx),Math.Abs(dy));
        if(n<8||n>64)return false;
        int side=(slot%3==1?1:-1)*(1+(int)(IdentityRoll(Seed,s.Person.Id,c.Id+513)%3));
        int u=s.Cell%m.Width+dx/2-dy*side/n,v=s.Cell/m.Width+dy/2+dx*side/n;
        if((uint)u>=m.Width||(uint)v>=m.Height)return false;
        int pivot=u+v*m.Width;
        if(LandSearch.ClearWalk(m,s.Cell,pivot) is not {Length:>1} outward||
           LandSearch.ClearWalk(m,pivot,dest) is not {Length:>1} inward||
           Houses(map) is {} walls&&(!walls.Clear(m,outward,s.X,s.Y)||!walls.Clear(m,inward,m.Point(pivot).X,m.Point(pivot).Y)))return false;
        int target=Locate(map,dest);var p=s.Person;
        p.Journey=2;p.Focus=target;
        var (x,y)=m.Point(dest);
        FollowField(p,target,x,y,[..outward,..inward.AsSpan(1)],Work.Wander,"沿侧翼包抄据点");
        return true;
    }
}
