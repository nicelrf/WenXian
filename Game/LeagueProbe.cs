using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    int[] leagueWitness=[];
    void LeagueProbe(){
        if(++captureFrame%5!=0)return;
        try{
            if(++probeStep==1){
                Load("courts");toastLife=0;
                Expect(!showLeagues&&world.EndWar(world.Campaigns.Single()),"default map and clean stop");
                var west=world.CourtById(1)!;var east=world.CourtById(2)!;var south=world.CourtById(3)!;
                Expect(world.DeclareWar(east,south,"争地"),"attack the other member");
                leagueWitness=west.Roster.Select(id=>world.Get(id)!.Belonging).ToArray();
                savedState=Storage.Hash(world);OpenDynasty(west.Id,2);return;
            }
            var home=world.CourtById(1)!;
            switch(probeStep){
                case 2:Snapshot("diplomacy");Click(1240,372);probeStep=40;break;
                case 41:
                    Expect(sub==4&&diplomaticPeer==3&&courtTimeline is {Length:>0}&&
                        courtTimeline.All(e=>e.ConcernsCourt(1)&&e.ConcernsCourt(3)&&e.ForeignAffair()),"bilateral history");
                    Snapshot("relations");Click(920,190);break;
                case 42:Expect(sub==2&&savedState==Storage.Hash(world),"read only diplomacy");Click(920,190);probeStep=2;break;
                case 3:Expect(sub==3,"inspect league");Snapshot("league");Click(1234,290);break;
                case 4:Expect(showLeagues&&savedState==Storage.Hash(world),"map colors are opt-in and read only");
                    var league=world.LeagueOf(home)!;
                    int slot=league.Members.Keys.OrderByDescending(id=>id==league.Head).ToList().IndexOf(3);
                    Click(1215,599+slot*47);break;
                case 5:Expect(world.WarOf(home)?.Aid.ContainsKey(home.Id)==true&&home.Roster.Select(id=>world.Get(id)!.Belonging).SequenceEqual(leagueWitness),
                    "direct allied aid with no opinion penalty");
                    toastLife=0;Click(820,107);break;
                case 6:Expect(view==Page.Wars&&warFocus==2,"aid campaign");Snapshot("overview");Click(905,794);break;
                case 7:Expect(warCourts,"show all defenders");Snapshot("aid");Press(Key.Escape);break;
                case 8:Expect(view==Page.Game&&!inArena&&selected==0,"ordinary map, no forced close-up");
                    Locate(home.Site);zoom=.73f;camera.Y+=185;toastLife=0;break;
                case 9:Snapshot("layer");world.Advance(18);savedState=Storage.Hash(world);Press(Key.F5);break;
                case 10:Press(Key.F9);break;
                case 11:Click(922,540);break;
                case 12:Expect(Storage.Hash(world)==savedState&&world.WarOf(home)?.Aid.Count==1,"allied march roundtrip");Press(Key.V);break;
                case 13:Click(1223,793);break;
                case 14:Click(923,541);break;
                case 15:Expect(archiveWars&&lastWar?.War?.Aid.Length==1&&world.Annals.Count(e=>e.Campaign==2)==2,"only final totals persisted");
                    Click(904,795);break;
                case 16:Snapshot("settlement");Select(home.Leader);break;
                case 17:Snapshot("member");OpenSect(home);break;
                case 18:
                    var target=world.CourtById(2)!;
                    var leader=world.Get(home.Leader)!;
                    leader.Type=2;leader.Goal=3;
                    foreach(var id in home.Roster.Where(id=>id!=home.Leader&&world.Get(id)!.Rank>=1).Take(2)){
                        home.Elders.Add(id);world.Get(id)!.Type=5;
                    }
                    var edge=world.Treaty(home,target)!;edge.PeaceUntil=0;edge.Trust=-45;
                    Expect(world.Suggest(home,target,Policy.War,"山门旧怨"),"open a pending war proposal");
                    savedState=Storage.Hash(world);OpenDynasty(home.Id,3);break;
                case 19:Snapshot("debate");Expect(savedState==Storage.Hash(world),"inspection never resolves a pending vote");
                    string path=System.IO.Path.Combine(capture,"talks.wxs");
                    if(!File.Exists(path))goto case 23;
                    RestoreWorld(Storage.Read(path,rules),"talks");Speed(0);toastLife=0;
                    var speaker=world.Sects.Values.Single(s=>s.Debate?.Action==Policy.War);
                    savedState=Storage.Hash(world);OpenDynasty(speaker.Id,3);break;
                case 20:
                    Snapshot("talks");
                    var attacker=world.CourtById(dynastyId)!;
                    var defender=world.CourtById(attacker.Debate!.Target)!;
                    var mediator=world.Mediator(attacker,defender);
                    Expect(mediator!=null&&Storage.Hash(world)==savedState,"preview a common friend without changing the vote");
                    int prior=world.CampaignSeq;
                    world.Advance(World.Month);
                    Expect(world.CampaignSeq==prior&&world.Treaty(attacker,defender) is {Disputes:0,War:false} treaty&&treaty.PeaceUntil>world.Tick&&
                        world.Chronicle().Any(e=>e.Category=="调停"&&e.ConcernsCourt(mediator!.Id)&&e.Court==attacker.Id&&e.Peer==defender.Id),"one natural peace shared by three courts");
                    diplomaticPeer=defender.Id;diplomaticPage=0;PickCourt(attacker.Id,4);break;
                case 21:
                    Expect(courtTimeline?[0].Category=="调停","latest bilateral record is the settlement");
                    Snapshot("peace");Click(739,417);break;
                case 22:
                    Expect(openedEntry?.Category=="调停"&&openedEntry.OtherCourts?.Length==1,"open mediation and identify the intermediary");
                    Snapshot("intermediary");goto case 23;
                case 23:
                    GD.Print("LEAGUE COMPLETE");running=false;GetTree().Quit();break;
            }
        }catch(Exception e){GD.PrintErr(e.ToString());running=false;GetTree().Quit(1);}
    }
}
