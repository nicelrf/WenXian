namespace WenXian.Sim;

public sealed partial class Sect {
    // Kept apart until the relevant building exists. This is not spendable vault cash.
    public List<Estate> InTransit=[];
}
public sealed partial class World {
    static long Units(Satchel b)=>(b.Arrays?.Count??0)+(b.SecretCopies?.Sum()??0)+(b.Medicines?.Count??0)+b.Pills+b.Ore+b.Hide+b.Sheets+b.Ink+b.Brushes+b.Timber+b.Gear.Count+b.Copies.Count+
        b.Swords.Count+b.Boats.Count+b.Papers.Sum(x=>x.Count)+(b.SkyStones?.Count??0)+(b.AttireItems?.Count??0)+b.Drawings.Sum();
    // Move whole identities, never value-equivalent replicas. Carry fractional unit
    // remainders between non-fungible classes so a vault full of singletons can be looted.
    static long TransferGoods(Satchel from,Satchel to,int percent,int remainder=0){
        long moved=0;
        long Portion(long count,long held=0){
            long n=Math.Min((1L<<50)-held,count*percent/100);
            moved+=n;return n;
        }
        void Move<T>(List<T> items,List<T> dest){
            long numerator=(long)items.Count*percent+remainder;
            int n=(int)(numerator/100);remainder=(int)(numerator%100);
            if(n==0)return;
            dest.AddRange(items.GetRange(0,n));items.RemoveRange(0,n);moved+=n;
        }
        for(int i=0;i<5;i++){
            long n=Portion(Supply(from,i),Supply(to,i));
            Supply(from,i)-=n;Supply(to,i)+=n;
        }
        long timber=Portion(from.Timber,to.Timber);
        from.Timber-=timber;to.Timber+=timber;
        if(from.SecretCopies is {} copies){
            foreach(var book in Manuscripts){
                long n=Portion(from.CopiesOf(book.Art),to.CopiesOf(book.Art));
                if(n>0){from.AddSecret(book.Art,-n);to.AddSecret(book.Art,n);}
            }
            if(copies.All(n=>n==0))from.SecretCopies=null;
        }
        if(from.Arrays is {Count:>0} volumes)Move(volumes,to.Arrays??=[]);
        if(from.AttireItems is {Count:>0} outfits)Move(outfits,to.AttireItems??=[]);
        Move(from.Gear,to.Gear);Move(from.Swords,to.Swords);Move(from.Boats,to.Boats);
        if(from.Medicines is {Count:>0} meds)Move(meds,to.Medicines??=[]);
        if(from.SkyStones is {Count:>0} gems)Move(gems,to.SkyStones??=[]);
        foreach(var stack in from.Papers){
            var existing=to.Papers.Find(h=>h.Kind==stack.Kind&&h.Tier==stack.Tier&&h.Quality==stack.Quality);
            long n=Portion(stack.Count,existing?.Count??0);
            if(n==0)continue;
            to.AddPaper(stack.Kind,stack.Tier,stack.Quality,n);stack.Count-=n;
        }
        from.Papers.RemoveAll(h=>h.Count==0);
        return moved;
    }
    void DeliverSpoils(Sect s){
        for(int i=s.InTransit.Count-1;i>=0;i--){
            var shipment=s.InTransit[i];var b=shipment.Bag;
            if(s.Has(Hall.Library)){
                s.Stock.Copies.AddRange(b.Copies);b.Copies.Clear();
                for(int k=0;k<b.Drawings.Length;k++){
                    long n=Math.Min(b.Drawings[k],(1L<<50)-s.Drawings[k]);
                    s.Drawings[k]+=n;b.Drawings[k]-=n;
                }
            }
            if(!s.Has(Hall.Store))continue;
            if(shipment.Stones>0){
                s.Stones+=shipment.Stones;PostVault(s,shipment.Stones,"暂存财物入库");
                s.InTransit[i]=shipment with{Stones=0};
            }
            int pills=Math.Min(b.Pills,int.MaxValue-s.Pills);
            s.Pills+=pills;s.ReceivedPills+=pills;b.Pills-=pills;
            TransferGoods(b,s.Stock,100);
            if(Units(b)==0)s.InTransit.RemoveAt(i);
        }
    }
    void PublicEstate(Sect s,Estate drop,Actor? killer,Campaign? war){
        var goods=Units(drop.Bag);
        string kind=killer==null?"无继承人遗物":"宗战缴获";
        string note=$"{kind} · {drop.Stones}灵石、实物{goods}";
        if(killer!=null){
            FactOf(killer,Deed.Loot,"为"+s.Name+"收缴"+Who(drop.Owner)+"的随身财物，"+note,drop.Owner,personal:true);
            if(war!=null){war.LootCoins+=drop.Stones;war.LootGoods+=goods;
                if(war.Column(s.Id) is {} ally){ally.Coins+=drop.Stones;ally.Goods+=goods;}}
        }
        LogCourt(s.Ledger,Who(killer?.Id??drop.Owner),note);
        if(s.Has(Hall.Store)){
            s.Stones+=drop.Stones;PostVault(s,drop.Stones,kind,killer?.Id??drop.Owner);
            drop=drop with{Stones=0};
        }
        s.InTransit.Add(drop);DeliverSpoils(s);
    }
    internal string CaptureWarehouse(Campaign c,Sect winner,Sect loser){
        if(!Campaigns.Contains(c)||c.Attacker!=winner.Id||c.Defender!=loser.Id||
            c.HallTarget!=loser.Site||!c.Breached||c.Hold<HoldRequired(c)||c.Mine>=0||!loser.Has(Hall.Main))return "";
        c.HallTarget=-1;c.Breached=false; // Consume this occupation before moving any assets.
        string result="，攻破大殿，占领山门";
        if(Get(winner.Leader) is not {} chief||!winner.Has(Hall.Store)||!loser.Has(Hall.Store))return result+"，未能掠库";
        int pct=PlunderRate(chief);
        long coins=Math.Min(Math.Max(0,(1L<<50)-winner.Stones),(long)((decimal)loser.Stones*pct/100));
        int pills=(int)Math.Min(int.MaxValue-winner.Pills,(long)loser.Pills*pct/100);
        long goods=TransferGoods(loser.Stock,winner.Stock,pct,(int)(IdentityRoll(Seed,c.Id,50181)%100))+pills;
        loser.Stones-=coins;winner.Stones+=coins;
        loser.Pills-=pills;winner.Pills+=pills;winner.ReceivedPills+=pills;
        PostVault(loser,-coins,"山门失守");PostVault(winner,coins,"攻占山门",chief.Id);
        string note=$"掠库 {pct}% · {coins}灵石、实物{goods}";
        LogCourt(winner.Ledger,chief.Name,note);
        LogCourt(loser.Ledger,loser.Name,"遭"+winner.Name+note);
        return result+"，"+note;
    }
}
