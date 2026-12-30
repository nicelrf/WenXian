namespace WenXian.Sim;
public sealed partial class World {
    public static void TestPatrols(Rules rules,Action<bool,string> check){
        World Make(int seed,int limit=48)=>new(seed,0,rules,new(rules.Default){
            ["visitors"]=0,["risk"]=0,["wildsLimit"]=limit,["wildsRoam"]=0,["wildsRenew"]=1,["escape2"]=400},
            [Region.Generate(seed,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray())],greatWild:true);
        World Reload(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Continue(World w,string title){
            var r=Reload(w);
            if(Storage.Hash(w)!=Storage.Hash(r))throw new Exception("读档不同 "+title);
            w.Advance(22);r.Advance(22);
            if(Storage.Hash(w)!=Storage.Hash(r))throw new Exception("续推不同 "+title);
        }
        var tracking=Make(418);
        var groups=new (int move,int total,int waits,int scheduled,int repeated)[4];
        for(int tick=0;tick<360;tick++){
            tracking.Advance(1);
            foreach(var b in tracking.Mountains!.Beasts){
                int g=b.Kind switch{1=>0,4=>1,6=>2,_=>3};
                ref var stats=ref groups[g];
                stats.total++;
                if(b.From==b.Cell||tracking.Tick>=b.Stepped+StrideTicks(b))continue;
                stats.move++;
                if(b.Stepped==tracking.Tick){
                    stats.scheduled+=b.Stride;
                    stats.waits+=Math.Max(0,b.Stride-WildKinds[b.Kind].Pace);
                }
                if(WalkProgress(b,tracking.Tick+.5)<=WalkProgress(b,tracking.Tick))stats.repeated++;
                if(b.GroundWalk){
                    var map=tracking.Maps[b.Map];
                    double increments=TravelPhase(b,map,tracking.Tick+.5)-TravelPhase(b,map,tracking.Tick);
                    double expect=Math.Sqrt(map.DistanceSquared(b.From,b.Cell))*WildTileSpan/(TravelCycle(b.Kind)*b.Size/100)*.5/b.Stride;
                    if(Math.Abs(increments-expect)>1e-9)
                        throw new Exception("落脚循环与实际步幅不同步");
                }
                if(b.Stride<1||b.Stride!=b.NextStep-b.Stepped)throw new Exception("巡逻步时与下一次行动不符");
            }
        }
        for(int i=0;i<groups.Length;i++){
            var s=groups[i];string label=new[]{"赤鬃豕","铜脊犰","碧冠虺","十种小怪"}[i];
            check(s.repeated==0&&s.move>s.total*.42,$"{label} · 巡逻移动 {s.move}/{s.total} 刻，按旧插值会提前站定 {s.waits}/{s.scheduled} 刻，现有步内停帧 {s.repeated}");
        }
        Continue(tracking,"行走中");
        int steps=0;
        foreach(int seed in Enumerable.Range(1,24).Select(i=>i*379)){
            var w=Make(seed);var map=w.Maps[1];var land=w.Mountains!;
            var guards=land.Beasts.Where(b=>b.Scout is {Team:>=0}).ToArray();
            if(guards.Length!=36||land.Beasts.Count!=48||land.Patrols.Count!=14||
               !Enumerable.Range(8,10).All(k=>guards.Count(b=>b.Kind==k)>=2)||
               !land.Patrols.All(p=>p.Kinds.Length is 2 or 3))throw new Exception("编队错误 "+seed);
            int[] previous=guards.Select(b=>b.Cell).ToArray();
            var seen=new HashSet<int>();
            for(int j=0;j<140;j++){
                w.Advance(1);
                for(int i=0;i<guards.Length;i++){
                    var b=guards[i];var group=land.Patrols[b.Scout!.Team];
                    if(map.DistanceSquared(b.Cell,group.Home)>group.Radius*group.Radius||!w.AwayFromBossCourts(map,b.Cell))throw new Exception("巡山越界");
                    if(previous[i]==b.Cell)continue;
                    if(map.DistanceSquared(b.Cell,previous[i])>2||!map.ClearPatch(previous[i],b.Cell))throw new Exception("穿越山水");
                    var a=map.Point(previous[i]);var z=map.Point(b.Cell);
                    if(NaturalHit(map,w.Trees(1),a.X,a.Y,z.X,z.Y,4).Cell>=0)throw new Exception("穿越树干");
                    steps++;previous[i]=b.Cell;seen.Add(b.Scout.Team);
                }
            }
            if(seen.Count!=14)throw new Exception($"有整队没有巡逻 {seed} {seen.Count}");
            Continue(w,"巡视");
        }
        check(steps>2500,$"24 个种子均为 14 队 36 只，十种各至少两只，{steps} 次行走通过边界、树干和山水检查");
        var small=Make(911,8);
        small.Apply(rules,new(small.Config){["wildsLimit"]=48});small.Advance(40*Month);
        check(small.Mountains!.Patrols.Count==14&&small.Mountains.Beasts.Count==48,"上调总量以后可形成新队");
        var fresh=Make(418);var pack=fresh.Mountains!;
        var retired=pack.Beasts.First(b=>b.Scout is {Team:>=0});var old=retired.Scout!;
        retired.End=1;fresh.Advance(2*Month);
        check(pack.Beasts.Any(b=>b.Scout?.Team==old.Team&&b.Scout.Seat==old.Seat&&b.Kind==retired.Kind&&b.Id!=retired.Id)&&
            pack.Beasts.Count==48,"巡山队按原位、原种补员");
        Continue(fresh,"补员");
        int casts=0,leaps=0,cleared=0;var types=new HashSet<int>();bool stored=false;
        for(int i=0;i<14;i++){
            var w=Make(418);var land=w.Mountains!;var group=land.Patrols[i];var map=w.Maps[1];
            var p=w.SpawnAt(0,32*64+32,new BirthPlan{Name="巡山复测",Roots=1});
            if(w.EditVital(p,new(p.Name,p.Roots,2,Discipline.Spirit,0,200,100,100,false))!=""||!w.Possess(p))throw new Exception("附身");
            foreach(var b in land.Beasts)b.NextStep=2000;
            if(w.ControlMove(1,group.Home)!="")throw new Exception("入山");
            w.Advance(p.Until-w.Tick);
            var patrol=land.Beasts.Where(b=>b.Scout?.Team==i).ToArray();
            foreach(var b in patrol)b.NextStep=w.Tick+1;
            bool called=false,checkedCast=false;
            for(int tick=0;tick<105;tick++){
                w.Advance(1);
                if(patrol.All(b=>b.Target==p.Id))called=true;
                foreach(var b in patrol){
                    if(b.Strike>w.Tick&&b.Charge==w.Tick){casts++;types.Add(b.Kind);}
                    if(b.Scout!.Dash==w.Tick){
                        leaps++;
                        var m=(b.Cell+b.From)/2;
                        if(!map.ClearPatch(b.From,m)||!map.ClearPatch(m,b.Cell)||b.Scout.Ready<=w.Tick||b.Strike>0)throw new Exception("冲刺碰撞");
                        if(!stored){Continue(w,"短冲");stored=true;}
                    }
                    if(!checkedCast&&b.Strike>w.Tick){Continue(w,"合围");checkedCast=true;}
                }
            }
            if(!called)throw new Exception($"近身未联动 {i}");
            if(w.ControlWildReturn()!="")throw new Exception("归途");
            w.Advance(p.Until-w.Tick+160);
            if(group.Target==0&&patrol.All(b=>b.Target==0&&b.Strike==0&&map.DistanceSquared(b.Cell,group.Home)<=group.Radius*group.Radius))cleared++;
        }
        check(casts>50&&types.Count==10&&leaps>0&&cleared==14,$"14 队真实访客，{types.Count} 种共 {casts} 次起手，{leaps} 次短冲，{cleared} 队脱战归队，蓄势和短冲保存续推");
    }
}
