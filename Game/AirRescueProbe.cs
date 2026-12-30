using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    const int CompassFrames=38;
    void VerifyDeckTurn(Way mode){
        if(mode==Way.Escape)return;
        double max=0;
        int count=0;
        var tick=world.Tick;var fraction=carry;
        var pitch=new V(1,.4f);
        for(int d=0;d<8;d++){
            var trip=world.Get(d*2+2)!.Rescue!;
            var inbound=(Facing)((d+4)%8);
            var pilotExit=new V(inbound is Facing.NorthEast or Facing.East or Facing.SouthEast?9:-9,0)*zoom;
            float span=PersonSize*(mode==Way.Sword?1.27f:1);
            double dismount=Math.Min(5.5,(trip.Land-trip.Aboard)*.6);
            var turns=new HashSet<float>();
            float previous=0;
            for(int step=0;step<(trip.Land-trip.Start)*8;step++){
                world.Tick=trip.Start+step/8;carry=(step%8)*.125;
                var pose=RescueSeats(trip);
                if(step>0&&Math.Abs(pose.Yaw-previous)>.12f)throw new Exception("yaw step");
                previous=pose.Yaw;
                turns.Add(pose.Yaw);
                // The last part of the return moves both feet from the rotating
                // deck to separate screen-space positions on shore.
                double t=Math.Clamp((FieldTime-(trip.Land-dismount))/dismount,0,1);
                float blend=(float)(t*t*(3-2*t));
                var forward=new V(MathF.Sin(pose.Yaw),-MathF.Cos(pose.Yaw));
                void Check(V point,float expected){
                    var delta=(point-pose.Mount)/pitch/span;
                    var offset=mode==Way.Boat?new V(forward.Y,-forward.X)*(expected>0?3.5f:-3.5f):V.Zero;
                    var deck=forward*expected+offset;
                    var exit=(expected>0?pilotExit:-pilotExit)/span;
                    max=Math.Max(max,delta.DistanceTo(deck.Lerp(exit,blend)));
                    count++;
                }
                Check(pose.Pilot,mode==Way.Sword?9:7);
                if(FieldTime>=trip.Aboard)Check(pose.Rider,mode==Way.Sword?-4.5f:-9);
            }
            if(turns.Count<60)throw new Exception($"turn {mode} {d} {turns.Count}");
            world.Tick=trip.Land;carry=0;
            var landed=RescueSeats(trip);
            var helper=world.Get(trip.Helper)!;
            var shore=Screen(helper.X,helper.Y);
            if(!(landed.Pilot.DistanceTo(shore+pilotExit)<.001&&landed.Rider.DistanceTo(shore-pilotExit)<.001))
                throw new Exception($"landing {mode} {d} pilot {landed.Pilot} rider {landed.Rider} shore {shore}");
        }
        world.Tick=tick;carry=fraction;
        Expect(max<.001,$"deck {mode} {count} seats over 8 turns, worst drift {max:F6}");
    }
    void RescueCompassTest(){
        try{
            int n=captureFrame++;
            if(n>0){
                if(rendered.Count!=16||rendered.Select(x=>x.id).Distinct().Count()!=16)throw new Exception("missing passenger");
                Snapshot($"compass-{(n-1)/CompassFrames}-{(n-1)%CompassFrames:00}");
                if(n%CompassFrames==0)Expect(batch.PeopleSubmitted==16,"eight pilot and passenger pairs "+RescueWays[n/CompassFrames-1]);
            }
            if(n==3*CompassFrames){GD.Print("AIR EIGHT COMPLETE");running=false;GetTree().Quit();return;}
            if(n%CompassFrames==0){
                FieldStage(23);ResetFields();zoom=n/CompassFrames==2?2.38f:2.84f;
                var m=world.Maps[0];
                int[] toward=[5,3,6,0,4,2,7,1];
                var way=RescueWays[n/CompassFrames];
                for(int i=0;i<8;i++){
                    var pilot=Artisan(m.Adjacent(Crop,toward[i]),33,66);
                    var rider=Artisan(Crop,24,68);
                    if(way==Way.Escape){world.Promote(pilot,true);world.Promote(pilot,true);}
                    else if(way==Way.Sword)world.GiveSword(pilot);else world.GiveBoat(pilot);
                    (pilot.X,pilot.Y)=m.Point(world.Cell(pilot.Site));
                    rider.Water=new(){Stamina=0,Health=500};
                    pilot.Rescuing=rider.Id;
                    rider.Rescue=new(pilot.Id,rider.Id,pilot.Site,way,100,1,1,10);
                    if(world.MotionAt(pilot).Facing!=(Facing)i)throw new Exception("wrong heading");
                }
                Array.Fill(m.Cells,(byte)0);
                VerifyDeckTurn(way);
            }
            world.Tick=7+n%CompassFrames/2;carry=n%2*.5;QueueRedraw();
        }catch(Exception e){GD.PrintErr("AIR EIGHT FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void DrawRescueCompass(){
        if(captureFrame>3*CompassFrames)return;
        var m=world.Maps[0];camera=V.Zero;
        Terrain(m);EnsureWardrobe();
        rendered.Clear();batch.Begin(GetCanvasItem(),art.Atlas);
        var (x,y)=m.Point(Crop);
        for(int d=0;d<8;d++){
            var pin=new V(d%4*360+180,d/4*450+280)+FieldAxis[d]*22;
            camera=new V(x,y)-(pin-new V(720,450))/zoom;
            DrawRescue(world.Get(d*2+2)!.Rescue!,PersonSize);
        }
        batch.Flush();camera=V.Zero;
        CompassLabels();
    }
    void CompassLabels(){
        for(int d=0;d<8;d++){
            int col=d%4*360,row=d/4*450;
            Border(col+1,row+1,358,448,new Color("173631e0"),2);
            Fill(col+17,row+17,81,41,new Color("0c302fe3"));Fill(col+17,row+17,3,41,gold);
            T(col+59,row+46,HeadingNames[d],24,white,73,1);
        }
    }
    const int FlightFrames=72;
    RescueFlight? sampledRescue;
    static readonly Way[] RescueWays=[Way.Escape,Way.Sword,Way.Boat];
    void AirRescueTest(){
        try{
            int f=captureFrame++;
            if(f>0){
                int previous=f-1;
                if(previous<3*FlightFrames){
                    int n=previous/FlightFrames, frame=previous%FlightFrames;
                    var a=world.Get(1)!;var p=world.Get(2)!;
                    if(rendered.Count!=2||rendered.Select(t=>t.id).Distinct().Count()!=2)
                        throw new Exception($"duplicate or missing actor {n} {frame}");
                    if(frame==4)Expect(p.Rescue?.Mode==RescueWays[n]&&a.Rescuing==2,"launch "+RescueWays[n]);
                    if(frame==25)Expect(p.Rescue?.Step(FieldTime)==RescueStep.Reach,"reach "+RescueWays[n]);
                    if(frame==35)Expect(p.Rescue?.Step(FieldTime)==RescueStep.Lift,"lift "+RescueWays[n]);
                    if(frame==51)Expect(p.Rescue?.Step(FieldTime)==RescueStep.Return&&world.MotionAt(p).Airborne&&
                        world.Where(a)==world.Where(p),"shared flight "+RescueWays[n]);
                    if(frame==71)Expect(p.Water==null&&a.Rescuing==0&&p.Site==a.Site&&p.Rescue==null,"land "+RescueWays[n]);
                    using var viewport=GetViewport().GetTexture().GetImage();
                    using var region=viewport.GetRegion(new Rect2I(180,150,1080,600));
                    if(region.SavePng(System.IO.Path.Combine(capture,$"ride-{n}-{frame:00}.png"))!=Error.Ok)throw new IOException("capture");
                }else{
                    int sheet=previous-3*FlightFrames;
                    Snapshot($"water-{sheet/8}-{sheet%8}");
                    if(sheet%8==7){
                        if(sheet<16)Expect(batch.PeopleSubmitted==16,"four body types x four ages "+sheet/8);
                        else Expect(batch.PeopleSubmitted==8,"all eight headings "+sheet/8);
                    }
                }
            }
            if(f==3*FlightFrames+56){
                GD.Print("AIR RESCUE COMPLETE");running=false;GetTree().Quit();return;
            }
            if(f<3*FlightFrames){
                int n=f/FlightFrames, frame=f%FlightFrames;
                if(frame==0){
                    FieldStage(23);ResetFields();
                    var a=Artisan(Crop-2+96*2,33,66);
                    var p=Artisan(Crop+2-96*2,n==2?9:24,68);
                    if(n==0){world.Promote(a,true);world.Promote(a,true);}
                    else if(n==1)world.GiveSword(a);else world.GiveBoat(a);
                    var lake=Enumerable.Repeat((byte)1,96*96).ToArray();
                    for(int y=0;y<96;y++)for(int x=0;x<96;x++)if(x-y>-4)lake[y*96+x]=0;
                    world.Reshape(0,lake);
                    if(p.Water==null)throw new Exception("water fixture");
                    p.Water.Stamina=0;p.Water.Health=500;p.Water.Help=[new(a.Id,2,a.Site)];
                    var (x0,y0)=world.Maps[0].Point(Crop);
                    camera=new(x0,y0-25);zoom=2.96f;
                }
                // Sample each phase of the actual flight. Equipment speed varies
                // with the rescuer and can no longer assume a 10-tick outward leg.
                double time=frame*.5;
                if(frame==4){
                    world.Advance(1);
                    sampledRescue=world.Get(2)!.Rescue??throw new Exception("flight did not begin");
                }else if(frame>4){
                    var flight=sampledRescue!;
                    time=frame<24?flight.Start+flight.Travel*(frame-4)/20d:
                        frame<46?flight.Reach+(frame-24)*.5:
                        frame<66?flight.Aboard+(flight.Land-flight.Aboard)*(frame-46)/20d:
                        flight.Land+(frame-66)*.5;
                    world.Advance((long)time-world.Tick);
                }else if(frame==2)world.Advance(1);
                carry=time-world.Tick;
            }else if(f==3*FlightFrames){
                FieldStage(23);ResetFields();zoom=2.8f;
                Array.Fill(world.Maps[0].Cells,(byte)0);
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("AIR RESCUE FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void DrawRescueTest(){
        int i=captureFrame-1-3*FlightFrames;
        if(i<0){GatherPeople();Terrain(world.Maps[0]);DrawScene();return;}
        if(i>=56)return;
        if(i>=16){
            Terrain(world.Maps[0]);
            EnsureWardrobe();
            batch.Begin(GetCanvasItem(),art.Atlas);
            var look=i/8%2==0?new Attire('P',66,0,'P'):new Attire('D',68,0,'D');
            for(int d=0;d<8;d++){
                var side=(Facing)d;
                var at=new V(180+360*(d%4),450*(d/4)+(i<32?286:331));
                if(i<32){
                    bool swim=i<24;
                    DrawLand(look,2,at,7.2f,d*Mathf.Pi/4,AirPose.Field(swim?FieldCycle.Swim:FieldCycle.Distress,i%8));
                    WaterContact(at,7.2f,2,i%8,FieldAxis[d],swim);
                }else{
                    int pose=i-32;
                    float scale=pose>=16?3.9f:pose>=8?5:6;
                    at.Y+=MathF.Sin(i*Mathf.Tau/8)*scale*.81f;
                    var way=pose<8?Way.Escape:pose<16?Way.Sword:Way.Boat;
                    var angle=FlightStage.Camera(Mathf.Pi*d/4);
                    Sky.Begin(at,scale);
                    Sky.Vessel(way,1,angle,1);
                    Sky.Person(Sky.Model(look,2),look.Dye,false,null,angle,Vector3.Zero,Sail(way,pose%8));
                    Sky.Submit(batch);
                }
            }
            batch.Flush();
            CompassLabels();
            return;
        }
        Terrain(world.Maps[0]);Fill(0,0,1440,900,new Color("102f2e25"));
        Fill(0,0,1440,80,dark);
        T(117,52,i<8?"游水":"落水呼救",30,gold,215,1,true);
        string[] columns=["女修  B","女修  D","男修  C","男修  P"];
        string[] ages=["幼年","少年","成年","老年"];
        for(int k=0;k<4;k++){
            T(300+k*321,51,columns[k],25,white,250,1);
            int y=80+205*k;
            Fill(0,y,1440,1,new Color("deefd579"));
            Fill(17,y+79,99,46,dark);T(66,y+111,ages[k],25,gold,98,1);
        }
        EnsureWardrobe();
        batch.Begin(GetCanvasItem(),art.Atlas);
        for(int row=0;row<4;row++)for(int col=0;col<4;col++){
            char b="BDCP"[col];
            var attire=new Attire(b,new[]{90,68,36,66}[col],0,b);
            var foot=new V(300+321*col,224+205*row);
            DrawLand(attire,row,foot,5.8f,3*Mathf.Pi/4,AirPose.Field(i<8?FieldCycle.Swim:FieldCycle.Distress,i%8));
            WaterContact(foot,5.8f,row,i%8,FieldAxis[3],i<8);
        }
        batch.Flush();
    }
}
