using System.Text.Json.Serialization;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

public enum OutingKind { Ramble, Market, Treasure, Sect, Gift, Raid, Mountain }
public enum OutingStage { Letters, Gather, Walk, Pause }
public enum RambleAct : byte {
    Talk, Cultivate, View, Skim, Splash, Flowers, Stars, Shade, Chase, Tea,
    Wine, Chess, Qin, Poetry, Paint, Picnic, Fish, Spell=18, Race,
    Sense, Arts, Guard=25
}

// Only the world saves a trip. Recipients are free until their answer actually
// commits them. From then on each person owns their ordinary path and deadline.
public sealed class Outing {
    public OutingKind Kind;
    public OutingStage Stage;
    public int Leader,Origin,Destination,Subject,Stop;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int PendingGuest;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int ShareNext;
    public long Deadline,MarketOpens,GraceLimit;
    public string Gift="";
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public bool SelectedGift;
    public RaidPrize? Prize;
    public List<int> Members=[],Asked=[],Route=[];
    public RambleAct Activity;
    public int ViewCell=-1,Showman,Winner;
    public long PauseStart;
    public bool SkyRace;
    public int Host;
    public int Relic=-1,ForgeSect; // Reserved fields in existing v39 saves.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? Scene;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<RambleAct>? Stops;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<string>? Memories;
    [JsonIgnore] public string Title=>Kind switch {
        OutingKind.Gift=>"当面赠礼",OutingKind.Sect=>"引荐入宗",OutingKind.Treasure=>"结伴夺宝",
        OutingKind.Raid=>"合谋夺宝",OutingKind.Market=>"结伴赶集",OutingKind.Mountain=>"结伴入山",_=>"结伴游山"
    };
    [JsonIgnore] public int Target=>Stop==0?Origin:Route[Stop-1];
    [JsonIgnore] public string ActivityText=>Stage switch {
        OutingStage.Letters=>"发出邀约",OutingStage.Gather=>"相约会合",
        OutingStage.Pause=>Scene??World.RambleName(Activity),_=>Title
    };
}
public sealed partial class Actor {
    [JsonIgnore] public Outing? Party;
}

