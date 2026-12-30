using System.Text.Json.Serialization;
namespace WenXian.Sim;

// A sealed parcel belongs to one court throughout the journey. It never becomes
// personal currency, mining cargo, a trade offer or part of the envoy's estate.
public sealed record SectGift(int From,int To,int Envoy,int Destination,long Sent,int Tier,int Unit,int Credit,int Years,bool Mandate,int Answer=0) {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool SeeksPeace {get;init;}
    [JsonIgnore] public int Amount=>Unit<<Tier;
    [JsonIgnore] public int Gain=>Tier switch{0=>Credit,1=>(Credit*3+1)/2,_=>Credit*2};
    [JsonIgnore] public string Title=>Tier switch{0=>"薄礼",1=>"厚礼",_=>"重礼"};
}
public sealed partial class Sect {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public SectGift? Gift;
}
public sealed partial class Actor {
    [JsonIgnore] internal Sect? GiftFrom;
}
public readonly record struct GiftVote(int Head,int Yes,int No) {
    public bool Agrees=>Head>=0&&Head*Math.Max(1,Yes+No)+8*(Yes-No)>=0;
}
public sealed partial class World {
    public long GiftBudget(Sect s)=>Surplus(s);
    public SectGift GiftQuote(Sect s,Sect peer,int tier)=>new(s.Id,peer.Id,0,-1,Tick,tier,
        I("sectGiftValue"),I("sectGiftTrust"),I("sectGiftYears"),true);
    static bool HasGrievance(Border? edge)=>edge is {Allied:false,War:false}&&
        (edge.Disputes>0||edge.Trust< -35);
    double PeaceInclination(Actor p)=>BlendNature(Bent[p.Type,(int)Policy.Peace],PolicyBent(p,Policy.Peace));

