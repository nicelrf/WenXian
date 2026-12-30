using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
namespace WenXian.Game;

public partial class Main {
    // The modal pauses simulation. Rebuild only when the query changes.
    int chronMap,chronCourt,chronWho,chronLaw,chronCampaign,chronPick,oldChronPage;
    string chronKind="",chronKeyword="",chronYear="";
    bool chronOldest;
    Annal? openedEntry,campaignStart;
    Annal? courtLinksFor;
    int courtLinkOffset;
    List<Annal>? foundEntries,chronSource;
    record ArchiveChoice(int Id,string Name,string Description);
    List<ArchiveChoice>? chronOptions;
    void ResetChronicle(){
        chronMap=chronLaw=-1;chronCourt=chronWho=chronCampaign=chronPick=oldChronPage=0;chronKind="";
        openedEntry=campaignStart=null;foundEntries=chronSource=null;chronOptions=null;index=sub=0;filter="";ResetFields();
        chronKeyword=chronYear="";chronOldest=false;
    }
    void OpenArchive(int court=0,int person=0,int law=-1,int campaign=0,Annal? entry=null){
        Open(Page.Chronicle);toastLife=0;
        chronCourt=court;chronWho=person;chronLaw=law;chronCampaign=campaign;openedEntry=entry;
        if(campaign!=0)campaignStart=world.Annals.Find(e=>e.Campaign==campaign);
    }
    bool BackInChronicle(){
        if(openedEntry!=null){openedEntry=null;return true;}
        if(chronPick!=0){chronPick=0;filter="";index=oldChronPage;ResetFields();return true;}
        return false;
    }
    void ChangeViewOfHistory(){
        foundEntries=chronSource=null;openedEntry=null;chronPick=index=sub=0;filter="";ResetFields();
    }
    void FilterBy(int category){
        oldChronPage=index;index=0;chronPick=category;chronOptions=null;
    }
    void UpdateArchiveSearch(){
        index=0;foundEntries=null;
    }
    bool MajorView=>chronCourt==0&&chronWho==0&&chronLaw<0&&chronKind==""&&chronCampaign==0;
    static string EntryLabel(Annal e)=>e.Category is "" or "细记"?e.Kind:e.Category;
    List<Annal> ReadArchive(){
        // The expensive lineage and crossing descriptions are independent of
        // the free text and year, even in a thousand-year archive.
        if(chronSource==null){
            var entries=world.Chronicle(chronMap,chronCourt,chronWho,chronLaw,chronKind,chronCampaign);
            chronSource=(MajorView?entries:entries.OrderByDescending(n=>n.Tick)).ToList();
        }
        var query=chronSource.AsEnumerable();
        string keyword=chronKeyword.Trim();
        if(keyword.Length!=0)query=query.Where(n=>n.Text.Contains(keyword,StringComparison.OrdinalIgnoreCase)||EntryLabel(n).Contains(keyword)||
            world.EventPlace(n).Contains(keyword,StringComparison.OrdinalIgnoreCase));
        if(!string.IsNullOrWhiteSpace(chronYear)){
            if(!long.TryParse(chronYear,out var year)||year<1)return [];
            query=query.Where(n=>n.Tick/World.Year+1==year);
        }
        var result=ReferenceEquals(query,chronSource)?chronSource:query.ToList();
        if(!chronOldest)return result;
        if(ReferenceEquals(result,chronSource))result=new(result);
        result.Reverse();
        return result;
    }
    void ChroniclePage(){
        if(sub==-1)chronKind="跨界";
        var opening=chronCampaign==0?null:campaignStart;
        string title=opening==null?"世 界 编 年":"第 "+chronCampaign+" 战   ·   编 年";
        string subtitle=opening==null?(MajorView?"诸界大事按年月记载。点开史实可查当事人、宗门与旧址。":
            chronKind=="跨界"?"跨界行程按启程年月记载，含途中失利与未抵达者。":"专项记录包含日常往来。点「大事」返回诸界编年。"):
            world.Dynasties[opening.Court].Name+"   攻    /    "+world.Dynasties[opening.Peer].Name+"   守    ·    "+
            world.Maps[world.Area[opening.Site]].Name;
        Modal(title,subtitle,139,55,1162,791);
        if(opening!=null)Btn(647,80,165,38,"返回战争",()=>OpenWars(opening.Campaign),1);
        if(openedEntry is {} entry){EventDetails(entry);return;}
        if(chronPick!=0){ChooseRecord();return;}
        Btn(948,80,129,38,"宗门风云",()=>OpenDynasty(chronCourt));
        Btn(1092,80,104,38,opening==null?"清除筛选":"世界编年",ResetChronicle,opening==null?0:1);
        if(opening!=null){
            foundEntries??=world.Chronicle(campaign:chronCampaign).Reverse().ToList();
            int top=209;
            foreach(var e in foundEntries){
                var hue=e.War!=null||e.Category=="战果"?jade:red;
                if(Hit(176,top,1086,142,()=>openedEntry=e))Fill(176,top,1086,142,celadon);
                if(top>209)Fill(197,top-75,1,136,line);
                Rhombus(197,top+70,9,hue);Rhombus(197,top+70,4,page);
                T(232,top+61,e.Category,26,hue,160,0,true);
                T(232,top+97,Date(e.Tick),17,mute,225);
                string note=e.War is {} totals?totals.Result+"。"+(totals.LostA+totals.LostB>0?
                    $"共 {totals.LostA+totals.LostB} 人阵亡":"无人阵亡"):e.Text;
                Paragraph(465,top+(note.Length>37?55:78),note,19,37,3,ink,9);
                T(1241,top+79,"›",23,jade,30,2);
                Line(230,top+142,1032,line);top+=154;
            }
            var end=foundEntries.LastOrDefault();
            ArchiveNight(177,558,1085,170);
            var a=world.Dynasties[opening.Court];
            var b=world.Dynasties[opening.Peer];
            void Party(int x,CourtRoll side,bool attack){
                T(x,603,attack?"攻 方":"守 方",16,attack?red:jade,180,1);
                T(x,650,side.Name,25,ink,350,1,true);
                Btn(x-72,668,144,38,"查宗门志",()=>OpenDynasty(side.Id),5);
            }
            Party(364,a,true);Party(1075,b,false);
            T(720,603,end?.Category=="战果"?"历 时":"已 持 续",16,mute,230,1);
            T(720,650,WarLength((end?.Category=="战果"?end.Tick:world.Tick)-opening.Tick),24,jade,275,1,true);
            if(end?.War is {} outcome)T(720,693,$"参战 {outcome.Attackers+outcome.Defenders} 人    ·    阵亡 {outcome.LostA+outcome.LostB} 人",16,mute,297,1);
            else if(end?.Category!="战果")T(720,693,"尚未收兵",16,mute,244,1);
            Btn(177,778,187,39,"查看全部战事",()=>{ResetChronicle();chronKind="战事";});
            return;
        }
        ArchiveTab(176,181,87,36,"诸界",()=>{chronMap=-1;ChangeViewOfHistory();},chronMap<0,17);
        for(int i=0;i<world.Maps.Length;i++){
            int id=i,mapStep=world.Maps.Length==6?87:102;ArchiveTab(271+mapStep*i,181,mapStep-8,36,world.Maps[i].Name,()=>{chronMap=id;ChangeViewOfHistory();},chronMap==i,17);
        }
        T(839,205,"检索",16,mute,58,2);
        Entry("archiveKeyword",chronKeyword,852,177,178,v=>{chronKeyword=v;UpdateArchiveSearch();},35,16).PlaceholderText="查关键词";
        T(1053,205,"太初",16,mute);
        Entry("archiveYear",chronYear,1097,177,128,v=>{chronYear=v;UpdateArchiveSearch();},9,16).PlaceholderText="不限";
        T(1238,205,"年",16,mute);
        Btn(176,230,180,40,chronCourt==0?"按宗门查":Short(world.Dynasties[chronCourt].Name+" · "+chronCourt,11),()=>FilterBy(1),chronCourt==0?0:1,16);
        Btn(365,230,176,40,chronWho==0?"按人物查":world.Who(chronWho)+" #"+chronWho,()=>FilterBy(2),chronWho==0?0:1);
        Btn(550,230,235,40,chronLaw<0?"按功法查":Short(world.Laws[chronLaw].Name,13),()=>FilterBy(3),chronLaw<0?0:1,16);
        string[] types=World.SecretRealmsEnabled?["","跨界","战事","秘境","功法"]:["","跨界","战事","功法"];
        int step=465/types.Length;
        for(int i=0;i<types.Length;i++){
            string value=types[i];
            Btn(805+step*i,230,step-8,40,value==""?"大事":value,()=>{
                if(value==""){chronCourt=chronWho=0;chronLaw=-1;}
                chronKind=chronKind==value?"":value;chronCampaign=0;
                if(chronKind!="功法")chronLaw=-1;
                ChangeViewOfHistory();
            },(value==""?MajorView:chronKind==value)?1:0,16);
        }
        foundEntries??=ReadArchive();
        var events=foundEntries;
        if(events.Count==0){
            bool badYear=!string.IsNullOrWhiteSpace(chronYear)&&(!long.TryParse(chronYear,out long y0)||y0<1||y0>world.Tick/World.Year+1);
            bool plain=MajorView&&chronMap<0&&string.IsNullOrWhiteSpace(chronKeyword);
            string empty=plain?(string.IsNullOrWhiteSpace(chronYear)?"此世尚未发生大事":"这一年未见大事"):"暂无相符的记载";
            T(720,491,badYear?$"年份请填 1 至 {world.Tick/World.Year+1} 之间的整数":empty,22,badYear?red:ink,840,1,true);
            if(!plain||!string.IsNullOrWhiteSpace(chronYear))Btn(618,525,204,42,"查看诸界大事",ResetChronicle,1);
        }
        Pager(events.Count,8,720,779);
        T(1128,805,$"共 {events.Count:N0} 条",16,mute,240,2);
        Btn(1148,778,114,39,chronOldest?"最早在前":"最新在前",()=>{chronOldest=!chronOldest;UpdateArchiveSearch();});
        if(chronCourt!=0)Btn(177,778,187,39,"返回宗门志",()=>OpenDynasty(chronCourt));
        int y=288,shown=Math.Min(8,events.Count-index*8);
        foreach(var e in events.Skip(index*8).Take(8)){
            bool hot=Hit(173,y,1092,58,()=>openedEntry=e);
            if(hot)Fill(173,y,1092,58,celadon);
            string label=EntryLabel(e);
            var hue=label is "坐化" or "陨落" or "灭宗" or "失传" or "盟散" or "入魔"?red:
                label is "元婴" or "化神" or "结丹" or "筑基"?ArchiveHue("功法"):ArchiveHue(e.Kind);
            string place=world.EventPlace(e);
            ArchiveDate(183,y,58,e.Tick,hue,y==288,y==288+59*(shown-1),place);
            ArchiveTag(393,y+14,60,label,hue,label is "元婴" or "化神" or "结丹" or "灭宗");
            string story=EntryBody(e);
            Paragraph(473,y+(story.Length>41?23:36),story,18,41,2,ink,5);
            T(1246,y+36,"›",22,hue,33,2);Line(200,y+58,1057,line);y+=59;
        }
    }
    IEnumerable<ArchiveChoice> Choices(){
        if(chronPick==1){
            foreach(var d in world.Dynasties.Values.Reverse()){
                yield return new(d.Id,d.Name,$"第 {d.Id} 宗   ·   {world.Place(d.Site)}   ·   {Date(d.Founded)} 开宗   ·   "+
                    (world.CourtById(d.Id)==null?"已灭":"在世"));
            }
        }else if(chronPick==2){
            foreach(var p in world.People)yield return new(p.Id,p.Name,world.RealmName(p)+"    ·    "+world.Place(p.Site)+"    ·    在世    ·    第 "+p.Id+" 人");
            foreach(var b in world.Books.AsEnumerable().Reverse()){
                var d=world.Past[b.Id];
                yield return new(d.Id,d.Name,World.RealmName(d.Rank,d.Stage)+"    ·    "+world.PlaceAt(d.Site,d.Tick)+"    ·    已立传    ·    第 "+d.Id+" 人");
            }
        }else foreach(var f in world.Laws.AsEnumerable().Reverse())yield return new(f.Id,f.Name,f.Category+"    ·    "+Date(f.Born)+"    ·    "+world.Who(f.Author)+"开创");
    }
    void ChooseRecord(){
        string title=chronPick switch{1=>"宗门",2=>"人物",_=>"功法"};
        void Pick(int i){
            if(chronPick==1)chronCourt=i;
            else if(chronPick==2)chronWho=i;
            else {chronLaw=i;chronKind="";chronCampaign=0;}
            ChangeViewOfHistory();
        }
        T(182,221,"查找"+title,22,ink,-1,0,true);
        Entry("archiveName",filter,315,191,366,v=>{filter=v;index=0;chronOptions=null;},26).PlaceholderText=chronPick==2?"姓名、曾用名或 #编号":"输入"+title+"名";
        Btn(711,191,174,39,"不限"+title,()=>Pick(chronPick==3?-1:0));
        if(chronPick==2&&world.Get(selected)!=null)Btn(905,191,255,39,"当前  ·  "+world.Who(selected),()=>Pick(selected),1);
        string keyword=filter.Trim();
        chronOptions??=Choices().Where(o=>chronPick==2&&keyword.StartsWith('#')?keyword=="#"+o.Id:
            o.Name.Contains(keyword,StringComparison.OrdinalIgnoreCase)||chronPick==2&&world.PreviousName(o.Id,keyword)!="").ToList();
        if(chronOptions.Count==0)T(720,486,"无相符的"+title+"。",19,mute,850,1);
        Pager(chronOptions.Count,9,720,781);int y=247;
        foreach(var option in chronOptions.Skip(index*9).Take(9)){
            if(Hit(177,y,1083,54,()=>Pick(option.Id)))Fill(177,y,1083,54,celadon);
            string alias=chronPick==2?world.PreviousName(option.Id,keyword):"";
            T(194,y+34,option.Name+(chronPick==2?" #"+option.Id:"")+(alias==""?"":"  ·  曾用 "+alias),19,jade,319,0,true);
            T(521,y+34,option.Description,17,ink,696);
            T(1243,y+34,"›",20,jade,30,2);Line(180,y+54,1072,line);y+=56;
        }
    }
    string EntryBody(Annal e){
        string location=e.Site<0?"":world.EventPlace(e)+"　";
        return e.Text.StartsWith(location,StringComparison.Ordinal)?e.Text[location.Length..]:e.Text;
    }
    void EventDetails(Annal e){
        ArchiveNight(176,192,1086,104);
        T(207,239,Date(e.Tick)+"     ·     "+EntryLabel(e),25,jade,832,0,true);
        T(208,274,e.Site<0&&e.Landmark==null?"诸界":world.EventPlace(e),17,ink,870);
        if(e.Landmark is {} marker)Btn(1072,224,157,40,"定位当年地点",()=>{
            if(inArena||trackedWar!=null)ExitArena();
            LocateGeo(marker.Map,marker.Cell,marker.Name);
        },5);
        else if(e.Site>=0)Btn(1072,224,157,40,"定位当年地点",()=>{if(inArena||trackedWar!=null)ExitArena();Open(Page.Game);selected=following=0;Locate(e.Site);zoom=2.1f;},5);
        Paragraph(203,350,EntryBody(e),22,45,6,ink,12);
        Line(182,551,1074,line);
        T(202,603,"相关记载",22,jade,-1,0,true);
        int x=204;
        if(!ReferenceEquals(courtLinksFor,e)){courtLinksFor=e;courtLinkOffset=0;}
        var involved=new[]{e.Court,e.Peer}.Concat(e.OtherCourts??[])
            .Concat(e.War?.Aid.Select(a=>a.Sect)??[]).Where(id=>id>0).Distinct().ToArray();
        if(involved.Length>3){
            if(courtLinkOffset>0)Btn(857,570,102,40,"前列",()=>courtLinkOffset-=3);
            T(1017,598,$"{courtLinkOffset/3+1} / {(involved.Length+2)/3}",17,jade,107,1);
            if(courtLinkOffset+3<involved.Length)Btn(1076,570,102,40,"后列",()=>courtLinkOffset+=3);
        }
        foreach(int id in involved.Skip(courtLinkOffset).Take(3)){
            Btn(x,634,233,43,world.Dynasties[id].Name+" · 第 "+id+" 宗",()=>OpenDynasty(id));x+=244;
        }
        if(e.Campaign!=0)Btn(x,634,198,43,"战争概况",()=>OpenWars(e.Campaign),1);
        if(e.Law>=0)Btn(x,634,266,43,"《"+world.Laws[e.Law].Name+"》",()=>SeeLaw(world.Laws[e.Law]),1);
        x=204;
        foreach(int id in new[]{e.Person,e.Second}.Where(id=>id>0).Distinct()){
            if(world.Traceable(id)){
                if(new Rect2(x,700,205,42).HasPoint(pointer))ArchivePersonHint(id);
                Btn(x,700,205,42,(world.Get(id)==null?"读传  ":"查看  ")+world.Who(id),()=>Select(id),1);x+=215;
            }else{T(x,727,world.Who(id)+"（故人，未立传）",17,mute,288);x+=294;}
        }
        if(e.Landmark is {} land)Btn(204,634,205,43,"查此地沿革",()=>GeoHistoryFor(land.Map,land.Id),1);
        else if(e.Person==0&&e.Second==0&&e.Court==0&&e.Law<0)T(204,671,"本条为世间大事，未附个人传记。",17,mute);
        if(world.Get(e.Person) is {} survivor)
            Btn(1050,700,182,42,"查当事人当年生平",()=>OpenLifeYear(survivor,e));
        Btn(1050,765,182,43,"返回编年",()=>openedEntry=null);
    }
}
