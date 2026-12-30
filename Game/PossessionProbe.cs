using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void PossessionProbe(){
        if(++captureFrame%5!=0)return;
        const int side=64,mid=32*side+32;
        try{
            int step=++probeStep;
            if(step==1){
                var m=Region.Generate(418,0,side,side,pixels:Enumerable.Repeat((byte)1,side*side).ToArray());
                foreach(var (first,last) in TerrainBrush.Rows(m,mid,12))
                    for(int k=first;k<=last;k++)m.SuppressedTrees.Add(k);
                world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0},[m]);
                var hero=world.SpawnAt(0,mid,new BirthPlan{Name="柳长风",Roots=1});
                var peer=world.SpawnAt(0,mid+2,new BirthPlan{Name="沈云舒",Roots=1});
                peer.Until=hero.Until=World.Year*8;
                world.GiveSword(hero);world.Attune(peer,Work.Keep,1);
                hero.Links[peer.Id]=new Bond{Like=88,Trust=80};peer.Links[hero.Id]=new Bond{Like=88,Trust=80};
                world.Reindex();seed=world.Seed;EnterWorld();Select(1,true);Speed(0);zoom=1.35f;return;
            }
            var p=world.Get(1)!;
            switch(step){
                case 2:Press(Key.F);Press(Key.Key0);Press(Key.H);break;
                case 3:Expect(view==Page.Possession&&speed==0,"H paused");Snapshot("orders");Click(1090,106);break;
                case 4:Expect(sub==2&&visitId==2,"select companion");Snapshot("company");Click(712,407);break;
                case 5:Expect(companions.Count==1,"choose group");Snapshot("selected");Click(866,407);break;
                case 6:Expect(p.Party is {Kind:OutingKind.Ramble}&&view==Page.Game,"invite from UI "+toast);
                    Save("invite");savedState=Storage.Hash(world);Load("invite");break;
                case 7:Expect(Storage.Hash(world)==savedState&&world.Tick==0&&speed==0,"restore unanswered invitation");
                    for(int i=0;i<500&&!p.Moving;i++)world.Advance(1);
                    Expect(p.Party?.Stage==OutingStage.Walk&&p.Moving&&p.Voice==null,"real gathering and walk");
                    toastLife=0;break;
                case 8:Snapshot("ramble");Press(Key.Z);break;
                case 9:Expect(p.Party==null&&world.Outings.Count==0&&!p.Moving,"Z dismisses the group");Press(Key.Key0);HoldKey(Key.Right,true);world.Advance(2);HoldKey(Key.Right,false);Press(Key.Key0);break;
                case 10:Expect(!p.Moving&&p.AirStep<0,"stop after direct walk");
                    Press(Key.Space);break;
                case 11:{
                    Expect(world.Piloting&&speed==0,"only sword takes off automatically");
                    Snapshot("takeoff");
                    var pos=CellScreen(world.Maps[0],mid+6);
                    foreach(bool down in new[]{true,false})GetViewport().PushInput(new InputEventMouseButton{
                        Position=pos,GlobalPosition=pos,ButtonIndex=MouseButton.Right,Pressed=down},true);
                    break;
                }
                case 12:Expect(world.Piloting&&p.Mode==Way.Sword&&world.MotionAt(p).Airborne,"right click launches sword "+toast);
                    world.Advance(2);Save("air");savedState=Storage.Hash(world);Load("air");toastLife=0;break;
                case 13:Expect(savedState==Storage.Hash(world)&&world.Piloting&&speed==0,"load midair paused");Snapshot("air");Press(Key.Space);break;
                case 14:Expect(!p.Moving&&p.Mode==Way.Road&&p.Voice==null,"Space lands on ground");Press(Key.J);break;
                case 15:Expect(sub==1&&view==Page.Possession,"J still opens social");Snapshot("social");Click(735,748);break;
                case 16:Expect(sub==2,"J to company");Press(Key.Escape);Press(Key.F);break;
                case 17:{
                    Expect(world.Control==null&&p.Voice!=null,"release restores former voice");
                    var peer=world.Get(2)!;
                    peer.Until=world.Tick+World.Year;
                    var enemy=world.SpawnAt(0,world.Cell(p.Site),new BirthPlan{Name="吴江",Roots=1});
                    enemy.Until=world.Tick+World.Year;
                    world.Reindex();Select(p.Id,true);Press(Key.F);Press(Key.Key0);
                    Expect(world.PlayerChallenge(p,enemy,DuelMotive.Spar)=="","nearby spar after landing");
                    toastLife=0;break;
                }
                case 18:{
                    var at=BodyScreen(p,p.Encounter!.Live!.A)+new Vector2(110,-16);
                    foreach(bool down in new[]{true,false})GetViewport().PushInput(new InputEventMouseButton{
                        Position=at,GlobalPosition=at,ButtonIndex=MouseButton.Right,Pressed=down},true);
                    break;
                }
                case 19:Expect(p.Encounter!.Live!.A.Orders?.Moving==true,"combat right click moves");Press(Key.E);break;
                case 20:Expect(p.Encounter!.Live!.A.DodgeUntil>world.Tick&&!p.Moving&&speed==0,"E is battle dodge");
                    Snapshot("dodge");Save("dodge");savedState=Storage.Hash(world);Load("dodge");break;
                case 21:Expect(savedState==Storage.Hash(world)&&p.Encounter!.Live!.A.DodgeUntil>world.Tick,"dodge survives paused save");
                    Load("invite");break;
                case 22:Press(Key.F);Select(2,true);Press(Key.F);Press(Key.Key0);
                    Expect(world.PossessedId==2&&p.Party!=null,"control guest before letter arrives");
                    world.Advance(p.Party!.Deadline-world.Tick);toastLife=0;break;
                case 23:Expect(world.ControlRequest(world.Get(2)!)==p&&world.Get(2)!.Party==null,"wait for guest response");
                    Save("letter");savedState=Storage.Hash(world);Load("letter");break;
                case 24:Expect(savedState==Storage.Hash(world)&&speed==0,"restore pending reply");
                    Snapshot("letter");Click(1235,842);break;
                case 25:Expect(view==Page.Possession&&sub==2&&visitId==1,"open letter on HUD");
                    Snapshot("reply");Click(755,551);break;
                default:Expect(view==Page.Game&&p.Party!=null&&world.Get(2)!.Party==p.Party&&speed==0,"reply without extra ticks");
                    GD.Print("POSSESSION UI PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("POSSESSION UI FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
