using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    Outing? probeRamble;
    void CheckRambleMemories(){
        var o=probeRamble!;
        Expect(o.Memories is {Count:>=2}&&o.Memories.Count==o.Route.Count,"each stop settled once");
        var notes="结伴游山，"+string.Join("、",o.Memories!);
        Expect(world.People.Count==5&&world.People.All(p=>p.Party==null&&
            p.History.Count(f=>f.Text.EndsWith(notes,StringComparison.Ordinal))==1),"all five remember the completed route once");
    }
    void OutingProbe(){
        bool film=command=="outing-film";
        if(++captureFrame%4!=0&&(!film||probeStep==0))return;
        try{
            pointer=new(25,653);
            if(probeStep==0){
                FieldStage(418,true);world.Config["visitors"]=0;zoom=2.55f;labels=true;
                var a=world.SpawnAt(0,Crop,new BirthPlan{Name="凌清音"});
                var o=new Outing{Leader=a.Id,Origin=a.Site,Destination=a.Site};
                probeRamble=o;
                foreach(var (name,offset) in new[]{("许轻舟",-3),("孟小雪",-4*96),("谢辞",-2-6*96),("陆照川",-8)}){
                    var b=world.SpawnAt(0,Crop+offset,new BirthPlan{Name=name});
                    b.Until=2000;world.Attune(b,Work.Keep,1);
                    b.Links[a.Id]=new(){Like=82,Trust=70};a.Links[b.Id]=new(){Like=85,Trust=75};
                    o.Asked.Add(b.Id);
                }
                var f=a.Mind.Begin();world.Observe(a,f);f.Choice=Work.Invite;
                world.SendOuting(a,o,f);Select(a.Id,true);
            }else{
                var a=world.People[0];
                if(film){
                    Snapshot("step"+probeStep.ToString("D4"));
                    if(a.Party==null||probeStep>=900){
                        CheckRambleMemories();
                        GD.Print("OUTING FILM ",probeStep);running=false;GetTree().Quit();return;
                    }
                    world.Advance(1);Track(a);probeStep++;QueueRedraw();return;
                }
                void AdvanceTo(Func<bool> done){
                    long end=world.Tick+1800;
                    while(!done()&&world.Tick<end)world.Advance(1);
                    Expect(done(),"advance to next stop");
                }
                switch(probeStep){
                    case 1:
                        Snapshot("invite");
                        AdvanceTo(()=>a.Party is {Stage:OutingStage.Gather});
                        world.Advance(12);break;
                    case 2:
                        Snapshot("gather");
                        AdvanceTo(()=>a.Party is {Stage:OutingStage.Walk});
                        Expect(a.Party!.Members.Count==5,"five travellers");
                        world.Advance((a.Until-world.Tick)/2);Track(a);
                        savedState=Storage.Hash(world);break;
                    case 3:
                        Expect(Storage.Hash(world)==savedState,"rendering a party leaves the simulation untouched");
                        Snapshot("walk");
                        Click(1145,505);Expect(selected==2&&following==2,"select and follow companion");break;
                    case 4:
                        Snapshot("companion");
                        Select(a.Id,true);AdvanceTo(()=>a.Party is {Stage:OutingStage.Pause});world.Advance(20);Track(a);break;
                    case 5:
                        Snapshot("talk");
                        AdvanceTo(()=>a.Party is {Stop:2,Stage:OutingStage.Walk});world.Advance((a.Until-world.Tick)/2);Track(a);break;
                    case 6:
                        Snapshot("walk2");AdvanceTo(()=>a.Party is {Stop:2,Stage:OutingStage.Pause});world.Advance(14);Track(a);break;
                    case 7:
                        Snapshot("practice");AdvanceTo(()=>a.Party==null);
                        CheckRambleMemories();
                        GD.Print("OUTING OK");running=false;GetTree().Quit();return;
                }
            }
            probeStep++;QueueRedraw();
        }catch(Exception ex){GD.PrintErr(ex);running=false;GetTree().Quit(1);}
    }
}
