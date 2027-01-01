using Godot;
using WenXian.Sim;
using System.Text;

namespace WenXian.Game;

internal enum ItemKind { Wear,Costume,Tool,Plan,Herb,Drug,Supply,Book,Manual,Weapon,Flight,Timber }
internal readonly record struct PanelStamp(ItemKind Kind,int Number,int Style=0,int Rank=0,int Focus=0,int Quality=-1){
    internal static PanelStamp Wear(BodySlot slot,Pattern? d)=>slot==BodySlot.Weapon?
        new(ItemKind.Weapon,WeaponArt.Slot(d!)):
        new(ItemKind.Wear,(int)slot,d is {Myth:true}?5+d.Rank:d?.Style??0,d?.Rank??0,(int)(d?.Focus??Affinity.Mana));
    static readonly Dictionary<string,PanelStamp> titles=Index();
    static Dictionary<string,PanelStamp> Index(){
        var index=new Dictionary<string,PanelStamp>(StringComparer.Ordinal);
        foreach(var d in Armory.All)index.Add(d.Name,Wear(d.Slot,d));
        for(int n=1;n<=100;n++)index.Add(World.RobeTitle(n),new(ItemKind.Costume,n-1));
        for(int i=0;i<Formula.All.Length;i++){
            var f=Formula.All[i];
            index[f.Name]=new(ItemKind.Tool,i);
            var plan=new PanelStamp(ItemKind.Plan,i);
            index[Formula.PlanNames[i]]=plan;
            index[f.Name+(f.Slot==GearSlot.Paper?"符谱":"图纸")]=plan;
            for(int r=f.Law?.Rank??0;r<=f.MaxTier;r++)for(int q=0;q<Formula.Grades.Length;q++)
                index.Add(Formula.Title((Design)i,r,q),new(ItemKind.Tool,i,Rank:r,Quality:q));
        }
        for(int i=0;i<Medicine.Count;i++)index.Add(Medicine.Names[i],new(i<Medicine.Bone?ItemKind.Herb:ItemKind.Drug,i));
        index.Add("筑基丹",new(ItemKind.Drug,Medicine.Count));
        for(int i=0;i<World.SupplyNames.Length;i++)index.Add(World.SupplyNames[i],new(ItemKind.Supply,i));
        index.Add("灵石",new(ItemKind.Supply,5));index.Add("补天石",new(ItemKind.Supply,6));
        index.Add("木料",new(ItemKind.Timber,0));
        index.Add("渡云舟",new(ItemKind.Flight,12));index.Add("青锋剑",new(ItemKind.Flight,13));
        foreach(var b in World.Manuscripts){
            var book=new PanelStamp(ItemKind.Manual,(int)b.Art-1);
            index.Add(b.Name,book);index.Add("《"+b.Name+"》卷册",book);index.Add("秘籍·"+b.Name,book);
        }
        return index;
    }
    internal static PanelStamp Book(ReadOnlySpan<char> title){
        // Stable across worlds and sessions. The cover has a family colour, seal and spine bands.
        int hash=0;
        foreach(char c in title)hash=unchecked(hash*31+c);
        return new(ItemKind.Book,hash&4095);
    }
    internal static bool Find(string title,out PanelStamp icon){
        if(titles.TryGetValue(title,out icon))return true;
        if(title.StartsWith('《')&&title.EndsWith('》')){icon=Book(title.AsSpan(1,title.Length-2));return true;}
        if(title.StartsWith("抄本·",StringComparison.Ordinal)){icon=Book(title.AsSpan(3));return true;}
        int suffix=title.IndexOf(" #",StringComparison.Ordinal);
        if(suffix<0)suffix=title.IndexOf(" · ",StringComparison.Ordinal);
        return suffix>0&&titles.TryGetValue(title[..suffix],out icon);
    }
}

