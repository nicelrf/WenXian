using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void PopulationLimitProbe(){
        if(++captureFrame%5!=0||MapBusy)return;
        try{
            var map=world.Maps[0];
            int center=map.FindLand(map.Height/2*map.Width+map.Width/2);
            void PlaceOne(){
                var p=CellScreen(map,center);
                Click(p.X,p.Y);
            }
            switch(++probeStep){
                case 1:ClickHome(2);break;
                case 2:
                    Expect(setup&&!setupUnlimitedPopulation,"population limit enabled by default");
                    Snapshot("settings-default");
                    Click(1040,721);break;
                case 3:
                    Expect(setupUnlimitedPopulation&&!world.UnlimitedPopulation,"main menu sets new-world preference only");
                    setupUnlimitedPopulation=false;LoadDisplaySettings();
                    Expect(setupUnlimitedPopulation,"new-world preference is persisted");
                    Press(Key.Escape);break;
                case 4:ClickHome(0);break;
                case 5:
                    Expect(view==Page.Create&&DraftReady(),"current world generator is ready");
                    Click(305,758);break;
                case 6:
                    Expect(view==Page.Game&&world.UnlimitedPopulation&&world.People.Count==0,"new world inherits unlimited population");
                    world.Apply(rules,new(world.Config){["visitors"]=0,["shopChance"]=0});
                    foreach(int tile in Enumerable.Range(0,map.Cells.Length).Where(map.OpenGround).Take(10000))
                        world.SpawnAt(0,tile);
                    Press(Key.F3);break;
                case 7:
                    Expect(!setup&&world.People.Count==10000,"world settings at the original cap");
                    Click(1040,721);break;
                case 8:
                    Expect(world.PopulationFull&&setupUnlimitedPopulation,"restoring the cap leaves the new-world default intact");
                    Press(Key.Escape);Press(Key.P);break;
                case 9:
                    Expect(placing,"open placement on generated terrain");
                    PlaceOne();
                    Expect(world.People.Count==10000&&toast.Contains("上限"),"placement blocked at 10000 with limit enabled");
                    Press(Key.F3);break;
                case 10:Click(1040,721);break;
                case 11:
                    Expect(world.UnlimitedPopulation&&!HasChanges(),"toggle applies immediately from F3");
                    Snapshot("settings-unlimited");
                    Press(Key.Escape);Press(Key.P);break;
                case 12:
                    PlaceOne();
                    Expect(world.People.Count==10001&&WorldPopulationText().Contains("不限"),"placement passes 10000 and HUD shows unlimited");
                    break;
                case 13:
                    Expect(agents.Count==10001&&rendered.Select(x=>x.id).Distinct().Count()==10001,"all 10001 residents render on one map");
                    Snapshot("population-unlimited");
                    Press(Key.Escape);Press(Key.F5);savedState=Storage.Hash(world);break;
                case 14:
                    Expect(File.Exists(PathFor("quick")),"quick save written above 10000 people");
                    Press(Key.F9);break;
                case 15:Click(924,541);break;
                case 16:
                    Expect(view==Page.Game&&world.UnlimitedPopulation&&world.People.Count==10001&&Storage.Hash(world)==savedState,
                        "quick load restores 10001 residents and the unlimited setting");
                    var round=Storage.Read(PathFor("quick"),rules);
                    world.Advance(1);round.Advance(1);
                    Expect(world.Tick==1&&Storage.Hash(world)==Storage.Hash(round),"saved world continues at the same simulation state");
                    Press(Key.F3);break;
                case 17:Click(1040,721);break;
                case 18:
                    Expect(world.PopulationFull&&world.People.Count==10001,"re-enabled limit keeps all excess residents");
                    Press(Key.Escape);Press(Key.P);break;
                case 19:
                    PlaceOne();
                    Expect(world.People.Count==10001&&toast.Contains("上限"),"restored cap blocks new placement while above 10000");
                    GD.Print("POPULATION LIMIT COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("POPULATION LIMIT FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
