using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void CraftTest(){
        if(++captureFrame%5!=0)return;
        try{
            Actor Maker()=>world.Get(1)!;
            switch(++probeStep){
                case 1:{
                    world=new World(418,0,rules,new(rules.Default){
                        ["artisanRate"]=0,["learnTrade"]=100,["craftBase"]=100,["craftMonths"]=1,
                        ["visitors"]=0,["findWear"]=0,["forgeWear"]=0,["shopChance"]=0,["sectChance"]=0
                    },maps:[Region.Generate(418,0,128,128)]);
                    EnterWorld();Speed(0);
                    var p=world.SpawnOnLand(0,new BirthPlan{Name="林问川"});
                    var b=world.SpawnOnLand(0,new BirthPlan{Name="许怀玉"});
                    p.Act=Work.Meditate;p.Why="静坐修行，闲时兼修百工";p.Until=b.Until=World.Year*4;
                    world.SetVocation(b,Vocation.Forge);b.Shop.Next=World.Year*4;
                    world.Apprentice(b,p,true);
                    Select(1);toastLife=0;Press(Key.F7);break;
                }
                case 2:pointer=new(1268,302);break;
                case 3:Snapshot("forge");Click(1268,302);break;
                case 4:
                    Expect(Maker().Shop is {Entry:CraftEntry.Teacher,WearOrder:0}&&world.WearSeq==0,"assign crown without an instant output");
                    Snapshot("assigned");Click(428,827);break;
                case 5:
                    Expect(Inspecting&&part==8&&kitView==KitPage.Workbench,"equipment opens the personal workshop");
                    world.Advance(World.Month);
                    Expect(Maker().Shop.Forge.Batch?.Done==1&&Maker().Shop.MissedPractice==1&&Maker().Xp==0&&
                        Maker().Bag.Ore==0&&Maker().Bag.Hide==0,"one shift and exact materials");break;
                case 6:Snapshot("bench");Click(1021,501);break;
                case 7:
                    world.Advance(World.Month);toastLife=0;
                    Expect(Maker().Shop.Paused&&Maker().Shop.Forge.Batch?.Done==1&&Maker().Xp>0,"stop for one month of real practice");
                    savedState=Storage.Hash(world);Press(Key.F5);Load("quick");Speed(0);Select(1);OpenKit(KitPage.Workbench);toastLife=0;break;
                case 8:
                    Expect(savedState==Storage.Hash(world)&&Maker().Shop.Forge.Batch?.Done==1,"reload paid work in progress");
                    Snapshot("paused");Click(1176,501);break;
                case 9:
                    world.Advance(World.Month);toastLife=0;
                    Expect(Maker().Wearing(BodySlot.Crown) is {Source:WearSource.Crafted,Id:1}&&world.WearSeq==1,"resume and forge one crown");
                    Click(DetailX+262,DetailY+44);break;
                case 10:Expect(kitView==KitPage.Designs,"inspect designs");Snapshot("designs");Click(DetailX+152,DetailY+44);break;
                case 11:Click(1341,763);break;
                case 12:Expect(view==Page.Armory,"return to equipment from bench");Click(871,75);break;
                case 13:Snapshot("finished");Click(1295,694);break;
                case 14:Expect(!wearList.Single().Equipped,"remove crown before gifting");Click(1295,746);break;
                case 15:Expect(giftChoices.Length==1&&presenting?.Id==1,"choose local recipient");Snapshot("recipients");
                    fields[0].Text="师父";fields[0].EmitSignal(LineEdit.SignalName.TextChanged,"师父");break;
                case 16:Expect(giftChoices.Length==1&&giftFilter=="师父","find by relationship");Click(1192,321);break;
                case 17:Expect(view==Page.Confirm,"confirm exact gift");Click(929,535);break;
                case 18:
                    Expect(view==Page.Armory&&presenting==null&&wearList.Count==0&&Maker().Bag.AttireItems!.Count==0&&
                        world.Get(2)!.Wearing(BodySlot.Crown) is {Id:1,FirstOwner:1}&&world.WearSeq==1,"physical gift moved to new owner");
                    Snapshot("sent");Select(2);Press(Key.F7);break;
                case 19:Click(871,75);pointer=new(706,302);break;
                case 20:Snapshot("received");Press(Key.Escape);Press(Key.F3);break;
                case 21:ClickGroup("器符与百工");break;
                case 22:Snapshot("settings");Press(Key.Escape);Open(Page.Game);selected=following=0;Load("sample");Speed(0);break;
                case 23:{
                    var maker=world.People.Where(a=>a.Shop.Forge.Batch!=null&&a.Shop.Entry is CraftEntry.Meeting or CraftEntry.Teacher or CraftEntry.Drawing)
                        .OrderByDescending(a=>a.Shop.Forge.Batch!.WearKey.HasValue).First();
                    Select(maker.Id);OpenKit(KitPage.Workbench);toastLife=0;
                    Expect(world.Tick==450*World.Year&&maker.Shop.Forge.Batch!=null,"sample contains natural career and unfinished forging");
                    GD.Print("EXAMPLE ",maker.Name," ",world.TradeOrigin(maker));break;
                }
                case 24:Snapshot("sample");GD.Print("CRAFT COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("CRAFT FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