public partial class Main {
    readonly Dictionary<PanelStamp,CanvasTexture> itemTiles=new();
    readonly Queue<PanelStamp> tileOrder=new();
    static readonly Color[] qualityPigments=[new("e1c59a"),new("61d8b6"),new("61c9ff"),new("ffc949")];
    CanvasTexture? silkTiles,tradeAtlas,attireAtlas;
    CanvasTexture LoadItemSheet(string name){
        using var image=new Image();
        if(image.LoadPngFromBuffer(Godot.FileAccess.GetFileAsBytes(Folio+name))!=Error.Ok||image.DetectAlpha()==Image.AlphaMode.None)
            throw new InvalidDataException("图集 "+name);
        // The material atlas carries a translucent white paper ground. Treat
        // coverage below the ink as transparent before filtering small icons.
        if(name=="Goods.png"){
            image.Convert(Image.Format.Rgba8);
            var pixels=image.GetData();
            for(int i=3;i<pixels.Length;i+=4)
                pixels[i]=(byte)Math.Clamp((pixels[i]-210)*7,0,255);
            image.SetData(image.GetWidth(),image.GetHeight(),false,Image.Format.Rgba8,pixels);
        }
        image.GenerateMipmaps();
        var atlas=WeaponArt.Texture(image);
        atlas.TextureFilter=TextureFilterEnum.LinearWithMipmaps;
        TreeExiting+=()=>atlas.Dispose();
        return atlas;
    }
    void PaintedItem(bool garment,int cell,int x,int y,float h,Color tint){
        var sheet=garment?(attireAtlas??=LoadItemSheet("Attire.png")):(tradeAtlas??=LoadItemSheet("Goods.png"));
        int cols=garment?3:4;
        float d=sheet.GetWidth()/(float)cols;
        DrawTextureRectRegion(sheet,new(x-h*.5f,y-h*.5f,h,h),new(cell%cols*d,cell/cols*d,d,d),tint);
    }
    CanvasTexture SilkSheet(){
        if(silkTiles!=null)return silkTiles;
        using var image=new Image();
        if(image.LoadWebpFromBuffer(Godot.FileAccess.GetFileAsBytes("res://Data/SilkIcons.webp"))!=Error.Ok||
           image.GetSize()!=new Vector2I(1280,1280))throw new InvalidDataException("霓裳衣样");
        return silkTiles=WeaponArt.Texture(image);
    }
    bool ItemIcon(string name,int x,int y,int h,bool book=false,char cut='B',bool grid=false){
        PanelStamp stamp;
        if(book)stamp=PanelStamp.Book(name);
        else if(!PanelStamp.Find(name,out stamp))return false;
        if(stamp.Kind==ItemKind.Costume){
            int body="BDCP".IndexOf(cut);
            if(body<0)throw new InvalidDataException("霓裳体型 "+cut);
            int id=body*100+stamp.Number;
            DrawTextureRectRegion(SilkSheet(),new Rect2(x-h/2,y-h/2,h,h),new Rect2(id%20*64,id/20*64,64,64));
        }else DrawStamp(stamp,x,y,h,Colors.White,grid);
        return true;
    }
    void DrawStamp(PanelStamp stamp,int x,int y,int h,Color tone,bool grid=false){
        var kind=stamp.Kind;int num=stamp.Number;
        if(kind==ItemKind.Supply){PaintedItem(false,num,x,y,h*.94f,tone);return;}
        if(kind==ItemKind.Weapon){armArt.Draw(DrawingCanvas,num,x,y,h);return;}
        if(kind==ItemKind.Herb){
            herbs.DrawPlate(DrawingCanvas,new(x,y+h*.34f),num,h/37f,true);return;
        }
        if(kind==ItemKind.Flight||kind==ItemKind.Tool&&num>=(int)Design.WindNail)
            armArt.Draw(DrawingCanvas,kind==ItemKind.Flight?num:num-(int)Design.WindNail,x,y,h,true);
        else{
            var shape=stamp with{Quality=-1};
            if(kind==ItemKind.Tool&&num>=(int)Design.Fire)shape=shape with{Rank=0};
            if(!itemTiles.TryGetValue(shape,out var tile)){
                using var image=new Image();
                if(image.LoadSvgFromString(new ItemDrawing(shape).Svg(),1.6f)!=Error.Ok)
                    throw new InvalidDataException("物品图案 "+stamp);
                image.GenerateMipmaps();
                tile=WeaponArt.Texture(image);
                tile.TextureFilter=TextureFilterEnum.LinearWithMipmaps;
                // References submitted in this frame must stay alive through the draw.
                if(itemTiles.Count>=256)itemTiles.Remove(tileOrder.Dequeue());
                itemTiles.Add(shape,tile);tileOrder.Enqueue(shape);
            }
            DrawTextureRect(tile,new Rect2(x-h*2/5,y-h/2,h*4/5,h),false,tone);
        }
        if(kind==ItemKind.Plan&&num>=(int)Design.WindNail)
            armArt.Draw(DrawingCanvas,num-(int)Design.WindNail,x+h/15,y,h*47/100,true);
        if(stamp.Quality>=0){
            float s=Mathf.Max(1,h*.039f);
            for(int i=0;i<=stamp.Quality;i++){
                var pos=new Vector2(x+h*.34f,y+(grid?-1:1)*(h*.33f-i*3.2f*s));
                DrawCircle(pos,1.55f*s,new Color("232839"));DrawCircle(pos,s,qualityPigments[stamp.Quality]);
            }
        }
    }
}

