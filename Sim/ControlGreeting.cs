using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

// A passer-by keeps the destination and the reason for travelling, never
// an old foot or clock that would snap them back after a conversation.
public sealed record StrollFoot(double X,double Y);
public sealed record GreetingRoad(Work Work,int Site,int Target,int Focus,int Home,int Journey,
    double X,double Y,string Why,int CallingOn,bool MarketVisit,StrollFoot? Origin);
public sealed class GreetingStop {
    public int Other,Site;
    public long Deadline,OldUntil;
    public bool Discuss,Ready;
    public GreetingRoad? Road;
    // The panel is a view. Reopen it once after restoring a ready invitation.
    [JsonIgnore] public bool Shown;
}
public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public GreetingRoad? AfterGreeting;
    // The normal turnaround uses FromX/Y, which now denote the mid-walk stop.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public StrollFoot? StrollOrigin {get=>Act==Stroll?field:null;set=>field=value;}
}
public sealed partial class World {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public GreetingStop? Greeting;
    [JsonIgnore] public bool GreetingActive=>Greeting!=null;
    [JsonIgnore] public bool GreetingReady=>Greeting is {Ready:true,Shown:false};
    string greetingNotice="";
    public string TakeGreetingNotice(){
        string note=greetingNotice;greetingNotice="";return note;
    }
    public void TakeGreeting(){
        if(Greeting is {Ready:true} g)g.Shown=true;
    }
    // Reply before interrupting a road. Apply the same willingness, cooldown,
    // obligations and grudges as an ordinary meeting. Do not commandeer a
    // courier, a guard, a rescue, a running errand or an airborne passenger.
    bool CanAnswerGreeting(Actor p,Actor q){
        if(Solitary(p)||Solitary(q)||q.Encounter!=null||q.BusyField||q.Plan!=null||
            q.Party!=null||q.Alert!=null||q.Mind.Interrupted||q.Cargo.Count!=0||q.TalkWith!=0||
            q.Passenger||q.Guard||q.OnDuty||q.Refining||q.MeetWatching||q.GiftFrom!=null||
            q.HerbTrip!=null||q.TaskMine>=0||q.Seize||q.RescueBank>=0||q.MountainQuarry!=0||
            q.WarReturn!=0||MeetTrips.ContainsKey(q.Id)||MeetVisitors.ContainsKey(q.Id)||
            OutdoorPost(q)||Shuns(p,q.Id)||Shuns(q,p.Id)||!Willing(q,Talk))return false;
        if(!q.Moving)return q.Act is Rest or Meditate&&Receptive(q,Talk)&&(q.Until>Tick||!DueBeforeTalk(q));
        return Wild&&q.Act is Away or Wander or Return or Stroll or Rejoin&&q.Mode==Way.Field&&
            q.AirStep<0&&q.RestAfterEscape==0&&q.Leg is not {Style:Gait.Run}&&q.Wards is not {Count:>0};
    }
    bool FaceToFace(Actor p,Motion a,Motion b){
        int map=Area[p.Site];
        return CellsApart(a.X-b.X,a.Y-b.Y)<=2&&
            Maps[map].LandSegment(a.X,a.Y,b.X,b.Y)&&GroundClear(map,a.X,a.Y,b.X,b.Y)&&
            !ArrayWall(map,a.X,a.Y,b.X,b.Y,p);
    }
    public string? Greet(Actor target,bool discuss){
        greetingNotice="";
        if(Control is not {} c||Get(c.Id) is not {} p)return "尚未附身";
        if(Get(target.Id)!=target||target.End<=Tick||target==p)return "请先选中另一位在世修士";
        if(p.Child||target.Child)return "须双方均已成年";
        int map=OnMap(p);
        if(map<0||OnMap(target)!=map)return "对方不在本界";
        if(ControlCharging(p)||ControlCharging(target))return "出招中，暂不能交谈";
        if(p.TalkWith!=0)return "请先结束当前论道";
        if(p.Cargo.Count!=0||p.Party!=null||p.Plan!=null||p.BusyField||p.Encounter!=null||
           p.Passenger||p.Moving&&p.Act is not (Away or Wander or Stroll or Rejoin))return "手头有事，暂时不能赴会";
        if(!p.Moving&&ControlBlock() is {Length:>0} block)return block;
        if(Greeting is {} existing){
            if(existing.Other==target.Id&&existing.Discuss==discuss)return null;
            CancelGreeting();
        }
        var a=MotionAt(p);var b=MotionAt(target);
        if(a.Airborne||b.Airborne)return "请先等双方落地";
        if(CellsApart(a.X-b.X,a.Y-b.Y)>I("radius"))return "相隔太远，对方听不见招呼";
        if(!CanAnswerGreeting(p,target))return target.Name+"眼下不便相见";
        var m=Maps[map];
        int from=m.CellAt(a.X,a.Y),to=m.CellAt(b.X,b.Y);
        int[]? path=null;
        if(Wild){
            if(!m.Land(from)||!m.Land(to))return "附近没有安全落脚处";
            if(!FaceToFace(p,a,b)){
                path=landSearch.Find(m,from,to,WalkingStyle(p),256,Houses(map),forbidden:ArrayPath(p,from));
                if(path==null||path.Length>I("radius")*2+1)return "近处无路可通，请绕近些再招呼";
            }
        }else if(p.Site!=target.Site)return "须先抵达同一地点";
        if(p.Moving&&StopOnGround(p) is {Length:>0} reason)return reason;
        ControlIdle(p);
        var stop=new GreetingStop{Other=target.Id,OldUntil=target.Until,Discuss=discuss};
        if(target.Moving){
            stop.Road=new(target.Act,target.Site,target.Target,target.Focus,target.Home,target.Journey,
                target.ToX,target.ToY,target.Why,target.CallingOn,target.MarketVisit,
                target.Act==Stroll?target.StrollOrigin??new(target.FromX,target.FromY):null);
            StandAtFoot(target,map,to,b);
            Set(target,Rest,Month,"听见"+p.Name+"招呼，停下等候");
            target.Facing=Motion.Direction(a.X-b.X,a.Y-b.Y,target.Facing);
        }
        stop.Site=target.Site;c.TargetId=target.Id;Greeting=stop;
        if(path!=null){
            // No flight, no chase. The last step is shortened as soon as
            // their feet are within speaking distance on unobstructed land.
            p.Step=null;p.X=a.X;p.Y=a.Y;
            FollowField(p,stop.Site,b.X,b.Y,path,p.Site==stop.Site?Rejoin:Away,
                "应声走近"+target.Name);
            p.Focus=stop.Site;c.Order="行走";
            greetingNotice=target.Name+"应声等候，正走近对方";
        }
        stop.Deadline=(path==null?Tick:p.Until)+2*Month;
        target.Until=Math.Max(target.Until,stop.Deadline+1);
        Groups();
        if(path==null)return CompleteGreeting(p,target,stop);
        return null;
    }
    string? CompleteGreeting(Actor p,Actor q,GreetingStop g){
        if(p.Moving||p.Site!=q.Site){
            // As with other building approaches, the site is the address of
            // the meeting. Preserve the exact foot, never stack both bodies.
            StandAtFoot(p,Area[q.Site],Cell(q.Site),MotionAt(p));
            ControlIdle(p);Groups();
        }
        if(!CanMeet(p,q)){CancelGreeting();return q.Name+"眼下不便相见";}
        p.Facing=Motion.Direction(q.X-p.X,q.Y-p.Y,p.Facing);
        q.Facing=Motion.Direction(p.X-q.X,p.Y-q.Y,q.Facing);
        if(!g.Discuss){g.Ready=true;return null;}
        string error=ControlTalk(q);
        CancelGreeting();
        if(error.Length!=0)return error;
        greetingNotice="与"+q.Name+"论道，互验证悟";
        return null;
    }
    public void StepGreeting(){
        if(Greeting is not {} g)return;
        var p=Get(PossessedId);var q=Get(g.Other);
        if(p==null||q==null||Control!.TargetId!=g.Other||DirectX!=0||DirectY!=0||
           p.Encounter!=null||p.BusyField||p.Party!=null||p.Plan!=null||q.Encounter!=null||
           q.Moving||q.BusyField||q.Site!=g.Site||q.Plan!=null||q.Party!=null||
           q.Act is not (Rest or Meditate)||OnMap(p)!=OnMap(q)||p.Moving&&p.Target!=g.Site){
            CancelGreeting();return;
        }
        if(Tick>=g.Deadline){
            CancelGreeting();greetingNotice="未能及时相见，对方已告辞";return;
        }
        if(g.Ready)return;
        if(FaceToFace(p,MotionAt(p),MotionAt(q))){
            if(CompleteGreeting(p,q,g) is {} error)greetingNotice=error;
        }else if(!p.Moving){
            CancelGreeting();greetingNotice="近处受阻，未能走到对方身旁";
        }
    }
    public void CancelGreeting(){
        if(Greeting is not {} g)return;
        Greeting=null;greetingNotice="";
        if(!g.Ready&&Control is {Order:"行走"}&&Get(PossessedId) is {Moving:true,Encounter:null,BusyField:false} p&&
            p.Target==g.Site&&p.Mode==Way.Field)StopOnGround(p);
        if(Get(g.Other) is not {} q||q.End<=Tick)return;
        if(q.TalkWith==PossessedId&&q.TalkWith!=0){q.AfterGreeting=g.Road;return;}
        if(q.Site!=g.Site||q.Moving||q.BusyField||q.Encounter!=null||q.Plan!=null||q.Party!=null||
            q.Act is not (Rest or Meditate))return;
        if(g.Road is {} road)ResumeGreetingRoad(q,road);
        else if(q.Until==g.Deadline+1)q.Until=Math.Max(Tick+1,g.OldUntil);
    }
    void ResumeAfterTalk(Actor q){
        if(q.AfterGreeting is not {} road)return;
        q.AfterGreeting=null;
        if(q.Act==Rest&&!q.BusyField&&!q.Moving&&q.Encounter==null&&q.Plan==null&&
           q.Party==null&&q.End>Tick&&!IsPossessed(q))ResumeGreetingRoad(q,road);
    }
    void ResumeGreetingRoad(Actor q,GreetingRoad road){
        int map=Area[q.Site];var m=Maps[map];var foot=MotionAt(q);
        int from=m.CellAt(foot.X,foot.Y),to=m.CellAt(road.X,road.Y);
        if(map!=Area[road.Site]||!m.Land(from)||!m.Land(to)){
            Halt(q,"旧路已断，另择去处");return;
        }
        var path=from==to&&GroundClear(map,foot.X,foot.Y,road.X,road.Y)?[from]:
            landSearch.Find(m,from,to,WalkingStyle(q),4096,Houses(map),forbidden:ArrayPath(q,from));
        if(path==null){Halt(q,"原路已阻，另择去处");return;}
        q.Step=null;q.X=foot.X;q.Y=foot.Y;
        q.Site=road.Site;q.Home=road.Home;q.Focus=road.Focus;q.Journey=road.Journey;
        q.CallingOn=road.CallingOn;q.MarketVisit=road.MarketVisit;
        FollowField(q,road.Target,road.X,road.Y,path,road.Work,road.Why);
        q.StrollOrigin=road.Origin;
        Groups();
    }
    internal void ValidateGreeting(){
        bool ValidOrigin(int site,StrollFoot origin)=>double.IsFinite(origin.X+origin.Y)&&
            Maps[Area[site]].CellAt(origin.X,origin.Y)>=0;
        bool Valid(GreetingRoad r)=>r.Work is Away or Wander or Return or Stroll or Rejoin&&
            ValidSite(r.Site)&&ValidSite(r.Target)&&ValidSite(r.Home)&&Area[r.Site]==Area[r.Target]&&
            r.Why!=null&&double.IsFinite(r.X+r.Y)&&Maps[Area[r.Target]].CellAt(r.X,r.Y)>=0&&
            (r.Origin==null||r.Work==Stroll&&ValidOrigin(r.Site,r.Origin))&&
            (r.Work is Stroll or Rejoin?r.Target==r.Site:r.Target!=r.Site&&(r.Work==Return||ValidSite(r.Focus)));
        if(Greeting is {} g&&(Control==null||g.Other!=Control.TargetId||Get(g.Other) is not {} q||
            q.Site!=g.Site||g.Deadline<=Tick||g.OldUntil<0||g.Ready&&g.Discuss||g.Road!=null&&!Valid(g.Road)))
            throw new InvalidDataException("附身邀约记录异常");
        foreach(var actor in People)
            if(actor.AfterGreeting is {} road&&(actor.TalkWith==0||!Valid(road))||
               actor.StrollOrigin is {} origin&&!ValidOrigin(actor.Site,origin))
                throw new InvalidDataException("论道后的原行程异常");
    }
}
