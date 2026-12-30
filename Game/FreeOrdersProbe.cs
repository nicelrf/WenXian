using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void FreeOrdersProbe(){
        if(++captureFrame%5!=0)return;
        const int mid=32*64+32;
        try{
            int step=++probeStep;
            if(step==1){
                var map=Region.Generate(418,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray());
                foreach(var (lo,hi) in TerrainBrush.Rows(map,mid,14))
                    for(int k=lo;k<=hi;k++)map.SuppressedTrees.Add(k);
                world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0},[map]);
                var hero=world.SpawnAt(0,mid,new BirthPlan{Name="墨雨风",Roots=1});
                var peer=world.SpawnAt(0,mid+2,new BirthPlan{Name="梁如明",Roots=1});
                hero.NatureIds=[Array.FindIndex(World.Natures,n=>n.Name=="善良")];
                peer.Stones=0;hero.Until=peer.Until=World.Year*8;
                world.Reindex();seed=world.Seed;EnterWorld();Speed(0);Select(1,true);zoom=2.25f;return;
            }
            var p=world.Get(1)!;
            switch(step){
                case 2: Press(Key.F);Press(Key.H);break;
                case 3: Expect(view==Page.Possession&&sub==0,"附身行事");Snapshot("orders");Click(286,672);break;
                case 4: Expect(sub==4,"游历与事务");Snapshot("daily");Click(1166,265);break;
                case 5: Expect(view==Page.Game&&p.Hidden,"收敛气息");
                    Expect(world.ControlMove(0,mid+8)==""&&p.Moving,"先指定普通赶路目的地");
                    world.Advance(1);
                    var foot=world.MotionAt(p);HoldKey(Key.W,true);Expect(world.DirectY==-1,$"接收 W，速度 {speed} · {toast}");world.Advance(1);HoldKey(Key.W,false);
                    Expect(!p.Moving&&p.Y<foot.Y&&world.Control!.Id==1,$"W 从脚下即时接管 {p.Moving} {p.Act} {foot.Y:0.000} → {p.Y:0.000} {world.Control!.Order}");
                    pausedAt=world.Tick;Press(Key.Key0);break;
                case 6: Expect(following==p.Id&&speed==0&&world.Tick==pausedAt,"方向键保持跟随，暂停时不移动");
                    Press(Key.Key0);var before=p.Y;HoldKey(Key.S,true);world.Advance(1);HoldKey(Key.S,false);
                    Expect(p.Y>before,"S 直接下行");Press(Key.Key0);break;
                case 7:
                    Press(Key.J);break;
                case 8: Expect(view==Page.Possession&&sub==1&&visitId==2,"J 选择目标");Snapshot("contact");Click(1020,530);break;
                case 9: Expect(sub==2&&giftRecipient==2,"当面赠礼入口");Snapshot("gifts");Press(Key.Escape);break;
                case 10:{
                    var t=rendered.First(r=>r.id==2);
                    var aim=t.v-Vector2.Down*(11*PersonSize);
                    Expect(ActorAt(aim)==2,"指向地图目标");
                    foreach(bool pressed in new[]{true,false})GetViewport().PushInput(new InputEventMouseButton{
                        Position=aim,GlobalPosition=aim,Pressed=pressed,ButtonIndex=MouseButton.Left},true);
                    break;
                }
                case 11: Expect(view==Page.Game&&world.Control?.TargetId==2&&p.Encounter==null&&following==1,"单击只选目标，跟随本人");Snapshot("target");
                    Press(Key.X);break;
                case 12: Expect(controlPicker==2&&p.Encounter==null,"X 展开招式");Snapshot("moves");Press(Key.X);break;
                case 13: {
                    var point=rendered.First(r=>r.id==2).v;
                    GetViewport().PushInput(new InputEventMouseMotion{Position=point,GlobalPosition=point},true);
                    Press(Key.Key3);break;
                }
                case 14: Expect(view==Page.Game&&(world.OpeningBody(p)?.Cast!=null||p.Encounter!=null),"攻击无需确认 "+toast);
                    for(int i=0;i<35&&p.Encounter==null;i++)world.Advance(1);break;
                case 15: Expect(p.Encounter?.Motive==DuelMotive.Attack,"无财无仇亦能攻击 "+toast);
                    Press(Key.Key0);HoldKey(Key.A,true);break;
                case 16: Expect(world.DirectX<0,"A 交战左移");HoldKey(Key.A,false);HoldKey(Key.D,true);break;
                case 17: Expect(world.DirectX>0,"D 交战右移");HoldKey(Key.D,false);Press(Key.Key0);
                    Save("attack");savedState=Storage.Hash(world);Load("attack");break;
                case 18: Expect(Storage.Hash(world)==savedState&&p.Encounter?.Motive==DuelMotive.Attack,"私斗存读");toastLife=0;break;
                case 19:
                    Snapshot("attack");
                    for(int i=0;i<40&&p.Encounter?.Live?.A.Cast!=null;i++)world.Advance(1);
                    Expect(p.Encounter?.Live?.A is {Cast:null},"首招收势后可撤离");
                    Press(Key.Z);break;
                default: Expect(p.Encounter!.Live!.A.Withdrawing,"按 Z 撤离 "+toast);GD.Print("FREE ORDERS UI PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("FREE ORDERS UI FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
