using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    // Let a stronger spellcaster win a real exchange before pressing Space.
    // The chase, hits, range and wound settlement all use the game clock.
    void AirHuntProbe(){
        if(++captureFrame%6!=0)return;
        try{
            const int width=96,mid=width*48+48;
            if(++probeStep==1){
                var land=Region.Generate(418,0,width,width,pixels:Enumerable.Repeat((byte)1,width*width).ToArray());
                for(int i=0;i<land.Cells.Length;i++)land.SuppressedTrees.Add(i);
                world=new World(418,0,rules,new(rules.Default){
                    ["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0,["evadeWill"]=0,
                    ["concede"]=0,["raidKill"]=100,["rounds"]=8
                },[land]);
                var hero=world.SpawnAt(0,mid,new BirthPlan{Name="云行舟",Roots=1});
                var rival=world.SpawnAt(0,mid+3,new BirthPlan{Name="梁如明",Roots=1});
                foreach(var actor in world.People){
                    world.PlanPath(actor,actor==hero?Discipline.Body:Discipline.Spell);
                    world.Promote(actor,true);world.Promote(actor,true);
                    if(actor==rival)world.Promote(actor,true);
                    actor.Xp=world.Need(actor)*.5;actor.Until=World.Year;actor.Stones=100;
                    actor.Bag.Papers.Clear();world.RefreshOffers(actor);
                }
                rival.EscapeSpent=world.Range(rival)-10;
                world.Reindex();seed=world.Seed;EnterWorld();Speed(0);Select(hero.Id,true);zoom=2.2f;
                return;
            }
            var p=world.Get(1)!;var h=world.Get(2)!;
            void FlyAway(int ticks){
                Speed(1);HoldKey(Key.A,true);HoldKey(Key.W,true);
                Expect(world.DirectX==-1&&world.DirectY==-1,"空中按键改向");
                for(int i=0;i<ticks&&p.Encounter!=null;i++)world.Advance(1);
                HoldKey(Key.A,false);HoldKey(Key.W,false);Speed(0);
            }
            switch(probeStep){
                case 2:
                    Press(Key.F);Speed(0);
                    string reason=world.PlayerChallenge(p,h,DuelMotive.Wealth);
                    Expect(reason=="","附身发起争财 "+reason);
                    for(int i=0;i<280&&p.Encounter?.Live!=null;i++)world.Advance(1);
                    Expect(p.Encounter?.Chase!=null&&p.Encounter.Winner==h.Id,
                        "真实斗法落败，胜者追杀 "+(p.Encounter?.Result??world.Duels.LastOrDefault()?.Result));
                    toastLife=0;
                    break;
                case 3:
                    Snapshot("ground");Press(Key.Space);if(controlPicker==1)Press(Key.Key1);
                    Expect(p.Pilot!=null&&h.Pilot!=null&&p.Encounter?.Chase?.Airborne==true,"败者起飞，追兵跟飞 "+toast);
                    FlyAway(5);
                    Expect(p.Pilot is {Distance:>0}&&h.Pilot is {Distance:>0},"双方在空中移动并扣减航程");
                    toastLife=0;
                    break;
                case 4:
                    Snapshot("chase");Press(Key.F5);savedState=Storage.Hash(world);
                    Load("quick");Speed(0);Select(1,true,false);toastLife=0;
                    break;
                case 5:
                    Expect(Storage.Hash(world)==savedState&&p.Encounter?.Chase?.Airborne==true,"实机存读保留空中追击");
                    Press(Key.F10);toastLife=0;
                    break;
                case 6:
                    Snapshot("resume");
                    FlyAway(30);
                    Expect(world.Escapes==1&&world.DuelDeaths==0&&p.Pilot is {Care:>0}&&h.Pilot==null&&
                        world.FlightLeft(h,Way.Escape)<1e-8,"追兵航程耗尽，败者仍在空中");
                    break;
                case 7:
                    Snapshot("escape");Press(Key.Space);
                    Expect(p.Pilot==null&&p.Act==Work.Heal,"落地后养伤");
                    GD.Print("AIR HUNT UI PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("AIR HUNT UI FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
