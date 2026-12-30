using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    const int OrbitFrames=360;
    void OrbitTest(){
        try{
            int f=captureFrame++;
            if(f==0){FieldStage(23);ResetFields();zoom=2.4f;Array.Fill(world.Maps[0].Cells,(byte)0);}
            else if(f>OrbitFrames){
                Expect(batch.PeopleSubmitted==16,"all ages, four builds, split viewports, pigments and carried weapons");
                Snapshot("flight-gear");
            }else{
                if(batch.PeopleSubmitted!=2)throw new Exception("missing pilots");
                using var image=GetViewport().GetTexture().GetImage();
                using var crop=image.GetRegion(new Rect2I(0,150,1440,600));
                if(crop.SavePng(System.IO.Path.Combine(capture,$"angle-{f-1:000}.png"))!=Error.Ok)throw new IOException("orbit sample");
            }
            if(f==OrbitFrames+1){GD.Print("ORBIT COMPLETE");running=false;GetTree().Quit();return;}
            QueueRedraw();
        }catch(Exception e){GD.PrintErr(e);GetTree().Quit(2);}
    }
    void DrawOrbit(){
        int n=captureFrame-1;
        if(n>OrbitFrames)return;
        camera=V.Zero;
        Terrain(world.Maps[0]);EnsureWardrobe();
        batch.Begin(GetCanvasItem(),art.Atlas);
        if(n==OrbitFrames){
            for(int k=0;k<16;k++){
                char type="BDCP"[k%4];
                int age=k/4;
                var cloth=new Attire(type,11+4*k,k%5,type);
                var item=age<2?null:new Wearable{Key=Armory.Weapon(1,k-8).Key};
                var view3=FlightStage.Camera(Mathf.DegToRad(19.37f+23.12f*k));
                var mode=k%3==0?Way.Sword:k%3==1?Way.Boat:Way.Escape;
                Sky.Begin(new V(180+k%4*360,155+225*age),3.5f);
                Sky.Vessel(mode,k%3,view3,1);
                Sky.Person(Sky.Model(cloth,age),cloth.Dye,false,item,view3,Vector3.Zero,Sail(mode,1.33f));
                Sky.Submit(batch);
            }
            return;
        }
        var look=new Attire('P',66,0,'P');
        var body=Sky.Model(look,2);
        var view3d=FlightStage.Camera(Mathf.Pi*.5f+Mathf.Tau*n/OrbitFrames);
        for(int side=0;side<2;side++){
            Sky.Begin(new V(side==0?320:1010,535),8);
            Sky.Vessel(side==0?Way.Sword:Way.Boat,1,view3d,1);
            Sky.Person(body,look.Dye,false,null,view3d,Vector3.Zero,AirPose.Cycle(side*8,n*32f/OrbitFrames));
            Sky.Submit(batch);
        }
        batch.Flush();
    }
}
