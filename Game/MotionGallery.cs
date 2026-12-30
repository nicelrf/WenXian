using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    // Fixed-rate capture using the same mesh, garment and socket paths as
    // play. The angles are independent of the eight compass regression cases.
    const int TourLength=120;
    static readonly string[] Sections=["四龄行旅","山野行止","同游与交手","兵器与术法 · 上","兵器与术法 · 下"];
    static readonly string[] Names=[
        "幼年行走","少年行走","成年行走","老年行走","待机","吐纳","游水","落水呼救",
        "营造","押运","守望","候班","作揖","招呼","研读","行笔",
        "踢毽","倾听","说话","读书翻页","戒备","施术","受击","闪避"
    ];
    float? mineViewYaw;
    // Rotate only the work station for inspection. The normal follow camera,
    // mineral occlusion, rock contact and chips all stay in the map renderer.
    void MineTour(){
        try{
            int f=captureFrame++;
            if(f==0){
                FieldStage(23);ResetFields();Engine.MaxFps=0;
                var mine=SetVein(Crop,0,3);
                var actor=Artisan(world.Cell(mine.Mouth),26,66);
                if(!world.QueueShift(actor,mine,true))throw new Exception("mine entry");
                world.Advance(1);zoom=4;Select(actor.Id,true);toastLife=0;
            }else{
                if(rendered.Count!=1||!Swings(world.Get(1)!)||!scenery.Any(p=>p.Ore!=null&&!p.Entrance&&Reveal(p)))
                    throw new Exception("followed miner "+f);
                Snapshot($"mine-{f-1:000}");
                if(f==160){GD.Print("MINE ORBIT COMPLETE");running=false;GetTree().Quit();return;}
            }
            mineViewYaw=(f+40)*Mathf.Tau/160;
            SetStrikePhase(f);QueueRedraw();
        }catch(Exception e){GD.PrintErr("MINE ORBIT FAILED ",e);running=false;GetTree().Quit(2);}
    }
    bool shortTour;
    void LandTour(){
        try{
            int f=captureFrame++;
            if(f==0){
                FieldStage(418);ResetFields();
                shortTour=OS.GetCmdlineUserArgs().Contains("--brief");
                Engine.MaxFps=0;
                for(int i=0;i<360;i++){
                    float a=(i+.37f)*Mathf.Pi/180;
                    var dir=FlightStage.Camera(a)*Vector3.Down;
                    var b=Bearing(dir.X,-dir.Y/.8,Facing.South);
                    if(Math.Abs(Mathf.AngleDifference(a,b))>.00001f)throw new Exception("map bearing "+i);
                }
                GD.Print("PASS 360 fractional bearings from a projected route");
            }else{
                int last=shortTour?(f-1)*TourLength+21:f-1;
                int pageIndex=last/TourLength;
                if(batch.PeopleSubmitted!=8)throw new Exception("missing performers "+last);
                Snapshot($"turn-{pageIndex}-{last%TourLength:000}");
                if(shortTour||f%TourLength==0)GD.Print("PASS ",Sections[pageIndex]," count ",batch.PeopleSubmitted);
                if(f==Sections.Length*(shortTour?1:TourLength)){
                    GD.Print("LAND ORBIT COMPLETE");running=false;GetTree().Quit();return;
                }
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("LAND ORBIT FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void DrawLandTour(){
        floor.Visible=false;EnsureWardrobe();
        int frame=shortTour?(captureFrame-1)*TourLength+21:captureFrame-1;
        int section=frame/TourLength,t=frame%TourLength;
        if(section>=Sections.Length)return;
        float yaw=(t+30)*Mathf.Tau/TourLength;
        Fill(0,0,1440,900,new Color("122d2d"));
        T(54,67,"问仙",37,gold,-1,0,true);
        T(179,65,"／   "+Sections[section],26,white,-1,0,true);
        T(1386,63,$"实时三维    ·    {(t*3+90)%360:000}°     /     360°",21,silver,530,2);
        batch.Begin(GetCanvasItem(),art.Atlas);
        for(int i=0;i<8;i++){
            int k=i+8*section;
            int x=32+i%4*345,y=105+i/4*385;
            bool wet=k is 6 or 7;
            var at=new V(x+169,y+(wet?225:278));
            int age=k<4?k:k>=16&&k<=19?k%2:2;
            char b="PCDB"[(i+section)%4];
            var look=new Attire(b,b switch{'P'=>66,'C'=>36,'D'=>68,_=>90},(i+section)%5,b);
            int style=k-24;
            string name=k<24?Names[k]:style<13?FormsOfWar[style]:style==13?"拆招":style==14?"持械走位":"持械受击";
            batch.Flush();
            Fill(x,y,337,374,wet?new Color("286068"):new Color(i%2==0?"e6e4d2":"dadfcb"));
            T(x+169,y+340,name,25,wet?white:ink,302,1,true);
            if(!wet)batch.Draw(art.Shade,at,2.26f,new Color("192e2e55"));
            if(style>=0||k==23){
                int mode=k==23?1:style==14?0:style==15?2:-1;
                int action=mode>=0?0:style;
                float beat=t%40/40f;
                var weapon=action<9?PracticeWeapon(action,0,Affinity.Attack):null;
                var east=Mathf.Sin(yaw)>=0;
                batch.Flush();
                Sky.Arm(look,age,action,weapon,at,4.1f,east,yaw,false,mode<0?beat:0,0,mode,t%24/3f);
                Sky.Submit(batch);continue;
            }
            float seconds=t/24f;
            float pass=t%24/24f;
            var pose=k switch{
                <5=>AirPose.Gait(age,k<4,0,seconds),
                5=>AirPose.Field(FieldCycle.Breathe,seconds*3.2f),
                6=>AirPose.Field(FieldCycle.Swim,seconds*8),
                7=>AirPose.Field(FieldCycle.Distress,seconds*4.8f),
                8=>AirPose.Field(FieldCycle.Build,seconds*8),
                9=>AirPose.Field(FieldCycle.Carry,seconds*8),
                10=>AirPose.Field(FieldCycle.Watch,seconds*3.2f),
                11=>AirPose.Field(FieldCycle.Wait,seconds*1.6f),
                12=>AirPose.Field(FieldCycle.Salute,seconds*6.4f),
                13=>AirPose.Field(FieldCycle.Offer,seconds*4.8f),
                14=>AirPose.Field(FieldCycle.Study,seconds*3.2f),
                15=>AirPose.Field(FieldCycle.Write,seconds*6.4f),
                16=>PlayPose(pass<.22f||pass>.78f?YoungPose.Kick:YoungPose.Toss,seconds),
                17=>PlayPose(YoungPose.Listen,seconds),
                18=>PlayPose(YoungPose.Speak,seconds),
                19=>PlayPose(pass<.28f?YoungPose.Turn:YoungPose.Read,seconds),
                20=>AirPose.Track(236,8,t/5d),
                21=>AirPose.Track(244,12,t%40*.3,false),
                _=>AirPose.Track(256,12,t%40*.3,false)
            };
            float size=k<4||age<2?5.6f:5;
            DrawLand(look,age,at,size,yaw,pose);
            if(k==16)art.DrawPlayProp(batch,pose.First==103?YoungPose.Kick:YoungPose.Toss,Facing.South,at,size*.64f,4*pass*(1-pass),true,yaw);
            if(wet)WaterContact(at,size,age,seconds*(k==6?8:4.8f),new(Mathf.Sin(yaw),-Mathf.Cos(yaw)),k==6);
        }
        batch.Flush();
    }
}
