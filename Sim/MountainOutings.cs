using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    bool ConfigureMountainOuting(Actor leader,Outing outing,int landing){
        if(Mountains==null||IsGreatWild(Area[leader.Site])||leader.Wards is {Count:>0})return false;
        int gate=ClosestMountainGate(leader,false);
        if(gate<0)return false;
        if(landing<0)landing=MountainGates.FirstOrDefault(-1);
        if(!MountainGates.Contains(landing))return false;
        outing.Kind=OutingKind.Mountain;outing.Origin=gate;outing.Destination=landing;
        return true;
    }
    bool TryMountainOuting(Actor leader,int landing){
        if(leader.Mind.Bias[(int)Keep]==2||!Receptive(leader,Invite)||!OutingFree(leader))return false;
        var outing=new Outing{Leader=leader.Id};
        if(!ConfigureMountainOuting(leader,outing,landing))return false;
        Span<int> known=stackalloc int[16];
        int n=OutingContacts(leader,known);
        for(int i=0;i<n&&outing.Asked.Count<I("outingSize")-1;i++){
            var guest=Get(known[i])!;
            outing.Asked.Add(guest.Id);
        }
        if(outing.Asked.Count==0||EstimateArrival(leader,outing.Origin)<0)return false;
        SendOuting(leader,outing,new MindFrame{Choice=Invite});
        return leader.Party==outing;
    }
    void RestoreMountainOuting(Outing o){
        if(Mountains==null||!Enum.IsDefined(o.Stage)||!HumanMountainGates.Contains(o.Origin)||
           !MountainGates.Contains(o.Destination)||o.Members is not {Count:>=1 and <=8}||
           o.Members[0]!=o.Leader||o.Members.Distinct().Count()!=o.Members.Count||
           o.Route is not {Count:<=4}||o.Stop!=o.Route.Count||o.ShareNext<0||o.ShareNext>=o.Members.Count||
           o.Deadline<0||o.Asked==null||o.Members.Count+o.Asked.Count>8||
           o.Asked.Distinct().Count()!=o.Asked.Count||o.Asked.Any(id=>id<=0||id>Seq||o.Members.Contains(id))||
           ((o.Stage is OutingStage.Letters or OutingStage.Gather)!=(o.Stop==0))||
           o.Stop>0&&(o.Route[0]!=o.Destination||o.Route.Any(i=>!ValidSite(i)||Area[i]!=GreatWildMap))||
           (o.Stage==OutingStage.Letters?o.Members.Count!=1||o.Asked.Count==0:o.Members.Count<2||o.Asked.Count!=0)||
           o.PendingGuest!=0&&(o.Stage!=OutingStage.Letters||!o.Asked.Contains(o.PendingGuest)||o.PendingGuest!=PossessedId))
            throw new InvalidDataException("结伴入山行程异常");
        foreach(int id in o.Members){
            if(Get(id) is not {} p||p.Party!=null||p.Child||p.Plan!=null||p.Act!=OutingRole(o,p)||
               p.Focus!=(o.Stage==OutingStage.Letters?p.Site:o.Target)||
               (Area[p.Site]!=Area[o.Origin]&&Area[p.Site]!=GreatWildMap))
                throw new InvalidDataException("入山同伴或脚程异常");
            p.Party=o;
        }
    }
    void MountainOutingStop(Outing o){
        if(o.Stage==OutingStage.Gather){
            // Each member has already passed through the common entrance.
            o.Route.Add(o.Destination);o.Stop=1;
        }
        if(Get(o.Leader) is not {} guide)return;
        var m=Maps[GreatWildMap];
        int cell=Cell(o.Target);
        if(FindHerb(GreatWildMap,cell,cell) is {} herb&&herb.Ready(Tick)&&
           o.Members.Select(Get).FirstOrDefault(p=>p!=null&&m.DistanceSquared(ActualCell(p),cell)<=4) is {} picker)
            Harvest(picker,herb);
        foreach(int id in o.Members){
            if(Get(id) is {} member&&GatherWild(member)=="")break;
        }
        o.Stage=OutingStage.Pause;
        var quarry=o.Subject>0?BeastById(o.Subject):null;
        o.Scene=quarry is {Dead:<0}?"与同伴围猎"+quarry.Name:"结伴采药、寻觅妖踪";
        o.Deadline=Tick+(o.Stop==1?15:Month);
        o.GraceLimit=o.Deadline+2*Month;
        foreach(int id in o.Members)if(Get(id) is {} member)
            Set(member,OutingRole(o,member),o.Deadline-Tick,o.Scene);
        if(quarry is {Dead:<0})MountainOutingReaction(o,Get(quarry.Target) is {} chased&&chased.Party==o?chased:guide,quarry);
    }
    readonly List<HerbSpot> expeditionHerbs=[];
    void ContinueMountainOuting(Outing o){
        if(Get(o.Leader) is not {} leader)return;
        int cell=Cell(o.Target);
        var m=Maps[GreatWildMap];
        int target=-1;
        o.Subject=0;
        if(o.Stop<4&&o.Members.All(id=>WildCombat.GetValueOrDefault(id)?.Loss is not >.46)){
            double strength=OutingStrength(o);
            bool fresh=o.Members.All(id=>Mountains!.Visits.GetValueOrDefault(id)?.Collected==0);
            bool gathering=o.Members.Any(id=>Get(id) is {} p&&!p.Withhold&&p.Available<StoneTarget(p));
            bool searchRim=gathering&&C("medicineEffort")>0&&EdgeDistance(m,cell)<=10&&
                (leader.Rank==0||strength<WildGuard(8)*1.1);
            if(searchRim){
                NearbyHerbs(GreatWildMap,cell,Math.Min(12,HerbRange(leader)),expeditionHerbs,readyOnly:true);
                foreach(var spot in expeditionHerbs){
                    if(spot.Specialty<0||EdgeDistance(m,spot.Cell)>10||!m.Connected(cell,spot.Cell)||
                        o.Route.Any(s=>Cell(s)==spot.Cell))continue;
                    target=spot.Cell;break;
                }
            }
            if(target<0&&gathering&&o.Stop<=2)target=WildHuntingGround(cell,strength,Sense(leader),
                o.Members.Any(id=>NeedsWildBlood(Get(id)!)),o,out _);
            if(target<0&&fresh&&NativeQuarry(leader,cell,strength,o) is {} quarry){
                o.Subject=quarry.Id;
                target=quarry.Cell;
            }else if(target<0&&fresh&&!gathering)target=WildHuntingGround(cell,strength,Sense(leader),
                o.Members.Any(id=>NeedsWildBlood(Get(id)!)),o,out _);
            if(target<0){
                NearbyHerbs(GreatWildMap,cell,Math.Min(25,HerbRange(leader)),expeditionHerbs,readyOnly:true);
                foreach(var h in expeditionHerbs){
                    if(strength<WildGuard(8)*1.1&&(EdgeDistance(m,h.Cell)>7||
                       m.DistanceSquared(Cell(o.Destination),h.Cell)>144))continue;
                    if(!m.Connected(cell,h.Cell)||o.Route.Any(s=>Cell(s)==h.Cell))continue;
                    target=h.Cell;break;
                }
            }
        }
        if(target>=0){
            o.Route.Add(Locate(GreatWildMap,target));o.Stop++;o.Stage=OutingStage.Walk;TravelTogether(o);
            return;
        }
        EndMountainOuting(o,false);
    }
    void EndMountainOuting(Outing o,bool timeout){
        TraceParty(o,timeout?"timeout":"returning","");
        var returning=o.Members.ToArray();
        if(!timeout)for(int i=0;i<returning.Length;i++)for(int j=i+1;j<returning.Length;j++)
            if(Get(returning[i]) is {} left&&Get(returning[j]) is {} right)SharedExperience(left,right);
        foreach(int id in returning)
            if(Mountains!.Visits.TryGetValue(id,out var visit))
                visit.ReturningWith=returning.Where(peer=>peer!=id&&Get(peer) is {} q&&IsGreatWild(OnMap(q))).ToList();
        Disband(o,timeout?"未能如期会合，结束同行":"本次结伴历练结束，各自还界");
        if(timeout)foreach(int id in returning){
            if(Get(id) is not {Moving:true,Mode:Way.Field,AirStep:<0,CrossingId:0,Encounter:null} p)continue;
            int map=OnMap(p);var foot=MotionAt(p);
            if(map<0||foot.Airborne||!Maps[map].Land(ActualCell(p)))continue;
            StandAtFoot(p,map,ActualCell(p),foot);
            Halt(p,"未能如期会合，结束同行");
        }
        foreach(int id in returning)if(Get(id) is {} p&&Mountains!.Visits.TryGetValue(id,out var visit)&&
            WildReturnDestination(p,visit) is int dest&&dest>=0){
            if(IsPossessed(p))ControlMove(Area[dest],Cell(dest));
            else Go(p,dest,timeout?"未能如期会合，先行还界":"带着山中收获还界");
        }
    }
    bool MountainParty(Actor p)=>p.Party is {Kind:OutingKind.Mountain}&&IsGreatWild(OnMap(p));

    Actor MountainLootRecipient(Actor finder){
        if(finder.Party is not {Kind:OutingKind.Mountain} o||!IsGreatWild(OnMap(finder)))return finder;
        for(int i=0;i<o.Members.Count;i++){
            int next=o.ShareNext;
            o.ShareNext=(next+1)%o.Members.Count;
            if(Get(o.Members[next]) is {} p&&p.Party==o&&IsGreatWild(OnMap(p)))return p;
        }
        return finder;
    }
    void MountainOutingReaction(Outing o,Actor target,WildBeast beast){
        var m=Maps[GreatWildMap];
        var wounded=WildCombat.GetValueOrDefault(target.Id)?.Loss??0;
        foreach(int id in o.Members.ToArray()){
            if(beast.Dead>=0)break;
            if(Get(id) is not {} member||member.Party!=o||IsPossessed(member)||!WildExposed(member,GreatWildMap))continue;
            var body=WildCombat.GetValueOrDefault(id);
            int cell=ActualCell(member);
            if(cell<0||m.DistanceSquared(cell,beast.Cell)>100)continue;
            bool assist=member==target||member.Affinity(target.Id)>=0||BehaviorNature(member).Courage>=65;
            bool covering=beast.Target==target.Id&&member!=target&&assist&&RangedHunter(member);
            bool retreat=body?.Loss>=.50||
                !covering&&wounded>=.52&&member!=target&&
                (BehaviorNature(member).Courage<45||FightingStats(member).Damage<BeastForce(beast)*.42);
            if(retreat&&!member.Moving&&Mountains!.Visits.TryGetValue(id,out var visit)&&
               WildReturnDestination(member,visit) is int dest&&dest>=0){
                // The wounded hunter still heads for the exit, but the party
                // can cover that journey until the hunter reaches the gate.
                if(beast.Target==id&&PartyFootwork(member,o)&&MountainGateNext(member,dest) is int gateSite&&
                   gateSite>=0&&gateSite!=member.Site&&MountainGates.Contains(gateSite)&&
                   TryCrossCountry(member,gateSite,OutingRole(o,member),"负伤奔向界门，同伴掩护",true,JourneyPurpose.Escape)){
                    visit.Withdrawing=true;
                    LifeEvent(member,Deed.Expedition,"被"+beast.Name+"所伤，先撤往界门，队伍仍在山中",
                        "伤势压不住了，先沿来路退往界门。");
                    StrikeBeast(member,beast);
                    continue;
                }
                bool escort=member!=target&&member.Affinity(target.Id)>=35;
                LeaveOuting(member);
                Halt(member,escort?"退向山门，准备照应"+target.Name:"妖势凶猛，先撤回界门");
                if(escort&&WildReturnDestination(target,Mountains.Visits[target.Id]) is int returnSite&&returnSite>=0&&
                    ClosestMountainGate(target,true) is int gate&&gate>=0&&SameLand(member.Site,gate))
                    member.MountainExit=gate+1;
                Go(member,dest,member.Why,BeastEscape(member));
                LifeEvent(member,Deed.Expedition,member.Why,escort?$"先去界门附近等{target.Name}，到了再彼此照应。":
                    "再留在这儿只会伤得更重，先想办法出山。",escort?target.Id:0);
                continue;
            }
            if(assist){
                if(!retreat&&member.Path==Discipline.Body&&member.UsableWeapon?.Style!=Armory.Bow)
                    EngageHunter(member,o,beast,cell);
                else if(!retreat&&beast.Target==id)SpaceFromBeast(member,beast);
                else if(!retreat&&covering)CoverHunter(member,o,beast,cell,body);
                StrikeBeast(member,beast);
            }
        }
    }
}
