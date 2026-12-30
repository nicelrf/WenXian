using Godot;
using WenXian.Sim;
namespace WenXian.Game;
public partial class Main {
    void CompoundTest(){
        if(++captureFrame%5!=0)return;
        try{
            const int side=128,site=64*side+36;
            var s=world.Sects.Values.FirstOrDefault()!;
            var leader=world.Get(1)!;
            switch(++probeStep){
                case 1:{
                    var land=Region.Generate(315,0,side,side,pixels:Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray());
                    world=new World(761,0,rules,new(rules.Default){["visitors"]=0,["settle"]=0,["sectChance"]=0},maps:[land]);
                    var p=world.SpawnAt(0,site,new BirthPlan{Name="顾清河",Roots=1});
                    world.PlanPath(p,Discipline.Body);world.Promote(p,true);
                    p.Stones=5000;p.Until=10*World.Year;
                    EnterWorld();Speed(0);Select(p.Id);toastLife=0;break;
                }
                case 2:Click(234,844);break;
                case 3:Click(931,118);break;
                case 4:
                    Expect(view==Page.Compound&&s is {WildCourt:true}&&s.Has(Hall.Main)&&s.Has(Hall.Store)&&s.Has(Hall.Dorm),
                        "山野开宗，大殿、库房和弟子房同时落成");
                    toastLife=0;break;
                case 5:Snapshot("foundation");Click(1161,96);break;
                case 6:
                    Expect(view==Page.Game,"定位山门");Snapshot("map");
                    var pupil=world.SpawnAt(0,site+side+1,new BirthPlan{Name="沈照雪",Roots=1});
                    Expect(world.Admit(s,pupil),"门人入住弟子房");
                    leader.Bag.Ore=2;leader.Bag.Hide=1;leader.Bag.Pills=3;
                    world.RefreshOffers(leader);OpenSect(s);break;
                case 7:Click(365,196);break;
                case 8:Snapshot("members");Click(896,268);break;
                case 9:Snapshot("beds");Click(551,202);break;
                case 10:Click(813,268);break;
                case 11:
                    Expect(hallTab==2&&hallMode==1,"进入行囊入库");
                    Snapshot("deposit");savedState=Storage.Hash(world);
                    Click(584,385);break;
                case 12:
                    Expect(storeSelection?.Name=="玄铁"&&Storage.Hash(world)==savedState,"选中材料不转移物品");
                    Click(1190,710);break;
                case 13:
                    Expect(s.Stock.Ore==1&&leader.Bag.Ore==1,"单件交存");
                    Click(1190,710);break;
                case 14:
                    Expect(s.Stock.Ore==2&&leader.Bag.Ore==0,"整格移空后刷新");
                    Click(584,385);break;
                case 15:
                    Expect(storeSelection?.Name=="兽皮","选中兽皮");Click(1190,710);break;
                case 16:
                    Expect(s.Stock.Hide==1&&leader.Bag.Hide==0,"不同材料独立结算");
                    Click(505,385);break;
                case 17:Click(1190,710);break;
                case 18:
                    Expect(s.Pills==1&&leader.Bag.Pills==2,"存一颗筑基丹");Click(833,385);break;
                case 19:
                    Expect(storeSelection?.Name=="灵石","灵石同格切换交存数额");Click(1000,710);break;
                case 20:
                    Expect(s.Stones==100&&leader.Stones==3900,"交存指定数额");Click(540,266);break;
                case 21:
                    Expect(hallMode==0&&storeSelection?.Name=="筑基丹","同格选择领丹或炼化");
                    toastLife=0;pointer=new(315,438);break;
                case 22:Snapshot("store");Click(1190,710);break;
                case 23:
                    Expect(s.Pills==0&&leader.Bag.Pills==3&&!leader.Refining,"领取单颗不会直接炼化");Press(Key.Escape);break;
                case 24:Save("grid-court");savedState=Storage.Hash(world);Load("grid-court");Speed(0);break;
                case 25:
                    Expect(savedState==Storage.Hash(world)&&s.Stock.Ore==2&&s.Stock.Hide==1&&s.Stones==100,"库房与住处读回一致");
                    var copy=Storage.Decode(Storage.Encode(world),rules);
                    world.Advance(World.Month);copy.Advance(World.Month);
                    Expect(Storage.Hash(world)==Storage.Hash(copy),"读档后继续推演一致");
                    var room=s.Buildings.First(b=>b.Kind==Hall.Dorm);
                    OpenSect(s,room);toastLife=0;break;
                case 26:
                    Expect(view==Page.Compound&&roomFilter is {Residents.Count:>0},"查看实际入住者");Snapshot("room");
                    Load("sample");Speed(0);
                    var large=world.Sects.Values.First(c=>c.Has(Hall.Library)&&c.Has(Hall.Forge));
                    selected=large.Leader;Open(Page.Game);OpenSect(large);AtHall(5);break;
                case 27:Snapshot("shelves");AtHall(3);break;
                case 28:Snapshot("forge");AtHall(2);break;
                case 29:Snapshot("sample-store");
                    GD.Print("COMPOUND COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("COMPOUND FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
