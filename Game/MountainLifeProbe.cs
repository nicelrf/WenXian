using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    WildBeast? checkedChief;
    void MountainLifeProbe(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0,["mountainChiefChance"]=100},
                        [Region.Generate(418,0,128,128)],greatWild:true);
                    world.Advance(100*World.Year);
                    checkedChief=world.BeastsOn(world.GreatWildMap).Single(b=>b.Mountain&&b.Boss);
                    EnterWorld();Speed(0);
                    ViewWild(world.GreatWildMap,checkedChief.Cell);
                    break;
                }
                case 2:{
                    OpenField(6);toastLife=0;
                    break;
                }
                case 3:
                    Expect(world.IsGreatWild(current)&&view==Page.Field&&sub==6,"十万大山山野妖兽入口可见");
                    Snapshot("01-山野妖兽");
                    Click(1009,294);
                    break;
                case 4:{
                    var b=checkedChief!;
                    Expect(view==Page.Game&&current==b.Map&&beastBounds.ContainsKey(b.Id),"首领可定位，模型在十万大山地图绘制");
                    Snapshot("02-百年小首领");
                    var m=world.Maps[b.Map];
                    var at=m.Point(b.Cell);
                    int cell=Enumerable.Range(0,m.Cells.Length).First(c=>m.OpenGround(c)&&m.DistanceSquared(c,b.Cell) is >=9 and <=16&&
                        m.ClearPatch(c,b.Cell)&&world.MountainGround(b.Map,c)&&world.GroundClear(b.Map,m.Point(c).X,m.Point(c).Y,at.X,at.Y));
                    var p=world.SpawnAt(0,world.Maps[0].FindLand(0));
                    Expect(world.EditVital(p,new(p.Name,p.Roots,2,Discipline.Spell,0,120,100,100,false))=="","验收修士可出战");
                    world.Mountains!.Visits.Add(p.Id,new(){Origin=p.Site,Arrived=world.Tick});
                    p.Site=world.Locate(b.Map,cell);
                    (p.X,p.Y)=m.Point(cell);
                    Expect(world.Possess(p)&&world.ControlStop()=="","入山附身可停步出战");
                    p.Bag.AddPaper(Design.Fire,0,0,2);
                    break;
                }
                case 5:{
                    var p=world.Get(world.PossessedId)!;
                    string chosen=Formula.All[(int)Design.Fire].Name;
                    var choices=world.HuntAttacks(p);
                    int presses=System.Array.IndexOf(choices,chosen);
                    Expect(presses>0,"兽战可选火符");
                    var area=beastBounds[checkedChief!.Id];
                    var aim=(from y in Enumerable.Range(1,9) from x in Enumerable.Range(1,9)
                             select area.Position+area.Size*new Vector2(x/10f,y/10f))
                        .OrderBy(pos=>pos.DistanceSquaredTo(area.GetCenter())).First(pos=>{
                            pointer=pos;return ControlGround()&&WildAtPointer()==checkedChief;
                        });
                    pointer=new(719,576);
                    if(WildAtPointer()==null){
                        Press(Key.X);Expect(controlPicker==2,"空地上 X 打开招式栏");Press(Key.X);
                    }
                    GetViewport().PushInput(new InputEventMouseMotion{Position=aim,GlobalPosition=aim},true);
                    for(int i=0;i<presses;i++)Press(Key.X);
                    Expect(huntChoice==chosen,"X 切至指定符箓");
                    break;
                }
                case 6:{
                    var b=checkedChief!;
                    var p=world.Get(world.PossessedId)!;
                    string chosen=huntChoice;
                    var hit=pointer;
                    Expect(ControlGround()&&WildAtPointer()==b,"鼠标仍指向猎妖换招时选中的首领");
                    long before=p.Bag.Papers.Where(s=>s.Kind==Design.Fire).Sum(s=>s.Count);
                    Click(hit.X,hit.Y);
                    var shot=world.WildCombat.GetValueOrDefault(p.Id)?.Attack?.Shot;
                    long after=p.Bag.Papers.Where(s=>s.Kind==Design.Fire).Sum(s=>s.Count);
                    Expect(shot?.AimedAt==b.Id&&shot.Blow.Move==chosen&&b.Hp==1&&after==before-1,
                        $"选中{chosen}，蓄势 {shot?.Blow.Move??"无"}，符纸 {before} → {after}，目标 {shot?.AimedAt}。{toast}");
                    Press(Key.Key4);
                    Expect(world.OpeningBody(p)==null&&world.WildCombat[p.Id].Attack?.Shot==shot&&
                        p.Bag.Papers.Where(s=>s.Kind==Design.Fire).Sum(s=>s.Count)==after,
                        "猎妖蓄力期间不叠加空放或重复扣符");
                    savedState=Storage.Hash(world);Save("hunt-cast");Load("hunt-cast");
                    Expect(Storage.Hash(world)==savedState,"所选招式蓄势时存读一致");
                    checkedChief=world.BeastById(b.Id);
                    break;
                }
                case 7:
                    for(int i=0;i<16&&checkedChief!.Hp==1;i++)world.Advance(1);
                    Expect(checkedChief!.Hp<1&&checkedChief.Hit==world.Tick,"命中当刻记入伤害");
                    Snapshot("03-附身围猎");
                    GD.Print("MOUNTAIN LIFE UI PASS");
                    running=false;GetTree().Quit();
                    break;
            }
        }catch(Exception ex){GD.PrintErr("MOUNTAIN LIFE UI FAILED ",ex);running=false;GetTree().Quit(1);}
    }
}
