using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    int[] youthIds=[];
    void YouthTest(){
        if(++captureFrame%6!=0)return;
        try{
            int step=++probeStep;
            if(step==1){
                world=new World(418,300,rules,maps:Enumerable.Range(0,3).Select(i=>Region.Generate(418,i,128,128)).ToArray(),linkMaps:true);
                EnterWorld();Speed(0);toastLife=0;
                world.Advance(72*World.Year);
                savedState=Storage.Hash(world);
                youthIds=Enumerable.Range(0,4).Select(i=>world.People.First(a=>
                    a.Age(world.Tick)<16&&world.Woman(a.Id)==(i%2==1)&&(a.Age(world.Tick)>=10)==(i>=2)).Id).ToArray();
                for(int i=1;i<=5000;i++){
                    bool female=i%2==0;
                    ProfileLook At(int a)=>ProfileLook.Choose(world.Seed,i,female,a);
                    var look=At(9);
                    if(At(0)!=look||At(10)!=(look with {Model=look.Model+10})||At(10)!=At(15)||!At(16).Adult||At(16).Robe!=look.Robe||At(16).Eyes!=look.Eyes||At(16).Hair!=look.Hair||At(16).Dye!=look.Dye||
                        !(female?"BD":"CP").Contains(look.Robe[0])||look.Model/5!=(female?1:0))
                        throw new Exception("age/sex mismatch "+look);
                }
                Expect(true,"5000 stable identities, sex pools and ages 0/9/10/15/16");
                // Compare to the four approved originals without changing any actor's appearance.
                ProfileLook[] previous=[new(2,"C018",1,3,8),new(5,"D082",2,2,9),new(11,"C019",3,1,7),new(17,"B073",0,0,12)];
                foreach(var look in previous){
                    using var img=profileArt.Get(look,large:true)!.DiffuseTexture.GetImage();
                    if(img.SavePng(Path.Combine(capture,"v20-"+look.Robe+".png"))!=Error.Ok)throw new IOException();
                }
                var seen=new HashSet<int>();
                ulong start=Time.GetTicksUsec();
                for(int id=1;id<500&&seen.Count<20;id++){
                    var look=ProfileLook.Choose(world.Seed,id,world.Woman(id),id%2==0?9:10);
                    if(!seen.Add(look.Model))continue;
                    if(profileArt.Get(look)?.GetSize()!=new Vector2(150,200)||
                        profileArt.Get(look,large:true)?.GetSize()!=new Vector2(543,724))throw new IOException(look.ToString());
                }
                Expect(seen.Count==20,"20 models, full images, thumbnails and cache eviction");
                GD.Print("YOUTH 20 cold compositions (ms) ",(Time.GetTicksUsec()-start)/1000);
                InspectYouth(0);
            }else if(step<=9){
                int i=(step-2)/2;
                if(step%2==0){
                    Expect(view==Page.Game&&selected==youthIds[i],"profile "+i);
                    Snapshot("profile-"+i);Click(1280,159);
                }else{
                    Expect(view==Page.Picture,"enlarge "+i);Snapshot("art-"+i);
                    if(i==0)Click(924,83);else Press(Key.Escape);
                    Expect(view==Page.Game&&selected==youthIds[i]&&following==selected,"return to profile "+i);
                    if(i<3)InspectYouth(i+1);
                }
            }else switch(step){
                case 10:Click(1181,ProfileTabsY+30);break;
                case 11:Expect(part==2,"relations tab");Click(1280,159);break;
                case 12:Expect(view==Page.Picture,"zoom from relations");Press(Key.Escape);break;
                case 13:Expect(view==Page.Game&&part==2,"preserve profile tab");Click(1050,204);break;
                case 14:Expect(view==Page.Temperament,"personality");Press(Key.Escape);break;
                case 15:Click(1150,248);break;
                case 16:Expect(view==Page.Sea,"mind");Press(Key.Escape);break;
                case 17:{
                    Expect(Storage.Hash(world)==savedState,"viewing consumes no simulation state");
                    var look=ProfileLook.For(world,world.Get(selected)!);
                    var before=world;Save("youth");Load("youth");
                    Expect(world!=before&&ProfileLook.For(world,world.Get(youthIds[3])!)==look,"same portrait after save and reload");
                    before.Advance(60);world.Advance(60);
                    Expect(Storage.Hash(world)==Storage.Hash(before),"same continuation");
                    var adult=world.People.First(a=>a.Age(world.Tick)>=16);
                    Expect(ProfileLook.For(world,adult).Adult,"adult gets matching grown model");
                    Select(adult.Id);toastLife=0;break;
                }
                case 18:Snapshot("adult");GD.Print("YOUTH COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("YOUTH FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void InspectYouth(int i){
        Select(youthIds[i]);pointer=new(1413,76);
        var p=world.Get(selected)!;
        GD.Print($"YOUTH seed={world.Seed} actor={p.Id} age={p.Age(world.Tick)} {ProfileLook.For(world,p)}");
    }
}
