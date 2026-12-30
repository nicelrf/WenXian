using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main
{
    int worldSide;
    readonly HashSet<int> paintedMaps=new();
    void WorldSizes(){
        T(270,88,"世界尺寸",18,ink);
        T(270,111,"应用至人界",15,mute);
        for(int i=0;i<Region.Sizes.Count;i++){
            var (name,side)=Region.Sizes[i];
            int x=362+i*164;
            bool active=drafts.All(d=>d.Width==side&&d.Height==side);
            bool hot=Hit(x,58,154,68,()=>ChooseSize(side));
            if(active||hot){
                SoftBox(x+3,58,148,65,active?new Color(jade,.13f):new Color(ink,.07f));
                Line(x+22,124,110,active?jade:mute);
                if(active){
                    Rhombus(x+77,124,6,jade);
                    DrawCircle(new(x+77,124),1.5f,paperInset);
                }
            }
            Fill(x-5,72,1,40,new Color(mute,.25f));
            T(x+77,87,name,active?24:21,active?jade:ink,148,1,true);
            T(x+77,111,$"{side} × {side}",16,active?jade:mute,148,1);
            if(hot)Hint(name+"  ·  各界统一尺寸",$"{drafts.Count} 界共 {drafts.Count*side*side:N0} 格。"+
                (side>=1000?"大地图生成、重勘道路及读档耗时更久。":"也可在下方单独调整某一界的宽和高。"));
        }
    }
    void ChooseSize(int side){
        bool HandDrawn(int id)=>drafts[id].Imported||paintedMaps.Contains(id);
        bool shrinking=Enumerable.Range(0,drafts.Count).Any(i=>HandDrawn(i)&&
            (drafts[i].Width>side||drafts[i].Height>side));
        void Apply(){
            var maps=drafts.ToArray();
            int redraw=maps.Count(m=>m.Width!=side||m.Height!=side);
            RunMapJob(redraw*side*side,"生成山河",()=>{
                int done=0;
                for(int i=0;i<maps.Length;i++){
                    var old=maps[i];
                    if(old.Width==side&&old.Height==side)continue;
                    mapStage=$"{old.Name}   ·   {side} × {side} 格     {++done} / {redraw}";
                    var g=climates[i];
                    if(HandDrawn(i)){
                        // Keep imported terrain and painted changes together, including
                        // single-tile classes that blending would turn into another biome.
                        var cells=new byte[side*side];
                        for(int y=0;y<side;y++)for(int x=0;x<side;x++)
                            cells[y*side+x]=old.Cells[((2*y+1)*old.Height/(2*side))*old.Width+(2*x+1)*old.Width/(2*side)];
                        maps[i]=Region.Generate(old.Seed-104729*i,i,side,side,pixels:cells);
                        maps[i].Imported=old.Imported;
                    }else maps[i]=Region.Generate(old.Seed-104729*i,i,side,side,g.Sea,null,g.Roughness,g.Forest,g.Mountains);
                }
                return maps;
            },result=>{
                worldSide=side;
                drafts.Clear();drafts.AddRange(result);PickDraft(pageMap);
            });
        }
        if(shrinking)Ask("缩小导入图或手绘地图可能丢失细节，确定调整各界尺寸？",Apply);
        else Apply();
    }

    // Simulation and plain arrays may be built off-thread. Only the main
    // thread touches controls, textures, live map selection or the camera.
    const int BackgroundCells=1_000_000;
    Task<Action>? mapJob;
    string mapTitle="";
    volatile string mapStage="";
    ulong mapStarted;
    void RunMapJob<T>(int area,string title,Func<T> build,Action<T> accept){
        if(area<BackgroundCells){accept(build());return;}
        StartMapJob(title,build,accept);
    }
    void StartMapJob<T>(string title,Func<T> build,Action<T> accept){
        mapTitle=title;mapStage="";mapStarted=Time.GetTicksMsec();
        toastLife=0;ResetFields();hits.Clear();
        mapJob=Task.Run<Action>(()=>{
            var result=build();
            return ()=>accept(result);
        });
        QueueRedraw();
    }
    void PollMapJob(){
        if(mapJob is {IsCompleted:true} finished){
            bool exiting=exitPending,close=closeAfterJob;
            mapJob=null;writingSlot=exitPending=closeAfterJob=false;
            try{
                finished.GetAwaiter().GetResult()();
                if(close)RequestSave("exit",quitAfterSave:true);
            }catch(Exception e){
                string message=mapTitle+"失败 · "+Short(e.Message,53);
                if(exiting){
                    if(view==Page.Confirm)Back();
                    Ask(message+"。放弃未保存的进度并退出？",()=>GetTree().Quit());
                }else Notice(message);
                GD.PrintErr(e);
            }
        }
        QueueRedraw();
    }
    void MapProgress(){
        double seconds=(Time.GetTicksMsec()-mapStarted)/1000d;
        FillDisplay(paperInset);
        Panel(404,306,632,288,true);
        DrawTextureRectRegion(art.Atlas,new Rect2(693,329,54,48),art.CompassRose.Region);
        SealText(720,421,mapTitle,36,jade,568,1);
        string stage=mapTitle switch{
            "保存卷宗"=>"正在整理山河、修士与宗门记录",
            "读取卷宗"=>"正在核对卷宗，还原山河与人物",
            "重勘道路"=>"正在核对地形、矿脉与通行路线",
            _=>"正在生成地貌、灵气与矿脉"
        };
        T(720,463,mapStage.Length>0?mapStage:stage,18,ink,572,1);
        Line(488,501,464,new Color(mute,.38f));
        float center=720-196*(float)Math.Cos(seconds*2);
        Fill(center-36,500,72,2,jade);DrawCircle(new(center,501),4,jade,true,-1,true);
        T(720,549,$"已用 {seconds:0.0} 秒",16,mute,520,1);
    }
}
