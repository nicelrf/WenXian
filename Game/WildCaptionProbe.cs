using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    WildBeast[] captionPatrol=[];
    WildBeast captionBoss=null!;
    WildBeast captionFoothill=null!;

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
                case 2:{
                    Expect(captionPatrol.Length>=2,"现行十万大山生成了巡山兽群");
                    CheckWildCaptionLayout(0,"01-patrol-idle");
                    var b=captionPatrol[0];
                    b.Charge=world.Tick;b.Strike=world.Tick+17;
                    b.Aim=captionPatrol[1].Cell;
                    zoom=1.25f;
                    break;
                }
                case 3:{
                    CheckWildCaptionLayout(0,"02-windup-full-health");
                    var b=captionPatrol[0];
                    b.Hp=.62;b.Hit=world.Tick;
                    break;
                }
                case 4:{
                    CheckWildCaptionLayout(1,"03-windup-wounded",small:true);
                    foreach(var beast in captionPatrol){
                        beast.Charge=world.Tick;beast.Strike=world.Tick+17;beast.Aim=beast.Cell;
                        beast.Hp=.55;beast.Hit=world.Tick;
                    }
                    zoom=.65f;
                    break;
                }
                case 5:
                    CheckWildCaptionLayout(captionPatrol.Length,"04-patrol-packed",small:true);
                    ViewWild(captionBoss.Map,captionBoss.Cell);
                    break;
                case 6:
                    CheckWildCaptionLayout(0,"05-boss-idle");
                    captionBoss.Hit=world.Tick;captionBoss.Hp=.74;
                    break;
                case 7:
                    CheckWildCaptionLayout(1,"06-boss-combat");
                    Expect(wildCaptionBoxes[0].Size.Y==Mathf.Ceil(serif.GetHeight(WildBossNameSize))+WildHealthHeight+1,"首领只有单行名字和血线");
                    zoom=.28f;
                    break;
                case 8:
                    pointer=beastBounds[captionBoss.Id].GetCenter();
                    break;
                case 9:{
                    Expect(WildAtPointer()==captionBoss&&hintTitle.Contains(captionBoss.Name),"远景悬停可查首领，当前提示 "+hintTitle);
                    if(!hintLayer.Visible&&Time.GetTicksMsec()-hintSince<1000){probeStep--;break;}
                    Expect(hintLayer.Visible,"首领提示已显示");
                    CheckWildCaptionLayout(0,"07-overview-hover");
                    const int seed=381907;
                    var map=Region.Generate(seed,0,128,128);
                    world=new World(seed,0,rules,new(rules.Default){["visitors"]=0},[map],greatWild:true);
                    world.Advance(2*World.Year);
                    captionFoothill=world.BeastsOn(world.GreatWildMap).First(b=>b.Mountain&&!b.Boss);
                    EnterWorld();Speed(0);ViewWild(world.GreatWildMap,captionFoothill.Cell);
                    var point=world.Maps[world.GreatWildMap].Point(captionFoothill.Cell);
                    camera=new V(point.X,point.Y)+(LayoutCenter-new V(ViewLeft+52,365))/zoom;
                    pointer=new V(-500,-500);
                    break;
                }
                case 10:{
                    var area=beastBounds[captionFoothill.Id];
                    pointer=(from x in Enumerable.Range(1,7) from y in Enumerable.Range(1,7)
                             select area.Position+area.Size*new V(x/8f,y/8f)).First(p=>{
                        pointer=p;return WildAtPointer()==captionFoothill;
                    });
                    break;
                }
                case 11:
                    Expect(hintTitle.Contains(captionFoothill.Name),"十万大山普通妖兽可悬停查名字，当前提示 "+hintTitle);
                    if(!hintLayer.Visible&&Time.GetTicksMsec()-hintSince<1000){probeStep--;break;}
                    Expect(hintLayer.Visible,"小怪提示已显示");
                    CheckWildCaptionLayout(0,"08-foothills-hover");
                    pointer=new V(-500,-500);
                    captionFoothill.Hp=.48;captionFoothill.Hit=world.Tick;
                    break;
                case 12:
                    CheckWildCaptionLayout(1,"09-foothills-wounded",small:true);
                    break;
                case 13:{
                    for(int i=0;i<200;i++){
                        world.Advance(1);
                        Expect(!world.BeastsOn(0).Any(),"人界无妖兽");
                    }
                    GD.Print("WILD CAPTIONS PASS");running=false;GetTree().Quit();
                    break;
                }
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("WILD CAPTIONS FAILED ",e);running=false;GetTree().Quit(1);}
    }

    void CheckWildCaptionLayout(int count,string image,bool small=false){
        Expect(wildCaptionBoxes.Count==count&&wildCaptionBoxes.All(r=>displayBounds.Encloses(r)),"妖兽状态显示数量与位置正确 "+image);
        if(small)Expect(wildCaptionBoxes.All(r=>r.Size==new V(WildHealthWidth,WildHealthHeight)),"小怪头顶仅有细血线");
        for(int i=0;i<wildCaptionBoxes.Count;i++)for(int j=0;j<i;j++)
            if(wildCaptionBoxes[i].Intersects(wildCaptionBoxes[j]))throw new InvalidDataException("妖兽状态重叠 "+image);
        Snapshot(image);
    }
}
