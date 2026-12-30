using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    void AspirationTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,128,128)]);
                    EnterWorld();Speed(0);toastLife=0;Press(Key.P);break;
                case 2:
                    Expect(world.Seq==0&&placing,"empty world");
                    Click(874,780);break;
                case 3:
                    Expect(view==Page.Custom,"open custom placement");
                    Click(530,386);break;
                case 4:
                    Expect(birth.Goal==(int)Aspiration.GuardCourt,"can select a new aspiration");
                    Snapshot("birth");Click(1062,754);break;
                case 5:{
                    var map=world.Maps[current];
                    int cell=map.FindLand(map.Cells.Length/2);
                    Locate(world.Locate(current,cell));var foot=CellScreen(map,cell);
                    Click(foot.X,foot.Y);break;
                }
                case 6:{
                    var p=world.Get(selected)!;
                    Expect(p.Aim==Aspiration.GuardCourt,"placement preserves selection");
                    OpenDivine(p);DivineSection(1);break;
                }
                case 7:
                    Snapshot("editor");
                    Click(1020,522);break;
                case 8:
                    Expect(divineDirty&&divineGoal==(int)Aspiration.Duel,"can select the last aspiration in the editor");
                    ApplyDivine();break;
                case 9:
                    Expect(view==Page.Confirm,"goal edit requires confirmation");
                    Click(913,538);break;
                case 10:{
                    var p=world.Get(selected)!;
                    Expect(p.Aim==Aspiration.Duel&&p.Intent=="天道改志"&&p.History.Any(f=>f.Type==Deed.Vow&&f.Text.Contains("以斗证道")),
                        "changed aspiration records its reason and biography");
                    Open(Page.Game);SeeTraits();break;
                }
                case 11:
                    Expect(view==Page.Temperament,"current aspiration appears in the personality panel");
                    Snapshot("current");Open(Page.Game);part=1;break;
                case 12:
                    Snapshot("history");GD.Print("ASPIRATIONS COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ASPIRATIONS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
