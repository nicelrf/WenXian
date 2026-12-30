using Godot;

namespace WenXian.Game;
public partial class Main {
    void CheckSongLoop(int id){
        using var track=ReadSong(id)??throw new IOException("missing song "+id);
        using var play=track.InstantiatePlayback();
        int rate=(int)AudioServer.GetMixRate();
        double length=track.GetLength();
        ReadOnlySpan<double> durations=[191.92,191.08,191.60,174.20,179.36,179.92,191.92,191.60];
        Expect(track.Loop&&Math.Abs(length-durations[id])<.02,"music "+Songs[id].Id+" length "+length);
        play.Start(length-3);
        using var file=new BinaryWriter(File.Create(Path.Combine(capture,$"{id+1:D2}.f32")));
        double peak=0;
        int quiet=0,maxQuiet=0;
        for(int i=0;i<rate*6;i+=1024){
            var frames=play.MixAudio(1,1024);
            if(frames.Length!=1024)throw new Exception($"early end of music {id} at {i}");
            foreach(var frame in frames){
                file.Write(frame.X);file.Write(frame.Y);
                float amp=Math.Max(Math.Abs(frame.X),Math.Abs(frame.Y));
                peak=Math.Max(amp,peak);
                quiet=amp<.00005f?quiet+1:0;
                maxQuiet=Math.Max(maxQuiet,quiet);
            }
        }
        GD.Print($"MIX {id+1:D2} rate={rate} loops={play.GetLoopCount()} end={play.GetPlaybackPosition():F2} peak={peak:F4} quiet={maxQuiet}");
        Expect(play.GetLoopCount()==1&&play.GetPlaybackPosition() is >2.7 and <3.4&&peak is >.003 and <1&&maxQuiet<rate/20,"continuous wrap "+id);
        play.Stop();
    }
    void MusicProbe(){
        if(++captureFrame%6!=0)return;
        try{
            var player=currentSong??throw new InvalidOperationException("no player");
            int step=++probeStep;
            if(step>=4&&step<4+Songs.Length){
                int i=step-4;
                CheckSongLoop(i);
                int stride=888/SongsInSet(i/SetSize);
                Click(342+(i%SetSize)*stride+stride/2,571+i/SetSize*79);
                Expect(musicTrack==i&&!musicUnavailable&&currentSong!.Playing,"select "+Songs[i].Title);
            }else switch(step){
                case 1:
                    Expect(player.Playing,"playing on home");
                    if(OS.GetCmdlineUserArgs().Contains("--resume-music")){
                        Expect((musicTrack,musicMode,musicVolume,musicMuted)==(4,1,37,false),"restore home and map preferences");
                        GD.Print("MUSIC RESTORE OK");running=false;GetTree().Quit();return;
                    }
                    Expect(musicTrack==0&&Songs[musicTrack].Id=="01A","start on 又见春山");
                    ClickHome(2);break;
                case 2:
                    Expect(view==Page.Settings&&setup,"home settings");
                    Snapshot("settings");Click(983,259);break;
                case 3:Expect(settingsTab==SettingsTab.Music,"open music");Snapshot("music");break;
                case 12:Snapshot("alternate");break;
                case 13:Click(890,420);break;
                case 14:Expect(musicMode==1,"style playlist");Click(1136,221);break;
                case 15:Expect(musicTrack==6,"style wrap");Click(1190,424);break;
                case 16:Click(1015,220);break;
                case 17:Expect(musicMode==2&&musicTrack==5,"previous across styles");Click(550,426);break;
                case 18:Click(1154,353);break;
                case 19:Expect(musicMuted&&player.VolumeLinear<.0001f&&(!previousSong!.Playing||previousSong.VolumeLinear<.0001f),"mute both voices");Click(1154,353);break;
                case 20:Expect(!musicMuted,"unmute");Click(400,350);break;
                case 21:Expect(musicVolume==0,"minimum");Click(921,350);break;
                case 22:{
                    Expect(musicVolume==100,"maximum");
                    var start=new Vector2(450,350);var end=new Vector2(593,350);
                    GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Position=start,Pressed=true,ButtonMask=MouseButtonMask.Left},true);
                    GetViewport().PushInput(new InputEventMouseMotion{Position=end,ButtonMask=MouseButtonMask.Left},true);
                    GetViewport().PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Position=end,Pressed=false},true);
                    Expect(musicVolume==37,"slider drag");Press(Key.Escape);break;
                }
                case 23:Expect(view==Page.Settings&&settingsTab==SettingsTab.General&&!HasChanges(),"independent from rules");Press(Key.Escape);break;
                case 24:Expect(view==Page.Home,"home");EnterWorld();Speed(0);Press(Key.F3);break;
                case 25:if(AtRuleTopic("修炼"))Click(1186,241);break;
                case 26:Expect(HasChanges(),"edited draft");Click(184,742);break;
                case 27:
                    if(settingsTab==SettingsTab.General){Click(983,259);probeStep--;break;}
                    Expect(settingsTab==SettingsTab.Music&&!setup,"game settings");Click(790,425);break;
                case 28:player.Seek((float)player.Stream.GetLength()-.97f);break;
                case 30:Expect(musicTrack==3&&musicMode==1,"automatic wrap within style");Click(770,647);break;
                case 35:
                    Expect(previousSong?.Stream==null&&Math.Abs(player.VolumeLinear-MusicGain)<.001,"fade completed at requested level");
                    Snapshot("from-game");Click(1190,424);break;
                case 36:Click(1190,725);break;
                case 41:player.Seek((float)player.Stream.GetLength()-.97f);break;
                case 43:Expect(musicTrack==0&&musicMode==2,"automatic wrap across entire playlist");Click(790,425);break;
                case 44:Click(770,647);break;
                case 45:Press(Key.Escape);break;
                case 46:
                    Expect(view==Page.Settings&&HasChanges(),"rule draft retained");Click(1010,194);break;
                case 47:Expect(musicMuted,"mute in ordinary settings");Click(1010,194);break;
                case 48:Expect(!musicMuted&&musicVolume==37,"restore level from ordinary settings");Press(Key.Escape);break;
                case 49:Expect(view==Page.Confirm&&HasChanges(),"prompt before losing developer draft");Press(Key.Escape);break;
                case 50:if(!AtRuleEditor())break;
                    Expect(Changes().Single().Id=="annual","resume original draft");Click(184,742);break;
                case 51:Press(Key.Escape);break;
                case 52:Click(930,535);break;
                case 53:Expect(view==Page.Game&&world.I("annual")==100&&musicVolume==37,"drop draft only");
                    GD.Print("MUSIC COMPLETE");running=false;GetTree().Quit();return;
            }
            QueueRedraw();
        }catch(Exception e){GD.PrintErr("MUSIC FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
