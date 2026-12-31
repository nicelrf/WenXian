using System.Text.Json.Serialization;
namespace WenXian.Sim;

public sealed class WildPatrol {
    public int Den,Home,Watch,Radius,Goal,Target,Last=-1,Lead=-1;
    public long Change,Observe,Rest,Signal,Seen;
    public int[] Kinds=[];
    [JsonIgnore] public int Leash=>Radius+3;
    [JsonIgnore] internal int[]? Area;
    [JsonIgnore] internal readonly WildBeast?[] Crew=new WildBeast?[3];
}
public sealed class PatrolMember {
    public int Team,Seat,Focus=-1,Swings;
    public long Dash=-100,Ready,Impact=-100;
    public bool Heavy,Landed;
}
public sealed record PatrolForm(string Key,string Name,string Strike,string Special,int Rank,int Stage,
    double Attack,double Body,double Force,int Tap,int End,int Peak,int Last,
    double Close,int Reach,int Radius,int Pace,int Delay,string Hint);
public sealed partial class World {
    // Stage-relative values from the ten approved rigs. The full-equipment
    // adjustment is part of Attack, never applied to the opposing character.
    static PatrolForm[] PatrolProfiles()=>[
        new("dhole","裂颌豺","偏颌咬","衔骨扑",0,10,0.8619,1.01,1.36,8,18,14,27,1.5,2,1,4,29,"衔骨扑前会压低前身，横移避开。"),
        new("mill","噬骨磨","磕齿","错齿碾",0,10,0.99199072,1.35,1.39,10,21,21,40,1.4,2,1,6,37,"磨沿合拢时让开正面。"),
        new("toad","灯喉蟾","颌牙顶","鼓囊雷鸣",1,1,0.8695,1.115,1.58,8,19,20,41,1.5,4,1,5,32,"鼓囊后吐出青色声浪。"),
        new("stump","绊足桩","根挑","横根绊",1,1,1.26382053,1.25,1.23,8,19,19,36,1.4,3,1,6,40,"横根扫过地面，绕至根后。"),
        new("mantis","青镰螳","挑镰","抱月剪",1,2,0.8061,0.98,1.48,9,19,16,29,1.5,2,1,4,31,"双镰合击前从侧翼脱离。"),
        new("watchman","提灯傀","探木爪","照影灼",1,2,1.33411233,1.14,1.55,9,21,22,38,1.5,4,1,5,36,"提灯照影，灼烧落点。"),
        new("shanxiao","赭掌魈","长臂掴","赭拳陷地",1,3,0.753,1.31,1.64,10,24,20,38,1.5,2,1,5,37,"猿跃抢位，双掌砸地。"),
        new("gatherer","背篓伥","镐背敲","倒钩镐",1,3,1.31133258,1.24,1.29,10,22,18,35,1.5,2,1,5,36,"绕至侧面用铁镐倒钩。"),
        new("lotus","枯荷魅","拂水爪","残荷掩月",1,3,1.28100297,1.14,1.51,9,21,17,31,1.5,3,1,4,36,"荷叶开合，叶下探爪。"),
        new("kite","断线鸢","掠翅","断线折飞",1,3,1.66578549,1.03,1.4,9,21,17,36,2,3,1,3,31,"折返掠击，留意翼尖。")
    ];
    public static readonly PatrolForm[] Scouts=PatrolProfiles();
    static IEnumerable<WildKind> PatrolKinds()=>PatrolProfiles().Select(a=>new WildKind(
        a.Name,a.Special,a.Body,a.Force,a.Reach,a.Radius,(int)Math.Ceiling(a.Peak/2.4),a.Pace));
    public static string PatrolArt(WildBeast b)=>b.Scout!.Heavy?Scouts[b.Kind-8].Special:Scouts[b.Kind-8].Strike;
    double PatrolPower(WildBeast b){
        var a=Scouts[b.Kind-8];return stageStats[a.Rank,a.Stage-1].Damage*a.Attack;
    }
    double PatrolHealth(WildBeast b){
        var a=Scouts[b.Kind-8];return stageStats[a.Rank,a.Stage-1].Health*a.Body;
    }
    // Each consecutive pair of complementary species occupies a different
    // patrol. The first ten pairs already include every species twice.
    static readonly (int Den,int A,int B,int Extra)[] Posts=[
        (2,8,9,10),(12,14,15,16),(3,10,11,8),(18,16,17,14),(9,12,13,11),
        (5,9,10,-1),(16,15,16,17),(10,11,12,-1),(22,17,14,15),(11,13,8,-1),
        (7,10,12,-1),(14,13,15,12),(17,14,17,-1),(6,9,11,-1)
    ];
    void SeedPatrols(int limit){
        var w=Mountains!;
        int budget=Math.Min(36,limit-8),groups=Math.Min(Posts.Length,budget/2);
        int spare=budget-2*groups;
        for(int i=0;i<groups;i++){
            var slot=Posts[i];var den=w.Dens[slot.Den];
            bool triple=slot.Extra>=0&&spare>0;
            if(triple)spare--;
            var team=new WildPatrol{Den=slot.Den,Home=den.Cell,Goal=den.Cell,Watch=4+den.Depth+w.Roll(2),
                Radius=6+den.Depth+w.Roll(3),Kinds=triple?[slot.A,slot.B,slot.Extra]:[slot.A,slot.B]};
            w.Patrols.Add(team);
            for(int j=0;j<team.Kinds.Length;j++)SpawnScout(i,j);
        }
        // Independent creatures use the same ten rigs, but are not team members.
        foreach(int den in new[]{0,13,21,23})if(w.Beasts.Count<limit)SpawnBeast(den);
    }
    // Cache the route with mature woodland so a cut or a reload cannot change a patrol's territory.
    [JsonIgnore] short[]? patrolEdges;
    bool PatrolEdge(Region m,int from,int side){
        patrolEdges??=new short[m.Cells.Length];
        int mask=patrolEdges[from];
        if(mask==0){
            mask=256;
            var start=m.Point(from);
            for(int k=0;k<8;k++){
                int c=m.Step(from,k);
                if(!m.Land(c)||!AwayFromBossCourts(m,c))continue;
                var dest=m.Point(c);
                if(NaturalHit(m,Trees(GreatWildMap),start.X,start.Y,dest.X,dest.Y,4,ignoreFelling:true).Cell<0)mask|=1<<k;
            }
            patrolEdges[from]=(short)mask;
        }
        return (mask&(1<<side))!=0;
    }
    int[] PatrolArea(WildPatrol team){
        if(team.Area!=null)return team.Area;
        var m=Maps[GreatWildMap];
        var area=new List<int>{team.Home};
        var seen=new HashSet<int>{team.Home};
        for(int i=0;i<area.Count;i++)for(int side=0;side<8;side++){
            if(!PatrolEdge(m,area[i],side))continue;
            int cell=m.Step(area[i],side);
            if(!seen.Add(cell)||m.DistanceSquared(cell,team.Home)>team.Radius*team.Radius)continue;
            area.Add(cell);
        }
        return team.Area=area.ToArray();
    }
    bool SpawnScout(int index,int seat){
        var w=Mountains!;var s=w.Patrols[index];var m=Maps[GreatWildMap];
        int kind=s.Kinds[seat],cell=-1;
        var area=PatrolArea(s);
        // Use different sides of a walkable patch, outside the den's art.
        int start=w.Roll(Math.Min(area.Length,45));
        for(int j=0;j<area.Length;j++){
            int c=area[(start+j)%area.Length];
            if(!AwayFromBossCourts(m,c)||!MountainBeastGround(GreatWildMap,kind,w.Dens[s.Den].Depth,c)||w.Beasts.Any(b=>b.Map==GreatWildMap&&
               (b.Cell==c||b.Scout?.Team==index&&m.DistanceSquared(c,b.Cell)<4)))continue;
            if(w.Visits.Keys.Any(id=>Get(id) is {} p&&m.DistanceSquared(ActualCell(p),c)<9))continue;
            cell=c;break;
        }
        if(cell<0)return false;
        var b=new WildBeast{Id=++w.Serial,Den=s.Den,Kind=kind,Map=GreatWildMap,Cell=cell,From=cell,Size=100,
            Born=Tick,Stepped=Tick,End=Tick+Year*(24+Scouts[kind-8].Stage+ w.Roll(47)),Grade=w.Dens[s.Den].Depth,
            Dir=w.Roll(8),NextStep=Tick+2+seat*2,Title="巡山",Scout=new(){Team=index,Seat=seat,Swings=w.Roll(2)}};
        w.Beasts.Add(b);return true;
    }
    bool ReplenishPatrol(){
        var w=Mountains!;
        for(int i=0;i<w.Patrols.Count;i++){
            var team=w.Patrols[i];
            if(team.Target!=0)continue;
            for(int seat=0;seat<team.Kinds.Length;seat++)
                if(!w.Beasts.Any(b=>b.Scout is {} p&&p.Team==i&&p.Seat==seat)&&SpawnScout(i,seat))return true;
        }
        // Raising a small population limit opens new posts on the brood clock.
        int capacity=I("wildsLimit");
        if(w.Patrols.Count<Posts.Length&&w.Patrols.Count<(capacity-8)/2&&w.Beasts.Count+2<=capacity){
            int index=w.Patrols.Count;
            var slot=Posts[index];var den=w.Dens[slot.Den];
            w.Patrols.Add(new(){Den=slot.Den,Home=den.Cell,Goal=den.Cell,Watch=4+den.Depth+w.Roll(2),
                Radius=6+den.Depth+w.Roll(3),Kinds=[slot.A,slot.B]});
            if(SpawnScout(index,0)){if(SpawnScout(index,1))w.Broods++;return true;}
            w.Patrols.RemoveAt(index);
        }
        return false;
    }
    void StandDown(WildPatrol s){
        s.Goal=s.Home;s.Change=Tick+75;s.Rest=Tick+35;s.Target=0;s.Last=s.Lead=-1;
        foreach(var b in s.Crew)if(b!=null&&b.Dead<0)DropTarget(b);
    }
    void PatrolProvoked(WildBeast b,PatrolMember slot,Actor p){
        var s=Mountains!.Patrols[slot.Team];
        if(!WildExposed(p,b.Map)||Maps[b.Map].DistanceSquared(ActualCell(p),s.Home)>s.Leash*s.Leash)return;
        if(s.Target==0){s.Target=p.Id;s.Last=s.Lead=ActualCell(p);s.Observe=0;s.Seen=Tick;}
        if(b.Target==0)b.Target=s.Target;
    }
    void UpdatePatrols(WildCountry w){
        if(w.Patrols.Count==0)return;
        var m=Maps[GreatWildMap];
        foreach(var s in w.Patrols)Array.Clear(s.Crew);
        foreach(var b in w.Beasts)if(b.Dead<0&&b.Scout is {Team:>=0} member)w.Patrols[member.Team].Crew[member.Seat]=b;
        foreach(var s in w.Patrols){
            var leader=s.Crew[0]??s.Crew[1]??s.Crew[2];
            if(leader==null){s.Target=0;continue;}
            if(s.Target!=0){
                var target=Get(s.Target);
                int mark=target!=null&&WildExposed(target,GreatWildMap)?ActualCell(target):-1;
                if(!m.Land(mark)||m.DistanceSquared(mark,s.Home)>s.Leash*s.Leash||!AwayFromBossCourts(m,mark)){
                    StandDown(s);continue;
                }
                if(Tick%4==0){
                    foreach(var ally in s.Crew)if(ally!=null&&WildLine(ally,target!)){s.Seen=Tick;break;}
                    if(Tick-s.Seen>38){StandDown(s);continue;}
                }
                if(mark!=s.Last){
                    int lead=mark+(mark-s.Last);
                    s.Lead=m.DistanceSquared(mark,s.Last)<=2&&m.Land(lead)&&m.ClearPatch(mark,lead)&&
                        m.DistanceSquared(lead,s.Home)<=s.Leash*s.Leash&&AwayFromBossCourts(m,lead)?lead:mark;
                    s.Last=mark;s.Signal=Tick;
                }else if(Tick-s.Signal>=4)s.Lead=mark;
                foreach(var b in s.Crew)if(b!=null&&b.Target==0)b.Target=s.Target;
                continue;
            }
            if(Tick<s.Observe)continue;
            s.Observe=Tick+3;
            if(Tick>=s.Rest){
                int near=s.Watch*s.Watch+1;
                foreach(int id in w.Visits.Keys){
                    if(Get(id) is not {} p||!WildExposed(p,GreatWildMap))continue;
                    int mark=ActualCell(p);
                    if(!m.Land(mark)||m.DistanceSquared(mark,s.Home)>s.Leash*s.Leash||!AwayFromBossCourts(m,mark))continue;
                    foreach(var b in s.Crew){
                        if(b==null)continue;
                        int d=m.DistanceSquared(mark,b.Cell);
                        if(d>=near||!WildLine(b,p))continue;
                        near=d;s.Target=id;s.Last=s.Lead=mark;s.Seen=Tick;
                    }
                }
                if(s.Target!=0){
                    foreach(var b in s.Crew)if(b!=null)b.Target=s.Target;
                    var target=Get(s.Target)!;
                    if(w.Visits.TryGetValue(s.Target,out var visit)&&!visit.MetPatrol){
                        visit.MetPatrol=true;
                        FactOf(target,Deed.Expedition,"惊动了"+leader.Name+"所在的巡山小队",personal:true);
                        Think(target,"巡山的妖兽已循踪而来，眼下得先找退路。");
                    }
                    continue;
                }
            }
            if(Tick<s.Change&&m.DistanceSquared(s.Goal,leader.Cell)>4)continue;
            if(s.Rest>Tick)continue;
            var area=PatrolArea(s);
            int score=int.MinValue;
            int x=leader.Cell%m.Width,y=leader.Cell/m.Width;
            int dx=x-leader.From%m.Width,dy=y-leader.From/m.Width;
            for(int j=0;j<12;j++){
                int goal=area[w.Roll(area.Length)];
                int d=m.DistanceSquared(leader.Cell,goal);
                int ahead=dx*(goal%m.Width-x)+dy*(goal/m.Width-y);
                int value=Math.Min(d,64)+3*ahead+w.Roll(8);
                if(value<=score)continue;
                s.Goal=goal;score=value;
            }
            s.Change=Tick+105+w.Roll(40);
        }
    }

