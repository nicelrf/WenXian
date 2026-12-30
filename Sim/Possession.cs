using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

// Identity and suspended intention survive a save. The actor remains the only owner
// of body, route, encounters, inventory and memories. Nothing is replayed on exit.
public sealed partial class Possession {
    public int TargetId;
    public bool Run,FreeCast;
    // Selections are by name. An empty stack must not bind the next spell to the same key.
    public string?[] Slots=new string?[5];
    public int Id,Goal,Mood,Site,Destination=-1,Person;
    public long Started,Remaining;
    public Work Previous;
    public string Intent="",Reason="",Order="";
    public bool Withhold,DirectFlight,KeepRelic;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public SoloTrip Trip;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int Subject;
    public long AwaitReply;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int ArrayCampaign,ArrayCorner;
    public Thought? Voice;
}

public sealed partial class World {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public Possession? Control;
    [JsonIgnore] public int DirectX,DirectY;
    [JsonIgnore] public int PossessedId=>Control?.Id??0;
    [JsonIgnore] public string PossessionNote {get;private set;}="";
    public bool IsPossessed(Actor p)=>Control?.Id==p.Id;

    internal void ValidatePossession(){
        ValidateGreeting();
        if(Control is not {} c)return;
        if(c.TargetId<0||c.TargetId>Seq||c.TargetId==c.Id||c.Slots is not {Length:5}||c.Id<=0||Get(c.Id) is not {} p||c.Started<0||c.Started>Tick||!ValidSite(c.Site)||
            (c.Destination!=-1&&!ValidSite(c.Destination))||!Enum.IsDefined(c.Previous)||c.Remaining<0||
            c.Person<0||c.Person>Seq||c.Person==p.Id||c.Intent==null||c.Order==null||c.Reason==null||
            !Enum.IsDefined(c.Trip)||c.Subject<0||c.Trip==SoloTrip.Travel&&c.Subject!=0||
            c.Trip==SoloTrip.Shrine&&c.Subject>=Laws.Count||c.Trip==SoloTrip.Estate&&(c.Subject==0||c.Subject>Seq)||
            c.Goal!=p.Goal||c.Mood!=p.Mood||c.Intent!=p.Intent||p.Voice!=null||
            c.AwaitReply<0||c.AwaitReply>0&&(p.Incoming is not {Depart:0} note||note.Reply!=c.AwaitReply||note.Reply<=Tick||note.Purpose==Visit)||
            c.ArrayCampaign<0||(uint)c.ArrayCorner>=4||c.ArrayCampaign==0&&c.ArrayCorner!=0||
            p.Child&&(c.DirectFlight||c.KeepRelic||c.AwaitReply>0||c.ArrayCampaign!=0)||
            c.Voice is {} v&&(v.Tick<0||v.Tick>c.Started||!Enum.IsDefined(v.Kind)||!Enum.IsDefined(v.Topic)||string.IsNullOrWhiteSpace(v.Text)))
            throw new InvalidDataException("附身者或接管前的记录异常");
    }
    static string ControlSource(Deed kind)=>kind switch{
        Deed.Grief or Deed.Bereaved or Deed.Inherit or Deed.Injured or Deed.Evidence or Deed.Ward or
        Deed.Counsel or Deed.Obsession or Deed.Tempered or Deed.ComingOfAge=>"附身期间，",
        _=>"天道附身，"
    };

