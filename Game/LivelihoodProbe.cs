using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    void IslandRescueProbe(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    world=new World(207,0,rules,new(rules.Default){["visitors"]=0},[Region.Generate(207,0,96,96)],greatWild:true);
                    var m=world.Maps[0];
                    var p=world.SpawnAt(0,8800);
                    Expect(m.LandSize(8800)==9&&p.Stranded,"玩家投放在生成的狭岛上");
                    EnterWorld();Speed(0);Select(p.Id);OpenField(0);toastLife=0;break;
                }
                case 2:{
                    var p=world.Get(selected)!;
                    Expect(view==Page.Field&&p.Action()=="孤岛呼救","孤岛上的呼救状态");
                    Snapshot("island-distress");
                    var m=world.Maps[0];
                    int k=Enumerable.Range(0,m.Cells.Length).Where(c=>m.OpenGround(c)&&!m.Connected(c,8800)&&
                        !world.InPassage(0,m.Point(c).X,m.Point(c).Y)).MinBy(c=>m.DistanceSquared(c,8800));
                    var helper=world.SpawnAt(0,k);helper.Until=10*World.Year;
                    world.GiveSword(helper);
                    for(int i=0;i<5*World.Year&&p.Rescue==null;i++)world.Advance(1);
                    Expect(p.Rescue!=null,"附近修士接受呼救");
                    world.Advance(p.Rescue!.Aboard-world.Tick);break;
                }
                case 3:{
                    var p=world.Get(selected)!;
                    Snapshot("island-lift");
                    world.Advance(p.Rescue!.Land-world.Tick);
                    Expect(!p.Stranded&&p.History.Any(e=>e.Tag==FactTag.Saved),"同乘返岸");break;
                }
                case 4:
                    Snapshot("island-rescued");GD.Print("ISLAND RESCUE COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ISLAND RESCUE FAILED ",e);running=false;GetTree().Quit(2);}
    }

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
