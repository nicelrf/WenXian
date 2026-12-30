using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    void WalkingContactTest(){
        try{
            if(probeStep++!=0){
                Snapshot("nearby-walkers");
                GD.Print("WALKING CONTACT COMPLETE");running=false;GetTree().Quit();return;
            }
            const int size=128,worldSeed=418;
            var map=Region.Generate(worldSeed,0,size,size);
            world=new World(worldSeed,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["sectChance"]=0},maps:[map]);
            int clearing=Enumerable.Range(4*size,size*(size-8)).First(c=>c%size is >=8 and <size-8&&
                Enumerable.Range(-2,5).All(y=>Enumerable.Range(-7,15).All(x=>map.Cells[c+y*size+x]==(byte)Ground.Grass)));
            var (x0,y0)=map.Point(clearing);
            Actor Place(int dx,int dy){
                double x=x0+dx,y=y0+dy;
                var p=Artisan(map.CellAt(x,y),27);
                p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;p.Until=World.Year;
                return p;
            }
            var hero=Place(-64,20);
            var blocker=Place(0,0);
            var traveller=Place(-160,0);
            var oncoming=Place(128,0);
            EnterWorld();Speed(0);zoom=2.7f;camera=new(x0,y0-20);labels=false;toastLife=0;
            Expect(world.Possess(hero),"控制者接管成功");
            world.DirectX=1;
            double error=0;
            void Sample(Actor p,double sample){
                carry=sample;
                GatherPeople();
                var foot=world.DisplayMotion(p,sample);
                error=Math.Max(error,Screen(foot.X,foot.Y).DistanceTo(agents.Single(item=>item.a==p).v)/zoom);
            }
            int passed=0;
            for(int tick=0;tick<110&&hero.X<x0+36;tick++){
                world.Advance(1);
                if(Math.Abs(hero.X-blocker.X)<20)passed++;
                Sample(hero,0);Sample(hero,.5);Sample(hero,1);
            }
            world.DirectX=0;
            double stoppedAt=hero.X;
            world.Advance(3);Sample(hero,0);
            double manualError=error;
            bool stopped=hero.X==stoppedAt&&hero.Y==y0+20;
            Expect(world.ReleasePossession(),"退出附身后开始行路复验");
            Expect(world.Send(traveller,world.Locate(0,map.CellAt(x0+160,y0)),true)&&
                world.Send(oncoming,world.Locate(0,map.CellAt(x0-160,y0)),true),"普通出行路线相向经过静止修士");
            int slowed=0,held=0;
            double gaitError=0;
            bool continuedAfterLoad=false;
            error=0;
            for(int tick=0;tick<350&&(traveller.Moving||oncoming.Moving);tick++){
                world.Advance(1);
                foreach(var p in new[]{traveller,oncoming}){
                    if(!p.Moving||!world.WalkingNow(p)||p.Step is not {} step)continue;
                    Sample(p,0);Sample(p,.5);Sample(p,1);
                    if(!step.Wait)continue;
                    double dx=step.NextX-step.X,dy=step.NextY-step.Y;
                    double distance=Math.Sqrt(dx*dx+4*dy*dy);
                    if(distance>.05){
                        slowed++;
                        if(slowed==1){
                            var loaded=Storage.Decode(Storage.Encode(world),rules);
                            var copy=loaded.Get(p.Id)!;
                            var end=world.Footwork(p,1);
                            continuedAfterLoad=loaded.Footwork(copy,1)==end&&loaded.MotionAt(copy,1)==world.MotionAt(p,1);
                            loaded.Advance(1);
                            continuedAfterLoad&=loaded.Footwork(copy).Pixels==end.Pixels;
                        }
                    }else if(distance==0)held++;
                    if(distance>.05||distance==0)
                        gaitError=Math.Max(gaitError,Math.Abs(world.Footwork(p,1).Pixels-world.Footwork(p).Pixels-distance));
                }
            }
            GD.Print($"WALKING CONTACT nearbyTicks={passed} stopped={stopped} manualOffset={manualError:F5} automaticOffset={error:F5} slowed={slowed} held={held} gaitError={gaitError:F5}");
            Expect(passed>0&&stopped&&manualError<.01,"贴身经过与松键驻足时显示脚点与控制脚点一致");
            Expect(slowed>0&&error<.01&&gaitError<.001,"自主绕行慢步的步态按实际脚点推进");
            Expect(continuedAfterLoad,"避让途中存读档后继续同一步态");
            carry=0;QueueRedraw();
        }catch(Exception e){GD.PrintErr("WALKING CONTACT FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
