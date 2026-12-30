using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
namespace WenXian.Game;

public partial class Main
{
    string Location(Actor p)=>p.Guardian>0&&world.Get(p.Guardian) is {Moving:true} g?"随行 · "+Location(g):p.Act==Work.Lodge?"归往"+world.Lodging(p):p.WalkingOut?world.Here(p):p.Act==Work.Arrive?"山野 → "+world.Place(p.Site):p.Moving?(world.OnMap(p)<0?world.Place(p.Site):world.Here(p))+" → "+world.Place(p.Target):world.Here(p);
    // Only the visible page is formatted. Keep live profiles, biographies and
    // techniques separate so a deceased person never gets a reconstructed face.
    readonly record struct ListRow(Actor? Person=null,Book? Volume=null,Law? Technique=null);
    int directoryFocus;
    (Page page,int index,int mode,string filter,int row,int id,WeakReference<World> owner)? directoryReturn;
    void ReadDirectoryRow(ListRow row){
        if(row.Person!=null){directoryReturn=null;Select(row.Person.Id);return;}
        directoryReturn=(view,index,sub,filter,directoryFocus,row.Technique?.Id??row.Volume!.Id,new(world));
        if(row.Technique is {} f)SeeLaw(f);
        else Select(row.Volume!.Id);
    }
    bool ReturnToDirectory(){
        if(directoryReturn is not {} previous||view is not (Page.Law or Page.Story))return false;
        directoryReturn=null;
        if(!previous.owner.TryGetTarget(out var source)||source!=world)return false;
        if(view==Page.Law?(lawOrigin!=Page.Library||previous.page!=Page.Library||lawId!=previous.id):
            (previous.page!=Page.Books||storyId!=previous.id))return false;
        Open(previous.page);
        (index,sub,filter,directoryFocus)=(previous.index,previous.mode,previous.filter,previous.row);
        return true;
    }
    void DirectoryPage(){
        const int left=148,top=269,width=786,per=9,step=53;
        bool library=view==Page.Library,books=view==Page.Books;
        string title=library?"功法谱":books?"收藏与传记":"修士名录";
        string hint=library?"卷目默认列出可公开传承的功法。查个人初悟可搜索「筑基初悟」或打开修士的功法页。":
            books?"初入元婴自动收藏。身故后清空生平，仍在收藏中的修士留传。":
            "可搜姓名、曾用名、门派、人格、心性、先天属性、功法或处境。输入 # 和编号可直查一人。";
        Modal(title,hint,110,76,1220,748);
        var entry=Entry("peopleSearch",filter,739,102,364,v=>{index=0;filter=v;},24);
        entry.PlaceholderText=library?"检索功法、招式或开创者":books?"检索姓名、曾用名、境界或地点":"姓名、曾用名、#编号或「心性 善良」";
        if(filter!="")Btn(1115,102,76,38,"清空",()=>{index=0;filter="";ResetFields();});
        string[] modes=library?["新近开创","按品级","按传人"]:books?["全部","在世","已故"]:["按境界","按年龄","按编号"];
        for(int i=0;i<3;i++){
            int tab=i;
            Btn(left+142*i,195,131,35,modes[i],()=>{sub=tab;index=0;},sub==tab?1:0);
        }
        if(!books){
            string[] quick=library?["筑基初悟","黄阶","玄阶","地阶"]:["宗主","幼年","斗法","重伤"];
            for(int i=0;i<quick.Length;i++){
                string tag=quick[i];
                Btn(590+i*87,195,82,35,tag,()=>{index=0;filter=filter==tag?"":tag;ResetFields();},filter==tag?1:0);
            }
        }

        var key=(view,sub,filter);
        if(cachedRows==null||directoryKey!=key){
            cachedRows=BuildDirectory();
            if(directoryKey!=key)directoryFocus=0;
            directoryKey=key;
        }
        var rows=cachedRows;
        if(rows.Count==0){
            string empty=filter.Trim().Length>0?"没有匹配的条目，请尝试其他关键词。":books?sub==2?"还没有留下传记的修士。":"本卷尚空，可在人物侧栏收藏修士。":library?"尚无公开功法。选中修士，在「功法」页点「参悟新功法」。":"此世尚无修士，可回到地图按 P 投放。";
            T(720,456,empty,21,mute,860,1,true);
            return;
        }
        T(left,787,$"共 {rows.Count:N0} "+(library?"门":"人"),17,jade,218);
        Pager(rows.Count,per,596,762);
        T(1291,786,library?"悬停预览功法，点击查看传承":"悬停预览人物，点击查阅详情",16,mute,375,2);
        int first=index*per,last=Math.Min(first+per,rows.Count);
        if(directoryFocus<first||directoryFocus>=last)directoryFocus=first;
        Fill(left,239,width,30,paperInset);
        string extra=PersonalityField(filter.Trim());
        if(extra is "特质" or "先天特质")extra="先天属性";
        void Head(int dx,string label)=>T(left+dx,260,label,15,mute);
        if(library){
            Head(18,"功法");Head(246,"品级");Head(357,"增益");Head(552,"开创者");Head(682,"在世传人");
        }else{
            Head(18,"姓名");Head(170,"境界");Head(319,"年龄");Head(395,books?"记事":extra==""?"宗门":extra);Head(books?495:530,"所在");Head(682,books?"藏卷":"行止");
        }
        // Resolve the hovered row before painting, so only one row is highlighted.
        if(new Rect2(left,top,width,step*(last-first)).HasPoint(pointer))
            directoryFocus=first+(int)((pointer.Y-top)/step);
        for(int i=first;i<last;i++){
            var row=rows[i];
            int y=top+(i-first)*step;
            Hit(left,y,width,step,()=>ReadDirectoryRow(row));
            if(directoryFocus==i){
                Fill(left,y,width,step,celadon);
                Fill(left,y,4,step,jade);
            }else if((i-first)%2==1)Fill(left,y,width,step,new Color(ink,.028f));
            if(row.Technique is {} law){
                ItemIcon(law.Name,left+24,y+26,39,true);
                T(left+48,y+34,law.Name,19,ink,191,0,true);
                T(left+246,y+33,law.Category,16,law.Grade==Grade.Heaven?red:jade,99);
                T(left+357,y+33,law.BenefitText,17,ink,183);
                T(left+552,y+32,world.Who(law.Author),16,mute,121);
                T(left+682,y+33,law.Holders==0?law.PrivateTeaching?"绝传":"遗迹":$"{law.Holders:N0} 人",16,law.Holders==0?red:jade,85);
            }else{
                var p=row.Person;
                var dead=row.Volume is {} volume?world.Past[volume.Id]:null;
                string name=p?.Name??dead!.Name;
                bool star=p?.Star==true;
                if(star){
                    DrawColoredPolygon([new(left+10,y+2),new(left+22,y+2),new(left+22,y+23),new(left+16,y+18),new(left+10,y+23)],red);
                }
                int personId=p?.Id??dead!.Id;
                string alias=world.PreviousName(personId,filter.Trim());
                T(left+(star?31:18),y+22,name,18,ink,star?130:141,0,true);
                T(left+18,y+43,"#"+personId+(alias==""?"":"  曾用 "+alias),14,alias==""?mute:jade,149);
                var path=p?.Path??dead!.Path;
                T(left+170,y+33,p==null?World.RealmName(dead!.Rank,dead.Stage):world.RealmName(p),17,jade,87);
                if(path!=Discipline.None)T(left+255,y+32,World.PathName(path),15,mute,56);
                T(left+319,y+33,(p?.Age(world.Tick)??dead!.Age)+" 岁",16,ink,71);
                if(books)T(left+395,y+33,p==null?"本传":p.History.Count+" 则",16,mute,89);
                else if(p!=null){
                    string detail=extra switch{
                        "人格"=>Hearts[p.Type]+"  "+Types[p.Type],
                        "心性"=>p.Temper.Name,
                        "先天属性"=>InbornName(p),
                        _=>world.MemberOf(p)?.Name??(p.Child?"尚未入宗":"散修")
                    };
                    T(left+395,y+33,detail,16,ink,127);
                }
                T(left+(books?495:530),y+33,p==null?world.PlaceAt(dead!.Site,dead.Tick):DirectoryPlace(p),16,mute,books?178:143);
                string action=p==null?"已故 · 传":DirectoryDuty(p);
                T(left+682,y+33,action,16,p==null?mute:p.Devil||p.Encounter!=null||p.SevereWound?red:jade,83);
            }
            if(directoryFocus==i)T(left+771,y+33,"›",21,jade,18,1);
            Line(left,y+step,width,line);
        }
        ProfilePreview(rows[directoryFocus]);
    }

