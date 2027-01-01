namespace WenXian.Sim;

public sealed partial class Sect {
    public int Site,Founder,Leader,Pills;
    public string Name="";
    public long Founded,Produced,ReceivedPills;
}

public sealed partial class World {
    // Preserve council order across removals and saves. A hash table may reuse
    // extinct seats for later foundations only on the uninterrupted timeline.
    public OrderedDictionary<int,Sect> Sects=new();
    readonly Dictionary<int,(Sect sect,Building? room)> members=new();
    public Sect? MemberOf(Actor a)=>members.GetValueOrDefault(a.Id).sect;
    public Building? Residence(Actor p){
        if(!members.TryGetValue(p.Id,out var entry))return null;
        return entry.room??(entry.sect.Leader==p.Id&&!p.CaveHome?entry.sect.Buildings.Find(b=>b.Kind==Hall.Main):null);
    }
    public bool InResidence(Actor p){
        if(p.Encounter!=null||p.Site!=p.Home||p.Act is not (Work.Rest or Work.Meditate or Work.Retreat or Work.Calm or Work.Heal)||
            Residence(p) is not {} b)return false;
        // The outdoor approach may be a neighbouring cell. Use the same
        // occupied room as the map, excluding guards and public workshops.
        if(Wild)return IndoorAt(p) is {} inside&&inside.Room==b&&inside.Site==MemberOf(p)!.Site;
        var m=Maps[Area[p.Site]];
        return m.CellAt(p.X,p.Y)==b.Cell(m,MemberOf(p)!.Site);
    }
    public Sect? Leads(Actor a)=>MemberOf(a) is {} s&&s.Leader==a.Id?s:null;
    public Sect? LocalSect(Actor a)=>Wild?Sects.Values.FirstOrDefault(s=>AtSect(a,s)):Sects.GetValueOrDefault(a.Site);
    public string Lodging(Actor p)=>members.TryGetValue(p.Id,out var entry)?
        entry.room?.Title??(p.CaveHome?"个人洞府":entry.sect.Leader==p.Id&&entry.sect.Has(Hall.Main)?"宗门大殿":"暂无房舍"):p.Cave>=0?"个人洞府":"";
    public string PositionInSect(Actor p)=>members.TryGetValue(p.Id,out var entry)?
        entry.sect.Leader==p.Id?"宗主":entry.sect.Elders.Contains(p.Id)||entry.room?.Kind==Hall.Elder?"长老":entry.sect.Direct.ContainsKey(p.Id)?"亲传弟子":"弟子":"";
    bool Exists(Sect s)=>Sects.GetValueOrDefault(s.Site)==s;
    public bool CanFound(Actor a)=>Get(a.Id)==a&&!IsGreatWild(Area[a.Site])&&a.Rank>=1&&Free(a)&&a.Plan==null&&a.End>Tick&&
        !members.ContainsKey(a.Id)&&!Sects.ContainsKey(a.Site)&&(!Wild||a.Available>=FoundingCost&&!HasFoundingCommitment(a)&&CanBuild(a,a.Site));
    void Register(Sect s,Actor p,Building? room,bool founding=false){
        members.Add(p.Id,(s,room));room?.Residents.Add(p.Id);
        if(Wild){
            foreach(var f in Funds.Where(f=>f.Founders.Contains(p.Id)||PublicPartnerOf(f,p)).ToArray())Withdraw(f,p);
            if(s.Roster.Add(p.Id)){s.Joined.Add(p.Id,Tick);p.Belonging=I(founding?"foundLoyalty":"joinLoyalty");}
            if(room?.Kind==Hall.Elder)s.Elders.Add(p.Id);
            p.CaveHome=room==null&&(p.Id!=s.Leader||s.Declining)&&p.Cave>=0;
            if(!p.Moving&&p.Site==s.Site)foreach(var n in s.Intel.Values)LearnMine(p,n);
            ConsultSurveyBook(s,p);
            SyncHome(p);return;
        }
        p.Home=s.Site;if(!p.Moving&&p.Site==s.Site)p.Journey=0;
    }
    internal static int FoundingLook(int seed,int founder,int site)=>
        (int)(IdentityRoll(seed,founder,unchecked(0x43540000+site))%Sect.Looks);
    public bool FoundSect(Actor a){
        if(!CanFound(a))return false;
        return OpenCourt(a);
    }
    public string AdmissionBlock(Sect s,Actor p,bool elder=false){
        if(!Exists(s)||s.Leader==0)return "宗主空缺";
        if(!s.Has(Hall.Main))return "宗门大殿尚未落成";
        if(!HasKit(p)||!Free(p)||!AtSect(p,s)||p.Plan!=null)return "需本人在本地且空闲";
        if(members.TryGetValue(p.Id,out var existing)&&(!elder||existing.sect!=s||existing.sect.Elders.Contains(p.Id)||p.Id==s.Leader||!Wild&&existing.room?.Kind!=Hall.Dorm))
            return "已有宗门职分";
        if(elder&&p.Rank<1)return "长老须达到筑基";
        if(Wild&&!elder&&AcceptsCave(p))return "";
        if(Wild&&elder&&s.Elders.Count>=4)return "已有四位长老";
        var kind=elder?Hall.Elder:Hall.Dorm;
        return s.Vacancy(kind)!=null?"":s.Has(kind)?Sect.Title(kind)+"已住满":Sect.Title(kind)+"尚未落成";
    }
    public bool Admit(Sect s,Actor p,bool elder=false){
        if(AdmissionBlock(s,p,elder)!="")return false;
        if(members.Remove(p.Id,out var prior))prior.room?.Residents.Remove(p.Id);
        var room=Wild&&!elder&&AcceptsCave(p)?null:s.Vacancy(elder?Hall.Elder:Hall.Dorm);
        if(elder)EndSeat(s,p,"升任长老");
        Register(s,p,room);if(elder&&Wild)Attach(p,6);
        FactOf(p,Deed.Membership,(elder?"出任":"拜入")+s.Name+(elder?"长老":"门下")+"，入住"+Lodging(p),s.Leader);
        Think(p,VoiceTopic.Member,s.Name);
        FillDirect(s);
        return true;
    }
    void SeatLeader(Sect sect,Actor successor,string mandate=""){
        if(sect.SiteWork?.Builder==successor.Id)StandDown(sect,successor);
        if(members.Remove(successor.Id,out var prior))prior.room?.Residents.Remove(successor.Id);
        EndSeat(sect,successor,"接掌宗门");
        sect.Refusals.Clear();sect.Elders.Remove(successor.Id);sect.Leader=successor.Id;Register(sect,successor,null);
        if(Wild){Attach(successor,8);NewChancellor(sect);}
        string news=mandate+"接掌"+sect.Name+"，"+(sect.Has(Hall.Main)?"入住宗门大殿":sect.Declining?"主持重建":"续建宗门大殿");
        CourtEvent(sect,successor.Name+news,successor.Id,category:"继位");
        if(Wild){SuccessionTies(sect,successor);InheritCharters(sect,successor);}
        FactOf(successor,Deed.Succession,news,major:true,personal:true);
        TurningPoint(successor,VoiceTopic.Leader,sect.Name);
        FillDirect(sect);
    }
    void HandOverSect(Actor prior){
        if(!members.Remove(prior.Id,out var entry))return;
        if(entry.sect.WildCourt){
            entry.room?.Residents.Remove(prior.Id);
            LostMember(entry.sect,prior);
            return;
        }
        entry.sect.Roster.Remove(prior.Id);entry.sect.Elders.Remove(prior.Id);
        if(entry.sect.Leader!=prior.Id){entry.room?.Residents.Remove(prior.Id);return;}
        var sect=entry.sect;sect.Leader=0;
        Actor? heir=null;
        void Consider(int id){
            if(Get(id) is not {Rank:>=1} p||p.End<=Tick||p==prior||MemberOf(p) is {} home&&home!=sect)return;
            if(heir==null||p.Rank>heir.Rank)heir=p;
        }
        foreach(int id in prior.Pupils)Consider(id);
        if(heir==null)foreach(int id in sect.Roster)Consider(id);
        if(heir==null)foreach(var b in sect.Buildings)foreach(int id in b.Residents)Consider(id);
        if(heir!=null)SeatLeader(sect,heir);
    }
    public string ForgeBlock(Sect sect){
        if(!Exists(sect))return "无此宗门";
        if(!sect.Has(Hall.Alchemy)||!sect.Has(Hall.Store))return "炼丹房尚未落成";
        if(Get(sect.Leader) is not {Rank:>=1} leader)return "宗主空缺，炼丹房暂歇";
        if(sect.Pills>=I("sectStock"))return "库房储丹已满";
        if(!Free(leader)||!AtSect(leader,sect)||leader.Plan!=null)return "需宗主在场并有空闲";
        if(leader.Available<I("pillCost")&&(!sect.WildCourt||Spendable(sect)<I("pillCost")-leader.Available))return "宗主灵石不足";
        return "";
    }
    public bool ForgePill(Sect sect){
        if(ForgeBlock(sect)!="")return false;
        var leader=Get(sect.Leader)!;
        int cost=I("pillCost");
        if(leader.Available<cost&&!AskCash(sect,leader,cost-leader.Available,"炼丹",true))return false;
        leader.Stones-=cost;
        sect.Pills++;sect.Produced++;
        FactOf(leader,Deed.ForgePill,$"出资{cost}灵石，助{sect.Name}炼丹房炼成筑基丹一颗，存入库房");
        return true;
    }
    void SectYear(){
        double chance=C("sectChance");
        // Between successful charters the annual pass changes only personal
        // decisions. Count residents and vacancies once per map in that span.
        bool?[]? demand=Wild&&chance>0?new bool?[Maps.Length]:null;
        if(chance>0)foreach(var p in People){
            if(IsPossessed(p)||p.Rank<1||!Free(p)||p.Plan!=null)continue;
            if(Wild){
                if(MemberOf(p)==null&&LocalSect(p)==null&&ConsiderFounding(p,demand))Array.Clear(demand!);
                continue;
            }
            var existing=LocalSect(p);
            if(existing?.Leader>0||existing?.WildCourt==true||MemberOf(p) is {} own&&own!=existing)continue;
            double interest=chance*(1+.5*(p.Rank-1))*(p.Aim==Aspiration.FoundCourt?2.5:p.Goal==3?2:1);
            if(IdentityRoll(Seed,p.Id,unchecked(301+(int)(Tick/Year)))%10000>=100*interest)continue;
            if(existing==null)FoundSect(p);else SeatLeader(existing,p);
        }
        foreach(var s in Sects.Values){
            if(s.WildCourt)CourtPayday(s);
            if(s.Leader==PossessedId&&PossessedId!=0)continue;
            ForgePill(s);
            if(s.Leader==0||s.Vacancy(Hall.Elder)==null||s.Elders.Count==4)continue;
            var pupil=s.Buildings.Where(b=>b.Kind==Hall.Dorm).SelectMany(b=>b.Residents)
                .Select(id=>Get(id)!).Where(p=>!IsPossessed(p)&&p.Rank>=1&&AtSect(p,s)&&Free(p)&&p.Plan==null)
                .OrderByDescending(p=>p.Rank).FirstOrDefault();
            if(pupil!=null)Admit(s,pupil,true);
        }
    }
    internal void RestoreSects(){
        members.Clear();ruinedHalls.Clear();
        courtsById.Clear();
        if(NextSectId<=0)throw new InvalidDataException("宗门编号异常");
        foreach(var (site,s) in Sects){
            void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool ok){
                if(!ok)throw new InvalidDataException("宗门营建、居所或公产异常");
            }
            Require(ValidSite(site)&&s.Id>0&&s.Id<NextSectId&&courtsById.TryAdd(s.Id,s)&&s.OriginId>=0&&s.OriginId<s.Id);
            Require(s.FlagStyle==0||SectFlags.Contains(s.FlagStyle));
            RestoreCourt(s,site);CheckSuccession(s);
        }
    }
}
