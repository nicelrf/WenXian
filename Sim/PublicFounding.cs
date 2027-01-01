using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed record FoundingGift(int Person,int Site,int Amount,int Mate);
public sealed partial class Fund {
    // The founding project outlives any one gathering. Only pledges lock personal money.
    public int Organizer;
    public bool Held;
    public long RetryAssembly;
    public List<FoundingGift> Gifts=[];
    public FoundingAssembly? Assembly;
    [JsonIgnore] public bool PublicCall=>Assembly is {Open:true}&&Short>0;
    [JsonIgnore] public int PartnerCount=>Promises.Count(p=>p.Partner);
    [JsonIgnore] public int Received{
        get{
            int total=0;
            foreach(var g in Gifts)total=checked(total+g.Amount);
            return total;
        }
    }
}

public sealed partial class World {
    public const int FoundingCost=1000,PublicPartnerLimit=8;
    const int PublicMinimum=50;

    static bool PublicPartnerOf(Fund f,Actor p){
        foreach(var promise in f.Promises)if(promise.Partner&&promise.Person==p.Id)return true;
        return false;
    }
    // The same question is asked by many housing and recruitment decisions.
    // Build once on demand for this tick. Only the owner changes membership.
    // Ordinary pledges and gifts confer neither role.
    readonly HashSet<int> fundFounders=[],fundPartners=[];
    readonly List<Fund> openCalls=[];
    long commitmentTick=-1;
    int indexedFunds=-1;
    bool HasFoundingCommitment(Actor p,bool foundersOnly=false){
        if(Funds.Count<8){
            foreach(var f in Funds)
                if(f.Founders.Contains(p.Id)||!foundersOnly&&PublicPartnerOf(f,p))return true;
            return false;
        }
        if(commitmentTick!=Tick||indexedFunds!=Funds.Count){
            fundFounders.Clear();fundPartners.Clear();openCalls.Clear();
            foreach(var f in Funds){
                if(f.Assembly is {Open:true})openCalls.Add(f);
                foreach(int id in f.Founders)fundFounders.Add(id);
                foreach(var pledge in f.Promises)if(pledge.Partner)fundPartners.Add(pledge.Person);
            }
            commitmentTick=Tick;indexedFunds=Funds.Count;
        }
        return fundFounders.Contains(p.Id)||!foundersOnly&&fundPartners.Contains(p.Id);
    }

    // Used by the AI and possession alike. Looking at the panel never teaches a rumour.
    public string FoundingVisitBlock(Fund f,Actor p){
        if(!Funds.Contains(f)||!f.PublicCall||f.Assembly is not {} meeting)return "本场募捐已结束";
        if(Get(p.Id)!=p||p.End<=Tick||p.Child)return "须成年修士参与";
        if(f.Founders.Contains(p.Id))return "已是本项目的开山人";
        if(Get(meeting.Host) is not {} host||!PresentHost(meeting,host))return "发起人不在棚前";
        if(p.Moving||p.InRealm||p.BusyField||p.Encounter!=null||p.OnDuty||p.Refining||IndoorAt(p)!=null||
           OnMap(p)!=Area[meeting.Site]||!AtFoundingTent(p,host))return "请亲自到棚前停步";
        return "";
    }

    bool AtFoundingTent(Actor p,Actor host){
        var a=MotionAt(p);var b=MotionAt(host);
        return !a.Airborne&&!b.Airborne&&a.Y>=b.Y-9&&FaceToFace(p,a,b);
    }

    public string PublicPartnershipBlock(Fund f,Actor p){
        string block=FoundingVisitBlock(f,p);
        if(block!="")return block;
        if(p.Devil||MemberOf(p)!=null)return "仅成年散修可以合资入宗";
        if(PublicPartnerOf(f,p))return "已认缴本项目";
        if(HasFoundingCommitment(p))return "已参与另一开宗项目";
        if(f.PartnerCount>=PublicPartnerLimit)return "本项目合伙名额已满";
        if(p.Available<Math.Min(PublicMinimum,f.Short))return "可用灵石不足以认缴";
        return "";
    }

    public bool JoinFoundingCall(Fund f,Actor p,int fee){
        if(PublicPartnershipBlock(f,p)!=""||fee<Math.Min(PublicMinimum,f.Short)||fee>f.Short||fee>p.Available)return false;
        f.Promises.Add(new(p.Id,fee,0){Partner=true});
        if(commitmentTick==Tick)fundPartners.Add(p.Id);
        p.Reserved+=fee;
        RefreshOffers(p);
        int host=f.Assembly!.Host;
        LifeEvent(p,Deed.FoundSect,$"赴{Who(host)}的募捐大会，认缴{fee}枚灵石，约定合资入宗",
            "若山门建成，我也能在那里落脚，与同道一起经营。",host);
        RecordContribution(f,p,fee,true);
        return true;
    }

