using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    // Sample two footfalls in each encounter, with the next attack still recovering.
    void RangedRunProbe(){
        if(++captureFrame%4!=0)return;
        string[] names=["spell-body","staff-body","spell-beast","staff-boss"];
        int n=probeStep++;
        try{
            if(n>0){
                Snapshot(names[(n-1)/2]+"-"+(1+(n-1)%2));
                Expect(Storage.Hash(world)==savedState,"rendering preserved running combat");
            }
            if(n==names.Length*2){GD.Print("RANGED RUN COMPLETE");running=false;GetTree().Quit();return;}
            int i=n/2;
            if(n%2==0){
                FieldStage(23,foothill:i>=2);
                var a=Artisan(Crop,28,68);
                a.Until=World.Year;
                world.PlanPath(a,i%2==0?Discipline.Spell:Discipline.Spirit);world.Promote(a,true);
                if(i%2!=0)Expect(world.AcquireWear(a,Armory.Weapon(1,Armory.Staff),true),"equipped staff");
                if(i<2){
                    var foe=Artisan(Crop,31,66);foe.Until=World.Year;
                    world.PlanPath(foe,Discipline.Body);world.Promote(foe,true);
                    foe.X=a.X+58;foe.Y=a.Y;
                    var live=world.Challenge(a,foe,DuelMotive.Spar)!.Live!;
                    live.A.Ready=live.B.Ready=30;
                }else{
                    var life=world.MountainLife!;
                    int home=Crop+1-96;
                    life.Beasts.Add(new WildBeast{Mountain=true,Id=World.MountainIdStart+(++life.Serial),
                        Kind=i==2?17:1,Grade=1,Size=i==2?100:300,MountainHome=home,Cell=home,From=home,
                        Scout=i==2?new(){Team=-1}:null,Target=a.Id,End=World.Year,NextStep=20,NextAttack=20});
                    life.Fighters[a.Id]=new(){NextAttack=20};
                }
                world.Advance(2);
            }else world.Advance(1);
            var p=world.People[0];
            selected=p.Id;zoom=4;carry=.88;toastLife=0;Track(p);
            var body=p.Encounter?.Live?.A;
            Expect(i<2?body is {SpacingStep:true}:p.Moving&&world.Footwork(p).Style==Gait.Run,names[i]+" "+p.Why);
            if(i<2){
                var pursuer=world.People[1];
                int pursuerStage=MapWardrobe.Stage(pursuer.Age(world.Tick),pursuer.AppearanceShare(world.Tick)>=.7);
                var legs=p.Encounter!.Live!.B;
                Expect(legs.SpacingStep&&legs.X<legs.PrevX&&pursuer.Fatigue>0&&
                    StepCycle(pursuer,Sky.Model(world.OutfitOf(pursuer),pursuerStage,0)).Style==Gait.Run,
                    $"{names[i]} tick={world.Tick} 体修疾跑追击，疲劳={pursuer.Fatigue:F5}");
            }
            int stage=MapWardrobe.Stage(p.Age(world.Tick),p.AppearanceShare(world.Tick)>=.7);
            var cycle=StepCycle(p,Sky.Model(world.OutfitOf(p),stage,0));
            Expect(cycle.Style==Gait.Run,$"{names[i]} tick={world.Tick} {cycle.Style} phase={cycle.Phase:F3}");
            savedState=Storage.Hash(world);QueueRedraw();
        }catch(Exception e){GD.PrintErr("RANGED RUN FAILED ",n," ",e);running=false;GetTree().Quit(2);}
    }
}
