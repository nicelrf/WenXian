using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // Exercise the same draw path in editor and PCK. Only the isolated
    // capture world is advanced. No replacement sprites or preview overlays.
    void PavingTest(){
        if(++captureFrame%5!=0)return;
        try{
            if(OS.GetCmdlineUserArgs().Contains("--court-terrain")){CourtTerrain();return;}
            if(OS.GetCmdlineUserArgs().Contains("--court-detail")){CourtDetail();return;}
            int i=probeStep++;
            if(i>0){
                int family=(i-1)/17,step=(i-1)%17;
                var s=world.Sects.Values.Single();
                string tag=$"{(char)('A'+family)}-{step:00}";
                int count=step==0?3:step<=14?step+1:15;
                string key=$"{new[]{4,3,1}[family]}{count:x}";
                Expect(s.Buildings.Count==count&&courtStages.GetValueOrDefault(s.Site)==key&&courtSheets[key].Visible,"paving "+tag+" "+key);
                if(step==0)Expect(landings.Count==1&&pathMesh?.Visible==true,"pier connection "+tag);
                if(step is 0 or 1 or 3 or 5 or 7 or 11 or 14 or 15 or 16)Snapshot(tag);
                if(i==51){GD.Print("PAVING COMPLETE");running=false;GetTree().Quit();return;}
            }
            int look=i/17*10+1;
            switch(i%17){
                case 0:{
                    var coast=Enumerable.Range(0,96*96).Select(k=>(byte)(k%96>=56?0:1)).ToArray();
                    var shore=Region.Generate(115,0,96,96,pixels:coast);
                    int seed=Enumerable.Range(1,10000).First(n=>World.FoundingLook(n,1,0)==look);
                    world=new World(seed,0,rules,maps:[shore]);EnterWorld();Speed(0);
                    var leader=Artisan(Crop,36);world.Promote(leader,true);
                    Expect(world.FoundSect(leader),"coastal school");
                    zoom=1.72f;camera=new V(94,33);break;
                }
                case 1:CourtWorld(look);break;
                case 15:case 16:{
                    var t=world.Sites[0];zoom=i%17==15?1f:2.68f;
                    camera=new V(t.X,t.Y+(i%17==15?37:70));break;
                }
                default:{
                    world.Advance(World.Month);
                    var t=world.Sites[0];zoom=1.63f;camera=new V(t.X,t.Y+35);break;
                }
            }
            labels=false;toastLife=0;pointer=new V(1403,26);QueueRedraw();
        }catch(Exception e){GD.PrintErr("PAVING FAILED ",e);running=false;GetTree().Quit(2);}
    }

    // Recreate the three-house court and a four-house yard on a rocky slope.
    // Generate the real survey trail so stairs cannot regress into the forecourt.
    void CourtDetail(){
        int i=probeStep++;
        if(i>0){
            string tag=new[]{"crimson","academy","jade","slope","bridge","shifted","grown","access","shore","seated","channel","bypass"}[i-1];
            var s=world.Sects.Values.Single();
            var m=world.Maps[0];
            var court=art.Courts[s.Appearance];
            var t=world.Sites[s.Site];var pin=Screen(t.X,t.Y);
            V Local(V pos)=>(pos-pin)/zoom;
            var lamps=scenery.Where(p=>p.Sprite==court.Garden[3]).Select(p=>Local(p.Foot)).ToList();
            var front=new V(0,-27);
            float yaw=Mathf.DegToRad(new[]{11,15,12}[court.Style]);
            if(i<=8)Expect(courtStages.ContainsKey(s.Site)&&new[]{-48,48}.All(side=>
                lamps.Any(p=>p.DistanceTo(front+Iso(new V(side,115).Rotated(yaw)))<.8f)),tag+" aligned lamps");
            var leaves=scenery.Where(p=>p.Sprite==court.Garden[5]).ToArray();
            Expect(leaves.All(p=>!OnPaving(new V(t.X,t.Y)+Local(p.Foot),0,0)),tag+" roots clear of stones");
            if(i==4)Expect(m.Steps.Count>0&&passages.Count==0,"no duplicate internal stairs");
            if(i is 5 or 11)Expect(m.Bridges.Count==1&&bridgeDecks.Count==1&&bridgeDecks[0].Rails==0&&
                passages.All(p=>p.sprite.Region!=art.Rail.Region),"open single crossing without fence on stairs or bank");
            if(i==6)Expect(courtFloors.Count==2&&courtSteps.Count>0&&courtFloors[1].Angle>0,"relocated hall and lane");
            if(i==7)Expect(courtSheets.TryGetValue("Tree",out var bed)&&bed.Visible,"soil around existing trunks");
            if(i==8)Expect(passages.Any(p=>p.sprite.Region==art.Stair.Region)&&passages.All(p=>p.sprite.Region!=art.Rail.Region),
                "external stairs remain open");
            if(i==9){
                var room=scenery.Single(p=>p.House?.Kind==Hall.Dorm);
                Expect(courtSheets.TryGetValue("Quay18",out var quay)&&quay.Visible&&
                    Math.Abs(room.Scale-zoom*HallScale(Hall.Dorm))<.001f&&m.Cells[Crop-7-96]==0&&!m.Land(Crop-7-96),
                    "full-size dorm supported above water, shoreline stays impassable");
            }
            Snapshot(tag);
            if(i==10){
                var hall=solidRoofs.Single(r=>r.Item.House?.Kind==Hall.Main);
                foreach(var (foot,a,_,_) in agents.Where(v=>v.a.Id is 2 or 3)){
                    V body=foot-V.Down*(13*PersonSize);
                    Expect(world.IndoorAt(a)==null&&Activity(a)==FieldCycle.Breathe&&
                        hall.Front(foot,zoom)<=foot.Y&&ActorAt(body)==a.Id,"seated visitor visible and selectable "+a.Id);
                }
                var rear=agents.Single(v=>v.a.Id==4).Item1;
                Expect(rendered.Any(v=>v.id==2)&&rendered.Any(v=>v.id==3)&&BehindWall(rear,rear-V.Down*13*PersonSize)&&
                    ActorAt(rear-V.Down*13*PersonSize)!=4,"rear wall still occludes");
            }
            if(i==12){
                Expect(!s.Broken&&m.Bridges.Count==0,"dry bypass for a new road past the same pond");
                GD.Print("COURT DETAIL COMPLETE");running=false;GetTree().Quit();return;
            }
        }
        int look=i switch{0 or 5=>21,2=>11,8=>18,_=>3};
        int seed=Enumerable.Range(1,10000).First(n=>World.FoundingLook(n,1,0)==look);
        if(i==8){
            var land=Enumerable.Range(0,96*96).Select(k=>(byte)(k%96<=44&&k/96<48?0:1)).ToArray();
            world=new World(seed,0,rules,maps:[Region.Generate(seed,0,96,96,pixels:land)]);
            EnterWorld();Speed(0);
        }else FieldStage(seed);
        var leader=Artisan(Crop,36);world.Promote(leader,true);
        Expect(world.FoundSect(leader),"founding "+look);
        var sect=world.Sects[leader.Site];var map=world.Maps[0];
        var site=world.Sites[leader.Site];
        leader.X=site.X+46;leader.Y=site.Y+48;
        if(i is >=3 and <=5 or 10 or 11){
            var (x,y)=Sect.Plot(Hall.Alchemy,1);
            var house=new Building(Hall.Alchemy,1,i==5?x+1:x,y);
            sect.Buildings.Add(house);
            map.OccupiedPlots.Add(house.Cell(map,sect.Site));
            if(i!=5){
                if(i==10){
                    for(int col=-10;col<=10;col++)map.Cells[Crop+5*96+col]=0;
                    map.ResetLand();
                }else{
                    for(int row=1;row<=5;row++)map.Cells[Crop+3+row*96]=3;
                    map.Cells[Crop+2]=3;
                    if(i is 4 or 11){
                        // Original inspection frame. Keep a pre-existing
                        // crossing as well as testing the new dry route.
                        int pond=Crop+3+3*96;
                        map.Cells[pond]=0;
                        map.ResetLand();
                    }
                }
            }
            world.ConstructionRevision++;
            world.RebuildPaths(0,i!=4,sect);
            if(i==4){
                // The original route is a regression fixture even if a fresh
                // survey now finds dry land and retires this entire bridge.
                for(int j=1;j<=5;j++){
                    int k=Crop+3+j*96;sect.Trail.Add(k);map.Steps.Add(k);
                    if(j==3)map.Bridges.Add(k);
                }
                map.ResetLand();
            }
        }else if(i==6){
            foreach(var (kind,n) in plotOrder.Skip(3)){
                var xy=Sect.Plot(kind,n);
                var b=new Building(kind,n,xy.x,xy.y);
                sect.Buildings.Add(b);map.OccupiedPlots.Add(b.Cell(map,sect.Site));
            }
            world.ConstructionRevision++;world.RebuildPaths(0,true,sect);
        }else if(i==7){
            for(int j=1;j<=6;j++){
                int cell=Crop-j;sect.Trail.Add(cell);
                if(j is 4 or 5){map.Cells[cell]=3;map.Steps.Add(cell);}
            }
            world.ConstructionRevision++;
        }else if(i==8){
            // Keep the sightline clear in the isolated inspection scene.
            for(int dx=-3;dx<=4;dx++)for(int dy=-3;dy<=4;dy++)
                map.SuppressedTrees.Add(Crop-7+dx+dy*96);
            var room=sect.Buildings.Single(b=>b.Kind==Hall.Dorm);
            map.OccupiedPlots.Remove(room.Cell(map,sect.Site));
            sect.Buildings[sect.Buildings.IndexOf(room)]=room with{X=-7,Y=0};
            sect.Land.Add(Crop-7);map.OccupiedPlots.Add(Crop-7);
            world.ConstructionRevision++;world.RebuildPaths(0);
        }else if(i==9){
            foreach(var (dx,dy) in new[]{(84,-20),(-84,-33),(0,-64)}){
                var visitor=Artisan(map.CellAt(site.X+dx,site.Y+dy),35);
                visitor.X=site.X+dx;visitor.Y=site.Y+dy;
                visitor.Act=Work.Meditate;visitor.Until=World.Month;
            }
        }
        if(i==6)ShowCompound(sect);
        else if(i==7){zoom=3.12f;camera=MapPoint(map,Crop-4)+new V(0,-15);}
        else if(i==10){zoom=3.12f;camera=MapPoint(map,map.Bridges.Min())+new V(0,-23);}
        else if(i==8){zoom=4;camera=MapPoint(map,Crop-7)+new V(0,-20);}
        else if(i==9){zoom=3.65f;camera=new V(site.X,site.Y-35);}
        else{zoom=3.12f;camera=new V(site.X+24,site.Y+25);}
        labels=false;toastLife=0;pointer=new V(1403,26);QueueRedraw();
    }
}
