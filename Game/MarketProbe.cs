using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    void MarketTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["artisanRate"]=0,["shopChance"]=0,["sectChance"]=0},
                        maps:[Region.Generate(418,0,96,96)]);
                    EnterWorld();Speed(0);
                    var seller=SpawnForPanel(new BirthPlan{Name="陈行之",Roots=1});
                    var buyer=SpawnForPanel(new BirthPlan{Name="许晴岚",Roots=1});
                    for(int i=0;i<26;i++)SpawnForPanel();
                    foreach(var v in world.People){
                        v.Bag.Papers.Clear();v.Stones=0;v.Until=World.Year*10;world.RefreshOffers(v);
                    }
                    seller.Type=14;seller.Values=[50,50,0,100,0,100,50,50];
                    seller.Bag.AddPaper(Design.Fire,0,0,1);seller.Bag.AddPaper(Design.Spring,0,0,5);
                    seller.Bag.AddPaper(Design.Iron,0,1,3);seller.Bag.Drawings[(int)Design.Iron]=3;
                    seller.Bag.Drawings[(int)Design.Jade]=4;world.RefreshOffers(seller);
                    world.Advance(World.Month+7);buyer.Stones=100;buyer.Type=8;
                    buyer.Values=[50,50,100,0,100,0,50,50];
                    world.RefreshOffers(buyer);Select(buyer.Id);Press(Key.F4);toastLife=0;
                    break;
                }
                case 2:
                    Expect(view==Page.Exchange&&marketLines.Count>=4&&marketLines[0].Item.Price==3&&marketLines[0].Item.Wanted,"F4 opens live shelf and tuned quote");
                    Snapshot("buyer");Click(1152,750);break;
                case 3:
                    Expect(world.Get(2)!.Stones==97&&world.Get(1)!.Stones==3&&world.Trades.Between==1&&world.Tick==57,"purchase and immediate payment at tick 57");
                    Select(1);Press(Key.F4);toastLife=0;break;
                case 4:Click(1114,90);probeStep=110;break;
                case 111:Expect(myListings,"open personal orders");Snapshot("seller");Click(1250,390);probeStep=4;break;
                case 5:
                    Expect(world.Get(1)!.Withhold&&world.Get(1)!.Asks==null&&toast.Contains("见面赠礼"),"暂停寄售并提示见面赠礼随之暂停");
                    Snapshot("paused");Click(1250,390);break;
                case 6:Expect(!world.Get(1)!.Withhold&&world.Get(1)!.Asks!=null,"resume sales");Press(Key.F3);break;
                case 7:ClickGroup("材料与行情");break;
                case 8:
                    Expect(rows.Any(r=>r.Id=="staplePremium")&&rows.Any(r=>r.Id=="diagramPremium"),"pricing belongs to settings");
                    if(!World.FairsEnabled)Expect(generalRows.All(r=>r.Id is not ("fairValue" or "fairVisit")),"stall settings hidden");
                    draft["staplePremium"]=draft["diagramPremium"]="100";probeStep=21;break;
                case 22:Click(1219,772);probeStep=8;break;
                case 9:Expect(review&&HasChanges(),"review before changing world prices");Click(1219,772);break;
                case 10:Expect(world.I("staplePremium")==100&&world.I("diagramPremium")==100,"apply markups");Click(174,794);probeStep=20;break;
                case 21:Expect(view==Page.Exchange,"settings returns to market");Click(1235,201);probeStep=28;break;
                case 29:Expect(pickingTrader&&traders[1].Id==2,"select from market roster");Click(1135,312);probeStep=10;break;
                case 11:Expect(traderId==2&&selected==1&&view==Page.Exchange,"switch trader without changing map selection");Press(Key.F4);break;
                case 12:Expect(view==Page.Game&&part==0,"F4 closes");Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);break;
                case 13:Expect(Storage.Hash(world)==savedState,"published quick save and reload");world.Advance(World.Month+5);Press(Key.F4);break;
                case 14:
                    Expect(view==Page.Exchange&&world.Tick==112,"continue past another month");
                    if(!World.FairsEnabled)Expect(world.Fairs.Count==0&&sellers.Count==0&&counterSites.Count==0,"no stalls while the exchange is active");
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["settle"]=0,["sectChance"]=0},
                        [Region.Generate(418,0,96,96)]);
                    EnterWorld();Speed(0);
                    var owner=world.SpawnOnLand(0,new BirthPlan{Name="陈行之",Roots=1});
                    var seeker=world.SpawnOnLand(1,new BirthPlan{Name="许晴岚",Roots=1});
                    world.Promote(owner,true);owner.Stones=100;seeker.Stones=350;seeker.Until=World.Year;
                    Expect(world.BuildCave(owner),"real dwelling construction for the exchange");
                    world.Advance(World.Month*world.I("caveBuildMonths"));
                    Expect(owner.Cave>=0&&owner.Stones==0,"cave completed with funds spent");
                    Select(owner.Id,false);Press(Key.F4);break;
                case 15:Click(870,88);break;
                case 16:
                    Expect(marketTab==MarketTab.Caves&&fields[1].Visible&&fields[1].Text=="100","cave tab offers the owner's reference price");
                    fields[1].Text="180";fields[1].EmitSignal(LineEdit.SignalName.TextChanged,"180");
                    Click(1070,601);break;
                case 17:
                    Expect(caveQuotes.Single().Price==180,"custom owner ask posted on the exchange");
                    Snapshot("cave-seller");Click(1229,601);break;
                case 18:
                    Expect(caveQuotes.Count==0,"owner withdrawal removes the cave sale");
                    fields[1].Text="175";fields[1].EmitSignal(LineEdit.SignalName.TextChanged,"175");
                    Click(1070,601);break;
                case 19:
                    Expect(caveQuotes.Single().Price==175,"new price posted");
                    Press(Key.F4);Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);break;
                case 20:
                    Expect(Storage.Hash(world)==savedState,"listed cave survived a published save and load");
                    Select(2,false);Press(Key.F4);probeStep=22;break;
                case 23:Click(870,88);break;
                case 24:
                    Expect(marketTab==MarketTab.Caves&&caveQuotes.Single().Price==175&&world.Get(2)!.Stones==350,"another cultivator finds the cave in this realm");
                    Snapshot("cave-buyer");Click(875,730);break;
                case 25:
                    Expect(view==Page.Confirm&&world.Get(2)!.Cave<0,"buyer sees a confirmation before any money or title moves");
                    Press(Key.Escape);break;
                case 26:
                    Expect(view==Page.Exchange&&caveQuotes.Count==1&&world.Get(2)!.Stones==350,"cancelling preserves both parties' state");
                    Click(875,730);break;
                case 27:Click(919,531);break;
                case 28:
                    var bought=world.Get(2)!;var sold=world.Get(1)!;
                    Expect(bought.Cave>=0&&world.Caves[bought.Cave].Owner==bought.Id&&bought.Stones==175&&
                        sold.Cave<0&&sold.Stones==175&&caveQuotes.Count==0,"confirmed sale transfers the precise title and settles both purses");
                    GD.Print("MARKET COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("MARKET FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
