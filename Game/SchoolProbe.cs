using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void SchoolsTest(){
        if(++captureFrame%5!=0)return;
        try{
            var p=world.Get(1)!;
            switch(++probeStep){
                case 1:{
                    var region=Region.Generate(418,0,96,96);
                    world=new World(418,0,rules,new(rules.Default){["insight"]=0,["visitors"]=0},maps:[region]);
                    EnterWorld();Speed(0);labels=false;
                    p=SpawnForPanel(new BirthPlan{Name="沈闻雪",Woman=true,Roots=1});
                    world.PlanPath(p,Discipline.Spirit);world.Promote(p,true);
                    p.Until=World.Year*4;world.Advance(World.Year*3);
                    Expect(world.Awaken(p,true),"insight after choosing a path");
                    world.Apply(rules,new(rules.Default){["visitors"]=0,["heavenArt"]=0});
                    for(int i=0;i<6;i++)Expect(world.Awaken(p,true),"six ordinary arts");
                    Select(p.Id);zoom=2.4f;Track(p);toastLife=0;pointer=new(10,10);break;
                }
                case 2:Click(1276,ProfileTabsY+30);break;
                case 3:Expect(part==3&&p.Arts.Count==8,"eight laws in profile");Snapshot("profile");Click(1082,776);break;
                case 4:Expect(view==Page.School,"open all schools");Snapshot("library");Click(814,795);break;
                case 5:Expect(index==1,"second page");savedState=p.Arts[6].ToString();Click(1095,285);break;
                case 6:Expect(p.Arts[2].ToString()==savedState&&p.ManualArts,"swap reserve into second auxiliary");Click(624,794);break;
                case 7:Expect(index==0,"first page");toastLife=0;Click(1196,289);break;
                case 8:Expect(view==Page.Law,"lineage");Click(780,316);break;
                case 9:Expect(lawMode==4&&world.Laws[lawId] is {PrivateTeaching:true,School:Discipline.Spirit},"starter skill detail");Snapshot("skills");Press(Key.Escape);break;
                case 10:Expect(view==Page.School,"return to all schools");Click(448,203);break;
                case 11:Expect(sub==1&&p.Wolves![0].Level==2,"grown companions");Snapshot("wolves");Press(Key.Escape);break;
                case 12:Expect(view==Page.Game&&part==3,"profile remained");Press(Key.F5);savedState=Storage.Hash(world);break;
                case 13:Load("quick");Speed(0);break;
                case 14:
                    Expect(Storage.Hash(world)==savedState,"save after switching");
                    p=SpawnForPanel();world.PlanPath(p,Discipline.Body);world.Promote(p,true);
                    Select(p.Id);part=7;toastLife=0;break;
                case 15:
                    p=world.Get(selected)!;
                    Expect(world.FightingStats(p).Damage>world.Stats(p).Damage,"body stat panel");Snapshot("body");
                    p=SpawnForPanel();world.PlanPath(p,Discipline.Spell);world.Promote(p,true);
                    Select(p.Id);part=3;toastLife=0;break;
                case 16:
                    Expect(world.PreviewSchool(world.Get(selected)!)?.Kind==AttackKind.Spell,"spell profile");
                    Snapshot("spell");Select(1);p=world.Get(1)!;
                    var ordinary=world.Laws[p.Arts.First(id=>world.Laws[id].HasFixedGain)];
                    SeeLaw(ordinary,p.Id);LawMode(4);break;
                case 17:
                    Expect(world.Laws[lawId].HasFixedGain&&lawMode==4,"fixed attribute details");
                    Snapshot("fixed-attribute");OpenTreasury("秘籍");break;
                case 18:
                    Expect(view==Page.Treasury,"heavenly tome shelf");Snapshot("heavenly-tomes");
                    var scroll=world.Laws.First(f=>f.HasFixedGain);
                    OpenTreasury(scroll.Name);
                    var item=world.Catalogue()["scroll."+scroll.Id];
                    Expect(GrantItem(p,item,Law.CopyLimit)&&!world.GiveTreasure(p,item.Key),"public art copies stop at five");
                    break;
                case 19:
                    Expect(view==Page.Treasury,"copy quota is visible in the treasury");Snapshot("copy-quota");
                    Open(Page.Library);break;
                case 20:
                    Expect(BuildDirectory().Count==world.Laws.Count(f=>f.Origin!="筑基择道"),"default catalogue excludes private starter arts");
                    filter="筑基初悟";
                    Expect(BuildDirectory().Count==world.Laws.Count(f=>f.PrivateTeaching),"private starter arts can still be found by search");
                    GD.Print("SCHOOLS COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("SCHOOLS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