    // Forward ground distance per Travel cycle, in the same units as the rig metadata.
    public static double TravelCycle(int kind)=>kind switch{
        8=>1.04*11,9=>.72*12,10=>.86*11,11=>.66*11,12=>.84*10,
        13=>1.08*11,14=>.84*12,15=>1.04*11,_=>0
    };
    static double StepCycles(WildBeast b,Region map,int from,int to)=>
        Math.Sqrt(map.DistanceSquared(from,to))*WildTileSpan/(TravelCycle(b.Kind)*b.Size/100);
    public static double TravelPhase(WildBeast b,Region map,double time)=>
        b.GaitPhase-(1-WalkProgress(b,time))*StepCycles(b,map,b.From,b.Cell);
    static int PatrolStride(WildBeast b,Region map,int to,int fallback){
        if(TravelCycle(b.Kind)>0){
            double cyclesPerSecond=b.Kind switch{13=>1.06,15=>1.16,_=>2.25};
            return Math.Clamp((int)Math.Round(StepCycles(b,map,b.Cell,to)*TickRate/cyclesPerSecond),8,52);
        }
        return map.DistanceSquared(b.Cell,to)==2?(int)Math.Round(fallback*Math.Sqrt(2)):fallback;
    }
    void CommitWildStride(WildBeast b){
        b.Stride=(int)Math.Clamp(b.NextStep-Tick,1,80);
        b.GroundWalk=b.Stride>=8&&b.Target==0&&b.Scout!=null&&TravelCycle(b.Kind)>0;
        if(!b.GroundWalk)return;
        double end=b.GaitPhase+StepCycles(b,Maps[b.Map],b.From,b.Cell);
        b.GaitPhase=end-Math.Floor(end);
    }
    void PatrolTurn(WildBeast b,PatrolMember member){
        var w=Mountains!;var s=w.Patrols[member.Team];var m=Maps[b.Map];var a=Scouts[b.Kind-8];
        bool hunting=s.Target!=0;
        int goal=s.Goal;
        int pace=hunting?a.Pace:7+member.Seat;
        b.NextStep=Tick+pace+MarshDelay(b);
        if(hunting&&Get(s.Target) is {} p&&WildExposed(p,b.Map)){
            int mark=ActualCell(p);
            if(!m.Land(mark))return;
            b.Target=s.Target;
            int d=m.DistanceSquared(mark,b.Cell);
            bool special=member.Swings%2==1;
            double reach=special?a.Reach:a.Close;
            if(d<=reach*reach&&m.ClearPatch(b.Cell,mark)&&WildLine(b,p)){
                b.NextStep=Tick+2;
                if(Tick>=b.NextAttack){
                    member.Heavy=special;member.Swings++;
                    int wind=special?WildKinds[b.Kind].Windup:Math.Max(4,(int)Math.Ceiling(a.Tap/2.4));
                    b.Charge=Tick;b.Strike=Tick+Math.Max(4,wind*I("wildsWarning")/100);
                    b.Aim=special&&m.DistanceSquared(b.Cell,s.Lead)<=reach*reach&&m.ClearPatch(b.Cell,s.Lead)?s.Lead:mark;
                    b.Dir=BeastDirection(m,b.Cell,b.Aim);
                }
                return;
            }
            goal=d>5?s.Lead:mark;
            if(member.Seat>0&&d>8){
                int dx=goal%m.Width-b.Cell%m.Width,dy=goal/m.Width-b.Cell/m.Width;
                int side=member.Seat==1?1:-1,flank=goal+side*(Math.Sign(dx)*m.Width-Math.Sign(dy));
                if(m.Land(flank)&&m.ClearPatch(flank,goal)&&AwayFromBossCourts(m,flank))goal=flank;
            }
        }else{
            if(b.Target!=0)DropTarget(b);
            b.Hp=Math.Min(1,b.Hp+.012);
            var lead=s.Crew[0]??s.Crew[1]??s.Crew[2];
            if(lead!=null&&lead!=b){
                int d=m.DistanceSquared(lead.Cell,b.Cell);
                if(d>20)goal=lead.Cell;
                else{
                    int offset=member.Seat==1?2:-2*m.Width;
                    if(m.Land(goal+offset)&&m.ClearPatch(goal,goal+offset))goal+=offset;
                }
            }
            if(m.DistanceSquared(b.Cell,goal)<=1&&m.DistanceSquared(b.Cell,s.Home)<=s.Radius*s.Radius){
                if(lead==b)s.Change=Tick;
                b.NextStep=Tick+2;return;
            }
        }
        int limit=hunting?s.Leash:s.Radius;
        if(!hunting&&m.DistanceSquared(b.Cell,s.Home)>limit*limit){limit=s.Leash;goal=s.Home;}
        int move=PatrolPath(b,s,m,goal,limit,hunting);
        if(move<0){
            if(!hunting&&s.Crew.FirstOrDefault(q=>q!=null)==b)s.Change=Tick;
            b.NextStep=Tick+2;return;
        }
        if(!hunting)
            b.NextStep=Tick+PatrolStride(b,m,move,pace)+b.BogDelay;
        b.Dir=BeastDirection(m,b.Cell,move);b.From=b.Cell;b.Cell=move;b.Stepped=Tick;
        if(hunting&&b.BogDelay==0&&Tick>=member.Ready&&m.DistanceSquared(b.From,s.Last)>=9){
            // A short rush takes one straight, checked second step. It never crosses a wall,
            // cuts a corner or applies a second hit. Both landings precede the next attack.
            int next=move+move-b.From;
            int side=0;
            while(side<8&&m.Step(b.From,side)!=move)side++;
            if(side<8&&PatrolEdge(m,move,side)&&m.Step(move,side)==next&&
               m.DistanceSquared(next,s.Home)<=limit*limit&&AwayFromBossCourts(m,next)&&MountainBeastGround(b,next)&&
               m.DistanceSquared(next,s.Last)<m.DistanceSquared(move,s.Last)&&next!=s.Last&&
               !ReservedStep(b,next)){
                b.Cell=next;b.NextStep=Tick+3;member.Dash=Tick;member.Ready=Tick+a.Delay;
            }
        }
    }
    bool ReservedStep(WildBeast b,int cell){
        if(!BeastWolfLane(b,cell))return true;
        foreach(var other in BeastRoster(b)!){
            if(other==b||other.Dead>=0||other.Map!=b.Map)continue;
            if(other.Cell==cell||other.Stepped+StrideTicks(other)>Tick&&other.From==cell)return true;
            if(other.Scout is {} mate&&mate.Dash+3>Tick&&(other.From+other.Cell)/2==cell)return true;
        }
        return false;
    }
    int PatrolPath(WildBeast b,WildPatrol s,Region m,int goal,int limit,bool hunting){
        if(b.Cell==goal)return -1;
        Span<int> queue=stackalloc int[128],heads=stackalloc int[128];
        int size=1,best=m.DistanceSquared(b.Cell,goal)*4,chosen=-1;
        queue[0]=b.Cell;
        for(int j=0;j<size&&size<128&&best>0;j++){
            int from=queue[j];
            for(int k=0;k<8&&size<128;k++){
                int side=(k+b.Id)%8;
                if(!PatrolEdge(m,from,side))continue;
                int c=m.Step(from,side);
                if(queue[..size].Contains(c)||m.DistanceSquared(c,s.Home)>limit*limit||!MountainBeastGround(b,c))continue;
                if(j==0&&(ReservedStep(b,c)||hunting&&c==s.Last))continue;
                if(!hunting&&j==0){
                    bool close=false;
                    foreach(var friend in s.Crew)if(friend!=null&&friend!=b&&m.DistanceSquared(c,friend.Cell)<3){close=true;break;}
                    if(close)continue;
                }
                heads[size]=j==0?c:heads[j];queue[size++]=c;
                int score=m.DistanceSquared(c,goal)*4;
                if(j==0&&!hunting&&b.From!=b.Cell){
                    if(c==b.From)score+=10;
                    else if(c-b.Cell==b.Cell-b.From)score-=3;
                }
                if(score>=best)continue;
                best=score;chosen=heads[size-1];
            }
            if(chosen>=0)break;
        }
        return chosen;
    }
    bool PatrolIdentity(WildBeast b){
        var w=Mountains!;
        if(b.Boss)return b.Scout==null&&b.Kind==w.Dens[b.Den].Kind;
        if(b.Kind is <8 or >17||b.Scout is not {} i)return false;
        if(i.Team==-1)return b.Kind==w.Dens[b.Den].Kind&&i.Seat==0&&i.Swings>=0&&i.Impact<=Tick&&
            (i.Focus==-1||Maps[b.Map].Land(i.Focus));
        if((uint)i.Team>=w.Patrols.Count||b.Map!=GreatWildMap)return false;
        var s=w.Patrols[i.Team];
        return (uint)i.Seat<s.Kinds.Length&&s.Kinds[i.Seat]==b.Kind&&b.Den==s.Den&&i.Swings>=0&&
            i.Dash<=Tick&&i.Ready>=0&&i.Impact<=Tick&&(i.Focus==-1||Maps[b.Map].Land(i.Focus))&&
            Maps[b.Map].DistanceSquared(b.Cell,s.Home)<=s.Leash*s.Leash&&AwayFromBossCourts(Maps[b.Map],b.Cell);
    }
    void CheckPatrols(WildCountry w,Region m){
        if(w.Patrols==null||w.Patrols.Count>Posts.Length)throw new InvalidDataException("巡山队数量异常");
        var seats=new HashSet<(int,int)>();
        foreach(var s in w.Patrols){
            if(s==null||(uint)s.Den>=w.Dens.Count||s.Home!=w.Dens[s.Den].Cell||LesserBoss(w.Dens[s.Den].Kind)||
                !m.Land(s.Goal)||m.DistanceSquared(s.Goal,s.Home)>s.Radius*s.Radius||!AwayFromBossCourts(m,s.Home)||s.Watch is <4 or >8||s.Radius is <6 or >11||
                s.Kinds is not {Length:2 or 3}||s.Kinds.Any(k=>k is <8 or >17)||
                s.Target!=0&&(Get(s.Target)==null||!m.Land(s.Last)||!m.Land(s.Lead)))
                throw new InvalidDataException("巡山队驻点、路线或警戒异常");
        }
        foreach(var beast in w.Beasts)if(beast?.Scout is {Team:>=0} p&&!seats.Add((p.Team,p.Seat)))
            throw new InvalidDataException("重复的巡山队员");
    }
}
