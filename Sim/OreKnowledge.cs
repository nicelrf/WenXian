using System.Text.Json.Serialization;

namespace WenXian.Sim;

// First-hand observation. Neither retelling nor inheriting it changes the
// observer, the place, or the date of the actual survey.
public readonly record struct OreSurvey(int Source,int Map,int Cell,long Seen,int Revision,bool WholeIslet=false);

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<OreSurvey>? Surveys;
}
public sealed partial class Sect {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<OreSurvey>? SurveyBook;
}

public sealed partial class World {
    const int SurveyMemory=16,SurveyRadius=40,SurveyAge=60*Year;
    bool NearbySurvey(int map,int at,OreSurvey n)=>n.Map==map&&n.Revision==Maps[map].Revision&&
        Tick-n.Seen<SurveyAge&&Maps[map].DistanceSquared(at,n.Cell)<=SurveyRadius*SurveyRadius&&Maps[map].Connected(at,n.Cell);
    bool KnowsNearbyMine(Actor p,int map,int at){
        var m=Maps[map];
        foreach(var news in p.Prospects.Values){
            if(news.Mouth<0||Area[news.Mouth]!=map)continue;
            int mouth=Cell(news.Mouth);
            if(m.DistanceSquared(at,mouth)<=SurveyRadius*SurveyRadius&&m.Connected(at,mouth))return true;
        }
        return false;
    }
    // No island registry or population scan. Count distinct surveyed patches
    // and original witnesses, never the number of people repeating a story.
    public int LocalOreDoubt(Actor p){
        if(p.Surveys is not {Count:>0} notes||p.InRealm)return 0;
        int map=OnMap(p);if(map<0)return 0;
        int at=ActualCell(p);if(!Maps[map].Land(at)||KnowsNearbyMine(p,map,at))return 0;
        Span<int> sources=stackalloc int[3],areas=stackalloc int[6];
        int people=0,places=0,width=Maps[map].Width;
        long first=long.MaxValue,last=-1;
        foreach(var n in notes){
            if(!NearbySurvey(map,at,n))continue;
            if(n.WholeIslet){first=Math.Min(first,n.Seen);last=Math.Max(last,n.Seen);}
            if(people<sources.Length&&!sources[..people].Contains(n.Source))sources[people++]=n.Source;
            int patch=n.Cell%width/8+n.Cell/width/8*width;
            if(places<areas.Length&&!areas[..places].Contains(patch))areas[places++]=patch;
            if(people>=3&&places>=6)return 98;
        }
        // On a very small island there may never be six different patches.
        // Repeat observations then need time or genuinely distinct witnesses.
        if(last>=0)return people>=3?98:people>=2||last-first>=3*Year?80:last-first>=Year?40:0;
        return places>=6||places>=4&&people>=2?80:places>=2?40:0;
    }
    public bool BelievesOreScarce(Actor p)=>LocalOreDoubt(p)>=80;

    bool AddSurvey(ref List<OreSurvey>? notes,OreSurvey n){
        if(n.Revision!=Maps[n.Map].Revision||Tick-n.Seen>=SurveyAge)return false;
        notes??=new(4);
        int oldest=0;
        for(int i=0;i<notes.Count;i++){
            var old=notes[i];
            if(old.Source==n.Source&&old.Seen==n.Seen)return false;
            if(old.Seen<notes[oldest].Seen)oldest=i;
        }
        if(notes.Count<SurveyMemory)notes.Add(n);
        else if(n.Seen>notes[oldest].Seen)notes[oldest]=n;
        else return false;
        return true;
    }
    void SurveyConclusion(Actor p,int before,string how,int other=0){
        int after=LocalOreDoubt(p);
        if(after<=before||after<40)return;
        string view=after switch{
            98=>"多位探矿人遍寻未果，这一带多半无矿，先另谋生计",
            80=>"附近数处都未见矿脉，往后少花些工夫寻矿",
            _=>"附近几处都扑了空，恐怕矿脉稀少"};
        FactOf(p,Deed.Counsel,how+"，"+view,other,personal:true,tag:FactTag.Routine);
    }
    void CompleteOreSurvey(Actor p,bool wholeIslet=false){
        int map=OnMap(p);if(map<0||IsGreatWild(map))return;
        int at=ActualCell(p);
        if(!Maps[map].Land(at)||KnowsNearbyMine(p,map,at))return;
        int before=LocalOreDoubt(p);
        if(AddSurvey(ref p.Surveys,new(p.Id,map,at,Tick,Maps[map].Revision,wholeIslet)))
            SurveyConclusion(p,before,"亲自勘察山势");
    }
    bool SurveyIslet(Actor p){
        // No destination is not evidence. Only count a stationary survey if
        // the entire connected ground and its fringe are within perception.
        int map=Area[p.Site],at=ActualCell(p),r=Math.Min(32,Sense(p)-1);
        var m=Maps[map];
        if(!m.Land(at)||KnowsNearbyMine(p,map,at)||m.LandSize(at)>(2*r+1)*(2*r+1))return false;
        int visible=0;
        foreach(var (lo,hi) in TerrainBrush.Rows(m,at,r))
            for(int k=lo;k<=hi;k++)if(m.Connected(at,k))visible++;
        if(visible!=m.LandSize(at))return false;
        ObserveField(p);
        CompleteOreSurvey(p,true);
        Set(p,Work.Rest,Month,KnowsNearbyMine(p,map,at)?"察觉附近矿脉，查看矿口":"以神识勘遍小岛，未见矿脉");
        return true;
    }
    // The regular monthly decision pass may run several times per year.
    // Draw once per person/year so repeated retries cannot defeat the discount.
    bool SkipOreSurvey(Actor p)=>IdentityRoll(Seed,p.Id,unchecked(948331+(int)(Tick/Year)))%100<LocalOreDoubt(p);

