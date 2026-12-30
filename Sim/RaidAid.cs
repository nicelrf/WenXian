using static WenXian.Sim.Work;
namespace WenXian.Sim;

// Only the instigator's live encounter owns these messages. Losing the
// encounter cancels undelivered calls, without moving anyone on the road.
public sealed record RaidCall(int Helper,long Due,bool Accepted=false);
public sealed class RaidAid {
    public List<RaidCall> Letters=[];
    public List<int> Coming=[];
    public HashSet<int> Answered=[];
}

public sealed partial class World {
    public long RaidDefenders;
    IEnumerable<int> RaidConnections(Actor mark){
        yield return mark.Friend;
        yield return mark.Teacher;
        foreach(int id in mark.Pupils)yield return id;
        if(mark.Family is {} family){
            yield return family.Mate;
            foreach(int id in family.Children)yield return id;
            foreach(int id in new[]{family.Father,family.Mother}){
                yield return id;
                if(Families.TryGetValue(id,out var parent))
                    foreach(int sibling in parent.Children)yield return sibling;
            }
        }
        foreach(int id in mark.Links.Keys)if(mark.KnowsPerson(id))yield return id;
        if(MemberOf(mark) is {} sect)foreach(int id in sect.Roster)yield return id;
    }
    bool Protects(Actor p,Actor mark)=>Friendly(p,mark)||Friendly(mark,p)||
        MemberOf(mark) is {} s&&MemberOf(p)==s||Related(p.Id,mark.Id);

