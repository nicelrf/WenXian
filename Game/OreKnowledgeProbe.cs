using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    // Find a real savings plan on generated islands. No injected opinions,
    // equipment or market listings.
    void OreKnowledgeProbe(){
        try{
            if(probeStep==0){
                world=new World(207,140,rules,maps:[Region.Generate(207,0,96,96)],greatWild:true);
                EnterWorld();Speed(0);probeStep=1;
            }
            if(probeStep==1){
                world.Advance(World.Month);
                var p=world.People.FirstOrDefault(a=>a.CrossingGoal is {Price:>0}&&a.Cargo.Count==0&&world.LocalOreDoubt(a)==98);
                if(p==null&&world.Tick<=World.Year*50)return;
                Expect(p!=null,"自然形成贫矿共识和购置渡海法器计划");
                Select(p!.Id);OpenField(0);toastLife=0;
                savedState=Storage.Hash(world);probeStep=2;
                GD.Print($"ORE KNOWLEDGE tick={world.Tick} actor={p.Id} goal={world.SavingFor(p)}");
            }
            pointer=new(800,414);QueueRedraw();
            if(!hintLayer.Visible||!hintTitle.StartsWith("灵石压力")){
                if(++captureFrame>300)throw new Exception("未显示灵石压力说明");
                return;
            }
            if(++probeStep<5)return;
            Expect(hintText.Contains("勘察")&&hintText.Contains("渡海")&&Storage.Hash(world)==savedState,
                "悬停同时展示筹资与勘矿判断，不修改世界");
            Snapshot("ore-knowledge");GD.Print("ORE KNOWLEDGE COMPLETE");
            running=false;GetTree().Quit();
        }catch(Exception e){GD.PrintErr("ORE KNOWLEDGE FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
