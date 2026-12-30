using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    // Called only by --scenario=setup-ui under an isolated --capture root.
    void SetupUiProbe(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:ClickHome(2);break;
                case 2:if(!AtRuleTopic("世间"))break;Snapshot("settings");Click(1190,242);break;
                case 3:Expect(HasChanges(),"pending rule");Click(1219,772);break;
                case 4:Expect(review,"review changes");Snapshot("review");Click(1294,240);probeStep=-5;break;
                case -4:Expect(review&&!HasChanges(),"undo individual change");Click(1250,97);break;
                case -3:Expect(!review,"return to editing");Click(1190,242);break;
                case -2:Click(1219,772);break;
                case -1:Click(396,241);probeStep=4;break;
                case 5:Expect(!review&&group=="世间"&&HasChanges(),"return from review to rule");Click(1219,772);break;
                case 6:Click(1219,772);break;
                case 7:Expect(setupConfig["adult"]==17,"commit from draft");Click(172,792);probeStep=-10;break;
                case -9:ClickHome(0);toastLife=0;probeStep=7;break;
                case 8:Snapshot("creation");pointer=new(606,88);probeStep=-15;break;
                case -12:Snapshot("size-hint");Click(1225,761);probeStep=8;break;
                case 9:if(variants.Count<6){probeStep--;break;}
                    Snapshot("variants");Click(727,328);break;
                case 10:Expect(view==Page.Create,"use variant");ClickBearing(1,true);break;
                case 11:Expect(pageMap==1,"select an outer map");Click(217,437);break;
                case 12:Expect(origin==1,"choose start map");Click(313,760);break;
                case 13:Expect(live&&view==Page.Game&&current==1&&world.I("adult")==17,"create with edited rule");Press(Key.P);break;
                case 14:Snapshot("place");Click(874,780);break;
                case 15:Expect(view==Page.Custom,"open custom placement");Click(920,221);break;
                case 16:Click(441,304);break;
                case 17:Click(622,357);break;
                case 18:Click(410,482);probeStep=20;break;
                case 21:fields[0].Text="沈闻雪";fields[0].EmitSignal(LineEdit.SignalName.TextChanged,"沈闻雪");
                    fields[1].Text="93";fields[1].EmitSignal(LineEdit.SignalName.TextChanged,"93");break;
                case 22:Click(834,754);probeStep=-36;break;
                case -35:Expect(sub==1&&birth.NatureIds.Length==0&&World.Natures.Length==42,"all natures, random by default");
                    Snapshot("nature-random");Click(1114,684);break;
                case -34:Expect(birth.NatureIds is [41],"last nature in grid");Click(367,427);break;
                case -33:Expect(birth.NatureIds.Length==0,"reset nature only");Click(435,509);break;
                case -32:Expect(birth.NatureIds is [6],"select one nature");Snapshot("natures-hover");Click(565,509);break;
                case -31:Expect(birth.NatureIds is [6],"incompatible pair blocked");Snapshot("nature-conflict");Click(840,509);break;
                case -30:Expect(birth.NatureIds is [6],"non-adjacent conflict blocked");Click(565,545);break;
                case -29:Expect(birth.NatureIds is [6,13],"two compatible natures");Snapshot("nature-pair");Click(710,684);break;
                case -28:Expect(birth.NatureIds is [6,13,38],"third nature selected");Click(1114,684);break;
                case -27:Expect(birth.NatureIds is [6,13,38],"fourth choice blocked");Click(710,684);break;
                case -26:Expect(birth.NatureIds is [6,13],"click selected again to remove");Click(710,684);pointer=new(700,405);break;
                case -25:Expect(birth.NatureIds is [6,13,38],"three restored");Snapshot("natures");Click(834,754);break;
                case -24:Expect(sub==0&&fields[1].Visible&&fields[1].Text=="93","axes preserved after nature selection");
                    Snapshot("custom");Click(1062,754);probeStep=22;break;
                case 23:{
                    Expect(pendingBirth!=null&&placing,"choose location");
                    var map=world.Maps[current];int cell=map.FindLand(map.Cells.Length/2);
                    var (x,y)=map.Point(cell);camera=new(x,y);zoom=.72f;pointer=new(720,450);break;
                }
                case 24:Snapshot("ghost");Click(720,450);break;
                case 25:{
                    var p=world.Get(1)!;
                    Expect(p.Name=="沈闻雪"&&p.Type==1&&p.NatureIds is [6,13,38]&&p.Roots==1&&p.Goal==1&&p.Values[0]==93&&
                        world.Woman(1)&&p.OriginTrait=="天道诞生","custom values match");
                    savedState=Storage.Hash(world);Snapshot("nature-profile");Click(1050,204);probeStep=-47;break;
                }
                case -46:Expect(view==Page.Temperament,"nature and traits");Snapshot("nature-detail");Click(647,122);probeStep=-63;break;
                case -62:Expect(sub==1&&temperamentHistory.Length==0,"new actors have no disposition changes");
                    Snapshot("temperament-empty");Click(1045,122);probeStep=-46;break;
                case -45:Expect(view==Page.Temperament&&sub==1,"nature history stays read-only");Snapshot("nature-history");break;
                case -44:Click(755,122);break;
                case -43:{
                    Expect(view==Page.Sea&&seaPreview.Contextual&&seaPreview.NatureWeight==world.NatureWeight,"preview personality split");
                    var point=seaCorner+weave.Spot[(int)Work.Meditate];Click(point.X,point.Y);break;
                }
                case -42:Expect(seaPick==Work.Meditate,"inspect personality contribution");Snapshot("nature-mind");pointer=new(1235,335);probeStep=-55;break;
                case -54:Snapshot("nature-tip");Press(Key.N);probeStep=-42;break;
                case -41:Press(Key.Escape);Press(Key.F,true);break;
                case -40:Expect(view==Page.Roster,"open roster");filter="人格 intp";ResetFields();probeStep=-61;break;
                case -60:Expect(cachedRows?.Count==1,"case-insensitive personality query");filter="先天属性 天道诞生";ResetFields();break;
                case -59:Expect(cachedRows?.Count==1,"find by an inborn trait");filter="心性 天道诞生";ResetFields();break;
                case -58:Expect(cachedRows?.Count==0,"inborn traits stay separate from dispositions");filter="心性 深沉";ResetFields();break;
                case -57:Expect(cachedRows?.Count==1&&cachedRows[0].Person?.Id==1,"find by second nature");Snapshot("nature-search");
                    filter="好胜";ResetFields();probeStep=-40;break;
                case -39:Expect(cachedRows?.Count==1&&cachedRows[0].Person?.Id==1,"find by third nature");Snapshot("nature-search-third");
                    filter="心性"+World.Natures[41].Name;ResetFields();break;
                case -38:Expect(cachedRows?.Count==0&&Storage.Hash(world)==savedState,"other nature absent and inspection read-only");
                    Press(Key.Escape);Press(Key.Escape);Press(Key.M);probeStep=25;break;
                case 26:Snapshot("compass");Press(Key.M);Press(Key.B);break;
                case 27:Expect(view==Page.Brush,"open brush");Snapshot("brush");Click(422,856);break;
                case 28:Expect(placeMine,"select mine");Snapshot("mines");Press(Key.Escape);break;
                case 29:EditLand();break;
                case 30:Snapshot("edit");Back();Open(Page.Saves);break;
                case 31:{
                    // Repeated captures in the same isolated directory ask for
                    // overwrite confirmation before the later load confirmation.
                    bool again=File.Exists(PathFor("slot1"));
                    Snapshot(again?"existing-slots":"empty-slots");Click(783,241);
                    if(again)probeStep=-65;
                    break;
                }
                case -64:Expect(view==Page.Confirm,"confirm overwrite in capture fixture");Click(919,531);probeStep=31;break;
                case 32:Expect(view==Page.Saves&&File.Exists(PathFor("slot1"))&&File.Exists(PathFor("slot1")+".summary.json"),"optional summary persisted");
                    world.Advance(75);Save("slot1");Save("quick");toastLife=0;savedState=Storage.Hash(world);break;
                case 33:{
                    var f=new FileInfo(PathFor("slot1"));
                    Expect(SlotInfo(f.FullName,f.LastWriteTimeUtc.Ticks,f.Length) is {Tick:75,People:1,Maps:3},"slot summary refreshed");
                    Snapshot("slots");Click(919,239);break;
                }
                case 34:Expect(view==Page.Confirm,"load confirmation");Click(919,531);break;
                case 35:Expect(view==Page.Game&&Storage.Hash(world)==savedState,"save and restore");
                    Expect(world.Get(1)?.Temper.Name=="善良、深沉、好胜","all three natures restored");Press(Key.Space);break;
                case 38:{
                    Expect(world.Tick>75,"continue simulation");
                    // Exercise an eight-character name beside all three history buttons.
                    // Leave the saved world above untouched while testing a rule change.
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0});
                    var actor=world.SpawnOnLand(0,new BirthPlan{Name="上官清风明月无双",Type=1,NatureIds=[6,13,38]});
                    world.SpawnOnLand(0,new BirthPlan{Name="沈萤",NatureIds=[12]});
                    world.SpawnOnLand(0,new BirthPlan{Name="江朝露",NatureIds=[4,22]});
                    for(int n=0;n<240&&actor.Mind.Recent.Count<3;n++)world.Advance(World.Month);
                    Expect(actor.Mind.Recent.Count==3,"three past decisions");
                    world.Apply(rules,new(world.Config){["natureWeight"]=100});
                    savedState=Storage.Hash(world);
                    EnterWorld();Speed(0);Select(actor.Id);toastLife=0;Press(Key.F,true);break;
                }
                case 39:Expect(cachedRows?.Count==3,"short and long names, one to three natures");
                    Snapshot("nature-roster");Press(Key.Escape);Press(Key.N);break;
                case 40:{
                    Expect(view==Page.Sea&&seaPreview.NatureWeight==100,"new preview uses revised split");
                    var point=seaCorner+weave.Spot[(int)(seaPreview.Choice==Work.Meditate?Work.Talk:Work.Meditate)];
                    Click(point.X,point.Y);break;
                }
                case 41:Snapshot("nature-long");Click(862,68);pointer=new(1235,335);break;
                case 42:
                    Expect(seaPast==0&&world.Get(1)!.Mind.Recent[0] is {Contextual:true,NatureWeight:40}&&Storage.Hash(world)==savedState,
                        "history retains previous split after rule change");
                    Snapshot("nature-past");break;
                case 43:case 46:{
                    // Give sitting and helping the same priority in two otherwise
                    // identical worlds. Only the three motives differ.
                    world=new World(457,0,rules,new(rules.Default){["mindPMeditate"]=3,["visitors"]=0});
                    var actor=world.SpawnOnLand(0,new BirthPlan{Name="上官清风明月无双",Type=1,Goal=0,Roots=1,
                        NatureIds=probeStep==43?[1,6,8]:[0,2,7]});
                    var patient=world.SpawnOnLand(0,new BirthPlan{Name="公孙明月照山河雪",NatureIds=[12]});
                    actor.Friend=patient.Id;patient.Friend=actor.Id;
                    patient.Act=Work.Heal;patient.Until=4*World.Month;
                    savedState=Storage.Hash(world);
                    EnterWorld();Speed(0);Select(actor.Id);toastLife=0;Press(Key.N);break;
                }
                case 44:case 47:{
                    var p=world.Get(1)!;
                    Expect(seaPreview.Patient==2&&seaPreview.Probability(Work.Aid) is >0 and <1,
                        "actual same-tier aid choice with a wounded friend");
                    double points=seaPreview.NaturePoints(Work.Aid,p.Temper);
                    Expect(p.NatureIds.All(id=>probeStep==44?points>seaPreview.NaturePoints(Work.Aid,World.Natures[id]):
                        points<seaPreview.NaturePoints(Work.Aid,World.Natures[id])),"aligned concerns reinforce one another");
                    var point=seaCorner+weave.Spot[(int)Work.Aid];Click(point.X,point.Y);pointer=new(1235,335);break;
                }
                case 45:case 48:
                    Expect(seaPick==Work.Aid&&Storage.Hash(world)==savedState,"read-only contextual breakdown");
                    Snapshot(probeStep==45?"nature-care":"nature-gain");break;
                case 49:{
                    Open(Page.Game);
                    world=new World(714,0,rules,new(rules.Default){["risk"]=0,["insight"]=0,["take"]=100,["visitors"]=0});
                    var maker=world.SpawnOnLand(2);
                    Expect(world.SeedHistoricalArt(maker),"public scroll for the shared exploration");
                    world.Die(maker,"寿尽");
                    var host=world.SpawnOnLand(0,new BirthPlan{Name="上官清风明月无双",Type=1,Goal=0,NatureIds=[4,6,22]});
                    var guest=world.SpawnOnLand(1,new BirthPlan{Name="公孙明月照山河雪",Goal=0});
                    host.Friend=guest.Id;guest.Friend=host.Id;guest.Until=10000;
                    host.Links[guest.Id]=new(){Like=100,Trust=100};guest.Links[host.Id]=new(){Like=100,Trust=100};
                    world.Attune(guest,Work.Keep,1);
                    world.InviteForPanel(host,guest,world.Laws.Single());
                    Expect(host.Invitation is {Terms:Terms.Together}&&guest.Incoming==host.Invitation,"shared exploration agreed");
                    world.Advance(host.Until-world.Tick);
                    Expect(host.Invitation is {Meet:>0},"companion accepted the invitation");
                    world.Advance(host.Invitation!.Meet-world.Tick);
                    var frame=host.Mind.Recent[0];
                    Expect(frame is {Contextual:true,Rolled:true,DivisionTerms:Terms.Together}&&
                        frame.Available(Work.Share)&&frame.Available(Work.Hoard)&&
                        Math.Abs(frame.Probability(Work.Share)+frame.Probability(Work.Hoard)-1)<.00001,"real division odds");
                    savedState=Storage.Hash(world);
                    EnterWorld();Speed(0);Select(host.Id);toastLife=0;Press(Key.N);pointer=new(1235,335);break;
                }
                case 50:{
                    Snapshot("nature-agreement");
                    var point=seaCorner+weave.Spot[(int)(seaPreview.Choice==Work.Share?Work.Hoard:Work.Share)];
                    Click(point.X,point.Y);pointer=new(1235,335);break;
                }
                case 51:
                    Expect(seaPick!=seaPreview.Choice&&seaPick is Work.Hoard or Work.Share&&Storage.Hash(world)==savedState,
                        "inspect the other side of the actual decision");
                    Snapshot("nature-alternative");GD.Print("SETUP UI COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("SETUP UI FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
