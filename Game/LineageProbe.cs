using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    // Isolated viewport regression. Optional before.wxs comes from --lineage-observe.
    void LineageTest(){
        if(++captureFrame%5!=0)return;
        try{
            var p=world.Get(selected)!;
            void Done(){GD.Print("LINEAGE COMPLETE");running=false;GetTree().Quit();}
            switch(++probeStep){
                case 1:
                    world=new World(710,0,rules,new(rules.Default){["insight"]=0,["risk"]=0,["take"]=100});
                    p=world.SpawnOnLand();
                    for(int i=0;i<3;i++){
                        world.SeedHistoricalArt(p);var f=world.Laws[i];
                        f.Power=20;f.Cost=20;f.Down=i==0?1:0;f.Up=i==0?0:1;
                    }
                    p.ManualArts=true;
                    p.Values=[90,80,15,15,15,15,15,15];p.Stress=62;
                    var pupil=world.SpawnOnLand();world.Apprentice(p,pupil,true);world.BeginLesson(p,pupil,0);
                    EnterWorld();Speed(0);Select(p.Id);toastLife=0;pointer=new(10,10);
                    savedState=Storage.Hash(world);break;
                case 2:Click(1276,ProfileTabsY+30);break;
                case 3:Expect(part==3,"profile arts");Click(1070,840);break;
                case 4:
                    Expect(view==Page.Cultivation&&world.Bonus(p,0)==.275&&savedState==Storage.Hash(world),"inspection is read only");
                    Snapshot("three");Click(1194,438);break;
                case 5:Expect(p.Suspended?.Contains(2)==true&&world.Bonus(p,0)==.25,"stop");Snapshot("paused");Click(1194,438);break;
                case 6:Expect(savedState==Storage.Hash(world),"restart is reversible");Click(621,438);break;
                case 7:Expect(p.Arts[0]==1,"switch primary");Click(621,438);break;
                case 8:Expect(p.Arts[0]==0,"restore primary");Click(1116,108);break;
                case 9:Expect(view==Page.Cultivation,"no stress shortcut");Snapshot("stress");Click(994,108);break;
                case 10:Expect(view==Page.Cultivation,"no cultivation shortcut");Click(478,214);break;
                case 11:Expect(view==Page.Law&&lawId==0&&studying.Count==1&&holders.Count==1,"only the founder is a holder");Click(658,318);break;
                case 12:Expect(lawMode==3,"learner roster");Snapshot("learning");Press(Key.Escape);break;
                case 13:Expect(view==Page.Cultivation&&Storage.Hash(world)==savedState,"views do not advance time");Press(Key.Escape);break;
                case 14:
                    Expect(view==Page.Game&&part==3,"return to original tab");
                    world.Advance(p.Until-world.Tick);
                    var student=world.Get(2)!;
                    world.Die(p,"寿元已尽");world.Die(student,"寿元已尽");
                    var finder=world.SpawnOnLand();world.Advance(World.Month);
                    Expect(finder.Arts.Count==1&&world.Laws[0].Lineage.Count==4,"interrupted lineage recovered");
                    Select(finder.Id);part=3;break;
                case 15:Click(1361,459);break;
                case 16:Expect(view==Page.Law&&lawGenerations[lawGeneration]==3&&lawFocus==3,"locate current holder");Click(1072,423);break;
                case 17:Expect(lawFocus==2&&lawGenerations[lawGeneration]==2,"trace predecessor");Click(525,315);break;
                case 18:Expect(interruptions.Count==2&&lawMode==2,"interruption and recovery");Snapshot("relic");Click(1032,481);break;
                case 19:Expect(lawMode==0&&lawFocus==3,"jump to generation");Click(902,318);break;
                case 20:Expect(lawGenerations[lawGeneration]==2,"previous generation");Click(1163,317);break;
                case 21:{
                    Expect(lawGenerations[lawGeneration]==3,"next generation");
                    var file=System.IO.Path.Combine(capture,"before.wxs");
                    if(!File.Exists(file)){Done();break;}
                    world=Storage.Read(file,rules);
                    EnterWorld();Speed(0);Select(129);part=3;toastLife=0;pointer=new(10,10);savedState=Storage.Hash(world);break;
                }
                case 22:Expect(p.Devil&&p.Arts.Count>=2,"natural crisis");Snapshot("bai");Click(1070,839);break;
                case 23:Snapshot("crisis");Click(476,212);break;
                case 24:Expect(lawFocus==129&&lawGenerations[lawGeneration]==9,"natural ninth generation");Snapshot("ninth");Click(1060,427+(lawPositions[129].offset%6)*60);break;
                case 25:Expect(lawFocus==528&&lawGenerations[lawGeneration]==8,"natural source");Snapshot("eighth");Press(Key.Escape);break;
                case 26:
                    Expect(view==Page.Cultivation&&savedState==Storage.Hash(world),"natural pages read only");
                    world.Advance(10*World.Year);break;
                case 27:Expect(p.DarkPath&&!p.Devil,"lucid after ten years");Snapshot("lucid");world.Advance(27*World.Year);break;
                case 28:Expect(!p.DarkPath&&p.Scar,"left path, scar remains");Snapshot("clear");SeeLaw(world.Laws[3]);break;
                case 29:Click(538,317);break;
                case 30:Expect(lawMode==2&&interruptions.Count>=2,"natural rediscovery");Snapshot("history");Done();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("LINEAGE FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
