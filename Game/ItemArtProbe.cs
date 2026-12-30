using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    Actor SpawnForPanel(BirthPlan? plan=null,int map=0){
        var m=world.Maps[map];
        int center=m.Width/2+m.Height/2*m.Width;
        return world.SpawnAt(map,m.FindLand(center),plan);
    }
    Pattern[] reviewWeapons=[];
    void ItemStockTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    var map=Region.Generate(315,0,192,192);
                    world=new World(761,0,rules,maps:[map]);
                    var p=SpawnForPanel(new BirthPlan{Name="沈长川",Roots=1,Type=6});
                    world.PlanPath(p,Discipline.Body);world.Promote(p,true);p.Stones=5000;
                    Expect(world.FoundSect(p)&&world.Awaken(p,true),"sect and book for the inventory panels");
                    var court=world.Leads(p)!;
                    Expect(world.MoveMaterial(court,p,5,true,3000),"deposit in the sect treasury");
                    p.Bag.Ore=17;p.Bag.Hide=6;court.Stock.Ore=33;court.Stock.Sheets=19;court.Stock.Ink=8;
                    world.Reindex();EnterWorld();Speed(0);Select(p.Id,true);OpenPouch();toastLife=0;
                    savedState=Storage.Hash(world);break;
                }
                case 2:
                    Expect(world.Get(selected)!.Bag.Ore==17&&World.SupplyNames.All(name=>PanelStamp.Find(name,out _)),"personal assets");
                    Snapshot("pouch");Press(Key.Escape);break;
                case 3:{
                    string name=world.Laws.First().Name;
                    Expect(PanelStamp.Find("抄本·"+name,out var icon)&&icon==PanelStamp.Book(name)&&
                        PanelStamp.Find("《"+name+"》",out var volume)&&volume==icon,"same book on all panels");
                    var court=world.Sects.Values.Single();
                    Expect(court.Stock.Ore==33,"sect assets");
                    OpenSect(court);AtHall(2);probeStep=4;break;
                }
                case 5:Snapshot("stock");AtHall(6);break;
                case 6:
                    Snapshot("accounts");Expect(Storage.Hash(world)==savedState,"viewing assets leaves holdings unchanged");
                    GD.Print("ITEM STOCKS COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("ITEM STOCKS FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void CheckIconSheet(int width){
        using var atlas=armArt.Sheet(width).DiffuseTexture.GetImage();
        int cols=width==0?7:16,count=width==0?14:reviewWeapons.Length;
        int w=width==0?80:width,h=w*5/4;
        var masks=new HashSet<string>();
        for(int i=0;i<count;i++){
            using var icon=atlas.GetRegion(new Rect2I(i%cols*w,i/cols*h,w,h));
            if(icon.GetUsedRect().Size.Y<12)throw new InvalidDataException("空图格 "+width+"/"+i);
            var rgba=icon.GetData();
            var mask=new byte[w*h];
            for(int j=0;j<mask.Length;j++)mask[j]=rgba[j*4+3]>115?(byte)1:(byte)0;
            if(!masks.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(mask))))
                throw new InvalidDataException("图标同形 "+width+"/"+i);
        }
        Expect(masks.Count==count,$"sheet {width} has {count} distinct alpha masks");
    }
    void ItemArtTest(){
        if(++captureFrame%4!=0)return;
        try{
            if(probeStep==0){
                reviewWeapons=Armory.All.Where(d=>d.Slot==BodySlot.Weapon).OrderBy(WeaponArt.Slot).ToArray();
                Expect(reviewWeapons.Select(WeaponArt.Slot).SequenceEqual(Enumerable.Range(0,148)),"148 weapons cover every atlas cell exactly once");
                foreach(int width in new[]{0,40,80,160})CheckIconSheet(width);
                var images=new HashSet<string>();
                foreach(var d in Armory.All){
                    if(!PanelStamp.Find(d.Name,out var stamp)||stamp!=PanelStamp.Wear(d.Slot,d))throw new Exception(d.Name);
                    if(d.Slot==BodySlot.Weapon)continue;
                    using var tile=new Image();
                    if(tile.LoadSvgFromString(new ItemDrawing(stamp).Svg())!=Error.Ok||tile.GetUsedRect().Size.X<20)
                        throw new Exception("不可见 "+d.Name);
                    if(!images.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(tile.GetData()))))
                        throw new Exception("穿戴图标重复 "+d.Name);
                }
                Expect(images.Count==1845,"1845 unique wearable icons rasterized by Godot");
                using(var silks=SilkSheet().DiffuseTexture.GetImage()){
                    for(int i=0;i<400;i++){
                        string name=World.RobeTitle(i%100+1);
                        if(!PanelStamp.Find(name,out var cloth)||cloth.Kind!=ItemKind.Costume||cloth.Number!=i%100)
                            throw new Exception(name);
                        using var tile=silks.GetRegion(new Rect2I(i%20*64,i/20*64,64,64));
                        if(tile.GetUsedRect().Size.X<20||
                           !images.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(tile.GetData()))))
                            throw new Exception("霓裳图格无效 "+i);
                    }
                }
                Expect(images.Count==2245,"100 costume designs in 4 cuts from the wardrobe");
                foreach(var t in world.Catalogue().Values)
                    if(t.Category!="功法抄本"&&!PanelStamp.Find(t.Name,out _))throw new Exception("宝阁 "+t.Name);
                foreach(var title in Formula.PlanNames.Concat(Medicine.Names).Concat(World.SupplyNames))
                    if(!PanelStamp.Find(title,out _))throw new Exception(title);
                for(int i=0;i<=Exchange.Pill;i++){
                    string name=Exchange.Label(i);
                    if(!PanelStamp.Find(name,out _))throw new Exception("交易行 "+name);
                }
                foreach(var law in world.Laws){
                    if(!PanelStamp.Find("抄本·"+law.Name,out var listing)||listing!=PanelStamp.Book(law.Name)||
                       !PanelStamp.Find("《"+law.Name+"》",out var volume)||volume!=listing)throw new Exception(law.Name);
                }
                Expect(true,$"{world.Catalogue().Count} shelf entries, all plans, medicines and supplies, {Exchange.Pill+1} regular exchange codes");
            }else{
                Snapshot("sheet-"+probeStep.ToString("00"));
                if(probeStep==17){GD.Print("ITEM ART COMPLETE");running=false;GetTree().Quit();return;}
            }
            probeStep++;QueueRedraw();
        }catch(Exception e){GD.PrintErr("ITEM ART FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void ItemArtSheet(){
        floor.Visible=false;Fill(0,0,1440,900,new Color("112f2d"));
        string title=probeStep switch{10=>"神话兵器",11=>"衣冠与配饰",12=>"法器与符箓",13=>"行囊与图谱",>=14=>"霓裳   /   "+"BDCP"[probeStep-14],_=>"九类兵器"};
        T(46,59,"问仙   /   "+title,29,gold,730,0,true);
        if(probeStep<=10){
            T(1390,57,"图鉴图标    ·    实机模型",18,silver,430,2);
            for(int i=0;i<16&&16*(probeStep-1)+i<reviewWeapons.Length;i++){
                var d=reviewWeapons[16*(probeStep-1)+i];
                int x=44+338*(i%4),y=84+200*(i/4);
                Fill(x,y,332,193,i%4%2==0?new Color("1c423d"):new Color("eee7ce"));
                T(x+18,y+34,d.Name,22,i%2==0?white:ink,198,0,true);
                T(x+18,y+61,Lore.Ranks[d.Rank]+" · "+Armory.Focuses[(int)d.Focus],15,i%2==0?silver:mute,150);
                PieceIcon(d.Slot,d,x+61,y+126,105);
                Sky.InspectWeapon(GetCanvasItem(),d,new(x+219,y+96),.17f,207,false);
            }
        }else{
            var titles=probeStep switch{
                11=>Enumerable.Range(1,9).SelectMany(k=>Enumerable.Range(0,10).Select(i=>Armory.Get(i%5,(BodySlot)k,(Affinity)(i%4),i).Name)),
                12=>Formula.All.Select(f=>f.Name),
                >=14=>Enumerable.Range(1,100).Select(World.RobeTitle),
                _=>Medicine.Names.Concat(World.SupplyNames).Concat(["筑基丹","渡云舟","青锋剑","灵石","补天石"])
                    .Concat(World.Manuscripts.Select(b=>b.Name)).Concat(Formula.PlanNames)
            };
            int n=0;
            foreach(string name in titles){
                int columns=probeStep==13?11:10;
                int step=probeStep>=14?80:88;
                int x=44+(1350/columns)*(n%columns),y=80+step*(n/columns);
                int width=1350/columns-4;
                Fill(x,y,width,step-3,n%2==0?new Color("20443e"):new Color("eee7ce"));
                if(!ItemIcon(name,x+width/2,y+step/2-13,step-30,cut:probeStep>=14?"BDCP"[probeStep-14]:'B'))throw new InvalidDataException(name);
                T(x+width/2,y+step-10,name,15,n%2==0?white:ink,width-2,1);
                n++;
            }
        }
    }
}