    // Evaluate at most the chief and four incumbent elders. No army comparison,
    // random draws, personal bond creation or map address creation in previews.
    public GiftVote GiftCouncil(Sect home,Sect peer,SectGift parcel,bool receive){
        if(Get(home.Leader) is not {} head||head.End<=Tick||Get(peer.Leader)==null)return new(-100,0,0);
        var edge=Treaty(home,peer);
        int trust=edge?.Trust??0;
        double ties=trust*.38+(edge?.Allied==true?6:0)+(Bound(home,peer)?5:0)-Math.Min(15,(edge?.Disputes??0)*4d);
        // Hostility is itself a reason to make overtures. The other court
        // remains more wary, especially after repeated disputes.
        if(parcel.SeeksPeace)ties=receive?trust*.18-Math.Min(12,(edge?.Disputes??0)*3d):Math.Min(6,-trust*.06);
        double purse=receive?(Austerity(home)?9:0)+parcel.Tier*2:
            Math.Clamp(Math.Log2((GiftBudget(home)+1d)/parcel.Amount)*3-8,-12,11)+(Austerity(peer)?6:0)-parcel.Tier*2;
        int Voice(Actor p){
            var n=p.Temper;
            double nature=receive?.6*(n.Trust-50)+.4*(n.Social-50):.65*(n.Giving-50)+.35*(n.Social-50);
            double bent=BlendNature(Bent[p.Type,(int)(receive?Policy.Accept:Policy.Invite)]-8,nature*.55);
            if(parcel.SeeksPeace)bent=PeaceInclination(p)-8+nature*.18;
            double score=(receive?17:-3)+ties+purse+bent+.25*Regard(p,peer.Leader);
            return (int)Math.Round(score);
        }
        int yes=0,no=0;
        foreach(int id in home.Elders)if(id!=head.Id&&Get(id) is {} elder&&elder.End>Tick&&!IsPossessed(elder)){
            if(Voice(elder)>=0)yes++;else no++;
        }
        return new(Voice(head),yes,no);
    }
    void GiftDissent(Sect s,GiftVote vote){
        if(vote.No>=2&&vote.Yes==0)Overruled(CouncilSeats(s).Where(e=>!IsPossessed(e)).ToArray());
    }
    string GiftConditions(Sect s,Sect peer,int amount){
        var issue=TreatyBlock(s,peer);
        if(issue!="")return issue;
        if(s.Declining||peer.Declining||!s.Has(Hall.Store)||!peer.Has(Hall.Store))return "两宗须有大殿和库房";
        if(WarOf(s)!=null||WarOf(peer)!=null)return "一方有战事，暂缓送礼";
        if(peer.Stones>(1L<<50)-amount)return "对方公库已无余地";
        return "";
    }
    public string GiftBlock(Sect s,Sect peer,int tier){
        if(tier is <0 or >2)return "礼数不符";
        int amount=I("sectGiftValue")<<tier;
        string issue=GiftConditions(s,peer,amount);
        if(issue!="")return issue;
        if(s.Gift!=null)return "本宗已有使者在途";
        if(peer.Gift?.To==s.Id)return "对方已有使者来访";
        if(Treaty(s,peer) is {} edge&&edge.GiftAfter>Tick)return "两宗再赠须待 "+MonthsLeft(edge.GiftAfter,Tick);
        if(GiftBudget(s)<amount)return "预留保底、营建、固定俸禄和欠俸后，余款不足";
        return "";
    }
    public string SendSectGift(Sect s,Sect peer,int tier)=>DispatchGift(s,peer,tier,true);
    public bool AnswerSectGift(Sect recipient,Sect sender,int answer){
        if(!Exists(sender)||!Exists(recipient)||sender.Gift is not {} g||g.To!=recipient.Id||answer is < -1 or >1)return false;
        sender.Gift=g with{Answer=answer};
        return true;
    }
    string DispatchGift(Sect s,Sect peer,int tier,bool mandate){
        string issue=GiftBlock(s,peer,tier);
        if(issue!="")return issue;
        var quote=GiftQuote(s,peer,tier) with{Mandate=mandate,SeeksPeace=!mandate&&HasGrievance(Treaty(s,peer))};
        var vote=GiftCouncil(s,peer,quote,false);
        if(!mandate&&!vote.Agrees)return "宗主未允";
        var trip=PlanGiftTrip(s,peer);
        if(trip.Envoy is not {} p)return "本宗领地内暂无得闲的成年门人";
        int site=VaultSite(peer);
        if(site<0||p.Site==site)return "暂时无法前往对方库房";
        var gift=quote with{Envoy=p.Id,Destination=site};
        string purpose=gift.SeeksPeace?"送礼求和":"送礼";
        issue=BeginGiftTrip(s,trip,site,$"奉{s.Name}之命，携{gift.Amount}枚灵石前往{peer.Name}库房{purpose}（{trip.Travel}）");
        if(issue!="")return issue;
        p.Journey=1;p.Depth=0;p.Focus=site;
        Local[p.Site].Remove(p);
        p.GiftFrom=s;s.Gift=gift;
        s.Stones-=gift.Amount;
        PostVault(s,-gift.Amount,"送礼予"+peer.Name,p.Id);
        string origin=mandate?"天道命":"宗主议定，";
        string text=$"{origin}{s.Name}遣{p.Name}前往{peer.Name}";
        text+=gift.SeeksPeace?"送礼求和":"送礼";
        text+=$"，以{gift.Amount}枚灵石为{gift.Title}";
        if(trip.Mode!=Way.Field)text+="（"+trip.Travel+"）";
        CourtEvent(s,text,p.Id,peer,"送礼");
        FactOf(p,Deed.Membership,text,personal:true,tag:FactTag.Routine);
        if(s.Leader!=p.Id&&Get(s.Leader) is {} chief)FactOf(chief,Deed.Membership,text,p.Id,personal:true,tag:FactTag.Routine);
        if(!mandate)GiftDissent(s,vote);
        return "";
    }

    // Consider a single destination during the existing staggered annual
    // border visit. Reuse its edge, then consult the council just for the pick.
    bool ReviewGifts(Sect s,Actor chief)=>s.Gift==null&&s.Debate==null&&Tick-s.Founded>=Year&&
        I("sectGiftChance")>0&&IdentityRoll(Seed,s.Id,unchecked(199433+179*(int)(Tick/Year)))%100<I("sectGiftChance")&&
        !IsPossessed(chief)&&!Solitary(chief)&&s.Has(Hall.Store)&&WarOf(s)==null&&GiftBudget(s)>=I("sectGiftValue");
    void ConsiderGift(Sect s,Actor chief,Sect peer,Actor other,Border? edge,ref Sect? best,ref double high){
        if(edge?.GiftAfter>Tick||edge?.War==true||peer.Gift?.To==s.Id||peer.Declining||!peer.Has(Hall.Store)||
            other.End<=Tick||IsPossessed(other))return;
        foreach(var war in Campaigns)if(war.Participates(peer.Id))return;
        int trust=edge?.Trust??0;
        bool peace=HasGrievance(edge);
        if(!peace&&trust>=90&&!Austerity(peer))return;
        double distance=Math.Sqrt(Maps[Area[s.Site]].DistanceSquared(Cell(s.Site),Cell(peer.Site)));
        double score=Regard(chief,other.Id)*.35+(edge?.Allied==true?15:0)+(Bound(s,peer)?12:0)+
            (Austerity(peer)?8:0)+(peace?PeaceInclination(chief)-8+Math.Min(12,-trust*.12):Math.Min(10,trust*.2))-distance*.085+
            IdentityRoll(Seed,peer.Id,unchecked(s.Id*103+(int)(Tick/Year)*239))%13;
        if(best==null||score>high||score==high&&peer.Id<best.Id){best=peer;high=score;}
    }
    void OfferGift(Sect s,Actor chief,Sect peer){
        if(s.Debate is {Action:not Policy.Invite}||peer.Debate is {Action:Policy.War} plan&&plan.Target==s.Id)return;
        long units=GiftBudget(s)/I("sectGiftValue");
        int tier=units>=20&&BehaviorNature(chief).Giving>=60&&Austerity(peer)?2:units>=8&&BehaviorNature(chief).Giving>=45?1:0;
        DispatchGift(s,peer,tier,false);
    }

