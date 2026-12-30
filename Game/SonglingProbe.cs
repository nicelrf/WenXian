using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    byte[]? spraySample;
    byte[] SprayPixels(){
        var p=scenery.Single(t=>t.Sprite==art.Cascade);
        var at=p.Foot+new V(6,-27)*p.Scale;
        using var frame=GetViewport().GetTexture().GetImage();
        using var sample=frame.GetRegion(new((int)at.X-16,(int)at.Y-36,32,72));
        return sample.GetData();
    }
    void HarbourScene(int width=64){
        var m=new Region{Name="中州",Width=width,Height=width,Seed=418,Wild=true,Cells=new byte[width*width]};
        for(int y=0;y<width;y++)for(int x=0;x<width;x++){
            int c=x+y*width;
            if(x<25||x+y>66)continue;
            m.Cells[c]=(byte)(x-y>=6&&x+y>=60?Ground.Peak:
                x+y<54||y-x>6?Ground.Wood:Ground.Grass);
        }
        world=new World(418,0,rules,maps:[m]);
        EnterWorld();Speed(0);labels=false;toastLife=0;zoom=1.83f;camera=new V(-5,-55);
    }
    void SonglingTest(){
        if(++captureFrame%8!=0)return;
        try{
            const int width=64;
            switch(++probeStep){
                case 1:{
                    HarbourScene(width);
                    savedState=Storage.Hash(world);break;
                }
                case 2:{
                    Expect(landings.Count==1&&scenery.Any(p=>(p.Sprite.Region==art.Jetty.Region||p.Sprite.Region==art.JettyDown.Region))&&
                        scenery.Any(p=>(p.Sprite.Region==art.CanopyBoat.Region||p.Sprite.Region==art.CanopyDown.Region)),"one shore, wharf and moored boat");
                    Expect(scenery.Count(t=>t.Sprite==art.Cascade)==1,"one stream, on seaward cliff");
                    Snapshot("harbour");var q=scenery.Single(t=>t.Sprite==art.Cascade).Foot;
                    camera+=(q-new V(720,450))/zoom-new V(0,30);zoom=3.25f;break;
                }
                case 3:spraySample=SprayPixels();Snapshot("spring");break;
                case 4:{
                    var b=SprayPixels();
                    Expect(b.Zip(spraySample!).Count(pair=>pair.First!=pair.Second)>100,"moving water within a stationary cliff");
                    Expect(savedState==Storage.Hash(world),"mooring, foam and camera leave the world untouched");
                    Snapshot("spring-next");
                    world.Reshape(0,Enumerable.Repeat((byte)Ground.Grass,width*width).ToArray());
                    zoom=1.83f;camera=new V(-5,-55);break;
                }
                case 5:{
                    Expect(landings.Count==0&&visibleSprings==0&&!scenery.Any(p=>
                        (p.Sprite.Region==art.Jetty.Region||p.Sprite.Region==art.JettyDown.Region)||(p.Sprite.Region==art.CanopyBoat.Region||p.Sprite.Region==art.CanopyDown.Region)||p.Sprite==art.Cascade),
                        "edited land drops waterfront art immediately");
                    Snapshot("inland");
                    var bank=world.Maps[0];int k=32*width+32;
                    bank.Cells[k]=3;bank.Cells[k+width]=bank.Cells[k+width+1]=0;
                    Expect(!SpringAt(bank,k),"no cascade running into a dry impact cell");
                    bank.Cells[k]=bank.Cells[k+width]=bank.Cells[k+width+1]=1;
                    var p=world.SpawnOnLand(0,new BirthPlan{Name="沈闻雪",Woman=true,Roots=1});
                    world.PlanPath(p,Discipline.Spirit);world.Promote(p,true);
                    p.X=world.Sites[0].X;p.Y=world.Sites[0].Y+67;p.Facing=Facing.South;
                    Select(p.Id);zoom=3.25f;Track(p);toastLife=0;break;
                }
                case 6:{
                    var actor=world.Get(selected)!;
                    Expect(actor.Wolves is {Count:>0}&&batch.PeopleSubmitted==1&&Sky.PackDraws==0,"only the followed keeper is visible outside combat");
                    Snapshot("keeper");
                    world=Storage.Decode(Storage.Encode(world),rules);
                    world.Advance(100);Expect(world.Tick==100,"continue after saving new shoreline");
                    // Locate a real outlet without adding, moving or painting a cell.
                    for(int seed=418;seed<448;seed++){
                        var m=Region.Generate(seed,0,128,128);
                        world=new World(seed,0,rules,maps:[m]);EnterWorld();Speed(0);labels=false;toastLife=0;
                        zoom=1.7f;camera=V.Zero;
                        m=world.Maps[0];Terrain(m);
                        int pick=Enumerable.Range(0,m.Cells.Length).FirstOrDefault(k=>{
                            if(!SpringAt(m,k))return false;
                            var (x,y)=m.Point(k);
                            return !world.Sites.Any(site=>Math.Abs(site.X-x)<168&&Math.Abs(site.Y-y)<195);
                        },-1);
                        if(pick<0)continue;
                        var point=m.Point(pick);
                        camera=new V(point.X,point.Y-21);
                        GD.Print($"Natural outlet · seed {seed} · cell {pick} · piers {landings.Count}");
                        break;
                    }
                    break;
                }
                case 7:{
                    Expect(visibleSprings>0&&scenery.Any(t=>t.Sprite==art.Cascade),"waterfall on an unedited random map");
                    Expect(landings.Count>0,"moored boats on a generated coast");
                    foreach(var p in landings){
                        Expect(OpenBerth(world.Maps[0],p.End,p.Mirror,p.Down),"water under the full dock and keel, dry stairs");
                        GD.Print("Berth ",p.Bank," path ",string.Join(",",p.Path)," centre ",p.End," boat ",p.Boat);
                    }
                    Snapshot("natural");
                    // This second map uses actual settlement logic with no historical towns.
                    byte[] coast=Enumerable.Range(0,96*96).Select(k=>(byte)(k%96>=56?0:1)).ToArray();
                    var shore=Region.Generate(115,0,96,96,pixels:coast);
                    world=new World(115,0,rules,maps:[shore]);EnterWorld();Speed(0);labels=false;toastLife=0;
                    zoom=1.72f;camera=new V(110,28);break;
                }
                case 8:{
                    Expect(landings.Count==0,"an uninhabited coast has no orphan dock");
                    var leader=Artisan(Crop,36);world.Promote(leader,true);
                    Expect(world.FoundSect(leader),"coastal school founded");break;
                }
                case 9:{
                    var shore=world.Maps[0];var p=landings.Single();
                    Expect(p.Down&&!p.Mirror&&OpenBerth(shore,p.End,p.Mirror,p.Down)&&p.Path[0]==p.Bank&&
                        p.Path.All(k=>shore.Land(k)&&roadCells.Contains(k))&&p.Path[^1]==Crop,"wild shore connected to school by dry approach");
                    Snapshot("wild-pier");
                    var cut=Enumerable.Range(0,96*96).Select(k=>(byte)(k%96==56?0:1)).ToArray();
                    world.Reshape(0,cut);break;
                }
                case 10:{
                    Expect(landings.Count==0,"one cell of water cannot contain a moored boat");
                    GD.Print("SONGLING COMPLETE");running=false;GetTree().Quit();break;
                }
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("SONGLING FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
