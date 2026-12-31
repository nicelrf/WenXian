namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckCombatFlight(Rules rules,Action<bool,string> check){
        const int width=128,mid=64*width+20,wildStart=12*WildSide+20;
        World Map(bool hunting=false){
            Region Field(int i){
                var cells=Enumerable.Repeat((byte)1,width*width).ToArray();
                var land=Region.Generate(418,i,width,width,pixels:cells);
                for(int k=0;k<land.Cells.Length;k++)land.SuppressedTrees.Add(k);
                return land;
            }
            return new(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["shopChance"]=0,
                ["sectChance"]=0,["insight"]=0,["plunder"]=0,["artisanRate"]=0},hunting?[Field(0)]:[Field(0),Field(1)],greatWild:hunting);
        }
        Actor Add(World w,int rank=2,int stage=2,int offset=0){
            var p=w.SpawnAt(0,mid+offset,new BirthPlan{Roots=1});
            w.PlanPath(p,Discipline.Body);
            for(int i=0;i<rank;i++)w.Promote(p,true);
            p.Xp=w.Need(p)*(stage-1)/StageCount(rank);
            p.Stones=100;p.Until=Year;
            w.GiveSword(p);w.GiveBoat(p);
            if(w.Mountains is {} mountains){
                mountains.Visits.Add(p.Id,new(){Origin=p.Site,Arrived=w.Tick});
                p.Site=w.Locate(w.GreatWildMap,wildStart+offset);
            }
            (p.X,p.Y)=w.Maps[w.Area[p.Site]].Point(w.Cell(p.Site));
            p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
            return p;
        }
        World DuelAt(int rank,int stage,bool possess=true){
            var w=Map();var p=Add(w,rank,stage);var q=Add(w,offset:2);
            q.Site=p.Site;
            if(w.Challenge(p,q,DuelMotive.Wealth)==null||possess&&!w.Possess(p))throw new Exception("未进入斗法");
            return w;
        }
        void Replay(World w,int ticks,string why){
            var replay=Storage.Decode(Storage.Encode(w),rules);
            check(Storage.Hash(replay)==Storage.Hash(w),why+"存读一致");
            w.Advance(ticks);replay.Advance(ticks);
            check(Storage.Hash(replay)==Storage.Hash(w),why+"续推一致");
        }
        WildBeast Monster(World w,Actor p,int offset){
            var life=w.MountainLife!;
            var b=new WildBeast{Mountain=true,MountainHome=wildStart+offset,Cell=wildStart+offset,From=wildStart+offset,Map=w.GreatWildMap,
                Id=MountainIdStart+(++life.Serial),Target=p.Id,Kind=8,Size=100,End=Year,NextStep=30,
                Scout=new(){Team=-1,Seat=0,Focus=-1}};
            life.Beasts.Add(b);return b;
        }
        check(rules.Default["combatFlightGap"]==80&&!rules.ById["combatFlightGap"].Allows(0)&&
            !rules.ById["combatFlightGap"].Allows(1.5),"默认八十格，拒绝零或非整数");
        check(rules.Default["airChaseGap"]==80&&!rules.ById["airChaseGap"].Allows(0)&&
            !rules.ById["airChaseGap"].Allows(1.5),"空中追丢距离默认八十格，拒绝零或非整数");
        (World w,Actor runner,Actor hunter) Hunt(bool manual=false,bool reverse=false,int attackerStage=3,
            double huntRange=100,double escapeRange=100,bool slowHunter=false,bool slowRunner=false){
            var w=Map();
            var a=Add(w,stage:reverse?attackerStage:3);var b=Add(w,stage:reverse?3:attackerStage,offset:3);
            var runner=reverse?b:a;var hunter=reverse?a:b;
            w.Advance(1);b.Site=a.Site;
            if(manual)w.Possess(runner);
            hunter.EscapeSpent=w.Range(hunter)-(slowHunter?0:huntRange);
            runner.EscapeSpent=w.Range(runner)-(slowRunner?0:escapeRange);
            var blow=new ExchangeBlow("击掌","",1,false);
            var hit=new DuelRound(w.Tick,!reverse,reverse?blow:NoBlow,reverse?NoBlow:blow){Launched=w.Tick,CastAt=0};
            var chase=w.PlanPursuit(hunter,runner)!;
            w.Schedule(new Duel(w.Tick,a.Site,DuelMotive.Wealth,true,a.Id,b.Id,a.Name,b.Name,
                hit.Attack,hit.Reply,hunter.Id,0,"败退追击"){Started=0,Rounds=[hit],Chase=chase,Next=chase.End},a,b);
            if(manual){
                if(w.ToggleFlight(slowRunner?Way.Sword:Way.Escape) is {} why)throw new Exception(why);
            }else w.FlyWithdrawingFighters();
            return (w,runner,hunter);
        }
        foreach(bool reverse in new[]{false,true}){
            var (w,p,h)=Hunt(reverse:reverse);
            check(p.Encounter?.Chase?.Airborne==true&&p.Encounter==h.Encounter&&p.Pilot!=null&&h.Pilot!=null&&
                w.MotionAt(p).Airborne&&w.MotionAt(h).Airborne&&w.Chases==0,"败逃双方同为结丹后期，追杀者跟飞 "+reverse);
            double gap=w.PursuitGap(p.Encounter!);
            Replay(w,4,"空中追击");
            check(Math.Abs(gap-w.PursuitGap(p.Encounter!))<1e-6&&Math.Abs(p.Pilot!.Distance-2.4)<1e-6&&
                Math.Abs(h.Pilot!.Distance-2.4)<1e-6&&Math.Abs(w.FlightLeft(h,Way.Escape)-97.6)<1e-6,
                "等速时保持间距，各自每刻扣减实际飞行里程");
            check(w.StayDuel(p.Encounter!)!=null&&p.Encounter==null&&h.Encounter==null&&w.DuelDeaths==0,"天道止戈结束空中追杀");
            Replay(w,2,"止戈后落地");
        }
        {
            var (w,p,h)=Hunt(manual:true);
            check(p.Encounter?.Chase?.Airborne==true&&h.Pilot!=null,"附身败者主动起飞，追兵随即起飞");
            w.DirectX=-1;w.Advance(2);w.DirectX=0;
            check(p.Pilot!.Distance>1&&h.Pilot!.Distance>1,"败者可按方向键改向，追兵跟随");
            Replay(w,1,"附身追逃途中");
            w.Advance(12);
            check(w.Past[p.Id].Killer==h.Id&&w.DuelDeaths==1&&w.Chases==1&&w.Escapes==0&&
                h.Encounter==null&&w.Duels[^1].Result.Contains("空中追上"),"空中悬停被追上，击杀归属及追杀计数正确");
            Replay(w,4,"空中追杀结束");
        }
        {
            var (w,p,h)=Hunt(huntRange:1.2);
            w.Advance(2);
            check(h.Encounter==null&&p.Encounter==null&&w.FlightLeft(h,Way.Escape)==0&&w.Escapes==1&&
                w.DuelDeaths==0&&p.Pilot is {Care:>0}&&w.Duels[^1].Result.Contains("航程已尽"),"追兵航程耗尽，败者脱身，伤势未抹除");
            Replay(w,2,"追兵航程耗尽");
        }
        {
            var (w,p,h)=Hunt(escapeRange:1.2);
            w.Advance(2);
            check(p.Pilot==null&&p.Leg!=null&&p.Encounter?.Chase?.Airborne==true&&h.Pilot is {Distance:>1}&&
                w.FlightLeft(p,Way.Escape)==0,"败者先耗尽，落地奔逃，追兵仍在空中");
            Replay(w,2,"空中追地面");
            w.Advance(30);
            check(w.DuelDeaths==1&&w.Chases==1&&w.Past[p.Id].Killer==h.Id&&w.Duels[^1].Result.Contains("落地后被追上"),
                "落地后追兵继续追击，追上才击杀");
            Replay(w,1,"落地后追上");
        }
        {
            var (w,p,h)=Hunt(slowRunner:true);
            check(h.Mode==Way.Escape&&p.Mode==Way.Sword&&h.Pilot!.Speed>p.Pilot!.Speed,"各自按可用手段起飞，御剑按本人实际速度");
            w.Advance(15);
            check(w.DuelDeaths==1&&w.Past[p.Id].Killer==h.Id&&p.ToolSpent>0&&p.EscapeSpent==w.Range(p),"遁空追上御剑，只消耗各自所用航程");
        }
        {
            var (w,p,h)=Hunt(slowHunter:true);
            w.Apply(rules,new(w.Config){["airChaseGap"]=4});
            w.Advance(8);
            check(p.Encounter==null&&h.Encounter==null&&w.Escapes==1&&w.DuelDeaths==0&&
                w.Duels[^1].Result.Contains("失去踪迹")&&h.ToolSpent>0,"较慢的追兵达到追丢距离即停追");
            Replay(w,1,"跟丢后");
        }
        {
            var (w,p,h)=Hunt(attackerStage:2);
            check(p.Pilot!=null&&h.Pilot==null&&w.Escapes==1&&h.Encounter==null,"结丹中期追兵不能临阵跟飞");
        }
        {
            var (w,p,h)=Hunt();
            w.Possess(h);w.Advance(2);
            check(w.PlayerWithdraw(h)==""&&p.Encounter==null&&h.Encounter==null&&w.DuelDeaths==0,
                "附身追兵主动收手即停追");
            Replay(w,3,"追兵收手");
        }
        {
            var (w,p,h)=Hunt(manual:true);
            check(w.ToggleFlight(Way.Road)==null&&p.Pilot==null&&p.Encounter?.Chase?.Airborne==true&&h.Pilot!=null,
                "附身败者主动落地，追兵继续追击");
            Replay(w,1,"附身落地后奔逃");
            double left=w.FlightLeft(h,Way.Escape);
            check(w.ToggleFlight(Way.Boat)==null&&p.Mode==Way.Boat&&h.Pilot!=null&&w.FlightLeft(h,Way.Escape)==left,
                "落地再乘舟不重置追兵航程");
            Replay(w,1,"追击中改乘飞舟");
        }
        foreach(bool enough in new[]{false,true}){
            var (w,p,h)=Hunt(manual:true,escapeRange:enough?380:32);
            w.Bearings=[0,7];
            w.DirectX=-1;
            for(int n=0;n<50&&p.Encounter!=null;n++)w.Advance(1);
            w.DirectX=0;
            if(!enough){
                check(w.Passage(p)==null&&p.Encounter?.Chase?.Airborne==true&&h.Encounter==p.Encounter&&
                    w.Escapes==0,"余程不足时跨界失败，不能借此清除追兵");
                continue;
            }
            check(p.Encounter==null&&h.Encounter==null&&w.Passage(p)?.BorderPilot is {Care:>0}&&w.Escapes==1,
                "实际跨界后本界追兵失去踪迹，伤势带入邻界");
            Replay(w,2,"飞逃跨界途中");
            w.Advance(p.Until-w.Tick);
            check(w.OnMap(p)==1&&p.Pilot is {Care:>0}&&w.ToggleFlight(Way.Road)==null&&p.Act==Work.Heal,
                "跨界后继续飞行，着陆后按败退伤势养伤");
        }
        {
            var (w,p,h)=Hunt(huntRange:100,escapeRange:100,slowHunter:true);
            var h0=h.Pilot!;var f=p.Pilot!;
            (h0.X,h0.Y)=w.Maps[0].Point(mid+80);h0.SafeX=h0.X;h0.SafeY=h0.Y;
            (f.X,f.Y)=w.Maps[0].Point(mid);f.SafeX=f.X;f.SafeY=f.Y;
            w.Advance(1);
            check(w.Escapes==1&&w.Chases==1&&w.Duels[^1].Result.Contains("失去踪迹"),"双方实际距离正好八十格时追丢");
        }
        {
            var (w,p,h)=Hunt(huntRange:1.2,escapeRange:1.2);
            w.Advance(2);
            check(p.Encounter==null&&h.Encounter==null&&w.DuelDeaths==0&&w.Escapes==1&&p.Act==Work.Heal&&
                w.FlightLeft(p,Way.Escape)==0&&w.FlightLeft(h,Way.Escape)==0,"双方同时耗尽且仍未接触，停追并只结算一次");
            Replay(w,2,"同时耗尽航程");
        }
        {
            var w=FreeWarTests.Field(rules,1,1,force:100);
            var c=w.Campaigns.Single();w.Config["warKill"]=100;w.Config["warRetreat"]=100;
            var first=w.Get(c.SideA[0])!;var second=w.Get(c.SideB[0])!;
            foreach(var person in new[]{first,second}){
                w.Promote(person,true);person.Xp=w.Need(person)*.5;
                person.Encounter!.Live!.A.Ready=person==first?w.Tick+1:w.Tick+90;
            }
            for(int n=0;n<100&&first.Encounter?.Live!=null;n++)w.Advance(1);
            check(first.Encounter is {Chase.Airborne:true} war&&war.Winner==first.Id&&war.CampaignId==c.Id&&
                first.Pilot!=null&&second.Pilot!=null,"宗战胜者在战阵解散后追杀飞逃的败者");
            Replay(w,2,"宗战空中追击");
            w.Possess(first);
            check(w.PlayerWithdraw(first)==""&&first.Encounter==null&&second.Encounter==null&&
                w.Escapes==1&&w.Chases==1&&w.DuelDeaths==0,"宗战空中停追不产生阵亡");
            Replay(w,5,"宗战空中停追");
        }
        {
            var w=Map();var head=Add(w,stage:3);var extra=Add(w,stage:3,offset:-2);var mark=Add(w,stage:3,offset:3);
            head.Site=extra.Site=mark.Site;
            w.Config["raidKill"]=100;w.Config["concede"]=0;w.Config["evadeWill"]=0;w.Config["duelForce"]=100;
            foreach(var q in new[]{head,extra,mark})q.Bag.Papers.Clear();
            head.EscapeSpent=w.Range(head)-2;
            w.BeginRaid([head,extra],mark,new(mark.Id,RaidAsset.Pills,0,"筑基丹"));
            mark.Encounter!.Live!.A.Ready=90;
            for(int n=0;n<100&&mark.Encounter?.Live!=null;n++)w.Advance(1);
            check(mark.Encounter is {Chase.Airborne:true,RaidRun:not null} raid&&raid.Winner==head.Id&&
                head.Pilot!=null&&mark.Pilot!=null,"合抢主犯追杀遁空逃走的宝主");
            Replay(w,1,"合抢空中追击");
            w.Advance(4);
            check(w.DuelDeaths==0&&w.Escapes==1&&w.Raids==1&&w.RaidHelpers==1&&w.Duels[^1].Property==""&&
                head.Encounter==null&&mark.Encounter==null,"追兵航程不足，宝主逃脱，合抢未分赃且只记一次");
            Replay(w,2,"合抢空中脱身");
        }
        foreach(var (rank,stage) in new[]{(0,10),(1,4),(2,1),(2,2)}){
            var w=DuelAt(rank,stage);var p=w.Get(1)!;
            string before=Storage.Hash(w);
            check(w.FlyingWays().All(mode=>w.ToggleFlight(mode)==w.CombatFlightHint)&&
                w.ControlFly(0,mid+15)==w.CombatFlightHint&&w.ControlFlight()==w.CombatFlightHint&&
                w.FlightForDistance(p,3)==Way.Road&&Storage.Hash(w)==before,w.RealmName(p)+"近敌禁飞，拒绝不改变战斗和余程");
            check(w.PlayerWithdraw(p)==""&&w.CombatFlightBlocked(p),"按撤离键仍在战中");
            for(int n=0;n<300&&p.Encounter!=null;n++)w.Advance(1);
            check(p.Encounter==null&&w.ToggleFlight(Way.Sword)==null,"地面主动撤离完成后可直接御剑");
        }
        {
            var w=DuelAt(2,2);var p=w.Get(1)!;var f=p.Encounter!.Live!;
            f.B.X=f.A.X+79.999*CellSpan;f.B.Y=f.A.Y;
            check(w.ToggleFlight(Way.Sword)==w.CombatFlightHint,"斗法相距 79.999 格，不能按显示四舍五入起飞");
            f.B.X=f.A.X+80*CellSpan;
            check(w.ToggleFlight(Way.Sword)==null&&p.Encounter==null,"斗法中按双方实时位置判断，刚满 80 格允许飞离");
        }
        foreach(var (rank,stage,mode) in new[]{(2,3,Way.Escape),(2,4,Way.Boat),(3,1,Way.Sword),(4,1,Way.Escape)}){
            var w=DuelAt(rank,stage);var p=w.Get(1)!;var at=w.MotionAt(p);
            var error=w.ToggleFlight(mode);
            check(error==null&&p.Mode==mode&&p.Pilot?.X==at.X&&p.Pilot.Y==at.Y&&w.ActiveDuels.Count==0&&
                w.People.All(q=>q.Encounter==null)&&w.Duels[^1].Result.Contains("飞离")&&!w.Duels[^1].Stayed,
                w.RealmName(p)+"主动"+WayName(mode)+"离开近身战斗 "+error);
        }
        {
            var w=DuelAt(2,3);var p=w.Get(1)!;p.EscapeSpent=w.Range(p);
            var hash=Storage.Hash(w);
            check(w.ToggleFlight(Way.Escape)!=null&&Storage.Hash(w)==hash,"遁术耗尽，不能借失败起飞脱战");
            var d=p.Encounter!;var hurt=d with{Reply=new("击掌","",.97,false)};
            w.ActiveDuels[0]=p.Encounter=w.Get(2)!.Encounter=hurt;
            check(w.ControlFly(0,mid-6)==""&&p.Pilot is {Care:>0,Severe:true}&&p.Mode==Way.Sword,"受重伤后改御剑飞往指定地点");
            int care=p.Pilot!.Care;
            Replay(w,3,"负伤在空中");
            for(int i=0;i<120&&p.Pilot!=null;i++)w.Advance(1);
            check(w.ActualCell(p)==mid-6&&p.Act==Work.Heal&&p.SevereWound&&p.Until-w.Tick==care&&p.ToolSpent>5.9,"抵达落点后保留完整伤期和实际飞行消耗");
            Replay(w,5,"落地养伤");
        }
        {
            var w=DuelAt(2,3);var p=w.Get(1)!;var d=p.Encounter!;
            w.Bearings=[0,7];
            w.ActiveDuels[0]=p.Encounter=w.Get(2)!.Encounter=d with{Reply=new("击掌","",.97,false)};
            check(w.ToggleFlight(Way.Escape)==null&&p.Pilot is {Care:>0},"负伤遁空后仍可正常飞往邻界");
            int care=p.Pilot!.Care;
            w.DirectX=-1;
            for(int n=0;n<400&&p.Pilot!=null;n++)w.Advance(1);
            w.DirectX=0;
            check(w.Passage(p)?.BorderPilot?.Care==care,"出界时不清除脱战伤期");
            Replay(w,1,"负伤跨界途中");
            var released=Storage.Decode(Storage.Encode(w),rules);
            released.ReleasePossession();released.Advance(p.Until-w.Tick);
            check(released.Get(1) is {Act:Work.Heal,SevereWound:true} landed&&landed.Until-released.Tick==care,
                "跨界途中解除附身，自动落地仍完整养伤");
            w.Advance(p.Until-w.Tick);
            check(w.OnMap(p)==1&&p.Pilot?.Care==care&&w.ToggleFlight(Way.Road)==null&&p.Act==Work.Heal&&p.Until-w.Tick==care,
                "附身跨界续飞后落地，伤期结算一次");
        }
        foreach(int stage in new[]{2,3}){
            var w=DuelAt(2,stage);var p=w.Get(1)!;var hunter=w.Get(2)!;var d=p.Encounter!;
            w.ActiveDuels.Clear();w.Release(p,hunter);
            var chase=w.PlanPursuit(hunter,p)!;
            w.Schedule(d with{Live=null,Winner=hunter.Id,Reply=new("击掌","",1,false),Next=chase.End,Chase=chase},p,hunter);
            var err=w.ToggleFlight(Way.Escape);
            if(stage==2){
                check(err==w.CombatFlightHint&&p.Encounter?.Chase!=null,"结丹中期被追杀时仍属交战");
                continue;
            }
            check(err==null&&p.Pilot is {Care:>0,Severe:true}&&hunter.Encounter==null&&
                w.Chases==1&&w.Escapes==1&&w.DuelDeaths==0,"结丹后期被追杀时可遁空脱身，保留败退伤势 "+err);
            Replay(w,3,"追击脱身");
            check(w.ToggleFlight(Way.Escape)==null&&p.Act==Work.Heal&&p.SevereWound,"遁空脱身后落地养伤");
        }
        {
            var w=Map(hunting:true);var p=Add(w);w.Possess(p);
            int dest=w.Locate(0,mid);
            var b=Monster(w,p,79);
            check(!w.CanFly(p,dest)&&w.ToggleFlight(Way.Escape)==w.CombatFlightHint,"猎妖相距 79 格，遁空跨界和自由飞行均受限");
            b.From=b.Cell=wildStart+80;
            check(w.CanFly(p,dest)&&!w.CombatFlightBlocked(p),"最近敌人恰在 80 格，允许跨界");
            var other=Monster(w,p,1);
            check(w.CombatFlightBlocked(p),"远敌在八十格外，另有近敌时仍不能飞");
            other.Target=0;
            w.Apply(rules,new(w.Config){["combatFlightGap"]=81});
            check(w.CombatFlightBlocked(p),"修改距离即时生效");
            w.Apply(rules,new(w.Config){["combatFlightGap"]=80});
            // An enemy in the mountain realm must not ground a traveler on a human map.
            var traveler=w.SpawnAt(0,mid);w.GiveBoat(traveler);
            var remote=Monster(w,traveler,2);
            check(!w.CombatFlightBlocked(traveler),"人界修士不受界外妖兽锁定");
            remote.Target=0;
            check(w.ToggleFlight(Way.Boat)==null,"正好八十格可乘舟，不计旁观妖兽与异界目标");
            Replay(w,2,"八十格起飞");
        }
        {
            var w=Map(hunting:true);var p=Add(w);w.Possess(p);var b=Monster(w,p,2);
            b.Target=0;
            check(w.StrikeBeast(p,b)==""&&w.CombatFlightBlocked(p),"主动攻击未回击的妖兽时也不能飞");
            b.Dead=w.Tick;b.Hp=0;
            check(w.ToggleFlight(Way.Sword)==null,"最后一只妖兽死亡，残留出招记录不锁飞行");
        }
        foreach(int stage in new[]{2,3}){
            var w=Map(hunting:true);var p=Add(w,stage:stage);var b=Monster(w,p,2);
            var f=w.WildBody(p);f.Loss=.4;
            check(w.MountainWithdraw(p,b,f)&&p.Moving&&(p.AirStep>=0)==(stage==3),w.RealmName(p)+"自主避妖选择"+(stage==3?"飞行":"地面撤离"));
            Replay(w,3,"猎妖撤离");
            var duel=DuelAt(2,stage,false);var runner=duel.Get(1)!;
            runner.Encounter!.Live!.A.Withdrawing=true;
            duel.Advance(1);
            check(stage==2?runner.Encounter!=null&&runner.Pilot==null:runner.Encounter==null&&runner.Pilot is {Destination:true},
                duel.RealmName(runner)+"斗法自主撤离方式");
            Replay(duel,30,"自主撤离");
        }
        {
            var w=Map();var head=Add(w);var extra=Add(w,stage:3,offset:-2);var mark=Add(w,offset:2);
            head.Site=extra.Site=mark.Site;
            w.BeginRaid([head,extra],mark,new(mark.Id,RaidAsset.Pills,0,"筑基丹"));
            w.Possess(extra);
            check(w.ToggleFlight(Way.Escape)==null&&extra.Encounter==null&&w.ActiveDuels.Count==2&&
                head.Encounter!.Second==mark.Id&&mark.Encounter!.Second==head.Id,"合抢同伙飞离，余下双方继续交手");
            Replay(w,15,"合抢转火");
        }
        foreach(bool owner in new[]{false,true}){
            var w=Map();var head=Add(w,stage:3);var extra=Add(w,offset:-2);var mark=Add(w,stage:3,offset:2);
            head.Site=extra.Site=mark.Site;
            w.BeginRaid([head,extra],mark,new(mark.Id,RaidAsset.Pills,0,"筑基丹"));
            var p=owner?mark:head;w.Possess(p);
            check(w.ToggleFlight(Way.Sword)==null&&w.ActiveDuels.Count==0&&w.People.All(q=>q.Encounter==null)&&
                w.Duels[^1].Property==""&&!w.Duels[^1].Stayed&&w.Duels[^1].Result.Contains("飞离"),
                (owner?"被围者":"领头人")+"御剑离开，未分赃且不记为天道止戈");
            Replay(w,5,"合抢结束");
        }
        {
            var w=FreeWarTests.Field(rules,2,2);var c=w.Campaigns.Single();var p=w.Get(c.SideA[0])!;
            w.GiveBoat(p);w.Possess(p);
            var d=p.Encounter!;var focus=w.Get(d.Second)!.Encounter!.Live!.A;
            double x=focus.X;focus.X+=CellSpan*85;
            check(w.ToggleFlight(Way.Boat)==w.CombatFlightHint,"宗战锁定远敌时，另一名近敌仍会阻止起飞");
            focus.X=x;
            d.Unit!.Loss=.6;d.Unit.LastHit=d.Second;
            w.Apply(rules,new(w.Config){["combatFlightGap"]=1});
            var result=w.ToggleFlight(Way.Boat);
            check(result==null&&w.ActiveDuels.Count==3&&w.ActiveDuels.All(t=>t.Second!=p.Id),"宗战一人飞离不终止整场战斗 "+result);
            check(p.Pilot is {Care:>0}&&p.Mind.Request==null,"宗战飞离时保留伤期，空中不求援");
            Replay(w,10,"宗战脱离");
            check(w.ToggleFlight(Way.Boat)==null&&p.Act==Work.Heal,"宗战负伤者落地开始养伤");
        }
    }
}
