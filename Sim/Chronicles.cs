namespace WenXian.Sim;

// The same record supports the world timeline and the more detailed court ledger.
// School identities are distinct even when a site and a family name have both been reused.
public sealed record CourtRoll(int Id,string Name,int Site,int Origin,long Founded,int Founder);
public sealed record WarTotals(int Attackers,int Defenders,int LostA,int LostB,string Cause,string Result){
    public AidTotal[] Aid {get;init;}=[];
    public AidTotal[] Wings {get;init;}=[];
}
public sealed record Annal(long Tick,int Site,string Text,string Kind,int Person=0,int Court=0,int Peer=0,
                           int Second=0,int Law=-1,long Crossing=0,int Campaign=0,string Category=""){
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public WarTotals? War {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int GeoEdition {get;init;}
    [System.Text.Json.Serialization.JsonIgnore]
    public GeoReference? Landmark {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int[]? OtherCourts {get;init;}
    public bool ConcernsCourt(int id)=>id>0&&(Court==id||Peer==id||
        OtherCourts?.Contains(id)==true||War?.Aid.Any(a=>a.Sect==id)==true||War?.Wings.Any(a=>a.Sect==id)==true);
    public bool ForeignAffair()=>Kind is "两宗" or "战事"||Category is "入盟" or "退盟" or "结盟" or "盟散" or "盟主" or "共采" or "夺矿";
}

public sealed partial class World {
    public Dictionary<int,CourtRoll> Dynasties=[];
    public List<Annal> Annals=[];
    void RememberEvent(int site,string message,string kind,int actor=0,int court=0,int peer=0,int second=0,int campaign=0,string category="细记",int[]? others=null){
        Annals.Add(new Annal(Tick,site,message,kind,actor,court,peer,second,Campaign:campaign,Category:category){OtherCourts=others,GeoEdition=GeoEdits.Count});
    }
    void CourtEvent(Sect s,string message,int actor=0,Sect? other=null,string category="细记",int[]? others=null){
        Dynasties[s.Id]=new(s.Id,s.Name,s.Site,s.OriginId,s.Founded,s.Founder);
        RememberEvent(s.Site,message,other==null?"宗门":"两宗",actor,s.Id,other?.Id??0,category:category,others:others);
    }
    // One declaration and one settlement. The campaign owns all transient orders and alarms.
    void WarEntry(Campaign c,string text,int first=0,WarTotals? totals=null){
        Annals.Add(new Annal(Tick,c.Site,text,"战事",first,c.Attacker,c.Defender,
            Campaign:c.Id,Category:totals==null?"宣战":"战果"){War=totals,GeoEdition=GeoEdits.Count});
    }
    void RealmEvent(int site,string message,int actor=0)=>
        RememberEvent(site,message,"秘境",actor,Get(actor) is {} p?MemberOf(p)?.Id??0:0);
    public bool Traceable(int person)=>person>0&&(Get(person)!=null||Books.Any(b=>b.Id==person));
    public IEnumerable<Annal> Chronicle(int map=-1,int court=0,int person=0,int law=-1,string kind="",int campaign=0){
        if(court==0&&person==0&&law<0&&kind==""&&campaign==0){
            foreach(var e in WorldHistory(map))yield return e;
            yield break;
        }
        if(person!=0&&!Traceable(person))yield break;
        bool Related(int who,int second=0)=>person==0||person==who||person==second;
        bool Here(int site)=>map<0||site>=0&&Area[site]==map;
        if(law<0){
            foreach(var e in Annals.AsEnumerable().Reverse()){
                if(campaign!=0&&campaign!=e.Campaign||kind!=""&&kind!=e.Kind||!Here(e.Site)||!Related(e.Person,e.Second))continue;
                if(court==0||e.ConcernsCourt(court))yield return e;
            }
            if(campaign!=0)yield break;
            if(kind is "" or "跨界"){
                foreach(var x in Crossings.AsEnumerable().Reverse()){
                    if(!Here(x.From)&&!Here(x.To)||!Related(x.Person)||court!=0&&x.Sect!=court)continue;
                    yield return new(x.Start,x.From,$"{x.Name} · {WayName(x.Mode)} {AtEdition(x.From,x.GeoStart)} → {AtEdition(x.To,x.GeoStart)} · "+
                        (x.End<0?"在途":x.Result),"跨界",x.Person,x.Sect,Crossing:x.Id){GeoEdition=x.GeoStart};
                }
            }
        }
        if(campaign!=0||kind is not ("" or "功法"))yield break;
        foreach(var f in Laws){
            if(law>=0&&law!=f.Id)continue;
            foreach(var t in f.Lineage.AsEnumerable().Reverse()){
                if(t.Tick<0||!Here(t.Site)||!Related(t.Person,t.Source))continue;
                int library=t.Kind==Succession.SectLibrary?f.Editions![t.Edition-1].Sect:0;
                if(court!=0&&library!=court)continue;
                string source=t.Source!=0?t.SourceName:"";
                string verb=t.Kind switch{
                    Succession.Founder=>"悟得",Succession.Lost=>f.PrivateTeaching?"身故，世间暂无人掌握":"身故，世间再无传人，遗下",
                    Succession.Lesson=>"受"+source+"传授，学成",Succession.Ruin=>"寻得"+source+"遗迹，续传",
                    Succession.Soul=>"夺舍转生，承前身"+source+"所学",Succession.Shared=>"与"+(t.Receipt is {Partner:>0} r?Who(r.Partner):source)+"同参",
                    Succession.SectLibrary=>"研读"+Dynasties[library].Name+"藏书阁抄本，学成",
                    Succession.PersonalCopy=>"研读"+source+"抄本，习得",Succession.Treasury=>"自天道宝阁习得",_=>"习得"};
                yield return new(t.Tick,t.Site,t.Name+verb+"《"+f.Name+"》","功法",t.Person,library,Second:t.Source,Law:f.Id){GeoEdition=t.GeoEdition};
            }
        }
    }

    static string NoSurvivingDefense(int defenders)=>
        (defenders==0?"守方未派兵":"守方出战者全部阵亡")+"，攻方未能占住据点";

    // The bundled long-running worlds predate the short ledger. Keep their real
    // opening and outcome, without inferring troop counts from repeated sorties.
    internal void CondenseRecords(){
        // The old report called any uncompleted capture a repulse, including
        // empty defenses. Both ledgers must agree with the recorded casualties.
        for(int i=0;i<Annals.Count;i++){
            var entry=Annals[i];
            if(entry.War is not {} totals||totals.Defenders!=totals.LostB||!Dynasties.TryGetValue(entry.Peer,out var peer))continue;
            string claim=peer.Name+"守住据点，击退来敌";
            if(!totals.Result.StartsWith(claim,StringComparison.Ordinal))continue;
            string outcome=NoSurvivingDefense(totals.Defenders)+totals.Result[claim.Length..];
            Annals[i]=entry with{Text=entry.Text.Replace(totals.Result,outcome),War=totals with{Result=outcome}};
        }
        Duels.RemoveAll(d=>d.Motive==DuelMotive.War);
        for(int i=0;i<Duels.Count;i++){
            var d=Duels[i];
            if(d.Rounds.Count>0||d.Chase!=null||d.Attack!=NoBlow||d.Reply!=NoBlow)Duels[i]=OutcomeOnly(d);
        }
        if(!Annals.Exists(e=>e.Campaign>0&&e.Category is not ("宣战" or "战果")))return;
        var active=Campaigns.ToDictionary(c=>c.Id);
        var edges=new Dictionary<int,(int First,int Last)>();
        for(int i=0;i<Annals.Count;i++){
            int id=Annals[i].Campaign;
            if(id!=0)edges[id]=(edges.TryGetValue(id,out var pair)?pair.First:i,i);
        }
        var brief=new List<Annal>(Annals.Count);
        for(int i=0;i<Annals.Count;i++){
            var e=Annals[i];
            if(e.Campaign==0||e.Category=="宣战"||e.War!=null){brief.Add(e);continue;}
            var edge=edges[e.Campaign];
            if(i==edge.First){
                string note=active.TryGetValue(e.Campaign,out var c)?
                    $"{Dynasties[e.Court].Name}因{c.Cause}向{Dynasties[e.Peer].Name}宣战":e.Text.Split('。')[0];
                brief.Add(e with{Category="宣战",Text=note});
            }else if(i==edge.Last&&!active.ContainsKey(e.Campaign)){
                string message=e.Text.Split('。')[0];
                int at=e.Text.LastIndexOf("阵亡",StringComparison.Ordinal);
                if(at>=0)message+="。"+e.Text[at..];
                brief.Add(e with{Category="战果",Text=message});
            }
        }
        Annals=brief;
    }

    internal void RestoreDynasty(){
        void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){
            if(!ok)throw new InvalidDataException("宗门源流、外交战事或编年记录不符");
        }
        Require(Dynasties!=null&&Dynasties.Count==NextSectId-1&&CampaignSeq>=0&&Campaigns!=null&&Borders!=null&&Annals!=null);
        bool Court(int id)=>id==0||Dynasties.ContainsKey(id);
        bool Person(int id)=>id==0||KnownId(id);
        foreach(var (id,d) in Dynasties)Require(d!=null&&id==d.Id&&id>0&&id<NextSectId&&ValidSite(d.Site)&&!string.IsNullOrWhiteSpace(d.Name)
            &&d.Founded>=0&&d.Founded<=Tick&&KnownId(d.Founder)&&Court(d.Origin)&&d.Origin<id);
        foreach(var s in Sects.Values)Require(Dynasties.TryGetValue(s.Id,out var d)&&d.Name==s.Name&&d.Founder==s.Founder&&
            d.Origin==s.OriginId&&d.Site==s.Site&&d.Founded==s.Founded);
        Dictionary<int,Annal>? pendingGifts=null;
        long last=0;
        foreach(var e in Annals){
            Require(e!=null&&e.Tick>=last&&e.Tick<=Tick&&ValidSite(e.Site)&&Court(e.Court)&&Court(e.Peer)&&Person(e.Person)&&Person(e.Second)
                &&e.Campaign>=0&&e.Campaign<=CampaignSeq&&!string.IsNullOrEmpty(e.Text)&&e.Kind is "宗门" or "两宗" or "战事" or "秘境" or "人物" or "山野");
            Require(e.OtherCourts==null||e.OtherCourts.All(id=>id>0&&Court(id)));
            if(e.Kind=="两宗"){
                if(e.Category=="送礼")Require(e.Court>0&&e.Peer>0&&e.Court!=e.Peer&&e.Person>0&&
                    (pendingGifts??=[]).TryAdd(e.Court,e));
                else if(e.Category is "辞礼" or "收礼" or "退还")Require(pendingGifts!=null&&
                    pendingGifts.Remove(e.Court,out var sent)&&sent.Peer==e.Peer&&sent.Person==e.Person);
            }
            if(e.War is {} t)Require(e.Campaign>0&&e.Category=="战果"&&t.Attackers is >=0 and <=48&&t.Defenders is >=0 and <=48&&
                t.Aid is {Length:<=24}&&t.Aid.All(x=>x!=null&&x.Sect!=e.Court&&x.Sect!=e.Peer&&Dynasties.ContainsKey(x.Sect)&&
                    x.Sent is >=1 and <=24&&x.Fallen>=0&&x.Fallen<=x.Sent&&x.Coins>=0&&x.Goods>=0)&&
                t.Aid.Select(x=>x.Sect).Distinct().Count()==t.Aid.Length&&t.Aid.Sum(x=>x.Sent)<=Math.Min(24,t.Defenders)&&
                t.Defenders-t.Aid.Sum(x=>x.Sent)<=24&&t.Aid.Sum(x=>x.Fallen)<=t.LostB&&
                t.LostB-t.Aid.Sum(x=>x.Fallen)<=t.Defenders-t.Aid.Sum(x=>x.Sent)&&
                ValidWingReport(e,t)&&t.LostA>=0&&t.LostB>=0&&t.LostA<=t.Attackers&&t.LostB<=t.Defenders&&t.Result!=null&&t.Cause!=null);
            last=e.Tick;
        }
        foreach(var x in Crossings)Require(Court(x.Sect)&&KnownId(x.Person)&&!string.IsNullOrWhiteSpace(x.Name));
        var pairs=new HashSet<(int,int)>();
        foreach(var r in Borders)Require(r!=null&&r.A!=r.B&&Sects.ContainsKey(r.A)&&Sects.ContainsKey(r.B)&&
            pairs.Add((Math.Min(r.A,r.B),Math.Max(r.A,r.B)))&&r.Trust is >=-100 and <=100&&r.Disputes>=0&&
            r.PeaceUntil>=0&&r.Next>=0&&r.Event!=null&&!(r.Allied&&r.War)&&
            r.LastDispute>=0&&r.LastDispute<=Tick&&r.InviteAfter>=0&&r.ThanksAfter>=0&&
            r.GiftAfter>=0&&r.GiftAfter<=Tick+30*Year);
        var used=new HashSet<int>();var wars=new HashSet<int>();
        Require(Borders.Count(r=>r.War)==Campaigns.Count);
        foreach(var c in Campaigns){
            Require(c!=null&&c.Id>0&&c.Id<=CampaignSeq&&wars.Add(c.Id)&&used.Add(c.Attacker)&&used.Add(c.Defender)&&
                CourtById(c.Attacker) is {} a&&CourtById(c.Defender) is {} b&&Treaty(a,b)?.War==true&&
                ValidSite(c.Site)&&Maps[Area[c.Site]].OpenGround(Cell(c.Site))&&c.Start>=0&&c.Start<=Tick&&c.Start<c.CallUntil&&c.CallUntil<c.End&&
                // A dispute resolved during FieldMonth may already have opposing
                // scouts in range when diplomacy runs later that same tick.
                (c.Clash==0?!c.Shared:c.Shared&&c.Start<=c.Clash&&c.Clash<=Tick&&c.Clash<c.End)&&
                (c.Front==-1?!ActiveDuels.Any(d=>d.CampaignId==c.Id&&d.Live!=null):
                    ActiveDuels.Any(d=>d.CampaignId==c.Id&&d.Live!=null&&d.Site==c.Front))&&
                (c.HallTarget==-1||ValidSite(c.HallTarget)&&c.Mine<0)&&(!c.Breached||c.HallTarget>=0&&c.Hold>0)&&c.LootCoins>=0&&c.LootGoods>=0&&
                c.Hold is >=0 and <100&&c.Vanguard!=null&&c.Reentries>=0&&
                c.Limit is >=1 and <=24&&c.SideA!=null&&c.SideB!=null&&c.Spent!=null&&c.ReliefLimit is >=0 and <=23&&c.Limit+c.ReliefLimit<=24&&
                ValidSiege(c)&&ValidWings(c,used)&&ValidSupport(c,used)&&ValidAlarm(c,c.AlarmA,c.SideA)&&ValidAlarm(c,c.AlarmB,c.SideB));
            int[] force=c.SideA.Concat(c.SideB).ToArray();
            Require(force.Distinct().Count()==force.Length&&force.All(KnownId)&&c.Spent.IsSubsetOf(force)&&
                c.Bouts>=0&&c.WinsA>=0&&c.WinsB>=0&&c.Deaths>=0&&c.WinsA+c.WinsB<=c.Bouts&&c.Deaths<=c.Bouts&&c.LostA>=0&&c.LostA<=c.Deaths&&c.LostA<=c.SideA.Count&&c.Deaths-c.LostA<=c.SideB.Count&&
                double.IsFinite(c.LossA+c.LossB)&&c.LossA>=0&&c.LossB>=0&&c.LossA+c.LossB<=c.Bouts+.001&&
                c.Vanguard.All(kv=>c.Spent.Contains(kv.Key)&&kv.Value is {Loss:>=0 and <1} v&&
                    (v.Loss==0?v.LastHit==0:c.Contains(v.LastHit)&&c.SideA.Contains(v.LastHit)!=c.SideA.Contains(kv.Key))&&
                    !ActiveDuels.Any(d=>d.CampaignId==c.Id&&d.First==kv.Key))&&
                c.Spent.Count+c.Reentries==(c.Shared?1:2)*(c.Bouts+ActiveDuels.Count(d=>d.CampaignId==c.Id)));
        }
        CheckCharters();
        CheckGifts(pendingGifts);
        foreach(var d in Duels.Concat(ActiveDuels)){
            Require(d.Motive==DuelMotive.War?d.CampaignId>0&&d.CampaignId<=CampaignSeq:d.CampaignId==0);
            if(d.Ongoing&&d.CampaignId>0)Require(Campaigns.Any(c=>c.Id==d.CampaignId&&ValidSite(d.Site)&&Area[c.Site]==Area[d.Site]&&
                c.Spent.Contains(d.First)&&c.Spent.Contains(d.Second)&&c.SideA.Contains(d.First)!=c.SideA.Contains(d.Second)));
        }
    }
}
