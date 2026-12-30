using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    void TourSheetProbe(){
        if(++captureFrame%4!=0)return;
        try{
            switch(probeStep++){
                case 0:{
                    ArrangeRamble(RambleAct.Flowers);
                    var a=world.Get(1)!;var b=world.Get(2)!;
                    var o=a.Party!;o.Route.Insert(0,world.Locate(0,Crop-1));
                    o.Route.Add(world.Locate(0,Crop+96));o.Stop=2;
                    o.Stops=[RambleAct.Skim,RambleAct.Flowers,RambleAct.Tea];
                    o.Memories=["打水漂，"+b.Name+"胜出"];
                    a.Family=new Kin{Mate=b.Id};b.Family=new Kin{Mate=a.Id};
                    a.Why=b.Why="相邀赏花";world.Tick=36;carry=.3;
                    zoom=4;pointer=new V(650,820);
                    camera+=new V(60,0);
                    break;
                }
                case 1:
                    Expect(socialParts[1].Verb=="折花相赠"&&socialParts[2].Verb=="接花轻嗅"&&
                           socialHands.Count==2,"both hands on one flower");
                    Snapshot("flower");Select(1,false);break;
                case 2:
                    Expect(Inspecting&&selected==1,"inspect companion");
                    Snapshot("sheet");pointer=new V(1150,478);break;
                case 3:
                    Snapshot("stops");Click(1140,516);break;
                case 4:
                    Expect(selected==2&&following==2,"travel sheet follows the selected companion");
                    Snapshot("follow");GD.Print("TOUR SHEET COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception ex){GD.PrintErr("TOUR SHEET FAILED ",ex);running=false;GetTree().Quit(2);}
    }
}
