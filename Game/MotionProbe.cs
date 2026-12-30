using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

// Deterministic film and orientation fixture. Only entered with --capture and
// --scenario=motion or motion-clip. Uses the normal map, MotionAt and DressActor.
public partial class Main
{
    readonly Actor[] cast=new Actor[8];
    double? motionTime;
    void MotionCast(){
        var cells=new byte[64*64];
        for(int c=0;c<cells.Length;c++){
            int x=c%64,y=c/64;
            cells[c]=(byte)(x+y<58?Ground.Sea:x+y>69||Math.Abs(x-y)>6?Ground.Wood:Ground.Grass);
        }
        world=new World(418,0,rules,maps:[new Region{Name="中州",Width=64,Height=64,Cells=cells,Wild=true}]);
        EnterWorld();zoom=4;labels=false;toastLife=0;pointer=new(1410,61);
        camera=new(0,13);
        string[] keys=["P003","B001","C001","D009","P066","D068","C036","B090"];
        for(int n=0;n<8;n++){
            var key=keys[n];
            Actor a;
            do{
                a=world.SpawnOnLand();
                a.X=a.FromX=a.ToX=900;
            }while(world.OutfitOf(a).Body!=key[0]);
            cast[n]=a;
            int age=new[]{8,14,26,76}[n/2];
            a.Born=-age*World.Year;a.End=a.Born+100*World.Year;
            if(age<16)a.MatureAt=a.Born+16*World.Year;
            a.Stones=1000;
            Expect(world.GiveRobe(a,int.Parse(key[1..]),0)&&MapWardrobe.Stage(a.Age(0),a.LifeShare(0)>=.70)==n/2,key+" "+age+"y");
            a.Act=Work.Rest;a.Facing=Facing.South;
            a.X=a.FromX=a.ToX=(n%4-1.5)*62-17;
            a.Y=a.FromY=a.ToY=-10+63*(n/4);
        }
        var look=world.OutfitOf(cast[0]);
        int Stage(int age,double share)=>MapWardrobe.Stage(age,share>=.70);
        Expect(Stage(9,.99)==0&&Stage(10,.99)==1&&Stage(15,.99)==1&&Stage(16,.69)==2&&Stage(70,.7)==3&&Stage(70,.67)==2,"age thresholds and renewed life");
        var models=new HashSet<int>();
        foreach(var body in "BDCP")for(int stage=0;stage<4;stage++){
            for(int number=1;number<=100;number++)models.Add(MapWardrobe.Index(new(body,number,0,body),stage));
            foreach(char series in "SM")for(int number=1;number<=4;number++)models.Add(MapWardrobe.Index(new(series,number,0,body),stage));
        }
        Expect(models.Count==1728&&models.Min()==0&&models.Max()==1727,"all body and garment keys");
        Expect(world.WearRobe(cast[0],look.Number,1)&&world.OutfitOf(cast[0]).Dye==1&&world.WearRobe(cast[0],look.Number),"paid dye and restoration");
        for(int s=0;s<4;s++)foreach(bool walk in new[]{false,true}){
            int count=Enumerable.Range(0,72).Select(i=>AirPose.Gait(s,walk,12,i/24d).First).Distinct().Count();
            Expect(count==(walk?(s==0?20:s==3?30:24):72),$"stage {s} walk={walk} samples {count}");
        }
        var still=AirPose.Gait(2,false,12,IdleSeconds);
        sceneSeconds+=.5f;
        Expect(AirPose.Gait(2,false,12,IdleSeconds)==still,"idle pose holds while map time is paused");
        world.Tick+=World.TickRate/2;
        Expect(AirPose.Gait(2,false,12,IdleSeconds)!=still,"idle pose resumes with map time");
    }
    void MotionTest(){
        try{
            bool clip=command=="motion-clip";
            int f=captureFrame++;
            if(!clip)turns.Clear();
            if(f==0)MotionCast();
            else{
                ExpectVisible();
                if(clip)Snapshot($"frame{f-1:000}");
                else Snapshot($"view{f-1:00}");
            }
            if(f==(clip?240:13)){
                GD.Print("MOTION COMPLETE 3D=",Sky.DetailCount);
                running=false;GetTree().Quit();return;
            }
            int at=clip?f:f switch{0=>7,1=>36,2=>90,3=>135,_=>208};
            motionTime=at/24d;
            double time=motionTime.Value*World.TickRate;
            world.Tick=(long)time;carry=time-world.Tick;
            for(int i=0;i<8;i++){
                var a=cast[i];
                double x=(i%4-1.5)*62-17,y=-10+63*(i/4);
                if(at<72||at>=192){
                    a.Act=Work.Rest;
                    a.X=x+(at<72?0:34);a.Y=y+(at<72?0:19);
                    a.Facing=!clip&&f>=5?(Facing)(f-5):Facing.South;
                }else{
                    a.Act=Work.Away;
                    a.Since=at<120?30:at<156?50:65;
                    a.Until=at<120?50:at<156?65:80;
                    a.FromX=x+(at<120?0:at<156?24:34);
                    a.ToX=x+(at<120?24:34);
                    a.FromY=y+(at<156?0:6);
                    a.ToY=y+(at<120?0:at<156?6:19);
                    var expected=at<120?Facing.East:at<156?Facing.SouthEast:Facing.South;
                    if(world.MotionAt(a,carry).Facing!=expected)throw new Exception("turn "+f);
                }
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("MOTION FAILED ",e);running=false;GetTree().Quit(2);}
        void ExpectVisible(){
            if(rendered.Count!=8||batch.PeopleSubmitted!=8||Sky.DetailCount!=8)
                throw new Exception($"visible {rendered.Count}, drawn {batch.PeopleSubmitted}, 3D {Sky.DetailCount}");
        }
    }
}
