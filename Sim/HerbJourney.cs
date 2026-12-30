using System.Text.Json.Serialization;
using static WenXian.Sim.Medicine;

namespace WenXian.Sim;

public enum HerbResult : byte { Seeking, Following, Seen, Waiting, NoTrail, Blocked, Lost, Collected, Interrupted }
public sealed record HerbSearch(int Map,int Cell,int Kind,long At,int Effort,HerbResult Result,int Previous=-1,int Source=0);

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public HerbSearch? SearchHerb;
}

public sealed partial class World {
    static string HabitatFor(int kind)=>kind switch{
        Dew=>"水岸草甸",Root=>"向阳草坡",Orchid=>"林下灵地",Stone=>"山麓灵地",_=>"近水阴林"
    };
    public string HerbSearchStatus(Actor p){
        if(p.SearchHerb is not {} track||Tick-track.At>=HerbLifetime)return "";
        string herb=Medicine.Names[track.Kind];
        bool active=p.HerbTrip is {Scout:true};
        string what=track.Result switch{
            HerbResult.Following when active=>"循旧闻寻"+herb,
            HerbResult.Seeking when active=>"前往"+HabitatFor(track.Kind)+"寻"+herb,
            HerbResult.Seen when p.HerbTrip?.Kind==track.Kind=>"寻见"+herb+"，正前去采摘",
            HerbResult.Waiting=>herb+"尚未成熟，记下生处待采",
            HerbResult.NoTrail=>"探过附近，未寻见"+herb,
            HerbResult.Blocked=>"未能到达"+herb+"生处，另寻机会",
            HerbResult.Lost=>"抵达旧址，未能采到"+herb,
            HerbResult.Collected=>"采得"+herb,
            _=>"寻"+herb+"途中改了行程"
        };
        return Lore.Date(track.At)+" · "+what;
    }
    void CancelHerbTrip(Actor p){
        if(p.HerbTrip is not {} trip)return;
        if(p.SearchHerb is {} t&&t.Kind==trip.Kind&&(trip.Scout||t.Result==HerbResult.Seen))
            p.SearchHerb=t with {At=Tick,Result=HerbResult.Interrupted};
        p.HerbTrip=null;
        if(Get(p.Id)==p&&p.End>Tick&&(p.Encounter!=null||p.Water!=null||p.SevereWound)&&
           (NeedsRestoring(p)||p.InjuryUntil>Tick))
            LifeEvent(p,Deed.Craft,$"寻{Medicine.Names[trip.Kind]}途中遇险，中止寻药",
                "眼下只好先顾住自己，药材要等脱了险再寻。");
    }
    bool ValidHerbSearch(Actor p){
        if(!ValidHerbMemory(p))return false;
        if(p.SearchHerb is not {} t)return p.HerbTrip is not {Scout:true};
        if(p.Child||(uint)t.Kind>=Bone||(uint)t.Map>=Maps.Length||(uint)t.Cell>=Maps[t.Map].Cells.Length||
           t.Previous< -1||t.Previous>=Maps[t.Map].Cells.Length||t.At<0||t.At>Tick||
           t.Effort is <0 or >8||!Enum.IsDefined(t.Result)||t.Source<0||t.Source>Seq||t.Source==p.Id)return false;
        if(p.HerbTrip is {Scout:true} trip)return ValidSite(trip.Site)&&Area[trip.Site]==t.Map&&Cell(trip.Site)==t.Cell&&
            trip.Kind==t.Kind&&t.Result is HerbResult.Seeking or HerbResult.Following;
        if(t.Result==HerbResult.Seen)return p.HerbTrip?.Kind==t.Kind;
        return t.Result is not (HerbResult.Seeking or HerbResult.Following);
    }

    int SearchRadius(Actor p)=>Math.Min(HerbRange(p),Herbalist(p)?18:12);
    bool WantsHerb(Actor p,int kind)=>(uint)kind<Bone&&NeedsDrug(p,kind);
    bool MaySeekHerb(Actor p,int kind){
        if(!Wild||IsPossessed(p)||C("medicineEffort")<=0||p.Furnace!=null||p.Party!=null||
           p.HerbTrip!=null||p.Mind.Interrupted||MedicineBlock(p)!=""||!WantsHerb(p,kind))return false;
        // Mountain expeditions have their own escort, detour and return rules.
        return kind!=WildLotus&&!IsGreatWild(Area[p.Site]);
    }
    int SearchEffort(Actor p,int kind)=>p.SearchHerb is {} s&&s.Kind==kind&&s.Map==Area[p.Site]&&
        Tick-s.At<HerbLifetime?s.Effort:0;

