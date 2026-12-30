using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    void PossessEmptyTest(){
        if(++captureFrame%4!=0)return;
        try{
            int step=++probeStep;
            if(step==1){
                var hero=PrepareAimTest();
                var book=hero.Arts.Select(id=>world.Laws[id]).First(f=>f.School==hero.Path);
                book.Skills[0]=Skill.Fist;
                hero.Manuals=new(){Known=1<<(int)SecretArt.Giant};
                Expect(world.SelectSecret(hero,SecretArt.Giant),"体修主修巨灵");
                hero.Bag.AddPaper(Design.Fire,0,0);world.RefreshOffers(hero);
                world.Reindex();seed=world.Seed;EnterWorld();Speed(0);Select(1,true);zoom=2.3f;
                Press(Key.F);Press(Key.Key0);toastLife=0;return;
            }
            var p=world.Get(1)!;
            void Centered(){
                Expect(CompactControl&&!Inspecting&&following==1&&Math.Abs(Screen(p.X,p.Y).X-720)<1,
                    "附身人物居中，右侧不占用地图");
            }
            void Aim(float x,float y){
                var pt=new V(x,y);
                GetViewport().PushInput(new InputEventMouseMotion{Position=pt,GlobalPosition=pt},true);
            }
            void Pick(){
                var pt=rendered.First(r=>r.id==2).v-V.Down*(16*PersonSize);
                Expect(pt.X>ProfileLeft,"使用原先详情面板所在区域");
                Click(pt.X,pt.Y);
                Expect(world.Control!.TargetId==2&&following==1&&!Inspecting,"右侧直接点选对手");
            }
            SkillCast Shot()=>world.OpeningBody(p)!.Cast!;
            void Recover(){
                var s=Shot();
                for(int i=0;i<90&&world.OpeningBody(p)!=null;i++)world.Advance(1);
                Expect(s.Miss&&s.Power>0&&world.OpeningBody(p)==null&&world.PrivateDuels==0&&
                    world.Get(2)!.Encounter==null&&world.Get(3)!.Encounter==null&&p.Encounter==null,
                    "空放完整收招，不惊动路人或原目标");
            }
            switch(step){
                case 2:
                    Centered();Snapshot("open-view");
                    Aim(1260,450);
                    Press(Key.Q);Press(Key.W);Press(Key.E);Press(Key.R);Press(Key.A);Press(Key.Kp2);Press(Key.Key2,true);
                    Expect(world.OpeningBody(p)==null&&speed==0,"字母、小键盘和 Ctrl+数字不出招，也不解除暂停");
                    foreach(bool down in new[]{true,false})GetViewport().PushInput(new InputEventKey{
                        Keycode=Key.At,PhysicalKeycode=Key.Key2,Pressed=down,ShiftPressed=true},true);
                    Expect(world.OpeningBody(p)?.Cast is {Untargeted:true,AimedAt:0,Blow.Move:"重拳"}&&Shot().AimX>p.X,
                        "上排 2 按物理键位向右空打重拳 "+string.Join("/",world.ControlAttacks())+" "+toast);
                    world.Advance(Shot().Release-world.Tick-1);toastLife=0;break;
                case 3:
                    Snapshot("windup");Save("punch");savedState=Storage.Hash(world);Load("punch");break;
                case 4:
                    Expect(speed==0&&Storage.Hash(world)==savedState&&!Inspecting&&Shot().Untargeted,
                        "空放存读保留前摇，读回不展开详情");
                    zoom=3.4f;Press(Key.L);world.Advance(1);toastLife=0;break;
                case 5:
                    Snapshot("punch");Recover();Press(Key.L);break;
                case 6:
                    Pick();Click(1300,318);
                    Expect(Marked(p)==null,"点击空地取消目标");Pick();Press(Key.Escape);
                    Expect(Marked(p)==null&&world.PossessedId==1,"Esc 清除目标并保持附身");
                    Aim(1310,450);Press(Key.Key4);
                    Expect(world.OpeningBody(p)?.Cast is {Untargeted:true,Kind:CastKind.Bolt},"4 朝右空放火球 "+toast);
                    Aim(353,253);UpdateAim(p);world.Advance(Shot().Release-world.Tick+2);toastLife=0;
                    Expect(Shot().AimX<p.X&&Shot().AimY<p.Y&&p.Bag.Papers.All(s=>s.Kind!=Design.Fire),
                        "蓄力左转且消耗符纸");break;
                case 7:
                    Snapshot("fire");Recover();Press(Key.F10);break;
                case 8:
                    Expect(Inspecting&&selected==1&&following==1,"F10 主动展开详情");Snapshot("details");
                    Click(1372,65);break;
                case 9:
                    Centered();Click(100,845);break;
                case 10:
                    Expect(Inspecting,"点击名字展开详情");Press(Key.F10);break;
                case 11:
                    Centered();Aim(1070,280);Press(Key.Key3);
                    Expect(world.OpeningBody(p)?.Cast is {Untargeted:true},"3 法器无需目标 "+toast);
                    Recover();Press(Key.L);break;
                case 12:
                    Aim(330,420);Press(Key.Key1);
                    Expect(world.OpeningBody(p)?.Cast is {Untargeted:true}&&Shot().AimX<p.X,"1 空打近身搏击 "+toast);
                    Recover();Press(Key.L);break;
                case 13:
                    Aim(1120,509);Press(Key.Key5);
                    Expect(world.AuraOf(p) is {Art:SecretArt.Giant,Untargeted:true},"5 无目标施展主修秘籍 "+toast);
                    world.Advance(8);Aim(330,420);Press(Key.Key1);
                    Expect(world.OpeningBody(p)?.Cast is {Untargeted:true,Blow.Move:World.Stomp},"无目标施展巨灵践踏 "+toast);
                    world.Advance(Shot().Release-world.Tick);toastLife=0;break;
                case 14:
                    Snapshot("stomp");Recover();world.Advance(World.TickRate*10);
                    Press(Key.L);Press(Key.Key0);Aim(359,480);UpdateAim(p);Click(578,820);
                    Expect(speed==1&&Shot() is {Untargeted:true,Blow.Move:"重拳"}&&Shot().AimX<p.X,
                        "正常一倍速下点击图标，朝最近的地图指向空放");
                    pausedAt=world.Tick;break;
                case 15:
                    Expect(world.Tick-pausedAt<80,"实时出拳没有卡住");
                    if(world.OpeningBody(p)!=null){probeStep--;return;}
                    Expect(world.Tick>pausedAt&&world.PrivateDuels==0&&p.Encounter==null&&p.Why.Contains("落空"),
                        "实时出拳完成收招");
                    Press(Key.F);
                    Expect(Inspecting&&speed==1&&world.PossessedId==0,"退出后恢复旁观详情");break;
                case 16:{
                    var spirit=PrepareAimTest(Discipline.Spirit);
                    Expect(world.AcquireWear(spirit,Armory.Weapon(1,Armory.Staff),true),"装备法杖");
                    world.Reindex();seed=world.Seed;EnterWorld();Speed(0);Select(1,true);zoom=3.2f;
                    Press(Key.F);Press(Key.Key0);Aim(365,430);Press(Key.Key1);
                    Expect(world.OpeningBody(spirit)?.Pack is {Untargeted:true,Target:0},"未选对手按 1 唤狼 "+toast);
                    world.Advance(12);toastLife=0;break;
                }
                case 17:
                    Expect(fightWolfViews.Count>0&&world.Get(2)!.Encounter==null&&world.Get(3)!.Encounter==null,
                        "守在身边的灵狼可见，未向旁人出手");
                    Snapshot("wolves");Press(Key.Key2);
                    Expect(world.OpeningBody(p)!.HealRelease>world.Tick,"未选对手为灵狼增伤 "+toast);
                    world.Advance(4);toastLife=0;break;
                case 18:
                    Snapshot("bless");world.Advance(50);Press(Key.Key3);
                    Expect(world.OpeningBody(p)!.HealRelease>world.Tick,"未选对手为灵狼施展治疗 "+toast);
                    world.Advance(4);toastLife=0;break;
                case 19:
                    Snapshot("heal");Press(Key.F);break;
                default:GD.Print("POSSESS EMPTY PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("POSSESS EMPTY FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
