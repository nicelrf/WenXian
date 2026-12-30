using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    WildBeast[] captionPatrol=[];
    WildBeast captionBoss=null!;

    void WildCaptionProbe(){
        if(++captureFrame%6!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    const int seed=418;
                    world=new World(seed,0,rules,new(rules.Default){["visitors"]=0},
                        [Region.Generate(seed,0,128,128)],greatWild:true);
                    EnterWorld();Speed(0);
                    var beasts=world.BeastsOn(world.GreatWildMap).ToArray();
                    captionPatrol=beasts.Where(b=>b.Scout?.Team==0).ToArray();
                    captionBoss=beasts.Single(b=>b.Kind==6&&!b.Mountain);
                    var map=world.Maps[world.GreatWildMap];
                    ViewWild(world.GreatWildMap,captionPatrol[0].Cell);
                    var points=captionPatrol.Select(b=>map.Point(b.Cell)).ToArray();
                    camera=new V((float)points.Average(p=>p.X),(float)points.Average(p=>p.Y)-28);
                    zoom=1.8f;pointer=new V(-500,-500);toastLife=0;
                    break;
                }
                case 2:
                    Expect(captionPatrol.Length>=2,"现行十万大山生成了巡山兽群");
                    CheckWildCaptionLayout(captionPatrol.Length,"01-patrol-near");
                    zoom=1.25f;
                    break;
                case 3:{
                    CheckWildCaptionLayout(captionPatrol.Length,"02-patrol-middle");
                    var b=captionPatrol[0];
                    b.Charge=world.Tick;b.Strike=world.Tick+17;
                    b.Aim=captionPatrol[1].Cell;b.Hp=.62;
                    break;
                }
                case 4:{
                    var b=captionPatrol[0];
                    string cast=WildCaptionCast(b);
                    Expect(WildCaptionName(b)==b.Name&&cast.EndsWith("1.7 秒")&&
                        wildCaptionBoxes.Any(r=>r.Size.X>=Measure(cast,WildCastSize)+24&&r.Size.Y>=
                            body.GetHeight(WildNameSize)+body.GetHeight(WildCastSize)+12),"蓄力时同时显示原名、完整招式和倒计时");
                    CheckWildCaptionLayout(captionPatrol.Length,"03-patrol-windup");
                    foreach(var beast in captionPatrol){
                        beast.Charge=world.Tick;beast.Strike=world.Tick+17;beast.Aim=beast.Cell;
                    }
                    zoom=.65f;
                    break;
                }
                case 5:
                    CheckWildCaptionLayout(captionPatrol.Length,"04-patrol-packed");
                    ViewWild(captionBoss.Map,captionBoss.Cell);
                    break;
                case 6:
                    Expect(wildCaptionBoxes.Any(r=>r.Size.X>=Measure(WildCaptionName(captionBoss),WildNameSize)+24),"首领全名与前缀在名牌内");
                    CheckWildCaptionLayout(1,"05-boss");
                    zoom=.28f;
                    break;
                case 7:
                    Expect(wildCaptionBoxes.Count==0,"远景无大批常驻名牌");
                    pointer=beastBounds[captionBoss.Id].GetCenter();
                    break;
                case 8:{
                    Expect(WildAtPointer()==captionBoss,"远景可悬停定位首领");
                    CheckWildCaptionLayout(1,"06-overview-hover");
                    const int seed=381907;
                    var map=Region.Generate(seed,0,128,128);
                    world=new World(seed,0,rules,new(rules.Default){["visitors"]=0},[map]);
                    world.Advance(2*World.Year);
                    var beast=world.BeastsOn(0).First(b=>b.Mountain&&!b.Boss);
                    EnterWorld();Speed(0);ViewWild(0,beast.Cell);
                    var point=map.Point(beast.Cell);
                    camera=new V(point.X,point.Y)+(LayoutCenter-new V(ViewLeft+30,365))/zoom;
                    pointer=new V(-500,-500);
                    break;
                }
                case 9:
                    Expect(wildCaptionBoxes.Any(r=>r.Position.X<ViewLeft+120),"人界山野小怪在窗口边缘也能显示全名");
                    CheckWildCaptionLayout(1,"07-human-foothills-edge");
                    GD.Print("WILD CAPTIONS PASS");running=false;GetTree().Quit();
                    break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("WILD CAPTIONS FAILED ",e);running=false;GetTree().Quit(1);}
    }

    void CheckWildCaptionLayout(int minimum,string image){
        Expect(wildCaptionBoxes.Count>=minimum&&wildCaptionBoxes.All(r=>displayBounds.Encloses(r)),"名牌完整留在画面内 "+image);
        for(int i=0;i<wildCaptionBoxes.Count;i++)for(int j=0;j<i;j++)
            if(wildCaptionBoxes[i].Intersects(wildCaptionBoxes[j]))throw new InvalidDataException("名牌重叠 "+image);
        Snapshot(image);
    }
}