    void ProfilePreview(ListRow row){
        const int x=957,left=x+21,end=1271,w=end-left;
        Panel(x,195,335,551,true);
        if(row.Person is {} p){
            var image=PortraitFor(p,false,out _);
            DrawProfilePicture(image,left,215,111);
            T(left+130,245,p.Name,p.Name.Length>6?19:p.Name.Length>4?24:30,ink,w-130,0,true);
            T(left+130,284,world.RealmName(p),21,jade,w-130,0,true);
            T(left+130,319,$"{p.Age(world.Tick)} 岁  ·  余寿 {p.Left(world.Tick)} 年",16,mute,w-130);
            T(left+130,352,p.Child?"尚未立志":"志向  "+Goals[p.Goal],16,mute,w-130);
            Line(left,370,w,new Color(jade,.38f));
            Info(394,"宗门",world.MemberOf(p) is {} sect?sect.Name+"  ·  "+world.PositionInSect(p):p.Child?"尚未入宗":"散修");
            Info(427,"灵根",RootText(p.Roots));
            Info(460,"人格",Hearts[p.Type]+"  "+Types[p.Type]);
            Info(493,"心性",p.Temper.Name);
            Info(526,"先天属性",InbornName(p));
            Divider("心声");
            string thought=p.Voice is {} v?"「"+v.Text+"」":"暂无心声";
            Paragraph(left,606,thought,17,thought.Length is >17 and <23?13:17,3,ink,8);
            if(world.OnMap(p)>=0&&world.Wild){
                T(left,707,world.Here(p),15,mute,126);
                if(new Rect2(left,680,126,38).HasPoint(pointer))Hint(p.Name+"  #"+p.Id,Location(p));
            }else T(left,707,"编号  "+p.Id,15,mute,119);
        }else if(row.Volume is {} book){
            var person=world.Past[book.Id];
            DrawProfilePicture(RelationPortrait(book.Id),left,215,111);
            T(left+130,245,person.Name+"传",person.Name.Length>6?18:person.Name.Length>4?22:28,ink,w-130,0,true);
            T(left+130,284,World.RealmName(person.Rank,person.Stage),21,jade,w-130,0,true);
            T(left+130,319,"享年 "+person.Age+" 岁",16,mute,w-130);
            T(left+130,352,Date(person.Tick)+" 辞世",15,mute,w-130);
            Line(left,370,w,new Color(jade,.38f));
            Info(405,"卒于",world.PlaceAt(person.Site,person.Tick));
            Info(442,"师父",person.Master>0?world.Who(person.Master):"未曾拜师");
            Info(479,"编号",person.Id.ToString());
            Info(516,"本传",book.Story.Length+" 字");
            Divider("卷首");
            int firstLine=book.Story.IndexOf('\n');
            int offset=firstLine is >0 and <10&&book.Story[..firstLine].Contains('、')?firstLine+1:0;
            string start=book.Story.Substring(offset,Math.Min(56,book.Story.Length-offset)).Replace('\n',' ');
            Paragraph(left,606,start,17,17,3,ink,8);
        }else if(row.Technique is {} f){
            SealText(left,253,f.Category,26,jade,152);
            T(end,250,Ranks[f.Need]+"可修",16,mute,119,2);
            T(left,310,f.Name,Math.Min(32,w/Math.Max(f.Name.Length,1)),ink,w,0,true);
            T(left,350,f.BenefitText,18,jade,w);
            Info(405,"开创",world.Who(f.Author));
            Info(442,"创于",Date(f.Born));
            Info(479,"条件",f.Requirement);
            if(f.HasFixedGain){
                Info(516,"研习",world.StudyYears(f)+" 年");
                Divider("效果");Paragraph(left,606,"全效 "+f.BenefitText,17,17,3,ink,8);
            }else{
                Info(516,f.PrivateTeaching?"传承":"代价",f.PrivateTeaching?"师徒私授":$"抑制{qualities[f.Down]}  {Dims[f.Down]}  {f.Cost}%");
                Divider("招式");Paragraph(left,606,f.SkillNames,17,17,3,ink,8);
            }
        }
        Btn(end-161,678,161,41,row.Person!=null?"查看修士":row.Volume!=null?"阅读传记":"查看传承",()=>ReadDirectoryRow(row),4,18);
        void Info(int y,string label,string value){
            if(y==405)Line(left,378,w,new Color(jade,.38f));
            int indent=row.Person!=null?79:65;
            T(left,y,label,16,mute,indent-7);
            T(left+indent,y,value,17,ink,w-indent);
        }
        void Divider(string label){
            SealText(left,566,label,23,jade,79);
            Line(left+67,557,w-67,new Color(jade,.38f));
        }
    }
    // Directory pages pause time. Rebuild results only when a filter changes,
    // keeping a large population or a long ledger out of the per-frame loop.
    (Page,int,string) directoryKey;
    List<ListRow>? cachedRows;
    string DirectoryPlace(Actor p){
        int map=world.OnMap(p);
        if(map<0)return "界外";
        if(world.IsGreatWild(map))return world.Maps[map].Name;
        if(!world.Maps[map].Wild)return world.Place(p.Site);
        string place=p.Water!=null?"水上":p.InMine>=0?"矿洞":world.IndoorAt(p) is {} inside?
            inside.Room?.Title??"洞府":"山野";
        var land=world.GeoAt(map,world.ActualCell(p));
        return world.Maps[map].Name+" · "+(land?.Name??place);
    }
    string DirectoryDuty(Actor p)=>world.OnMap(p)<0?"跨界在途":CurrentDuty(p);
    static readonly string[] personalityFilters=["人格","心性","先天属性","先天特质","特质"];
    static string PersonalityField(string query)=>personalityFilters.FirstOrDefault(f=>query.StartsWith(f,StringComparison.Ordinal))??"";
    List<ListRow> BuildDirectory(){
        var rows=new List<ListRow>();
        string query=filter.Trim();
        bool Matches(string s)=>s.Contains(query,StringComparison.OrdinalIgnoreCase);
        string field=PersonalityField(query);
        string value=query[field.Length..].TrimStart();
        bool MatchesPersonality(Actor p){
            if(field is "" or "人格"&&(Hearts[p.Type].Contains(value,StringComparison.Ordinal)||
                Types[p.Type].Contains(value,StringComparison.OrdinalIgnoreCase)))return true;
            if(field is "" or "心性")foreach(int id in p.NatureKeys)
                if(World.Natures[id].Name.Contains(value,StringComparison.Ordinal))return true;
            return field is "" or "先天属性" or "先天特质" or "特质"&&p.OriginTrait.Length>0&&
                p.OriginTrait.Contains(value,StringComparison.Ordinal);
        }
        if(view is Page.Roster or Page.Books){
            // An exact ID needs neither a full sort nor thousands of descriptions.
            if(query.StartsWith('#')&&int.TryParse(query.AsSpan(1),out int number)&&query=="#"+number){
                if(world.Get(number) is {} person){
                    if(view==Page.Roster||sub!=2&&person.Star)rows.Add(new(Person:person));
                }else if(view==Page.Books&&sub!=1&&world.Books.Find(b=>b.Id==number) is {} book)
                    rows.Add(new(Volume:book));
                return rows;
            }
            if(view==Page.Books){
                if(sub!=1)foreach(var b in world.Books.AsEnumerable().Reverse()){
                    var d=world.Past[b.Id];
                    if(Matches(d.Name+World.RealmName(d.Rank,d.Stage)+world.PlaceAt(d.Site,d.Tick))||world.PreviousName(d.Id,query)!="")rows.Add(new(Volume:b));
                }
            }
            var ordered=view==Page.Roster&&sub==1?world.People.OrderBy(p=>p.Born):view==Page.Roster&&sub==2?world.People.OrderBy(p=>p.Id):world.People.OrderByDescending(p=>p.Rank).ThenByDescending(p=>p.Xp);
            if(view!=Page.Books||sub!=2)foreach(var p in ordered){
                if(view==Page.Books&&!p.Star)continue;
                if(query!=""&&(Matches(p.Name)||world.PreviousName(p.Id,query)!="")){
                    rows.Add(new(Person:p));
                    continue;
                }
                if(field.Length>0){
                    if(MatchesPersonality(p))rows.Add(new(Person:p));
                    continue;
                }
                if(query.Length>0&&!Matches(p.Name+world.RealmName(p)+(p.Rank>0?World.PathName(p.Path):"")+Location(p)+RootText(p.Roots))
                    &&!MatchesPersonality(p)
                    &&!(world.MemberOf(p) is {} sect&&Matches((sect.Leader==p.Id?"掌门":"")+world.PositionInSect(p)+sect.Name+world.Lodging(p)))&&!(p.Demon>0&&Matches($"心魔{p.Demon}层"))&&!Matches(p.Action())&&!(p.Sword>0&&Matches("飞剑青锋剑"))&&!(p.Boat>0&&Matches("飞舟渡云舟"))&&!(p.Child&&Matches("幼年"))&&!(p.Family?.Father>0&&Matches("后代"))
                    &&!(p.Encounter is {} encounter&&Matches("斗法"+encounter.Stage(p.Id)))
                    &&!((p.Encounter!=null||world.Campaigns.Count!=0||world.OnMap(p)<0)&&Matches(DirectoryDuty(p)))
                    &&!(p.SevereWound&&Matches("重伤"))&&!(p.Disability is {} injury&&Matches("伤残"+injury.Title))
                    &&!(p.Ties?.Cases?.Any(d=>d.Proof!=null&&d.Active&&world.Get(d.Target)!=null&&Matches("血仇寻仇"+d.Title))==true)
                    &&!(p.Party is {} trip&&Matches("结伴相约同行"+trip.Title+world.Companions(trip)))
                    &&!(p.Playmate!=0&&Matches("玩伴"))&&!(Matches("儿时好友")&&p.Links.Values.Any(b=>b.ChildhoodMeetings>=World.FriendsAfter))
                    &&!(p.Shop.Job!=Vocation.None&&Matches(Formula.Jobs[(int)p.Shop.Job]))
                    &&!(p.Shop.Entry is CraftEntry.Meeting or CraftEntry.Drawing or CraftEntry.Teacher&&Matches("后天入行"))
                    &&!(p.Shop.Forge.Batch is {} forge&&Matches("在制"+forge.Name))
                    &&!(p.Shop.Scribe.Batch is {} scribe&&Matches("在制"+scribe.Name))
                    &&!(p.Bag.AttireItems?.Exists(w=>Matches(w.Info.Name))==true)
                    &&!p.Bag.Gear.Any(g=>Matches(g.Title))&&!p.Bag.Papers.Any(s=>Matches(s.Title))
                    &&!(p.Arts.Count>=2&&Matches("兼修"))&&!p.Arts.Any(id=>Matches(world.Laws[id].Name+world.Laws[id].Category+world.Laws[id].SkillNames))&&!(p.Wolves is {Count:>0}&&Matches("灵狼"))
                    &&!(p.Devil&&Matches("入魔"))&&!(p.DarkPath&&!p.Devil&&Matches("清醒"))&&!(p.Scar&&Matches("心劫"))
                    &&!(p.Family?.Mate>0&&Matches("道侣"))&&!(p.Wards is {Count:>0}&&Matches("监护人")))continue;
                rows.Add(new(Person:p));
            }
        }else{
            IEnumerable<Law> laws=sub switch{
                1=>world.Laws.OrderByDescending(f=>f.Need).ThenByDescending(f=>f.Grade).ThenByDescending(f=>f.HasFixedGain?f.FixedGain:f.Power),
                2=>world.Laws.OrderByDescending(f=>f.Holders),
                _=>world.Laws.AsEnumerable().Reverse()
            };
            foreach(var f in laws)if(query.Length==0?f.Origin!="筑基择道":Matches(f.Name+f.Summary()+world.Who(f.Author)))
                rows.Add(new(Technique:f));
        }
        return rows;
    }
    const int StoryLines=14;
    string storyText="";
    int markedChapterLine=-1;
    readonly List<(string text,bool title)> storyLines=[];
    readonly List<(string title,int line)> chapters=[];
    void PaginateStory(string narrative){
        if(ReferenceEquals(narrative,storyText))return;
        storyText=narrative;markedChapterLine=-1;storyLines.Clear();chapters.Clear();
        foreach(string raw in narrative.Split('\n',StringSplitOptions.RemoveEmptyEntries)){
            bool heading=raw.Length<10&&raw.Contains('、');
            if(heading){
                if(storyLines.Count%StoryLines==StoryLines-1)storyLines.Add(("",false));
                chapters.Add((raw,storyLines.Count));
            }
            // Favour a nearby phrase boundary, and leave map coordinates
            // intact when they would otherwise break across pages.
            for(int i=0;i<raw.Length;){
                int end=Math.Min(i+31,raw.Length);
                if(end<raw.Length){
                    int stop=raw.LastIndexOfAny(['。','！','？','，','、'],end-1,7);
                    if(stop>=0)end=stop+1;
                    int bracket=raw.LastIndexOf('(',end-1,end-i);
                    if(bracket>i&&raw.IndexOf(')',bracket)>=end)end=bracket;
                    while(end>i+1&&("，。？！、：；」』）】》…)".Contains(raw[end])||"「『（【《".Contains(raw[end-1])))end--;
                }
                storyLines.Add((raw[i..end],heading));i=end;
            }
        }
        if(chapters.Count==0)chapters.Add(("本传",0));
    }
    void Story(){
        var b=world.Books.First(x=>x.Id==storyId);var p=world.Past[storyId];
        Modal(p.Name+"传",$"{World.RealmName(p.Rank,p.Stage)}   ·   享年 {p.Age} 岁   ·   {Date(p.Tick)} 辞世");
        PaginateStory(b.Story);
        Pager(storyLines.Count,StoryLines,720,764);
        Panel(253,206,191,535,true);
        SealText(348,254,"卷 目",28,jade,157,1);
        Line(277,276,144,new Color(jade,.45f));
        int first=index*StoryLines;
        // Several short chapters can start on one page. Keep the clicked
        // heading selected until the reader turns to a different page.
        if(markedChapterLine<first||markedChapterLine>=first+StoryLines)markedChapterLine=-1;
        int active=chapters.FindLastIndex(c=>c.line<=Math.Max(first,markedChapterLine));
        for(int i=0;i<chapters.Count;i++){
            var chapter=chapters[i];int top=291+i*53;
            bool hot=Hit(267,top,163,46,()=>{markedChapterLine=chapter.line;index=chapter.line/StoryLines;});
            bool visible=i==active;
            if(hot||visible){
                Fill(267,top,163,46,new Color(jade,hot?.18f:.09f));
                Fill(267,top,3,46,jade);
            }
            T(285,top+30,chapter.title,19,hot||visible?jade:mute,106,0,true);
            T(416,top+29,(chapter.line/StoryLines+1).ToString(),15,mute,31,2);
        }
        T(348,661,"本传篇幅",16,mute,161,1);
        T(348,702,b.Story.Length+" 字",24,jade,165,1,true);
        int y=231,rowNumber=first;
        foreach(var row in storyLines.Skip(first).Take(StoryLines)){
            if(row.title){
                if(rowNumber==markedChapterLine)Rhombus(467,y-9,5,red);
                SealText(483,y,row.text,27,red,205);
                Line(640,y-9,520,new Color(line,.8f));
            }else T(483,y,row.text,22,ink,686,0,true);
            y+=38;rowNumber++;
        }
    }
    // Both the gazetteer and the guide pause the world. Enumerate all
    // addresses once per visit to a map, then evaluate only visible routes.
    int[]? placeList;
    void MapTabs(){
        if(world.Maps.Length==1){
            T(259,223,world.Maps[0].Name+"  ·  "+counts[0]+" 人",18,jade,500,0,true);
            return;
        }
        for(int i=0;i<world.Maps.Length;i++){
            int id=i,step=world.Maps.Length>5?115:137;Btn(259+i*step,197,step-9,38,world.IsGreatWild(id)?"十万大山":(id==0||step==115?"":world.Direction(id)+"·")+world.Maps[id].Name+"  "+counts[id],()=>{browse=id;index=0;placeList=null;},browse==id?1:0,16);
        }
    }
    void Places(){
        var m=world.Maps[browse];var actor=world.Get(selected);
        string guide=world.Maps.Length==1?"选择要前往的地点。":"切换下方地图选择目的地。结丹起可在遁术范围内跨界，飞剑与飞舟只在本界使用。";
        Modal(sub==1?"引路":"山川志",sub==1?guide:$"投放成年炼气修士。全世界共 {world.People.Count:N0} / {world.I("population"):N0} 人，含跨界在途者。");
        MapTabs();
        if(world.IsGreatWild(browse)&&sub!=1){
            T(720,397,"此界只栖妖兽，修士须经人界遁空往返。",22,ink,780,1);
            Btn(563,438,314,48,"查看十万大山   Y",OpenGreatWild,1,19);return;
        }
        if(World.GatesEnabled&&world.Maps.Length>1)Btn(991,197,177,38,"布设跨界通道",()=>Open(Page.Gates),1);
        const int per=14;
        var points=placeList??=world.Destinations(browse).ToArray();
        if(points.Length>per){
            Pager(points.Length,per,720,774);
            int last=(points.Length-1)/per;
            if(index>1)Btn(488,774,74,36,"首页",()=>index=0);
            if(index<last-1)Btn(878,774,74,36,"末页",()=>index=last);
            T(260,799,$"本界共 {points.Length:N0} 处",16,jade,215);
        }else index=0;
        if(!World.GatesEnabled){
            string summary=m.Wild?$"{m.Width} × {m.Height}   ·   {counts[browse]} 人":$"本界有 {points.Length} 处地名";
            T(1166,222,summary,16,mute,208,2);
        }
        if(points.Length==0){
            Emblem("山河",720,322,54,jade);
            SealText(720,398,m.Name+"  ·  尚无落脚点",29,ink,537,1);
        }
        void Guide(int site){
            if(actor==null)return;
            if(!world.Send(actor,site,false,out var error)){Notice(error);return;}
            Open(Page.Game);following=actor.Id;zoom=Math.Max(zoom,1);Track(actor);part=0;Notice("已启程，跟随中");
        }
        if(points.Length==0&&sub==1&&actor!=null){
            if(m.Habitable==0)T(720,463,"此界没有可落脚的陆地。",18,mute,440,1);
            else if(actor.Rank<2)T(720,463,"跨界须结丹后遁空。",18,mute,440,1);
            else Btn(530,435,380,55,"引路至"+m.Name+"野外",()=>Guide(world.Locate(browse,m.FindLand(m.Cells.Length/2))),1);
        }else if(points.Length==0)Btn(530,435,380,55,"回到地图，在草地或林地投放",()=>{
            if(current!=browse)SwitchMap(browse);
            Open(Page.Game);TogglePlacement();
        },1);
        int first=index*per;
        for(int i=0;i<per&&first+i<points.Length;i++){
            int j=points[first+i];var s=world.Sites[j];int x=260+(i%2)*468,y=248+(i/2)*75;
            var sect=world.Sects.GetValueOrDefault(j);
            var cave=world.Caves.GetValueOrDefault(j);
            string caption=sect?.Name??(cave switch{
                {Donated:>=0}=>(world.Sects.GetValueOrDefault(cave.Donated)?.Name??"宗门")+" · 洞府",
                {Owner:>0}=>world.Who(cave.Owner)+"的洞府",
                not null=>"无主洞府",
                _=>m.Wild?s.Name:s.Name+" · "+s.Type
            });
            bool hot=ProfileHover(x,y,442,69);
            Fill(x,y,442,69,hot?celadon:new Color(ink,.035f));
            Emblem(sect!=null?"宗门":cave!=null?"首页":"地名",x+24,y+32,26,sect!=null?red:jade);
            T(x+49,y+28,caption,19,ink,sub==1?258:199,0,true);
            if(hot&&(cave!=null||sect!=null))Hint(caption,world.Place(j));
            string address=m.Wild&&(cave!=null||sect!=null)?s.Name.Replace("山野","")+"  ":"";
            int present=j<locals.Length?locals[j]:0;
            T(x+49,y+55,sub==1&&actor!=null?world.RouteHint(actor,j):$"{address}灵气 {world.Aura(j):F2}  ·  {present} 人",15,mute,sub==1?258:199);
            if(sub==1&&actor!=null)Btn(x+320,y+16,102,37,"引路",()=>Guide(j),1);
            else{
                Btn(x+256,y+16,76,37,"定位",()=>{selected=0;Open(Page.Game);Locate(j);});
                Btn(x+343,y+16,81,37,"选点投放",()=>{
                    if(world.People.Count>=world.I("population")){Notice("已达全世界人口上限");return;}
                    Open(Page.Game);TogglePlacement();Locate(j);
                },1);
            }
        }
    }
    void GatePage(){
        var m=world.Maps[browse];
        Modal("跨界通道",gateFrom<0?"先点一个入口，再切到另一界选择出口。通道可双向通行。":"入口已选  "+world.Place(gateFrom)+"   ·   请选择异界出口，返回或取消即放弃。");
        MapTabs();
        if(gateFrom>=0)Btn(1028,197,135,38,"取消选择",()=>gateFrom=-1);
        var points=world.Destinations(browse).Take(14).ToArray();
        for(int i=0;i<points.Length;i++){
            int site=points[i],x=260+130*(i%7),y=255+54*(i/7);
            Btn(x,y,120,44,world.Sites[site].Name,()=>{
                if(gateFrom<0){gateFrom=site;return;}
                if(!world.AddGate(gateFrom,site)){Notice("请选择异界地点，不能重复连接");return;}
                Notice("已连通 "+world.Place(gateFrom)+" 与 "+world.Place(site));gateFrom=-1;index=0;
            },gateFrom==site?2:0);
        }
        if(points.Length==0&&m.Habitable>0)Btn(270,270,240,44,"选择本界野外落点",()=>{
            int site=world.Locate(browse,m.FindLand(m.Cells.Length/2));
            if(gateFrom<0)gateFrom=site;else if(world.AddGate(gateFrom,site))gateFrom=-1;
        });
        Line(260,383,911,line);T(267,422,"诸界往来",23,jade,-1,0,true);
        T(432,420,$"共 {world.Gates.Count} 对通道   ·   跨界在途 {world.People.Count-counts.Sum()} 人",16,mute);
        Btn(1026,397,136,35,"查看跨界史",()=>{Open(Page.Chronicle);sub=-1;});
        Pager(world.Gates.Count,5,720,752);
        int row=450;
        if(world.Gates.Count==0)T(265,510,"尚无跨界通道。选择两界的落点布设通道。",17,mute);
        foreach(var g in world.Gates.AsEnumerable().Reverse().Skip(index*5).Take(5)){
            T(269,row+29,world.Place(g.A)+"    ↔    "+world.Place(g.B),18,ink);
            Btn(865,row,87,36,"看入口",()=>{Open(Page.Game);Locate(g.A);});
            Btn(962,row,87,36,"看出口",()=>{Open(Page.Game);Locate(g.B);});
            Btn(1059,row,100,36,"撤去",()=>Ask("撤去这对通道？正在其中穿越的人会退回入口。",()=>world.RemoveGate(g.Id)),2);
            Line(260,row+47,907,line);row+=56;
        }
    }
}
