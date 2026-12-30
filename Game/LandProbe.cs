using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    void CrowdDetailTest(){
        if(captureFrame++>0){
            Snapshot("compare");
            GD.Print("LOD 3D COMPLETE ",Sky.CrowdCount," ",Sky.GroupPrimitives);
            running=false;GetTree().Quit();return;
        }
        FieldStage(418);ResetFields();QueueRedraw();
    }
    void DrawCrowdDetail(){
        floor.Visible=false;EnsureWardrobe();
        Fill(0,0,1440,900,new Color("d1dbce"));
        batch.Begin(GetCanvasItem(),art.Atlas);
        for(int row=0;row<3;row++)for(int i=0;i<8;i++){
            var at=new V(94+i*179,264+row*292);
            char b="BDCP"[i%4];
            var outfit=i<4?new Attire('S',1,0,b):new Attire(b,i==4?90:i==5?68:i==6?36:66,i%4,b);
            var model=Sky.Model(outfit,2,row);
            var pose=AirPose.Gait(2,true,i,.34);
            var ang=FlightStage.Camera(Mathf.Pi+(i%4-1.5f)*.42f);
            if(row==0)Sky.OnFoot(batch,model,outfit.Dye,false,null,at,6,ang,pose);
            else Sky.InGroup(batch,model,outfit.Dye,false,null,at,6,ang,pose);
        }
        Sky.FinishGroups();batch.Flush();
    }
}
