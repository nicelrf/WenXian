using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
namespace WenXian.Game;

public partial class Main {
    const int WarsPerPage=6;
    int warFocus,warBookPage;
    bool archiveWars;
    Annal[] endedWars=[];
    Annal? lastWar;
    int[] currentWars=[];
    Dictionary<int,Annal> warStarts=[];
    int WarCount=>archiveWars?endedWars.Length:currentWars.Length;
    int WarIdAt(int row)=>archiveWars?endedWars[row].Campaign:currentWars[row];

    // Read the permanent campaign record, independent of the bounded personal duel log.
    // The page pauses world time, so one pass when opening the book is enough.
    void OpenWars(int id=0){
        if(id==0)id=ViewedWar()?.Id??0;
        if(inArena)ExitArena();
        Open(Page.Wars);toastLife=0;
        currentWars=world.Campaigns.OrderByDescending(c=>world.Area[c.Site]==current)
            .ThenByDescending(c=>c.Start).Select(c=>c.Id).ToArray();
        var active=currentWars.ToHashSet();
        warStarts=new();
        var closed=new Dictionary<int,Annal>();
        foreach(var e in world.Annals){
            if(e.Campaign<=0)continue;
            warStarts.TryAdd(e.Campaign,e);
            if(!active.Contains(e.Campaign))closed[e.Campaign]=e;
        }
        endedWars=closed.Values.OrderByDescending(e=>e.Tick).ThenByDescending(e=>e.Campaign).ToArray();
        archiveWars=active.Count==0&&endedWars.Length>0;
        int row=Array.IndexOf(currentWars,id);
        if(row<0&&id>0){
            row=Array.FindIndex(endedWars,e=>e.Campaign==id);
            if(row>=0)archiveWars=true;
        }
        PickWar(Math.Max(0,row));
    }
    void OpenCampaign(int id)=>OpenWars(id);
    void PickWar(int row){
        warBookPage=row/WarsPerPage;
        warFocus=WarCount==0?0:WarIdAt(row);
        index=otherWarPage=0;showSiege=showWings=showWarAid=warCourts=false;
        lastWar=archiveWars&&warFocus!=0?endedWars[row]:null;
    }
    void TurnWarPage(int step){
        int row=(warBookPage+step)*WarsPerPage;
        if(row>=0&&row<WarCount)PickWar(row);
    }
    static string WarLength(long ticks){
        if(ticks<World.Month)return "不足一月";
        long months=ticks/World.Month;
        return months<12?months+" 个月":months/12+" 年"+(months%12>0?" "+months%12+" 个月":"");
    }
    void WarsPanel(){
        Panel(85,49,1270,800);ArchiveNight(94,58,303,782,true);
        SealText(119,117,"战 争",39,jade,130);
        T(369,112,"诸界  ·  共 "+(currentWars.Length+endedWars.Length)+" 场",16,mute,152,2);
        Btn(111,143,130,39,"进行中  "+currentWars.Length,()=>{archiveWars=false;PickWar(0);},archiveWars?5:4);
        Btn(250,143,130,39,"已结束  "+endedWars.Length,()=>{archiveWars=true;PickWar(0);},archiveWars?4:5);
        int offset=warBookPage*WarsPerPage;
        for(int i=offset;i<Math.Min(WarCount,offset+WarsPerPage);i++){
            int row=i,id=WarIdAt(i),y=199+92*(i-offset);
            var start=warStarts[id];
            bool pick=warFocus==id,hot=Hit(109,y,272,86,()=>PickWar(row));
            ArchiveRow(109,y,272,86,pick,hot);
            string map=world.Maps[world.Area[start.Site]].Name;
            T(125,y+22,$"第 {id} 战   ·   {map}",14,mute,160);
            T(365,y+22,$"太初 {1+start.Tick/World.Year} 年",14,mute,102,2);
            T(126,y+49,"攻",15,red);
            T(126,y+74,"守",15,jade);
            T(156,y+49,world.Dynasties[start.Court].Name,19,pick?jade:ink,208,0,true);
            T(156,y+74,world.Dynasties[start.Peer].Name,19,pick?jade:ink,208,0,true);
        }
        if(WarCount>WarsPerPage){
            if(warBookPage>0)Btn(114,776,74,36,"上一页",()=>TurnWarPage(-1),5);
            T(245,801,$"{warBookPage+1} / {(WarCount+WarsPerPage-1)/WarsPerPage}",16,mute,109,1);
            if(offset+WarsPerPage<WarCount)Btn(302,776,74,36,"下一页",()=>TurnWarPage(1),5);
        }
        Btn(1040,84,129,42,"宗门风云",()=>OpenDynasty(warFocus==0?0:warStarts[warFocus].Court));
        Btn(1181,84,129,42,"回地图  V",Back);
        Line(431,150,883,line);
        if(warFocus==0){
            T(433,112,archiveWars?"历次战争":"当前战争",25,ink,-1,0,true);
            T(869,421,archiveWars?"尚无已结束的战争":"诸界太平",31,ink,820,1,true);
            T(869,473,archiveWars?"战争结束后，起因和结局会保留在这里。":"若有宗门开战，可在这里查战况、找前线。",18,mute,830,1);
            if(archiveWars&&currentWars.Length>0)Btn(782,514,174,41,"查看当前战争",()=>{archiveWars=false;PickWar(0);},1);
            if(!archiveWars&&endedWars.Length>0)Btn(782,514,174,41,"查看历次战争",()=>{archiveWars=true;PickWar(0);},1);
            return;
        }
        var opening=warStarts[warFocus];
        var c=world.Campaigns.Find(w=>w.Id==warFocus);
        var summary=lastWar?.War;
        bool live=c!=null;
        long duration=(lastWar?.Tick??world.Tick)-opening.Tick;
        string place=world.Maps[world.Area[opening.Site]].Name;
        string span=WarLength(duration);
        T(433,115,place+" · 第 "+warFocus+" 战",29,ink,328,0,true);
        T(1012,111,(live?"已持续  ":"历时  ")+span,18,mute,244,2);
        T(432,199,Date(opening.Tick)+" 起兵",17,mute,241);
        Line(685,193,40,line);Rhombus(725,193,4,line);
        if(live)ArchiveTag(749,177,125,world.WarPhase(c!),red,true);
        else T(749,199,Date(lastWar!.Tick)+" 收兵",17,mute,243);
        if(live){
            Btn(1001,172,131,40,"定位"+WarGoal(c!),()=>LocateWar(opening.Site));
            Btn(1146,172,162,40,"追踪前线",()=>FocusCampaign(c!),1);
        }else{
            Btn(1001,172,131,40,"当年地点",()=>LocateWar(opening.Site));
            Btn(1146,172,162,40,"查看编年",()=>OpenArchive(campaign:warFocus),1);
        }
        var aid=c?.Allies()??summary?.Aid??[];
        var wings=c?.OffensiveRoll()??summary?.Wings??[];
        bool detailed=live&&(showWarAid||showSiege)||warCourts;
        var left=world.Dynasties[opening.Court];
        var right=world.Dynasties[opening.Peer];
        void Side(int x,CourtRoll side,bool attack,int? people,int? lost){
            var tint=attack?red:jade;
            int height=detailed||people==null?112:192;
            bool hot=Hit(x,246,425,height,()=>OpenDynasty(side.Id));
            Fill(x,246,425,height,new Color(tint,hot?.145f:.07f));
            Fill(x,246,425,2,tint);
            DrawColoredPolygon([new(x+23,246),new(x+76,246),new(x+76,322),new(x+49,312),new(x+23,322)],tint);
            DrawPolyline([new(x+28,249),new(x+28,315),new(x+49,307),new(x+71,315),new(x+71,249)],new Color(jade,.65f),1,true);
            SealText(x+50,292,attack?"攻":"守",29,ink,42,1);
            T(x+98,300,side.Name,26,ink,270,0,true);
            T(x+402,298,"›",26,tint,22,2);
            if(attack&&wings.Length>0)T(x+100,329,"另有 "+wings.Length+" 宗协攻",15,tint,220);
            if(!attack&&aid.Length>0)T(x+100,329,"另有 "+aid.Length+" 宗驰援",15,tint,220);
            if(detailed||people==null){
                if(people!=null)T(x+403,340,$"参战 {people}    阵亡 {lost}",16,tint,181,2);
                return;
            }
            Line(x+24,343,377,new Color(tint,.25f));
            T(x+31,400,"参战",17,mute,65);
            T(x+173,406,people.ToString()!,37,tint,104,2,true);
            Fill(x+211,364,1,51,new Color(tint,.24f));
            T(x+249,400,"阵亡",17,mute,65);
            T(x+389,406,lost.ToString()!,37,lost>0?red:ink,98,2,true);
        }
        Side(431,left,true,c?.SideA.Count??summary?.Attackers,c?.LostA??summary?.LostA);
        Side(885,right,false,c?.SideB.Count??summary?.Defenders,c!=null?c.Deaths-c.LostA:summary?.LostB);
        if(showSiege&&c!=null)SiegePanel(c);
        else if(warCourts){
            if(wings.Length>0&&aid.Length>0)Btn(1155,375,142,36,showWings?"切换守方":"切换攻方",()=>{showWings=!showWings;index=0;},0,16);
            if(showWings||aid.Length==0)DefenseRoll(left,wings,c?.SideA.Count??summary!.Attackers,c?.LostA??summary!.LostA,true);
            else DefenseRoll(right,aid,c?.SideB.Count??summary!.Defenders,c!=null?c.Deaths-c.LostA:summary!.LostB);
        }
        else if(detailed){
            WarAidRoll(c!,world.CourtById(c!.Attacker)!,world.CourtById(c.Defender)!);
        }else{
            string cause=c?.Cause??summary?.Cause??opening.Text;
            string result=c!=null?WarOutlook(c):summary?.Result??lastWar!.Text;
            T(452,504,live?"战况":"战果",20,jade,80,0,true);
            if(!live){
                // Keep plunder on its own line so that the count and its unit stay together.
                result=result.Replace("，掠库 ","。\n掠库 ").Replace("。两军缴获 ","。\n两军缴获 ").Replace("。大殿受损","。\n大殿受损");
            }
            string[] lines=result.Split('\n');
            if(lines.Length==1)Paragraph(552,505,result,result.Length>61?20:23,result.Length>61?36:31,3,ink,9);
            else for(int i=0;i<Math.Min(lines.Length,3);i++)
                T(552,505+i*32,lines[i],i==0?22:18,i==0?ink:mute,745);
            if((result.Length>60||lines.Length>3)&&new Rect2(550,475,751,115).HasPoint(pointer))Hint(live?"战况":"战果",result);
            Line(432,597,876,line);
            T(453,642,"起因",18,mute,90,0,true);
            Paragraph(552,642,cause,18,40,2,ink);
            Fill(431,688,879,52,new Color(ink,.045f));
            if(c!=null){
                int total=c.SideA.Count+c.SideB.Count;
                T(453,720,"争夺  "+ObjectivePlace(c),17,ink,480);
                T(1288,720,$"参战 {total} 人    ·    阵亡 {c.Deaths} 人",17,mute,328,2);
            }else if(summary!=null){
                T(454,720,$"双方共 {summary.Attackers+summary.Defenders} 人参战，{summary.LostA+summary.LostB} 人阵亡。",17,ink,842);
            }else T(454,720,"当年未记载双方人数。",16,mute,842);
        }
        Line(432,755,876,line);
        if(aid.Length+wings.Length>0)Btn(822,777,162,41,warCourts?"返回概况":wings.Length>0?"分宗战报":"守方各宗",()=>{warCourts=!warCourts;showWings=wings.Length>0;showWarAid=showSiege=false;index=otherWarPage=0;},warCourts?1:0);
        if(c!=null){
            Btn(441,777,144,41,"查看编年",()=>OpenArchive(campaign:c.Id));
            Btn(600,777,151,41,showWarAid?"返回概况":"参战修士",()=>{showSiege=warCourts=false;SwitchWarRoll(!showWarAid);},showWarAid?1:0);
            Btn(995,777,135,41,showSiege?"返回概况":"合兵与攻守",()=>{showSiege=!showSiege;showWarAid=warCourts=false;index=otherWarPage=0;},showSiege?1:0,17);
            Btn(1143,777,161,41,"天道止战",()=>Ask("让各宗停战撤军？之前的伤亡与消耗保留。",()=>{
                world.EndWar(c);OpenWars(c.Id);
            }),2);
        }else{
            Btn(441,777,169,41,"查看攻方宗门",()=>OpenDynasty(left.Id));
            Btn(624,777,169,41,"查看守方宗门",()=>OpenDynasty(right.Id));
        }
    }
    void LocateWar(int site){
        trackedWar=null;Open(Page.Game);selected=following=0;Locate(site);zoom=1.85f;
    }
    string WarOutlook(Campaign war){
        if(war.Hold>0)return world.Dynasties[war.Attacker].Name+(war.Breached?"已围大殿，正在占领山门":"正在占领"+ObjectivePlace(war));
        bool chase=world.ActiveDuels.Any(d=>d.CampaignId==war.Id&&d.Chase!=null);
        if(war.Front>=0)return (war.Front==war.Site?"双方正在争夺"+ObjectivePlace(war):"两宗途中相遇，正在交战")+
            (chase?"，已有修士败退遭追击":"");
        if(chase)return "一方败退，追兵未撤";
        return war.Clash==0?"两宗正向"+ObjectivePlace(war)+"集结":"交锋暂歇，双方仍在争夺"+ObjectivePlace(war);
    }
}
