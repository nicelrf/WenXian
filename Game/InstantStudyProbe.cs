using Godot;
using WenXian.Sim;
using static WenXian.Sim.SecretArt;

namespace WenXian.Game;

public partial class Main {
    int studyDrawWait;
    void InstantStudyProbe(){
        if(++captureFrame%5!=0)return;
        try{
            int step=++probeStep;
            // Selecting a book and drawing its actions happen in separate callbacks.
            // Wait for the actual button. Never retry a learning click or skip an assertion.
            if(step is 13 or 17 or 21 or 25){
                var button=new Vector2(1284,829);
                if(!hits.Skip(terrainHitCount).Any(h=>h.r.HasPoint(button))){
                    if(++studyDrawWait>12)throw new Exception($"未显示学习按钮，第{step}步，页面{part}，书卷{pouchBook.Name}，提示{toast}");
                    probeStep--;QueueRedraw();return;
                }
                if(studyDrawWait>0)GD.Print("STUDY WAIT ",step," ",studyDrawWait);
                studyDrawWait=0;
            }
            if(step==1){
                world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["artisanRate"]=0,["shopChance"]=0},maps:[Region.Generate(418,0,96,96)]);
                EnterWorld();Speed(0);
                var reader=SpawnForPanel(new BirthPlan{Name="许飞白",Roots=4});
                world.PlanPath(reader,Discipline.Body);world.Promote(reader,true);world.Promote(reader,true);
                Select(reader.Id,true);toastLife=0;QueueRedraw();
                return;
            }
            var p=world.Get(1)!;
            switch(step){
                case 2:Click(1360,339);break;
                case 3:if(!AtGrants())break;
                    Snapshot("grant");Click(1176,798);break;
                case 4:Expect(view==Page.Treasury&&focusItem?.Key==World.BookOf(Yin).Key,"从赐予打开赠送秘籍");
                    ClickTreasurySlot(0);probeStep=93;break;
                case 94:Snapshot("treasury");Click(620,795);probeStep=4;break;
                case 5:Expect(p.Bag.CopiesOf(Yin)==1&&p.Reading(Yin)!=null&&!p.Knows(Yin),"赐卷入袋，未直接学会");
                    Expect(world.GiveTreasure(p,World.BookOf(Swords).Key)&&world.GiveTreasure(p,World.BookOf(Marsh).Key)&&
                        world.GiveTreasure(p,World.BookOf(Giant).Key)&&world.SetVocation(p,Vocation.Forge)&&
                        world.GiveTreasure(p,"gear.plan.0")&&world.GiveTreasure(p,"gear.plan.1")&&world.GiveTreasure(p,"gear.plan.2")&&
                        world.GiveTreasure(p,"gear.plan.3"),"备齐多本秘籍和图谱");
                    savedState=Storage.Hash(world);Snapshot("gifted");Click(839,465);probeStep=33;break;
                case 34:Expect(view==Page.Game&&part==PouchBookPart&&pouchBook.Manual==Yin&&Storage.Hash(world)==savedState,
                    "宝阁定位到刚赐的极阴诀，未直接学成");Press(Key.Escape);break;
                case 35:Expect(part==9&&pouchGroup==5,"从赐卷详情返回储物袋");probeStep=5;break;
                case 6:Click(1004,339);break;
                case 7:Click(1024,839);break;
                case 8:Expect(part==9&&pouchRows.Count>=8,"打开储物袋");Click(1304,454);break;
                case 9:Expect(pouchGroup==5&&pouchRows.Count==4&&pouchRows[1].Manual==Swords&&pouchRows[2].Manual==Marsh,"书卷分类定位");
                    Snapshot("books");savedState=Storage.Hash(world);ClickBagSlot(2);break;
                case 10:Expect(part==PouchBookPart,"点击图标查看不合条件的秘籍");Snapshot("blocked");Click(1284,829);break;
                case 11:Expect(Storage.Hash(world)==savedState,"流派不符不可强行研习");Press(Key.Escape);break;
                case 12:Expect(part==9&&pouchGroup==5,"返回书卷分类");ClickBagSlot(1);break;
                case 13:Expect(part==PouchBookPart&&pouchBook.Manual==Swords,"点开万剑一发");Snapshot("manual");Click(1284,829);break;
                case 14:Expect(p.Knows(Swords)&&p.MainSecret==Swords&&p.Reading(Giant)?.Due==15*World.Year&&world.Tick==0,"暂停时跳过五十年，不改变另一卷");
                    savedState=Storage.Hash(world);Snapshot("mastered");Click(1284,829,true);break;
                case 15:Expect(Storage.Hash(world)==savedState,"双击不误学或改变主修");Press(Key.Escape);break;
                case 16:ClickBagSlot(0);break;
                case 17:Expect(part==PouchBookPart&&pouchBook.Manual==Yin&&world.SecretBlock(p,Yin,instant:true)=="","选中极阴诀并可学");Snapshot("yin");Click(1284,829);break;
                case 18:Expect(p.Knows(Yin)&&p.Bag.CopiesOf(Yin)==1&&p.Reading(Yin)==null,$"储物袋学习后仍保留秘籍，已学{p.Knows(Yin)}，存卷{p.Bag.CopiesOf(Yin)}，研习中{p.Reading(Yin)!=null}，提示{toast}");Press(Key.Escape);break;
                case 19:ClickBagSlot(3);probeStep=35;break;
                case 36:Expect(part==PouchBookPart&&pouchBook.Manual==Giant,"查看巨灵神功");Click(1045,827);break;
                case 37:Expect(view==Page.School&&sub==2,"查看全部秘籍");Click(1145,237+6*77+51);break;
                case 38:Expect(part==PouchBookPart&&pouchBook.Manual==Giant&&!p.Knows(Giant),"从秘籍页定位原卷，不提前学会");Press(Key.Escape);break;
                case 39:Click(1240,454);probeStep=19;break;
                case 20:Expect(pouchGroup==4&&pouchRows.Count==4,"切换至图谱");ClickBagSlot(3);break;
                case 21:Expect(part==PouchBookPart,"打开图纸");Snapshot("drawing");Click(1284,829);break;
                case 22:Expect(p.Shop.Knows(Design.Pin2)&&!p.Shop.Knows(Design.Needle),"只学指定图纸");
                    savedState=Storage.Hash(world);Save("instant");Load("instant");break;
                case 23:{
                    Expect(selected==0&&savedState==Storage.Hash(world),"保存后读回一致");
                    world.Advance(World.Month);Expect(p.Knows(Swords)&&p.Knows(Yin)&&!p.Knows(Marsh)&&p.Reading(Giant)!=null,"续推保持所学");
                    var teacher=SpawnForPanel();world.PlanPath(teacher,Discipline.Body);world.Promote(teacher,true);
                    var pupil=SpawnForPanel();world.PlanPath(pupil,Discipline.Body);world.Promote(pupil,true);
                    Expect(world.Awaken(teacher,true)&&world.DivineGrant(pupil,world.Laws[^1])==""&&world.Awaken(teacher,true)&&
                        world.GiveTreasure(pupil,"scroll."+world.Laws[^1].Id),"备好一门在读功法和一卷抄本");
                    Select(pupil.Id,true);OpenPouch(5);toastLife=0;break;
                }
                case 24:Expect(pouchRows.Count==1&&pouchRows[0].Copy!=null,"储物袋显示抄本");ClickBagSlot(0);break;
                case 25:Expect(part==PouchBookPart&&pouchBook.Copy!=null,"打开功法抄本");Snapshot("arts");Click(1284,829);break;
                case 26:Expect(world.Get(selected)!.Arts.Contains(world.Laws[^1].Id)&&world.Get(selected)!.Studies?.Count==1&&
                    world.Get(selected)!.Bag.Copies.Count==0,"抄本指定学成，保留在读功法");Click(1273,339);break;
                case 27:Click(1090,787);break;
                case 28:Expect(view==Page.School,"从弟子功法进入");Click(555,200);break;
                case 29:Expect(sub==3&&world.Get(3)!.Studies?.Count==1,"在读功法页");Click(968,285);break;
                case 30:Expect(world.Get(3)!.Studies==null&&world.Get(3)!.Arts.Contains(world.Laws[^2].Id)&&
                    world.Tick==World.Month,"在读功法跳过剩余时间");
                    Expect(world.GuideLesson(world.Get(2)!,world.Get(3)!,world.Get(2)!.Arts.Single(id=>world.Laws[id].PrivateTeaching)),"师徒面授");break;
                case 31:Expect(sub==3&&world.Get(3)!.Studies?.Count==1,"面授中也能看到研习");Snapshot("lesson");Click(968,285);break;
                case 32:Expect(world.Get(2)!.Pending==-1&&world.Get(3)!.Pending==-1&&
                    world.Get(3)!.Arts.Contains(world.Get(2)!.Arts.Single(id=>world.Laws[id].PrivateTeaching))&&world.Tick==World.Month,"研习中页同时解除师徒授课");
                    savedState=Storage.Hash(world);Press(Key.Escape);Save("lesson");Load("lesson");break;
                case 33:Expect(selected==0&&Storage.Hash(world)==savedState,"普通功法学成后存读一致");
                    world.Advance(World.Year);
                    GD.Print("INSTANT STUDY COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("INSTANT STUDY FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
