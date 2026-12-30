using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    void YoungTest(){
        try{
            if(command=="young-loop"){
                if(probeStep==5){YoungLoopFrame();return;}
                probeStep=4;
            }else if(++captureFrame%5!=0)return;
            if(command=="young"&&probeStep is >=1 and <=4){
                int count=probeStep switch{3=>10,4=>24,_=>48};
                Expect(Sky.DetailCount==count&&batch.PeopleSubmitted==count,"current child rigs, sheet "+probeStep);
            }
            switch(++probeStep){
                case 1:ResetFields();break;
                case 2:Snapshot("child-steps");break;
                case 3:Snapshot("child-days");break;
                case 4:Snapshot("child-faces");break;
                case 5:{
                    if(command=="young")Snapshot("child-flight");
                    YoungFamilies(Region.Generate(4,0,96,96));
                    if(command=="young-loop"){
                        world.Advance(7*World.Year+World.Month-1);
                        var g=world.Get(1)!;var h=world.Get(3)!;
                        camera=new V((float)(g.X+h.X)/2,(float)(g.Y+h.Y)/2-9);
                        zoom=4;pointer=new(1400,75);captureFrame=0;break;
                    }
                    world.Advance(7*World.Year+World.Month/2);
                    Expect(world.Get(5) is {Child:true,Playmate:6}&&world.Get(6) is {Child:true,Playmate:5},"two children meet naturally");
                    CapturePastime(Pastime.Play);break;
                }
                case 6:{
                    Snapshot("play");
                    var foot=rendered.Single(v=>v.id==selected).v;
                    Expect(ActorAt(foot-new V(0,PersonSize*13))==selected,"select playing child");
                    CapturePastime(Pastime.Chat);break;
                }
                case 7:Snapshot("chat");Click(1182,ProfileTabsY+30);break;
                case 8:{
                    Expect(part==2,"relations tab");Snapshot("friends");
                    world.Apply(rules,new(world.Config){["playChance"]=0});
                    CapturePastime(Pastime.Read);break;
                }
                case 9:Snapshot("read");CapturePastime(Pastime.Breathe);break;
                case 10:{
                    Snapshot("breathe");
                    var p=world.Get(selected)!;
                    world.Advance(p.MatureAt-world.Tick-1);Select(p.Id);
                    Expect(p.Child&&p.Age(world.Tick)==15,"young on last day");break;
                }
                case 11:{
                    Snapshot("fifteen");world.Advance(1);var p=world.Get(selected)!;
                    Expect(!p.Child&&p.Age(world.Tick)==16&&p.Guardian==0&&p.Friend!=0,"adult on sixteenth birthday and still friends");
                    Select(p.Id);savedState=Storage.Hash(world);break;
                }
                case 12:{
                    Snapshot("sixteen");Expect(savedState==Storage.Hash(world),"drawing leaves world intact");
                    var loaded=Storage.Decode(Storage.Encode(world),rules);
                    loaded.Advance(World.Year);world.Advance(World.Year);
                    Expect(Storage.Hash(loaded)==Storage.Hash(world),"continue one year after reload");
                    FlightWithChild(Way.Sword);break;
                }
                case 13:CheckChildFlight("sword");FlightWithChild(Way.Boat);break;
                case 14:CheckChildFlight("boat");FlightWithChild(Way.Escape);break;
                case 15:CheckChildFlight("wind");GD.Print("YOUNG COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("YOUNG FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void YoungFamilies(Region map,int origin=-1){
        world=new World(4,0,rules,new(rules.Default){
            ["visitors"]=0,["risk"]=0,["insight"]=0,["mindPCourt"]=4,["mindPRaise"]=4,["consent"]=100,
            ["consentChild"]=100,["adopt"]=0,["playChance"]=100,
            ["sectChance"]=0,["shopChance"]=0
        },maps:[map]);
        EnterWorld();Speed(0);toastLife=0;zoom=3.25f;labels=false;
        for(int i=0;i<2;i++){
            int home=origin>=0?origin:world.Maps[0].FindLand(map.Cells.Length/2);
            var a=world.SpawnAt(0,home);var b=world.SpawnAt(0,home);
            a.Links[b.Id]=new(){Like=90,Trust=80};b.Links[a.Id]=new(){Like=80,Trust=70};
            a.Beloved=b.Id;b.Beloved=a.Id;a.Until=1;b.Until=50*World.Year;
        }
        world.Advance(1);
        foreach(var p in world.People){
            p.Act=Work.Rest;p.Until=p.Id%2==1?world.NextChild(p.Family!):50*World.Year;
        }
        world.Advance(world.Get(1)!.Until-world.Tick);
        foreach(var p in world.People.Where(p=>!p.Child)){p.Act=Work.Rest;p.Until=50*World.Year;}
    }
    void FlightWithChild(Way mode){
        const int width=64;
        var map=new Region{Name="中州",Width=width,Height=width,Cells=Enumerable.Repeat((byte)1,width*width).ToArray(),Wild=true};
        for(int i=0;i<map.Cells.Length;i++)if(i%width is >=26 and <38)map.Cells[i]=(byte)Ground.Sea;
        YoungFamilies(map,32*width+13);world.Advance(7*World.Year);
        var kid=world.Get(5)!;var escort=world.Get(kid.Guardian)!;
        if(mode==Way.Sword)world.GiveSword(escort);
        if(mode==Way.Boat)world.GiveBoat(escort);
        if(mode==Way.Escape){world.Promote(escort,true);world.Promote(escort,true);}
        Expect(world.Send(escort,world.Locate(0,32*width+50),false)&&escort.Mode==mode&&kid.Playmate==0,"escort departs by "+mode);
        long peak=0;float lift=0;
        for(int i=0;i<escort.Until-world.Tick;i++){
            var next=world.MotionAt(kid,i);
            if(next.Lift>lift){peak=i;lift=next.Lift;}
        }
        world.Advance(peak);Select(kid.Id);
        Expect(lift>0&&world.MotionAt(kid).Airborne&&kid.Sword==0&&kid.Boat==0,"dependent rides without a personal artifact");
    }
    void CheckChildFlight(string label){
        Snapshot(label);
        var kid=world.Get(selected)!;var foot=rendered.Single(p=>p.id==kid.Id).v;
        Expect(ActorAt(foot-new V(0,PersonSize*13))==kid.Id,"pick airborne child "+label);
        var replay=Storage.Decode(Storage.Encode(world),rules);
        long duration=world.Get(kid.Guardian)!.Until-world.Tick;
        world.Advance(duration);replay.Advance(duration);
        Expect(kid.Site==1&&kid.Trips==0&&Storage.Hash(world)==Storage.Hash(replay),"reload flight and arrive with guardian "+label);
    }
    // Two simulated months at 1x, with a fixed camera and two frames per tick.
    void YoungLoopFrame(){
        using var image=GetViewport().GetTexture().GetImage();
        using var frame=image.GetRegion(new Rect2I(376,247,688,406));
        var error=frame.SavePng(System.IO.Path.Combine(capture,$"frame-{captureFrame:D3}.png"));
        if(error!=Error.Ok)throw new IOException(error.ToString());
        if(++captureFrame==4*World.Month){
            GD.Print("YOUNG LOOP COMPLETE");running=false;GetTree().Quit();return;
        }
        carry=captureFrame%2*.5;
        if(carry==0)world.Advance(1);
        QueueRedraw();
    }
    void CapturePastime(Pastime action){
        for(int i=0;i<40;i++){
            if(world.Get(5) is {} kid&&kid.Pastime==action){
                Select(kid.Id);pointer=new(1380,72);toastLife=0;
                GD.Print($"CHILD {kid.Id} {action} age {kid.Age(world.Tick)} seed {world.Seed} tick {world.Tick}");
                return;
            }
            world.Advance(World.Month);
        }
        throw new Exception("missing "+action);
    }
    void DemonstrateBody(MapLook sample,YoungPose action,Facing side,V foot,float size,int age,bool devil=false,float arc=0){
        EnsureWardrobe();
        char key=sample.Female?(sample.MapHair%2==0?'D':'B'):(sample.MapHair%2==0?'P':'C');
        var attire=new Attire(key,key switch{'D'=>68,'B'=>90,'P'=>66,_=>36},sample.MapFabric%5,key);
        float yaw=(int)side*Mathf.Pi/4;
        if(action is YoungPose.Sword or YoungPose.Boat or YoungPose.Wind){
            var way=action==YoungPose.Boat?Way.Boat:action==YoungPose.Sword?Way.Sword:Way.Escape;
            var angle=FlightStage.Camera(yaw);
            Sky.Begin(foot,size);
            Sky.Vessel(way,0,angle,1);
            Sky.Person(Sky.Model(attire,age),attire.Dye,devil,null,angle,Vector3.Zero,Sail(way,2));
            Sky.Submit(batch);return;
        }
        var pose=action switch{
            YoungPose.Left=>AirPose.Gait(age,true,0,.1),
            YoungPose.Right=>AirPose.Gait(age,true,0,.1+(age==0?10:12)/24d),
            YoungPose.Sit=>AirPose.Field(FieldCycle.Breathe,2),
            >=YoungPose.Toss=>PlayPose(action,.32),
            _=>AirPose.Gait(age,false,0,.39)
        };
        DrawLand(attire,age,foot,size,yaw,pose,devil);
        if(action>=YoungPose.Toss)art.DrawPlayProp(batch,action,side,foot,size*.64f,arc,true,yaw);
    }
    void YoungSheet(int sheet){
        floor.Visible=false;
        Fill(0,0,1440,900,dark);
        string[] titles=["八方行止","童年日常","幼年近景","随行飞渡"];
        T(44,57,"问仙   ·   "+titles[sheet-1],36,gold,-1,0,true);
        T(1392,54,sheet==3?"幼年修士    /    同尺度五面图":"幼年修士    /    八方向模型图鉴",19,silver,510,2);
        Fill(30,82,1380,788,page);
        if(sheet==3){
            Fill(30,485,1380,385,new Color("e4efe5"));
            batch.Begin(GetCanvasItem(),art.Atlas);
            for(int i=0;i<5;i++)for(int row=0;row<2;row++){
                int x=168+i*276;
                V foot=new(x,425+row*385);
                var look=new MapLook(row==1,row==0?2:4,row);
                batch.Draw(art.Shade,foot,2,new Color("22463c56"));
                DemonstrateBody(look,YoungPose.Stand,(Facing)(4-i),foot,9,0);
            }
            batch.Flush();return;
        }
        string[] labels=sheet switch{
            1=>["站立","迈步","换步","吐纳","倾听","读书"],
            2=>["接毽","踢毽","倾听","说话","读书","翻页"],
            _=>["御剑","乘舟","遁空"]};
        YoungPose[] poses=sheet switch{
            1=>[YoungPose.Stand,YoungPose.Left,YoungPose.Right,YoungPose.Sit,YoungPose.Listen,YoungPose.Read],
            2=>[YoungPose.Toss,YoungPose.Kick,YoungPose.Listen,YoungPose.Speak,YoungPose.Read,YoungPose.Turn],
            _=>[YoungPose.Sword,YoungPose.Boat,YoungPose.Wind]};
        int spacing=732/poses.Length;
        for(int row=0;row<poses.Length;row++){
            int y=134+row*spacing;
            if(sheet==4)Fill(30,y,1380,spacing,new Color(row==1?"c2e6e3":"a2d7cf"));
            else if((row&1)==1)Fill(30,y,1380,spacing,new Color("eeeeda"));
            Line(30,y,1380,new Color("c9cbb6"));T(94,y+spacing/2+8,labels[row],24,jade,110,1,true);
        }
        batch.Begin(GetCanvasItem(),art.Atlas);
        for(int i=0;i<8;i++){
            int x=222+i*156;
            T(x,118,Compass.At(i+1).Label,23,ink,110,1,true);
            for(int row=0;row<poses.Length;row++){
                int pair=sheet==2?row/2:sheet==1&&row==2?1:row;
                var look=pair switch{
                    0=>new MapLook(false,2,0),1=>new MapLook(true,4,1),2=>new MapLook(true,5,3),
                    3=>new MapLook(false,3,2),4=>new MapLook(false,1,3),_=>new MapLook(true,5,0)
                };
                V foot=new(x,134+(row+1)*spacing-(sheet==4?68:9));
                if(sheet!=4)batch.Draw(art.Shade,foot,1.2f,new Color("22463c56"));
                DemonstrateBody(look,poses[row],(Facing)i,foot,sheet==4?1.9f:3.15f,0,false,row==0?1:0);
            }
        }
        batch.Flush();
    }
}
