using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    byte[]? overviewLoadout;
    World? overviewSavedWorld;
    byte[] OverviewLoadoutPixels(){
        using var image=GetViewport().GetTexture().GetImage();
        float scale=Math.Min(image.GetWidth()/1440f,image.GetHeight()/900f);
        int x=(int)(image.GetWidth()*.5f+(DetailX-720)*scale);
        int y=(int)(image.GetHeight()*.5f+(693-450)*scale);
        using var loadout=image.GetRegion(new Rect2I(x,y,(int)(DetailWidth*scale),(int)(121*scale)));
        return loadout.GetData();
    }
    void ProfileOverviewTest(){
        if(++captureFrame%6!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,192,192)]);
                    var p=SpawnForPanel(new BirthPlan{Name="沈知微",Type=5});
                    p.Bag.Gear.Clear();p.Voice=null;
                    var pos=world.Where(p);
                    EnterWorld();Speed(0);zoom=1.8f;camera=new((float)pos.X,(float)pos.Y);toastLife=0;
                    savedState=Storage.Hash(world);break;
                }
                case 2:{
                    var foot=rendered.Single(entry=>entry.id==1).v;
                    var target=foot-Vector2.Down*(PersonSize*12);
                    Expect(ActorAt(target)==1,"map actor can be picked");
                    Click(target.X,target.Y);break;
                }
                case 3:{
                    Expect(Inspecting&&part==0&&selected==1,"map click opens the overview");
                    Expect(Storage.Hash(world)==savedState,"reading the overview preserves the world");
                    Snapshot("01-unaffiliated");
                    var p=SpawnForPanel(new BirthPlan{Name="闻人照水陆怀青岚",Type=0,NatureIds=[6,13,18]});
                    world.PlanPath(p,Discipline.Spirit);world.Promote(p,true);p.Stones=6000;
                    Expect(world.FoundSect(p),"found a sect on the generated map");
                    Expect(world.AcquireWear(p,Armory.Weapon(1,Armory.Staff),true)&&world.GrantSet(p,1),"ten worn items and a spare weapon");
                    foreach(var kind in new[]{Design.WindNail,Design.TwinFish})
                        Expect(world.GiveTreasure(p,$"gear.{(int)kind}.1.3")&&world.Wear(p,p.Bag.Gear.Last()),"wear a relic "+kind);
                    p.Voice=new(world.Tick,"这山中夜来有风，旧松过雨又新青。明日且与门中诸人细商，先将库中的灵材数清，再请几位同门各陈所见。我也要常记今日所思，免得一时意快便忘记了初时所愿。");
                    Select(p.Id);pointer=new(1425,85);toastLife=0;savedState=Storage.Hash(world);break;
                }
                case 4:{
                    Expect(Inspecting&&part==0&&selected==2&&quoteRows.Length==2&&quoteClipped,"member overview fits a long current thought");
                    Snapshot("02-full-loadout");overviewLoadout=OverviewLoadoutPixels();
                    var p=world.Get(2)!;
                    var spare=p.Bag.AttireItems!.Single(g=>!g.Equipped&&g.Info.Slot==BodySlot.Weapon);
                    Expect(world.ApplyCare(p,spare,world.QuoteCare(p,spare,CareAction.Recycle),out _),"recycle a spare weapon from the fixture");
                    savedState=Storage.Hash(world);break;
                }
                case 5:
                    Expect(overviewLoadout!.SequenceEqual(OverviewLoadoutPixels()),"carried spares do not alter the overview");
                    Click(1170,394);break;
                case 6:
                    Expect(Inspecting&&part==0&&selected==2&&Storage.Hash(world)==savedState,"identity has no sect management shortcut");
                    probeStep=7;
                    Click(1130,839);break;
                case 8:{
                    Expect(view==Page.Armory,"overview still opens equipment details");
                    var p=world.Get(2)!;
                    Expect(world.ChangeWear(p,p.Wearing(BodySlot.Weapon)!),"unequip the current weapon");
                    Press(Key.Escape);break;
                }
                case 9:
                    Expect(Inspecting&&part==0&&world.Get(2)!.Wearing(BodySlot.Weapon)==null,"return to the updated overview");
                    Expect(!overviewLoadout!.SequenceEqual(OverviewLoadoutPixels()),"unequipping changes the rendered loadout");
                    Snapshot("03-weapon-unequipped");Click(1110,624);break;
                case 10:
                    Expect(view==Page.Sea,"current thought opens the sea of mind");
                    Press(Key.Escape);break;
                case 11:
                    overviewSavedWorld=world;savedState=Storage.Hash(world);Press(Key.F5);break;
                case 12:
                    if(writingSlot){probeStep--;break;}
                    Expect(File.Exists(PathFor("quick")),"save the current equipped state");
                    Press(Key.F9);break;
                case 13:
                    Expect(view==Page.Confirm,"confirm reloading the current save");
                    Click(920,535);break;
                case 14:
                    Expect(view==Page.Game&&world!=overviewSavedWorld&&Storage.Hash(world)==savedState&&world.Get(2)!.Wearing(BodySlot.Weapon)==null,
                        "reload preserves the selected loadout and world state");
                    overviewSavedWorld=null;
                    pausedAt=world.Tick;Speed(1);break;
                case 15:{
                    if(world.Tick==pausedAt){probeStep--;break;}
                    Expect(world.Tick>pausedAt,"the reloaded world continues at normal speed");
                    Speed(0);
                    var traveler=world.SpawnOnLand(1,new BirthPlan{Name="陆行舟"});
                    Expect(world.Send(traveler,world.LandSpot(),true)&&traveler.OwnJourney,"traveler sets out on the generated map");
                    Select(traveler.Id);pointer=new(1425,85);toastLife=0;savedState=Storage.Hash(world);break;
                }
                case 16:{
                    Expect(Inspecting&&part==0&&world.Get(selected) is {OwnJourney:true}&&Storage.Hash(world)==savedState,
                        "the overview leaves the traveler's journey intact");
                    Snapshot("04-travelling");
                    var p=world.Get(2)!;
                    p.Act=Work.Retreat;p.Since=world.Tick;p.Until=world.Tick+World.Year;p.Why="闭关冲击下一境界";
                    Select(p.Id);savedState=Storage.Hash(world);break;
                }
                case 17:
                    Expect(Inspecting&&part==0&&world.Get(selected) is {Act:Work.Retreat}&&Storage.Hash(world)==savedState,
                        "the overview leaves the ongoing retreat intact");
                    Snapshot("05-retreat");
                    GD.Print("PROFILE OVERVIEW COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("PROFILE OVERVIEW FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
