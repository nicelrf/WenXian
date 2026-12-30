using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
using V=Godot.Vector2;
namespace WenXian.Game;

public partial class Main
{
    bool littleHud=true,barMenu,rateMenu;
    int barOwner;
    static readonly string[] BarMonths=["正月","二月","三月","四月","五月","六月","七月","八月","九月","十月","冬月","腊月"];
    static readonly Color BarGold=new("35574c"),BarWhite=new("272f2a"),BarMint=new("23604f");
    // Only the button positions and hover state change every frame. Keep the
    // handlers on this canvas, and read mutable game state when clicked.
    Action? pauseClick,rateClick,toolsClick,settingsClick,menuClick,placesClick,fieldClick,brushClick,placeClick;
    Action? rosterLink,sectLink,lawLink,historyLink,warLink,marketLink,treasuryLink;
    static readonly int[] SpeedRates=[1,2,3,4,5,10,20];
    static readonly string[] speedText=Array.ConvertAll(SpeedRates,rate=>$"{rate} ×");
    readonly Action?[] speedClicks=new Action?[SpeedRates.Length];
    int SpeedChoiceCount=>Array.IndexOf(SpeedRates,speedLimit)+1;
    const int RateButtonWidth=57;
    Rect2 RateMenuBounds=>new(235,96,24+RateButtonWidth*SpeedChoiceCount,60);
    string yearText="",peopleText="",locationText="",locationName="";
    long shownYear=-1;
    int shownPeople=-1;
    bool AtlasShown=>!littleHud;
    bool FirstPlacement=>!placing&&world.People.Count==0;
    bool CanEditMap=>selected==0&&!world.IsGreatWild(current);
    void ToggleMapTools(){
        littleHud=!littleHud;
        barMenu=rateMenu=false;
        if(littleHud)compassOpen=false;
    }
    void Ribbon(int x,int y,int w,int h){
        Hit(x,y,w,h,()=>{});
        JadeFrame(x,y,w,h);
    }
    void PrepareBarIcons(){
        // Original 30-unit linework for the world HUD. Emblem caches the rendered sizes.
        emblemPaths["hud-scroll"]="M7 5h16q3 0 3 3v12m-16 4h14a2 2 0 0 0 2-2q0-2-3-2H13q-3 0-3 3a3 3 0 0 0 3 3h11 M10 22V8a3 3 0 0 0-6 0v13a3 3 0 0 0 6 0 M15 10h6M15 14h4";
        emblemPaths["hud-hall"]="M3 14q9-2 12-7q4 5 12 7l-3 2H6ZM15 3v4M11 5h8M7 16v8M23 16v8M11 16v8M19 16v8M5 24h20M3 27h24 M10 12h10";
        emblemPaths["hud-book"]="M3 6q6-2 12 2q6-4 12-2v18q-6-2-12 2q-6-4-12-2ZM15 8v18M7 10l4 1M7 14l4 1 M19 11l4-1 M19 15l4-1";
        emblemPaths["hud-peaks"]="M1 24l7-12 5 8 M9 24l10-18 10 18ZM15 14l3 1 3-3 2 2 M4 7a3 3 0 1 0 6 0a3 3 0 1 0-6 0 M2 27H28";
        emblemPaths["hud-person"]="M11 10q-2 2-1 5q0 3-5 7l7-2-4 6h16l-5-7 7 2q-5-4-6-7l-1-4M11 9l-4 2h16l-4-2q-1-6-4-6q-3 0-4 6ZM6 27h21M13 13l5 9M17 13l-3 5";
        emblemPaths["hud-sword"]="M8 19L22 4l5-1-1 5-15 14M5 16l9 9M8 22l-5 5M6 20l4 4M3 3l5 1 5 5M3 3l1 5 5 5M21 17l3 3-4 4-4-4M26 16L16 26M22 22l5 5";
        emblemPaths["hud-market"]="M3 13L9 4H25L30 13H3ZM5 14Q7 18 11 14Q14 18 17 14Q21 18 24 14Q27 18 29 14M6 16V28H27V16M11 13L14 4M19 13L19 4M24 13L22 4M6 21H18V28M22 19V28M9 19H14";
        emblemPaths["hud-chest"]="M3 12V9Q3 6 6 6h18q3 0 3 3v3M3 12h24v12H3ZM7 6v18M23 6v18M12 12v5h6v-5M15 14v1";
        emblemPaths["hud-settings"]="M3 8h8m6 0h10M3 15h15m6 0h3M3 22h3m6 0h15M11 5h6v6h-6zM18 12h6v6h-6zM6 19h6v6H6Z";
        emblemPaths["hud-menu"]="M4 7h22M4 15h22M4 23h22";
    }
    void BarRule(int x,int cy=53){
        Fill(x,cy-15,1,30,new Color(BarGold,.42f));
        Fill(x,cy-9,1,18,new Color(BarGold,.5f));
    }
    void Shortcut(int x,int y,int w,int h,string icon,string label,Action click,string detail="",bool on=false,int fs=16){
        bool hot=Hit(x+2,y+1,w-4,h-2,click);
        int cy=y+h/2;
        if(on||hot){
            SoftBox(x+4,y+2,w-8,h-4,on?celadon:paperInset);
            float length=(w-12)*(hot&&!on?.2f+.8f*InkSpread(x,y):1);
            Line(x+(w-length)*.5f,y+h-2,length,on?BarMint:BarGold);
        }
        if(hot&&detail.Length>0)Hint(label,detail);
        int size=h>40?25:21;
        if(icon!=""){
            float margin=Math.Max((w-size-TextWidth(serif,label,fs)-7)/2,4);
            Emblem(icon,x+size/2+margin,cy,size,on?BarMint:BarGold);
        }
        int gutter=icon==""?0:size+7;
        T(x+(w+gutter)*.5f,cy+fs*.35f,label,fs,on?BarMint:hot?BarGold:BarWhite,w-gutter-5,1,true);
    }
    bool InToolStrip(V pt)=>
        (rateMenu&&RateMenuBounds.HasPoint(pt))||
        (AtlasShown&&new Rect2(18,95,787,86).HasPoint(pt))||
        (AtlasShown&&world.Wild&&new Rect2(466,185,world.IsGreatWild(current)?161:339,45).HasPoint(pt))||
        (barMenu&&new Rect2(695,96,225,198).HasPoint(pt))||
        (!AtlasShown&&new Rect2(20,104,158+world.Maps[current].Name.Length*17,39).HasPoint(pt));
    V MeetingTip(int id,SocialPart part,float right,int w,int h){
        // The cursor can be anywhere on the robe. Anchor above both heads
        // so even a low bow or a parcel between the hands stays visible.
        var foot=pointer+V.Down*18*PersonSize;
        for(int i=rendered.Count-1;i>=0;i--){
            if(rendered[i].id!=id)continue;
            foot=rendered[i].v;
            break;
        }
        var peer=foot+part.Facing;
        float x=Math.Clamp((foot.X+peer.X-w)*.5f,6,right-w-6);
        float top=littleHud?92:185, bottom=littleHud?892:798;
        float above=Math.Min(foot.Y,peer.Y)-44*PersonSize-12-h;
        if(above>=top)return new(x,above);
        float below=Math.Max(foot.Y,peer.Y)+12+4*PersonSize;
        if(below+h<=bottom)return new(x,below);
        float l=Math.Min(foot.X,peer.X)-16*PersonSize-12-w;
        float r=Math.Max(foot.X,peer.X)+16*PersonSize+12;
        return new(l>=6?l:Math.Min(r,right-w-6),Math.Clamp(pointer.Y-h*.5f,top,bottom-h));
    }
    void MapGlimpse(Actor a){
        const int w=282;
        bool meeting=socialParts.TryGetValue(a.Id,out var exchange);
        int h=meeting?130:104;
        float right=Inspecting&&pointer.X<ProfileLeft?ProfileLeft:ViewRight-4;
        float x=pointer.X+18+w>right?pointer.X-18-w:pointer.X+18;
        float y=pointer.Y-h-8;
        if(y<(littleHud?92:185))y=pointer.Y+21;
        if(meeting){var pos=MeetingTip(a.Id,exchange,right,w,h);x=pos.X;y=pos.Y;}
        Frame(x,y,w,h);
        T(x+15,y+31,a.Name,a.Name.Length>6?18:21,ink,145,0,true);
        T(x+w-14,y+31,world.RealmName(a),17,jade,110,2,true);
        Line(x+15,y+43,w-30,line);
        T(x+15,y+66,world.MemberOf(a)?.Name??"散修",16,mute,174);
        T(x+w-14,y+66,a.Age(world.Tick)+" 岁",16,mute,79,2);
        T(x+15,y+91,meeting?exchange.Verb:CurrentDuty(a),16,a.Encounter!=null?red:jade,239);
        if(a.Star)Emblem("收藏",x+w-23,y+85,17,jade);
        if(meeting)T(x+15,y+116,SocialResponse(a,exchange),16,BarGold,w-30);
    }
    void TimeStrip(){
        Ribbon(20,18,900,70);
        Emblem("日晷",59,53,32,jade);
        SealText(86,65,"问仙",35,ink);
        BarRule(177);
        long number=1+world.Tick/World.Year;
        if(number!=shownYear){shownYear=number;yearText=number.ToString();}
        string year=yearText;
        int fs=year.Length<=3?26:year.Length==4?23:18;
        float span=TextWidth(serif,year,fs);
        float x=286-(142+span)/2;
        T(x,63,"太初",19,BarWhite,-1,0,true);
        T(x+48,63,year,fs,BarGold,-1,0,true);
        T(x+54+span,63,"年",19,BarWhite,-1,0,true);
        Rhombus(x+88+span,57,3.6f,BarGold);
        T(x+102+span,63,BarMonths[world.Tick/World.Month%12],19,BarWhite,-1,0,true);
        BarRule(395);
        bool time=Hit(401,27,49,52,pauseClick??=()=>{Speed(speed==0?resume:0);rateMenu=false;});
        if(time)Hint(world.PossessedId!=0?"0":"空格",speed==0?$"以 {resume} 倍速度继续。":"暂停时间，查看人物或指引闪身。");
        if(time)SoftBox(406,33,42,40,celadon,19);
        if(speed==0)SolidPolygon([new(422,45),new(435,53),new(422,61)],dark);
        else{Fill(421,45,4,16,dark);Fill(429,45,4,16,dark);}
        bool rate=Hit(451,27,72,52,rateClick??=()=>{barMenu=false;rateMenu=world.PossessedId==0&&!rateMenu;});
        if(rate)Hint("时间流速",world.PossessedId!=0?"附身期间固定 1 倍。按 0 暂停或继续。":$"最高 {speedLimit} 倍速。数字键 1 至 5 可快速切换。");
        var accent=rate||rateMenu?BarMint:BarWhite;
        T(476,61,SpeedText(resume),21,accent,56,1,true);
        int dy=rateMenu?-3:3;
        if(world.PossessedId==0)SolidPolygon([new(502,53-dy),new(511,53-dy),new(506.5f,53+dy)],accent);
        else{
            DrawArc(new(506,52),4,Mathf.Pi,Mathf.Tau,10,BarGold,1.6f,true);
            Border(501,52,10,8,BarGold);
        }

        BarRule(546);
        T(590,62,"在世",18,BarWhite,43,0,true);
        if(shownPeople!=world.People.Count){shownPeople=world.People.Count;peopleText=shownPeople.ToString();}
        T(683,62,peopleText,shownPeople>=10000?19:22,BarGold,60,2,true);
        if(new Rect2(579,26,114,53).HasPoint(pointer))
            Hint("天下修士",$"本界 {counts[current]:N0} 人，诸界共有功法 {world.Laws.Count:N0} 门。");
        BarRule(696);
        Shortcut(700,30,110,46,"",AtlasShown?"收起工具":"地图工具",toolsClick??=ToggleMapTools,"F2   ·   切换世界、图层、地名及全景。",AtlasShown,16);
        BarRule(812);
        bool settings=Hit(817,28,38,50,settingsClick??=()=>Open(Page.Settings));
        Emblem("hud-settings",835,53,26,settings?BarMint:BarGold);
        if(settings)Hint("游戏设置   F3","调整画面、背景音乐和倍速上限。");
        bool menu=Hit(864,28,43,50,menuClick??=()=>{
            rateMenu=compassOpen=false;
            barMenu=!barMenu;
            if(barMenu)littleHud=true;
        });
        Emblem("hud-menu",885,53,26,menu||barMenu?BarMint:BarGold);
        if(menu)Hint("菜单","查收藏传记、读写存档、查看指南或返回主菜单。");
    }
    static string SpeedText(int n){
        int index=Array.IndexOf(SpeedRates,n);
        return index>=0?speedText[index]:$"{n} ×";
    }
    Action ChooseSpeed(int rate)=>()=>{Speed(rate);rateMenu=false;};
    void SpeedChoices(){
        int count=SpeedChoiceCount;
        var bounds=RateMenuBounds;
        Ribbon((int)bounds.Position.X,(int)bounds.Position.Y,(int)bounds.Size.X,(int)bounds.Size.Y);
        for(int i=0;i<count;i++){
            int rate=SpeedRates[i];
            string duration=$"每年约 {World.Year/World.TickRate/rate} 秒";
            Shortcut((int)bounds.Position.X+12+RateButtonWidth*i,107,RateButtonWidth,38,"",speedText[i],speedClicks[i]??=ChooseSpeed(rate),
                rate<=DefaultSpeedLimit?$"数字键 {rate}   ·   {duration}":duration,resume==rate,18);
        }
    }
    void EnterArchive(Page target){
        barMenu=rateMenu=false;
        if(target==Page.Wars)OpenWars();
        else if(target==Page.Treasury)OpenTreasury();
        else Open(target);
    }
    void ArchiveBar(){
        int y=placing?819:807,h=placing?63:75;
        Ribbon(20,y,900,h);
        int mid=y+h/2;
        void Link(int left,int right,string icon,string label,Action action,string detail="",bool mark=false){
            bool hot=Hit(left+4,y+8,right-left-8,h-16,action);
            int center=(left+right)/2;
            if(hot){
                if(icon=="hud-hall")detail=$"共 {world.Sects.Count} 宗   ·   查看山门、门人和库房。";
                if(icon=="hud-sword")detail=$"V   ·   进行中 {world.Campaigns.Count} 场，另可查阅旧战。";
                Hint(label,detail);
                float span=(right-left-30)*InkSpread(left,y);
                Fill(center-span/2,y+h-4,span,2,jade);
            }
            Emblem(icon,center,mid-12,placing?23:28,hot?jade:BarGold);
            T(center,mid+(placing?21:24),label,18,hot?jade:ink,right-left-10,1,true);
            if(right<902)Fill(right,mid+6,1,18,line);
            if(mark)DrawCircle(new(center+22,mid-17),4,red,true,-1,true);
        }
        Link(26,177,"hud-scroll","名录",rosterLink??=()=>EnterArchive(Page.Roster),"Ctrl+F   ·   按境界、年龄和行止寻找修士。");
        Link(177,283,"hud-hall","宗门",sectLink??=()=>EnterArchive(Page.Sects));
        Link(283,410,"hud-book","功法谱",lawLink??=()=>EnterArchive(Page.Library),"查看功法的出处与传人。");
        Link(410,563,"编年","编年",historyLink??=()=>EnterArchive(Page.Chronicle),"按年月、人物、宗门或功法检索大事。");
        Link(563,669,"hud-sword","战事",warLink??=()=>EnterArchive(Page.Wars),mark:world.Campaigns.Count>0);
        Link(669,800,"hud-market","交易行",marketLink??=()=>OpenExchange(),"F4   ·   查各界挂单，选修士买入或管理寄售。");
        Link(800,913,"hud-chest","宝阁",treasuryLink??=()=>EnterArchive(Page.Treasury),"T   ·   查看货品，选中修士可直接天赐或代为购置。");
    }
    void AtlasBar(){
        var m=world.Maps[current];
        int n=world.Maps.Length;
        int step=Math.Min(137,410/n);
        int height=86;
        Ribbon(18,96,437,height);
        for(int i=0;i<n;i++){
            int id=i,x=31+i*step;
            Shortcut(x,104,step,33,"",n>=5?world.Maps[i].Name:world.Maps[i].Name+"  "+counts[i].ToString("N0"),()=>SwitchMap(id),
                $"Tab 切换世界   ·   在地 {counts[i]:N0} 人，跨界在途 {world.People.Count-counts.Sum()} 人。",i==current,n>3?14:16);
        }
        string summary=n>1?$"在途 {world.People.Count-counts.Sum()} 人":$"山林资源  {m.Harvest:N0}";
        if(n<=2)T(432,126,summary,15,mute,n==1?234:139,2);
        {
            Line(42,138,389,new Color(BarGold,.35f));
            Shortcut(32,139,60,35,"","灵气",()=>showQi=!showQi,"查看各地灵气强弱。",showQi);
            Shortcut(94,139,69,35,"","资源",()=>showResources=!showResources,"查看矿名、山林、灵植与百工产地。\n双击图案查看，附身时按住 Alt 双击。",showResources);
            Shortcut(165,139,69,35,"","人迹",()=>density=!density,"查看各地人数分布。",density);
            if(world.IsGreatWild(current))Shortcut(236,139,88,35,"","兽巢  Y",OpenGreatWild,"山中妖兽与历练。");
            else Shortcut(236,139,88,35,"","平面修图",EditLand,"从平面图调整山河。",false,15);
            if(n>1)Shortcut(325,139,115,35,"","八方舆图  M",()=>compassOpen=!compassOpen,"切换世界，查看跨界记录。",compassOpen);
            else Shortcut(325,139,115,35,"","清除图层",()=>{showQi=showResources=density=false;},"关闭灵气、资源和人迹图层。");
            if(!placing&&!Inspecting){
                Fill(20,765,n==1?204:345,33,page);
                T(33,788,$"{m.Width} × {m.Height}   ·   {zoom*100:0.#}%"+(n==1?"":$"   ·   山林资源 {m.Harvest:N0}"),15,ink,n==1?182:322);
            }
        }
        if(World.GatesEnabled&&n>1)Btn(24,181,122,35,$"通道 {world.Gates.Count} · G",()=>Open(Page.Gates),5,15);
    }
    void LocationMark(){
        var m=world.Maps[current];
        int width=158+m.Name.Length*17;
        SoftBox(20,104,width,39,page,14);
        SoftBox(23,114,3,19,BarGold,1);
        bool places=Hit(20,104,44,39,placesClick??=()=>Open(Page.Places));
        Emblem("hud-peaks",48,123,24,places?BarMint:BarGold);
        if(places)Hint("山川志","查阅各界地点和在地修士。");
        bool field=Hit(64,104,width-44,39,fieldClick??=()=>OpenField());
        if(field)Hint("山野见闻",$"在地 {counts[current]:N0} 人   ·   点击查看详情，按 F2 可展开地图工具。");
        if(locationName!=m.Name||locationText==""){
            locationName=m.Name;
            locationText=m.Name+" · 山野见闻";
        }
        T(69,130,locationText,17,field?BarMint:BarWhite,width-56,0,true);
    }
    void WorldShortcuts(){
        Ribbon(466,96,339,86);
        if(world.Wild){
            Ribbon(466,185,161,45);
            if(!world.IsGreatWild(current)){
                Ribbon(637,185,168,45);
                Shortcut(645,190,152,35,"hud-sword","天下斗法大会",OpenLocalMeet,"本界选址、会期、签表与历届三甲。");
            }
            Shortcut(473,190,146,35,"hud-peaks","山河图志  K",()=>OpenGeo(),"按界查找山水，定位、改名或追溯旧称。");
            Shortcut(478,104,107,33,"山河","山野见闻",()=>OpenField(),"本界洞府、矿脉、妖兽与物产。");
            Shortcut(585,104,107,33,"风云","宗门风云",()=>OpenDynasty(),"F8   ·   宗史、传位、外交与结盟。");
            if(World.SecretRealmsEnabled)
                Btn(292,183,122,31,world.Realm==null?"秘境":"秘境 · "+world.Realm.Grade,OpenRealm,world.Realm==null?5:4,15);
        }else T(584,126,"诸界行旅   ·   "+world.Maps[current].Name,17,BarGold,202,1,true);
        Shortcut(692,104,102,33,"地名","山川志",()=>Open(Page.Places),"查阅各界地点和在地修士。");
        Line(490,138,291,new Color(BarGold,.35f));
        Shortcut(478,139,108,34,"地名",labels?"隐地名":"显地名",()=>labels=!labels,"切换地图上的地名标签。");
        Shortcut(586,139,106,34,"全景","全景",()=>SwitchMap(current),"Home   ·   停止跟随，查看当前整幅地图。");
        Shortcut(692,139,102,34,"寻人","寻一人",()=>{
            if(world.People.Count>0)Select(world.People[Random.Shared.Next(world.People.Count)].Id);
            else Notice("世间已无修士，按 P 投放");
        },"随机走近一位在世修士。");
    }
    void FileMenu(){
        Ribbon(695,96,225,198);
        void Entry(int y,string icon,string label,Page next,string detail)=>
            Shortcut(711,y,193,42,icon,label,()=>Open(next),detail,false,18);
        Entry(109,"收藏","收藏传记",Page.Books,"C   ·   查看收藏的修士及其传记。");
        Entry(152,"存档","存读档",Page.Saves,"F5 快速保存，F9 读取快存。");
        Entry(195,"指南","操作指南",Page.Help,"F1   ·   查看操作和快捷键。");
        Line(716,238,182,new Color(BarGold,.4f));
        Entry(239,"首页","主菜单",Page.Home,"返回主菜单，当前世界会暂停。");
    }
    void Hud(){
        if(barOwner!=selected){barOwner=selected;barMenu=rateMenu=false;}
        TimeStrip();if(!CompactControl)ArchiveBar();
        if(AtlasShown){
            AtlasBar();
            if(!placing)WorldShortcuts();
        }else if(!placing)LocationMark();
        if(!placing&&!barMenu&&world.Wild){
            if(spearTraining&&world.Tick<300&&world.Seq==2)Btn(815,100,114,34,"再试一次",OpenSpearTrial,4);
            else if(world.PossessedId==0&&world.Get(selected)?.Encounter is {CampaignId:0})Btn(815,100,114,34,"近观斗法",ToggleArena,5);
        }
        if(!placing&&!barMenu&&!rateMenu&&world.Mountains!=null)WildButton();
        if(world.Meets.Count>0)MeetMapNotice();
        if(CanEditMap){
            int left=FirstPlacement?1246:1092;
            Ribbon(left,18,1422-left,70);
            Shortcut(left+15,31,144,44,"画笔","地形画笔",brushClick??=BeginBrush,"B   ·   修改地形，放置矿脉。",false,17);
            if(!FirstPlacement)Shortcut(1253,31,152,44,"投放",placing?"结束投放":"投放修士",placeClick??=TogglePlacement,"P   ·   点击、拖动或定制修士。",placing,17);
        }
        if(!placing){
            if(world.Get(world.PossessedId) is {} controlled)ControlHud(controlled);
            else DuelHud();
        }
        if(barMenu)FileMenu();
        if(compassOpen)CompassGrid(false);
        if(rateMenu)SpeedChoices();
        if(placing){PlacementHud();return;}
        if(Inspecting&&world.Get(selected) is Actor p){Inspect(p);return;}
        if(FirstPlacement&&CanEditMap){
            Ribbon(940,807,480,75);
            Shortcut(966,822,428,45,"投放",world.Seq==0?"投放第一位修士   P":"投放修士   P",placeClick??=TogglePlacement,"点击陆地投放，按 Esc 结束。",true,18);
        }
    }
}
