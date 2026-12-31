using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    void WorldSizeTest(){
        if(++captureFrame%5!=0)return;
        try{
            void All(int side,int count)=>Expect(drafts.Count==count&&drafts.All(d=>d.Width==side&&d.Height==side&&
                d.Cells.Length==side*side&&d.Habitable>0&&d.Wild)&&widthText==side.ToString()&&heightText==side.ToString(),
                $"{count} maps at {side} square");
            var m=world.Maps[current];
            switch(++probeStep){
                case 1: ClickHome(0);break;
                case 2: All(512,3);Snapshot("default");Click(440,90);break;
                case 3: All(128,3);Click(770,90);break;
                case 4: All(1000,3);Click(276,167);break;
                case 5: All(1000,1);Click(930,90);break;
                case 6: All(2500,1);Click(1095,90);break;
                case 7:
                    All(5000,1);Expect(preview!.GetWidth()<=1380&&preview.GetHeight()<=792,"bounded preview for 25M cells");
                    Snapshot("daqian");Click(341,167);break;
                case 8: All(5000,2);untouched=drafts[0];ClickBearing(1,true);break;
                case 9:
                    Expect(pageMap==1&&fields[0].MaxLength==4&&fields[1].MaxLength==4,"four-digit custom dimensions");
                    widthText="5001";Click(961,173);break;
                case 10:
                    Expect(toast.Contains("5000")&&Draft.Width==5000,"reject invalid custom size");
                    widthText="5000";heightText="48";Click(961,173);break;
                case 11:
                    Expect(Draft.Height==48&&Draft.Width==5000&&drafts[0]==untouched,"rectangular local override");
                    Click(1090,91);break;
                case 12:
                    All(5000,2);Expect(drafts[0]==untouched,"unchanged region retained");
                    Click(1210,760);break;
                case 13:
                    if(variants.Count<6){probeStep--;break;}
                    Expect(variants.All(v=>v.map.Cells.Length==25_000_000&&v.image.GetWidth()<=1380)&&
                        variants.Select(v=>Geography.Shape(v.map.Seed)).Distinct().Count()==6,"six full-size reliefs");
                    alternative=variants[1].map;Snapshot("choices");Click(726,307);break;
                case 14:
                    Expect(Draft==alternative&&drafts[0]==untouched&&Draft.Width==5000,"use exact giant terrain from preview");
                    ClickBearing(0,true);break;
                case 15: Snapshot("two");Click(524,167);break;
                case 16:
                    All(5000,5);Snapshot("five");Click(312,760);break;
                case 17:
                    Expect(world.HumanMaps==5&&world.GreatWildMap==5&&world.Gates.Count==0&&world.Tick==0&&world.People.Count==0&&
                        m.Width==5000&&m.Height==5000&&speed==0&&zoom==Fit(m),"unlinked, paused giant world at full extent");
                    toastLife=0;pointer=new(1340,54);break;
                case 18:
                    if(current==0)Snapshot("overview");
                    if(current==1)Expect(m.Cells.SequenceEqual(alternative!.Cells),"chosen relief retained on entry");
                    Expect(fieldRegion==m&&fieldTexture!=null&&m.Width==5000&&m.Height==5000,"only active large field is resident · "+m.Name);
                    if(current<4)probeStep--;
                    Press(Key.Tab);break;
                case 19: Expect(current==world.GreatWildMap,"Tab 先查看十万大山");Press(Key.Tab);probeStep=189;break;
                case 190: Expect(current==0,"back to central map");Locate(world.Locate(current,m.FindLand(m.Cells.Length/2)));Press(Key.P);probeStep=19;break;
                case 20:
                    var point=CellScreen(m,m.FindLand(m.Cells.Length/2));Click(point.X,point.Y);
                    Expect(world.People.Count==1&&world.OnMap(world.People[0])==0,"place at 1:1 scale");
                    Press(Key.Escape);break;
                case 21:
                    var leader=world.People[0];world.Promote(leader,true);leader.Stones=1000;leader.Until=world.Tick+10*World.Year;
                    Expect(world.FoundSect(leader),"establish first sect");world.Sects.Values.Single().Stones=2000;world.Advance(14*World.Month);
                    ShowCompound(world.Sects.Values.Single());zoom=1.12f;toastLife=0;pointer=new(1350,55);break;
                case 22:
                    Expect(world.Sects.Values.Single().Buildings.Count==3,"founding buildings without surplus");Snapshot("compound");
                    Press(Key.B);break;
                case 23:
                    Expect(view==Page.Brush,"edit 25M-cell terrain");pointer=new(294,359);
                    Press(m.Cells[HoverCell()]==2?Key.Key2:Key.Key3);Click(294,359);break;
                case 24:
                    Expect(terrainBrush!.Changed>0&&terrainBrush.CanUndo,"terrain changed");Click(960,46);break;
                case 25: Expect(terrainBrush!.Changed==0,"undo large map dab");Click(1080,46);break;
                case 26: Expect(terrainBrush!.Changed>0,"redo large map dab");Click(1334,47);break;
                case 27:
                    Expect(m.Revision==1&&view==Page.Game,"rebuild roads after brush edit");
                    savedState=Storage.Hash(world);Press(Key.F5);break;
                case 28: Press(Key.F9);break;
                case 29: Click(918,540);break;
                case 30:
                    Expect(view==Page.Game&&Storage.Hash(world)==savedState&&m.Revision==1&&m.Width==5000&&
                        world.Sects.Values.Single().Buildings.Count==3,"restore giant world with edits and compound");
                    pausedAt=world.Tick;Press(Key.Space);break;
                case 34:
                    Expect(world.Tick>pausedAt,"continue after load");
                    GD.Print("WORLD SIZES COMPLETE · peak MiB ",System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64>>20);
                    running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("WORLD SIZES FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
