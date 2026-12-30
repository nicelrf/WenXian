using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    // This view pauses the simulation. Keep offsets, not copies of historical
    // texts. Discard the view when returning to play, including on map jumps.
    sealed class LifeSheet(Actor owner){
        public readonly Actor Owner=owner;
        public bool Relations,Reverse,Oldest,Seats;
        public LifeCircle Circle;
        public LifeContact[] Contacts=[],Visible=[];
        public LifeContact? Peer;
        public string Search="",Query="",Year="";
        public int SeatPage,Status,Sort,Left,Section=-1,Kind,Detail=-1,Anchor=-1,TextPage,PartyPage,ReturnIndex;
        public int[] Chapters=[];
        public List<int>? Rows;
        public Annal? FromArchive;
        public LifeSheet? Previous;
        public int PreviousIndex;
        public Actor Narrator(World w)=>Reverse&&Peer!=null&&w.Get(Peer.Id) is {} p?p:Owner;
    }
    LifeSheet? openedLife;
    const int LifePerPage=4,LifeLeftCount=7;
    static readonly (LifeCircle tab,string label)[] lifeCircles=[
        (LifeCircle.All,"全部"),(LifeCircle.Partner,"道侣"),(LifeCircle.Family,"亲族"),
        (LifeCircle.School,"师门"),(LifeCircle.Friend,"挚友"),(LifeCircle.Feud,"恩怨")
    ];
    void OpenBondsLedger(Actor p,int peer=0){
        var circle=bondTab switch{
            BondTab.Enemies=>LifeCircle.Feud,BondTab.Partner=>LifeCircle.Partner,
            BondTab.School=>LifeCircle.School,BondTab.Kin=>LifeCircle.Family,
            BondTab.Friends=>LifeCircle.Friend,_=>LifeCircle.All
        };
        OpenLife(p,peer:peer,relations:true,circle:circle);
    }
    void OpenLifeYear(Actor p,Annal e){
        OpenLife(p);
        openedLife!.Kind=0;openedLife.Year=(e.Tick/World.Year+1).ToString();
        openedLife.FromArchive=e;
    }
    void OpenLife(Actor p,int peer=0,bool relations=false,LifeCircle circle=LifeCircle.All,int source=-1){
        if(world.Get(p.Id)!=p)return;
        var prior=view==Page.LifeLedger?openedLife:null;
        int before=index;
        Open(Page.LifeLedger);
        var s=openedLife=new LifeSheet(p){Relations=relations,Circle=circle,ReturnIndex=prior?.ReturnIndex??before,
            Previous=prior,PreviousIndex=before,Detail=source,Kind=relations||source>=0?0:1};
        // Exclude stage-only changes from the chapter directory, but still show
        // the right stage on every item. No chapter is based on today's rank.
        s.Chapters=p.LifeMarks.Where((m,i)=>i==0||m.BeginsChapter(p.LifeMarks[i-1])).Select(m=>m.First).ToArray();
        if(relations){
            s.Contacts=world.LifeContacts(p);
            if(peer!=0&&!s.Contacts.Any(c=>c.Id==peer&&c.In(circle)))s.Circle=LifeCircle.All;
            FilterLifeContacts(s,peer);
            if(source>=0&&s.Peer?.Id==peer&&p.Mentions(source,peer)){
                s.Rows=LifeRows(s);
                s.Anchor=source;
                index=s.Rows.IndexOf(source)/LifePerPage;
            }
        }else if(source>=0){
            s.Anchor=source;
            index=(p.History.Count-1-source)/LifePerPage;
            int section=Array.FindLastIndex(s.Chapters,n=>n<=source);
            if(section>=0)s.Left=(s.Chapters.Length-1-section)/LifeLeftCount;
        }
    }
    void BackLife(){
        var s=openedLife!;
        if(s.Detail>=0){s.Detail=-1;ResetFields();return;}
        if(s.Seats){s.Seats=false;ResetFields();return;}
        if(s.Previous!=null){openedLife=s.Previous;index=s.PreviousIndex;ResetFields();return;}
        if(s.FromArchive!=null){
            // The exact chronological filters, record and page are still held
            // by the paused archive. Open(Page.Chronicle) would reset them.
            openedLife=null;handlers.Clear();view=Page.Chronicle;index=s.ReturnIndex;ResetFields();return;
        }
        Open(Page.Game);index=s.ReturnIndex;
    }
    void LifeScroll(int direction){
        var s=openedLife!;
        if(s.Seats&&s.Detail<0&&pointer.X<888)s.SeatPage+=direction;
        else if(pointer.X<555){if(!s.Seats)s.Left=Math.Max(0,s.Left+direction);}
        else if(s.Detail>=0)s.TextPage=Math.Max(0,s.TextPage+direction);
        else index=Math.Max(0,index+direction);
    }
    void ResetLifeRows(LifeSheet s){
        s.Rows=null;s.Detail=s.Anchor=-1;s.PartyPage=s.TextPage=index=0;
    }
    void PickLifePeer(LifeSheet s,LifeContact? c){
        s.Peer=c;s.Reverse=false;s.Query=s.Year="";
        ResetLifeRows(s);
        // Retain focus in the people search while it narrows down the list.
        for(int i=0;i<fieldKeys.Count;i++)if(fieldKeys[i] is "lifeQuery" or "lifeYear")fieldKeys[i]="";
    }
    void FilterLifeContacts(LifeSheet s,int preferred=0){
        string key=s.Search.Trim();
        bool Match(LifeContact c){
            if(!c.In(s.Circle)||s.Status==1&&!c.Alive||s.Status==2&&c.Alive)return false;
            if(key=="")return true;
            if(key.StartsWith('#'))return key=="#"+c.Id&&(c.Alive||world.Traceable(c.Id));
            return c.Title.Contains(key)||world.Who(c.Id).Contains(key,StringComparison.OrdinalIgnoreCase)||
                world.PreviousName(c.Id,key)!=""||c.In(LifeCircle.School)&&
                (s.Owner.Pupils.Contains(c.Id)?"徒弟弟子":c.Id==s.Owner.Teacher?"师父":"同门").Contains(key)
                ||c.In(LifeCircle.Family)&&(
                    s.Owner.Family?.Children.Contains(c.Id)==true&&("子女孩子".Contains(key)||(world.Woman(c.Id)?"女儿":"儿子").Contains(key))||
                    key=="父母"&&(s.Owner.Family?.Father==c.Id||s.Owner.Family?.Mother==c.Id)||
                    key is "手足" or "兄弟姐妹"&&c.Title.Split(" · ").Any(t=>t is "哥哥" or "弟弟" or "姐姐" or "妹妹"));
        }
        var filtered=s.Contacts.Where(Match);
        s.Visible=(s.Sort switch{
            1=>filtered.OrderByDescending(c=>c.Count!=0).ThenBy(c=>c.First),
            2=>filtered.OrderByDescending(c=>s.Owner.Affinity(c.Id)),
            3=>filtered.OrderByDescending(c=>c.Count!=0).ThenByDescending(c=>c.Latest),
            _=>filtered
        }).ToArray();
        int pos=Math.Max(0,Array.FindIndex(s.Visible,c=>c.Id==preferred));
        s.Left=pos/LifeLeftCount;
        PickLifePeer(s,s.Visible.ElementAtOrDefault(pos));
    }
    static string HistorySymbol(Fact e)=>e.Type switch{
            Deed.Spar or Deed.Grudge=>"战争",Deed.Market=>"hud-market",Deed.Equipment=>"装备",
            Deed.Meet or Deed.Ally=>"挚友",Deed.Aid=>"丹药",Deed.Craft=>"百工",Deed.Division=>"卷宗",
            Deed.Leave or Deed.Reach or Deed.Return=>"前往",_=>"编年"
        };
    static string FactLabel(Fact e){
        var label=LifeEvent(e);
        if(label!="")return label;
        return e.Type switch{
            Deed.Meet=>"相会",Deed.Spar=>"切磋",Deed.Ally=>"结交",Deed.Ward=>"监护",Deed.Tutor=>"启蒙",
            Deed.Market=>"交易",Deed.Aid=>"救护",Deed.Gratitude or Deed.Repaid=>"恩义",Deed.Grudge=>"结怨",
            Deed.Testament=>"遗愿",Deed.Peace=>"和解",Deed.Counsel=>"传讯",Deed.Division=>"分法",
            Deed.Equipment=>"器物",Deed.Craft=>"百工",Deed.Leave=>"启程",Deed.Reach=>"抵达",Deed.Return=>"归来",
            _=>"记事"
        };
    }
    List<int> LifeRows(LifeSheet s){
        var actor=s.Narrator(world);
        int other=s.Relations?s.Reverse?s.Owner.Id:s.Peer?.Id??0:0;
        if(s.Relations&&other==0)return [];
        var rows=new List<int>();
        string q=s.Query.Trim();
        bool dated=!string.IsNullOrWhiteSpace(s.Year);
        if(!long.TryParse(s.Year,out long year)&&dated)return rows;
        int start=0,end=actor.History.Count;
        if(s.Section>=0){
            start=s.Chapters[s.Section];
            if(s.Section+1<s.Chapters.Length)end=s.Chapters[s.Section+1];
        }
        foreach(int i in world.LifeSources(actor,other,start,end)){
            var e=actor.History[i];
            if(dated&&e.Tick/World.Year+1!=year||s.Kind==1&&!IsMilestone(e)||
                s.Kind==2&&e.Type is not (Deed.Start or Deed.Birth or Deed.Rename))continue;
            if(q!=""&&!e.Text.Contains(q,StringComparison.OrdinalIgnoreCase)&&!FactLabel(e).Contains(q)&&
                !world.LifePlace(e).Contains(q)&&!(actor.LifeAt(i) is {} mark&&
                 (mark.Name.Contains(q,StringComparison.OrdinalIgnoreCase)||mark.Station.Contains(q)||mark.Realm.Contains(q))))continue;
            rows.Add(i);
        }
        if(!s.Oldest)rows.Reverse();
        return rows;
    }
    void LifeLedger(){
        var s=openedLife!;
        var p=s.Owner;
        if(s.Seats&&s.Detail<0){DrawLifeSchool(s);return;}
        string legend=s.Relations?"往事按各自所知分别记载。切换当事人，可读同一段交情的另一面。":
            "按记事时的姓名、境界与门籍分篇。点开一则，可追溯相关人和地点。";
        Modal(p.Name+"  ·  "+(s.Relations?"两人往事":"生平篇章"),legend,86,38,1268,824);
        if(s.Previous==null){
            Btn(930,64,138,36,s.Relations?"查本人篇章":"查两人往事",()=>OpenLife(p,relations:!s.Relations),1);
        }else Btn(930,64,138,36,"回前一卷",()=>{s.Detail=-1;BackLife();});
        Btn(1081,64,153,36,"查看人物",()=>Select(p.Id));
        Fill(552,169,1,645,line);
        if(s.Relations)DrawLifeContacts(s);else DrawLifeChapters(s);
        if(s.Relations&&s.Peer==null){
            SealText(935,456,"暂无相符的人物",31,jade,600,1);
            T(935,501,"可换个称谓、姓名或生死条件再查。",18,mute,610,1);return;
        }
        DrawLifePerson(s);
        if(s.Detail>=0)DrawLifeDetail(s);
        else DrawLifeList(s);
    }
    void LifeLeftPager(LifeSheet s,int count){
        int pages=Math.Max(1,(count+LifeLeftCount-1)/LifeLeftCount);
        s.Left=Math.Clamp(s.Left,0,pages-1);
        if(s.Left>0)Btn(133,785,82,35,"上一页",()=>s.Left--);
        T(327,810,$"共 {count:N0} {(s.Relations?"人":"篇")}    ·    {s.Left+1} / {pages}",16,mute,212,1);
        if(s.Left+1<pages)Btn(438,785,82,35,"下一页",()=>s.Left++);
    }
    void DrawLifeContacts(LifeSheet s){
        for(int i=0;i<lifeCircles.Length;i++){
            var (tab,label)=lifeCircles[i];
            ArchiveTab(123+i*68,163,63,37,label,()=>{
                s.Seats=false;s.Circle=tab;s.Status=s.Sort=0;s.Search="";ResetFields();
                if(tab==LifeCircle.School&&world.SchoolRank(s.Owner.Teacher,s.Owner.Id)>0)ShowSchool(s);
                else FilterLifeContacts(s);
            },s.Circle==tab);
        }
        Entry("lifeName",s.Search,128,214,311,v=>{s.Search=v;FilterLifeContacts(s);},24,16).PlaceholderText="查称谓、现名、曾用名或 #编号";
        Btn(447,214,78,38,"清空",()=>{s.Search="";ResetFields();FilterLifeContacts(s);});
        string[] states=["不限生死","在世","已故"],orders=["按关系","旧事在先","好感在先","近事在先"];
        Btn(128,263,116,33,states[s.Status]+"  ›",()=>{s.Status=(s.Status+1)%3;FilterLifeContacts(s);});
        Btn(253,263,130,33,orders[s.Sort]+"  ›",()=>{s.Sort=(s.Sort+1)%4;FilterLifeContacts(s);});
        if(s.Circle==LifeCircle.School&&s.Owner.Teacher>0){
            int n=world.SchoolRank(s.Owner.Teacher,s.Owner.Id);
            if(n>0)Btn(394,263,131,33,"行"+CN(n)+" · 师门图",()=>ShowSchool(s),1);
        }
        LifeLeftPager(s,s.Visible.Length);
        int top=308;
        foreach(var c in s.Visible.Skip(s.Left*LifeLeftCount).Take(LifeLeftCount)){
            bool active=c==s.Peer,hover=Hit(127,top,399,62,()=>PickLifePeer(s,c));
            if(hover&&c.Count>0)Hint(world.Who(c.Id)+" · "+c.Title,
                $"本人所记共 {c.Count:N0} 则\n最早  {Date(c.First)}\n最近  {Date(c.Latest)}");
            if(active||hover)SoftBox(127,top+1,399,60,active?jade:celadon,14);
            string alias=world.PreviousName(c.Id,s.Search.Trim());
            string detail=c.Alive?world.RealmName(world.Get(c.Id)!):world.Traceable(c.Id)?"已故 · 享年 "+world.Past[c.Id].Age+" 岁":"已故";
            RelationFace(c.Id,133,top+4,47,54);
            T(186,top+24,world.Who(c.Id),19,active?white:ink,159,0,true);
            T(511,top+24,c.Title,17,active?white:jade,161,2,true);
            T(186,top+49,alias==""?detail:"曾用 "+alias,15,active?white:mute,208);
            T(511,top+49,c.Count==0?"本人未记":"本人记 "+c.Count.ToString("N0")+" 则",15,active?white:mute,112,2);
            Line(127,top+63,399,line);top+=66;
        }
    }
    void ShowSchool(LifeSheet s){
        s.Seats=true;s.Search="";s.Sort=s.Status=0;
        var p=s.Owner;
        int self=world.SchoolRank(p.Teacher,p.Id)-1;
        s.SeatPage=Math.Max(0,self)/3;
        int id=world.PupilsOf(p.Teacher).Skip(s.SeatPage*3).Take(3).FirstOrDefault(id=>id!=p.Id);
        FilterLifeContacts(s,id==0?p.Teacher:id);ResetFields();
    }
    void DrawLifeSchool(LifeSheet s){
        var p=s.Owner;
        var seats=world.PupilsOf(p.Teacher);
        int pages=(seats.Count+2)/3;
        s.SeatPage=Math.Clamp(s.SeatPage,0,Math.Max(0,pages-1));
        Modal("关系","",86,38,1268,824);
        string[] icons=["名录","道侣","亲族","宗门","挚友","战争"];
        for(int i=0;i<lifeCircles.Length;i++){
            var (tab,label)=lifeCircles[i];
            int x=324+119*i;
            bool active=tab==LifeCircle.School;
            bool hover=Hit(x,48,112,86,()=>{
                if(active)return;
                s.Seats=false;s.Circle=tab;FilterLifeContacts(s);ResetFields();
            });
            if(hover)SoftBox(x+3,50,106,82,celadon,14);
            Emblem(icons[i],x+56,75,30,jade);
            T(x+56,118,label,19,active?jade:ink,109,1,true);
            if(active)Fill(x+10,133,92,3,jade);
        }
        Btn(1104,65,127,43,"检索往事",()=>{s.Seats=false;ResetFields();});
        Fill(888,180,1,635,line);
        const int mid=489;
        void Choose(int id){FilterLifeContacts(s,id);ResetFields();}
        bool master=Hit(mid-170,166,340,132,()=>Choose(p.Teacher));
        if(master||s.Peer?.Id==p.Teacher)SoftBox(mid-170,166,340,132,celadon,16);
        RelationFace(p.Teacher,mid-160,171,109,122);
        T(mid-28,217,world.Get(p.Teacher)==null?"师父  ·  已故":"师父",18,jade,191,0,true);
        T(mid-28,260,world.Who(p.Teacher),25,ink,194,0,true);
        int count=Math.Min(3,seats.Count-s.SeatPage*3);
        Fill(mid,298,1,29,mute);
        if(count>1)Line(mid-(count-1)*122,327,(count-1)*244,mute);
        for(int row=0;row<count;row++){
            int pos=s.SeatPage*3+row,id=seats[pos],x=mid+(2*row-count+1)*122;
            var a=world.Get(id);
            bool me=id==p.Id,chosen=s.Peer?.Id==id,known=a!=null||world.Traceable(id);
            Fill(x,327,1,34,mute);
            bool hot=!me&&Hit(x-111,366,222,331,()=>Choose(id));
            if(hot)SoftBox(x-111,366,222,331,celadon,16);
            RelationFace(id,x-95,371,190,176);
            if(chosen)SoftBox(x-70,558,140,37,jade,18);
            T(x,584,me?"本人":world.SchoolTitle(p,id),19,chosen?white:jade,150,1,true);
            T(x,633,world.Who(id),23,ink,219,1,true);
            if(known&&(a?.TeacherSince??world.Past.GetValueOrDefault(id)?.TeacherSince) is long t)
                T(x,672,Date(t)+" 入门",16,mute,220,1);
            else if(a==null)T(x,672,"已故",16,mute,220,1);
        }
        if(pages>1){
            if(s.SeatPage>0)Btn(144,741,102,40,"上一页",()=>s.SeatPage--);
            T(370,769,$"第 {s.SeatPage+1} / {pages} 页",17,mute,180,1);
            Btn(476,741,126,40,"回到本人",()=>s.SeatPage=(world.SchoolRank(p.Teacher,p.Id)-1)/3);
            if(s.SeatPage+1<pages)Btn(727,741,102,40,"下一页",()=>s.SeatPage++);
        }
        if(s.Peer==null)return;
        var peer=s.Peer;
        T(927,226,"两人往事",27,ink,158,0,true);
        T(1309,226,peer.Title+" · "+world.Who(peer.Id),16,jade,236,2,true);
        void From(Actor actor,bool reverse,int x)=>ArchiveTab(x,254,191,48,actor.Name+"所记",()=>{
            if(s.Reverse!=reverse){s.Reverse=reverse;ResetLifeRows(s);}
        },s.Reverse==reverse,17);
        From(p,false,920);
        if(world.Get(peer.Id) is {} other)From(other,true,1116);
        var rows=s.Rows??=LifeRows(s);
        var narrator=s.Narrator(world);
        Pager(rows.Count,LifePerPage,1117,783);
        if(rows.Count==0)T(1117,517,"这一方没有留下两人往事",18,mute,373,1);
        for(int n=0;n<LifePerPage&&index*LifePerPage+n<rows.Count;n++){
            int source=rows[index*LifePerPage+n],y=327+109*n;
            var e=narrator.History[source];
            if(Hit(916,y,398,106,()=>{s.Detail=source;s.PartyPage=s.TextPage=0;ResetFields();}))
                Fill(916,y,398,106,celadon);
            string icon=HistorySymbol(e);
            Emblem(icon,949,y+50,32,jade);
            T(985,y+26,Date(e.Tick)+"  ·  "+FactLabel(e),16,mute,296);
            Paragraph(985,y+56,e.Text.Replace('\n',' '),17,17,2,ink);
            T(1300,y+60,"›",19,jade);
        }
    }
    void DrawLifeChapters(LifeSheet s){
        var p=s.Owner;
        string[] kinds=["全部记事","人生要事","姓名沿革"];
        for(int i=0;i<kinds.Length;i++){
            int kind=i;
            ArchiveTab(128+i*134,166,124,44,kinds[i],()=>{
                s.Kind=kind;s.Section=-1;s.Query=s.Year="";s.Oldest=kind==2;ResetLifeRows(s);ResetFields();
            },s.Kind==kind);
        }
        T(135,254,"卷 目",24,jade,110,0,true);
        Btn(373,226,145,36,"通读各篇",()=>{s.Section=-1;ResetLifeRows(s);},s.Section<0?1:0);
        T(133,289,"起于",15,mute);
        T(515,289,"时名与身份",15,mute,180,2);
        LifeLeftPager(s,s.Chapters.Length);
        int top=308;
        for(int pos=0;pos<LifeLeftCount;pos++){
            int partNo=s.Chapters.Length-1-s.Left*LifeLeftCount-pos;
            if(partNo<0)break;
            int start=s.Chapters[partNo];
            var mark=p.LifeAt(start)!.Value;
            bool active=s.Section==partNo,hover=Hit(127,top,399,62,()=>{
                s.Section=partNo;s.Kind=0;s.Year=s.Query="";ResetFields();ResetLifeRows(s);
            });
            if(active)Fill(127,top,399,62,jade);
            else if(hover)Fill(127,top,399,62,celadon);
            T(141,top+25,Date(p.History[start].Tick),16,active?white:mute,195);
            T(509,top+25,mark.Name,19,active?white:ink,165,2,true);
            T(141,top+50,"第 "+(partNo+1)+" 篇",15,active?white:mute,102);
            T(510,top+50,mark.Realm+"  ·  "+mark.Station,16,active?white:jade,285,2);
            Line(127,top+63,399,line);top+=66;
        }
    }
}
