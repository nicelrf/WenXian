namespace WenXian.Sim;

// The live border is addressed by sites to match mining and land deeds.
// History and campaigns follow the two permanent identities across relocations.
public sealed class Border {
    public int A,B,Trust,Disputes;
    public bool War,Shared,Allied,GrudgeSpent;
    public long Next,PeaceUntil;
    public long LastDispute,InviteAfter,ThanksAfter,GiftAfter;
    public string Event="";
}
public sealed partial class World {
    // Leagues refer to permanent IDs, even after a court changes sites.
    // This is a lookup only. All decisions still iterate in council order.
    readonly Dictionary<int,Sect> courtsById=[];
    public Sect? CourtById(int id){
        if(id<=0)return null;
        if(courtsById.TryGetValue(id,out var s)&&s.Id==id&&Exists(s))return s;
        // Loading and initial assembly can consult a partially built index.
        foreach(var court in Sects.Values)if(court.Id==id)return court;
        return null;
    }
    public Border? Treaty(Sect s,Sect t)=>Borders.Find(d=>d.A==s.Site&&d.B==t.Site||d.B==s.Site&&d.A==t.Site);
    Border Relations(int a,int b){
        var rel=Borders.Find(d=>d.A==a&&d.B==b||d.A==b&&d.B==a);
        if(rel==null)Borders.Add(rel=new(){A=a,B=b});return rel;
    }
    static void AdjustTrust(Border r,int delta)=>r.Trust=Math.Clamp(r.Trust+delta,-100,100);
    static string ChangeStanding(Border r,string reason,int amount){
        int prior=r.Trust;
        AdjustTrust(r,amount);
        r.Event=reason;
        return prior==r.Trust?reason:$"{reason}（亲善 {r.Trust-prior:+0;-0;0}，现为 {r.Trust}）";
    }
    void Accord(Sect a,Sect b,Border r,string result,int trust){
        r.Next=Tick+Year;
        CourtEvent(a,$"{a.Name}与{b.Name} · "+ChangeStanding(r,result,trust),a.Leader,b);
    }
    public string TreatyBlock(Sect a,Sect b){
        if(!Wild||a==b||!Exists(a)||!Exists(b))return "须选两个不同的在世宗门";
        if(Get(a.Leader) is not {} head||head.End<=Tick||Get(b.Leader) is not {} peer||peer.End<=Tick)return "须待两宗宗主到任";
        if(Area[a.Site]!=Area[b.Site])return "两宗相隔异界";
        if(AtWar(a,b))return "两宗正在交战";
        return "";
    }
    void ExchangeIntel(Sect a,Sect b){
        void Share(Sect from,Sect to){
            foreach(var note in from.Intel.Values.ToArray()){
                if(to.Intel.TryGetValue(note.Site,out var known)&&known.Seen>=note.Seen)continue;
                Broadcast(to,note);
            }
        }
        Share(a,b);Share(b,a);
    }
    public bool MakeAmends(Sect payer,Sect receiver,int amount){
        if(TreatyBlock(payer,receiver)!=""||amount<=0||!payer.Has(Hall.Store)||!receiver.Has(Hall.Store)
            ||payer.Stones<amount||receiver.Stones>(1L<<50)-amount)return false;
        CancelPair(payer,receiver);payer.Stones-=amount;receiver.Stones+=amount;
        PostVault(payer,-amount,"赔付"+receiver.Name);PostVault(receiver,amount,"收"+payer.Name+"赔款");
        var rel=Relations(payer.Site,receiver.Site);
        rel.Disputes=0;
        Accord(payer,receiver,rel,$"{payer.Name}从公库赔付{amount}枚灵石，双方议和",Math.Min(35,amount));
        rel.PeaceUntil=Math.Max(rel.PeaceUntil,Tick+Year);
        return true;
    }
    void Conflict(Sect s,Sect other,string reason,int site=-1){
        if(s==other||!Exists(s)||!Exists(other))return;
        var rel=Relations(s.Site,other.Site);
        if(rel.Next>Tick||AtWar(s,other)||Bound(s,other))return;
        rel.Disputes++;rel.LastDispute=Tick;rel.GrudgeSpent=false;
        Accord(s,other,rel,reason+"，两宗交涉",-18);
        if(Get(s.Leader) is not {} p||Get(other.Leader) is not {} q||Area[s.Site]!=Area[other.Site])return;
        double friendly=p.Affinity(q.Id)+q.Affinity(p.Id)+rel.Trust;
        if(rel.Allied){
            if(friendly>=0){rel.Disputes--;Accord(s,other,rel,"依盟约罢争，沿用原界",8);s.Claims.ExceptWith(other.Land);return;}
            Suggest(s,other,Policy.Leave,reason);return;
        }
        if(Tick<rel.PeaceUntil)return;
        if(reason!="边界重叠"&&other.Stones>=30&&Ambition(q)<40&&Suggest(other,s,Policy.Peace,reason))return;
        Suggest(s,other,Policy.War,reason,site);
    }
    // One row of the diplomatic graph, rebuilt for this review only.
    // The review can append a relation or modify its terms. Use live
    // references and index the append before evaluating the next peer.
    readonly Dictionary<int,Border> reviewEdges=[];
    void ResolveBorders(Sect s,Actor p){
        bool consider=ReviewGifts(s,p);
        Sect? recipient=null;double score=double.NegativeInfinity;
        reviewEdges.Clear();
        int indexed=0;
        foreach(var v in Sects.Values){
            if(v==s||Area[v.Site]!=Area[s.Site]||Get(v.Leader) is not {} q)continue;
            while(indexed<Borders.Count){
                var r=Borders[indexed++];
                if(r.A==s.Site)reviewEdges.TryAdd(r.B,r);
                else if(r.B==s.Site)reviewEdges.TryAdd(r.A,r);
            }
            var rel=reviewEdges.GetValueOrDefault(v.Site);
            if(consider)ConsiderGift(s,p,v,q,rel,ref recipient,ref score);
            if(rel!=null&&(AtWar(s,v,rel)||rel.Next>Tick||Bound(s,v)))continue;
            if(!s.Claims.Overlaps(v.Land)){
                if(rel?.Allied==true){
                    if(rel.A==s.Site)ExchangeIntel(s,v);
                    if(rel.Trust<5||Regard(p,q.Id)<-40)Suggest(s,v,Policy.Leave,"盟友失信");
                    continue;
                }
                if(s.Debate==null&&CanReopen(rel)&&
                    IdentityRoll(Seed,s.Id,unchecked(v.Id*197+(int)(Tick/Year)))%100<I("grudgeWar")&&Suggest(s,v,Policy.War,OldGrudge))continue;
                if(s.Debate==null&&CanMessage(p,q.Site)&&
                   (p.Affinity(q.Id)+q.Affinity(p.Id)+(rel?.Trust??0)>=45||
                    (IdentityRoll(Seed,s.Id,unchecked(v.Id*131+(int)(Tick/Year)))%100)<6))
                    Suggest(s,v,Policy.Invite,"守望相助");
                continue;
            }
            var disputed=s.Claims.Intersection(v.Land);
            rel??=Relations(s.Site,v.Site);
            if(rel.Allied){
                rel.Shared=true;s.Land.UnionWith(disputed);s.Claims.ExceptWith(disputed);
                Accord(s,v,rel,$"结盟共管 {disputed.Count} 格，原有建筑各归其主",20);
            }else if(p.Affinity(q.Id)+q.Affinity(p.Id)+rel.Trust>90&&Suggest(s,v,Policy.Invite,"协商共管")){
                continue;
            }else if(Ambition(p)+Ambition(q)<55){
                s.Claims.ExceptWith(disputed);Accord(s,v,rel,"议定原界",8);
            }else if(s.Has(Hall.Store)&&v.Has(Hall.Store)&&s.Stones>=disputed.Count*3L&&v.Stones<=(1L<<50)-disputed.Count*3L&&Chance(50-Ambition(q)/3)){
                int cells=0;
                foreach(int k in disputed)if(SalePlot(v,Maps[Area[s.Site]],k)){
                    v.Land.Remove(k);s.Land.Add(k);s.Stones-=3;v.Stones+=3;cells++;
                }
                PostVault(s,-3L*cells,"向"+v.Name+"购地");PostVault(v,3L*cells,"售地给"+s.Name);
                s.Claims.ExceptWith(disputed);
                Accord(s,v,rel,cells==0?"保留原址与地契":$"{s.Name}以{cells*3}枚灵石购地{cells}格",10);
            }else Conflict(s,v,"边界重叠");
        }
        if(recipient!=null)OfferGift(s,p,recipient);
    }
    void EndForeignTies(Sect s){
        RecallGifts(s,"一宗消亡");
        foreach(var c in Campaigns.Where(c=>c.Attacker==s.Id||c.Defender==s.Id).ToArray())CloseWar(c,"一宗消亡，撤军");
        EndCharters(s);
        RemoveAlly(s);
        foreach(var peer in Sects.Values)if(peer.Debate?.Target==s.Id)peer.Debate=null;
        foreach(var r in Borders.Where(r=>r.A==s.Site||r.B==s.Site).ToArray()){
            if(Sects.TryGetValue(r.A==s.Site?r.B:r.A,out var other))
                CourtEvent(s,$"{s.Name}与{other.Name}的往来终止，末次亲善 {r.Trust:+0;-0;0} · "+(r.Allied?"盟约随之终止":r.Event),s.Leader,other);
            Borders.Remove(r);
        }
    }
}
