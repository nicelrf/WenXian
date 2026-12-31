namespace WenXian.Sim;

public enum RaidAsset { Attire, Artifact, Pills, Manuscript, Ransom }

// Individually tracked objects retain their serial. Pills have no serial and
// copies are identified by text and scribe, so remember the observed lot size.
public sealed record RaidPrize(int Owner,RaidAsset Kind,int Key,string Title,
    long Serial=0,int Source=0,int Count=1,int Stock=0){
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<RaidDeparture>? Departed;
}
public sealed record RaidDeparture(int Id,bool Red,int Moves,int Misses,int Dodges);

public sealed partial class World {
    static int RaidGearKey(Gear g)=>Product((int)g.Kind,g.Tier,g.Quality);
    static bool CanLosePiece(Actor owner,Wearable item,long now)=>!item.Equipped||
        owner.Wearing(item.Info.Slot)==item&&owner.End-(long)item.Bonus.Months*Month>now;
    int RaidImprovement(Actor leader,Wearable piece){
        var design=piece.Info;
        if(design.Rank>leader.Rank||!Armory.Allows(leader,design))return 0;
        var old=leader.Wearing(design.Slot);
        if(leader.End+(long)(piece.Bonus.Months-(old?.Bonus.Months??0))*Month<=Tick)return 0;
        int merit=Preference(leader,piece);
        if(leader.Bag.AttireItems is {} bag)foreach(var item in bag)
            if(item.Info.Slot==design.Slot&&item.Info.Rank<=leader.Rank&&Armory.Allows(leader,item.Info)&&
                Preference(leader,item)>=merit)return 0;
        return merit-(old==null?0:Preference(leader,old));
    }
    bool WantsRaidGear(Actor p,Gear item){
        if(!NeedsGear(p,(int)item.Kind,item.Tier,item.Quality))return false;
        foreach(var g in p.Bag.Gear)
            if(g.Info.Slot==item.Info.Slot&&Worth(g)>=Worth(item))return false;
        return true;
    }
    static string RaidPills(int count)=>"筑基丹"+count+"颗";
    string RaidCopy(int id)=>"《"+Laws[id].Name+"》抄本";

    // The caller already established sight and intent. Only worn items and
    // genuine public offers are visible. No peek into a stranger's private bag.
    internal RaidPrize? CovetedPrize(Actor leader,Actor target){
        if(C("plunder")<=0||leader==target||!HasKit(leader)||!HasKit(target))return null;
        RaidPrize? result=null;
        (int,int) best=default;
        bool Prefer(int priority,int gain){
            if((priority,gain).CompareTo(best)<=0)return false;
            best=(priority,gain);return true;
        }
        void Piece(Wearable item){
            var info=item.Info;
            if(!CanLosePiece(target,item,Tick))return;
            int gain=RaidImprovement(leader,item);
            if(gain>0&&Prefer(info.Myth?6:info.Slot==BodySlot.Weapon?4:2,gain))
                result=new(target.Id,RaidAsset.Attire,info.Key,info.Name,item.Id);
        }
        void Relic(Gear g){
            if(!WantsRaidGear(leader,g))return;
            var old=leader.Bag.Worn(g.Info.Slot);
            if(Prefer(2,Worth(g)-(old==null?0:Worth(old))))
                result=new(target.Id,RaidAsset.Artifact,RaidGearKey(g),g.Title,g.Id);
        }
        if(target.EquippedSlots is {} slots)foreach(var item in slots)if(item!=null)Piece(item);
        foreach(var g in target.Bag.Gear)if(g.Equipped)Relic(g);
        if(!SellerPresent(target))return result;
        var seller=Appraise(target);
        foreach(var lot in target.Asks!){
            int code=lot.Product/32;
            if(Locked(target,code)||!Backed(target,lot))continue;
            if(code==Exchange.Pill&&leader.Rank==0&&!leader.Refining&&leader.End>Tick+RefiningTicks){
                int missing=MissingPills(leader);
                int n=(int)Math.Min(lot.Units,Math.Min(missing,SalePills(target)));
                if(n>0&&Prefer(n==missing?5:1,n))
                    result=new(target.Id,RaidAsset.Pills,0,RaidPills(n),Count:n,Stock:target.Bag.Pills);
            }else if(code is >=FirstCopy and <Exchange.FirstSupply){
                int id=code-FirstCopy;
                if(!CanStudy(leader,Laws[id])||OwnsCopy(leader,id))continue;
                var copies=target.Bag.Copies;
                foreach(var c in copies)if(c.Law==id&&seller.OffersCopy(c)){
                    if(Prefer(3,(int)Laws[id].Grade))
                        result=new(target.Id,RaidAsset.Manuscript,id,RaidCopy(id),Source:c.Source,
                            Stock:copies.Count(x=>x.Law==id&&x.Source==c.Source));
                    break;
                }
            }else if(code>=Exchange.FirstWeapon&&code<Exchange.Pill&&target.Bag.AttireItems is {} items){
                foreach(var item in items)if(item.Key==Armory.Tradable[code-Exchange.FirstWeapon].Key&&SellWeapon(target,item)){
                    Piece(item);break;
                }
            }else if(Formula.IsGear(code)){
                foreach(var g in target.Bag.Gear)if(!g.Equipped&&RaidGearKey(g)==lot.Product&&seller.Equipment(g).Selling){
                    Relic(g);break;
                }
            }
        }
        return result;
    }

