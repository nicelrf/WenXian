using static WenXian.Sim.Medicine;
namespace WenXian.Sim;

public sealed partial class World {
    // Controlled conversations only. These fixtures never request an outing
    // to find an owner or an item. No gifts are injected by the test runner.
    internal static void CheckHeartTrade(Rules rules,Action<bool,string> check,string output){
        const int side=64,center=32*side+32;
        const int hide=Exchange.FirstSupply+1,flower=Exchange.FirstMedicine+Stone;
        (World w,Actor a,Actor b) Pair(string heart="慷慨",int weight=40,int distance=0,int seed=418){
            var plains=Enumerable.Repeat((byte)1,side*side).ToArray();
            var w=new World(seed,0,rules,new(rules.Default){
                ["visitors"]=0,["risk"]=0,["artisanRate"]=0,["shopChance"]=0,["sectChance"]=0,
                ["produceEffort"]=0,["medicineEffort"]=0,["natureWeight"]=weight
            },[Region.Generate(seed,0,side,side,pixels:plains)]){Tick=1};
            w.SetTreasuryClosed(true);
            var a=w.SpawnAt(0,center,new BirthPlan{Type=14,Goal=2,Roots=1,NatureIds=[HeartId(heart)]});
            var b=w.SpawnAt(0,center+distance,new BirthPlan{Type=8,Goal=2,Roots=1,NatureIds=[HeartId("质朴")]});
            a.Stones=100;b.Stones=0;
            a.Links[b.Id]=new(){Like=75,Trust=60};b.Links[a.Id]=new(){Like=75,Trust=60};
            a.PreviouslyMet(b);
            w.Attune(b,Work.Keep,1);
            a.Bag.Hide=6;b.Bag.Hide=0;
            w.Commission(b,Design.Needle);
            w.RefreshOffers(a);w.RefreshOffers(b);
            return (w,a,b);
        }
        void Add(World w,Actor p,int kind,int count){
            int recipe=kind<Spring?-1:Array.FindIndex(Medicine.Recipes,r=>r.Product==kind);
            w.MakeDrug(p,kind,w.Area[p.Site],w.Cell(p.Site),count,recipe);
            w.RefreshOffers(p);
        }
        static long Listed(Actor p,int code)=>p.Asks?.Where(q=>q.Product/32==code).Sum(q=>q.Units)??0;
        static bool Sound(Holding h,long count)=>h.Count==count&&h.Kept>=0&&h.Offered>=0&&h.ForGift>=0&&
            h.Kept+h.Offered+h.ForGift==count&&h.Selling==(h.Offered>0);
        static string Parts(Holding h)=>$"{h.Kept}/{h.Offered}/{h.ForGift}";
        World Reload(World w)=>Storage.Decode(Storage.Encode(w),rules);

        {
            var (w,a,b)=Pair();
            Add(w,a,Stone,5);w.ReserveMedicine(a,3);
            var skin=w.SupplyStock(a,1);var herb=w.MedicineStock(a,Stone);
            check(Sound(skin,6)&&skin.Kept>0&&skin.Offered>0&&skin.ForGift>0&&Listed(a,hide)==skin.Offered,
                $"慷慨，兽皮 6 份，自用/愿售/留赠 {Parts(skin)}，只挂愿售数");
            check(Sound(herb,5)&&herb.Kept>=2&&herb.ForGift>0&&Listed(a,flower)==herb.Offered,
                $"慷慨，石髓花 5 份，已留续脉方，三分 {Parts(herb)}");
            var ledger=new Exchange();ledger.List(a,w);
            check(ledger.Supplies[1]==skin.Offered&&ledger.Stock[flower]==herb.Offered,
                "估价簿、行囊、寄售三方数量相符");
            string hash=Storage.Hash(w);
            var quotes=new List<MarketLine>();
            bool willing=w.WillShareItem(a,b,skin);
            for(int i=0;i<20;i++){
                w.ReadMarket(b,quotes);w.SupplyStock(a,1);w.MedicineStock(a,Stone);
                if(w.WillShareItem(a,b,skin)!=willing)throw new Exception("查看时改变送礼意愿");
            }
            check(willing&&Storage.Hash(w)==hash,"多次察看不生成邀约、不改货量、随机序列或赠礼意愿");
            a.NatureIds=[HeartId("吝啬")];w.RefreshOffers(a);
            var thrift=w.SupplyStock(a,1);var stash=w.MedicineStock(a,Stone);
            check(Sound(thrift,6)&&Sound(stash,5)&&thrift.Kept>skin.Kept&&thrift.ForGift<skin.ForGift&&
                stash.Kept>=herb.Kept&&stash.ForGift<herb.ForGift&&Listed(a,hide)==thrift.Offered&&Listed(a,flower)==stash.Offered,
                $"换吝啬后同一人同库存，兽皮 {Parts(thrift)}，石髓花 {Parts(stash)}");
        }
        {
            var (w,a,b)=Pair(weight:0);
            Add(w,a,Stone,5);w.ReserveMedicine(a,3);Add(w,a,Spring,4);
            var skin=w.SupplyStock(a,1);var herb=w.MedicineStock(a,Stone);
            var pill=w.MedicineStock(a,Spring);bool give=w.WillShareItem(a,b,skin);
            a.NatureIds=[HeartId("吝啬")];w.RefreshOffers(a);
            check(w.NatureWeight==0&&w.SupplyStock(a,1)==skin&&w.MedicineStock(a,Stone)==herb&&
                w.MedicineStock(a,Spring)==pill&&w.WillShareItem(a,b,skin)==give,"心性占比为零时，换心性不改变留售赠和应赠判断");
            check(Storage.Hash(w)==Storage.Hash(Reload(w)),"零权重下存读保留人物和真实挂单");
        }
        {
            var (w,a,_)=Pair();
            // Check all stock classes, including finished medicines.
            for(int i=0;i<Exchange.SupplyCount;i++)Supply(a.Bag,i)=12;
            for(int k=0;k<Medicine.Count;k++)Add(w,a,k,6);
            bool valid=true;
            foreach(var nature in Natures){
                a.NatureIds=[HeartId(nature.Name)];w.RefreshOffers(a);
                for(int i=0;i<Exchange.SupplyCount;i++){
                    var h=w.SupplyStock(a,i);
                    valid&=Sound(h,12)&&Listed(a,Exchange.FirstSupply+i)==h.Offered;
                }
                for(int i=0;i<Medicine.Count;i++){
                    var h=w.MedicineStock(a,i);
                    valid&=Sound(h,6)&&Listed(a,Exchange.FirstMedicine+i)==h.Offered;
                }
            }
            check(valid,$"{Natures.Length} 种心性逐一核验五类百工和{Medicine.Count}类药材成丹，无重复支配");
        }
        {
            var (w,a,b)=Pair();
            w.Promote(a,true);w.Promote(a,true);w.SetVocation(a,Vocation.Forge);
            a.Shop.Forge.Skill=80;a.Shop.Known|=1UL<<(int)Design.TideDrum;
            a.Shop.Project=Design.TideDrum;a.Bag.Ore=8;a.Bag.Hide=5;
            foreach(int item in new[]{Root,Orchid,Stone})Add(w,a,item,4);
            w.ReserveMedicine(a,3);
            check(w.SupplyStock(a,0).Kept==8&&w.SupplyStock(a,1).Kept==5&&
                new[]{Root,Orchid,Stone}.All(i=>w.MedicineStock(a,i).Kept==4)&&Listed(a,hide)==0&&Listed(a,flower)==0,
                "慷慨也留足惊潮鼓与续脉方两份用料");
            check(!w.TryMeetingGift(a,b)&&a.Bag.Hide==5&&b.Bag.Hide==0,"已定订单的用料不挪给朋友");
        }
        {
            var (w,a,b)=Pair();
            a.Bag.Hide=1;w.EditDisability(a,true);w.EditDisability(b,true);
            Add(w,a,Stone,2);
            check(w.MedicineStock(a,Stone).Kept==2&&!w.TryMeetingGift(a,b),
                "自身伤残时先保住续脉方，不能捐出治伤所需的花");
            Add(w,a,Restore,1);
            check(w.MedicineStock(a,Restore).Kept==1&&w.MedicineStock(a,Restore).Offered==0&&
                w.MedicineStock(a,Restore).ForGift==0,"自己的最后一颗复原丹不外流");
        }
        {
            var (w,a,b)=Pair(distance:6);w.ReserveMedicine(b,3);Add(w,a,Stone,5);
            string hash=Storage.Hash(w);
            check(!w.TryMeetingGift(a,b)&&!w.CanOfferGift(a,b)&&!w.BeginTalk(a,b,5)&&Storage.Hash(w)==hash,
                "异地缺料不触发远送、邀赠或移动");
        }
        {
            var (w,a,b)=Pair();b.Bag.Hide=1;w.RefreshOffers(b);
            check(!w.TryMeetingGift(a,b)&&a.Bag.Hide==6,"朋友已备足该订单的兽皮时，不为囤积备用材料而赠礼");
            b.Bag.Hide=0;b.Ties=new(){Cases=[new(){Cause=Offense.Robbery,Target=a.Id}]};
            check(!w.TryMeetingGift(a,b)&&a.Bag.Hide==6,"对方因旧怨避交时不收赠礼");
        }
        {
            var (w,a,b)=Pair("善良");
            a.Links.Clear();b.Links.Clear();Add(w,a,Restore,2);
            check(!w.TryMeetingGift(a,b)&&b.Bag.Hide==0,"无交情的同地修士不随意分走普通用料");
            w.EditDisability(b,true);
            check(w.TryMeetingGift(a,b)&&b.Bag.Doses(Restore)==1&&a.Bag.Doses(Restore)==1,
                "同一对修士遇到明确伤残，善良者会拿出复原丹救急");
        }
        {
            var (w,a,b)=Pair();a.Act=Work.Wander;
            check(a.Moving&&!w.TryMeetingGift(a,b)&&a.Bag.Hide==6&&b.Bag.Hide==0,"途经同一格不算会面，不中断行程送礼");
        }
        {
            var (w,a,b)=Pair();w.Attune(b,Work.Keep,2);
            long old=Listed(a,hide);
            check(!w.TryMeetingGift(a,b)&&a.Bag.Hide==6&&b.Bag.Hide==0&&Listed(a,hide)==old,
                "拒收不扣取材料，不变挂单");
            a.PreviouslyMet(b);
            w.Attune(b,Work.Keep,1);
            check(w.SetConsignment(a,false)&&!w.TryMeetingGift(a,b)&&Listed(a,hide)==0&&a.Bag.Hide==6,
                "禁售时不代替修士主动赠出");
            check(w.SetConsignment(a,true)&&Listed(a,hide)==old&&w.Possess(a)&&!w.TryMeetingGift(a,b)&&a.Bag.Hide==6,
                "恢复寄售后仍尊重赠方附身");
            w.ReleasePossession();
            check(w.Possess(b)&&!w.TryMeetingGift(a,b)&&b.Bag.Hide==0,"受方附身不自动代收");
        }
        {
            var (w,a,b)=Pair();b.Stones=100;
            var lines=new List<MarketLine>();w.ReadMarket(b,lines);
            var offer=lines.Single(x=>x.Product/32==hide);
            check(w.BuyPosted(b,offer.Product,offer.Price)&&a.Bag.Hide==5&&b.Bag.Hide==1&&
                a.Stones==100+offer.Price&&b.Stones==100-offer.Price&&Listed(a,hide)==w.SupplyStock(a,1).Offered,
                "愿售份额仍按同界实价成交，灵石守恒，留赠不挂单");
            (w,a,b)=Pair();b.Stones=100;
            a.Bag.Hide=2;w.RefreshOffers(a);w.ReadMarket(b,lines);
            check(w.SupplyStock(a,1) is {Kept:1,ForGift:1,Offered:0}&&Listed(a,hide)==0&&
                !lines.Any(x=>x.Product/32==hide)&&!w.BuyPosted(b,offer.Product,offer.Price),
                "仅剩自留、留赠时，不得用报价买走留赠物");
        }
        {
            var (w,a,b)=Pair();
            var c=w.SpawnAt(0,center,new BirthPlan{Type=8,Goal=2,Roots=1,NatureIds=[HeartId("质朴")]});
            c.Bag.Hide=8;w.RefreshOffers(c);
            var lines=new List<MarketLine>();w.ReadMarket(a,lines);
            var offer=lines.Single(x=>x.Product/32==hide);
            check(w.BuyPosted(a,offer.Product,offer.Price)&&a.Bag.Hide==7&&c.Bag.Hide==7&&
                !w.TryMeetingGift(a,b)&&b.Bag.Hide==0,"刚买入兽皮的同一刻，不向第三人转赠同类材料");
        }
        {
            var (w,a,b)=Pair();
            var before=(a.Stones,b.Stones,a.Shop.Sales,b.Shop.Bought,a.Site,b.Site,a.Until,b.Until);
            check(w.TryMeetingGift(a,b)&&a.Bag.Hide==5&&b.Bag.Hide==1&&Listed(a,hide)==w.SupplyStock(a,1).Offered&&
                before==(a.Stones,b.Stones,a.Shop.Sales,b.Shop.Bought,a.Site,b.Site,a.Until,b.Until),
                "当面赠一份所缺兽皮，双方行程、灵石、买卖记录不变");
            check(a.History.Any(f=>f.Tag==FactTag.MeetingGift&&f.Type==Deed.Treasure&&f.Other==b.Id&&f.Text.Contains("兽皮")&&f.Text.Contains(b.Name))&&
                b.History.Any(f=>f.Tag==FactTag.MeetingGift&&f.Type==Deed.Treasure&&f.Other==a.Id&&f.Text.Contains("兽皮")&&f.Text.Contains(a.Name)),
                "双方生平都有赠物和对方姓名对应记录");
            w.ReserveMedicine(b,3);Add(w,a,Stone,4);
            a.Until=b.Until=Year;
            var copy=Reload(w);string hash=Storage.Hash(w);
            check(Storage.Hash(copy)==hash&&!copy.TryMeetingGift(copy.Get(a.Id)!,copy.Get(b.Id)!)&&
                !w.TryMeetingGift(a,b)&&!w.TryMeetingGift(b,a)&&a.Bag.Doses(Stone)==4&&b.Bag.Doses(Stone)==0,
                "同月换物品、逆向相赠或读档都不能反复刷礼");
            w.Advance(Month-1);
            check(w.Tick==Month&&!w.TryMeetingGift(a,b),"跨过日历月仍须距上次交付满一个月");
            w.Advance(1);
            check(b.Bag.Doses(Stone)==0&&w.TryMeetingGift(a,b)&&b.Bag.Doses(Stone)==1,
                "间隔满月不自动发放，重新会面可再交付");
        }
        {
            var (w,a,b)=Pair();w.EditDisability(b,true);
            Add(w,a,Restore,4);
            var first=a.Bag.Medicines!.ToArray();var seq=w.DrugSeq;
            check(w.TryMeetingGift(a,b)&&b.Bag.Doses(Restore)==1&&a.Bag.Doses(Restore)==3&&a.Bag.Hide==6&&
                w.DrugSeq==seq&&a.Bag.Medicines!.Concat(b.Bag.Medicines!).OrderBy(x=>x.Id).SequenceEqual(first)&&
                Listed(a,Exchange.FirstMedicine+Restore)==w.MedicineStock(a,Restore).Offered,
                "伤残好友优先收复原丹，原编号、炼制者不变，交易行同步余量");
            var copy=Reload(w);
            check(Storage.Hash(w)==Storage.Hash(copy),"赠药后读档，库存、行程和双方记录一致");
            w.Advance(Year);copy.Advance(Year);
            check(Storage.Hash(w)==Storage.Hash(copy),"赠药后存读续推一年一致");
        }
        {
            var (w,a,b)=Pair();
            a.Bag.Hide=1;
            w.ReserveMedicine(a,3);w.ReserveMedicine(b,3);Add(w,a,Stone,5);
            var original=a.Bag.Medicines!.ToArray();
            check(w.BeginTalk(a,b,5),"同地双方正常开始论道");
            w.Advance(4);
            check(b.Bag.Doses(Stone)==0&&a.TalkWith==b.Id,"交谈未结束不提前送药材");
            var copy=Reload(w);w.Advance(1);copy.Advance(1);
            check(b.Bag.Doses(Stone)==1&&a.Bag.Doses(Stone)==4&&
                a.Bag.Medicines!.Concat(b.Bag.Medicines!).OrderBy(x=>x.Id).SequenceEqual(original)&&
                w.MedicineStock(a,Stone).Kept>=2&&b.Stones==0&&a.History.Any(f=>f.Type==Deed.Meet&&f.Other==b.Id),
                "真实论道结束才交付一份石髓花，不动自己续脉方的两份预留");
            check(Storage.Hash(w)==Storage.Hash(copy),"交谈中存读，结束后只交付一次且同刻结果一致");
        }

        // Vary seed, not access to people. Sample the recipient's normal
        // acceptance rather than forcing a gift via Work.Keep.
        using var csv=new StreamWriter(Path.Combine(output,"相遇对照.csv"),false,new System.Text.UTF8Encoding(true));
        csv.WriteLine("种子,心性,心性占比,自留,愿售,留赠,当面交付兽皮");
        const int runs=24;
        int[] Sample(string nature,int weight){
            int[] delivered=new int[runs];
            for(int seed=1;seed<=runs;seed++){
                var (w,a,b)=Pair(nature,weight,seed:seed);w.Attune(b,Work.Keep,0);
                var h=w.SupplyStock(a,1);
                if(!w.BeginTalk(a,b,5))throw new Exception("对照未能论道");
                w.Advance(5);
                if(!a.History.Any(e=>e.Type==Deed.Meet&&e.Other==b.Id)||a.Bag.Hide+b.Bag.Hide!=6||b.Bag.Hide>1||
                    b.Shop.Bought!=0||b.Stones!=0)throw new Exception($"对照场景不符 {seed} {nature}");
                delivered[seed-1]=(int)b.Bag.Hide;
                csv.WriteLine($"{seed},{nature},{weight},{h.Kept},{h.Offered},{h.ForGift},{b.Bag.Hide}");
            }
            return delivered;
        }
        int warm=Sample("慷慨",40).Sum(),cold=Sample("吝啬",40).Sum();
        check(warm>cold,$"每组 {runs} 次受控论道，受方自然应答，赠皮次数 慷慨 {warm}、吝啬 {cold}");
        var left=Sample("慷慨",0);var right=Sample("吝啬",0);
        check(left.SequenceEqual(right),$"心性占比为零，每组赠皮结果一致，慷慨 {left.Sum()}、吝啬 {right.Sum()}");
    }
}
