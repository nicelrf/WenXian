using Godot;
using WenXian.Sim;
using static WenXian.Sim.Work;

namespace WenXian.Game;
public partial class Main {
    int familyChild,familyParent;
    void ReunionTest(){
        if(++captureFrame%6!=0)return;
        void Inspect(Actor p){
            Select(p.Id);ShowBonds();Speed(0);toastLife=0;pointer=new(610,260);
        }
        void PickNode(Work node){
            var pt=seaCorner+weave.Spot[(int)node];Click(pt.X,pt.Y);
        }
        try{
            switch(++probeStep){
                case 1:{
                    world=new World(418,240,rules,maps:[Region.Generate(418,0,96,96)]);
                    world.Advance(20*World.Year);
                    // Wait for both situations to arise naturally, then keep the world paused.
                    for(int i=0;i<60;i++){
                        var p=world.People.FirstOrDefault(a=>a.Appointment is {} d&&d.Peer==a.Beloved&&
                            world.Get(a.Beloved)?.Site!=a.Site&&a.Mind.Again[(int)Court]<=world.Tick);
                        var spouse=world.People.FirstOrDefault(a=>a.Family is {Mate:>0,SharedSite:>=0} k&&
                            world.Get(k.Mate) is {} b&&b.Site!=a.Site&&k.LastTogether+World.Year<world.Tick&&world.NextChild(k)<world.Tick);
                        if(p!=null&&spouse!=null){
                            familyParent=spouse.Id;EnterWorld();Speed(0);Inspect(p);savedState=Storage.Hash(world);
                            GD.Print($"REUNION tick={world.Tick} date={p.Id} household={familyParent}");
                            break;
                        }
                        world.Advance(World.Month);
                    }
                    Expect(familyParent!=0,"found a real appointment and separated couple");break;
                }
                case 2:Click(1181,407);break;
                case 3:Expect(bondTab==BondTab.Partner&&bondList!.Owner.Appointment!=null,"upcoming reunion");
                    Snapshot("date");Press(Key.N);break;
                case 4:PickNode(Court);break;
                case 5:Expect(seaPick==Court,"court choice");Snapshot("court");Press(Key.Escape);break;
                case 6:Inspect(world.Get(familyParent)!);break;
                case 7:Click(1181,407);break;
                case 8:Expect(bondTab==BondTab.Partner&&bondList!.LivingPartner,"shared home");
                    Snapshot("home");Press(Key.N);break;
                case 9:PickNode(Raise);break;
                case 10:Expect(seaPick==Raise,"family choice");Snapshot("apart");Press(Key.Escape);break;
                case 11:Expect(Storage.Hash(world)==savedState,"viewing a household does not advance its plans");
                    GD.Print("REUNION COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("REUNION FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void FamilyTest(){
        if(++captureFrame%6!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    world=new World(418,300,rules,maps:Enumerable.Range(0,3).Select(i=>Region.Generate(418,i,128,128)).ToArray(),linkMaps:true);
                    EnterWorld();Speed(0);toastLife=0;
                    world.Advance(72*World.Year);
                    var p=world.People.Where(p=>p.Child&&p.Xp>0&&p.Guardian!=0&&world.Get(p.Guardian)?.Moving==false)
                        .OrderByDescending(p=>world.Ancestors(p.Id,2).Length).First();
                    familyChild=p.Id;familyParent=p.Family!.Father;
                    Select(p.Id);pointer=new(1400,75);savedState=Storage.Hash(world);
                    GD.Print($"FAMILY child={p.Id} guardian={p.Guardian} father={familyParent} year={world.Tick/World.Year}");break;
                }
                case 2:Snapshot("child");Click(1182,ProfileTabsY+30);break;
                case 3:Expect(part==2,"relations tab");Snapshot("relations");Click(1208,474);break;
                case 4:Expect(part==6&&ancestry==0,"open family through relations");Snapshot("family");Click(1179,540);break;
                case 5:Expect(ancestry==2&&world.Ancestors(familyChild,2).Length>0,"both lines of ancestry");Snapshot("grandparents");Click(1243,400);break;
                case 6:Expect(Inspecting&&part==6&&ancestry==2,"no tuning shortcut in pedigree");break;
                case 7:Click(1004,542);break;
                case 8:Click(1351,584);break;
                case 9:Expect(selected==familyParent&&following==familyParent,"inspect a parent");Press(Key.N);break;
                case 10:{
                    var pt=seaCorner+weave.Spot[(int)Raise];Click(pt.X,pt.Y);break;
                }
                case 11:Expect(seaHover==Raise&&seaPick==Raise,"raise node hover and click");Snapshot("raise");Press(Key.Escape);break;
                case 12:Expect(Storage.Hash(world)==savedState,"family pages consume no simulation state");Press(Key.F,true);break;
                case 13:filter="幼年";ResetFields();break;
                case 14:Expect(view==Page.Roster&&cachedRows?.Count==world.People.Count(a=>a.Child),"roster shows all minors");Snapshot("roster");Click(387,274);break;
                case 15:Expect(world.Get(selected)?.Child==true,"pick child");Click(1370,ProfileTabsY+30);break;
                case 16:Expect(part==HeavenPart,"child actions");Snapshot("protection");Click(1100,518);probeStep=26;break;
                case 27:Expect(part==HeavenPart&&Inspecting,"child cannot open destinations");Click(1100,428);break;
                case 28:Expect(part==GrantPart,"child gifts");Snapshot("child-grants");Click(1328,742);break;
                case 29:Expect(Inspecting&&part==GrantPart,"no equipment route for child");Click(1330,406);break;
                case 30:Expect(part==HeavenPart,"return to child actions");Click(1180,343);probeStep=32;break;
                case 33:Click(1267,411);break;
                case 34:
                    Expect(Inspecting&&part==2&&bondTab==BondTab.School,"children can inspect school without choosing pupils");
                    Click(1271,343);break;
                case 35:Click(1290,839);break;
                case 36:Expect(Inspecting&&part==3&&Storage.Hash(world)==savedState,"no insight for children");Click(994,343);probeStep=30;break;
                case 31:Click(1020,841);break;
                case 32:
                    Expect(part==9&&world.Get(selected)?.Child==true,"child opens inventory");
                    // The material filter is interactive for children too. Only the
                    // top-right commands and the selected-item actions are adult controls.
                    Expect(!hits.Skip(terrainHitCount).Any(h=>h.r.Position.X>=1280&&
                        (h.r.Position.Y is >DetailY and <DetailY+60 or >774 and <826)),"no write, wear, recharge or study controls for child");
                    Snapshot("child-pouch");Press(Key.Escape);Press(Key.N);probeStep=16;break;
                case 17:Expect(Mind.Nodes.All(k=>seaPreview.Block(k)==Inhibit.Young),"no adult choices in child preview");Snapshot("young-mind");Press(Key.Escape);break;
                case 18:Expect(Storage.Hash(world)==savedState,"roster and previews preserve timeline");GD.Print("FAMILY COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("FAMILY FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
