using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    int realmFocus,realmTier;
    bool realmArmory;
    List<Actor>? realmCandidates;
    void OpenRealm(){
        if(!World.SecretRealmsEnabled)return;
        Open(Page.Realm);toastLife=0;realmArmory=true;realmCandidates=null;
        realmFocus=world.Get(selected)?.Id??world.Realm?.Trials.Values.FirstOrDefault(t=>t.Inside)?.Person??0;
        realmTier=Math.Min(2,world.Get(realmFocus)?.Rank??0);
    }
    void RealmTab(int tab){
        index=0;sub=tab;filter="";realmCandidates=null;ResetFields();
    }
    void GoToGate(int site){
        Open(Page.Game);selected=following=0;Locate(site);zoom=2.2f;
    }
    void RealmPanel(){
        Modal("秘境寻踪",Date(world.Tick)+"   ·   境门开放半年。亲身抵达者依次入境，每人只有一次机会，每关历时一月。");
        Btn(1005,101,118,36,"宗门风云",()=>OpenDynasty());
        string[] tabs=["境门","择人赴境","补天石","往期纪事"];
        for(int j=0;j<tabs.Length;j++){
            int tab=j;Btn(255+150*j,197,140,39,tabs[j],()=>RealmTab(tab),j==sub?1:0,17);
        }
        var p=world.Get(realmFocus);
        if(p!=null)Btn(875,197,309,39,"查看  ·  "+p.Name+"   "+world.RealmName(p),()=>Select(p.Id),0,16);
        if(sub==3){RealmArchive();return;}
        if(sub==2){RealmStones(p);return;}
        if(sub==1){RealmParticipants();return;}
        if(world.Realm is not {} r){RealmQuiet(p);return;}
        bool sealedGate=world.Tick>=r.Seal;
        Fill(255,252,929,154,paperInset);
        T(278,295,r.Name,31,ink,260,0,true);
        T(491,292,r.Grade+"   ·   "+Ranks[r.Tier]+"起",18,jade,219);
        T(1006,291,(sealedGate?"已封门   ·   余 ":"余 ")+(sealedGate?r.End-world.Tick:r.Seal-world.Tick)+(sealedGate?" 刻消散":" 刻封门"),17,mute,278,2);
        Btn(1028,266,134,38,"定位境门",()=>GoToGate(r.Site),4);
        T(278,331,world.Place(r.Site),17,mute,425);
        T(1158,331,$"知情 {r.Seen.Count}    在途 {r.Travellers.Count}    入境 {r.Trials.Count} / {r.Limit}    通关 {r.Finished}",17,mute,468,2);
        Line(278,349,880,mute);
        T(278,383,r.Gate(0)+"   ›   "+r.Gate(1)+"   ›   "+r.Gate(2),19,jade,360,0,true);
        string prize=r.Armory?"三关全过得本境装备"+(r.Tier==2?$"，另有 {r.StoneRate}% 获补天石":""):$"每关得 {r.Months} 个月修为，至本境圆满为止";
        T(1158,383,prize,17,ink,540,2);
        Fill(255,417,929,84,celadon);
        if(p!=null&&r.Trials.TryGetValue(p.Id,out var mine)&&mine.Inside){
            T(273,448,p.Name+"  ·  "+r.Gate(mine.Passed)+$"    余 {mine.Next-world.Tick} 刻",19,jade,505,0,true);
            double cost=world.WardCost(p);
            bool cast=p.Spirit>=cost&&r.Risk>0;
            string guard=r.Risk==0?"本轮无伤险":!cast?"灵力不足以护身":$"护身耗 {cost:0} 灵力，减险四成";
            T(273,484,$"受伤率 {world.TrialRisk(p,r,mine):0.#}%    灵力 {p.Spirit:0.#}    ·    "+guard,16,ink,590);
            if(cast)Btn(867,436,150,42,mine.Ward?"护身已启用":"启用护身",()=>mine.Ward=!mine.Ward,mine.Ward?1:0);
            Btn(1028,436,134,42,"提前出境",()=>Ask("让"+p.Name+"退出"+r.Name+"？已得修为保留，本轮不能再次入境。",()=>{
                if(!world.WithdrawTrial(p))Notice("已经出境");else Notice("已退出秘境");
            }),2);
        }else{
            string block=p==null?"请先选择一名修士":world.RealmBlock(p);
            T(273,450,p==null?"天道指引":p.Name+"  ·  "+p.Action(),19,ink,659,0,true);
            T(273,482,p==null?"从择人页指定修士，或等待修士自行探访。":
                block!=""?block:p.Site==r.Site?"已至门前，入境后可在此调整护身或退出":"亲身赶赴境门，途中不预留名额",16,mute,620);
            Btn(867,436,150,42,"另选修士",()=>RealmTab(1));
            if(p!=null&&block=="")Btn(1028,436,134,42,p.Site==r.Site?"入境":"启程探访",()=>StartTrial(p),1);
        }
        T(269,536,"历练名册",18,jade,160,0,true);
        T(1172,536,"第一关重避险，第二关看防御，第三关受心魔压力影响。",15,mute,630,2);
        if(r.Trials.Count==0)T(720,639,"尚无人入境。名额按实际抵达次序分配。",18,mute,880,1);
        int y=549;
        foreach(var t in r.Trials.Values.OrderByDescending(t=>t.Inside).Skip(index*4).Take(4)){
            Line(255,y,929,line);
            T(271,y+31,world.Who(t.Person),17,ink,155);
            for(int j=0;j<3;j++)Fill(436+j*26,y+21,22,5,j<t.Passed?jade:t.Inside&&j==t.Passed?sun:line);
            string msg=t.Inside?r.Gate(t.Passed)+"  ·  余 "+(t.Next-world.Tick)+" 刻"+(t.Gain>0?$"   已得修为 {t.Gain:0.##}":""):t.Note;
            T(538,y+31,msg,16,t.Result is TrialResult.Hurt or TrialResult.Lost?red:mute,508);
            if(world.Get(t.Person)!=null)Btn(1060,y+7,109,33,t.Person==realmFocus?"已选中":"选中",()=>realmFocus=t.Person,t.Person==realmFocus?1:0);
            y+=49;
        }
        Pager(r.Trials.Count,4,720,760);
    }
    void StartTrial(Actor p){
        if(!world.SeekRealm(p)){Notice(world.RealmBlock(p));return;}
        realmFocus=p.Id;RealmTab(0);
        Notice(p.InRealm?"已进入秘境，返回地图后继续推演":"已动身，抵达境门后自动入境");
    }
    void RealmQuiet(Actor? p){
        Fill(255,252,929,142,paperInset);
        T(282,301,"静候天时",29,jade,245,0,true);
        string due=world.People.Count==0?"请先在地图上按 P 投放修士":
            world.LastNaturalRealm<0?"首轮将在有人可探访的月初显现":
            world.NextNaturalRealm>world.Tick?Date(world.NextNaturalRealm)+" 起可自然显现":"等待合适的地点";
        T(1155,298,due,18,ink,603,2);
        T(282,354,$"每隔 {world.I("realmYears")} 年一轮   ·   每轮最多 {world.I("realmSize")} 人   ·   每关基础受伤率 {world.I("realmRisk")}%",17,mute,868);
        T(269,451,"天道开境",24,jade,302,0,true);
        T(269,490,"以选中的修士为中心，在附近草地或林地开启一座秘境。主动开境不改变自然间隔。",17,mute,904);
        Line(255,511,929,line);
        T(269,558,"境门",18,ink);
        for(int i=0;i<3;i++){
            int rank=i;
            Btn(367+i*248,528,234,42,SecretRealm.GradeOf(i)+"  ·  "+Ranks[i]+"起",()=>realmTier=rank,realmTier==i?1:0,17);
        }
        T(269,624,"机缘",18,ink);
        Btn(367,594,234,42,"器冢   ·   寻宝",()=>realmArmory=true,realmArmory?1:0,17);
        Btn(615,594,234,42,"心塔   ·   悟道",()=>realmArmory=false,realmArmory?0:1,17);
        string note=realmArmory?"连过三关得本境装备。"+(realmTier==2?$"另有 {world.I("realmStone")}% 机会获得补天石。":"补天石只在高境器冢出现。"):
            $"每过一关，按本人当时的修行速度获得 {world.I("realmXp")} 个月的修为。";
        T(367,671,note,17,jade,795);
        Fill(255,704,929,83,celadon);
        T(274,740,p==null?"尚未指定开境位置":p.Name+"  ·  "+world.Place(p.Site),18,ink,550);
        T(274,768,p==null?"请选择一名修士。":p.Rank<realmTier?"该修士境界不足，仍可为他人开境。":"开境后由本人或其他在场修士入境。",15,mute,560);
        Btn(865,724,140,42,"选择位置",()=>RealmTab(1));
        if(p!=null)Btn(1020,724,145,42,"在附近开境",()=>{
            if(!world.OpenRealmNear(p,realmTier,realmArmory))Notice("请另选一位停留在空旷草地或林地的成年修士");
        },1);
    }
    void RealmParticipants(){
        var r=world.Realm;
        T(260,283,r==null?"选择一位修士，在其附近开境":"选择修士查看历练或指引赴境",20,jade,510,0,true);
        T(860,282,"搜索",16,mute,68);
        Entry("realmSearch",filter,910,253,272,v=>{filter=v;index=0;realmCandidates=null;},20);
        // Simulation is paused on this page. Sort once per search, not once per frame.
        string term=filter.Trim();
        var people=realmCandidates??=world.People.Where(p=>!p.Child&&(term==""||p.Name.Contains(term)||world.RealmName(p).Contains(term)))
            .OrderByDescending(p=>r?.Seen.Contains(p.Id)==true).ThenByDescending(p=>p.Bag.SkyStones is {Count:>0})
            .ThenByDescending(p=>world.Area[p.Site]==current).ThenByDescending(p=>p.Rank).ToList();
        if(people.Count==0)T(720,502,"未找到在世成年修士。",18,mute,820,1);
        int y=311;
        foreach(var q in people.Skip(index*6).Take(6)){
            Line(255,y,929,line);
            string info=r==null?"":r.Seen.Contains(q.Id)?"知情":"未知";
            T(268,y+27,q.Name+"  ·  "+world.RealmName(q)+"    "+info,18,ink,497);
            T(268,y+54,q.Action()+"   ·   "+world.Place(q.Site),15,mute,523);
            string state=r==null?"":world.RealmBlock(q);
            if(q.Bag.SkyStones is {Count:>0} gems)
                Btn(789,y+16,133,38,"补天石 "+gems.Count,()=>{realmFocus=q.Id;RealmTab(2);},1);
            if(state!="")T(1155,y+42,state,15,mute,220,2);
            else Btn(933,y+16,105,38,r==null?"选址":r.Site==q.Site?"入境":"启程",()=>{
                if(r!=null)StartTrial(q);else{realmFocus=q.Id;realmTier=Math.Min(q.Rank,2);RealmTab(0);}
            },1);
            if(state=="")Btn(1050,y+16,110,38,"查看",()=>Select(q.Id));
            else Btn(615,y+16,121,38,"选中",()=>{realmFocus=q.Id;RealmTab(0);});
            y+=72;
        }
        Pager(people.Count,6,720,758);
    }
    void RealmStones(Actor? p){
        Fill(255,252,929,127,paperInset);
        T(277,294,$"现世 {world.SkyStoneSeq} 枚     ·     已炼化 {world.Mendings.Count} 枚     ·     沉没 {world.SunkenStones.Count} 枚",21,jade,729,0,true);
        Btn(1027,268,133,40,"选择持有人",()=>RealmTab(1),4);
        T(277,343,"高境器冢三关全过才有机会获得。每枚可补一种灵根，也可赠给同地空闲的成年修士。",17,mute,868);
        if(p==null){T(720,494,"先从择人页选中修士，查看灵根和补天石。",18,mute,840,1);return;}
        var bag=p.Bag.SkyStones;
        bool ready=bag is {Count:>0}&&World.OpenShop(p);
        T(270,426,p.Name+"   ·   "+RootText(p.Roots)+"灵根     随身 "+(bag?.Count??0)+" 枚",21,jade,880,0,true);
        for(int i=0;i<5;i++){
            int root=1<<i;bool known=(p.Roots&root)!=0;
            string label=RootText(root);
            int x=267+i*182;
            if(!known&&ready)Btn(x,450,165,42,"补"+label+"灵根",()=>Ask("让"+p.Name+"炼化一枚补天石，补足"+label+"灵根？灵根变多后，修行速度可能降低。",()=>{
                if(world.MendRoot(p,root))Notice("已补足"+label+"灵根");
            }),1);
            else{
                Fill(x,450,165,42,known?celadon:new Color("eee8d7"));
                T(x+82,478,label+(known?"  ·  已有":"  ·  尚缺"),17,known?jade:mute,157,1);
            }
        }
        T(268,529,"修士可自行留石。元婴修为圆满且石数足以补齐五行时，会自行炼化。",17,mute,900);
        if(!ready){
            T(720,645,bag is {Count:>0}?"须待修士空闲才能补根或赠石。":"此人未携带补天石。",18,mute,860,1);
            return;
        }
        long stone=bag![0];var locals=world.People.Where(q=>world.CanGiveStone(p,q)).ToList();
        T(268,576,$"同地可受赠者   ·   补天石编号 {stone}",17,jade,814);
        if(locals.Count==0)T(720,674,"此地暂无可受赠的修士。",18,mute,816,1);
        int y=594;
        foreach(var q in locals.Skip(index*3).Take(3)){
            Line(255,y,929,line);
            T(269,y+32,q.Name+"   ·   "+world.RealmName(q)+"    "+RootText(q.Roots)+"灵根",17,ink,681);
            Btn(1031,y+7,132,36,"赠予一枚",()=>Ask("将"+p.Name+"的补天石赠予"+q.Name+"？",()=>{
                if(world.GiveStone(p,q,stone))Notice("已将补天石交给"+q.Name);
            }),1);y+=52;
        }
        Pager(locals.Count,3,720,758);
    }
    void RealmArchive(){
        T(267,278,"近六十四轮的见闻留在本页，历次开启与消散也可到编年中回查。",17,mute,911);
        int y=300;
        if(world.RealmRecords.Count==0)T(720,518,"尚无已结束的秘境。",18,mute,840,1);
        foreach(var r in world.RealmRecords.AsEnumerable().Reverse().Skip(index*5).Take(5)){
            Line(255,y,929,line);
            T(268,y+31,Date(r.Formed)+"   "+r.Name+"  ·  "+(r.Guided?"天道开境":"自然显现")+"    "+r.Ended,18,jade,776);
            T(268,y+63,$"入境 {r.Entered} 人     通关 {r.Completed} 人     负伤 {r.Hurt} 人     身故 {r.Lost} 人     补天石 {r.Stones} 枚",16,mute,750);
            Btn(1035,y+20,122,41,"查看旧址",()=>GoToGate(r.Site));y+=85;
        }
        Pager(world.RealmRecords.Count,5,720,758);
    }
}
