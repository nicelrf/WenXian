namespace WenXian.Sim;

public sealed partial class World {
    readonly record struct ManualContact(Actor Person,Motion Foot,double Entry);
    readonly List<(Actor Caster,ManualContact Contact,SkillCast Shot)> collateralHits=[];

    static bool PhysicalManualCast(Duel d,SkillCast shot)=>shot.Manual&&d.MeetPriority==0&&d.Motive!=DuelMotive.Spar;
    static bool FreeSparCast(Duel d,SkillCast shot)=>shot.Manual&&d.MeetPriority==0&&d.Motive==DuelMotive.Spar;

    // Resolve on the committed sweep. Selected actors supply aim, never a collision filter.
    List<ManualContact>? ManualContacts(int site,Actor caster,SkillCast shot,double wall){
        int map=Area[site];
        bool ground=shot.Kind==CastKind.Ground;
        double x=ground?shot.AimX:shot.PrevX,y=ground?shot.AimY:shot.PrevY;
        List<ManualContact>? hits=null;
        foreach(var target in People){
            if(target==caster||!HasKit(target)||target.InRealm||target.InMine>=0||target.Passenger||target.Water!=null||
               target.Encounter is {MeetPriority:>0} or {Unit.Out:true}||OnMap(target)!=map)continue;
            var at=MotionAt(target);
            if(at.Airborne)continue;
            double radius=shot.Radius+PersonRadius(target);
            double entry;
            if(ground){
                entry=LengthOf(at.X-x,at.Y-y);
                if(entry>radius)continue;
            }else{
                var before=OwnBody(target) is {} b?(b.PrevX,b.PrevY):
                    target.Moving||target.Encounter?.Chase!=null||target.Step!=null?PastFoot(target):(at.X,at.Y);
                if(!FirstTouch(shot,before.Item1,before.Item2,at.X,at.Y,radius,out entry)||entry>=wall)continue;
            }
            if(IndoorAt(target)!=null||ArrayWall(map,shot.FromX,shot.FromY,at.X,at.Y)||!Sight(map,x,y,at.X,at.Y))continue;
            (hits??=[]).Add(new(target,at,entry));
        }
        hits?.Sort(static (a,b)=>a.Entry!=b.Entry?a.Entry.CompareTo(b.Entry):a.Person.Id.CompareTo(b.Person.Id));
        int limit=ground?VictimLimit(shot.Blow.Move):1;
        if(caster.Encounter is {Unit:not null,RaidLeader:0})limit=Math.Min(limit,48);
        if(hits!=null&&hits.Count>limit)hits.RemoveRange(limit,hits.Count-limit);
        return hits;
    }

    (double X,double Y) PastFoot(Actor p){
        var before=MotionAt(p,-1);
        return (before.X,before.Y);
    }

    void ResolveManualTouch(SkillCast shot,List<ManualContact> contacts){
        shot.Resolved=Tick;
        shot.Victims=contacts.Select(c=>c.Person.Id).ToArray();
        if(shot.Kind!=CastKind.Bolt)return;
        double t=contacts[0].Entry;
        shot.X=shot.PrevX+(shot.X-shot.PrevX)*t;
        shot.Y=shot.PrevY+(shot.Y-shot.PrevY)*t;
        shot.Intercepted=shot.AimedAt!=0&&shot.AimedAt!=contacts[0].Person.Id;
    }

    void ResolveCollateralHits(){
        foreach(var (caster,contact,shot) in collateralHits){
            var target=contact.Person;
            if(!HasKit(target))continue;
            var at=contact.Foot;
            var d=target.Encounter;
            if(d is {MeetPriority:>0} or {Unit.Out:true})continue;
            if(d?.Motive==DuelMotive.Spar&&Disengage(d,false)!=null)d=null;
            var body=OwnBody(target)??new CombatBody{X=at.X,Y=at.Y};
            if(ForgeEvent!=null&&shot.RelicId!=0)TraceForge(caster,Formula.Relics[shot.Blow.Move],"命中");
            var hit=BlockStrike(shot,target,body,false);
            if(Get(caster.Id)==caster)Resent(target,caster,Offense.Assault,Tick,target.Site,-1);
            if(d is {Live:not null}&&ActiveDuels.IndexOf(d) is int i&&i>=0){
                bool replies=d.First==target.Id;
                if(d.Unit is {} u){
                    hit=hit with{Loss=Math.Min(1-u.Loss,hit.Loss)};
                    if(hit.Loss>0||hit.Escaped){u.LastHit=caster.Id;u.LastHitAt=Tick;}
                    u.Loss+=hit.Loss;u.Escaped=hit.Escaped;
                    if(!u.Escaped&&u.Loss>=1){u.Fleeing=true;u.FledAt=Tick;}
                    u.Out=u.Fleeing||u.Escaped;
                    if(u.Out)u.Support=u.Order=0;
                    ActiveDuels[i]=target.Encounter=d with{Reply=d.Reply with{Loss=u.Loss,Escaped=u.Escaped}};
                }else{
                    var next=replies?d with{Reply=Total(d.Reply,hit)}:d with{Attack=Total(d.Attack,hit)};
                    ActiveDuels[i]=target.Encounter=next;
                    if(Get(replies?d.Second:d.First) is {} other)other.Encounter=next;
                }
                d.Rounds.Add(new(Tick,replies,replies?NoBlow:hit,replies?hit:NoBlow){
                    Source=caster.Id,Target=target.Id,AimedAt=shot.AimedAt,Targets=shot.Victims.Length,
                    Intercepted=shot.Kind==CastKind.Bolt&&shot.AimedAt!=0&&shot.AimedAt!=target.Id,
                    CastAt=shot.Start,Launched=shot.Release,Kind=shot.Kind,AimX=shot.AimX,AimY=shot.AimY,
                    ImpactX=shot.X,ImpactY=shot.Y,TargetX=at.X,TargetY=at.Y,TargetLoss=d.Unit?.Loss??0});
                if(hit.Escaped&&d.Unit==null){
                    ActiveDuels.RemoveAt(i);
                    Settle(target.Encounter!,Get(d.First)!,Get(d.Second)!,target.Name+"以器符脱身，交手中止");
                }
                continue;
            }
            if(hit.Loss<=0)continue;
            if(d?.Chase!=null)Disengage(d,false);
            if(target.Moving&&Wild){
                int map=Area[target.Site],cell=Maps[map].CellAt(at.X,at.Y);
                if(Maps[map].Land(cell))StandAtFoot(target,map,cell,at);
            }
            if(hit.Loss>=1)Die(target,"遭"+caster.Name+"施展"+shot.Blow.Move+"击杀",caster);
            else if(target.Encounter==null){Wound(target,caster,hit.Loss);WoundAlert(target);}
        }
        collateralHits.Clear();
    }

    public bool HostileToControl(Actor target){
        if(Get(PossessedId) is not {} caster||target==caster||OnMap(target)!=OnMap(caster))return false;
        if(caster.Encounter is {} fight&&fight.Motive!=DuelMotive.Spar&&target.Encounter is {} other){
            if(fight.Unit is {} side&&other.Unit is {Out:false} enemy&&enemy.Red!=side.Red&&
               fight.Site==other.Site&&fight.CampaignId==other.CampaignId&&fight.RaidLeader==other.RaidLeader)return true;
            if(ReferenceEquals(fight,other)&&(fight.First==target.Id||fight.Second==target.Id))return true;
        }
        return target.Ties?.Cases?.Exists(grudge=>grudge.Target==caster.Id&&grudge.Master==0&&grudge.Active&&
            grudge.Cause==Offense.Assault)==true;
    }
}
