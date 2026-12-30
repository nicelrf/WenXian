using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
namespace WenXian.Game;

public partial class Main {
    int meetMap,meetRank,meetTab;
    void OpenMeet(int map){
        if(!world.Wild||world.IsGreatWild(map)){Notice("斗法大会在各人界独立举办");return;}
        if(inArena)ExitArena();
        Open(Page.Meet);meetMap=map;
        var m=world.MeetAt(map);
        meetRank=m?.Rite?.Rank??(m?.Running!=null?m.LastRank:m?.Groups[0].Count==0&&m.Groups[1].Count>0?1:0);
        meetTab=m is {Announced:true}?m.Drawn?1:0:m?.History.Count>0?2:0;
        if(meetTab==1)index=Math.Max(0,m!.Groups[meetRank].Next-(m.Rite?.Leaving==true?1:0))/6;
    }
    void MeetMapNotice(){
        if(placing||barMenu||compassOpen||rateMenu||AtlasShown||Inspecting||world.MeetAt(current) is not {} m)return;
        bool fresh=m.NewsAt>=0&&world.Tick-m.NewsAt<World.Month*2;
        if(!m.Announced&&!fresh)return;
        var title=m.Drawn?"擂台正赛":m.Announced?"天下斗法":"大会揭榜";
        string info=fresh||m.Drawn?m.News:$"第{CN(m.Number)}届　{Date(m.OpenAt)}开赛";
        Ribbon(22,154,427,55);
        T(42,188,title,18,jade,94,0,true);
        T(135,187,info,15,ink,286);
        if(Hit(22,154,427,55,()=>OpenMeet(current)))Border(25,157,421,49,jade);
    }
    void WatchMeet(Duel d){
        if(world.Get(d.First)?.Encounter is not {MeetPriority:>0} liveFight){OpenMeet(world.Area[d.Site]);return;}
        if(inArena)ExitArena();
        Select(liveFight.First,true);
        Speed(1);carry=0;
        if(world.PossessedId==0)ToggleArena();
        else Notice("大会观战　·　F6 查看签表");
    }
    void MeetPanel(){
        var m=world.MeetAt(meetMap);
        string title=world.Maps[meetMap].Name+"　·　"+(m is {Announced:true}?"第"+CN(m.Number)+"届":m?.OpenAt>=0?"下届第"+CN(m.Number+1)+"届":"首届待筹办");
        Modal("天下宗门斗法交流大会",title+"　　百年一届，提前十年告知各宗。",105,47,1230,806);
        if(m?.Site>=0)Btn(923,73,130,37,"定位会址",()=>ViewWild(meetMap,world.Cell(m.Site)),1,16);
        Btn(1066,73,155,37,m?.Site>=0?"另择会址":"指定会址",BeginMeetPlacement,0,16);
        var active=m?.Running;
        string location=m?.Site>=0?world.Place(m.Site):"天道择址或手动指定";
        string status=m?.OpenAt>=0?(m.Announced?m.Drawn?"正在斗法":"各宗赴会中":"下届开赛")+"　"+Date(m.OpenAt):"本界四宗并立时，天道将发出首届大会公告";
        Fill(142,174,1156,92,paperInset);
        Fill(150,182,3,76,jade);
        T(177,210,status,22,jade,825,0,true);
        T(177,244,"会址　"+location+(m?.ProposedCell>=0?"　 ·　已选新址，本届闭幕后迁建":""),16,ink,709);
        if(m is {Announced:true}&&active==null){
            string seating=MeetCeremony(m) is {} r?World.MeetRank(r.Rank)+" · "+r.Phase:m.Drawn?"换场":$"到场  {m.Entries.Count(e=>!e.Out&&e.Arrived>=0)} / {m.Entries.Count}";
            T(1106,226,seating,18,ink,238,2);
            Btn(1127,198,144,43,"入席观战",()=>WatchGallery(m),4,18);
        }else if(active!=null&&world.Get(active.First)?.Encounter is {} fight){
            T(1106,226,World.MeetRank(m!.LastRank)+" · "+active.Title,18,ink,242,2);
            Btn(1127,198,144,43,"入席观战",()=>WatchMeet(fight),4,18);
        }else T(1269,228,m is {Announced:true}?$"到场  {m.Entries.Count(e=>!e.Out&&e.Arrived>=0)} / {m.Entries.Count}":$"本界宗门  {world.Sects.Values.Count(s=>world.Area[s.Site]==meetMap)} 宗",18,mute,222,2);
        void Section(int tab){meetTab=tab;index=0;}
        string[] tabs=["赴会名册","对阵签表","历届三甲"];
        for(int j=0;j<tabs.Length;j++){
            int k=j;
            Btn(142+j*149,285,137,42,tabs[j],()=>Section(k),meetTab==j?1:0,18);
        }
        for(int j=0;j<2;j++){
            int k=j;
            Btn(969+j*169,285,159,42,World.MeetRank(k),()=>{meetRank=k;index=0;},meetRank==j?1:0,18);
        }
        var g=m?.Groups[meetRank];
        string caption=meetTab==2?"天道赐赏  ·  个人与宗门分别入账":g?.Cancelled is {Length:>0} why?why:
            meetTab==1?"抽签单败淘汰  ·  半决赛败者争第三":"各宗只派本境界最强弟子";
        if(meetTab==1&&g is {Bouts.Count:>0}&&g.Bouts[0].Round>g.Count)
            caption=$"{g.Count}人参赛，首轮{g.Bouts[0].Round-g.Count}人轮空　·　半决赛败者争第三";
        T(151,365,caption,17,jade,562,0,true);
        T(1286,364,meetTab==0?"每组至少四人到场方可开赛":meetTab==1?"先降至 10 点气血者负　·　同时出手并命中才看先手签":"名次  ·  弟子  ·  宗门",15,mute,584,2);
        Line(146,381,1146,line);
        if(meetTab==0)MeetRoster(m);
        else if(meetTab==1)MeetSchedule(m,g);
        else MeetHonours(m);
        Line(146,778,1146,line);
        T(151,813,"每组天赐　·　个人 / 宗门",16,jade,221);
        T(375,813,string.Join("　　 ",Enumerable.Range(1,3).Select(k=>$"{World.MeetPlace(k)}   {world.MeetPrize(k,false):N0} / {world.MeetPrize(k,true):N0}")),16,ink,683);
        Btn(1141,788,149,39,"返回斗法录",OpenRegularDuels,0,16);
    }
    void MeetEmpty(string reason,string hint){
        Rhombus(720,497,5,red);
        T(720,550,reason,26,jade,1010,1,true);
        T(720,595,hint,17,mute,1050,1);
    }
    void MeetRoster(MeetWorld? m){
        var entries=m?.Entries.Where(e=>e.Rank==meetRank).ToList()??[];
        if(entries.Count==0){
            MeetEmpty("尚无参赛弟子",m?.Announced==true?"各宗按本组实力选派，空缺的名额可以在筹备期间补齐。":"四宗并立后广发会帖。未到会期也可以先在地图上选址。");return;
        }
        Pager(entries.Count,6,720,733);
        int y=415;
        foreach(var e in entries.Skip(index*6).Take(6)){
            string status=e.Out?e.Reason:m?.Announced!=true?"本届已结束":m.Running is {} d&&(d.First==e.Person||d.Second==e.Person)?"正在斗法":
                e.Arrived>=0?"已到场":e.Departed>=0?"乘舟赴会":"尚未启程";
            T(162,y,e.Court,19,ink,237,0,true);
            T(427,y,e.Name,19,jade,164);
            T(614,y,status,17,e.Out?red:ink,171);
            T(795,y,e.Arrived>=0?Date(e.Arrived)+" 到场":e.Departed>=0?Date(e.Departed)+" 启程":"",16,mute,323);
            if(world.Get(e.Person)!=null)Btn(1153,y-26,116,34,"查看弟子",()=>Select(e.Person));
            Line(157,y+16,1125,line);y+=57;
        }
    }
    void MeetSchedule(MeetWorld? m,MeetGroup? g){
        if(m==null||g==null||g.Bouts.Count==0){
            MeetEmpty(g?.Cancelled is {Length:>0} note?note:"尚未抽签","按期开赛时点名，炼气与筑基两组各自抽签。");return;
        }
        Pager(g.Bouts.Count,6,720,733);
        int y=415;
        for(int i=index*6;i<Math.Min(g.Bouts.Count,index*6+6);i++){
            var b=g.Bouts[i];
            string Contestant(int slot){
                int id=World.MeetDrawPerson(g,b,slot);
                if(id==0)return $"第{-slot}场"+(b.Round==3?"败者":"胜者");
                var e=m.Entries.Find(e=>e.Person==id);
                return e==null?world.Who(id):e.Court+" · "+e.Name;
            }
            bool ceremony=m.Rite is {} rite&&rite.Rank==meetRank&&i==g.Next-(rite.Leaving?1:0);
            var waiting=m.Preparing is {} pair&&pair.Rank==meetRank&&i==g.Next+(g.Current?.Started>=0?1:0)?pair:null;
            bool playing=ceremony||b.Started>=0&&b.Ended<0;
            if(playing)Fill(147,y-32,1144,49,celadon);
            T(165,y,$"{i+1:00}   {b.Title}",17,playing?red:jade,145,0,true);
            T(583,y,Contestant(b.Left),17,ink,268,2);
            T(618,y,"对",16,red,54,1,true);
            T(652,y,Contestant(b.Right),17,ink,277);
            string verdict=b.Winner>0?m.Entries.Find(e=>e.Person==b.Winner)?.Name+(b.Note==""?" 胜":" 晋级"):
                b.Note!=""?b.Note:playing?"先手 · "+world.Who(b.Priority):g.Cancelled!=""?"停赛":waiting?.Phase??"待上台";
            T(945,y,verdict,16,playing?red:jade,203);
            if(ceremony)Btn(1153,y-26,116,34,"观礼",()=>WatchGallery(m),1);
            else if(playing&&world.Get(b.First)?.Encounter is {} duel)Btn(1153,y-26,116,34,"观战",()=>WatchMeet(duel),1);
            else if(b.Winner>0)T(1269,y,Date(b.Ended),14,mute,164,2);
            Line(157,y+16,1125,line);y+=57;
        }
    }
    void MeetHonours(MeetWorld? m){
        if(m==null||m.History.Count==0){MeetEmpty("尚无人题名","每届闭幕后，炼气与筑基两组的前三甲在此留名。");return;}
        Pager(m.History.Count,3,720,733);int y=412;
        foreach(var item in m.History.AsEnumerable().Reverse().Skip(index*3).Take(3)){
            T(168,y+14,"第"+CN(item.Number)+"届",22,jade,170,0,true);
            T(167,y+49,Date(item.Date),15,mute,213);
            string cancelled=meetRank==0?item.Qi:item.Foundation;
            if(cancelled!="")T(445,y+33,cancelled,19,mute,767);
            for(int place=1;place<=3&&cancelled=="";place++){
                var medal=item.Medals.Find(x=>x.Rank==meetRank&&x.Place==place);
                int x=391+(place-1)*302;
                T(x,y,World.MeetPlace(place),17,place==1?red:jade,79,0,true);
                T(x+63,y,medal?.Name??"空缺",20,ink,202,0,true);
                if(medal==null)continue;
                T(x,y+29,medal.Court,16,mute,282);
                T(x,y+55,$"{medal.Purse:N0} / {medal.Vault:N0} 灵石",15,jade,264);
            }
            Line(157,y+74,1125,line);y+=114;
        }
    }
}
