using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    ProduceSpot probeReed;
    ProduceSpot probeHideTrack;
    ProduceSpot probeGrass;
    int probeTrack,probeTrackRow;
    void ProduceGrassProbe(){
        if(++captureFrame%6!=0)return;
        try{
            var map=world.Maps[current];
            switch(++probeStep){
                case 1:{
                    const int side=128;
                    map=Region.Generate(418,0,side,side,sea:30,forest:22,mountains:4);
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0},[map]);
                    var spots=new List<ProduceSpot>();
                    world.NearbyProduce(0,(side/2)*(side+1),60,spots,readyOnly:true);
                    var grass=spots.Where(h=>h.Kind==ProduceKind.Grass).ToArray();
                    Expect(grass.Select(h=>Mix(h.Cell,map.Seed)%GrassVariants).Distinct().Count()==GrassVariants,
                        "现行山野生成的长草采用四种草簇");
                    int SampleScore(ProduceSpot h){
                        var (x,y)=map.Point(h.Cell);
                        var nearby=grass.Where(g=>{
                            var (u,v)=map.Point(g.Cell);
                            return Math.Abs(u-x)<370&&Math.Abs(v-y)<170;
                        }).ToArray();
                        return 100*nearby.Select(g=>Mix(g.Cell,map.Seed)%GrassVariants).Distinct().Count()+nearby.Length;
                    }
                    probeGrass=grass.OrderByDescending(SampleScore).First();
                    EnterWorld();Speed(0);showResources=false;toastLife=0;
                    camera=MapPoint(map,probeGrass.Cell);zoom=1.65f;pointer=new(1150,235);
                    savedState=Storage.Hash(world);
                    break;
                }
                case 2:{
                    var area=new Rect2(85,150,1270,600);
                    var visible=mapProduce.Where(h=>h.Kind==ProduceKind.Grass&&area.HasPoint(CellScreen(map,h.Cell))).ToArray();
                    var variants=visible.Select(h=>Mix(h.Cell,map.Seed)%GrassVariants).Distinct().Count();
                    Expect(!map.Imported&&variants>=2,$"原生山野近景显示 {variants} 种长草");
                    Snapshot("01-长草坡");
                    probeGrass=visible.OrderBy(h=>Enumerable.Range(0,8).Count(i=>{
                        int c=map.Adjacent(h.Cell,i);
                        return c>=0&&map.Cells[c] is (byte)Ground.Wood or (byte)Ground.Peak;
                    })).First();
                    camera=MapPoint(map,probeGrass.Cell);zoom=3;break;
                }
                case 3:
                    Expect(mapProduce.Any(h=>h.Cell==probeGrass.Cell&&h.Kind==ProduceKind.Grass),"拉近仍绘制同一处长草");
                    Snapshot("02-长草坡近景");GoToProduce(probeGrass);break;
                case 4:{
                    Snapshot("03-纸料产地");
                    var label=hits.Take(terrainHitCount).First(h=>h.r.Size==new Vector2(124,24)).r.GetCenter();
                    DoubleClick(label.X,label.Y);break;
                }
                case 5:
                    Expect(view==Page.Produce&&produceRows[0].Cell==probeGrass.Cell&&produceRows[0].Kind==ProduceKind.Grass,
                        "双击查到原处长草坡的纸料");
                    Expect(Storage.Hash(world)==savedState,"缩放与物产查询不改变世界");
                    Snapshot("04-长草坡物产");
                    GD.Print("PRODUCE GRASS PASS");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception ex){GD.PrintErr("PRODUCE GRASS FAILED ",ex);running=false;GetTree().Quit(1);}
    }

    void ProduceTracksProbe(){
        if(++captureFrame%6!=0)return;
        try{
            var map=world.Maps[current];
            switch(++probeStep){
                case 1:{
                    const int side=128;
                    map=Region.Generate(418,0,side,side);
                    world=new World(418,0,rules,new(rules.Default){["visitors"]=0},[map]);
                    var spots=new List<ProduceSpot>();
                    world.NearbyProduce(0,(side/2)*(side+1),50,spots,readyOnly:true);
                    probeHideTrack=spots.First(h=>HideTracks(h.Kind)&&map.Cells[h.Cell]==(byte)Ground.Grass&&
                        Mix(h.Cell,map.Seed)%5!=0&&Enumerable.Range(0,8).All(d=>map.Adjacent(h.Cell,d) is >=0 and var tile&&
                            map.Cells[tile]==(byte)Ground.Grass));
                    EnterWorld();Speed(0);showResources=false;toastLife=0;
                    camera=MapPoint(map,probeHideTrack.Cell);zoom=3;pointer=new(1150,235);break;
                }
                case 2:
                    Snapshot("01-泥地爪印");
                    pointer=CellScreen(map,probeHideTrack.Cell)-Vector2.Down*6;break;
                case 3:
                    Expect(!showResources&&overPin&&hintTitle==probeHideTrack.Habitat&&hintText.Contains("兽皮"),"近景直接悬停爪印，显示产量和采法");
                    break;
                case 4:
                    if(!hintLayer.Visible){probeStep--;break;}
                    Snapshot("02-悬停详情");DoubleClick(pointer.X,pointer.Y);break;
                case 5:
                    Expect(view==Page.Produce&&produceRows[0].Cell==probeHideTrack.Cell,"双击爪印进入对应兽皮产地");
                    Back();camera=Vector2.Zero;zoom=.32f;showResources=true;pointer=new(1150,235);break;
                case 6:{
                    var pin=resourcePins.Take(pinCount).First(p=>p.Bounds.HasArea()&&p.Sign==MapSign.Produce&&HideTracks(p.Supply.Kind));
                    probeHideTrack=pin.Supply;pointer=pin.Bounds.GetCenter();break;
                }
                case 7:
                    Expect(overPin&&hintTitle==probeHideTrack.Habitat&&hintText.Contains("双击近看产地"),"远景资源图案保留悬停详情");
                    break;
                case 8:
                    if(!hintLayer.Visible){probeStep--;break;}
                    Snapshot("03-远景资源");DoubleClick(pointer.X,pointer.Y);break;
                case 9:
                    Expect(view==Page.Game&&produceMark==probeHideTrack.Cell&&zoom>1,"远景双击定位到原产地");
                    GD.Print("PRODUCE TRACKS PASS");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception ex){GD.PrintErr("PRODUCE TRACKS FAILED ",ex);running=false;GetTree().Quit(1);}
    }
    World ProduceSample(bool automatic,out Actor hero,out ProduceSpot reed){
        const int side=128;
        var cells=Enumerable.Repeat((byte)1,side*side).ToArray();
        for(int y=0;y<side;y++)for(int x=0;x<side;x++)
            cells[x+y*side]=(byte)(x is >=56 and <62?0:x<25||x is >75 and <97?2:x>104?3:1);
        var m=Region.Generate(418,0,side,side,pixels:cells);
        var settings=new Dictionary<string,double>(rules.Default){["visitors"]=0,["risk"]=0};
        if(!automatic)settings["produceEffort"]=0;
        var sample=new World(418,0,rules,settings,[m]);
        sample.SetTreasuryClosed(true);
        var spots=new List<ProduceSpot>();
        sample.NearbyProduce(0,64*side+63,55,spots,readyOnly:true);
        reed=spots.First(h=>h.Kind==ProduceKind.Reed&&h.Cell%side==62);
        hero=sample.SpawnAt(0,reed.Cell+2,new BirthPlan{Name="温照月",Roots=1});
        hero.Bag.Brushes=hero.Bag.Sheets=0;
        Expect(sample.SetVocation(hero,Vocation.Scribe),"安排制符");
        return sample;
    }
    void ProduceRestockProbe(){
        var sample=ProduceSample(true,out var hero,out var reed);
        Expect(sample.GatherProduce(hero,0,reed.Cell)=="","保留自主采制，指派抄纸");
        for(int t=0;t<600&&(hero.ProduceTrip!=null||hero.ProduceWork?.Kind==reed.Kind);t++)sample.Advance(1);
        Expect(hero.Bag.Sheets==reed.Yield,$"正常意愿下抄纸完工，得纸 {hero.Bag.Sheets} 张。后续行止为{hero.Why}");
        if(hero.ProduceWork?.Kind==ProduceKind.Brush){
            sample.Advance(sample.ProduceTime(ProduceKind.Brush));
            Expect(hero.Bag.Brushes==1,"自主续做符笔");
        }
    }
    void ProduceProbe(){
        if(++captureFrame%6!=0)return;
        try{
            if(++probeStep==1){
                // Disable automatic restocking so the next manual action can
                // test the missing-brush path immediately after the paper job.
                world=ProduceSample(false,out var hero,out probeReed);
                EnterWorld();Speed(0);Select(hero.Id,true);toastLife=0;
                OpenField();savedState=Storage.Hash(world);return;
            }
            var p=world.Get(1)!;
            switch(probeStep){
                case 2:{
                    var tab=FieldTabBounds(7).GetCenter();Click(tab.X,tab.Y);break;
                }
                case 3:
                    Expect(view==Page.Produce&&produceOwner==p.Id&&produceRows.Count!=0,"修士从山野见闻进入采制");
                    Snapshot("01-山野物产");Click(854,192);break;
                case 4:Expect(sub==1,"物产志可查");Snapshot("02-物产志");Click(1206,493);break;
                case 5:{
                    Expect(sub==0&&produceChoice==2&&produceRows.All(h=>h.Supply==2),"查纸料产地");
                    int n=produceRows.FindIndex(h=>h.Cell==probeReed.Cell);
                    Expect(n is >=0 and <6,"发现成熟苇荡");
                    Snapshot("03-纸料");Click(1101,320+78*n);break;
                }
                case 6:{
                    Expect(view==Page.Game&&produceMark==probeReed.Cell&&showResources,"地图定位真实产地");
                    Snapshot("04-青苇荡");
                    var box=hits.Take(terrainHitCount).First(h=>h.r.Size==new Vector2(124,24)).r;
                    var point=box.GetCenter();DoubleClick(point.X,point.Y);break;
                }
                case 7:
                    Expect(view==Page.Produce&&produceRows[0].Cell==probeReed.Cell,"双击地图标签定位物产");
                    Expect(Storage.Hash(world)==savedState,"打开列表、翻页与地图定位不影响模拟");
                    Click(1211,319);break;
                case 8:
                    Expect(view==Page.Game&&p.ProduceTrip!=null,"未附身，可安排实际前往苇荡 "+toast);
                    for(int t=0;t<600&&p.ProduceTrip!=null;t++)world.Advance(1);
                    Expect(p.ProduceWork?.Kind==ProduceKind.Reed,"抵达后才开始抄纸 "+p.Why);
                    toastLife=0;OpenProduce(p);break;
                case 9:
                    Snapshot("05-抄纸中");Press(Key.Escape);world.Advance(world.ProduceTime(probeReed.Kind));
                    Expect(p.Bag.Sheets==probeReed.Yield&&p.ProduceWork==null,$"抄纸足时入袋 · {world.Tick} 刻，纸 {p.Bag.Sheets}，{p.Why} {p.ProduceWork} "+string.Join(" · ",p.Shop.Journal.Select(e=>e.Text)));
                    Expect(world.Possess(p),"可附身修士");Press(Key.U);break;
                case 10:
                    Expect(view==Page.Medicine,"附身打开药庐");Click(944,88);break;
                case 11:
                    Expect(view==Page.Produce&&produceOwner==p.Id&&produceRows.Any(h=>h.Cell==probeReed.Cell&&!h.Ready(world.Tick)),"苇荡进入休养");
                    Snapshot("06-附身取材");Click(257,739);break;
                case 12:
                    Expect(p.ProduceWork?.Kind==ProduceKind.Brush,"缺笔，可手动制笔 "+toast);
                    long ore=p.Bag.Ore,hide=p.Bag.Hide;
                    world.Advance(world.ProduceTime(ProduceKind.Brush));
                    Expect(p.Bag.Brushes==1&&p.Bag.Ore==ore-1&&p.Bag.Hide==hide-1,"耗材制笔各扣一次");
                    toastLife=0;OpenProduce(p);break;
                case 13:
                    Snapshot("07-已制笔");Click(228,784);break;
                case 14:Expect(view==Page.Exchange,"打开交易行");Press(Key.Escape);break;
                case 15:
                    Expect(view==Page.Produce&&world.TreasuryClosed,"回到物产页，宝阁仍关闭");Press(Key.Escape);
                    world.ReleasePossession();selected=following=0;camera=Vector2.Zero;zoom=Fit(world.Maps[0]);toastLife=0;break;
                case 16:
                    Expect(resourcePins.Take(pinCount).Any(r=>r.Bounds.HasArea()&&r.Sign==MapSign.Produce&&r.Supply.Ready(world.Tick)),"全图只标真实成熟产地");
                    Snapshot("08-产地远景");OpenProduce();break;
                case 17:
                    Expect(produceOwner==0&&produceRows.Count>0,"未选人，查看视野中心附近");
                    Snapshot("09-旁观");Press(Key.Escape);world.Advance(5*World.Year);OpenField(6);break;
                case 18:{
                    var beasts=world.BeastsOn(0).Where(b=>b.Dead<0).OrderByDescending(b=>b.Mountain&&b.Boss)
                        .ThenByDescending(b=>b.Boss).ThenBy(b=>b.Id).ToArray();
                    Expect(beasts.Length!=0,"山野妖兽可查看");
                    savedState=Storage.Hash(world);
                    probeTrack=-1;
                    for(int n=0;n<beasts.Length;n++){
                        world.BeastClue(beasts[n],out var spot,out _);
                        if(spot is not {} h)continue;
                        probeTrack=h.Cell;probeTrackRow=n%6;index=n/6;break;
                    }
                    Expect(probeTrack>=0,"妖兽附近存在真实产地");break;
                }
                case 19:
                    Snapshot("10-妖兽");Click(1113,294+probeTrackRow*80);break;
                case 20:
                    Expect(view==Page.Game&&produceMark==probeTrack&&showResources,"循迹定位到对应物产");
                    Expect(savedState==Storage.Hash(world),"查妖兽踪迹不改变模拟");
                    Snapshot("11-循迹");ProduceRestockProbe();
                    GD.Print("PRODUCE UI PASS");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception ex){GD.PrintErr("PRODUCE UI FAILED ",ex);running=false;GetTree().Quit(1);}
    }
}
