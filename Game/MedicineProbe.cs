using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    void MedicineProbe(){
        if(++captureFrame%5!=0)return;
        try{
            if(++probeStep==1){
                const int side=96,center=side*48+48;
                var cells=Enumerable.Repeat((byte)1,side*side).ToArray();
                for(int i=0;i<cells.Length;i++)if(i%side<44)cells[i]=2;
                var map=Region.Generate(418,0,side,side,pixels:cells);
                world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0},[map]);
                var hero=world.SpawnAt(0,center,new BirthPlan{Name="温照月",Roots=1});
                Expect(world.Possess(hero),"进入附身");
                EnterWorld();Speed(0);Select(hero.Id,true);zoom=1.5f;toastLife=0;
                return;
            }
            var p=world.Get(1)!;
            switch(probeStep){
                case 2:OpenPouch();break;
                case 3:Snapshot("pouch");Click(1131,405);break;
                case 4:
                    Expect(view==Page.Medicine&&remedyRows.Count>0,"行囊进入药庐");
                    Snapshot("herbs");Click(626,253);break;
                case 5:
                    int row=remedyRows.FindIndex(h=>h.Kind==Medicine.Dew&&h.Ready(world.Tick)&&h.Distance2>0);
                    Expect(row is >=0 and <6,"查找甘霖草");
                    Click(1220,321+row*78);toastLife=0;break;
                case 6:
                    Expect(view==Page.Game&&p.HerbTrip!=null,"实际动身");
                    Expect(visibleHerbs.Any(h=>h.Ripe)&&visibleHerbs.Any(h=>!h.Ripe),"地图同时绘制成株和幼株");
                    Snapshot("map-natural");herbNames=true;break;
                case 7:
                    Snapshot("map");savedState=Storage.Hash(world);Press(Key.U);probeStep=34;break;
                case 35:Click(1186,198);break;
                case 36:
                    Expect(sub==3&&HerbActivity(p).Contains("甘霖草")&&savedState==Storage.Hash(world),
                        "采药途中可翻看寻药近况，不打断脚程");
                    Snapshot("herb-trip");Press(Key.Escape);
                    for(int i=0;i<600&&p.HerbTrip!=null;i++)world.Advance(1);
                    Expect(p.Bag.Doses(Medicine.Dew)==2,"亲采入袋");
                    Press(Key.U);probeStep=7;break;
                case 8:Expect(view==Page.Medicine,"按键打开药庐");Click(769,199);break;
                case 9:Expect(sub==1,"查看丹方");Snapshot("formulas");Click(1238,276);break;
                case 10:
                    Expect(p.Furnace!=null&&p.Bag.Doses(Medicine.Dew)==0,"耗材开炉");
                    world.Advance(25);Press(Key.U);break;
                case 11:Click(769,197);break;
                case 12:Snapshot("brewing");Press(Key.Escape);world.Advance(25);Press(Key.U);break;
                case 13:Expect(p.Bag.Doses(Medicine.Spring)==2,"足时成丹");Click(980,200);break;
                case 14:Snapshot("source");Click(1210,718);break;
                case 15:
                    Expect(p.Bag.Doses(Medicine.Spring)==2,"无伤不耗药");
                    Press(Key.Escape);toastLife=0;
                    p.Act=Work.Heal;p.Until=world.Tick+200;
                    Press(Key.U);break;
                case 16:Click(980,200);break;
                case 17:Click(1210,718);break;
                case 18:Expect(p.Bag.Doses(Medicine.Spring)==1&&p.Until==world.Tick+100,"服药缩短调养");Snapshot("taken");Press(Key.Escape);break;
                case 19:OpenField();break;
                case 20:{
                    var tab=FieldTabBounds(5).GetCenter();
                    Click(tab.X,tab.Y);break;
                }
                case 21:Expect(view==Page.Medicine,"山野见闻进入药庐");Press(Key.Escape);OpenPouch();toastLife=0;break;
                case 22:{
                    Snapshot("pack");
                    var land=Region.Generate(418,0,96,96);
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0},[land],greatWild:true);
                    EnterWorld();Speed(0);
                    int map=world.GreatWildMap;
                    var mountain=world.Maps[map];
                    var nearby=new List<HerbSpot>();
                    world.NearbyHerbs(map,mountain.FindLand(mountain.Cells.Length/2),40,nearby,readyOnly:true);
                    var lotus=nearby.First(h=>h.Kind==Medicine.WildLotus);
                    ViewWild(map,lotus.Cell);zoom=2.55f;
                    break;
                }
                case 23:
                    Expect(visibleHerbs.Any(h=>h.Kind==Medicine.WildLotus&&h.Ripe),"十万大山绘制成熟玄霜莲");
                    Snapshot("mountain-natural");Press(Key.U);break;
                case 24:
                    Expect(view==Page.Medicine&&medicineOwner==0,"五种灵植药庐图谱");
                    Snapshot("herb-plates");Click(1090,253);break;
                case 25:
                    int lotusRow=remedyRows.FindIndex(h=>h.Ready(world.Tick));
                    Expect(herbFilter==Medicine.WildLotus&&lotusRow is >=0 and <6,"筛选可采玄霜莲");
                    Click(1118,320+lotusRow*78);break;
                case 26:{
                    Expect(view==Page.Game&&herbNames&&highlightMap==world.GreatWildMap&&highlightCell>=0,"地图定位玄霜莲");
                    Snapshot("mountain-marked");
                    // Use a real patch on the current human map. Only the speaker
                    // observes it before giving the listener a firsthand report.
                    SwitchMap(0);
                    var region=world.Maps[0];
                    var plots=new List<HerbSpot>();var near=new List<HerbSpot>();
                    world.NearbyHerbs(0,region.Cells.Length/2+region.Width/2,72,plots);
                    var patch=plots.Where(h=>!h.Ready(world.Tick)).MaxBy(h=>{
                        world.NearbyHerbs(0,h.Cell,8,near);
                        return (near.Count>5,h.Kind==Medicine.Stone,near.Select(n=>n.Kind).Distinct().Count(),near.Count);
                    });
                    var source=world.SpawnAt(0,patch.Cell,new BirthPlan{Name="温照月",Roots=1});
                    var listener=world.SpawnAt(0,patch.Cell,new BirthPlan{Name="李怀川",Roots=1});
                    world.ObserveLocalHerbs(source);
                    Expect(world.ReserveMedicine(listener,3),"听者为续脉方留料");
                    Expect(world.TellHerbs(source,listener),"当面说起已知的药材产地");
                    Select(source.Id,true);OpenMedicine(source);savedState=Storage.Hash(world);break;
                }
                case 27:Click(1186,198);break;
                case 28:
                    Expect(view==Page.Medicine&&sub==3&&herbNotes.Any(n=>n.Source==0&&n.Ripe>world.Tick)&&
                        savedState==Storage.Hash(world),"寻药见闻保留亲见的幼株与预计采期，翻阅不改变世界");
                    Snapshot("herb-notes");
                    if(herbNotes.Count>5)Click(1238,790);break;
                case 29:
                    if(herbNotes.Count>5)Expect(index==1,"翻阅下一页见闻");
                    Click(1090,253);break;
                case 30:
                    Expect(herbNoteFilter==Medicine.WildLotus&&herbNotes.Count==0&&savedState==Storage.Hash(world),
                        "切换到未知的玄霜莲不泄露大山产地");
                    Snapshot("herb-unknown");Click(877,577);break;
                case 31:
                    Expect(sub==0&&herbFilter==Medicine.WildLotus&&remedyRows.Count==0,"按所选灵植返回附近页");
                    OpenMedicine(world.Get(2));break;
                case 32:Click(1186,198);break;
                case 33:
                    Expect(sub==3&&medicineOwner==2&&herbNotes.Any(n=>n.Source==1)&&savedState==Storage.Hash(world),
                        "听闻的线索记有转述人，查看不改变世界");
                    Snapshot("herb-heard");Press(Key.Escape);break;
                case 34:
                    Expect(view==Page.Game&&savedState==Storage.Hash(world),"离开寻药见闻不改变模拟");
                    var holder=world.Get(2)!;
                    var goods=world.Catalogue().Values.Where(t=>t.Key.StartsWith("mountain.")).ToArray();
                    Expect(goods.Length==10&&goods.All(t=>world.GiveTreasure(holder,t.Key)),"十种珍材随身可查");
                    OpenMedicine(holder,2);probeStep=36;break;
                case 37:
                    Expect(view==Page.Medicine&&sub==2&&world.Get(2)!.Bag.Medicines?.Count==10,"十种大山材料入药匣");
                    Snapshot("mountain-goods");Click(769,199);break;
                case 38:
                    Expect(sub==1&&index==0,"打开丹方第一页");Click(1104,792);break;
                case 39:
                    Expect(sub==1&&index==1,"翻到珍材丹方");Snapshot("mountain-recipes");
                    Click(1128,351);break;
                case 40:
                    Expect(world.Get(2)!.SavedRecipe==Medicine.FruitRecipe+1,"第二页赤霞方单独留料");
                    Click(904,792);break;
                case 41:
                    Expect(sub==1&&index==0,"返回普通丹方");
                    GD.Print("MEDICINE UI PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("MEDICINE UI FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
