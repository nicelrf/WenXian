using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    // Real landscapes, including trees in the foreground, high ridges,
    // water on two sides and the second/third gates of larger regions.
    static readonly (int seed,int width,int entry)[] gateValleys=[
        (747,128,0),(759,128,0),(807,256,1),(792,128,0),
        (725,128,0),(716,128,0),(732,128,0),(749,128,0),
        (804,256,1),(802,256,1),(805,256,1),(808,768,2)];
    void GateSweep(){
        if(++captureFrame%5!=0)return;
        try{
            int step=++probeStep;
            int Human()=>world.HumanMountainGates[0];
            void Valley(int seed,int width){
                world=new(seed,0,rules,new(rules.Default){["risk"]=0,["visitors"]=0,["wildsVisit"]=0},
                    [Region.Generate(seed,0,width,width)],greatWild:true);
                EnterWorld();Speed(0);toastLife=0;
            }
            void Frame(int site,float scale,float x=720,float y=502){
                SwitchMap(world.Area[site]);zoom=scale;
                var pos=world.Sites[site];
                camera=new(pos.X+(720-x)/zoom,pos.Y+(450-y)/zoom);
            }
            if(step>1){
                int frame=step-1;
                Snapshot($"{frame:D2}");
                if(view==Page.Game){
                    var props=scenery.Where(p=>p.MountainGate>=0).ToArray();
                    var boxes=hits.Take(terrainHitCount).Select(h=>h.r).Where(r=>r.Size.Y==27&&r.Size.X>=105).ToArray();
                    int models=frame switch{21=>8,22 or 33 or 42=>0,46=>2,_=>1};
                    int names=frame switch{21=>8,22=>3,42 or 46=>2,26 or 32 or 33 or 38 or 39=>0,_=>1};
                    Expect(props.Length==models&&boxes.Length==names,
                        $"frame {frame} seed {world.Seed} map {current} zoom {zoom:F3} models {props.Length} labels {boxes.Length}");
                    foreach(var box in boxes){
                        if(box.Position.X<0||box.End.X>(Inspecting?ProfileLeft:1440)||box.End.Y>804||
                            mapLabelBounds.Any(b=>b!=box&&b.Intersects(box)))
                            throw new Exception($"frame {frame} misplaced label {box}");
                    }
                    if(frame<=20||frame is >=40 and <=41 or >=43 and <=44){
                        var gate=props.Single();
                        foreach(int rise in new[]{13,25,40}){
                            var center=gate.Foot-V.Down*rise*zoom;
                            if(scenery.Any(p=>p.Canopy&&p.Foot.Y>gate.Foot.Y&&SolidProp(p,center)))
                                throw new Exception($"frame {frame} blocked gate at height {rise}");
                        }
                    }
                    if(frame==10)Expect(scenery.Any(p=>p.Sprite==art.Cascade&&
                        p.Foot.DistanceTo(props.Single().Foot)<100*zoom),"keep the falls beside the gate");
                    if(frame==45){
                        int k=world.Cell(Human())+129;
                        Expect(SpringAt(world.Maps[0],k)&&!VisibleCascadeAt(world.Maps[0],k)&&
                            !scenery.Any(p=>p.Sprite==art.Cascade&&p.Foot.DistanceTo(props.Single().Foot+V.Down*45*zoom)<1),
                            "edited cliff kept clear of the passage");
                    }
                    if(frame==25)Expect(rendered.Any(p=>p.id==selected),"selected cultivator in passage");
                }
            }
            if(step<=gateValleys.Length){
                var (seed,width,entry)=gateValleys[step-1];
                Valley(seed,width);Frame(world.HumanMountainGates[entry],2.4f);
            }else if(step<=20){
                Frame(world.MountainGates[step-13],2.4f);
            }else switch(step){
                case 21:SwitchMap(world.GreatWildMap);break;
                case 22:SwitchMap(0);break;
                case 23:Valley(747,128);Frame(Human(),.95f);break;
                case 24:Frame(Human(),4);break;
                case 25:{
                    var p=world.SpawnAt(0,world.Cell(Human()),new BirthPlan{Name="林青禾",Roots=1});
                    Select(p.Id,false);Frame(Human(),3);break;
                }
                case 26:Frame(Human(),2,1160,438);break;
                case 27:selected=following=0;Frame(Human(),2,1160,438);break;
                case 28:DoubleClick(1160,491);break;
                case 29:
                    Expect(view==Page.GreatWild&&mountainGateList&&mountainEntryPick==Human(),"right side human gate selected");
                    Open(Page.Game);Frame(Human(),2,69,438);break;
                case 30:Frame(Human(),2,805,749);break;
                case 31:littleHud=false;Frame(Human(),1,549,168);break;
                case 32:littleHud=true;Frame(Human(),2,1450,438);break;
                case 33:Frame(Human(),2,1730,438);break;
                case 34:Frame(Human(),.13f);break;
                case 35:Frame(world.MountainGates[1],1,1130,450);break;
                case 36:DoubleClick(1130,483);break;
                case 37:
                    Expect(view==Page.GreatWild&&mountainGateList&&mountainGatePick==world.MountainGates[1],"right side mountain gate selected");
                    Open(Page.Game);
                    Expect(world.Possess(world.People.First()),"possession control strip");
                    Frame(Human(),2,438,628);break;
                case 38:Frame(Human(),2,438,688);break;
                case 39:
                    world.ReleasePossession();ResetControlView();
                    littleHud=false;Frame(Human(),2,320,275);compassOpen=true;break;
                case 40:Valley(842,256);Frame(Human(),3);break;
                case 41:Valley(819,256);Frame(world.HumanMountainGates[1],3);break;
                case 42:Frame(world.HumanMountainGates[1],.119f,720,300);break;
                case 43:Valley(878,256);Frame(world.HumanMountainGates[1],3);break;
                case 44:Valley(854,256);Frame(world.HumanMountainGates[1],3);break;
                case 45:{
                    // An edited shoreline with the waterfall directly in front of the arch.
                    Valley(725,128);
                    var bytes=world.Maps[0].Cells.ToArray();
                    int k=world.Cell(Human())+129;
                    bytes[k]=3;bytes[k+1]=bytes[k+128]=bytes[k+129]=0;
                    world.Reshape(0,bytes);
                    Frame(Human(),2.4f);break;
                }
                case 46:Valley(819,256);Frame(world.HumanMountainGates[1],.12f,720,300);break;
                case 47:
                    GD.Print("GATE SWEEP DONE");GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }
}
