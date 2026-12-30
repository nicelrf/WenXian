using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    void ArtStudyProbe(){
        if(++captureFrame%5!=0)return;
        try{
            if(++probeStep==1){
                world=new World(874,0,rules,new(rules.Default){["shopChance"]=0,["visitors"]=0,["artisanRate"]=0,
                    ["sectChance"]=0,["insight"]=0,["blackArt"]=0,["earthArt"]=0},maps:[Region.Generate(874,0,96,96)]);
                EnterWorld();Speed(0);
                Actor Add(string name){
                    var p=SpawnForPanel(new BirthPlan{Name=name,Roots=1});
                    world.PlanPath(p,Discipline.Spell);world.Promote(p,true);
                    p.Shop.Next=p.Until=10*World.Year;return p;
                }
                var master=Add("陆清和");var reader=Add("顾明川");
                foreach(int grade in new[]{1,2,3}){
                    world.Config["earthArt"]=grade==3?100:0;world.Config["blackArt"]=grade==2?100:0;
                    Expect(world.Awaken(master,true),"创法");
                    var law=world.Laws[^1];string key="scroll."+law.Id;
                    Expect(world.GiveTreasure(reader,key)&&world.ReadCopy(reader,reader.Bag.Copies.Single()),"录入待研习功法");
                }
                world.Advance(277);
                Select(reader.Id,true);part=3;toastLife=0;pointer=new(10,10);return;
            }
            var a=world.Get(2)!;
            switch(probeStep){
                case 2:Click(1080,787);break;
                case 3:Expect(view==Page.School&&a.Studies?.Count==3,"功法与秘籍");Click(555,200);break;
                case 4:Expect(sub==3&&a.Studying(2)?.Spent==277,"首卷累计到刻");Click(1081,369);break;
                case 5:Expect(world.CurrentStudy(a)?.Law==3,"切换先读");world.Advance(831);break;
                case 6:Expect(a.Studying(3)?.Spent==831&&a.Studying(2)?.Spent==277,"换卷保留进度");
                    Snapshot("study");Click(1192,285);break;
                case 7:Expect(view==Page.Law&&lawMode==3&&studying.Single()==a,"传承中的在读修士");
                    Snapshot("lineage");Press(Key.Escape);break;
                case 8:Expect(view==Page.School&&sub==3,"返回研习中");Click(1081,369);break;
                case 9:world.Advance(World.Year-278);Expect(a.Studying(2)?.Spent==World.Year-1&&!a.Arts.Contains(2),"最后一刻之前未学成");break;
                case 10:Snapshot("before");world.Advance(1);break;
                case 11:Expect(a.Arts.Contains(2)&&a.Studies?.Count==2&&a.Studying(3)?.Spent==831,"满一年入谱，不挤占其他书的进度");
                    Click(240,204);break;
                case 12:Snapshot("learned");Press(Key.Escape);savedState=Storage.Hash(world);Save("study");Load("study");break;
                case 13:Expect(Storage.Hash(world)==savedState,"当前版本存读");
                    world.Advance(1);Expect(a.Studying(3)?.Spent==832,"续推下一卷");
                    GD.Print("ART STUDY COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ART STUDY FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
