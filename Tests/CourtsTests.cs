namespace WenXian.Sim;

public sealed partial class World {
    internal static void CourtSurvey(Rules rules,Action<bool,string> check,int years,int seed,int pop,bool accelerated,bool prosperity){
        var cfg=new Dictionary<string,double>(rules.Default);
        if(accelerated){
            cfg["visitorLine"]=100;cfg["purse"]=1000;cfg["stipend"]=20;
            cfg["life0"]=70;cfg["life1"]=50;cfg["life2"]=100;
            cfg["sectChance"]=10;cfg["annual"]=250;cfg["buildMonths"]=3;
        }
        if(prosperity){
            cfg["purse"]=1000;cfg["stipend"]=50;cfg["visitorLine"]=160;
            cfg["sectChance"]=30;cfg["annual"]=350;cfg["buildMonths"]=3;
        }
        int size=prosperity?128:accelerated?64:96;
        rules.Validate(cfg);
        var w=new World(seed,pop,rules,cfg,[Region.Generate(seed,0,size,size)]);
        Console.WriteLine($"无干预推演 seed={seed} pop={pop} size={size} years={years} "+string.Join(" ",cfg.Where(k=>k.Value!=rules.Default[k.Key]).Select(k=>k.Key+"="+k.Value)));
        long paid=0;int defenses=0;
        for(int year=1;year<=years;year++){
            w.Advance(Year);
            paid+=w.Sects.Values.Sum(s=>s.Accounts.Where(e=>e.Tick>(year-1L)*Year&&e.Reason.StartsWith("岁贡予")).Sum(e=>-e.Change));
            defenses=Math.Max(defenses,w.Sects.Values.Sum(s=>s.Charter?.Defenses??0));
            if(year%10==0||year==years){
                var copy=Storage.Decode(Storage.Encode(w),rules);
                check(Storage.Hash(w)==Storage.Hash(copy),$"第{year}年 人数{w.People.Count} 宗门{w.Sects.Count} 附庸{w.Sects.Values.Count(s=>s.Charter!=null)} 累计立约{w.Annals.Count(e=>e.Category=="归附")} 独立{w.Annals.Count(e=>e.Category=="独立")} 战事{w.CampaignSeq}");
                w=copy;
            }
        }
        var lastPeace=new Dictionary<(int,int),long>();
        bool legal=true;
        foreach(var e in w.Annals.Where(x=>x.War!=null)){
            var t=e.War!;
            var opening=w.Annals.First(x=>x.Campaign==e.Campaign);
            Console.WriteLine($"战{e.Campaign}　{opening.Tick/Year+1}年 {e.Court}→{e.Peer} {t.Cause} {t.Attackers}对{t.Defenders} {t.Result}");
            foreach(int a in t.Wings.Select(f=>f.Sect).Prepend(e.Court))
                foreach(int b in t.Aid.Select(f=>f.Sect).Prepend(e.Peer)){
                    var key=(Math.Min(a,b),Math.Max(a,b));
                    if(lastPeace.GetValueOrDefault(key)>e.Tick)legal=false;
                    if(a==e.Court&&b==e.Peer&&lastPeace.GetValueOrDefault(key)>opening.Tick)legal=false;
                    lastPeace[key]=e.Tick+Year*w.I("warTruce");
                }
        }
        check(legal,"历次主战宣战及参战宗的收兵时刻均未落在上次休兵内");
        Console.WriteLine($"年末账中岁贡 {paid}；在约累计出援最高 {defenses}；协攻 {w.Annals.Count(e=>e.War?.Wings.Length>0)}；掠库 {w.Annals.Count(e=>e.War?.Result.Contains("掠库")==true)}；降约 {w.Annals.Count(e=>e.Category=="归附"&&e.Text.Contains("请降"))}");
        var again=Storage.Decode(Storage.Encode(w),rules);
        w.Advance(Year);again.Advance(Year);
        check(Storage.Hash(w)==Storage.Hash(again),"末年续推一致");
    }
    internal static void CheckCourts(Rules rules,Action<bool,string> check,string output){
        var template=LeagueTests.SetUp(rules);
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Bad(World w){try{Copy(w);return false;}catch(InvalidDataException){return true;}}
        (World,Sect,Sect,Sect,Sect,Sect) Setup(){
            var w=Copy(template);
            return (w,w.CourtById(1)!,w.CourtById(2)!,w.CourtById(3)!,w.CourtById(4)!,w.CourtById(5)!);
        }
        foreach(var f in rules.Fields.Where(f=>f.Id.StartsWith("courts"))){
            bool bad=false;
            try{rules.Validate(new(rules.Default){[f.Id]=f.Max+1});}catch(InvalidDataException){bad=true;}
            check(bad,"参数越界拒绝 "+f.Label);
        }
        {
            var (w,a,b,c,d,e)=Setup();
            check(w.SignCharter(b,a)&&w.PatronOf(b)==a&&!w.SignCharter(b,a)&&!w.SignCharter(a,b)&&
                !w.SignCharter(c,b)&&!w.SignCharter(a,c)&&w.SignCharter(d,a),"一宗一主、可护多宗，拒绝自循环、嵌套和重复归附");
            check(!w.DeclareWar(b,a)&&!w.DeclareWar(a,b)&&!w.DeclareWar(b,e)&&w.Chronicle().Count(t=>t.Category=="归附")==2,"庇护约束与编年");
            var corrupt=Copy(w);corrupt.CourtById(a.Id)!.Charter=new(){Patron=b.Id,Next=Year,Review=Year};
            check(Bad(corrupt),"拒绝循环附庸存档");
            corrupt=Copy(w);corrupt.CourtById(b.Id)!.Charter!.Next=0;
            check(Bad(corrupt),"拒绝已过账期");
            var heir=w.Get(a.Elders.First())!;
            check(w.EditOffice(a,heir,DivineOffice.Head)==""&&w.PatronOf(b)==a&&heir.History.Any(h=>h.Text.Contains("承接旧约")),"任命新宗主承接原契约");
            d.Stones=0;w.Advance(Year-1);
            long expected=w.TributeDue(b);
            check(expected>0&&b.Charter!.Total==0&&w.TributeDue(d)==0,"未到期不提前收费，保底以下免贡");
            var mirror=Copy(w);
            w.Advance(1);mirror.Advance(1);
            w.SettleCharter(b);w.SettleCharter(d);
            check(Storage.Hash(w)==Storage.Hash(mirror)&&b.Charter!.Total==expected&&d.Charter!.Total==0&&
                b.Accounts.Single(x=>x.Reason.StartsWith("岁贡予")).Change==-expected&&a.Accounts.Single(x=>x.Reason.EndsWith("岁贡")).Change==expected,"存读跨年仅扣一次，两边公库同额过账");
            check(w.FreeCourt(b)&&!w.FreeCourt(b)&&!w.DeclareWar(a,b)&&!w.SignCharter(b,a)&&!w.SignCharter(b,c),"独立后不能立即宣战或重复收附");
            foreach(int id in a.Roster.OrderBy(i=>i==a.Leader).ToArray())w.Die(w.Get(id)!,"寿元已尽");
            check(w.PatronOf(d)==null&&d.Charter==null&&Copy(w).Chronicle(court:a.Id).Any(t=>t.Category=="独立"&&t.Peer==a.Id),"庇护宗消亡，契约清结仍可追溯");
        }
        {
            var (w,a,b,c,d,e)=Setup();
            check(w.SignCharter(b,d)&&w.Pact(b,d,true)&&w.Pact(a,e,true)&&w.DeclareWar(a,b),"双重防御关系与攻方同盟");
            var war=w.WarOf(a)!;
            check(!w.SendWing(d,war)&&w.SendAid(d,war)&&!w.SendAid(d,war)&&war.Aid.Count==1&&b.Charter!.Defenses==1&&
                w.LeagueOf(b)!.Members[d.Id]==1,"护宗与盟援只征一支");
            check(w.SendWing(c,war)&&!w.SendWing(c,war)&&war.SideA.All(id=>war.HomeCourt(id)==c.Id)&&w.AtWar(c,d)&&!w.AtWar(c,a)&&
                w.EditDiplomacy(c,d,5,1,2)!=""&&!w.DeclareWar(c,e),"协攻、护宗敌我、在战拒改休兵与另开战事");
            w.Advance(10);
            check(!war.Participates(e.Id)&&war.SideA.Count==war.WingCount()+war.Limit&&war.SideB.Count==war.Limit+war.AlliedCount()&&
                war.SideA.Concat(war.SideB).Distinct().Count()==war.SideA.Count+war.SideB.Count,"兵额独立，进攻不拖盟友，名册无重号");
            var corrupt=Copy(w);corrupt.Campaigns[0].Wings[c.Id].Fighters.Add(war.SideB[0]);
            check(Bad(corrupt),"拒绝跨阵营重复名册");
            var clone=Copy(w);
            Storage.Write(Path.Combine(output,"combined.wxs"),w);
            w.Advance(Year);clone.Advance(Year);
            check(Storage.Hash(w)==Storage.Hash(clone)&&Storage.Hash(Copy(w))==Storage.Hash(w),"合兵实地行军、战后归队、跨年读回续推一致");
            var report=w.Annals.Single(x=>x.Campaign==war.Id&&x.War!=null);
            check(war.Bouts>0&&report.War!.Wings.Single().Sent==war.WingCount()&&report.War.Aid.Single().Sent==war.AlliedCount()&&
                report.ConcernsCourt(d.Id)&&report.ConcernsCourt(c.Id)&&w.Annals.Count(x=>x.Campaign==war.Id)==2,"即时交锋，协攻、援军各归其宗，一宣一结");
            check(new[]{a,c}.All(red=>new[]{b,d}.All(blue=>w.Treaty(red,blue)!.PeaceUntil>w.Tick))&&!w.DeclareWar(c,d),"全部敌对参战宗均受休战约束");
        }
        {
            var (w,a,b,c,d,e)=Setup();
            w.Pact(b,d,true);w.EditDiplomacy(c,b,0,0,12);w.EditDiplomacy(a,d,0,0,12);
            w.DeclareWar(a,b);var war=w.WarOf(a)!;
            check(!w.SendWing(c,war)&&!w.SendAid(d,war)&&!w.OrderSurrender(war),"协攻和盟援均不能绕过休兵，大殿未围不能请降");
            var actor=w.Get(a.Leader)!;
            check(w.Possess(actor)&&w.RegisterVolunteer(actor,a,war)==""&&w.RegisterVolunteer(actor,a,war)!=""&&
                war.HomeCourt(actor.Id)==a.Id&&war.SideA.Count==1,"附身参战主军只登记一次");
            w.Advance(1);check(Copy(w).Campaigns.Single().SideA.Count==war.Limit,"征召时不重复计入附身门人");
        }
        {
            var (w,a,b,c,d,e)=Setup();
            w.Config["courtsSeek"]=100;b.Stones=0;
            foreach(int id in a.Roster)w.Promote(w.Get(id)!,true);
            w.EditDiplomacy(b,a,65,0,null);w.Advance(Year);
            check(w.PatronOf(b)==a,"受控弱宗按实力、公库和宗主意见自主求庇，双方立约");
            check(w.DeclareWar(c,b),"外敌可向附庸宣战");
            w.Advance(40);
            check(w.WarOf(a)?.Aid.GetValueOrDefault(a.Id)?.Protection==true&&b.Charter!.Defenses==1,"庇护宗自行应援一次");
            w.EndWar(w.WarOf(c)!);
            w.Treaty(a,b)!.Trust=-100;b.Charter!.Failed=1;
            w.Advance(Year-40);check(b.Charter==null,"失信后触发自主独立，未到约期也可脱离");
        }
        {
            var (w,a,b,c,d,e)=Setup();
            w.Get(a.Leader)!.Type=w.Get(c.Leader)!.Type=2;
            w.EditDiplomacy(c,b,-70,5,0);w.EditDiplomacy(a,b,-70,5,0);w.EditDiplomacy(a,c,65,0,0);
            w.DeclareWar(a,b);
            w.Advance(2);
            check(w.WarOf(c)==w.WarOf(a)&&w.WarOf(a)!.Wings.ContainsKey(c.Id),"有真实宿怨且双方赞成，独立决定协攻");
        }
        {
            var (w,a,b,c,d,e)=Setup();
            w.Config["courtsWings"]=0;w.Config["warWill"]=0;
            check(w.SignCharter(b,d)&&w.DeclareWar(a,b),"手令宣战与护宗");
            var war=w.WarOf(a)!;
            check(!w.SendWing(c,war)&&w.SendAid(d,war),"协攻上限为零，护宗不受影响");
            foreach(int id in b.Roster)w.Get(id)!.DuelReady=Year;
            foreach(int id in a.Roster){
                var p=w.Get(id)!;p.Site=war.Site;(p.X,p.Y)=w.Maps[0].Point(w.Cell(war.Site));p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
            }
            w.Advance(9);
            long total=b.Stones+d.Stones;
            check(war.HallLoss>0&&w.EndWar(war)&&war.Recovery==war.HallLoss+war.StoreLoss&&
                b.Charter!.Relief==war.Recovery&&b.Stones+d.Stones==total&&b.Accounts.Count(x=>x.Reason.Contains("修缮款"))==1,
                "护宗实际出兵后按本战损失拨款，不凭空增资");
            var again=Copy(w);
            check(!w.EndWar(war)&&Storage.Hash(w)==Storage.Hash(again),"修缮援款不随重复撤军再次发放");
        }
        {
            var (w,a,b,c,d,e)=Setup();
            w.Config["warMuster"]=1;
            foreach(int id in b.Roster.Where(id=>id!=b.Leader).ToArray())w.Die(w.Get(id)!,"寿元已尽");
            check(w.DeclareWar(a,b)&&w.SendWing(c,w.WarOf(a)!),"末位守军与协攻支队");
            var war=w.WarOf(a)!;var killer=w.Get(war.Wings[c.Id].Fighters[0])!;
            var last=w.Get(b.Leader)!;last.Site=killer.Site;last.Stones=123;
            long coins=c.Stones;
            w.Die(last,"宗战中遭击杀",killer,war);
            var report=w.Annals.Single(t=>t.Campaign==war.Id&&t.War!=null).War!;
            check(c.Stones==coins+123&&report.Wings.Single().Coins==123&&w.Campaigns.Count==0&&w.CourtById(b.Id)==null&&
                w.Annals.Count(t=>t.Campaign==war.Id)==2&&Storage.Hash(w)==Storage.Hash(Copy(w)),"最后一人阵亡先入协攻宗公库，再结战报灭宗");
        }
        {
            var (w,a,b,c,d,e)=Setup();
            check(w.SignCharter(b,a),"护宗义务生效");
            var oath=b.Charter!;
            w.Config["courtsTribute"]=0;w.Config["courtsTerm"]=20;
            check(oath.Rate==8&&oath.Review==5*Year,"改规则不回改已签契约");
            w.Advance(Year-1);check(w.DeclareWar(c,b),"岁贡到期前起战");
            w.Advance(1);
            check(oath.Total==0&&oath.Next==2*Year&&oath.Account=="战时免贡","战时免贡，账期前移");
            w.EndWar(w.WarOf(c)!);w.SettleCharter(b);
            check(oath.Total==0&&Storage.Hash(Copy(w))==Storage.Hash(w),"战后不追扣免贡账期");
        }
        {
            var (w,a,b,c,d,e)=Setup();
            w.Config["courtsDamage"]=0;
            w.EditDiplomacy(a,b,50,0,null);
            foreach(int id in b.Roster)w.Get(id)!.DuelReady=Year;
            check(w.DeclareWar(a,b),"招降战起");
            var war=w.WarOf(a)!;
            w.DirectSiege(war,AssaultPlan.Submit,GuardPlan.Hold);
            foreach(int id in a.Roster){
                var p=w.Get(id)!;p.Site=war.Site;(p.X,p.Y)=w.Maps[0].Point(w.Cell(war.Site));p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
            }
            w.Advance(30);
            check(w.Campaigns.Count==0&&b.Charter is {Surrender:true,Failed:0}&&b.Stones==3000&&war.HallLoss+war.StoreLoss==0&&
                Storage.Hash(Copy(w))==Storage.Hash(w),"自主接受降约，免掠、零战损、无事后追责");
        }
        {
            var (w,a,b,c,d,e)=Setup();
            w.EditDiplomacy(a,b,-100,5,null);
            check(w.CanReopen(w.Treaty(a,b))&&w.DeclareWar(a,b,OldGrudge),"确有旧怨方可翻案");
            var war=w.Campaigns.Single();
            w.EndWar(war);w.EditDiplomacy(a,b,-100,5,0);
            var restored=Copy(w);
            check(!w.CanReopen(w.Treaty(a,b))&&!restored.CanReopen(restored.Borders.Single()),"同批旧怨休兵后不能无限翻案，读档不重置");
            w.EditDiplomacy(a,b,-100,6,0);
            check(w.CanReopen(w.Treaty(a,b)),"新争端可再议");
        }
        foreach(bool surrender in new[]{false,true}){
            var (w,a,b,c,d,e)=Setup();
            foreach(int id in b.Roster)w.Get(id)!.DuelReady=Year;
            check(w.DeclareWar(a,b),"山门战起");
            var war=w.WarOf(a)!;
            check(w.DirectSiege(war,AssaultPlan.Rush,GuardPlan.Hold),"天道调整攻守");
            foreach(int id in a.Roster){
                var p=w.Get(id)!;p.Site=war.Site;(p.X,p.Y)=w.Maps[0].Point(w.Cell(war.Site));p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
            }
            w.Advance(10);
            check(war.Hold>0&&war.HallLoss>0&&war.Breached&&b.Buildings.First(x=>x.Kind==Hall.Main).WarDamage==war.HallLoss,"大殿前实际占领造成战损");
            var mirror=Copy(w);
            var interrupted=Copy(w);var sieged=interrupted.Campaigns.Single();
            var reserve=interrupted.Get(b.Leader)!;
            reserve.DuelReady=0;reserve.Site=sieged.Site;(reserve.X,reserve.Y)=interrupted.Maps[0].Point(interrupted.Cell(sieged.Site));
            reserve.FromX=reserve.ToX=reserve.X;reserve.FromY=reserve.ToY=reserve.Y;
            interrupted.Advance(1);
            check(sieged.Hold==0&&sieged.Relieved==1&&!sieged.Breached&&!interrupted.OrderSurrender(sieged),"真援军回防打断攻占，解除请降条件");
            if(surrender){
                check(w.OrderSurrender(war)&&!w.OrderSurrender(war)&&b.Charter?.Surrender==true&&b.Stones==3000&&w.Campaigns.Count==0,"受降免掠且不能再次结算");
                var read=Copy(w);
                check(read.PatronOf(read.CourtById(2)!)?.Id==a.Id&&w.Annals.Count(t=>t.Campaign==war.Id)==2,"受降契约与战报可读回");
            }else{
                long cash=a.Stones+b.Stones;
                w.Advance(20);mirror.Advance(20);
                check(w.Campaigns.Count==0&&a.Stones>3000&&a.Stones+b.Stones==cash&&b.Buildings.Single(o=>o.Kind==Hall.Store).WarDamage>0&&
                    w.CaptureWarehouse(war,a,b)==""&&Storage.Hash(w)==Storage.Hash(mirror),"完整占领才掠库，战损、资产和唯一结算经存读一致");
                int before=b.Buildings.Sum(o=>o.WarDamage);w.Advance(Month);
                check(before>b.Buildings.Sum(o=>o.WarDamage),"战后按人力和公库恢复建筑");
                var corrupt=Copy(w);corrupt.CourtById(b.Id)!.Buildings[0].WarDamage=101;
                check(Bad(corrupt),"拒绝超额战损");
            }
        }
    }
}
