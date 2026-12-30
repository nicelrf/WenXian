using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public sealed partial class World {
    // Capture the titles and affiliations before death, succession, a change of name or a split.
    static string TitleAt(Actor a,Sect? sect)=> (sect?.Name??"散修")+
        (sect?.Leader==a.Id?"宗主":"")+a.Name+"（"+Ranks[a.Rank]+"）";

    // Four attainable ranks per world. Persist the baseline even for a world
    // whose original archive omitted early breakthroughs.
    public uint? AttainedRanks;
    static uint RankBit(int map,int rank)=>1u<<(map*4+rank-1);
    void RecordAscent(Actor a,string why){
        if(AttainedRanks==null){
            uint known=0;
            foreach(var e in Annals){
                int rank=Array.IndexOf(Ranks,e.Category);
                if(rank>0)known|=RankBit(Area[e.Site],rank);
            }
            // A world started before first ascents were archived can already have
            // advanced cultivators. Never award their milestone to a later arrival.
            if(Tick>0&&known==0){
                void Seen(int site,int rank){for(int n=1;n<=rank;n++)known|=RankBit(Area[site],n);}
                foreach(var p in People)if(p!=a)Seen(p.Site,p.Rank);
                foreach(var p in Past.Values)Seen(p.Site,p.Rank);
            }
            AttainedRanks=known;
        }
        uint bit=RankBit(Area[a.Site],a.Rank);
        bool first=(AttainedRanks.Value&bit)==0;
        AttainedRanks|=bit;
        if(a.Rank<2&&!first)return;
        var s=MemberOf(a);
        string name=(s?.Name??"散修")+(s?.Leader==a.Id?"宗主":"")+a.Name;
        RememberEvent(a.Site,name+why+(first?"，开本界"+Ranks[a.Rank]+"先河":""),"人物",a.Id,s?.Id??0,category:Ranks[a.Rank]);
    }
    void RecordPassing(Actor a,string reason,Sect? home,bool chief,Actor? killer,Campaign? war){
        if(!chief&&a.Rank<2&&killer==null&&!a.Star)return;
        var other=killer==null?null:MemberOf(killer);
        bool old=reason=="寿元已尽"&&killer==null;
        string outcome;
        if(killer!=null){
            if(war==null)CourtEncounter(killer,a,$"{killer.Name}在交手中击杀{a.Name}",-12);
            string action=war!=null?"在宗战中":reason.StartsWith("为师寻仇")?"为师寻仇时":
                reason.StartsWith("被仇家")||reason.StartsWith("寻仇时")?"寻仇一战中":reason.StartsWith("夺财不成")?"夺财未遂，":
                reason.StartsWith("遭人夺财")?"遇劫时":"";
            outcome=action+"被"+TitleAt(killer,other)+(killer.Rank<a.Rank?"越境击杀":"击杀");
        }else outcome=old?"寿尽坐化":reason=="溺亡"?"落水溺亡":reason;
        string category=chief||a.Rank>=2?(old?"坐化":"陨落"):"细记";
        RememberEvent(a.Site,TitleAt(a,home)+outcome+"，享年"+CN(a.Age(Tick))+"岁","人物",
            a.Id,home?.Id??0,other?.Id??0,killer?.Id??0,category:category);
    }

    // For the existing long-run saves only. New records carry the consequence explicitly.
    // Do not infer a seizure, cause of death or first ascent from incomplete old data.
    Annal? EarlierEvent(Annal e,Dictionary<(long,int),Annal> losses){
        string text=e.Text;
        if(e.Kind=="人物"){
            if(text.Contains("立旗占领"))return e with{Category="立旗",Text=text.Replace(" · 抵达山脚，为","为")};
            for(int i=2;i<Ranks.Length;i++)if(text.EndsWith("晋入"+Ranks[i]))
                return e with{Category=Ranks[i],Text=(e.Court>0?Dynasties[e.Court].Name:"")+text};
            if(Past.TryGetValue(e.Person,out var p)&&p.Tick==e.Tick&&p.Rank>=2&&text.Contains("卒于")&&!losses.ContainsKey((e.Tick,e.Person)))
                return e with{Category=text.Contains("寿元已尽")?"坐化":"陨落",Text=Ranks[p.Rank]+"修士"+text};
            return null;
        }
        if(e.Kind is not ("宗门" or "两宗"))return null;
        if(losses.TryGetValue((e.Tick,e.Person),out var death)&&e==death&&Past.TryGetValue(e.Person,out var d)){
            string title=Dynasties[e.Court].Name+"宗主"+d.Name+"（"+Ranks[d.Rank]+"）";
            string detail=d.Killer!=0?"被"+Who(d.Killer)+"击杀":"辞世";
            var note=Annals.Find(x=>x.Tick==e.Tick&&x.Person==e.Person&&x.Kind=="人物"&&x.Text.Contains("卒于"));
            if(note!=null)detail=note.Text[(note.Text.IndexOf(" · ",StringComparison.Ordinal)+3)..];
            return e with{Category=detail.Contains("寿元已尽")?"坐化":"陨落",Text=title+detail,Second=d.Killer,Site=d.Site};
        }
        string label=text.Contains("分宗，")?"分宗":text.Contains("开创")?"开宗":text.EndsWith("灭宗")?"灭宗":
            text.Contains("接掌")&&!text.Contains("暂无")?"继位":text.Contains("复宗开门")?"复宗":
            text.Contains("迁宗至")?"迁宗":text.Contains("陷入衰败")?"衰败":text.Contains("缔结")?"结盟":
            text.EndsWith("解散")?"盟散":text.EndsWith("为盟主")?"盟主":"";
        return label==""?null:e with{Category=label};
    }
    IEnumerable<Annal> WorldHistory(int map){
        bool Here(int site)=>map<0||Area[site]==map;
        var losses=new Dictionary<(long,int),Annal>();
        foreach(var e in Annals)
            if(e.Category==""&&e.Kind=="宗门"&&e.Text.EndsWith("辞世"))losses[(e.Tick,e.Person)]=e;
        var result=new List<Annal>();
        foreach(var raw in Annals){
            if(raw.Category=="细记"||raw.Kind=="两宗"&&raw.Category is "送礼" or "收礼" or "辞礼" or "退还")continue;
            var e=raw.Category==""?EarlierEvent(raw,losses):raw;
            if(e==null||!Here(e.Site))continue;
            string text=e.Text;
            if(e.War is {} war){
                text+="。因"+war.Cause+"起兵，攻方出动"+war.Attackers+"人，守方出动"+war.Defenders+"人";
                if(war.Wings.Length>0)text+="，协攻有"+string.Join("、",war.Wings.Select(x=>Dynasties[x.Sect].Name+x.Sent+"人"));
                if(war.Aid.Length>0)text+="，其中"+string.Join("、",war.Aid.Select(x=>Dynasties[x.Sect].Name+"派援军"+x.Sent+"人"));
            }
            string location=EventPlace(e);
            result.Add(e with{Text=text.Contains(location)?text:location+"　"+text});
        }
        // Compare arrival times, not the order of departure. The reverse route is the same pair.
        var first=new Dictionary<(int,int),Crossing>();
        foreach(var x in Crossings){
            if(x.Mode!=Way.Flight||x.End<0||x.Result!="抵达")continue;
            int a=Area[x.From],b=Area[x.To];if(a==b)continue;
            var key=(Math.Min(a,b),Math.Max(a,b));
            if(!first.TryGetValue(key,out var prior)||x.End<prior.End)first[key]=x;
        }
        foreach(var x in first.Values){
            if(!Here(x.From)&&!Here(x.To))continue;
            string traveller=(x.Sect>0?Dynasties[x.Sect].Name:"")+x.Name;
            result.Add(new(x.End,x.To,traveller+"自"+AtEdition(x.From,x.GeoStart)+"遁空抵达"+AtEdition(x.To,x.GeoEnd)+"，两界之间首次有人飞渡成功",
                "跨界",x.Person,x.Sect,Crossing:x.Id,Category:"首渡"){GeoEdition=x.GeoEnd});
        }
        // Only a break in the living lineage and the first actual recovery merit world entries.
        foreach(var law in Laws){
            Transmission? lost=null;
            foreach(var t in law.Lineage){
                bool last=t.Kind==Succession.Lost;
                if(!last&&lost==null)continue;
                if(t.Tick>=0&&Here(t.Site)){
                    string name="《"+law.Name+"》";
                    int court=t.Kind==Succession.SectLibrary?law.Editions![t.Edition-1].Sect:0;
                    string how=t.Kind switch{
                        Succession.Ruin=>"从"+t.SourceName+"留下的遗迹中寻回",
                        Succession.PersonalCopy=>"从"+t.SourceName+"的抄本中重得",
                        Succession.SectLibrary=>"研读"+Dynasties[court].Name+"藏书阁抄本，学成",
                        Succession.Lesson=>"习得"+t.SourceName+"先前所授的",
                        Succession.Shared=>"与同伴共参遗法，学成",
                        Succession.Treasury=>"从天道宝阁重得",_=>"重新习得"};
                    string gap=lost is {Tick:>=0}&&t.Tick-lost.Tick>=Year?"失传"+((t.Tick-lost.Tick)/Year)+"年后，":"";
                    string note=last?name+"最后一位传人"+t.Name+"身故，功法失传":gap+t.Name+how+name+"，传承得续";
                    result.Add(new(t.Tick,t.Site,AtEdition(t.Site,t.GeoEdition)+"　"+note,"功法",t.Person,court,Second:t.Source,Law:law.Id,Category:last?"失传":"续传"){GeoEdition=t.GeoEdition});
                }
                lost=last?t:null;
            }
        }
        result.AddRange(GeoAnnals(map));
        // On the same tick, show the settlement after the declaration when read oldest first.
        result.Reverse();
        return result.OrderByDescending(e=>e.Tick);
    }
}