    // Combat withdraws public listings, so recheck ownership, not the stall.
    internal bool StillHasPrize(Actor target,RaidPrize prize){
        if(prize.Owner!=target.Id||!HasKit(target)||prize.Count<=0)return false;
        var bag=target.Bag;
        return prize.Kind switch{
            RaidAsset.Attire=>prize.Count==1&&bag.AttireItems?.Find(i=>i.Id==prize.Serial) is {} item&&
                item.Key==prize.Key&&item.Info.Name==prize.Title&&CanLosePiece(target,item,Tick),
            RaidAsset.Artifact=>prize.Count==1&&bag.Gear.Find(i=>i.Id==prize.Serial) is {} g&&
                RaidGearKey(g)==prize.Key&&g.Title==prize.Title,
            RaidAsset.Pills=>prize.Stock==bag.Pills&&prize.Count<=prize.Stock&&prize.Title==RaidPills(prize.Count)&&
                (target.Rank>0||bag.Pills-prize.Count>=PillCount(target)),
            RaidAsset.Manuscript=>prize.Count==1&&prize.Stock>0&&(uint)prize.Key<Laws.Count&&
                bag.Copies.Count(x=>x.Law==prize.Key&&x.Source==prize.Source)==prize.Stock&&prize.Title==RaidCopy(prize.Key),
            _=>false
        };
    }
    // A distant invitee only knows their own capacity. Verify the purse and prize on site.
    bool CanReceiveRaidShare(Actor helper)=>HasKit(helper)&&helper.Stones<int.MaxValue;
    internal bool WorthJoiningRaid(Actor leader,Actor helper,Actor target,RaidPrize prize)=>
        leader!=target&&helper!=leader&&helper!=target&&CanReceiveRaidShare(helper)&&HasKit(leader)&&
        (I("ransom")>0&&target.Available>0||leader.Available>0)&&StillHasPrize(target,prize);

