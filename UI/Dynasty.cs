using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
namespace WenXian.Game;

public partial class Main {
    int dynastyId,courtOffset,diplomaticPeer,diplomaticPage;
    List<CourtRoll> schoolRoll=[],visibleCourts=[];
    string courtQuery="";
    List<HeirChoice>? successors;
    List<Annal> recentCourt=[];
    Annal[]? courtTimeline;
    const int courtRows=7;
    void OpenDynasty(int id=0,int tab=0){
        Open(Page.Dynasty);toastLife=0;
        schoolRoll=world.Dynasties.Values.OrderByDescending(d=>world.CourtById(d.Id)!=null).ThenByDescending(d=>d.Founded).ThenBy(d=>d.Id).ToList();
        FindCourts("");
        if(id==0)id=world.Get(selected) is {} p?world.MemberOf(p)?.Id??dynastyId:ViewedWar()?.Attacker??dynastyId;
        if(!world.Dynasties.ContainsKey(id))id=schoolRoll.FirstOrDefault()?.Id??0;
        PickCourt(id,tab);
    }
    void FindCourts(string value){
        courtQuery=value;
        string key=value.Trim();
        visibleCourts=key==""?schoolRoll:schoolRoll.Where(r=>r.Name.Contains(key,StringComparison.OrdinalIgnoreCase)||
            r.Id.ToString()==key||world.Who(r.Founder).Contains(key,StringComparison.OrdinalIgnoreCase)).ToList();
        courtOffset=0;
    }
    void PickCourt(int id,int tab=0){
        dynastyId=id;sub=tab;index=0;successors=null;courtTimeline=null;
        int choice=visibleCourts.FindIndex(r=>r.Id==id);
        if(choice<0&&courtQuery!=""){
            FindCourts("");choice=schoolRoll.FindIndex(r=>r.Id==id);
        }
        courtOffset=Math.Max(0,choice)/courtRows;
        recentCourt=world.Annals.AsEnumerable().Reverse().Where(e=>e.ConcernsCourt(id)).Take(4).ToList();
    }
    void DynastyPanel(){
        Panel(85,49,1270,800);ArchiveNight(94,58,303,782,true);
        SealText(245,118,"宗 门 风 云",39,jade,274,1);
        T(245,153,$"现存 {world.Sects.Count} 宗   ·   故宗 {schoolRoll.Count-world.Sects.Count}   ·   战事 {world.Campaigns.Count}",15,mute,269,1);
        if(schoolRoll.Count>0){
            Entry("courtQuery",courtQuery,116,176,206,FindCourts,20,16).PlaceholderText="宗名、序号、开山祖师";
            Btn(330,176,49,38,"清空",()=>{FindCourts("");PickCourt(dynastyId,sub);ResetFields();},5,15);
        }
        int y=233;
        foreach(var roll in visibleCourts.Skip(courtOffset*courtRows).Take(courtRows)){
            int id=roll.Id;var live=world.CourtById(id);bool focus=id==dynastyId;
            bool hover=Hit(109,y,272,71,()=>PickCourt(id));
            ArchiveRow(109,y,272,71,focus,hover);
            T(127,y+29,Short(roll.Name,8),21,focus?jade:ink,184,0,true);
            var war=live==null?null:world.WarOf(live);
            string state=live==null?"已灭":war!=null?war.Attacker==id?"出征":war.Defender==id?"应战":war.Attacks(id)?"协攻":"援战":live.Declining?"衰败":live.Leader==0?"待立":live.Charter!=null?"附庸":"在世";
            T(362,y+27,state,15,live==null?line:war!=null||live.Declining?red:mute,54,2);
            T(127,y+57,world.Maps[world.Area[roll.Site]].Name+"   ·   太初 "+(1+roll.Founded/World.Year)+" 年   ·   第 "+id+" 宗",14,mute,239);
            y+=75;
        }
        if(visibleCourts.Count==0)T(245,285,schoolRoll.Count==0?"山中尚无宗门":"未找到相符宗门",19,mute,249,1);
        int pages=Math.Max(1,(visibleCourts.Count+courtRows-1)/courtRows);
        if(courtOffset>0)Btn(117,777,69,35,"前卷",()=>courtOffset--,5);
        T(245,801,$"{courtOffset+1} / {pages}",16,mute,91,1);
        if(courtOffset+1<pages)Btn(305,777,69,35,"后卷",()=>courtOffset++,5);
        string[] tabs=["宗门志","传位","外交"];
        Line(431,137,883,line);
        for(int i=0;i<tabs.Length;i++){
            int j=i;
            ArchiveTab(431+112*i,88,103,50,tabs[i],()=>PickCourt(dynastyId,j),sub==i||i==2&&sub is 3 or 4 or 5 or 6,20);
        }
        Btn(767,87,103,43,"战争",()=>OpenWars(world.CourtById(dynastyId) is {} court?world.WarOf(court)?.Id??0:0),0,18);
        if(World.SecretRealmsEnabled)Btn(904,87,126,43,"秘境寻踪",OpenRealm,world.Realm!=null?1:0,17);
        Btn(World.SecretRealmsEnabled?1041:904,87,127,43,"世界编年",()=>OpenArchive(),0,17);
        Btn(1230,87,84,43,"返回",Back);
        if(!world.Dynasties.TryGetValue(dynastyId,out var rollNow)){
            T(865,337,"山中尚无宗门",33,ink,720,1,true);
            T(865,394,"筑基散修筹建宗门时会摆棚募捐，也可邀亲友合资，开山共需一千枚灵石。",19,mute,820,1);
            T(865,433,"开宗需有三处可用地基，建起大殿、库房与弟子房。",18,mute,820,1);
            Btn(World.SecretRealmsEnabled?660:769,503,191,46,"查看筹资与领地",()=>OpenField(4),1,17);
            if(World.SecretRealmsEnabled)Btn(873,503,191,46,"寻访秘境",OpenRealm,0,17);
            return;
        }
        var s=world.CourtById(dynastyId);
        T(434,201,rollNow.Name,34,ink,387,0,true);
        T(434,237,$"{world.Place(rollNow.Site)}    ·    {Date(rollNow.Founded)} 开宗    ·    开山祖师  {world.Who(rollNow.Founder)}",16,mute,865);
        Btn(1162,169,150,41,"查历年事迹",()=>OpenArchive(court:dynastyId),1);
        if(s!=null){
            if(!World.SecretRealmsEnabled)Btn(1056,87,147,43,sub==5?"返回外交":"附庸与纳贡",()=>PickCourt(s.Id,sub==5?2:5),sub==5?1:0,17);
            if(sub is 4 or 6)Btn(850,169,150,41,"返回外交",()=>{PickCourt(s.Id,2);index=diplomaticPage;},1);
            else Btn(850,169,150,41,sub==3?"返回外交":"联盟与议事",()=>PickCourt(s.Id,sub==3?2:3),sub==3?1:0);
            Btn(1012,169,138,41,"山门与公产",()=>OpenSect(s));
        }
        if(sub==0){CourtSummary(rollNow,s);return;}
        if(s==null){FormerCourt(rollNow);return;}
        if(sub==5){CharterPanel(s);return;}
        if(sub==6&&world.CourtById(diplomaticPeer) is {} recipient){SectGiftPanel(s,recipient);return;}
        if(sub==4&&world.CourtById(diplomaticPeer) is {} peer){BilateralPanel(s,peer);return;}
        if(sub==1)HandoverPanel(s);else if(sub==3)LeaguePanel(s);else DiplomaticPanel(s);
    }
    void FormerCourt(CourtRoll d){
        bool foreign=sub==2;
        T(439,289,foreign?"旧日往来    ·    盟约、交涉、战事与驰援":"历代掌门    ·    开宗、传位与山门兴衰",20,jade,829);
        courtTimeline??=world.Annals.AsEnumerable().Reverse().Where(e=>e.ConcernsCourt(d.Id)&&
            (foreign?e.ForeignAffair():(e.Kind=="宗门"&&!e.ForeignAffair())||e.Category=="分宗")).ToArray();
        CourtEntries(d.Id,courtTimeline,313,6,foreign?"此宗未曾留下两宗交涉的记录。":"尚无传位记载。");
    }
    void CourtEntries(int id,Annal[] events,int y,int per,string empty){
        Pager(events.Length,per,862,781);
        if(events.Length==0)T(868,497,empty,20,mute,800,1);
        foreach(var e in events.Skip(index*per).Take(per)){
            if(Hit(434,y,883,71,()=>OpenArchive(court:id,entry:e))){
                Fill(434,y,883,71,celadon);
                if(e.Text.Length>48)Hint(Date(e.Tick),e.Text);
            }
            int peer=e.Court==id?e.Peer:e.Court;
            string label=sub==4?(e.Category is "" or "细记"?"交涉":e.Category):
                peer>0?world.Dynasties[peer].Name+"  第 "+peer+" 宗":"";
            T(443,y+25,Date(e.Tick)+(label!=""?"     ·     "+label:""),16,jade,800);
            T(443,y+55,Short(e.Text,48),17,ink,825);
            T(1295,y+42,"›",21,jade,22,1);Line(434,y+70,880,line);y+=75;
        }
    }
    void BilateralPanel(Sect a,Sect b){
        var edge=world.Treaty(a,b);
        int trust=edge?.Trust??0;
        ArchiveNight(431,259,883,109);
        Btn(449,272,203,37,b.Name+" · "+b.Id,()=>PickCourt(b.Id,2),5);
        string tier=edge==null?"素无往来":World.TreatyGrade(trust);
        T(673,299,$"{tier}    亲善 {trust:+0;-0;0}    ·    未解争端 {edge?.Disputes??0} 桩",18,jade,436);
        string status=world.TreatyBlock(a,b);
        if(status=="")status=edge?.Allied==true?"同属一盟":edge?.PeaceUntil>world.Tick?"休兵余 "+World.MonthsLeft(edge.PeaceUntil,world.Tick):"未结盟";
        T(1295,299,status,16,ink,184,2);
        string note=world.WarBlock(a,b)==""&&world.Mediator(a,b) is {} third?$"{third.Name}可传讯劝和":"";
        if(edge?.InviteAfter>world.Tick)note+="    自主邀盟尚需 "+World.MonthsLeft(edge.InviteAfter,world.Tick);
        if(edge is {Disputes:>0}){
            long due=edge.LastDispute+world.I("grudgeYears")*World.Year;
            long year=Math.Max(world.Tick/World.Year+1,(due+World.Year-1)/World.Year);
            note+="    若无新争，太初 "+(year+1)+" 年淡忘一桩";
        }
        T(452,344,note==""?"点下方记录可查当事人和原委。":note.Trim(),16,mute,695);
        Btn(1181,320,114,32,GiftButton(a,b),()=>OpenSectGift(a,b),5,15);
        courtTimeline??=world.Annals.AsEnumerable().Reverse().Where(e=>e.ForeignAffair()&&e.ConcernsCourt(a.Id)&&e.ConcernsCourt(b.Id)).ToArray();
        CourtEntries(a.Id,courtTimeline,383,5,"两宗尚无往来。");
    }
    void CourtSummary(CourtRoll d,Sect? s){
        Fill(430,260,886,219,new Color(jade,.055f));
        if(s!=null){
            // Use the same hall model and palette as this particular court on the map.
            var sprite=art.Courts[s.Appearance].Halls[0];
            float scale=Math.Min(155/sprite.Size.Y,248/sprite.Size.X);
            var origin=new Vector2(567,367)-sprite.Size*scale*.5f;
            if(Hit(430,260,273,219,()=>OpenSect(s))){
                Fill(430,260,273,219,new Color(jade,.06f));
                Hint(s.Name+" · 山门",BuildStatus(s)+"\n查看门人、居所与公产。");
            }
            if(!s.Declining){
                batch.Begin(GetCanvasItem(),art.Atlas);batch.Draw(sprite,origin+sprite.Pivot*scale,scale,Colors.White);batch.Flush();
            }else T(573,369,"大殿已毁",29,red,235,1,true);
            if(s.Leader>0&&Hit(724,273,211,45,()=>Select(s.Leader)))ArchivePersonHint(s.Leader);
            if(s.Heir>0&&Hit(938,273,212,45,()=>Select(s.Heir)))ArchivePersonHint(s.Heir);
            T(726,304,"宗主",16,mute,52);
            T(782,304,s.Leader>0?world.Who(s.Leader):"暂缺",25,s.Leader>0?ink:red,160,0,true);
            if(s.Leader>0)Btn(1160,277,133,38,"查看宗主",()=>Select(s.Leader));
            T(944,302,s.Heir==0?"尚未指定传人":"传人  "+world.Who(s.Heir),17,jade,209);
            Line(725,329,566,line);
            void ReadHall(int tab){OpenSect(s);AtHall(tab);}
            if(Hit(726,331,145,75,()=>ReadHall(1)))Hint("查看门人",$"长老 {s.Elders.Count} 人，亲传 {s.Direct.Count} 人。\n可按姓名、境界或职分查找。");
            if(s.WildCourt&&Hit(1062,331,230,75,()=>ReadHall(6)))
                Hint("公账与岁俸",FiscalLine(s)+$"\n服役门槛为 {world.I("courtFloor"):N0} 灵石。");
            ArchiveStat(797,356,129,"在册门人",s.Roster.Count.ToString("N0"),ink);
            ArchiveStat(974,356,159,"领地 · 格",s.Land.Count.ToString("N0"),ink);
            ArchiveStat(1172,356,213,"公库 · 灵石",s.Stones.ToString("N0"),world.Austerity(s)?red:ink);
            Line(725,407,566,line);
            var war=world.WarOf(s);
            string status=s.Declining?"衰败 · 距重建期限 "+World.MonthsLeft(world.DeclineLeft(s),0):war!=null?
                (war.Attacker==s.Id?"突袭 ":war.Defender==s.Id?"迎击 ":war.Attacks(s.Id)?"协攻 ":"驰援 ")+world.CourtById(war.Defender==s.Id?war.Attacker:war.Defender)!.Name+"   ·   "+world.WarPhase(war):
                s.Rival!=0?world.Who(s.Rival)+"正考虑另立门户":world.Austerity(s)?FiscalLine(s):
                world.LeagueOf(s) is {} l?l.Name+"  ·  "+l.Members.Count+" 宗":BuildStatus(s);
            T(725,449,status,17,s.Declining||s.Rival!=0||war!=null||world.Austerity(s)?red:jade,war!=null?403:566);
            if(war!=null)Btn(1160,422,133,39,"查看攻守",()=>OpenCampaign(war.Id),1);
        }else{
            T(463,325,"山门已散",31,red,450,0,true);
            T(464,377,"点「传位」看历代掌门，点「外交」查与他宗的往来。",19,ink,789);
            T(464,422,"旧址  "+world.Place(d.Site)+"    ·    同名新宗另立一卷",16,mute,779);
        }
        T(433,529,"近 年 大 事",23,jade,-1,0,true);
        if(d.Origin>0)Btn(690,498,256,40,"源自  "+world.Dynasties[d.Origin].Name,()=>PickCourt(d.Origin));
        if(s!=null)Btn(1163,498,148,39,"定位山门",()=>ShowCompound(s));
        int y=553;
        foreach(var e in recentCourt){
            bool hover=Hit(431,y,882,60,()=>OpenArchive(court:d.Id,entry:e));
            if(hover){
                Fill(431,y,882,60,celadon);
                if(e.Text.Length>33)Hint(Date(e.Tick),e.Text);
            }
            ArchiveDate(442,y,60,e.Tick,ArchiveHue(e.Kind),y==553,ReferenceEquals(e,recentCourt[^1]));
            T(660,y+36,Short(e.Text,33),18,ink,611);
            T(1300,y+36,"›",21,jade,27,2);
            Line(463,y+59,843,line);y+=62;
        }
    }
    void HandoverPanel(Sect s){
        successors??=world.Heirs(s);
        string heir=s.Heir==0?"未指定":world.Who(s.Heir);
        ArchiveNight(431,265,883,83);
        T(454,298,"现任  "+world.Who(s.Leader)+"     /     指定传人  "+heir,20,jade,665);
        T(454,330,s.Rival!=0?"争位未平 · "+world.Who(s.Rival)+"正考虑另立门户":"指定者须在世、仍在本宗且愿意继位，否则由其他人递补。",16,mute,680);
        if(s.Heir>0)Btn(1141,287,148,39,"撤回传位",()=>{world.Designate(s,0);PickCourt(s.Id,1);},5);
        int[] columns=[443,631,734,832,926,1026];
        string[] heads=["门人","威望","实力","支持","得分","意愿"];
        for(int i=0;i<heads.Length;i++)T(columns[i],386,heads[i],16,mute);
        int y=400;
        Pager(successors.Count,6,858,783);
        foreach(var choice in successors.Skip(index*6).Take(6)){
            int id=choice.Person;
            Btn(441,y+9,145,38,world.Who(id),()=>Select(id),0,16);
            int[] metrics=[choice.Prestige,choice.Might,choice.Backing];
            for(int i=0;i<3;i++){
                T(columns[i+1],y+26,metrics[i].ToString(),17,ink);
                Bar(columns[i+1],y+35,65,metrics[i]/100f,jade);
            }
            T(927,y+34,choice.Score.ToString("0.0"),18,jade);
            T(1026,y+34,choice.Willing?"愿接任":"将辞谢",17,choice.Willing?ink:red);
            if(s.Heir==id)T(1224,y+34,"已指定",17,jade,138,1);
            else if(s.Leader>0)Btn(1151,y+9,147,38,"指定继任",()=>{int page=index;world.Designate(s,id);PickCourt(s.Id,1);index=page;},1);
            Line(434,y+55,880,line);y+=56;
        }
        if(successors.Count==0)T(870,523,"暂无其他筑基门人。宗主之位不能传给门外之人。",19,mute,789,1);
        T(439,766,$"递补权重   威望 {world.I("heirPrestige")}   ·   实力 {world.I("heirMight")}   ·   支持 {world.I("heirBacking")}       同分时先看入门先后，再看人物编号。",16,mute,857);
    }
    void DiplomaticPanel(Sect s){
        var others=world.Sects.Values.Where(v=>v!=s).OrderByDescending(v=>world.AtWar(s,v))
            .ThenByDescending(v=>world.Treaty(s,v)?.Allied==true).ThenBy(v=>v.Id).ToArray();
        T(436,288,(world.LeagueOf(s)?.Name??"尚无盟约")+"    ·    "+(s.Debate is {} idea?"正议"+World.PolicyName(idea.Action):"暂无议案")+"    ·    天道直接下令，不经过长老议事。",17,mute,866);
        Pager(others.Length,5,863,784);
        int y=308;
        foreach(var b in others.Skip(index*5).Take(5)){
            var r=world.Treaty(s,b);var allied=r?.Allied==true;
            var block=world.TreatyBlock(s,b);
            bool fighting=world.AtWar(s,b);
            string state=fighting?"交战":b.Charter?.Patron==s.Id?"附庸":s.Charter?.Patron==b.Id?"庇护":allied?"盟友":r?.PeaceUntil>world.Tick?"休兵":
                s.Debate is {Action:Policy.War} d&&d.Target==b.Id||b.Debate is {Action:Policy.War} other&&other.Target==s.Id?"议战":"无约";
            Btn(439,y+8,173,38,b.Name+" · "+b.Id,()=>PickCourt(b.Id,2));
            int trust=r?.Trust??0;
            T(629,y+34,state,17,fighting||state=="议战"?red:jade);
            T(683,y+34,r==null?"素无往来":World.TreatyGrade(trust),17,trust<0?red:trust>0?jade:ink,82);
            T(847,y+34,$"亲善 {trust:+0;-0;0}",16,ink,85,2);
            if(fighting&&world.WarOf(s) is {} c)Btn(1143,y+8,162,38,"查看战争",()=>OpenCampaign(c.Id),2);
            else if(block==""){
                if(world.WarOf(b) is {} war&&world.AidBlock(s,war)=="")
                    Btn(866,y+8,124,38,allied?"驰援盟友":"驰援附庸",()=>ForceAid(s,war),1);
                else if(allied)Btn(866,y+8,124,38,"退出联盟",()=>ExitLeague(s));
                else if(world.LeagueBlock(s,b)=="")
                    Btn(866,y+8,124,38,s.LeagueId!=0?"邀入本盟":b.LeagueId!=0?"加入该盟":"缔结盟约",()=>{
                        if(world.Pact(s,b,true))Notice("已结盟，互通矿讯");else Notice(world.LeagueBlock(s,b));
                    },1);
                else T(928,y+33,Short(world.LeagueBlock(s,b),8),14,mute,124,1);
                if(s.Has(Hall.Store)&&b.Has(Hall.Store)&&s.Stones>=30)
                    Btn(1001,y+8,145,38,"赔付 30 灵石",()=>Ask("从"+s.Name+"公库赔付三十枚灵石给"+b.Name+"，并休兵至少一年？",()=>world.MakeAmends(s,b,30)));
                string why=world.WarBlock(s,b);
                if(why=="")Btn(1161,y+8,143,38,"宣战",()=>Ask(s.Name+"向"+b.Name+"宣战？门人将从各自所在处出发，直取争地或山门。守军可在途中拦截，双方会耗费器符、负伤，也有可能阵亡。",()=>{
                    if(world.DeclareWar(s,b))Notice("已宣战，可在战争中查看进展");else Notice("未能找到可用的战场");
                }),2);
                else T(1304,y+33,Short(why,10),14,mute,152,2);
            }else T(1304,y+33,block,16,mute,368,2);
            string detail=world.Place(b.Site)+"  ·  宗主 "+world.Who(b.Leader)+"  ·  "+
                (r?.Shared==true?"共管地界  ·  ":"")+(r?.Disputes>0?$"争端 {r.Disputes} 桩  ·  ":"")+
                (string.IsNullOrEmpty(r?.Event)?"尚无交涉":r.Event);
            T(443,y+72,detail,16,mute,608);
            Btn(1061,y+51,114,31,GiftButton(s,b),()=>OpenSectGift(s,b),s.Gift?.To==b.Id||b.Gift?.To==s.Id?1:0,15);
            Btn(1190,y+51,114,31,"两宗往来",()=>{
                diplomaticPage=index;diplomaticPeer=b.Id;PickCourt(s.Id,4);
            },0,15);
            Line(434,y+87,880,line);y+=93;
        }
        if(others.Length==0)T(870,499,"山中仅此一宗，尚无别宗可交涉。",20,mute,800,1);
    }
}