    // One search leg per ordinary decision. Determination helps with repeated
    // setbacks. Prudence favours known sites. A zero nature weight removes both.
    double HerbResolve(Actor p,int kind,bool lead){
        var n=BehaviorNature(p);
        int failures=SearchEffort(p,kind);
        bool urgent=NeedsRestoring(p)||p.InjuryUntil>Tick;
        double basis=urgent?72:p.SavedRecipe>0||ForgeNeed(p,kind)>0?60:Herbalist(p)?30:12;
        double drive=.45*(n.Drive-50)+.23*(n.Discipline-50)+.25*(n.Courage-50)
            +(lead ? .18 : -.42)*(n.Prudence-50)+(HasBehaviorNature(p,"执着")?25:HasBehaviorNature(p,"洒脱")?-25:0);
        double will=BlendNature(.2*(p.Values[3]-50),drive);
        return Math.Clamp(basis+(lead?20:0)+will-failures*Math.Clamp(4-will*.12,0,8),2,100);
    }

    bool SeekHerb(Actor p,int kind){
        if(!MaySeekHerb(p,kind))return false;
        int map=Area[p.Site],here=ActualCell(p);
        var m=Maps[map];
        if(here<0)return false;
        bool fly=LocalFlight(p)&&!CombatFlightBlocked(p);
        int best=-1,score=int.MaxValue,blocked=-1;
        bool waiting=false;
        if(p.HerbNotes!=null)foreach(var n in p.HerbNotes){
            if(n.Map!=map||n.Kind!=kind||Tick-n.Seen>=HerbLifetime)continue;
            if(n.Ripe>Tick){waiting=true;continue;}
            if(n.Cell==here)continue;
            int distance=m.DistanceSquared(here,n.Cell);
            if(distance>64*64)continue;
            if(!m.Connected(here,n.Cell)&&!fly){blocked=n.Cell;continue;}
            int cost=distance+(int)((Tick-n.Seen)/Month)*3+(n.Source==0?0:48);
            if(cost>=score)continue;
            best=n.Cell;score=cost;
        }
        bool lead=best>=0;
        if(!lead&&p.SearchHerb is {} last&&last.Kind==kind&&Tick-last.At<Month*6)return false;
        if(!lead&&waiting&&p.HerbNotes!.Any(n=>n.Kind==kind&&n.Map==map&&Tick-n.Seen<HerbLifetime&&
            n.Ripe>Tick&&n.Ripe-Tick<=3*Month))return false;
        uint roll=IdentityRoll(Seed,p.Id,unchecked(860971+kind*7001+(int)(Tick/Month)));
        if(roll%100>=HerbResolve(p,kind,lead))return false;
        if(lead&&TravelForHerb(p,kind,best,true))return true;
        if(lead)blocked=best;
        int target=FindHerbTerrain(p,kind,here,fly);
        if(target>=0&&TravelForHerb(p,kind,target,false))return true;
        if(blocked>=0||target>=0)
            p.SearchHerb=new(map,blocked>=0?blocked:target,kind,Tick,Math.Min(8,SearchEffort(p,kind)+1),HerbResult.Blocked);
        return false;
    }

    // Look at terrain in sight, never at where the hidden herb generator
    // would put a plant. An old sighting supplies its own recorded qi only.
    int FindHerbTerrain(Actor p,int kind,int here,bool fly){
        int map=Area[p.Site];var m=Maps[map];
        int r=SearchRadius(p),r2=r*r,x=here%m.Width,y=here/m.Width;
        int best=-1,score=int.MinValue;
        var old=p.SearchHerb is {} o&&o.Map==map&&o.Kind==kind&&Tick-o.At<HerbLifetime?o:null;
        int salt=unchecked(75199+kind*12131+(int)(Tick/Month));
        void Offer(int cell,int merit,int distance){
            if(cell==here||cell==old?.Cell||cell==old?.Previous)return;
            int bias=(int)(IdentityRoll(Seed^p.Id,cell,salt)%21);
            int value=merit+bias+(distance>=r2*3/4?9:0);
            if(old!=null&&m.DistanceSquared(old.Cell,cell)<r2/2)value-=35;
            if(value<=score||!m.OpenGround(cell)||!fly&&!m.Connected(here,cell))return;
            score=value;best=cell;
        }
        int step=Math.Max(1,r/5);
        for(int dy=-r;dy<=r;dy+=step)for(int dx=-r;dx<=r;dx+=step){
            int x1=x+dx,y1=y+dy,dist=dx*dx+dy*dy;
            if(dist>r2||dist<r2/3||(uint)x1>=m.Width||(uint)y1>=m.Height)continue;
            int cell=y1*m.Width+x1;
            if(!m.OpenGround(cell))continue;
            bool bank=false,rock=false;
            if(kind is Dew or Stone)for(int i=0;i<8;i++){
                int near=m.Adjacent(cell,i);
                if(near<0||m.DistanceSquared(here,near)>r2)continue;
                bank|=m.Cells[near]==0;rock|=m.Cells[near]==3;
            }
            bool wood=m.Cells[cell]==2;
            int quality=kind switch{
                Stone=>rock?55:m.AuraBase[m.Zone(cell)]>=3?40:0,
                Orchid=>wood?38:m.AuraBase[m.Zone(cell)]>=1?21:0,
                Root=>wood?0:24,
                _=>bank?45:wood?0:19
            };
            Offer(cell,quality,dist);
        }
        if(kind is Stone or Orchid){
            foreach(var sight in p.Sights.Values){
                if(sight.Map!=map||sight.Seen+HerbLifetime<=Tick||sight.Qi<(kind==Stone?3:1))continue;
                int dist=m.DistanceSquared(here,sight.Cell);
                if(dist>r2&&dist<=32*32)Offer(sight.Cell,30,dist);
            }
        }
        return best;
    }

