using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;
using V=Godot.Vector2;

namespace WenXian.Game;

public partial class Main {
    bool warOrders;
    int warOrderPage;
    static bool InCombatLog(Duel d)=>d.Chase!=null||d.Unit is not {Out:true,Fleeing:false};
    // Count intentions, not the projectiles that are already travelling elsewhere.
    int WarPressure(int campaign,int target)=>world.ActiveDuels.Count(v=>v.CampaignId==campaign&&
        v.Live!=null&&v.Unit is {Out:false}&&v.Second==target);
    string CombatOutcome(Duel d){
        if(d.Unit!=null&&!d.Stayed){
            if(d.Chase!=null)return d.Ongoing?"追逃中":d.Fallen!=0?"被追杀身亡":d.Winner==0?"追击中止":"已脱身";
            if(d.Unit.Fleeing)return d.Ongoing?"败退中":"负伤撤离";
            if(d.Unit.Escaped)return "遁地脱身";
            if(d.Unit.Disengaged)return "已脱身";
        }
        return d.Verdict;
    }
    string WarIntent(Duel d){
        if(d.Chase!=null)return d.Ongoing?PursuitRole(d,d.First):CombatOutcome(d);
        if(d.Unit is not {} u||d.Live==null)return CombatOutcome(d);
        if(u.Fleeing)return world.Campaigns.Find(c=>c.Id==d.CampaignId) is {} war&&
            (u.Red?war.AlarmA:war.AlarmB) is {Pending:true} alarm&&alarm.Messenger==d.First?
            "撤离，向"+Short(world.Who(alarm.Recipient),5)+"求援":u.Loss>=1?"重创撤离":"负伤败退";
        if(u.Disengaged)return "已脱身";
        if(u.Out)return u.Escaped?"遁地脱身":"已败退";
        if(d.Live.A.Withdrawing)return "撤离中";
        if(u.Support!=0)return "支援 "+Short(world.Who(u.Support),6);
        return (u.Order>0?"转攻 ":"进攻 ")+Short(d.Opponent,6);
    }
    static string WarHeading(Duel d)=>d.Chase!=null?d.Opponent+"   追击   "+d.Challenger:
        d.Ongoing&&d.Live!=null&&d.Unit?.Out==false?d.Challenger+"   →   "+d.Opponent:
        d.Challenger+"  ·  "+(d.Unit!.Red?"攻方":"守方")+(d.Unit.Loss>0?$"  失血 {d.Unit.Loss*100:0.#}%":"  未伤");
    string WarOrdersNote(Duel d){
        if(d.Live is not {} live||d.Unit is not {} u)return d.Result;
        if(u.Fleeing)return d.Challenger+"负伤退走，已脱离正面交锋。";
        if(u.Disengaged)return d.Challenger+"已脱离战圈，其余修士仍在交手。";
        if(!u.Out&&live.A.Withdrawing)return d.Challenger+"正在撤离，仍可能被追上。";
        if(u.Out)return d.Challenger+(u.Escaped?"已遁地脱身":"已负伤败退")+"，其余修士仍在交手。";
        string intent=u.Order==0?"自主应战":"遵令"+(u.Support>0?"支援":"转攻")+world.Who(u.Order);
        string s=d.Challenger+"   ·   "+intent;
        if(u.Order!=d.Second)s+="    /    当前对手 "+d.Opponent;
        if(live.A.Cast is {Resolved:0,AimedAt:>0} shot&&shot.AimedAt!=d.Second)
            s+="    /    "+shot.Blow.Move+"仍瞄向"+world.Who(shot.AimedAt)+"原先的位置";
        else if(u.Order==0&&u.Support>0)s+="    /    正在支援"+world.Who(u.Support);
        return s;
    }
    void WarButtons(Duel d){
        Btn(187,763,136,44,"地图观战",()=>WatchOnMap(d),1);
        Btn(334,763,108,44,"推进一步",()=>AdvanceFight(d,true));
        Btn(454,763,124,44,d.Chase==null?"下次交锋":"至追击结束",()=>AdvanceFight(d,false));
        if(d.Unit is {Out:false}&&d.Live!=null)Btn(590,763,143,44,warOrders?"返回概况":"转火与支援",()=>{
            warOrders=!warOrders;warOrderPage=0;
        },4);
        else Btn(590,763,143,44,"参战修士",()=>{OpenCampaign(d.CampaignId);SwitchWarRoll(true);},4);
        Btn(746,763,132,44,"实时观战 1×",()=>WatchOnMap(d,true),1);
        Btn(891,763,144,44,"全军鸣金",()=>ConfirmTruce(d),2);
    }
    void WarOrders(Duel d){
        // A battle elsewhere in the same campaign has separate movement, orders and missiles.
        var active=world.ActiveDuels.Where(v=>v.CampaignId==d.CampaignId&&v.Site==d.Site&&v.Unit is {Out:false}&&v.Live!=null).ToList();
        var allies=active.Where(v=>v.Unit!.Red==d.Unit!.Red).ToList();
        var enemies=active.Where(v=>v.Unit!.Red!=d.Unit!.Red).ToList();
        const int per=6;
        int pages=Math.Max(1,(Math.Max(allies.Count,enemies.Count)+per-1)/per);
        warOrderPage=Math.Clamp(warOrderPage,0,pages-1);
        void Order(int id){
            var p=world.Get(d.First);
            if(p==null||!world.OrderWar(p,id)){Notice("该目标已离场，无法下令");return;}
            // The simulation publishes a fresh point of view. Do not retain an obsolete
            // target for the next tick, and do not change the map's current selection.
            duelDetail=p.Encounter;
        }
        void Side(int x,List<Duel> team,bool friendly){
            T(x,517,friendly?"支援同门":"转攻敌人",19,ink,113,0,true);
            T(x+103,517,friendly?"点本人可恢复自主应战":"同攻一人可集火",15,mute,219);
            int n=0;
            foreach(var v in team.Skip(warOrderPage*per).Take(per)){
                int a=x+n%2*264,y=530+n/2*53;
                bool self=v.First==d.First;
                bool chosen=v.First==d.Unit!.Order||self&&d.Unit.Order==0;
                bool hot=Hit(a,y,256,47,()=>Order(self?0:v.First));
                Fill(a,y,256,47,chosen?jade:hot?celadon:new Color("f7f2e3"));
                Border(a,y,256,47,chosen?jade:hot?jade:line);
                T(a+10,y+22,Short(v.Challenger,6),18,chosen?white:ink,108,0,true);
                int attackers=WarPressure(d.CampaignId,v.First);
                string note=self?chosen?"自主应战":"点此恢复自主":attackers>1?"遭 "+attackers+" 人围攻":chosen?friendly?"支援中":"已指定":"";
                T(a+243,y+22,note,15,chosen?gold:self?mute:attackers>1?red:jade,124,2);
                Bar(a+11,y+31,234,(float)(1-v.Reply.Loss),chosen?gold:v.Reply.Loss>.65?red:jade);
                n++;
            }
        }
        Side(185,allies,true);Side(733,enemies,false);
        if(warOrderPage>0)Btn(517,489,70,36,"上一页",()=>warOrderPage--);
        if(pages>1)T(606,516,$"{warOrderPage+1}/{pages}",15,ink,39,1);
        if(warOrderPage+1<pages)Btn(632,489,70,36,"下一页",()=>warOrderPage++);
        T(187,719,WarOrdersNote(d),16,jade,868);
        Btn(1099,694,155,38,"恢复自主应战",()=>Order(0));
    }

