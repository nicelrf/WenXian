using static WenXian.Sim.Work;
namespace WenXian.Sim;

public sealed partial class World {
    public static readonly string[] WildMaterials=["皮骨","精血","妖丹"];
    void WildGift(Actor p,int kind,int count,string source="山界猎获"){
        if(MountainParty(p)){
            for(int i=0;i<count;i++){
                var recipient=MountainLootRecipient(p);
                GiveWildShare(recipient,kind,1,source);
                FactOf(recipient,Deed.Loot,"分得同行收获·"+WildMaterials[kind]+"一份",p.Id,personal:true);
            }
            return;
        }
        GiveWildShare(p,kind,count,source);
    }
    void GiveWildShare(Actor p,int kind,int count,string source){
        if(!TryReceiveWildMaterial(p,kind,count,source))return;
        if(Mountains!.Visits.TryGetValue(p.Id,out var v))v.Collected+=count;
    }
    public string GatherWild(Actor p){
        if(Mountains is not {} w||!IsGreatWild(OnMap(p)))return "请先遁空入山";
        if((!Free(p)&&!(MountainParty(p)&&!p.Moving&&p.Encounter==null))||p.Plan!=null)
            return "请先落地停步，结束手中要事";
        int cell=ActualCell(p);var m=Maps[GreatWildMap];
        var d=w.Dens.MinBy(d=>m.DistanceSquared(cell,d.Cell))!;
        if(Math.Min(m.DistanceSquared(cell,d.Cell),LesserBoss(d.Kind)?m.DistanceSquared(cell,d.Detail):int.MaxValue)>9||!m.Connected(cell,d.Cell))return "请走到兽巢三格内";
        if(d.Fresh>Tick)return $"此巢尚需 {(d.Fresh-Tick+Month-1)/Month} 月才能再采";
        d.Fresh=Tick+I("wildsGather")*Month;
        int k=d.Depth>=2?1:0,count=1+d.Depth/2;
        WildGift(p,k,count,"兽巢拾取");w.Foraged++;
        FactOf(p,Deed.Treasure,$"在十万大山的兽巢旁拾得{WildMaterials[k]}{count}份",personal:true);
        return "";
    }
    void WildTick(){
        var w=Mountains!;
        if(w.Scars.Count>0&&w.Scars[0].At+65<=Tick)w.Scars.RemoveAll(s=>s.At+65<=Tick);
        if(Tick%Month==0){
            if(Tick%(I("wildsRenew")*Month)==0&&w.Beasts.Count<I("wildsLimit")){
                int den=ChooseDen();
                if(LesserBoss(w.Dens[den].Kind)||!ReplenishPatrol())SpawnBeast(den);
                w.Broods++;
            }
            if(Tick%Year==0&&w.Roll(100)<I("wildsRoam"))WildRoam();
        }
        UpdatePatrols(w);
        for(int i=w.Beasts.Count-1;i>=0;i--){
            var b=w.Beasts[i];
            if(b.Dead>=0){if(Tick-b.Dead>=14)w.Beasts.RemoveAt(i);continue;}
            if(Tick>=b.End&&b.Target==0&&b.RoamUntil==0){
                b.Dead=Tick;b.Hp=0;w.Aged++;continue;
            }
            if(b.RoamUntil>0&&Tick>=b.RoamUntil)ReturnWildRoamer(b);
            AdvanceBeast(b);
        }
    }
    void WildCombatTick(SortedDictionary<int,WildFighter> fighters){
        if(Tick%Month==0)
            foreach(var (id,h) in fighters.ToArray()){
                if(h.Last+2*Month>Tick)continue;
                if(h.Loss<=.15)fighters.Remove(id);else h.Loss-=.15;
            }
        foreach(var (id,f) in fighters){
            if(Get(id) is not {} caster)continue;
            if(f.Contact is {} contact&&Tick>=contact.Shot.Resolved+3)f.Contact=null;
            if(f.Attack!=null)AdvanceHuntCast(caster,f);
            if(f.Pack!=null)AdvanceHuntPack(caster,f,f.Pack);
            if(AuraOf(caster) is not {} magic)continue;
            if(!magic.Untargeted&&magic.Art is SecretArt.Swords or SecretArt.WolfGod)WildSpirits(caster,magic);
            if(magic.Art==SecretArt.Giant&&f.Move==Stomp&&Tick==f.AttackAt+2&&WildExposed(caster,magic.Map)){
                var ground=Maps[magic.Map];
                int cell=ActualCell(caster),aim=ground.CellAt(magic.X,magic.Y);
                if(cell<0||aim<0||!ground.Land(aim)||!ground.ClearPatch(cell,aim))continue;
                var foot=MotionAt(caster);
                if(LengthOf(foot.X-magic.X,foot.Y-magic.Y)>StompReach+1||!Sight(magic.Map,foot.X,foot.Y,magic.X,magic.Y))continue;
                magic.Land(Tick,magic.X,magic.Y);
                double power=FightingStats(caster).Damage;
                foreach(var target in BeastsOn(magic.Map)){
                    if(target.Dead>=0)continue;
                    var pos=WildCenter(ground,target);
                    if(LengthOf(pos.X-magic.X,pos.Y-magic.Y)>StompRadius+BossCore(target)||
                       !ground.ClearPatch(aim,target.Cell)||!Sight(magic.Map,magic.X,magic.Y,pos.X,pos.Y))continue;
                    HurtBeast(caster,target,power,true);
                }
            }
        }
    }
    void AdvanceBeast(WildBeast b){
        if(b.Target>0&&!IsGreatWild(b.Map)&&
           (Get(b.Target) is not {} target||OnMap(target)!=b.Map||!BeastTerritory(b,ActualCell(target)))){
            DropTarget(b);
            b.Cast=null;
        }
        if(b.Strike>0){
            if(b.Boss)LimitDrive(b);
            if(Tick>=b.Strike)WildHit(b);
        }else if(b.NextStep<=Tick)BeastTurn(b);
        if(b.Stepped==Tick&&b.From!=b.Cell)CommitWildStride(b);
        if(b.Target>0)WildReaction(b);
    }
    void WildRoam(){
        var w=Mountains!;
        if(w.Beasts.Count(b=>b.RoamUntil>0)>=2||w.Beasts.Count==0)return;
        int start=w.Roll(w.Beasts.Count),first=w.Roll(HumanMaps);
        WildBeast? traveller=null;
        for(int i=0;i<w.Beasts.Count;i++){
            var b=w.Beasts[(start+i)%w.Beasts.Count];
            if(b.Scout is {Team:<0}&&b.Dead<0&&b.Target==0&&b.RoamUntil==0&&b.Grade<=1&&!b.Boss){traveller=b;break;}
        }
        if(traveller is not {} t)return;
        for(int j=0;j<HumanMaps;j++){
            int map=(first+j)%HumanMaps;var m=Maps[map];
            var blocks=MountainBlocks(map,peaks:false);
            if(blocks.Length==0)continue;
            int cell=RoamingFoothill(map,m,blocks,w);
            if(cell<0)continue;
            MoveWildMap(t,map,cell);
            t.MountainHome=cell;
            t.RoamUntil=Tick+6*Month;
            w.Departures++;
            int s=Locate(map,cell);
            RememberEvent(s,t.Name+"越山而出，在"+Place(s)+"现身","山野",category:"妖兽离山");
            break;
        }
    }
    int RoamingFoothill(int map,Region m,int[] blocks,WildCountry w){
        int start=w.Roll(blocks.Length);
        for(int i=0;i<Math.Min(12,blocks.Length);i++){
            int block=blocks[(start+i)%blocks.Length];
            int width=Math.Min(HabitatSize,m.Width-block%m.Width),height=Math.Min(HabitatSize,m.Height-block/m.Width);
            int count=width*height,first=w.Roll(count);
            for(int j=0;j<count;j++){
                int index=(first+j)%count,cell=block+(index/width)*m.Width+index%width;
                if(m.OpenGround(cell)&&m.NearMountainPeak(cell)&&!AtMineMouth(map,cell)&&MountainGround(map,cell))return cell;
            }
        }
        return -1;
    }
    static void DropTarget(WildBeast b){
        b.Target=0;b.Strike=0;b.Aim=-1;
    }
    void MoveWildMap(WildBeast b,int map,int cell){
        b.Map=map;b.Cell=b.From=cell;b.Stepped=Tick;b.RouteLeft=0;b.Cast=null;DropTarget(b);
        if(b.Scout is {} scout)ClearWildImpact(scout);
    }
    void ReturnWildRoamer(WildBeast b){
        MoveWildMap(b,GreatWildMap,Mountains!.Dens[b.Den].Cell);
        b.MountainHome=0;b.RoamUntil=0;
    }
    static void ClearWildImpact(PatrolMember scout){
        scout.Focus=-1;scout.Landed=false;scout.Impact=-100;scout.Dash=-100;
    }
    bool WildExposed(Actor p,int map)=>!p.Child&&p.End>Tick&&OnMap(p)==map&&p.Encounter==null&&
        !p.BusyField&&!p.Passenger&&!p.InRealm&&p.Act is not (Heal or Retreat or Aid or Teach or Learn)&&
        p.AirStep<0&&!MotionAt(p).Airborne&&!UnderRoof(p)&&!InCampaign(p);
    readonly Dictionary<(int Map,int Zone),List<Actor>> wildTargetZones=[];
    readonly Stack<List<Actor>> spareWildTargetZones=[];
    long wildTargetTick=-1;
    IEnumerable<Actor> NearbyWildTargets(int map,int cell,int radius){
        if(wildTargetTick!=Tick){
            wildTargetTick=Tick;
            foreach(var zone in wildTargetZones.Values){zone.Clear();spareWildTargetZones.Push(zone);}
            wildTargetZones.Clear();
            foreach(var p in People){
                if(p.Child||p.End<=Tick)continue;
                int area=OnMap(p);
                if(area<0)continue;
                int foot=ActualCell(p);
                if(foot<0)continue;
                var key=(area,Maps[area].Zone(foot));
                if(!wildTargetZones.TryGetValue(key,out var zone)){
                    zone=spareWildTargetZones.Count>0?spareWildTargetZones.Pop():[];
                    wildTargetZones.Add(key,zone);
                }
                zone.Add(p);
            }
        }
        var m=Maps[map];int x=cell%m.Width,y=cell/m.Width;
        // Sample by actual foot position, then recheck live exposure when a beast chooses a target.
        for(int row=Math.Max(0,y-radius)/16;row<=Math.Min(m.Height-1,y+radius)/16;row++)
        for(int col=Math.Max(0,x-radius)/16;col<=Math.Min(m.Width-1,x+radius)/16;col++)
            if(wildTargetZones.TryGetValue((map,row*m.Columns+col),out var zone))
                foreach(var p in zone)yield return p;
    }
    static int BeastDirection(Region m,int from,int to){
        var a=m.Point(from);var b=m.Point(to);
        return (int)Math.Round(Math.Atan2(b.Y-a.Y,b.X-a.X)*4/Math.PI)&7;
    }
    void BeastTurn(WildBeast b){
        if(b.Scout is {Team:>=0} member){PatrolTurn(b,member);return;}
        var m=Maps[b.Map];var k=WildKinds[b.Kind];
        int home=b.Mountain||b.RoamUntil>0?b.MountainHome:Mountains!.Dens[b.Den].Cell;
        if(!m.Land(b.Cell)||!m.Land(b.From)){
            if(b.Mountain)MoveWildMap(b,b.Map,home);
            else ReturnWildRoamer(b);
            return;
        }
        bool nativeMountain=IsGreatWild(b.Map);
        var p=Get(b.Target);
        int mark=p!=null&&WildExposed(p,b.Map)?ActualCell(p):-1;
        if(mark<0||m.DistanceSquared(b.Cell,mark)>144||!BeastTerritory(b,mark)||
           nativeMountain&&b.Mountain&&m.DistanceSquared(home,mark)>144){p=null;DropTarget(b);}
        if(p==null&&!BeastPatrolGround(b,b.Cell)){
            BeastStep(b,home,returning:true);
            return;
        }
        if(p==null){
            int range=b.RoamUntil>0?10:b.Boss?100:44,near=range;
            void Consider(Actor q){
                if(Get(q.Id)!=q||OnMap(q)!=b.Map)return;
                int c=ActualCell(q);
                if(c<0)return;
                int dist=m.DistanceSquared(b.Cell,c);
                if(dist>=range||dist>near||dist==near&&p!=null&&q.Id>=p.Id||
                   !WildExposed(q,b.Map)||!BeastPatrolGround(b,c)||!BeastTerritory(b,c)||
                   b.Mountain&&(nativeMountain&&m.DistanceSquared(home,c)>144||!WildLine(b,q)))return;
                near=dist;p=q;mark=c;
            }
            if(b.Mountain||b.RoamUntil>0){
                foreach(var q in NearbyWildTargets(b.Map,b.Cell,b.RoamUntil>0?4:b.Boss?10:7))Consider(q);
            }else{
                foreach(int id in Mountains!.Visits.Keys)if(Get(id) is {} q)Consider(q);
            }
        }
        if(p!=null){
            if(b.Target==0)FactOf(p,Deed.Expedition,"在"+Maps[b.Map].Name+"遇到"+b.Title+b.Name,personal:true);
            b.Target=p.Id;b.Dir=BeastDirection(m,b.Cell,mark);
            int distance=m.DistanceSquared(b.Cell,mark);
            if(b.Boss&&ChangeAngle(b,mark))return;
            b.RouteLeft=0;
            if(distance<=WildReach(b)*WildReach(b)&&m.ClearPatch(b.Cell,mark)&&WildLine(b,p)){
                if(Sliding(b,Tick)){b.NextStep=b.Stepped+StrideTicks(b)+4;return;}
                if(Tick>=b.NextAttack){
                    if(b.Boss)StartBossCast(b,mark);
                    else{
                        var solo=b.Scout!;
                        solo.Heavy=solo.Swings++%2==1;
                        int wind=solo.Heavy?k.Windup:Math.Max(4,(int)Math.Ceiling(Scouts[b.Kind-8].Tap/2.4));
                        b.Charge=Tick;b.Strike=Tick+Math.Max(4,wind*I("wildsWarning")/100);b.Aim=mark;
                    }
                }
                b.NextStep=Tick+2;
            }else BeastStep(b,mark);
            return;
        }
        // A projectile already in flight can land after its owner falls.
        // Do not erase that last contact with idle regeneration in the same tick.
        if(b.Hp<1&&b.Hit<Tick&&(!b.Mountain||!b.Boss||Tick>=b.Hit+2*Month)){
            b.Hp=Math.Min(1,b.Hp+.012);
            if(b.Hp==1)b.Contribution=null;
        }
        WalkBeat(b,m,home);
    }
    // Hold a bearing through several cells. Rest only at the end of a run.
    void WalkBeat(WildBeast b,Region m,int home){
        if(b.RouteLeft==0){
            b.RouteLeft=6+BeastRoll(b,6);
            if(b.From!=b.Cell&&BeastRoll(b,4)==0){
                b.NextStep=Tick+12+BeastRoll(b,9);return;
            }
        }
        int limit=b.Boss?6:7, dist=m.DistanceSquared(b.Cell,home);
        var houses=b.Boss?null:Houses(b.Map);
        int blocked=houses?.BlockedMask(m,b.Cell)??0;
        int best=-1,top=int.MinValue,offset=BeastRoll(b,8);
        int dx=b.Cell%m.Width-b.From%m.Width,dy=b.Cell/m.Width-b.From/m.Width;
        bool fold=Sliding(b,Tick);
        for(int i=0;i<8;i++){
            int side=(i+offset)&7;
            int to=m.Step(b.Cell,side);
            if(!m.Land(to)||!BeastPatrolGround(b,to)||!MountainBeastGround(b,to)||(blocked&(1<<side))!=0)continue;
            if(fold&&to-b.Cell!=b.Cell-b.From)continue;
            int d=m.DistanceSquared(to,home);
            if(d>limit*limit&&d>=dist)continue;
            if(b.Boss){
                if(!BossEdge(b,b.Cell,to)||!BossVisitors(b,b.Cell,to))continue;
            }else{
                if(ReservedStep(b,to))continue;
                if(IsGreatWild(b.Map)){
                    if(!PatrolEdge(m,b.Cell,side))continue;
                }else if(!m.ClearPatch(b.Cell,to))continue;
            }
            int vx=to%m.Width-b.Cell%m.Width,vy=to/m.Width-b.Cell/m.Width;
            int dot=dx*vx+dy*vy;
            int smooth=dx==vx&&dy==vy?17:dot>0?11:dot==0?0:-13;
            int value=smooth+BeastRoll(b,10)-(dist>limit*limit/2?2*(d-dist):0);
            if(value>top){top=value;best=to;}
        }
        if(best<0){
            b.NextStep=fold?b.Stepped+StrideTicks(b)+4:Tick+3;
            return;
        }
        int pace=PatrolStride(b,m,best,b.Boss?WildKinds[b.Kind].Pace:7);
        b.NextStep=Tick+pace+MarshDelay(b);
        b.Dir=BeastDirection(m,b.Cell,best);b.From=b.Cell;b.Cell=best;b.Stepped=Tick;
        b.RouteLeft--;
    }
    // Reactions run on the actor's own recovery clock, including the beast's windup.
    // Choosing a retreat is a normal travel order, subject to real path and house checks.
    void WildReaction(WildBeast b){
        if(Get(b.Target) is not {} p||!WildExposed(p,b.Map))return;
        if(IsGreatWild(b.Map)&&p.Party is {Kind:OutingKind.Mountain} party){
            MountainOutingReaction(party,p,b);return;
        }
        if(IsPossessed(p))return;
        var h=WildFighters!.GetValueOrDefault(p.Id);
        if(h?.Loss>=.35&&Mountains?.Visits.TryGetValue(p.Id,out var visit)==true&&
           p.Party==null&&p.Plan==null&&p.CrossingId==0&&!p.Mind.Guided&&p.TaskMine<0&&p.Cargo.Count==0&&
           WildReturnDestination(p,visit) is int retreat&&retreat>=0){
            if(p.Act==Wander&&p.Leg is {Flight:0}&&p.Focus!=retreat){
                var foot=MotionAt(p);int cell=ActualCell(p);
                if(Maps[b.Map].Land(cell))StandAtFoot(p,b.Map,cell,foot);
            }
            if(Go(p,retreat,"妖势凶猛，撤离十万大山",BeastEscape(p))){
                FactOf(p,Deed.Expedition,"为避"+b.Name+"，负伤撤出大山",personal:true);return;
            }
        }
        if(p.Moving&&b.Mountain)CheckHuntApproach(p,b);
        if(b.Boss&&b.Strike>0){
            h=WildBody(p);
            if(b.Charge==Tick&&!p.Moving&&p.Plan==null&&p.Party==null&&p.TaskMine<0&&Free(p)&&
               h.Loss<.48&&BeastRoll(b,100)<(p.DisabledByWound?14:38)&&!SpaceFromBeast(p,b))CircleBoss(p,b);
            if(b.Strike-Tick==3&&h.Ready<=Tick&&p.Fatigue<.9&&UnderBossArt(b,p)&&
               BeastRoll(b,100)<(p.DisabledByWound?7:21)){
                h.Evade=Tick+6;h.Ready=Tick+18;p.Fatigue=Math.Min(1,p.Fatigue+.1);
            }
        }
        if(p.Moving){
            if((!b.Mountain||h?.Loss is not >=.35)&&(h==null||h.NextAttack<=Tick))StrikeBeast(p,b);
            return;
        }
        if(!Free(p)||p.Plan!=null||p.Party!=null||p.Mind.Guided||p.TaskMine>=0||p.Cargo.Count!=0)return;
        if(b.Mountain&&h!=null&&MountainWithdraw(p,b,h))return;
        if(b.RoamUntil>0&&(h?.Loss>=.4||FightingStats(p).Damage*2<BeastForce(b))&&
           (h==null||h.FleeAgain<=Tick)){
            h=WildBody(p);h.FleeAgain=Tick+Month;
            var m=Maps[b.Map];int src=ActualCell(p),end=-1,best=m.DistanceSquared(src,b.Cell);
            for(int i=0;i<8;i++){
                int cell=src;
                for(int step=0;step<15;step++){
                    cell=m.Step(cell,i);
                    if(!m.Land(cell))break;
                    int dist=m.DistanceSquared(cell,b.Cell);
                    if(dist>best&&!m.OccupiedPlots.Contains(cell)){end=cell;best=dist;}
                }
            }
            if(end>=0&&Go(p,Locate(b.Map,end),"避开离山的"+b.Name,BeastEscape(p))){
                FactOf(p,Deed.Expedition,"为避离山的"+b.Name+"，沿路撤离",personal:true);return;
            }
        }
        if(b.Mountain&&h?.Loss>=.35)return;
        SpaceFromBeast(p,b);
        if(!p.Moving&&IsGreatWild(b.Map)&&p.Act==Work.Rest&&h?.LastTarget==b.Id&&h.NextAttack>=Tick)
            p.Why="独自迎战"+b.Name;
        if(h!=null&&h.NextAttack>Tick)return;
        if(StrikeBeast(p,b)!=""&&p.Path==Discipline.Body&&b.Strike==0&&Cell(p.Site)!=b.Cell&&
            Maps[b.Map].DistanceSquared(ActualCell(p),b.Cell)<=36)
            Go(p,Locate(b.Map,b.Cell),"趋近"+b.Name+"，准备还击");
    }
    // Eight-neighbour breadth-first search limited to the current encounter.
    // Respect corner cuts and the same house masks as travellers on human maps.
    int MarshDelay(WildBeast b){
        var m=Maps[b.Map];
        b.BogDelay=0;
        foreach(int id in WildFighters!.Keys){
            if(Get(id) is not {} caster||AuraOf(caster) is not {Art:SecretArt.Marsh,Untargeted:false} pool||pool.Map!=b.Map)continue;
            var at=m.Point(b.Cell);
            if(pool.Contains(at.X,at.Y))b.BogDelay=Math.Max(b.BogDelay,(int)Math.Min(3*WildKinds[b.Kind].Pace,(pool.Start+10*TickRate-Tick)*.75));
        }
        return b.BogDelay;
    }
    void BeastStep(WildBeast b,int goal,bool returning=false){
        var m=Maps[b.Map];var houses=Houses(b.Map);
        bool nativeMountain=IsGreatWild(b.Map);
        b.NextStep=Tick+WildKinds[b.Kind].Pace+MarshDelay(b);
        if(goal==b.Cell)return;
        if(b.Kind==6&&Sliding(b,Tick)){
            // Before a change of bearing, let the long tail fold at the old angle.
            int forward=b.Cell+(b.Cell-b.From);
            if(m.DistanceSquared(forward,goal)>=m.DistanceSquared(b.Cell,goal))return;
        }
        // Close the gap directly on open ground. A tied BFS path can otherwise
        // start a serpent diagonally and swing its tail across a reserved side.
        if(b.Boss&&b.Target!=0){
            int direct=-1,score=m.DistanceSquared(b.Cell,goal);
            for(int side=0;side<8;side++){
                int next=m.Step(b.Cell,side);
                if(!m.Land(next)||!MountainBeastGround(b,next)||m.DistanceSquared(next,goal)>=score||
                   Sliding(b,Tick)&&next-b.Cell!=b.Cell-b.From||
                   !BossEdge(b,b.Cell,next)||!BossVisitors(b,b.Cell,next))continue;
                score=m.DistanceSquared(next,goal);direct=next;
            }
            if(direct>=0){
                b.Dir=BeastDirection(m,b.Cell,direct);b.From=b.Cell;b.Cell=direct;b.Stepped=Tick;return;
            }
        }
        Span<int> queue=stackalloc int[128],first=stackalloc int[128];
        int size=1,best=m.DistanceSquared(b.Cell,goal),step=-1;
        queue[0]=b.Cell;
        for(int j=0;j<size&&size<128&&best>0;j++){
            int from=queue[j],blocked=houses?.BlockedMask(m,from)??0;
            for(int side=0;side<8&&size<128;side++){
                int cell=m.Step(from,side);
                if((blocked&(1<<side))!=0||!m.Land(cell)||queue[..size].Contains(cell))continue;
                if(b.Boss){
                    if(!BossEdge(b,from,cell)||j==0&&!BossVisitors(b,from,cell))continue;
                }else if(nativeMountain&&!AwayFromBossCourts(m,cell)||j==0&&!BeastWolfLane(b,cell))continue;
                if(!MountainBeastGround(b,cell))continue;
                if(nativeMountain&&b.Mountain&&m.DistanceSquared(b.MountainHome,cell)>144)continue;
                int dist=m.DistanceSquared(cell,goal);
                first[size]=j==0?cell:first[j];queue[size]=cell;
                if(returning&&BeastPatrolGround(b,cell)){best=0;step=first[size];break;}
                if(dist<best){best=dist;step=first[size];}
                size++;
                if(dist==0)break;
            }
            if(!returning&&b.Target==0&&best>0&&j==0)break;
        }
        if(step<0)return;
        if(b.Kind==6&&Sliding(b,Tick)&&step-b.Cell!=b.Cell-b.From)return;
        b.Dir=BeastDirection(m,b.Cell,step);b.From=b.Cell;b.Cell=step;b.Stepped=Tick;
    }
    bool WildLine(WildBeast b,Actor p){
        
        var from=Maps[b.Map].Point(b.Cell);var at=MotionAt(p);
        return Sight(b.Map,from.X,from.Y,at.X,at.Y);
    }
    public WildBeast? WildThreat(Actor p){
        int map=OnMap(p);
        if(map<0)return null;
        WildBeast? close=null;
        foreach(var b in BeastsOn(map))if(b.Dead<0&&(b.Target==p.Id||b.Boss&&b.Strike>0)&&
            (b.Target==p.Id||UnderBossArt(b,p))&&
            (close==null||b.Strike!=0&&(close.Strike==0||b.Strike<close.Strike)))close=b;
        return close;
    }
    WildFighter WildBody(Actor p){
        var fighters=WildFighters!;
        if(!fighters.TryGetValue(p.Id,out var f)){
            if(p.Encounter==null)FitForBattle(p,p.Party!=null);
            fighters[p.Id]=f=new();
        }
        f.Last=Tick;return f;
    }
    public string WildEvade(Actor p){
        if(!IsPossessed(p)||WildThreat(p)==null||!WildExposed(p,OnMap(p)))return "眼下无需闪避";
        var f=WildBody(p);
        if(Tick<f.Ready)return "闪身尚未恢复";
        if(p.Fatigue>.9)return "体力不足";
        f.Evade=Tick+6;f.Ready=Tick+18;p.Fatigue=Math.Min(1,p.Fatigue+.1);
        return "";
    }
    double BeastForce(WildBeast b)=>b.Boss?b.ChiefRank>0?stageStats[b.ChiefRank,0].Damage*.9:BossPower:PatrolPower(b);
    public double BeastHealth(WildBeast b)=>b.Boss?
        b.ChiefRank>0?stageStats[b.ChiefRank,0].Health*6:BossVitality*(b.Mountain?1.6:1):PatrolHealth(b);
    double PatrolLoss(Actor p,BaseStats s,double blow){
        double loss=blow/(blow+s.Defense)*.46*100*stageStats[p.Rank,Stage(p)-1].Damage/(C("damage0")*s.Health);
        return Math.Clamp(loss,.002,.66);
    }
    void WildHit(WildBeast b){
        if(b.Boss){BossHit(b);return;}
        var k=WildKinds[b.Kind];var m=Maps[b.Map];
        int aim=b.Aim;b.Aim=-1;b.Strike=0;b.NextStep=Tick+6;b.NextAttack=Tick+10;
        if(b.Scout is {} scout){scout.Impact=Tick;scout.Focus=aim;scout.Landed=false;b.NextStep=Tick+4;}
        if(Get(b.Target) is not {} p||!WildExposed(p,b.Map)){DropTarget(b);return;}
        int c=ActualCell(p);
        if(c<0||m.DistanceSquared(c,aim)>k.Radius*k.Radius||!m.ClearPatch(b.Cell,c)||!WildLine(b,p))return;
        var f=WildBody(p);
        if(Tick<f.Evade||!IsPossessed(p)&&BeastRoll(b,100)<(p.DisabledByWound?7:21))return;
        var s=Stats(p);
        if(b.Scout is {} contact)contact.Landed=true;
        double raw=BeastForce(b)*(b.Scout is {Heavy:false}?1:k.Force)*C("wildsHarm")/100;
        double blow=KitGuard(p,raw,true,false,out bool escaped,patrol:true).Remaining;
        if(escaped){DropTarget(b);b.NextStep=Tick+Month;return;}
        SchoolGuard(p,ref blow);
        if(raw>0)WearOnHit(p);
        if(blow<=0)return;

        f.Struck=Tick;f.Impactor=b.Id;f.PushX=f.PushY=0;
        WildInjury(b,p,f,PatrolArt(b),PatrolLoss(p,s,blow));
    }
    void WildInjury(WildBeast b,Actor p,WildFighter f,string art,double loss){
        double before=f.Loss;
        f.Loss=Math.Min(1,f.Loss+loss);
        if(f.Loss>=1){
            if(!b.Mountain)Mountains!.Victims++;
            // A surviving pair can finish the fight even if the guide falls.
            // LeaveOuting removes the old leader and advances the loot cursor.
            if(p.Party is {Kind:OutingKind.Mountain,Members.Count:>=3,Stage:OutingStage.Walk or OutingStage.Pause} o&&
               o.Leader==p.Id&&Get(o.Members[1]) is {} next){
                o.Leader=next.Id;next.Act=Work.Invite;p.Act=Work.Keep;
            }
            Die(p,"遭"+b.Name+"以「"+art+"」击杀");return;
        }
        if(before<.6&&f.Loss>=.6){
            FactOf(p,Deed.Injured,"被"+b.Name+"的「"+art+"」重创，急需撤离",personal:true);
            BeastWound(p,b.Name);
        }
    }
    (double X,double Y) WildCenter(Region m,WildBeast b){
        var pos=m.Point(b.Cell);
        var offset=b.Boss?BossOffset(m,b,Tick):default;
        return (pos.X+offset.X,pos.Y+offset.Y);
    }
    (bool Melee,double Reach,int Delay) BeastAttack(Actor p,WildBeast b){
        bool melee=p.Path==Discipline.Body&&p.UsableWeapon?.Style!=Armory.Bow;
        int reach=melee?2:6,delay=melee?8:12;
        if(p.UsableWeapon is {Style:Armory.Bow} bow){
            var archery=BowSpec.For(bow);
            reach=Math.Max(2,(int)Math.Round(archery.Range/45.25));delay=archery.DrawTicks+archery.FlightTicks;
        }
        BeastMoveRules(p,ref reach,ref delay);
        return (melee,reach+BossCore(b)/WildTileSpan,delay);
    }
    bool BeastInRange(Actor p,WildBeast b,int c,ref double bodyReach,out bool beyondWeapon){
        var m=Maps[b.Map];
        beyondWeapon=c>=0&&m.DistanceSquared(c,b.Cell)>bodyReach*bodyReach;
        if(beyondWeapon){
            // Preview the same loadout WildBody will fit on entry, without
            // equipping anything for an invalid or out-of-range command.
            var gear=p.Encounter==null&&WildFighters?.ContainsKey(p.Id)!=true?
                BattleGear(p,GearSlot.Attack,p.Party!=null):p.Bag.Worn(GearSlot.Attack);
            if(gear?.Info.Law is {} law&&CanPower(p,gear))
                bodyReach=Math.Max(bodyReach,(WildRelicReach(gear.Kind,law)+BossCore(b))/WildTileSpan);
        }
        return c>=0&&m.DistanceSquared(c,b.Cell)<=bodyReach*bodyReach&&m.ClearPatch(c,b.Cell)&&WildLine(b,p);
    }
    public string StrikeBeast(Actor p,WildBeast b){
        if(b.Dead>=0||BeastRoster(b)?.Contains(b)!=true||!WildExposed(p,b.Map))return "眼下无法出手";
        var m=Maps[b.Map];int c=ActualCell(p);
        var (melee,bodyReach,delay)=BeastAttack(p,b);
        if(!BeastInRange(p,b,c,ref bodyReach,out bool beyondWeapon))return "距离太远或有山水阻隔";
        var f=WildBody(p);
        if(Tick<f.NextAttack||f.Attack!=null)return "尚在收招";
        if(CombatSecret(p)!=SecretArt.None){
            var pos=MotionAt(p);var mark=m.Point(b.Cell);
            InvokeSecret(p,pos.X,pos.Y,mark.X,mark.Y);
        }
        if(AuraOf(p) is {Art:SecretArt.Giant} giant){
            var foot=MotionAt(p);var mark=WildCenter(m,b);
            double dx=mark.X-foot.X,dy=mark.Y-foot.Y;
            double gap=LengthOf(dx,dy);
            if(gap>StompReach+StompRadius+BossCore(b))return "距离太远，无法践踏";
            double step=StompReach/Math.Max(StompReach,gap);
            double x=foot.X+dx*step,y=foot.Y+dy*step;
            if(!Sight(b.Map,foot.X,foot.Y,x,y))return "落脚处有阻隔";
            giant.X=x;giant.Y=y;
        }
        if(p.Path==Discipline.Spirit&&CanAttackWith(p,AttackKind.Wolves)&&p.Wolves is {Count:>0}&&PackLimit(p)>0){
            if(beyondWeapon)return "尚未进入御狼范围";
            return CommandHuntPack(p,b,f,delay);
        }
        if(AuraOf(p)?.Art!=SecretArt.Giant&&TryWildRelic(p,b,f,m,c,delay,beyondWeapon))return "";
        if(beyondWeapon)return "尚未进入攻击范围";
        if(melee&&p.Moving&&p.Party is {Kind:OutingKind.Mountain} o&&PartyFootwork(p,o)&&
           p.Leg is {Style:Gait.Travel}&&!InMelee(p,b,c,bodyReach))return "尚未进入攻击范围";
        if(p.Bag.Worn(GearSlot.Attack) is {Info.Law:not null} active&&ResolveArmedStrike(p,false,false).Name==active.Info.Name)
            return "法器够不到目标";
        var (name,power,source)=ResolveArmedStrike(p,true,false);
        if(source<0)WearOnStrike(p,name);
        if(name==""){power=FightingStats(p).Damage;name=melee?"击掌":"凝气击";}
        StartHuntCast(p,b,f,name,power,source,melee,delay,bodyReach);
        return "";
    }
    void WildSpirits(Actor p,Manifestation aura){
        if(!WildExposed(p,aura.Map))return;
        var at=MotionAt(p);var m=Maps[aura.Map];
        if(aura.Art==SecretArt.WolfGod&&BeastById(WildFighters![p.Id].LastTarget) is {Dead:<0} mark&&mark.Map==aura.Map){
            var target=BeastPosition(m,mark,Tick);
            StepWolfGod(p,aura,-mark.Id,at.X,at.Y,target.X,target.Y);
        }
        foreach(var b in BeastsOn(aura.Map)){
            if(b.Dead>=0||b.Target!=p.Id&&WildFighters![p.Id].LastTarget!=b.Id||aura.Art!=SecretArt.WolfGod&&!WildLine(b,p))continue;
            var pos=aura.Art==SecretArt.WolfGod?BeastPosition(m,b,Tick):m.Point(b.Cell);
            double gap=Math.Max(0,LengthOf(at.X-pos.X,at.Y-pos.Y)-BossCore(b));
            if(aura is {Art:SecretArt.WolfGod,Wolf:{} wolf}&&Tick-aura.Start<=1&&gap<=160&&b.Strike==0&&
               Sight(b.Map,wolf.X,wolf.Y,pos.X,pos.Y)){
                int target=ActualCell(p),best=b.Cell;
                if(target<0)continue;
                for(int i=0;i<8;i++){
                    int step=m.Step(b.Cell,i);
                    if(!m.Land(step)||!MountainBeastGround(b,step)||b.Target==0&&!BeastPatrolGround(b,step)||
                        m.DistanceSquared(target,step)<=m.DistanceSquared(target,best)||
                        (b.Boss?!BossEdge(b,b.Cell,step)||!BossVisitors(b,b.Cell,step):!BeastWolfLane(b,step)))continue;
                    best=step;
                }
                if(best!=b.Cell){
                    b.Dir=BeastDirection(m,b.Cell,best);b.From=b.Cell;b.Cell=best;
                    b.Stepped=Tick;b.BogDelay=0;b.NextStep=Tick+3;b.Stride=3;
                }
            }
            double power=SecretPower(p,aura,-b.Id,pos.X,pos.Y,gap);
            if(power>0)HurtBeast(p,b,power,aura.Art==SecretArt.Swords);
        }
    }
    void HurtBeast(Actor? p,WildBeast b,double power,bool melee,HuntCast? cast=null){
        double dealt=power*(b.Boss?C("duelForce"):melee?29:23)/BeastHealth(b);
        if(b.Boss&&b.Strike>Tick&&BossArt(b).Move==BeastMove.Carapace)dealt*=.5;
        if(b.Dead>=0||dealt<=0||!double.IsFinite(dealt))return;
        int hunter=p?.Id??cast!.Fallen;
        if(b is {Mountain:true,Boss:true}){
            var ledger=b.Contribution??=new();
            ledger[hunter]=ledger.GetValueOrDefault(hunter)+Math.Min(b.Hp,dealt);
        }
        b.Hp=Math.Max(0,b.Hp-dealt);b.Hit=Tick;
        if(p!=null){
            if(b.Scout is {Team:>=0} member)PatrolProvoked(b,member,p);
            else if(b.Target==0&&(IsGreatWild(b.Map)||OnMap(p)==b.Map&&BeastPatrolGround(b,b.Cell)&&
                BeastTerritory(b,ActualCell(p))))b.Target=p.Id;
        }
        if(b.Hp>0)return;
        b.Dead=Tick;DropTarget(b);
        if(b.Mountain){
            if(b.Boss)ChiefSpoils(b,p?.Name??Past.GetValueOrDefault(hunter)?.Name??"已故修士");
            if(p==null)return;
            if(!b.Boss){
                FactOf(p,Deed.Loot,$"猎杀{b.Name}，得{MinorSpoils(p,b)}",personal:true);
                LearnBeastTrack(p,b);
            }
            Practice(p,Rate(p)*(1+b.Grade)/12);
            return;
        }
        var w=Mountains!;w.Slain++;
        if(p==null){
            p=cast?.Companions?.Select(Get).FirstOrDefault(q=>q!=null&&OnMap(q)==b.Map);
            if(p==null)return;
        }
        if(w.Visits.TryGetValue(hunter,out var visit))visit.Slain++;
        int count=1+b.Grade;
        WildGift(p,0,count);WildGift(p,1,1);
        bool core=w.Roll(100)<8+15*b.Grade;
        if(core)WildGift(p,2,1);
        if(p.Id==hunter)Practice(p,Rate(p)*(1+b.Grade)/12);
        string supplies="、"+MinorSpoils(p,b);
        LearnBeastTrack(p,b);
        string outcome=MountainParty(p)?"，猎获由同队轮分":
            $"，得皮骨{count}份、精血一份"+(core?"、妖丹一枚":"")+supplies;
        FactOf(p,Deed.Loot,(p.Id==hunter?"斩":"收取同伴临终一击所猎的")+b.Title+b.Name+outcome,personal:true);

    }
}
