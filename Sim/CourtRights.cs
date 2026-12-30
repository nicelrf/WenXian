namespace WenXian.Sim;

public record DirectSeat(long Tick,int Sponsor,string Reason);
public record CourtNote(long Tick,string Name,string Text);
public sealed partial class Sect {
    public int Seats;
    public SortedDictionary<int,DirectSeat> Direct=[];
    public SortedDictionary<int,long> Excluded=[],Due=[];
    public Queue<CourtNote> Register=[],Ledger=[];
    public long FixedPaid;
}
public sealed partial class World {
    public bool Austerity(Sect s)=>s.WildCourt&&s.Stones<I("courtFloor");
    public bool RequiredDuty(Sect s,Actor p)=>p.Id!=s.Leader&&s.Roster.Contains(p.Id)&&Austerity(s);
    public string DutyTitle(Sect s,Actor p)=>p.Id==s.Leader?"免役":RequiredDuty(s,p)?"须服役":
        s.Elders.Contains(p.Id)?"免役":s.Direct.ContainsKey(p.Id)?"自愿应邀":"常例";
    public long Spendable(Sect s)=>Math.Max(0,s.Stones-CourtReserve(s));
    public long FixedCost(Sect s)=>(long)s.Elders.Count*I("elderPay")+(long)s.Direct.Count*I("directPay");
    public long RegularBudget(Sect s)=>Austerity(s)||s.Leader==0||!s.Has(Hall.Store)?0:
        Math.Max(0,Spendable(s)-FixedCost(s)-s.Due.Values.Sum())*I("courtShare")/100;
    void LogCourt(Queue<CourtNote> q,string name,string text){
        if(q.Count>=120)q.Dequeue();
        q.Enqueue(new(Tick,name,text));
    }
    void EndSeat(Sect s,Actor p,string why){
        if(s.Direct.Remove(p.Id))LogCourt(s.Register,p.Name,"离席 · "+why);
    }
    public bool DismissDirect(Sect s,Actor p,string reason="宗主亲令"){
        if(!Exists(s)||Get(s.Leader) is not {} leader||Get(p.Id)!=p||!s.Direct.ContainsKey(p.Id))return false;
        EndSeat(s,p,reason);Attach(p,-12);
        s.Excluded[p.Id]=Tick+Year;
        string news=leader.Name+"因"+reason+"废去"+p.Name+"的亲传之位";
        CourtEvent(s,s.Name+" · "+news,p.Id);
        FactOf(p,Deed.Membership,news,leader.Id,personal:true);
        var bond=Link(p,leader);bond.Like=Math.Max(-100,bond.Like-25);bond.Trust=Math.Max(-100,bond.Trust-18);
        Change(p,-18);React(p,"从今日起，我又是寻常弟子了。宗主这道命令，我会记住。",ThoughtKind.TurningPoint);
        FillDirect(s);return true;
    }
    void ReviewDirect(Sect s,Actor leader){
        // The same candidate cannot be dismissed in the year of appointment for a mere preference.
        foreach(int id in s.Direct.Keys.ToArray()){
            var p=Get(id)!;if(Tick-s.Direct[id].Tick<Year)continue;
            int regard=Regard(leader,id);
            bool rival=leader.Pupils.Any(i=>s.Roster.Contains(i)&&!s.Direct.ContainsKey(i)&&!s.Elders.Contains(i));
            int roll=(int)(IdentityRoll(Seed,id,unchecked(50112+leader.Id+(int)(Tick/Year)*31))%10000);
            var n=leader.Temper;
            // A principled sponsor will not oust a disciple just to give a
            // favourite the seat. Fraud, prolonged enmity and decrees are separate.
            if(regard<=-25&&roll<100*PersonalChance(-regard*.25,50,100-n.Mercy))DismissDirect(s,p,"积怨难解");
            else if(BlendNature(50,n.Fairness)<68){
                if(rival&&p.Teacher!=leader.Id&&regard<10&&roll<100*PersonalChance(.15,50,100-n.Fairness))DismissDirect(s,p,"偏爱门下私徒");
            }
        }
    }
    double Patronage(Actor officer)=>BlendNature(1+.005*(officer.Values[6]-50),2-.02*officer.Temper.Fairness);
    internal void FillDirect(Sect s){
        if(!s.WildCourt||s.Declining||s.Roster.Count<I("directSize")||Get(s.Leader) is not {} leader||
            s.Seats!=0&&s.Direct.Count>=s.Seats)return;
        if(s.Seats==0)s.Seats=I("directMin")+(int)(IdentityRoll(Seed,s.Id,51238)%(uint)(1+I("directMax")-I("directMin")));
        foreach(var id in s.Excluded.Keys.ToArray())if(s.Excluded[id]<=Tick)s.Excluded.Remove(id);
        var panel=s.Elders.Prepend(s.Leader).Select(Get).OfType<Actor>().ToArray();
        var picks=new List<(Actor p,Actor patron,double score)>();
        foreach(int id in s.Roster){
            if(id==s.Leader||s.Elders.Contains(id)||s.Direct.ContainsKey(id)||s.Excluded.ContainsKey(id)||
                Get(id) is not {Child:false} p||p.End<=Tick)continue;
            double best=-1;Actor patron=leader;
            foreach(var officer in panel){
                double affection=(Regard(officer,id)+100)/200d;
                bool kin=p.Teacher==officer.Id||officer.Family?.Children.Contains(id)==true;
                // Do not invent a private bond with an unknown candidate.
                // Fair officers discount connections, partisan ones amplify them.
                double preference=Math.Clamp(12+Patronage(officer)*(15*(affection+(kin?1:.3))-12),0,30);
                if(preference>best){best=preference;patron=officer;}
            }
            double age=Math.Clamp(1-p.LifeShare(Tick),0,1);
            double progress=(p.Rank+(p.Rank==4?1:Math.Clamp(p.Xp/Need(p),0,1)))/5;
            double power=Math.Clamp(Math.Log10(1+Might(p))/15,0,1);
            double pace=Math.Clamp(Rate(p)/Math.Max(1,C("annual")*C("conversion"+Math.Min(3,p.Rank))),0,1);
            picks.Add((p,patron,20*age+15*progress+15*power+20*pace+best));
        }
        foreach(var pick in picks.OrderBy(t=>t.p.RootCount!=1).ThenByDescending(t=>t.score).ThenBy(t=>t.p.Id)
            .Take(s.Seats-s.Direct.Count)){
            var p=pick.p;int sponsor=pick.patron.Id;
            string reason=(p.RootCount==1?"单灵根优选":"补缺举荐")+" · "+pick.patron.Name;
            s.Direct.Add(p.Id,new(Tick,sponsor,reason));Attach(p,6);
            LogCourt(s.Register,p.Name,"入选 · "+reason);
            FactOf(p,Deed.Membership,"获选"+s.Name+"亲传弟子，"+reason,sponsor,personal:true);
            CourtEvent(s,p.Name+"入选"+s.Name+"亲传弟子，"+reason,p.Id);
            Change(p,12);React(p,"我入了亲传之列。往后修行，总算有人替我撑腰了。",ThoughtKind.TurningPoint);
        }
    }
    bool ValidRights(Sect s){
        bool Journal(Queue<CourtNote>? rows)=>rows!=null&&rows.Count<=120&&rows.All(e=>e!=null&&e.Tick>=s.Founded&&e.Tick<=Tick&&
            !string.IsNullOrEmpty(e.Name)&&!string.IsNullOrEmpty(e.Text));
        return s.Seats is >=0 and <=20&&s.Direct!=null&&s.Direct.Count<=s.Seats&&s.Direct.All(v=>
            s.Roster.Contains(v.Key)&&!s.Elders.Contains(v.Key)&&v.Key!=s.Leader&&v.Value!=null&&v.Value.Sponsor>0&&
            v.Value.Sponsor<=Seq&&v.Value.Tick>=s.Founded&&v.Value.Tick<=Tick&&v.Value.Reason!=null)&&
            s.Excluded!=null&&s.Excluded.All(x=>s.Roster.Contains(x.Key)&&!s.Direct.ContainsKey(x.Key)&&x.Value>=0&&x.Value<=Tick+Year)&&
            s.Due!=null&&s.Due.All(x=>s.Roster.Contains(x.Key)&&x.Value>0&&x.Value<=1L<<45)&&
            s.Refusals!=null&&s.Refusals.All(x=>s.Elders.Contains(x.Key)&&x.Value!=null&&x.Value.All(e=>e.Value>=0&&e.Value<=Tick+120*Month))&&
            s.FixedPaid>=0&&s.FixedPaid<=s.Distributed&&Journal(s.Register)&&Journal(s.Ledger)&&ValidWorkOrders(s);
    }
}