    void WarChart(Duel d){
        // Project bodies and attack radii exactly as on the map, with the vertical
        // axis foreshortened. Only draw threats to the selected fighter or ward.
        var row=world.ActiveDuels.Where(v=>v.CampaignId==d.CampaignId&&v.RaidLeader==d.RaidLeader&&v.Site==d.Site&&v.Live!=null&&v.Unit!=null).ToList();
        static V Point(double x,double y)=>new((float)x,(float)y);
        static V Foot(Duel f)=>Point(f.Live!.A.X,f.Live.A.Y);
        var field=new Rect2(Foot(d),V.Zero);
        bool Relevant(Duel v,SkillCast s)=>v.First==d.First||s.AimedAt==d.First||d.Unit!.Support>0&&s.AimedAt==d.Unit.Support;
        foreach(var v in row){
            field=field.Expand(Foot(v));
            if(v.Live!.A.Cast is {Resolved:0} s&&Relevant(v,s)){
                var aim=Point(s.AimX,s.AimY);var radius=new V(1,.6f)*(float)s.Radius;
                field=field.Expand(aim+radius).Expand(aim-radius).Expand(Point(s.FromX,s.FromY));
            }
        }
        float scale=Math.Min(306/Math.Max(85,field.Size.X),115/Math.Max(50,field.Size.Y));
        V At(V p)=>new V(720,380)+(p-field.GetCenter())*scale;
        var grid=line;
        var friendly=d.Unit!.Red?arenaCoral:arenaMint;
        var hostile=d.Unit.Red?arenaMint:arenaCoral;
        for(int x=554;x<=886;x+=33)DrawLine(new(x,312),new(x,449),grid,1);
        for(int y=312;y<=449;y+=22)Line(554,y,332,grid);
        foreach(var v in row){
            if(v.Live!.A.Cast is not {Resolved:0} shot||!Relevant(v,shot))continue;
            V from=At(shot.Kind==CastKind.Melee?Foot(v):Point(shot.X,shot.Y));
            V to=At(Point(shot.AimX,shot.AimY));
            Color hue=v.First==d.First?ochre:hostile;
            if(from.DistanceTo(to)>2)DrawDashedLine(from,to,new Color(hue,.83f),1.5f,4,true);
            if(shot.Kind==CastKind.Bolt&&world.Tick>=shot.Release)DrawCircle(from,3,ink);
            if(shot.Kind==CastKind.Ground){
                DrawSetTransform(to,0,new V(1,.6f));
                DrawCircle(V.Zero,(float)shot.Radius*scale,new Color(hue,.15f));
                DrawArc(V.Zero,(float)shot.Radius*scale,0,Mathf.Tau,32,hue,1.25f,true);
                DrawSetTransformMatrix(Transform2D.Identity);
            }
            DrawLine(to-V.Right*4,to+V.Right*4,hue,1.5f);
            DrawLine(to-V.Up*4,to+V.Up*4,hue,1.5f);
        }
        int target=d.Second;
        if(d.Unit!.Support>0&&row.Find(v=>v.First==d.Unit.Support) is {} supported){
            var ally=At(Foot(supported));
            if(ally.DistanceTo(At(Foot(d)))>1)DrawLine(At(Foot(d)),ally,friendly,1.5f,true);
            DrawArc(ally,9,0,Mathf.Tau,30,friendly,1.5f,true);
        }
        foreach(var v in row.OrderBy(v=>v.First==d.First?2:v.First==target?1:0)){
            var pos=At(Foot(v));
            var color=v.Unit!.Red==d.Unit.Red?friendly:hostile;
            DrawCircle(pos,6,page);
            DrawCircle(pos,4.5f,v.Unit.Out?mute:color);
            if(v.First==d.First)DrawArc(pos,9,0,Mathf.Tau,32,ochre,2,true);
            else if(v.First==target)Border(pos.X-8,pos.Y-8,16,16,ink,1.5f);
        }
        int own=row.Count(v=>v.Unit!.Red==d.Unit.Red&&!v.Unit.Out);
        int other=row.Count(v=>v.Unit!.Red!=d.Unit.Red&&!v.Unit.Out);
        T(554,298,$"此地交锋   {own} 对 {other}",17,ochre);
        T(555,471,"○ 本人",14,ochre);
        T(660,471,"● 同门",14,friendly,78,1);
        T(758,471,"● 敌方",14,hostile,78,1);
        T(886,471,"□ 目标",14,ink,78,2);
    }
}
