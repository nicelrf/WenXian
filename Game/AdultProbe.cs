using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    int[] birthdayIds=[];
    ProfileLook beforeBirthday;
    // Contact sheets use the actual portrait cache and 150 x 200 profile viewport.
    void ProfileSheet(){
        if(captureFrame++!=0)return;
        try{
            void Sheet(string name,List<ProfileLook> looks,int columns){
                using var sheet=Image.CreateEmpty(columns*154,looks.Count/columns*204,false,Image.Format.Rgba8);
                sheet.Fill(new Color("cbd8c9"));
                for(int i=0;i<looks.Count;i++){
                    using var icon=profileArt.Get(looks[i])!.DiffuseTexture.GetImage();
                    if(icon.GetSize()!=new Vector2I(150,200))throw new Exception(looks[i].ToString());
                    sheet.BlendRect(icon,new Rect2I(0,0,150,200),new(i%columns*154+2,i/columns*204+2));
                }
                if(sheet.SavePng(Path.Combine(capture,name+".png"))!=Error.Ok)throw new IOException(name);
                GD.Print("PROFILE SHEET ",name," ",looks.Count);
            }
            var young=Enumerable.Range(1,500).Select(id=>ProfileLook.Choose(418,id,id%2==0,id%4<2?9:15))
                .DistinctBy(look=>look.Model).OrderBy(look=>look.Model).ToList();
            Expect(young.Count==20,"every childhood pose");
            Sheet("young",young,5);
            foreach(char t in "BDCP"){
                var grown=Enumerable.Range(1,100).Select(n=>new ProfileLook(20+"BDCP".IndexOf(t),$"{t}{n:000}",
                    n%5,n/5%5,n%13,ProfileLook.CompatibleStyle(t,n,n/5%5,n))).ToList();
                Sheet("grown-"+t,grown,10);
                var silver=Enumerable.Range(1,100).Select(n=>ProfileLook.CompatibleStyle(t,n,4,n)).ToArray();
                GD.Print("SILVER ",t," ",string.Join(",",silver));
            }
            GD.Print("SHEETS COMPLETE");running=false;GetTree().Quit();
        }catch(Exception e){GD.PrintErr("SHEETS FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void AdultTest(){
        if(++captureFrame%5!=0)return;
        try{
            int step=++probeStep;
            Actor Current()=>world.Get(selected)!;
            ProfileLook Look()=>ProfileLook.For(world,Current());
            void PickPerson(Actor p){
                Select(p.Id);pointer=new(1410,69);toastLife=0;
                GD.Print($"PROFILE seed={world.Seed} actor={selected} age={p.Age(world.Tick)} {Look()}");
            }
            if(step==1){
                world=new World(418,300,rules,maps:Enumerable.Range(0,3).Select(i=>Region.Generate(418,i,128,128)).ToArray(),linkMaps:true);
                EnterWorld();Speed(0);toastLife=0;
                world.Advance(72*World.Year);
                savedState=Storage.Hash(world);
                birthdayIds=world.People.Where(p=>p.Age(world.Tick) is >=10 and <16).GroupBy(p=>world.Woman(p.Id))
                    .Select(g=>g.OrderBy(p=>p.Born).First()).OrderBy(p=>p.Born).Select(p=>p.Id).ToArray();
                Expect(birthdayIds.Length==2,"both birthday fixtures");
            }
            if(step<=12){
                char type="BDCP"[(step-1)/3];
                switch((step-1)%3){
                    case 0:
                        PickPerson(world.People.First(p=>p.Age(world.Tick)>=16&&ProfileLook.For(world,p).Robe[0]==type));
                        break;
                    case 1:
                        Expect(Look().Adult&&Look().Style is >=1 and <=100&&Look().Robe[0]==type,"grown model "+type);
                        Snapshot("profile-"+type);Click(1280,159);break;
                    case 2:
                        Expect(view==Page.Picture,"full portrait "+type);Snapshot("art-"+type);Press(Key.Escape);
                        Expect(Inspecting&&selected==following,"selected person retained");break;
                }
            }else if(step==13){
                Expect(Storage.Hash(world)==savedState,"viewing all four adult types leaves the simulation untouched");
                PickPerson(world.People.Where(p=>p.Age(world.Tick)>=16).MaxBy(p=>p.Name.Length)!);
            }else if(step==14){
                Snapshot("long-name");
                Save("birthdays");
            }else if(step<=20){
                int id=birthdayIds[(step-15)/3];
                switch((step-15)%3){
                    case 0:
                        Load("birthdays");
                        var p=world.Get(id)!;
                        world.Advance(p.Born+16*World.Year-world.Tick-1);
                        PickPerson(p);beforeBirthday=Look();break;
                    case 1:
                        Expect(Current().Age(world.Tick)==15&&!Look().Adult,"last tick before birthday");
                        Snapshot("age15-"+id);
                        Save("at15");toastLife=0;world.Advance(1);break;
                    case 2:
                        var after=Look();
                        Expect(selected==id&&Current().Age(world.Tick)==16&&after.Adult&&after.Robe==beforeBirthday.Robe&&
                            after.Dye==beforeBirthday.Dye&&after.Hair==beforeBirthday.Hair&&after.Eyes==beforeBirthday.Eyes,
                            "same person switches in place on birthday without changing outfit, hair dye or eyes");
                        GD.Print($"BIRTHDAY {id} {beforeBirthday} -> {after}");
                        Snapshot("age16-"+id);
                        var ahead=world;
                        Load("at15");world.Advance(1);PickPerson(world.Get(id)!);
                        Expect(Look()==after,"same adult look through reload");
                        ahead.Advance(60);world.Advance(60);
                        Expect(Storage.Hash(ahead)==Storage.Hash(world),"identical simulation after birthday and reload");break;
                }
            }else{
                GD.Print("ADULTS COMPLETE");running=false;GetTree().Quit();
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ADULTS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
