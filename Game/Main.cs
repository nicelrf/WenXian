using Godot;
using System.Globalization;
using WenXian.Sim;
using static WenXian.Sim.Lore;
using GFile=Godot.FileAccess;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main : Node2D
{
    enum Page { Game, Home, Roster, Chronicle, Books, Story, Library, Law, Settings, Saves, Confirm, Places, Help, Create, Gates, Terrain, Variants, Brush, Temperament, Sea, School, Cultivation, Custom, Treasury, Exchange, Sects, Compound, Picture, Wardrobe, Duels, Armory, Teaching, Field, Dynasty, Realm, Wars, WorldSeed, Divine, Possession, LifeLedger, GreatWild, Medicine, GeoAtlas, SectFlags, Meet, Produce }
    Page view=Page.Home;
    bool openedFromHome;
    bool OnCover(Page page)=>page switch{
        Page.Home or Page.Create or Page.WorldSeed or Page.Variants=>true,
        Page.Settings=>setup,
        Page.Help or Page.Saves=>openedFromHome,
        _=>!live&&page!=Page.Game
    };
    World world=null!;
    Rules rules=null!;
    PixelArt art=null!;
    readonly SpriteBatch batch=new(4096);
    FigureMask? figureMask;
    int seed=418,selected,following,speed=1,resume=1,part,index,sub,storyId,lawId;
    double carry,uiAge;
    float zoom=1.55f;
    V camera=new(-160,-45);
    V pointer,prev;
    bool inspectOnRelease,inspectDouble;
    V inspectPress;
    bool panning,labels=true,live,running=true;
    double toastLife;
    string toast="",command="",dialogText="",saveRoot="",filter="",capture="";
    int captureFrame;
    Action? decision;
    Action<float>? slide;
    public override void _Input(InputEvent ev){
        // A key can be released during the asynchronous F5 write. Don't
        // mutate the frozen world, just clear the local keyboard latch.
        if(ev is InputEventKey {Pressed:false} up&&MapBusy)heldDirections.Remove(up.Keycode);
        if(MapBusy){GetViewport().SetInputAsHandled();return;}
        // Keep submission and returning to the menu in the same queue as button clicks.
        if(ev is InputEventKey {Pressed:true,Keycode:Key.Enter or Key.KpEnter or Key.Escape} && EditingStones){
            GetViewport().SetInputAsHandled();
            _UnhandledInput(ev);
            return;
        }
        if(slide==null)return;
        ForgetCandidates();
        if(ev is InputEventMouseButton b&&!b.Pressed||view!=Page.Settings){slide=null;return;}
        if(ev is InputEventMouseMotion mm){
            if((mm.ButtonMask&MouseButtonMask.Left)==0){slide=null;return;}
            slide(mm.Position.X-Position.X);QueueRedraw();
        }
    }
    readonly FontFile body=new(),serif=new(),brushScript=new();
    readonly List<(Rect2 r,Action action)> hits=new();
    readonly List<(V v,int id,bool tiny)> rendered=new(10000);
    readonly List<(V v,Actor a,Facing facing,bool flying)> agents=new(10000);
    readonly List<LineEdit> fields=new();
    readonly List<string> fieldKeys=new();
    int used;
    // Shared UI colours. World markers and combat effects keep their own contrast.
    static readonly Color ink=new("252b29"),mute=new("56605c"),page=new("f6f3ec"),red=new("a94433"),
        jade=new("315e50"),celadon=new("dce9df"),line=new("cdcac0"),paperInset=new("edeae2"),
        tilePaper=new("ebe7de"),paperField=new("fcfaf6"),ochre=new("85571f"),fadedInk=new("69716c");
    readonly Color dark=new("203731"),gold=new("f3cd86"),silver=new("ceded7"),white=new("fffdf7"),sun=new("f5b662");
    public override void _Ready(){
        GetWindow().FocusExited+=OnControlFocusLost;
        TreeExiting+=StopTimeline;
        TreeExiting+=DiscardMapPreparation;
        TreeExiting+=herbs.Release;
        TreeExiting+=()=>produceArt?.Dispose();
        TreeExiting+=DisposePaving;
        TreeExiting+=()=>geoPreview?.Dispose();
        if(DisplayServer.GetName()!="headless")WarmTimeline();
        TreeExiting+=()=>{wing?.Dispose();wing=null;lifeSheet?.Texture.Dispose();tourCraft?.Dispose();};
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        LoadFolio();
        TextureFilter=TextureFilterEnum.Nearest;
        rules=new Rules(GFile.GetFileAsString("res://Data/rules.json"));setupConfig=new(rules.Default);
        // Older executables cannot resume an active possession. Keep their slots separate.
        saveRoot=ProjectSettings.GlobalizePath("user://m6/v"+Storage.Version);
        foreach(string argument in OS.GetCmdlineUserArgs()){
            if(argument.StartsWith("--capture="))capture=argument[10..];
            if(argument.StartsWith("--scenario="))command=argument[11..];
        }
        art=new PixelArt();
        // Decode and build the scaled gate textures during startup. A fast
        // fly-by must not run two Lanczos resizes on the first visible frame.
        if(World.SecretRealmsEnabled)dynastySheet=new DynastySheet();
        armArt=new WeaponArt();
        if(DisplayServer.GetName()!="headless")tourCraft=LoadTourCraft();
        InitGround();
        InitMapLayers();
        if(DisplayServer.GetName()!="headless"){
            figureMask=new(this,art);
            deviceIcons=new(this);
            Sky.PreloadMapActors();
            (attackEffects??=new()).PreparePaper(distantEffects);
            attackEffects.RelicStage=Sky;
            // Patrol effects use the same sheets on human maps and in the mountains.
            LoadBossInk();
            lifeSheet=new WildSheet();
            LiveWilds.Prime();
        }
        if(capture.Length==0){GetTree().AutoAcceptQuit=false;Directory.CreateDirectory(saveRoot);seed=Random.Shared.Next(1,99999999);}
        bool demo=capture.Length>0&&command is "bench" or "start" or "";
        world=new World(seed,demo?300:0,rules);
        if(capture.Length>0){
            Directory.CreateDirectory(capture);
            saveRoot=System.IO.Path.Combine(capture,"fixture");
            Directory.CreateDirectory(saveRoot);
            measureSavedCalendar=command=="play"&&OS.GetCmdlineUserArgs().Contains("--measure-saved-calendar");
            if(command is not ("narrow" or "two-way" or "ramble-10000" or "ramble-switch" or "fps-settings"))Engine.MaxFps=command is "battle-pace" or "bench" or "scale" or "crowd" or "arrival" or "play" or "map-resources" or "command-hud" or "possess-live"?60:30;
        }
        GetWindow().SizeChanged+=ResizeDisplay;
        LoadDisplaySettings();
        ResizeDisplay();
        WatchPresentation();
        StartMusic();
        if(capture.Length>0&&command is "bench" or "arrival" or "scale" or "crowd")EnterWorld();
        GD.Print("WENXIAN READY · ",world.People.Count," · ",rules.Fields.Length," rules");
    }
    void EnterWorld(){
        ForgetCandidates();
        ResetControlView();
        highlightCell=highlightMap=-1;herbNames=false;
        produceMark=produceMarkMap=-1;
        bondList=null;littleHud=true;barMenu=rateMenu=fullLife=false;
        inArena=false;trackedWar=null;watched=null;
        spearTraining=false;dynastyId=0;showLeagues=false;EndPlacement();DiscardTerrain();
        turns.Clear();previousConfig=null;live=true;view=Page.Game;selected=following=0;part=index=0;speed=resume=1;carry=0;zoom=.95f;camera=new(0,25);
        SwitchMap(world.StartMap);
        Notice("单击修士，按 F 附身  ·  双击查看  ·  拖动平移  ·  空格暂停");
    }
    bool speedNotice;
    void Notice(string s,bool untilSpeedChange=false){toast=s;toastLife=3.5;speedNotice=untilSpeedChange;}
    void Open(Page next){
        if(next!=Page.Game){ClearHeldDirections();controlPicker=0;}
        if(next==Page.Game&&greetingPanel){
            greetingPanel=false;
            if(world?.GreetingActive==true)world.CancelGreeting();
        }
        if(view==Page.LifeLedger&&next!=view){openedLife=null;handlers.Clear();}
        if(view==Page.GeoAtlas){PickGeo(null);geoRows=null;}
        rateMenu=barMenu=false;
        dodgeGuide=null;
        EndPlacement();cachedRows=null;
        if(next==Page.Home&&view==Page.Game){
            toastLife=0;
            if(capture.Length==0)seed=Random.Shared.Next(1,99999999);
        }
        if(next is Page.Help or Page.Saves)openedFromHome=view==Page.Home;
        if(next==Page.Settings){
            setup=view==Page.Home;
            settingsOrigin=view;
            originIndex=index;originSub=sub;originFilter=filter;
            settingsTab=SettingsTab.General;
            hits.Clear();
        }
        if(view==Page.Settings&&next!=Page.Settings)ClearRuleEditor();
        compassOpen=false;view=next;index=sub=0;filter="";ResetFields();
        if(next==Page.Places||next==Page.Gates){browse=current;gateFrom=-1;placeList=null;}
        if(next==Page.Chronicle)ResetChronicle();
        if(next==Page.Help)helpSection=0;
    }
    void Back(){
        if(view==Page.SectFlags){CloseSectFlags();return;}
        if(view==Page.LifeLedger){BackLife();return;}
        if(view==Page.Divine){LeaveDivine(()=>Open(Page.Game));return;}
        if(view==Page.Game&&controlPicker!=0){controlPicker=0;return;}
        if(view==Page.Game&&world.GreetingActive){world.CancelGreeting();Notice("已取消招呼");return;}
        if(view==Page.Game&&controlAim){controlAim=false;toastLife=0;return;}
        if(ReturnToDirectory())return;
        if(view==Page.Game&&dodgeGuide!=null){dodgeGuide=null;toastLife=0;return;}
        if(Arena){ExitArena();return;}
        if(view==Page.Armory&&demonstration!=null){demonstration=null;return;}
        if(view==Page.Armory&&carePiece!=null&&world.Get(selected) is {} holder){CloseCare(holder);return;}
        if(view==Page.Armory&&presenting!=null&&world.Get(selected) is {} giver){CloseGift(giver);return;}
        if(view==Page.Exchange){CloseExchange();return;}
        if(view==Page.Wardrobe){hits.Clear();ResetFields();view=robeOrigin;toastLife=0;return;}
        if(view==Page.Picture){hits.Clear();view=Page.Game;return;}
        if(view==Page.Compound){Open(compoundOrigin);index=compoundPage;return;}
        if(view==Page.Custom){Open(Page.Game);TogglePlacement();return;}
        if(view==Page.Sea){Open(seaOrigin);index=seaIndex;return;}
        if(view==Page.Temperament){Open(Page.Game);index=traitOrigin;return;}
        if(view==Page.Brush){CancelBrush();return;}
        if(view==Page.Variants){ClearVariants();Open(Page.Create);return;}
        if(view==Page.Create){ClearDrafts();Open(Page.Home);return;}
        if(view==Page.WorldSeed){toastLife=0;Open(Page.Create);return;}
        if(openedFromHome&&view is Page.Help or Page.Saves){Open(Page.Home);return;}
        if(view==Page.Terrain){ClearDrafts();Open(Page.Game);return;}
        if(ManagingSupply){ToggleSupply();return;}
        if(view==Page.Settings){
            if(settingsTab==SettingsTab.Developer&&BackInRules())return;
            else if(settingsTab!=SettingsTab.General)ShowSettingsTab(SettingsTab.General);
            else CloseSettings();
            return;
        }
        if(view==Page.Home&&live){Open(Page.Game);return;}
        if(view==Page.Duels&&duelDetail!=null){duelDetail=null;return;}
        if(view==Page.Game){
            if(rateMenu)rateMenu=false;
            else if(compassOpen)compassOpen=false;
            else if(barMenu)barMenu=false;
            else if(placing)EndPlacement();
            else if(AtlasShown)ToggleMapTools();
            else if(Inspecting&&part==9&&copyWriting)OpenPouch(5);
            else if(Inspecting&&part==PouchBookPart)ReturnToPouch();
            else if(Inspecting&&part==GrantPart)BackFromGrant();
            else if(Inspecting&&world.PossessedId!=0)CloseProfile();
            else if(world.Get(world.PossessedId) is {} held){
                if(Marked(held)!=null)ClearControlTarget(held);
                else if(following!=held.Id)FocusControl(held);
            }
            else if(Inspecting&&part is 7 or 8 or 9 or FatePart)part=index=0;
            else selected=following=0;
            return;
        }
        if(view==Page.Confirm){view=previous;decision=null;hits.Clear();ResetFields();return;}
        if(view==Page.Chronicle&&BackInChronicle())return;
        if(view==Page.Story){Open(Page.Books);return;}
        if(view==Page.Law){Open(lawOrigin);index=lawOriginIndex;if(view==Page.School){filter=schoolSearch;sub=lawOriginTab;}return;}
        Open(live?Page.Game:Page.Home);
    }
    Page previous;
    void Ask(string question,Action yes){
        EndPlacement();previous=view;decision=yes;dialogText=question;view=Page.Confirm;ResetFields();
    }
    void Speed(int n){
        if(world?.PossessedId>0){resume=1;n=n>0?1:0;}
        n=Math.Clamp(n,0,speedLimit);
        if(speed>=DefaultSpeedLimit&&n<speed){
            // Preserve interpolation without catching up at the previous rate.
            carry%=1;
            if(scheduledSteps>=0){pendingCarry%=1;scheduledSteps=0;}
        }
        if(n==0)ClearHeldDirections();
        if(speedNotice&&speed!=n)toastLife=0;
        if(n>0)resume=n;speed=n;
    }
    void Select(int id,bool? focus=null,bool showProfile=true){
        if(world.Get(id) is {} p){
            if(inArena&&p.Encounter is not {CampaignId:0})ExitArena();
            Open(Page.Game);part=0;selected=id;littleHud=true;
            controlSheet=showProfile&&id==world.PossessedId;
            weave.Prepare(p,world.Seed);
            // Looking up a name does not open a mine or a room.
            if(focus??(following==id||p.InMine<0&&world.IndoorAt(p)==null))FollowPerson(p);
            else{following=0;RevealPerson(p);}
        }else if(world.Books.Any(b=>b.Id==id)){storyId=id;Open(Page.Story);}
        else Notice("故人未曾立传，仅留当年事迹");
    }
    void FollowPerson(Actor p){
        following=p.Id;zoom=Math.Max(zoom,1.17f);Track(p);
    }
    void ToggleFollow(Actor p){
        if(following==p.Id)following=0;
        else FollowPerson(p);
    }
    void Track(Actor a){
        int here=world.OnMap(a);
        current=here<0?world.Area[a.Site]:here;
        if(a.InMine>=0&&(a.Rescue==null||FieldTime<a.Rescue.Grip)){
            var peak=world.Sites[a.InMine];camera=new(peak.X+FollowOffset/zoom,peak.Y-22);return;
        }
        if(ArenaCamera(a))return;
        if(TrackBattle(a))return;
        if(a.Pilot!=null||world.DirectWalking(a)){
            var foot=world.DisplayMotion(a,Math.Min(carry,1));
            camera=new((float)foot.X+FollowOffset/zoom,(float)foot.Y);return;
        }
        if(AtFormation(a) is {} point){camera=new(point.X+FollowOffset/zoom,point.Y);return;}
        var pos=world.Where(a,Math.Min(carry,1));camera=new((float)pos.X+FollowOffset/zoom,(float)pos.Y);
    }
    void ResetFields(){slide=null;foreach(var f in fields){f.ReleaseFocus();f.Visible=false;}fieldKeys.Clear();}
    LineEdit Entry(string key,string text,float x,float y,float width,Action<string> changed,int len=16,int font=18,Action<string>? submitted=null){
        int n=used++;
        if(n==fields.Count){
            var f=new LineEdit{ContextMenuEnabled=true,SelectAllOnFocus=true};
            f.AddThemeFontOverride("font",body);
            f.AddThemeColorOverride("font_color",ink);
            f.AddThemeColorOverride("caret_color",jade);
            f.AddThemeColorOverride("font_placeholder_color",mute);
            f.AddThemeColorOverride("font_selected_color",white);
            f.AddThemeColorOverride("selection_color",new Color("2c695f"));
            foreach(var style in new[]{"normal","focus"}){
                var box=new StyleBoxFlat{BgColor=style=="normal"?paperField:Colors.White,BorderColor=style=="normal"?line:jade};
                box.SetCornerRadiusAll(9);box.SetBorderWidthAll(0);box.BorderWidthBottom=style=="normal"?1:2;box.SetContentMarginAll(3);box.ContentMarginLeft=9;box.ContentMarginRight=9;f.AddThemeStyleboxOverride(style,box);
            }
            fields.Add(f);AddChild(f);
            // Mouse placement can move the caret after FocusEntered. A fresh amount should replace the preset.
            f.FocusEntered+=()=>{
                if(n<fieldKeys.Count&&(fieldKeys[n].StartsWith("gift-")||fieldKeys[n].StartsWith("stones-")))
                    Callable.From(()=>{if(f.HasFocus())f.SelectAll();}).CallDeferred();
            };
            f.TextChanged+=val=>{if(handlers.TryGetValue(n,out var h))h.change(val);};
            f.TextSubmitted+=val=>{
                f.ReleaseFocus();
                if(f.Visible&&n<fieldKeys.Count&&handlers.TryGetValue(n,out var h))h.submit?.Invoke(val);
            };
        }
        var edit=fields[n];edit.PlaceholderText="";
        // Reapplying MaxLength resets the caret and selection while entering a custom amount.
        if(edit.MaxLength!=len)edit.MaxLength=len;
        edit.Visible=true;edit.Position=new(x,y);
        edit.AddThemeFontSizeOverride("font_size",font);edit.Size=new(width,38);handlers[n]=(changed,submitted);
        while(fieldKeys.Count<=n)fieldKeys.Add("");
        if(fieldKeys[n]!=key){edit.ReleaseFocus();fieldKeys[n]=key;edit.Text=text;}
        else if(!edit.HasFocus()&&edit.Text!=text)edit.Text=text;
        return edit;
    }
    readonly Dictionary<int,(Action<string> change,Action<string>? submit)> handlers=new();
    ulong previousProcessAt;
    public override void _Process(double delta){
        if(!running)return;
        ulong now=Time.GetTicksUsec();
        largeRun?.Frame(now);
        // Slow render frames can cap Godot's delta. The high speed clock uses elapsed wall time.
        double wallDelta=previousProcessAt==0?delta:(now-previousProcessAt)/1e6;
        previousProcessAt=now;
        UpdateMusic(delta);
        // An invisible window can skip its canvas callback.
        if(scheduledSteps>=0)ReleaseTimeline();
        double cameraDelta=delta;
        if(!ReadTimeline(ref delta,ref wallDelta))return;
        if(mapJob!=null){PollMapJob();return;}
        if(arrivingMap!=null){
            PollMapTransition();
            if(mapJob==null&&running)AdvanceWorldFrame(delta,wallDelta);
            // The traveller kept moving while the terrain was loading. Use
            // the current foot for the very first uncovered frame as well.
            if(!MapBusy&&world.Get(following) is {} traveler&&world.OnMap(traveler)==current)
                Track(traveler);
            return;
        }
        if(BeginMapTransition()){AdvanceWorldFrame(delta,wallDelta);return;}
        toastLife-=delta;uiAge+=delta;
        if(lifeEnabled&&(view==Page.Home||view==Page.Game&&speed>0))lifeClock+=Math.Min(delta,.1);
        if(view==Page.Armory&&demonstration!=null&&!posePaused){
            AdvancePractice(delta*poseRate);
            if(poseAngle==4)orbitAngle=(orbitAngle+(float)(delta*poseRate)*Mathf.Tau/7)%Mathf.Tau;
        }
        if(view==Page.Variants&&variants.Count<6)NextVariant();
        else if(pendingVariant is {IsCompleted:true})pendingVariant=null;
        if(capture.Length>0){
            switch(command){
                case "music":MusicProbe();break;
                case "display":DisplayProbe();break;
                case "fps-settings":FrameRateProbe();break;
                case "speed-settings":SpeedSettingsProbe();break;
                case "speed-throughput":SpeedThroughputProbe();break;
                case "large-play":LargePlayProbe();break;
                case "population-limit":PopulationLimitProbe();break;
                case "setup-ui":SetupUiProbe();break;
                case "folio":FolioTest();break;
                case "folio-review":ReviewPanels();break;
                case "title":case "title-restore":TitleTest();break;
                case "jade-ui":JadeTest();break;
                case "bonds":BondsTest();break;
                case "life":LifeLedgerTest();break;
                case "friend-conflict":FriendConflictTest();break;
                case "play":if(measureSavedCalendar)SavedCalendarProbe();break;
                case "history":HistoryTest();break;
                case "origins":OriginTest();break;
                case "innate":InnateTest();break;
                case "aspirations":AspirationTest();break;
                case "schools":SchoolsTest();break;
                case "art-study":ArtStudyProbe();break;
                case "rules":RuleProbe();break;
                case "progression":ProgressionTest();break;
                case "divine-editor":DivineEditorProbe();break;
                case "treasury":TreasuryTest();break;
                case "treasury-exchange":TreasuryExchangeTest();break;
                case "compound":CompoundTest();break;
                case "sect-flags":SectFlagProbe();break;
                case "mine-flags":MineFlagSampleProbe();break;
                case "sect-flag-batch":SectFlagBatchProbe();return;
                case "courts":CourtTest();break;
                case "construction":ConstructionProbe();break;
                case "paving":PavingTest();break;
                case "lineage":LineageTest();break;
                case "family":FamilyTest();break;
                case "reunion":ReunionTest();break;
                case "youth":YouthTest();break;
                case "adults":AdultTest();break;
                case "elders":ElderTest();break;
                case "profile-sheet":ProfileSheet();break;
                case "wardrobe":WardrobeTest();break;
                case "item-art":ItemArtTest();return;
                case "item-stocks":ItemStockTest();return;
                case "armory":ArmoryTest();break;
                case "gear-care":GearCareProbe();break;
                case "motion":case "motion-clip":MotionTest();return;
                case "footing":FootingFilm();return;
                case "craft":CraftTest();break;
                case "daily-sheet":DailySheet();break;
                case "mind":MindTest();break;
                case "decade":DecadeTest();break;
                case "heart":HeartTest();break;
                case "disposition":DispositionProbe();break;
                case "brush":BrushTest();break;
                case "placement":PlacementTest();break;
                case "directions":DirectionTest();break;
                case "young":case "young-loop":YoungTest();break;
                case "inspector":InspectorTest();break;
                case "narrative":NarrativeProbe();break;
                case "profile-overview":ProfileOverviewTest();break;
                case "grant-stones":StoneGrantTest();break;
                case "pouch":PouchTest();break;
                case "personal":PersonalTradeTest();break;
                case "market":MarketTest();break;
                case "exchange":ExchangeTest();break;
                case "duels":DuelTest();break;
                case "meet":MeetTest();break;
                case "meet-rows":MeetRowsTest();return;
                case "meet-relay":case "meet-relay-film":RelayProbe(command=="meet-relay-film",false);return;
                case "meet-salute":case "meet-salute-film":RelayProbe(command=="meet-salute-film",true);return;
                case "meet-gallery":case "meet-gallery-film":GalleryFilm(command=="meet-gallery-film");return;
                case "quiet-hud":QuietHudTest();break;
                case "teaching":TeachingTest();break;
                case "workshop":WorkshopTest();break;
                case "wild":WildTest();break;
                case "wilds":GreatWildTest();break;
                case "wild-captions":WildCaptionProbe();break;
                case "mountain-gates":MountainGateProbe();break;
                case "gate-sweep":GateSweep();break;
                case "mountain-life":MountainLifeProbe();break;
                case "valley":ValleyProbe();break;
                case "patrols":PatrolProbe();break;
                case "trio-unarmed":
                case "trio-care":
                case "trio-hunt":
                case "hunt-film":FilmHunt();return;
                case "world-sizes":WorldSizeTest();break;
                case "bank-art":BankArtTest();break;
                case "sea-bench":case "sea-film":SeaProbe();return;
                case "shoreline":ShorelineProbe();break;
                case "ground-contact":GroundContactProbe();break;
                case "highland-art":HighlandTest();break;
                case "canopy":CanopyTest();return;
                case "canopy-walk":CanopyWalk();return;
                case "songling":SonglingTest();break;
                case "quiet-map":QuietMapTest();break;
                case "wild-life":case "life-film":case "life-bench":WildLifeTest();return;
                case "art":ArtTest();break;
                case "settlement":SettlementTest();break;
                case "livelihood":LivelihoodProbe();break;
                case "ore-knowledge":OreKnowledgeProbe();break;
                case "foothill-survey":FoothillSurveyProbe();break;
                case "founding-film":case "public-founding":PublicFoundingProbe();break;
                case "island-rescue":IslandRescueProbe();break;
                case "passages":PassageProbe();break;
                case "spear-trial":SpearPracticeProbe();break;
                case "sect-arrays":ArrayProbe();break;
                case "entry-cave":case "entry-gift":case "entry-intro":case "entry-trade":case "entry-array":EntryProbe();break;
                case "courts-war":CourtsProbe();break;
                case "sect-gifts":SectGiftsProbe();break;
                case "leagues":LeagueProbe();break;
                case "dynasty":DynastyTest();break;
                case "court-rights":CourtRightsProbe();break;
                case "battle-pace":BattlePaceTest();break;
                case "war-map":WarMapProbe();return;
                case "free-war":FreeWarProbe();break;
                case "millennium":MillenniumTest();break;
                case "realm":RealmTest();break;
                case "dynasty-art":DynastyArtTest();return;
                case "spell-seals":SpellSealProbe();return;
                case "relics":RelicProbe();return;
                case "relic-film":RelicFilm();return;
                case "manual-film":case "manuals":SecretProbe();return;
                case "instant-study":InstantStudyProbe();return;
                case "trinity":TrinityProbe();return;
                case "duel-pack-film":FilmDuel();return;
                case "ranged-run":RangedRunProbe();return;
                case "weapon-motion":WeaponMotionTest();return;
                case "passing":PassingTest();return;
                case "walking-contact":WalkingContactTest();return;
                case "walking-crowd":WalkingCrowdTest();return;
                case "natural-walking":NaturalWalkingTest();return;
                case "natural-landing":NaturalLandingTest();return;
                case "outings":case "outing-film":OutingProbe();return;
                case "map-social":case "map-social-film":MapSocialProbe();return;
                case "tour-sheet":TourSheetProbe();return;
                case "ramble":case "ramble-film":RambleProbe();return;
                case "social":case "social-film":SocialTest();return;
                case "life-ten":LifeTenTest();return;
                case "scene-contact":SceneContactTest();return;
                case "field-art":FieldArtTest();return;
                case "mine-orbit":MineTour();return;
                case "land-orbit":LandTour();return;
                case "lod":CrowdDetailTest();return;
                case "road-talk":case "road-talk-film":RoadTalkProbe();return;
                case "lens":LensProbe();return;
                case "crowd-ramble":case "crowd-3d":case "crowd-fight":case "crowd-air":Crowd3DTest();break;
                case "ramble-10000":case "ramble-switch":case "narrow":case "two-way":NarrowTest();if(!running)return;break;
                case "orbit":OrbitTest();return;
                case "air-eight":RescueCompassTest();return;
                case "air-rescue":AirRescueTest();return;
                case "field-eight":FieldHeadingTest();return;
                case "vsync":VSyncTest();break;
                case "test":PlayTest();break;
                case "fate":FateProbe();break;
                case "medicine":MedicineProbe();break;
                case "produce":ProduceProbe();break;
                case "forest-logging":ForestLoggingProbe();break;
                case "produce-grass":ProduceGrassProbe();break;
                case "produce-tracks":ProduceTracksProbe();break;
                case "m6":ControlProbe();break;
                case "names":NamesProbe();break;
                case "resource-icons":ResourceIconProbe();break;
                case "ore-fields":OreFieldProbe();break;
                case "possession":PossessionProbe();break;
                case "possess-live":PossessLiveTest();break;
                case "command-hud":CommandHudProbe();break;
                case "border-flight":case "border-mountain":BorderFlightProbe();break;
                case "realm-flight":case "realm-mountain":RealmFlightProbe();break;
                case "realm-transfer":RealmTransferProbe();break;
                case "possess-aim":PossessAimTest();break;
                case "possess-empty":PossessEmptyTest();break;
                case "free-orders":FreeOrdersProbe();break;
                case "combat-flight":CombatFlightProbe();break;
                case "air-hunt":AirHuntProbe();break;
                case "atlas":AtlasTest();break;
                case "map-neighbors":MapNeighborsTest();break;
                case "map-visit":MapVisitTest();break;
                case "map-resources":MapResourceTest();break;
                case "arrival":ArrivalTest();break;
                case "scale":case "crowd":ScaleTest();break;
                case "bench":Benchmark();break;
                case "start":case "":CaptureStep();break;
                default:GD.PrintErr("Unknown scenario ",command);running=false;GetTree().Quit(2);return;
            }
            // A viewport event injected above can start a save after this
            // frame's first job check. Keep the encoder's world frozen.
            if(MapBusy)return;
            if(BeginMapTransition()){AdvanceWorldFrame(delta,wallDelta);return;}
        }
        OpenGreeting();
        AdvanceWorldFrame(delta,wallDelta);
        SyncArena();
        if(view is Page.Game or Page.Brush){
            V movement=CameraKeys();
            if(view==Page.Game&&world.Get(world.PossessedId) is {} held&&(current==world.OnMap(held)||following==held.Id&&held.CrossingId!=0))movement=V.Zero;
            if(movement!=V.Zero&&!EditingStones){following=0;camera+=movement*(float)(cameraDelta*430/zoom);QueueRedraw();}

            if(world.Get(following) is {} f)Track(f);
            var m=world.Maps[current];float half=(m.Width+m.Height)*16;
            LimitCamera(half);
            if(movement!=V.Zero&&terrainBrush is {Drawing:true})BrushStroke();
        }
        if(BeginMapTransition())return;
        // Keep interpolated poses, turns and projectiles at display cadence.
        // No extra redraws for a paused, empty or marker-only map.
        bool animateMap=view==Page.Game&&speed>0&&
            (liveWilds is { Active: >0 }||wing is { CrowdCount: >0 } or { DetailCount: >0 }||
             zoom>=.6f&&visibleFighters.Count>0&&(world.ActiveDuels.Count>0||world.Openings!=null));
        if(ReuseOverview())return;
        if(UseTimeline||animateMap||uiAge>=.032||view==Page.Armory&&demonstration!=null&&!posePaused){uiAge=0;QueueRedraw();}
    }
    void AdvanceWorldFrame(double delta,double wallDelta){
        if(view==Page.Game&&speed>0||view==Page.Sea&&seaRunning){
            UpdatePossessionInput();
            int rate=view==Page.Sea?resume:speed;
            bool accelerated=AcceleratedRate(rate);
            carry+=(accelerated?wallDelta:delta)*World.TickRate*rate;
            int n=(int)Math.Min(120,carry);
            if(tappedDirection!=Vector2I.Zero)n=Math.Min(n,1);
            if(UseTimeline){
                // The drawing thread owns the model until the scene is submitted.
                // Include every elapsed tick, even if the previous month ran long.
                scheduledSteps=accelerated?n:Math.Min(n,rate>=DefaultSpeedLimit?Math.Max(8,rate):4);
                pendingCarry=carry;
                phase=carry=Math.Clamp(carry-World.TickRate*rate/60d,0,1);
                n=0;
            }
            if(n>0){
                carry-=n;
                if(decade!=null){
                    for(int i=0;i<n&&world.Tick<decade.End;i++){world.Advance(1);decade.CheckTick(world);}
                }else if(capture.Length>0&&command=="crowd-fight")CrowdFightSteps(n);
                else world.Advance(n);
                CheckSelection();
            }
        }
    }
    public override void _UnhandledInput(InputEvent ev){
        shownTick=-1;
        if(!dispatching&&PreviewCameraInput(ev))return;
        if(!dispatching&&DeferTimelineInput(ev))return;
        if(ev is not InputEventMouseMotion {ButtonMask:0})ForgetCandidates();
        if(ev is InputEventMouseButton{ButtonIndex:MouseButton.Right,Pressed:false})ReleaseSteering();
        if(MapBusy)return;
        if(FollowedBorderTrip()!=null&&BorderTravelInput(ev))return;
        if(ev is InputEventKey spin&&spin.Pressed&&view==Page.Armory&&demonstration!=null&&spin.Keycode is Key.Left or Key.Right){
            orbitAngle=PracticeAngle+(spin.Keycode==Key.Left?-1:1)*Mathf.Pi/180;
            posePaused=true;poseAngle=4;QueueRedraw();return;
        }
        if(ev is InputEventKey {Pressed:false} released)ReleaseDirection(released.Keycode);
        if(ev is InputEventKey k&&k.Pressed&&!k.Echo){
            if(EditingStones){
                if(k.Keycode is Key.Enter or Key.KpEnter&&world.Get(selected) is {} recipient)GrantCustomStones(recipient);
                else if(k.Keycode==Key.Escape)BackFromGrant();
                return;
            }
            if(k.Keycode==Key.Escape){Back();QueueRedraw();return;}
            if(view==Page.Exchange&&k.Keycode==Key.F4){Back();QueueRedraw();return;}
            if(view==Page.Exchange&&k.Keycode==Key.F3){exchangeDirty=true;Open(Page.Settings);QueueRedraw();return;}
            if(view==Page.GreatWild&&k.Keycode==Key.Y){Back();QueueRedraw();return;}
            if(view==Page.Wars&&k.Keycode==Key.V){Back();QueueRedraw();return;}
            if(!k.CtrlPressed&&!k.AltPressed&&!k.MetaPressed&&GetViewport().GuiGetFocusOwner() is not LineEdit){
                switch(view,k.Keycode){
                    case (Page.Sects,Key.F8) when world.Wild:OpenDynasty();QueueRedraw();return;
                    case (Page.Duels,Key.V):OpenWars();QueueRedraw();return;
                }
            }
            if(view==Page.Sea){
                if(k.Keycode==Key.Space)RunSea();
                if(k.Keycode==Key.F3){seaRunning=false;Open(Page.Settings);}
                if(k.Keycode==Key.N)Back();
                QueueRedraw();return;
            }
            if(view==Page.Brush){BrushKey(k);QueueRedraw();return;}
            if(view==Page.Cultivation&&k.Keycode==Key.F3){Open(Page.Settings);QueueRedraw();return;}
            if(view==Page.Game){
                Key controlKey=k.Keycode;
                if(world.PossessedId!=0){
                    if(k.PhysicalKeycode is >=Key.Key1 and <=Key.Key5)controlKey=k.PhysicalKeycode;
                    else if(k.PhysicalKeycode!=Key.None&&controlKey is >=Key.Key1 and <=Key.Key5)controlKey=Key.None;
                }
                if(!k.CtrlPressed&&!k.AltPressed&&!k.MetaPressed&&GetViewport().GuiGetFocusOwner() is not LineEdit&&ControlKey(controlKey)){
                    QueueRedraw();return;
                }
                switch(k.Keycode){
                    case Key.V when !k.CtrlPressed&&!k.AltPressed&&!k.MetaPressed:
                        if(Arena)ExitArena();
                        else if(!placing&&!compassOpen)OpenWars();
                        QueueRedraw();break;
                    case Key.E when !k.CtrlPressed&&!k.AltPressed&&!k.MetaPressed&&GetViewport().GuiGetFocusOwner() is not LineEdit:
                        if(SelectedCombatant() is {} actorBody){
                            if(!OverMap||pointer.Y is <=85 or >=820){Notice("把鼠标移到想闪身的方向再按 E");break;}
                            dodgeGuide=actorBody;IssueDodge();dodgeGuide=null;QueueRedraw();
                        }
                        break;
                    case Key.Q when !k.CtrlPressed&&!k.AltPressed&&!k.MetaPressed&&GetViewport().GuiGetFocusOwner() is not LineEdit:
                        ToggleDodgeGuide();QueueRedraw();break;
                    case Key.N:if(world.Get(selected)!=null)SeeMind();else Notice("选中一位修士后可查看识海");break;
                    case Key.Space when world.PossessedId==0:Speed(speed==0?resume:0);break;
                    case Key.F2:ToggleMapTools();break;
                    case Key.K when !k.CtrlPressed&&!k.AltPressed&&!k.MetaPressed:OpenGeo(world.GeoAt(current,HoverCell())?.Id??0);break;
                    case Key.F3:Open(Page.Settings);break;
                    case Key.T:OpenTreasury();break;
                    case Key.U when !placing&&!k.CtrlPressed&&!k.AltPressed&&!k.MetaPressed:OpenMedicine();break;
                    case Key.F4:OpenExchange();break;
                    case Key.F6:OpenDuels();break;
                    case Key.F7:OpenArmory();break;
                    case Key.F8:OpenDynasty();break;
                    case Key.F1:Open(Page.Help);break;
                    case Key.F5:RequestSave("quick");break;
                    case Key.F9:Ask("读取快存将替换当前进度。确定读档？",()=>ReadSlot("quick"));break;
                    case Key.F when k.CtrlPressed&&GetViewport().GuiGetFocusOwner() is not LineEdit:Open(Page.Roster);break;
                    case Key.P:TogglePlacement();break;
                    case Key.B:BeginBrush();break;
                    case Key.Y:OpenGreatWild();break;
                    case Key.C:Open(Page.Books);break;
                    case Key.Home:SwitchMap(current);break;
                    case Key.G:if(World.GatesEnabled&&world.Maps.Length>1)Open(Page.Gates);break;
                    case Key.M:if(world.Maps.Length>1)compassOpen=!compassOpen;break;
                    case Key.Tab:SwitchMap((current+1)%world.Maps.Length);break;
                    default:if(world.PossessedId==0&&k.Keycode is >=Key.Key1 and <=Key.Key5)Speed((int)k.Keycode-(int)Key.Key0);break;
                }
            }
        }
        if(ev is InputEventMouseMotion mm){
            pointer=mm.Position-Position;
            if(view==Page.Brush)QueueRedraw();
            if(painting&&(view is Page.Create or Page.Terrain)&&(mm.ButtonMask&MouseButtonMask.Left)!=0)Paint();
            if(stroking&&view==Page.Game){
                if((mm.ButtonMask&MouseButtonMask.Left)==0)EndStroke();
                else if(!panning)PaintPeople();
            }
            if(view==Page.Brush&&terrainBrush!.Drawing){
                if((mm.ButtonMask&MouseButtonMask.Left)==0)terrainBrush.End();
                else BrushStroke();
            }
            if(inspectOnRelease){
                if((mm.ButtonMask&MouseButtonMask.Left)!=0&&pointer.DistanceSquaredTo(inspectPress)<=25)return;
                inspectOnRelease=false;
            }
            if(panning&&(view is Page.Game or Page.Brush)){following=0;camera-=(pointer-prev)/zoom;prev=pointer;QueueRedraw();}
            return;
        }
        if(ev is not InputEventMouseButton m)return;
        pointer=m.Position-Position;
        if(!m.Pressed){
            if(m.ButtonIndex==MouseButton.Left){
                EndStroke();FinishPainting();
                if(view==Page.Brush&&terrainBrush!.Drawing){BrushStroke();terrainBrush.End();}
            }
            if(m.ButtonIndex is MouseButton.Left or MouseButton.Middle){
                // A busy frame can coalesce every intermediate mouse move.
                // Consume the remaining distance at release exactly once.
                if(panning&&(view is Page.Game or Page.Brush)&&pointer!=prev&&
                   (!inspectOnRelease||pointer.DistanceSquaredTo(inspectPress)>25)){
                    following=0;camera-=(pointer-prev)/zoom;QueueRedraw();
                }
                panning=false;
            }
            bool inspect=inspectOnRelease&&m.ButtonIndex==MouseButton.Left&&pointer.DistanceSquaredTo(inspectPress)<=25;
            inspectOnRelease=false;
            if(inspect&&view==Page.Game&&OverMap&&!placing&&!GuidingDodge){
                // Picking lists are still in the submitted canvas coordinates.
                var local=pointer;
                if(previewMoved)pointer=mapLayer.Transform.AffineInverse()*pointer;
                try{
                    if(inspectDouble&&(world.PossessedId==0||m.AltPressed))InspectMapObject();
                    else if(!m.AltPressed)PickActor();
                }finally{pointer=local;}
            }
            return;
        }
        inspectOnRelease=false;
        if(m.ButtonIndex==MouseButton.Right){
            if(!GuidingDodge&&ControlMouse(m)){QueueRedraw();return;}
            if(!GuidingDodge&&WarOrderAt(pointer)){QueueRedraw();return;}
            if(view==Page.Brush)ApplyBrush();else Back();
            QueueRedraw();return;
        }
        if(m.ButtonIndex==MouseButton.WheelUp||m.ButtonIndex==MouseButton.WheelDown){
            if(view==Page.Settings&&settingsTab is SettingsTab.General or SettingsTab.Music)return;
            if(view==Page.Picture)return;
            int sign=m.ButtonIndex==MouseButton.WheelDown?1:-1;
            if(view==Page.LifeLedger){LifeScroll(sign);QueueRedraw();return;}
            if(view==Page.Wardrobe){robePage+=sign;QueueRedraw();return;}
            if(Inspecting&&!OverMap&&(pointer.Y<DetailY||part is not (1 or 2 or 5 or 6 or 8 or 9 or FatePart)))return;
            if(view==Page.Brush){
                if(!OnCanvas)return;
                terrainBrush!.End();
                if(m.CtrlPressed){ChangeDiameter(-sign);QueueRedraw();return;}
            }
            if((view is Page.Game or Page.Brush)&&OverMap){
                EndStroke();
                ZoomMap(sign,Fit(world.Maps[current])*.84f);
            }else if(Inspecting&&part==2&&bondTab is not (BondTab.All or BondTab.Friends)){
                TurnBondSection(sign);
            }else if(view==Page.Wars&&pointer.X<398)TurnWarPage(sign);
            else if(view!=Page.Home&&view!=Page.Confirm){index=Math.Max(0,index+sign);}
            QueueRedraw();return;
        }
        if(m.ButtonIndex==MouseButton.Left){
            // Learning can replace the clicked button with a main-art toggle or another book.
            if(m.DoubleClick&&(view==Page.School&&sub is 2 or 3||Inspecting&&part==PouchBookPart&&!OverMap))return;
            bool aim=GuidingDodge;
            // While aiming, labels on the terrain are valid directions. Buttons,
            // the inspector and the time controls retain their normal priority.
            for(int i=hits.Count-1;i>=(view==Page.Game||aim?terrainHitCount:0);i--)if(hits[i].r.HasPoint(pointer)){
                hits[i].action();hits.Clear();QueueRedraw();return;
            }
            if(aim){
                if(OverMap&&pointer.Y>85&&pointer.Y<820)IssueDodge();
                QueueRedraw();return;
            }
            if(view==Page.Brush){
                if(OnCanvas&&!panning)BrushStroke();
                return;
            }
            if(ControlMouse(m)){QueueRedraw();return;}
            if(placing&&view==Page.Game){
                if(!panning&&OnGround()){EndStroke();stroking=true;PaintPeople(first:true);QueueRedraw();}
                return;
            }
            if(view==Page.Game&&OverMap){
                if(world.PossessedId==0&&m.ShiftPressed&&!compassOpen&&world.Get(selected) is {} walker&&pointer.Y>85&&pointer.Y<820){
                    string error=world.GuideWalk(walker,current,HoverCell());
                    if(error==""){
                        part=index=0;following=walker.Id;
                        Notice(speed==0?"已选好落脚处，按空格动身":"已启程，抵达后会自行折返",untilSpeedChange:speed==0);
                    }else Notice(error);
                    QueueRedraw();return;
                }
                // Let either press begin a drag, even over a roof marker or label.
                inspectDouble=m.DoubleClick;
                inspectOnRelease=true;
                inspectPress=pointer;
            }
        }
        if(view==Page.Brush&&m.ButtonIndex==MouseButton.Middle&&OnCanvas){
            terrainBrush!.End();panning=true;prev=pointer;
        }else if(view==Page.Game&&pointer.Y>85&&pointer.Y<820&&OverMap){EndStroke();panning=true;prev=pointer;}
    }
    public override void _Draw(){
        // A redraw notification can arrive independently of _Process.
        // Keep both previously submitted children intact during an advance.
        if(advanceJob is {IsCompleted:false})return;
        CompleteTimeline();
        if(UseTimeline){
            QueueMapLayers();
            return;
        }
        HideMapLayers();
        StartMapBudget();
        try{DrawFrame();DrawFrameRate();}
        finally{FinishDrawing();}
    }
    void FinishDrawing(){
        herbs.EndFrame();FinishMapBudget();ReleaseTimeline();
        largeRun?.Draw(drawStart);
        if(live&&view is Page.Game or Page.Brush)submittedAt=Time.GetTicksUsec();
    }
    void DrawFrame(){
        BeginMapTransition();
        if(arrivingMap is {} destination){DrawMapTransition(destination);return;}
        streamingFeet=false;
        animateOverview=CanAnimateOverview;
        shownTick=-1;
        mapWardrobe?.Material.SetShaderParameter(StrideClock,0f);
        figureMask?.Clear();
        wing?.Reset();
        BeginFolioFrame();
        if(command=="relic-film"&&capture.Length>0&&relicFrame>=0){PlayRelicFilm();return;}
        if(command=="relics"&&capture.Length>0&&probeStep==1){RelicSheet();return;}
        if(command=="relics"&&capture.Length>0&&probeStep is >=7 and <=9){RelicStudy(probeStep-7);return;}
        if(command=="road-talk-film"&&capture.Length>0&&captureFrame>0){DrawRoadTalkFilm();return;}
        if(command is "ramble-film" or "ramble"&&capture.Length>0&&probeStep>0){DrawRambleReel();return;}
        if(command=="sect-flag-batch"&&capture.Length>0&&probeStep>0){DrawSectFlagBatch();return;}
        if(command=="social-film"&&capture.Length>0&&probeStep>0){DrawSocialReel();return;}
        if(command=="footing"&&capture.Length>0&&captureFrame>0){DrawFootingFilm();return;}
        if(command=="spell-seals"&&capture.Length>0&&captureFrame>0){DrawSpellSeals();return;}
        if(command=="land-orbit"&&capture.Length>0&&captureFrame>0){DrawLandTour();return;}
        if(command=="lod"&&capture.Length>0&&captureFrame>0){DrawCrowdDetail();return;}
        if(command=="orbit"&&capture.Length>0&&captureFrame>0){DrawOrbit();return;}
        if(world==null)return;
        if(FollowedBorderTrip() is {} journey){
            DrawBorderTravel(journey,false);
            return;
        }
        if(command=="battle-pace"&&capture.Length>0&&measuredStart!=0)battleDraws.Add(Time.GetTicksUsec());
        if(mapJob!=null){MapProgress();return;}
        if(command=="air-rescue"&&capture.Length>0&&captureFrame>0){DrawRescueTest();return;}
        if(command=="air-eight"&&capture.Length>0&&captureFrame>0){DrawRescueCompass();return;}
        if(headingSheet>=0){DrawHeadingSheet();return;}
        if(command=="item-art"&&capture.Length>0&&probeStep>0){ItemArtSheet();return;}
        if(command=="armory"&&capture.Length>0&&probeStep is 33 or 34){BackSheet(probeStep==34);return;}
        if(command=="young"&&capture.Length>0&&probeStep is >=1 and <=4){YoungSheet(probeStep);return;}
        if(command=="directions"&&capture.Length>0){
            if(probeStep==1){DirectionSheet();return;}
            if(probeStep==3){FaceSheet();return;}
            if(probeStep is >=4 and <=7){DetailSheet(probeStep);return;}
        }
        hits.Clear();used=0;
        // The full-screen mind view doesn't need the terrain or the map's crowd batch.
        if(view==Page.Sea){floor.Visible=false;Sea();return;}
        if(view==Page.Armory&&demonstration is {} practice&&world.Get(selected) is {} performer){
            floor.Visible=false;EnsureWardrobe();
            ShowDemonstration(performer,practice);return;
        }
        if(!GuidingDodge)dodgeGuide=null;
        if(OnCover(view==Page.Confirm?previous:view)){floor.Visible=false;DrawCover();}
        else {
            if(wildLand!=null&&view!=Page.GreatWild&&!world.IsGreatWild(current))ReleaseWildScenery();
            Map();
            shownWorld=world;shownMap=current;shownCamera=camera;shownZoom=zoom;
        }
        terrainHitCount=hits.Count;
        largeRun?.Mark(5);
        if(drawingLayer==mapLayer){mapSubmitted=true;return;}
        DrawControls();
    }
    void DrawControls(){
        if(runD!=null&&capture.Length>0){HuntCaption();return;}
        if(filmDuelActors!=null&&capture.Length>0){DuelFilmCaption();return;}
        if(view==Page.Home)Home();
        else {
            if(terrainBrush!=null)BrushHud();
            else if(Arena)ArenaHud();
            else if(view==Page.Game&&live){Hud();DrawMapNeighbors();}
            largeRun?.Mark(6);
            if(view is not (Page.Game or Page.Brush)){
                hits.Clear();FillDisplay(new Color("11221ea0"));
                switch(view){
                    case Page.Medicine:MedicinePanel();break;
                    case Page.Produce:ProducePanel();break;
                    case Page.Field:FieldPanel();break;
                    case Page.GeoAtlas:GeoAtlas();break;
                    case Page.Dynasty:DynastyPanel();break;
                    case Page.Wars:WarsPanel();break;
                    case Page.GreatWild:WildPanel();break;
                    case Page.Realm:RealmPanel();break;
                    case Page.Picture:PicturePage();break;
                    case Page.Wardrobe:WardrobePage(world.Get(selected)!);break;
                    case Page.Armory:ArmoryPage(world.Get(selected)!);break;
                    case Page.Temperament:Temperament();break;
                    case Page.Chronicle:ChroniclePage();break;
                    case Page.LifeLedger:LifeLedger();break;
                    case Page.Roster:case Page.Books:case Page.Library:DirectoryPage();break;
                    case Page.Story:Story();break;
                    case Page.Law:LawPage();break;
                    case Page.School:SchoolPage(world.Get(selected)!);break;
                    case Page.Cultivation:CultivationPage(world.Get(selected)!);break;
                    case Page.Settings:Settings();break;
                    case Page.Help:Help();break;
                    case Page.Saves:Saves();break;
                    case Page.Places:Places();break;
                    case Page.Custom:CustomizePerson();break;
                    case Page.Treasury:TreasuryPage();break;
                    case Page.Exchange:ExchangePage();break;
                    case Page.Sects:SectPage();break;
                    case Page.Compound:CompoundPage();break;
                    case Page.SectFlags:SectFlagPage();break;
                    case Page.Duels:DuelsPage();break;
                    case Page.Meet:MeetPanel();break;
                    case Page.Teaching:TeachingPage(world.Get(selected)!);break;
                    case Page.Gates:GatePage();break;
                    case Page.Create:case Page.Terrain:Creation();break;
                    case Page.WorldSeed:WorldSeedEditor();break;
                    case Page.Divine:DrawDivine();break;
                    case Page.Possession:DrawControlPanel();break;
                    case Page.Variants:Variants();break;
                    case Page.Confirm:Confirm();break;
                }
            }
        }
        for(int i=used;i<fields.Count;i++){fields[i].Visible=false;if(i<fieldKeys.Count)fieldKeys[i]="";}
        if(narrowMarkSides)DrawNarrowSides();
        if(toastLife>0)ToastStrip();
        DrawHint();
    }
    void CaptureStep(){
        captureFrame++;
        if(captureFrame%10!=0)return;
        int step=captureFrame/10;
        if(step>1) {
            using var im=GetViewport().GetTexture().GetImage();
            var err=im.SavePng(System.IO.Path.Combine(capture,$"shot{step-2:00}.png"));GD.Print("probe ",step-2," ",err);
        }
        switch(step){
            case 1:break;
            case 2:EnterWorld();speed=0;toastLife=0;break;
            case 3:Select(1);world.Star(world.Get(1)!);world.SeedHistoricalArt(world.Get(1)!);break;
            case 4:part=1;break;
            case 5:Open(Page.Settings);break;
            case 6:Open(Page.Roster);break;
            case 7:Open(Page.Game);Save("demo");Load("demo");world.Die(world.Get(1)!,"因伤");Select(1);toastLife=0;break;
            case 8:SeeLaw(world.Laws[0]);break;
            case 9:Open(Page.Books);break;
            case 10:Open(Page.Game);selected=following=0;zoom=.54f;camera=V.Zero;break;
            default:running=false;GetTree().Quit();return;
        }
        QueueRedraw();
    }
}
