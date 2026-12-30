using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void ArmoryTest(){
        if(++captureFrame%5!=0)return;
        try{
            Actor Person()=>world.Get(selected)!;
            switch(++probeStep){
                case 1:{
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,128,128)]);
                    EnterWorld();Speed(0);zoom=4;
                    var p=SpawnForPanel(new BirthPlan{Name="齐念舟"});
                    world.PlanPath(p,Discipline.Spirit);world.Promote(p,true);p.Stones=64;
                    p.Facing=Facing.SouthWest;
                    Select(p.Id);toastLife=0;break;
                }
                case 2:Snapshot("entry");Click(1130,839);break;
                case 3:Expect(view==Page.Armory&&wearRank==1,"profile opens weapon catalogue");
                    Snapshot("weapons");Click(1220,500);break;
                case 4:Expect(Person().Stones==4&&Person().Wearing(BodySlot.Weapon)?.Info.Style==Armory.Staff,"purchase and equip");
                    Press(Key.Escape);break;
                case 5:Snapshot("sword");Press(Key.F7);break;
                case 6:Click(1288,152);break;
                case 7:Expect(wearRank==4,"inspect higher realm");Snapshot("locked");Click(930,152);break;
                case 8:Click(171,294);break;
                case 9:Click(1288,198);break;
                case 10:Expect(wearSlot==BodySlot.Shirt&&wearFocus==Affinity.Life,"choose shirt and longevity");
                    Snapshot("life");Click(1310,301);break;
                case 11:Expect(Person().Benefits.Months>0&&Person().Wearing(BodySlot.Shirt)!=null,"gift one piece");
                    Click(723,70);break;
                case 12:Expect(wearView==WearView.Sets,"open myth set");Click(1184,200);break;
                case 13:Expect(Person().Bag.AttireItems is {Count:12} bag&&bag.Count(w=>w.Equipped)==10,
                    "equip ten and keep both old pieces");
                    Snapshot("myth");Click(867,72);break;
                case 14:Expect(wearView==WearView.Owned,"view physical inventory");Snapshot("bag");Click(661,362);break;
                case 15:Expect(index==0&&wearList.Count==12&&selectedWear==wearList[11].Id,"all twelve pieces fit and the last serial can be selected");Click(254,191);break;
                case 16:Expect(Person().Wearing(BodySlot.Weapon)==null,"unequip weapon");Press(Key.Escape);break;
                case 17:Snapshot("no-weapon");Press(Key.F7);break;
                case 18:Click(727,73);break;
                case 19:Click(1255,300);break;
                case 20:Expect(Person().Wearing(BodySlot.Weapon)?.Info.Myth==true&&world.WearSeq==12,"restore existing staff without duplicate");
                    Press(Key.Escape);break;
                case 21:Snapshot("staff");savedState=Storage.Hash(world);Press(Key.F5);Load("quick");Speed(0);Select(1);zoom=4;break;
                case 22:Expect(Storage.Hash(world)==savedState&&Person().Wearing(BodySlot.Weapon)?.Info.Myth==true,"quick save and restore all slots");
                    Press(Key.F7);break;
                case 23:fields[0].Text="开天";fields[0].EmitSignal(LineEdit.SignalName.TextChanged,"开天");break;
                case 24:Expect(wearResults.Length==10,"search myth by set");Snapshot("search");Press(Key.Escape);break;
                case 25:for(int i=1;i<4;i++)world.Promote(Person(),true);
                    Person().Facing=Facing.North;Press(Key.F7);break;
                case 26:Click(737,77);break;
                case 27:Click(1196,196);break;
                case 28:Expect(Person().Wearing(BodySlot.Weapon)?.Info.Rank==1&&Person().Wearing(BodySlot.Shirt)?.Info.Rank==4,"final realm keeps the staff");
                    Snapshot("myth5");Press(Key.Escape);break;
                case 29:Snapshot("axe");Press(Key.F3);break;
                case 30:ClickGroup("穿戴装备");break;
                case 31:Snapshot("settings");Press(Key.Escape);break;
                case 32:{
                    // An isolated formation to check silhouettes using the normal depth-sorted map.
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,128,128)]);
                    EnterWorld();Speed(0);zoom=3.5f;toastLife=0;
                    var origin=SpawnForPanel();
                    camera=new((float)origin.X+190,(float)origin.Y);
                    for(int i=0;i<10;i++){
                        var p=i==0?origin:SpawnForPanel();
                        p.X=p.FromX=p.ToX=camera.X+(i%5-2)*61;
                        p.Y=p.FromY=p.ToY=camera.Y+(-12+62*(i/5));
                        p.Facing=(Facing)(i%8);
                        int style=i%Armory.WeaponCount;
                        world.PlanPath(p,style==Armory.Staff?Discipline.Spirit:Discipline.Body);world.Promote(p,true);
                        world.AcquireWear(p,Armory.Weapon(1,style),true);
                    }
                    break;
                }
                case 33:Snapshot("forms");break;
                case 34:Snapshot("back");break;
                case 35:Snapshot("motion");Open(Page.Game);Load("sample");Speed(0);break;
                case 36:{
                    var wearer=world.People.First(a=>a.Wearing(BodySlot.Weapon)!=null);
                    GD.Print("SAMPLE WEARER ",wearer.Name," ",wearer.Wearing(BodySlot.Weapon)!.Info.Name);
                    Select(wearer.Id);toastLife=0;Press(Key.F7);break;
                }
                case 37:Click(871,74);break;
                case 38:Expect(wearView==WearView.Owned&&world.Tick==450*World.Year,"sample loadout in packaged world");
                    Snapshot("sample");Click(146,214);break;
                case 39:Expect(oneSlot&&wearList.Count>0&&wearList.All(i=>i.Info.Slot==BodySlot.Weapon),"filter owned equipment by slot");
                    Snapshot("filtered");GD.Print("ARMORY COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ARMORY FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void BackSheet(bool moving){
        EnsureWardrobe();
        floor.Visible=false;
        Fill(0,0,1440,900,dark);
        T(54,60,moving?"背负武器  ·  行止":"背负武器  ·  八向",34,gold,-1,0,true);
        T(1380,56,"问仙   /   五境穿戴装备",18,silver,480,2);
        string[] names=["北","东北","东","东南","南","西南","西","西北"];
        int[] people=moving?[3,7,8,9,10]:[1,2,4,5,6];
        YoungPose[] acts=[YoungPose.Stand,YoungPose.Sit,YoungPose.Sword,YoungPose.Boat,YoungPose.Stand];
        string[] labels=["行走","打坐","御剑","乘舟","站立"];
        for(int n=0;n<5;n++)Fill(32,124+152*n,1376,149,n%2==0?new Color("ccd5bd"):new Color("e6e3c9"));
        batch.Begin(GetCanvasItem(),art.Atlas);
        for(int i=0;i<8;i++){
            int x=252+150*i;
            T(x,108,names[i],19,white,112,1);
            for(int n=0;n<5;n++){
                var p=world.Get(people[n])!;
                int y=257+n*152;
                if(i==0){
                    T(109,y-67,p.Wearing(BodySlot.Weapon)!.Info.Name,20,ink,142,1,true);
                    T(109,y-36,moving?labels[n]:"站立",16,mute,144,1);
                }
                DressActor(p,new(x,y),3.25f,(Facing)i,moving?acts[n]:YoungPose.Stand,moving&&n==0?i%4:-1);
            }
        }
        batch.Flush();
    }
}
