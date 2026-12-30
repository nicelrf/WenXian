using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    void ClickBagSlot(int slot){
        var (x,y)=bagGrid.Position(slot);
        Click(x+bagGrid.Size/2,y+bagGrid.Size/2);
    }
    void PouchTest(){
        if(++captureFrame%5!=0)return;
        try{
            var p=world.Get(1)!;
            switch(++probeStep){
                case 1:
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["artisanRate"]=0,["sectChance"]=0},
                        maps:[Region.Generate(418,0,96,96)]);
                    EnterWorld();Speed(0);
                    foreach(int type in new[]{8,14}){
                        p=SpawnForPanel(new BirthPlan{Name=type==8?"林山月":"沈闻雪",Roots=3,Type=type,Goal=1,
                            NatureIds=[World.HeartId("守信")]});
                        p.Values=Enumerable.Repeat(50,8).ToArray();
                        p.Stones=3;p.Bag.Pills=6;
                        p.Bag.Sheets=7;p.Bag.Ink=2;
                        p.Bag.AddPaper(Design.Fire,0,0,4);p.Bag.AddPaper(Design.Spring,1,1,6);
                        p.Bag.Drawings[(int)Design.Shield]=1;world.GiveSword(p);
                    }
                    var author=SpawnForPanel(new BirthPlan{Name="顾清和",Roots=1});
                    world.Promote(author,true);
                    Expect(world.Awaken(author,true),"current public technique");
                    foreach(var owner in world.People.Take(2)){
                        Expect(world.GiveTreasure(owner,"scroll."+world.Laws[^1].Id),"current manuscript in pouch");
                        world.RefreshOffers(owner);
                    }
                    Select(1);toastLife=0;savedState=Storage.Hash(world);break;
                case 2:Expect(part==0,"closed on selection");Snapshot("closed");Click(1024,839);break;
                case 3:{
                    Expect(part==9&&pouchRows.Count==12&&pouchGroup==0,"open complete mixed inventory");
                    Snapshot("careful");
                    Expect(pouchRows.Count<=PouchPerPage&&PouchPerPage==24,"all 12 stacks visible together");
                    Click(1362,453);break;
                }
                case 5:Expect(index==0&&pouchGroup==6&&pouchRows.Count==World.SupplyNames.Length&&
                        pouchRows.Select((row,i)=>row.Name==World.SupplyNames[i]&&row.Decision==world.SupplyStock(p,i)&&
                            PanelStamp.Find(row.Name,out var art)&&art.Kind==ItemKind.Supply&&art.Number==i).All(ok=>ok),
                        "material icons and available stock agree with the exchange");
                    Snapshot("materials");Click(1056,453);break;
                case 6:Expect(pouchRows.Count==1&&pouchRows[0].Decision.Offered==world.SalePills(p),"filtered pill quantity");Press(Key.Escape);break;
                case 7:Expect(part==0,"collapse on same person");Click(1024,839);break;
                case 8:Expect(part==9&&pouchGroup==0,"reopen starts at all goods");Select(2);break;
                case 9:Expect(part==0&&selected==2,"second person starts closed");Click(1024,839);break;
                case 10:
                    Expect(part==9&&world.SalePills(p)==2&&world.SalePills(world.Get(2)!)==3,
                        "both keep a full three-pill dose and differ only in surplus sales");
                    Expect(savedState==Storage.Hash(world),"reviewing inventory is read-only");
                    Snapshot("outgoing");Click(1172,ProfileTabsY+30);break;
                case 11:
                    Expect(part==2,"profile tabs still switch");Click(990,ProfileTabsY+30);break;
                case 12:
                    Expect(part==0&&savedState==Storage.Hash(world),"return closed and stable");
                    Select(1);
                    p.Bag.Gear.Add(new Gear{Id=++world.GearSeq,Kind=Design.Shield});
                    p.Bag.Copies.Add(new(){Law=p.Bag.Copies[0].Law,Source=2});
                    Expect(world.GiveTreasure(p,"scroll."+p.Bag.Copies[0].Law),"second copy from the same source");
                    world.RefreshOffers(p);savedState=Storage.Hash(world);break;
                case 13:Click(1024,839);break;
                case 14:Click(1305,454);break;
                case 15:
                    Expect(pouchRows.Count==2&&pouchRows[0].Decision.Count==2&&pouchRows[1].Copy?.Source==2&&
                        pouchRows.Sum(row=>row.Decision.Kept)==world.Appraise(p).Copies(p.Bag.Copies[0].Law,3).Kept,
                        "stack same scribe and preserve ownership and total kept");
                    Snapshot("copies");Click(1118,454);break;
                case 16:
                    Expect(pouchRows.Count(r=>r.Gear!=null)==p.Bag.Gear.Count&&pouchRows[1].Gear?.Kind==Design.Shield&&Storage.Hash(world)==savedState,
                        "equipped and spare pieces displayed once");
                    ClickBagSlot(1);probeStep=30;break;
                case 31:
                    Expect(pouchSelection?.Gear?.Kind==Design.Shield&&savedState==Storage.Hash(world),"select only the spare without wearing");
                    Click(1344,801);probeStep=16;break;
                case 17:
                    Expect(p.Shop.Pinned!=0&&p.Bag.Worn(GearSlot.Defense)?.Kind==Design.Shield,"wear spare directly");
                    toastLife=0;pointer=new(1072,516);break;
                case 18:Snapshot("equipped");Click(1241,405);break;
                case 19:
                    Expect(p.Shop.Pinned==0,"restore automatic gear selection");
                    Press(Key.Escape);break;
                case 20:
                    Expect(part==0&&selected==1&&following==1,"escape returns to the same person");
                    p.Stones=100;p.Bag.Hide=6;
                    Expect(world.EditNatures(p,[World.HeartId("慷慨"),World.HeartId("重情")])=="","改为慷慨、重情");
                    // Two origins, one intention for the whole kind. Each actual
                    // unit keeps a unique ID when the medicine window groups it.
                    for(int n=0;n<5;n++)(p.Bag.Medicines??=[]).Add(
                        new(++world.DrugSeq,Medicine.Stone,n<3?1:2,0,world.ActualCell(p),world.Tick));
                    Expect(world.ReserveMedicine(p,3),"续脉方留药");
                    OpenPouch(6);toastLife=0;pointer=new(998,516);savedState=Storage.Hash(world);break;
                case 21:{
                    var stone=world.MedicineStock(p,Medicine.Stone);
                    var hide=world.SupplyStock(p,1);
                    Expect(pouchRows.Any(r=>r.Drug==Medicine.Stone&&r.Decision==stone)&&
                        pouchRows.Any(r=>r.Name==World.SupplyNames[1]&&r.Decision==hide),"药材、百工材料与交易估量一致");
                    Expect(stone.Kept>=2&&stone.ForGift>0&&hide.ForGift>0&&hide.Offered>0&&
                        pouchRows.All(r=>r.Decision.Count==r.Decision.Kept+r.Decision.Offered+r.Decision.ForGift),
                        $"自留、愿售、留赠不重算，石髓花 {StockIntent(stone)}，兽皮 {StockIntent(hide)}");
                    Snapshot("gift-stock");ClickBagSlot(0);probeStep=31;break;
                }
                case 32:Click(1344,801);pointer=new(505,288);probeStep=21;break;
                case 22:{
                    if(!hintLayer.Visible&&Time.GetTicksMsec()-hintSince<1500){probeStep--;break;}
                    var stone=world.MedicineStock(p,Medicine.Stone);
                    Expect(view==Page.Medicine&&sub==2&&hintLayer.Visible&&hintTitle=="石髓花"&&
                        hintText.Contains(StockIntent(stone))&&hintText.Contains(stone.Reason),
                        "药匣分来源显示同类合计及留赠原因");
                    Expect(Storage.Hash(world)==savedState,"翻查留赠意向不改变库存、挂单和模拟");
                    Snapshot("gift-origin");Click(940,89);pointer=new(211,379);break;
                }
                case 23:{
                    if(!hintLayer.Visible&&Time.GetTicksMsec()-hintSince<1500){probeStep--;break;}
                    Expect(view==Page.Produce&&hintLayer.Visible&&hintTitle=="兽皮"&&
                        hintText.Contains(StockIntent(world.SupplyStock(p,1)))&&Storage.Hash(world)==savedState,
                        "山野物产列出留赠意向与他人挂单，查看不改变模拟");
                    Snapshot("gift-produce");Press(Key.Escape);
                    Expect(world.EditNatures(p,[World.HeartId("吝啬")])=="","同一人改为吝啬，保留行囊与药方");
                    OpenPouch(6);toastLife=0;pointer=new(998,516);savedState=Storage.Hash(world);break;
                }
                case 24:
                    Expect(pouchRows.Any(r=>r.Name==World.SupplyNames[1]&&r.Decision.Count==6&&r.Decision.ForGift==0)&&
                        Storage.Hash(world)==savedState,"同一批兽皮随心性改变态度，查看不改模拟");
                    Snapshot("reserved-stock");
                    Array.Fill(p.Bag.Drawings,1L);
                    p.Bag.Ink=9876543210;
                    world.RefreshOffers(p);OpenPouch();pointer=new(380,490);
                    savedState=Storage.Hash(world);break;
                case 25:{
                    Expect(pouchRows.Count>PouchPerPage&&SlotNumber(9876543210)=="98.7亿"&&SlotNumber(123456)=="123456","multipage inventory and compact quantity");
                    Snapshot("full");
                    float before=zoom;
                    void Wheel(MouseButton direction){
                        Vector2 at=new(1130,620);
                        GetViewport().PushInput(new InputEventMouseButton{
                            Position=at,GlobalPosition=at,Pressed=true,ButtonIndex=direction},true);
                    }
                    Wheel(MouseButton.WheelDown);
                    Expect(index==1&&zoom==before&&following==1,"pouch wheel pages down without zooming");
                    Wheel(MouseButton.WheelUp);
                    Expect(index==0&&zoom==before&&following==1,"pouch wheel pages up without dropping follow");
                    Click(1276,846);break;
                }
                case 26:
                    Expect(index==1&&Storage.Hash(world)==savedState,"second page without changing inventory");
                    Snapshot("second");Click(1362,453);break;
                case 27:
                    Expect(index==0&&pouchRows.Any(r=>r.Name=="灵墨"&&r.Decision.Count==9876543210),"full quantity remains available");
                    Snapshot("large");
                    GD.Print("POUCH COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("POUCH FAILED ",e);running=false;GetTree().Quit(2);}
    }
}

