using Godot;
using WenXian.Sim;

namespace WenXian.Game;

public partial class Main {
    const ulong MapTransitionMinimumMs=220;
    World? shownWorld;
    int shownMap;
    Vector2 shownCamera;
    float shownZoom;
    Region? arrivingMap;
    int arrivingRoads;
    ulong transitionRequestedAt,transitionDrawnAt;
    bool transitionStarted;
    Task<Image>? arrivingField;
    Task<WildAtlasPixels>? arrivingAtlas;
    readonly record struct MountainUpload(string Key,WildPiece Piece,int Relic=-1);
    Queue<MountainUpload>? arrivingMountain;
    Task<WildImagePixels>? arrivingMountainPixels;
    MountainUpload mountainUpload;
    Queue<(int Kind,int Count)>? arrivingRigs;
    ulong nextRigAt;

    bool MapBusy=>mapJob!=null||arrivingMap!=null;
    bool ChangingMap=>live&&view==Page.Game&&terrainBrush==null&&shownWorld==world&&shownMap!=current;

    bool BeginMapTransition(){
        if(!ChangingMap||MapBusy)return false;
        arrivingMap=world.Maps[current];
        transitionRequestedAt=Time.GetTicksMsec();
        transitionStarted=false;transitionDrawnAt=0;
        panning=inspectOnRelease=false;
        ResetFields();hits.Clear();ForgetCandidates();
        QueueRedraw();
        return true;
    }

