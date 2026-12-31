using System.Diagnostics;
using static WenXian.Sim.BodySlot;


namespace WenXian.Sim;

public sealed partial class World {
    public static void CheckGearCare(Rules rules,Action<bool,string> check,string output){
        CheckGearBalance(rules,check);
        World Fresh()=>new(418,0,rules,new(rules.Default){
            ["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,["findWear"]=0,
            ["wearTry"]=100,["wearRisk"]=0,["wearRecycle"]=100,["strikeSpread"]=0,
            ["insight"]=0,["evadeWill"]=0,["duelForce"]=1
        });
        Actor Add(World w,int rank=1,Discipline path=Discipline.Body){
            var p=w.SpawnOnLand();p.Stones=500000;p.Until=20*Year;
            if(rank>0)w.PlanPath(p,path);
            for(int i=0;i<rank;i++)w.Promote(p,true);
            return p;
        }
        World Reload(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Bad(World w){
            try{Reload(w);return false;}
            catch(InvalidDataException){return true;}
        }
        void Resume(World w,int ticks,string name){
            var copy=Reload(w);check(Storage.Hash(w)==Storage.Hash(copy),"读回一致 · "+name);
            w.Advance(ticks);
            for(int i=0;i<ticks;i++)copy.Advance(1);
            check(Storage.Hash(w)==Storage.Hash(copy),"逐刻续推一致 · "+name);
        }
        static Wearable GetPiece(World w,Actor p,Pattern d,bool gift=false){
            if(!w.AcquireWear(p,d,gift))throw new Exception("取得装备失败 · "+d.Name);
            return p.Wearing(d.Slot)!;
        }
        static bool Run(World w,Actor p,Wearable i,CareAction action)=>
            w.ApplyCare(p,i,w.QuoteCare(p,i,action),out _);
        {
            var w=Fresh();var p=Add(w,4);var item=GetPiece(w,p,Armory.Weapon(4,0));
            int cash=p.Stones;var baseStats=w.Stats(p);
            ulong state=w.State;
            for(int i=0;i<100;i++){_=w.PreviewStrike(p);_=w.QuoteCare(p,item,CareAction.Upgrade);}
            check(p.Stones==cash&&item.Wear==0&&w.State==state,"预览既不花费也不消耗随机数和耐久");
            var offer=w.QuoteCare(p,item,CareAction.Upgrade);
            p.Reserved=p.Stones-offer.Stones+1;
            check(!w.ApplyCare(p,item,offer,out _)&&p.Stones==cash&&item.Grade==1,"扣除预留款后不足时拒绝强化");
            p.Reserved=0;
            w.Apply(rules,new(w.Config){["wearUpgrade"]=10});
            check(!w.ApplyCare(p,item,offer,out _)&&p.Stones==cash,"规则改价后拒绝过时报价");
            w.Apply(rules,new(w.Config){["wearUpgrade"]=5});
            for(int i=1;i<9;i++){
                var price=w.QuoteCare(p,item,CareAction.Upgrade);
                int expected=(int)Math.Ceiling(item.Info.Price*.05m*(decimal)Math.Round(Math.Pow(1.2,i-1),8));
                if(price.Stones!=expected||!w.ApplyCare(p,item,price,out _)||item.Grade!=i+1||
                    w.ApplyCare(p,item,price,out _)||item.Paid!=cash-p.Stones)throw new Exception("升阶报价或重复结算 "+i);
            }
            w.Apply(rules,new(w.Config){["wearRisk"]=400});
            var fail=w.QuoteCare(p,item,CareAction.Upgrade);
            int paid=item.Paid;
            check(fail.FailurePerThousand==1000&&w.ApplyCare(p,item,fail,out _)&&item.Grade==9&&
                !w.ApplyCare(p,item,fail,out _)&&p.Stones==cash-paid-fail.Stones&&item.Paid==paid,
                "失手只扣一次，不计入回收，不掉阶");
            w.Apply(rules,new(w.Config){["wearRisk"]=0});
            check(Run(w,p,item,CareAction.Upgrade)&&item.Grade==10&&!Run(w,p,item,CareAction.Upgrade)&&
                item.Bonus.Attack==(int)Math.Round(item.Info.Bonus.Attack*2.4)&&w.Stats(p).Damage>baseStats.Damage&&
                w.PreviewStrike(p).Power==w.FightingStats(p).Damage,"升满十阶，实际武器招式使用强化属性");
            var final=w.Stats(p);long life=p.End;
            check(w.ChangeWear(p,item)&&w.ChangeWear(p,item)&&w.Stats(p)==final&&p.End==life,
                "切换穿戴不叠加属性");
            check(p.History.Any(f=>f.Type==Deed.Equipment&&f.Text.Contains("失手")),"失手记入生平");
            int original=item.Basis,done=item.Paid,tries=item.Attempts;
            item.Grade=11;check(Bad(w),"拒绝超阶");item.Grade=10;
            item.Attempts=1;check(Bad(w),"拒绝强化次数与阶数冲突");item.Attempts=tries;
            item.Wear=item.Capacity+1;check(Bad(w),"拒绝超额磨损");item.Wear=0;
            item.Paid=int.MaxValue;check(Bad(w),"拒绝虚高强化款");item.Paid=done;
            item.Basis=-1;check(Bad(w),"拒绝伪造参考价");item.Basis=original;
            item.Wear=-1;check(Bad(w),"拒绝负磨损");item.Wear=0;
            foreach(var key in new[]{"wearUpgrade","wearRisk","wearLoss","wearMend","wearSalvage","wearTry","wearRepairAt","wearRecycle"}){
                try{w.Apply(rules,new(w.Config){[key]=rules.ById[key].Max+1});throw new Exception("越界未拒绝 "+key);}
                catch(InvalidDataException){}
            }
            check(w.Config["wearRisk"]==0,"八项规则越界拒绝且未部分生效");
            Resume(w,Year+17,"强化十阶");
        }
        {
            var w=Fresh();var p=Add(w,2);w.GrantSet(p,2);
            var chain=p.Wearing(Necklace)!;
            long natural=p.NaturalEnd;
            int first=p.Benefits.Months;
            check(Run(w,p,chain,CareAction.Upgrade)&&p.Benefits.Months>first&&p.NaturalEnd==natural&&
                !w.GrantSet(p,2)&&p.End==natural+(long)p.Benefits.Months*Month,"套装单件升阶延寿，整套重用实物");
            foreach(var i in p.EquippedSlots!)i!.Wear=i.Capacity-1;
            p.NaturalEnd=w.Tick-(p.Benefits.Months-1L)*Month;
            p.Spirit=w.Stats(p).Spirit;long deadline=p.End;
            w.WearOnHit(p);w.WearOnStrike(p,p.UsableWeapon!.Name);
            check(p.EquippedSlots.All(i=>i!.Broken)&&p.UsableWeapon==null&&p.Benefits is {Attack:0,Defense:0,Mana:0}&&
                p.Spirit==w.Stats(p).Spirit&&p.End==deadline&&p.End>w.Tick,"十部位归零，当刻停用、灵力截顶，保留续命");
            check(!w.ChangeWear(p,chain)&&!w.GrantSet(p,0)&&!Run(w,p,chain,CareAction.Recycle)&&!Run(w,p,chain,CareAction.Upgrade)&&
                !CanLosePiece(p,chain,w.Tick),"阻止卸下、换套、回收、强化和抢走续命残件");
            var restored=Reload(w).Get(p.Id)!;
            check(restored.End==deadline&&restored.Wearing(Necklace)!.Broken&&restored.Benefits==p.Benefits,"残件与延寿正确读回");
            double spirit=p.Spirit;int cash=p.Stones;
            var repair=w.QuoteCare(p,chain,CareAction.Repair);
            check(w.ApplyCare(p,chain,repair,out _)&&!w.ApplyCare(p,chain,repair,out _)&&chain.Wear==0&&
                p.Stones==cash-repair.Stones&&p.End==deadline&&p.Benefits.Mana>0&&p.Spirit==spirit,"修满仅扣一次，恢复上限不回灵、不重复延寿");
            Resume(w,Month,"依靠残件续命直至寿终");
        }
        {
            var w=Fresh();var p=Add(w);var q=Add(w);
            var d=Armory.Get(1,Robe,Affinity.Defense,8);
            var i=GetPiece(w,p,d);w.ChangeWear(p,i);var original=p.Stones;
            Run(w,p,i,CareAction.Upgrade);i.Wear=i.Capacity/2;
            var stale=w.QuoteCare(p,i,CareAction.Recycle);
            check(w.GiveWear(p,q,i)&&!w.ApplyCare(p,i,stale,out _)&&i.Equipped&&q.Benefits==i.Bonus&&
                p.Stones==original-i.Paid,"转赠后旧主人无权结算，受赠者保留原物与属性");
            w.Die(q,"实测",p);
            check(!i.Equipped&&p.Bag.AttireItems!.Contains(i)&&i.Wear>0&&i.Grade==2&&i.FirstOwner==p.Id,
                "击杀继承保留阶数、磨损和初主");
            var gift=GetPiece(w,p,Armory.Get(1,Ring,Affinity.Mana),true);w.ChangeWear(p,gift);
            int cash=p.Stones;
            check(Run(w,p,gift,CareAction.Recycle)&&p.Stones==cash&&!Run(w,p,gift,CareAction.Recycle),"天赐回收不产生灵石且不能二次回收");
            w.Apply(rules,new(w.Config){["wearPrice"]=500});
            var quote=w.QuoteCare(p,i,CareAction.Recycle);
            int expected=(d.Price*25+i.Paid*20)/200;
            check(quote.Stones==expected&&expected>0&&expected<d.Price,"涨价后仍按初始价封顶并按实际耐久折算");
            p.Stones=int.MaxValue;
            check(!w.ApplyCare(p,i,quote,out _)&&p.Bag.AttireItems!.Contains(i),"余额将溢出时保留实物");
            p.Stones=cash;
            check(w.ApplyCare(p,i,quote,out _)&&!w.ApplyCare(p,i,quote,out _)&&p.Stones==cash+expected&&
                w.SunkenWear.Count==2&&w.WearSeq==2,"回收实物永久退役，收益只结算一次");
            Resume(w,91,"回收后无重复库存");
        }
        void Arrow(DuelMotive motive,bool upgraded){
            var w=Fresh();var a=Add(w);var b=Add(w,1,Discipline.Spell);
            b.Spirit=0;a.X=a.FromX=a.ToX=0;b.X=b.FromX=b.ToX=100;
            a.Y=a.FromY=a.ToY=b.Y=b.FromY=b.ToY=0;
            var bow=GetPiece(w,a,Armory.Weapon(1,Armory.Bow));
            var coat=GetPiece(w,b,Armory.Get(1,Robe,Affinity.Defense));
            if(upgraded)Run(w,a,bow,CareAction.Upgrade);
            bow.Wear=bow.Capacity-1;
            double expected=BowSpec.For(bow.Info).Power(w.FightingStats(a).Damage);
            var d=w.Challenge(a,b,motive)??throw new Exception(w.DuelBlock(a,b,motive));
            d.Live!.A.Ready=1;d.Live.B.Ready=d.Live.Deadline;
            w.Advance(1);
            var shot=d.Live.A.Cast!;
            check(shot!=null&&bow.Durability==1&&w.QuoteCare(a,bow,CareAction.Repair).Block!="","蓄势无损，战中禁止整备 · "+motive);
            w.Advance(shot!.Release-w.Tick);
            check(shot.Power==expected&&bow.Broken==(motive!=DuelMotive.Spar)&&coat.Wear==0,
                "出箭只扣兵器一次，末箭保留出招威力 · "+motive);
            Storage.Write(Path.Combine(output,"arrow-"+motive+".wxs"),w);
            Resume(w,(int)(shot.End-w.Tick),"飞箭在途 · "+motive);
            check(coat.Wear==(motive==DuelMotive.Spar?0:w.I("wearLoss")),"命中才磨损防具，切磋无损 · "+motive);
        }
        Arrow(DuelMotive.Spar,false);Arrow(DuelMotive.Wealth,true);
        {
            var w=Fresh();var healer=Add(w,1,Discipline.Spirit);var foe=Add(w);
            var staff=GetPiece(w,healer,Armory.Weapon(1,Armory.Staff));
            staff.Wear=staff.Capacity-1;
            healer.Wolves![1].Health=.25;
            var fight=w.Challenge(healer,foe,DuelMotive.Wealth)!.Live!;
            var body=fight.A;fight.B.Ready=fight.Deadline;
            for(int i=0;i<20&&body.LastHeal==0;i++)w.Advance(1);
            check(body.LastHeal==w.Tick&&body.HealRelease==0,"灵狼疗伤完成，保留治疗时间");
            w.WearOnStrike(healer,staff.Info.Name);
            check(staff.Broken&&!HasStaff(healer)&&!w.HealPack(healer.Encounter!,healer,body),
                "法杖随后破损，不能再次治疗");
            long heal=body.LastHeal;int wolf=body.HealWolf;
            body.HealRelease=w.Tick+3;
            check(Bad(w),"破损法杖不能保留待释放的治疗");
            body.HealRelease=0;body.LastHeal=w.Tick+1;
            check(Bad(w),"破损法杖仍拒绝未来治疗记录");
            body.LastHeal=heal;body.HealWolf=healer.WolfSerial+1;
            check(Bad(w),"破损法杖仍拒绝非法灵狼编号");
            body.HealWolf=wolf;
            Resume(w,150,"灵狼治疗后法杖破损，战中存读");
        }
        {
            var w=Fresh();var p=Add(w);
            var old=GetPiece(w,p,Armory.Get(0,Robe,Affinity.Attack));
            var spare=GetPiece(w,p,Armory.Get(0,Ring,Affinity.Life));
            var garment=GetPiece(w,p,Armory.Get(1,Robe,Affinity.Attack,9));
            GetPiece(w,p,Armory.Get(1,Ring,Affinity.Mana,9));
            garment.Wear=garment.Capacity-2;
            check(w.FreeWear(p)&&!old.Equipped&&!spare.Equipped,"恢复自主择装，保留待处置的旧装备");
            int mend=w.QuoteCare(p,garment,CareAction.Repair).Stones;
            int cash=p.Stones;
            w.Advance(Month-1);
            check(garment.Durability==2,"未到所属月份不巡检");
            w.Advance(1);
            check(garment.Wear==0&&garment.Grade==1&&p.Stones==cash-mend,"自主优先维修，实扣灵石，当次不再强化");
            Resume(w,Year,"自动整备和回收分月推进");
            check(w.SunkenWear.SequenceEqual([old.Id])&&p.Bag.AttireItems!.Contains(spare)&&
                p.Bag.AttireItems.Count(i=>i.Grade==2)==1,"自主强化一件，回收淘汰品，保留延寿备件");
            p.ManualWear=true;garment.Wear=garment.Capacity-1;cash=p.Stones;w.ConsiderCare(p);
            check(p.Stones==cash&&garment.Durability==1,"手动择装不自动扣款");
            p.ManualWear=false;
            check(w.Possess(p),"附身自动整备样本");
            w.ConsiderCare(p);
            check(p.Stones==cash&&garment.Durability==1,"附身不自动扣款");
        }
        {
            var w=Fresh();var maker=Add(w);var seller=Add(w,0);var buyer=Add(w);
            var bow=Armory.Weapon(1,Armory.Bow);int code=Armory.MarketCode(bow);
            Wearable Send(){
                var i=GetPiece(w,maker,bow);
                if(!Run(w,maker,i,CareAction.Upgrade)||!w.ChangeWear(maker,i))throw new Exception("寄售前强化失败");
                i.Wear=113;
                if(!w.GiveWear(maker,seller,i))throw new Exception("寄售前赠予失败");
                return i;
            }
            var secondhand=Send();var duplicate=Send();
            var stale=w.QuoteCare(seller,secondhand,CareAction.Recycle);
            check(w.MarketAt(seller.Site).Stock[code]==2&&Run(w,seller,duplicate,CareAction.Recycle)&&
                w.MarketAt(seller.Site).Stock[code]==1,"同款两件回收其一，交易行即时减单");
            var lines=new List<MarketLine>();w.ReadMarket(buyer,lines);
            int price=lines.Single(l=>l.Product/32==code).Price;
            check(w.BuyPosted(buyer,code*32,price)&&buyer.Wearing(Weapon)==secondhand&&
                secondhand.Grade==2&&secondhand.Wear==113&&secondhand.SaleLimit==price&&
                w.MarketAt(seller.Site).Stock[code]==0,"成交转移原物，阶数、耐久、成交上限延续");
            check(w.ChangeWear(buyer,secondhand)&&!w.ApplyCare(seller,secondhand,stale,out _)&&
                !w.ApplyCare(buyer,secondhand,stale,out _)&&w.RecycleValue(secondhand)<price,
                "过期确认不能跨主人结算，回收低于成交实付");
            Resume(w,83,"已成交并卸下的强化武器");
        }
        foreach(bool beast in new[]{false,true}){
            string scene=beast?"兽战收招":"开辟洞府";
            const int camp=32*64+32;
            var terrain=Enumerable.Repeat((byte)1,4096).ToArray();
            if(beast)for(int x=-1;x<=0;x++)terrain[camp+x-5*64]=terrain[camp+x+5*64]=(byte)Ground.Peak;
            var region=Region.Generate(418,0,64,64,pixels:terrain);
            var w=new World(418,0,rules,new(rules.Default){["visitors"]=0,["wearLoss"]=13,["wearRisk"]=0},[region],greatWild:beast);
            var p=w.SpawnAt(0,camp);
            w.PlanPath(p,Discipline.Body);w.Promote(p,true);p.Stones=50000;
            var spare=GetPiece(w,p,Armory.Weapon(1,1));
            var sword=GetPiece(w,p,Armory.Weapon(1,0),true);
            spare.Wear=40;
            var offers=Enum.GetValues<CareAction>().Select(action=>w.QuoteCare(p,spare,action)).ToArray();
            check(offers.All(q=>q.Block==""),"限制前备件可以整备 · "+scene);
            if(beast){
                var b=w.Mountains!.Beasts.First(b=>b.Scout is {Team:-1});
                var field=w.Maps[b.Map];
                int where=Enumerable.Range(0,field.Cells.Length).First(c=>c%field.Width>10&&field.ClearPatch(c-1,c)&&
                    w.GroundClear(b.Map,field.Point(c).X,field.Point(c).Y,field.Point(c-1).X,field.Point(c-1).Y));
                w.Mountains.Visits.Add(p.Id,new(){Origin=p.Site});
                p.Site=w.Locate(b.Map,where);
                (p.X,p.Y)=field.Point(where);
                // A direct placement also has to move the seller to this world.
                w.RefreshOffers(p);
                b.Cell=b.From=where-1;b.NextStep=1;
                check(w.StrikeBeast(p,b)==""&&sword.Wear==13&&w.StrikeBeast(p,b)!=""&&sword.Wear==13&&
                    !Run(w,p,sword,CareAction.Repair),"兽战按配置扣耐久，收招期重复出手与维修被阻止");
            }else check(w.BuildCave(p),"开始开辟洞府");
            string before=Storage.Hash(w);
            string block=w.ChangeBlock(p,Weapon,spare.Info,spare);
            check(block.Contains(scene)&&!w.ChangeWear(p,spare)&&!w.ChangeWear(p,sword)&&!w.FreeWear(p)&&
                !w.GrantSet(p,1)&&!w.AcquireWear(p,Armory.Weapon(1,2),false),"换装、卸下、恢复自主、套装和购入受限 · "+scene);
            foreach(var q in offers)
                check(w.QuoteCare(p,spare,q.Action).Block==block&&!w.ApplyCare(p,spare,q,out var why)&&why==block,
                    "受限时拒绝旧报价 · "+scene+" "+q.Action);
            check(before==Storage.Hash(w),"拦截不扣款、不改装备及世界 · "+scene);
            var copy=Reload(w);var loaded=copy.Get(p.Id)!;
            check(copy.ChangeBlock(loaded,Weapon,null)==block&&
                copy.QuoteCare(loaded,loaded.Wearing(Weapon)!,CareAction.Upgrade).Block==block,"读档后限制仍在 · "+scene);
            Resume(w,20,scene);
            for(int i=0;i<Year&&(p.BuildingUntil>0||w.FightingBeast(p));i++)w.Advance(1);
            check((beast||p.Cave>=0)&&w.ChangeWear(p,spare)&&Run(w,p,spare,CareAction.Upgrade)&&
                Run(w,p,spare,CareAction.Repair)&&w.ChangeWear(p,sword)&&Run(w,p,spare,CareAction.Recycle),
                "限制解除后能换装、强化、维修和回收 · "+scene);
        }
        CheckGearLoad(rules,check);
    }
    static void CheckGearLoad(Rules rules,Action<bool,string> check){
        var w=new World(418,0,rules,new(rules.Default){["wearLoss"]=1});
        for(int i=0;i<10000;i++){
            var p=w.SpawnAt(0,w.Maps[0].FindLand(i%w.Maps[0].Cells.Length));w.PlanPath(p,Discipline.Body);w.Promote(p,true);w.Promote(p,true);
            w.GrantSet(p,2);
        }
        void ExchangeOnce(){
            foreach(var p in w.People){w.WearOnHit(p);w.WearOnStrike(p,p.UsableWeapon!.Name);}
        }
        for(int i=0;i<10;i++)ExchangeOnce();
        var times=new double[31];
        long start=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<times.Length;i++){
            long then=Stopwatch.GetTimestamp();ExchangeOnce();
            times[i]=Stopwatch.GetElapsedTime(then).TotalMilliseconds;
        }
        long allocated=GC.GetAllocatedBytesForCurrentThread()-start;
        Array.Sort(times);
        Console.WriteLine($"万人十件同刻各磨损一次 · 31轮中位 {times[15]:0.000} ms，最大 {times[^1]:0.000} ms，合计分配 {allocated} B");
        check(w.WearSeq==100000&&w.People.All(p=>p.EquippedSlots!.All(i=>i!.Wear==41))&&allocated==0,
            "万人十万件普通磨损路径无分配，逐件只扣一次");
    }
}
