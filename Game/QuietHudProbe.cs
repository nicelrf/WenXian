using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    // Run with an isolated --capture directory and --scenario=quiet-hud.
    void QuietHudTest(){
        if(++captureFrame%5!=0)return;
        try{
            void InactiveR(Page page){
                Expect(view==page,"open "+page);Press(Key.R);
                Expect(view==page,"R leaves "+page+" in place");
            }
            switch(++probeStep){
                case 1:{
                    var maps=Enumerable.Range(0,3).Select(i=>Region.Generate(418,i,128,128)).ToArray();
                    world=new World(418,0,rules,maps:maps);EnterWorld();Speed(0);toastLife=0;
                    break;
                }
                case 2:InactiveR(Page.Game);Click(1180,845);break;
                case 3:{
                    Expect(placing,"empty-world placement still works");Press(Key.Escape);
                    var actor=world.SpawnAt(0,world.Maps[0].FindLand(8192));
                    world.Star(actor);world.SeedHistoricalArt(actor);savedState=Storage.Hash(world);break;
                }
                case 4:
                    Expect(!placing&&!hits.Any(h=>h.r.HasPoint(new(1180,845))),"no lower-right chronicle hit area");
                    Snapshot("map");Click(1180,845);break;
                case 5:Expect(view==Page.Game,"old lower-right corner stays on the map");Click(112,122);break;
                case 6:Expect(view==Page.Field&&sub==1,"no empty personal tab without a selected actor");Snapshot("wildlands");Press(Key.Escape);break;
                case 7:Click(111,844);break;
                case 8:Expect(view==Page.Roster,"roster");Press(Key.Escape);break;
                case 9:Click(262,844);break;
                case 10:Expect(view==Page.Sects,"sects");Press(Key.Escape);break;
                case 11:Click(403,844);break;
                case 12:Expect(view==Page.Library,"library");Press(Key.Escape);break;
                case 13:Click(486,844);break;
                case 14:InactiveR(Page.Chronicle);Snapshot("chronicle");Press(Key.Escape);break;
                case 15:Click(616,844);break;
                case 16:Expect(view==Page.Wars,"wars");Press(Key.V);break;
                case 17:Click(847,844);break;
                case 18:Expect(view==Page.Treasury,"treasury");Press(Key.Escape);break;
                case 19:Press(Key.C);break;
                case 20:
                    InactiveR(Page.Books);Snapshot("favorites");Click(652,211);break;
                case 21:
                    Expect(view==Page.Books&&world.Get(1)!.Star&&Storage.Hash(world)==savedState,
                        "no jump from favorites or mutations during HUD navigation");Press(Key.Escape);break;
                case 22:{
                    world=new World(418,0,rules,new(rules.Default){
                        ["visitors"]=0,["insight"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,
                        ["risk"]=0,["concede"]=0,["raidKill"]=100,["feudKill"]=100,["disabilityRate"]=100,
                        ["mindPMalice"]=4,["harmChance"]=10,["raidRate"]=100,["fleePace"]=10,
                        ["mindPRevenge"]=4,["take"]=1,["stipend"]=0,["evadeWill"]=0
                    },[Region.Generate(418,0,96,96),Region.Generate(418,1,96,96)]);
                    EnterWorld();Speed(0);toastLife=0;
                    int site=world.LandSpot(1);
                    var a=world.Spawn(site,new BirthPlan{Name="蔺长川",Roots=1});
                    world.PlanPath(a,Discipline.Body);world.Promote(a,true);world.RefreshOffers(a);
                    var b=world.Spawn(site,new BirthPlan{Name="陆霜",Roots=1});
                    // Keep the defender in the fight until defeat. A voluntary retreat ends targeting.
                    world.PlanPath(b,Discipline.Body);world.Promote(b,true);
                    b.Until=World.Year*30;world.RefreshOffers(b);
                    // Either combatant can lose a legitimate duel. Protect neither and track both.
                    world.Star(a);world.Star(b);b.Stones=500;a.Until=1;world.Haunt(a,10,"实测");
                    Press(Key.Key5);break;
                }
                case 23:
                    if(world.Tick<2&&speed==5){probeStep--;break;}
                    Expect(view==Page.Game&&speed==5&&current==0&&selected==0&&world.Get(2)?.Encounter is {Guided:false},
                        "off-map raid on a favorite keeps 5x and does not switch worlds");
                    Snapshot("raid");Press(Key.Space);Press(Key.F5);savedState=Storage.Hash(world);Press(Key.F9);break;
                case 24:Expect(view==Page.Confirm,"confirm load");Click(930,534);break;
                case 25:
                    Expect(view==Page.Game&&Storage.Hash(world)==savedState&&world.Get(2) is {Star:true,Encounter:not null},
                        "favorite and encounter restored");Select(2);Press(Key.F6);break;
                case 26:Expect(view==Page.Duels&&duelDetail?.Ongoing==true,"F6 opens the live duel");Click(264,785);break;
                case 27:
                    Expect(view==Page.Game&&selected==2&&following==2&&current==1&&speed==0&&toastLife>0,
                        "manual watch opens paused on the defender");Snapshot("watch");Press(Key.Key5);
                    Expect(speed==5&&toastLife==0,"resuming clears manual watch hint");break;
                case 28:
                    if(speed==5&&world.Tick<250&&world.Chases==0){probeStep--;break;}
                    Expect(speed==5&&world.Chases==1&&world.DuelDeaths==1,
                        "pursuit and its outcome do not interrupt 5x on the current map");
                    Press(Key.Space);Press(Key.C);break;
                case 29:
                    Expect(view==Page.Books&&world.Books.Count==1&&world.Past.ContainsKey(world.Books[0].Id),"fallen favorite leaves one biography");
                    Click(492,211);probeStep=60;break;
                case 61:Expect(sub==2,"only the deceased");Click(450,285);probeStep=29;break;
                case 30:Expect(view==Page.Story&&storyId==world.Books.Single().Id,"read the fallen favorite’s biography");Snapshot("biography");
                    Press(Key.Escape);break;
                case 31:Press(Key.Escape);break;
                case 32:Press(Key.F9);break;
                // The chase can start and end between rendered frames. Replay the saved
                // encounter through the manual controls to stop before the killing blow.
                case 33:Click(930,534);break;
                case 34:Expect(Storage.Hash(world)==savedState,"reload live duel for truce");Select(2);Press(Key.F6);break;
                case 35:if(ContinueReport(true))break;
                    Expect(duelDetail?.Chase!=null,"read pursuit");Click(708,781);break;
                case 36:Expect(view==Page.Confirm,"manual truce asks for confirmation");Click(930,532);break;
                case 37:
                    Expect(duelDetail is {Stayed:true,Fallen:0}&&world.DuelDeaths==0&&world.Get(2)?.Star==true&&world.Books.Count==0,
                        "truce saves the favorite and prevents a death record");
                    Snapshot("truce");Press(Key.V);break;
                case 38:Expect(view==Page.Wars,"V opens wars from duels");
                    GD.Print("QUIET HUD COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("QUIET HUD FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