    public bool Possess(Actor p){
        if(p.Encounter is {MeetPriority:>0}||InMeetRite(p)){PossessionNote="擂台斗法期间仅可观战";return false;}
        if(Control!=null){PossessionNote="须先退出当前附身";return false;}
        if(Get(p.Id)!=p||p.End<=Tick){PossessionNote="此人已不在世";return false;}
        if(p.GiftFrom is {} sender)ReturnGift(sender,"天道接管使者");
        int person=p.Act switch{
            Visit or Keep or Aid or Invite=>p.VisitWho,
            Teach or Learn or Talk=>p.Focus,
            _=>p.Plan is {} plan?(plan.Host==p.Id?plan.Guest:plan.Host):0
        };
        Control=new(){
            Id=p.Id,Started=Tick,Goal=p.Goal,Mood=p.Mood,Intent=p.Intent,Voice=p.Voice,
            Previous=p.Act,Reason=p.Why,Remaining=Math.Max(0,p.Until-Tick),Site=p.Site,
            Destination=p.Moving&&!p.Passenger?p.Target:p.Plan?.Site??-1,
            Person=person==p.Id?0:person,Withhold=p.Withhold
        };
        p.Voice=null;
        // No automatic sale. The owner may explicitly reopen consignment while held.
        p.Withhold=true;
        if(p.Child)EndPastime(p);
        else if(!p.Passenger){
            // A trip, a disciple's reply and an actual rescue are physical commitments.
            // Keep their single original deadlines and reverse references until cancelled.
            bool keep=p.Party!=null||p.Plan is {Purpose:Summon or Invite}||p.Act==Aid;
            if(p.Plan is {Purpose:Visit} m)BreakPromise(m,p,"天道附身，旧约暂止");
            if(p.Act==Revenge&&p.Ties?.Cases is {} cases)foreach(var d in cases)d.Travelling=false;
            if(!keep&&p.Act is Visit or Keep or Aid or Invite){p.VisitWho=0;p.Concern="";}
            // Physical commitments such as an already paid refinement, an injury,
            // a mine shift or a live fight retain a single original deadline.
            if(!keep&&p.Encounter==null&&!p.BusyField){
                if(p.Moving){
                    if(p.RestAfterEscape==0&&StopOnGround(p)!=""&&p.Act is not (Stroll or Rejoin or Lodge or Arrive)){
                        CancelHerbTrip(p);p.ProduceTrip=null;p.Act=Away;p.Focus=p.Target;p.Why="天道附身，待此段行程落地";
                    }
                }else if(p.Act is not (Retreat or Heal or Teach or Learn or Aid)){
                    ControlIdle(p);
                }
            }
            if(p.TradingAt>=0||OpenShop(p))RefreshOffers(p);
        }
        BeginPlayerBattle(p);
        PossessionNote="已附身"+p.Name+"，原志向和心情暂存";
        return true;
    }
    void EndPossessionOnDeath(Actor p){
        DirectX=DirectY=0;
        CancelGreeting();
        EndControlTravel();
        EndControlCombat();
        EndPlayerBattle(p);
        ReturnGroupMail(p);
        Control=null;
        PossessionNote=p.Name+"身故，附身结束";
    }
    void ReturnGroupMail(Actor p){
        foreach(var o in Outings)if(o.PendingGuest==p.Id&&Get(o.Leader) is {} host){
            o.PendingGuest=0;
            o.Deadline=host.Until=Tick+1;
        }
    }
    string ReviewFormerOrder(Actor p,Possession c){
        if(c.Person>0){
            if(Get(c.Person) is not {} q)return p.KnowsDeath(c.Person)?
                Who(c.Person)+"已故，原定"+Lore.Actions[(int)c.Previous]+"作罢":"未能联系上"+Who(c.Person)+"，另作打算";
            if(c.Destination>=0&&CanRecognize(p,q)&&q.Site!=c.Destination)return q.Name+"已离开原地，旧约不再适用";
        }
        if(c.Destination>=0&&Wild&&!Maps[Area[c.Destination]].Land(Cell(c.Destination)))
            return "旧目的地已不可到达，另作打算";
        if(p.Site!=c.Site)return "行止已变，按此地近况重作打算";
        return "附身已止，依眼前处境重新打算";
    }
    public bool ReleasePossession(){
        if(Control is not {} c||Get(c.Id) is not {} p){PossessionNote="尚未附身";return false;}
        string reason=ReviewFormerOrder(p,c);
        DirectX=DirectY=0;
        CancelGreeting();
        EndControlTravel();
        EndControlCombat();
        EndPlayerBattle(p);
        p.Mood=c.Mood;p.Goal=c.Goal;p.Intent=c.Intent;p.Voice=c.Voice;p.Withhold=c.Withhold;
        if(c.AwaitReply>0&&p.Incoming is {} reply&&Get(reply.Guest) is {} sender){
            sender.Invitation=p.Incoming=reply with{Reply=Tick+1};
            sender.Until=Tick+1;
        }
        ReturnGroupMail(p);
        if(p.Alert is {} alert&&alert.Delivered<=Tick&&p.Act!=Aid&&Get(alert.Patient) is {} patient&&patient.Mind.Request==alert){
            if(patient.Until<=Tick+2||p.Moving)Dismiss(patient,false);
            else {
                var resumed=alert with{Delivered=Tick+1};
                p.Alert=patient.Mind.Request=resumed;
                appeals.Enqueue(resumed,(resumed.Delivered,resumed.Patient));
            }
        }
        if(!p.Child&&!p.Passenger&&p.Encounter==null&&!p.BusyField&&!p.Moving&&p.Plan==null&&p.Act is Rest or Meditate or Calm){
            p.VisitWho=0;p.Focus=0;
            Set(p,Rest,OpeningRest(p),reason);
        }
        if(p.TradingAt>=0||OpenShop(p))RefreshOffers(p);
        Control=null;PossessionNote=reason;
        return true;
    }

