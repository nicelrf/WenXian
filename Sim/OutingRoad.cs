using static WenXian.Sim.Work;

namespace WenXian.Sim;
public sealed partial class World {
    static Work OutingRole(Outing o,Actor p)=>o.Leader==p.Id?Invite:Keep;

    void LeaveOuting(Actor p,string? reason=null){
        var o=p.Party!;
        if(o.Kind==OutingKind.Mountain&&Mountains!.Visits.TryGetValue(p.Id,out var visit))visit.Withdrawing=false;
        if(o.Kind==OutingKind.Ramble)RecallWalk(o,p,false);
        p.Party=null;
        Defer(p,OutingRole(o,p),Inhibit.Broken);
        // Remember the original companions until everyone has written down
        // finished stops. A contest cannot reroll its winner on departure.
        if(o.Leader==p.Id||o.Members.Count<=2||o.Stage==OutingStage.Pause&&
            (o.Showman==p.Id||o.Winner==p.Id||o.Activity==RambleAct.Chess&&
             o.Members[(o.Members.IndexOf(o.Showman)+1)%o.Members.Count]==p.Id)){
            Disband(o,reason??p.Name+"未能同行，改日再聚");
            o.Members.Remove(p.Id);
            return;
        }
        int oldIndex=o.Members.IndexOf(p.Id);
        o.Members.Remove(p.Id);
        if(o.Kind==OutingKind.Mountain){
            if(oldIndex<o.ShareNext)o.ShareNext--;
            o.ShareNext%=o.Members.Count;
        }
        // The last person still travelling may have just withdrawn.
        if(o.Stage is OutingStage.Gather or OutingStage.Walk&&PartyAtStop(o))
            Get(o.Leader)!.Until=Tick+1;
    }
    void Disband(Outing o,string why){
        TraceParty(o,"disbanded",why);
        Outings.Remove(o);
        foreach(int id in o.Members){
            if(Get(id) is not {} p||p.Party!=o)continue;
            if(o.Kind==OutingKind.Mountain&&Mountains!.Visits.TryGetValue(id,out var visit))visit.Withdrawing=false;
            if(o.Kind==OutingKind.Ramble)RecallWalk(o,p,false);
            p.Party=null;Defer(p,OutingRole(o,p),Inhibit.Broken);
            // Keep the physical path. An unaccompanied Invite/Keep stops at its
            // next landing, just like a broken two-person appointment.
            if(p.Moving)p.Why=why+"，到前方落脚";
            else if(p.OnDuty)RestAfterOuting(p,why);
        }
    }
    void GatherOuting(Outing o,Actor a,bool accepted=false){
        if(o.PendingGuest==0&&PossessedId!=0&&o.Asked.Contains(PossessedId)&&
            o.Kind is OutingKind.Ramble or OutingKind.Market or OutingKind.Treasure or OutingKind.Mountain or OutingKind.Gift or OutingKind.Sect&&
            Get(PossessedId) is {} guest&&CanAsk(a,guest)&&
            (o.Kind!=OutingKind.Mountain||guest.Wards is not {Count:>0}&&SameLand(guest.Site,o.Origin))&&
            (o.Kind!=OutingKind.Treasure||RestingForLetter(guest,Explore))&&
            !Outings.Exists(x=>x.PendingGuest==guest.Id)){
            o.PendingGuest=guest.Id;
            o.Deadline=a.Until=Tick+Math.Max(1,I("messageGrace")*Month);
            return;
        }
        int agreed=accepted?o.PendingGuest:0;
        o.PendingGuest=0;
        var declined=new List<string>();
        foreach(int id in o.Asked){
            if(Get(id) is not {} p||id!=agreed&&!AnswerOuting(a,p,o)){declined.Add(Who(id));continue;}
            o.Members.Add(id);p.Party=o;
        }
        TraceParty(o,"answered","");
        o.Asked.Clear();
        if(declined.Count>0){
            string note=string.Join("、",declined)+"未能应邀";
            if(o.Members.Count<2){Disband(o,note+"，改日再约");return;}
        }
        o.Stage=OutingStage.Gather;
        if(o.Kind==OutingKind.Ramble&&!RambleGround(o)){
            int map=Area[o.Origin];
            int cell=FindLeisureClearing(map,Cell(o.Origin),(x,y)=>PartyLeisure(o,map,x,y));
            if(cell<0){Disband(o,"附近没有可供同伴会合游玩的空地");return;}
            o.Origin=o.Destination=Locate(map,cell);
        }
        TravelTogether(o);
    }
    // An accepted invitation reserves time, not a fixed marching position.
    // A companion still at the previous stop owns a short departure delay.
    void TravelTogether(Outing o){
        if(o.Kind==OutingKind.Ramble&&!RambleGround(o)){
            Disband(o,"此处是私人领地，另约地方游玩");return;
        }
        if(o.Kind==OutingKind.Ramble&&o.Stop>0)PlanRambleLeg(o);
        int target=o.Target;
        long latest=Tick;
        bool gathering=o.Stage==OutingStage.Gather;
        foreach(int id in o.Members.ToArray()){
            var p=Get(id)!;
            p.Focus=target;
            if(p.Site==target)continue;
            if(!gathering&&id!=o.Leader&&!(o.Kind==OutingKind.Mountain&&Area[p.Site]!=Area[target])){
                var guide=Get(o.Leader)!;
                int delay=OutingDelay(p,guide,o);
                Set(p,Keep,delay,delay<=4?"随"+guide.Name+"动身":"稍作收拾，随后跟上"+guide.Name);
            }else StartOutingLeg(o,p);
            if(Get(o.Leader)?.Party!=o)return;
            if(p.Party==o)latest=Math.Max(latest,p.Until);
        }
        o.Deadline=latest+I("messageGrace")*Month+(gathering&&o.Kind==OutingKind.Mountain?1:0);
        o.GraceLimit=o.Deadline+2*Month; // same stall limit as HoldWalkers
        foreach(int id in o.Members){
            var p=Get(id)!;
            if(!p.Moving&&p.Site==target)WaitForParty(o,p);
        }
        if(PartyAtStop(o))AtOutingStop(o);
    }
    bool PartyAtStop(Outing o)=>o.Members.All(id=>Get(id) is {Moving:false} p&&p.Site==o.Target);
    void WaitForParty(Outing o,Actor p){
        if(o is {Kind:OutingKind.Mountain,Stage:OutingStage.Gather}){
            // Even on a very large map the first arrivals are not committed
            // to waiting for years at the far end of the gate.
            o.GraceLimit=Math.Min(o.GraceLimit,Tick+6*Month);
            o.Deadline=Math.Min(o.Deadline,o.GraceLimit);
        }
        string why="在此等候同伴";
        foreach(int id in o.Members){
            if(Get(id) is not {} other||!other.Moving&&other.Site==o.Target)continue;
            if(OnMap(p)==OnMap(other)){
                var at=MotionAt(other);
                p.Facing=Motion.Direction(at.X-p.X,at.Y-p.Y,p.Facing);
            }
            why=o.Stage==OutingStage.Gather?"等"+other.Name+"前来会合":
                "先歇歇脚，等"+other.Name+"跟上";
            break;
        }
        TraceParty(o,"waiting",why);
        Set(p,OutingRole(o,p),o.Deadline-Tick+1,why);
    }
    void RestAfterOuting(Actor p,string why){
        // A call for help wakes a waiting walker. Keep that call live through
        // Halt so the normal aid decision can still see a local patient.
        bool interrupted=p.Mind.Interrupted;
        Halt(p,why);
        if(interrupted){p.Mind.Interrupted=true;p.Until=Tick+1;}
    }
    void CheckOuting(Actor p,Outing o){
        if(o.Kind==OutingKind.Mountain&&Mountains!.Visits.TryGetValue(p.Id,out var trip)&&trip.Withdrawing){
            LeaveOuting(p);
            Halt(p,"负伤抵达界门");
            int dest=WildReturnDestination(p,trip);
            if(!IsPossessed(p)&&dest>=0)Go(p,dest,"负伤撤离十万大山",BeastEscape(p));
            return;
        }
        if(Solitary(p)||p.Mind.Interrupted||p.Alert?.Delivered<=Tick||
            !IsPossessed(p)&&p.Mind.Bias[(int)OutingRole(o,p)]==2||InCampaign(p)||MemberOf(p) is {} sect&&RequiredDuty(sect,p)){
            LeaveOuting(p);RestAfterOuting(p,"另有要事，暂别同伴");p.Until=Tick+1;return;
        }
        if(o.Stage==OutingStage.Letters){GatherOuting(o,p);return;}
        if(o.Kind==OutingKind.Mountain){
            if(Tick>o.GraceLimit&&!PartyAtStop(o)){
                EndMountainOuting(o,true);
                return;
            }
            if(o.Stage==OutingStage.Gather&&p.Site==o.Origin){
                StartOutingLeg(o,p);
                return;
            }
        }
        if(o.Stage==OutingStage.Pause){
            if(Tick<o.Deadline)p.Until=o.Deadline;
            else if(o.Kind==OutingKind.Mountain){
                // Finish any short combat steps before starting the next trip.
                if(o.Members.Any(id=>Get(id) is {Moving:true}))p.Until=Tick+1;
                else ContinueMountainOuting(o);
            }
            else FinishPause(o);
            return;
        }
        if(o.Stage==OutingStage.Walk&&p.Site!=o.Target){
            // A combat sidestep can finish before the rest of the party
            // arrives. Hold a clear shot instead of marching back at the beast.
            if(o.Kind==OutingKind.Mountain&&o.Subject>0&&Tick<o.Deadline&&
               !IsPossessed(p)&&!p.Mind.Guided&&
               WildCombat.GetValueOrDefault(p.Id)?.LastTarget==o.Subject&&
               BeastById(o.Subject) is {Dead:<0,Target:>0} foe&&OnMap(p)==foe.Map){
                int foot=ActualCell(p);
                var (melee,reach,_)=BeastAttack(p,foe);
                if(melee&&InMelee(p,foe,foot,reach)){
                    Set(p,OutingRole(o,p),6,"贴身迎击"+foe.Name);
                    return;
                }
                if(RangedHunter(p)&&BeastInRange(p,foe,foot,ref reach,out _)){
                    Set(p,OutingRole(o,p),6,foe.Target==p.Id?"停步迎击"+foe.Name:"停步掩护同伴");
                    return;
                }
            }
            StartOutingLeg(o,p);
            if(p.Party!=o)return;
            long eta=p.Until+I("messageGrace")*Month;
            // A sidestep is part of the current stop. It must not create
            // a fresh grace period each time combat interrupts the route.
            if(o.Kind==OutingKind.Mountain)o.Deadline=Math.Min(o.GraceLimit,Math.Max(o.Deadline,eta));
            else{
                o.Deadline=Math.Max(o.Deadline,eta);
                o.GraceLimit=o.Deadline+2*Month;
            }
            return;
        }
        if(Tick>o.Deadline){
            // Collision avoidance shifts the physical ETA. Honour that change
            // just as a normal traveller does. A sealed road still calls Blocked.
            foreach(int id in o.Members)if(Get(id) is {Moving:true} walker)
                o.Deadline=Math.Min(o.GraceLimit,Math.Max(o.Deadline,walker.Until));
        }
        if(Tick>o.Deadline){
            if(o.Kind==OutingKind.Mountain&&!PartyAtStop(o)){
                EndMountainOuting(o,true);
                return;
            }
            foreach(int id in o.Members.ToArray()){
                var late=Get(id)!;
                if(!late.Moving&&late.Site==o.Target)continue;
                LeaveOuting(late);
                if(p.Party!=o)return;
            }
        }
        if(!PartyAtStop(o)){WaitForParty(o,p);return;}
        AtOutingStop(o);
    }
    void AtOutingStop(Outing o){
        if(!EveryonePresent(o)){
            Disband(o,"同伴另有急事，行程暂止");return;
        }
        TraceParty(o,"arrived","");
        if(o.Kind==OutingKind.Raid){MeetRaidTarget(o);return;}
        if(o.Kind==OutingKind.Mountain){MountainOutingStop(o);return;}
        if(o.Kind==OutingKind.Ramble&&!RambleGround(o)){
            Disband(o,"此处是私人领地，另约地方游玩");return;
        }
        if(o.Stage==OutingStage.Gather){
            if(o.Kind==OutingKind.Ramble){
                if(!ChooseScenery(o)){Disband(o,"附近无路可游，改日再聚");return;}
            }else if(o.Destination!=o.Origin)o.Route.Add(o.Destination);
            if(o.Route.Count!=0){o.Stage=OutingStage.Walk;o.Stop=1;TravelTogether(o);return;}
        }
        if(o.Kind!=OutingKind.Ramble){CompleteOuting(o);return;}
        BeginRamble(o);
    }
    bool EveryonePresent(Outing o)=>o.Members.All(id=>Get(id) is {} p&&p.Party==o&&p.Site==o.Target&&
        !p.Moving&&p.End>Tick&&!Solitary(p)&&p.Encounter==null&&!p.BusyField&&!p.Mind.Interrupted&&!(p.Alert?.Delivered<=Tick)&&
        (IsPossessed(p)||p.Mind.Bias[(int)OutingRole(o,p)]!=2)&&!InCampaign(p)&&!(MemberOf(p) is {} s&&RequiredDuty(s,p)));
    void FinishPause(Outing o){
        if(!EveryonePresent(o)){
            Disband(o,"同伴有事先行，改日再聚");return;
        }
        FinishRamble(o);
        if(Get(o.Leader)?.Party!=o)return;
        if(o.Stop==o.Route.Count){CompleteOuting(o);return;}
        o.Stage=OutingStage.Walk;o.Stop++;TravelTogether(o);
    }
    void CompleteOuting(Outing o){
        var party=o.Members.Select(id=>Get(id)!).ToList();
        var a=party[0];var b=party[1];
        Outings.Remove(o);
        foreach(var p in party){
            p.Party=null;
            Halt(p,o.Title+"已毕，稍作休息");
            Reward(p,OutingRole(o,p));
        }
        // Everyone has just gathered at the stop. Halt may already show a
        // resident as indoors again. Recheck the exact gift and admission.
        bool done=o.Kind switch{
            OutingKind.Gift=>FinishGiftVisit(a,b,o.Gift,gathered:true),
            OutingKind.Sect=>MemberOf(a)?.Id==o.Subject&&FinishSectVisit(a,b,gathered:true),
            OutingKind.Treasure=>FinishTreasureHunt(a,party,o.Subject),
            OutingKind.Market=>Fairs.Exists(m=>m.Host==o.Subject&&m.Site==a.Site&&m.Open&&m.Opens==o.MarketOpens),
            _=>true
        };
        TraceParty(o,done?"completed":"empty","");
        foreach(var p in party){
            int peer=p==a?b.Id:a.Id;
            if(!done){
                string why=o.Kind switch{
                    OutingKind.Treasure=>"未能取得"+Who(o.Subject)+"的遗物，空手而归",
                    OutingKind.Market=>"抵达时集市已散",OutingKind.Sect=>"此番引荐未能入宗",
                    _=>"礼物或所需有变，未能赠出"+o.Gift
                };
                p.Why=why;FactOf(p,Deed.Meet,"与"+Who(peer)+"会合，"+why,peer,personal:true);
            }else if(o.Kind==OutingKind.Ramble)RecallWalk(o,p,true);
            else if(o.Kind==OutingKind.Market){
                FactOf(p,Deed.Meet,"与"+Companions(o,p.Id)+"结伴赶集，到摊前看货",peer,personal:true,companions:o.Members);
                SeekGoods(p);
            }
        }
        for(int i=0;i<party.Count;i++)for(int j=i+1;j<party.Count;j++){
            SharedExperience(party[i],party[j]);
        }
        if(o.Kind==OutingKind.Ramble&&o.Activity==RambleAct.Guard)TryGuardedRetreat(o);
    }
}
