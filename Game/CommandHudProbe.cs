using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    void CommandHudProbe(){
        if(++captureFrame%5!=0&&probeStep<11)return;
        try{
            int step=++probeStep;
            if(step==1){
                const int n=128;
                var area=Region.Generate(418,0,n,n);
                int mid=Enumerable.Range(n*30,n*68).Where(i=>i%n>30&&i%n<98).OrderBy(i=>Math.Abs(i%n-64)+Math.Abs(i/n-64))
                    .First(i=>TerrainBrush.Rows(area,i,6).All(row=>Enumerable.Range(row.Item1,row.Item2-row.Item1+1).All(area.Land)));
                foreach(var (lo,hi) in TerrainBrush.Rows(area,mid,6))for(int i=lo;i<=hi;i++)area.SuppressedTrees.Add(i);
                world=new(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0,["duelForce"]=1},[area]);
                var hero=world.SpawnAt(0,mid,new BirthPlan{Name="苏临川",Roots=1});
                var peer=world.SpawnAt(0,mid+2,new BirthPlan{Name="沈归云",Roots=1});
                hero.Until=peer.Until=World.Year*5;
                hero.Links[2]=new Bond{Like=88,Trust=80};peer.Links[1]=new Bond{Like=88,Trust=80};
                world.PlanPath(hero,Discipline.Body);world.Promote(hero,true);
                world.PlanPath(peer,Discipline.Body);world.Promote(peer,true);
                Expect(world.AcquireWear(hero,Armory.Weapon(1,Armory.Gloves),true),"近战兵器");
                hero.Bag.Papers.Clear();hero.Bag.AddPaper(Design.Thunder,0,0);world.RefreshOffers(hero);
                world.Reindex();seed=world.Seed;EnterWorld();Speed(0);Select(1,true);zoom=2.3f;
                Press(Key.F);Press(Key.Key0);toastLife=0;return;
            }
            var p=world.Get(1)!;var q=world.Get(2)!;
            V Peer()=>rendered.First(r=>r.id==2).v-V.Down*(16*PersonSize);
            void Right(V at,bool down)=>GetViewport().PushInput(new InputEventMouseButton{
                Position=at,GlobalPosition=at,ButtonIndex=MouseButton.Right,Pressed=down},true);
            void Tap(V at){Right(at,true);Right(at,false);}
            void Aim(V at)=>GetViewport().PushInput(new InputEventMouseMotion{Position=at,GlobalPosition=at},true);
            switch(step){
                case 2:
                    Expect(CompactControl&&DirectKeys,"WASD 与鼠标指令默认同时可用");Snapshot("field");Press(Key.H);break;
                case 3:
                    Snapshot("orders");Press(Key.Escape);break;
                case 4:{
                    var dest=CellScreen(world.Maps[0],world.Cell(p.Site)-3);
                    Tap(dest);Expect(p.Moving&&!rightDown,"右键下令 "+toast);
                    Press(Key.Backspace);Expect(!p.Moving,"退格停步");
                    Press(Key.Key0);Right(dest,true);world.Advance(2);UpdatePossessionInput();
                    Expect(steeringMouse&&world.DirectX<0,"按住右键接管");
                    var heading=Screen(p.X,p.Y)+new V(60,-210);
                    GetViewport().PushInput(new InputEventMouseMotion{Position=heading,GlobalPosition=heading,ButtonMask=MouseButtonMask.Right},true);
                    UpdatePossessionInput();Expect(world.DirectY<0&&world.DirectX>0,"转向");
                    Right(heading,false);Expect(!rightDown&&world.DirectY==0,"松开即停");
                    Press(Key.Key0);toastLife=0;break;
                }
                case 5:
                    Expect(ActorAt(Peer())==q.Id,"识别中立修士");Tap(Peer());
                    Expect(Marked(p)==q&&p.Encounter==null&&(world.GreetingActive||view==Page.Possession),"右键交谈 "+toast);
                    Press(Key.Escape);world.CancelGreeting();world.ControlStop();break;
                case 6:{
                    Save("before-battle");
                    string reason=world.PlayerChallenge(p,q,DuelMotive.Spar);
                    Expect(reason=="","切磋 "+reason);toastLife=0;break;
                }
                case 7:{
                    var body=p.Encounter!.Live!.A;
                    Tap(Peer());Expect(approaching&&body.Orders?.Moving==true&&attackId==q.Id,"右键对手进入射程 "+toast);
                    Press(Key.Backspace);Expect(!approaching&&attackId==0&&body.Orders?.Moving==false,"退格立即中止追近");
                    Tap(Peer());Expect(approaching,"可重新追近");
                    Tap(BodyScreen(p,body)+new V(-118,29));
                    Expect(attackId==0&&body.Orders?.Moving==true,"追近中右键改向，新的落脚点仍有效");
                    Tap(Peer());
                    world.Advance(1);break;
                }
                case 8:{
                    Snapshot("battle");var body=p.Encounter!.Live!.A;
                    Press(Key.Key0);
                    for(int i=0;i<150&&p.Encounter!=null&&body.Casts<2;i++){
                        UpdatePossessionInput();world.Advance(1);
                    }
                    Expect(body.Casts>=2,"自动衔接下一击 "+body.Casts+" · "+toast);
                    Tap(BodyScreen(p,body)+new V(-118,29));
                    Expect(attackId==0&&body.Orders?.Moving==true,"改向取消连击");
                    Press(Key.Backspace);Expect(body.Orders?.Moving==false,"原地停步");Press(Key.Key0);
                    Save("orders");savedState=Storage.Hash(world);Load("orders");break;
                }
                case 9:
                    Expect(Storage.Hash(world)==savedState&&world.PossessedId==1,"读档");world.Advance(2);
                    Press(Key.R);Expect(world.PossessedId==1,"R 不释放附身");
                    Load("before-battle");break;
                case 10:{
                    string reason=world.PlayerChallenge(p,q,DuelMotive.Spar);
                    Expect(reason=="","另开一场切磋检查手动衔接 "+reason);
                    var body=p.Encounter!.Live!.A;
                    Press(Key.Escape);
                    Expect(Marked(p)==null,"取消对手，准备空放");
                    var foot=BodyScreen(p,body);
                    Aim(foot+new V(-120,-60));Press(Key.Key4);
                    var order=body.Orders!;
                    Expect(order.Strike==Formula.All[(int)Design.Thunder].Name&&order.Untargeted&&pressedMove==3,
                        $"按 4 同帧亮键并准备空放 · {order.Strike} · {order.Untargeted} · {toast}");
                    var aim=(order.X,order.Y);
                    Tap(foot+new V(-95,60));
                    Expect(order.Moving&&order.Strike!=null&&(order.X,order.Y)==aim&&order.MoveY>body.Y,"施法后马上右键走位，备招和瞄点同时保留");
                    Save("weave");savedState=Storage.Hash(world);Load("weave");break;
                }
                case 11:{
                    var body=p.Encounter!.Live!.A;
                    Expect(Storage.Hash(world)==savedState&&body.Orders is {Moving:true,Strike:not null},"走位和备招同存同读");
                    liveY=body.Y;pausedAt=world.Tick;liveInputAt=Time.GetTicksUsec();Press(Key.Key0);break;
                }
                case 12:{
                    var body=p.Encounter!.Live!.A;
                    if(body.Cast==null&&world.Tick-pausedAt<12){probeStep--;return;}
                    Expect(speed==1&&body.Cast is {Kind:CastKind.Ground,Untargeted:true} shot&&shot.AimY<liveY&&body.Y>liveY,
                        $"读档一倍速续推，移动中按原落点起招，+{world.Tick-pausedAt} 刻，采样 {(Time.GetTicksUsec()-liveInputAt)/1000d:0.0} ms");
                    break;
                }
                case 13:{
                    var body=p.Encounter!.Live!.A;
                    var first=body.Cast!;
                    if(first.Release-world.Tick>2){probeStep--;return;}
                    Expect(world.Tick<first.Release,"赶在当前招式出手前输入下一招");
                    pausedAt=world.Tick;
                    Press(Key.Key1);
                    Expect(body.Orders is {Strike:not null,Untargeted:true}&&ReferenceEquals(body.Cast,first)&&pressedMove==0,"前招剩两刻时备下一招并立即亮键");
                    break;
                }
                case 14:{
                    var body=p.Encounter!.Live!.A;
                    Snapshot("weave");
                    break;
                }
                case 15:{
                    var body=p.Encounter!.Live!.A;
                    if((body.Cast==null||body.Cast.Start<=pausedAt)&&world.Tick-pausedAt<80){probeStep--;return;}
                    Expect(body.Cast is {Untargeted:true}&&body.Cast.Start>pausedAt,"一倍速收招后衔接空放，不自动追近");
                    Press(Key.F);Expect(world.PossessedId==0,"F 退出");break;
                }
                default:GD.Print("COMMAND HUD PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("COMMAND HUD FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
