using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    void ClickHome(int index)=>Click(HomeX(index,live),765);
    // Two launches with the same --capture verify the real save-and-quit path.
    void TitleTest(){
        if(++captureFrame%4!=0)return;
        try{
            bool restore=command=="title-restore";
            string expected=System.IO.Path.Combine(saveRoot,"expected-exit.txt");
            switch(++probeStep){
                case 1:
                    Expect(view==Page.Home&&!live&&hits.Count==5&&used==0,"clean launch");
                    Snapshot("title");ClickHome(1);break;
                case 2:
                    Expect(view==Page.Saves&&!live,"open player saves");
                    if(restore){Snapshot("saves");Click(905,624);probeStep=30;}
                    else Press(Key.Escape);
                    break;
                case 3:Expect(view==Page.Home,"return from saves");ClickHome(4);break;
                case 4:Expect(view==Page.Confirm,"confirm exit before playing");Press(Key.Escape);break;
                case 5:ClickHome(0);break;
                case 6:Expect(view==Page.Create,"create from title");Snapshot("creation");Click(247,817);break;
                case 7:Expect(view==Page.WorldSeed,"edit seed inside creation");Snapshot("seed");Click(918,425);break;
                case 8:Expect(int.TryParse(seedDraft,out int n)&&n>0,"random seed");Press(Key.Escape);break;
                case 9:Expect(view==Page.Create&&seed==418&&drafts[0].Seed==418,"cancel retains terrain");Click(247,817);break;
                case 10:fields[0].Text="0";fields[0].EmitSignal(LineEdit.SignalName.TextChanged,"0");Click(889,570);break;
                case 11:
                    Expect(view==Page.WorldSeed&&seed==418,"reject invalid seed");
                    fields[0].Text="6234";fields[0].EmitSignal(LineEdit.SignalName.TextChanged,"6234");Click(889,570);break;
                case 12:
                    Expect(view==Page.Create&&seed==6234&&drafts.Count==3&&drafts.Select((m,i)=>m.Seed==6234+104729*i).All(ok=>ok),
                        "custom seed regenerates all maps");
                    Click(305,760);break;
                case 13:
                    Expect(view==Page.Game&&world.Seed==6234&&speed==0,"enter generated world");
                    world.Advance(75);savedState=Storage.Hash(world);Click(879,53);probeStep=40;break;
                case 41:Expect(barMenu,"file menu opens");Click(790,260);probeStep=13;break;
                case 14:
                    Expect(view==Page.Home&&live&&hits.Count==6,"resume and save available while paused");
                    Snapshot("paused");ClickHome(4);break;
                case 15:Expect(view==Page.Help,"open guide from paused title");Press(Key.Escape);break;
                case 16:Expect(view==Page.Home,"return from guide without resuming");ClickHome(2);break;
                case 17:Expect(view==Page.Saves&&live,"open saves from paused title");Press(Key.Escape);break;
                case 18:Expect(view==Page.Home,"return from saves without resuming");ClickHome(0);break;
                case 19:Expect(view==Page.Game&&Storage.Hash(world)==savedState,"return to same world");Click(879,53);probeStep=41;break;
                case 42:Click(790,260);probeStep=19;break;
                case 20:ClickHome(5);break;
                case 21:Expect(view==Page.Confirm,"confirm save on exit");Snapshot("exit");Press(Key.Escape);break;
                case 22:Expect(view==Page.Home&&Storage.Hash(world)==savedState,"cancel exit safely");ClickHome(5);break;
                case 23:File.WriteAllText(expected,savedState);Click(918,534);break;
                case 24:throw new Exception("game remained open after save and quit");
                case 31:
                    Expect(view==Page.Game&&speed==0&&Storage.Hash(world)==File.ReadAllText(expected),"exact exit save after restart");
                    world.Advance(75);Expect(world.Tick==150,"resume after restart");
                    GD.Print("TITLE COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("TITLE FAILED ",e);running=false;GetTree().Quit(2);}
    }

    // Functional checks for the new controls. Keep the same input path at
    // multiple physical resolutions, including letterboxed window sizes.
    void FolioTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:
                    Expect(body.HasChar('仙')&&serif.HasChar('山')&&brushScript.HasChar('问')&&sunrise.GetWidth()>1000,"bundled fonts and painting");
                    Expect(view==Page.Home&&hits.Count==5&&used==0,"player menu only, no test shortcuts or input fields");
                    Snapshot("cover");ClickHome(3);break;
                case 2:Expect(view==Page.Help,"open guide");Click(229,577);break;
                case 3:Expect(helpSection==3,"combat chapter");Snapshot("guide");Press(Key.Escape);break;
                case 4:{
                    Expect(view==Page.Home,"return to title");
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,192,192)]);
                    var founder=SpawnForPanel();
                    world.PlanPath(founder,Discipline.Spirit);world.Promote(founder,true);founder.Stones=6000;
                    Expect(world.FoundSect(founder),"found a new sect on generated terrain");
                    EnterWorld();Speed(0);break;
                }
                case 5:
                    Expect(view==Page.Game&&speed==0,"paused generated world");
                    savedState=Storage.Hash(world);
                    toastLife=0;pointer=new(990,490);break;
                case 6:Expect(littleHud&&!barMenu,"map opens without tools");Snapshot("world");Press(Key.F2);break;
                case 7:
                    Expect(AtlasShown&&Storage.Hash(world)==savedState,"F2 reveals tools, same world");
                    Snapshot("tools");Click(43,155);break;
                case 8:Expect(showQi,"toggle aura");Click(386,154);break;
                case 9:Expect(!showQi&&!showResources&&!density,"clear layers");Click(755,52);break;
                case 10:Expect(littleHud,"fold tools by name");Snapshot("quiet");Click(879,53);probeStep=60;break;
                case 61:Expect(barMenu,"file menu");Click(770,130);break;
                case 62:Expect(view==Page.Books,"collection");Press(Key.Escape);break;
                case 63:Click(879,53);break;
                case 64:Click(770,170);break;
                case 65:Expect(view==Page.Saves,"save slots");Press(Key.Escape);break;
                case 66:Click(879,53);break;
                case 67:Click(770,213);break;
                case 68:Expect(view==Page.Help,"guide");Press(Key.Escape);break;
                case 69:Click(262,844);break;
                case 70:Expect(view==Page.Sects&&world.Sects.Count>0,"sect directory");Snapshot("sects");Click(401,284);break;
                case 71:Expect(view==Page.Compound,"sect name opens compound");Press(Key.Escape);break;
                case 72:Expect(view==Page.Sects,"return to sect directory");Press(Key.Escape);break;
                case 73:Click(112,844);probeStep=10;break;
                case 11:Expect(view==Page.Roster,"bottom roster");Press(Key.Escape);break;
                case 12:Click(403,844);break;
                case 13:Expect(view==Page.Library,"bottom library");Press(Key.Escape);break;
                case 14:Click(847,844);break;
                case 15:Expect(view==Page.Treasury,"open treasury");Click(800,101);break;
                case 16:
                    Expect(shelf.Length>0&&shelf.All(t=>t.Category=="符箓"),"stock category");
                    Snapshot("shelf");Click(800,101);break;
                case 17:Expect(treasureFilter==""&&shelf.Length==world.Catalogue().Count,"clear stock category");Press(Key.Escape);break;
                case 18:{
                    Expect(Storage.Hash(world)==savedState,"navigation and filtering are read only");
                    var subject=SpawnForPanel();
                    world.PlanPath(subject,Discipline.Body);world.Promote(subject,true);
                    var piece=Armory.Weapon(1,2);
                    Expect(world.AcquireWear(subject,piece,true),"equip comparison fixture");
                    Select(subject.Id);savedState=Storage.Hash(world);toastLife=0;
                    Press(Key.F7);break;
                }
                case 19:
                    Expect(view==Page.Armory&&wearSlot==BodySlot.Weapon,"weapon catalogue");pointer=new(847,356);break;
                case 20:
                    Snapshot("compare");
                    Expect(Storage.Hash(world)==savedState,"preview leaves loadout untouched");
                    Press(Key.Escape);break;
                case 21:pointer=new(560,458);break;
                case 22:
                    Expect(littleHud&&Inspecting,"keep inspector in quiet mode");
                    Snapshot("person");Press(Key.F1);break;
                case 23:Expect(view==Page.Help&&helpSection==0,"open guide over map");Press(Key.Escape);break;
                case 24:
                    Expect(Inspecting&&view==Page.Game&&Storage.Hash(world)==savedState,"same person after closing guide");
                    Press(Key.F5);break;
                case 25:Press(Key.F9);break;
                case 26:Click(920,534);break;
                case 27:
                    Expect(view==Page.Game&&Storage.Hash(world)==savedState,"restore post-navigation save");
                    var second=Storage.Decode(Storage.Encode(world),rules);
                    second.Advance(75);world.Advance(75);
                    Expect(Storage.Hash(world)==Storage.Hash(second),"identical continuation after 75 ticks");
                    GD.Print("FOLIO COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("FOLIO FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
