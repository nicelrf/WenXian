using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    bool showLeagues,warCourts;
    static Color LeagueColor(int id)=>Color.FromHsv(id*.618034f%1,.47f,1);
    void ExitLeague(Sect s){
        if(world.WarOf(s)!=null){Notice("须待本宗战事结束");return;}
        Ask("让"+s.Name+"退出整个联盟？地契保留，仅余一宗时解散。",()=>{
            if(world.LeaveLeague(s))Notice("已退盟，原有地契保留");else Notice("当前无法退盟");
        });
    }
    void ForceAid(Sect s,Campaign war){
        if(world.SendAid(s,war))Notice(s.Name+"已派门人驰援");
        else Notice("暂无可动身并能抵达战场的门人");
    }
    void LeaguePanel(Sect s){
        var league=world.LeagueOf(s);
        ArchiveNight(431,262,883,91);
        T(453,300,league?.Name??"未入盟",23,jade,256,0,true);
        if(league!=null){
            var head=world.CourtById(league.Head);
            T(702,298,head==null?"盟主暂缺":"盟主   "+head.Name+"  "+world.Who(head.Leader),17,ink,350);
            Btn(1067,275,104,37,"退出联盟",()=>ExitLeague(s),5,16);
        }
        Btn(1181,275,114,37,showLeagues?"隐藏盟色":"显示盟色",()=>showLeagues=!showLeagues,showLeagues?4:5,16);
        T(454,334,"同界互通矿讯、共管争地。盟宗遇袭时各自决定是否出援，主动出征不征调盟友。",16,mute,829);
        T(437,396,"宗门议事",21,jade,170,0,true);
        if(world.Get(s.Leader) is {} chief)T(1305,395,$"宗主   {chief.Name}   ·   人格 {Hearts[chief.Type]}  {Types[chief.Type]}   ·   心性 {chief.Temper.Name}",16,mute,658,2);
        if(s.Debate is {} d&&world.CourtById(d.Target) is {} target&&world.Get(d.Author) is {} author){
            long left=Math.Max(0,d.Started+world.I("schemeMonths")*World.Month-world.Tick);
            T(439,437,$"{author.Name}（{Types[author.Type]} · {author.Temper.Name}）提议{World.PolicyName(d.Action)}   ·   {target.Name}   ·   {d.Reason}",18,ink,700);
            T(1305,437,"尚余 "+World.MonthsLeft(left,0),16,mute,185,2);
            int col=440;
            foreach(int id in s.Elders.Prepend(s.Leader))if(world.Get(id) is {} p){
                bool yes=world.Opinion(s,p,target,d.Action)>=0;
                if(Hit(col-3,446,168,38,()=>Select(p.Id)))Fill(col-3,446,168,38,celadon);
                T(col,472,(id==s.Leader?"宗主 ":"")+p.Name,16,ink,102);
                ArchiveTag(col+101,451,55,yes?"赞同":"反对",yes?jade:red);col+=173;
            }
        }else{
            var active=world.WarOf(s);
            string update=active==null?"暂无待决定的外交提议":
                active.Defender==s.Id?$"本宗遇袭  ·  {active.Aid.Count} 宗出援，{active.Declined.Count} 宗未应召":
                active.Attacker==s.Id?"本宗出征，盟友自行守山":active.Attacks(s.Id)?"协攻"+world.Dynasties[active.Defender].Name:"正在驰援"+world.Dynasties[active.Defender].Name;
            T(440,436,update,18,ink,820);
            T(440,471,"两位以上长老全体反对，宗主仍执意执行时，各减 "+world.I("dissentLoss")+" 归属感。天道下令不扣。",16,mute,865);
        }
        if(s.Debate is {Action:Policy.War} warIdea&&world.CourtById(warIdea.Target) is {} peer&&world.Mediator(s,peer) is {} third)
            T(440,509,$"{third.Name}宗主{world.Who(third.Leader)}与两方都有交情，议决开战前可传讯劝和。",16,jade,847);
        else if(s.Circle is {} g)T(440,509,world.Who(g.Elder)+"正在私下联络同门，已有 "+g.Friends.Count+" 人愿意同行。",17,red,847);
        else if(s.Rival!=0)T(440,509,world.Who(s.Rival)+"正筹划另立门户。",17,red,847);
        Line(433,526,880,line);
        if(league==null){
            T(863,615,"可在外交中与同界宗门缔盟，或加入已有的联盟。",19,mute,810,1);
            Btn(790,662,145,40,"前往外交",()=>PickCourt(s.Id,2),1);return;
        }
        T(438,565,"成员宗门  "+league.Members.Count,19,jade,231,0,true);
        T(679,565,"宗主",16,mute);T(879,565,"亲善",16,mute);T(993,565,"出援次数",16,mute);
        Pager(league.Members.Count,4,866,779);
        int y=580;
        foreach(var (id,count) in league.Members.OrderByDescending(x=>x.Key==league.Head).Skip(index*4).Take(4)){
            var t=world.CourtById(id)!;
            Btn(438,y,196,37,(league.Head==id?"盟主 · ":"")+t.Name,()=>PickCourt(t.Id,3),t==s?1:0,16);
            if(t.Leader>0&&Hit(671,y,162,37,()=>Select(t.Leader)))Fill(671,y,162,37,celadon);
            T(679,y+25,world.Who(t.Leader),18,ink,157,0,true);
            int trust=world.Treaty(s,t)?.Trust??0;
            T(879,y+25,t==s?"本宗":trust.ToString("+0;-0;0"),17,t==s||trust==0?ink:trust<0?red:jade,103);
            T(1012,y+25,count.ToString(),17,ink,89);
            if(world.WarOf(s) is {} defense&&world.AidBlock(t,defense)==""){
                Btn(1144,y,156,36,defense.Declined.Contains(t.Id)?"未应召 · 调援":"命该宗驰援",()=>ForceAid(t,defense),1);
            }else if(world.WarOf(t) is {} war){
                if(world.AidBlock(s,war)=="")Btn(1144,y,156,36,"天道驰援",()=>ForceAid(s,war),1);
                else Btn(1144,y,156,36,war.Aid.ContainsKey(id)?"正在援战":"查看战争",()=>OpenWars(war.Id));
            }
            y+=47;
        }
    }
    void DefenseRoll(CourtRoll owner,AidTotal[] aid,int people,int lost,bool attack=false){
        int count=aid.Sum(f=>f.Sent),fallen=aid.Sum(f=>f.Fallen);
        T(436,402,attack?"攻方各宗":"守方各宗",20,attack?red:jade,185,0,true);
        T(711,402,"参战",17,mute);T(822,402,"阵亡",17,mute);T(971,402,attack?"协攻缴获":"援军缴获",17,mute);
        Line(432,418,877,line);
        var rows=aid.Prepend(new AidTotal(owner.Id,people-count,lost-fallen,0,0));
        Pager(aid.Length+1,5,866,708);
        int y=429;
        foreach(var f in rows.Skip(index*5).Take(5)){
            bool main=f.Sect==owner.Id;
            Btn(438,y,220,38,(attack?(main?"攻 · ":"协 · "):(main?"守 · ":"援 · "))+world.Dynasties[f.Sect].Name,()=>OpenDynasty(f.Sect),main?1:0,17);
            T(714,y+25,f.Sent.ToString(),18,ink);T(825,y+25,f.Fallen.ToString(),18,f.Fallen>0?red:mute);
            T(972,y+25,main?"—":$"{f.Coins} 灵石  ·  实物 {f.Goods}",16,mute,327);y+=53;
        }
    }
}
