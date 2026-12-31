using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void PassageProbe(){
        if(++captureFrame%5!=0)return;
        try{
            void Look(int site){
                var door=world.Sites[site];
                camera=new(door.X,door.Y-18);carry=.5;
            }
            switch(++probeStep){
                case 1:{
                    seed=418;
                    world=new World(seed,0,rules,new(rules.Default){
                        ["visitors"]=0,["risk"]=0,["settle"]=0,["sectChance"]=0,["artisanRate"]=0,
                        ["shopChance"]=0,["mineWill"]=0,["plunder"]=0,["wildsVisit"]=0
                    },[Region.Generate(seed,0,128,128)],greatWild:true);
                    int gate=world.HumanMountainGates.First();
                    foreach(var site in new[]{gate,world.Mines.Values.First().Mouth}){
                        for(int j=0;j<18;j++){
                            var actor=world.SpawnAt(0,world.Cell(site));
                            if((j&1)==0)actor.Act=Work.Meditate;
                            actor.Until=5*World.Year;
                        }
                    }
                    world.Advance(3);
                    EnterWorld();SwitchMap(0);Speed(0);zoom=1.45f;labels=false;toastLife=0;
                    Look(gate);break;
                }
                case 2:case 3:{
                    int active=rendered.Count(r=>!r.tiny&&world.Get(r.id) is {} p&&world.SteppingAside(p));
                    GD.Print($"PASSAGES seed={seed} tick={world.Tick} visible_walkers={active}");
                    Expect(active>0,"镜头内有人正在腾出通路");
                    if(probeStep==2){
                        Snapshot("gate-start");Look(world.Mines.Values.First().Mouth);
                    }else{
                        Snapshot("mine-start");world.Advance(World.Year);
                    }
                    break;
                }
                case 4:{
                    int left=world.People.Count(p=>{
                        var foot=world.MotionAt(p);
                        return world.InPassage(0,foot.X,foot.Y);
                    });
                    GD.Print($"PASSAGES tick={world.Tick} population={world.People.Count} remaining={left} hash={Storage.Hash(world)}");
                    Expect(left==0&&world.People.Count==36,"矿洞和界门周围全部腾空");
                    Snapshot("mine-clear");Look(world.HumanMountainGates.First());break;
                }
                case 5:Snapshot("gate-clear");Press(Key.F3);break;
                case 6:ClickGroup("行路与奔跑");break;
                case 7:
                    Expect(fieldKeys.Contains("vpassageRadius"),"通路禁停半径可见");
                    Expect(fieldKeys.Contains("vidleYears"),"无效等待上限可见");
                    Snapshot("passage-rules");
                    GD.Print("PASSAGES COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("PASSAGES FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
