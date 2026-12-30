using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    const int Crop=48*96+48;
    void FieldStage(int seed,bool pond=false,bool foothill=false){
        byte[] land=Enumerable.Repeat((byte)1,96*96).ToArray();
        for(int y=0;y<96;y++)for(int x=0;x<96;x++){
            int c=y*96+x;
            if(pond&&x+y>=99&&x+y<106)land[c]=0;
            else if(Math.Abs(x-y)>14||Math.Abs(x+y-96)>12||c%37==0)land[c]=2;
        }
        if(foothill)for(int x=-4;x<=4;x++)land[Crop+x-6*96]=land[Crop+x+6*96]=(byte)Ground.Peak;
        var m=Region.Generate(seed,0,96,96,pixels:land);
        world=new World(seed,0,rules,maps:[m]);EnterWorld();Speed(0);
        zoom=3;labels=false;toastLife=0;pointer=new(1399,51);
        var (u,v)=m.Point(Crop);camera=new(u,v-29);
    }
    Mine SetVein(int peak,int side,int grade){
        var m=world.Maps[0];m.Cells[peak]=3;
        return world.AddOre(0,new(peak,m.Adjacent(peak,side),grade,2));
    }
    Actor Artisan(int cell,int age,int robe=0){
        var a=world.SpawnAt(0,cell);a.Stones=3000;
        a.Born=-age*World.Year;a.End=a.Born+100*World.Year;
        if(age<16)a.MatureAt=a.Born+16*World.Year;
        if(robe>0)world.BuyRobe(a,robe,a.Id%5);
        return a;
    }
    Actor FairSeller(int cell,int age,int robe){
        var vendor=Artisan(cell,age,robe);world.Promote(vendor,true);vendor.Goal=1;vendor.Bag.Pills=30;
        world.RefreshOffers(vendor);
        if(!world.HasFairGoods(vendor))throw new Exception("fixture seller has no goods");
        return vendor;
    }
    void ArtisanStage(){
        FieldStage(23,true);
        var m=world.Maps[0];zoom=3.14f;
        var (x,y)=m.Point(Crop);camera=new(x+27,y+21);
        var first=Artisan(Crop-2+2*96,29,80);world.Promote(first,true);
        Expect(world.BuildCave(first),"building order");
        var carrier=Artisan(Crop-1+96,76,52);
        carrier.Cargo.Add(new(0,0,35,15,0,0));
        var sage=Artisan(Crop,64,39);sage.Act=Work.Meditate;
        var watch=Artisan(Crop+1-96,42,12);
        var mine=SetVein(Crop+7-96*6,0,1);
        mine.Guards.Add(watch.Id);
        if(World.FairsEnabled){
            var fair=new Fair{Site=world.Locate(0,Crop+3-3*96),Open=true};
            world.AddFair(fair);
            foreach(var n in new[]{72,28,39})fair.Stalls.Add(FairSeller(Crop+3-3*96,n,n).Id);
        }
        var afloat=Artisan(Crop+2*96,25,82);afloat.Site=world.Locate(0,Crop+3*96+1);
        (afloat.X,afloat.Y)=m.Point(world.Cell(afloat.Site));
        afloat.Water=new(){Stamina=75,Shore=Crop+96+1};
        var victim=Artisan(Crop+1+96,11,32);victim.Site=world.Locate(0,Crop+3*96+3);
        (victim.X,victim.Y)=m.Point(world.Cell(victim.Site));
        victim.Water=new(){Stamina=0,Shore=Crop+1+96};
        var saver=Artisan(Crop+3-96,24,46);world.GiveSword(saver);
        saver.Rescuing=victim.Id;
        victim.Rescue=new(saver.Id,victim.Id,saver.Site,Way.Sword,100,4,-8,7);
    }
    void FieldArtTest(){
        try{
            int f=captureFrame++;
            if(f==0){
                FieldStage(23);
                var mine=SetVein(Crop,1,3);
                var miner=Artisan(world.Cell(mine.Mouth),26,66);
                var elder=Artisan(world.Cell(mine.Mouth),78,90);
                Expect(world.QueueShift(miner,mine,true)&&world.QueueShift(elder,mine,true),"admit two miners");
                world.Advance(1);zoom=4;Select(miner.Id,true);toastLife=0;
            }else if(f<=64){
                int id=f<=32?1:2;
                if(rendered.Count!=1||rendered[0].id!=id||!Swings(world.Get(id)!))throw new Exception("wrong miner "+f);
                Snapshot($"mine{f-1:00}");
                if(f==32)Select(2,true);
            }
            if(f<64){
                var actor=world.Get(f<32?1:2)!;
                double t=actor.Since+(f%32+.15)*World.TickRate/(f<32?24d:20d);
                world.Tick=(long)t;carry=t-world.Tick;
            }else if(f==64){
                FieldStage(111);zoom=1.69f;
                for(int i=0;i<4;i++){
                    int p=Crop+(i*3-5)*(1-96);
                    var mine=SetVein(p,new[]{1,3,7,4}[i],i);
                    if(i==1){
                        var s=Artisan(Crop+13,36);world.Promote(s,true);Expect(world.FoundSect(s),"flag palette");mine.Flags.Add(s.Site);toastLife=0;
                    }
                }
            }else if(f==65){
                Snapshot("ridges");
                var v=world.Mines.Values.Last();
                var p=scenery.Single(p=>p.Ore==v&&!p.Entrance);
                Expect(scenery.Single(p=>p.Ore==v&&p.Entrance).Foot.Y<p.Foot.Y,"rear entrance is behind the peak");
                var pt=p.Foot-new V(0,15)*p.Scale;
                DoubleClick(pt.X,pt.Y);
                Expect(view==Page.Field&&fieldSite==v.Site,"pick the ridge over a hidden entrance");
                Back();Select(0);zoom=3.3f;
                var a=Artisan(world.Cell(v.Mouth),32,43);
                Expect(world.QueueShift(a,v,true),"start rear shift");
                world.Advance(1);Select(a.Id,true);world.Tick+=9;toastLife=0;
            }else if(f==66){
                Expect(Swings(world.Get(selected)!),"follow through occlusion");
                Snapshot("rear");FieldStage(146);zoom=1.73f;
                for(int i=1;i<=4;i++){
                    int cell=Crop+(i*3-8)*(1-96);
                    int site=world.Locate(0,cell);
                    world.Caves[site]=new(){Site=site,Owner=i,Level=i};
                }
            }else if(f==67){
                Snapshot("retreats");ArtisanStage();
            }else if(f<=115){
                if(f==68){
                    var poses=agents.Select(p=>Activity(p.a)).ToHashSet();
                    foreach(var c in Enum.GetValues<FieldCycle>().Where(k=>k<FieldCycle.Wait))Expect(poses.Contains(c),"active "+c);
                }
                Snapshot($"field{f-68:00}");
                if(f==115){
                    world.Fairs.Clear();world.Mines.Clear();
                    foreach(var a in world.People){a.BuildingUntil=0;a.Cargo.Clear();a.Water=null;a.Rescue=null;a.Rescuing=0;}
                }
            }else if(f==116){
                Expect(sellers.Count==0&&sentries.Count==0&&rescueFlights.Count==0,"closing stalls and ending shifts clears props");
                FieldStage(91);zoom=3.7f;world.Tick=World.Month;
                var v=SetVein(Crop-4+96*3,1,1);
                var waiter=Artisan(world.Cell(v.Mouth),27,43);
                Expect(world.QueueShift(waiter,v,true),"wait outside before admission");
                var student=Artisan(Crop-96+1,28,55);student.Act=Work.Learn;
                var friend=Artisan(Crop+96-1,39,52);friend.Act=Work.Talk;friend.Since=world.Tick;
                var painter=Artisan(Crop,41,66);painter.Shop.Job=Vocation.Scribe;painter.Shop.LastWork=world.Tick;
                var maker=Artisan(Crop+2-2*96,68,6);maker.Shop.Job=Vocation.Forge;maker.Shop.LastWork=world.Tick;
                var m=world.Maps[0];
                (student.X,student.Y)=m.Point(Crop+1-96);
                (waiter.X,waiter.Y)=m.Point(Crop-2+2*96);
                toastLife=0;
            }else if(f<=140){
                if(f==117)foreach(var c in new[]{FieldCycle.Wait,FieldCycle.Study,FieldCycle.Salute,FieldCycle.Write,FieldCycle.Build})
                    Expect(agents.Any(p=>Activity(p.a)==c),"active "+c);
                Snapshot($"craft{f-117:00}");
                double at=World.Month+(f-116)*World.TickRate/24d;world.Tick=(long)at;carry=at-world.Tick;
            }else if(f==141){
                FieldStage(341,true);
                var s=Artisan(Crop-11,41);world.Promote(s,true);
                Expect(world.FoundSect(s),"sect for bridge test");
                var trail=world.Sects[s.Site].Trail;trail.Clear();
                var m=world.Maps[0];
                for(int i=0;i<=11;i++){
                    int c=Crop+i;trail.Add(c);
                    if(i==1||i==10)m.Cells[c]=3;
                    if(m.Cells[c]==0)m.Bridges.Add(c);
                    if(m.Cells[c] is 0 or 3)m.Steps.Add(c);
                }
                var (x,y)=m.Point(Crop);camera=new(x+172,y+81);zoom=2.47f;toastLife=0;
            }else if(f==142){
                Expect(bridgeDecks.Count==7&&bridgeDecks.Count(b=>b.Rails!=0)==5&&
                    passages.Any(b=>b.sprite.Region==art.Stair.Region)&&passages.All(b=>b.sprite.Region!=art.Rail.Region),
                    "guard only the five interior bays of a seven-cell span, open stairs");
                Snapshot("access");
                FieldStage(38);zoom=3.64f;
                var sage=Artisan(Crop-1+96,34,43);sage.Act=Work.Meditate;sage.Wolves=[new()];
                var keeper=Artisan(Crop+1-96,28,42);keeper.Wolves=[new()];
            }else{
                Expect(agents.Any(p=>p.a.Wolves!=null&&Activity(p.a)==FieldCycle.Breathe),"keeper meditating outdoors");
                Expect(batch.PeopleSubmitted==2&&visibleGoods.Count==0,"only the keepers, no wolves or counters");
                Snapshot("companions");
                GD.Print("FIELD ART COMPLETE");running=false;GetTree().Quit();return;
            }
            if(f is >=67 and <=115){
                double time=(f-67)*World.TickRate/24d;
                world.Tick=(long)time;carry=time-world.Tick;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("FIELD ART FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
