using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    void DrawLifePerson(LifeSheet s){
        int id=s.Peer?.Id??s.Owner.Id;
        var q=world.Get(id);
        var name=world.Who(id);
        ArchiveNight(579,168,737,144);
        DrawProfilePicture(RelationPortrait(id),595,182,87);
        if(q!=null){
            string sect=world.MemberOf(q) is {} court?court.Name+" · "+world.PositionInSect(q):q.Child?"尚未入宗":"散修";
            T(705,210,name,27,ink,232,0,true);
            T(946,208,s.Peer?.Title??"本人",17,jade,341);
            T(705,247,$"现年 {q.Age(world.Tick)} 岁   ·   {world.RealmName(q)}   ·   {sect}",17,ink,433);
            if(s.Peer!=null){
                static string Feeling(Actor from,int to)=>from.Links.TryGetValue(to,out var b)?
                    $"好感 {b.Like}  信任 {b.Trust}":"尚无记录";
                T(705,286,"本人  "+Feeling(s.Owner,id)+"    /    对方  "+Feeling(q,s.Owner.Id),16,mute,441);
                Btn(1158,232,134,38,"查看对方",()=>Select(id),5);
            }else{
                T(705,286,Date(q.Start)+"  "+(q.Origin==Origin.Native?"降生":"入世")+"   ·   共 "+q.History.Count.ToString("N0")+" 则",16,mute,435);
                Btn(1158,232,134,38,"查世界编年",()=>OpenArchive(person:q.Id),5);
            }
        }else{
            var d=world.Past[id];
            T(705,210,name,26,ink,233,0,true);
            T(948,208,s.Peer!.Title,17,jade,340);
            if(world.Traceable(id))T(705,247,$"{Date(d.Tick)} 辞世   ·   享年 {d.Age} 岁",18,ink,443);
            else T(705,247,"已故",17,mute,443);
            T(705,284,"此处仅列"+s.Owner.Name+"所记的往事。",16,mute,434);
            if(world.Traceable(id))Btn(1158,231,134,38,"阅读传记",()=>Select(id),5);

        }
    }

    void DrawLifeList(LifeSheet s){
        var rows=s.Rows??=LifeRows(s);
        var p=s.Narrator(world);
        if(s.Relations){
            void From(Actor owner,bool reverse,int x){
                ArchiveTab(x,324,219,43,owner.Name+"所记",()=>{
                    if(s.Reverse==reverse)return;
                    s.Reverse=reverse;ResetLifeRows(s);
                },s.Reverse==reverse);
            }
            From(s.Owner,false,579);
            if(world.Get(s.Peer!.Id) is {} other)From(other,true,812);
            else T(827,351,"对方已故，未留逐条生平",16,mute,250);
        }else{
            string scope=s.Kind==2?"姓名沿革":s.Section>=0?"第 "+(s.Section+1)+" 篇":s.Kind==1?"人生要事":"全部记事";
            T(591,354,scope,24,jade,236,0,true);
            if(s.Kind==2)T(778,352,"初入此世与历次更名",16,mute,279);
        }
        T(1306,352,"共 "+rows.Count.ToString("N0")+" 则",17,mute,210,2);
        Entry("lifeQuery",s.Query,581,380,292,v=>{s.Query=v;ResetLifeRows(s);},36,16).PlaceholderText="查人名、地点、境界、宗门或原文";
        T(890,406,"太初",16,mute);
        Entry("lifeYear",s.Year,932,380,108,v=>{s.Year=v;ResetLifeRows(s);},9,16).PlaceholderText="不限";
        T(1048,406,"年",16,mute);
        Btn(1086,380,85,38,"清空",()=>{s.Query=s.Year="";ResetFields();ResetLifeRows(s);});
        Btn(1184,380,130,38,s.Oldest?"旧事在前 ↓":"新事在前 ↓",()=>{s.Oldest=!s.Oldest;ResetLifeRows(s);},1);
        Pager(rows.Count,LifePerPage,943,786);
        if(rows.Count==0){
            string reason=s.Query!=""||s.Year!=""?"这一范围内未找到记载":s.Relations?
                "这一方没有留下两人往事":"暂无记载";
            T(940,585,reason,22,ink,660,1,true);
            if(s.Relations&&s.Peer!.Alive)T(940,624,"可切换到对方所记，查看另一人的经历。",17,mute,660,1);
            return;
        }
        int first=index*LifePerPage;
        if(index>1)Btn(587,786,85,36,"首页",()=>index=0);
        int last=(rows.Count-1)/LifePerPage;
        if(index<last-1)Btn(1219,786,85,36,"末页",()=>index=last);
        for(int n=0;n<LifePerPage&&first+n<rows.Count;n++){
            int source=rows[first+n],top=430+n*85;
            var fact=p.History[source];
            var identity=p.LifeAt(source);
            bool hot=Hit(580,top,733,82,()=>{s.Detail=source;s.TextPage=s.PartyPage=0;ResetFields();});
            if(hot||source==s.Anchor)Fill(580,top,733,82,celadon);
            if(source==s.Anchor)Fill(580,top,3,82,jade);
            Emblem(HistorySymbol(fact),594,top+24,20,jade);
            T(610,top+30,Date(fact.Tick)+"  ·  "+p.Age(fact.Tick)+" 岁",16,mute,235);
            string who=identity is {} mark?mark.Name+" · "+mark.Realm+" · "+mark.Station:"";
            T(853,top+30,who,16,mute,352);
            T(1284,top+30,FactLabel(fact),16,jade,83,2,true);
            T(609,top+63,fact.Text.Replace('\n',' '),19,hot?jade:ink,663,0,true);
            T(1295,top+62,"›",21,jade,19,1);
            Line(598,top+82,708,line);
        }
    }

    void DrawLifeDetail(LifeSheet s){
        var p=s.Narrator(world);
        int i=s.Detail;
        var e=p.History[i];
        var mark=p.LifeAt(i);
        T(591,355,Date(e.Tick)+"   ·   "+p.Age(e.Tick)+" 岁    /    "+FactLabel(e),21,jade,556,0,true);
        Btn(1176,327,138,38,"返回记录",BackLife);
        string by=mark.HasValue?mark.Value.Name+"   ·   "+mark.Value.Realm+"   ·   "+mark.Value.Station:"当时身份未详";
        T(590,394,"当时    "+by,18,ink,709,0,true);
        T(590,427,(e.Type==Deed.Evidence?"知情地  ":"记事地  ")+world.LifePlace(e),17,mute,710);
        Line(584,447,723,line);
        var lines=e.Text.Split('\n').SelectMany(t=>Wrap(t,34)).ToArray();
        const int per=4;
        int pages=Math.Max(1,(lines.Length+per-1)/per);
        s.TextPage=Math.Clamp(s.TextPage,0,pages-1);
        for(int n=0;n<per&&s.TextPage*per+n<lines.Length;n++)
            T(591,483+n*31,lines[s.TextPage*per+n],19,ink,707,0,true);
        if(pages>1){
            if(s.TextPage>0)Btn(1001,591,86,31,"上段",()=>s.TextPage--);
            T(1152,614,$"{s.TextPage+1} / {pages}",15,mute,112,1);
            if(s.TextPage+1<pages)Btn(1221,591,86,31,"下段",()=>s.TextPage++);
        }
        var parties=p.Parties(i).Where(n=>world.Get(n)!=null||world.Past.ContainsKey(n)).ToArray();
        T(590,615,"相关人",19,jade,122,0,true);
        if(parties.Length==0)T(686,615,"未记相关人",16,mute,210);
        else{
            if(parties.Length>1){
                if(s.PartyPage>0)Btn(693,590,50,32,"‹",()=>s.PartyPage--);
                T(798,613,$"{s.PartyPage+1} / {parties.Length}",15,mute,103,1);
                if(s.PartyPage+1<parties.Length)Btn(854,590,50,32,"›",()=>s.PartyPage++);
            }
            int id=parties[s.PartyPage];
            var a=world.Get(id);
            bool known=world.Traceable(id);
            Fill(584,639,724,61,celadon);
            RelationFace(id,592,642,46,55);
            T(648,677,world.Who(id),20,ink,172,0,true);
            T(827,676,known?"#"+id+(a==null?" · 已故":""):"已故 · 未立传",16,mute,162);
            if(known)Btn(1157,650,136,38,a==null?"阅读传记":"查看人物",()=>Select(id),1);
            if(s.Peer==null||id!=(s.Reverse?s.Owner.Id:s.Peer.Id))
                Btn(998,650,144,38,"两人往事",()=>OpenLife(p,id,true,source:i));
            else Btn(998,650,144,38,"回两人往事",BackLife);
        }
        Line(585,721,721,line);
        int x=586;
        void Related(string label,Action action){
            Btn(x,744,168,40,label,action);x+=181;
        }
        if(s.Relations)Related("查"+Short(p.Name,5)+"生平",()=>{OpenLife(p,source:i);openedLife!.Detail=-1;});
        if(world.ValidSite(e.Where))Related("定位记事地",()=>{
            if(inArena||trackedWar!=null)ExitArena();
            Open(Page.Game);selected=following=0;Locate(e.Where);zoom=2.1f;
        });
        if((uint)e.Art<world.Laws.Count)Related("查功法传承",()=>SeeLaw(world.Laws[e.Art],p.Id));
        if(mark is {Court:>0} m&&world.Dynasties.ContainsKey(m.Court))Related("查当时宗门",()=>OpenDynasty(m.Court));
        T(590,818,"沿用当年记述。相关人按身份查找，人物入口显示现名。",15,mute,714);
    }
}
