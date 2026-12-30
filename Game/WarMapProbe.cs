using Godot;
using WenXian.Sim;
namespace WenXian.Game;

public partial class Main {
    // Reproduce the same march twice. Opening the ledger during the second
    // run must not move the camera, change speed or change any outcome.
    bool warFilm;
    int mapFrames,warEndFrame,occupationFrame;
    Vector2 beforeWars;
    float beforeWarsZoom;
    void WarMapProbe(){
        try{
            if(captureFrame++==0){
                Load("courts");toastLife=0;
                warFilm=OS.GetCmdlineUserArgs().Contains("--war-film");
                var baseline=Storage.Decode(Storage.Encode(world),rules);
                // Resolve the real battle first, since recaptured ground resets the
                // hold and reinforcements can arrive at different points in the march.
                long limit=baseline.Campaigns.Single().End+World.Month;
                while(baseline.Campaigns.Count!=0&&baseline.Tick<limit)baseline.Advance(1);
                if(baseline.Campaigns.Count!=0)throw new Exception("reference campaign did not finish");
                occupationFrame=3*(int)(baseline.Tick-world.Tick-baseline.I("warHold")/2);
                baseline.Advance(12);
                warEndFrame=3*(int)(baseline.Tick-world.Tick);
                savedState=Storage.Hash(baseline);
                Press(Key.Space);
                Expect(view==Page.Game&&speed==1&&!inArena&&world.Campaigns.Count==1,"campaign starts on the map");
                QueueRedraw();return;
            }
            int f=mapFrames;
            if(view==Page.Game){
                if(inArena||selected!=0)throw new Exception("unexpected combat view");
                if(f==126)Snapshot("march");
                if(f==246)Snapshot("clash");
                if(f==291)Snapshot("front");
                if(f==417)Snapshot("rescue");
                if(f==occupationFrame)Snapshot("occupation");
                if(f==warEndFrame){
                    Snapshot("peace");
                    Expect(world.Campaigns.Count==0&&Storage.Hash(world)==savedState,"map and war ledger leave the full simulation unchanged");
                    GD.Print($"MAP COMPLETE frames={mapFrames} tick={world.Tick}");
                    Press(Key.V);probeStep=8;QueueRedraw();return;
                }
                if(f==300&&probeStep==0){
                    beforeWars=camera;beforeWarsZoom=zoom;pausedAt=world.Tick;
                    Click(715,844);probeStep=1;
                    Expect(view==Page.Wars&&warFocus==world.Campaigns.Single().Id,"click the normal toolbar during combat");
                    QueueRedraw();return;
                }
                if(warFilm){
                    using var frame=GetViewport().GetTexture().GetImage();
                    if(frame.GetFormat()!=Image.Format.Rgb8)frame.Convert(Image.Format.Rgb8);
                    File.WriteAllBytes(System.IO.Path.Combine(capture,$"live-{f:000}.rgb"),frame.GetData());
                }
                mapFrames+=warFilm?1:3;
                if(mapFrames%3==0)world.Advance(1);
                carry=mapFrames%3/3d;
                pointer=new(-32,-32);SyncArena();
            }else switch(probeStep++){
                case 1:Snapshot("wars");Click(673,795);break;
                case 2:Expect(showWarAid,"participants");Snapshot("call");Click(310,161);break;
                case 3:Expect(archiveWars&&warFocus==0,"browse ended wars during first war");Snapshot("empty-past");Click(181,161);break;
                case 4:Expect(!archiveWars&&warFocus>0&&!showWarAid,"back to ongoing war");Click(512,791);break;
                case 5:Expect(view==Page.Chronicle&&chronCampaign==warFocus,"battle log opens");Click(712,102);break;
                case 6:Expect(view==Page.Wars&&world.Tick==pausedAt,"time paused through all reports");Press(Key.V);
                    Expect(view==Page.Game&&!Arena&&camera==beforeWars&&zoom==beforeWarsZoom&&speed==1,"V restores same map, speed, camera and zoom");break;
                case 8:Expect(view==Page.Wars&&archiveWars&&warFocus>0&&lastWar?.Category=="战果","war moves to history with its result");
                    Expect(world.Annals.Count(e=>e.Campaign==warFocus)==2&&world.Duels.All(d=>d.CampaignId==0&&d.Rounds.Count==0)&&
                        lastWar?.War is {Attackers:9,Defenders:9} totals&&totals.LostA+totals.LostB==world.DuelDeaths,"only declaration and accurate outcome survive");
                    Snapshot("history");Click(1214,193);probeStep=14;break;
                case 14:Expect(view==Page.Chronicle&&foundEntries is [{Category:"宣战"},{Category:"战果"}],"chronology has two entries in order");
                    Snapshot("chronicle");Click(711,102);break;
                case 15:Click(179,162);probeStep=9;break;
                case 9:Expect(!archiveWars&&warFocus==0,"no ongoing wars after the battle");Snapshot("empty");Press(Key.Escape);
                    Expect(view==Page.Game&&speed==1&&Storage.Hash(world)==savedState,"escape restores original map");
                    // A declaration in an ordinary world must leave the player's view alone.
                    Load("millennium");Open(Page.Game);toastLife=0;
                    var from=world.Sects.Values.ToArray();
                    beforeWars=camera;beforeWarsZoom=zoom;
                    Expect(from.Any(a=>from.Any(b=>a!=b&&world.DeclareWar(a,b))),"second scenario with live and past wars");
                    SyncArena();
                    Expect(view==Page.Game&&camera==beforeWars&&zoom==beforeWarsZoom&&trackedWar==null&&!inArena,"declaration does not take the camera");
                    Press(Key.V);break;
                case 10:Expect(view==Page.Wars&&!archiveWars&&currentWars.Length>0&&endedWars.Length>0,"both lists available");
                    Click(309,164);break;
                case 11:Expect(archiveWars&&warFocus==endedWars[0].Campaign,"old war visible during a new war");
                    Snapshot("both");Click(162,162);break;
                case 12:Expect(!archiveWars&&warFocus==currentWars[0],"return to active list");
                    GD.Print("WAR MAP COMPLETE");running=false;GetTree().Quit();return;
                default:throw new Exception("wrong page during recording");
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr($"WAR MAP FAILED {e}");running=false;GetTree().Quit(2);}
    }
}
