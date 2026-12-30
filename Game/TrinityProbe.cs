using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    // Capture actual wind-ups. The renderer must not advance the encounter,
    // consume a second charge or change which animal receives treatment.
    void TrinityProbe(){
        string[] names=["seal-cast","staff-heal","staff-boost","gauntlets","needle","mirror","shuttle","stamp"];
        if(++captureFrame%4!=0)return;
        try{
            int n=probeStep++;
            if(n>0){
                Snapshot(names[n-1]);
                if(n is 2 or 3){
                    int visible=fightWolfViews.Count(w=>w.Owner.Id==selected);
                    Expect(visible>0&&Sky.PackDraws>=visible,$"3D pack receives staff support, visible={visible} drawn={Sky.PackDraws}");
                }
                Expect(Storage.Hash(world)==savedState,"rendering preserved "+names[n-1]);
            }
            if(n==names.Length){GD.Print("TRINITY COMPLETE");running=false;GetTree().Quit();return;}
            FieldStage(23);
            var p=Artisan(Crop,28,68);var target=Artisan(Crop,31,66);
            p.Until=target.Until=World.Year;
            p.X-=42;target.X+=42;target.Y=p.Y;
            if(n is 1 or 2){
                world.PlanPath(target,Discipline.Spell);world.Promote(target,true);world.Promote(target,true);
                target.Spirit=0;
            }
            target.Bag.Gear.Clear();target.Bag.Papers.Clear();world.RefreshOffers(target);
            if(n<4){
                var path=n switch{0=>Discipline.Spell,3=>Discipline.Body,_=>Discipline.Spirit};
                world.PlanPath(p,path);world.Promote(p,true);
                if(n!=0)Expect(world.AcquireWear(p,Armory.Weapon(1,n==3?Armory.Gloves:Armory.Staff),true),"weapon "+names[n]);
                if(n==1)p.Wolves![0].Health=.24;
            }else{
                Design[] types=[Design.Needle,Design.Mirror,Design.Shuttle,Design.Stamp];
                var design=types[n-4];
                Expect(world.BuyTreasure(p,$"gear.{(int)design}.0.3")&&world.Wear(p,p.Bag.Gear.Last()),"relic "+names[n]);
            }
            var d=world.Challenge(p,target,DuelMotive.Wealth)!;
            var b=d.Live!.A;
            if(n is 1 or 2)d.Live.B.Ready=d.Live.Deadline;
            for(int i=0;i<50&&b.HealRelease==0&&b.Cast==null;i++)world.Advance(1);
            if(n is 1 or 2){
                Expect(b.HealRelease>world.Tick&&b.Cast==null&&b.Pack is {Deployed:true}&&
                    b.HealWolf==(n==1?p.Wolves![0].Number:0),"staff support has a deployed pack");
                world.Advance(b.HealRelease-world.Tick-1);
            }else{
                var cast=b.Cast??throw new Exception("missing attack "+names[n]);
                int action=WeaponAction(cast.Blow,out _);
                Expect(n switch{0=>cast.SpellForm==1&&action<0&&p.Wearing(BodySlot.Weapon)==null,3=>action==6,
                    4 or 6=>action==10,7=>action==11&&cast.Kind==CastKind.Ground,_=>action==11},cast.Blow.Move);
                world.Advance(cast.Release-world.Tick+(n is 4 or 5 or 6?2:n is 0 or 7?-1:0));
            }
            selected=p.Id;zoom=4;carry=0;toastLife=0;Track(p);savedState=Storage.Hash(world);
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("TRINITY FAILED ",probeStep," ",e);running=false;GetTree().Quit(2);}
    }
}