public sealed partial class World {
    public static string RambleName(RambleAct kind)=>kind switch{
        RambleAct.Talk=>"山中论道",RambleAct.Cultivate=>"同伴共修",RambleAct.View=>"登高远眺",
        RambleAct.Skim=>"打水漂",RambleAct.Splash=>"临溪戏水",RambleAct.Flowers=>"寻芳赏花",
        RambleAct.Stars=>"仰观星斗",RambleAct.Shade=>"林下纳凉",RambleAct.Chase=>"追逐嬉游",
        RambleAct.Tea=>"山间品茗",RambleAct.Wine=>"对饮小酌",RambleAct.Chess=>"对弈观棋",
        RambleAct.Qin=>"抚琴听曲",RambleAct.Poetry=>"联句吟诗",RambleAct.Paint=>"写意山水",
        RambleAct.Picnic=>"野外共食",RambleAct.Fish=>"临水垂钓",
        RambleAct.Spell=>"比试术法",RambleAct.Race=>"竞速折返",RambleAct.Sense=>"神识寻灵",
        RambleAct.Arts=>"切问功法",RambleAct.Guard=>"同伴护法",_=>"结伴游山"
    };
    public List<Outing> Outings=[];
    public string RambleDetail(Outing o)=>o.Stage==OutingStage.Pause&&o.Showman>0?
        Get(o.Showman)?.Why??o.ActivityText:o.Stage==OutingStage.Walk?RambleName(o.Activity):o.ActivityText;
    public string Companions(Outing o,int except=0)=>string.Join("、",
        o.Members.Concat(o.Asked).Where(id=>id!=except).Select(Who));
    public string OutingInfo(Outing o){
        string goal=o.Kind switch {
            OutingKind.Sect=>"引荐入宗 · "+(Sects.GetValueOrDefault(o.Destination)?.Name??"原山门"),
            OutingKind.Gift=>"当面赠礼 · "+o.Gift,
            OutingKind.Raid=>"合谋夺宝 · 图谋"+Who(o.Subject)+"的"+o.Prize?.Title,
            OutingKind.Treasure=>"结伴夺宝 · 寻"+Who(o.Subject)+"的遗物",
            _=>o.Title
        };
        string step=o.Stage switch {
            OutingStage.Letters=>"等待回音",OutingStage.Gather=>"在"+Place(o.Origin)+"会合",
            _=>$"第 {o.Stop}/{o.Route.Count} 站 · "+Place(o.Target)
        };
        if(o.Kind==OutingKind.Ramble&&o.Stage==OutingStage.Walk)
            return Who(o.Leader)+"领路 · "+step+" · 拟"+RambleName(o.Activity);
        return (o.Stage==OutingStage.Pause?o.ActivityText:goal)+" · "+step;
    }
    void RestoreOutings(){
        if(Outings==null)throw new InvalidDataException("结伴记录缺失");
        foreach(var o in Outings){
            if(o is {Kind:OutingKind.Mountain}){RestoreMountainOuting(o);continue;}
            bool changed=o is {Kind:OutingKind.Ramble}&&RestoreRetiredStop(o);
            if(o==null||!Wild||!Enum.IsDefined(o.Kind)||!Enum.IsDefined(o.Stage)||o.Gift==null||
                o.Members is not {Count:>=1 and <=8}||o.Leader!=o.Members[0]||o.Asked==null||
                o.Route==null||o.Route.Count>(o.Kind==OutingKind.Ramble?4:2)||o.Stop<0||o.Stop>o.Route.Count||
                !ValidSite(o.Origin)||!ValidSite(o.Destination)||Area[o.Destination]!=Area[o.Origin]||o.Deadline<0||
                (o.Stop==0?o.Route.Count!=0:o.Kind==OutingKind.Raid?o.Stop!=o.Route.Count:o.Kind!=OutingKind.Ramble&&o.Route.Count!=1)||
                o.Kind==OutingKind.Ramble&&!ValidRamble(o)||
                (o.Kind==OutingKind.Raid)!=(o.Prize!=null)||
                o.Kind==OutingKind.Raid&&(o.Subject<=0||o.Subject>Seq||o.Members.Contains(o.Subject)||o.Asked.Contains(o.Subject)||
                    string.IsNullOrEmpty(o.Prize!.Title)||o.Prize.Owner!=o.Subject||!Enum.IsDefined(o.Prize.Kind)||o.Prize.Kind==RaidAsset.Ransom||o.Prize.Count<=0)||
                o.Stage==OutingStage.Pause&&o.Kind!=OutingKind.Ramble||
                o.Route.Any(site=>!ValidSite(site)||Area[site]!=Area[o.Origin])||
                (o.Stage is OutingStage.Gather or OutingStage.Letters)!=(o.Stop==0)||
                (o.Stage==OutingStage.Letters?o.Members.Count!=1||o.Asked.Count==0||o.Deadline<=Tick:
                    o.Asked.Count!=0||o.Members.Count<2)||
                o.Asked.Count+o.Members.Count>(o.Kind is OutingKind.Gift or OutingKind.Sect?2:8)||
                o.Asked.Any(id=>id<=0||id>Seq||id==o.Leader)||o.Asked.Distinct().Count()!=o.Asked.Count||
                o.PendingGuest!=0&&(o.Stage!=OutingStage.Letters||o.PendingGuest!=PossessedId||!o.Asked.Contains(o.PendingGuest)||
                    o.Kind is not (OutingKind.Ramble or OutingKind.Market or OutingKind.Treasure or OutingKind.Gift or OutingKind.Sect))||
                o.SelectedGift&&o.Kind!=OutingKind.Gift||
                o.Kind==OutingKind.Gift&&(o.Gift.Length==0||o.Destination!=o.Origin)||
                o.Kind==OutingKind.Treasure&&(o.Subject<=0||o.Subject>Seq)||
                o.Kind==OutingKind.Sect&&o.Subject<=0||
                o.Kind==OutingKind.Market&&(o.Subject<0||o.Subject>Seq||o.MarketOpens<0||o.MarketOpens>Tick)||
                o.Route.Count>0&&o.Route[^1]!=o.Destination)
                throw new InvalidDataException("结伴行程异常");
            foreach(int id in o.Members){
                if(Get(id) is not {} p||p.Party!=null||p.Child||Solitary(p)||p.Plan!=null||p.Encounter!=null||
                    p.Act!=(id==o.Leader?Invite:Keep)||p.Focus!=o.Target||Area[p.Site]!=Area[o.Origin]||
                    (p.Moving?p.Target!=o.Target||o.Stage is OutingStage.Letters or OutingStage.Pause:
                        p.Site!=o.Target&&!(o.Stage==OutingStage.Walk&&id!=o.Leader&&p.Target<0&&p.Until>Tick&&
                            p.Site==(o.Stop==1?o.Origin:o.Route[o.Stop-2]))))
                    throw new InvalidDataException("同行者或落脚处异常");
                p.Party=o;
                if(changed)p.Why=o.Stage==OutingStage.Pause?"与同伴驻足，远眺山水":
                    p.Moving?"与同伴前往"+Place(o.Target)+"远眺":"在此等候同伴";
            }
        }
    }