    void TeachSurveys(Actor speaker,Actor listener,string how){
        if(speaker.Surveys is not {Count:>0} notes||speaker==listener)return;
        int map=OnMap(listener);if(map<0)return;
        int at=ActualCell(listener);if(!Maps[map].Land(at)||KnowsNearbyMine(speaker,map,at))return;
        int before=LocalOreDoubt(listener);bool changed=false;
        foreach(var n in notes)if(NearbySurvey(map,at,n))changed|=AddSurvey(ref listener.Surveys,n);
        if(changed)SurveyConclusion(listener,before,how+speaker.Name+"说起勘矿见闻",speaker.Id);
    }
    void DiscussSurveys(Actor p,Actor q){
        if(p.Surveys==null||IsPossessed(p)||IsPossessed(q)||Shuns(p,q.Id)||Shuns(q,p.Id))return;
        double willingness=Friendly(p,q)?90:30+p.Temper.Candor/3;
        if(IdentityRoll(Seed^p.Id,q.Id,unchecked(35501+(int)(Tick/Month)))%100<willingness)
            TeachSurveys(p,q,"交谈时听");
    }
    OreSurvey? SurveyLetter(Actor p,Actor q){
        if(p.Surveys is not {Count:>0} notes)return null;
        int map=Area[q.Site],at=Cell(q.Site);
        if(KnowsNearbyMine(p,map,at))return null;
        int start=(int)(IdentityRoll(Seed^p.Id,q.Id,(int)(Tick/Month))%notes.Count);
        for(int i=0;i<notes.Count;i++){
            var n=notes[(i+start)%notes.Count];
            if(n.Source!=q.Id&&NearbySurvey(map,at,n))return n;
        }
        return null;
    }
    void LearnSurvey(Actor p,OreSurvey n,int from,bool here){
        int before=LocalOreDoubt(p);
        if(AddSurvey(ref p.Surveys,n))
            SurveyConclusion(p,before,(here?"听":"收到")+Who(from)+(here?"讲述探矿经过":"传来的勘矿消息"),from);
    }
    // Only disciples actually back at the court can deposit and consult notes.
    void ConsultSurveyBook(Sect s,Actor p){
        if(p.Moving||p.Site!=s.Site||IsPossessed(p)||p.Surveys==null&&s.SurveyBook==null)return;
        int map=Area[s.Site],at=Cell(s.Site);
        if(KnowsNearbyMine(p,map,at))return;
        if(p.Surveys is {} notes)
            foreach(var n in notes)if(NearbySurvey(map,at,n))AddSurvey(ref s.SurveyBook,n);
        if(s.SurveyBook is not {} book)return;
        int before=LocalOreDoubt(p);bool changed=false;
        foreach(var n in book)if(NearbySurvey(map,at,n))changed|=AddSurvey(ref p.Surveys,n);
        if(changed)SurveyConclusion(p,before,"翻阅"+s.Name+"的勘矿记录");
    }
    void ValidateSurveys(){
        bool Valid(OreSurvey n)=>KnownId(n.Source)&&(uint)n.Map<Maps.Length&&(uint)n.Cell<Maps[n.Map].Cells.Length&&
            n.Seen>=0&&n.Seen<=Tick&&n.Revision>=0&&n.Revision<=Maps[n.Map].Revision;
        void Check(List<OreSurvey>? notes){
            if(notes==null)return;
            if(notes.Count>SurveyMemory||notes.Any(n=>!Valid(n))||notes.DistinctBy(n=>(n.Source,n.Seen)).Count()!=notes.Count)
                throw new InvalidDataException("勘矿记录异常");
        }
        foreach(var p in People){
            Check(p.Surveys);
            ValidateRidgeSurvey(p);
        }
        foreach(var s in Sects.Values)Check(s.SurveyBook);
        foreach(var l in FieldMail)if(l.Survey is {} n&&(!Valid(n)||!KnownId(l.From)))
            throw new InvalidDataException("勘矿来信异常");
    }
}
