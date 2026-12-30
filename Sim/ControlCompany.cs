using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    bool RestingForLetter(Actor p,Work kind)=>IsPossessed(p)&&!Solitary(p)&&OpenShop(p)&&
        p.End>Tick&&!p.Mind.Interrupted&&!InCampaign(p)&&CoolUntil(p,kind)<=Tick&&RetryAfter(p,kind)<=Tick;
    string ControlReady(Actor p,Work kind){
        if(p.Child||p.End<=Tick)return "须本人已成年且在世";
        if(ControlBlock() is {Length:>0} reason)return reason;
        if(InCampaign(p))return "出征在即，暂不能另约";
        if(!Free(p)||p.TalkWith!=0||p.Mind.Interrupted||Solitary(p))return "须停下交谈、平复心魔并得闲";
        long due=Math.Max(CoolUntil(p,kind),RetryAfter(p,kind));
        return due>Tick?"须再等"+MonthsLeft(due,Tick):"";
    }
    bool KnownGuest(Actor p,Actor q)=>Protects(p,q)||p.Links.ContainsKey(q.Id)||
        Area[p.Site]==Area[q.Site]&&Within(p,q,1);
    public string ControlOuting(OutingKind kind,IReadOnlyList<Actor> guests,Actor? mark=null,int landing=-1,string? gift=null){
        if(Get(PossessedId) is not {} p)return "尚未附身";
        if(kind==OutingKind.Market&&!FairsEnabled)return "集市已关闭，请按 F4 打开交易行";
        if(!Wild)return "须有可行走的山野地图";
        if(ControlReady(p,Invite) is {Length:>0} busy)return busy;
        if(!ReadyForOuting(p))return "有差事、货物或急信在身，不能远游";
        if(guests.Count<1||guests.Count>=I("outingSize"))return "请选一至"+(I("outingSize")-1)+"名同行者";
        if(kind is OutingKind.Gift or OutingKind.Sect&&guests.Count!=1)return "这次只能邀请一人";
        var o=new Outing{Kind=kind,Leader=p.Id,Origin=p.Site,Destination=p.Site};
        switch(kind){
            case OutingKind.Mountain:
                if(!ConfigureMountainOuting(p,o,landing))return "须在人界有可步行抵达的界门，且没有随行幼童";
                break;
            case OutingKind.Ramble:
                if(NearbyWalk(Maps[Area[p.Site]],Cell(p.Site),Math.Min(8,I("radius")))<0)return "附近无合适的游山路线";
                break;
            case OutingKind.Market:
                var fair=Fairs.Where(x=>x.Open&&x.Informed.Contains(p.Id)&&x.Site!=p.Site&&SameLand(p.Site,x.Site)&&Next(p,x.Site)>=0)
                    .MinBy(x=>Distance(p.Site,x.Site));
                if(fair==null)return "还没听说同陆别处有开张的集市";
                o.Subject=fair.Host;o.Destination=fair.Site;o.MarketOpens=fair.Opens;
                break;
            case OutingKind.Treasure:
                if(CoolUntil(p,Explore)>Tick||RetryAfter(p,Explore)>Tick)return "探遗后还需休整";
                if(FindOutingTreasure(p) is not {} loot||!SameLand(p.Site,loot.Site))return "感知范围内没有同陆可取的遗物";
                o.Subject=loot.Owner;o.Destination=loot.Site;
                break;
            case OutingKind.Gift:
                if(string.IsNullOrEmpty(gift)||GiftFor(p,guests[0],gift)==null)return "所选礼物已不可送，或对方用不上";
                o.Gift=gift;o.SelectedGift=true;
                break;
            case OutingKind.Sect:
                if(MemberOf(p) is not {} sect||!CanOfferSect(p,guests[0])||
                    sect.Site!=p.Site&&!SameLand(p.Site,sect.Site))return "须是本宗门人，并能引荐这位散修到山门";
                o.Subject=sect.Id;o.Destination=sect.Site;
                break;
            case OutingKind.Raid:
                if(C("plunder")<=0||p.DuelReady>Tick||!Armed(p)||IndoorAt(p)!=null)return "须允许争财、备好招式且在室外";
                if(mark==null||Get(mark.Id)!=mark||!RaidMark(mark)||!RaidSight(p,mark)||!Armed(mark)||
                    mark.Site!=p.Site&&!SameLand(p.Site,mark.Site))return "须先选定同陆、视野内可交手的宝主";
                if(ProtectedFrom(p,mark))return "不可合谋劫掠亲友或同门";
                if(CovetedPrize(p,mark) is not {} prize)return "没有看中可用的公开宝物";
                if(RaidStrength(p)>=RaidStrength(mark))return "本人并不弱于宝主，无需纠集帮手";
                if((long)Math.Min(I("ransom"),mark.Available)+p.Available<guests.Count)return "不足以支付帮手每人一枚灵石";
                o.Subject=mark.Id;o.Destination=mark.Site;o.Prize=prize;
                break;
            default:return "请选择游山、取遗物或协力夺宝";
        }
        foreach(var q in guests){
            if(Get(q.Id)!=q||q==p||q.Child||o.Asked.Contains(q.Id))return "同行者须为不同的成年修士";
            if(!KnownGuest(p,q)&&!(kind==OutingKind.Raid&&RaidSight(p,q)&&(HasBehaviorNature(q,"贪婪")||HasBehaviorNature(q,"邪恶")||HasBehaviorNature(q,"残暴"))))
                return "尚不认识"+q.Name+"，先走近结交";
            if(!CanAsk(p,q)||InCampaign(q)||o.Asked.Any(id=>Shuns(q,id)||Shuns(Get(id)!,q.Id)))
                return q.Name+"暂不便同行，请查看路程、传讯范围与交情";
            if(kind==OutingKind.Treasure&&!Receptive(q,Explore))return q.Name+"无意探遗";
            if(kind==OutingKind.Mountain&&(q.Wards is {Count:>0}||!SameLand(q.Site,o.Origin)))
                return q.Name+"不能到这座人界门集合";
            if(kind==OutingKind.Raid&&!RaidAlly(p,q,mark!,o.Prize!))return q.Name+"不愿或不能参与这场争夺";
            o.Asked.Add(q.Id);
        }
        if(kind==OutingKind.Raid&&RaidStrength(p)+guests.Sum(RaidStrength)<RaidStrength(mark!))return "合力仍难敌宝主，请多邀帮手";
        SendOuting(p,o,new MindFrame{Choice=Invite,Guided=true});
        if(p.Party!=o)return "未能结伴";
        Control!.Order=o.Title;
        return "";
    }

    // The sender's ordinary deadline carries the invitation. Once it arrives,
    // the player has the existing grace period to answer; no second scheduler.
    bool HoldReply(Actor sender,Actor player,Invitation m){
        if(Control!.AwaitReply>0||player.Moving||!Free(player)||Solitary(player)||InCampaign(player))return false;
        long until=Math.Min(Math.Min(sender.End,player.End)-1,Tick+Math.Max(1,I("messageGrace")*Month));
        if(until<=Tick)return false;
        Control.AwaitReply=until;
        sender.Invitation=player.Incoming=m with{Reply=until};
        sender.Until=until;
        FactOf(player,Deed.Petition,sender.Name+(m.Purpose==Summon?"传讯相召":"邀我同探遗迹"),sender.Id,m.Art,personal:true);
        return true;
    }
    public string ControlAnswer(Actor sender,bool agree=true){
        if(Get(PossessedId) is not {} p||p.Child||sender==p||Get(sender.Id)!=sender)return "请先附身成年修士";
        if(sender.Party is {Stage:OutingStage.Letters} o&&o.Leader==sender.Id&&o.PendingGuest==p.Id){
            if(agree&&(!CanAsk(sender,p)||o.Kind==OutingKind.Treasure&&!RestingForLetter(p,Explore)))
                return "行程或路况已有变化，暂不便应邀";
            if(agree&&o.Kind==OutingKind.Mountain&&(p.Wards is {Count:>0}||!SameLand(p.Site,o.Origin)))
                return "已无法到约好的人界门集合";
            if(agree&&o.Kind==OutingKind.Sect&&(MemberOf(sender)?.Id!=o.Subject||!CanOfferSect(sender,p)))
                return "当前已不符合引荐条件";
            if(agree&&o.Kind==OutingKind.Gift&&!MatchesOutingGift(sender,p,o))
                return "所约的礼物已不可送";
            GatherOuting(o,sender,agree);
            if(!agree)FactOf(p,Deed.Refusal,"婉拒"+sender.Name+o.Title+"的邀请",sender.Id,personal:true);
            return agree&&p.Party!=o?"同行已中止":"";
        }
        if(p.Incoming is not {Depart:0} m||m.Guest!=sender.Id||sender.Invitation!=m||Control!.AwaitReply<=Tick)
            return "尚未收到此人的召唤或探遗邀约";
        if(!agree){
            StopJoint(sender,m,p.Name+"婉拒此次相约");
            FactOf(p,Deed.Refusal,"婉拒"+sender.Name+"的邀约",sender.Id,personal:true);
            return "";
        }
        if(Solitary(p)||!Free(p)||p.Alert!=null||InCampaign(p)||p.Mind.Interrupted||p.End<=Tick||Shuns(p,sender.Id)||
           sender.End<=Tick||!CanMessage(sender,p.Site)||CoolUntil(p,Keep)>Tick||RetryAfter(p,Keep)>Tick)
            return "眼下不便赴约";
        if(m.Purpose==Invite&&(CoolUntil(p,Explore)>Tick||RetryAfter(p,Explore)>Tick))return "探遗后还需休整";
        if(p.Site!=m.Site&&Next(p,m.Site)<0)return "赴约的去路已断";
        sender.Invitation=p.Incoming=m=m with{Reply=Tick};
        Control.AwaitReply=0;Control.KeepRelic=false;
        AnswerJoint(sender,m,true);
        if(p.Plan is not {Depart:>0})return "对方行程有变，未能成行";
        Control.Order="应约";
        return "";
    }
    public string ControlJoint(Actor other,bool explore=false,bool share=true){
        if(Get(PossessedId) is not {} p)return "尚未附身";
        Work kind=explore?Invite:Summon;
        if(ControlReady(p,kind) is {Length:>0} busy)return busy;
        if(Get(other.Id)!=other||other==p||other.Child||other.End<=Tick||InCampaign(other))return "须指定另一位已成年且未出征的修士";
        var frame=new MindFrame{Choice=kind,Guided=true};
        if(explore){
            if(!KnownGuest(p,other)||!ReadyForOuting(p))return "须与熟识的同道相约，自己没有差事在身";
            if(CoolUntil(p,Explore)>Tick||RetryAfter(p,Explore)>Tick)return "探遗后还需休整";
            var law=shrines.Where(l=>l.Shrine!=p.Site&&l.RuinOpen&&CanStudy(p,l)&&Next(p,l.Shrine)>=0&&
                ExpeditionCandidate(p,other,l.Shrine)).MinBy(l=>Distance(p.Site,l.Shrine));
            if(law==null)return "没有可同往的遗法线索，或对方不便探遗";
            frame.Ruin=law.Shrine;frame.Relic=law.Id;frame.Companion=other.Id;
        }else{
            if(other.Teacher!=p.Id||!p.Pupils.Contains(other.Id))return "只能召回自己的弟子";
            if(other.Site==p.Site&&!other.Moving)return "弟子就在身旁，可直接授业";
            if(!CanCall(p,other))return "弟子正忙，或传讯与归路受阻";
            frame.Disciple=other.Id;
        }
        StartJoint(p,frame,kind,explore?(share?Terms.Together:Terms.Separate):null);
        if(p.Invitation==null)return "未能发出邀请";
        Control!.KeepRelic=explore&&!share;
        Control.Order=explore?"共探遗法":"召徒";
        return "";
    }
    string ControlDivision(Actor other,Work choice){
        if(Get(PossessedId) is not {} p||p.Plan is not {Purpose:Invite} note||
            other.Plan!=note||p.Child||other.Child)return "须先与此人相约共探遗法";
        if(p.Incoming==note&&note.Depart==0)return "先决定是否应约";
        Control!.KeepRelic=choice==Hoard;
        return "";
    }
    public Dispute? ControlDispute(Actor p,Actor other)=>p.Ties?.Cases?.FirstOrDefault(d=>
        d.Target==other.Id&&d.Active&&!d.Travelling&&d.Cause!=Offense.Blood);
    string ControlPeace(Actor other){
        var p=Get(PossessedId)!;
        if(ControlReady(p,Reconcile) is {Length:>0} busy)return busy;
        if(ControlDispute(p,other) is not {} d)return "没有可化解的旧怨，血仇另议";
        if(d.Next>Tick)return "未到再议此事的时日";
        ResolveDispute(p,d,Reconcile);
        return "";
    }
    void CancelControlTrip(Actor p){
        if(p.Party!=null)LeaveOuting(p);
        if(p.Plan is {} m)BreakPromise(m,p,"辞别同道，行程中止");
        if(p.Act==Aid&&p.Moving){
            if(Get(p.VisitWho) is {} patient&&patient.Mind.Rescuer==p.Id)Dismiss(patient,false);
            foreach(var d in ActiveDuels)d.Relief?.Coming.Remove(p.Id);
            p.VisitWho=0;
        }
    }
}
