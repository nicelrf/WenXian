using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void StartFateProbe(){
        const int m=128,c=64*m+64;
        var land=Region.Generate(761,0,m,m,pixels:Enumerable.Repeat((byte)1,m*m).ToArray());
        world=new World(761,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0},[land]);
        Actor Born(string name,bool woman=false,int site=c){
            var p=world.SpawnAt(0,site,new BirthPlan{Name=name,Woman=woman,Roots=1});
            p.Until=World.Year*4;return p;
        }
        var hero=Born("温如雪",true);var killer=Born("燕长林");
        var mate=Born("沈听澜");var friend=Born("许青萝",true);var mentor=Born("杜衡",false,c+25);
        var distant=Born("秦岭",false,c+25);
        Expect(world.EditTie(hero,mate,DivineTie.Pair)==""&&world.EditTie(hero,mentor,DivineTie.Study)==""&&
            world.EditBond(hero,friend,new(96,98,98,87))=="","配偶、师承与挚友");
        world.Die(mentor,"遇袭",distant);
        Expect(hero.Testimony==0&&!World.HasFeud(hero,distant.Id),"远处师亡，仅知死讯");
        world.Die(mate,"遇袭",killer);world.Die(friend,"遇袭",killer);
        Expect(hero.Ties?.Cases?.Count(d=>d.Proof!=null)==2,"同一人两桩血仇");
        Expect(world.EditVital(hero,new(hero.Name,hero.Roots,hero.Rank,hero.Path,hero.Xp,null,null,null,true))=="","留下永久伤残");
        world.Reindex();seed=761;EnterWorld();Speed(0);Select(hero.Id,true);zoom=2.6f;toastLife=0;
    }
    void FateProbe(){
        if(++captureFrame%6!=0)return;
        try{
            int step=++probeStep;
            if(step==1){StartFateProbe();return;}
            var hero=world.Get(1)!;
            switch(step){
                case 2:Press(Key.R);break;
                case 3:Expect(world.IsPossessed(hero),"附身识仇者");toastLife=0;Click(1104,298);break;
                case 4:Expect(part==7,"属性入口");Snapshot("attributes");Click(1330,405);break;
                case 5:Expect(part==FatePart,"血仇与伤残");Snapshot("evidence");Click(1272,842);break;
                case 6:Expect(index==1,"仅闻死讯另列");Snapshot("news");Click(1081,842);break;
                case 7:Expect(index==0,"返回两桩指认");Click(1244,683);break;
                case 8:Expect(view==Page.Confirm,"逐案确认放下");Click(926,538);break;
                case 9:Expect(hero.Ties!.Cases!.Count(d=>d.Active)==1&&World.HasFeud(hero,2),"放下一桩，另一桩仍在");
                    toastLife=0;break;
                case 10:Snapshot("forgiven");Click(1352,684);break;
                case 11:Expect(view==Page.Confirm,"逐案确认寻仇");Click(926,538);break;
                case 12:
                    Expect(hero.Encounter is {Motive:DuelMotive.Blood,BloodVictim:3},"以道侣案发起交锋 "+toast);
                    savedState=Storage.Hash(world);Save("blood");Load("blood");break;
                case 13:
                    Expect(world.IsPossessed(hero)&&hero.Encounter?.BloodVictim==3&&savedState==Storage.Hash(world),"附身交战、伤残和指认读回");
                    toastLife=0;break;
                case 14:Snapshot("battle");GD.Print("FATE UI PASS");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("FATE UI FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
