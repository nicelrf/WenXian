using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    void ArrayProbe(){
        if(probeStep<4)pointer=new Vector2(1380,68);else pointer=new Vector2(720,424);
        if(++captureFrame%6!=0)return;
        try{
            if(++probeStep==1){
                world=Storage.Decode(System.IO.File.ReadAllBytes(System.IO.Path.Combine(capture,"array-peace.wxs")),rules);
                EnterWorld();Speed(0);toastLife=0;labels=false;pointer=new(1380,70);
                var site=world.Sites[world.CourtById(2)!.Site];
                camera=new((float)site.X,(float)site.Y);zoom=.65f;QueueRedraw();return;
            }
            var s=world.CourtById(2)!;
            var f=s.Formation!;
            switch(probeStep){
                case 2:
                    Snapshot("array-peace");
                    Expect(world.DeclareWar(world.CourtById(1)!,s)&&world.ArrayActive(s),"战时封阵");
                    break;
                case 3:
                    Snapshot("array-full");
                    f.Hp[1]=f.Hp[2]=0;f.Hp[3]/=2;
                    break;
                case 4:
                    Snapshot("array-damage");
                    var node=world.Maps[0].Point(f.Nodes[3]);
                    camera=new((float)node.X,(float)node.Y);zoom=2;pointer=CellScreen(world.Maps[0],f.Nodes[3])-new Vector2(0,26);
                    break;
                case 5:
                    Snapshot("array-stone");
                    GD.Print("ARRAY COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ARRAY FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
