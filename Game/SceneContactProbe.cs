using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;
public partial class Main {
    void SceneContactTest(){
        if(++captureFrame%4!=0)return;
        try{
            V SolidPoint(Prop prop){
                for(int dy=-3;dy> -80;dy--)
                for(int dx=0;dx<52;dx++)foreach(int sign in new[]{1,-1}){
                    var pt=prop.Foot+new V(dx*sign,dy)*prop.Scale;
                    if(MapPropAt(pt)==prop&&ActorAt(pt)==0)return pt;
                }
                throw new Exception("no uncovered pixel for "+prop);
            }
            void Touch(Prop prop){V pt=SolidPoint(prop);DoubleClick(pt.X,pt.Y);}
            void CheckSpacing(string label){
                bool separated=true;
                for(int i=0;i<rendered.Count;i++)for(int j=0;j<i;j++){
                    V delta=(rendered[i].v-rendered[j].v)/zoom;
                    if(Math.Abs(delta.X)<21.45f&&Math.Abs(delta.Y)<27.45f)separated=false;
                }
                Expect(separated,label);
            }
            void WalkAcross(Actor p,int from,int to,int y){
                p.Act=Work.Wander;p.Target=world.Locate(0,world.Maps[0].CellAt(to,y));
                p.X=p.FromX=from;p.ToX=to;p.Y=p.FromY=p.ToY=y;p.Since=0;p.Until=100;
            }
            void CaveScene(){
                FieldStage(146);zoom=2.5f;
                int cave=world.Locate(0,Crop);
                world.Caves[cave]=new(){Site=cave,Level=3};
            }
            switch(probeStep++){
                case 0:
                    CourtWorld(0,true);world.Advance(World.Month*13);Locate(1);zoom=.5f;break;
                case 1:
                    Snapshot("adjacent");
                    foreach(var sect in world.Sects.Values)CheckCourt(sect,15);
                    CourtWorld(10);world.Advance(World.Month*13);EnterWorld();Speed(0);ShowCompound(world.Sects[0]);labels=false;toastLife=0;break;
                case 2:
                    var arch=scenery.Single(p=>p.Gate);
                    Expect(MapPropAt(arch.Foot-new V(0,7)*arch.Scale)?.Gate!=true,"open centre of arch passes the click");
                    Touch(arch);Expect(view==Page.Compound&&compoundSite==0&&hallTab==0,"gate opens correct school");break;
                case 3:
                    Snapshot("jade");FieldStage(111);zoom=2.3f;
                    var mine=SetVein(Crop,3,1);
                    var owner=Artisan(Crop+13,36);world.Promote(owner,true);
                    Expect(world.FoundSect(owner),"test flag owner");mine.Flags.Add(owner.Site);toastLife=0;break;
                case 4:
                    var flag=painted.Last(p=>p.Item.Entrance&&p.Item.Ore!=null&&p.Item.Sprite.Size.Y>22).Item;
                    Touch(flag);Expect(view==Page.Field&&sub==2&&fieldSite==flag.Ore!.Site,"click flag above gravel");break;
                case 5:
                    if(!World.FairsEnabled){CaveScene();probeStep=11;break;}
                    FieldStage(23,true);zoom=2.5f;
                    foreach(int dx in new[]{0,8}){
                        int pos=Crop+dx*(1-96);
                        var f=new Fair{Site=world.Locate(0,pos),Open=true};
                        world.AddFair(f);
                        for(int i=0;i<12;i++)f.Stalls.Add(FairSeller(pos,21+i,10+i).Id);
                    }
                    break;
                case 6:
                    Snapshot("quay");
                    var fair=world.Fairs.First();
                    Expect(sellers.Count==24&&fair.Stalls.Count==12,"two shore fairs each have twelve separate tables");
                    var counter=painted.First(p=>p.Item.Market==fair.Site).Item;
                    var person=rendered.First(p=>p.id==fair.Stalls.First());
                    Expect(ActorAt(person.v-new V(0,27)*PersonSize)==person.id,"head selects the seller, not the table");
                    Touch(counter);
                    Expect(view==Page.Field&&sub==3&&fieldSite==fair.Site,"counter opens its own fair");break;
                case 7:
                    Snapshot("roster");Click(807,789);Expect(index==1,"second page of this fair");break;
                case 8:
                    Click(1001,368);
                    Expect(view==Page.Game&&selected==world.Fairs.First().Stalls.ElementAt(5),"find a seller from the list");break;
                case 9:
                    Expect(sellers.ContainsKey(selected)&&rendered.Any(p=>p.id==selected),"tracked seller is represented");
                    selected=following=0;labels=true;
                    var center=world.Sites[world.Fairs.First().Site];
                    camera=new(center.X,center.Y);break;
                case 10:
                    Snapshot("sign");
                    var sign=MarketLabel(world.Fairs.First());
                    DoubleClick(sign.X,sign.Y-4);
                    Expect(view==Page.Field&&fieldSite==world.Fairs.First().Site&&sub==3&&index==0,"market label opens the first page for that site");
                    CaveScene();break;
                case 11:
                    var retreat=scenery.First(p=>p.Retreat>=0);
                    Touch(retreat);Expect(view==Page.Field&&sub==1&&fieldSite==retreat.Retreat,"visible cave opens this retreat");
                    Load("sample");Open(Page.Game);Speed(0);toastLife=0;
                    ShowCompound(world.Sects.Values.MinBy(s=>s.Site)!);break;
                case 12:
                    var m=world.Maps[current];
                    Expect(counterSites.All(at=>m.Land(m.CellAt(at.X,at.Y))),"sample counters on dry ground");
                    Expect(world.Fairs.All(f=>world.FairSite(f.Site)&&f.Stalls.All(id=>world.HasFairGoods(world.Get(id)!))),
                        "loaded sample has no fairs on sect land or sellers without stock");
                    Expect(counterSites.All(at=>world.FairGround(current,m.CellAt(at.X,at.Y))),"sample counter footprints off sect land");
                    Snapshot("busy");
                    GD.Print("MARKET ",sellers.Count," separate stalls");
                    FieldStage(39);var sponsor=Artisan(Crop,37);world.Promote(sponsor,true);
                    Expect(world.FoundSect(sponsor),"landmark for fair boundary");
                    for(int j=0;j<5;j++)FairSeller(Crop+11,35+j,20+j);
                    Artisan(Crop+12,27);
                    world.CheckFairs();zoom=1.4f;labels=true;camera=new V(199,85);toastLife=0;break;
                case 13:{
                    var school=world.Sects.Values.Single();
                    if(!World.FairsEnabled){
                        Expect(world.Fairs.Count==0&&sellers.Count==0&&counterSites.Count==0,"stocked vendors put up no stalls");
                        world.LayClaim(school,13,-1);break;
                    }
                    var trading=world.Fairs.Single();
                    Expect(trading.Open&&trading.Stalls.Count==5&&sellers.Count>0&&counterSites.Count>0,"real market opens just outside a sect");
                    bool cleared=true;
                    foreach(var at in pitches)foreach(int k in school.Land){
                        var (x,y)=world.Maps[0].Point(k);
                        if(Math.Max(0,Math.Abs(x-at.X)-23)+2*Math.Max(0,Math.Abs(y-at.Y+(at.North?6:-6))-10)<32)
                            cleared=false;
                    }
                    Expect(cleared,"every visible counter lies wholly outside the boundary");
                    Snapshot("border-market");world.LayClaim(school,13,-1);
                    Expect(world.Fairs.Count==0,"a land claim closes this fair before the next frame");break;
                }
                case 14:
                    Expect(sellers.Count==0&&counterSites.Count==0&&painted.All(p=>p.Item.Market<0),
                        "claimed land has no leftover seller, counter or click area");
                    Snapshot("border-claimed");
                    var former=world.People.Where(p=>world.Cell(p.Site)==Crop+11).ToList();
                    Expect(former.Count==5&&former.All(a=>{
                        var item=rendered.Single(p=>p.id==a.Id);
                        return ActorAt(item.v-new V(0,27)*PersonSize)==a.Id;
                    }),"each of the five visitors can be picked after the counters vanish");

                    world=new World(418,0,rules,maps:[Region.Generate(418,0,512,512)]);
                    EnterWorld();Speed(0);dropSize=100;
                    Footprint(world.Maps[0],256*512+256);
                    foreach(int cell in landingCells)world.SpawnAt(0,cell);
                    world.Advance(World.Month);zoom=1.28f;Locate(world.People[0].Birthplace);toastLife=0;labels=true;break;
                case 15:{
                    Expect(world.People.Count==100&&world.Fairs.Count==0&&counterSites.Count==0&&
                        world.People.All(p=>!p.Why.Contains("赶集")),"100 brush arrivals, no fair or forced trip at first month");
                    Snapshot("brush-month-1");
                    if(!World.FairsEnabled){
                        FieldStage(23);zoom=1.2f;
                        for(int j=0;j<100;j++)Artisan(Crop,18+j%50);
                        savedState=Storage.Hash(world);probeStep=20;break;
                    }
                    OpenField(3);break;
                }
                case 16:{
                    Snapshot("brush-no-fairs");Back();
                    for(int i=1;i<240&&!world.Fairs.Any(f=>f.Open&&f.Stalls.Count>=2&&f.Counters?.Count>=2);i++)world.Advance(World.Month);
                    var found=world.Fairs.First(f=>f.Open&&f.Stalls.Count>=2&&f.Counters?.Count>=2);
                    GD.Print("NATURAL MARKET month ",world.Tick/World.Month," sellers ",found.Stalls.Count," site ",found.Site);
                    Locate(found.Site);zoom=2.15f;toastLife=0;break;
                }
                case 17:{
                    Expect(sellers.Count>=2&&counterSites.Count>=2,"natural market visible after a normal unassisted simulation");
                    Snapshot("brush-developed");var found=world.Fairs.First(f=>f.Open&&f.Stalls.Count>=2&&f.Counters?.Count>=2);
                    savedState=Storage.Hash(world);OpenField(3,found.Site);break;
                }
                case 18:
                    Snapshot("brush-stock");Expect(savedState==Storage.Hash(world),"viewing actual goods and prices is read-only");
                    Back();FieldStage(23,true);zoom=2.75f;
                    var street=new Fair{Site=world.Locate(0,Crop),Open=true};world.AddFair(street);
                    for(int j=0;j<12;j++)street.Stalls.Add(FairSeller(Crop,21+j,10+j).Id);
                    world.CheckFairs();
                    var pitchesNow=street.Counters!;
                    int axis=pitchesNow.First().Middle;
                    int left=pitchesNow.Min(p=>p.X)-24,right=pitchesNow.Max(p=>p.X)+24;
                    camera=new((left+right)*.5f,axis-12);
                    for(int lane=-1;lane<=1;lane++)WalkAcross(Artisan(Crop,26),left,right,axis+lane*FairCounter.Lane);
                    world.Tick=50;break;
                case 19:{
                    Snapshot("three-lanes");
                    Expect(rendered.Count==15&&sellers.Count==12,"twelve traders and three walking visitors all drawn");
                    CheckSpacing("three visitors abreast between facing rows");
                    var stalls=world.Fairs.Single().Counters!;
                    GD.Print("STALLS ",string.Join(" ",stalls.OrderBy(t=>t.North).ThenBy(t=>t.X).Select(t=>$"{t.X}/{t.Y}/{t.North}")));
                    Expect(stalls.GroupBy(t=>t.North).All(row=>row.Select(t=>t.Y).Distinct().Count()>1&&
                        row.OrderBy(t=>t.X).Zip(row.OrderBy(t=>t.X).Skip(1),(l,r)=>r.X-l.X).Distinct().Count()>1),
                        "both banks have uneven depths and spacing");
                    Expect(stalls.Any(t=>t.Mirrored)&&stalls.Any(t=>!t.Mirrored),"counter aspect varies");
                    Expect(stalls.All(t=>stalls.All(q=>q==t||q.North!=t.North||Math.Abs(q.X-t.X)>=30)),
                        "neighbours have separate space");
                    var reverse=pitches.First(p=>p.North);
                    var facingAway=rendered.Single(p=>p.id==reverse.Seller);
                    Expect(ActorAt(facingAway.v-new V(0,27)*PersonSize)==reverse.Seller,"front row remains individually clickable");
                    bool clear=true;
                    for(int step=0;step<=100;step++){
                        world.Tick=step;GatherPeople();
                        foreach(var actor in agents.Where(item=>item.a.Moving)){
                            var raw=world.MotionAt(actor.a,Math.Min(carry,1));
                            if(Screen(raw.X,raw.Y).DistanceTo(actor.v)>.1f||!world.GroundClear(0,raw.X,raw.Y,raw.X,raw.Y))clear=false;
                        }
                    }
                    Expect(clear,"all three routes stay clear along the whole street at 101 samples");
                    FieldStage(23);zoom=1.2f;
                    for(int j=0;j<100;j++)Artisan(Crop,18+j%50);
                    savedState=Storage.Hash(world);break;
                }
                case 20:
                    Snapshot("same-spot");
                    Expect(rendered.Count==100,"one hundred outdoor visitors at the same address remain visible");
                    CheckSpacing("no double occupancy for a hundred people at one address");
                    zoom=.5f;break;
                case 21:
                    CheckSpacing("outdoor separation survives zooming out");
                    Expect(rendered.Count==100&&Storage.Hash(world)==savedState,"camera never moves a logical route or edits a save");
                    FieldStage(23);zoom=2.4f;
                    for(int j=0;j<24;j++)WalkAcross(Artisan(Crop,18+j),j%2==0?-120:120,j%2==0?120:-120,16);
                    world.Tick=50;break;
                case 22:
                    Expect(rendered.Count==24,"all oncoming walkers rendered");CheckSpacing("opposing walkers at the same midpoint");
                    Snapshot("crossing");
                    if(!World.FairsEnabled){GD.Print("SCENE CONTACT COMPLETE");running=false;GetTree().Quit();return;}
                    FieldStage(23,true);zoom=2.85f;
                    for(int j=0;j<7;j++)FairSeller(Crop,28+j,21+j);
                    for(int j=0;j<5;j++){
                        var shopper=Artisan(Crop,24+j,48+j);
                        shopper.Bag=new();shopper.Goal=2;shopper.Sword=shopper.Boat=0;world.RefreshOffers(shopper);
                    }
                    world.CheckFairs();
                    var real=world.Fairs.Single().Counters!;
                    camera=new((real.Min(t=>t.X)+real.Max(t=>t.X))*.5f,real[0].Middle-15);
                    savedState=Storage.Hash(world);toastLife=0;break;
                case 23:{
                    Expect(sellers.Count==7&&rendered.Count==12,"seven sellers with five local shoppers");
                    CheckSpacing("browsers and sellers have separate footing");
                    var currentFair=world.Fairs.Single();
                    var spine=currentFair.Counters!.First().Middle;
                    Expect(agents.Where(t=>!sellers.ContainsKey(t.a.Id)).All(t=>
                        Math.Abs((t.v.Y-450)/zoom+camera.Y-spine)>=FairCounter.Lane*1.5f),
                        "visitors keep the three through lanes open");
                    Expect(savedState==Storage.Hash(world),"browsing and table variations are read only");
                    Snapshot("shore-shoppers");GD.Print("SCENE CONTACT COMPLETE");running=false;GetTree().Quit();return;
                }
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("SCENE CONTACT FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
