using System.Text.Json.Serialization;
using static WenXian.Sim.Lore;

namespace WenXian.Sim;

// A map keeps one current (or just finished) draw. Older editions retain only the roll of honour.
public sealed partial class MeetWorld {
    public int Map,Site=-1,ProposedCell=-1,Number;
    public bool Announced,Drawn;
    public long OpenAt=-1,NextBout;
    public List<MeetEntry> Entries=[];
    public MeetGroup[] Groups=[new(),new()];
    public List<MeetEdition> History=[];
    public int LastRank=1;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public MeetRite? Rite,Preparing,Returning;
    public long NewsAt=-1;
    public string News="";
    [JsonIgnore] public MeetBout? Running=>Groups[0].Current is {Started:>=0} a?a:
        Groups[1].Current is {Started:>=0} b?b:null;
}
public sealed partial class MeetEntry {
    public int Person,Sect,Rank;
    public long Departed=-1,Arrived=-1;
    public bool Out;
    public string Name="",Court="",Reason="";
}
public sealed class MeetGroup {
    public int Count,Next;
    public List<MeetBout> Bouts=[];
    public string Cancelled="";
    [JsonIgnore] public MeetBout? Current=>Next<Bouts.Count?Bouts[Next]:null;
}
public sealed class MeetBout {
    // Positive slots are permanent person IDs. Negative slots refer to an earlier bout (-1 is bout 0).
    public int Round,Left,Right,First,Second,Priority,Winner,Loser,Field;
    public long Started=-1,Ended=-1;
    public string Note="";
    [JsonIgnore] public string Title=>Round switch{2=>"决赛",3=>"季军赛",4=>"半决赛",_=>(Field>0?Field:Round)+" 进 "+Round/2};
}
public sealed record MeetMedal(int Rank,int Place,int Person,int Sect,string Name,string Court,int Purse,int Vault);
public sealed record MeetEdition(int Number,long Date,string Qi,string Foundation,List<MeetMedal> Medals);

