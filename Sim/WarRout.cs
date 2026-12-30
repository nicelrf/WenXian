namespace WenXian.Sim;

public sealed partial class World {
    // All contacts for the tick are already charged. Breaking now never
    // changes who was struck by an arrow or an area release this tick.
    void BreakLines(Campaign c,List<FieldRow> field){
        int red=field.Count(f=>f.Up&&f.State.Red),blue=field.Count(f=>f.Up&&!f.State.Red);
        foreach(var f in field){
            var u=f.State;
            if(u.Escaped||u.Fleeing||u.LastHitAt!=Tick||u.Loss<=0||IsPossessed(f.Person)&&u.Loss<1)continue;
            int threshold=I("warRetreat");
            bool losing=u.Red?red<blue:blue<red;
            if(threshold<100&&losing&&field.Count(t=>t.Up&&t.Enemy(f)&&t.Focus==f.Id)>=2)threshold-=12;
            if(u.Loss*100<threshold)continue;
            u.Out=u.Fleeing=true;u.FledAt=Tick;
            if(!IsPossessed(f.Person))RaiseAlarm(c,f);
        }
    }
    // Leave the kill zone before calling a healer. The escape uses an
    // ordinary walk, including its exact saved feet, bends and arrival tick.
    void ResumeCare(Actor p,string why){
        int remaining=p.RestAfterEscape;
        p.RestAfterEscape=0;p.Focus=0;p.Target=-1;
        Set(p,Work.Heal,remaining,why);WoundAlert(p);
    }
    bool ReachShelter(Actor p,Campaign c){
        if(IsPossessed(p))return false;
        if(!Wild||p.Act!=Work.Heal||p.Moving||p.End<=Tick||p.Wards is {Count:>0}||p.Plan!=null||
            MemberOf(p) is not {} s||Area[p.Site]!=Area[s.Site])return false;
        var m=Maps[Area[p.Site]];int here=ActualCell(p);
        if(!m.OpenGround(here))return false;
        var home=Sites[s.Site];var gate=Sites[c.Site];
        var enemies=(c.Attacks(s.Id)?c.SideB:c.SideA).Select(Get).OfType<Actor>()
            .Where(e=>Area[e.Site]==Area[p.Site]&&(c.Marching(e.Id)||e.Encounter is {Unit:{Out:false}}))
            .Select(e=>MotionAt(e)).ToArray();
        int[]? exit=null;
        double best=double.NegativeInfinity;
        foreach(var (first,last) in TerrainBrush.Rows(m,here,6))for(int k=first;k<=last;k++){
            if(k==here||!m.OpenGround(k)||m.OccupiedPlots.Contains(k))continue;
            var (x,y)=m.Point(k);
            double clear=LengthOf(x-gate.X,y-gate.Y);
            foreach(var e in enemies)clear=Math.Min(clear,LengthOf(x-e.X,y-e.Y));
            double score=Math.Min(300,clear)-.52*LengthOf(x-home.X,y-home.Y);
            if(score<=best||LandSearch.ClearWalk(m,here,k) is not {Length:>=2} route||
                route.Skip(1).Any(m.OccupiedPlots.Contains)||Houses(Area[p.Site])?.Clear(m,route,p.X,p.Y)==false)continue;
            best=score;exit=route;
        }
        if(exit==null)return false;
        p.Site=Locate(Area[s.Site],here);p.Focus=Locate(Area[s.Site],exit[^1]);
        var point=m.Point(exit[^1]);
        p.RestAfterEscape=(int)Math.Max(1,p.Until-Tick);
        FollowField(p,p.Focus,point.X,point.Y,exit,Work.Heal,"负伤撤向后方，寻找隐蔽处");
        p.Until=Tick+(long)Math.Ceiling((p.Until-Tick)*1.48);
        return true;
    }
    void WithdrawStep(Campaign c,FieldRow f,List<FieldRow> field){
        if(IsPossessed(f.Person))return;
        var b=f.Body;
        var s=CourtById(c.HomeCourt(f.Id))??CourtById(c.Defender)!;
        var alarm=f.State.Red?c.AlarmA:c.AlarmB;
        var home=Sites[s.Site];
        double dx=home.X-b.X,dy=home.Y-b.Y;
        bool reporting=alarm.Messenger==f.Id&&alarm.Pending;
        if(reporting&&Get(alarm.Recipient) is {Encounter:null} officer){
            var at=MotionAt(officer);
            dx=at.X-b.X;dy=at.Y-b.Y;
        }
        double span=Math.Max(1,LengthOf(dx,dy));dx/=span;dy/=span;
        var threat=field.Where(e=>e.Up&&f.Enemy(e)).MinBy(e=>FightGap(b,e.Body));
        if(threat!=null&&FightGap(b,threat.Body)<100){
            double w=(reporting?.95:1.5)/Math.Max(1,FightGap(b,threat.Body));
            dx+=(b.X-threat.Body.X)*w;dy+=(b.Y-threat.Body.Y)*w;
        }
        if(span<=30&&threat==null)return;
        double angle=Math.Atan2(dy/Aspect,dx);
        double stride=b.Mobility*(f.State.Loss>=1?4.5:6.5)*Math.Clamp(C("fleePace")/45,.35,1.6);
        stride*=Math.Min(1.6,SprintEffort(f.Person));
        if(GiantTime(f.Person)>0)stride=Math.Min(35.99*b.Mobility,stride*GiantScale);
        for(int j=0;j<8;j++){
            double a=angle+(j%2==0?1:-1)*((j+1)/2)*Math.PI/5;
            double x=b.X+Math.Cos(a)*stride,y=b.Y+Math.Sin(a)*stride*Aspect;
            if(!MayStep(f.View,b,x,y))continue;
            SpendRun(f.Person,x-b.X,y-b.Y);
            b.East=x>b.X;b.X=x;b.Y=y;b.Steps++;return;
        }
    }
    // Any free fighter can finish a pursuit. A field that is still under
    // pressure must retain cover, and nobody may abandon a live projectile.
    FieldRow? HunterFor(FieldRow r,List<FieldRow> field,HashSet<int> busy,bool after){
        if(!r.State.Fleeing||r.State.Spared||r.Body.Cast is {Resolved:0}||C("warKill")==0)return null;
        if(!after&&(r.State.FledAt==Tick||!field.Exists(f=>f.Up&&!r.Enemy(f))||
            field.Count(f=>f.Up&&r.Enemy(f)&&!busy.Contains(f.Id))<2))return null;
        var hunter=field.Where(f=>f.Up&&f.Enemy(r)&&!busy.Contains(f.Id)&&f.Body.Cast is not {Resolved:0}&&
            (!IsPossessed(f.Person)||f.Body.Orders?.Pursue==true&&f.Focus==r.Id)&&
            f.State.Order==0&&Armed(f.Person)&&FightGap(f.Body,r.Body)<=(after?235:135)&&
            (after||f.State.Loss*100<C("severeAt")&&!field.Exists(e=>e.Up&&e.Enemy(f)&&FightGap(e.Body,f.Body)<44)))
            .MinBy(f=>FightGap(f.Body,r.Body)-(f.Id==r.State.LastHit?20:0));
        if(hunter==null)return null;
        var p=hunter.Person;
        double mercy=p.Affinity(r.Id)*.15;
        if(IsPossessed(p)||TemperedRoll(p,"warKill",-mercy))return hunter;
        r.State.Spared=true;return null;
    }
    void StartHunt(Campaign c,FieldRow r,FieldRow hunter,Pursuit trail){
        var u=r.State;
        u.Hunter=hunter.Id;u.HunterHit=hunter.State.LastHit;
        string why=hunter.Person.Name+"追击"+r.Person.Name;
        var report=Sortie(r,hunter,Tick,false);
        Schedule(report with{Chase=trail,Next=trail.End,Result=why},r.Person,hunter.Person);
    }
    // A retreat can run behind a friendly body. Only a fighter physically
    // between the two feet this tick can cut the pursuit short.
    bool CoveredRetreat(Duel d,Actor runner,Actor hunter,Pursuit trail,out bool allied){
        allied=false;
        if(trail.Start>=Tick||Campaigns.Find(c=>c.Id==d.CampaignId) is not {} c)return false;
        var mark=MotionAt(runner);var from=MotionAt(hunter);
        double dx=mark.X-from.X,dy=(mark.Y-from.Y)/Aspect,dd=dx*dx+dy*dy;
        if(dd<30*30)return false;
        foreach(int id in d.Unit!.Red?c.SideA:c.SideB){
            if(id==runner.Id||Get(id) is not {} friend||friend.End<=Tick||Area[friend.Site]!=Area[d.Site])continue;
            if(friend.Encounter is { } view){
                if(view.CampaignId!=c.Id||view.Live==null||view.Unit is not {Out:false})continue;
            }else if(!c.Marching(id)||!Armed(friend)||(!IsMarcher(friend)&&!OpenShop(friend)))continue;
            var p=MotionAt(friend);if(p.Airborne)continue;
            double x=p.X-from.X,y=(p.Y-from.Y)/Aspect;
            double t=(x*dx+y*dy)/dd;
            if(t<=0||t>=1||!Sight(Area[d.Site],from.X,from.Y,p.X,p.Y)||x*x+y*y>43*43||Math.Abs(x*dy-y*dx)>19*Math.Sqrt(dd))continue;
            c.Rescues++;
            allied=c.HomeCourt(id)!=c.HomeCourt(runner.Id);
            if(allied&&MemberOf(runner) is {} home&&MemberOf(friend) is {} helper&&Treaty(home,helper) is {} edge)
                AdjustTrust(edge,4);
            return true;
        }
        return false;
    }
    void PeelOff(Campaign c,List<FieldRow> field,int site){
        var busy=new HashSet<int>();
        foreach(var r in field){
            if(HunterFor(r,field,busy,false) is not {} hunter)continue;
            // Both clocks start exactly where the moving bodies are now.
            CommitFootwork(r.Person,r.Body);CommitFootwork(hunter.Person,hunter.Body);
            if(PlanPursuit(hunter.Person,r.Person) is not {} route)continue;
            busy.Add(r.Id);busy.Add(hunter.Id);
            LeaveLine(r);LeaveLine(hunter);
            ActiveDuels.Remove(r.View);ActiveDuels.Remove(hunter.View);
            SaveSortie(hunter,Sortie(hunter,r,Tick,false) with{Result="离阵追击"+r.Person.Name},true,null);
            StartHunt(c,r,hunter,route);
        }
        if(busy.Count==0)return;
        var remain=FieldOf(c,site);
        ChooseTargets(remain);
        foreach(var f in remain){
            if(f.Next==null&&busy.Contains(f.Focus))f.Next=remain.Find(e=>f.Enemy(e)&&e.Up);
            Publish(f);
        }
    }
}
