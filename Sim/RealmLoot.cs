namespace WenXian.Sim;

public sealed record Mending(long Stone,int Person,int Root,long Tick);
public sealed partial class World {
    public long SkyStoneSeq;
    public List<Mending> Mendings=[];
    public List<long> SunkenStones=[],SunkenWear=[];

    // A flooded estate is destroyed. Keep only the retired IDs, so ownership
    // checks can still distinguish a lost item from a corrupt or duplicated one.
    void SinkRelics(Satchel bag){
        if(bag.SkyStones!=null)SunkenStones.AddRange(bag.SkyStones);
        if(bag.AttireItems!=null)foreach(var piece in bag.AttireItems)SunkenWear.Add(piece.Id);
    }
    public bool CanGiveStone(Actor from,Actor to)=>SecretRealmsEnabled&&from!=to&&from.Site==to.Site&&HasKit(from)&&HasKit(to)&&
        from.Bag.SkyStones is {Count:>0}&&OpenShop(from)&&OpenShop(to);
    public bool GiveStone(Actor from,Actor to,long stone){
        if(!CanGiveStone(from,to)||!from.Bag.SkyStones!.Remove(stone))return false;
        (to.Bag.SkyStones??=[]).Add(stone);
        FactOf(from,Deed.Equipment,$"将补天石（编号 {stone}）赠予"+to.Name,to.Id,personal:true);
        FactOf(to,Deed.Treasure,$"收下{from.Name}所赠的补天石（编号 {stone}）",from.Id,personal:true);
        ShowMoment(Gesture.Gift,from,to);
        return true;
    }
    public bool MendRoot(Actor p,int root){
        if(!SecretRealmsEnabled||!HasKit(p)||!OpenShop(p)||root is not (1 or 2 or 4 or 8 or 16)||(p.Roots&root)!=0||
            p.Bag.SkyStones is not {Count:>0} stones)return false;
        long stone=stones[0];stones.RemoveAt(0);
        p.Roots|=root;p.MendedRoots++;
        Mendings.Add(new(stone,p.Id,root,Tick));
        string text=$"炼化补天石（编号 {stone}），补足"+Lore.RootText(root)+"灵根"+(p.Roots==31?"，五行齐全":"");
        FactOf(p,Deed.Treasure,text,personal:true);
        RealmEvent(p.Site,p.Name+text,p.Id);
        return true;
    }
    void UseSkyStones(){
        if(SkyStoneSeq==Mendings.Count+SunkenStones.Count)return;
        foreach(var p in People){
            if(p.Bag.SkyStones is not {Count:>0} bag||!HasKit(p)||!OpenShop(p))continue;
            // Additional roots reduce early cultivation speed. Wait to consume
            // a scarce stone until the full set can unlock the actual retreat.
            int missing=5-p.RootCount;
            if(p.Rank==3&&p.Xp>=Need(p)&&missing>0&&bag.Count>=missing){
                for(int i=1;i<=16;i*=2)if((p.Roots&i)==0)MendRoot(p,i);
            }
            if(bag.Count<=missing)continue;
            foreach(int id in p.Links.Keys){
                if(Get(id) is not {Rank:3} q||!Friendly(p,q)||q.RootCount+(q.Bag.SkyStones?.Count??0)>=5||!CanGiveStone(p,q))continue;
                GiveStone(p,q,bag[0]);break;
            }
        }
    }