    bool TravelForHerb(Actor p,int kind,int cell,bool reported){
        if(!MaySeekHerb(p,kind))return false;
        int map=Area[p.Site];var m=Maps[map];int here=ActualCell(p);
        if(here<0||cell==here||!m.OpenGround(cell)||!m.Connected(here,cell)&&!LocalFlight(p))return false;
        if(reported&&p.HerbNotes?.Any(h=>h.Map==map&&h.Cell==cell&&h.Kind==kind&&
            Tick-h.Seen<HerbLifetime&&h.Ripe<=Tick)!=true)return false;
        int site=Locate(map,cell);
        if(site==p.Site)return false;
        string why=(reported?"循旧闻":"前往"+HabitatFor(kind))+"寻"+Medicine.Names[kind];
        if(TravelLeg(p,site,Work.Wander,why,true,false)!=""||!p.Moving)return false;
        int previous=p.SearchHerb is {} old&&old.Map==map&&old.Kind==kind?old.Cell:-1;
        int source=reported?p.HerbNotes!.Find(h=>h.Map==map&&h.Cell==cell&&h.Kind==kind).Source:0;
        p.SearchHerb=new(map,cell,kind,Tick,Math.Min(8,SearchEffort(p,kind)+1),
            reported?HerbResult.Following:HerbResult.Seeking,previous,source);
        p.HerbTrip=new(site,kind,true);p.Focus=site;
        Local[p.Site].Remove(p);
        p.Shop.Note(Tick,why);
        return true;
    }

    void FinishHerbSearch(Actor p,HerbOrder trip){
        var track=p.SearchHerb!;
        int map=Area[p.Site],cell=ActualCell(p);
        var result=HerbResult.NoTrail;
        if(cell<0||p.Site!=trip.Site||!WantsHerb(p,trip.Kind)||C("medicineEffort")<=0||IsPossessed(p))
            result=HerbResult.Interrupted;
        else{
            ReadHerbGround(p,map,cell,SearchRadius(p),herbChoices);
            if(track.Result==HerbResult.Following)result=HerbResult.Lost;
            foreach(var h in herbChoices){
                if(h.Kind!=trip.Kind)continue;
                if(!h.Ready(Tick)){result=HerbResult.Waiting;continue;}
                if(GatherMedicine(p,map,h.Cell)!=""){result=HerbResult.Blocked;continue;}
                result=p.Moving?HerbResult.Seen:HerbResult.Collected;
                break;
            }
        }
        p.SearchHerb=track with {At=Tick,Result=result,Effort=result is HerbResult.Collected or HerbResult.Seen?0:track.Effort};
        if(p.Moving)return;
        string note=HerbSearchStatus(p);
        p.Shop.Note(Tick,note);
        if(track.Effort==3&&result is HerbResult.Lost or HerbResult.NoTrail or HerbResult.Blocked&&
           (NeedsRestoring(p)||p.InjuryUntil>Tick))
            LifeEvent(p,Deed.Craft,$"为调养伤势数度寻觅{Medicine.Names[trip.Kind]}，此行仍未能采得",
                $"已经跑了几趟，还是没能采到{Medicine.Names[trip.Kind]}。得另找一条线索。");
        Set(p,Work.Rest,Month,note);
    }
}
