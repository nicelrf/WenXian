using Godot;
using WenXian.Sim;
using static WenXian.Sim.Lore;

namespace WenXian.Game;

public partial class Main {
    int giftTier;
    Actor? proposedEnvoy;
    static string GiftButton(Sect s,Sect peer)=>s.Gift?.To==peer.Id?"送礼在途":peer.Gift?.To==s.Id?"来礼在途":"宗门送礼";
    string proposedTravel="";
    void OpenSectGift(Sect s,Sect peer){
        if(sub==2)diplomaticPage=index;
        diplomaticPeer=peer.Id;giftTier=0;PickCourt(s.Id,6);
        // This page pauses the world. The command revalidates the candidate.
        (proposedEnvoy,proposedTravel)=s.Gift==null?world.PreviewGiftTrip(s,peer):(null,"");
    }
    void GiftOpinions(Sect s,Sect peer,SectGift parcel,bool receive,int y){
        var vote=world.GiftCouncil(s,peer,parcel,receive);
        T(447,y,receive?"受礼方":"赠礼方",18,jade,86,0,true);
        T(544,y,s.Name,18,ink,203);
        T(755,y,"宗主  "+world.Who(s.Leader),17,ink,170);
        string elders=vote.Yes+vote.No==0?"无长老参议":$"长老  {vote.Yes} 赞同   {vote.No} 反对";
        T(939,y,elders,16,mute,196);
        string result=s.Leader==0?"宗主待立":receive?vote.Agrees?"倾向收礼":"倾向辞礼":vote.Agrees?"愿意赠礼":"暂不愿赠";
        ArchiveTag(1168,y-22,127,result,vote.Agrees&&s.Leader!=0?jade:red);
    }
    void SectGiftPanel(Sect s,Sect peer){
        bool incoming=peer.Gift?.To==s.Id;
        var from=incoming?peer:s;var to=incoming?s:peer;
        var active=from.Gift?.To==to.Id?from.Gift:null;
        var gift=active??world.GiftQuote(from,to,giftTier);
        int trust=world.Treaty(s,peer)?.Trust??0;
        ArchiveNight(431,259,883,102);
        T(454,299,gift.SeeksPeace?"求 和":active==null?"备 礼":incoming?"来 礼":"出 使",23,jade,94,0,true);
        T(548,299,$"{from.Name}  ·  {from.Id}     赠     {to.Name}  ·  {to.Id}",20,ink,576);
        Btn(1153,275,139,39,"两宗往来",()=>PickCourt(s.Id,4),5,17);
        string effect=gift.SeeksPeace?"收礼可化解一桩旧怨    ·    ":"";
        T(455,340,$"亲善  {trust}    ·    收下后为  {Math.Min(100,trust+gift.Gain)}    ·    {effect}收礼或辞谢后，双方相隔 {gift.Years} 年可再赠。",16,mute,837);
        if(active!=null){GiftJourney(from,to,gift);return;}
        long budget=world.GiftBudget(s);
        ItemIcon("灵石",458,399,41);
        T(483,407,"公库出资",22,jade,136,0,true);
        T(1303,406,$"库藏  {s.Stones:N0}     ·     可用余款  {budget:N0}  灵石",19,ink,661,2);
        T(442,442,"已预留公库保底、营建费用、固定俸禄和欠俸。礼金出发时扣除，辞礼或行程中断则退回。",16,mute,864);
        for(int i=0;i<3;i++){
            int tier=i,x=437+i*294;
            var choice=world.GiftQuote(s,peer,i);
            bool on=i==giftTier;
            bool hover=Hit(x,462,281,87,()=>giftTier=tier);
            SoftBox(x,462,281,87,on?jade:hover?celadon:new Color(jade,.05f),18);
            T(x+22,498,choice.Title,22,on?white:ink,87,0,true);
            T(x+262,498,$"{choice.Amount:N0} 灵石",19,on?white:budget>=choice.Amount?ink:red,160,2);
            T(x+22,532,$"收礼后亲善  +{Math.Min(choice.Gain,100-trust)}",16,on?gold:jade,202);
            if(on)Rhombus(x+251,526,6,gold);
        }
        GiftOpinions(s,peer,gift,false,599);
        Line(441,621,859,line);
        GiftOpinions(peer,s,gift,true,659);
        T(442,702,"天道派使送礼可增进亲善。宗门自行送礼求和时，收礼方可接受和解。",16,mute,861);
        Line(441,725,859,line);
        string block=world.GiftBlock(s,peer,giftTier);
        if(block==""&&proposedEnvoy==null)block="本宗领地内暂无得闲的成年门人";
        if(block!=""){
            T(445,781,block,19,red,645);
            if(s.Gift is {} other&&world.CourtById(other.To) is {} target)
                Btn(1123,749,177,48,"查看本宗使者",()=>OpenSectGift(s,target),1,17);
            return;
        }
        var envoy=proposedEnvoy!;
        T(445,766,"使者   "+envoy.Name+"    ·    "+world.PositionInSect(envoy)+"    ·    "+proposedTravel,19,jade,631);
        T(445,798,$"使者启程后，公库剩余 {s.Stones-gift.Amount:N0} 枚灵石。使者须抵达对方库房才能交礼。",16,mute,624);
        Btn(1100,748,198,52,"派使送礼",()=>Ask(
            $"由{s.Name}公库出资 {gift.Amount} 灵石，派{envoy.Name}前往{peer.Name}送礼？若对方辞谢或行程中断，礼金退回本宗。",()=>{
                string issue=world.SendSectGift(s,peer,gift.Tier);
                if(issue!=""){Notice(issue);return;}
                PickCourt(s.Id,6);
            }),1,20);
    }
    void GiftJourney(Sect from,Sect to,SectGift gift){
        if(world.Get(gift.Envoy) is not {} p)return;
        T(442,410,$"{p.Name}携{gift.Title}登门",24,ink,509,0,true);
        Btn(1136,380,166,43,"跟随使者",()=>Select(p.Id,true),1,18);
        T(444,452,$"{Date(gift.Sent)}  启程     ·     {(gift.Mandate?"天道下令":"宗主议定")}     ·     已从公库支取 {gift.Amount:N0} 灵石",18,mute,854);
        double done=world.Progress(p);
        Bar(444,483,855,(float)done,jade);
        string vehicle=p.GiftFlight is {} loan?"公库借舟 #"+loan.Number+"  ·  ":"";
        T(445,525,$"{vehicle}{world.TravelLabel(p)}    ·    行程 {done:P0}",17,jade,390);
        T(1299,525,"前往 "+to.Name+" 库房     ·     预计尚需 "+World.MonthsLeft(p.Until,world.Tick),17,ink,501,2);
        Line(441,551,859,line);
        GiftOpinions(to,from,gift,true,599);
        T(443,652,"收礼安排",21,jade,180,0,true);
        T(1301,651,"可代受礼宗门下令，抵达时仍需两宗安好、库房完好。",16,mute,635,2);
        for(int i=0;i<3;i++){
            int answer=i==2?-1:i;
            string title=i==0?"由受礼方决定":i==1?"命其收礼":"命其辞礼";
            Btn(443+293*i,677,271,46,title,()=>world.AnswerSectGift(to,from,answer),gift.Answer==answer?1:0,18);
        }
        string note=gift.Answer==0?(world.PossessedId==to.Leader?"受礼宗主正被附身，登门时若仍未下令则辞礼。":"登门时由"+to.Name+"自行决定是否受礼。"):gift.Answer>0?
            $"天道已命{to.Name}收礼，登门后礼金拨入该宗公库。":$"天道已命{to.Name}辞礼，登门后礼金退回{from.Name}。";
        T(443,770,note,18,ink,856);
        T(443,803,"使者身故、离宗、被附身，或一方参战、迁址、失去大殿或库房，礼金退回。",16,mute,856);
    }
}
