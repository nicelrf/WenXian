using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    int hikeId,goalCell,nextSword,heartSearchId;
    void ShiftClick(V point){
        foreach(bool down in new[]{true,false})
            GetViewport().PushInput(new InputEventMouseButton{Position=point,GlobalPosition=point,ShiftPressed=true,
                ButtonIndex=MouseButton.Left,Pressed=down,ButtonMask=down?MouseButtonMask.Left:0},true);
    }
    void HeartTest(){
        if(++captureFrame%5!=0)return;
        try{
            switch(++probeStep){
                case 1:{
                    world=new World(418,300,rules,maps:Enumerable.Range(0,3).Select(i=>Region.Generate(418,i,128,128)).ToArray(),linkMaps:true);
                    EnterWorld();Speed(0);toastLife=0;
                    world.Advance(World.Year*36);
                    var rich=world.People.Where(a=>!a.Moving).OrderByDescending(a=>a.History.Count(e=>e.Type==Deed.Tempered)).First();
                    Expect(rich.OriginTrait is "他乡客" or "天道诞生" or ""&&rich.NatureKeys.Length is >=1 and <=3,"only origin attributes and one to three dispositions");
                    var changed=rich.History.Last(e=>e.Change?.To!=null).Change!;
                    heartSearchId=changed.To!.Value;
                    Expect(rich.NatureKeys.Contains(heartSearchId)&&world.NatureSource(rich,heartSearchId).Contains(changed.Cause),
                        "the most recently acquired disposition shows the recorded cause");
                    Select(rich.Id);savedState=Storage.Hash(world);
                    GD.Print("seed 418 / year 37 / traits ",rich.Id," ",rich.Name);
                    break;
                }
                case 2:Snapshot("profile");Click(1050,204);break;
                case 3:Expect(view==Page.Temperament,"trait details");Snapshot("traits");
                    pointer=new V(757,582);probeStep=27;break;
                case 28:{
                    if(!hintLayer.Visible&&Time.GetTicksMsec()-hintSince<1500){probeStep--;break;}
                    var p=world.Get(selected)!;
                    Expect(hintLayer.Visible&&hintTitle.Contains(InbornName(p))&&hintText.Contains(p.Origin switch{Origin.Heaven=>$"{p.ExtraLife} 年",Origin.Visitor=>"一至三灵根",_=>"不继承"})
                        &&Storage.Hash(world)==savedState,"origin hover describes birth conditions and preserves world");
                    Snapshot("trait-effect");Click(647,122);probeStep=-4;break;
                }
                case -3:{
                    var p=world.Get(selected)!;
                    Expect(sub==1&&temperamentHistory.Length>0&&temperamentHistory.SequenceEqual(
                        Enumerable.Range(0,p.History.Count).Where(i=>p.History[i].Change!=null).Reverse()),
                        "all disposition changes listed from latest to earliest");
                    Snapshot("temperament-history");Click(790,700);break;
                }
                case -2:{
                    var p=world.Get(selected)!;
                    Expect(Inspecting&&part==1&&!fullLife&&milestones.AsEnumerable().Reverse().Skip(index*HistoryPerPage).Take(HistoryPerPage).Contains(temperamentHistory[0]),
                        "jump from a change to the matching page of the biography");
                    Snapshot("temperament-life");Click(1050,204);break;
                }
                case -1:Expect(view==Page.Temperament,"reopen temperament");Click(1049,119);probeStep=3;break;
                case 4:Expect(view==Page.Temperament,"no personality tuning shortcut");Click(895,119);break;
                case 5:Expect(view==Page.Temperament,"no stroll tuning shortcut");Snapshot("traits");break;
                case 6:Press(Key.Escape);break;
                case 7:Expect(Inspecting&&Storage.Hash(world)==savedState,"profile does not touch simulation");Press(Key.F,true);break;
                case 8:filter="心性 "+World.Natures[heartSearchId].Name;ResetFields();break;
                case 9:{
                    Expect(cachedRows?.Count==world.People.Count(p=>p.NatureKeys.Contains(heartSearchId))&&
                        cachedRows.Any(row=>row.Person?.Id==selected),"search matches current dispositions including changed ones");
                    Snapshot("search");Press(Key.Escape);
                    var free=world.People.Where(p=>p.WalkingOut).OrderByDescending(p=>p.Act==Work.Stroll)
                        .ThenByDescending(p=>p.Route!.Length*(1-world.Progress(p))).First();
                    Select(free.Id);zoom=.98f;Track(free);pointer=new(1302,73);
                    GD.Print("free walker ",free.Id);break;
                }
                case 10:{
                    Snapshot("stroll");
                    // Use a newly placed adult with no prior commitments for the round-trip input check.
                    var idle=world.SpawnOnLand(0,new BirthPlan{Name="初行客"});
                    Select(idle.Id);hikeId=idle.Id;zoom=1.25f;Track(idle);break;
                }
                case 11:{
                    var m=world.Maps[current];
                    var a=world.Get(hikeId)!;
                    goalCell=Enumerable.Range(0,m.Cells.Length).Where(c=>m.OpenGround(c)&&m.Connected(m.CellAt(a.X,a.Y),c)&&m.DistanceSquared(m.CellAt(a.X,a.Y),c) is >=16 and <=64)
                        .Where(c=>CellScreen(m,c) is {X:>130 and <790,Y:>210 and <680})
                        .OrderBy(c=>CellScreen(m,c).DistanceTo(new V(728,263))).First();
                    ShiftClick(CellScreen(m,goalCell));break;
                }
                case 12:{
                    var a=world.Get(hikeId)!;
                    Expect(a.Act==Work.Stroll&&a.Route!.Cells[^1]==goalCell,$"shift click actual wild cell ({a.Act}, requested {goalCell}, arrived {a.Route?.Cells[^1]}, {toast})");
                    world.Advance(Math.Max(1,(a.Until-world.Tick)/3));
                    Expect(a.Act==Work.Stroll&&a.Moving,"still strolling when saved");toastLife=0;pointer=new(1302,73);
                    GD.Print("guided walker ",hikeId," target ",goalCell);break;
                }
                case 13:Snapshot("guided");Press(Key.F5);savedState=Storage.Hash(world);break;
                case 14:Press(Key.F9);break;
                case 15:Click(920,531);break;
                case 16:{
                    Expect(Storage.Hash(world)==savedState,"restore exact field trip");
                    var a=world.Get(hikeId)!;
                    // Traffic can move Until while a journey is in progress.
                    long deadline=world.Tick+World.Year;
                    while(a.Act==Work.Stroll&&world.Tick<deadline)world.Advance(1);
                    Expect(a.Act==Work.Rejoin&&a.Route!.Cells[0]==goalCell,
                        $"walk begins return at chosen cell ({a.Act}, start {a.Route?.Cells[0]}, target {goalCell})");
                    while(a.Act==Work.Rejoin&&world.Tick<deadline)world.Advance(1);
                    Expect(!a.Moving&&a.Footpath==null,"return complete");
                    Click(879,53);probeStep=70;break;
                }
                case 71:Expect(barMenu,"open world menu for saved games");Click(790,173);probeStep=16;break;
                case 17:Expect(view==Page.Saves,"current slots");Save("slot1");savedState=Storage.Hash(world);break;
                case 18:toastLife=0;break;
                case 19:Snapshot("slots");Click(919,239);break;
                case 20:Click(927,530);break;
                case 21:
                    Expect(view==Page.Game&&Storage.Hash(world)==savedState,"load current slot");
                    Press(Key.F5);
                    Expect(BitConverter.ToInt32(File.ReadAllBytes(PathFor("quick")),4)==Storage.Version,"current quick save");
                    nextSword=world.SwordSeq+1;
                    Select(world.People.First(p=>!p.Child&&p.Sword==0).Id);toastLife=0;break;
                case 22:Click(1368,ProfileTabsY+30);break;
                case 23:if(!AtGrants())break;Click(1034,742);probeStep=93;break;
                case 94:Expect(view==Page.Treasury&&giftAmount=="1"&&focusItem?.Key==World.SwordKey,"default one sword");Click(620,795);break;
                case 95:Press(Key.Escape);probeStep=23;break;
                case 24:Expect(world.Get(selected)!.Sword==nextSword&&world.People.Count(p=>p.Sword==nextSword)==1,"grant unique flying sword via intervention");toastLife=0;break;
                case 25:Snapshot("sword");Click(1034,742);break;
                case 26:
                    Expect(Inspecting&&part==GrantPart&&world.SwordSeq==nextSword,"owned sword is a status, not another settings button");
                    Press(Key.F3);break;
                case 27:if(!AtRuleEditor())break;
                    Expect(view==Page.Settings&&rows.Any(r=>r.Id=="swordRange"),"flight tuning in settings");
                    GD.Print("HEART COMPLETE");running=false;GetTree().Quit();break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("HEART FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
