using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void ProgressionTest(){
        if(++captureFrame%5!=0)return;
        try{
            var p=world.Get(1)!;
            switch(++probeStep){
                case 1:{
                    const int w=64;
                    var cells=Enumerable.Repeat((byte)Ground.Grass,w*w).ToArray();
                    for(int i=0;i<cells.Length;i++){
                        int x=i%w,y=i/w;
                        if(Math.Abs(x-32-2*Math.Sin(y*.4))<=5)cells[i]=0;
                        else if((x+3*y)%5==0&&y!=32)cells[i]=(byte)Ground.Wood;
                    }
                    var map=Region.Generate(418,0,w,w,pixels:cells);
                    world=new World(418,0,rules,maps:[map]);EnterWorld();Speed(0);labels=false;
                    p=world.SpawnAt(0,32*w+20,new BirthPlan{Name="沈闻雪",Woman=true,Roots=1});
                    Select(1);zoom=1.85f;Track(p);toastLife=0;break;
                }
                case 2:Click(1105,300);break;
                case 3:
                    Expect(part==7&&world.RealmName(p)=="炼气一层"&&world.Stats(p).Health==100,"initial attributes");
                    Snapshot("qi");Click(1235,772);break;
                case 4:
                    Expect(p.PlannedPath==Discipline.Spirit&&p.Path==Discipline.None,"spirit path preselected");
                    p.Xp=900;toastLife=0;break;
                case 5:
                    Expect(world.RealmName(p)=="炼气圆满","realm stamp at nine hundred");
                    Snapshot("choice");Click(1365,ProfileTabsY+30);break;
                case 6:if(!AtGrants())break;Click(1181,742);probeStep=30;break;
                case 31:
                    Expect(view==Page.Treasury&&giftAmount=="1"&&focusItem?.Key==World.BoatKey&&p.Boat==0,"preview a single boat without granting it");
                    Click(620,795);break;
                case 32:Press(Key.Escape);probeStep=6;break;
                case 7:
                    Expect(p.Boat>0&&p.Sword==0&&world.Send(p,world.Locate(0,32*64+44),false)&&p.Mode==Way.Boat,"grant boat and use it");
                    world.Advance(p.Until/2);Track(p);toastLife=0;Press(Key.F5);savedState=Storage.Hash(world);break;
                case 8:
                    Load("quick");Select(1);Speed(0);toastLife=0;zoom=2;Track(world.Get(1)!);break;
                case 9:
                    Expect(Storage.Hash(world)==savedState&&world.MotionAt(p).Airborne,"reload in midair");
                    Snapshot("boat");world.Advance(p.Until-world.Tick);Click(1365,ProfileTabsY+30);break;
                case 10:Expect(part==HeavenPart,"heaven menu after landing");Click(1050,831);probeStep=17;break;
                case 18:Expect(view==Page.Divine&&divinePage==0,"vital editor");Snapshot("promotion");Click(356,569);probeStep=26;break;
                case 27:Click(1232,811);probeStep=18;break;
                case 19:Expect(view==Page.Confirm&&dialogText.Contains("筑基"),"confirm the next rank");Press(Key.Escape);break;
                case 20:Expect(view==Page.Divine&&p.Rank==0&&p.Xp==900,"cancel keeps rank and progress");Click(1232,811);break;
                case 21:Click(930,534);break;
                case 22:Expect(view==Page.Divine&&divineSuccess&&divineRank==1&&divinePath==Discipline.Spirit&&divineFields["修为"]=="0","editor refreshed after promotion");
                    Snapshot("promoted");Press(Key.Escape);probeStep=10;break;
                case 11:
                    Expect(p.Rank==1&&p.Path==Discipline.Spirit&&p.Spirit==100,"promote using planned path");
                    Click(1105,300);toastLife=0;break;
                case 12:
                    Expect(part==7,"foundation attributes");Snapshot("foundation");
                    world.Promote(p,true);break;
                case 13:
                    Expect(world.Range(p)==400,"natural core escape");Snapshot("core");
                    world.Promote(p,true);world.Promote(p,true);break;
                case 14:
                    Expect(p.Rank==4&&world.Stats(p).Health>1e12,"top realm stats");
                    Snapshot("peak");Click(1273,343);probeStep=23;break;
                case 24:
                    Expect(Inspecting&&part==3,"inspect peak arts");savedState=Storage.Hash(world);
                    toastLife=0;Click(1290,839);break;
                case 25:
                    Expect(Inspecting&&part==3&&Storage.Hash(world)==savedState,"no insight at the highest realm");
                    Snapshot("peak-insight");Click(1365,ProfileTabsY+30);probeStep=14;break;
                case 15:Click(1050,831);probeStep=22;break;
                case 23:Expect(view==Page.Divine&&divineRank==4,"peak vital editor");
                    Snapshot("peak-editor");Click(1005,727);probeStep=15;break;
                case 16:Expect(p.Rank==4&&view==Page.Divine,"top realm has no promotion");Press(Key.Escape);break;
                case 17:Expect(Inspecting&&part==HeavenPart,"escape returns to heaven");GD.Print("PROGRESSION COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("PROGRESSION FAILED ",e);running=false;GetTree().Quit(2);}
    }
}

