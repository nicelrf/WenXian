using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    void WardrobeTest(){
        if(++captureFrame%5!=0)return;
        try{
            Actor Person()=>world.Get(selected)!;
            switch(++probeStep){
                case 1:
                    world=new World(418,8,rules,maps:[Region.Generate(418,0,128,128)]);
                    EnterWorld();Speed(0);zoom=4;Select(1);Person().Stones=398;
                    savedState=Storage.Hash(world);toastLife=0;break;
                case 2:Snapshot("01-birth");Press(Key.T);break;
                case 3:Click(539,97);break;
                case 4:
                    Expect(view==Page.Treasury&&shelf.Length==100&&world.PurchaseBlock(Person(),shelf[0].Key).Contains("还缺 1")&&
                        Storage.Hash(world)==savedState,"one stone short, previews are free");
                    Person().Stones=399;savedState=Storage.Hash(world);Click(655,746);break;
                case 5:Expect(index==1&&focusItem==shelf[treasuryGrid.Capacity],"next page");Click(450,746);probeStep=100;break;
                case 101:Expect(index==0,"first page");ClickTreasurySlot(12);probeStep=5;break;
                case 6:Expect(focusItem?.Key==World.RobeKey(13),"preview thirteenth garment");Click(1003,775);break;
                case 7:
                    Expect(silkDye==2&&Storage.Hash(world)==savedState,"previewing garment and dye is free");
                    Snapshot("03-fitting");Click(1175,661);break;
                case 8:
                    Expect(Person().Stones==0&&Person().WornRobe==13&&Person().RobeDye==2&&
                        Person().Robes?.Count==1&&ProfileLook.For(world,Person()).Daily==-1,"buy and wear");
                    toastLife=0;Press(Key.Escape);probeStep=30;break;
                case 31:Click(1335,841);probeStep=8;break;
                case 9:
                    Expect(view==Page.Wardrobe&&robeChoice==13,"paid outfit in wardrobe");
                    Snapshot("04-owned");Click(652,201);break;
                case 10:Click(1177,792);break;
                case 11:
                    Expect(Person().WornRobe==0&&Person().Stones==0,"return to birth outfit");
                    Click(811,208);break;
                case 12:Click(713,661);break;
                case 13:Click(1188,792);break;
                case 14:
                    Expect(Person().WornRobe==13&&Person().RobeDye==0&&Person().Stones==0,"wear another dye free");
                    Press(Key.Escape);break;
                case 15:
                    Expect(Inspecting&&selected==1,"back to same person");
                    Snapshot("05-changed");Save("silk");savedState=Storage.Hash(world);Load("silk");Select(1);toastLife=0;break;
                case 16:
                    Expect(Person().WornRobe==13&&Storage.Hash(world)==savedState,"load paid robe in game");
                    Click(1280,159);break;
                case 17:Expect(view==Page.Picture,"zoom after loading");Snapshot("06-silk");Click(800,79);break;
                case 18:Expect(view==Page.Wardrobe,"zoom to gallery");Press(Key.Escape);break;
                case 19:
                    Expect(view==Page.Picture,"return to zoom");
                    Press(Key.Escape);zoom=4;break;
                case 20:
                    Snapshot("07-map-silk");
                    Expect(mapWardrobe!=null&&MapWardrobe.Panel(world.OutfitOf(Person()))==108,"map uses the paid B013 fabric");
                    Expect(world.WearRobe(Person(),0),"restore plain clothes");break;
                case 21:
                    Snapshot("08-map-plain");
                    Expect(MapWardrobe.Panel(world.OutfitOf(Person()))<4,"map uses the free plain fabric");
                    world.Promote(Person(),true);
                    // The earlier purchase intentionally spent the entire purse.
                    Person().Stones=1000;
                    Person().Act=Work.Rest;
                    Expect(world.FoundSect(Person()),"join a new school");break;
                case 22:
                    Snapshot("09-map-uniform");
                    Expect(MapWardrobe.Panel(world.OutfitOf(Person())) is >=4 and <48,"map uses school pattern and dye");
                    GD.Print("WARDROBE COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("WARDROBE FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void DailySheet(){
        if(++captureFrame!=1)return;
        try{
            using var samples=Image.CreateEmpty(8*154,12*204,false,Image.Format.Rgba8);
            using var necks=Image.CreateEmpty(5*246,4*208,false,Image.Format.Rgba8);
            samples.Fill(new Color("dce7d7"));necks.Fill(new Color("dce7d7"));
            int count=0;
            for(int k=0;k<28;k++){
                int model=Math.Min(23,k<24?k:k-4);
                char t=model>=20?"BDCP"[model-20]:model/5%2==0?'C':'B';
                int row=model<20?model/5+4:k<24?model-20:k-16;
                for(int j=0;j<8;j++){
                    int tones=j<4&&(k>=20&&k<24||k<20&&k%5==0)?11:1;
                    for(int d=0;d<tones;d++){
                        var look=new ProfileLook(model,t+"000",d,4,1,model>=20?ProfileLook.CompatibleStyle(t,0,4,11):0,k>=24,j);
                        var tex=profileArt.Get(look)??throw new IOException(look.ToString());
                        count++;
                        if(d!=0)continue;
                        if(k>=20||k%5==0){
                            using var icon=tex.DiffuseTexture.GetImage();
                            samples.BlendRect(icon,new Rect2I(0,0,150,200),new(j*154+2,row*204+2));
                        }
                        if(k<20&&j==0){
                            using var full=profileArt.Get(look,true)!.DiffuseTexture.GetImage();
                            necks.BlendRect(full,new Rect2I(177,167,246,208),new(k%5*246,k/5*208));
                        }
                    }
                }
            }
            Expect(count==544,"all 384 daily layers, 20 youth poses, adults and elders");
            if(samples.SavePng(Path.Combine(capture,"daily.png"))!=Error.Ok||
               necks.SavePng(Path.Combine(capture,"necks.png"))!=Error.Ok)throw new IOException();
            GD.Print("DAILY COMPLETE");running=false;GetTree().Quit();
        }catch(Exception e){GD.PrintErr("DAILY FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
