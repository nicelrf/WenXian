using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
using System.IO;

namespace WenXian.Game;
public partial class Main
{
    // Local preferences and new-world defaults are stored on this machine.
    string DisplaySettingsPath=>capture.Length==0?"user://display.cfg":Path.Combine(saveRoot,"display.cfg");
    const int DefaultSpeedLimit=5;
    static readonly int[] SpeedLimits=[DefaultSpeedLimit,10,20];
    int speedLimit=DefaultSpeedLimit;
    bool setupUnlimitedPopulation;
    static readonly int[] FrameRateLimits=[30,60,120,144,240,0];
    bool showFps;
    int displayedFps=-1;
    string fpsText="";
    Window.ModeEnum windowedMode=Window.ModeEnum.Windowed;
    bool Fullscreen=>GetWindow().Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;
    void SetFullscreen(bool enabled){
        var window=GetWindow();
        if(enabled){
            windowedMode=window.Mode==Window.ModeEnum.Maximized?Window.ModeEnum.Maximized:Window.ModeEnum.Windowed;
            RestoreNativeSync();
        }
        syncSamples=syncSlow=0;
        window.Mode=enabled?Window.ModeEnum.Fullscreen:windowedMode;
    }
    void ToggleFullscreen(){
        bool enabled=!Fullscreen;
        SetFullscreen(enabled);
        if(Fullscreen!=enabled){Notice("当前显示设备未能切换全屏");return;}
        using var config=new ConfigFile();
        config.Load(DisplaySettingsPath);
        config.SetValue("display","fullscreen",enabled);
        string status=enabled?"已开启全屏":"已恢复窗口";
        Notice(status+(config.Save(DisplaySettingsPath)==Error.Ok?"":"  ·  无法保存，仅本次生效"));
    }
    void LoadDisplaySettings(){
        using var config=new ConfigFile();
        if(config.Load(DisplaySettingsPath)!=Error.Ok)return;
        var speedPreference=config.GetValue("gameplay","speed_limit",DefaultSpeedLimit);
        if(speedPreference.VariantType==Variant.Type.Int){
            long limit=speedPreference.AsInt64();
            foreach(int allowed in SpeedLimits)if(limit==allowed)speedLimit=allowed;
        }
        var population=config.GetValue("world","unlimited_population",false);
        setupUnlimitedPopulation=population.VariantType==Variant.Type.Bool&&population.AsBool();
        var life=config.GetValue("display","life",true);
        lifeEnabled=life.VariantType!=Variant.Type.Bool||life.AsBool();
        var fpsDisplay=config.GetValue("display","show_fps",false);
        showFps=fpsDisplay.VariantType==Variant.Type.Bool&&fpsDisplay.AsBool();
        var fpsLimit=config.GetValue("display","max_fps",Engine.MaxFps);
        if(fpsLimit.VariantType==Variant.Type.Int){
            long limit=fpsLimit.AsInt64();
            if(limit is >=0 and <=int.MaxValue&&FrameRateLimits.Contains((int)limit))Engine.MaxFps=(int)limit;
        }
        if(DisplayServer.GetName()=="headless")return;
        var fullscreen=config.GetValue("display","fullscreen",false);
        if(fullscreen.VariantType==Variant.Type.Bool&&fullscreen.AsBool()&&!Fullscreen)SetFullscreen(true);
        // Godot consumes --disable-vsync before _Ready. Respect this launch override.
        if(!VSyncEnabled)return;
        var preference=config.GetValue("display","vsync",true);
        if(preference.VariantType==Variant.Type.Bool&&!preference.AsBool())SetVSync(false);
    }
    void ToggleLife(){
        lifeEnabled=!lifeEnabled;
        using var config=new ConfigFile();
        config.Load(DisplaySettingsPath);
        config.SetValue("display","life",lifeEnabled);
        Notice((lifeEnabled?"天地生机已开启":"天地生机已关闭")+
            (config.Save(DisplaySettingsPath)==Error.Ok?"":"  ·  无法保存，仅本次生效"));
    }
    bool VSyncEnabled=>desktopSync||DisplayServer.WindowGetVsyncMode()!=DisplayServer.VSyncMode.Disabled;
    void SetVSync(bool enabled){
        syncSamples=syncSlow=0;desktopSync=false;
        DisplayServer.WindowSetVsyncMode(enabled?DisplayServer.VSyncMode.Enabled:DisplayServer.VSyncMode.Disabled);
    }
    void ToggleVSync(){
        bool enabled=!VSyncEnabled;
        SetVSync(enabled);
        if(VSyncEnabled!=enabled){Notice("当前显示设备未能切换垂直同步");return;}
        using var config=new ConfigFile();
        config.Load(DisplaySettingsPath);
        config.SetValue("display","vsync",enabled);
        string status=enabled?"垂直同步已开启":"垂直同步已关闭";
        Notice(status+(config.Save(DisplaySettingsPath)==Error.Ok?"  ·  已保存到本机":"  ·  无法保存，仅本次生效"));
    }
    void SaveFrameRateSetting(string key,Variant value){
        using var config=new ConfigFile();
        config.Load(DisplaySettingsPath);
        config.SetValue("display",key,value);
        if(config.Save(DisplaySettingsPath)!=Error.Ok)Notice("无法保存，仅本次生效");
    }
    void ToggleFpsDisplay(){
        showFps=!showFps;
        SaveFrameRateSetting("show_fps",showFps);
    }
    void SetFrameRateLimit(int limit){
        if(Engine.MaxFps==limit)return;
        Engine.MaxFps=limit;
        SaveFrameRateSetting("max_fps",limit);
    }
    void SetSpeedLimit(int limit){
        if(speedLimit==limit)return;
        speedLimit=limit;
        resume=Math.Min(resume,limit);
        if(speed>limit)Speed(limit);
        using var config=new ConfigFile();
        config.Load(DisplaySettingsPath);
        config.SetValue("gameplay","speed_limit",limit);
        if(config.Save(DisplaySettingsPath)!=Error.Ok)Notice("无法保存，仅本次生效");
    }
    void TogglePopulationLimit(){
        toastLife=0;
        if(!setup){
            world.UnlimitedPopulation=!world.UnlimitedPopulation;
            return;
        }
        setupUnlimitedPopulation=!setupUnlimitedPopulation;
        using var config=new ConfigFile();
        config.Load(DisplaySettingsPath);
        config.SetValue("world","unlimited_population",setupUnlimitedPopulation);
        if(config.Save(DisplaySettingsPath)!=Error.Ok)Notice("无法保存，仅本次生效");
    }
    void DrawFrameRate(){
        if(!showFps)return;
        int fps=(int)Math.Round(Engine.GetFramesPerSecond());
        if(fps!=displayedFps){displayedFps=fps;fpsText=$"{fps} FPS";}
        float right=ViewRight-12,top=ViewTop;
        SoftBox(right-79,top,79,18,new Color(dark,.94f),5);
        T(right-39.5f,top+14,fpsText,14,white,71,1);
    }
    enum SettingsTab { General, Music, Developer }
    SettingsTab settingsTab;
    void ShowSettingsTab(SettingsTab tab){
        hits.Clear();ResetFields();SaveMusic();
        settingsTab=tab;
        // Ordinary settings never need to index the world's books or build a draft.
        if(tab==SettingsTab.Developer&&rows.Count==0)StartRuleEditor();
    }
    void CloseSettings(){
        void Leave(){
            hits.Clear();SaveMusic();
            Open(settingsOrigin);index=originIndex;sub=originSub;filter=originFilter;
        }
        if(HasChanges())Ask("放弃开发者设置中尚未应用的改动？本机偏好会保留。",Leave);
        else Leave();
    }
    void DisplaySwitch(int y,string label,string detail,bool enabled,Action change){
        if(Hit(344,y-34,752,68,change))SoftBox(347,y-33,746,66,new Color(celadon,.58f),14);
        T(360,y-5,label,20,ink,-1,0,true);
        T(360,y+19,detail,16,mute,567);
        var track=enabled?jade:new Color("79847e");
        T(988,y+6,enabled?"开启":"关闭",17,enabled?jade:mute,72,2);
        Fill(1018,y-14,40,28,track);
        DrawCircle(new(1018,y),14,track,true,-1,true);
        DrawCircle(new(1058,y),14,track,true,-1,true);
        DrawCircle(new(enabled?1058:1018,y),10,white,true,-1,true);
    }
    void GeneralSettings(){
        Modal("游戏设置","画面、音乐和倍速上限自动保存到本机，所有世界共用。",310,42,820,838);
        MusicVolumeControl(360,194,720);
        if(Hit(344,231,752,58,()=>ShowSettingsTab(SettingsTab.Music)))
            SoftBox(347,232,746,56,new Color(celadon,.58f),14);
        T(360,266,"背景音乐",20,ink,-1,0,true);
        T(488,266,$"《{Songs[musicTrack].Title}》  ·  {MusicModes[musicMode]}",17,mute,400);
        T(1040,266,"选曲与播放",17,jade,131,2);
        Emblem("前往",1063,259,22,jade);
        Line(358,302,724,line);
        DisplaySwitch(345,"天地生机","显示飞鸟、游鱼、花叶和灵光。",lifeEnabled,ToggleLife);
        DisplaySwitch(419,"全屏","铺满当前显示器。关闭后恢复窗口。",Fullscreen,ToggleFullscreen);
        Line(358,458,724,line);
        DisplaySwitch(501,"垂直同步",desktopSync?"窗口画面由系统同步，全屏时由显卡同步。":"减少画面撕裂。关闭后帧率可能提高。",VSyncEnabled,ToggleVSync);
        DisplaySwitch(575,"显示帧数","在画面右上角显示实时 FPS。",showFps,ToggleFpsDisplay);
        T(360,647,"帧率上限",20,ink,-1,0,true);
        int currentLimit=Engine.MaxFps;
        for(int i=0;i<FrameRateLimits.Length;i++){
            int limit=FrameRateLimits[i];
            Btn(529+i*93,617,87,46,limit==0?"不限":limit.ToString(),()=>SetFrameRateLimit(limit),currentLimit==limit?1:0,17);
        }
        T(360,680,"开启垂直同步时，实际帧率也受屏幕刷新率限制。",16,mute,720);
        DisplaySwitch(721,"解除地图人数上限",setup?"适用于新建世界。人数过多可能影响流畅度。":
            "适用于当前世界的所有地图，随存档保存。",setup?setupUnlimitedPopulation:world.UnlimitedPopulation,TogglePopulationLimit);
        Line(358,761,724,line);
        T(360,783,"倍速上限",20,ink,-1,0,true);
        T(360,805,"旁观时点地图顶栏的倍速按钮切换。",16,mute,430);
        for(int i=0;i<SpeedLimits.Length;i++){
            int limit=SpeedLimits[i];
            Btn(810+i*93,769,87,40,SpeedText(limit),()=>SetSpeedLimit(limit),speedLimit==limit?1:0,17);
        }
        Line(358,815,724,line);
        Btn(360,823,155,43,"开发者设置",()=>ShowSettingsTab(SettingsTab.Developer),0,17);
        bool pending=HasChanges();
        T(537,851,pending?"有尚未应用的规则草稿，点此继续编辑。":
            setup?"修改新世界的规则可能影响平衡，建议保留默认值。":"修改当前世界的规则可能影响平衡，建议先存档。",
            16,pending?red:mute,545);
    }
    void Settings(){
        switch(settingsTab){
            case SettingsTab.General:GeneralSettings();break;
            case SettingsTab.Music:MusicPanel();break;
            case SettingsTab.Developer:DeveloperSettings();break;
        }
    }
    string PathFor(string slot)=>Path.Combine(saveRoot,slot+".wxs");
    bool writingSlot,exitPending,closeAfterJob;
    // Save headers do not include game time or population. An optional local
    // summary avoids loading or inflating entire worlds while browsing slots.
    sealed record SlotSummary(long Stamp,long Bytes,long Tick,int Seed,int Maps,int People,int Sects,
        byte[]? Terrain=null,int Width=0,int Height=0);
    // Only the existing optional summary carries a preview. No Godot objects
    // on the writer thread, and no large-world decode when the list opens.
    const int ThumbSize=64;
    static byte[] MapThumbnail(Region map){
        var packed=new byte[ThumbSize*ThumbSize/2];
        for(int i=0;i<ThumbSize*ThumbSize;i++){
            int x=(2*(i%ThumbSize)+1)*map.Width/(2*ThumbSize);
            int y=(2*(i/ThumbSize)+1)*map.Height/(2*ThumbSize);
            packed[i/2]|=(byte)(map.Cells[x+y*map.Width]<<((i%2)*4));
        }
        return packed;
    }
    readonly Dictionary<string,(SlotSummary Card,ImageTexture Image)> slotPreviews=new();
    void DrawSavedLand(string slot,SlotSummary card,int y){
        if(card.Terrain is not {Length:ThumbSize*ThumbSize/2} terrain||card.Width<1||card.Height<1)return;
        if(!slotPreviews.TryGetValue(slot,out var preview)||!ReferenceEquals(card,preview.Card)){
            preview.Image?.Dispose();
            int[] colors=[0x38747a,0xb4c98e,0x538262,0x727e72,0xa5a68e];
            byte[] rgb=new byte[ThumbSize*ThumbSize*3];
            for(int i=0;i<ThumbSize*ThumbSize;i++){
                int tile=terrain[i/2]>>((i%2)*4)&15;
                if(tile>=colors.Length)return;
                int c=colors[tile];
                rgb[3*i]=(byte)(c>>16);rgb[3*i+1]=(byte)(c>>8);rgb[3*i+2]=(byte)c;
            }
            using var image=Image.CreateFromData(ThumbSize,ThumbSize,false,Image.Format.Rgb8,rgb);
            slotPreviews[slot]=preview=(card,ImageTexture.CreateFromImage(image));
        }
        float factor=72f/Math.Max(card.Width,card.Height),w=card.Width*factor,h=card.Height*factor;
        DrawTextureRect(preview.Image,new Rect2(244-w/2,y+42-h/2,w,h),false);
    }
    readonly Dictionary<string,(long Stamp,long Bytes,SlotSummary? Summary)> slotCards=new();
    static void WriteSlot(string path,World snapshot){
        long bytes=Storage.Write(path,snapshot);
        try{
            var card=new SlotSummary(File.GetLastWriteTimeUtc(path).Ticks,bytes,snapshot.Tick,snapshot.Seed,
                snapshot.Maps.Length,snapshot.People.Count,snapshot.Sects.Count,MapThumbnail(snapshot.Maps[0]),
                snapshot.Maps[0].Width,snapshot.Maps[0].Height);
            File.WriteAllBytes(path+".summary.json",System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(card));
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or NotSupportedException){
            // The save itself is complete. Losing the hint must never prevent loading it.
        }
    }
    SlotSummary? SlotInfo(string path,long stamp,long bytes){
        if(slotCards.TryGetValue(path,out var cached)&&cached.Stamp==stamp&&cached.Bytes==bytes)return cached.Summary;
        SlotSummary? card=null;
        try{
            var info=new FileInfo(path+".summary.json");
            if(info.Exists&&info.Length<=4096){
                var value=System.Text.Json.JsonSerializer.Deserialize<SlotSummary>(File.ReadAllBytes(info.FullName));
                if(value!=null&&value.Stamp==stamp&&value.Bytes==bytes&&value.Tick>=0&&value.People>=0&&value.Sects>=0&&
                    value.Maps is >=1 and <=6)card=value;
            }
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or NotSupportedException){}
        slotCards[path]=(stamp,bytes,card);
        return card;
    }
    static string SlotTitle(string slot)=>slot switch{
        "slot1"=>"卷一","slot2"=>"卷二","slot3"=>"卷三","quick"=>"快捷存档","exit"=>"退出存档",_=>slot
    };
    void RequestSave(string slot,bool quitAfterSave=false){
        // Some frame-indexed probes immediately mutate the world or load the
        // file on the very same stack. They need the synchronous writer.
        if(!quitAfterSave&&capture.Length>0&&command is not ("map-visit" or "play" or "century")){Save(slot);return;}
        // The map-job gate stops input and ticks while the encoder reads the
        // world. Never serialize live, mutating collections on another thread.
        var frozen=world;
        string path=PathFor(slot);
        writingSlot=true;exitPending=quitAfterSave;
        StartMapJob("保存卷宗",()=>{
            mapStage="正在整理并写入山河、修士和宗门记录";
            WriteSlot(path,frozen);
            return frozen.Tick;
        },tick=>{
            if(quitAfterSave)GetTree().Quit();
            else Notice("已保存至"+SlotTitle(slot)+"  ·  "+Date(tick));
        });
    }
    void Save(string slot){
        try{
            WriteSlot(PathFor(slot),world);
            Notice("已保存至"+SlotTitle(slot)+"  ·  "+Date(world.Tick));
        }catch(Exception e){Notice("保存失败 · "+e.Message);GD.PushError(e.ToString());}
    }
    void ReadSlot(string slot,bool backup=false){
        string file=PathFor(slot)+(backup?".bak":"");
        StartMapJob("读取卷宗",()=>Storage.Read(file,rules),next=>RestoreWorld(next,slot));
    }
    void Load(string slot){
        try{
            string? resource=slot switch{
                "sample"=>"Sample","millennium"=>"Millennium","courts"=>"CourtPreview",_=>null
            };
            var next=resource==null?Storage.Read(PathFor(slot),rules):
                Storage.Decode(Godot.FileAccess.GetFileAsBytes("res://Data/"+resource+".wxs"),rules);
            RestoreWorld(next,slot);
        }catch(Exception e){
            if(view==Page.Confirm)Back();
            Notice("未读取 · "+Short(e.Message,53));GD.PrintErr(e.Message);
        }
    }
    void RestoreWorld(World next,string slot){
        inArena=false;trackedWar=null;watched=null;
        spearTraining=false;DiscardTerrain();dynastyId=0;world=next;selected=following=0;seed=world.Seed;speed=0;carry=0;previousConfig=null;
        greetingPanel=false;live=true;Open(Page.Game);SwitchMap(world.StartMap);resume=1;
        ResetControlView();
        if(world.Get(world.PossessedId) is {} held){
            FocusControl(held);
            Notice("仍附身于"+held.Name+"  ·  按 0 继续，F 退出附身");
        }else if(slot=="sample"){Open(Page.Books);Notice("示例已打开  ·  点已故修士读传，点在世修士跟随");}
        else if(slot=="millennium"){
            OpenDynasty(world.Annals.FirstOrDefault(e=>e.Kind=="两宗"&&world.CourtById(e.Court)==null)?.Court??0);
            Notice("千年兴衰  ·  加速规则下自行推演。点战争看历次战报。");
        }else if(slot=="courts"&&world.Campaigns.FirstOrDefault() is {} war){
            FocusCampaign(war);
            Notice("空格继续  ·  拖动或缩放可停止跟随  ·  V 查战争");
        }else Notice("读档成功，按空格继续");
    }
    public override void _Notification(int what){
        if(what!=NotificationWMCloseRequest||capture!=""||exitPending)return;
        if(!live||world==null){GetTree().Quit();return;}
        // Let an in-flight job finish before saving. Repeated close requests
        // must not rotate the same exit backup twice or discard a failed save.
        if(MapBusy){closeAfterJob=true;return;}
        CompleteTimeline();
        RequestSave("exit",quitAfterSave:true);
    }
    void Saves(){
        Modal(live?"存档与读取":"读取存档",live?$"当前  ·  {Date(world.Tick)}     在世 {world.People.Count:N0} 人     宗门 {world.Sects.Count:N0}     种子 {world.Seed}":
            "选择一卷，继续推演。",170,76,1100,748);
        string[] slots=["slot1","slot2","slot3","quick","exit"];
        string[] hints=["手动存档","手动存档","手动存档","F5  /  F9","自动保留"];
        for(int i=0;i<slots.Length;i++){
            int y=200+96*i;
            string slot=slots[i],title=SlotTitle(slot),path=PathFor(slot);
            var file=new FileInfo(path);
            bool has=file.Exists,hot=new Rect2(256,y,928,84).HasPoint(pointer);
            if(hot||has)SoftBox(207,y+2,974,80,new Color(celadon,hot?.8f:.42f),14);
            if(!has)Emblem("存档",244,y+43,27,mute);
            T(334,y+36,title,22,has?jade:ink,115,1,true);
            T(334,y+65,hints[i],15,mute,115,1);
            if(has){
                long bytes=file.Length;
                var summary=SlotInfo(path,file.LastWriteTimeUtc.Ticks,bytes);
                string size=bytes<1048576?$"{bytes/1024d:0.#} KiB":$"{bytes/1048576d:0.#} MiB";
                string time=file.LastWriteTime.ToString("yyyy-MM-dd    HH:mm:ss");
                if(summary!=null){
                    DrawSavedLand(slot,summary,y);
                    T(398,y+26,Date(summary.Tick),20,jade,300,0,true);
                    T(398,y+52,$"{summary.Maps} 界    ·    在世 {summary.People:N0} 人    ·    {summary.Sects:N0} 宗",16,ink,314);
                    T(398,y+74,time,15,mute,217);
                    T(716,y+25,"种子 "+summary.Seed,14,mute,146,2);
                    T(716,y+74,size,14,mute,111,2);
                }else{
                    T(398,y+37,time,18,ink,300);
                    T(398,y+64,size,16,mute,300);
                }
            }else T(398,y+49,"空卷",19,mute,256,0,true);
            if(live&&i<4)Btn(735,y+21,107,42,has?"覆盖此卷":"保存至此",()=>{
                if(has)Ask($"将覆盖「{title}」并保留上一份备份。",()=>RequestSave(slot));else RequestSave(slot);
            });
            if(has)Btn(854,y+21,125,42,"读取",()=>{
                if(live)Ask($"读取「{title}」会替换当前世界，未保存的进度会丢失。",()=>ReadSlot(slot));else ReadSlot(slot);
            },1,18);
            if(File.Exists(path+".bak")){
                string previousTime=File.GetLastWriteTime(path+".bak").ToString("yyyy-MM-dd HH:mm");
                Btn(991,y+9,180,36,"读取上次备份",()=>Ask($"读取「{title}」的备份（{previousTime}）"+(live?"并替换当前世界？":"？"),()=>ReadSlot(slot,true)));
                T(1081,y+68,previousTime,15,mute,179,1);
            }
            Line(204,y+89,980,line);
        }
        string root=Path.GetFullPath(saveRoot);
        Btn(256,721,162,44,"打开存档目录",()=>{if(Directory.Exists(root))OS.ShellOpen(root);else Notice("没有找到此目录");});
        T(445,737,"覆盖后保留上一份备份。退出游戏时会自动保存至「退出存档」。",16,ink,730);
        T(445,767,Short(root,73),15,mute,730);
    }
}
