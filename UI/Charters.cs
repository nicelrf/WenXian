using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    bool showSiege,showWings;
    void CharterPanel(Sect s){
        var host=world.PatronOf(s);
        var war=world.WarOf(s);
        int Damage(Hall kind)=>s.Buildings.Find(b=>b.Kind==kind)?.WarDamage??0;
        ArchiveNight(432,267,879,138);
        if(s.Charter is {} oath&&host!=null){
            T(454,301,(oath.Surrender?"战降":"立约")+"　受 "+host.Name+" 庇护    ·    "+Date(oath.Signed)+" 起",21,jade,678,0,true);
            T(454,337,$"岁贡余款 {oath.Rate}%　累计 {oath.Total:N0} 灵石　已出援 {oath.Defenses} 次　未援 {oath.Failed} 次　获修缮款 {oath.Relief:N0}",17,mute,835);
            T(454,379,$"{oath.Account}　下期 {Date(oath.Next)} 预计 {world.TributeDue(s):N0} 灵石　"+(world.Tick>=oath.Review?"已可重议":Date(oath.Review)+" 重议"),16,mute,838);
            Btn(1156,276,135,37,"查看庇护宗",()=>PickCourt(host.Id,5),5,16);
        }else{
            T(454,302,$"自主山门　·　庇护 {world.ClientsOf(s).Count()} 宗",23,jade,610,0,true);
            T(454,339,$"新约每年纳贡余款的 {world.I("courtsTribute")}%　立约 {world.I("courtsTerm")} 年后可重议　战时、宗主空缺或无余款免贡",17,mute,828);
            T(454,379,s.FreeUntil>world.Tick?Date(s.FreeUntil)+" 后可再归附":"受护宗不得主动出征、另收附庸。庇护宗受召后自行决定是否应援。",17,mute,830);
        }
        T(437,444,$"山门战损　大殿 {Damage(Hall.Main)}　库房 {Damage(Hall.Store)}　·　"+(war!=null?"战时暂停修缮":"平时每月最多修缮 "+world.I("courtsRepair")+" 点"),17,ink,682);
        if(war!=null)Btn(1163,417,138,37,"查看战事",()=>OpenWars(war.Id),2,16);
        var peers=world.Sects.Values.Where(t=>t!=s&&world.Area[t.Site]==world.Area[s.Site])
            .OrderByDescending(t=>t==host||t.Charter?.Patron==s.Id).ThenBy(t=>t.Id).ToArray();
        Pager(peers.Length,5,870,782);
        int y=471;
        foreach(var t in peers.Skip(index*5).Take(5)){
            var client=t==host?s:t.Charter?.Patron==s.Id?t:null;
            Btn(438,y,187,38,t.Name+" · "+t.Id,()=>PickCourt(t.Id,5),0,16);
            if(client!=null){
                T(644,y+26,(client==s?"庇护宗　累计收贡 ":"附庸　累计纳贡 ")+client.Charter!.Total.ToString("N0")+" 灵石",17,jade,335);
                var protector=client==s?t:s;
                if(world.WarOf(client) is {} battle&&world.AidBlock(protector,battle)=="")
                    Btn(988,y,151,38,"出兵护山",()=>ForceAid(protector,battle),1,17);
                if(war==null&&world.WarOf(t)==null)
                    Btn(1156,y,147,38,client==s?"脱离庇护":"准予独立",()=>Ask("解除护宗契约，"+client.Name+"重新自立，双方休兵。是否确认？",()=>{
                        if(world.FreeCourt(client))Notice(client.Name+"重获独立");
                    }),2,16);
                else T(1300,y+26,"战事未决",16,mute,153,2);
            }else{
                string join=world.CharterBlock(s,t),accept=world.CharterBlock(t,s);
                string note=t.Charter!=null?"受"+world.PatronOf(t)!.Name+"庇护":host!=null?"本宗已有护宗契约":join!=""&&accept!=""?join:
                    $"门人 {t.Roster.Count}　公库 {t.Stones:N0} 灵石";
                T(644,y+26,note,16,mute,337);
                void Sign(Sect child,Sect parent)=>Ask(child.Name+"归附"+parent.Name+"，每满一年按余款纳贡。订立契约？",()=>{
                    if(world.SignCharter(child,parent))Notice("护宗契约已立");
                    else Notice(world.CharterBlock(child,parent));
                });
                if(join=="")Btn(988,y,151,38,"归附该宗",()=>Sign(s,t),0,17);
                if(accept=="")Btn(1156,y,147,38,"收为附庸",()=>Sign(t,s),1,17);
            }
            Line(434,y+47,876,line);y+=59;
        }
        if(peers.Length==0)T(852,591,"同界暂无其他宗门",20,mute,770,1);
    }
    void SiegePanel(Campaign c){
        var a=world.CourtById(c.Attacker)!;var b=world.CourtById(c.Defender)!;
        T(437,408,"攻方",18,red,90,0,true);
        foreach(var order in Enum.GetValues<AssaultPlan>()){
            if(order==AssaultPlan.Submit&&c.HallTarget<0)continue;
            Btn(508+126*(int)order,381,116,39,World.AttackOrder(order),()=>world.DirectSiege(c,order,c.Guard),c.Assault==order?2:0,16);
        }
        T(902,408,"守方",18,jade,90,0,true);
        foreach(var order in Enum.GetValues<GuardPlan>())
            Btn(975+133*(int)order,381,123,39,World.DefenseOrder(order),()=>world.DirectSiege(c,c.Assault,order),c.Guard==order?1:0,16);
        T(437,456,$"占领 {c.Hold} / {world.HoldRequired(c)} 刻　大殿受损 {c.HallLoss}　库房受损 {c.StoreLoss}　解围 {c.Relieved} 次　掩护撤离 {c.Rescues} 次",17,ink,701);
        if(world.CharterBlock(b,a,c)=="")Btn(1147,430,155,37,"命守方请降",()=>Ask("守方归附主攻宗，停止进攻，保留公库，战损不退。确认受降？",()=>{
            if(world.OrderSurrender(c))OpenWars(c.Id);
        }),2,16);
        T(437,494,c.Assault==AssaultPlan.Submit?"招降减轻战损。占领后双方同意才立约免掠，否则仍按原规掠库。":
            "各宗独立出兵。合围时从两翼绕行，守军可回撤据点，来援可打断占领。",16,mute,853);
        Line(434,510,873,line);
        var peers=world.Sects.Values.Where(t=>t!=a&&t!=b&&world.Area[t.Site]==world.Area[c.Site])
            .OrderByDescending(t=>c.Participates(t.Id)).ThenBy(t=>t.Id).ToArray();
        Pager(peers.Length,3,867,706);
        int y=529;
        foreach(var s in peers.Skip(index*3).Take(3)){
            Btn(438,y,192,39,s.Name+" · "+s.Id,()=>OpenDynasty(s.Id,5),0,16);
            if(c.Column(s.Id) is {} unit){
                bool redSide=c.Attacks(s.Id);
                T(653,y+27,(redSide?"协攻":unit.Protection?"护宗援军":"盟军")+$"　出动 {unit.Fighters.Count} 人　阵亡 {unit.Fallen} 人　缴获 {unit.Coins} 灵石、实物 {unit.Goods}",17,redSide?red:jade,642);
            }else{
                string block=world.WingBlock(s,c),aid=world.AidBlock(s,c);
                T(653,y+26,block!=""?block:"天道可命该宗合兵",16,mute,342);
                if(block=="")Btn(1000,y,143,39,"调兵协攻",()=>{
                    if(!world.SendWing(s,c))Notice("暂无可动身且能抵达的门人");
                },2,16);
                if(aid=="")Btn(1154,y,143,39,"援助守方",()=>ForceAid(s,c),1,16);
            }
            y+=54;
        }
        if(peers.Length==0)T(862,605,"同界暂无其他宗门",19,mute,700,1);
    }
}
