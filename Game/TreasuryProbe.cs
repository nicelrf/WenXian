using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main {
    int treasuryFounder,treasuryBeforeBrew;
    void TreasuryTest(){
        if(++captureFrame%5!=0)return;
        void Input(int slot,string s){
            fields[slot].Text=s;
            fields[slot].EmitSignal(LineEdit.SignalName.TextChanged,s);
        }
        try{
            var p=world.Get(treasuryFounder==0?1:treasuryFounder)!;
            switch(++probeStep){
                case 1:
                    world=new World(418,0,rules,new(rules.Default){["buildMonths"]=1,["produceEffort"]=0,["visitors"]=0,["sectChance"]=0,["settle"]=0},
                        maps:[Region.Generate(418,0,96,96)]);
                    EnterWorld();Speed(0);toastLife=0;Press(Key.T);break;
                case 2:
                    Expect(view==Page.Treasury&&world.Sects.Count==0&&world.PillOffer==new Offer(250),"global shelf before first spawn");
                    Snapshot("public");Click(1045,140);break;
                case 3:Expect(ManagingSupply&&focusItem?.Key==World.PillKey,"treasury opens supply directly");Click(799,350);break;
                case 4:Expect(view==Page.Confirm&&world.PillOffer.Listed,"category waits for confirmation");Click(930,536);break;
                case 5:Expect(ManagingSupply&&!world.PillOffer.Listed&&world.ShelfOffer(focusItem!).Listed,"category pauses without delisting");toastLife=0;probeStep=200;break;
                case 201:Snapshot("paused");Click(799,350);break;
                case 202:Click(930,536);break;
                case 203:Expect(ManagingSupply&&world.PillOffer.Listed,"restore category");Click(989,688);probeStep=5;break;
                case 6:Click(1172,757);probeStep=100;break;
                case 101:Expect(view==Page.Confirm&&world.PillOffer.Listed,"delist waits for confirmation");Press(Key.Escape);break;
                case 102:Expect(ManagingSupply&&world.PillOffer.Listed,"cancel keeps listing");Click(1172,757);break;
                case 103:Click(930,536);break;
                case 104:Expect(ManagingSupply&&!world.PillOffer.Listed,"delist");Click(893,686);break;
                case 105:Click(990,633);break;
                case 106:Expect(used==3&&fields[2].Visible,"limited stock entry");Input(1,"345");Input(2,"7");toastLife=0;break;
                case 107:Snapshot("supply");Click(1172,757);break;
                case 108:Expect(view==Page.Confirm&&!world.PillOffer.Listed,"relist waits for confirmation");Click(930,536);probeStep=6;break;
                case 7:
                    Expect(world.PillOffer==new Offer(345,7),"limited stock and changed price");
                    toastLife=0;break;
                case 8:
                    Snapshot("limit");Press(Key.Escape);Expect(view==Page.Treasury&&!ManagingSupply,"supply returns to treasury");
                    Press(Key.Escape);p=SpawnForPanel(new BirthPlan{Name="顾清河",Roots=1});
                    p.Stones=595;world.Attune(p,Work.Meditate,1);Select(p.Id);Press(Key.T);break;
                case 9:
                    Expect(view==Page.Treasury&&fieldKeys.All(k=>k=="shopSearch"||k.StartsWith("gift-")),"no supply editing with actor selected");
                    Snapshot("treasury");Click(1032,742);break;
                case 10:
                    Expect(world.PillOffer.Remaining==6&&p.Refining&&p.Stones==250,"purchase reduces quota once");
                    world.Advance(5*World.Year);Press(Key.F5);savedState=Storage.Hash(world);Load("quick");Speed(0);
                    Select(1);toastLife=0;break;
                case 11:
                    Expect(savedState==Storage.Hash(world)&&p.Rank==1,"read back sale and foundation");
                    // The shop customer keeps the balance from the purchase. A separate
                    // cultivator funds the three founding buildings and the alchemy hall.
                    var field=world.Maps[0];
                    int clearing=Enumerable.Range(0,field.Cells.Length)
                        .Where(c=>c%field.Width>10&&c%field.Width<field.Width-10&&c/field.Width>10&&c/field.Width<field.Height-10)
                        .OrderByDescending(c=>field.DistanceSquared(c,world.Cell(p.Site)))
                        .First(c=>Enumerable.Range(-3,7).All(x=>Enumerable.Range(-3,7).All(y=>field.Cells[c+x+field.Width*y]==(byte)Ground.Grass)));
                    var founder=world.SpawnAt(0,clearing,new BirthPlan{Name="晏清和",Roots=1});
                    world.Promote(founder,true);founder.Stones=12000;founder.Until=world.Tick+2*World.Year;
                    treasuryFounder=founder.Id;Select(founder.Id);probeStep=300;break;
                case 301:Click(234,844);probeStep=11;break;
                case 12:
                    Expect(view==Page.Sects&&world.CanArrangeFounding(p),"sect entry from map");Click(920,118);break;
                case 13:
                    Expect(view==Page.Field&&foundingDetail!=null,"founding now starts with a public meeting");
                    var project=foundingDetail!;
                    for(int i=0;p.Moving&&i<World.Year;i++)world.Advance(1);
                    Expect(world.PackAssembly(project,p),"close fundraiser and cover personal balance");
                    for(int i=0;world.Leads(p)==null&&i<2*World.Year;i++){
                        if(p.Site==project.Site&&world.CompleteFund(project))break;
                        world.Advance(1);
                    }
                    Expect(world.Leads(p)!=null,"finish the project at its actual site");
                    p.Until=world.Tick+2*World.Year;
                    OpenSect(world.Leads(p)!);probeStep=312;break;
                case 313:
                    probeStep=13;
                    Expect(view==Page.Compound&&world.Leads(p) is {Pills:0} s&&!world.ForgePill(s),"no alchemy before construction");
                    var court=world.Leads(p)!;
                    Expect(world.MoveMaterial(court,p,5,true,10000),"fund construction from the founder's purse");
                    for(int i=0;i<World.Year&&!court.Has(Hall.Alchemy);i++)world.Advance(1);
                    Expect(court.Has(Hall.Alchemy),$"alchemy hall built on the current map {court.BuildWait} {court.SiteWork?.Phase} {p.Why}");
                    Click(885,200);break;
                case 14:
                    Expect(hallTab==4&&world.ForgeBlock(world.Leads(p)!)=="","alchemy room "+world.ForgeBlock(world.Leads(p)!));
                    treasuryBeforeBrew=p.Stones;Click(566,593);break;
                case 15:
                    Expect(world.Leads(p) is {Pills:1}&&world.PillOffer.Remaining==6&&p.Stones==treasuryBeforeBrew-world.I("pillCost"),"paid local workshop has independent stock");
                    toastLife=0;break;
                case 16:
                    Snapshot("sect");GD.Print("TREASURY COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("TREASURY FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
