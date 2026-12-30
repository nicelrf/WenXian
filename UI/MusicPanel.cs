using Godot;

namespace WenXian.Game;
public partial class Main {
    void MusicVolumeControl(int x,int y,int width){
        int rail=x+183,span=width-485,right=x+width;
        T(x,y+7,"音乐音量",20,ink,-1,0,true);
        Btn(x+114,y-20,45,40,"−",()=>SetMusicVolume(musicVolume-5),0,21);
        Btn(right-274,y-20,45,40,"+",()=>SetMusicVolume(musicVolume+5),0,20);
        int pix=(int)Math.Round(span*musicVolume*.01);
        Color tone=musicMuted?mute:jade;
        Fill(rail,y-3,span,6,line);Fill(rail,y-3,pix,6,tone);
        DrawCircle(new(rail+pix,y),11,tone,true,-1,true);
        DrawCircle(new(rail+pix,y),5,ink,true,-1,true);
        Hit(rail-13,y-22,span+26,44,()=>{
            slide=at=>SetMusicVolume((int)Math.Round(100*(at-rail)/span));
            slide(pointer.X);
        });
        T(right-179,y+7,musicVolume+"%",20,tone,86,1,true);
        bool silent=musicVolume==0||musicMuted;
        Btn(right-128,y-21,128,42,silent?"恢复声音":"静音",MuteMusic,silent?1:0,17);
    }
    static string SongTime(double seconds){
        int whole=Math.Max(0,(int)seconds);
        return $"{whole/60}:{whole%60:00}";
    }
    void MusicPanel(){
        int style=musicTrack/SetSize;
        Panel(180,46,1080,808);
        const int x=217,w=1006;
        T(x,109,"背景音乐",30,ink,-1,0,true);
        T(1054,105,"自动保存到本机   ·   所有世界共用",16,mute,538,2);
        Btn(1080,75,143,41,"返回游戏设置",Back);
        Fill(x,140,w,157,paperInset);
        var sz=sunrise.GetSize();
        DrawTextureRectRegion(sunrise,new(x,140,w,157),new(0,sz.Y*.385f,sz.X,sz.Y*.25f),new Color(1,1,1,.21f));
        Border(x+6,146,w-12,145,new Color(jade,.5f));
        T(249,180,musicUnavailable?"曲目不可用":musicMuted||musicVolume==0?"已静音":"正在播放",16,jade);
        SealText(244,234,Songs[musicTrack].Title,44,ink);
        T(1188,181,MusicStyles[style]+"   ·   "+MusicModes[musicMode],17,ink,290,2,true);
        Btn(964,202,104,40,"上一首",()=>ChooseSong(NextSong(-1)),5,17);
        Btn(1084,202,104,40,"下一首",()=>ChooseSong(NextSong(1)),5,17);
        var position=currentSong?.GetPlaybackPosition()??0;
        var length=currentSong?.Stream?.GetLength()??0;
        const int rail=782;
        float progress=length>0?(float)Math.Clamp(position/length,0,1):0;
        Fill(250,263,rail,3,new Color(ink,.3f));Fill(250,263,rail*progress,3,jade);
        Rhombus(250+rail*progress,264,4,jade);
        T(1188,270,SongTime(position)+"  /  "+SongTime(length),16,ink,148,2);
        MusicVolumeControl(x,350,w);
        T(x,431,"播放方式",20,ink,-1,0,true);
        for(int i=0;i<MusicModes.Length;i++){
            int mode=i;
            Btn(342+296*i,398,288,51,MusicModes[i],()=>{musicMode=mode;MusicChanged();},i==musicMode?1:0,19);
        }
        Line(x,481,w,line);
        T(x,521,"选曲",20,ink,-1,0,true);
        T(1218,519,"点曲名立即切换",16,mute,500,2);
        for(int s=0;s<MusicStyles.Length;s++){
            int first=s*SetSize,top=540+79*s;
            bool active=style==s;
            bool hot=Hit(x,top,115,63,()=>ChooseSong(first));
            if(active||hot)Fill(x,top,115,63,new Color(celadon,.66f));
            Fill(x,top+11,4,41,active?red:line);
            SealText(x+57,top+41,MusicStyles[s],25,active?jade:ink,98,1);
            int count=SongsInSet(s),stride=888/count;
            for(int k=0;k<count;k++){
                int id=first+k,left=342+stride*k;
                Btn(left,top,stride-8,63,Songs[id].Title,()=>ChooseSong(id),id==musicTrack?3:0,22);
                if(id==musicTrack)Rhombus(left+27,top+31,5,jade);
            }
        }
        string about=musicMode switch{
            1=>$"依次播放「{MusicStyles[style]}」中的 {SongsInSet(style)} 首曲子，播完后从本组第一首重新开始。",
            2=>$"依次播放全部 {Songs.Length} 首曲子，末曲结束后回到第一首。",
            _=>"反复播放当前曲目。"
        };
        T(x,809,about,16,mute,990);
    }
}
