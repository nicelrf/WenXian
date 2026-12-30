using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    void TeachingTest(){
        if(++captureFrame%6!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,96,96)]);EnterWorld();Speed(0);
                    var master=SpawnForPanel(new BirthPlan{Name="钟砚"});
                    var first=SpawnForPanel(new BirthPlan{Name="晏青"});
                    var second=SpawnForPanel(new BirthPlan{Name="陆霜"});
                    SpawnForPanel(new BirthPlan{Name="苏桐"}).Act=Work.Heal;
                    world.PlanPath(master,Discipline.Spell);world.Promote(master,true);
                    Expect(world.Awaken(master,true),"master can pass on a current technique");
                    foreach(var student in new[]{first,second}){world.PlanPath(student,Discipline.Spell);world.Promote(student,true);}
                    world.Star(master);
                    Select(1);toastLife=0;break;
                }
                case 2:Click(1179,343);break;
                case 3:
                    Expect(part==2&&bondTab==BondTab.All&&bondList!.Count(BondTab.School)==0,"no school records");
                    Snapshot("first-pupil");Click(1267,411);break;
                case 4:Expect(view==Page.Teaching&&chosenLaw==0&&candidates[1].Person.Id==3&&candidates[2].Reason!="","choose the pupil, show why another is unavailable");Click(177,445);break;
                case 5:Expect(chosenLaw==1,"select the second technique");Snapshot("lesson");savedState=Storage.Hash(world);Click(1208,454);break;
                case 6:Expect(view==Page.Confirm,"confirm the actual teacher, pupil and art");Snapshot("lesson-confirm");Press(Key.Escape);break;
                case 7:Expect(view==Page.Teaching&&Storage.Hash(world)==savedState,"cancel leaves neither an apprenticeship nor a lesson");Click(1208,454);break;
                case 8:Click(913,538);break;
                case 9:Expect(view==Page.Game&&selected==1&&speed==0&&world.Get(3)!.Teacher==1&&world.Get(2)!.Teacher==0&&world.Get(1)!.Pending==1&&world.Laws[1].Holders==1,
                    "only the chosen pupil begins, teaching is not completion");toastLife=0;break;
                case 10:Snapshot("teaching");world.Advance(1);Press(Key.F5);savedState=Storage.Hash(world);Load("quick");break;
                case 11:Expect(Storage.Hash(world)==savedState&&world.Get(1)!.Act==Work.Teach,"restore ongoing paired instruction");
                    world.Advance(world.Get(1)!.Until-world.Tick);break;
                case 12:Expect(world.Get(3)!.Studying(1) is {Spent:>0}&&world.Get(2)!.Studying(1)==null&&
                    !world.Get(3)!.Arts.Contains(1)&&world.Laws[1].Holders==1,
                    "only the selected pupil received study time from the lesson");
                    Select(3);break;
                case 13:Snapshot("pupil");Select(1);break;
                case 14:Click(1179,343);break;
                case 15:Click(1267,411);break;
                case 16:
                    Expect(part==2&&bondTab==BondTab.School&&bondList!.Pupils.SequenceEqual([3]),"existing pupil in school");
                    Snapshot("school");savedState=Storage.Hash(world);Click(1172,bondTop[2]+16);break;
                case 17:
                    Expect(view==Page.Teaching&&candidates.Any(c=>c.Person.Id==3),"lesson action beside pupil list");
                    Click(712,290);break;
                case 18:
                    Expect(sub==1&&candidates.Single().Person.Id==3,"only current pupils");Snapshot("existing-pupil");Press(Key.Escape);break;
                case 19:
                    Expect(Inspecting&&part==2&&bondTab==BondTab.School&&Storage.Hash(world)==savedState,"return to school unmodified");
                    world=new World(419,0,rules,maps:[Region.Generate(419,0,96,96)]);EnterWorld();Speed(0);
                    SpawnForPanel();SpawnForPanel();Select(1);break;
                case 20:Click(1180,343);break;
                case 21:Click(1267,411);break;
                case 22:
                    Expect(view==Page.Teaching&&chosenLaw<0&&candidates.Single().Reason=="","no arts required to take a pupil");
                    Snapshot("no-arts");Click(1208,372);break;
                case 23:Expect(view==Page.Confirm&&dialogText.Contains("不传功法"),"confirm apprenticeship only");Click(913,538);break;
                case 24:{
                    Expect(world.Get(2)!.Teacher==1&&world.Get(2)!.Arts.Count==0&&world.Get(1)!.Act!=Work.Teach,"apprenticeship without a lesson");
                    var master=world.Get(1)!;
                    var elder=SpawnForPanel();
                    Expect(world.Apprentice(elder,master,true)&&world.Apprentice(elder,SpawnForPanel(),true),"teacher and fellow");
                    for(int i=0;i<5;i++)world.Apprentice(master,SpawnForPanel(),true);
                    world.Promote(master,true);toastLife=0;Click(1180,343);break;
                }
                case 25:Click(1267,411);break;
                case 26:
                    Expect(bondTab==BondTab.School&&bondList!.Pupils.Length==6,"full pupil list");
                    Click(1380,bondTop[2]+16);break;
                case 27:
                    Expect(bondPages[2]==1&&Inspecting,"pagination distinct from teaching");
                    Snapshot("school-full");Click(1172,bondTop[2]+16);break;
                case 28:
                    Expect(view==Page.Teaching&&candidates.Count(c=>c.Person.Teacher==1)==6,"all six pupils available to inspect");Press(Key.Escape);break;
                case 29:
                    Expect(Inspecting&&bondTab==BondTab.School&&bondPages[2]==1,"return to same pupil page");
                    GD.Print("TEACHING COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("TEACHING FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
