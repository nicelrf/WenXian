namespace WenXian.Sim;
public sealed partial class World {
    static void CheckGearBalance(Rules rules,Action<bool,string> check){
        World Fresh(bool wild=false)=>new(418,0,rules,new(rules.Default){
            // Keep the housing reserve out of the equipment-only budget.
            ["settle"]=0,["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,["findWear"]=0,
            ["wearTry"]=100,["wearRisk"]=0,["wearMend"]=8,["wearRepairAt"]=30,
            ["insight"]=0,["caveBuildMonths"]=1
        },maps:wild?[Region.Generate(418,0,96,96,pixels:Enumerable.Repeat((byte)1,96*96).ToArray())]:null);
        static Actor Adult(World w){
            var p=w.SpawnOnLand();
            w.PlanPath(p,Discipline.Body);w.Promote(p,true);
            p.Stones=1000;p.Until=Year*4;
            return p;
        }
        World Load(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Reject(World w){
            try{Load(w);return false;}catch(InvalidDataException){return true;}
        }
        static Wearable Put(World w,Actor p,Pattern d,int remaining){
            if(!w.AcquireWear(p,d,true,true))throw new Exception("试穿失败 "+d.Name);
            var item=p.Wearing(d.Slot)!;
            w.WearDown(p,item,item.Capacity-remaining);
            return item;
        }
        {
            var w=Fresh();var p=Adult(w);
            var bow=Put(w,p,Armory.Weapon(1,0),50);
            var coat=Put(w,p,Armory.Get(1,BodySlot.Robe,Affinity.Defense,9),0);
            var hat=Put(w,p,Armory.Get(0,BodySlot.Crown,Affinity.Defense),300);
            int cash=w.MendFee(coat);
            check(cash>w.MendFee(bow)&&w.MendFee(bow)>0&&!p.ManualWear,"预算只能修好一件，兵器濒坏、衣袍已坏");
            w.Advance(1);p.Stones=cash-1;
            check(w.Appraise(p).FundsForGoods()==0&&w.Appraise(p).FundsForCare()==p.Stones,
                "修不起破损件时留存置物预算");
            var state=w.State;
            w.ConsiderCare(p);
            check(coat.Broken&&bow.Durability==50&&hat.Attempts==0&&p.Stones==cash-1&&w.State==state,
                "缺钱时不先修濒坏件，也不强化或抽签");
            p.Stones=cash+3;
            check(w.Appraise(p).FundsForGoods()==3,"只预留一件维修款，余额仍能购货");
            p.Stones=cash;p.ManualWear=true;
            check(w.Appraise(p).FundsForGoods()==cash,"手动模式不预留维修费");
            p.ManualWear=false;var copy=Load(w);
            w.ConsiderCare(p);copy.ConsiderCare(copy.Get(p.Id)!);
            check(coat.Wear==0&&bow.Durability==50&&p.Stones==0&&Storage.Hash(w)==Storage.Hash(copy),
                "已坏衣饰先于濒坏兵器维修，存读后实扣一致");
            p.Stones=w.MendFee(bow);w.ConsiderCare(p);
            check(bow.Wear==0&&p.Stones==0,"破损修复后恢复预防性维修");
        }
        {
            var w=Fresh();var p=Adult(w);
            var weapon=Put(w,p,Armory.Weapon(1,2),0);
            var other=Put(w,p,Armory.Get(0,BodySlot.Ring,Affinity.Attack),0);
            var hat=Put(w,p,Armory.Get(0,BodySlot.Crown,Affinity.Attack),350);
            int cheap=w.MendFee(other),cost=w.MendFee(weapon);
            p.Stones=cheap+cost+3;
            check(cheap<cost&&w.Appraise(p).FundsForGoods()==3&&w.Appraise(p).FundsForCare()==p.Stones,
                "多件破损预留在穿实物的维修费总和，正常购物可动用余款");
            p.Stones=cheap+cost-1;
            check(w.Appraise(p).FundsForGoods()==0,"付得起其中一件仍为其余破损件攒钱");
            p.Stones=cheap;
            w.ConsiderCare(p);
            check(weapon.Broken&&other.Wear==0&&p.Stones==0,"兵器修不起时先修负担得起的破损衣饰");
            w.Advance(1);p.Stones=cost-1;w.ConsiderCare(p);
            check(hat.Attempts==0&&other.Attempts==0&&p.Stones==cost-1,"单独一件破损也暂停其他装备强化");
            w.Apply(rules,new(w.Config){["wearRepairAt"]=0});
            check(w.Appraise(p).FundsForGoods()==cost-1,"F3 关闭自主维修同时解除预留");
            w.Apply(rules,new(w.Config){["wearRepairAt"]=30});p.Stones=cost;
            w.ConsiderCare(p);p.Stones=1000;w.ConsiderCare(p);
            check(weapon.Wear==0&&weapon.Attempts+other.Attempts+hat.Attempts==1,"维修完成后恢复自主强化");
        }
        {
            var w=Fresh();var p=Adult(w);
            var bow=Put(w,p,Armory.Weapon(1,2),0);
            var coat=Put(w,p,Armory.Get(1,BodySlot.Robe,Affinity.Defense,7),0);
            var hat=Put(w,p,Armory.Get(0,BodySlot.Crown,Affinity.Attack),5);
            p.Stones=w.MendFee(bow)+w.MendFee(coat)+3;
            p.Xp=w.Need(p);
            var copy=Load(w);
            static void RetreatNow(World world,Actor who){
                var f=who.Mind.Begin();f.Choice=Work.Retreat;f.Pill=false;
                world.ActOn(who,f);f.Reason=who.Why;
            }
            RetreatNow(w,p);RetreatNow(copy,copy.Get(p.Id)!);
            check(p.Act==Work.Retreat&&p.Until==w.Tick+w.RetreatTicks(p)&&p.BrokenSlots==0&&bow.Wear==0&&coat.Wear==0&&p.Stones==3,
                "自主冲关前修齐全部破损件，不推迟闭关");
            check(hat.Durability==5&&hat.Attempts==0&&Storage.Hash(w)==Storage.Hash(copy),
                "闭关前不顺带预防维修或强化，读档前后扣款一致");
            var saved=Load(w);w.Advance(Month);saved.Advance(Month);
            check(p.Stones==3&&Storage.Hash(w)==Storage.Hash(saved),"闭关中读档续推不重复收费");
        }
        {
            var w=Fresh();var p=Adult(w);
            var bow=Put(w,p,Armory.Weapon(1,2),0);
            var ring=Put(w,p,Armory.Get(0,BodySlot.Ring,Affinity.Attack),0);
            p.Stones=w.MendFee(ring);p.Xp=w.Need(p);
            var f=p.Mind.Begin();f.Choice=Work.Retreat;f.Pill=false;
            w.ActOn(p,f);
            check(p.Act==Work.Retreat&&bow.Broken&&ring.Wear==0&&p.Stones==0,"不够修齐也按时冲关，先修付得起的部位");
        }
        foreach(var mode in new[]{"自主","手动用丹","手动穿戴","关闭","仅够买丹"}){
            var w=Fresh();var p=w.SpawnOnLand(0,new BirthPlan{Roots=1});
            var ring=Put(w,p,Armory.Get(0,BodySlot.Ring,Affinity.Attack),0);
            int fee=w.MendFee(ring),bill=w.PillBill(p);
            p.Stones=bill+(mode=="仅够买丹"?0:fee);
            if(mode=="手动穿戴")p.ManualWear=true;
            if(mode=="关闭")w.Apply(rules,new(w.Config){["wearRepairAt"]=0});
            bool guided=mode=="手动用丹";
            check(w.BeginRefining(p,guided)&&p.Refining&&p.Act==Work.Retreat&&w.Sold==1&&
                ring.Broken==(mode!="自主")&&p.Stones==(mode is "自主" or "仅够买丹"?0:fee),
                "先支付筑基丹再按自主权限维修，"+mode);
        }
        {
            var w=Fresh();var p=Adult(w);
            var coat=Put(w,p,Armory.Get(1,BodySlot.Robe,Affinity.Defense,7),0);
            var ring=Put(w,p,Armory.Get(0,BodySlot.Ring,Affinity.Attack),0);
            int bill=w.MendFee(coat)+w.MendFee(ring);
            w.Apply(rules,new(w.Config){["robePrice"]=1,["robeShare"]=100,["shopChance"]=100});
            p.Stones=bill;w.ConsiderRobe(p);w.ConsiderTreasure(p);
            check(p.Robes==null&&p.Stones==bill&&w.Appraise(p).FundsForGoods()==0,"华服和宝阁不动用破损维修款");
            p.Stones++;w.ConsiderRobe(p);
            check(p.Robes!=null&&p.Stones==bill,"华服只花留足维修费后的余款");
            check(w.ApplyCare(p,coat,w.QuoteCare(p,coat,CareAction.Repair),out _)&&
                p.Stones==w.MendFee(ring)&&w.Appraise(p).FundsForGoods()==0,"手动修好一件后即时更新剩余留款");
            p.Stones++;check(w.Appraise(p).FundsForGoods()==1,"新增收入中超出未修账单的金额可以自由使用");
        }
        {
            var w=Fresh();var p=Adult(w);
            var broken=Put(w,p,Armory.Get(1,BodySlot.Robe,Affinity.Defense,7),0);
            var worn=Put(w,p,Armory.Weapon(1,0),15);
            p.Stones=0;
            w.Advance(Month);
            check(broken.Broken&&p.BrokenSlots==1<<(int)BodySlot.Robe,"年度检查无钱，记住需要复查的部位");
            p.Stones=1000;
            int fee=w.MendFee(broken);
            w.Advance(3*Month-1);
            check(broken.Broken&&p.Stones==1000,"未到下一季不提前扣费");
            var copy=Load(w);
            check(copy.Get(p.Id)!.BrokenSlots==p.BrokenSlots,"读档由穿戴状态恢复破损标记");
            w.Advance(1);copy.Advance(1);
            check(broken.Wear==0&&p.Stones==1000-fee&&p.BrokenSlots==0&&worn.Durability==15&&
                worn.Attempts==0&&broken.Attempts==0&&Storage.Hash(w)==Storage.Hash(copy),
                "补查只修破损件，不追加预防性维修、强化或回收，存读续推一致");
            w.WearDown(p,worn,worn.Capacity);
            check(p.BrokenSlots==1&&w.ChangeWear(p,worn)&&p.BrokenSlots==0&&
                w.Appraise(p).FundsForGoods()==p.Available,"卸下破损武器立即清除标记与预留");
        }
        {
            var w=Fresh(true);var p=Adult(w);
            var at=w.Sites[p.Site];var plot=CaveBase(1,at.X,at.Y);
            p.X=p.FromX=p.ToX=plot.X;p.Y=p.FromY=p.ToY=plot.Y;
            check(w.BuildCave(p)&&p.Stones==900&&!w.PlotFree(0,plot),"业主站在地基上，先正常扣一次建府款");
            w.Advance(Month);
            check(p.BusyField&&p.CaveDelays==1&&p.BuildingUntil==2*Month,"临时占地，延后一个月复查");
            var clear=Load(w);var moved=clear.Get(p.Id)!;
            moved.X=moved.FromX=moved.ToX=at.X;moved.Y=moved.FromY=moved.ToY=at.Y;
            clear.Advance(Month);
            check(moved.Cave==p.Site&&moved.Stones==900&&!moved.BusyField&&moved.CaveDelays==0,
                "地基清空后正常落成，不重扣也不退款");
            w.Advance(Month);
            check(p.CaveDelays==2&&p.Stones==900,"二次受阻仍保留原始投入");
            var copy=Load(w);w.Advance(Month);copy.Advance(Month);
            check(!p.BusyField&&p.BuildingUntil==0&&p.CaveDelays==0&&p.Cave<0&&p.CaveRetryAfter==w.Tick+Year&&
                p.Stones==1000&&Storage.Hash(copy)==Storage.Hash(w),"持续占地停工，退还百枚，冷却与读档续推一致");
            w.AgeCaves();
            check(p.Stones==1000&&p.History.Count(e=>e.Text.Contains("停工收回百枚"))==1,"停工记录与退款只结算一次");
            p.CaveDelays=1;
            check(Reject(w),"拒读已停工却带重试次数的档案");
            p.CaveDelays=0;p.CaveRetryAfter++;
            check(Reject(w),"拒读超期的建府冷却");
        }
    }
}
