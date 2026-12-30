using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    sealed record GeoRow(int Map,int Cell,GeoFeature? Feature,string Text,long Tick=-1,GeoChange? Change=null);
    List<GeoRow>? geoRows;
    int geoMap,geoCategory,geoFocus,geoHistoryId;
    GeoRow? geoRow;
    string geoInput="",geoWarning="";
    ImageTexture? geoPreview;
    Rect2 geoRect;
    static readonly string[] geoTabs=["全部","岛陆","山林","水系","沿革"];
    const int GeoPerPage=8;
    int geoPin=-1;
    ulong geoPinUntil;
    Region? geoPinMap;
    void OpenGeo(int focus=0){
        if(!world.Wild||placing||Arena)return;
        Open(Page.GeoAtlas);toastLife=0;
        geoMap=current;geoCategory=0;geoFocus=focus;
        ResetGeoSearch("");
    }
    void ResetGeoSearch(string query){
        filter=query;index=0;geoRows=null;geoHistoryId=0;
        PickGeo(null);
    }
    void PickGeo(GeoRow? item){
        geoRow=item;geoWarning="";geoInput=item?.Feature?.Name??"";
        geoPreview?.Dispose();geoPreview=null;
    }
    void ReviewGeo(int map,int category,string query="",int focus=0){
        geoMap=map;geoCategory=world.IsGreatWild(map)?0:category;geoFocus=focus;
        ResetFields();ResetGeoSearch(query);
    }
    void GeoHistoryFor(int map,int id){
        if(view!=Page.GeoAtlas)Open(Page.GeoAtlas);
        ReviewGeo(map,4);geoHistoryId=id;
    }
    void BuildGeoRows(){
        var rows=geoRows=new();
        string q=filter.Trim();
        bool Matches(string text)=>text.Contains(q,StringComparison.Ordinal);
        bool Include(int map)=>geoMap<0||geoMap==map;
        HashSet<(int Map,int Id)> oldNames=[];
        Dictionary<(int Map,int Id),int> merged=[];
        foreach(var edit in world.GeoEdits.AsEnumerable().Reverse()){
            if(!Include(edit.Map))continue;
            foreach(var d in edit.Changes.Reverse()){
                if(geoCategory==4){
                    if(geoHistoryId!=0&&d.From!=geoHistoryId&&d.To!=geoHistoryId)continue;
                    string line=d.Description();
                    if(Matches(line)||Matches(world.Maps[edit.Map].Name))
                        rows.Add(new(edit.Map,d.Cell,null,line,edit.Tick,d));
                }else if(q!=""){
                    if(d.Event==GeoEvent.Merged)
                        merged[(edit.Map,d.From)]=merged.GetValueOrDefault((edit.Map,d.To),d.To);
                    if(Matches(d.Before))
                        oldNames.Add((edit.Map,merged.GetValueOrDefault((edit.Map,d.From),d.From)));
                }
            }
        }
        if(geoCategory!=4)for(int map=0;map<world.Maps.Length;map++){
            if(!Include(map))continue;
            if(world.IsGreatWild(map)){
                string name=world.Maps[map].Name;
                if(geoCategory==0&&Matches(name))rows.Add(new(map,-1,null,name));
                continue;
            }
            foreach(var f in world.Landmarks(map)){
                int category=f.Kind<=GeoKind.Islet?1:f.Kind is GeoKind.Ridge or GeoKind.Forest?2:3;
                if(geoCategory!=0&&category!=geoCategory)continue;
                if(q!=""&&!Matches(f.Name)&&!Matches(f.TypeName())&&!Matches(world.Maps[map].Name)&&
                    !oldNames.Contains((map,f.Id)))continue;
                rows.Add(new(map,f.Anchor,f,f.Name));
            }
        }
        int first=Math.Max(0,rows.FindIndex(row=>row.Feature?.Id==geoFocus));
        geoFocus=0;index=first/GeoPerPage;
        PickGeo(rows.Count>0?rows[first]:null);
    }
    void LocateGeo(int map,int cell,string label){
        Open(Page.Game);selected=following=0;SwitchMap(map);littleHud=true;
        var m=world.Maps[map];
        zoom=Math.Max(.55f,Fit(m));camera=MapPoint(m,cell);
        geoPinMap=m;geoPin=cell;geoPinUntil=Time.GetTicksMsec()+6000;
        Notice(m.Name+" · "+label+$"   ({cell%m.Width},{cell/m.Width})");
    }
    void ApplyGeoTitle(){
        if(geoRow is not {Feature:{} f} row)return;
        geoWarning=world.RenameGeo(row.Map,f.Id,geoInput);
        if(geoWarning!="")return;
        ReviewGeo(row.Map,0,focus:f.Id);
        Notice("地名已录入山河沿革");
    }
    // Sample the actual survey, including named water channels. Never call
    // Locate from a preview: it would create artificial simulation addresses.
    void MakeGeoPreview(GeoRow row){
        var m=world.Maps[row.Map];var shape=row.Feature;
        float size=Math.Min(264f/m.Width,225f/m.Height);
        int w=Math.Max(1,(int)(m.Width*size)),h=Math.Max(1,(int)(m.Height*size));
        geoRect=new Rect2(1110-w*.5f,359-h*.5f,w,h);
        var bytes=new byte[w*h*4];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int u=(2*x+1)*m.Width/(2*w),v=(2*y+1)*m.Height/(2*h),k=u+v*m.Width;
            bool marked=shape!=null&&(world.GeoAt(row.Map,k)==shape||world.GeoAt(row.Map,k,true)==shape);
            int tone=m.Cells[k] switch{
                0=>marked?0x78dacf:0x215362,1=>marked?0xf3d995:0x8aa586,
                2=>marked?0xbacf79:0x497568,_=>marked?0xeadfc1:0x75807e
            };
            int offset=(x+y*w)*4;
            bytes[offset]=(byte)(tone>>16);bytes[offset+1]=(byte)(tone>>8);bytes[offset+2]=(byte)tone;bytes[offset+3]=255;
        }
        using var image=Image.CreateFromData(w,h,false,Image.Format.Rgba8,bytes);
        geoPreview=ImageTexture.CreateFromImage(image);
    }
    void GeoAtlas(){
        bool mountain=world.IsGreatWild(geoMap);
        Modal("山 河 图 志",mountain?"十万大山全境同名。可查看兽巢和界门的位置。":"点选地名查看范围。小图可点选山水，旧称与并入的地名也可检索。",99,51,1242,798);
        if(!mountain)Btn(929,77,125,37,labels?"隐藏地名":"显示地名",()=>labels=!labels,labels?1:0);
        Btn(1068,77,139,37,"本界全录",()=>ReviewGeo(current,0));
        int span=Math.Min(118,796/(1+world.Maps.Length));
        for(int j=-1;j<world.Maps.Length;j++){
            int which=j;
            ArchiveTab(140+(j+1)*span,173,span-7,38,j<0?"诸界":world.Maps[j].Name,
                ()=>ReviewGeo(which,geoCategory,filter),geoMap==j,17);
        }
        Entry("geoSearch",filter,962,173,258,ResetGeoSearch,28,17).PlaceholderText=mountain?"检索界名":geoHistoryId==0?"检索现名、旧称、地貌":"仅看此地沿革，清空可看全界";
        Btn(1231,173,69,38,"清空",()=>ReviewGeo(geoMap,geoCategory));
        if(!mountain)for(int i=0;i<geoTabs.Length;i++){
            int category=i;
            ArchiveTab(140+101*i,231,93,41,geoTabs[i],()=>ReviewGeo(geoMap,category,filter),geoCategory==i);
        }
        if(geoRows==null)BuildGeoRows();
        var rows=geoRows!;
        Pager(rows.Count,GeoPerPage,411,775);
        T(158,800,rows.Count.ToString("N0")+(geoCategory==4?" 条":" 处"),16,mute,122);
        if(rows.Count==0){
            T(390,448,filter==""?"此处尚无记载":"未查到相符地名",21,mute,470,1);
            if(!mountain&&geoCategory!=4)Btn(300,475,180,42,"查旧址与沿革",()=>ReviewGeo(geoMap,4,filter),1);
        }
        int y=285;
        foreach(var item in rows.Skip(index*GeoPerPage).Take(GeoPerPage)){
            bool hot=Hit(140,y,500,58,()=>PickGeo(item));
            bool active=ReferenceEquals(item,geoRow);
            if(hot||active)Fill(140,y,500,58,celadon);
            if(active){Fill(140,y,3,58,jade);Rhombus(155,y+29,4,jade);}
            var map=world.Maps[item.Map];
            if(world.IsGreatWild(item.Map)){
                T(174,y+35,map.Name,20,active?jade:ink,174,0,true);
                T(355,y+35,"全境",16,mute,69);
                T(617,y+35,map.Cells.Length.ToString("N0")+" 格",15,mute,144,2);
            }else if(item.Feature is {} f){
                T(174,y+35,f.Name,20,active?jade:ink,174,0,true);
                T(355,y+35,f.TypeName(),16,mute,69);
                T(430,y+35,map.Name,16,mute,102);
                T(617,y+35,f.Custom?"手定":f.Area.ToString("N0")+" 格",15,f.Custom?red:mute,113,2);
            }else{
                T(175,y+23,item.Text,18,ink,444,0,true);
                T(175,y+47,map.Name+"　·　"+Lore.Date(item.Tick),15,mute,438);
            }
            Line(150,y+59,478,line);y+=60;
        }
        if(geoRow is not {} row){
            ArchiveNight(676,238,621,506,true);
            T(986,468,"山 河 图 志",32,jade,535,1,true);
            T(986,523,"切换世界或条件，查阅各地沿革",18,mute,535,1);return;
        }
        var m=world.Maps[row.Map];
        ArchiveNight(669,230,631,259);
        if(geoPreview==null)MakeGeoPreview(row);
        DrawTextureRect(geoPreview!,geoRect,false);
        if(world.IsGreatWild(row.Map)){
            T(700,276,"全境",18,mute,258);
            T(699,335,m.Name,34,jade,264,0,true);
            T(700,379,$"{m.Width} × {m.Height} 格",18,ink,248);
            T(700,418,$"兽巢 {world.Mountains!.Dens.Count} 处　界门 {world.MountainGates.Count} 座",17,mute,258);
            Btn(680,511,158,39,"查看兽巢",OpenGreatWild);
            if(world.MountainGates.Count>0)Btn(851,511,158,39,"查看界门",()=>OpenMountainGateList());
            Btn(1129,511,158,39,"在图上查看",()=>{Open(Page.Game);selected=0;SwitchMap(row.Map);littleHud=true;},1);
            return;
        }
        var feature=row.Feature;
        string title=feature?.Name??(row.Change!.Before==""?row.Change.After:row.Change.Before);
        T(700,276,m.Name+"   ·   "+(feature?.TypeName()??"旧址"),18,mute,258);
        T(699,335,title,title.Length>7?29:34,jade,264,0,true);
        T(700,379,feature!=null?$"占地 {feature.Area:N0} 格":Lore.Date(row.Tick),18,ink,248);
        T(700,418,$"横 {row.Cell%m.Width}   纵 {row.Cell/m.Width}",17,mute,248);
        var ground=world.GeoAt(row.Map,row.Cell,true);
        string description=feature==null?"今为"+(world.GeoAt(row.Map,row.Cell)?.Name??"无名山野"):
            ground!=null&&ground!=feature?"地处"+ground.Name:feature.Custom?"手定地名":"依地貌取名";
        T(700,459,description,16,jade,255);
        var mark=geoRect.Position+geoRect.Size*new V((row.Cell%m.Width+.5f)/m.Width,(row.Cell/m.Width+.5f)/m.Height);
        DrawArc(mark,9,0,Mathf.Tau,28,ink,1.3f,true);
        DrawCircle(mark,5,red);DrawCircle(mark,2,ink);
        if(Hit(geoRect.Position.X,geoRect.Position.Y,geoRect.Size.X,geoRect.Size.Y,()=>{
            var p=(pointer-geoRect.Position)/geoRect.Size;
            int c=(int)(p.X*m.Width)+(int)(p.Y*m.Height)*m.Width;
            if(world.GeoAt(row.Map,c) is {} chosen)ReviewGeo(row.Map,0,focus:chosen.Id);
        }))Hint(m.Name,"点击图上山水，查阅当地地名。");
        if(feature!=null){
            T(680,540,"定名",19,jade,77,0,true);
            Entry($"name{row.Map}:{feature.Id}",geoInput,741,511,236,s=>{geoInput=s;geoWarning="";},8,19,_=>ApplyGeoTitle());
            Btn(989,511,126,39,"记入图志",ApplyGeoTitle,1);
            T(683,576,geoWarning.Length>0?geoWarning:"二至八个汉字。更名后，旧记载仍用当时地名。",16,geoWarning==""?mute:red,587);
        }else{
            T(682,543,row.Text,20,jade,440,0,true);
            T(682,578,"定位会前往当年所记之处，地貌以今日为准。",16,mute,575);
        }
        Btn(1129,511,158,39,feature==null?"定位旧址":"在图上查看",()=>LocateGeo(row.Map,row.Cell,feature==null?title+"旧址":title),1);
        Line(680,600,608,line);
        T(683,637,"山河沿革",20,ink,130,0,true);
        Btn(1028,610,123,35,"相关编年",()=>{OpenArchive();chronMap=row.Map;chronKeyword=title;},0);
        if(feature!=null)Btn(1163,610,124,35,"查看沿革",()=>GeoHistoryFor(row.Map,feature.Id));
        else Btn(1163,610,124,35,"查今日地名",()=>ReviewGeo(row.Map,0,focus:world.GeoAt(row.Map,row.Cell)?.Id??0));
        int total=0;
        foreach(var edit in world.GeoEdits.AsEnumerable().Reverse()){
            if(edit.Map!=row.Map)continue;
            foreach(var d in edit.Changes.Reverse()){
                if(feature==null?d.Before!=title&&d.After!=title:d.From!=feature.Id&&d.To!=feature.Id)continue;
                int top=659+total*47;
                Rhombus(691,top+16,4,total==0?red:jade);
                T(709,top+21,Lore.Date(edit.Tick),15,mute,162);
                T(876,top+21,d.Description(),17,ink,407);
                if(++total==3)break;
            }
            if(total==3)break;
        }
        if(total==0)T(688,696,"自开天以来，尚无分合或更名。",17,mute,555);
    }
}
