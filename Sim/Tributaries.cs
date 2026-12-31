namespace WenXian.Sim;

// Only the dependent holds a charter. The patron's list is derived from stable IDs.
public sealed class Charter {
    public int Patron,Rate,Defenses,Failed;
    public bool Surrender;
    public long Signed,Review,Next,Total,Last,Relief;
    public string Account="尚未到期";
}
public sealed partial class Sect {
    public Charter? Charter;
    public long FreeUntil;
}
public sealed partial class World {
    public Sect? PatronOf(Sect s)=>s.Charter is {} oath?CourtById(oath.Patron):null;
    public IEnumerable<Sect> ClientsOf(Sect s)=>Sects.Values.Where(t=>t.Charter?.Patron==s.Id).OrderBy(t=>t.Id);
    static bool Bound(Sect a,Sect b)=>a.Charter?.Patron==b.Id||b.Charter?.Patron==a.Id;
    public string CharterBlock(Sect client,Sect patron,Campaign? surrender=null){
        if(surrender==null){
            string block=TreatyBlock(client,patron);
            if(block!="")return block;
            if(WarOf(client)!=null||WarOf(patron)!=null)return "出兵期间只能由守方向主攻宗请降";
        }else if(!Campaigns.Contains(surrender)||surrender.Attacker!=patron.Id||surrender.Defender!=client.Id||
            Tick>=surrender.End||surrender.HallTarget!=client.Site||surrender.Mine>=0||!surrender.Breached||surrender.Hold==0||
            !client.Has(Hall.Main)||Get(client.Leader) is not {} q||q.End<=Tick||Get(patron.Leader) is not {} p||p.End<=Tick)
            return "须由两宗宗主在大殿被围时订立降约";
        if(client.Charter!=null)return "已有庇护宗";
        if(patron.Charter!=null||ClientsOf(client).Any())return "附庸不得再收附庸";
        if(client.FreeUntil>Tick)return "独立后尚余 "+MonthsLeft(client.FreeUntil,Tick)+" 可重立契";
        if(patron.Declining)return "庇护宗大殿未复";
        return "";
    }
    void CharterRecord(Sect client,Sect patron,string text,string category){
        RememberEvent(client.Site,text,"两宗",client.Leader,client.Id,patron.Id,patron.Leader,category:category);
        if(Get(client.Leader) is {} p)FactOf(p,Deed.Membership,text,patron.Leader,personal:true);
        if(Get(patron.Leader) is {} q)FactOf(q,Deed.Membership,text,client.Leader,personal:true);
    }
    public bool SignCharter(Sect client,Sect patron)=>CharterBlock(client,patron)==""&&Seal(client,patron,"天道立约",false);
    bool Seal(Sect client,Sect patron,string reason,bool surrendered){
        int term=I("courtsTerm"),rate=I("courtsTribute");
        client.Charter=new(){Patron=patron.Id,Signed=Tick,Review=Tick+Year*term,Next=Tick+Year,
            Rate=rate,Surrender=surrendered};
        CancelPair(client,patron);
        client.Claims.ExceptWith(patron.Land);patron.Claims.ExceptWith(client.Land);
        var edge=Relations(client.Site,patron.Site);
        edge.Disputes=0;edge.Next=Math.Max(edge.Next,Tick+Year);
        edge.Event="护宗契约";AdjustTrust(edge,surrendered?5:15);
        CharterRecord(client,patron,$"{reason}，{client.Name}归附{patron.Name}，岁贡公库余款的{rate}%，由{patron.Name}护山，{term}年后可重议","归附");
        return true;
    }
    public bool FreeCourt(Sect client){
        if(!Exists(client)||PatronOf(client) is not {} patron||WarOf(client)!=null||WarOf(patron)!=null)return false;
        ReleaseCharter(client,patron,"天道解约");return true;
    }
    void ReleaseCharter(Sect client,Sect patron,string reason){
        var oath=client.Charter!;
        client.Charter=null;
        var edge=Relations(client.Site,patron.Site);
        client.FreeUntil=Tick+Year*I("warTruce");
        edge.PeaceUntil=Math.Max(edge.PeaceUntil,client.FreeUntil);
        edge.Next=Math.Max(edge.Next,edge.PeaceUntil);
        edge.Event=reason;
        string result=reason=="附庸宗消亡"?"旧约终止":client.Name+"独立";
        CharterRecord(client,patron,$"{client.Name}与{patron.Name}因{reason}解约，{result}。累计纳贡{oath.Total}灵石，护山出援{oath.Defenses}次，济困{oath.Relief}灵石",
            reason=="附庸宗消亡"?"细记":"独立");
    }
    void EndCharters(Sect s,bool moving=false){
        if(PatronOf(s) is {} patron)ReleaseCharter(s,patron,moving?"跨界迁宗":"附庸宗消亡");
        foreach(var client in ClientsOf(s).ToArray())ReleaseCharter(client,s,moving?"跨界迁宗":"庇护宗消亡");
    }
    void InheritCharters(Sect s,Actor head){
        foreach(var other in ClientsOf(s).Concat(PatronOf(s) is {} patron?[patron]:Array.Empty<Sect>())){
            string verb=s.Charter!=null?"仍受"+other.Name+"庇护":"仍须庇护"+other.Name;
            string text=$"{head.Name}接掌{s.Name}，承接旧约，{verb}";
            CourtEvent(s,text,head.Id,other);
            FactOf(head,Deed.Membership,text,other.Leader,personal:true);
        }
    }
    long CourtObligations(Sect s)=>I("courtFloor")+FixedCost(s)+s.Due.Values.Sum();
    long Surplus(Sect s)=>Math.Max(0,Spendable(s)-CourtObligations(s));
    public long TributeDue(Sect s)=>s.Charter is not {} oath||PatronOf(s) is not {} patron||
        !s.Has(Hall.Store)||!patron.Has(Hall.Store)||s.Leader==0||patron.Leader==0||s.Declining||patron.Declining||
        WarOf(s)!=null||WarOf(patron)!=null?0:Math.Min(Math.Max(0,(1L<<50)-patron.Stones),Surplus(s)*oath.Rate/100);
    void Remit(Sect from,Sect to,long amount,string label){
        if(amount<=0)return;
        from.Stones-=amount;to.Stones+=amount;
        PostVault(from,-amount,label+"予"+to.Name);PostVault(to,amount,"收"+from.Name+label);
    }
    internal void SettleCharter(Sect client){
        if(client.Charter is not {} oath||Tick<oath.Next||PatronOf(client) is not {} patron)return;
        // Consume even a waived term. No change of leader, loading or stock refill can charge it again.
        oath.Next+=Year;
        long payment=TributeDue(client);
        oath.Last=payment;oath.Total+=payment;
        Remit(client,patron,payment,"岁贡");
        string note=payment>0?$"纳贡 {payment} 灵石":WarOf(client)!=null||WarOf(patron)!=null?"战时免贡":
            client.Declining||patron.Declining||client.Leader==0||patron.Leader==0||!client.Has(Hall.Store)||!patron.Has(Hall.Store)?"山门未复或宗主待立，免贡":
            "当年无可缴余款，免贡";
        oath.Account=note;
        LogCourt(client.Ledger,patron.Name,note);LogCourt(patron.Ledger,client.Name,note);
        if(payment>0)AdjustTrust(Relations(client.Site,patron.Site),1);
    }
    bool SelfRuled(Sect s)=>Get(s.Leader) is {} p&&p.End>Tick&&!IsPossessed(p)&&s.Debate==null&&WarOf(s)==null;
    bool WantsShelter(Sect s,Sect patron,bool surrender){
        var chief=Get(s.Leader)!;var other=Get(patron.Leader)!;
        double ratio=(1+SectPower(patron))/(1+SectPower(s));
        double danger=Math.Clamp(Math.Log2(ratio)*12,-20,24)+(s.Declining?18:0)+(Austerity(s)?8:0);
        double seek=Opinion(s,chief,patron,Policy.Peace)+danger+(surrender?25:0)-I("courtsTribute")*.7;
        double offer=Opinion(patron,other,s,Policy.Accept)+Math.Min(12,I("courtsTribute"))-ClientsOf(patron).Count()*5;
        if(surrender)offer+=20-PlunderRate(other)*.22;
        return seek>=10&&offer>=0;
    }
    void ReviewCharters(){
        foreach(var s in Sects.Values){
            SettleCharter(s);
            if(WarOf(s)==null)RestoreBuildings(s);
        }
        if(Tick%Year!=0)return;
        foreach(var s in Sects.Values.OrderBy(s=>s.Id)){
            if(!SelfRuled(s))continue;
            var chief=Get(s.Leader)!;
            if(PatronOf(s) is {} host){
                var oath=s.Charter!;
                if(WarOf(host)!=null||Get(host.Leader)==null||oath.Review>Tick&&oath.Failed==0)continue;
                double strength=(1+SectPower(s))/(1+SectPower(host));
                if((oath.Failed>0||strength>=.85||host.Declining||Treaty(s,host)!.Trust< -30)&&
                    Opinion(s,chief,host,Policy.Leave)+Math.Min(28,16*strength)+oath.Failed*25+oath.Rate+(host.Declining?20:0)>=5){
                    var dissent=Opposition(s,host,Policy.Leave);
                    ReleaseCharter(s,host,oath.Failed>0?"求援未果":host.Declining?"庇护宗衰败":"宗主决议自立");
                    Overruled(dissent);
                }
                continue;
            }
            if(I("courtsSeek")==0||s.FreeUntil>Tick||Tick-s.Founded<Year||
                !s.Declining&&!Austerity(s)&&!Borders.Any(r=>(r.A==s.Site||r.B==s.Site)&&r.Disputes>0)&&
                !s.Buildings.Any(b=>b.WarDamage>0)||
                IdentityRoll(Seed,s.Id,unchecked(94301+(int)(Tick/Year)*47))%100>=I("courtsSeek")||ClientsOf(s).Any())continue;
            double power=SectPower(s);
            var patron=Sects.Values.Where(t=>t!=s&&Area[t.Site]==Area[s.Site]&&SelfRuled(t)&&
                    !t.Declining&&t.Charter==null&&(Treaty(s,t)?.Trust??0)>=0&&CanMessage(chief,t.Site)&&
                    SectPower(t)>power*1.55&&WantsShelter(s,t,false))
                .OrderByDescending(t=>Opinion(s,chief,t,Policy.Accept)).ThenBy(t=>t.Id).FirstOrDefault();
            if(patron==null||CharterBlock(s,patron)!="")continue;
            var local=Opposition(s,patron,Policy.Peace);var remote=Opposition(patron,s,Policy.Accept);
            Seal(s,patron,s.Declining?"山门待复求庇":Austerity(s)?"公库紧张求庇":"边患求庇",false);
            Overruled(local);Overruled(remote);
        }
    }
    void CheckCharters(){
        foreach(var s in Sects.Values){
            if(s.FreeUntil<0||s.FreeUntil>Tick+50L*Year||s.Buildings.Any(b=>b.WarDamage is <0 or >100||b.WarDamage>0&&b.Kind is not (Hall.Main or Hall.Store)))
                throw new InvalidDataException("宗门独立期限或战损不符");
            if(s.Charter is not {} oath)continue;
            if(PatronOf(s) is not {} patron||patron==s||patron.Charter!=null||Area[s.Site]!=Area[patron.Site]||
                Treaty(s,patron)==null||AtWar(s,patron)||oath.Rate is <0 or >30||oath.Signed<Math.Max(s.Founded,patron.Founded)||
                oath.Signed<s.FreeUntil||oath.Signed>Tick||(oath.Review-oath.Signed)%Year!=0||oath.Review<=oath.Signed||oath.Review>oath.Signed+30*Year||
                oath.Next<=Tick-Tick%Month||oath.Next>Tick+Year||(oath.Next-oath.Signed)%Year!=0||
                oath.Failed<0||oath.Defenses<0||oath.Last<0||oath.Total<oath.Last||oath.Relief<0||string.IsNullOrWhiteSpace(oath.Account))
                throw new InvalidDataException("护宗契约、岁贡或宗门层次不符");
        }
    }
}
