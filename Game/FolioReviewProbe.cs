using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    // Exercise the live panel renderers on a generated world. Only --capture
    // enters this sequence. No saved games or prepared terrain are loaded.
    void ReviewPanels(){
        if(++captureFrame%6!=0)return;
        try{
            if(probeStep>0)Snapshot($"{probeStep:00}-{view}");
            void Profile(int tab){Open(Page.Game);Select(1);part=tab;}
            switch(++probeStep){
                case 1:Open(Page.Help);break;
                case 2:Open(Page.Home);BeginCreation();break;
                case 3:StartVariants();break;
                case 4:{
                    ClearVariants();ClearDrafts();
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,192,192),Region.Generate(418,1,128,128)],greatWild:true);
                    var p=SpawnForPanel(new BirthPlan{Name="闻人照水陆怀青岚",Type=0,NatureIds=[6,13,18]});
                    world.PlanPath(p,Discipline.Spirit);world.Promote(p,true);p.Stones=6000;
                    Expect(world.FoundSect(p),"new court");
                    world.GrantSet(p,1);
                    world.Star(p);
                    for(int i=0;i<24;i++)SpawnForPanel();
                    EnterWorld();Speed(0);Press(Key.F2);break;
                }
                case 5:Open(Page.Places);break;
                case 6:OpenGeo();break;
                case 7:OpenGreatWild();break;
                case 8:Open(Page.Game);EditLand();break;
                case 9:Back();BeginBrush();break;
                case 10:CloseBrush();TogglePlacement();break;
                case 11:birth=new();Open(Page.Custom);break;
                case 12:Profile(0);Open(Page.Picture);break;
                case 13:Profile(3);break;
                case 14:Profile(7);break;
                case 15:Profile(8);break;
                case 16:Profile(9);break;
                case 17:Profile(0);Open(Page.Cultivation);break;
                case 18:Open(Page.School);break;
                case 19:OpenTeaching(world.Get(1)!);break;
                case 20:OpenWardrobe(world.Get(1)!);break;
                case 21:OpenArmory();break;
                case 22:OpenMedicine(world.Get(1));break;
                case 23:OpenProduce(world.Get(1));break;
                case 24:OpenField();break;
                case 25:Open(Page.Roster);break;
                case 26:Open(Page.Library);break;
                case 27:SeeLaw(world.Laws[0]);break;
                case 28:Open(Page.Sects);break;
                case 29:OpenSect(world.Sects.Values.First());break;
                case 30:case 31:case 32:case 33:case 34:AtHall(probeStep-29);break;
                case 35:OpenSectFlags(world.Sects.Values.First());break;
                case 36:OpenDynasty();break;
                case 37:OpenMeet(0);break;
                case 38:OpenDuels();break;
                case 39:OpenWars();break;
                case 40:OpenTreasury();break;
                case 41:Open(Page.Game);Press(Key.F5);Open(Page.Saves);break;
                case 42:Open(Page.Game);Press(Key.N);break;
                case 43:Open(Page.Game);SeeTraits();break;
                case 44:Open(Page.Game);OpenArchive();break;
                case 45:Open(Page.Game);Open(Page.Settings);ShowSettingsTab(SettingsTab.Music);break;
                case 46:Open(Page.Game);OpenTreasury();ToggleSupply();break;
                case 47:Profile(0);OpenKit(KitPage.Workbench);break;
                case 48:Profile(0);OpenPouch();break;
                case 49:Open(Page.Game);littleHud=false;compassOpen=true;break;
                case 50:Open(Page.Game);barMenu=true;break;
                case 51:barMenu=false;Profile(HeavenPart);OpenDivine(world.Get(1)!);break;
                case 52:case 53:case 54:DivineSection(probeStep-51);break;
                case 55:Profile(GrantPart);break;
                case 56:Click(1120,476);break;
                case 57:CloseStoneGift();OpenTreasury("材料");break;
                case 58:Click(176,266);break;
                case 59:ToggleSupply();break;
                default:GD.Print("FOLIO REVIEW COMPLETE");running=false;GetTree().Quit();return;
            }
            toastLife=0;pointer=new(1430,890);GD.Print("FOLIO ",probeStep," ",view);QueueRedraw();
        }catch(Exception e){GD.PrintErr("FOLIO REVIEW FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
