using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main
{
    int jadeSubject;
    // Exercise the same saved world and the same traveller as the UI study.
    void JadeTest(){
        if(++captureFrame%4!=0)return;
        try{
            switch(++probeStep){
                case 1:Load("sample");break;
                case 2:{
                    var a=world.People.First(p=>!p.Child&&p.Voice is {Kind:ThoughtKind.Reflection} v&&
                        p.Friend>0&&v.Text.Contains(world.Who(p.Friend)));
                    jadeSubject=a.Id;
                    Select(a.Id);Speed(0);toastLife=0;pointer=new(610,260);
                    savedState=Storage.Hash(world);break;
                }
                case 3:{
                    Expect(Inspecting&&selected==jadeSubject,"read sample subject");
                    var a=world.Get(jadeSubject)!;
                    Expect(profileArt.Cached(ProfileLook.For(world,a))&&
                        !profileArt.Cached(ProfileLook.For(world,world.Get(a.Friend)!)),
                        "thought mentioning a friend loads only the selected portrait");
                    Snapshot("lake");Click(1150,248);break;
                }
                case 4:Expect(view==Page.Sea&&selected==jadeSubject,"lotus opens active mind");Snapshot("mind");Click(1341,69);break;
                case 5:Expect(Inspecting&&part==0,"mind return");Click(1090,344);break;
                case 6:{
                    var life=world.Get(jadeSubject)!.History;
                    Expect(part==1&&index==0&&!fullLife&&milestones.Count>HistoryPerPage&&milestones.Count<life.Count,"show milestones by default");
                    Expect(milestones.All(i=>life[i].Type!=Deed.Blocked)&&life.Select((e,i)=>(e,i)).Where(r=>r.e.Change!=null).All(r=>milestones.Contains(r.i)),"omit travel noise and preserve all heart changes");
                    GD.Print("BIOGRAPHY ",milestones.Count," / ",life.Count);
                    Snapshot("milestones");Click(1120,403);probeStep=40;break;
                }
                case 41:Expect(fullLife&&index==0,"optional complete timeline");Click(1277,845);break;
                case 42:Expect(index==1,"complete timeline page two");Snapshot("everything");Click(1017,402);break;
                case 43:Expect(!fullLife&&index==0,"restore milestones");Click(1277,845);probeStep=6;break;
                case 7:Expect(part==1&&index==1,"second page");Snapshot("timeline");Click(1149,248);break;
                case 8:Expect(view==Page.Sea,"open mind from life");Press(Key.Escape);break;
                case 9:Expect(Inspecting&&part==1&&index==1&&following==jadeSubject,"retained page and following");Click(1181,342);break;
                case 10:Expect(part==2,"relationships");Snapshot("relations");Click(1275,341);break;
                case 11:Expect(part==3,"arts");Snapshot("arts");Click(1364,342);break;
                case 12:Expect(part==4,"intervention");Snapshot("heaven");Click(990,343);break;
                case 13:Click(990,753);break;
                case 14:Expect(view==Page.Sea,"thought opens mind");Press(Key.N);break;
                case 15:Expect(Inspecting&&selected==jadeSubject,"N returns to subject");Click(879,53);break;
                case 16:Expect(barMenu&&!AtlasShown,"open file menu without map tools");Snapshot("menu");Press(Key.Escape);break;
                case 17:Expect(Inspecting&&!barMenu&&!AtlasShown,"escape only closes menu");Click(480,51);break;
                case 18:Expect(rateMenu,"time rates");Press(Key.Escape);break;
                case 19:Expect(Inspecting&&!rateMenu&&speed==0,"close rates without resuming");Click(1280,159);break;
                case 20:Expect(view==Page.Picture,"full portrait");Press(Key.Escape);break;
                case 21:Click(1340,839);break;
                case 22:Expect(view==Page.Wardrobe,"wardrobe from footer");Press(Key.Escape);break;
                case 23:Expect(Inspecting,"return from wardrobe");Click(1120,839);break;
                case 24:Expect(view==Page.Armory,"footer armory");Press(Key.Escape);break;
                case 25:Expect(Inspecting,"return from armory");Click(1018,839);break;
                case 26:Expect(part==9,"footer pouch");Snapshot("pouch");Click(995,343);break;
                case 27:Click(1220,839);break;
                case 28:Expect(part==8&&kitView==KitPage.Workbench,"footer crafts");Click(995,343);break;
                case 29:Click(729,844);break;
                case 30:Expect(view==Page.Exchange,"world exchange");Press(Key.Escape);break;
                case 31:Expect(Inspecting&&Storage.Hash(world)==savedState,"all read-only inspections preserve the world");
                    GD.Print("JADE COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("JADE FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
