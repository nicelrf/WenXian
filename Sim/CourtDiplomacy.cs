namespace WenXian.Sim;

public sealed partial class World {
    const string OldGrudge="旧怨未解";
    public static string TreatyGrade(int trust)=>trust switch{
        <=-60=>"势同水火",<=-20=>"心存芥蒂",<20=>"礼尚往来",<60=>"肝胆相照",_=>"休戚与共"
    };
    bool CanReopen(Border? r)=>r is {War:false,Allied:false,GrudgeSpent:false,Disputes:>=2,Trust:< -35}&&
        r.PeaceUntil<=Tick&&I("grudgeWar")>0&&I("warWill")>0;

    // Only a fresh incident resets the clock. A declaration, including a
    // retaliatory one, is not evidence that another dispute has occurred.
    void EaseDisputes(){
        long period=Year*I("grudgeYears");
        foreach(var r in Borders){
            if(r.Disputes==0||Tick-r.LastDispute<period)continue;
            long count=Math.Min(r.Disputes,(Tick-r.LastDispute)/period);
            r.LastDispute+=count*period;
            r.Disputes-=(int)count;
            var a=Sects[r.A];var b=Sects[r.B];
            CourtEvent(a,$"{a.Name}与{b.Name}久无新争，淡忘旧怨{count}桩，尚余{r.Disputes}桩",other:b);
        }
    }
    // A personal encounter changes standing, never the deadline for a border
    // review. A rescue is thanked once per pair in five years, in either direction.
    void CourtEncounter(Actor p,Actor q,string reason,int amount,bool rescue=false){
        if(!Wild||MemberOf(p) is not {} a||MemberOf(q) is not {} b||a==b||Area[a.Site]!=Area[b.Site]||AtWar(a,b))return;
        var edge=Relations(a.Site,b.Site);
        if(rescue){
            if(edge.ThanksAfter>Tick)return;
            edge.ThanksAfter=Tick+5*Year;
        }
        string change=ChangeStanding(edge,reason,amount);
        RememberEvent(p.Site,$"{a.Name}与{b.Name} · {change}","两宗",p.Id,a.Id,b.Id,q.Id);
    }
    void SuccessionTies(Sect s,Actor head){
        foreach(var peer in Sects.Values){
            if(peer==s||Get(peer.Leader) is not {} other||!KnownGuest(head,other)||
                !CanMessage(head,other.Site)||!CanMessage(other,head.Site))continue;
            static bool Blood(Actor p,Actor q)=>p.Ties?.Cases?.Any(d=>d.Active&&d.Cause==Offense.Blood&&d.Target==q.Id)==true;
            if(Blood(head,other)||Blood(other,head))
                CourtEncounter(head,other,$"新任宗主{head.Name}与{other.Name}互通名帖，旧日血仇未消",-12);
            else if(IsCloseFriend(head,other.Id))
                CourtEncounter(head,other,$"新任宗主{head.Name}与挚友{other.Name}互通名帖",6);
        }
    }
    void DeclineInvite(Sect from,Sect to,Sect declined){
        var r=Relations(from.Site,to.Site);
        r.InviteAfter=Tick+5*Year;
        string result=declined==to?ChangeStanding(r,$"{to.Name}婉拒盟约，五年后可再邀",-4):
            r.Event=$"盟主{declined.Name}未允入盟，五年后可再邀";
        CourtEvent(from,$"{from.Name}与{to.Name}议盟，{result}",declined.Leader,to,
            others:declined==to?null:[declined.Id]);
    }

    // Only one common friend speaks for a given proposal. Prefer the strongest
    // weaker tie and use the permanent court ID to break ties.
    int MediationBond(Sect mediator,Actor envoy,Sect party,Actor chief){
        int rapport=Math.Min(Regard(chief,envoy.Id),Regard(envoy,chief.Id));
        return Math.Max(Treaty(mediator,party)?.Trust??0,rapport);
    }
    public Sect? Mediator(Sect a,Sect b){
        if(Get(a.Leader) is not {} left||Get(b.Leader) is not {} right||Area[a.Site]!=Area[b.Site])return null;
        Sect? choice=null;int best=0;
        foreach(var other in Sects.Values){
            if(other==a||other==b||other.Declining||Area[other.Site]!=Area[a.Site]||WarOf(other)!=null||
               Get(other.Leader) is not {} envoy||envoy.End<=Tick||IsPossessed(envoy)||envoy.Encounter!=null)continue;
            int one=MediationBond(other,envoy,a,left),two=MediationBond(other,envoy,b,right);
            int common=Math.Min(one,two);
            if(common<5||Math.Max(one,two)<20||common<best||common==best&&choice!=null&&choice.Id<other.Id||
               !CanMessage(envoy,left.Site)||!CanMessage(envoy,right.Site))continue;
            choice=other;best=common;
        }
        return choice;
    }
    bool Mediate(Sect a,Sect b,string reason){
        if(Mediator(a,b) is not {} middle)return false;
        var envoy=Get(middle.Leader)!;
        var edge=Relations(a.Site,b.Site);
        bool Accepts(Sect home,Sect other){
            var chief=Get(home.Leader)!;
            double bond=MediationBond(middle,envoy,home,chief);
            double odds=50+bond*.65+Opinion(home,chief,other,Policy.Peace)*.8+
                edge.Trust*.22-Math.Min(20,edge.Disputes*3);
            return Chance(Math.Clamp(odds,5,100));
        }
        string dispute=reason==OldGrudge?"旧怨":reason;
        string opening=$"{a.Name}与{b.Name}因{dispute}将起战事，{middle.Name}宗主{envoy.Name}传讯劝和";
        Sect? refusal=!Accepts(a,b)?a:!Accepts(b,a)?b:null;
        if(refusal!=null){
            CourtEvent(a,$"{opening}，{refusal.Name}未接受劝和",envoy.Id,b,others:[middle.Id]);
            LifeEvent(envoy,Deed.Membership,$"传讯调停{a.Name}与{b.Name}的{dispute}，{refusal.Name}未接受劝和",
                $"话已递到，{refusal.Name}仍不肯罢手。这一趟劝和未成。",refusal.Leader);
            if(Get(refusal.Leader) is {} chief)
                LifeEvent(chief,Deed.Membership,$"收到{envoy.Name}劝和的传讯，决定暂不接受调停",
                    "已经听过劝和的话。眼下这场争执还不能就此放下。",envoy.Id);
            return false;
        }
        CancelPair(a,b);
        a.Claims.ExceptWith(b.Land);b.Claims.ExceptWith(a.Land);
        edge.Disputes=0;
        edge.PeaceUntil=edge.Next=Tick+Year*I("warTruce");
        string result=ChangeStanding(edge,$"双方维持原界，休兵{I("warTruce")}年",20);
        edge.Event=$"经{middle.Name}调停，"+edge.Event;
        CourtEvent(a,$"{opening}。{result}",envoy.Id,b,"调停",[middle.Id]);
        LifeEvent(envoy,Deed.Membership,$"传讯化解{a.Name}与{b.Name}因{dispute}而起的争端，促成双方维持原界",
            "两边都肯退一步，这场仗总算没有打起来。",a.Leader,companions:[b.Leader]);
        foreach(var side in new[]{a,b})if(Get(side.Leader) is {} chief){
            var other=side==a?b:a;
            LifeEvent(chief,Deed.Membership,$"应{envoy.Name}劝和，与{other.Name}约定维持原界，休兵{I("warTruce")}年",
                $"既已答应{envoy.Name}，这段停战的日子得用来料理本门的事。",envoy.Id,companions:[other.Leader]);
        }
        return true;
    }
}
