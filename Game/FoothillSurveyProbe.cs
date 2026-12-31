using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void FoothillSurveyProbe(){
        try{
            if(probeStep==0){
                world=new World(207,120,rules,maps:[Region.Generate(207,0,256,256)],greatWild:true);
                EnterWorld();Speed(0);probeStep=1;
            }
            if(probeStep==1){
                world.Advance(World.Month);
                var p=world.People.FirstOrDefault(a=>a.Errand==FieldErrand.Prospect&&
                    a.RidgeSearch is {Ridge:>=0,Last:>=0,Target:>=0}&&a.Prospects.Count==0);
                if(p==null&&world.Tick<15*World.Year)return;
                Expect(p!=null,"自然选定山脉并继续下一段，尚未发现具体矿口");
                Select(p!.Id);OpenField(0);toastLife=0;
                savedState=Storage.Hash(world);probeStep=2;
                GD.Print($"FOOTHILL SURVEY tick={world.Tick} person={p.Id} {p.Why}");
            }
            pointer=new(800,414);
            QueueRedraw();
            if(!hintLayer.Visible||!hintTitle.StartsWith("灵石压力")){
                if(++captureFrame>300)throw new Exception("未显示灵石压力");
                return;
            }
            if(++probeStep<5)return;
            Expect(hintText.Contains("逐段勘察")&&Storage.Hash(world)==savedState,"压力提示展示正在巡查的目标");
            Snapshot("foothill-survey");
            GD.Print("FOOTHILL SURVEY COMPLETE");running=false;GetTree().Quit();
        }catch(Exception error){GD.PrintErr("FOOTHILL SURVEY FAILED ",error);running=false;GetTree().Quit(2);}
    }
}
