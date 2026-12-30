using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    int valleySample;

    // Pick a natural pass with both flanks in frame, away from the creation brush.
    static int FindValleyView(Region m){
        int w=m.Width,best=-1,high=int.MinValue;
        for(int y=16;y<m.Height-16;y++)for(int x=16;x<w-16;x++){
            int k=y*w+x;
            if(m.Cells[k]!=(byte)Ground.Valley||Math.Abs(x-w/2)+Math.Abs(y-m.Height/2)<24)continue;
            int score=0;
            for(int j=-6;j<=6;j++)for(int i=-6;i<=6;i++){
                bool center=Math.Abs(i-j)<=2;
                score+=(Ground)m.Cells[k+i+j*w] switch{
                    Ground.Valley=>center?4:0,Ground.Peak=>center?-10:Math.Abs(i-j)<7?6:0,
                    Ground.Sea=>-4,_=>center?-2:0
                };
            }
            if(score>high){best=k;high=score;}
        }
        if(best<0)throw new InvalidDataException("未发现自然山谷");
        return best;
    }
    void ValleyProbe(){
        if(++captureFrame%6!=0)return;
        try{
            var m=world.Maps[current];
            void Focus(int k,float scale){
                var pt=world.Maps[current].Point(k);camera=new(pt.X,pt.Y-16);zoom=scale;
                pointer=new(48,48);toastLife=0;
            }
            switch(++probeStep){
                case 1:seed=381907;BeginCreation();break;
                case 2:
                    Click(1014,690);
                    Expect(brush==(int)Ground.Valley,"创世选中山谷");break;
                case 3:
                    var center=previewRect.GetCenter();
                    Click(center.X,center.Y);break;
                case 4:
                    valleySample=Draft.Height/2*Draft.Width+Draft.Width/2;
                    Expect(Draft.Cells[valleySample]==(byte)Ground.Valley&&paintedMaps.Contains(0),"创世画笔写入山谷");
                    Snapshot("creation");CreateWorld();break;
                case 5:
                    Expect(view==Page.Game&&m.Cells[valleySample]==(byte)Ground.Valley,"开局保留手绘山谷");
                    valleySample=FindValleyView(m);
                    GD.Print($"PASS seed {seed}, natural pass ({valleySample%m.Width},{valleySample/m.Width})");
                    Focus(valleySample,1.35f);break;
                case 6:Snapshot("pass");Focus(valleySample,3);break;
                case 7:
                    Snapshot("detail");
                    int stride=m.Width+1;
                    int depth=Enumerable.Range(1,4).TakeWhile(d=>Enumerable.Range(-d,d*2+1)
                        .All(t=>m.Cells[valleySample+t*stride]==(byte)Ground.Valley)).Count();
                    Expect(depth>0,"自然谷地有连续落脚处");
                    var walker=world.SpawnAt(0,valleySample-depth*stride);
                    Expect(world.GuideWalk(walker,0,valleySample+depth*stride)==""&&walker.AirStep<0&&
                        walker.Footpath!.All(k=>m.Cells[k]==(byte)Ground.Valley),"修士步行穿过自然山谷");
                    world.Advance((walker.Until-world.Tick)/2);
                    Focus(world.ActualCell(walker),2.2f);break;
                case 8:
                    Snapshot("walk");Focus(valleySample,.28f);break;
                case 9:
                    Snapshot("range");
                    valleySample=Enumerable.Range(0,m.Cells.Length).Where(k=>m.Cells[k]==(byte)Ground.Peak)
                        .MinBy(k=>m.DistanceSquared(k,valleySample));
                    Focus(valleySample,1.5f);Press(Key.B);break;
                case 10:
                    Click(612,805);
                    Expect(view==Page.Brush&&BrushTool==Ground.Valley,"局内画笔选中山谷");
                    var at=CellScreen(m,valleySample);
                    Click(at.X,at.Y);pointer=at;
                    Expect(terrainBrush!.Draft.Cells[valleySample]==(byte)Ground.Valley,"山峰改为谷底");
                    Press(Key.Z,true);
                    Expect(terrainBrush.Draft.Cells[valleySample]==(byte)Ground.Peak,"撤销还原山峰");
                    Press(Key.Y,true);break;
                case 11:
                    Expect(terrainBrush!.Draft.Cells[valleySample]==(byte)Ground.Valley,"重做还原山谷");
                    Snapshot("brush");Click(1330,47);break;
                case 12:
                    Expect(view==Page.Game&&m.Cells[valleySample]==(byte)Ground.Valley,"完成后地形生效");
                    var loaded=Storage.Decode(Storage.Encode(world),rules);
                    Expect(Storage.Hash(loaded)==Storage.Hash(world),"手绘山谷存读一致");
                    SwitchMap(world.GreatWildMap);
                    Focus(FindValleyView(world.Maps[current]),1.3f);break;
                case 13:
                    Expect(world.IsGreatWild(current)&&!Enumerable.Range(0,current).Any(i=>world.BeastsOn(i).Any()),"切入大山，所有人界均无妖兽");
                    Snapshot("wild");GD.Print("VALLEY PASS");GetTree().Quit();break;
            }
        }catch(Exception e){GD.PrintErr("VALLEY FAILED ",e);GetTree().Quit(1);}
        QueueRedraw();
    }
}