    bool FreeToDefend(Actor p,Actor mark,bool travelling){
        if(p==mark||!HasKit(p)||Solitary(p)||p.Encounter!=null||p.Party!=null||p.Plan!=null||
            p.CrossingId!=0||p.BusyField||p.Mind.Interrupted||p.Alert!=null||p.DuelReady>Tick||
            p.Cargo.Count>0||p.TaskMine>=0||p.RescueBank>=0||p.Refining||p.Wards is {Count:>0}||
            Area[p.Site]!=Area[mark.Site]||p.Passenger||InCampaign(p)||OutdoorPost(p)||
            Shuns(p,mark.Id)||!IsPossessed(p)&&p.Mind.Bias[(int)Aid]==2)return false;
        if(travelling)return p.Act==Aid&&p.VisitWho==0&&p.Focus==mark.Site&&p.Moving;
        if(IsPossessed(p))return RestingForLetter(p,Aid);
        if(p.Moving)return p.Act is Wander or Stroll or Rejoin or Away or Work.Return&&
            p.Mind.Ready[(int)Aid]<=Tick&&p.Mind.Again[(int)Aid]<=Tick;
        return p.Act is Rest or Meditate or Talk&&Receptive(p,Aid);
    }
    bool SeesRobbery(Actor p,Actor mark){
        var pos=MotionAt(p);var at=MotionAt(mark);
        double gap=CellsApart(pos.X-at.X,pos.Y-at.Y);
        if(pos.Airborne||gap>Math.Min(6,Sense(p))||!p.Moving&&IndoorAt(p)!=null||
            mark.Hidden&&gap>1&&!p.Pierced.GetValueOrDefault(mark.Id))return false;
        int map=Area[mark.Site];var land=Maps[map];
        return land.ClearPatch(land.CellAt(pos.X,pos.Y),land.CellAt(at.X,at.Y))&&Sight(map,pos.X,pos.Y,at.X,at.Y);
    }
    bool DefendFriend(Actor p,Actor mark,List<Actor> thieves){
        // A responder caught between two loyalties can stay out of it.
        if(thieves.Any(t=>ImmediateKin(p,t.Id)||p.Teacher==t.Id||t.Teacher==p.Id))return false;
        if(p.Mind.Bias[(int)Aid]==1)return true;
        var n=BehaviorNature(p);
        double strength=RaidStrength(mark)+RaidStrength(p);
        double risk=thieves.Sum(RaidStrength)/Math.Max(1,strength);
        bool close=ImmediateKin(p,mark.Id)||p.Teacher==mark.Id||mark.Teacher==p.Id||p.Friend==mark.Id;
        double intent=36+(close?25:0)+p.Affinity(mark.Id)*.27+(p.Links.GetValueOrDefault(mark.Id)?.Trust??0)*.14+
            Gratitude(p,mark.Id)-Doubt(p,mark.Id)+(n.Courage-50)*.24+(n.Loyalty-50)*.2-
            Math.Clamp((risk-1)*22,-10,38)-(thieves.Any(t=>Protects(p,t))?35:0);
        return Chance(PersonalChance(Math.Clamp(intent,3,97),p,Aid));
    }
    void RespondToRaid(Duel lead){
        if(lead.Live is not {} live||Tick>=live.Deadline||lead.Next>Tick||lead.Relief is not {} aid)return;
        bool solo=lead.Unit==null;
        var mark=Get(lead.Stake?.Owner??lead.Second)!;
        if(Solitary(mark)||mark.Encounter?.Unit is {Out:true}||
           solo&&(live.A.Withdrawing||lead.Attack.Loss>=1||lead.Reply.Loss>=1))return;
        bool first=Tick==lead.Started+1,look=(Tick-lead.Started-1)%5==0;
        if(!look&&aid.Coming.Count==0&&!aid.Letters.Exists(x=>x.Due<=Tick))return;
        var rows=solo?null:RaidField(lead.First);
        var thieves=rows?.Where(r=>r.State.Red&&r.Fighting).Select(r=>r.Person).ToList()??[Get(lead.First)!];
        if(thieves.Count==0)return;
        // Witnesses and recipients decide independently. They are not
        // members of the outing that brought the attackers here.
        void Join(Actor p,bool called){
            if(!HaltOnRoad(p))return;
            if(solo){lead=ReinforceDuel(lead,mark);solo=false;}
            var body=new CombatBody{X=p.X,Y=p.Y,PrevX=p.X,PrevY=p.Y,HomeX=p.X,HomeY=p.Y,
                Ready=Tick+1,East=thieves[0].X>=p.X};
            var d=new Duel(Tick,lead.Site,DuelMotive.Wealth,false,p.Id,0,p.Name,"",NoBlow,NoBlow,0,0,"交锋中"){
                RaidLeader=lead.First,Unit=new(),SoloRaid=lead.SoloRaid,Started=lead.Started,
                Live=new(){A=body,Deadline=live.Deadline},Next=Tick,Evidence=lead.Evidence};
            ActiveDuels.Add(d);p.Encounter=d;
            p.VisitWho=0;p.Site=lead.Site;
            string why=called?"应"+mark.Name+"求救，赶来援战":"眼见"+mark.Name+"遭劫，出手相助";
            Set(p,Rest,1,why);
            FactOf(p,Deed.Aid,why,mark.Id,personal:true);
            FactOf(mark,Deed.Aid,p.Name+(called?"闻讯赶来相救":"见我遭劫，出手相助"),p.Id,personal:true);
            var bond=Link(mark,p);bond.Trust=Math.Min(100,bond.Trust+10);
            Link(p,mark);
        }
        if(aid.Coming.Count>0)aid.Coming.RemoveAll(id=>{
            if(Get(id) is {} p&&FreeToDefend(p,mark,true)&&Armed(p)&&Protects(p,mark)){
                if(!SeesRobbery(p,mark))return false;
                Join(p,true);
            }
            return true;
        });
        if(look){
            // Walkers aren't in Local. Check the actual feet of known kin,
            // friends and sect members as well as nearby one-sided contacts.
            bool ask=first&&!IsPossessed(mark)&&mark.Mind.Bias[(int)Plea]!=2&&mark.Mind.Ready[(int)Plea]<=Tick&&
                mark.Mind.Again[(int)Plea]<=Tick;
            foreach(int id in RaidConnections(mark).Concat(NearRaid(mark).Select(p=>p.Id)).Distinct().Order()){
                if(aid.Answered.Contains(id)||aid.Letters.Exists(l=>l.Helper==id)||Get(id) is not {} p||!FreeToDefend(p,mark,false)||
                    !Protects(p,mark)||!Armed(p))continue;
                if(SeesRobbery(p,mark)){
                    if(IsPossessed(p))continue;
                    aid.Answered.Add(id);
                    if(DefendFriend(p,mark,thieves))Join(p,false);
                }else if(ask&&KnownGuest(mark,p)&&!p.Moving&&p.Site!=mark.Site&&!Shuns(mark,id)&&CanMessage(mark,p.Site)&&SameLand(mark.Site,p.Site)){
                    SendRaidCall(lead,mark,p,false);
                }
            }
        }
        foreach(var note in aid.Letters){
            if(note.Due>Tick||!note.Accepted&&note.Helper==PossessedId||!aid.Answered.Add(note.Helper)||
                Get(note.Helper) is not {} p||!FreeToDefend(p,mark,false)||!Protects(p,mark)||!Armed(p))continue;
            if(!note.Accepted&&!DefendFriend(p,mark,thieves)){
                FactOf(p,Deed.Refusal,"接到"+mark.Name+"的求救，权衡后没有出手",mark.Id,personal:true);continue;
            }
            if(SeesRobbery(p,mark)){Join(p,true);continue;}
            if(p.Moving||p.Site==mark.Site||!SameLand(mark.Site,p.Site))continue;
            long eta=EstimateArrival(p,mark.Site,live.Deadline,true);
            if(eta<0||eta>=live.Deadline)continue;
            LeaveTalk(p);p.VisitWho=0;p.Focus=mark.Site;
            Travel(p,mark.Site,Aid,"接到"+mark.Name+"的求救，赶往"+Place(mark.Site)+"援战",true);
            if(!p.Moving)continue;
            aid.Coming.Add(p.Id);FactOf(p,Deed.Aid,p.Why,mark.Id,personal:true);
        }
        if(aid.Letters.Count>0)aid.Letters.RemoveAll(note=>aid.Answered.Contains(note.Helper));
    }
}
