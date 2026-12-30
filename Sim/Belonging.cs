namespace WenXian.Sim;

public sealed partial class Actor {
    public int Belonging,WarReturn;
}
public sealed class Gathering {
    public int Elder;
    public long Since;
    public SortedSet<int> Friends=[];
}
public sealed partial class World {
    static void Attach(Actor p,int value)=>p.Belonging=Math.Clamp(p.Belonging+value,0,100);
    static int Disaffection(Actor p)=>Math.Max(0,40-p.Belonging)-Math.Max(0,p.Belonging-75)/2;
    internal void ReviewLoyalty(Sect s){
        foreach(int id in s.Roster){
            if(Get(id) is not {} p||p.End<=Tick)continue;
            int change=Tick-s.Joined[id]>=Year?1:0;
            if(s.Service.GetValueOrDefault(id)>0)change++;
            if(s.Declining)change-=5;
            if(s.Due.GetValueOrDefault(id)>0)change-=7;
            if(s.Leader!=id&&Tick-s.Joined[id]>=3*Year&&Residence(p)==null&&p.Cave<0&&
                !s.Direct.ContainsKey(id)&&!s.Elders.Contains(id)&&Regard(p,s.Leader)<10)change-=3;
            Attach(p,change);
        }
    }
    internal void ReviewCircle(Sect s,Actor leader){
        int threshold=I("restless");
        if(s.Rival!=0||threshold==0){s.Circle=null;return;}
        if(s.Circle==null){
            var restless=CouncilSeats(s).Where(p=>p.Belonging<threshold)
                .OrderBy(p=>p.Belonging).ThenByDescending(Ambition).FirstOrDefault();
            if(restless==null)return;
            s.Circle=new(){Elder=restless.Id,Since=Tick};
            React(restless,"往后的路，还得找几位相熟的同门私下谈谈。");
        }
        var plan=s.Circle;
        if(Get(plan.Elder) is not {} elder||elder.End<=Tick||elder.Belonging>=threshold||!s.Elders.Contains(elder.Id)){
            s.Circle=null;return;
        }
        bool willing=Dissents(elder,leader);
        var friends=willing?Followers(s,elder):[];
        plan.Friends.RemoveWhere(id=>!friends.Any(p=>p.Id==id));
        if(plan.Friends.Count<20&&friends.FirstOrDefault(p=>!plan.Friends.Contains(p.Id)&&KnownGuest(elder,p)&&CanMessage(elder,p.Site)&&CanMessage(p,elder.Site)) is {} next)
            plan.Friends.Add(next.Id);
        if(Tick-plan.Since<I("schemeMonths")*Month)return;
        if(willing&&plan.Friends.Count>=RequiredFollowers(s)&&elder.Available>=1000){
            s.Rival=elder.Id;s.RivalSince=Tick;s.Circle=null;
            React(elder,"几位同道愿随我另立门户，先去寻一处可开山的地方。");return;
        }
        if(Tick-plan.Since<Year||!Free(elder)||InCampaign(elder)||elder.Plan!=null||elder.Cargo.Count!=0)return;
        // A low score alone never expels a member.
        if(Chance(ExitWill(elder,Math.Clamp(threshold-elder.Belonging-Regard(elder,s.Leader)/3,0,75))))Depart(s,elder);
    }
}