    bool OutingFree(Actor p)=>!IsPossessed(p)&&ReadyForOuting(p);
    bool OutingExplorer(Actor p)=>Receptive(p,Explore)||RestingForLetter(p,Explore);
    bool ReadyForOuting(Actor p)=>p.Party==null&&p.Plan==null&&p.Alert==null&&!p.Mind.Interrupted&&
        p.End>Tick&&p.Cargo.Count==0&&p.TaskMine<0&&p.RescueBank<0&&!p.Refining&&
        p.TalkWith==0&&Free(p)&&!OutdoorPost(p)&&!(MemberOf(p) is {} court&&RequiredDuty(court,p));
    bool CanAsk(Actor a,Actor b)=>a!=b&&!Solitary(a)&&b.Act is Rest or Meditate&&Area[a.Site]==Area[b.Site]&&
        (Receptive(b,Keep)||RestingForLetter(b,Keep))&&ReadyForOuting(b)&&
        CanMessage(a,b.Site)&&!Shuns(a,b.Id)&&!Shuns(b,a.Id)&&
        (a.Site==b.Site||SameLand(a.Site,b.Site));
    int OutingCandidates(Actor a,Span<int> ids){
        int n=Contacts(a,ids);
        // Remember people met recently too. Many newcomers have no formal ties.
        int seen=0;
        foreach(var (id,b) in a.Links){
            if(n==ids.Length||seen++>=16)break;
            if(b.Like>0&&!ids[..n].Contains(id))ids[n++]=id;
        }
        return n;
    }
    int OutingContacts(Actor a,Span<int> ids){
        int n=OutingCandidates(a,ids),count=0;
        for(int i=0;i<n;i++)if(Get(ids[i]) is {} b&&CanAsk(a,b)&&!ids[..count].Contains(b.Id))
            ids[count++]=b.Id;
        return count;
    }
    bool CouldInvite(Actor a){
        if(!Wild||a.Mind.Bias[(int)Keep]==2||!Receptive(a,Invite)||!OutingFree(a)||
            a.Friend==0&&a.Links.Count==0&&a.Teacher==0&&a.Pupils.Count==0&&a.Family==null)return false;
        Span<int> ids=stackalloc int[16];
        // A preview only needs existence. The actual invitation still builds
        // and ranks the complete list at execution time.
        int n=OutingCandidates(a,ids);
        bool isolated=false;
        for(int i=0;i<n;i++){
            if(Get(ids[i]) is not {} p||!CanAsk(a,p))continue;
            if(!isolated){
                if(NearbyWalk(Maps[Area[a.Site]],Cell(a.Site),Math.Min(8,I("radius")))>=0)return true;
                isolated=true;
            }
            if(CanOfferGift(a,p)||CanOfferSect(a,p))return true;
        }
        return false;
    }
    // Decide on a real objective only after the Invite node wins. Inspecting
    // someone's mind never picks a route, creates a site or spends randomness.
    bool SuggestOuting(Actor a,MindFrame f,Actor? visit=null){
        if(Solitary(a)||visit!=null&&Solitary(visit))return false;
        Span<int> ids=stackalloc int[16];
        int n=OutingContacts(a,ids);
        if(n==0)return false;
        var guests=new List<Actor>(n);
        for(int i=0;i<n;i++)guests.Add(Get(ids[i])!);
        if(visit!=null){
            guests.RemoveAll(p=>p.Site!=a.Site);
            if(!guests.Contains(visit))guests.Add(visit);
        }
        int Score(Actor b)=>b==visit?1000:a.Affinity(b.Id)+b.Affinity(a.Id)+
            (a.Site==b.Site?40:0)+(Friendly(a,b)?25:0)+(a.Family?.Mate==b.Id?35:a.Beloved==b.Id?20:0);
        guests=guests.OrderByDescending(Score).ToList();
        var o=new Outing{Leader=a.Id,Origin=a.Site,Destination=a.Site};
        Actor? one=null;
        if(visit==null){
            var treasure=Receptive(a,Explore)?FindOutingTreasure(a):null;
            if(treasure is {} loot&&SameLand(a.Site,loot.Site)&&guests.Any(OutingExplorer)&&
                Chance(PersonalChance(80,a,Explore))){
                o.Kind=OutingKind.Treasure;o.Subject=loot.Owner;o.Destination=loot.Site;
                guests.RemoveAll(p=>!OutingExplorer(p));
            }else if(MemberOf(a) is {} sect&&(sect.Site==a.Site||SameLand(a.Site,sect.Site))&&
                guests.Find(p=>CanOfferSect(a,p)) is {} novice&&Chance(PersonalChance(54,a,Invite))){
                o.Kind=OutingKind.Sect;o.Subject=sect.Id;o.Destination=sect.Site;one=novice;
            }else if(guests.Find(p=>CanOfferGift(a,p)) is {} recipient&&
                Chance(PersonalChance(56,50,a.Temper.Giving))){
                o.Kind=OutingKind.Gift;o.Gift=OfferedGiftName(a,recipient);one=recipient;
            }
        }
        if(FairsEnabled&&o.Kind==OutingKind.Ramble&&C("fairVisit")>0&&Fairs.Find(m=>m.Open&&m.Site!=a.Site&&
            m.Informed.Contains(a.Id)&&SameLand(a.Site,m.Site)) is {} market&&Chance(C("fairVisit"))){
            o.Kind=OutingKind.Market;o.Destination=market.Site;o.Subject=market.Host;o.MarketOpens=market.Opens;
        }
        if(o.Kind==OutingKind.Ramble&&NearbyWalk(Maps[Area[a.Site]],Cell(a.Site),Math.Min(8,I("radius")))<0)
            return false;
        // A friend can introduce nearby companions. Only consider people
        // already within sight, after an invitation to a known person exists.
        if(one==null&&visit==null&&guests.Count<I("outingSize")-1){
            int radius=Math.Min(Sense(a),5);
            int offset=People.Count<=512?0:(int)((a.Id+Tick/Month)%People.Count);
            for(int i=0;i<Math.Min(People.Count,512);i++){
                if(guests.Count>=I("outingSize")-1)break;
                var p=People[(i+offset)%People.Count];
                if(p==a||!Within(a,p,radius)||p.Hidden&&!a.Pierced.GetValueOrDefault(p.Id)||
                    guests.Contains(p)||!CanAsk(a,p)||o.Kind==OutingKind.Treasure&&!OutingExplorer(p))continue;
                if(Within(a,p,1)||guests.Any(q=>q.Links.ContainsKey(p.Id))||(MemberOf(a) is {} home&&MemberOf(p)==home)||
                    Chance(PersonalChance(48,a,Talk)))guests.Add(p);
            }
        }
        if(one!=null)o.Asked.Add(one.Id);
        else foreach(var p in guests){
            if(o.Asked.Count>=I("outingSize")-1)break;
            if(o.Asked.All(id=>!Shuns(p,id)&&!Shuns(Get(id)!,p.Id)))o.Asked.Add(p.Id);
        }
        if(o.Asked.Count==0)return false;
        SendOuting(a,o,f);
        if(visit!=null)GatherOuting(o,a);
        return true;
    }
    void ContinueVisit(Actor a,Actor host){
        if(!Wild||!CanAsk(a,host)||!CouldInvite(a)||
            NearbyWalk(Maps[Area[a.Site]],Cell(a.Site),Math.Min(8,I("radius")))<0)return;
        Observe(a,response);
        if(Choose(response)!=Invite)return;
        var f=a.Mind.Accept(ref response);
        f.Choice=Invite;f.Guided=a.Mind.Guided=false;
        SuggestOuting(a,f,host);
    }
    internal void SendOuting(Actor a,Outing o,MindFrame f){
        if(Solitary(a))return;
        o.Asked.RemoveAll(id=>Get(id) is {} guest&&Solitary(guest));
        if(o.Asked.Count==0)return;
        int delay=1;
        foreach(int id in o.Asked)if(Get(id) is {} p&&p.Site!=a.Site)
            delay=Math.Max(delay,I("messageWait")*Month+LetterLag(a,p,Tick));
        o.Members.Add(a.Id);o.Deadline=Tick+delay;
        Outings.Add(o);a.Party=o;a.Focus=a.Site;a.Target=-1;
        string names=Companions(o,a.Id);
        string why=o.Kind switch{
            OutingKind.Gift=>"约"+names+"相见，想送一份"+o.Gift,
            OutingKind.Sect=>"邀"+names+"同去"+MemberOf(a)?.Name+"，为其引荐",
            OutingKind.Raid=>"觊觎"+Who(o.Subject)+"的"+o.Prize!.Title+"，自忖不敌，邀"+names+"合力夺宝",
            OutingKind.Treasure=>"邀"+names+"结伴夺宝，寻找"+Who(o.Subject)+"的遗物",
            _=>"邀"+names+o.Title
        };
        Set(a,Invite,delay,why);
        f.Motive=why;f.Reason=why;
        FactOf(a,Deed.Petition,why,o.Asked[0],personal:true);
    }
    bool AnswerOuting(Actor a,Actor p,Outing o){
        if(IsPossessed(p)||!CanAsk(a,p)||o.Kind==OutingKind.Treasure&&!Receptive(p,Explore))return false;
        if(o.Kind==OutingKind.Mountain&&(p.Wards is {Count:>0}||!SameLand(p.Site,o.Origin)))return false;
        bool willing=o.Kind switch{
            OutingKind.Raid=>Get(o.Subject) is {} target&&WillJoinRaid(a,p,target,o.Prize!),
            OutingKind.Sect=>MemberOf(a)?.Id==o.Subject&&WillVisitSect(a,p),
            OutingKind.Gift=>MatchesOutingGift(a,p,o)&&WillTakeGift(a,p,o),
            _=>p.Mind.Bias[(int)Keep]==1||Chance(PersonalChance(Math.Clamp(
                (o.Kind==OutingKind.Mountain?68:60)+p.Affinity(a.Id)*.19+
                (p.Links.GetValueOrDefault(a.Id)?.Trust??0)*.1+Gratitude(p,a.Id)*.4-Doubt(p,a.Id)-
                (p.Rank<4&&p.Xp>=Need(p)?40:0),5,97),p,o.Kind==OutingKind.Treasure?Explore:Invite))
        };
        if(!willing)return false;
        Observe(p,response,null,a);
        if(Choose(response)!=Keep)return false;
        var frame=p.Mind.Accept(ref response);
        frame.Choice=Keep;
        frame.Guided=p.Mind.Guided=false;
        frame.Reason=frame.Motive="应"+a.Name+"之邀，"+o.Title;
        return true;
    }
}
