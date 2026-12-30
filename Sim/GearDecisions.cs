namespace WenXian.Sim;

public sealed partial class World {
    // Protect the whole outstanding bill from optional purchases. The money
    // remains available for repairs, with no stale balance after a transfer.
    int AfterRepairReserve(Actor p,int budget){
        if(budget<=0||p.BrokenSlots==0||p.ManualWear||p.EquippedSlots is not {} slots||IsPossessed(p)||I("wearRepairAt")==0)return budget;
        foreach(var item in slots)
            if(item is {Broken:true}&&(budget-=MendFee(item))<=0)return 0;
        return budget;
    }
    // Never defer a breakthrough to wait for money. A dose, if needed, has
    // already been paid for. Only disabled pieces may be repaired here.
    void MendBeforeRetreat(Actor p){
        if(p.BrokenSlots!=0&&I("wearRepairAt")>0)ConsiderCare(p,retry:true);
    }
    // Normal care is annual. Only disabled slots get a quarterly retry.
    void ConsiderCare(Actor p,bool retry=false){
        if(p.ManualWear||IsPossessed(p)||!Free(p)||p.Plan!=null||InCampaign(p)||FightingBeast(p)||
            p.Bag.AttireItems is not {Count:>0} bag)return;
        var slots=p.EquippedSlots;
        if(slots==null)return;
        int threshold=I("wearRepairAt");
        int funds=Appraise(p).FundsForCare();
        bool repaired=false,waiting=false;
        if(threshold>0&&funds>0){
            // Restore a disabled slot before spending on preventive maintenance.
            // An unaffordable weapon must not prevent a cheaper repair.
            foreach(var item in slots){
                if(item is not {Broken:true})continue;
                int cost=MendFee(item);
                if(cost<=funds&&ApplyCare(p,item,QuoteCare(p,item,CareAction.Repair),out _)){
                    funds-=cost;repaired=true;
                }else waiting=true;
            }
            if(!retry&&!waiting&&funds>0)foreach(var item in slots){
                if(item==null||item.Wear==0||item.Durability*100>=item.Capacity*threshold)continue;
                int cost=MendFee(item);
                if(cost<=funds&&ApplyCare(p,item,QuoteCare(p,item,CareAction.Repair),out _)){
                    funds-=cost;repaired=true;
                }
            }
        }
        if(retry)return;
        uint roll=IdentityRoll(Seed,p.Id,unchecked(91581+(int)(Tick/Year)));
        if(!waiting&&!repaired&&funds>4&&roll%10000<100*PersonalChance(I("wearTry"),50+(p.Values[5]-50)*.2,
            50+(p.Temper.Drive-p.Temper.Prudence)*.25)){
            Wearable? best=null;
            int score=0;
            foreach(var item in slots){
                if(item==null||item.Created==Tick||item.Grade>=Wearable.LastGrade||
                   item.Durability*100<item.Capacity*Math.Max(1,threshold))continue;
                int cost=UpgradeFee(CarePrice(item.Info),item.Grade,I("wearUpgrade"));
                if(cost>funds/5)continue;
                int value=(Preference(p,item)+100)/(item.Grade+1);
                if(value>score){best=item;score=value;}
            }
            if(best!=null){
                var quote=QuoteCare(p,best,CareAction.Upgrade);
                if(quote.FailurePerThousand<750)ApplyCare(p,best,quote,out _);
            }
        }
        // Keep tradeable weapons for the broker, and leave valuables and future upgrades alone.
        // Never clear the bag in a loop, and give newly found pieces a full year.
        if(bag.Count<=1||roll/10000%10000>=100*PersonalChance(I("wearRecycle"),50+(p.Values[2]-50)*.2,
            50+(p.Temper.Prudence-p.Temper.Giving)*.25))return;
        foreach(var spare in bag){
            if(spare.Equipped||spare.Created>Tick-Year||spare.Info.Slot==BodySlot.Weapon||
               spare.Info.Myth||spare.Source==WearSource.Gift||spare.Grade!=1||spare.Info.Bonus.Months>0||
               p.Wearing(spare.Info.Slot) is not {} better||better.Info.Rank<spare.Info.Rank||
               Preference(p,better)<=Preference(p,spare)||RecycleValue(spare)==0)continue;
            ApplyCare(p,spare,QuoteCare(p,spare,CareAction.Recycle),out _);
            return;
        }
    }
}
