using Godot;
using WenXian.Sim;

namespace WenXian.Game;
public partial class Main
{
    // Only runs with an isolated --capture directory.
    int bondProbePeer;
    void FriendConflictTest(){
        if(++captureFrame%5!=0)return;
        try{
            string[] types=["ESTJ","ISTJ","ENFJ"];
            if(probeStep>=types.Length*6){
                switch(probeStep++-types.Length*6){
                    case 0:{
                        world=new World(418,0,rules,maps:[Region.Generate(418,0,128,128)]);
                        var a=world.SpawnOnLand(0,new BirthPlan{Name="沈砚"});
                        var b=world.SpawnOnLand(0,new BirthPlan{Name="许怀玉"});
                        var c=world.SpawnOnLand(2,new BirthPlan{Name="霍凌川"});
                        Expect(world.BeginTalk(a,b,1),"introduce");world.Advance(1);
                        world.WarningForPanel(a,b,c);
                        EnterWorld();Speed(0);Select(a.Id);ShowBonds();pointer=new(610,260);toastLife=0;
                        savedState=Storage.Hash(world);break;
                    }
                    case 1:Expect(bondList!.All.Length==1&&bondList.Heard.Length==1,"separate lists");
                        Snapshot("contacts");Click(DetailX+185,472);break;
                    case 2:Expect(bondTab==BondTab.Heard,"hearsay tab");
                        Snapshot("heard");Click(DetailX+185,472);break;
                    case 3:Expect(bondTab==BondTab.All&&Storage.Hash(world)==savedState,"hearsay is read only");
                        GD.Print("FRIEND CONFLICT COMPLETE");running=false;GetTree().Quit();return;
                }
                QueueRedraw();return;
            }
            string type=types[probeStep/6];
            switch(probeStep++%6){
                case 0:{
                    world=new World(418,0,rules,maps:[Region.Generate(418,0,128,128)]);
                    var a=world.SpawnOnLand(0,new BirthPlan{Name="沈砚",Type=Array.IndexOf(Lore.Types,type),
                        NatureIds=type=="ESTJ"?[7,19,25]:[6,18,24]});
                    var b=world.SpawnOnLand(0,new BirthPlan{Name="许怀玉"});
                    var c=world.SpawnOnLand(2,new BirthPlan{Name="霍凌川"});
                    a.Links[b.Id]=new(){Like=100,Trust=75};b.Links[a.Id]=new(){Like=100,Trust=75};
                    b.Links[c.Id]=new(){Like=100,Trust=75};c.Links[b.Id]=new(){Like=100,Trust=75};
                    b.Links[c.Id].Talked=c.Links[b.Id].Talked=new(c.Site,world.Tick);
                    a.Ties=new(){Cases=[new(){Target=c.Id,Cause=Offense.Assault,Site=a.Site}]};
                    Expect(world.BeginTalk(a,b,1),"begin conversation");world.Advance(1);
                    Expect(a.Ties.Cases[0].Reactions?.Single().Friend==b.Id,"decision registers mutual friend");
                    EnterWorld();Speed(0);Select(a.Id);pointer=new(610,260);toastLife=0;
                    savedState=Storage.Hash(world);break;
                }
                case 1:Click(1087,344);break;
                case 2:Expect(part==1,"open biography");Snapshot(type+"-history");Click(1181,344);break;
                case 3:Expect(part==2,"open contacts");Click(1333,474);break;
                case 4:Expect(part==5,"open conflicts");Snapshot(type);Click(1345,400);break;
                case 5:
                    Expect(part==2&&bondList!.Friends.Length==(type=="ESTJ"?0:1),"friend list updates");
                    Expect(savedState==Storage.Hash(world),"viewing outcomes never repeats a reaction");
                    break;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("FRIEND CONFLICT FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void BondsTest(){
        if(++captureFrame%4!=0)return;
        void Pick(Actor a){
            Select(a.Id);ShowBonds();Speed(0);toastLife=0;pointer=new(610,260);
        }
        try{
            var b=bondList!;
            switch(++probeStep){
                case 1:Load("sample");break;
                case 2:
                    Pick(world.People.First(p=>!p.Child&&p.Voice is {Kind:ThoughtKind.Reflection} v&&
                        p.Friend>0&&v.Text.Contains(world.Who(p.Friend))));
                    savedState=Storage.Hash(world);break;
                case 3:
                    Expect(part==2&&bondTab==BondTab.All&&b.All.Length==b.Owner.Links.Count,"open all contacts");
                    Snapshot("all");Click(1278,844);break;
                case 4:
                    Expect(index==1,"second page of contacts");Click(1087,405);break;
                case 5:
                    Expect(bondTab==BondTab.Friends&&index==0&&b.Friends.Length==0&&b.Children.Contains(b.Owner.Friend),
                        "a beloved daughter is not a close friend");
                    Snapshot("no-friends");Click(1181,407);break;
                case 6:
                    Expect(bondTab==BondTab.Partner&&b.Partner==b.Owner.Family?.Mate,"shared partner entry");
                    Snapshot("partner");Click(1350,407);break;
                case 7:
                    Expect(bondTab==BondTab.Kin&&b.Children.Length>2&&b.Children.Contains(b.Owner.Friend)
                        &&b.Siblings.Distinct().Count()==b.Siblings.Length,"relatives without duplicates, familiar daughter listed");
                    Snapshot("family");
                    Pick(world.People.MaxBy(a=>a.Family?.Children.Count??0)!);break;
                case 8:
                    Expect(b.Owner==world.Get(selected)&&bondTab==BondTab.All,"switch person resets group");
                    Click(1350,407);break;
                case 9:
                    Expect(bondTab==BondTab.Kin&&b.Children.Length>6,"large family");
                    Snapshot("many-children");Click(1380,bondTop[2]+17);break;
                case 10:
                    Expect(bondPages[2]==1&&bondPages[0]==0&&bondPages[1]==0,"children page independent");
                    Snapshot("more-children");Press(Key.N);break;
                case 11:
                    Expect(view==Page.Sea,"mind from kin");Press(Key.Escape);break;
                case 12:
                    Expect(Inspecting&&part==2&&bondTab==BondTab.Kin&&bondPages[2]==1,"kin page after mind");
                    Click(1014,475);break;
                case 13:
                    Expect(bondTab==BondTab.All&&index==0,"return to overview");
                    Pick(world.People.Where(a=>a.Teacher>0).MaxBy(a=>a.Pupils.Count+(world.Get(a.Teacher)?.Pupils.Count??0))!);
                    break;
                case 14:Click(1267,408);break;
                case 15:
                    Expect(bondTab==BondTab.School&&b.Teacher.Single()==b.Owner.Teacher&&b.Fellows(world).All(id=>
                        id!=b.Owner.Id&&(world.Get(id)?.Teacher??world.Past[id].Master)==b.Owner.Teacher),"master, classmates and pupils");
                    Snapshot("school");Pick(world.Get(5)!);break;
                case 16:Click(1087,405);break;
                case 17:
                    Expect(bondTab==BondTab.Friends&&b.Owner.Id==5&&b.Friends.SequenceEqual(new[]{132})&&
                        b.Owner.Affinity(132)==100&&world.Get(132)!.Affinity(5)==100,"mutual affection without family or school");
                    GD.Print("FRIENDS ",b.Owner.Name," / ",world.Who(132)," 100 / 100");Snapshot("friends");
                    Pick(world.People.OrderByDescending(a=>a.Ties?.Cases?.Count(d=>d.Master==0&&d.Severity>=3&&d.Active)??0)
                        .ThenByDescending(a=>a.Ties?.Cases?.Count(d=>d.Master==0&&d.Severity>=3)??0).First());break;
                case 18:Click(1008,411);break;
                case 19:
                    Expect(bondTab==BondTab.Enemies&&b.Pending.All(d=>d.Active&&world.Get(d.Target)!=null)
                        &&b.Ended.All(d=>!d.Active||world.Get(d.Target)==null)
                        &&b.EnemyCount==b.Pending.Select(d=>d.Target).Distinct().Count(),"open and resolved disputes");
                    GD.Print("FEUD COUNTS ",b.Pending.Length," / ",b.Ended.Length);Snapshot("enemies");
                    Pick(world.People.Where(p=>world.Get(p.Family?.Mate??0)!=null).MaxBy(p=>p.Family!.Children.Count)!);break;
                case 20:Click(1189,414);break;
                case 21:
                    Expect(bondTab==BondTab.Partner&&b.LivingPartner,"living partner");
                    Snapshot("pair");bondProbePeer=b.Partner;Click(1164,657);break;
                case 22:
                    Expect(selected==bondProbePeer&&part==0,"select the partner");
                    Expect(savedState==Storage.Hash(world),"relationship navigation read-only");
                    GD.Print("BONDS COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("BONDS FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
