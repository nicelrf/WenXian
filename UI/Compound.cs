using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    int compoundSite,compoundPage,steward,hallTab,hallMode;
    Page compoundOrigin;
    static readonly string[] hallTabs=["山门总览","门人与居所","库房","炼器房","炼丹房","藏书阁"];
    static readonly Hall[] hallTypes=[Hall.Main,Hall.Dorm,Hall.Store,Hall.Forge,Hall.Alchemy,Hall.Library];
    static int HallTab(Hall? kind)=>kind==null?0:kind==Hall.Elder?1:Array.IndexOf(hallTypes,kind.Value);
    Building? roomFilter;
    string memberQuery="";
    void OpenSect(Sect s,Building? room=null){
        if(s.SiteWork?.Plot==room)room=null;
        compoundOrigin=view;compoundPage=index;compoundSite=s.Site;
        steward=world.Get(selected) is {} p&&world.MemberOf(p)==s?p.Id:s.Leader;
        Open(Page.Compound);AtHall(HallTab(room?.Kind));
        if(room is {Beds:>0})roomFilter=room;
    }
    void AtHall(int tab){storeSelection=null;hallTab=tab;hallMode=index=0;roomFilter=null;memberQuery="";}
    void HallImage(int x,int baseline,int height,int kind){
        var court=art.Courts[world.Sects[compoundSite].Appearance];
        var spr=kind==8&&world.Sects[compoundSite].SiteWork is {} job?court.Site(job):kind==7?art.Foundation:roomFilter is {} room&&(int)room.Kind==kind?
            court.House(room,room.Anchor.Item1>0,false):court.Halls[kind];
        float scale=Math.Min(height/spr.Size.Y,(height>175?306:height>120?263:132)/spr.Size.X);
        var size=spr.Size*scale;
        V top=new(x-size.X/2,baseline-(height+size.Y)/2);
        batch.Begin(GetCanvasItem(),art.Atlas);
        batch.Draw(spr,top+spr.Pivot*scale,scale,Colors.White);
        batch.Flush();
    }
    void CompoundPage(){
        var s=world.Sects[compoundSite];
        var p=world.Get(steward);var leader=world.Get(s.Leader);
        Modal(s.Name,$"{world.Place(s.Site)}    ·    {Date(s.Founded)}开宗    ·    开山祖师  {world.Who(s.Founder)}",112,55,1216,790);
        SectFlagImage(world.SectFlag(s),554,124,.92f);
        Btn(580,80,138,36,"更换宗旗",()=>OpenSectFlags(s),1);
        if(s.WildCourt)Btn(733,80,138,36,"传位与外交",()=>OpenDynasty(s.Id),1);
        Btn(1098,80,130,36,"定位山门",()=>ShowCompound(s),1);
        if(leader!=null)Btn(885,80,199,36,"宗主  "+leader.Name,()=>Select(leader.Id));
        int step=s.WildCourt?165:192;
        for(int i=0;i<hallTabs.Length;i++){
            int n=i;ArchiveTab(149+step*i,178,step-10,45,hallTabs[i],()=>AtHall(n),i==hallTab,19);
        }
        if(s.WildCourt){
            ArchiveTab(149+step*6,178,step-10,45,"公账与岁俸",()=>AtHall(6),hallTab==6,19);
            if(hallTab==6){CourtAccountsPage(s);return;}
        }
        if(hallTab==0){CompoundSummary(s);return;}
        var k=hallTypes[hallTab];
        ArchiveNight(149,246,280,549,true);
        SealText(289,309,hallTabs[hallTab],32,jade,255,1);
        HallImage(289,495,159,(int)(roomFilter?.Kind??k));
        string state=k switch{
            Hall.Dorm=>$"长老 {s.Used(Hall.Elder)} / {s.Count(Hall.Elder)}    弟子 {s.Used(k)} / {20*s.Count(k)}",
            Hall.Store=>$"筑基丹 {s.Pills} 颗   ·   灵石 {s.Stones:N0} 枚",
            Hall.Alchemy=>$"历年成丹 {s.Produced:N0} 颗",
            Hall.Library=>$"秘籍 {s.Scrolls.Count} 卷   ·   本传 {s.Biographies.Count} 部",
            _=>$"库存法器 {s.Stock.Gear.Count} 件"
        };
        T(289,540,state,16,ink,261,1);Line(174,570,230,new Color(jade,.39f));Rhombus(289,570,5,jade);
        T(289,612,"经办门人",16,mute,244,1);
        if(p!=null&&Hit(163,622,252,47,()=>Select(p.Id)))Fill(163,622,252,47,new Color(jade,.1f));
        T(289,655,p==null?"暂无":world.PositionInSect(p)+"  "+p.Name,22,jade,252,1,true);
        T(289,697,p==null?"虚位以待":world.Place(p.Site)+"  ·  "+p.Action(),16,mute,255,1);
        Btn(178,733,222,39,"选择经办门人",()=>AtHall(1),5);
        if(hallTab==1){QuartersPage(s);return;}
        if(!s.Has(k)){
            T(876,460,Sect.Title(k)+"尚未落成",26,jade,768,1,true);
            T(876,508,BuildStatus(s),18,mute,768,1);return;
        }
        switch(hallTab){
            case 2:StorePage(s,p);break;
            case 3:ForgePage(s,p);break;
            case 4:AlchemyPage(s,p);break;
            case 5:ShelvesPage(s,p);break;
        }
    }
    string BuildStatus(Sect s){
        if(s.Leader==0)return "宗主空缺，暂停营建";
        if(s.SiteWork is {} w)return $"{Sect.Title(w.Plot.Kind)} · {WorkPhase(s,w)}  {w.Percent}%";
        if(s.WildCourt&&world.NextConstruction(s) is {} plan)return $"{Sect.Title(plan)} · {s.BuildWait??"待派工"}";
        if(s.Declining)return "大殿被毁 · 暂停招募与扩张";
        if(s.Broken)return "山路已断 · 等待宗主处置";
        if(s.WildCourt&&world.MissingFacility(s)!=null)return "房舍够用 · 功能建筑待公库有余款";
        if(world.NextConstruction(s) is not {} k)return "房舍够用 · 按入住需求扩建";
        if(s.Progress>=world.I("buildMonths"))return "等待可用地块或营建资金";
        return $"在建  {Sect.Title(k)}  {s.Progress}/{world.I("buildMonths")} 月";
    }
    string WorkPhase(Sect s,Construction w)=>world.Get(w.Builder) is {} p?
        p.Moving?"赶赴工地":w.Phase:s.BuildWait??"等待接手";
    void SiteCard(Sect s,Construction job){
        SealText(325,304,"营建 · "+job.Plot.Title,28,jade,304,1);
        T(325,337,art.Courts[s.Appearance].Caption,15,mute,302,1);
        HallImage(325,519,178,8);
        T(325,548,$"{WorkPhase(s,job)}    {job.Percent}%",19,ink,307,1,true);
        Fill(188,564,274,5,new Color(mute,.22f));
        Fill(188,564,274*job.Percent/100,5,jade);
        var p=world.Get(job.Builder);
        if(p!=null){
            if(Hit(169,577,312,42,()=>Select(p.Id)))Fill(169,577,312,42,new Color(jade,.12f));
            T(325,606,$"{world.PositionInSect(p)}  {p.Name}   ›",20,jade,303,1,true);
        }else T(325,606,job.Done==job.Duration?"等候交付":"暂无承建人",17,mute,302,1);
        string materials=job.Timber>0?$"木料 {job.Timber} 根 + {job.Materials:N0} 灵石":$"材料 {job.Materials:N0} 灵石";
        T(325,642,$"{materials}    ·    工期 {job.Duration/World.Month} 月",16,mute,301,1);
        string fee=p?.Id==s.Leader&&job.Paid==0?"宗主亲建，免工钱":
            $"已付工钱 {job.Paid:N0}  ·  余款 {(job.Funded?job.Remaining:0):N0}";
        T(325,675,fee,16,ink,302,1);
        T(325,707,$"公库 {s.Stones:N0} 灵石",15,mute,305,1);
        Btn(210,728,230,40,"查看工地",()=>{
            Open(Page.Game);selected=following=0;Locate(s.Site);
            var t=world.Sites[s.Site];var (x,y)=job.Plot.Anchor;
            zoom=3.8f;camera=new V(t.X+x,t.Y+y-29);
        },1);
    }
    void CompoundSummary(Sect s){
        bool main=s.Has(Hall.Main);
        ArchiveNight(149,246,352,548,true);
        Border(157,254,336,532,new Color(jade,.45f));
        if(s.SiteWork is {} job)SiteCard(s,job);
        else{
        SealText(325,307,main?"宗 门 大 殿":s.Declining?"山 门 衰 败":"大 殿 地 基",32,jade,310,1);
        HallImage(325,534,184,main?0:7);
        T(325,337,art.Courts[s.Appearance].Caption,15,mute,302,1);
        if(s.WildCourt){
            ArchiveStat(217,573,104,"领地 · 格",s.Land.Count.ToString("N0"),ink,true);
            ArchiveStat(325,573,104,"弟子",s.Disciples.ToString("N0"),ink,true);
            ArchiveStat(433,573,104,"长老",s.Elders.Count.ToString(),ink,true);
        }else{
            T(325,570,s.Leader==0?"宗主空缺":"宗主  "+world.Who(s.Leader),21,ink,300,1,true);
            T(325,604,main?"宗主居所   ·   已获赠库房":"大殿落成，随即获赠库房",16,mute,300,1);
        }
        Line(182,632,286,new Color(jade,.39f));Rhombus(325,632,5,jade);
        if(s.WildCourt){
            if(Hit(161,645,328,83,()=>AtHall(6)))Fill(161,645,328,83,new Color(jade,.095f));
            T(325,674,$"公库   {s.Stones:N0} 灵石  ›",19,jade,307,1,true);
            T(325,708,world.Austerity(s)?$"强制服役  ·  尚缺 {world.I("courtFloor")-s.Stones:N0} 灵石":
                s.Leader==0?"宗主空缺，暂停发俸":!s.Has(Hall.Store)?"库房损毁":"照常发俸",16,world.Austerity(s)?red:mute,310,1);
        }else T(325,690,$"已落成  {s.Buildings.Count}  栋",19,jade,303,1);
        T(325,754,BuildStatus(s),16,s.Declining||s.Broken?red:ink,313,1);
        }
        Hall[] types=[Hall.Store,Hall.Library,Hall.Forge,Hall.Alchemy,Hall.Elder,Hall.Dorm];
        for(int i=0;i<types.Length;i++){
            var k=types[i];
            int x=521+i%2*390,y=246+i/2*189,n=s.Count(k);
            bool hot=Hit(x,y,376,170,()=>AtHall(HallTab(k)));
            if(hot)Fill(x,y,376,170,celadon);
            else if(n==0)Fill(x,y,376,170,new Color(mute,.045f));
            Line(x+5,y+168,364,hot?jade:line);
            DrawCircle(new(x+75,y+85),59,new Color(n>0?jade:mute,.055f),true,-1,true);
            HallImage(x+75,y+138,k==Hall.Library?113:k==Hall.Elder?88:91,(int)k);
            T(x+151,y+51,Sect.Title(k),25,n>0?ink:mute,169,0,true);
            T(x+355,y+51,"›",24,jade,27,2);
            string state=n==0?(s.SiteWork?.Plot.Kind==k?BuildStatus(s):"待建"):k switch{
                Hall.Elder=>$"{n} / 4 间    在任 {(s.WildCourt?s.Elders.Count:s.Used(k))} 人",Hall.Dorm=>$"{n} 间    入住 {s.Used(k)} / {20*n}",
                Hall.Store=>$"筑基丹 {s.Pills} 颗",Hall.Library=>$"秘籍 {s.Scrolls.Count} 卷",
                Hall.Forge=>$"玄铁 {s.Stock.Ore}   兽皮 {s.Stock.Hide}",_=>$"累计炼成 {s.Produced} 颗"
            };
            T(x+151,y+92,state,17,n==0?mute:jade,220);
            T(x+151,y+132,k switch{
                Hall.Store=>"收存、领用与回收",Hall.Library=>"本传、秘籍与图谱",Hall.Forge=>"炼器成品入库",Hall.Alchemy=>"宗主出资炼筑基丹",
                Hall.Elder=>"每位长老独居一间",_=>"每间可住二十名弟子"
            },15,mute,223);
        }
    }
    void HallModes(params string[] modes){
        int step=828/modes.Length;
        for(int i=0;i<modes.Length;i++){
            int n=i;Btn(465+i*step,247,step-8,38,modes[i],()=>{storeSelection=null;hallMode=n;index=0;roomFilter=null;memberQuery="";},hallMode==i?1:0);
        }
    }
    void QuartersPage(Sect s){
        if(s.WildCourt)HallModes("门内名册","招纳修士","各房入住","亲传弟子","历次废立");
        else HallModes("门内名册","招纳本地修士","各房入住");
        if(hallMode==3){DirectRoster(s);return;}
        if(hallMode==4){CourtHistory(s.Register,"尚无亲传废立记录");return;}
        if(hallMode==2){
            var houses=s.Buildings.Where(b=>b.Beds>0||b.Kind==Hall.Main).ToArray();
            Pager(houses.Length,7,875,754);
            int yy=308;
            foreach(var b in houses.Skip(index*7).Take(7)){
                if(b.Beds>0&&Hit(463,yy,810,51,()=>{AtHall(1);roomFilter=b;}))Fill(463,yy,810,51,celadon);
                T(466,yy+30,b.Title,18,jade,165);
                bool main=b.Kind==Hall.Main;
                T(649,yy+30,main?(s.Leader==0?"空缺":"宗主"):$"{b.Residents.Count} / {b.Beds} 人",17,ink,112);
                T(787,yy+30,main?world.Who(s.Leader):b.Residents.Count==0?"尚无人入住":Short(string.Join("、",b.Residents.Select(world.Who)),28),16,mute,495);
                Line(466,yy+51,812,line);yy+=62;
            }
            if(houses.Length==0)T(875,497,"大殿尚在营建",20,mute,780,1);
            return;
        }
        bool local=hallMode==1;
        string query=memberQuery.Trim();
        var list=world.People.Where(q=>local?world.AtSect(q,s)&&!q.Moving&&!q.Child&&world.MemberOf(q)==null:world.MemberOf(q)==s)
            .Where(q=>local||roomFilter==null||world.Residence(q)==roomFilter)
            .Where(q=>query==""||q.Name.Contains(query,StringComparison.OrdinalIgnoreCase)||world.RealmName(q).Contains(query)||
                (!local&&(world.PositionInSect(q).Contains(query)||world.Lodging(q).Contains(query))))
            .OrderByDescending(q=>q.Id==selected).ThenByDescending(q=>q.Id==s.Leader).ThenByDescending(q=>q.Rank).ToArray();
        bool InRoom(Actor q)=>world.IndoorAt(q)?.Room is {} room&&ReferenceEquals(room,world.Residence(q));
        if(!local&&roomFilter is {} dorm){
            T(466,321,$"{dorm.Title}    入住 {dorm.Residents.Count} / {dorm.Beds} 人    在房 {list.Count(InRoom)} 人",17,jade,637);
            Btn(1114,294,160,35,"全部门人",()=>AtHall(1));
        }else T(466,321,local?"本地空闲修士可入门，筑基起可任长老。师徒关系另计。":"点「经办」切换门人。宗主、长老和亲传可远程办理领用。",16,mute,825);
        Pager(list.Length,6,875,754);
        Entry("memberQuery",memberQuery,466,752,239,value=>{memberQuery=value;index=0;},18,16).PlaceholderText=local?"姓名或境界":"姓名、境界、职分或居所";
        T(1270,780,$"共 {list.Length:N0} 人",16,mute,185,2);
        if(list.Length==0)T(875,507,query!=""?"未找到相符的修士":local?"此地暂无可招纳的散修":roomFilter!=null?"此房尚无人入住":"暂无在世门人",20,mute,730,1);
        int y=342;
        foreach(var q in list.Skip(index*6).Take(6)){
            if(Hit(463,y,472,57,()=>Select(q.Id))){Fill(463,y,472,57,celadon);ArchivePersonHint(q.Id);}
            T(468,y+(local?34:24),q.Name,20,jade,166,0,true);
            if(!local)T(468,y+46,world.PositionInSect(q)+" · "+world.DutyTitle(s,q),15,mute,174);
            T(639,y+(local?33:24),world.RealmName(q),16,ink,150);
            if(!local&&s.WildCourt)T(639,y+46,"归属感 "+q.Belonging,15,q.Belonging<world.I("restless")?red:mute,150);
            T(793,y+33,local?q.Action():world.Lodging(q)+(InRoom(q)?" · 在房":""),16,mute,185);
            void Join(bool elder){
                string reason=world.AdmissionBlock(s,q,elder);
                if(reason!=""){Notice(reason);return;}
                if(world.Admit(s,q,elder)){Notice(q.Name+"入住"+world.Lodging(q));steward=q.Id;}
            }
            if(local)Btn(986,y+9,132,36,"收入门下",()=>Join(false),world.AdmissionBlock(s,q)==""?1:0);
            else Btn(986,y+9,132,36,q.Id==steward?"正在经办":"经办",()=>{steward=q.Id;Notice("已由"+q.Name+"经办");},q.Id==steward?1:0);
            if(local||world.PositionInSect(q) is "弟子" or "亲传弟子")Btn(1130,y+9,146,36,"任为长老",()=>Join(true),world.AdmissionBlock(s,q,true)==""?1:0);
            Line(466,y+60,812,line);y+=66;
        }
    }
}
