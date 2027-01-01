using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;

namespace WenXian.Sim;
public sealed partial class World {
    // One weighted draw in the highest eligible tier. If execution fails, wait and reassess
    // on a later tick instead of repeatedly drawing a new desire on the same tick.
    internal Work Choose(MindFrame f){
        f.Draw=-2;f.Rolled=false;
        int tier=0;double total=0;Work last=Rest;
        foreach(var k in Mind.Nodes){
            int i=(int)k;if(!f.Available(k)||f.Priority[i]<tier)continue;
            if(f.Priority[i]>tier){tier=f.Priority[i];total=0;}
            last=k;total+=f.Weight[i];
        }
        if(total<=0)return Rest;
        f.Draw=Pick(1000000);f.Rolled=true;
        double roll=f.Draw*total/1000000d;
        foreach(var k in Mind.Nodes){
            int i=(int)k;
            if(f.Priority[i]==tier&&f.Available(k)&&(roll-=f.Weight[i])<0)return k;
        }
        return last;
    }
    void Decide(Actor a){
        if(IsPossessed(a)){ControlIdle(a);return;}
        if(a.Act is Teach or Learn&&a.Pending!=-1)return;
        if(a.Incoming is {Purpose:Visit,Depart:>0} due&&due.Expires<Tick)BreakPromise(due,a,"约期已过");
        if(ReconsiderIdle(a))return;
        if(!a.Devil){
            for(int i=0;i<shrines.Count;i++){
                var law=shrines[i];
                if(law.Shrine!=a.Site||!law.RuinOpen||!CanStudy(a,law)||!Chance(C("take")))continue;
                DiscoverRuin(a,law);break;
            }
        }
        if(!Wild&&!a.Devil&&a.Journey==2&&a.Site!=a.Home&&MemberOf(a)==null&&
            Chance(PersonalChance(C("settle"),50+(a.Values[2]-50)*.15,(a.Temper.Prudence+100-a.Temper.Curiosity)*.5))){
            a.Home=a.Site;a.Journey=0;a.Concern="";
            FactOf(a,Deed.Move,"卜居"+Place(a.Site));
        }
        if(a.Beloved!=0&&a.KnowsDeath(a.Beloved))ReconsiderInterest(a);
        if(a.Appointment!=null&&TimeForCompany(a)&&!DueBeforeTalk(a)&&AttendDate(a))return;
        if(!Wild&&a.Family?.Mate>0&&TimeForCompany(a)&&FamilyJourney(a))return;
        if(MountainChoice(a))return;
        // Returning hunters always finish their expedition. Those at home
        // compare local work and shelter before setting out for materials.
        if(Mountains!=null&&(IsGreatWild(Area[a.Site])||!NeedsLivelihood(a))&&WildChoice(a))return;
        if(Wild&&FieldChoice(a))return;
        if(OnPassage(a)&&a.Plan==null&&!a.OnDuty){
            Halt(a,"让开通路，往外走");return;
        }
        if(a.Ties!=null)Reconsider(a);
        var f=a.Mind.Begin();
        Observe(a,f);
        f.Guided=a.Mind.Guided=false;
        f.Choice=Choose(f);
        TraceDecision(a,f);
        // Keep a voluntary detour reserved until Set confirms real movement.
        if(a.Invitation is {} agreed&&f.Choice!=Keep&&!(agreed.Depart>0&&Detour(f.Choice))){
            if(agreed.Meet==0)f.Plan=null;
            BreakPromise(agreed,a,a.Name+(f.Choice==Aid?"赶去救人":"另有要事"));
        }
        if(f.MayDecline&&f.Choice==Meditate&&Get(f.Patient) is {} rejected)
            RefusePlea(a,rejected,f);
        if(a.Alert is {} note&&note.Delivered<=Tick&&Get(note.Patient) is {} hurt&&
            (f.Choice!=Aid||f.Patient!=note.Patient))Dismiss(hurt,false);
        ActOn(a,f);
        f.Reason=a.Why;
    }
    void Forced(Actor a,Work k,bool guided=false){
        // Arrival-only ticks can still cause lessons and injuries. A forced
        // frame must not inherit a pre-save snapshot of the previous crowd.
        if(guided||groupedAt!=Tick){
            if(!guided&&Wild&&People.Count>=2048){SyncActivity();Groups(true);}
            else Groups();
        }
        var f=a.Mind.Begin();Observe(a,f);
        f.Draw=-1;
        f.Guided=a.Mind.Guided=guided;f.Choice=k;
    }
    void ActOn(Actor a,MindFrame f){
        var k=f.Choice;
        switch(k){
            case Malice:YieldToMalice(a,f);return;
            case Court:case Raise:ChooseFamily(a,f);return;
            case Revenge:case Reconcile:AnswerDispute(a,f);return;
            case Calm:
                Set(a,Calm,Year,a.Devil?"心魔失制，先稳住心神":a.DarkPath?"神志已清，静心消解余患":"心绪难平，收摄心神");
                Passing(a,"这几日，还是暂缓运功为好。");return;
            case Retreat:
                if(f.Pill&&BeginRefining(a,false))return;
                MendBeforeRetreat(a);
                Set(a,Retreat,RetreatTicks(a),"本境修为已满，闭关冲击"+Ranks[a.Rank+1]);
                Think(a,VoiceTopic.Retreat,Ranks[a.Rank+1]);return;
            case Teach:case Learn:{
                var teacher=k==Teach?a:Get(f.Teacher);var pupil=k==Teach?Get(f.Student):a;
                int art=teacher==null||pupil==null?-1:CanPass(teacher,pupil);
                if(k==Learn&&art>=0&&WaitForSenior(teacher!,a,art))return;
                if(art>=0&&StartLesson(teacher!,pupil!,art,a))return;
                WaitAfter(a,k,Inhibit.Gone,"师徒暂时无法相聚");return;
            }
            case Seek:SeekPupil(a);return;
            case Stroll:
                if(!TryStroll(a))WaitAfter(a,k,Inhibit.Road,"山野难行，稍后再寻落脚处");
                return;
            case Work.Return:
                if(AvoidRoad(a,a.Home)||Next(a,a.Home)<0){WaitAfter(a,k,Inhibit.Road,"归路受阻，留在此处重择归期");return;}
                Travel(a,a.Home,k,a.Wards is {Count:>0}?"携幼归家，早些安顿":a.Goal==4?"挂念故乡，动身回去":"游历已毕，动身回乡");return;
            case Aid:{
                var b=Get(f.Patient);
                if(b==null){WaitAfter(a,k,Inhibit.Gone,"伤者已离开");return;}
                if(b.Site==a.Site){Tend(a,b);return;}
                if(Next(a,b.Site)<0){WaitAfter(a,k,Inhibit.Road,"想去救护"+b.Name+"，却无路可往");return;}
                b.Mind.Rescuer=a.Id;a.VisitWho=b.Id;
                StartJourney(a,b.Site,Aid,"闻"+b.Name+"负伤，赶往"+Place(b.Site)+"救护");
                if(f.Motive!=null)Think(a,f.Motive);else Think(a,VoiceTopic.ToAid,b.Name,b.Id);
                return;
            }
            case Invite:
                if((f.Companion==0||Wild&&CouldInvite(a)&&Chance(40))&&SuggestOuting(a,f))return;
                if(f.Companion==0){WaitAfter(a,k,Inhibit.NoAlly,"同道各有要事，改日再约");return;}
                goto case Summon;
            case Summon:StartJoint(a,f,k);return;
            case Keep:{
                var m=a.Invitation!;var host=Get(m.Host)!;
                a.VisitWho=m.Host;
                StartJourney(a,m.Site,Keep,"与"+host.Name+"有约，前往"+Place(m.Site)+"相见");
                if(a.Act==Keep){
                    if(m.Meet==0)f.Plan=a.Invitation=host.Incoming=m with{Meet=a.Until,Expires=a.Until+I("messageGrace")*Month};
                    React(a,"既与"+host.Name+"约好，便要准时赴约。");
                }
                return;
            }
            case Away:case Wander:case Explore:case Visit:{
                Actor? contact=k==Visit?Get(f.Friend):null;
                if(contact!=null&&SendLetter(a,contact,f))return;
                int dest=k switch{Visit=>contact!=null?VisitSite(a,contact):-1,Explore=>f.Ruin,_=>Destination(a,true)};
                if(dest<0||dest==a.Site||AvoidRoad(a,dest)||Next(a,dest)<0){WaitAfter(a,k,Inhibit.Road,"暂无可行道路，留在本地歇脚");return;}
                if(k==Wander&&a.Site!=a.Home){
                    if(a.Journey==1)FactOf(a,Deed.Roam,"暂缓归期，转而云游");
                    a.Journey=2;a.Focus=dest;
                    Travel(a,dest,Wander,"意犹未尽，延长归期");
                    Passing(a,"此番不必急着回去，不妨再往前走走。");return;
                }
                if(k==Visit){a.VisitWho=f.Friend;a.Concern="惦念好友"+Who(f.Friend);}
                string why=k switch{
                    Visit=>"前往"+Place(dest)+"寻访"+Who(f.Friend),Explore=>"沿途寻访前人遗迹",
                    Wander=>"想走遍四方，沿途修行",_=>a.Mood<0?"情绪低落，出门散心":"寻访山川，增长见闻"
                };
                StartJourney(a,dest,k,why);return;
            }
            case Talk:
                var peer=Get(f.Partner);
                if(peer==null||!BeginTalk(a,peer,Month*3))
                    WaitAfter(a,Talk,Inhibit.NoPartner,"未遇得闲的同道，改日再叙");
                return;
            case Meditate:
                if(!CanMeditateHere(a)){SeekMeditationGround(a);return;}
                bool tookSeat=ContestSeat(a,f);
                Set(a,Meditate,I("rest")*Month,tookSeat||f.MayDecline?f.Motive!:a.Ties?.ResolveUntil>Tick?"暂忍旧怨，勤修以图来日":a.GriefUntil>Tick?"思念先师，独自静修":a.Goal==0?"追求长生，积累修为":trainingText[a.Site]);
                if(f.MayDecline&&Get(f.Patient) is {} patient)ShowMoment(Gesture.Refuse,patient,a);
                if(tookSeat)React(a,$"明知{Who(f.Partner)}也在修行，我还是抢了这地方。");
                else if(!f.MayDecline)Passing(a,a.Mood<0?"暂把心事搁下，静坐一阵。":
                    Leans(a,60320,Types[a.Type][0]=='E',a.Temper.Social)?"今日且静坐，明日再与同道相聚。":"此地清静，恰好凝神吐纳。");return;
            default:
                if(!IdleActivity(a))Set(a,Rest,Month,"诸念暂息，稍后再作打算",waiting:true);
                return;
        }
    }
    void WaitAfter(Actor a,Work k,Inhibit why,string text){
        Defer(a,k,why);Halt(a,text);
        if(why is Inhibit.NoPartner or Inhibit.NoAlly or Inhibit.Road&&
           k is Away or Wander or Visit or Talk or Invite&&IdleActivity(a))return;
        Passing(a,why switch{
            Inhibit.NoPartner=>"今日无人相谈，且把疑惑记下。",
            Inhibit.Refused=>"收徒讲究缘分，不急于这一时。",
            Inhibit.Road when k==Stroll=>"这一带难以下脚，先歇一歇吧。",
            Inhibit.Road=>"此路难行，容我另寻一条路。",
            Inhibit.Gone when k==Aid=>"此行已无必要，先回去吧。",
            _=>"今日未能如愿，改日再试吧。"
        });
    }
    void SeekPupil(Actor a,bool arrived=false){
        var group=Local[a.Site];int start=group.Count==0?0:Pick(group.Count);
        // Bound the search even when a settlement holds the entire world population.
        for(int i=0;i<Math.Min(group.Count,32);i++){
            var b=group[(i+start)%group.Count];
            if(b==a||b.Site!=a.Site||b.Teacher!=0||!Receptive(b,Learn)||!PossibleStudent(a,b))continue;
            // Apprentice already asks both parties. A second personality
            // veto here would deny even an explicitly guaranteed invitation.
            if(Apprentice(a,b,false)){
                Reward(a,Seek);Set(a,Rest,Month,"觅得传人"+b.Name+"，择日授业");return;
            }
            break;
        }
        int dest=!arrived&&a.Journey==0?Destination(a,false):-1;
        if(dest>=0){
            StartJourney(a,dest,Seek,"尚无合适弟子，前往"+Place(dest)+"寻徒");return;
        }
        WaitAfter(a,Seek,Inhibit.Refused,arrived?"到了"+Place(a.Site)+"，仍未觅得合适传人":"未觅得合适传人，改日再试");
    }
    long ArrivalForAid(Actor a,Actor patient)=>EstimateArrival(a,patient.Site,patient.Until-1,true);
    readonly Mind forecastMind=new();
    long EstimateArrival(Actor a,int destination,long deadline=long.MaxValue,bool urgent=false){
        if(a.Site==destination)return Tick;
        if(Next(a,destination)<0)return -1;
        var scout=a.TravelPreview(forecastMind);long arrival=Tick;
        for(int step=0;step<Sites.Count;step++){
            if(TravelLeg(scout,destination,urgent?Aid:Keep,"",true,true)!=""||scout.Target==scout.Site)return -1;
            arrival+=scout.Until-Tick;
            if(scout.Target==destination||arrival>=deadline)return arrival;
            if(scout.Leg is {} leg)scout.Fatigue=leg.Spent(leg.Length-leg.Flight);
            scout.Site=scout.Target;scout.Target=-1;scout.X=scout.ToX;scout.Y=scout.ToY;
            scout.AirStep=-1;scout.AirRatio=0;scout.Footpath=null;scout.Route=null;
        }
        return -1;
    }
    void Tend(Actor a,Actor b){
        a.VisitWho=0;
        if(Solitary(a)||Solitary(b)||b.Act!=Heal||b.Mind.Tended||b.Until<=Tick+1||b.Site!=a.Site){
            WaitAfter(a,Aid,Inhibit.Gone,"伤者已无须救护");return;
        }
        bool requested=b.Mind.Request?.Helper==a.Id;
        Dismiss(b,requested);b.Mind.Tended=true;
        b.Until-=Math.Clamp((b.Until-Tick)*I("mindCare")/100,1,b.Until-Tick-1);
        bool known=KnownBeforeRescue(a,b);
        var bond=Link(b,a);bond.Trust=Math.Min(100,bond.Trust+10);
        Set(a,Aid,Month,"在"+Place(a.Site)+"为"+b.Name+"疗伤");
        ShowMoment(Gesture.Tend,a,b);
        FactOf(a,Deed.Aid,"为"+b.Name+"疗伤",b.Id,tag:FactTag.Tended);
        if(MemberOf(b) is {WildCourt:true} sect&&MemberOf(a)==sect)Attach(b,5);
        FactOf(b,Deed.Aid,"蒙"+a.Name+"相救，伤势好转",a.Id,tag:FactTag.Saved);
        Think(a,VoiceTopic.Helping,b.Name,b.Id);
        Think(b,VoiceTopic.Saved,a.Name,a.Id);
        RescueOutcome(a,b,false,known);
    }
}