    void PollMapTransition(){
        if(arrivingMap is not {} destination)return;
        QueueRedraw();
        ulong now=Time.GetTicksMsec();
        // A minimized window may skip its canvas callback entirely.
        if(transitionDrawnAt==0&&now-transitionRequestedAt<100)return;
        try{
            // Submit the cover before releasing its old scene. The encoder
            // only reads published arrays, while all realms keep simulating.
            if(!transitionStarted){
                transitionStarted=true;
                ReleaseMapScenery();
                {
                    arrivingRoads=SurveyRoadCells(destination);
                    var source=CaptureField(destination);
                    arrivingField=Task.Run(()=>PrepareField(source));
                    if(world.IsGreatWild(current)){
                        arrivingAtlas=Task.Run(ReadWildAtlas);
                        var kinds=world.BeastsOn(current).Select(beast=>beast.Kind).Distinct().Order().ToArray();
                        int bosses=kinds.Count(kind=>kind<8),patrols=kinds.Length-bosses;
                        arrivingRigs=new(kinds.Select(kind=>(kind,kind<8?bosses:patrols)));
                        nextRigAt=0;
                    }
                }
            }
            // Upload once per frame under the cover. The preparation tasks only
            // own CPU images, so every realm can advance while they run.
            if(arrivingAtlas is {} atlas){
                if(!atlas.IsCompleted){PrepareNextRig(now);return;}
                arrivingAtlas=null;
                using var pixels=atlas.GetAwaiter().GetResult();
                InstallWildAtlas(pixels);
                // All three territories remain reachable by a single wheel
                // gesture or drag. Prepare the current view first, followed by
                // the rest, while the transition still owns texture uploads.
                var territories=VisibleTerritoryPieces()
                    .Concat(wildPieces.Where(pair=>WildStage.Rigged(pair.Value.Kind)).Select(pair=>pair.Key)).Distinct()
                    .Select(key=>new MountainUpload(key,wildPieces[key]));
                var relics=RemainKeys.Select((key,index)=>new MountainUpload(key,DescribeRemains(index),index));
                arrivingMountain=new Queue<MountainUpload>(territories.Concat(relics));
                StartNextMountainImage();
                return;
            }
            if(arrivingMountainPixels is {} image){
                if(!image.IsCompleted){PrepareNextRig(now);return;}
                arrivingMountainPixels=null;
                using var pixels=image.GetAwaiter().GetResult();
                if(mountainUpload.Relic>=0)InstallRemains(mountainUpload.Relic,mountainUpload.Piece,pixels);
                else InstallTerritory(mountainUpload.Key,pixels);
                StartNextMountainImage();
                return;
            }
            if(arrivingField is {} work){
                if(!work.IsCompleted){PrepareNextRig(now);return;}
                arrivingField=null;
                using var prepared=work.GetAwaiter().GetResult();
                fieldTexture=ImageTexture.CreateFromImage(prepared);
                fieldRegion=destination;fieldRoads=arrivingRoads;
                // Give the upload its own frame before submitting the new scene.
                return;
            }
            if(arrivingRigs is {Count:>0}){PrepareNextRig(now);return;}
            arrivingRigs=null;
            if(world.IsGreatWild(current)&&remainsMap!=destination){
                EnsureRemains(destination);
                return;
            }
            ulong started=transitionDrawnAt!=0?transitionDrawnAt:transitionRequestedAt;
            if(now-started<(borderCover!=null?650UL:MapTransitionMinimumMs))return;
        }catch(Exception e){
            DiscardMapPreparation();
            ReleaseMapScenery();
            current=shownMap;camera=shownCamera;zoom=shownZoom;following=0;
            EndPlacement();textured=null;
            Notice("未能进入「"+destination.Name+"」，已返回原地图");
            GD.PrintErr(e);
        }
        shownMap=current;
        arrivingMap=null;borderCover=null;
        if(closeAfterJob){closeAfterJob=false;RequestSave("exit",quitAfterSave:true);}
    }
    void PrepareNextRig(ulong now){
        // Stage each current skinned model separately behind the loading cover.
        // A fast wheel movement can bring several species into view at once.
        if(now<nextRigAt||arrivingRigs is not {} rigs||!rigs.TryDequeue(out var item))return;
        LiveWilds.PrepareKind(item.Kind,item.Count);
        nextRigAt=Time.GetTicksMsec()+33;
    }
    void StartNextMountainImage(){
        if(arrivingMountain is not {} remaining)return;
        if(!remaining.TryDequeue(out var next)){
            arrivingMountain=null;
            return;
        }
        mountainUpload=next;
        bool relic=next.Relic>=0;
        string path=(relic?RemainsBase:TerritoryBase)+next.Key+".png";
        arrivingMountainPixels=Task.Run(()=>ReadWildTile(path,next.Piece,relic?.8f:.36f));
    }
    void DiscardMapPreparation(){
        DiscardPrepared(ref arrivingField);
        DiscardPrepared(ref arrivingAtlas);
        DiscardPrepared(ref arrivingMountainPixels);
        arrivingMountain=null;
        arrivingRigs=null;
    }
    static void DiscardPrepared<T>(ref Task<T>? job) where T:IDisposable {
        if(job is {} unfinished)_=DiscardAsync(unfinished);
        job=null;
    }
    static async Task DiscardAsync<T>(Task<T> work) where T:IDisposable {
        try{using var image=await work.ConfigureAwait(false);}
        catch(Exception error){GD.PrintErr(error);}
    }

    void DrawMapTransition(Region destination){
        if(transitionDrawnAt==0){
            transitionDrawnAt=Time.GetTicksMsec();
            floor.Visible=false;wing?.Reset();
        }
        if(borderCover is {} trip){DrawBorderTravel(trip,true);return;}
        float elapsed=(Time.GetTicksMsec()-transitionDrawnAt)/1000f;
        FillDisplay(page);
        Vector2 center=new(720,380);
        DrawArc(center,42,0,Mathf.Tau,48,new Color(mute,.24f),1,true);
        float angle=elapsed*5.5f-Mathf.Pi/2;
        DrawArc(center,42,angle-1.3f,angle,20,jade,2,true);
        var light=center+Vector2.FromAngle(angle)*42;
        Rhombus(light.X,light.Y,4,jade);
        DrawTextureRectRegion(art.Atlas,new Rect2(692,356,56,48),art.CompassRose.Region);
        T(720,481,destination.Name,36,jade,680,1,true);
        T(720,524,arrivingField!=null||arrivingAtlas!=null||arrivingMountain!=null||arrivingRigs is {Count:>0}?"正在铺展山河":"正在切换地图",18,mute,680,1);
    }
}
