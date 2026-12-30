namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckOutingGifts(Rules rules,Action<bool,string> check){
        (World,Actor,Actor) Pair(int offset=0){
            var w=new World(72190,0,rules,new(rules.Default){
                ["visitors"]=0,["shopChance"]=0,["artisanRate"]=0,["copyTurns"]=0
            }){Tick=1};
            var a=w.SpawnOnLand(0,new BirthPlan{Type=14,Goal=2,NatureIds=[HeartId("慷慨")]});
            var b=w.SpawnOnLand(offset,new BirthPlan{Type=8,Goal=2,NatureIds=[HeartId("质朴")]});

            a.Links[b.Id]=new(){Like=72,Trust=35};b.Links[a.Id]=new(){Like=72,Trust=35};
            a.PreviouslyMet(b);w.Attune(b,Work.Keep,1);w.RefreshOffers(a);w.RefreshOffers(b);
            return (w,a,b);
        }
        {
            var (w,a,b)=Pair(1);
            a.Bag.Pills=w.PillCount(a)+1;
            check(!w.CanOfferGift(a,b),"普通邀赠不挪用筑基丹、已佩戴法器或最后一张符");
            a.Bag.AddPaper(Design.Ward,0,3,20);w.RefreshOffers(a);
            string hash=Storage.Hash(w);
            check(w.CanOfferGift(a,b)&&w.OfferedGiftName(a,b)==Formula.Title(Design.Ward,0,3)&&
                !w.FinishGiftVisit(a,b)&&Storage.Hash(w)==hash,"可异地选礼，不能隔空交付，试选不改库存和随机序列");
            w.Attune(b,Work.Keep,2);
            check(!w.WillTakeGift(a,b),"压制应约会拒绝邀赠");
            w.Attune(b,Work.Keep,1);
            check(w.WillTakeGift(a,b),"应邀时按实际余货和需求复核");
            b.Ties=new(){Cases=[new(){Cause=Offense.Robbery,Target=a.Id}]};
            check(!w.WillTakeGift(a,b),"有未解夺财旧怨时不收礼");
            b.Ties=null;
            w.SetConsignment(a,false);
            check(!w.CanOfferGift(a,b)&&!w.WillTakeGift(a,b),"停止寄售后也保留余货，不主动邀赠");
        }
        {
            var (w,a,b)=Pair();
            a.Bag.AddPaper(Design.Ward,0,3,20);w.RefreshOffers(a);w.Attune(b,Work.Keep,0);
            int Acceptances(string nature){
                b.NatureIds=[HeartId(nature)];
                int yes=0;
                for(int i=0;i<128;i++){
                    w.State=1UL+IdentityRoll(w.Seed,i,45784);
                    if(w.WillTakeGift(a,b))yes++;
                }
                return yes;
            }
            int willing=Acceptances("质朴"),wary=Acceptances("深沉");
            check(willing>wary,$"相同邀赠下，质朴收礼 {willing}/128，深沉收礼 {wary}/128");
        }
        {
            var (w,a,b)=Pair();
            a.Bag.AddPaper(Design.Ward,0,3,20);w.RefreshOffers(a);
            var held=a.Bag.Papers.Single(s=>s.Kind==Design.Ward);
            check(w.WillTakeGift(a,b),"出发前有可赠护身符");
            held.Count=1;w.RefreshOffers(a);
            check(!w.FinishGiftVisit(a,b)&&held.Count==1&&b.Bag.Papers.All(s=>s.Kind!=Design.Ward),
                "途中耗尽余货，见面不会再送");
            held.Count=20;w.RefreshOffers(a);
            long Listed()=>a.Asks!.Single(l=>l.Product/32==(int)Design.Ward).Units;
            long stock=Listed();
            var before=(a.Act,b.Act,a.Until,b.Until,a.Stones,b.Stones,a.Shop.Sales,b.Shop.Bought);
            check(w.FinishGiftVisit(a,b)&&held.Count==19&&Listed()==stock-1&&
                b.Bag.Papers.Single(s=>s.Kind==Design.Ward) is {Count:1,Tier:0,Quality:3}&&
                before==(a.Act,b.Act,a.Until,b.Until,a.Stones,b.Stones,a.Shop.Sales,b.Shop.Bought),
                "赠一张符，寄售数同步，时间、灵石和买卖统计不变");
            check(!w.FinishGiftVisit(a,b)&&!w.FinishGiftVisit(b,a)&&b.Affinity(a.Id)>72&&
                a.History.Any(f=>f.Other==b.Id&&f.Text.Contains("护身符"))&&b.History.Any(f=>f.Other==a.Id&&f.Text.Contains("护身符"))&&
                a.Voice!.Text.Contains(b.Name)&&b.Voice!.Text.Contains(a.Name),"受赠留痕，不能重复刷礼或原路回赠");
            var clone=Storage.Decode(Storage.Encode(w),rules);
            w.Advance(Year);clone.Advance(Year);
            check(Storage.Hash(w)==Storage.Hash(clone),"邀赠结算后读回续推一年一致");
        }
        {
            var (w,a,b)=Pair();
            w.GiveTreasure(a,GearKey(Design.Shield,0,3),2);
            w.GiveTreasure(b,GearKey(Design.Shield,0,0));
            var spare=a.Bag.Gear.Last();var old=b.Bag.Worn(GearSlot.Defense)!;
            w.Wear(b,old);
            check(!w.CanOfferGift(a,b),"受赠者手动锁定的法器不会被换下");
            w.AutoEquip(b);
            check(w.OfferedGiftName(a,b).Contains("编号 "+spare.Id)&&w.FinishGiftVisit(a,b)&&
                b.Bag.Worn(GearSlot.Defense)==spare&&!old.Equipped&&!a.Bag.Gear.Contains(spare)&&
                a.Bag.Worn(GearSlot.Defense)!=null&&!w.CanOfferGift(b,a),"赠物保留法器原件与编号，优于旧物才自动佩戴");
            check(Storage.Hash(w)==Storage.Hash(Storage.Decode(Storage.Encode(w),rules)),"法器归属和挂单可读回");
        }
        {
            var (w,a,b)=Pair();
            w.SeedHistoricalArt(a);int id=a.Arts.Single();w.WriteCopy(a,id);
            var copy=a.Bag.Copies.Single();
            check(w.FinishGiftVisit(a,b)&&a.Bag.Copies.Count==0&&b.Bag.Copies.Single()==copy&&
                copy.Source==a.Id&&!b.Arts.Contains(id)&&w.ReadCopy(b,copy)&&b.Arts.Contains(id),
                "赠抄本保留抄写人，收下后仍须亲自研读");
        }
        {
            var (w,a,b)=Pair();
            const Design recipe=Design.Shield;
            w.Commission(b,recipe);w.SetVocation(a,Vocation.Forge);
            a.Shop.Known|=1UL<<(int)recipe;
            w.GiveTreasure(a,"gear.plan."+(int)recipe);
            check(w.FinishGiftVisit(a,b)&&a.Bag.Drawings[(int)recipe]==0&&
                b.Bag.Drawings[(int)recipe]==1&&!b.Shop.Knows(recipe)&&!w.CanOfferGift(b,a),
                "可赠受邀者正在研制的图谱，受赠不等于学会");
        }
    }
}