    // No fallback to a similar item. Check every condition before the first
    // mutation, including lifespan, duplicate ownership and current need.
    bool TakeRaidPrize(Actor leader,Actor target,RaidPrize prize){
        var src=target.Bag;var dst=leader.Bag;
        switch(prize.Kind){
            case RaidAsset.Attire:
                var item=src.AttireItems!.Find(i=>i.Id==prize.Serial)!;
                if(RaidImprovement(leader,item)<=0)return false;
                if(item.Equipped)ReplacePiece(target,item.Info.Slot,null);
                src.AttireItems.Remove(item);
                item.ClearListing();
                (dst.AttireItems??=[]).Add(item);
                if(!leader.ManualWear)ConsiderPiece(leader,item);
                break;
            case RaidAsset.Artifact:
                var g=src.Gear.Find(i=>i.Id==prize.Serial)!;
                if(!WantsRaidGear(leader,g))return false;
                if(g.Equipped){
                    g.Equipped=false;
                    target.Shop.Pinned&=~(1<<(int)g.Info.Slot);
                }
                src.Gear.Remove(g);dst.Gear.Add(g);
                if(leader.Encounter==null)FitBest(leader,g);
                break;
            case RaidAsset.Pills:
                if(leader.Rank!=0||leader.Refining||leader.End<=Tick+RefiningTicks||
                    MissingPills(leader)<prize.Count)return false;
                src.Pills-=prize.Count;ReceivePills(leader,prize.Count);
                break;
            case RaidAsset.Manuscript:
                if(!CanStudy(leader,Laws[prize.Key])||OwnsCopy(leader,prize.Key))return false;
                var copy=src.Copies.Find(c=>c.Law==prize.Key&&c.Source==prize.Source)!;
                src.Copies.Remove(copy);dst.Copies.Add(copy);
                break;
            default:return false;
        }
        return true;
    }

    internal string? DivideSpoils(Actor leader,List<Actor> attackers,Actor target,RaidPrize prize){
        if(attackers.Count<2||!attackers.Contains(leader)||attackers.Contains(target)||
            attackers.Distinct().Count()!=attackers.Count||attackers.Any(p=>!HasKit(p))||!StillHasPrize(target,prize))return null;
        // Cap the victim's total payment once per raid. The organizer pays
        // any shortfall to guarantee every helper at least one real stone.
        var helpers=attackers.Where(p=>p!=leader).OrderByDescending(p=>p.Stones).ThenBy(p=>p.Id).ToArray();
        if(!CanReceiveRaidShare(helpers[0]))return null;
        int taken=(int)Math.Min(Math.Min(I("ransom"),target.Available),helpers.Sum(p=>(long)int.MaxValue-p.Stones));
        int subsidy=Math.Max(0,helpers.Length-taken);
        if(taken<0||subsidy>leader.Available)return null;
        int pool=taken+subsidy;
        var shares=new int[helpers.Length];
        for(int i=0;i<helpers.Length;i++){
            int left=helpers.Length-i;
            int part=Math.Min(int.MaxValue-helpers[i].Stones,pool/left);
            if(part<=0)return null;
            shares[i]=part;pool-=part;
        }
        if(pool!=0||!TakeRaidPrize(leader,target,prize))return null;
        target.Stones-=taken;leader.Stones-=subsidy;
        for(int i=0;i<helpers.Length;i++)helpers[i].Stones+=shares[i];
        void Record(Actor p,Actor other,string note){
            p.Shop.Note(Tick,note);
            FactOf(p,Deed.Loot,note,other.Id,personal:true);
            RefreshOffers(p);
        }
        Record(leader,target,"合伙夺得"+target.Name+"的"+prize.Title+(subsidy>0?$"，另出{ subsidy }枚灵石分给帮手":""));
        CourtEncounter(leader,target,$"{leader.Name}纠众夺走{target.Name}的{prize.Title}",-10);
        Record(target,leader,prize.Title+"被"+leader.Name+"一伙夺走"+(taken>0?$"，又被夺走{taken}枚灵石":""));
        for(int i=0;i<helpers.Length;i++){
            var helper=helpers[i];
            Record(helper,target,$"帮{leader.Name}夺取{target.Name}的{prize.Title}，分得{shares[i]}枚灵石");
            Windfall(helper,shares[i],"合伙夺宝",target.Id);
        }
        return $"{leader.Name}夺得{prize.Title}，帮手共分得{taken+subsidy}枚灵石"+
            (subsidy>0?$"（其中{leader.Name}补了{subsidy}枚）":"");
    }
}
