using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    int makerId,kitBalance,kitCount;
    void WorkshopTest(){
        if(++captureFrame%5!=0)return;
        try{
            var p=world.Get(makerId)!;
            switch(++probeStep){
                case 1:
                    world=new World(418,140,rules,maps:[Region.Generate(418,0,96,96)]);
                    EnterWorld();Speed(0);world.Advance(World.Year*18);
                    p=world.People.Where(a=>!a.Child&&!a.Moving&&a.Stones>=5&&a.Shop.Job==Vocation.Forge&&a.Shop.Sales>0)
                        .OrderByDescending(a=>a.Bag.Gear.Count(g=>g.Equipped)).ThenByDescending(a=>a.Bag.Gear.Count).First();
                    makerId=p.Id;Select(makerId);toastLife=0;
                    Expect(world.StrikeWithKit(p)!=null,"can activate weapon");savedState=Storage.Hash(world);
                    GD.Print("Workshop maker ",makerId," ",p.Name);break;
                case 2:Snapshot("profile");Click(1024,839);break;
                case 3:Expect(part==9&&pouchGroup==0,"one inventory");Snapshot("bag");Click(1118,454);break;
                case 4:Expect(pouchGroup==2&&pouchRows[0].Gear?.Equipped==true,"worn items come first");Snapshot("equipment");Press(Key.Escape);break;
                case 5:Expect(Inspecting&&part==0,"return to same profile");Click(1235,839);break;
                case 6:Expect(kitView==KitPage.Workbench&&part==8,"workshop");Snapshot("craft");Click(DetailX+262,DetailY+44);break;
                case 7:Expect(kitView==KitPage.Designs,"designs");Snapshot("patterns");Click(1280,846);break;
                case 8:Expect(index==1&&savedState==Storage.Hash(world),"browsing designs is read only");Press(Key.F4);break;
                case 9:Expect(view==Page.Exchange,"market");Snapshot("market");Press(Key.F4);break;
                case 10:Expect(part==8&&kitView==KitPage.Designs&&index==1,"return to designs");Click(1073,415);break;
                case 11:Click(1325,500);break;
                case 12:Expect(p.Shop.Job==Vocation.Scribe,"change profession");Click(DetailX+262,DetailY+44);break;
                case 13:Click(1350,509);break;
                case 14:Expect(p.Shop.Order==Design.Needle&&p.Shop.Job==Vocation.Forge,"direct next project");Press(Key.Escape);break;
                case 15:Click(1024,839);break;
                case 16:Expect(part==9,"return to bag");Click(1118,454);break;
                case 17:kitBalance=p.Stones;kitCount=Math.Min(p.Bag.Worn(GearSlot.Attack)!.Capacity,p.Bag.Worn(GearSlot.Attack)!.Charge+world.I("stoneCharge"));ClickBagSlot(0);probeStep=80;break;
                case 81:Click(1340,801);probeStep=17;break;
                case 18:
                    Expect(p.Stones==kitBalance-1&&p.Bag.Worn(GearSlot.Attack)?.Charge==kitCount,"pay one stone through recharge button");
                    Press(Key.T);toastLife=0;break;
                case 19:
                    Expect(view==Page.Treasury,"open heavenly catalogue");
                    fields[0].Text="玄龟盾";fields[0].EmitSignal(LineEdit.SignalName.TextChanged,"玄龟盾");break;
                case 20:
                    Expect(shelf.Length==5&&focusItem?.Key=="gear.2.0.0","one blueprint and four qi qualities");
                    Snapshot("treasury");kitCount=p.Bag.Gear.Count;Click(1040,746);break;
                case 21:
                    Expect(p.Bag.Gear.Count==kitCount+1&&p.Stones==kitBalance-4,"one delivery and debit");
                    Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);break;
                case 22:
                    Expect(savedState==Storage.Hash(world)&&p.Shop.Order==Design.Needle,"reload active order and purchase");
                    GD.Print("WORKSHOP COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("WORKSHOP FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