    // The courier's own route is the clock. A site can have several exterior
    // feet, so a remote halt at the same address does not count as delivery.
    bool AtGiftDoor(int destination,double px,double py){
        int map=Area[destination];var m=Maps[map];
        var (x,y)=Outside(destination);
        if(Houses(map) is {} houses&&houses.ApproachDoor(m,Cell(destination),out _,out double dx,out double dy)){x=dx;y=dy;}
        return (px-x)*(px-x)+(py-y)*(py-y)<=34*34&&m.Land(m.CellAt(px,py))&&GroundClear(map,px,py,x,y);
    }
    void DeliverGift(Actor p,Sect s){
        var gift=s.Gift!;
        var peer=CourtById(gift.To)!;
        string issue=GiftConditions(s,peer,gift.Amount);
        if(issue==""&&(p.Site!=gift.Destination||!AtGiftDoor(gift.Destination,p.X,p.Y)||VaultSite(peer)!=gift.Destination))issue="未能走到库房门前";
        if(issue==""&&(MemberOf(p)!=s||Solitary(p)))issue="使者无法交礼";
        if(issue!=""){
            ReturnGift(s,issue);
            Halt(p,"送礼中止，"+issue);return;
        }
        var vote=GiftCouncil(peer,s,gift,true);
        var edge=Relations(s.Site,peer.Site);
        edge.GiftAfter=Tick+gift.Years*Year;
        if(gift.Answer<0||gift.Answer==0&&(!vote.Agrees||PossessedId==peer.Leader)){
            edge.Event=gift.Answer<0?"天道命"+peer.Name+"辞礼":PossessedId==peer.Leader?"附身宗主未允收礼":peer.Name+"辞礼";
            ReturnGift(s,edge.Event,true);
            Halt(p,"对方辞礼，稍作歇息");return;
        }
        s.Gift=null;p.GiftFrom=null;
        peer.Stones+=gift.Amount;PostVault(peer,gift.Amount,"收"+s.Name+"赠礼",p.Id);
        string outcome="";
        if(gift.SeeksPeace){
            outcome="，接受求和";
            // A dispute may have faded or been settled while the envoy walked.
            if(edge.Disputes>0&&edge.LastDispute<=gift.Sent){
                edge.Disputes--;
                outcome+=$"，化解一桩旧怨，尚余{edge.Disputes}桩";
            }
        }
        string text=ChangeStanding(edge,$"{p.Name}奉{s.Name}之命登门送礼，{peer.Name}"+(gift.Answer>0?"遵天命":"")+$"收下{gift.Amount}枚灵石"+outcome,gift.Gain);
        GiftRecord(s,peer,p,text,"收礼");
        if(gift.Answer==0)GiftDissent(peer,vote);
        Halt(p,"已向"+peer.Name+"交礼，稍作歇息");
    }
    void GiftRecord(Sect s,Sect peer,Actor p,string text,string kind){
        bool answered=kind!="退还";
        RememberEvent(answered?peer.Site:s.Site,text,"两宗",p.Id,s.Id,peer.Id,answered?peer.Leader:0,category:kind);
        if(p.End>Tick)LifeEvent(p,Deed.Membership,text,kind=="收礼"?$"{peer.Name}已收下礼，宗门交托的事办妥了。":
            kind=="辞礼"?$"{peer.Name}不肯收，我得把原委带回门中。":"礼未送到，先安顿好返程。",answered?peer.Leader:0);
        if(s.Leader!=p.Id&&Get(s.Leader) is {} chief&&chief.End>Tick)
            LifeEvent(chief,Deed.Membership,text,kind=="收礼"?"交礼有了回音，两宗往后还有话可谈。":
                "送礼未成，下次议及此宗，还得把这件事算进去。",p.Id);
        if(answered&&Get(peer.Leader) is {} recipient&&recipient.End>Tick)
            LifeEvent(recipient,Deed.Membership,text,kind=="收礼"?$"既已收下{s.Name}的礼，往来便多了一分情面。":
                $"今日辞了{s.Name}的礼，接下来还得留意两宗的往来。",p.Id);
    }
    void ReturnGift(Sect s,string why,bool declined=false){
        if(s.Gift is not {} gift)return;
        var peer=CourtById(gift.To)!;var p=Get(gift.Envoy)!;
        s.Gift=null;p.GiftFrom=null;
        if(p.Moving)p.Why="礼金已退回公库，待此程落地";
        s.Stones+=gift.Amount;PostVault(s,gift.Amount,"退回送礼款 · "+why,p.Id);
        GiftRecord(s,peer,p,$"{s.Name}遣{p.Name}往{peer.Name}送礼{(gift.SeeksPeace?"求和":"")}。{why}，{gift.Amount}枚灵石已退回{s.Name}公库",declined?"辞礼":"退还");
    }
    void RecallGifts(Sect affected,string why){
        foreach(var s in Sects.Values){
            if(s.Gift is not {} gift||s!=affected&&gift.To!=affected.Id)continue;
            var p=Get(gift.Envoy)!;
            ReturnGift(s,why);
            if(HaltOnRoad(p))Halt(p,"送礼中止，"+why);
        }
    }
    // Match outstanding mandates to the permanent two-court journal even
    // if the short financial journal has already rolled past the debit.
    void CheckGifts(Dictionary<int,Annal>? outstanding){
        foreach(var s in Sects.Values){
            if(s.Gift is not {} g)continue;
            if(outstanding==null||!outstanding.Remove(s.Id,out var record)||record.Peer!=g.To||record.Person!=g.Envoy||
                record.Tick!=g.Sent||record.Site!=s.Site||!Wild||g.From!=s.Id||g.To==s.Id||CourtById(g.To) is not {} peer||peer.Gift?.To==s.Id||
                g.Tier is <0 or >2||g.Unit is <1 or >1000||g.Credit is <1 or >15||g.Years is <1 or >30||g.Answer is < -1 or >1||
                g.Mandate&&g.SeeksPeace||g.Sent<Math.Max(s.Founded,peer.Founded)||g.Sent>Tick||!ValidSite(g.Destination)||
                Area[s.Site]!=Area[peer.Site]||Area[g.Destination]!=Area[peer.Site]||
                !s.Has(Hall.Store)||!peer.Buildings.Exists(b=>b.Kind==Hall.Store&&b.Cell(Maps[Area[peer.Site]],peer.Site)==Cell(g.Destination))||
                s.Declining||peer.Declining||WarOf(s)!=null||WarOf(peer)!=null||Treaty(s,peer)?.GiftAfter>g.Sent||
                Get(g.Envoy) is not {} p||p.GiftFrom!=null||MemberOf(p)!=s||p.Child||p.Passenger||IsPossessed(p)||
                p.GiftFlight is {} loan&&(loan.Court!=s.Id||loan.Start!=g.Sent)||
                p.Act!=Work.Away||!p.Moving||p.CrossingId!=0||p.Since<g.Sent||p.Target!=g.Destination||p.Focus!=g.Destination||
                p.HerbTrip!=null||p.Cargo.Count!=0||p.Plan!=null||p.Party!=null||Area[p.Site]!=Area[s.Site]||
                s.Expense<g.Amount||s.Accounts.Count==0||
                (s.Accounts.Count<120||s.Accounts.Peek().Tick<g.Sent)&&!s.Accounts.Any(x=>x.Tick==g.Sent&&x.Change==-g.Amount&&x.Reason.StartsWith("送礼予",StringComparison.Ordinal)))
                throw new InvalidDataException("宗门送礼的使者、交付地点或礼金记录不符");
            p.GiftFrom=s;
        }
        if(outstanding is {Count:>0})throw new InvalidDataException("在途宗礼缺少使者和礼金记录");
    }
}