    public bool DonateFounding(Fund f,Actor p,int amount){
        if(FoundingVisitBlock(f,p)!=""||amount<=0||amount>FoundingCost)return false;
        amount=Math.Min(amount,f.Short);
        if(amount>p.Available)return false;
        int host=f.Assembly!.Host;
        p.Stones-=amount;
        f.Gifts.Add(new(p.Id,f.Assembly.Site,amount,p.Family?.Mate??0));
        RefreshOffers(p);
        FactOf(p,Deed.FoundSect,$"在募捐大会捐出{amount}枚灵石，助{Who(host)}开宗",host,personal:true);
        RecordContribution(f,p,amount,false);
        return true;
    }

    void RecordContribution(Fund f,Actor p,int fee,bool partner){
        var a=f.Assembly!;
        a.Heard.Add(p.Id);
        a.Visited.Add(p.Id);
        a.LastGift=a.LastVisitor=Tick;
        var host=Get(a.Host)!;
        FactOf(host,Deed.FoundSect,$"{p.Name}在棚前{(partner?"认缴":"捐助")}{fee}枚灵石，尚缺{f.Short}枚",p.Id,personal:true);
        ShowMoment(partner?Gesture.Visit:Gesture.Gift,p,host,atTent:true);
        if(f.Short==0)EndAssembly(f,false);
    }

    Actor? DonationRecipient(FoundingGift gift){
        Actor? Alive(int id)=>Get(id) is {} p&&p.End>Tick?p:null;
        if(Alive(gift.Person) is {} donor)return donor;
        var k=Families.GetValueOrDefault(gift.Person);
        if(Alive(k?.Mate??0) is {} mate)return mate;
        if(Alive(gift.Mate) is {} spouse)return spouse;
        if(k!=null){
            foreach(int id in k.Children)if(Alive(id) is {} child)return child;
            if(Alive(k.Father) is {} father)return father;
            if(Alive(k.Mother) is {} mother)return mother;
        }
        return People.FirstOrDefault(q=>q.End>Tick&&Related(gift.Person,q.Id));
    }
    void RefundGifts(Fund f){
        foreach(var gift in f.Gifts){
            int left=gift.Amount;
            if(DonationRecipient(gift) is {} to){
                int n=Math.Min(int.MaxValue-to.Stones,left);
                to.Stones+=n;left-=n;
                RefreshOffers(to);
                bool own=to.Id==gift.Person;
                FactOf(to,own?Deed.FoundSect:Deed.Inherit,
                    $"筹建取消，{(own?"收回捐款":$"承继{Who(gift.Person)}的捐款退款")}{n}枚灵石",own?0:gift.Person,personal:true);
            }
            if(left==0)continue;
            if(!Estates.TryGetValue(gift.Site,out var row))Estates.Add(gift.Site,row=[]);
            row.Add(new Estate(0,gift.Site,left,new()));
        }
        f.Gifts.Clear();
    }

    int FoundingOffer(Actor p,int gap){
        int purse=p.Available;
        int keep=I("stoneFloor");
        if(p.Rank==0&&OpenShop(p)&&CanAffordPills(p))
            keep=Math.Max(keep,PillBill(p));
        keep=Math.Max(keep,TravelReserve(p));
        int share=p.Rank==0?40:55;
        return Math.Max(0,Math.Min(gap,Math.Min(purse-keep,(int)((long)purse*share/100))));
    }

    void ValidateFoundingPartners(){
        HashSet<int> occupied=[];
        HashSet<long> sessions=[];
        if(AssemblySerial<0)throw new InvalidDataException("募捐场次异常");
        foreach(var f in Funds)foreach(int id in f.Founders)occupied.Add(id);
        foreach(var f in Funds){
            if(!ValidSite(f.Site)||IsGreatWild(Area[f.Site])||f.PartnerCount>PublicPartnerLimit||
               f.Gifts==null||f.Gifts.Count>FoundingCost||f.Gifts.Any(g=>g.Amount<=0||g.Amount>FoundingCost||
               !KnownId(g.Person)||!ValidSite(g.Site)||Area[g.Site]!=Area[f.Site])||
               f.Short<0||f.Founders.Count==0||!f.Founders.Contains(f.Leader)||
               f.Organizer!=0&&!f.Founders.Contains(f.Organizer))
                throw new InvalidDataException("开山筹建记录异常");
            if(f.Assembly is {} a&&(!sessions.Add(a.Id)||a.Id<1||a.Id>AssemblySerial||
                !ValidSite(a.Site)||Area[a.Site]!=Area[f.Site]||a.Host!=f.Organizer||
                !f.Founders.Contains(a.Host)||a.Started>Tick||a.LastGift>Tick||a.LastVisitor>Tick||
                a.Heard==null||a.Visited==null||a.Travellers==null||a.Heard.Any(id=>!KnownId(id))||
                a.Travellers.Any(pair=>!ValidSite(pair.Value)||Area[pair.Value]!=Area[a.Site])||
                a.Open&&Get(a.Host)?.HostingAssembly!=a.Id))
                throw new InvalidDataException("募捐大会记录异常");
            foreach(var d in f.Promises){
                if(d.Partner&&(d.Fee<=0||d.Fee>FoundingCost||d.Extra!=0||Get(d.Person) is not {Child:false} p||
                   MemberOf(p)!=null||!occupied.Add(d.Person)))
                    throw new InvalidDataException("开山合伙人记录异常");
            }
        }
    }
}
