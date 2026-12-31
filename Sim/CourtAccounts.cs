namespace WenXian.Sim;

public sealed record VaultEntry(long Tick,long Change,long Balance,string Reason,string Name);
public sealed partial class Sect {
    public Queue<VaultEntry> Accounts=[];
    public SortedDictionary<int,long> Service=[];
    public long Income,Expense,LastShare=-1,Distributed;
}
public sealed partial class World {
    // Append only after the transfer succeeds. The journal never moves money.
    void PostVault(Sect s,long delta,string reason,int person=0){
        if(delta==0||!s.WildCourt)return;
        if(delta>0)s.Income+=delta;else s.Expense-=delta;
        if(s.Accounts.Count>=120)s.Accounts.Dequeue();
        s.Accounts.Enqueue(new(Tick,delta,s.Stones,reason,person==0?"":Who(person)));
    }
    public long CourtReserve(Sect s){
        int works=0;
        if(s.SiteWork is {} job){
            if(job.Builder==0&&s.Roster.Count>1)works=job.Remaining;
        }else if(s.Leader!=0&&RequiredConstruction(s) is {} next){
            int materials=I(next==Hall.Main?"hallCost":"expandCost");
            works=materials-TimberDiscount(s,materials)+(s.Roster.Count>1?I("buildWage"):0);
        }
        return works+(s.Broken?I("expandCost"):0);
    }
    internal void CourtPayday(Sect s){
        if(!s.WildCourt||!Exists(s)||s.Leader==0||!s.Has(Hall.Store)||Tick%Year!=0||Tick==0||s.LastShare==Tick)return;
        s.LastShare=Tick;s.Distributed=0;s.FixedPaid=0;
        // One fiscal snapshot per year. A low balance incurs no new liability.
        if(Austerity(s)){
            LogCourt(s.Ledger,s.Name,"公库不足，岁末停俸，不计欠额");
            if(Get(s.Leader) is {} head)Think(head,"库里的灵石还不够发俸，门中差事只好大伙儿一起担了。");
            return;
        }
        long left=RegularBudget(s);
        var arrears=s.Due;s.Due=[];
        void Settle(SortedDictionary<int,long> claims,bool previous){
            long total=claims.Values.Sum(),budget=Math.Min(Spendable(s),total);
            foreach(var (id,claim) in claims){
                if(claim==0)continue;
                var p=Get(id)!;
                long pay=Math.Min(int.MaxValue-p.Stones,(long)((decimal)budget*claim/total));
                total-=claim;budget-=pay;
                if(pay<claim)s.Due[id]=s.Due.GetValueOrDefault(id)+claim-pay;
                if(pay==0)continue;
                string label=previous?"补发欠俸":s.Elders.Contains(id)?"长老年俸":"亲传加俸";
                s.Stones-=pay;s.Distributed+=pay;s.FixedPaid+=pay;p.Stones+=(int)pay;
                PostVault(s,-pay,label,id);
                FactOf(p,Deed.Membership,s.Name+label+pay+"枚灵石",personal:true);
                RefreshOffers(p);
            }
        }
        Settle(arrears,true);
        var current=new SortedDictionary<int,long>();
        foreach(int id in s.Elders)current[id]=I("elderPay");
        foreach(int id in s.Direct.Keys)current[id]=I("directPay");
        Settle(current,false);
        LogCourt(s.Ledger,s.Name,$"固定俸实付 {s.FixedPaid} · 尚欠 {s.Due.Values.Sum()}");
        left=Math.Min(left,Spendable(s));
        if(left==0)return;
        var present=s.Roster.Select(Get).OfType<Actor>().Where(p=>p.End>Tick&&p.Id!=s.Leader&&!s.Elders.Contains(p.Id)&&AtSect(p,s)&&Free(p)&&
            p.Plan==null&&!InCampaign(p)&&p.Stones<int.MaxValue).OrderBy(p=>p.Stones).ThenBy(p=>p.Id).ToArray();
        if(present.Length==0)return;
        var paid=new Dictionary<int,long>();
        void Give(Actor p,long amount){
            long n=Math.Min(Math.Min(left,amount),int.MaxValue-p.Stones-paid.GetValueOrDefault(p.Id));
            if(n<=0)return;
            left-=n;paid[p.Id]=paid.GetValueOrDefault(p.Id)+n;
        }
        // First meet the needs of those with the least on hand. A pledge is not
        // counted as poverty, so earmarking personal money cannot yield a subsidy.
        foreach(var p in present)Give(p,I("courtAid")-p.Stones);
        long Weight(Actor p)=>p.Rank+1+(long)Math.Sqrt(Math.Min(1000000,s.Service.GetValueOrDefault(p.Id)));
        long total=present.Sum(Weight);
        // Carry indivisible remainders forward in deterministic order.
        foreach(var p in present){
            long weight=Weight(p);
            Give(p,(long)((decimal)left*weight/total));
            total-=weight;
        }
        foreach(var p in present)if(paid.TryGetValue(p.Id,out long n)){
            if(p.Stones<I("courtAid"))Attach(p,3);
            s.Stones-=n;s.Distributed+=n;p.Stones+=(int)n;
            PostVault(s,-n,"岁末发俸",p.Id);
            s.Service.Remove(p.Id);
            FactOf(p,Deed.Membership,"在"+s.Name+"领得岁俸"+n+"枚灵石",personal:true);
            RefreshOffers(p);
        }
    }
    bool BooksInOrder(Sect s){
        if(s.Accounts==null||s.Accounts.Count>120||s.Service==null||s.Service.Any(e=>e.Value<0||!s.Roster.Contains(e.Key))||
           s.Income<0||s.Expense<0||s.LastShare< -1||s.LastShare>Tick||s.Distributed<0||s.Distributed>s.Expense)return false;
        long last=s.Founded;
        foreach(var entry in s.Accounts){
            if(entry==null||entry.Tick<last||entry.Tick>Tick||entry.Balance<0||entry.Change==0||
                string.IsNullOrEmpty(entry.Reason)||entry.Name==null)return false;
            last=entry.Tick;
        }
        return true;
    }
}
