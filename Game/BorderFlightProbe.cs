using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    int borderFrames,borderLoads;
    ulong borderDrawn;
    bool borderAdvanced;
    long borderAt;
    void ObserveBorderCover(){
        if(arrivingMap==null||transitionDrawnAt==0||borderCover==null)return;
        if(borderDrawn!=transitionDrawnAt){
            borderDrawn=transitionDrawnAt;borderFrames=0;borderLoads++;borderAt=world.Tick;
        }
        if(++borderFrames==2)Snapshot("load-"+borderLoads);
        if(world.Tick>borderAt)borderAdvanced=true;
    }
    void BorderFlightProbe(){
        if(++captureFrame%3!=0)return;
        bool mountain=command=="border-mountain";
        try{
            if(captureFrame>1350)throw new Exception($"等待跨界超时 step={probeStep} tick={world.Tick} speed={speed} dx={world.DirectX}");
            if(probeStep==0){
                RenderingServer.FramePostDraw+=ObserveBorderCover;
                TreeExiting+=()=>RenderingServer.FramePostDraw-=ObserveBorderCover;
                const int n=96;
                Region Plain(int id,string name){
                    var m=Region.Generate(418,id,n,n,pixels:Enumerable.Repeat((byte)1,n*n).ToArray());
                    m.Name=name;
                    for(int k=0;k<n*n;k++)m.SuppressedTrees.Add(k);
                    return m;
                }
                world=new(418,0,rules,new(rules.Default){["risk"]=0,["visitors"]=0,["sectChance"]=0,["insight"]=0},
                    mountain?[Plain(0,"中州")]:[Plain(0,"中州"),Plain(1,"沧澜界")],greatWild:mountain);
                world.Bearings=[0,3];
                var person=world.SpawnAt(0,n*5+n-6,new BirthPlan{Name="云行舟",Roots=1});
                for(int i=0;i<3;i++)world.Promote(person,true);
                for(int i=0;i<500;i++)world.SpawnAt(mountain?0:1,n*(30+i/25)+30+i%25,new BirthPlan{Roots=1});
                foreach(var other in world.People)other.Until=5*World.Year;
                world.Reindex();EnterWorld();Select(1,true);zoom=1.75f;
                Press(Key.F);toastLife=0;
                Expect(world.PossessedId==1&&UseTimeline&&world.Direction(1)=="东","元婴附身，东界存在，501 人后台推演");
                probeStep++;return;
            }
            var p=world.Get(1)!;
            int width=world.Maps[1].Width;
            // Losing window focus clears held keys. Re-press through the
            // viewport only while the probe is still flying toward its edge.
            if(p.Pilot!=null&&speed>0&&probeStep is 2 or 3 or 7 or 8){
                var direction=probeStep==8?Key.A:Key.D;
                if(!heldDirections.Contains(direction))HoldKey(direction,true);
            }
            switch(probeStep){
                case 1:
                    Press(Key.Space);
                    Expect(world.Piloting&&p.Mode==Way.Escape,"空格遁空");HoldKey(Key.D,true);toastLife=0;break;
                case 2:
                    if(!world.Piloting)throw new Exception("提前结束飞行");
                    if(p.Pilot!.Distance<1.5)return;
                    Snapshot("departure");following=0;break;
                case 3:
                    if(world.Passage(p) is not {BorderPilot:not null}||world.Progress(p)<.32)return;
                    HoldKey(Key.D,false);Snapshot("east");Press(Key.Key0);
                    Expect(speed==0&&FollowedBorderTrip()!=null&&following==1,"向东跨界自动重新跟随，在途可暂停");
                    savedState=Storage.Hash(world);Save("border");Load("border");
                    Expect(savedState==Storage.Hash(world)&&FollowedBorderTrip()!=null,"途中保存读回仍在飞越");break;
                case 4:
                    Press(Key.Key0);toastLife=0;break;
                case 5:
                    if(world.OnMap(p)!=1||MapBusy||ChangingMap)return;
                    Expect(borderLoads==1,"在途读档后仍播放入界动画");
                    Expect(world.Piloting&&current==1&&following==1&&p.Facing==Facing.East&&
                        world.ActualCell(p)%width<=1&&world.ActualCell(p)/width>=width-2,"东界西侧悬停，镜头跟随");
                    if(mountain)Expect(world.IsGreatWild(current)&&world.Mountains!.Visits.ContainsKey(p.Id),
                        "附身遁空从西侧进入十万大山，登记来处");
                    Expect(borderAdvanced&&borderFrames>2,"过图加载动画期间世界继续演化");
                    toastLife=0;pausedAt=world.Tick;break;
                case 6:
                    if(world.Tick<pausedAt+3)return;
                    Snapshot("west-entry");HoldKey(Key.D,true);pausedAt=world.Tick;break;
                case 7:
                    if(p.Pilot==null)throw new Exception($"入界后飞行中止 {world.Tick} · {p.Why} · {toast}");
                    if(world.Tick<pausedAt+7)return;
                    HoldKey(Key.D,false);
                    Expect(world.ActualCell(p)%width>1,"继续飞入内陆");HoldKey(Key.A,true);break;
                case 8:
                    if(world.Passage(p) is not {BorderPilot:not null}||world.Progress(p)<.42)return;
                    HoldKey(Key.A,false);Snapshot("west");break;
                case 9:
                    if(world.OnMap(p)!=0||MapBusy||ChangingMap)return;
                    Expect(borderLoads==2,"返回原界播放入界动画");
                    if(mountain)Expect(!world.Mountains!.Visits.ContainsKey(p.Id)&&world.Mountains.Returned==1,
                        "飞出十万大山只记一次还界");
                    Expect(world.Piloting&&current==0&&following==1&&p.Facing==Facing.West&&world.ActualCell(p)%96>=94&&
                        world.Crossings.Count==2&&world.Crossings.All(c=>c.End>=0),"向西返回，原界东侧入场，往返共两笔");
                    Press(Key.Space);Expect(!world.Piloting,"往返后可降落");
                    GD.Print("BORDER FLIGHT PASS tick=",world.Tick," loads=",borderLoads);
                    running=false;GetTree().Quit();return;
            }
            probeStep++;
        }catch(Exception e){GD.PrintErr("BORDER FLIGHT FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
