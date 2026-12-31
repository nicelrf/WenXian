using static WenXian.Sim.Work;
using System.Text.Json.Serialization;
using System.Numerics;

namespace WenXian.Sim;

public enum Origin { Native, Heaven, Visitor }
public sealed class BirthPlan {
    public string Name="";
    public bool? Woman;
    public int Type=-1,Goal=-1,Roots;
    public int[] NatureIds=[];
    public int[] Values=Enumerable.Repeat(-1,8).ToArray();
}
public sealed partial class Actor {
    public Origin Origin;
    public int ExtraLife,Stones;
    public bool Refining;
    [JsonIgnore] public int RootCount=>BitOperations.PopCount((uint)Roots);
    [JsonIgnore] public string OriginTrait=>Origin switch{Origin.Heaven=>"天道诞生",Origin.Visitor=>"他乡客",_=>""};
    [JsonIgnore] public string OriginEffect=>Origin switch{Origin.Heaven=>$"寿元 +{ExtraLife} 年",Origin.Visitor=>"迁入时拥有一至三种灵根",_=>"生于此界，不继承父母的先天属性"};
}
public sealed partial class World {
    public Dictionary<int,bool> ChosenSex=new();
    public int Visitors;
    public long Sold;
    public bool GiveStones(Actor p,int amount)=>GrantStones(p,amount,true);
    bool GrantStones(Actor p,int amount,bool separateFact){
        if(Get(p.Id)!=p||p.End<=Tick||amount<=0||amount>int.MaxValue-p.Stones)return false;
        p.Stones+=amount;
        if(separateFact)FactOf(p,Deed.Treasure,$"得天道所赐灵石 {amount:N0} 枚",personal:true,tag:FactTag.HeavenGrant);
        RefreshOffers(p);
        return true;
    }
    public string CheckPlan(BirthPlan b){
        string name=b.Name.Trim();
        if(name.Length>8||name.Any(c=>!char.IsLetterOrDigit(c)&&c!='·'))return "姓名限八字，可用汉字、字母、数字和间隔号";
        if(name!=""&&Names.Contains(name))return "此名已有人使用，请换一个名字";
        if(NatureError(b.NatureIds,true) is {Length:>0} invalid)return invalid;
        if(b.Type is < -1 or >=16||(b.Goal!=-1&&!Lore.ValidAspiration(b.Goal))||b.Roots is <0 or >31||
           b.Values is not {Length:8}||b.Values.Any(x=>x is < -1 or >100))
            return "定制的人格、志向、灵根或八维不合法";
        return "";
    }
    void Customize(Actor a,BirthPlan b){
        if(b.Woman is bool female)ChosenSex.Add(a.Id,female);
        if(b.Goal>=0)a.Goal=b.Goal;
        if(b.Roots!=0)a.Roots=b.Roots;
        for(int i=0;i<8;i++)if(b.Values[i]>=0)a.Values[i]=b.Values[i];
    }
    void NewYear(){
        if(Seq==0)return;
        SectYear();
        int count=Math.Min(I("visitors"),Math.Min(I("visitorLine")-People.Count,PopulationSlots));
        for(int i=0;i<count;i++){
            int site,cell=-1;
            if(Wild){
                int id=Pick(HumanMaps);
                for(int n=0;n<HumanMaps;n++,id=(id+1)%HumanMaps){
                    if(Maps[id].Habitable>0&&(cell=ArrivalGround(id,Pick(Maps[id].Cells.Length)))>=0)break;
                }
                if(cell<0)break;
                site=Locate(id,cell);
            }else site=Pick(Sites.Count);
            Spawn(site,cell,visitor:true);Visitors++;
        }
    }
    static readonly string[] pillKeys=["","pills1","pills2","pills3","pills4","pills5"];
    public int PillCount(Actor a)=>I(pillKeys[a.RootCount]);
    public int MissingPills(Actor a)=>Math.Max(0,PillCount(a)-a.Bag.Pills);
    public int PillBill(Actor a)=>MissingPills(a)*PillOffer.Price;
    public long RefiningTicks=>I("refineYears")*Year;
    // A carefree cultivator may finish a quieter pursuit first. The dose is still reserved.
    bool PrioritizesDose(Actor p)=>p.Rank==0&&!p.Refining&&p.Bag.Pills>=PillCount(p)&&
        (p.Goal==0||!HasBehaviorNature(p,"洒脱"));
    void ReceivePills(Actor p,int count){
        p.Bag.Pills+=count;
        // Wake ordinary downtime on the next simulation tick. The normal decision pass
        // still checks commitments, health, lifespan, player guidance and cooldowns.
        if(!IsPossessed(p)&&count>0&&p.Act is Rest or Meditate&&p.Until>Tick+1&&!p.Mind.Guided&&!p.Mind.Interrupted&&
            p.Alert==null&&p.Cargo.Count==0&&p.TaskMine<0&&p.RescueBank<0&&PrioritizesDose(p)&&
            p.Mind.Bias[(int)Retreat]!=2&&p.Mind.Ready[(int)Retreat]<=Tick+1&&p.End>Tick+1+RefiningTicks&&
            RefiningBlock(p)==""&&!InCampaign(p))p.Until=Tick+1;
    }
    bool CanPassPills(Actor p)=>p.Rank==0&&!p.Child&&!p.Refining&&p.Bag.Pills>0&&
        p.Bag.Pills<PillCount(p)&&Dying(p)&&p.End<=Tick+RefiningTicks;
    void ConsiderPassingPills(Actor p){
        if(!CanPassPills(p)||!OpenShop(p)||p.Mind.Interrupted||p.Alert!=null||InCampaign(p))return;
        Actor? recipient=null;
        void Consider(int id){
            if(Get(id) is not {Rank:0} q||!CanMeet(p,q)||q.End<=Tick+RefiningTicks+1||
                MissingPills(q)==0||InCampaign(q))return;
            // Prefer a loved one who could complete a dose with this gift.
            if(recipient==null||MissingPills(recipient)>p.Bag.Pills&&MissingPills(q)<=p.Bag.Pills)recipient=q;
        }
        if(p.Family is {} family){
            Consider(family.Mate);
            foreach(int id in family.Children)Consider(id);
            Consider(family.Father);Consider(family.Mother);
        }
        foreach(int id in p.Pupils)Consider(id);
        Consider(p.Teacher);
        foreach(int id in p.Links.Keys)if(IsCloseFriend(p,id))Consider(id);
        if(recipient is not {} to)return;
        PassPills(p,to);
    }
    void PassPills(Actor p,Actor to){
        int count=Math.Min(p.Bag.Pills,MissingPills(to));
        p.Bag.Pills-=count;
        ReceivePills(to,count);
        RefreshOffers(p);RefreshOffers(to);
        FactOf(p,Deed.Treasure,$"自知大限将至，筑基丹未能凑齐，将{count}颗赠予{to.Name}",to.Id,personal:true);
        FactOf(to,Deed.Treasure,$"收到{p.Name}临近寿尽时所赠的筑基丹{count}颗",p.Id,personal:true);
        ShowMoment(Gesture.Pills,p,to);
    }
    public long RetreatTicks(Actor a){
        if(a.Rank>=4)return 0;
        double factor=a.Rank is 1 or 2?C("factor"+a.Rank)/100:1;
        return (long)Math.Round(I("retreat"+a.Rank)*Year*Math.Pow(factor,a.RootCount-1));
    }
    bool CanAffordPills(Actor a)=>MissingPills(a)==0||PillOffer.Available(MissingPills(a))&&a.Available>=PillBill(a);
    string RefiningBlock(Actor a){
        if(a.Rank!=0)return "仅炼气修士可服此丹";
        if(a.Child)return "尚未成年";
        if(a.Refining)return "正在炼化筑基丹";
        if(!Free(a)||a.Plan!=null||Get(a.Id)!=a)return "须先结束行程、约定或手头要事";
        if(OnPassage(a))return PassageNotice;
        if(a.End<=Tick+RefiningTicks)return "余寿不足以完成炼化";
        return "";
    }
    public string PillBlock(Actor a){
        var reason=RefiningBlock(a);
        if(reason!="")return reason;
        if(MissingPills(a)==0)return "";
        if(TreasuryClosed)return "天道宝阁已关闭，可在交易行购丹";
        if(ClosedShelves.Contains("丹药"))return "宝阁已停售丹药，可在交易行购丹";
        if(!PillOffer.Listed)return "筑基丹已下架";
        if(!PillOffer.Available(MissingPills(a)))return "宝阁所余筑基丹不足以补齐所需数量";
        if(a.Available<PillBill(a))return $"还缺 {PillBill(a)-a.Available} 枚灵石";
        return "";
    }
    public bool UsePills(Actor a)=>MissingPills(a)==0&&BeginRefining(a,true);
    public bool BuyPills(Actor a)=>BeginRefining(a,true);
    bool BeginRefining(Actor a,bool guided){
        if(!guided&&MissingPills(a)>0&&desks.TryGetValue(MarketOf(a),out var d)&&
            (!PillOffer.Available(MissingPills(a))||d.Prices.Quote(Exchange.Pill,I("pillCost"))<=PillOffer.Price))
            SeekGoods(a,Exchange.Pill);
        if(PillBlock(a)!="")return false;
        int count=MissingPills(a),bill=PillBill(a),held=PillCount(a)-count;
        a.Bag.Pills-=held;
        string source=held>0?$"取随身筑基丹{held}颗":"";
        if(count>0){
            a.Stones-=bill;RecordSale(PillKey,PillOffer,count);Sold+=count;
            source+=(held>0?"，":"")+$"在天道宝阁花{bill}灵石购筑基丹{count}颗";
        }
        return RefineDose(a,guided,source);
    }
    bool RefineDose(Actor a,bool guided,string source){
        a.Refining=true;
        if(!guided)MendBeforeRetreat(a);
        a.Retry=0;a.Mind.Again[(int)Retreat]=0;a.Mind.Failure[(int)Retreat]=0;
        if(guided)Forced(a,Retreat,true);
        string why=$"{source}，炼化{I("refineYears")}年";
        Set(a,Retreat,RefiningTicks,why);
        if(guided)a.Mind.Recent[0].Reason=why;
        FactOf(a,Deed.Purchase,why);
        React(a,VoiceTopic.Refine);
        return true;
    }
}