// Native vector art for items without an existing mesh. Dark keylines against paper,
// light metal edges against jade. No text or fonts baked into the pictures.
internal sealed class ItemDrawing(PanelStamp stamp){
    readonly StringBuilder body=new();
    const string Ink="#212535",Light="#fff1ad",Gold="#efb657",Paper="#fce8b5",Brass="#9e522c";
    const string Silk="url(#s)",Metal="url(#m)",Gem="url(#g)";
    static readonly string[] dyes=[
        "b73b2a","2961a0","118d87","578738","df6229","6455a1","2882ae","ba485e","af3362","2a5075",
        "5f51c2","299661","902541","284990","2385ad","8a9837","ac3424","365782","266777","48855f",
        "ae464b","08615e","da691a","237ba4","6e3d95"
    ];
    static readonly string[] accents=["ffb052","80d9fa","96ffe0","e6ed79","ffdeb6","cdabff","84f8ff","ffb093"];
    string dye="",glint="";
    int num=stamp.Number,style=stamp.Style,rank=stamp.Rank,focus=stamp.Focus;
    void Path(string d,string fill,string stroke=Ink,float weight=2.5f)=>
        body.Append($"<path d='{d}' fill='{fill}' stroke='{stroke}' stroke-width='{weight.ToString(System.Globalization.CultureInfo.InvariantCulture)}'/>");
    void Line(string d,string tint,float w=2)=>Path(d,"none",tint,w);
    void Oval(int x,int y,int rx,int ry,string fill,string stroke=Ink,float weight=2)=>
        body.Append($"<ellipse cx='{x}' cy='{y}' rx='{rx}' ry='{ry}' fill='{fill}' stroke='{stroke}' stroke-width='{weight.ToString(System.Globalization.CultureInfo.InvariantCulture)}'/>");
    void Turn(float deg,int x=40,int y=50)=>body.Append($"<g transform='rotate({deg.ToString(System.Globalization.CultureInfo.InvariantCulture)} {x} {y})'>");
    void End()=>body.Append("</g>");
    void Jewel(int x,int y,int r,int shape=0){
        if(shape%3==0)Oval(x,y,r,r,Metal,Ink,1.8f);
        else if(shape%3==1)Path($"M{x} {y-r-2}l{r+1} {r+2} -{r+1} {r+2} -{r+1} -{r+2}Z",Metal);
        else Path($"M{x-r} {y-r/2}l{r} -{r/2+1} {r} {r/2+1}v{r}l-{r} {r/2+1} -{r} -{r/2+1}Z",Metal);
        Oval(x,y,r*2/3,r*2/3,Gem,Brass,1.25f);
        Oval(x-r/4,y-r/4,Math.Max(1,r/5),Math.Max(1,r/6),"#fffdee","none");
    }
    void Cord(int x,int y,int len){
        Line($"M{x} {y}q-4 7 0 {len}",Ink,5);
        Line($"M{x} {y}q-4 7 0 {len}",Gold,2);
        Path($"M{x} {y+len-6}l5 12 -8 1Z",Silk,Brass,1.5f);
    }
    void Wear(){
        int v=style%10,t=rank,u=focus;
        int a=12+v%5*2,b=74-v%4*4;
        switch((BodySlot)num){
            case BodySlot.Crown:
                for(int i=-2;i<=2;i++){
                    int h=10+Math.Abs(i)*(5+v%4*3)+(i==0?0:6-t);
                    int x=40+i*(10+t);int w=6+v%3;
                    Path($"M{x-w} 64Q{x-w} 44 {x+i*5} {h}Q{x+w} 45 {x+w} 65Z",i%2==0?Metal:Silk);
                    if(v%2==1||i==0)Oval(x+i*5,h,3,4,glint);
                }
                Path($"M11 54Q40 {37-v} 69 54L65 75Q40 84 15 75Z",Silk);
                Line("M14 56Q40 43 66 56M16 71Q40 80 64 71",Gold,4);
                if(v>4)Line("M8 58L73 42",Light,3);
                Jewel(40,55,11+t,v);break;
            case BodySlot.Shirt:case BodySlot.Robe:
                bool coat=num==(int)BodySlot.Robe;
                int end=coat?89:68+v%4*2,cuff=coat?61+v*2:34+v*2;
                int span=coat?9+v%3*3:19+v%4;
                Path($"M30 13L15 {18+v} 4 {cuff} 18 {cuff+5} 23 44 57 44 62 {cuff+5} 76 {cuff} 65 {18+v} 50 13Z",Silk);
                Line($"M6 {cuff-7}l13 5M74 {cuff-7}l-13 5",Metal,5);
                Path($"M28 12Q40 20 52 12L60 26 54 49 {80-span} {end-3}Q40 {end+5} {span} {end-3}L26 49 20 26Z",Silk);
                Path($"M28 12L43 30 52 12 58 18 30 53 24 48 36 36 22 18Z",u==4?Metal:Paper);
                Line($"M27 55L{span+6} {end-8}M40 55L37 {end}M52 55L{72-span} {end-7}",dye,3);
                Line($"M{span+1} {end-8}Q40 {end} {79-span} {end-8}",Gold,3);
                if(v>=4||t>=3)Line($"M23 24Q30 22 31 31M57 24Q50 22 49 31M31 {end-14}l5 -6 5 6 5 -6 5 6",glint,2);
                Path("M24 46H56V55H24Z",Metal);Jewel(39,50,6+t,v);
                if(coat)Cord(48,53,15+v);break;
            case BodySlot.Trousers:
                int gap=5+v%4*2;
                Path($"M20 16H60Q{74-v} 45 66 81L{40+gap} 86 40 {43+v} {40-gap} 86 14 81Q{6+v} 45 20 16Z",Silk);
                Line($"M14 {72-v}l19 4M66 {72-v}l-19 4M28 25L24 66M52 25L56 66",glint,3);
                Path("M19 14H61V26H19Z",Metal);Cord(42,23,17+v);Jewel(40,22,7+t,v);break;
            case BodySlot.Belt:
                Turn(-14+v);
                Cord(54,54,21+t*2);
                Oval(40,44,33,17,Ink,Gold,3);
                Path($"M7 42Q40 {60+v} 73 42L70 64Q40 {75+v} 10 64Z",Silk);
                Line("M10 46Q40 61 70 46M11 60Q40 72 69 60",Gold,3);
                for(int i=0;i<v%4+1;i++){Oval(14+i*4,55+i,2,3,Light);Oval(66-i*4,55+i,2,3,Light);}
                Jewel(40,57,12+t,v);End();break;
            case BodySlot.Bracers:
                Turn(22);
                Path($"M{a} 20Q40 7 {80-a} 20L56 {b+5} 40 88 24 {b+5}Z",Silk);
                for(int i=0;i<3+v%4;i++)Line($"M{a+i} {20+i*7}Q40 {32+i*7} {80-a-i} {20+i*7}",Metal,4);
                Path("M24 60L40 74 56 60 56 70 40 85 24 70Z",Metal);Jewel(40,48,11+t,v);End();break;
            case BodySlot.Boots:
                for(int side=0;side<2;side++){
                    body.Append($"<g transform='translate({side*21-2} {side*10+2}) scale(.78 .89)'>");
                    int top=15+v%4*6;
                    Path($"M25 {top}L66 {top-4} 62 79Q37 92 6 82Q4 69 23 66L33 55Z",Silk);
                    Line($"M28 {top+5}L65 {top+1}M8 78Q32 84 61 75",Metal,6);
                    Line($"M35 44L58 56 35 61M12 72Q33 77 41 68",glint,3);
                    Jewel(46,54,9+t,v);End();
                }break;
            case BodySlot.Ring:
                Turn(22+v*2);
                Oval(40,55,26,31,"none",Ink,13);Oval(40,55,26,31,"none",Metal,9);
                for(int i=-1;i<=1;i+=2)Jewel(40+21*i,36,6+v%5,t);
                Jewel(40,27,13+t+v%4,v);End();break;
            case BodySlot.Necklace:
                Oval(40,37,28,27,"none",Ink,6);Oval(40,37,28,27,"none",Gold,3);
                for(int i=0;i<=6+v%4;i++){
                    double angle=Math.PI*(i/(6d+v%4));int r=3+(i+v)%3;
                    Oval(40+(int)(28*Math.Cos(angle)),37+(int)(27*Math.Sin(angle)),r,r,Gem);
                }
                Cord(40,68,17);Jewel(40,65,10+t+v%4,v);break;
        }
        // Realm stitching and different stone cuts for all five mythical sets.
        if(t>0||u==4){
            for(int i=0;i<=t;i++)Oval(40+(2*i-t)*4,94,3,2,u==4?Gold:glint,Ink,1.2f);
        }
    }
    static readonly int[] toolDyes=[
        9,0,2,3,6,4,5,6,5,7,10,2,9,1,3,4,12,3,2,9,4,3,0,9,16,
        4,7,6,1,5,0,3,2,6,4,1,9,7,2,3,0,5,4,16,1,2,3,8,21
    ];
    static readonly string[] glyphs=[
        "M40 24Q55 44 40 51Q22 46 40 24Z","M47 23L30 39H44L33 55",
        "M41 23L44 33 53 32 48 40 52 50 39 45 28 50 33 40 28 32 37 33Z",
        "M40 24L53 38 40 52 27 38Z M29 38H51M40 24V52",
        "M27 28L40 24 53 28V37Q50 48 40 53Q30 48 27 37Z",
        "M27 29H48Q56 27 49 22M27 37H53M27 45H45L38 53",
        "M40 53V31M40 39Q26 38 28 26Q39 27 40 39Q54 38 52 26Q41 27 40 39",
        "M27 26H53V50H27Z M33 35H47M40 29V47M33 42H47",
        "M27 30L40 23 53 30M27 37H53M40 33V53L32 45M40 53L48 45"
    ];
    void Tool(){
        var f=Formula.All[num];int v=f.Variant,r=12+v*2;
        if(f.Slot==GearSlot.Paper){
            Turn(9);
            Path("M19 8H61V91L40 84 19 91Z",Paper);
            Line("M23 84V13H57V84M27 18H53M26 58H54",dye,3);
            Line(glyphs[num-(int)Design.Fire],dye,4);
            Line("M28 62L40 74 46 64 35 67 43 80M51 62V76",Brass,3);
            End();return;
        }
        switch(f.Form){
            case RelicForm.Pin:
                Turn(32);
                Path("M40 5L47 65 40 79 33 65Z","url(#silver)");
                Line("M40 13V64",dye,2);
                Cord(40,72,16);Jewel(40,68,7+v,v);End();break;
            case RelicForm.Mirror:
                Turn(25);
                Path("M33 43H47L45 88H35Z",Metal);Jewel(40,81,6,v);
                Oval(40,39,29,29,Metal);
                Oval(40,39,21,21,Gem,Ink,3);
                Line("M25 38Q32 22 46 26",Light,4);
                for(int i=0;i<4+v;i++){Turn(i*360f/(4+v),40,39);Oval(40,14,3,4,glint);End();}
                End();break;
            case RelicForm.Shuttle:
                Turn(36);Path("M40 7Q71 49 40 92Q9 49 40 7Z","url(#silver)");
                Path($"M40 18L{40+r} 70 40 60 {40-r} 70Z",Silk);Jewel(40,51,8+v,v);End();break;
            case RelicForm.Stamp:
                Path("M8 54L41 40 72 54V74L41 88 8 74Z",Metal);
                Path("M9 54L41 66 71 54 41 41Z",Silk);
                Line("M10 69L41 81 70 69M41 65V83",Brass,4);
                Jewel(40,38,16+v,v);break;
            case RelicForm.Shield:
                Path($"M40 9L{73-v} 26 65 67 40 89 15 67 {7+v} 26Z",Metal);
                Path("M40 18L63 31 58 60 40 78 22 60 17 31Z",Silk);
                Line("M40 18V77M19 40L40 61 61 40",Gold,4);
                Jewel(40,44,r-4,v);break;
            case RelicForm.Dome:
                Path("M8 68Q11 19 40 19Q69 19 72 68Q40 83 8 68Z",Gem);
                Line("M14 66Q40 79 66 66M25 60Q29 29 40 24Q51 29 55 60",Metal,5);
                Jewel(40,21,8+v,v);Oval(40,67,32,7,"none",Light,3);break;
            case RelicForm.Jade:
                Cord(40,63,21);Oval(40,22,11,13,"none",Ink,6);Oval(40,22,11,13,"none",Gold,3);
                Jewel(40,49,25+v,v);Oval(40,49,8,8,Ink,Light,3);break;
            case RelicForm.Charm:
                Turn(15);Cord(40,66,19);
                Path("M17 24L40 10 63 24V62L40 75 17 62Z",Silk);
                Line("M22 27L40 16 58 27V58L40 69 22 58Z",Light,3);
                Line(glyphs[v+3],glint,3);End();break;
            default:throw new InvalidOperationException(f.Name);
        }
        if(v>0)for(int i=0;i<v;i++)Oval(40+(2*i-v+1)*4,94,3,2,glint);
    }
    static readonly string[] manualMarks=[
        "M45 23A16 16 0 1 0 55 48Q28 49 45 23Z",
        "M40 32Q30 15 24 33Q24 44 40 55Q58 44 56 33Q50 15 40 32Z",
        "M22 34Q36 18 42 32T57 30M22 43Q36 27 42 41T57 39M22 52Q36 36 42 50T57 48",
        "M40 18V58M30 48H50M24 25L34 42M56 25L46 42",
        "M25 53Q40 59 55 53M40 49V23M40 44L26 29M40 44L55 31M22 41H31M49 41H58",
        "M24 23L35 31H45L56 23 53 45 40 56 27 45ZM30 37L36 41M50 37L44 41",
        "M24 36L31 28 39 32 44 23 54 29 55 42 47 55H32ZM31 28V41M40 32V39M48 29V40"
    ];
    void Volume(){
        bool plan=stamp.Kind==ItemKind.Plan;
        Turn(plan?-6:-11);
        Path("M13 14L62 10 68 76 16 88Z",Paper);
        Path("M13 11L61 8 66 71 16 80Z",Silk);
        Line("M23 11L25 78M16 81L66 72",Ink,3);
        Line("M15 20H25M15 36H25M16 52H26M17 68H26",Paper,3);
        if(!plan){
            Path("M47 14L56 13 58 42 49 43Z",Paper,Brass,1);
            for(int i=0;i<3;i++)Line($"M50 {19+i*6}h4",Ink,2);
        }
        if(plan){
            Path("M26 18L60 15 63 65 29 70Z",Paper,Brass,1.5f);
            Line("M27 16L59 13M28 72L63 67",Light,2);
            if(num<(int)Design.WindNail){
                body.Append("<g transform='translate(24 16) scale(.51)'>");
                Tool();End();
            }
        }else if(stamp.Kind==ItemKind.Manual){
            Line("M29 18L42 17M27 69L62 63",Light,2);
            body.Append("<g transform='translate(8 17) scale(.81)'>");
            Line(manualMarks[num],Light,3.6f);End();
            Cord(60,63,19);
        }else{
            Jewel(40,51,10+num%5,num%3);
            for(int i=0;i<=num/6%4;i++)Line($"M29 {19+i*4}h12",glint,1.6f);
        }
        End();
    }
    void Drug(){
        if(num==Medicine.Lingzhi){
            Path("M30 83Q47 65 35 42L46 35Q67 68 43 86Z",Paper);
            Path("M32 50C10 63 1 31 20 23Q30 6 48 16C74 10 87 50 56 54Q38 40 32 50Z",Gem);
            Line("M16 42Q12 33 27 28Q45 13 62 31M23 45Q38 27 55 39",Light,3);
            Oval(48,27,4,5,"#e6ffff","none");
        }else if(num==Medicine.SunFruit){
            Path("M40 42Q32 9 65 10Q62 32 40 42M41 34Q30 11 10 19Q15 31 41 34Z","#40a960");
            Path("M40 38C6 15 1 77 40 87C79 75 75 15 40 38Z",Gem);
            Line("M23 52Q26 43 32 45M38 76Q52 65 50 46",Light,4);
        }else if(num==Medicine.GoldSand){
            Path("M7 55L22 46 33 28 50 39 54 32 76 57 53 72 22 69Z",Silk,Gold);
            for(int i=0;i<12;i++)Oval(17+i*21%48,46+i*17%23,3,2,Light,Brass,1);
            Path("M6 56Q42 76 74 56Q68 90 24 83Z",Metal);
        }else if(num==Medicine.BloodRoot){
            Path("M36 26Q6 16 17 7Q36 7 40 25Q52 5 63 17Q60 31 40 30Z","#65a356");
            Path("M35 24C8 40 48 51 18 74L35 65 43 86 49 60Q62 80 64 72Q51 61 54 48T35 24Z",Gem);
            Line("M31 39L43 42M35 50L47 49M40 62L42 62",Light,3);
        }else if(num==Medicine.VeinEssence){
            Path("M8 69L11 37 25 52 39 9 55 47 67 32 70 74 43 87Z",Gem);
            Line("M39 14L44 68 63 46M44 68L17 50",Light,3);
            Jewel(40,66,14,1);
        }else if(num==Medicine.DragonScale){
            Path("M40 8Q48 25 67 35Q71 76 40 89Q9 76 13 35Q30 27 40 8Z",Silk,Gold,4);
            Line("M20 40Q37 34 40 21Q48 33 60 40M19 52L40 70 61 52M40 41V70",Light,3);
        }else if(num==Medicine.WoodHeart){
            Path("M10 37L51 12 71 25 63 49 39 83 17 75Z","#814529");
            Oval(31,56,23,28,Gem,Gold,4);Oval(31,56,14,19,"none",Light,2);
            Path("M32 56Q33 26 68 15Q71 40 32 56Z","#6cc64e");
            Line("M32 56L62 22",Light,3);Jewel(31,56,7);
        }else if(num==Medicine.Bone||num==Medicine.ThunderBone){
            Turn(35);Path("M31 26C6 14 30 2 40 16C55 3 73 22 49 29L47 70C69 86 46 97 40 83C29 96 8 81 31 69Z",Paper);
            Line("M33 29V64",Light,5);
            if(num==Medicine.ThunderBone)Path("M49 23L28 54 42 51 32 75 56 41 44 43Z",Gem);
            End();
        }else if(num==Medicine.Blood||num==Medicine.AgedBlood){
            Path("M40 9Q84 72 40 85Q-4 72 40 9Z",Gem);
            Line("M26 62Q24 52 35 35",Light,4);
            if(num==Medicine.AgedBlood)Jewel(43,61,14,1);
        }else if(num==Medicine.Core){
            Jewel(40,51,30,2);Line("M28 48L40 34 51 52 40 68Z",Light,3);
        }else{
            int neck=24+(num%3)*4,wide=21+num%4*2;
            Path($"M29 17H51V{neck}Q{40+wide+11} 44 {40+wide} 71Q40 96 {40-wide} 71Q{29-wide} 44 29 {neck}Z",Silk);
            Path("M28 8H52V18H28Z",Metal);
            Line("M27 22H54L62 42",Gold,4);Oval(40,56,wide-7,wide-6,Gem,Light,2);
            body.Append("<g transform='translate(11 29) scale(.72)'>");
            Line(glyphs[num-Medicine.Spring],Light,4);End();
            Oval(30,45,3,5,"#fffef7","none");
        }
    }
    internal string Svg(){
        int id=stamp.Kind switch{
            ItemKind.Wear=>focus==4?20+rank:4*rank+focus,
            ItemKind.Manual=>new[]{5,7,1,4,3,10,12}[num],
            ItemKind.Drug=>new[]{0,0,0,0,0,9,12,10,2,0,9,12,10,16,14,21,11,3,1,7,0,2,5,22,4}[num],
            ItemKind.Tool or ItemKind.Plan when num<(int)Design.WindNail=>toolDyes[num],
            _=>(num*7+rank*3)%dyes.Length
        };
        dye="#"+dyes[id];glint="#"+accents[id%8];
        body.Append("<svg xmlns='http://www.w3.org/2000/svg' width='80' height='100' viewBox='0 0 80 100' stroke-linejoin='round' stroke-linecap='round'><defs>");
        void Gradient(string name,string a,string b,string c,string d)=>body.Append(
            $"<linearGradient id='{name}' x1='0%' y1='0%' x2='92%' y2='68%'><stop stop-color='{a}'/><stop offset='.32' stop-color='{b}'/><stop offset='.65' stop-color='{c}'/><stop offset='1' stop-color='{d}'/></linearGradient>");
        Gradient("s",glint,dye,dye,Ink);Gradient("m",Brass,Light,Gold,Brass);
        Gradient("silver","#ffffff","#e1eff5","#7896ac","#445a75");
        Gradient("g","#ffffff",glint,dye,Ink);
        body.Append("</defs>");
        switch(stamp.Kind){
            case ItemKind.Wear:Wear();break;
            case ItemKind.Tool:Tool();break;
            case ItemKind.Drug:Drug();break;
            case ItemKind.Timber:
                for(int i=2;i>=0;i--){
                    int x=24+i*14,y=60+(i&1)*14;
                    Path($"M{x-8} {y-4}l23 -23 12 11 -23 23Z","#985b32");
                    Line($"M{x} {y-9}l16 -16","#dfa56c",2);
                    Oval(x,y,9,8,"#e5b17b");Oval(x,y,5,4,"none","#a26840",1.4f);
                }
                break;
            default:Volume();break;
        }
        return body.Append("</svg>").ToString();
    }
}
