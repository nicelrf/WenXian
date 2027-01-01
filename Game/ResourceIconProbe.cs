using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    int pinTarget;
    void ResourceIconProbe(){
        if(++captureFrame%6!=0)return;
        try{
            void Smallest(){
                var pos=new Vector2(720,450);
                GetViewport().PushInput(new InputEventMouseButton{Position=pos,GlobalPosition=pos,ButtonIndex=MouseButton.WheelDown,Pressed=true},true);
                pointer=new(1150,235);
            }
            var m=world.Maps[current];
            var visible=resourcePins.Take(pinCount).Where(p=>p.Bounds.HasArea()).ToList();
            void CheckTotals(){
                int count=world.Mines.Values.Count(o=>world.Area[o.Site]==current);
                int displayed=visible.Where(p=>p.Sign<=MapSign.Spent).Sum(p=>p.Count);
                Expect(count==displayed,$"{m.Width} at {zoom:P3}, {displayed}/{count} mines represented");
                Expect(visible.All(p=>visible.All(q=>q==p||!p.Bounds.Intersects(q.Bounds))),"separate icon hit areas");
                int gates=world.HumanMountainGates.Count(g=>world.Area[g]==current);
                int shown=hits.Take(terrainHitCount).Count(h=>h.r.Size.Y==27&&h.r.Size.X>=105);
                Expect(gates==shown,$"gate labels {shown}/{gates}");
            }
            void CheckMineColors(){
                // Sample the rendered crystals above the stone base. The grade
                // data and hit areas can be correct even when the shader draws black.
                using var frame=GetViewport().GetTexture().GetImage();
                var scale=GetViewport().GetStretchTransform().Scale;
                bool Matches(Vector2 center,int grade){
                    float hue=minerals[grade].H;
                    int matches=0;
                    for(int y=-12;y<0;y++)for(int x=-9;x<9;x++){
                        var p=(Vector2I)((Position+center+new Vector2(x+.5f,y+.5f))*scale);
                        var c=frame.GetPixelv(p);
                        if(c.V>.65f&&c.S>.18f&&Math.Abs(c.H-hue)<.06f)matches++;
                    }
                    return matches>=18;
                }
                int first=showResources?474:615;
                for(int i=0;i<4;i++)Expect(Matches(new(first+76*i,775),i),gradeKey[i]+" legend color");
                Expect(visible.Where(p=>p.Sign<=MapSign.Violet).All(p=>Matches(p.Center.Round(),(int)p.Sign)),
                    "mine and cluster colors match their grades");
            }
            void InspectPin(MapPin pin){
                var point=pin.Bounds.GetCenter();
                pinTarget=pin.Id;
                DoubleClick(point.X,point.Y);
            }
            switch(++probeStep){
                case 1:
                    seed=418;
                    world=new World(seed,0,rules,new(rules.Default){["visitors"]=0},
                        [Region.Generate(seed,0,512,512),Region.Generate(seed,1,128,128),Region.Generate(seed,2,2500,2500),
                         Region.Generate(seed,3,1000,1000),Region.Generate(seed,4,5000,5000)],greatWild:true);
                    EnterWorld();Speed(0);toastLife=0;pointer=new(1150,235);savedState=Storage.Hash(world);break;
                case 2:CheckTotals();Snapshot("home");Smallest();break;
                case 3:
                    Expect(Math.Abs(zoom-.84f*Fit(m))<.00001f,"wheel at minimum zoom");
                    CheckTotals();
                    Snapshot("minimum");Press(Key.F2);break;
                case 4:Click(122,154);break;
                case 5:Expect(showResources,"F2 resources on");pointer=new(1150,235);break;
                case 6:Snapshot("resources");Press(Key.F2);break;
                case 7:
                    CheckTotals();Snapshot("layer");CheckMineColors();
                    Expect(visible.Any(p=>p.Sign==MapSign.Pine)&&visible.Any(p=>p.Sign==MapSign.Lotus),"forest and ripe herb signs");
                    Expect(visible.Where(p=>p.Sign==MapSign.Lotus).All(p=>p.Herb.Ready(world.Tick)),"no dormant herb signs");
                    // A small wilderness can legitimately have only isolated
                    // deposits. Exercise grouping on the generated 1000-cell map.
                    SwitchMap(3);Smallest();break;
                case 8:
                    CheckTotals();
                    Expect(visible.Any(p=>p.Count>1),"natural ore cluster at overview");
                    pointer=visible.First(p=>p.Count>1).Bounds.GetCenter();break;
                case 9:Expect(overPin&&hintTitle.Contains("矿群"),"group tooltip");Snapshot("hover");InspectPin(visible.First(p=>p.Count>1));break;
                case 10:
                    Expect(view==Page.Game&&zoom>Fit(m)*3,"double-click a group to zoom");Snapshot("expanded");
                    InspectPin(visible.First(p=>p.Sign<=MapSign.Violet&&p.Count==1));break;
                case 11:
                    Expect(view==Page.Field&&sub==2&&fieldSite==pinTarget,"double-click reaches the matching mine");
                    Snapshot("mine");Back();SwitchMap(0);Smallest();break;
                case 12:InspectPin(visible.First(p=>p.Sign==MapSign.Pine));break;
                case 13:
                    Expect(zoom>1,"forest close-up");SwitchMap(0);Smallest();break;
                case 14:
                    var plant=visible.First(p=>p.Sign==MapSign.Lotus);
                    InspectPin(plant);pinTarget=plant.Cell;break;
                case 15:
                    Expect(zoom>1&&highlightCell==pinTarget&&highlightMap==current,"herb close-up at the true harvest cell");
                    Snapshot("herb");herbNames=showResources=false;SwitchMap(1);Smallest();break;
                case 16:CheckTotals();Snapshot("small");SwitchMap(2);Smallest();break;
                case 17:CheckTotals();Snapshot("large");SwitchMap(3);Smallest();break;
                case 18:CheckTotals();Snapshot("medium");SwitchMap(4);Smallest();break;
                case 19:CheckTotals();Snapshot("vast");CheckMineColors();SwitchMap(world.GreatWildMap);Smallest();break;
                case 20:
                    Snapshot("mountain");
                    Expect(visible.Count==world.Mountains!.Dens.Count,$"all dens visible ({visible.Count})");
                    showResources=true;break;
                case 21:
                    Snapshot("mountain-layer");InspectPin(visible.First(p=>p.Sign==MapSign.Paw&&p.Id>7));break;
                case 22:
                    Expect(view==Page.GreatWild&&wildPick==pinTarget,"matching den selected");
                    Expect(Storage.Hash(world)==savedState,"zoom, markers and selection leave the world unchanged");
                    Back();SwitchMap(0);Smallest();showResources=false;break;
                case 23:
                    pinTarget=visible.First(p=>p.Count==1).Id;
                    world.Mines[pinTarget].Remaining=0;break;
                case 24:
                    Expect(visible.Any(p=>p.Sign==MapSign.Spent&&p.Id==pinTarget),"exhaustion at fixed camera");
                    world.Mines[pinTarget].Remaining=world.Mines[pinTarget].Full;break;
                case 25:
                    Expect(visible.All(p=>p.Sign!=MapSign.Spent),"refill at fixed camera");
                    GD.Print("RESOURCE ICONS COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("RESOURCE ICONS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
