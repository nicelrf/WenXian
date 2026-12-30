using Godot;

namespace WenXian.Game;
public partial class Main {
    // Use the audio file ID for preferences so replacing a playlist can't select an unrelated song.
    static readonly (string Id,string Title)[] Songs=[
        ("01A","又见春山"), ("01B","浮生渡"), ("01C","百年一瞬"),
        ("02A","万壑有声"), ("02B","玄霜幽谷"), ("02C","禁山伏影"),
        ("01A-enhanced","又见春山 · 增强版"), ("01C-take2","百年一瞬 · 二采版")
    ];
    static readonly string[] MusicStyles=["人间","山野","别录"];
    static readonly string[] MusicModes=["单曲循环","同类连播","全部连播"];
    const int SetSize=3;
    static int SongsInSet(int style)=>Math.Min(SetSize,Songs.Length-style*SetSize);
    int musicTrack,musicMode,musicVolume=60;
    bool musicMuted,musicUnavailable,musicDirty;
    double saveMusicDelay;
    AudioStreamPlayer? currentSong,previousSong;
    double musicFade,musicFadeTime;
    float previousMusicGain;
    float musicGainNow;
    float MusicGain=>musicMuted?0:Mathf.Pow(musicVolume*.01f,1.6f);
    void StartMusic(){
        // Automated captures must not play over the user's desktop. The audio probe uses its own config.
        if(capture!=""&&command is not ("music" or "play")||DisplayServer.GetName()=="headless"&&command!="music")return;
        using var config=new ConfigFile();
        if(config.Load(DisplaySettingsPath)==Error.Ok){
            int Read(string key,int fallback,int max){
                var raw=config.GetValue("music",key,fallback);
                return raw.VariantType==Variant.Type.Int&&raw.AsInt64()>=0&&raw.AsInt64()<=max?raw.AsInt32():fallback;
            }
            string id=config.GetValue("music","track","").AsString();
            musicTrack=Math.Max(0,Array.FindIndex(Songs,s=>s.Id==id));
            musicMode=Read("mode",0,MusicModes.Length-1);
            musicVolume=Read("volume",60,100);
            var mute=config.GetValue("music","muted",false);
            musicMuted=mute.VariantType==Variant.Type.Bool&&mute.AsBool();
        }
        currentSong=new(){Name="MusicA",VolumeDb=-80};
        previousSong=new(){Name="MusicB",VolumeDb=-80};
        AddChild(currentSong);AddChild(previousSong);
        TreeExiting+=SaveMusic;
        musicGainNow=MusicGain;
        PlaySong(musicTrack,.28);
    }
    void SaveMusic(){
        if(!musicDirty)return;
        musicDirty=false;
        using var cfg=new ConfigFile();
        cfg.Load(DisplaySettingsPath);
        cfg.SetValue("music","track",Songs[musicTrack].Id);
        cfg.SetValue("music","mode",musicMode);
        cfg.SetValue("music","volume",musicVolume);
        cfg.SetValue("music","muted",musicMuted);
        if(cfg.Save(DisplaySettingsPath)!=Error.Ok)Notice("音乐设置无法保存，仅本次生效");
    }
    void MusicChanged(){
        musicDirty=true;
        saveMusicDelay=.24;
    }
    void SetMusicVolume(int value){
        musicVolume=Math.Clamp(value,0,100);
        musicMuted=false;
        MusicChanged();
    }
    void MuteMusic(){
        if(musicVolume==0){SetMusicVolume(60);return;}
        musicMuted=!musicMuted;MusicChanged();
    }
    static AudioStreamOggVorbis? ReadSong(int track){
        string path=$"res://Art/Music/{Songs[track].Id}.ogg";
        if(!Godot.FileAccess.FileExists(path))return null;
        var stream=AudioStreamOggVorbis.LoadFromFile(path);
        if(stream==null||stream.GetLength()<1){stream?.Dispose();return null;}
        // The mixer handles single-track repeats independently of render FPS.
        stream.Loop=true;stream.LoopOffset=0;
        return stream;
    }
    static void RetireSong(AudioStreamPlayer player){
        var old=player.Stream;
        player.Stop();player.Stream=null;old?.Dispose();
    }
    void PlaySong(int track,double fade){
        if(currentSong==null||previousSong==null)return;
        var song=ReadSong(track);
        musicUnavailable=song==null;
        if(song==null){Notice("未能播放《"+Songs[track].Title+"》");return;}
        // On rapid clicks retain the louder voice, so only two streams are needed.
        if(!previousSong.Playing||currentSong.VolumeLinear>=previousSong.VolumeLinear)
            (currentSong,previousSong)=(previousSong,currentSong);
        RetireSong(currentSong);
        previousMusicGain=musicGainNow>.0001f?Math.Clamp(previousSong.VolumeLinear/musicGainNow,0,1):0;
        currentSong.Stream=song;
        currentSong.VolumeLinear=0;
        currentSong.Play();
        musicTrack=track;musicFade=0;musicFadeTime=fade;
    }
    int NextSong(int step){
        int style=musicTrack/SetSize;
        int first=musicMode==1?style*SetSize:0;
        int count=musicMode==1?SongsInSet(style):Songs.Length;
        return first+(musicTrack-first+step+count)%count;
    }
    void ChooseSong(int track){
        if(musicTrack!=track||musicUnavailable)PlaySong(track,.63);
        MusicChanged();
    }
    void UpdateMusic(double delta){
        if(currentSong==null||previousSong==null)return;
        if(musicDirty&&(saveMusicDelay-=delta)<=0)SaveMusic();
        if(currentSong.Stream==null)return;
        musicGainNow=Mathf.MoveToward(musicGainNow,MusicGain,(float)delta*6);
        if(musicFade<musicFadeTime){
            musicFade=Math.Min(musicFade+delta,musicFadeTime);
            if(musicFade>=musicFadeTime){
                if(previousSong.Stream!=null)RetireSong(previousSong);
            }else{
                float angle=(float)(musicFade/musicFadeTime)*Mathf.Pi*.5f;
                previousSong.VolumeLinear=musicGainNow*previousMusicGain*Mathf.Cos(angle);
                currentSong.VolumeLinear=musicGainNow*Mathf.Sin(angle);
                return;
            }
        }
        if(Math.Abs(currentSong.VolumeLinear-musicGainNow)>.000001f)currentSong.VolumeLinear=musicGainNow;
        if(musicMode==0||musicUnavailable)return;
        double left=currentSong.Stream.GetLength()-currentSong.GetPlaybackPosition();
        if(left<=1.85)PlaySong(NextSong(1),Math.Clamp(left-.12,.18,1.7));
    }
}
