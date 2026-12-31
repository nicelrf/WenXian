using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    int silkBuyer;
    void ExchangeTest(){
        if(++captureFrame%5!=0)return;
        try{
            Actor Vendor()=>world.Get(1)!;
            Actor Buyer()=>world.Get(silkBuyer)!;
            switch(++probeStep){
                case 1:{
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["artisanRate"]=0,["sectChance"]=0,["robeShare"]=0},
                        maps:[Region.Generate(418,0,96,96),Region.Generate(418,1,96,96)]);
                    EnterWorld();Speed(0);toastLife=0;
                    var a=SpawnForPanel(new BirthPlan{Name="顾清河",Woman=true});
                    var b=world.SpawnOnLand(1,new BirthPlan{Name="林山月",Woman=true});
                    while(world.OutfitOf(a).Body!=world.OutfitOf(b).Body)b=world.SpawnOnLand(1,new BirthPlan{Woman=true});
                    silkBuyer=b.Id;
                    var c=SpawnForPanel(map:1);
                    foreach(var v in world.People){v.Bag.Papers.Clear();v.Until=World.Year;v.Stones=0;world.RefreshOffers(v);}
                    b.Stones=900;
                    for(int i=0;i<World.SupplyNames.Length;i++)
                        Expect(world.GiveTreasure((i&1)==0?a:c,World.SupplyKey(i),15+i*3),"交易行材料 "+World.SupplyNames[i]);
                    savedState=Storage.Hash(world);break;
                }
                case 2:Snapshot("map");Click(734,844);break;
                case 3:
                    Expect(view==Page.Exchange&&traderId==0&&selected==0&&marketLines.Select(q=>world.Area[q.Site]).Distinct().Count()==2,
                        "地图底栏不选人查看两界挂单");
                    Expect(marketLines.Count==World.SupplyNames.Length,"five distinct material icons");Snapshot("public");Click(580,92);break;
                case 4:
                    Expect(silks.Count==100&&Storage.Hash(world)==savedState,"未指定买家可看百款，纯浏览不改存档");
                    Snapshot("public-silks");Press(Key.F4);Select(1);break;
                case 5:Click(1364,343);break;
                case 6:Click(1100,425);break;
                case 7:Snapshot("grant-menu");Click(1034,800);break;
                case 8:
                    Expect(view==Page.Treasury&&shelf.Length==100&&shelf.All(t=>t.Category=="霓裳"),"天道直达霓裳");
                    Click(1004,773);break;
                case 9:Snapshot("treasury");Click(1154,593);break;
                case 10:
                    Expect(Vendor().WornRobe==1&&Vendor().RobeDye==2&&Vendor().Stones==0&&world.Sales.Count==0,"零灵石赐衣并换色");
                    Press(Key.Escape);break;
                case 11:Click(993,343);break;
                case 12:Click(1348,840);break;
                case 13:
                    Expect(view==Page.Wardrobe&&robeChoice==1,"独立衣橱");Click(651,195);break;
                case 14:Click(1177,790);break;
                case 15:toastLife=0;Click(811,195);break;
                case 16:
                    Expect(Vendor().WornRobe==0&&fields[0].Visible,"换下可标价");
                    fields[0].Text="123";fields[0].EmitSignal(LineEdit.SignalName.TextChanged,"123");break;
                case 17:Snapshot("consign");Click(851,781);break;
                case 18:
                    Expect(Vendor().RobeAsks?[1]==123,"标价寄售");
                    Press(Key.Escape);world.SetTreasuryClosed(true);Save("robes");savedState=Storage.Hash(world);Load("robes");Speed(0);toastLife=0;break;
                case 19:
                    Expect(Storage.Hash(world)==savedState,"挂单存读");Press(Key.F4);break;
                case 20:Click(564,91);break;
                case 21:
                    Expect(silks.Count==1&&traderId==0&&silks[0].Order?.Owner==1,"闭阁只剩本人寄售");
                    Snapshot("resale");Click(1151,763);break;
                case 22:
                    Expect(pickingTrader&&Vendor().Site!=Buyer().Site&&traders.Contains(Buyer())&&traders.All(p=>world.MarketOf(p)==world.MarketOf(Vendor())),"从挂单选择同界异地买家");
                    fields[0].Text=Buyer().Name;fields[0].EmitSignal(LineEdit.SignalName.TextChanged,Buyer().Name);break;
                case 23:Snapshot("picker");Click(1136,252);break;
                case 24:
                    Expect(traderId==silkBuyer&&selected==0&&world.Get(traderId)==Buyer(),"交易选人不改变地图选择");
                    Snapshot("buyer");Click(1152,765);break;
                case 25:Expect(view==Page.Confirm&&Buyer().Stones==900,"买前核价");Click(910,533);break;
                case 26:
                    Expect(Buyer().WornRobe==1&&Buyer().Stones==777&&Vendor().Stones==123&&Vendor().Robes==null&&silks.Count==0,
                        "一手交钱、一手交衣");
                    world.SetTreasuryClosed(false);Press(Key.F4);Select(silkBuyer);Press(Key.F4);break;
                case 27:Click(575,89);break;
                case 28:savedState=Storage.Hash(world);Click(637,795);probeStep=100;break;
                case 101:
                    Expect(index==1&&marketChoice==MarketPerPage&&Storage.Hash(world)==savedState,"翻页只更新试穿预览");
                    Snapshot("silk-page");Click(442,795);break;
                case 102:
                    Expect(index==0&&marketChoice==0,"返回首屏");Click(265,273);probeStep=28;break;
                case 29:Expect(marketChoice==1&&Storage.Hash(world)==savedState,"选衣不扣款");Click(1155,769);break;
                case 30:Expect(view==Page.Confirm,"宝阁货源确认");Click(910,533);break;
                case 31:
                    Expect(Buyer().WornRobe==2&&Buyer().Stones==378&&world.Sales[World.RobeKey(2)]==1,"同一货架单次扣款");
                    Press(Key.F4);Save("settled");savedState=Storage.Hash(world);Load("settled");Speed(0);break;
                case 32:
                    Expect(Storage.Hash(world)==savedState&&Buyer().Robes?.Count==2,"存读持有两款");
                    world.Advance(World.Month+1);Expect(world.Tick==World.Month+1,"续推一月");
                    GD.Print("EXCHANGE COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("EXCHANGE FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
