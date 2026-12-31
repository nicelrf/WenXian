using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    void DivineEditorProbe(){
        if(++captureFrame%5!=0)return;
        try{
            var p=world.Get(1)!;
            void Fill(int x,int y,string value){
                Click(x,y);
                Expect(GetViewport().GuiGetFocusOwner() is LineEdit,"输入框取得焦点");
                Press(Key.A,true);
                foreach(char c in value){
                    var key=(Key)char.ToUpperInvariant(c);
                    foreach(bool pressed in new[]{true,false})
                        GetViewport().PushInput(new InputEventKey{Keycode=key,PhysicalKeycode=key,Unicode=c,Pressed=pressed},true);
                }
                Expect(GetViewport().GuiGetFocusOwner() is LineEdit field&&field.Text==value,"输入框显示 "+value);
            }
            switch(++probeStep){
                case 1:{
                    const int seed=418;
                    world=new World(seed,0,rules,maps:[Region.Generate(seed,0,128,128)]);
                    EnterWorld();Speed(0);
                    p=SpawnForPanel(new BirthPlan{Name="柳长风"});
                    var peer=SpawnForPanel(new BirthPlan{Name="温照月"});
                    Expect(world.BeginTalk(p,peer,1),"二人当面论道");
                    world.Advance(1);
                    Expect(p.KnowsPerson(peer.Id)&&peer.KnowsPerson(p.Id),"论道后双方已相识");
                    SpawnForPanel(new BirthPlan{Name="莫知遥"});
                    Select(p.Id);toastLife=0;
                    CheckCaptureMap("divine-editor");
                    break;
                }
                case 2:Click(1365,ProfileTabsY+30);break;
                case 3:Expect(part==HeavenPart,"天道页");Click(1030,831);break;
                case 4:
                    Expect(view==Page.Divine&&divineId==p.Id,"天道进入自定义信息");
                    Expect(hits.All(hit=>!hit.r.HasPoint(new Vector2(1005,727))),"独立点化按钮已移除");
                    Fill(280,336,"Yunzhou");break;
                case 5:
                    Expect(divineDirty&&divineFields["姓名"]=="Yunzhou","键盘输入写入姓名草稿");
                    Click(1232,811);break;
                case 6:
                    Expect(view==Page.Confirm&&p.Name=="柳长风","确认前原信息不变");
                    Press(Key.Escape);break;
                case 7:
                    Expect(view==Page.Divine&&p.Name=="柳长风"&&divineFields["姓名"]=="Yunzhou","取消确认保留草稿");
                    Click(1232,811);break;
                case 8:Click(930,535);break;
                case 9:
                    Expect(divineSuccess&&p.Name=="Yunzhou","普通修士姓名已应用");
                    Press(Key.Escape);break;
                case 10:
                    Press(Key.F);Speed(0);
                    p.Bag.Pills=world.PillCount(p);
                    Expect(world.UsePills(p)&&p.Refining,"复现修士正在闭关炼化");
                    Press(Key.I);break;
                case 11:
                    Expect(world.IsPossessed(p)&&view==Page.Divine&&divineId==p.Id,"附身后按 I 打开本人编辑");
                    Click(465,569);break;
                case 12:
                    Expect(divineRank==2,"选定结丹境界");
                    Click(1088,569);break;
                case 13:
                    Expect(divinePath==Discipline.Spirit,"选定灵修修途");
                    Fill(234,635,"320");Fill(635,336,"350");break;
                case 14:Click(1232,811);break;
                case 15:
                    Expect(view==Page.Confirm&&p.Rank==0&&p.Refining,"闭关期间编辑，确认前继续保留原境界与炼化");
                    Click(930,535);break;
                case 16:
                    Expect(divineSuccess&&p.Rank==2&&p.Path==Discipline.Spirit&&p.Xp==320&&p.Left(world.Tick)==350,
                        "附身本人境界、修途、修为及寿元已应用 "+divineMessage);
                    Expect(world.IsPossessed(p)&&p.Wolves?.Count==2&&!p.Refining&&p.Act!=Work.Retreat,
                        "立即改定境界，结束原炼化并保留附身");
                    Snapshot("vital");Click(580,181);break;
                case 17:
                    Fill(320,667,"27");Click(1020,522);break;
                case 18:Click(1232,811);break;
                case 19:Expect(view==Page.Confirm,"人格与志向修改需确认");Click(930,535);break;
                case 20:
                    Expect(divineSuccess&&p.Mood==27&&p.Aim==Aspiration.Duel,"附身本人心情及志向已应用 "+divineMessage);
                    Snapshot("mind");Click(865,181);break;
                case 21:
                    int remove=p.NatureIds[0];
                    Click(329+remove%6*178,326+remove/6*63);break;
                case 22:
                    int add=Enumerable.Range(0,World.Natures.Length).First(id=>!p.NatureIds.Contains(id)&&World.ConflictWith(divineHearts,id)<0);
                    Click(329+add%6*178,326+add/6*63);break;
                case 23:Click(1232,811);break;
                case 24:Expect(view==Page.Confirm,"心性修改需确认");Click(930,535);break;
                case 25:Expect(divineSuccess,"附身本人心性已应用 "+divineMessage);Click(1148,181);break;
                case 26:
                    Expect(divinePeer==2,"编辑器优先选取相识之人");
                    Click(238,396);probeStep=40;break;
                case 41:
                    Expect(divinePeer==3&&!p.KnowsPerson(3)&&!hits.Any(h=>h.r.HasPoint(new Vector2(1232,811))),
                        "未相识时提示先交谈，不显示应用按钮");
                    Snapshot("unacquainted");Click(238,350);break;
                case 42:
                    Expect(divinePeer==2,"可重新选择已相识的修士");
                    Fill(947,342,"25");probeStep=26;break;
                case 27:Click(1232,811);break;
                case 28:Expect(view==Page.Confirm,"好感修改需确认");Click(930,535);break;
                case 29:
                    Expect(divineSuccess&&p.Affinity(2)==25,"附身本人好感已应用 "+divineMessage);
                    Expect(world.Get(2) is {Name:"温照月",Rank:0},"没有改到另一位修士的姓名和境界");
                    Press(Key.Escape);break;
                case 30:{
                    var prior=world;
                    Save("edited");savedState=Storage.Hash(world);Load("edited");
                    Expect(world!=prior,"从新存档载入世界");break;
                }
                case 31:
                    Expect(world.IsPossessed(p)&&Storage.Hash(world)==savedState,"编辑结果存读一致");
                    Press(Key.F);Speed(0);
                    Expect(world.PossessedId==0&&p.Mood==27&&p.Aim==Aspiration.Duel,"退出附身保留最新志向和心情");
                    world.Advance(World.Month);
                    Expect(world.Get(p.Id)==p&&p.Name=="Yunzhou"&&p.Rank==2,"载入后继续推演");
                    GD.Print("DIVINE EDITOR COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("DIVINE EDITOR FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
