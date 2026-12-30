using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main {
    const int controlN=128,controlCenter=64*controlN+64;
    void PrepareControlWorld(){
        const int n=controlN,m=controlCenter;
        var land=Enumerable.Repeat((byte)1,n*n).ToArray();
        var map=Region.Generate(418,0,n,n,pixels:land);
        var next=new World(418,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0,["duelForce"]=1},[map,Region.Generate(418,1,n,n,pixels:land)]);
        Actor Born(string name,int site,int rank){
            var a=next.SpawnAt(0,site,new BirthPlan{Name=name,Roots=1});
            if(rank!=0)next.PlanPath(a,Discipline.Body);
            for(int i=0;i<rank;i++)next.Promote(a,true);
            a.Until=World.Year*4;a.Stones=2800;
            return a;
        }
        var hero=Born("柳长风",m,2);var peer=Born("温照月",m,1);
        foreach(var (name,cell) in new[]{("余海",m-30),("楚羡",m+30),("宁溪",m+29*n)}){
            var p=Born(name,cell,1);
            Expect(next.FoundSect(p),"found "+name);
        }
        Expect(next.Pact(next.CourtById(1)!,next.CourtById(2)!,true)&&
            next.Pact(next.CourtById(1)!,next.CourtById(3)!,true)&&next.LeaveLeague(next.CourtById(1)!),"three-court history");
        next.Die(next.Get(next.CourtById(2)!.Leader)!,"寿元已尽");
        Expect(next.SeedHistoricalArt(hero),"practice manual");
        hero.X=hero.FromX=hero.ToX=-32;peer.X=peer.FromX=peer.ToX=32;
        hero.Mood=12;next.Reindex();
        world=next;seed=418;EnterWorld();Speed(0);Select(hero.Id,true);zoom=2.6f;toastLife=0;
    }
    void ControlProbe(){
        if(++captureFrame%5!=0)return;
        try{
            int step=++probeStep;
            if(step==1){PrepareControlWorld();return;}
            var hero=world.Get(1)!;
            if(step is >=5 and <=8){
                Expect(view==Page.Divine&&divinePage==step-5,"divine section "+divinePage);
                Snapshot("edit-"+divinePage);
                if(step<8)Click(293+(step-4)*284,181);else {Click(293,181);probeStep=12;}
                return;
            }
            switch(step){
                case 2:Click(1360,339);break;
                case 3:Expect(part==HeavenPart,"access heaven tab");Snapshot("heaven");Click(1080,560);probeStep=40;break;
                case 41:Expect(view==Page.Places&&sub==1&&browse==world.Area[hero.Site],"second row opens destinations directly");Snapshot("guide");Press(Key.Escape);probeStep=49;break;
                case 50:Expect(Inspecting&&part==HeavenPart,"back from destinations");Click(1080,427);break;
                case 51:Expect(part==GrantPart,"open gifts");Snapshot("gifts");Click(1180,801);probeStep=41;break;
                case 42:Expect(view==Page.Treasury&&shelf.Length==World.Manuscripts.Length&&shelf.All(t=>t.Category=="秘籍"),"manual shelf");Press(Key.Escape);break;
                case 43:Expect(Inspecting&&part==GrantPart,"return to gifts");Click(1332,407);break;
                case 44:Expect(part==HeavenPart,"return to heaven menu");Click(1030,831);probeStep=3;break;
                case 4:Expect(view==Page.Divine,"open editor from person");break;
                case 13:
                    Expect(divinePage==0,"returned to vital page");
                    fields[0].Text="柳云舟";fields[0].EmitSignal(LineEdit.SignalName.TextChanged,fields[0].Text);break;
                case 14:Click(1216,727);probeStep=44;break;
                case 45:Expect(view==Page.Divine&&divineDirty&&hero.Name=="柳长风","unsaved edits block lifespan action");
                    Click(1216,809);probeStep=14;break;
                case 15:Expect(view==Page.Confirm,"review edits");Click(940,538);break;
                case 16:Expect(hero.Name=="柳云舟"&&divineSuccess,"name changed");Press(Key.Escape);break;
                case 17:Expect(view==Page.Game&&part==HeavenPart,"leave editor");Click(1290,832);break;
                case 18:
                    Expect(world.IsPossessed(hero)&&speed==1&&hero.Mood==12,"possess from paused map");
                    Press(Key.Key0);toastLife=0;break;
                case 19:Snapshot("control");Press(Key.F10);probeStep=45;break;
                case 46:Click(1360,339);break;
                case 47:Snapshot("possessed-heaven");Click(1080,423);break;
                case 48:Expect(part==GrantPart,"grants while possessed");Press(Key.Escape);break;
                case 49:Expect(Inspecting&&part==HeavenPart&&world.IsPossessed(hero),"back keeps possessed sheet");
                    Click(1180,775);probeStep=19;break;
                case 20:Expect(view==Page.Possession,"open orders");Snapshot("orders");Click(549,279);break;
                case 21:
                    Expect(view==Page.Game&&hero.Act==Work.Meditate,"manual cultivation");
                    world.Advance(20);Expect(hero.Voice==null&&hero.Mood==12,"hold mood and voice");
                    Press(Key.Z);break;
                case 22:{
                    var pos=CellScreen(world.Maps[0],controlCenter+2);
                    foreach(bool pressed in new[]{true,false})
                        GetViewport().PushInput(new InputEventMouseButton{Position=pos,GlobalPosition=pos,ButtonIndex=MouseButton.Right,Pressed=pressed},true);
                    break;
                }
                case 23:
                    Expect(hero.Moving,"right-click travel");
                    Press(Key.F5);savedState=Storage.Hash(world);break;
                case 24:world.Advance(15);Load("quick");break;
                case 25:
                    Expect(world.IsPossessed(hero)&&hero.Moving&&Storage.Hash(world)==savedState&&following==1&&speed==0,"restore moving hero without advancing");
                    for(int i=0;i<1200&&hero.Moving;i++)world.Advance(1);
                    Expect(!hero.Moving&&world.Cell(hero.Site)==controlCenter+2,"arrive at chosen point");
                    Select(2);break;
                case 26:
                    Expect(world.IsPossessed(hero)&&selected==2,"inspection is independent");
                    Press(Key.J);break;
                case 27:Expect(visitId==2&&sub==1,"visit selected actor");Snapshot("social");Click(1147,225);break;
                case 28:
                    Expect(hero.Moving,"visit another person");
                    for(int i=0;i<1200&&hero.Moving;i++)world.Advance(1);
                    Expect(hero.Site==world.Get(2)!.Site,"arrive near peer");
                    Press(Key.J);break;
                case 29:Click(701,665);break;
                case 30:
                    Expect(hero.Encounter?.Live!=null,"player chooses sparring "+toast);
                    toastLife=0;break;
                case 31:{
                    Snapshot("combat");
                    var body=hero.Encounter!.Live!.A;
                    var v=BodyScreen(hero,body)+new V(122,12);Click(v.X,v.Y);
                    Expect(body.Orders?.Strike==null&&Marked(hero)==null,"点击战场空地仅清除目标");
                    Press((Key)((int)Key.Key0+world.ControlSlot(world.ControlAttacks()[0])));break;
                }
                case 32:
                    var fighter=hero.Encounter!.Live!.A;
                    Expect(fighter.Orders is {Strike:not null,Untargeted:true},"交锋中主动取消目标仍可空放");
                    int wait=(int)Math.Clamp(fighter.Ready-world.Tick+1,1,30);
                    world.Advance(wait);
                    Expect(fighter.Cast!=null||fighter.Casts>0,"attack from pointer after initial recovery "+toast);
                    Save("battle");savedState=Storage.Hash(world);Load("battle");break;
                case 33:
                    Expect(Storage.Hash(world)==savedState&&world.PossessedId==1,"mid-attack round trip");
                    Press(Key.F);break;
                case 34:
                    Expect(world.PossessedId==0&&hero.Mood==12&&speed==1,"release to autonomous life");
                    pausedAt=world.Tick;Speed(5);Press(Key.F);
                    Expect(world.IsPossessed(hero)&&speed==1,"take over at 5x returns to 1x");break;
                case 35:
                    Expect(world.PossessedId==1&&world.Tick>=pausedAt&&speed==1&&hero.Mood==12,"retains control at 1x");
                    Speed(0);Press(Key.F);OpenDynasty(2,2);break;
                case 36:
                    Expect(courtTimeline!=null&&courtTimeline.Any(e=>e.Category=="退盟")&&courtTimeline.Any(e=>e.Category=="盟主"),"former court retains alliance history");
                    Snapshot("former");Press(Key.Escape);break;
                case 37:
                    FocusControl(hero);Press(Key.F);world.Star(hero);
                    world.Die(hero,"寿元已尽");CheckSelection();
                    Expect(world.PossessedId==0&&world.Books.Count(b=>b.Id==1)==1,"death ends possession once");break;
                default:
                    GD.Print("M56 UI PASS");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("M56 UI FAILED ",e);running=false;GetTree().Quit(1);}
    }
}
