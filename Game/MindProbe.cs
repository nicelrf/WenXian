using Godot;
using WenXian.Sim;
using static WenXian.Sim.Work;
namespace WenXian.Game;
public partial class Main {
    void CheckMindLayout(){
        var check=new MindWeave();
        var area=new Rect2(Vector2.Zero,new Vector2(MindWeave.Width,MindWeave.Height));
        foreach(var a in world.People){
            check.PositionNodes(a,world.Seed);
            foreach(var k in Mind.Nodes){
                var box=SeaBounds(check.Spot[(int)k]);
                if(!area.Encloses(box)||Mind.Nodes.Any(o=>k!=o&&box.Intersects(SeaBounds(check.Spot[(int)o]))))
                    throw new Exception($"Mind layout id={a.Id}, type={a.Type}, node={k}");
            }
        }
        Expect(MindInputs.All(r=>r.Length<=4),"all incoming influences fit the scroll");
        Expect(MindInputs.Sum(r=>r.Length)==Mind.Links.Length,"all links represented in the source list");
        GD.Print($"LAYOUT actors={world.People.Count} types={world.People.Select(p=>p.Type).Distinct().Count()} nodes={Mind.Nodes.Length}");
    }
    void MindTest(){
        if(++captureFrame%5!=0)return;
        void Node(Work k){var v=seaCorner+weave.Spot[(int)k];Click(v.X,v.Y);}
        void Hover(Work k,int dy=0){
            var v=k==Rest?seaCorner+new Vector2(5,5):seaCorner+weave.Spot[(int)k];
            v.Y+=dy;
            GetViewport().PushInput(new InputEventMouseMotion{Position=v,GlobalPosition=v},true);
        }
        try{
            var a=world.Get(selected);
            switch(++probeStep){
                case 1:{
                    world=new World(418,300,rules,maps:Enumerable.Range(0,3).Select(i=>Region.Generate(418,i,128,128)).ToArray(),linkMaps:true);
                    EnterWorld();Speed(0);toastLife=0;world.Advance(World.Year*36);CheckMindLayout();
                    a=world.People.Where(p=>p.Act==Meditate).OrderByDescending(p=>p.Trips).First();
                    Select(a.Id);savedState=Storage.Hash(world);GD.Print("NATURAL id ",a.Id," ",a.Name," ",a.Type," ",a.Rank);break;
                }
                case 2:Snapshot("entry");Click(1150,248);break;
                case 3:Expect(view==Page.Sea,"direct mind entry");pointer=new(125,105);break;
                case 4:{
                    Expect(seaHover==Rest,"no tooltip until hovering");
                    foreach(var k in Mind.Nodes){
                        var bounds=SeaBounds(seaCorner+weave.Spot[(int)k]);
                        Expect(new Rect2(seaCorner,new Vector2(MindWeave.Width,MindWeave.Height)).Encloses(bounds)&&
                            !Mind.Nodes.Any(other=>other!=k&&bounds.Intersects(SeaBounds(seaCorner+weave.Spot[(int)other]))),
                            "separate node and label hit area "+k);
                    }
                    Snapshot("mind");Node(Wander);break;
                }
                case 5:{
                    Expect(seaPick==Wander&&seaHover==Wander,"actual neuron hit");
                    Expect(weave.Paths.All(path=>path.All(p=>p.X>=0&&p.Y>=0&&p.X<MindWeave.Width&&p.Y<MindWeave.Height)),"paths inside network");
                    Snapshot("wander");Hover(Meditate);break;
                }
                case 6:{
                    Expect(seaHover==Meditate&&seaPick==Wander,"preview leaves pinned explanation alone");
                    var mouse=new Vector2(1040,451);
                    GetViewport().PushInput(new InputEventMouseMotion{Position=mouse,GlobalPosition=mouse},true);
                    break;
                }
                case 7:{
                    Expect(seaHover==Rest&&seaPick==Wander,"source row keeps selection");
                    Snapshot("source");Click(1040,451);break;
                }
                case 8:{
                    int link=MindInputs[(int)Wander].OrderByDescending(n=>seaPreview.Flow[n]).First();
                    Expect(seaPick==Mind.Links[link].From,"follow largest signed contribution by magnitude");
                    Click(seaCorner.X+5,seaCorner.Y+5);break;
                }
                case 9:Expect(seaPick==Rest&&seaHover==Rest&&Storage.Hash(world)==savedState,"blank click restores live follow without changes");Click(779,62);break;
                case 10:Expect(seaPast==1,"history opens after follow");Hover(Rest);break;
                case 11:Expect(seaPast==1,"second most recent decision");Snapshot("past");Hover(a!.Mind.Recent[1].Choice);break;
                case 12:Expect(seaHover==a!.Mind.Recent[1].Choice&&seaPast==1,"historical hover follows viewed frame");Snapshot("past-hover");Click(955,62);break;
                case 13:Expect(seaPast==-1&&Storage.Hash(world)==savedState,"mind history read-only");Node(Stroll);break;
                case 14:Click(1300,711);break;
                case 15:Expect(a!.Mind.Bias[(int)Stroll]==2,"inhibit only this actor");Click(1080,799);break;
                case 16:Expect(view==Page.Sea&&seaPick==Stroll,"no node tuning shortcut");Snapshot("stroll");Click(1210,65);break;
                case 17:Expect(view==Page.Sea&&seaPick==Stroll,"no global tuning shortcut in mind header");Click(1184,711);break;
                case 18:Expect(a!.Mind.Bias[(int)Stroll]==1,"raise priority");Click(1030,710);break;
                case 19:Expect(savedState==Storage.Hash(world),"restore unmodified mind");pausedAt=world.Tick;Press(Key.Space);break;
                case 20:Expect(world.Tick>pausedAt&&seaRunning,"live world runs on request");Press(Key.Space);pausedAt=world.Tick;break;
                case 21:Expect(world.Tick==pausedAt&&!seaRunning,"pause in mind");Press(Key.Escape);break;
                case 22:Expect(Inspecting&&speed==0&&floor.Visible,"restore map and previous game speed");Click(1050,204);break;
                case 23:Expect(view==Page.Temperament,"open personality");Click(755,122);break;
                case 24:Expect(view==Page.Sea,"enter from temperament");Press(Key.Escape);break;
                case 25:Expect(view==Page.Temperament,"back to temperament");Press(Key.Escape);break;
                case 26:{
                    var elder=world.People.First(p=>p.Id!=selected&&p.Act==Talk&&p.Rank==0);
                    for(int i=0;i<3;i++)world.Promote(elder,true);
                    Select(elder.Id);GD.Print("PROMOTED id ",elder.Id," ",elder.Name," ",elder.Type," ",elder.Rank);
                    toastLife=0;Press(Key.N);break;
                }
                case 27:Expect(view==Page.Sea,"N hotkey");Snapshot("elder");Press(Key.N);break;
                case 28:{
                    var land=Region.Generate(714,0,128,128);
                    world=new World(714,0,rules,new(rules.Default){["risk"]=100,["heal"]=12},maps:[land]);
                    EnterWorld();Speed(0);toastLife=0;
                    int home=Enumerable.Range(0,land.Cells.Length).First(c=>c%128 is >24 and <96&&c/128>32&&Enumerable.Range(c,5).All(land.Land));
                    var master=world.SpawnAt(0,home);
                    var pupil=world.SpawnAt(0,home,new BirthPlan{NatureIds=[1,6,20]});
                    world.Apprentice(master,pupil,true);pupil.Until=10000;
                    world.Attune(master,Plea,1);
                    Expect(world.Send(master,world.Locate(0,home+4),false),"departure on continuous generated land");
                    world.Advance(master.Until-world.Tick);
                    var request=master.Mind.Request??throw new Exception($"expected request after injury: {master.Act} / {master.Why}, {master.Site} / {pupil.Site}, {pupil.Act}");
                    world.Advance(request.Delivered-world.Tick);
                    Expect(master.Act==Heal&&pupil.Act==Aid,"rescue decision after real injury");
                    Select(pupil.Id);Press(Key.N);break;
                }
                case 29:Expect(seaHover==Rest,"active aid has no permanent tooltip");Snapshot("aid");savedState=Storage.Hash(world);Hover(Aid);break;
                case 30:Expect(seaHover==Aid&&seaPick==Rest,"hover active aid without selection");Snapshot("aid-hover");Hover(Aid,36);break;
                case 31:Expect(seaHover==Aid&&seaPick==Rest,"hover includes node name");Hover(Visit);break;
                case 32:Expect(seaHover==Visit&&seaPick==Rest,"inspect another node without changing selection");Snapshot("visit-hover");Hover(Rest);break;
                case 33:Expect(seaHover==Rest&&Storage.Hash(world)==savedState,"leaving hides tooltip without simulation changes");Snapshot("aid-leave");Press(Key.Escape);break;
                case 34:world.Advance(a!.Until-world.Tick);Expect(world.Get(1)!.Mind.Tended,"aid reaches teacher");Press(Key.N);break;
                case 35:Snapshot("care");Press(Key.Escape);break;
                case 36:world.Advance(World.Month);Press(Key.N);break;
                case 37:Node(Aid);break;
                case 38:Expect(seaPreview.Block(Aid)==Inhibit.Cooling&&seaHover==Aid,"real recovery timer on hover");Snapshot("cooldown");Hover(Rest);break;
                case 39:Expect(seaPick==Aid&&seaHover==Rest,"click retains detail but never pins tooltip");Snapshot("cooldown-leave");Node(Hoard);break;
                case 40:Expect(seaPick==Hoard&&seaHover==Hoard,"select hoarding");Click(1300,711);break;
                case 41:Expect(a!.Mind.Bias[(int)Hoard]==2,"mute hoarding");Click(1030,710);break;
                case 42:Node(Revenge);break;
                case 43:Expect(seaPick==Revenge,"select revenge");Click(1080,799);break;
                case 44:Expect(view==Page.Sea&&seaPick==Revenge,"no revenge tuning shortcut");Snapshot("revenge-node");break;
                case 45:Hover(Reconcile,36);break;
                case 46:Expect(seaHover==Reconcile,"reconcile name hover");Hover(Rest);break;
                case 47:Expect(seaHover==Rest,"reconcile tooltip hides");Node(Share);break;
                case 48:Expect(seaPick==Share,"select sharing");Snapshot("share");GD.Print("MIND COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("MIND FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
