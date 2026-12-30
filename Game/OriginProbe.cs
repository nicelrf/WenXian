using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    // Inspect all three origins in the same world, including a native who has no attribute.
    void InnateTest(){
        if(++captureFrame%5!=0)return;
        try{
            void Show(Origin origin){
                Select(world.People.First(p=>p.Origin==origin).Id,false);
                SeeTraits();
            }
            void Search(string text){Open(Page.Roster);filter=text;ResetFields();}
            void Check(Origin origin){
                int count=world.People.Count(p=>p.Origin==origin);
                Expect(count>0&&cachedRows?.Count==count&&cachedRows.All(r=>r.Person?.Origin==origin),
                    $"{filter} · {count} matching actors");
            }
            switch(++probeStep){
                case 1:Load("sample");toastLife=0;Expect(view==Page.Books,"open current sample");
                    savedState=Storage.Hash(world);Open(Page.Game);Press(Key.P);break;
                case 2:Click(874,780);break;
                case 3:Expect(view==Page.Custom,"fixed attribute at placement");Snapshot("custom");Show(Origin.Heaven);break;
                case 4:Snapshot("heaven");Show(Origin.Visitor);break;
                case 5:Snapshot("visitor");OpenDivine(world.Get(selected)!);DivineSection(1);break;
                case 6:Expect(!divineDirty,"opening the mind editor is read-only");Snapshot("edit");Show(Origin.Native);break;
                case 7:Expect(world.Get(selected)!.OriginTrait=="","native without inherited attributes");Snapshot("native");
                    Search("先天属性 他乡客");break;
                case 8:Check(Origin.Visitor);Snapshot("visitors");Search("先天属性 天道诞生");break;
                case 9:Check(Origin.Heaven);Snapshot("placements");Search("先天属性 念旧");break;
                case 10:Expect(cachedRows?.Count==0,"retired trait cannot be found");Search("他乡客");break;
                case 11:Check(Origin.Visitor);
                    Expect(Storage.Hash(world)==savedState,"viewing origin and searching do not alter the world");
                    GD.Print("INNATE COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("INNATE FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void OriginTest(){
        if(++captureFrame%5!=0)return;
        try{
            var m=world.Maps[current];
            var p=world.Get(1)!;
            void Ground(int c){var v=CellScreen(m,c);Click(v.X,v.Y);}
            void Node(Work k){var v=seaCorner+weave.Spot[(int)k];Click(v.X,v.Y);}
            switch(++probeStep){
                case 1:world=new World(418,0,rules,maps:[Region.Generate(418,0,128,128)]);
                    EnterWorld();Speed(0);toastLife=0;world.Advance(2*World.Year);savedState=Storage.Hash(world);Press(Key.P);break;
                case 2:Expect(world.Seq==0&&placing,"empty world until first placement");Snapshot("place");Click(874,780);break;
                case 3:Expect(view==Page.Custom,"custom birth dialog");Click(920,221);break;
                case 4:Click(441,304);break;
                case 5:Click(622,357);break;
                case 6:Click(410,482);probeStep=8;break;
                case 9:
                    fields[0].Text="沈闻雪";fields[0].EmitSignal(LineEdit.SignalName.TextChanged,"沈闻雪");
                    fields[1].Text="93";fields[1].EmitSignal(LineEdit.SignalName.TextChanged,"93");break;
                case 10:Snapshot("custom");Click(1062,754);break;
                case 11:Expect(pendingBirth!=null&&placing,"single placement armed");
                    Ground(Enumerable.Range(0,m.Cells.Length).First(i=>m.Cells[i]==0&&CellScreen(m,i).Y is >205 and <698));break;
                case 12:Expect(pendingBirth!=null&&savedState==Storage.Hash(world),"invalid landing retains draft and RNG");toastLife=0;
                    int ground=m.FindLand(m.Cells.Length/2);Locate(world.Locate(0,ground));Ground(ground);break;
                case 13:
                    Expect(!placing&&selected==1&&world.Seq==1&&p.Name=="沈闻雪"&&p.Roots==1&&p.Goal==1&&world.Woman(1)&&
                        p.Type==1&&p.Values[0]==93&&p.OriginTrait=="天道诞生"&&p.Origin==Origin.Heaven,"custom actor matches selections");
                    Snapshot("person");p.Stones=250;Click(846,840);break;
                case 14:Expect(view==Page.Treasury,"enter heavenly treasury");Snapshot("shop");Click(1053,748);break;
                case 15:
                    Expect(view==Page.Game&&p.Refining&&p.Stones==0&&world.Sold==1&&!world.BuyPills(p),"one payment and one course");
                    world.Advance(2*World.Year);Press(Key.F5);savedState=Storage.Hash(world);world.Advance(31);Load("quick");Select(1);toastLife=0;break;
                case 16:Expect(Storage.Hash(world)==savedState&&p.Until-world.Tick==3*World.Year,"reload active course");
                    Snapshot("refining");world.Advance(3*World.Year);break;
                case 17:Expect(p.Rank==1&&!p.Refining&&world.Visitors==15,"foundation and annual visitors");Snapshot("foundation");Press(Key.N);break;
                case 18:Node(Work.Malice);break;
                case 19:Expect(seaPick==Work.Rest,"no dormant node hit");world.Haunt(p,8,"实测");break;
                case 20:Node(Work.Malice);break;
                case 21:Expect(seaPick==Work.Malice&&seaPreview.Demon==8,"heart demon appears");Snapshot("demon");Click(1290,712);break;
                case 22:Expect(p.Mind.Bias[(int)Work.Malice]==2,"suppress demon");world.Haunt(p,-8,"静心");pointer=new(33,41);break;
                case 23:Expect(seaPick==Work.Rest,"cleared node gone");Snapshot("clear");Press(Key.Escape);break;
                case 24:Press(Key.F3);break;
                case 25:if(AtRuleEditor())SetGroup("入世与宗门");break;
                case 26:Snapshot("rules");Open(Page.Home);live=false;break;
                case 27:Load("sample");break;
                case 28:Expect(view==Page.Books&&world.Books.Count>0&&world.Tick==450*World.Year,"current sample opens");toastLife=0;break;
                case 29:{
                    Snapshot("sample");
                    world=new World(418,0,rules,new(rules.Default){["mindPMalice"]=4,["harmChance"]=10,["evadeWill"]=0,["raidRate"]=0});
                    EnterWorld();Speed(0);
                    var attacker=world.SpawnOnLand();var victim=world.SpawnOnLand();victim.Until=World.Year;
                    world.Haunt(attacker,10,"实测");world.Advance(World.Month);
                    Expect(attacker.Encounter is {Motive:DuelMotive.Assault}&&attacker.Encounter==victim.Encounter,"local assault starts");
                    for(int i=0;i<World.Month&&attacker.Encounter!=null;i++)world.Advance(1);
                    Expect(victim.Act==Work.Heal&&attacker.History.Any(h=>h.Type==Deed.Malice&&h.Other==victim.Id),"local assault interrupts the victim");
                    Select(1);Press(Key.N);toastLife=0;break;
                }
                case 30:Click(867,67);break;
                case 31:
                    Expect(seaPast==0&&p.Mind.Recent[0].Choice==Work.Malice,"inspect the assault decision");
                    Node(Work.Malice);break;
                case 32:
                    Expect(seaPick==Work.Malice,"select past malice node");
                    Snapshot("assault");GD.Print("ORIGINS COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ORIGINS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
