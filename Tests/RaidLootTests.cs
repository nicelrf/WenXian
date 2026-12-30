namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckRaidLoot(Rules rules,Action<bool,string> check){
        (World,Actor,Actor,Actor) Setup(){
            var w=new World(19361,0,rules,new(rules.Default){
                ["visitors"]=0,["artisanRate"]=0,["shopChance"]=0,["plunder"]=100,["ransom"]=7
            }){Tick=1};
            var leader=w.SpawnOnLand(0,new BirthPlan{Roots=3,NatureIds=[HeartId("贪婪")]});
            var target=w.SpawnOnLand(0,new BirthPlan{Type=14,Roots=1,Goal=1,NatureIds=[HeartId("慷慨")]});
            var helper=w.SpawnOnLand();

            w.RefreshOffers(target);
            return (w,leader,target,helper);
        }
        static long Wealth(World w)=>w.People.Sum(p=>(long)p.Stones);
        static RaidPrize Prize(World w,Actor a,Actor t)=>w.CovetedPrize(a,t)??throw new Exception("预期眼前有可夺之物");
        World Load(World w)=>Storage.Decode(Storage.Encode(w),rules);
        {
            var (w,a,t,b)=Setup();
            check(w.CovetedPrize(a,t)==null,"有钱但没有更有用的实物时不发起合谋夺宝");
            var robe=Armory.Get(0,BodySlot.Robe,Affinity.Myth);
            w.AcquireWear(t,robe,true);var item=t.Wearing(BodySlot.Robe)!;
            w.ChangeWear(t,item);
            check(w.CovetedPrize(a,t)==null,"未穿戴也未寄售的私藏不会被隔袋看穿");
            w.ChangeWear(t,item);w.Config["plunder"]=0;
            check(w.CovetedPrize(a,t)==null,"关闭见财起意也关闭合谋夺宝的物品动机");
            w.Config["plunder"]=100;
            string hash=Storage.Hash(w);var prize=Prize(w,a,t);
            check(prize.Title==robe.Name&&w.StillHasPrize(t,prize)&&w.WorthJoiningRaid(a,b,t,prize)&&
                Storage.Hash(w)==hash,"看中实际穿戴的物件，估价和分利预判不动库存、账本或随机源");
            w.ChangeWear(t,item);
            w.GiveWear(t,b,item);w.AcquireWear(t,robe,true);
            hash=Storage.Hash(w);
            check(!w.StillHasPrize(t,prize)&&w.DivideSpoils(a,[a,b],t,prize)==null&&Storage.Hash(w)==hash,
                "原件已易主，同名同款的另一件不能替代，也不收灵石");
            var current=Prize(w,a,t);t.NaturalEnd=w.Tick;
            check(!w.StillHasPrize(t,current)&&w.CovetedPrize(a,t)==null&&w.DivideSpoils(a,[a,b],t,current)==null,
                "夺走后会立刻寿尽的延寿装备不可夺");
        }
        {
            var (w,a,t,b)=Setup();
            w.PlanPath(t,Discipline.Body);w.Promote(t,true);
            w.AcquireWear(t,Armory.Weapon(1,Armory.Bow),true);
            var weapon=t.Wearing(BodySlot.Weapon)!;
            check(w.CovetedPrize(a,t)==null,"境界不足时不会谋取无法使用的武器");
            w.PlanPath(b,Discipline.Spell);w.Promote(b,true);
            check(w.CovetedPrize(b,t)==null,"法修不争夺体修的长弓");
            w.PlanPath(a,Discipline.Body);w.Promote(a,true);
            var c=w.SpawnOnLand();
            var prize=Prize(w,a,t);long total=Wealth(w);
            int stones=t.Stones,leader=a.Stones,other=b.Stones+c.Stones;
            check(w.DivideSpoils(a,[b,a,c],t,prize)!=null&&a.Wearing(BodySlot.Weapon)==weapon&&
                t.Wearing(BodySlot.Weapon)==null&&!t.Bag.AttireItems!.Contains(weapon)&&
                t.Stones==stones-7&&a.Stones==leader&&b.Stones+c.Stones==other+7&&Math.Abs(b.Stones-c.Stones)==1&&
                Wealth(w)==total&&b.History.Any(f=>f.Type==Deed.Loot&&f.Other==t.Id&&f.Text.Contains("分得")),
                "主谋得原弓，帮手平分一次交付上限，账本与实物守恒");
            string hash=Storage.Hash(w);
            check(w.DivideSpoils(a,[a,b],t,prize)==null&&Storage.Hash(w)==hash,"同一次夺宝不可重复结算");
            var clone=Load(w);
            check(Storage.Hash(clone)==hash&&clone.Get(a.Id)!.Wearing(BodySlot.Weapon)!.Id==weapon.Id,
                "夺取武器后读回，唯一编号、装备位和加成一致");
            clone.Advance(Year);w.Advance(Year);
            check(Storage.Hash(clone)==Storage.Hash(w),"分赃后读回续推一年一致");
        }
        {
            var (w,a,t,b)=Setup();
            w.GiveTreasure(t,GearKey(Design.Shield,0,3));
            var shield=t.Bag.Worn(GearSlot.Defense)!;w.Wear(t,shield);
            var prize=Prize(w,a,t);
            t.Stones=t.Reserved=7;a.Stones=a.Reserved=4;
            string hash=Storage.Hash(w);
            check(!w.WorthJoiningRaid(a,b,t,prize)&&w.DivideSpoils(a,[a,b],t,prize)==null&&Storage.Hash(w)==hash,
                "只有预留资金时帮手无利可图，不改任何人的钱物");
            a.Stones++;var c=w.SpawnOnLand();hash=Storage.Hash(w);
            check(w.DivideSpoils(a,[a,b,c],t,prize)==null&&w.DivideSpoils(a,[a,b,b],t,prize)==null&&
                Storage.Hash(w)==hash,"不够全员分利或帮手重复时整笔不结算");
            b.Stones=int.MaxValue;hash=Storage.Hash(w);
            check(!w.WorthJoiningRaid(a,b,t,prize)&&w.DivideSpoils(a,[a,b],t,prize)==null&&Storage.Hash(w)==hash,
                "帮手灵石已满时不溢出，也不先转移法器");
            b.Stones=10;t.Stones++;
            long total=Wealth(w);int old=c.Stones;
            check(w.DivideSpoils(a,[a,b,c],t,prize)!=null&&t.Stones==t.Reserved&&a.Stones==a.Reserved&&
                b.Stones==11&&c.Stones==old+1&&Wealth(w)==total&&a.Bag.Worn(GearSlot.Defense)==shield&&
                t.Shop.Pinned==0&&t.Bag.Worn(GearSlot.Defense)==null,
                "受害者仅有一枚可用灵石时，主谋补足另一份，法器归属和原锁定位同步更新");
        }
        {
            var (w,a,t,b)=Setup();
            w.StockTestPills(t,w.PillCount(t));
            check(w.CovetedPrize(a,t)==null,"不探知受害者未公开的自留筑基丹");
            w.StockTestPills(t,20);
            var prize=Prize(w,a,t);
            check(prize.Kind==RaidAsset.Pills&&prize.Count==w.MissingPills(a),"看中公开余丹且不超过自己实际所缺");
            t.Bag.Pills--;w.RefreshOffers(t);string hash=Storage.Hash(w);
            check(!w.StillHasPrize(t,prize)&&w.DivideSpoils(a,[a,b],t,prize)==null&&Storage.Hash(w)==hash,
                "看中的丹药已消耗，旧约作废，不按旧数量凭空交货");
            prize=Prize(w,a,t);
            int before=t.Bag.Pills;
            check(w.Challenge(b,t,DuelMotive.Wealth)!=null&&t.Asks==null&&w.StillHasPrize(t,prize)&&
                w.DivideSpoils(a,[a,b],t,prize)!=null&&a.Bag.Pills+t.Bag.Pills==before&&
                w.MissingPills(a)==0&&t.Bag.Pills>=w.PillCount(t)&&w.CovetedPrize(a,t)==null,
                "交战撤摊不等于原物消失，夺丹仍保护目标的自留份，不重复谋取");
        }
        {
            var (w,a,t,b)=Setup();
            w.SeedHistoricalArt(t);int id=t.Arts.Single();w.WriteCopy(t,id);
            var copy=t.Bag.Copies.Single();var prize=Prize(w,a,t);
            check(prize.Kind==RaidAsset.Manuscript&&prize.Source==copy.Source&&w.DivideSpoils(a,[a,b],t,prize)!=null&&
                a.Bag.Copies.Single()==copy&&!t.Bag.Copies.Contains(copy)&&!a.Arts.Contains(id)&&w.ReadCopy(a,copy),
                "夺得确能研读的公开抄本，原抄写人不变，仍需亲自研读");
            w.WriteCopy(t,id);
            check(w.CovetedPrize(a,t)==null,"已学过的功法不再成为夺宝动机");
        }
    }
}
