using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    void LivelihoodProbe(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,128,128)],greatWild:true);
                    var p=world.SpawnAt(0,world.Cell(world.Mines.Values.First().Mouth),new(){Roots=7});
                    EnterWorld();Speed(0);Select(p.Id);zoom=1.9f;Track(p);toastLife=0;break;
                }
                case 2:Snapshot("pressure-profile");Click(1318,531);break;
                case 3:{
                    Expect(view==Page.Field&&sub==0,"open personal needs from profile");
                    var p=world.Get(selected)!;
                    var needs=world.CultivationNeeds(p);
                    Expect(needs.Housing==100&&needs.Stones>0,"unhoused, short on stones");
                    Snapshot("pressure-field");p.Stones=needs.Target;break;
                }
                case 4:
                    Expect(world.CultivationNeeds(world.Get(selected)!).Stones==0,"funded");
                    Snapshot("pressure-funded");Back();Press(Key.F3);break;
                case 5:ClickGroup("修炼");break;
                case 6:
                    Expect(fieldKeys.Contains("vstoneFloor"),"stone target setting");
                    Snapshot("pressure-rules");break;
                case 7:ClickGroup("山野与矿脉");break;
                case 8:
                    Expect(fieldKeys.Contains("vmineWill"),"personal mining setting");
                    Snapshot("pressure-mining");break;
                case 9:ClickGroup("入世灵石");break;
                case 10:
                    Expect(fieldKeys.Contains("vpurse")&&ruleTopics[group].Items.Count==1,"only the starting purse is configurable here");
                    Snapshot("starting-purse");GD.Print("LIVELIHOOD COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("LIVELIHOOD FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
