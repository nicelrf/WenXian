using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    void LifeTenTest(){
        if(++captureFrame%4!=0)return;
        try{
            void At(Actor p,int x,int y,Facing face){
                var (cx,cy)=world.Maps[0].Point(Crop);
                p.X=p.FromX=p.ToX=cx+x;p.Y=p.FromY=p.ToY=cy+y;p.Facing=face;
                p.Until=1000;
            }
            int f=probeStep++;
            if(f==0){
                FieldStage(311);pointer=new(1395,375);zoom=4;world.Tick=13;carry=.3;
                for(int i=0;i<5;i++){
                    var heading=(Facing)(2+i);
                    var reader=Artisan(Crop,i==0?79:26+i);
                    At(reader,-120+i*60,-20,heading);reader.Act=Work.Learn;
                    var child=Artisan(Crop,i%2==0?8:13);
                    At(child,-120+i*60,26,heading);child.Pastime=Pastime.Read;
                }
            }else if(f==1){
                Snapshot("books");
                var spot=rendered.First(x=>x.id==5).v-new V(0,17*PersonSize);
                Click(spot.X,spot.Y);Expect(selected==0&&view==Page.Game,"single click on a reader stays on the map");
                var old=camera;
                GetViewport().PushInput(new InputEventMouseButton{Position=spot,ButtonIndex=MouseButton.Left,Pressed=true,DoubleClick=true,ButtonMask=MouseButtonMask.Left},true);
                GetViewport().PushInput(new InputEventMouseMotion{Position=spot+new V(42,0),ButtonMask=MouseButtonMask.Left},true);
                GetViewport().PushInput(new InputEventMouseButton{Position=spot+new V(42,0),ButtonIndex=MouseButton.Left},true);
                Expect(selected==0&&camera!=old,"drag cancels the second click");
                camera=old;DoubleClick(spot.X,spot.Y);
                Expect(selected==5,"double-click selects the reader");
                FieldStage(311);pointer=new(1395,375);zoom=4;world.Tick=12;
                var a=Artisan(Crop,25);var b=Artisan(Crop,35);
                At(a,-38,-14,Facing.East);At(b,38,-14,Facing.West);
                Expect(world.BeginTalk(a,b,150),"paired talk");a.Since=b.Since=0;
                var kid=Artisan(Crop,8);At(kid,-83,27,Facing.SouthEast);kid.Pastime=Pastime.Play;
                var friend=Artisan(Crop,12);At(friend,75,27,Facing.SouthWest);friend.Pastime=Pastime.Play;
            }else if(f<=14){
                Snapshot("talk-play-"+(f-2).ToString("00"));world.Tick++;
            }else if(f<=51){
                if(f>15)Snapshot("landing-"+(f-16).ToString("00"));
                if(f==51){QueueRedraw();return;}
                int frame=f-15;
                if(frame%12==0){
                    FieldStage(311);pointer=new(1395,375);zoom=4;
                    var person=Artisan(Crop-3+3*96,32);
                    var way=frame switch{0=>Way.Sword,12=>Way.Boat,_=>Way.Escape};
                    if(way==Way.Sword)world.GiveSword(person);
                    if(way==Way.Boat)world.GiveBoat(person);
                    if(way==Way.Escape){world.Promote(person,true);world.Promote(person,true);}
                    var m=world.Maps[0];int start=world.Cell(person.Site);
                    int[] cells=[start,Crop];
                    var goal=m.Point(Crop);
                    person.AirStep=0;person.AirRatio=world.WalkingPace(person)/world.AirSpeed(person,way);
                    person.Focus=world.Locate(0,Crop);
                    world.FollowField(person,person.Focus,goal.X,goal.Y,cells,Work.Wander,"落地测试",new Trail(person.Site,person.Focus,way,cells,m.Width,0,person.AirRatio));
                }
                var pilot=world.People[0];
                double time=pilot.Until-Math.Min(10,pilot.Until*.85)*(11-frame%12)/11d;
                world.Advance((long)time-world.Tick);carry=time-world.Tick;
                if(frame%12==11)Expect(!pilot.Moving&&pilot.Site==world.Locate(0,Crop),"land at destination "+frame);
            }else if(f==52){
                FieldStage(311);pointer=new(1395,375);
                var owner=Artisan(Crop,53);var mate=Artisan(Crop,46);var son=Artisan(Crop,22);
                owner.Family=world.Families[owner.Id]=new Kin{Mate=mate.Id,Children=[son.Id]};
                mate.Family=world.Families[mate.Id]=new Kin{Mate=owner.Id,Children=[son.Id]};
                son.Family=world.Families[son.Id]=new Kin{Father=owner.Id,Mother=mate.Id};
                owner.Cave=owner.Site;
                world.Caves[owner.Site]=new Cave{Owner=owner.Id,Site=owner.Site,Level=3};
                world.ConstructionRevision++;
                foreach(var p in world.People){p.Act=Work.Meditate;p.Until=World.Year;p.Why="与家人同修";}
                Select(son.Id,true);zoom=4;Track(son);
            }else if(f==53){
                Expect(visibleResidents.Count==3&&rendered.Select(p=>p.v).Distinct().Count()==3,"follow a child to see both parents cultivating in the same cave");
                Snapshot("family");following=0;
            }else if(f==54){
                Expect(visibleResidents.Count==0&&rendered.Count==0,"family remains indoors when follow ends");
                FieldStage(311);pointer=new(1395,375);world.Tick=12;carry=0;zoom=4;
                var a=Artisan(Crop,36);var b=Artisan(Crop,38);
                At(a,-42,-14,Facing.East);At(b,42,-14,Facing.West);
                Expect(world.BeginTalk(a,b,150),"discussion while children play");a.Since=b.Since=0;
                var kid=Artisan(Crop,8);var friend=Artisan(Crop,12);
                kid.Guardian=a.Id;friend.Guardian=b.Id;a.Wards=[kid];b.Wards=[friend];
                kid.Playmate=friend.Id;friend.Playmate=kid.Id;kid.Pastime=friend.Pastime=Pastime.Play;
            }else if(f<=75){
                var a=world.Get(3)!;var b=world.Get(4)!;
                if(socialFeet.Count!=4||Activity(world.Get(1)!)!=FieldCycle.Offer||Activity(world.Get(2)!)!=FieldCycle.Offer||
                   !turns.TryGetValue(a.Id,out var left)||!turns.TryGetValue(b.Id,out var right)||
                   Math.Abs(Mathf.AngleDifference(left.yaw,right.yaw))<3f)throw new Exception("conversation or play orientation");
                Snapshot("pass-"+(f-55).ToString("00"));world.Tick++;
                if(f==75)Expect(true,"both children keep facing each other throughout a two-way pass");
            }else{
                GD.Print("LIFE TEN COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("LIFE TEN FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
