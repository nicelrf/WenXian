using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    // --scenario=elders uses its own capture directory and never opens player saves.
    static readonly int[] elderActors=[1,8,2,6];
    ProfileLook youngerLook;

    void ElderTest(){
        if(++captureFrame%5!=0)return;
        try{
            int step=probeStep++;
            if(step==0){
                // Hold lifespan at 100 years. Equipment found or forged over the
                // 54-year run may otherwise move the boundary by several years.
                var config=new Dictionary<string,double>(rules.Default){
                    ["life0"]=100,["heavenLife"]=0,["annual"]=5,["findWear"]=0,["forgeWear"]=0
                };
                world=new World(418,8,rules,config,maps:[Region.Generate(418,0,128,128)]);
                EnterWorld();Speed(0);toastLife=0;
                world.Advance((70-16)*World.Year-1);
                Save("threshold");toastLife=0;
                foreach(int years in new[]{25,99,100,150,250,1000}){
                    long total=years*World.Year;
                    var actor=new Actor{Id=1,Born=world.Tick-total*7/10};
                    actor.End=actor.Born+total;
                    bool Elder()=>ProfileLook.For(world,actor).Elder;
                    if(!Elder())throw new Exception("missed threshold "+years);
                    actor.End++;
                    if(Elder())throw new Exception("premature threshold "+years);
                    actor.End-=2;
                    if(!Elder())throw new Exception("late threshold "+years);
                }
                var child=new Actor{Id=1,Born=world.Tick-15*World.Year,End=world.Tick+World.Year};
                Expect(!ProfileLook.For(world,child).Elder,"minors keep their own model");
                Expect(true,"below, at and above 30% for six lifespan lengths");
                ElderEyes();
            }
            if(step<24){
                int id=elderActors[step/6];
                char t="BDCP"[step/6];
                Actor Person()=>world.Get(id)!;
                ProfileLook Look()=>ProfileLook.For(world,Person());
                int MapStage()=>MapWardrobe.Stage(Person().Age(world.Tick),Person().LifeShare(world.Tick)>=.70);
                switch(step%6){
                    case 0:
                        if(step>0)Load("threshold");
                        Select(id);zoom=4;pointer=new(1414,70);toastLife=0;
                        youngerLook=Look();savedState=Storage.Hash(world);
                        Expect(youngerLook.Adult&&!youngerLook.Elder&&MapStage()==2&&youngerLook.Robe[0]==t&&
                            (Person().End-world.Tick)*10>(Person().End-Person().Born)*3,"adult one tick before boundary "+t);
                        GD.Print($"ELDER seed={world.Seed} actor={id} {youngerLook}");break;
                    case 1:Snapshot("before-"+t);Click(1280,159);break;
                    case 2:
                        Expect(view==Page.Picture,"adult zoom "+t);
                        Snapshot("before-large-"+t);Press(Key.Escape);
                        Expect(Storage.Hash(world)==savedState,"same state after opening portrait "+t);
                        world.Advance(1);break;
                    case 3:
                        Expect(selected==id&&following==id&&MapStage()==3&&Look()==(youngerLook with {Elder=true})&&
                            (Person().End-world.Tick)*10==(Person().End-Person().Born)*3,"exactly 30% while still selected "+t);
                        Snapshot("elder-"+t);Click(1280,159);break;
                    case 4:
                        Expect(view==Page.Picture,"elder zoom "+t);
                        Snapshot("elder-large-"+t);Press(Key.Escape);
                        world.Advance(1);
                        Expect(Look().Elder,"still aged one tick past threshold "+t);
                        var aged=Look();var control=world;
                        Save("aged");Load("aged");
                        Expect(control!=world&&Look()==aged,"elder survives reload "+t);
                        control.Advance(5);world.Advance(5);
                        Expect(Storage.Hash(control)==Storage.Hash(world),"matching continuation "+t);
                        Select(id);world.Promote(Person(),true);toastLife=0;break;
                    case 5:
                        Expect(selected==id&&Look()==youngerLook&&MapStage()==2&&Person().LifeShare(world.Tick)<.7,"rejuvenation after promotion "+t);
                        Snapshot("renewed-"+t);break;
                }
            }else{
                GD.Print("ELDERS COMPLETE");running=false;GetTree().Quit();
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ELDERS FAILED ",e);running=false;GetTree().Quit(2);}
    }

    void ElderEyes(){
        using var sheet=Image.CreateEmpty(13*154,4*204,false,Image.Format.Rgba8);
        sheet.Fill(new Color("cbd8c9"));
        int[] styles=[90,68,77,66];
        for(int i=0;i<4;i++)for(int eye=0;eye<13;eye++){
            string robe=$"{"BDCP"[i]}{styles[i]:000}";
            var look=new ProfileLook(20+i,robe,0,0,eye,styles[i],true);
            using var icon=profileArt.Get(look)!.DiffuseTexture.GetImage();
            if(icon.GetSize()!=new Vector2I(150,200))throw new InvalidDataException(robe);
            sheet.BlendRect(icon,new Rect2I(0,0,150,200),new(eye*154+2,i*204+2));
        }
        Expect(sheet.SavePng(Path.Combine(capture,"eyes.png"))==Error.Ok,"52 elderly heads and four matching robes");
    }
}
