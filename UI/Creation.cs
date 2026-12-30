using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main
{
    readonly List<Region> drafts=new();
    Region? sculpt;
    ImageTexture? preview;
    Rect2 previewRect;
    const int MineBrush=(int)Ground.Valley+1;
    int pageMap,origin,brush=-1,radius=2,previousPaint=-1;
    readonly List<Geography> climates=new();
    string widthText="",heightText="",terrainSeed="";
    bool painting,dirtyPreview;
    Godot.FileDialog? chooser;
    Region Draft=>view==Page.Terrain?sculpt!:drafts[pageMap];
    void ClearDrafts(){
        placedPeaks.Clear();drafts.Clear();climates.Clear();paintedMaps.Clear();sculpt=null;
        preview?.Dispose();preview=null;painting=false;
    }
    void BeginCreation(){
        Open(Page.Create);
        ClearDrafts();origin=pageMap=0;linkMaps=World.GatesEnabled;
        worldSide=Region.DefaultSize;SetCount(3);
    }
    string seedDraft="";
    void WorldSeedEditor(){
        Modal("世界种子","相同的种子和尺寸可以重现初始山河。",406,276,628,348);
        T(447,434,"世界种子",19,ink,-1,0,true);
        Entry("seed",seedDraft,549,406,287,s=>{seedDraft=s;toastLife=0;},9,20);
        Btn(850,406,138,38,"随机生成",()=>{seedDraft=Random.Shared.Next(1,99999999).ToString();toastLife=0;ResetFields();});
        T(448,482,"保留世界数量、各界尺寸和开局地图。",17,ink);
        T(448,512,"各界地貌将重新生成，手绘和导入的内容会被覆盖。",17,red);
        Btn(660,550,130,43,"取消",Back);
        Btn(806,550,182,43,"重新生成各界",()=>{
            if(!int.TryParse(seedDraft,out int value)||value<1){Notice("请输入正整数种子");return;}
            var sizes=drafts.Select(m=>(m.Width,m.Height)).ToArray();
            RunMapJob(sizes.Sum(s=>s.Width*s.Height),"生成山河",()=>
                sizes.Select((s,i)=>Region.Generate(value,i,s.Width,s.Height)).ToArray(),maps=>{
                ClearDrafts();seed=value;draftBearings=Compass.Arrange(seed,maps.Length,true);
                foreach(var m in maps){drafts.Add(m);climates.Add(Geography.Roll(m.Seed));}
                Open(Page.Create);PickDraft(pageMap);
            });
        },1,18);
    }
    void EditLand(){
        if(world.IsGreatWild(current)){Notice("兽巢依山川而生，大山不开放地貌修改");return;}
        brush=-1;sculpt=world.Maps[current].Copy();
        Open(Page.Terrain);PickDraft(current);
    }
    void SetCount(int n){
        int first=drafts.Count,extra=Math.Max(0,n-first);
        RunMapJob(extra*worldSide*worldSide,"生成山河",()=>{
            var maps=new Region[extra];
            for(int i=0;i<extra;i++){
                mapStage=$"{Region.Titles[first+i]}   ·   {worldSide} × {worldSide} 格     {i+1} / {extra}";
                maps[i]=Region.Generate(seed,first+i,worldSide,worldSide);
            }
            return maps;
        },maps=>{
            draftBearings=Compass.Arrange(seed,n,true);
            foreach(var draft in maps){drafts.Add(draft);climates.Add(Geography.Roll(draft.Seed));}
            if(n<climates.Count)climates.RemoveRange(n,climates.Count-n);
            if(n<drafts.Count)drafts.RemoveRange(n,drafts.Count-n);
            paintedMaps.RemoveWhere(i=>i>=n);
            if(origin>=n){origin=-1;Notice("原开局图已移除，请重新指定开局地图");}
            PickDraft(Math.Min(n-1,pageMap));
        });
    }
    void PickDraft(int i){
        pageMap=i;brush=-1;painting=false;
        widthText=Draft.Width.ToString();heightText=Draft.Height.ToString();terrainSeed=Draft.Seed.ToString();
        dirtyPreview=true;ResetFields();
    }
    void GenerateDraft(string? file=null,bool reroll=false,Geography? custom=null){
        try{
            if(!int.TryParse(widthText,out int w)||!int.TryParse(heightText,out int h))throw new InvalidDataException("请填写地图宽高");
            Region.Dimensions(w,h);byte[]? pixels=null;
            if(file!=null){
                using var image=Image.LoadFromFile(file);
                if(image==null||image.IsEmpty())throw new InvalidDataException("未能读取图片，请用 PNG、JPG 或 WebP");
                image.Convert(Image.Format.Rgba8);image.Resize(w,h,Image.Interpolation.Bilinear);
                var raw=image.GetData();pixels=new byte[w*h];
                for(int i=0;i<pixels.Length;i++)pixels[i]=Region.Classify(raw[4*i],raw[4*i+1],raw[4*i+2],raw[4*i+3]);
            }
            int localSeed;
            if(reroll)localSeed=Random.Shared.Next(1,99999999);
            else if(!int.TryParse(terrainSeed,out localSeed)||localSeed<1)throw new InvalidDataException("请填写正整数地形种子");
            int baseSeed=localSeed-104729*pageMap;
            var g=localSeed!=Draft.Seed?Geography.Roll(localSeed):custom??climates[pageMap];
            RunMapJob(w*h,"生成"+Draft.Name,()=>Region.Generate(baseSeed,pageMap,w,h,g.Sea,pixels,g.Roughness,g.Forest,g.Mountains),draft=>{
                drafts[pageMap]=draft;climates[pageMap]=g;paintedMaps.Remove(pageMap);
                PickDraft(pageMap);Notice(file==null?"已生成本界，其余地图保留":"识别完毕，可用画笔修正地貌");
            });
        }catch(Exception e){Notice(e.Message);}
    }
    void ImportMap(){
        if(chooser==null){
            chooser=new Godot.FileDialog{Access=Godot.FileDialog.AccessEnum.Filesystem,
                FileMode=Godot.FileDialog.FileModeEnum.OpenFile,UseNativeDialog=true,Title="选择本地卫星图",
                Filters=["*.png,*.jpg,*.jpeg,*.webp ; 地貌照片"]};
            chooser.FileSelected+=file=>{if(view==Page.Create)GenerateDraft(file);};AddChild(chooser);
        }
        chooser.PopupCentered(new Vector2I(880,580));
    }
    readonly Stack<(Region Map,Deposit Mine,byte Before)> placedPeaks=new();
    static readonly string[] oreGradeLabels=["品级 · 随机","品级 · 次品","品级 · 中品","品级 · 上品","品级 · 极品"];
    static readonly string[] oreSizeLabels=["规模 · 随机","规模 · 小型","规模 · 中型","规模 · 大型"];
    Action? nextOreGrade,nextOreSize;
    void OreOptions(int x,int y){
        Btn(x,y,151,35,oreGradeLabels[oreGrade+1],nextOreGrade??=()=>oreGrade=oreGrade==3?-1:oreGrade+1,5);
        Btn(x+160,y,151,35,oreSizeLabels[oreSize+1],nextOreSize??=()=>oreSize=oreSize==2?-1:oreSize+1,5);
    }
    void MarkOre(Deposit d,Func<int,V> point){
        var peak=point(d.Peak);var foot=point(d.Entrance);
        Pictograph((MapSign)d.Grade,peak-V.Down*8,22);
        DrawArc(foot,6,0,Mathf.Tau,16,white,2);
    }
    void Paint(){
        if(!previewRect.HasPoint(pointer)){previousPaint=-1;return;}
        Region m=Draft;var v=(pointer-previewRect.Position)/previewRect.Size;
        int x=(int)(v.X*m.Width),y=(int)(v.Y*m.Height);
        if(brush<0)return;
        int cell=Math.Min(y,m.Height-1)*m.Width+Math.Min(x,m.Width-1);
        if(brush==MineBrush){
            if(!painting&&m.SurveyMine(cell,oreGrade,oreSize) is {} d){
                placedPeaks.Push((m,d,m.Cells[cell]));m.Manual.Add(d);
                if(m.OpenGround(cell))m.Habitable--;
                m.Cells[cell]=3;dirtyPreview=painting=true;
            }
            return;
        }
        foreach(int center in TerrainBrush.Line(m.Width,painting?previousPaint:-1,cell))
        foreach(var (left,right) in TerrainBrush.Rows(m,center,radius))
        for(int k=left;k<=right;k++){
            if(m.OpenGround(k))m.Habitable--;
            m.Cells[k]=(byte)brush;
            if(m.OpenGround(k))m.Habitable++;
        }
        painting=true;previousPaint=cell;
        dirtyPreview=true;
    }
    void FinishPainting(){
        if(!painting)return;
        painting=false;
        if(view!=Page.Create)return;
        paintedMaps.Add(pageMap);
        var draft=Draft;
        RunMapJob(draft.Cells.Length,"重勘山河",()=>{draft.Settle();return draft;},_=>dirtyPreview=true);
    }
    bool DraftReady(){
        if(origin<0){Notice("请先指定唯一开局地图");return false;}
        if(drafts[origin].Habitable==0){Notice("开局图无可居住陆地，请修正地貌或另选地图");return false;}
        if(widthText!=Draft.Width.ToString()||heightText!=Draft.Height.ToString()){Notice("尺寸有改动，请点「生成本界」或导入图片");return false;}
        if(terrainSeed!=Draft.Seed.ToString()){Notice("地形种子有改动，请点「生成本界」");return false;}
        return true;
    }
    void CreateWorld(){
        try{
            var maps=drafts.ToArray();
            RunMapJob(maps.Sum(m=>m.Cells.Length)+World.WildSide*World.WildSide,"勘探山河",
                ()=>new World(seed,0,rules,setupConfig,maps,origin,linkMaps:linkMaps,greatWild:true,unlimitedPopulation:setupUnlimitedPopulation),next=>{
                world=next;ClearDrafts();
                ResetFields();EnterWorld();Speed(0);
                Notice("新世已暂停   ·   B 修改地形   ·   P 投放修士   ·   空格开始推演",untilSpeedChange:true);
            });
        }catch(Exception e){Notice("创世失败 · "+e.Message);}
    }
    static string ReliefName(Region m)=>m.Imported?"导入地貌":Geography.Shape(m.Seed) switch{
        Relief.Coast=>"海岸",Relief.Strait=>"海峡",Relief.Basin=>"环湖",Relief.Islands=>"群岛",Relief.Spine=>"山脊",_=>"河谷"
    };
    static string SuitableLand(Region m)=>m.Habitable==0?"无可居地":m.Habitable*100d/m.Cells.Length is <.1?"< 0.1%":$"{m.Habitable*100d/m.Cells.Length:0.#}%";
    void TerrainControls(Region m){
        var g=climates[pageMap];
        bool edited=m.Imported||paintedMaps.Contains(pageMap);
        Line(130,498,418,line);
        T(131,527,"地貌生成",21,ink,-1,0,true);
        T(545,525,edited?"重新生成会覆盖导入和手绘内容":"改动一项即重新生成本界",15,edited?red:mute,283,2);
        void Row(int col,int row,string title,int value,int min,int max,Func<int,Geography> change){
            int x=131+col*218,y=542+row*65;
            T(x,y+24,title,17,ink);
            Btn(x+69,y,35,34,"−",()=>GenerateDraft(custom:change(Math.Max(min,value-5))));
            T(x+133,y+24,value+"%",18,jade,54,1);
            Btn(x+161,y,36,34,"+",()=>GenerateDraft(custom:change(Math.Min(max,value+5))));
            float percent=value*.01f;
            Fill(x,y+43,197,4,line);Fill(x,y+43,197*percent,4,jade);
            if(new Rect2(x,y,197,48).HasPoint(pointer)){
                string detail=title switch{
                    "海域"=>"海域越大，可供修士落脚的陆地通常越少。",
                    "破碎度"=>"越高，海岸越曲折，陆地越容易分散。",
                    "林地"=>"改变林地的生成比例，草地与林地均可投放修士。",
                    _=>"群峰间会生成山谷。修士可沿谷底行走，山峰阻断陆路。"
                };
                Hint(title+"   "+min+"% – "+max+"%",detail+(edited?" 本界已有手绘或导入内容，调节后将被覆盖。":""));
            }
        }
        Row(0,0,"海域",g.Sea,25,78,n=>g with{Sea=n});
        Row(1,0,"破碎度",g.Roughness,0,100,n=>g with{Roughness=n});
        Row(0,1,"林地",g.Forest,0,100,n=>g with{Forest=n});
        Row(1,1,"山地",g.Mountains,0,35,n=>g with{Mountains=n});
    }
    void DraftMargins(Region m,bool edit){
        if(previewRect.Position.X<748)return;
        T(678,304,edit?"修整":m.Imported?"导入":paintedMaps.Contains(pageMap)?"手绘":"地貌",16,mute,130,1);
        T(678,340,m.Imported?m.Name:ReliefName(m),24,jade,130,1,true);
        Line(630,371,96,new Color(mute,.36f));
        T(678,414,"可居占比",16,mute,130,1);
        T(678,450,SuitableLand(m),26,m.Habitable==0?red:ink,130,1,true);
        T(678,481,$"{m.Habitable:N0} 格",15,mute,138,1);
        DrawTextureRectRegion(art.Atlas,new Rect2(650,558,56,50),art.CompassRose.Region);
        T(1239,304,"图  例",18,jade,112,1,true);
        for(int i=0;i<MineBrush;i++){
            int y=344+41*i;
            Swatch(new(1212,y-2),i);
            T(1263,y+2,toolNames[i],16,ink,56,1);
        }
        Line(1191,537,96,new Color(mute,.36f));
        if(previewRect.HasPoint(pointer)){
            V f=(pointer-previewRect.Position)/previewRect.Size;
            int x=Math.Min((int)(f.X*m.Width),m.Width-1),y=Math.Min((int)(f.Y*m.Height),m.Height-1);
            T(1239,574,toolNames[m.Cells[y*m.Width+x]],18,jade,130,1,true);
            T(1239,603,$"{x}, {y}",15,mute,130,1);
        }else{
            T(1239,578,"草地、林地与山谷",16,mute,124,1);
            T(1239,603,"可供落脚",16,mute,124,1);
        }
    }
    void Creation(){
        bool edit=view==Page.Terrain;var m=Draft;
        Panel(85,40,1270,820);
        Fill(93,48,1254,86,paperInset);
        Emblem(edit?"画笔":"山河",136,91,31,jade);
        SealText(163,105,edit?"修整山河":"创世",38,jade);
        if(edit)T(338,100,"应用后重新勘路，水淹地基会摧毁建筑。",18,ink,828);
        else WorldSizes();
        Btn(1225,73,87,39,"返回",Back,5);
        Fill(579,155,1,654,line);
        if(!edit){
            T(130,177,"人界数量",20,ink,-1,0,true);
            for(int n=1;n<=5;n++){int count=n;Btn(254+(n-1)*61,149,53,39,n.ToString(),()=>SetCount(count),drafts.Count==n?1:0,18);}
            DraftGeography();
            TerrainControls(m);
            Line(130,675,418,line);
            bool unsaved=widthText!=m.Width.ToString()||heightText!=m.Height.ToString()||terrainSeed!=m.Seed.ToString();
            string note=origin<0?"请选定开局地图":drafts[origin].Habitable==0?"开局图无可居住陆地，请换一界或修整地形":
                unsaved?"本界宽高或种子已修改，请先生成本界":$"从{drafts[origin].Name}看起   ·   初始无人，开局后按 P 投放";
            T(339,709,note,16,origin<0||unsaved||drafts[origin].Habitable==0?red:jade,426,1);
            bool hot=Hit(130,732,418,58,()=>{
                if(!DraftReady())return;
                if(live)Ask("新世界将取代当前进度，未保存的记录会丢失。",CreateWorld);else CreateWorld();
            });
            SoftBox(130,732,418,58,hot?jade.Lightened(.1f):jade,25);

            SealText(339,771,"开 启 新 世",27,white,375,1);
            Emblem("前往",hot?513:506,761,28,white);
            Btn(130,801,236,36,$"世界种子  {seed}  ›",()=>{seedDraft=seed.ToString();Open(Page.WorldSeed);});
            T(545,825,setupUnlimitedPopulation?"人口不限":$"人口上限  {setupConfig["population"]:N0}",16,mute,174,2);
            T(610,178,"本界宽高",17,ink);
            Entry("width",widthText,693,152,86,s=>widthText=s,4);
            T(793,178,"×",18,mute,24,1);Entry("height",heightText,807,152,86,s=>heightText=s,4);
            Btn(904,152,115,39,"生成本界",()=>GenerateDraft(),1);
            Btn(1030,152,114,39,"换个种子",()=>GenerateDraft(reroll:true));
            Btn(1155,152,153,39,"导入卫星图",ImportMap);
            if(new Rect2(904,152,240,39).HasPoint(pointer))
                Hint("生成本界","只更新当前地图，其他各界不变。重新生成会覆盖本界的手绘和导入内容。");
            if(new Rect2(1155,152,153,39).HasPoint(pointer))
                Hint("导入卫星图","按当前宽高识别 PNG、JPG 或 WebP。以蓝色为水，绿色为林，导入后可用画笔修正。");
        }else{
            T(133,204,m.Name,31,ink,-1,0,true);
            T(133,253,"平面修图",22,jade,-1,0,true);
            Paragraph(133,291,"选择右图下方的画笔，按住左键涂画。草地、林地与山谷可通行，水域和山峰阻断陆路。",18,21,4,mute);
            Fill(130,378,412,184,new Color(red,.075f));Fill(130,378,4,184,red);
            T(153,415,"动笔前请留意",21,red,-1,0,true);
            Paragraph(153,452,"水淹建筑会毁坏地基，无法飞离的修士须游泳或求救。矿口被淹会在同山另寻入口，找不到时暂停开采。",18,20,5,ink);
            T(133,616,"还原草稿将撤销本次所有涂画。",16,mute);
            Btn(135,649,360,45,"还原草稿",EditLand);
            Btn(135,727,360,56,"应用地貌并重勘道路",()=>{
                try{RunMapJob(m.Cells.Length,"重勘道路",()=>world.PrepareReshape(current,m.Cells),commit=>{
                    commit();ClearDrafts();DiscardTerrain();Open(Page.Game);Notice("本界道路已更新");
                });}
                catch(Exception e){Notice(e.Message);}
            },1,19);
        }
        T(610,229,m.Name,23,ink,92,0,true);
        T(708,228,$"{m.Width} × {m.Height}    ·    可居 {m.Habitable:N0} 格",16,jade,352);
        if(!edit){
            T(1070,228,"地形种子",16,mute);
            Entry("terrainSeed",terrainSeed,1154,201,154,s=>terrainSeed=s,10,16);
        }
        Fill(609,248,700,406,paperInset);
        float scale=Math.Min(690f/m.Width,390f/m.Height);
        var extent=new V(m.Width,m.Height)*scale;
        previewRect=new Rect2(new V(959,451)-extent*.5f,extent);
        DraftMargins(m,edit);
        if(dirtyPreview||preview==null){preview?.Dispose();preview=TextureOf(m);dirtyPreview=false;}
        DrawTextureRect(preview,previewRect,false);
        if(extent.X>=12&&extent.Y>=12)
            Border(previewRect.Position.X-1,previewRect.Position.Y-1,extent.X+2,extent.Y+2,new Color(jade,.7f));
        Hit(previewRect.Position.X,previewRect.Position.Y,extent.X,extent.Y,Paint);
        if(!edit){
            V PositionOf(int c)=>previewRect.Position+new V(c%m.Width+.5f,c/m.Width+.5f)*scale;
            foreach(var d in m.Manual)MarkOre(d,PositionOf);
            if(brush==MineBrush&&previewRect.HasPoint(pointer)){var f=(pointer-previewRect.Position)/extent;int k=(int)(f.X*m.Width)+(int)(f.Y*m.Height)*m.Width;if(m.SurveyMine(k,oreGrade,oreSize) is {} d)MarkOre(d,PositionOf);}
        }
        if(brush>=0&&brush<MineBrush&&previewRect.HasPoint(pointer))DrawArc(pointer,Math.Max(2,radius*scale),0,Mathf.Tau,32,white,2);
        for(int i=0;i<=MineBrush;i++){
            int tool=i-1;
            Btn(610+i*74,672,68,39,tool<0?"停笔":toolNames[tool],()=>brush=tool,brush==tool?1:0);
        }
        Btn(1062,672,45,39,"−",()=>radius/=2);
        T(1179,697,$"笔径 {radius*2+1} 格",16,ink,132,1);
        Btn(1260,672,45,39,"+",()=>radius=Math.Clamp(radius*2,1,64));
        if(!edit){
            Btn(610,718,100,35,"矿山",()=>brush=MineBrush,brush==MineBrush?1:0);
            OreOptions(718,718);
            if(placedPeaks.TryPeek(out var last)&&last.Map==m)Btn(1035,718,84,35,"撤销矿山",()=>{
                placedPeaks.Pop();m.Manual.Remove(last.Mine);m.Cells[last.Mine.Peak]=last.Before;m.Settle();dirtyPreview=true;
            });
        }
        if(edit){
            T(610,751,"地图已暂停。返回会放弃本次改动。",17,jade);
            T(610,789,"浅绿为草地，深绿为林地，灰绿为山峰，灰黄为山谷。",16,mute);
        }else{
            T(610,797,$"每边 {Region.MinSize}–{Region.MaxSize} 格   ·   各界共 {drafts.Sum(d=>d.Cells.Length)+World.WildSide*World.WildSide:N0} 格",16,mute,507);
            Btn(1131,724,176,55,"六图任选",StartVariants,1,20);
            T(1219,807,"仅替换本界",15,mute,176,1);
        }
    }
}