public sealed partial class World {
    public List<MeetWorld> Meets=[];
    public const int MeetNotice=10*Year,MeetPeriod=100*Year;
    internal static readonly string[] MeetPrizeKeys=["meetGold","meetSilver","meetBronze","meetCourtGold","meetCourtSilver","meetCourtBronze"];
    public static string MeetRank(int rank)=>rank==0?"炼气组":"筑基组";
    public static string MeetPlace(int place)=>place switch{1=>"冠军",2=>"亚军",_=>"季军"};
    public MeetWorld? MeetAt(int map){
        foreach(var m in Meets)if(m.Map==map)return m;
        return null;
    }
    public MeetWorld EnsureMeet(int map){
        if(MeetAt(map) is {} m)return m;
        var made=new MeetWorld{Map=map};Meets.Add(made);return made;
    }
    public MeetEntry? MeetSeat(int person){
        foreach(var m in Meets)if(m.Announced)
            foreach(var e in m.Entries)if(e.Person==person&&!e.Out)return e;
        return null;
    }
    public int MeetPrize(int place,bool court)=>I(MeetPrizeKeys[(court?3:0)+place-1]);
    public bool MeetOpen(int map)=>MeetAt(map) is {Announced:true};
    void CheckMeetCalendar(int map){
        if(!Wild||IsGreatWild(map)||MeetAt(map) is {OpenAt:>=0})return;
        int n=0;
        foreach(var s in Sects.Values)if(Area[s.Site]==map&&++n==4){
            var m=EnsureMeet(map);m.OpenAt=Tick+MeetNotice;AnnounceMeet(m);return;
        }
    }
    void MeetNews(MeetWorld m,string words){
        m.NewsAt=Tick;m.News=$"{Maps[m.Map].Name} · 第{CN(m.Number)}届斗法大会　"+words;
        int site=m.Site>=0?m.Site:Sects.Values.FirstOrDefault(s=>Area[s.Site]==m.Map)?.Site??-1;
        if(site>=0)RememberEvent(site,m.News,"宗门",category:"斗法大会");
    }
    void AnnounceMeet(MeetWorld m){
        m.Number++;m.Drawn=false;m.NextBout=0;m.LastRank=1;
        m.Entries.Clear();m.Groups=[new(),new()];
        if(!EnsureMeetSite(m)){
            MeetNews(m,"本界暂无可用会址，本届停办");FinishMeet(m,"无可用会址");return;
        }
        m.Announced=true;
        MeetNews(m,Date(m.OpenAt)+"开赛，各宗选派弟子赴会");
        FillMeetSeats(m);
    }
    bool MeetEligible(Actor a,Sect s,int rank)=>a.Rank==rank&&!a.Child&&a.End>Tick&&a.Id!=s.Leader&&
        !s.Elders.Contains(a.Id)&&MemberOf(a)==s&&FightingStats(a).Health>10;
    void FillMeetSeats(MeetWorld m){
        // Only vacant offices are reconsidered. An unreachable strongest disciple still holds the seat.
        var taken=new HashSet<(int,int)>();
        foreach(var e in m.Entries)taken.Add((e.Sect,e.Rank));
        foreach(var s in Sects.Values){
            if(Area[s.Site]!=m.Map)continue;
            for(int rank=0;rank<=1;rank++){
                if(taken.Contains((s.Id,rank)))continue;
                Actor? best=null;double score=-1;
                foreach(int id in s.Roster){
                    if(Get(id) is not {} a||!MeetEligible(a,s,rank))continue;
                    double value=RaidStrength(a);
                    if(value>score||value==score&&best!=null&&id<best.Id){best=a;score=value;}
                }
                if(best==null||MeetSeat(best.Id)!=null||MeetTrips.TryGetValue(best.Id,out var trip)&&trip.Leg!=MeetLeg.Held||
                    m.Entries.Exists(x=>x.Person==best.Id))continue;
                var entry=new MeetEntry{Person=best.Id,Sect=s.Id,Rank=rank,Name=best.Name,Court=s.Name};
                m.Entries.Add(entry);
                FactOf(best,Deed.Membership,$"受{s.Name}选派，赴第{CN(m.Number)}届斗法大会{MeetRank(rank)}",personal:true);
                BeginMeetTrip(entry,m.Map,m.Site);
            }
        }
    }
    string MeetLoss(MeetWorld m,MeetEntry e){
        if(Get(e.Person) is not {} p||p.End<=Tick)return "身故";
        if(MemberOf(p) is not {} s||s.Id!=e.Sect)return "离宗";
        if(Area[s.Site]!=m.Map)return "迁出本界";
        if(p.Rank!=e.Rank)return "破境";
        return MeetEligible(p,s,e.Rank)?"":"已不具资格";
    }
    void DropMeetSeat(MeetWorld m,MeetEntry e,string why){
        if(e.Out)return;
        e.Out=true;e.Reason=why;
        if(Get(e.Person) is {} p&&p.End>Tick&&(e.Departed>=0||e.Arrived>=0||why=="破境"))
            LifeEvent(p,Deed.Contest,$"退出第{CN(m.Number)}届斗法大会{MeetRank(e.Rank)}（{why}）",
                why=="破境"?"修为既已迈过这道门槛，这一组便该让给同境的人。":
                $"这回因{why}没能打完大会。平日所练，还得另找机会印证。",tag:FactTag.MeetOutcome);
        EndMeetTrip(e);
    }
    void ReviewMeetSeats(MeetWorld m){
        bool vacancy=false;
        for(int i=m.Entries.Count-1;i>=0;i--){
            var e=m.Entries[i];
            if(e.Out||MeetLoss(m,e) is not {Length:>0} reason)continue;
            if(m.Rite is {} rite&&(rite.First==e.Person||rite.Second==e.Person))CancelMeetRite(m,e.Person);
            WithdrawRelay(m,e.Person);
            if(Get(e.Person)?.Encounter is {MeetPriority:>0} d){
                AbortMeetFight(d);
                if(m.Running is {} match)match.Started=-1;
            }
            DropMeetSeat(m,e,reason);
            if(!m.Drawn&&e.Departed<0){m.Entries.RemoveAt(i);vacancy=true;}
        }
        if(!m.Drawn&&Tick<m.OpenAt&&(vacancy||Tick%Month==0))FillMeetSeats(m);
    }
    void AdvanceMeets(){
        // Process changes before dispatch; point-in-time attendance follows all same-tick arrivals.
        foreach(var m in Meets){
            if(!m.Announced){
                if(m.OpenAt>=0&&Tick>=m.OpenAt-MeetNotice)AnnounceMeet(m);
                else continue;
            }
            if(m.Announced)ReviewMeetSeats(m);
        }
        AdvanceMeetTrips();
        foreach(var m in Meets){
            if(!m.Announced||Tick<m.OpenAt)continue;
            if(!m.Drawn)DrawMeet(m);
            AdvanceRelay(m);
            if(m.Rite!=null)AdvanceMeetRite(m);
            if(m.Rite==null&&m.Running==null&&Tick>=m.NextBout)NextMeetBout(m);
            if(m.Running!=null||m.Rite is {Leaving:true})PrepareRelay(m);
        }
    }
    internal void MeetSiteLost(MeetWorld m){
        if(!m.Announced)return;
        m.Preparing=m.Returning=null;
        m.Rite=null;
        if(m.Running is {} match&&Get(match.First)?.Encounter is {MeetPriority:>0} d)AbortMeetFight(d);
        MeetNews(m,"会址受毁，本届取消");
        FinishMeet(m,"会址受毁");
    }
    internal void RestoreMeets(){
        if(Meets==null||Meets.Count>HumanMaps||Meets.Any(m=>m==null)||Meets.Select(m=>m.Map).Distinct().Count()!=Meets.Count)
            throw new InvalidDataException("斗法大会的界别重复或缺失");
        foreach(var m in Meets){
            if((uint)m.Map>=HumanMaps||!Wild||m.Site< -1||m.Site>=0&&(!ValidSite(m.Site)||Area[m.Site]!=m.Map)||
                m.ProposedCell< -1||m.ProposedCell>=Maps[m.Map].Cells.Length||m.Groups is not {Length:2}||m.Number<0||
                m.History==null||m.Entries==null||m.History.Count!=m.Number-(m.Announced?1:0)||
                m.Announced&&(m.Site<0||m.OpenAt<0||m.OpenAt>Tick+MeetNotice||m.Drawn!=(Tick>=m.OpenAt)))
                throw new InvalidDataException("斗法大会会历异常");
            var ids=new HashSet<int>();var seats=new HashSet<(int,int)>();
            foreach(var e in m.Entries)if(e==null||e.Rank is <0 or >1||!KnownId(e.Person)||!Dynasties.ContainsKey(e.Sect)||
                !ids.Add(e.Person)||!seats.Add((e.Sect,e.Rank))||e.Departed>Tick||e.Arrived>Tick||
                e.Arrived>=0&&(e.Departed<0||e.Arrived<e.Departed))throw new InvalidDataException("大会参赛名册异常");
            foreach(var g in m.Groups){
                if(g==null||g.Bouts==null||g.Count<0||g.Count>m.Entries.Count||g.Bouts.Count>g.Count||g.Next<0||g.Next>g.Bouts.Count)
                    throw new InvalidDataException("大会组别异常");
                for(int i=0;i<g.Bouts.Count;i++){
                    var x=g.Bouts[i];bool Slot(int n)=>n<0?n>=-i:ids.Contains(n);
                    if(x==null||x.Round<2||!Slot(x.Left)||!Slot(x.Right)||x.Ended>Tick||x.Started>Tick||
                        (x.Ended>=0)!=(i<g.Next)||x.Winner!=0&&x.Winner!=x.First&&x.Winner!=x.Second||
                        x.Started>=0&&x.Priority!=x.First&&x.Priority!=x.Second)
                        throw new InvalidDataException("大会签表异常");
                }
            }
            if(m.Running is {} bout&&(Get(bout.First)?.Encounter is not {MeetPriority:>0} live||
                live.First!=bout.First||live.Second!=bout.Second||live.MeetPriority!=bout.Priority||live.Site!=m.Site))
                throw new InvalidDataException("擂台与签表不符");
            foreach(var h in m.History)if(h==null||h.Medals==null||h.Medals.Count>6||
                h.Medals.Any(r=>r==null||r.Rank is <0 or >1||r.Place is <1 or >3||r.Purse<0||r.Vault<0)||
                h.Medals.Select(x=>(x.Rank,x.Place)).Distinct().Count()!=h.Medals.Count)
                throw new InvalidDataException("大会名次或奖项重复");
        }
        RestoreMeetSites();RestoreMeetTrips();
        foreach(var m in Meets){ValidateMeetRite(m);ValidateRelay(m);}
    }
}
