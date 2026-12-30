using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    Duel? duelDetail;
    void ShowDuel(Duel? d){
        if(d is {MeetPriority:>0}){OpenMeet(world.Area[d.Site]);return;}
        duelDetail=d is {Ongoing:false}?World.OutcomeOnly(d):d;
        warOrders=false;warOrderPage=0;
        toastLife=0;
    }
    List<Actor> opponents=new();
    string? opponentFilter;
    Campaign? ViewedWar()=>world.Campaigns.Find(c=>selected!=0?c.Contains(selected):c==trackedWar);
    void OpenDuels(){
        if(Arena&&meetView){OpenMeet(arenaMap);return;}
        if(world.Get(selected)?.Encounter is {MeetPriority:>0} match){OpenMeet(world.Area[match.Site]);return;}
        OpenRegularDuels();
    }
    void OpenRegularDuels(){
        Open(Page.Duels);duelDetail=null;opponentFilter=null;toastLife=0;
        sub=world.Get(selected) is {Child:false}?1:0;
        if(world.Get(selected)?.Encounter is {MeetPriority:0} fight){sub=3;ShowDuel(fight);}
        else if(ViewedWar()!=null)sub=3;
    }
    void WatchOnMap(Duel d,bool play=false,int focus=0){
        if(d.MeetPriority>0){WatchMeet(d);return;}
        Speed(0);carry=0;
        int id=focus!=0?focus:d.Unit!=null&&d.Live!=null?d.First:selected==d.Second||selected!=d.First&&world.Get(d.Second)?.Star==true?d.Second:d.First;
        Select(id);zoom=Math.Max(zoom,1.7f);Track(world.Get(id)!);
        if(play)Speed(1);
        var pauseKey=world.PossessedId!=0?"按 0 ":"空格";
        Notice((play?"实时观战  ·  "+pauseKey+"暂停":"已暂停  ·  "+pauseKey+"继续")+(d.CampaignId!=0?"，V 查战争，F6 转火与支援":(d.Live==null?"":"，Q 指引闪身")+"，F6 查看详情或止戈"),untilSpeedChange:true);
    }
    void ConfirmTruce(Duel d){
        string note=d.Motive switch{
            DuelMotive.Spar=>"切磋就此作罢，双方无伤。",
            DuelMotive.Wealth=>"不再追杀或交付财物，已有伤势、消耗和恩怨保留。",
            _=>"已耗器符、灵力、灵狼损失和恩怨保留，双方依伤势调养。"
        };
        Ask(d.RaidLeader!=0?"让围攻双方全部停手？"+note:d.Unit!=null?"让本次宗战的两军一同鸣金撤兵？所有人的交手和追击都会停止，已有的伤亡与消耗保留。":
            "令"+d.Challenger+"与"+d.Opponent+"就此停手？"+note,()=>{
            if(world.StayDuel(d) is not {} ended){Notice("这场交手已结束");return;}
            Speed(0);carry=0;opponentFilter=null;sub=0;index=0;
            if(d.CampaignId!=0)OpenWars(d.CampaignId);else ShowDuel(ended);
        });
    }
    void ReadFight(Duel d){
        OpenDuels();sub=d.Ongoing?3:0;ShowDuel(d);
    }
    void ChooseDuel(Actor a,Actor b,DuelMotive motive){
        string why=world.DuelBlock(a,b,motive);
        if(why!=""){Notice(why);return;}
        void Resolve(){
            if(world.Challenge(a,b,motive) is not {} r){Notice("交手条件已改变");return;}
            if(r.Ongoing){Speed(0);carry=0;}
            if(world.Get(selected)==null)selected=following=0;
            ShowDuel(r);sub=r.Ongoing?3:0;index=0;filter="";opponentFilter=null;toastLife=0;ResetFields();
        }
        if(motive==DuelMotive.Spar){Resolve();return;}
        Ask(a.Name+"将向"+b.Name+(motive==DuelMotive.Blood?"寻仇":"争财")+
            "。双方会消耗器符，可能重伤、伤残或身故。击杀者可夺取随身遗物。确定出手？",Resolve);
    }
    void DuelsPage(){
        var p=world.Get(selected);
        Modal("斗法录",duelDetail?.Ongoing==true?"点姓名跟随修士，回到地图后可指引闪身。按 V 查看战争。":
            duelDetail!=null?"交手已结束，可查看当事人的近况。":"这里收录近日的个人交手。宗门之间的战争请按 V 查看。",140,54,1160,792);
        if(duelDetail is {} d){DuelResult(d);return;}
        var war=ViewedWar();
        if(world.Wild&&!world.IsGreatWild(current))Btn(582,81,182,39,"天下斗法大会",()=>OpenMeet(current),1,17);
        if(war!=null)Btn(779,81,258,39,world.WarPhase(war)+"   ·   查看"+WarGoal(war)+"攻守",()=>OpenCampaign(war.Id),1,16);
        void Tab(int tab){sub=tab;index=0;filter="";opponentFilter=null;ResetFields();}
        Btn(181,184,143,42,"近日交手",()=>Tab(0),sub==0?1:0,18);
        if(p is {Child:false}){
            Btn(335,184,143,42,"同地交手",()=>Tab(1),sub==1?1:0,18);
            Btn(489,184,143,42,"本人经历",()=>Tab(2),sub==2?1:0,18);
        }
        int offset=p is {Child:false}?643:335;
        Btn(offset,184,143,42,"交手中  "+world.ActiveDuels.Count(InCombatLog),()=>Tab(3),sub==3?1:0,18);
        Btn(offset+154,184,121,42,"身故",()=>Tab(4),sub==4?1:0,18);
        Btn(offset+285,184,118,42,"争财",()=>Tab(5),sub==5?1:0,18);
        if(sub==1&&p!=null){
            Entry("duelSearch",filter,1058,184,194,s=>{filter=s;index=0;},20).PlaceholderText="姓名、境界或寻仇";
            OpponentList(p);return;
        }
        T(1255,211,sub switch{2=>p?.Name+"   ·   近百份内",3=>"点选修士观战",4=>"近百份内   ·   有人身故",5=>"近百份内   ·   争财",_=>"全界最近一百份   ·   新事在前"},16,mute,offset==643?202:330,2);
        var list=sub==3?world.ActiveDuels:world.Duels;
        bool Show(Duel fight)=>sub switch{
            2=>fight.First==selected||(fight.Unit==null||fight.Chase!=null)&&fight.Second==selected||fight.RaidFallen?.Contains(selected)==true,
            3=>InCombatLog(fight),
            4=>fight.DeathCount>0,
            5=>fight.Motive==DuelMotive.Wealth,
            _=>true
        };
        int count=list.Count(Show);
        Pager(count,6,720,778);
        if(count==0){
            T(720,454,sub==3?"眼下无人交手":"暂无交手记录",26,jade,680,1,true);
            if(sub==3&&war!=null){
                T(720,498,war.Clash==0?"门人从各自所在处动身，守军可沿途迎击。接敌后可在此转火、支援。":
                    "交锋暂歇，攻方可继续推进。守军回到据点可打断占领。",18,mute,780,1);
                Btn(606,530,228,43,"追踪前线",()=>FocusCampaign(war),1,17);
            }else T(720,498,"在地图上选中成年修士，按 F6 可安排一场切磋。",18,mute,780,1);
        }
        int y=254;
        foreach(var entry in list.AsEnumerable().Reverse().Where(Show).Skip(index*6).Take(6)){
            if(Hit(174,y,1090,79,()=>ShowDuel(entry)))Fill(174,y,1090,79,celadon);
            var color=entry.DeathCount>0?red:jade;
            T(194,y+30,entry.Title,20,color,92,0,true);
            T(194,y+58,entry.SoloRaid?"争财遇援":entry.RaidLeader!=0?"合伙争财":entry.Unit!=null?"宗门交战":entry.Guided?"天道指引":"自行交手",15,mute);
            T(302,y+31,Date(entry.Started),16,ink,220);
            T(302,y+59,world.Place(entry.Site),16,mute,220);
            T(532,y+31,entry.Unit!=null?WarHeading(entry):entry.Challenger+"    对    "+entry.Opponent,20,ink,402,0,true);
            T(532,y+59,Short(BattleSummary(entry),24),16,color,395);
            T(1130,y+30,CombatOutcome(entry),16,color,190,2);
            Btn(1150,y+21,98,37,entry.Ongoing?"观战":"详阅",()=>ShowDuel(entry));
            Line(180,y+80,1080,line);y+=85;
        }
    }
    void OpponentList(Actor p){
        string status=world.DuelStatus(p);
        Fill(178,246,1084,88,paperInset);
        T(199,280,p.Name+"   ·   "+world.RealmName(p)+"   ·   "+Location(p),20,ink,660,0,true);
        T(1240,280,status==""?"可出手":status,17,jade,409,2);
        T(199,313,"切磋按防护后的损失比例判胜，双方无伤。争财或寻仇可能致死。双方须同地、无约，正在小憩、打坐或论道。",16,mute,1040);
        if(opponentFilter!=filter){
            opponentFilter=filter;opponents.Clear();
            foreach(var q in world.People)if(q!=p&&!q.Child&&!q.Moving&&q.Site==p.Site&&
                (filter==""||(q.Name+world.RealmName(q)+(World.HasFeud(p,q.Id)?"血仇寻仇"+BloodSummary(p,q.Id)+string.Concat(p.Ties!.Cases!.Where(d=>d.Proof!=null&&d.Active&&d.Target==q.Id).Select(d=>d.Title)):"")).Contains(filter.Trim())))
                opponents.Add(q);
            opponents=opponents.OrderByDescending(q=>World.HasFeud(p,q.Id)).ThenBy(q=>world.DuelStatus(q)!="").ThenBy(q=>q.Id).ToList();
        }
        Pager(opponents.Count,6,720,778);
        if(opponents.Count==0)T(720,522,"本地没有符合条件的成年修士。",20,mute,750,1);
        int y=347;
        foreach(var q in opponents.Skip(index*6).Take(6)){
            bool feud=World.HasFeud(p,q.Id);
            string state=world.DuelStatus(q);
            T(197,y+29,q.Name,20,ink,187,0,true);
            T(197,y+54,world.RealmName(q)+(q.Rank>0?"  ·  "+World.PathName(q.Path):""),15,mute,192);
            T(398,y+29,feud?BloodSummary(p,q.Id):q.Action()+(q.DisabledByWound?"  ·  伤残":""),17,feud?red:jade,341);
            T(398,y+54,state==""?$"持有 {q.Stones:N0} 灵石":state,15,mute,331);
            if(state==""&&status==""){
                if(world.DuelBlock(p,q,DuelMotive.Spar)=="")
                    Btn(753,y+14,110,39,"切磋",()=>ChooseDuel(p,q,DuelMotive.Spar),1,17);
                Btn(877,y+14,110,39,"争财",()=>ChooseDuel(p,q,DuelMotive.Wealth),0,17);
                if(feud)Btn(1001,y+14,110,39,"寻仇",()=>ChooseDuel(p,q,DuelMotive.Blood),2,17);
            }
            Btn(1141,y+14,102,39,"察看",()=>Select(q.Id));
            Line(185,y+66,1070,line);y+=69;
        }
        T(187,802,"同地  "+opponents.Count+" 人",16,mute,312);
        T(1250,802,"认凶且仇怨未结才可寻仇",16,mute,326,2);
    }
    // A deadline is not a prediction of the next hit. Follow this encounter one
    // world tick at a time, including movement and interrupted casts.
    void AdvanceFight(Duel d,bool oneTick){
        if(world.PossessedId!=0){Notice("附身期间固定一倍速，不能跳过时间");return;}
        if(d.MeetPriority>0){OpenMeet(world.Area[d.Site]);return;}
        if(!d.Ongoing||!ReferenceEquals(world.Get(d.First)?.Encounter,d))return;
        Speed(0);carry=0;opponentFilter=null;
        int settled=d.Rounds.Count;
        bool Match(Duel fight)=>fight.Started==d.Started&&
            (d.RaidLeader!=0?fight.RaidLeader==d.RaidLeader:
                fight.First==d.First&&(d.Unit==null?fight.Second==d.Second:fight.CampaignId==d.CampaignId&&fight.Unit!=null));
        Duel? current=d;
        while(current is {Ongoing:true}){
            // Allies may intercept a war pursuit before its scheduled end.
            long step=!oneTick&&current.Unit==null&&current.Chase is {Airborne:false}?current.Next-world.Tick:1;
            world.Advance(step);
            if(world.Get(selected)==null)selected=following=0;
            current=world.Get(d.First)?.Encounter;
            if(current==null||!Match(current)){
                if(d.CampaignId!=0){OpenWars(d.CampaignId);return;}
                current=(d.RaidLeader!=0?world.ActiveDuels.Find(Match):null)??world.Duels.FindLast(Match);
                break;
            }
            if(oneTick||current.Rounds.Count>settled||d.Chase==null&&current.Chase!=null)break;
        }
        ShowDuel(current);
        sub=current?.Ongoing==true?3:0;index=0;
        if(current==null)Notice("此战已结束，详报已从最近百份中移出");
    }

    void DuelResult(Duel d){
        bool live=d.Ongoing;
        Fill(180,180,1080,76,paperInset);
        T(204,227,d.Title,24,jade,112,0,true);
        T(338,227,Date(d.Started)+"    ·    "+world.Place(d.Site),19,ink,603);
        if(d.CampaignId!=0)Btn(1053,196,180,42,"战争概况",()=>OpenWars(d.CampaignId),5);
        void Person(int x,bool first){
            int id=first?d.First:d.Second;
            string name=first?d.Challenger:d.Opponent;
            var p=world.Get(id);
            bool follow=live&&p!=null;
            bool hover=follow&&Hit(x,269,342,213,()=>WatchOnMap(d,focus:id));
            Fill(x,269,342,213,hover?celadon:new Color(first?"f5ecd6":"e4ebdf"));
            Border(x,269,342,213,line);
            T(x+23,310,name+(follow?"  ›":""),24,follow?jade:ink,297,0,true);
            string state=live?p==null?"离场":CurrentDuty(p):d.Fallen==id?"身故":d.Winner==0?"收手":d.Winner==id?"胜":"败";
            T(x+23,356,state,20,d.Fallen==id?red:jade,293);
            if(live){
                double loss=first?d.Reply.Loss:d.Attack.Loss;
                T(x+23,407,d.Motive==DuelMotive.Spar?"余分":"气血",17,mute);
                Bar(x+23,428,295,(float)(1-loss),loss>.6?red:jade);
            }else T(x+23,435,first?"发起方":"应战方",17,mute);
        }
        Person(180,true);Person(918,false);
        Fill(534,269,372,213,paperInset);
        if(d.Live!=null&&d.Unit!=null)WarChart(d);
        else if(d.Live!=null)FightChart(d.Live);
        else T(720,385,CombatOutcome(d),26,jade,335,1,true);
        if(warOrders&&d.CampaignId!=0&&d.Unit!=null&&d.Live!=null)WarOrders(d);
        else{
            T(193,540,live?"眼下":"结果",20,jade,102,0,true);
            Paragraph(315,540,live?BattleSummary(d):d.Result,19,47,3,ink,8);
            if(d.Property!="")Paragraph(315,637,d.Property,17,52,3,ink);
            if(d.Evidence!="")T(315,720,d.Evidence,16,mute,923);
        }
        Line(185,742,1070,line);
        void Follow(int x,int id,string who){
            bool alive=world.Get(id)!=null;
            if(alive||world.Books.Exists(b=>b.Id==id))Btn(x,763,206,44,who+(alive?"  ·  查看修士":"  ·  阅读传记"),()=>Select(id),1,17);
        }
        if(live&&d.Unit!=null&&d.CampaignId!=0)WarButtons(d);
        else if(live){
            Btn(187,763,152,44,"地图观战 · 暂停",()=>WatchOnMap(d),1);
            Btn(351,763,124,44,"推进一步",()=>AdvanceFight(d,true));
            Btn(487,763,150,44,d.Chase==null?"至下次交锋":"至追击结束",()=>AdvanceFight(d,false),4);
            Btn(649,763,138,44,"天道止戈",()=>ConfirmTruce(d),2);
            Btn(799,763,202,44,"实时观战  ·  1×",()=>WatchOnMap(d,true),1,17);
        }else{
            Follow(188,d.First,"发起");
            Follow(411,d.Second,"应战");
        }
        Btn(1076,763,178,44,"返回列表",()=>duelDetail=null,0,17);
    }

    void FightChart(LiveFight live){
        static V Point(double x,double y)=>new((float)x,(float)(y/.6));
        V a=Point(live.A.X,live.A.Y),b=Point(live.B.X,live.B.Y);
        var field=new Rect2(a,V.Zero).Expand(b);
        void Include(CombatBody body){
            if(body.Cast is not {Resolved:0} c)return;
            V aim=Point(c.AimX,c.AimY),radius=V.One*(float)c.Radius;
            field=field.Expand(aim-radius).Expand(aim+radius).Expand(Point(c.FromX,c.FromY));
            if(c.Kind==CastKind.Bolt&&world.Tick>=c.Release)field=field.Expand(Point(c.X,c.Y));
        }
        Include(live.A);Include(live.B);
        float scale=Math.Min(312/Math.Max(60,field.Size.X),121/Math.Max(40,field.Size.Y));
        V MapPoint(V pt)=>new V(720,382)+(pt-field.GetCenter())*scale;
        var grid=line;
        for(int x=554;x<=886;x+=33)DrawLine(new(x,311),new(x,450),grid,1);
        for(int y=311;y<=450;y+=23)Line(554,y,332,grid);
        void Aim(CombatBody body,Color color){
            if(body.Cast is not {Resolved:0} c)return;
            var from=MapPoint(Point(c.FromX,c.FromY));
            var aim=MapPoint(Point(c.AimX,c.AimY));
            float radius=(float)c.Radius*scale;
            if(c.Rush){
                var foot=MapPoint(Point(body.X,body.Y));
                if(foot.DistanceTo(from)>2)DrawLine(from,foot,color,3,true);
            }
            if(from.DistanceTo(aim)>3)DrawDashedLine(from,aim,new Color(color,.67f),1.6f,5,true);
            if(radius>0){
                DrawCircle(aim,radius,new Color(color,.08f));
                DrawArc(aim,radius,0,Mathf.Tau,48,new Color(color,.71f),1.4f,true);
            }
            if(c.Kind==CastKind.Bolt&&world.Tick>=c.Release){
                var missile=MapPoint(Point(c.X,c.Y));
                DrawCircle(missile,6,color);
                DrawCircle(missile,3,ink);
            }
            DrawLine(aim-V.Right*10,aim+V.Right*10,color,1.5f);
            DrawLine(aim-V.Up*10,aim+V.Up*10,color,1.5f);
            if(c.Predicted){
                V u=V.Up*8,v=V.Right*8;
                DrawPolyline([aim+u,aim+v,aim-u,aim-v,aim+u],CueColor("预判"),1.5f,true);
            }
        }
        void Mark(CombatBody body,V pos,Color color){
            var pt=MapPoint(pos);
            var delta=pos-Point(body.PrevX,body.PrevY);
            if(delta.LengthSquared()>.001f){
                var heading=delta.Normalized();
                DrawLine(pt-heading*16,pt,color,2,true);
            }
            DrawCircle(pt,7,paperInset);DrawCircle(pt,5,color);
            if(body.DodgeUntil>world.Tick)DrawArc(pt,10,0,Mathf.Tau,18,color,1.5f,true);
        }
        Aim(live.A,fighterA);Aim(live.B,fighterB);
        Mark(live.A,a,fighterA);Mark(live.B,b,fighterB);
        T(554,298,"战场方位",17,jade);
        T(557,472,"● 发起方",14,fighterA);
        bool predict=live.A.Cast is {Predicted:true,Resolved:0}||live.B.Cast is {Predicted:true,Resolved:0};
        T(720,472,predict?"◇ 预判点":"＋ 瞄准点",14,predict?CueColor("预判"):mute,112,1);
        T(883,472,"● 应战方",14,fighterB,108,2);
    }
}
