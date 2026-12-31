using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void ClickTreasurySlot(int slot){
        var (x,y)=treasuryGrid.Position(slot);
        Click(x+treasuryGrid.Size/2,y+treasuryGrid.Size/2);
    }
    void TreasuryExchangeTest(){
        if(++captureFrame%5!=0)return;
        try{
            var seller=world.Get(1)!;var buyer=world.Get(2)!;
            switch(++probeStep){
                case 1:
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["artisanRate"]=0,["sectChance"]=0,["shopChance"]=0},
                        maps:[Region.Generate(418,0,96,96)]);
                    EnterWorld();Speed(0);
                    seller=SpawnForPanel(new BirthPlan{Name="顾清河",Roots=1});
                    buyer=world.SpawnOnLand(1,new BirthPlan{Name="林山月",Roots=1});
                    Expect(seller.Site!=buyer.Site&&world.MarketOf(seller)==world.MarketOf(buyer),"different addresses in one small world");
                    buyer.Bag.Ore=0;
                    foreach(var p in world.People){
                        p.Stones=1000;p.Bag.Papers.Clear();p.Until=World.Year;world.RefreshOffers(p);
                    }
                    world.SetOffer(World.SupplyKey(0),new(77,4));
                    Select(1);Press(Key.T);toastLife=0;break;
                case 2:
                    Expect(view==Page.Treasury&&!world.TreasuryClosed,"new world trades by default");
                    Snapshot("open");Click(1200,138);break;
                case 3:
                    Expect(view==Page.Confirm&&!world.TreasuryClosed,"confirm before closing");
                    Snapshot("confirm");Press(Key.Escape);break;
                case 4:
                    Expect(view==Page.Treasury&&!world.TreasuryClosed,"cancel keeps supply");
                    Click(1200,138);break;
                case 5:Click(931,533);break;
                case 6:
                    Expect(view==Page.Treasury&&world.TreasuryClosed,"treasury closed");
                    Click(1171,98);toastLife=0;break;
                case 7:
                    Expect(shelf.Length==15&&focusItem?.Key==World.SupplyKey(0)&&
                        shelf.Skip(5).All(t=>t.Key.StartsWith("mountain.")&&t.Category=="材料"),"materials, brush and ten mountain goods");
                    Expect(used==1,"no quantity controls on entry");
                    Snapshot("closed");
                    ClickTreasurySlot(14);probeStep=300;break;
                case 301:
                    Expect(focusItem is {Name:"万年青木心",Price:2250}&&giftAmount=="1","select rare mountain material by icon");
                    Snapshot("mountain-goods");
                    ClickTreasurySlot(0);probeStep=107;break;
                case 8:case 9:case 10:case 11:
                    ClickTreasurySlot(probeStep-7);probeStep+=100;break;
                case 108:case 109:case 110:case 111:case 112:
                    Expect(focusItem==shelf[probeStep-108]&&giftAmount=="1","each material selected by icon");
                    Click(425,795);probeStep+=100;break;
                case 209:case 210:case 211:case 212:case 213:
                    Expect(giftAmount=="10","batch selection only");
                    Click(620,795);probeStep-=202;break;
                case 12:
                    Expect(seller.Bag.Ore==12&&seller.Asks?.Count==5&&world.Sales.Count==0,"gifts and five consignments");
                    Press(Key.Escape);Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);break;
                case 13:
                    Expect(world.TreasuryClosed&&Storage.Hash(world)==savedState,"closed and consignments restored");
                    Select(2);Press(Key.F4);toastLife=0;break;
                case 14:
                    Expect(view==Page.Exchange&&marketLines.Count==5&&marketLines.All(q=>q.Item is {IsSupply:true,Wanted:true,Price:1,Total:10}),
                        "all five are available at local prices");
                    Snapshot("exchange");savedState=Storage.Hash(world);
                    Expect(world.PostedSource(marketLines[0].Site,marketLines[0].Item.Product,world.Get(2))==seller.Name,"actual seller for the single source");
                    Click(391,502);probeStep=120;break;
                case 121:
                    Expect(marketChoice==1&&Storage.Hash(world)==savedState,"price selects without spending");
                    Click(241,396);break;
                case 122:
                    Expect(marketChoice==0&&Storage.Hash(world)==savedState,"icon selects without spending");
                    Click(1152,750);probeStep=14;break;
                case 15:
                    Expect(seller.Bag.Ore==11&&buyer.Bag.Ore==1&&seller.Stones==1001&&buyer.Stones==999&&
                        world.Sales.Count==0&&world.Trades.Sales==1&&marketLines[0].Item.Total==9,
                        "one paid delivery and immediate quote update");
                    Snapshot("settled");Press(Key.F4);world.Advance(World.Month+1);Press(Key.T);toastLife=0;break;
                case 16:
                    Expect(world.TreasuryClosed&&world.Sales.Count==0&&world.Tick==World.Month+1,"continue while closed");
                    Click(1200,138);break;
                case 17:Click(931,533);break;
                case 18:
                    Expect(!world.TreasuryClosed&&world.OfferFor(world.Catalogue()[World.SupplyKey(0)])==new Offer(77,4),
                        "reopen restores price and quantity");
                    Click(1171,98);toastLife=0;break;
                case 19:
                    Snapshot("reopened");Click(1080,742);break;
                case 20:
                    Expect(buyer.Bag.Ore==2&&buyer.Stones==922&&world.Offers[World.SupplyKey(0)].Remaining==3,
                        "payment from restored stock");
                    world.SetOffer(World.SupplyKey(1),new(1000000,int.MaxValue));
                    world.SetOffer(World.SupplyKey(2),new(0,0));
                    world.SetOffer(World.SupplyKey(3),new(5,7,false));
                    Expect(view==Page.Game,"purchase returns to the map");
                    savedState=Storage.Hash(world);OpenTreasury("材料");break;
                case 21:
                    Expect(shelf.Length==15&&focusItem==shelf[0],"supply filter reopens after purchase");
                    Click(263,316);break;
                case 22:
                    Expect(focusItem?.Key==World.SupplyKey(1)&&Storage.Hash(world)==savedState,
                        "treasury price selects maximum stock without purchase");
                    Snapshot("stock");ClickTreasurySlot(2);break;
                case 23:
                    Expect(focusItem?.Key==World.SupplyKey(2)&&Storage.Hash(world)==savedState,
                        "sold-out item selectable without changing stock");
                    GD.Print("TREASURY EXCHANGE COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("TREASURY EXCHANGE FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
