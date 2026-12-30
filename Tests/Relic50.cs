using System.Text;
using System.Text.Json.Serialization;
using static WenXian.Sim.Design;
namespace WenXian.Sim;

public sealed partial class World {
    [JsonIgnore] Action<Actor,double,double,string>? sampleHit;

    // Fifty distinct protagonists. Each has one free fight, plus independent
    // checkpoints from the same pre-combat save for fixed-condition checks.
    public static void SampleRelics(Rules rules,string output){
        StreamWriter Open(string file,string title){
            var writer=new StreamWriter(Path.Combine(output,file+".csv"),false,new UTF8Encoding(true)){AutoFlush=true};
            writer.WriteLine(title);return writer;
        }
        using var rows=Open("50人","样本,种子,姓名,境界,路线,法器,测试条件,对手,制作,佩戴,起手次数,实耗次数,命中或挡击,实际受击,充能前,充能后,读档检查点,效果校验,结论");
        using var log=Open("明细","样本,刻,事件,对象,来势,防具后剩余,储灵,冷却至,备注");
        using var risks=Open("冲突复核","样本,场景,分支,防具或武器,主器或起始储灵,备用或最终储灵,实际抵挡或损血,说明");
        using var ringTest=Open("鼓阵对照","样本,姓名,路线,首刻圈内人数,首招,发动,生效击数");
        using var drumLog=Open("鼓阵实伤","样本,姓名,场景,起手,放出,命中,扣血人次,释放刻,目标ID,距离,实际损血占比,防御");
        using var windows=Open("有利开局","样本,姓名,法器,初始间距,对手,起手,发动,生效,首招,末态");
        using var checks=Open("验算","样本,项目,实测,期望,通过");
        int faults=0,used=0,hits=0,restores=0;
        for(int id=1;id<=50;id++){
            int seed=53000+id*97;
            int variant=(id-1)%4;
            var kind=id switch{49=>WindNail,50=>StarVeil,_=>WindNail+(id-1)/4};
            var law=PatternOf(kind);
            var info=Formula.All[(int)kind];
            var way=variant switch{0=>Discipline.Body,1=>Discipline.Spirit,2=>Discipline.Spell,
                _=>(id/4%3) switch{0=>Discipline.Body,1=>Discipline.Spirit,_=>Discipline.Spell}};
            bool defense=info.Slot==GearSlot.Defense;
            int enemies=variant switch{1=>2,2=>7,3=>7,_=>1};
            string condition=id==49?"空器有灵石":id==50?"无灵无石和备用器":variant switch{
                0=>"满血单挑",1=>"满血双敌",2=>"满血七敌",_=>"受压七敌"};
            int startFaults=faults,attempts=0,spent=0,contacts=0,received=0,reads=0,initial=0;
            string name="";Gear? artifact=null;
            void Verify(bool ok,string label,string actual="",string expected=""){
                checks.WriteLine($"{id},{label},{actual},{expected},{ok}");
                if(!ok){faults++;Console.WriteLine($"FAIL {id} {info.Name} {label} {actual} expected {expected}");}
            }
            void Near(double value,double target,string label)=>Verify(double.IsFinite(value)&&Math.Abs(value-target)<=1e-8*Math.Max(1,Math.Abs(target)),
                label,value.ToString("G12"),target.ToString("G12"));
            void DrumProof(string mode,List<DuelRound> rounds,List<Actor> rivals,int started,int paid,int hits){
                if(kind!=TideDrum)return;
                var moves=rounds.Where(r=>r.Attack.Move=="惊潮鼓").ToArray();
                int wounded=moves.Count(r=>r.Attack.Loss>0);
                string summary=$"{id},{name},{mode},{started},{paid},{hits},{wounded}";
                if(moves.Length==0)drumLog.WriteLine(summary+",,,,,");
                foreach(var r in moves){
                    int target=r.Target==0?rivals.Single().Id:r.Target;
                    double dist=LengthOf(r.TargetX-r.AimX,r.TargetY-r.AimY);
                    drumLog.WriteLine($"{summary},{r.Launched},{target},{dist:F3},{r.Attack.Loss:G12},{r.Attack.Guard}");
                    Verify(r.Miss?r.Attack.Loss==0:dist<=38+1e-8&&rivals.Any(e=>e.Id==target),"惊潮鼓敌我与边界");
                    if(r.Target!=0)Verify(r.TargetLoss>=r.Attack.Loss&&r.TargetLoss<=1,"惊潮鼓实际损血入账");
                }
                Verify(moves.Select(r=>r.Launched).Distinct().Count()==paid&&moves.Count(r=>!r.Miss)==hits&&
                    moves.GroupBy(r=>r.Launched).All(g=>g.Count()<=4&&g.Select(x=>x.Target).Distinct().Count()==g.Count()),"惊潮鼓逐击账实一致");
                if(mode=="七人环阵"||mode=="有利开局")Verify(started>0&&paid>0&&wounded>0,"围攻时自主放鼓并造成实伤");
            }
            Actor Add(World w,int x,int y,Discipline path){
                var p=w.SpawnAt(0,32*64+32);w.PlaceAt(p,w.Locate(0,32*64+32));w.Set(p,Work.Rest,Year,"整备");
                var center=w.Maps[0].Point(32*64+32);
                p.X=p.FromX=p.ToX=center.X+x;p.Y=p.FromY=p.ToY=center.Y+y;
                w.PlanPath(p,path);for(int j=0;j<law.Rank;j++)w.Promote(p,true);
                p.Bag.Papers.Clear();
                if(path!=Discipline.Spell)w.AcquireWear(p,Armory.Weapon(1,path==Discipline.Body?0:Armory.Staff),true);
                w.RefreshOffers(p);return p;
            }
            try{
                var map=Region.Generate(seed,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray());
                var w=new World(seed,0,rules,new(rules.Default){["craftBase"]=100,["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0},[map]);
                w.Advance(Month);
                var a=Add(w,0,0,way);name=a.Name;
                w.SetVocation(a,Vocation.Forge);a.Shop.Forge.Skill=100;a.Stones=2000;a.Shop.Next=Year;
                a.Bag.Sheets=a.Bag.Ink=1;
                var events=new List<string>();
                w.ForgeEvent=(p,d,s)=>{if(p==a&&d==kind)events.Add(s);};
                // Grant the insight, not a finished item or a manual. No commission.
                w.ForgeBooks[kind]=new(){Insight=w.Tick,Author=a.Id};
                w.WorkAtBench(a);
                Verify(a.Shop.Knows(kind)&&a.Bag.Drawings[(int)kind]==1&&a.Bag.Sheets==0&&a.Bag.Ink==0,"著书");
                a.Bag.Ore=law.Ore;a.Bag.Hide=law.Hide;
                foreach(var herb in ForgeLaw.Herbs)if(law.Need(herb)>0)w.MakeDrug(a,herb,0,0,law.Need(herb));
                for(int j=0;j<w.BatchTurns(kind);j++){w.Advance(Month);if(a.Shop.LastWork!=w.Tick)w.WorkAtBench(a);}
                w.PlaceAt(a,w.Locate(0,32*64+32));w.Set(a,Work.Rest,Year,"整备");
                var g=artifact=a.Bag.Gear.Single(x=>x.Kind==kind);
                Verify(events.SequenceEqual(new[]{"著书","备料","开炉","炼成"}),"工序",string.Join("·",events));
                Verify(g.Maker==a.Id&&g.Equipped&&g.Tier==law.Rank&&g.Charge==g.Capacity,"出炉即戴");
                Verify(a.Stones==2000-law.Fee&&a.Bag.Ore==0&&a.Bag.Hide==0&&ForgeLaw.Herbs.All(k=>a.Bag.Doses(k)==0),"炉费与材料");
                w.RefreshOffers(a);
                var ready=Storage.Encode(w);
                var basis=w.stageStats[law.Rank,w.Stage(a)-1];
                w.ForgeEvent=null;
                var origin=w.Maps[0].Point(32*64+32);
                a.X=a.FromX=a.ToX=origin.X;a.Y=a.FromY=a.ToY=origin.Y;
                int gap=defense?21:kind==TideDrum?18:law.Targets>1?85:kind==SunPin?147:123;
                var foes=Enumerable.Range(0,enemies).Select(j=>Add(w,gap+j%2*4,j/2*3,Discipline.Body)).ToList();
                // For the pressure group create actual vulnerable starting positions,
                // but no combat orders or forced choice once the encounter starts.
                if(id==49){g.Charge=0;a.Stones=12;}
                if(id==50){w.PutGear(a,(TwinFish,1,1),1,true);g.Charge=0;a.Stones=0;}
                if(enemies==1)w.Challenge(a,foes[0],DuelMotive.Wealth);
                else{
                    a.Bag.Pills=2;
                    w.BeginRaid(foes,a,new(a.Id,RaidAsset.Pills,0,RaidPills(1),Stock:2));
                    if(variant==3){
                        void Injure(Actor victim,Actor source,double loss){
                            var u=victim.Encounter!.Unit!;
                            u.PriorLoss=u.Loss=loss;u.PriorHit=u.LastHit=source.Id;
                        }
                        if(kind==Cicada)Injure(a,foes[0],.86);
                        if(kind==TwinFish)Injure(a,foes[0],.5);
                        if(kind==VerdictBrush)foreach(var enemy in foes)Injure(enemy,a,.67);
                    }
                }
                var body=OwnBody(a)!;
                if(id==50){
                    var spare=a.Bag.Gear.Single(x=>x.Kind==TwinFish);
                    log.WriteLine($"{id},{w.Tick},无灵核对,{a.Name},,,{g.Charge},{g.Ready},主器可用={w.ReadyToUse(a,g)} 备用双鱼佩={spare.Charge} 已装备={spare.Equipped} 灵石={a.Available}");
                }
                Verify(body!=null&&(id==50?!g.Equipped&&a.Bag.Worn(GearSlot.Defense)?.Kind==TwinFish:g.Equipped),"进入战场");
                var combatLog=a.Encounter!.Rounds;
                int backupUses=0,backupBlocks=0;
                initial=g.Charge;
                long prior=-Month;int charge=0,priorMoney=0;bool refilled=false;
                var seen=new HashSet<(long,int)>();var starts=new HashSet<long>();
                var saves=new List<(World copy,long end)>();
                var checkpoints=new HashSet<string>();
                w.ForgeEvent=(p,k,what)=>{
                    if(id==50&&a==p&&k==TwinFish&&what=="护身")backupUses++;
                    if(a!=p||k!=kind||what is not ("出手" or "护身"))return;
                    spent++;
                    Verify(g.Ready==w.Tick+Month&&w.Tick-prior>=Month,"消耗间隔");
                    prior=w.Tick;
                    if(charge>=w.GearCost(g))Verify(g.Charge==charge-w.GearCost(g),"只扣一次储灵",$"{charge}→{g.Charge}");
                    else{
                        int refill=w.I("stoneCharge"),n=(w.GearCost(g)-charge+refill-1)/refill;
                        Verify(priorMoney-a.Stones==n&&g.Charge==Math.Min(g.Capacity,charge+n*refill)-w.GearCost(g),"付灵石精确补足",$"{priorMoney}→{a.Stones}",n.ToString());
                        refilled=true;
                    }
                    log.WriteLine($"{id},{w.Tick},{what},{p.Name},,,{g.Charge},{g.Ready},{info.Name}");
                };
                w.sampleHit=(target,raw,left,ward)=>{
                    if(target==a){
                        received++;
                        log.WriteLine($"{id},{w.Tick},受击,{a.Name},{raw:G10},{left:G10},{g.Charge},{g.Ready},{ward} 预计损血={raw*w.C("duelForce")/w.Stats(a).Health:G6}");
                        if(id==50&&ward=="双鱼佩"&&left<raw)backupBlocks++;
                        if(ward!=info.Name||!defense)return;
                        contacts++;
                        double cap=basis.Defense*(kind switch{TwinFish=>1.35,Scales=>1.75,StarVeil=>1.1,_=>0});
                        double expect=kind switch{Cicada=>0,StarVeil=>raw-Math.Min(.4*raw,cap),_=>Math.Max(0,raw-cap)};
                        Near(left,expect,"实际护身");
                        log.WriteLine($"{id},{w.Tick},护身生效,{a.Name},{raw:G10},{left:G10},{g.Charge},{g.Ready},{ward}");
                    }else if(!defense&&body!.Cast is {} s&&s.RelicId==g.Id&&s.Resolved==w.Tick&&!s.Miss){
                        var b=OwnBody(target)!;
                        double distance=LengthOf(s.FromX-b.X,s.FromY-b.Y);
                        double center=LengthOf(s.AimX-b.X,s.AimY-b.Y);
                        double lost=target.Encounter!.Unit?.Loss??(target.Encounter.First==target.Id?target.Encounter.Reply.Loss:target.Encounter.Attack.Loss);
                        bool wind=b.Cast is {Resolved:0} prep&&prep.Release>w.Tick;
                        double factor=kind switch{WindNail=>1.2,SandPouch=>.85,Gleam=>wind?1.85:1.35,TideDrum=>1.1,
                            VerdictBrush=>lost>=.65?2.15:1.5,Summit=>center<=12?1.75:1,SunPin=>distance>=110?2.3:1.65,ThunderFlags=>1.45,_=>0};
                        Near(raw,basis.Damage*factor,"命中倍率");
                        Verify(foes.Contains(target)&&seen.Add((s.Start,target.Id))&&seen.Count(v=>v.Item1==s.Start)<=law.Targets,"无误伤或重复命中");
                        if(law.Targets>1)Verify(center<=law.Radius+1e-8,"范围内");
                        contacts++;
                        log.WriteLine($"{id},{w.Tick},命中,{target.Name},{raw:G10},{left:G10},{g.Charge},{g.Ready},{factor:P0}");
                    }
                };
                for(int j=0;j<180&&(a.Encounter?.Live!=null||saves.Count>0);j++){
                    charge=g.Charge;priorMoney=a.Stones;int old=spent;
                    w.Advance(1);
                    for(int h=saves.Count-1;h>=0;h--){
                        var (copy,end)=saves[h];copy.Advance(1);
                        if(w.Tick!=end)continue;
                        Verify(Storage.Hash(w)==Storage.Hash(copy),"读回续推3刻");saves.RemoveAt(h);
                    }
                    var cast=body!.Cast;
                    if(kind==TideDrum&&j<8&&a.Encounter?.Live!=null){
                        var gaps=foes.Select(OwnBody).OfType<CombatBody>().Select(b=>FightGap(body,b)).ToList();
                        log.WriteLine($"{id},{w.Tick},鼓阵初测,{a.Name},,,{g.Charge},{g.Ready},圈内敌人数={gaps.Count(x=>x<=law.Radius)} 最近={gaps.DefaultIfEmpty(-1).Min():F2} 正在用={cast?.Blow.Move}");
                    }
                    if(cast?.RelicId==g.Id&&starts.Add(cast.Start)){
                        attempts++;
                        Verify(cast.Release-cast.Start==law.Wind&&cast.Radius==law.Radius&&cast.Reach==law.Reach,"起手时长范围与距离");
                        log.WriteLine($"{id},{w.Tick},蓄势,{a.Name},,,{g.Charge},{g.Ready},{cast.Release}刻释放");
                    }
                    string cp=j==0?"接战":spent!=old?"发动":cast?.RelicId==g.Id&&cast.Release>w.Tick?"蓄势":
                        cast?.RelicId==g.Id&&cast.Resolved==w.Tick?"结算":"";
                    if(cp==""||!checkpoints.Add(cp))continue;
                    try{
                        var copy=Storage.Decode(Storage.Encode(w),rules);
                        Verify(Storage.Hash(w)==Storage.Hash(copy),"存读"+cp);
                        saves.Add((copy,w.Tick+3));reads++;restores++;
                    }catch(Exception e){Verify(false,"读档"+cp,e.Message.Replace(',',' '));}
                }
                if(attempts>0&&spent==0||spent>0&&contacts==0)log.WriteLine($"{id},{w.Tick},未生效结局,{name},,,{g.Charge},{g.Ready},{a.Why.Replace(',','，')}");
                if(id==49)Verify(spent>0&&refilled,"储灵不足用灵石补充");
                DrumProof("原开局",combatLog,foes,attempts,spent,contacts);
                if(id==50){
                    Verify(spent==0&&g.Ready==0,"无灵无钱不透支");
                    Verify(backupBlocks==backupUses,"备用护身实际抵挡");
                    log.WriteLine($"{id},{w.Tick},双鱼佩实战,{name},,,{a.Bag.Gear.FirstOrDefault(x=>x.Kind==TwinFish)?.Charge},,发动={backupUses} 实挡={backupBlocks}");
                }
                if(spent>0)used++;
                if(contacts>0)hits++;
                string result=spent==0?(received==0&&defense?"未受击":id==50?(backupBlocks>0?"备用双鱼佩生效":"备用未触发"):"未发动"):contacts==0?"发动未命中":"生效";
                string line=$"{id},{seed},{name},{Lore.Ranks[law.Rank]},{way},{info.Name},{condition},{enemies},已炼成,{(id==50?"换戴双鱼佩":"已佩戴")},{attempts},{spent},{contacts},{received},{initial},{g.Charge},{reads}";
                // Replay the same smith with a favorable opening. No scripted
                // skill choice. Only spacing, equipment, readiness and health change.
                {
                    var sim=Storage.Decode(ready,rules);
                    sim.Config["evadeWill"]=0;
                    var user=sim.Get(a.Id)!;var item=user.Bag.Gear.Single(x=>x.Kind==kind);
                    user.X=user.FromX=user.ToX=origin.X;user.Y=user.FromY=user.ToY=origin.Y;
                    int distance=defense?23:kind==TideDrum?22:kind==SunPin?146:law.Targets>1?71:125;
                    int count=defense?3:law.Targets>1?7:2;
                    var group=Enumerable.Range(0,count).Select(j=>Add(sim,distance+j%2,2*(j/2)-2,Discipline.Body)).ToList();
                    user.Bag.Pills=2;sim.BeginRaid(group,user,new(user.Id,RaidAsset.Pills,0,RaidPills(1),Stock:2));
                    var self=OwnBody(user)!;
                    self.Ready=sim.Tick+(defense?30:1);
                    if(kind==Cicada)user.Encounter!.Unit!.Loss=.86;
                    if(kind==TwinFish)user.Encounter!.Unit!.Loss=.54;

                    foreach(var p in group){
                        OwnBody(p)!.Ready=sim.Tick+(defense||kind==TideDrum?1:20);
                        if(kind==VerdictBrush)p.Encounter!.Unit!.Loss=.70;
                    }
                    var replayLog=user.Encounter!.Rounds;
                    int activated=0,effective=0,windups=0;
                    long last=-1;string reason="";
                    sim.ForgeEvent=(p,d,s)=>{if(p==user&&d==kind&&s is "出手" or "护身")activated++;};
                    sim.sampleHit=(target,raw,left,ward)=>{
                        if(defense?target==user&&ward==info.Name:
                            target!=user&&self.Cast is {} active&&active.RelicId==item.Id&&active.Resolved==sim.Tick&&!active.Miss)effective++;
                    };
                    for(int j=0;j<90&&user.Encounter?.Live!=null;j++){
                        sim.Advance(1);
                        if(kind==TideDrum&&j<7&&user.Encounter?.Live!=null){
                            var gaps=group.Select(OwnBody).OfType<CombatBody>().Select(b=>FightGap(self,b)).ToList();
                            log.WriteLine($"{id},{sim.Tick},鼓阵复测,{user.Name},,,{item.Charge},{item.Ready},圈内敌人数={gaps.Count(x=>x<=law.Radius)} 最近={gaps.DefaultIfEmpty(-1).Min():F2} 正在用={self.Cast?.Blow.Move}");
                        }
                        if(self.Cast is {} cast&&cast.Start!=last){
                            if(cast.RelicId==item.Id)windups++;
                            if(reason=="")reason=cast.Blow.Move;
                            last=cast.Start;
                        }
                    }
                    DrumProof("有利开局",replayLog,group,windups,activated,effective);
                    windows.WriteLine($"{id},{name},{info.Name},{distance},{count},{windups},{activated},{effective},{reason},{user.Why.Replace(',','，')}");
                }
                // A compact half-line spreads out when fighters repel each other.
                // Compare it with an encirclement of the same size and radius.
                if(kind==TideDrum){
                    Near(law.Wind,2,"惊潮鼓蓄势刻数");
                    var sim=Storage.Decode(ready,rules);
                    sim.Config["evadeWill"]=0;
                    var user=sim.Get(a.Id)!;var item=user.Bag.Gear.Single(x=>x.Kind==kind);
                    user.X=user.FromX=user.ToX=origin.X;user.Y=user.FromY=user.ToY=origin.Y;
                    var group=new List<Actor>();
                    for(int j=0;j<7;j++){
                        var other=Add(sim,0,0,Discipline.Body);
                        double angle=2*Math.PI*j/7;
                        other.X=other.FromX=other.ToX=origin.X+22*Math.Cos(angle);
                        other.Y=other.FromY=other.ToY=origin.Y+22*Math.Sin(angle)*Aspect;
                        group.Add(other);
                    }
                    user.Bag.Pills=2;sim.BeginRaid(group,user,new(user.Id,RaidAsset.Pills,0,RaidPills(1),Stock:2));
                    var self=OwnBody(user)!;self.Ready=sim.Tick+1;
                    foreach(var rival in group)OwnBody(rival)!.Ready=sim.Tick+1;
                    var ringLog=user.Encounter!.Rounds;
                    var ringStarts=new HashSet<long>();
                    int paid=0,landed=0,inside=0;string first="";
                    sim.ForgeEvent=(p,k,s)=>{if(p==user&&k==kind&&s=="出手")paid++;};
                    sim.sampleHit=(p,raw,left,ward)=>{
                        if(p==user||self.Cast is not {} move||move.RelicId!=item.Id||move.Resolved!=sim.Tick||move.Miss)return;
                        Near(raw,basis.Damage*1.1,"环形包围实击倍率");landed++;
                    };
                    for(int j=0;j<90&&user.Encounter?.Live!=null;j++){
                        sim.Advance(1);
                        if(j==0)inside=group.Select(OwnBody).OfType<CombatBody>().Count(b=>FightGap(self,b)<=law.Radius);
                        if(self.Cast is {} s&&s.RelicId==item.Id)ringStarts.Add(s.Start);
                        if(first==""&&self.Cast is {} opening)first=opening.Blow.Move;
                    }
                    DrumProof("七人环阵",ringLog,group,ringStarts.Count,paid,landed);
                    ringTest.WriteLine($"{id},{name},{way},{inside},{first},{paid},{landed}");
                }
                // Same actors, reversible edge-case probes.
                if(id==50){
                    var sim=Storage.Decode(ready,rules);var user=sim.Get(a.Id)!;
                    sim.PutGear(user,(TwinFish,1,1),1,true);
                    var dome=user.Bag.Gear.Single(x=>x.Kind==StarVeil);
                    var jade=user.Bag.Gear.Single(x=>x.Kind==TwinFish);
                    user.Stones=0;dome.Charge=0;
                    var enemy=Add(sim,45,0,Discipline.Body);
                    sim.Challenge(user,enemy,DuelMotive.Wealth);
                    double incoming=sim.Stats(user).Health*.3/sim.C("duelForce");
                    var blocked=sim.KitGuard(user,incoming,true,false,out _);
                    risks.WriteLine($"{id},空华盖与有灵双鱼佩,自动选装,{user.Bag.Worn(GearSlot.Defense)?.Info.Name},{dome.Charge},{jade.Charge},{incoming-blocked.Remaining:G12},锁槽={user.Shop.Pinned} 预计损血30%");
                    var retry=Storage.Decode(ready,rules);var same=retry.Get(a.Id)!;
                    retry.PutGear(same,(TwinFish,1,1),1,true);
                    var alt=same.Bag.Gear.Single(x=>x.Kind==TwinFish);
                    same.Bag.Gear.Single(x=>x.Kind==StarVeil).Charge=0;same.Stones=0;
                    retry.Wear(same,alt);retry.Challenge(same,Add(retry,45,0,Discipline.Body),DuelMotive.Wealth);
                    var other=retry.KitGuard(same,incoming,true,false,out _);
                    risks.WriteLine($"{id},空华盖与有灵双鱼佩,指定备用,{same.Bag.Worn(GearSlot.Defense)?.Info.Name},0,{alt.Charge},{incoming-other.Remaining:G12},同一来势");
                    Verify(jade.Equipped&&!dome.Equipped&&dome.Ready==0&&jade.Ready==sim.Tick+Month&&
                        jade.Charge==alt.Charge&&jade.Charge==jade.Capacity-sim.GearCost(jade)&&blocked.Remaining<incoming,"自动启用备用双鱼佩");
                    Near(blocked.Remaining,other.Remaining,"自动与指定护身效果相同");
                    foreach(string mode in new[]{"冷却中","差一灵","灵石足够","锁定华盖","恢复后再入战"}){
                        var x=Storage.Decode(ready,rules);var actor=x.Get(a.Id)!;
                        x.PutGear(actor,(TwinFish,1,1),1,true);
                        var main=actor.Bag.Gear.Single(y=>y.Kind==StarVeil);
                        int need=x.GearCost(main),stone=x.I("stoneCharge");
                        actor.Stones=mode=="灵石足够"?(need+stone-1)/stone:0;
                        main.Charge=mode switch{"差一灵"=>need-1,"冷却中"=>main.Capacity,_=>0};
                        if(mode=="冷却中")main.Ready=x.Tick+Month;
                        if(mode=="锁定华盖")x.Wear(actor,main);
                        if(mode=="恢复后再入战"){
                            x.FitForBattle(actor,false);Verify(!main.Equipped,"首次无力启用华盖");
                            main.Charge=need;
                        }
                        int balance=actor.Stones;
                        x.Challenge(actor,Add(x,45,0,Discipline.Body),DuelMotive.Wealth);
                        bool keep=mode is "灵石足够" or "锁定华盖" or "恢复后再入战";
                        Verify(actor.Bag.Worn(GearSlot.Defense)?.Kind==(keep?StarVeil:TwinFish)&&actor.Stones==balance,"选装"+mode);
                        risks.WriteLine($"{id},进战选装,{mode},{actor.Bag.Worn(GearSlot.Defense)?.Info.Name},{main.Charge},,,灵石={actor.Stones} 锁槽={actor.Shop.Pinned}");
                    }
                }
                if(id==1){
                    foreach(string trial in new[]{"静止目标存活","蓄势时目标死亡","出手后目标移走","蓄势时灵力耗尽","蓄势时换下原器"}){
                        var sim=Storage.Decode(ready,rules);var user=sim.Get(a.Id)!;
                        var nail=user.Bag.Gear.Single(x=>x.Kind==WindNail);
                        int before=nail.Charge,home=32*64+32;
                        sim.PlaceAt(user,sim.Locate(0,home));
                        user.X=user.FromX=user.ToX=origin.X;user.Y=user.FromY=user.ToY=origin.Y;
                        var life=sim.MountainLife!;
                        var monster=new WildBeast{Id=MountainIdStart+(++life.Serial),Mountain=true,Kind=17,Grade=1,
                            MountainHome=home+3,Size=100,Cell=home+3,From=home+3,Scout=new(){Team=-1},
                            Born=sim.Tick,End=sim.Tick+Year,NextStep=sim.Tick+30,Title="山野"};
                        life.Beasts.Add(monster);
                        string msg=sim.StrikeBeast(user,monster);
                        var fighter=sim.WildBody(user);
                        if(fighter.Attack is not {} cast||cast.Shot.RelicId!=nail.Id)throw new Exception("猎场未发起听风钉 "+msg);
                        int opening=nail.Charge;
                        Verify(opening==before&&nail.Ready==0&&cast.Shot.Power==0,"兽战起手不扣费");
                        if(trial=="静止目标存活"){
                            // Go through full world ticks on a second branch. Reload
                            // both before launch and while the paid missile is flying.
                            var branch=Storage.Decode(Storage.Encode(sim),rules);
                            long release=cast.Shot.Release;
                            branch.Advance(release-branch.Tick);
                            var owner=branch.Get(user.Id)!;
                            var paidItem=owner.Bag.Worn(GearSlot.Attack)!;
                            Verify(paidItem.Ready==release+Month&&paidItem.Charge==before-branch.GearCost(paidItem)&&
                                branch.WildCombat[owner.Id].Attack?.Shot.Power>0,"兽战蓄势读回后恰好一次放出");
                            var saved=Storage.Decode(Storage.Encode(branch),rules);
                            int ticks=(int)(cast.Shot.End-release+1);
                            branch.Advance(ticks);saved.Advance(ticks);
                            Verify(Storage.Hash(saved)==Storage.Hash(branch)&&paidItem.Ready==release+Month&&
                                paidItem.Charge==before-branch.GearCost(paidItem)&&branch.BeastById(monster.Id)?.Hp<1,"兽战飞行读回不重扣且命中");
                        }
                        int launches=0;
                        sim.ForgeEvent=(p,k,s)=>{if(p==user&&k==WindNail&&s=="兽战出手")launches++;};
                        bool launch=trial is "静止目标存活" or "出手后目标移走";
                        if(trial=="蓄势时目标死亡"){monster.Hp=0;monster.Dead=sim.Tick;}
                        if(trial=="蓄势时灵力耗尽"){nail.Charge=0;user.Stones=0;}
                        if(trial=="蓄势时换下原器")nail.Equipped=false;
                        int current=nail.Charge;
                        double hp=monster.Hp;
                        for(int j=0;j<20&&fighter.Attack!=null;j++){
                            sim.Tick++;sim.AdvanceHuntCast(user,fighter);
                            if(sim.Tick<cast.Shot.Release)Verify(nail.Charge==current&&nail.Ready==0,"兽战蓄势不预扣");
                            if(sim.Tick==cast.Shot.Release&&trial=="出手后目标移走")monster.Cell=monster.From=home+3+64*6;
                        }
                        risks.WriteLine($"{id},兽战听风钉,{trial},{nail.Info.Name},{current},{nail.Charge},{hp-monster.Hp:G12},起手后储灵={opening} 出手次数={launches} 冷却至={nail.Ready} 释放计划刻={cast.Shot.Release} 实际结算刻={cast.Shot.Resolved}");
                        Verify(fighter.Attack==null&&launches==(launch?1:0)&&nail.Charge==current-(launch?sim.GearCost(nail):0)&&
                            nail.Ready==(launch?cast.Shot.Release+Month:0),"兽战费用和冷却"+trial);
                        Verify(!launch?hp==monster.Hp&&cast.Shot.Resolved==0:cast.Shot.Resolved>0&&
                            (trial=="静止目标存活"?hp>monster.Hp&&!cast.Shot.Miss:hp==monster.Hp&&cast.Shot.Miss),"兽战结算"+trial);
                    }
                }
                if(id==21){
                    foreach(bool survivors in new[]{true,false}){
                        var sim=Storage.Decode(ready,rules);var user=sim.Get(a.Id)!;
                        int home=32*64+32;sim.PlaceAt(user,sim.Locate(0,home));
                        user.X=user.FromX=user.ToX=origin.X;user.Y=user.FromY=user.ToY=origin.Y;
                        var life=sim.MountainLife!;
                        var pack=new[]{2,1,-1,64,-64,-2,3}.Select(delta=>new WildBeast{
                            Id=MountainIdStart+(++life.Serial),Mountain=true,Kind=17,Grade=1,Target=user.Id,
                            MountainHome=home+delta,Size=100,Cell=home+delta,From=home+delta,Scout=new(){Team=-1},
                            Born=sim.Tick,End=sim.Tick+Year,NextStep=sim.Tick+30,Title="山野"}).ToArray();
                        life.Beasts.AddRange(pack);
                        var drum=user.Bag.Worn(GearSlot.Attack)!;
                        int full=drum.Charge;
                        string msg=sim.StrikeBeast(user,pack[0]);var fighter=sim.WildBody(user);
                        if(fighter.Attack is not {} attack||attack.Shot.RelicId!=drum.Id)throw new Exception("群兽未发起惊潮鼓 "+msg);
                        Verify(drum.Charge==full&&drum.Ready==0,"兽战惊潮鼓起手无开销");
                        foreach(var target in pack.Take(survivors?1:6)){target.Hp=0;target.Dead=sim.Tick;}
                        for(int j=0;j<10&&fighter.Attack!=null;j++){sim.Tick++;sim.AdvanceHuntCast(user,fighter);}
                        // A lethal hit has zero remaining HP. Exclude targets
                        // already dead before release, not the ones this drum kills.
                        var struck=pack.Skip(survivors?1:6).Where(v=>v.Hp<1&&v.Hit==attack.Shot.Release).ToArray();
                        int count=struck.Length;
                        Verify(struck.Select(v=>v.Id).ToHashSet().SetEquals(attack.Shot.Victims),"兽战鼓击名单与扣血目标一致");
                        Verify(count==(survivors?4:0)&&pack.Last().Hp==1&&drum.Charge==full-(survivors?sim.GearCost(drum):0)&&
                            drum.Ready==(survivors?attack.Shot.Release+Month:0),"兽战惊潮鼓原目标死亡与余敌判定");
                        risks.WriteLine($"{id},兽战惊潮鼓,{(survivors?"主目标死亡仍有五敌":"圈内敌人全部死亡")},惊潮鼓,{full},{drum.Charge},{count}只扣血,击杀={struck.Count(v=>v.Hp==0)} 冷却至={drum.Ready} 圈外余血={pack.Last().Hp}");
                    }
                }
                SampleConditions(ready,rules,a.Id,kind,variant,Verify,Near);
                rows.WriteLine(line+$",{(faults==startFaults?"通过":"异常")},{result}");
            }catch(Exception e){
                faults++;Console.WriteLine($"FAIL {id} {info.Name} {e}");
                rows.WriteLine($"{id},{seed},{name},{Lore.Ranks[law.Rank]},{way},{info.Name},{condition},{enemies},{artifact!=null},{artifact?.Equipped},{attempts},{spent},{contacts},{received},{initial},{artifact?.Charge},{reads},异常,中断");
            }
        }
        Console.WriteLine($"50 samples: used={used} effective={hits} saves={restores} faults={faults}");
        if(faults!=0)throw new Exception($"法器样本有 {faults} 个异常");
    }
    static void SampleConditions(byte[] data,Rules rules,int who,Design kind,int variant,
        Action<bool,string,string,string> verify,Action<double,double,string> near){
        var w=Storage.Decode(data,rules);
        var hero=w.Get(who)!;var gear=hero.Bag.Gear.Single(g=>g.Kind==kind);
        var law=PatternOf(kind);
        int cost=w.GearCost(gear),full=gear.Charge;
        var stats=w.stageStats[law.Rank,w.Stage(hero)-1];
        Actor Target(int x){
            var p=w.SpawnAt(0,32*64+32);w.PlaceAt(p,w.Locate(0,32*64+32));w.Set(p,Work.Rest,Year,"整备");p.X=p.FromX=p.ToX=hero.X+x;p.Y=p.FromY=p.ToY=hero.Y;
            w.PlanPath(p,Discipline.Spell);
            for(int j=0;j<law.Rank;j++)w.Promote(p,true);
            p.Spirit=0;p.Bag.Papers.Clear();w.RefreshOffers(p);
            return p;
        }
        if(gear.Info.Slot==GearSlot.Defense){
            var foe=Target(48);
            var duel=w.Challenge(hero,foe,DuelMotive.Wealth)!;
            var body=duel.Live!.A;
            double basis=stats.Defense;
            double low=.05*basis;
            if(kind!=StarVeil){
                var light=w.KitGuard(hero,low,true,false,out _);
                near(light.Remaining,low,"轻击不浪费");
                near(gear.Charge,full,"轻击储灵");
            }
            if(kind==Cicada)body.Withdrawing=true;
            double force=kind==Cicada?w.Stats(hero).Health*.42/w.C("duelForce"):basis*(variant%2==0?1.5:3.5);
            double expected=kind switch{TwinFish=>Math.Max(0,force-1.35*basis),Scales=>Math.Max(0,force-1.75*basis),
                StarVeil=>force-Math.Min(.4*force,1.1*basis),Cicada=>0,_=>double.NaN};
            var hit=w.KitGuard(hero,force,true,false,out bool fled);
            verify(hit.Used==gear.Info.Name&&fled==(kind==Cicada),"护身或脱身标志",hit.Used,gear.Info.Name);
            near(hit.Remaining,expected,"指定来势的防具后余量");
            near(gear.Charge,full-cost,"首次实耗");
            w.Tick+=19;
            near(w.KitGuard(hero,force,true,false,out _).Remaining,kind==StarVeil?expected:force,"19刻再次来袭");
            w.Tick++;
            near(w.KitGuard(hero,force,true,false,out _).Remaining,force,"20刻截止");
            near(gear.Charge,full-cost,"连击不重复扣费");
            return;
        }
        // Controlled contact oracle. Keep the original item and all combat
        // mechanics, set only the incoming formation and the cast for this pass.
        int limit=kind switch{SandPouch=>3,TideDrum=>4,Summit=>5,ThunderFlags=>6,_=>1};
        double x=kind==TideDrum?0:kind==SunPin&&variant%2==1?127:63;
        int radius=kind switch{SandPouch=>18,TideDrum=>38,Summit=>28,ThunderFlags=>30,WindNail=>8,Gleam=>10,VerdictBrush or SunPin=>9,_=>8};
        near(law.Radius,radius,"器型半径");
        int[] ring=kind==TideDrum?[0,24,36,38,38]:kind==Summit?[0,4,12,13,25,26,29]:[0,2,4,6,8,10,12,14,16,18,31];
        var party=Enumerable.Range(0,limit+2).Select(i=>Target((int)x+(i==limit+1?radius+1:ring[i]))).ToList();
        hero.Bag.Pills=2;w.BeginRaid(party,hero,new(hero.Id,RaidAsset.Pills,0,RaidPills(1),Stock:2));
        var field=w.RaidField(party[0].Id);
        var caster=field.Single(r=>r.Person==hero);
        var main=field.Single(r=>r.Person==party[0]);
        long launch=w.Tick+law.Wind;
        var shot=caster.Body.Cast=new SkillCast{Blow=new(gear.Info.Name,"",0,false),RelicId=gear.Id,Start=w.Tick,Release=launch,
            End=launch+(limit==1?3:0),FromX=hero.X,FromY=hero.Y,X=hero.X,Y=hero.Y,AimX=hero.X+x,AimY=hero.Y,Kind=limit>1?CastKind.Ground:CastKind.Bolt,AimedAt=main.Id,Radius=law.Radius,Reach=law.Reach};
        if(kind==Gleam&&variant%2==1)main.Body.Cast=new(){Release=launch+10};
        if(kind==VerdictBrush&&variant%2==1)main.State.Loss=.65;
        verify(!w.Wear(hero,gear),"战斗时禁止换装","","");
        w.Tick=launch;w.Launch(caster.View,hero,caster.Body);
        near(gear.Charge,full-cost,"放出只扣一次");
        near(gear.Ready,launch+Month,"冷却时长");
        var powers=new Dictionary<int,double>();
        w.sampleHit=(target,raw,left,ward)=>powers.Add(target.Id,raw);
        var impacts=new List<(FieldRow,FieldRow,ExchangeBlow)>();
        for(;w.Tick<=shot.End&&shot.Resolved==0;w.Tick++)w.ResolveFieldStrike(caster,field,field,impacts);
        verify(shot.Victims.SequenceEqual(party.Take(limit).Select(p=>p.Id)),"目标顺序与上限",string.Join("·",shot.Victims),string.Join("·",party.Take(limit).Select(p=>p.Id)));
        near(impacts.Count,limit,"逐敌实际结算数");
        for(int i=0;i<limit;i++){
            double factor=kind switch{WindNail=>1.2,SandPouch=>.85,Gleam=>variant%2==1?1.85:1.35,TideDrum=>1.1,
                VerdictBrush=>variant%2==1?2.15:1.5,Summit=>ring[i]<=12?1.75:1,SunPin=>x>=110?2.3:1.65,ThunderFlags=>1.45,_=>0};
            var victim=party[i];
            double expected=stats.Damage*factor;
            near(powers.GetValueOrDefault(victim.Id),expected,$"第{i+1}敌原始威力×{factor}");
            double before=kind==VerdictBrush&&variant%2==1?.65:0;
            double hp=Math.Min(1,before+expected*w.C("duelForce")/w.Stats(victim).Health);
            near(victim.Encounter!.Unit!.Loss,hp,$"第{i+1}敌最终损血");
        }
        near(party.Last().Encounter!.Unit!.Loss,0,"圈外不受伤");
        near(hero.Encounter!.Unit!.Loss,0,"自身不受伤");
        near(gear.Charge,full-cost,"群攻不逐敌扣灵");
    }
}
