using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    // Fixed cameras, fixed seed, no writes to player saves.
    void ArtTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:
                    Snapshot("home");
                    world=new World(418,300,rules,maps:Enumerable.Range(0,3).Select(i=>Region.Generate(418,i,128,128)).ToArray(),linkMaps:true);
                    EnterWorld();Speed(0);toastLife=0;pointer=new Vector2(1400,44);
                    savedState=Storage.Hash(world);break;
                case 2:Snapshot("overview");Locate(world.People[0].Site);break;
                case 3:Snapshot("field");zoom=2.5f;camera.Y-=41;break;
                case 4:Snapshot("near");Locate(world.People[1].Site);break;
                case 5:Snapshot("valley");Locate(world.People[5].Site);zoom=.65f;break;
                case 6:Snapshot("medium");Select(1);break;
                case 7:
                    Snapshot("person");Expect(Storage.Hash(world)==savedState,"art and cameras preserve simulation");
                    Expect(scenery.Zip(scenery.Skip(1)).All(pair=>pair.First.Foot.Y<=pair.Second.Foot.Y),"scenery ordered by ground contact");
                    break;
                case 8:{
                    var land=Region.Generate(418,0,128,128,pixels:Enumerable.Repeat((byte)Ground.Grass,128*128).ToArray());
                    world=new World(418,0,rules,new(rules.Default){["buildMonths"]=1},maps:[land]);
                    var a=world.SpawnAt(0,64*128+64,new BirthPlan{Roots=1});a.Stones=5000;
                    world.Promote(a,true);a.Until=World.Year;
                    Expect(world.FoundSect(a),"found a court for the occlusion test");
                    world.Advance(World.Month);
                    EnterWorld();Speed(0);toastLife=0;Locate(a.Site);zoom=1.48f;camera.Y-=46;
                    a.X=world.Sites[a.Site].X;a.Y=world.Sites[a.Site].Y-36;
                    break;
                }
                case 9:{
                    Snapshot("behind");
                    var foot=rendered.Single().v;
                    var pt=foot-new Vector2(0,PersonSize*11);
                    Expect(scenery.Any(s=>s.Foot.Y>foot.Y&&Covers(s,pt))&&ActorAt(pt)==0,"solid roof blocks picking from behind");
                    Select(1,false);break;
                }
                case 10:{
                    Snapshot("highlight");
                    var foot=rendered.Single().v;
                    Expect(scenery.Any(Reveal)&&ActorAt(foot-new Vector2(0,PersonSize*11))==1,"focused traveller visible behind roof");
                    selected=0;
                    world.Get(1)!.Y=world.Sites[world.Get(1)!.Site].Y+6;
                    break;
                }
                case 11:{
                    Snapshot("front");
                    var foot=rendered.Single().v;
                    Expect(ActorAt(foot-new Vector2(0,PersonSize*11))==1,"person standing in front can be picked");
                    var cells=Enumerable.Repeat((byte)Ground.Grass,64*64).ToArray();
                    for(int k=0;k<cells.Length;k++){
                        int x=k%64,y=k/64,mid=32+(int)Math.Round(1.5*Math.Sin((y-32)*.5));
                        if(Math.Abs(x-mid)<=3)cells[k]=0;
                        else if((x+3*y)%4==1&&y!=32)cells[k]=(byte)Ground.Wood;
                    }
                    world=new World(418,0,rules,maps:[new Region{Name="中州",Width=64,Height=64,Cells=cells,Wild=true}]);
                    EnterWorld();Speed(0);toastLife=0;labels=false;
                    var flyer=world.SpawnAt(0,32*64+24);
                    world.GiveSword(flyer);
                    Expect(world.Send(flyer,world.Locate(0,32*64+40),false),"sword flight to the other bank");
                    world.Advance(flyer.Until/2);
                    Expect(world.MotionAt(flyer).Airborne,"flying between shores");
                    Select(flyer.Id);zoom=1.92f;Track(flyer);break;
                }
                case 12:
                    Snapshot("flight");labels=true;
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,138,69)]);
                    EnterWorld();Speed(0);toastLife=0;break;
                case 13:
                    Snapshot("wide");
                    Expect(world.Sites.All(t=>scenery.Any(p=>p.Foot==Screen(t.X,t.Y))),"rectangular map keeps settlement anchors");
                    world=new World(418,180,rules,maps:[Region.Generate(418,0,128,128)]);
                    EnterWorld();Speed(0);Locate(0);zoom=4;camera.Y+=23;labels=false;toastLife=0;
                    break;
                case 14:
                    Snapshot("close");
                    GD.Print("ART COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ART FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