    internal void RestoreRealm(){
        [System.Diagnostics.CodeAnalysis.DoesNotReturn]
        static void Reject()=>throw new InvalidDataException("秘境记载、入境身份或奖励去向异常");
        bool Known(int id)=>Get(id)!=null||Past.ContainsKey(id);
        if(RealmNumber<0||LastNaturalRealm< -1||LastNaturalRealm>Tick||SkyStoneSeq<0||Mendings==null||
            SunkenStones==null||RealmRecords==null||RealmRecords.Count>64||!Wild&&(Realm!=null||RealmNumber!=0))Reject();
        var found=new HashSet<long>();
        void Stone(long id){
            if(id<=0||id>SkyStoneSeq||!found.Add(id))Reject();
        }
        foreach(long id in SunkenStones!)Stone(id);
        var masks=new Dictionary<int,int>();
        foreach(var item in Mendings!){
            if(item==null||!Known(item.Person)||item.Root is not (1 or 2 or 4 or 8 or 16)||item.Tick<0||item.Tick>Tick||
                (masks.GetValueOrDefault(item.Person)&item.Root)!=0)Reject();
            Stone(item!.Stone);masks[item.Person]=masks.GetValueOrDefault(item.Person)|item.Root;
        }
        foreach(var p in People){
            int mask=masks.GetValueOrDefault(p.Id);
            if((p.Roots&mask)!=mask||p.MendedRoots!=System.Numerics.BitOperations.PopCount((uint)mask)||
                p.RootCount<=p.MendedRoots||p.InRealm!=(Realm?.Trials?.GetValueOrDefault(p.Id)?.Inside==true))Reject();
            if(p.Bag.SkyStones!=null)foreach(long id in p.Bag.SkyStones)Stone(id);
        }
        foreach(var row in Estates.Values)foreach(var estate in row)
            if(estate.Bag.SkyStones!=null)foreach(long id in estate.Bag.SkyStones)Stone(id);
        foreach(var s in Sects.Values){
            if(s.Stock.SkyStones is {} vaultStones)foreach(long id in vaultStones)Stone(id);
            foreach(var e in s.InTransit)if(e.Bag.SkyStones is {} gems)foreach(long gem in gems)Stone(gem);
        }
        if(found.Count!=SkyStoneSeq)Reject();
        int number=RealmNumber-(Realm==null?0:1)-RealmRecords!.Count;
        if(number<0||number>0&&RealmRecords.Count!=64)Reject();
        long previous=0;
        foreach(var old in RealmRecords){
            if(old==null||old.Number!=++number||!ValidSite(old.Site)||old.Formed<previous||old.Closed<old.Formed||
                old.Closed>Tick||old.Entered is <0 or >200||old.Completed<0||old.Lost<0||old.Hurt<0||
                old.Stones<0||old.Stones>old.Completed||old.Completed+old.Lost+old.Hurt>old.Entered||
                string.IsNullOrWhiteSpace(old.Name)||string.IsNullOrWhiteSpace(old.Ended))Reject();
            previous=old!.Closed;
        }
        if(Realm is not {} r)return;
        if(r.Number!=number+1||r.Formed<previous||r.Formed>Tick||r.End<=Tick||!r.Guided&&r.Formed!=LastNaturalRealm||
            string.IsNullOrWhiteSpace(r.Name)||!ValidSite(r.Site)||r.Tier is <0 or >2||r.Limit is <1 or >200||
            r.Months is <1 or >60||r.StoneRate is <0 or >100||r.Risk is <0 or >100||r.Seen==null||r.Travellers==null||
            r.Letters==null||r.Considered==null||r.Trials==null||r.Trials.Count>r.Limit||
            !Maps[Area[r.Site]].OpenGround(Cell(r.Site))||!Maps[Area[r.Site]].OccupiedPlots.Add(Cell(r.Site)))Reject();
        if(r.Seen!.Any(id=>!Known(id))||r.Considered!.Any(id=>!r.Seen.Contains(id))||
            r.Letters!.Any(kv=>Get(kv.Key)==null||r.Seen.Contains(kv.Key)||kv.Value<=r.Formed||kv.Value>=r.Seal)||
            r.Travellers!.Any(id=>Tick>=r.Seal||Get(id)==null||!r.Considered.Contains(id)||r.Trials!.ContainsKey(id)))Reject();
        var gear=new HashSet<long>();var stones=new HashSet<long>();
        foreach(var (id,t) in r.Trials!){
            if(t==null||t.Person!=id||!r.Considered!.Contains(id)||!Enum.IsDefined(t.Result)||t.Note==null||
                t.Entered<r.Formed||t.Entered>=r.Seal||t.Entered>Tick||t.Passed is <0 or >3||
                t.Gain<0||!double.IsFinite(t.Gain)||r.Armory&&t.Gain>0||
                (t.Result==TrialResult.Finished)!=(t.Passed==3)||t.Gear<0||t.Gear>WearSeq||
                (t.Gear>0)!=(r.Armory&&t.Passed==3)||t.Gear>0&&!gear.Add(t.Gear)||t.Stone<0||
                t.Stone>0&&(r.Tier!=2||t.Gear==0||!found.Contains(t.Stone)||!stones.Add(t.Stone)))Reject();
            if(t!.Inside){
                if(t.Left!=0||t.Next<=Tick||t.Next>Tick+Month||Get(id) is not {InRealm:true} p||p.Rank<r.Tier||
                    p.Site!=r.Site||p.Moving||p.Child||p.Encounter!=null||p.Water!=null||p.InMine>=0||p.QueueMine>=0||
                    p.BuildingUntil>0||p.Rescuing!=0||p.Rescue!=null||p.Act!=Work.Rest)Reject();
            }else if(t.Left<t.Entered+(long)t.Passed*Month||t.Left>Tick||t.Result==TrialResult.Dispersed||
                t.Result==TrialResult.Lost&&!Past.ContainsKey(id)||t.Result==TrialResult.Finished&&t.Left!=t.Entered+3*Month)Reject();
        }
        if(!SecretRealmsEnabled)RetireRealm(r);
    }
}
