using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void CombatFlightProbe(){
        if(++captureFrame%6!=0)return;
        const int size=64,mid=size*32+32;
        try{
            int step=++probeStep;
            if(step==1){
                var map=Region.Generate(418,0,size,size,pixels:Enumerable.Repeat((byte)1,size*size).ToArray());
                foreach(var (lo,hi) in TerrainBrush.Rows(map,mid,12))
                    for(int k=lo;k<=hi;k++)map.SuppressedTrees.Add(k);
                world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0},[map]);
                var hero=world.SpawnAt(0,mid,new BirthPlan{Name="云行舟",Roots=1});
                world.SpawnAt(0,mid+2,new BirthPlan{Name="梁如明",Roots=1});
                foreach(var actor in world.People){
                    world.PlanPath(actor,Discipline.Body);
                    world.Promote(actor,true);world.Promote(actor,true);
                    actor.Xp=world.Need(actor)*.25;actor.Until=World.Year;actor.Stones=100;
                }
                world.GiveBoat(hero);world.GiveSword(hero);
                world.Reindex();seed=world.Seed;EnterWorld();Speed(0);Select(hero.Id,true);zoom=2.2f;
                return;
            }
            var p=world.Get(1)!;
            switch(step){
                case 2:
                    Press(Key.F);Speed(0);
                    var err=world.PlayerChallenge(p,world.Get(2)!,DuelMotive.Wealth);
                    Expect(err==""&&p.Encounter!=null,"进入斗法 "+err);
                    break;
                case 3:Press(Key.Space);break;
                case 4:
                    Expect(toast==world.CombatFlightHint&&controlPicker==0&&p.Encounter!=null&&!world.Piloting,"中期近敌禁止起飞 "+toast);
                    Snapshot("blocked");
                    p.Xp=world.Need(p)*.5;toastLife=0;Press(Key.F10);
                    break;
                case 5:Snapshot("combat");Press(Key.Space);break;
                case 6:
                    Expect(controlPicker==1&&world.FlyingWays().Length==3,"后期可选择三种方式");
                    Snapshot("choices");Press(Key.Key3);
                    break;
                case 7:
                    Expect(p.Encounter==null&&p.Mode==Way.Escape&&world.Piloting,"临阵遁空 "+toast);
                    world.DirectX=-1;world.Advance(6);world.DirectX=0;toastLife=0;
                    break;
                case 8:
                    Expect(p.Pilot is {Distance:>0}&&world.ActiveDuels.Count==0,"飞离后按里程消耗");
                    Snapshot("airborne");Press(Key.Space);
                    break;
                default:
                    Expect(!world.Piloting&&p.Encounter==null,"降落后已脱战 "+toast);
                    GD.Print("COMBAT FLIGHT UI PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("COMBAT FLIGHT UI FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