    public string ControlStatus(){
        if(Control is not {} c||Get(c.Id) is not {} p)return "尚未附身";
        if(p.Child)return ChildhoodDetail(p);
        if(p.Passenger)return "随监护人行至下一站";
        if(p.Pilot!=null)return PilotStatus(p);
        if(OpeningBody(p) is {} prep){
            if(prep.Cast is {Resolved:0} shot)return shot.Blow.Move+" · "+(Tick>=shot.Release?"已出招":CanSteer(shot,Tick)?"蓄力中，鼠标瞄准":"蓄势中");
            if(prep.Pack!=null)return prep.WolfWindup?"唤狼":prep.HealRelease>Tick?
                (prep.HealWolf>0?WolfCare:BoostWolves):"灵狼随行";
            if(prep.Ready>Tick)return $"调息 {(prep.Ready-Tick)/10d:0.0} 秒";
        }
        if(Steering)return c.Run?"跑步":"行走";
        if(p.Step?.Passage!=null&&!p.Moving)return p.Action();
        if(p.Encounter!=null||p.BusyField)return p.Action();
        if(p.Party is {} o)return OutingInfo(o);
        if(p.Plan is {} m)return PromiseText(p,m,Tick);
        if(p.Moving)return (p.CrossingId!=0?"跨界至":TravelLabel(p)+"至")+Place(p.Target);
        if(p.Mind.Request is {} plea)return "养伤 · 已向"+Who(plea.Helper)+"求援";
        if(c.DirectFlight)return "准备起飞 · 右键选落点，空格取消";
        if(p.Act==Rest)return c.Order switch{"百工"=>"按百工安排制作","休息"=>"原地歇息","照料灵狼"=>"照料灵狼","寻徒"=>p.Why,_=>"等待指令"};
        return p.Action()+" · 余"+Math.Max(0,p.Until-Tick)+"刻";
    }
    public string ControlBlock(){
        if(Get(PossessedId) is not {} p)return "尚未附身";
        if(p.Child)return "";
        if(p.Passenger)return "正在随监护人赶路";
        if(p.Encounter!=null)return "交锋中，请用斗法指令";
        if(p.Pilot!=null)return "飞行中，请先按空格着陆";
        if(p.BusyField)return "正在"+p.Action();
        if(p.Party!=null||p.Plan!=null)return "已有约在身，可按 Z 辞别";
        if(p.Moving)return "正在赶路，可先停步";
        if(p.Act is Heal or Retreat or Teach or Learn or Aid)return "正在"+p.Action();
        return "";
    }
    void ControlIdle(Actor p){
        if(p.Child||p.Passenger||p.BusyField||p.Encounter!=null||p.Moving)return;
        Control!.Order="";Control.DirectFlight=false;Control.Trip=SoloTrip.Travel;Control.Subject=0;
        p.Pending=-1;p.Focus=p.VisitWho=0;p.Target=-1;
        Set(p,Rest,Year,"天道附身，等待指令");
    }
    // Stop at the interpolated foot, never at the start or projected destination.
    // A crossing or an airborne segment must first reach a legal landing.
    string StopOnGround(Actor p,bool land=false){
        if(AboardMeetBoat(p))return "大会飞舟按既定行程飞行";
        if(p.CrossingId!=0||p.RestAfterEscape>0||!Wild)return "待此段行程落地后再行动";
        int map=Area[p.Site];var m=Maps[map];var foot=MotionAt(p);int cell=m.CellAt(foot.X,foot.Y);
        if(foot.Airborne&&!land)return "飞行途中，按空格在脚下着陆";
        if(!m.Land(cell)&&!(land&&cell>=0&&m.Cells[cell]==3&&LocalFlight(p))||
            land&&!GroundClear(map,foot.X,foot.Y,foot.X,foot.Y))return "下方无安全落脚处，继续原航程";
        CancelControlTrip(p);
        StandAtFoot(p,map,cell,foot);
        ControlIdle(p);
        Groups();
        return "";
    }
    void StandAtFoot(Actor p,int map,int cell,Motion foot){
        p.Step=null;p.Leg=null;p.Route=null;p.Footpath=null;p.FourWayLeg=false;
        p.Entry=p.Exit=p.AirRatio=0;p.AirStep=-1;p.Mode=Way.Road;p.Facing=foot.Facing;
        p.X=p.FromX=p.ToX=foot.X;p.Y=p.FromY=p.ToY=foot.Y;
        p.Site=Locate(map,cell);p.Target=-1;
        if(p.Act==Construct&&MemberOf(p) is {} court)ReleaseBuilder(court,p);
        p.Act=Rest;
        if(p.Wards!=null)Accompany(p,false);
        if(!p.Settled)p.Home=WildHome(p);
        p.Journey=p.Home==p.Site?0:1;
    }
    public string ControlStop(){
        if(Get(PossessedId) is not {} p)return "尚未附身";
        if(p.Child)return ControlWork(Rest);
        if(p.Passenger||p.Encounter!=null||p.BusyField)return ControlBlock();
        Control!.DirectFlight=false;
        if(p.Moving)return StopOnGround(p);
        CancelControlTrip(p);
        if(p.Act is Teach or Learn&&Get(p.Focus) is {} partner&&partner.Focus==p.Id)
            Halt(partner,"天道附身，授业中止");
        else if(p.Act is Heal or Aid||p.Refining)return "伤势或炼化尚未结束";
        ControlIdle(p);return "";
    }
    public string ControlMove(int map,int cell){
        if(Get(PossessedId) is not {} p)return "尚未附身";
        if(p.Child)return "未成年须随监护人出行";
        if((uint)map>=(uint)Maps.Length)return "地图不存在";
        if(p.Encounter!=null||p.BusyField||p.Passenger)return ControlBlock();
        if(p.Party!=null||p.Plan!=null||p.Act==Aid)return "先按 Z 辞别或结束救援";
        if(InCampaign(p)&&map!=Area[p.Site])return "出征中不能离开本界";
        if(Control!.DirectFlight)return ControlFly(map,cell);
        var m=Maps[map];
        if(!m.Land(cell)&&!(Wild&&(uint)cell<m.Cells.Length&&m.Cells[cell]==3&&LocalFlight(p)))
            return "请选择可落脚的地面";
        if(p.Moving&&!p.Passenger&&p.Encounter==null&&!p.BusyField&&StopOnGround(p) is {Length:>0} halt)return halt;
        if(ControlBlock() is {Length:>0} busy)return busy;
        int dest=Locate(map,cell);
        if(dest<0)return "此地无法落脚";
        if(dest==p.Site)return "已在此地";
        if(Next(p,dest)<0)return RouteHint(p,dest);
        string err=TravelLeg(p,dest,InCampaign(p)?Wander:Away,"天道附身，前往"+Place(dest),true,false);
        if(err!="")return err;
        p.Focus=dest;p.Journey=1;p.Depth=0;
        Control!.Order="赶路";Control.Trip=SoloTrip.Travel;Control.Subject=0;
        if(IsGreatWild(map)&&Area[p.Site]==map&&p.Moving)CheckWildDeparture(p,map);
        FactOf(p,Deed.Leave,"自"+Place(p.Site)+"启程，往"+Place(dest),personal:true);
        Groups();
        return "";
    }
    void ControlArrival(Actor p,bool crossed){
        if(p.Act==Construct&&MemberOf(p) is {} court)ReleaseBuilder(court,p);
        if(Control!.Order=="赶路"&&ValidSite(p.Focus)&&Area[p.Focus]!=Area[p.Site]){
            Travel(p,p.Focus,p.Act,p.Why,true);
            return;
        }
        p.Act=Rest;
        if(Control!.Order=="行走"){
            // Individual arrow steps are local motion, not separate trips.
            if(p.Home==p.Site)p.Journey=0;
            ControlIdle(p);return;
        }
        if(!crossed)FactOf(p,Deed.Reach,"抵"+Place(p.Site),personal:true);
        CountTrip(p);
        bool delivery=Control!.Order=="交货";
        bool ordered=Control.Order=="赶路";
        var trip=Control.Trip;int subject=Control.Subject;
        ControlIdle(p);
        if(ordered&&Chance(InjuryRisk(p))){RoadWound(p);return;}
        if(ordered&&trip!=SoloTrip.Travel)FinishSoloTrip(p,trip,subject);
        if(delivery&&p.Cargo.Count>0&&VaultSite(p.Cargo[0])==p.Site){
            Control.Order="交货";
            if(!DeliverCargo(p,p.Cargo[0])||!p.Moving)Control.Order="";
        }
    }
    void ControlMonth(Actor p){
        if(p.Act==Rest&&Control!.Order=="照料灵狼"&&p.Path==Discipline.Spirit)TendWolves(p);
        if(p.Corresponding&&p.Invitation is {} visit)StudyWhileWaiting(p,visit);
        if(p.Act==Meditate)Practice(p,Rate(p)*ArrayCultivation(p)/12);
        if(p.OnDuty&&p.Plan is {} m){
            if(p.Act==Keep||m.Depart>0&&m.Purpose==Invite){
                if(CanMeditateHere(p))Practice(p,Rate(p)/12);
            }
            else StudyWhileWaiting(p,m);
        }
        if(p.Act==Rest&&Control!.Order=="百工"&&p.Shop.Next<=Tick&&OpenShop(p)){
            WorkAtBench(p);
            RefreshOffers(p);
        }
        if(p.Arts.Count>0||p.Stress>0||p.DarkPath)ResolveStress(p);
        if(p.Demon>0)TendMind(p);
    }
}
