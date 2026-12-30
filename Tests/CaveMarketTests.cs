using WenXian.Sim;
using static WenXian.Sim.World;

static class CaveMarketTests {
    public static void Run(Rules rules,Action<bool,string> check){
        const int width=96,c=width*48+48;
        byte[] land=Enumerable.Repeat((byte)1,width*width).ToArray();
        var config=new Dictionary<string,double>(rules.Default){["visitors"]=0,["sectChance"]=0,["chance0"]=100,["chance1"]=100};
        Region Map(int map=0)=>Region.Generate(315,map,width,width,pixels:land);
        Actor Rich(World world,int cell,int coins){
            var p=world.SpawnAt(0,cell);
            world.Promote(p,true);p.Stones=coins;
            return p;
        }
        World Replay(World original,int ticks,string note){
            var replay=Storage.Decode(Storage.Encode(original),rules);
            check(Storage.Hash(original)==Storage.Hash(replay),note+" save roundtrip");
            original.Advance(ticks);replay.Advance(ticks);
            check(Storage.Hash(original)==Storage.Hash(replay),note+" deterministic continuation "+ticks);
            return replay;
        }
        var transfer=new World(418,0,rules,new(config){["settle"]=0},[Map(),Map(1)]);
        var seller=Rich(transfer,c,100);var recipient=Rich(transfer,c+4,500);
        var remote=transfer.SpawnAt(1,c);
        remote.Stones=500;recipient.Until=remote.Until=Year;
        transfer.BuildCave(seller);transfer.Advance(Month);
        seller.Until=Year;
        int caveSite=seller.Cave;
        var quotes=new List<CaveListing>();
        check(!transfer.Relinquish(seller,recipient,180)&&recipient.Stones==500&&seller.Stones==0&&seller.Cave==seller.Site,
            "private cave sale cannot bypass the exchange");
        check(!transfer.SetCaveListing(recipient,caveSite,180)&&!transfer.SetCaveListing(seller,caveSite,-1)&&
            transfer.SetCaveListing(seller,caveSite,180),"only a cave owner can post a positive price");
        transfer.ReadCaveMarket(recipient,quotes);
        var quoted=quotes.Single();
        transfer.ReadCaveMarket(remote,quotes);
        check(quotes.Count==0&&!transfer.BuyCave(remote,quoted)&&remote.Stones==500,"cave appears only in the exchange for its own realm");
        recipient.Reserved=350;
        check(transfer.CavePurchaseBlock(recipient,quoted)=="可用灵石不足"&&!transfer.BuyCave(recipient,quoted)&&seller.Cave==caveSite,
            "reserved funds cannot buy a cave");
        recipient.Reserved=0;
        check(transfer.SetCaveListing(seller,caveSite,0)&&!transfer.BuyCave(recipient,quoted)&&
            transfer.SetCaveListing(seller,caveSite,175)&&!transfer.BuyCave(recipient,quoted),"withdrawal and repricing invalidate a pending purchase");
        var saleReplay=Replay(transfer,Month,"cave-listing");
        transfer.ReadCaveMarket(recipient,quotes);
        quoted=quotes.Single();
        var recipient2=saleReplay.Get(recipient.Id)!;
        var hosted=transfer.Caves[caveSite];
        hosted.Heir=remote.Id;saleReplay.Caves[caveSite].Heir=remote.Id;
        check(transfer.BuyCave(recipient,quoted)&&saleReplay.BuyCave(recipient2,quoted),
            "both the original and resumed worlds accept the loaded quote");
        check(Storage.Hash(transfer)==Storage.Hash(saleReplay)&&
            recipient.Cave==caveSite&&recipient.Home==caveSite&&seller.Cave<0&&hosted.Ask==0&&hosted.Heir==0&&
            hosted.Owner==recipient.Id&&recipient.Stones==325&&seller.Stones==175&&
            seller.Shop.Revenue==175&&recipient.Shop.Spent==175&&transfer.Trades.Count[CaveTradeCode]==1,
            "exchange settles exactly once after reload and transfers title, home and money");
        check(!transfer.BuyCave(recipient,quoted)&&!transfer.BuildCave(recipient)&&transfer.Relinquish(recipient,seller),
            "sold listing is gone, buyer can own one cave and gift it onward");
        check(transfer.SetCaveListing(seller,caveSite,180),"cave can be listed again by the new owner");
        check(transfer.Relinquish(seller,recipient)&&!seller.Settled&&recipient.Settled&&!transfer.BuildCave(recipient),
            "gift transfers the same dwelling without payment");
        transfer.ReadCaveMarket(recipient,quotes);
        check(quotes.Count==0&&hosted.Ask==0,"gifting a cave cancels its outstanding order");
        check(transfer.Relinquish(recipient,seller)&&seller.Cave==seller.Site&&recipient.Cave<0,"gift and transfer back");
        var prospect=Rich(transfer,c+6,1100);var proposal=transfer.StartFund(prospect)!;
        check(!transfer.Negotiate(proposal,seller.Cave,seller.Id,100,true)&&!transfer.PledgeTo(proposal,prospect,1000,100)&&
            proposal.Purchases.Count==0&&prospect.Reserved==0&&seller.Cave==seller.Site&&seller.Stones==175,
            "founding funds cannot pay for a private cave outside the exchange");
        Replay(transfer,Month,"cave-gift");
        check(transfer.SetCaveListing(seller,caveSite,160),"list the cave before a change of ownership");
        seller.PreviouslyMet(recipient);transfer.Caves[caveSite].Heir=recipient.Id;
        var inherited=Storage.Decode(Storage.Encode(transfer),rules);
        inherited.Die(inherited.Get(seller.Id)!,"寿尽");
        inherited.ReadCaveMarket(inherited.Get(recipient.Id)!,quotes);
        check(quotes.Count==0&&inherited.Caves[caveSite].Ask==0&&
            (inherited.Caves[caveSite].Owner==recipient.Id)==inherited.Get(recipient.Id)!.KnowsDeath(seller.Id),
            "the owner's listing closes, transfer depends on actual knowledge of death");
        byte[] flooded=(byte[])land.Clone();flooded[transfer.Cell(caveSite)]=0;
        transfer.Reshape(0,flooded);
        transfer.ReadCaveMarket(recipient,quotes);
        check(quotes.Count==0&&!transfer.Caves.ContainsKey(caveSite),"flooded cave is withdrawn before the listing can be read");
        var naturalSale=new World(418,0,rules,new(config){["settle"]=100},[Map()]);
        var spare=Rich(naturalSale,c,100);
        check(naturalSale.BuildCave(spare),"build a home for the autonomous exchange fixture");
        naturalSale.Advance(Month);
        var homeSeeker=Rich(naturalSale,c+3,140);homeSeeker.Goal=4;
        spare.Until=naturalSale.Tick+Year;
        check(naturalSale.SetCaveListing(spare,spare.Cave,95),"post an affordable cave before the buyer's first decision");
        for(int i=0;homeSeeker.Cave<0&&i<6;i++)naturalSale.Advance(Month);
        check(homeSeeker.Cave==spare.Site&&spare.Stones==95&&homeSeeker.Stones==45&&naturalSale.Trades.Count[CaveTradeCode]==1,
            "house seeker buys an affordable real listing before building");

        var manual=new World(418,0,rules,new(config){["settle"]=0},[Map()]);
        var host=Rich(manual,c,1500);
        var guest=Rich(manual,c+6,200);
        check(manual.Possess(host)&&manual.ControlCave(CaveOrder.Build)=="","附身开辟洞府");
        manual.Advance(Month);
        int home=host.Cave;
        check(home>=0&&manual.ControlCave(CaveOrder.Upgrade)==""&&manual.Caves[home].Level==2&&host.Stones==1200,
            "原地扩建，按原有费用结算");
        check(manual.ControlCave(CaveOrder.NameHeir,guest)!="","未相识不能隔空托付洞府");
        host.PreviouslyMet(guest);
        check(manual.ControlCave(CaveOrder.NameHeir,guest)==""&&manual.Caves[home].Heir==guest.Id&&
            manual.ControlCave(CaveOrder.ClearHeir)==""&&manual.Caves[home].Heir==0,"附身指定和撤销继承人");
        check(manual.ControlCave(CaveOrder.NameHeir,guest)==""&&manual.SetCaveListing(host,home,120),
            "指定继承人同时可挂牌");
        var inheritedManual=Storage.Decode(Storage.Encode(manual),rules);
        inheritedManual.Die(inheritedManual.Get(host.Id)!,"寿尽");
        check(inheritedManual.Caves[home].Ask==0&&
            (inheritedManual.Caves[home].Owner==guest.Id)==inheritedManual.Get(guest.Id)!.KnowsDeath(host.Id),
            "读档后原主挂单撤销，继承需有死讯来源");
        check(manual.ControlCave(CaveOrder.Abandon)==""&&manual.Caves[home].Empty&&manual.Caves[home].Ask==0&&
            manual.ControlCave(CaveOrder.Take)==""&&manual.Caves[home].Level==2,"放弃与接管沿用原洞府，放弃时撤单");
        check(manual.SetCaveListing(host,home,150)&&manual.ControlCave(CaveOrder.Give,guest)==""&&
            manual.Caves[home].Owner==guest.Id&&manual.Caves[home].Ask==0&&guest.Stones==200,
            "附身无偿赠与保留原洞府并撤单");
        manual.ReleasePossession();
        var chief=Rich(manual,c+26,1300);
        check(manual.FoundSect(chief),"设立用于捐府的宗门");
        var court=manual.Leads(chief)!;
        check(manual.Relinquish(guest,chief),"宗主继为洞主");
        check(manual.Possess(chief)&&manual.ControlCave(CaveOrder.Donate)==""&&manual.Caves[home].Donated==court.Site&&
            chief.Cave<0,"附身捐府入宗，洞府成为公产");
    }
}
