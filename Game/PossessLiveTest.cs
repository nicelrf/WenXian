using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

// A rendered, real-time map using the normal background simulation and viewport input.
// Use a separate --capture directory. No private save or real keyboard state is needed.
public partial class Main {
    double liveX,liveY,liveRange;
    ulong liveInputAt;
    void PossessLiveTest(){
        if(++captureFrame%3!=0)return;
        const int n=128,mid=64*n+64;
        try{
            int step=++probeStep;
            if(step==1){
                var land=Enumerable.Repeat((byte)1,n*n).ToArray();
                var region=Region.Generate(418,0,n,n,pixels:land);
                foreach(var (first,last) in TerrainBrush.Rows(region,mid,24))
                    for(int k=first;k<=last;k++)region.SuppressedTrees.Add(k);
                world=new(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0,
                    ["insight"]=0,["artisanRate"]=0,["pace"]=3},[region,Region.Generate(418,1,n,n,pixels:land)]);
                var hero=world.SpawnAt(0,mid,new BirthPlan{Name="云行舟",Roots=1});
                var peer=world.SpawnAt(0,mid+6,new BirthPlan{Name="叶初晴",Roots=1});
                for(int i=0;i<500;i++)world.SpawnAt(1,n*(25+i/40)+20+i%40,new BirthPlan{Roots=1});
                foreach(var person in world.People)person.Until=World.Year*5;
                world.GiveSword(hero);world.GiveBoat(hero);
                hero.Links[peer.Id]=new Bond{Like=88,Trust=80};peer.Links[hero.Id]=new Bond{Like=88,Trust=80};
                world.Reindex();seed=world.Seed;EnterWorld();Speed(0);Select(1,true);
                following=selected=0;zoom=1.6f;camera=new((float)hero.X,(float)hero.Y);
                return;
            }
            var p=world.Get(1)!;var q=world.Get(2)!;
            void Pick(int id){
                var point=rendered.First(r=>r.id==id).v-V.Down*(16*PersonSize);
                Expect(ActorAt(point)==id,"可在场景点选 "+id);
                Click(point.X,point.Y);
            }
            void StartSpan(){liveX=p.X;liveY=p.Y;pausedAt=world.Tick;liveInputAt=Time.GetTicksUsec();}
            bool WaitTicks(int ticks){
                if(world.Tick-pausedAt>=ticks)return false;
                probeStep--;return true;
            }
            switch(step){
                case 2:Pick(1);break;
                case 3:
                    Expect(selected==1&&world.PossessedId==0,"单击选人");
                    Press(Key.Key5);Expect(speed==5,"旁观五倍");
                    Press(Key.F);Expect(world.PossessedId==1&&speed==1&&UseTimeline,"F 接管后实时一倍，502 人后台推演");
                    Press(Key.Key5);Expect(speed==1&&resume==1,"招式键不调速");Press(Key.Key0);break;
                case 4:Expect(speed==0&&world.PossessedId==1,"0 暂停");Press(Key.Key0);StartSpan();HoldKey(Key.W,true);break;
                case 5:
                    if(WaitTicks(1))return;
                    Expect(p.Y<liveY&&p.Leg==null&&p.Route==null,$"W 实时启动，+{world.Tick-pausedAt} 刻，采样 {(Time.GetTicksUsec()-liveInputAt)/1000d:0.0} ms");HoldKey(Key.W,false);
                    Press(Key.Shift);StartSpan();HoldKey(Key.D,true);break;
                case 6:
                    if(WaitTicks(1))return;
                    Expect(world.Control!.Run&&p.X>liveX&&p.Y==liveY&&following==1,$"Shift 切跑和直角转向，+{world.Tick-pausedAt} 刻，采样 {(Time.GetTicksUsec()-liveInputAt)/1000d:0.0} ms");
                    HoldKey(Key.D,false);StartSpan();HoldKey(Key.A,true);probeStep=68;break;
                case 69:
                    if(WaitTicks(1))return;
                    Expect(p.X<liveX&&p.Y==liveY,$"反向第一步，+{world.Tick-pausedAt} 刻，采样 {(Time.GetTicksUsec()-liveInputAt)/1000d:0.0} ms");
                    HoldKey(Key.A,false);StartSpan();probeStep=6;break;
                case 7:
                    if(WaitTicks(2))return;
                    Expect(p.X==liveX&&p.Y==liveY,"松键后驻足");
                    StartSpan();Press(Key.S);probeStep=70;break;
                case 71:
                    if(WaitTicks(1))return;
                    Expect(p.Y>liveY&&heldDirections.Count==0,$"同帧按下并松开 S 仍走一步，+{world.Tick-pausedAt} 刻，采样 {(Time.GetTicksUsec()-liveInputAt)/1000d:0.0} ms");
                    StartSpan();break;
                case 72:
                    if(WaitTicks(2))return;
                    Expect(p.X==liveX&&p.Y==liveY,"一次轻点只走一步");
                    Press(Key.Shift);Press(Key.Space);probeStep=7;break;
                case 8:
                    Expect(controlPicker==1&&!world.Piloting,"空格列出飞行方式");
                    toastLife=0;Snapshot("flight-options");Press(Key.Key1);break;
                case 9:
                    Expect(world.Piloting&&p.Mode==Way.Sword,"数字 1 御剑");
                    V dest=Screen(p.Pilot!.X+175,p.Pilot.Y);
                    void LandAtPointer(){
                        foreach(bool down in new[]{true,false})GetViewport().PushInput(new InputEventMouseButton{
                            Position=dest,GlobalPosition=dest,ButtonIndex=MouseButton.Right,Pressed=down},true);
                    }
                    LandAtPointer();
                    Expect(p.Pilot.Destination,"右键设置自动落点 "+toast);
                    Press(Key.Backspace);
                    Expect(world.Piloting&&!p.Pilot.Destination,"退格取消预定落点，仍在空中");
                    LandAtPointer();
                    pausedAt=world.Tick;break;
                case 10:
                    if(WaitTicks(2))return;
                    Expect(p.Pilot!.X>liveX&&p.Pilot.Distance>0,"自动飞行按里程计费");Snapshot("flight-auto");
                    liveRange=p.Pilot.Remaining;liveY=p.Pilot.Y;pausedAt=world.Tick;HoldKey(Key.S,true);break;
                case 11:
                    if(WaitTicks(2))return;
                    Expect(p.Pilot is {Destination:false} pilot&&pilot.Y>liveY&&pilot.Remaining<liveRange,"S 接手，改向后航程继续减少");
                    HoldKey(Key.S,false);liveRange=p.Pilot!.Remaining;pausedAt=world.Tick;break;
                case 12:
                    if(WaitTicks(2))return;
                    Expect(p.Pilot!.Remaining==liveRange,"空中松键悬停");
                    Press(Key.Key0);Save("steer");savedState=Storage.Hash(world);Load("steer");break;
                case 13:
                    Expect(speed==0&&following==1&&p.Pilot!.Remaining==liveRange&&savedState==Storage.Hash(world),"悬停读档保持里程和附身");
                    Snapshot("hover");Press(Key.Space);Expect(!world.Piloting,"空格降落 "+toast);
                    Press(Key.Space);toastLife=0;break;
                case 14:
                    Expect(controlPicker==1&&Math.Abs(world.FlightLeft(p,Way.Boat)-liveRange)<1e-7,"落地后飞剑和飞舟显示同一余程");
                    Snapshot("flight-balance");Press(Key.Key2);
                    Expect(p.Mode==Way.Boat&&Math.Abs(p.Pilot!.Remaining-liveRange)<1e-7,"同刻换舟起飞不重置");
                    Press(Key.Space);toastLife=0;
                    Expect(world.Send(q,world.Locate(0,mid+19),true),"行人启程");Pick(2);break;
                case 15:
                    Expect(q.Moving&&world.Control!.TargetId==2&&following==1&&q.Encounter==null,"行人仅被选中");Snapshot("target");
                    Press(Key.J);Expect(world.GreetingActive&&!q.Moving&&p.Moving,"J 先招呼，对方等候，本人再走近 "+toast);
                    Press(Key.Key0);pausedAt=world.Tick;break;
                case 16:
                    if(view==Page.Game&&world.GreetingActive&&world.Tick-pausedAt<150){probeStep--;return;}
                    Expect(view==Page.Possession&&visitId==2,"走近后打开所选修士交往面板 "+toast);
                    Snapshot("greeting");Press(Key.Escape);Expect(q.Moving,"告辞后行人继续原路线");break;
                case 17:
                    Press(Key.O);
                    if(view==Page.Game&&world.GreetingActive){pausedAt=world.Tick;break;}
                    Expect(q.TalkWith==1,"近处直接论道 "+toast);break;
                case 18:
                    if(world.GreetingActive&&world.Tick-pausedAt<150){probeStep--;return;}
                    Expect(p.TalkWith==2&&q.TalkWith==1,"O 论道 "+toast);
                    Snapshot("discuss");Press(Key.F);
                    Expect(world.Control==null&&speed==1,"有目标时 F 只退出，保持一倍");
                    Press(Key.Key5);Expect(speed==5,"返回旁观可加速");break;
                case 19:
                    Press(Key.F);Press(Key.Key0);
                    Expect(world.IsPossessed(p)&&speed==0,"再次接管后可暂停");
                    Click(425,53);Expect(speed==1,"顶栏继续只回一倍");
                    HoldKey(Key.W,true);Press(Key.Tab);break;
                case 20:
                    Expect(current==1&&heldDirections.Count==0&&world.DirectY==0,"切换地图清除持续按键");
                    HoldKey(Key.W,false);Press(Key.L);break;
                case 21:
                    Expect(current==0&&following==1,"L 回到本人");
                    HoldKey(Key.D,true);GetWindow().EmitSignal(Window.SignalName.FocusExited);break;
                case 22:
                    Expect(world.DirectX==0&&heldDirections.Count==0,"窗口失焦后不继续移动");
                    HoldKey(Key.D,false);Press(Key.F,true);break;
                case 23:
                    Expect(view==Page.Roster&&world.IsPossessed(p),"Ctrl+F 仍可查看名录");
                    Press(Key.Escape);break;
                default:
                    GD.Print("POSSESS LIVE PASS tick=",world.Tick," people=",world.People.Count);
                    running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("POSSESS LIVE FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
