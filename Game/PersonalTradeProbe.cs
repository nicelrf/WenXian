using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    byte[]? beforeRefining;
    void PersonalTradeTest(){
        if(++captureFrame%5!=0)return;
        try{
            var seller=world.Get(1)!;var buyer=world.Get(2)!;
            switch(++probeStep){
                case 1:
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["artisanRate"]=0,["sectChance"]=0},
                        maps:[Region.Generate(418,0,96,96)]);
                    EnterWorld();Speed(0);
                    seller=world.SpawnOnLand(0,new BirthPlan{Name="顾清河",Roots=1});
                    buyer=world.SpawnOnLand(0,new BirthPlan{Name="林山月",Roots=1});
                    world.PlanPath(seller,Discipline.Spell);world.Promote(seller,true);
                    Expect(world.Awaken(seller,true),"seller writes a current public technique");
                    seller.Bag.Sheets=seller.Bag.Ink=1;
                    seller.Stones=260;buyer.Stones=1000;
                    Select(seller.Id);Press(Key.T);toastLife=0;break;
                case 2:Snapshot("treasury");Click(836,738);break;
                case 3:
                    Expect(seller.Bag.Pills==1&&seller.Stones==10&&view==Page.Treasury,"buy one pill into bag without refining");
                    Press(Key.Escape);Select(seller.Id);toastLife=0;break;
                case 4:Click(1024,839);break;
                case 5:Expect(part==9,"open inventory");Click(1305,454);break;
                case 6:Expect(pouchGroup==5&&pouchRows.Count==0,"can write even without a copy");Click(1340,405);break;
                case 7:Expect(copyWriting,"write panel");Snapshot("write");Click(1326,518+68*seller.Arts.IndexOf(world.Laws[^1].Id));break;
                case 8:
                    Expect(seller.Bag.Copies.Count==1&&!copyWriting,"create one owned copy");toastLife=0;break;
                case 9:Snapshot("goods");Select(buyer.Id);break;
                case 10:Click(733,845);break;
                case 11:Expect(view==Page.Exchange,"footer opens trade");break;
                case 12:Expect(view==Page.Exchange,"market tab");Snapshot("market");Click(1152,750);break;
                case 13:Expect(buyer.Bag.Pills==1&&seller.Bag.Pills==0&&buyer.Stones==625,"single local sale and requote");Click(1152,750);break;
                case 14:
                    Expect(buyer.Bag.Copies.Count==1&&seller.Bag.Copies.Count==0&&buyer.Stones==250&&seller.Stones==760,"physical manuscript transfer and payment");
                    Press(Key.Escape);toastLife=0;break;
                case 15:Click(1024,839);probeStep=23;break;
                case 24:
                    Expect(part==9&&pouchRows[0].Group==1&&pouchRows[1].Copy!=null,"pills and manuscripts together");
                    beforeRefining=Storage.Encode(world);Snapshot("buyer");ClickBagSlot(0);break;
                case 25:Click(1340,801);break;
                case 26:
                    Expect(buyer.Refining&&buyer.Bag.Pills==0&&buyer.Stones==250,"consume own pill without second charge");
                    Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);break;
                case 27:
                    Expect(Storage.Hash(world)==savedState&&buyer.Refining,"reload private payments and pending retreat");
                    // Exercise normal reading independently of the autonomous
                    // action that follows a successful or failed retreat.
                    world=Storage.Decode(beforeRefining!,rules);beforeRefining=null;
                    EnterWorld();Speed(0);
                    buyer=world.Get(2)!;
                    world.PlanPath(buyer,Discipline.Spell);world.Promote(buyer,true);
                    Expect(World.OpenShop(buyer)&&world.CanStudy(buyer,world.Laws[buyer.Bag.Copies[0].Law]),"eligible idle reader");
                    Select(buyer.Id,true);OpenPouch(5);break;
                case 28:
                    Expect(pouchRows.Count>0&&pouchRows[0].Copy!=null,"the purchased scroll is still in its owner's bag");
                    ClickBagSlot(0);break;
                case 29:
                    Expect(part==PouchBookPart,"open the purchased physical copy");Snapshot("read");Click(1040,828);break;
                case 30:
                    Expect(buyer.Bag.Copies.Count==0&&buyer.Studies?.Count==1,"ordinary study consumes exactly the purchased copy");
                    probeStep=18;
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["artisanRate"]=0,["sectChance"]=0},
                        maps:[Region.Generate(418,0,96,96)]);
                    EnterWorld();Speed(0);
                    seller=world.SpawnOnLand(0,new BirthPlan{Name="顾清河",Roots=1});
                    buyer=world.SpawnOnLand(0,new BirthPlan{Name="林山月",Roots=16});
                    world.PlanPath(buyer,Discipline.Spell);world.Promote(buyer,true);
                    buyer.Stones=1500;seller.Stones=500;
                    Expect(world.GiveTreasure(seller,World.BookOf(SecretArt.Marsh).Key),"put an unusable manual up for sale");
                    Select(buyer.Id);toastLife=0;break;
                case 19:Click(733,845);break;
                case 20:
                    Expect(view==Page.Exchange&&marketLines.Count>0&&marketLines[0].Item is {IsManual:true,Wanted:true,Price:375},
                        "compatible reader sees a manual at the local market");
                    Snapshot("manual-local");Click(1152,750);break;
                case 21:
                    Expect(seller.Bag.CopiesOf(SecretArt.Marsh)==0&&buyer.Bag.CopiesOf(SecretArt.Marsh)==1&&
                        seller.Stones==875&&buyer.Stones==1125&&buyer.Reading(SecretArt.Marsh)==null,"local manual purchase transfers a single unread volume and payment");
                    world.Advance(World.Month);
                    Expect(buyer.Reading(SecretArt.Marsh)!=null,"local buyer starts a new course");
                    GD.Print("PERSONAL COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("PERSONAL FAILED ",e);running=false;GetTree().Quit(2);}
    }
}

