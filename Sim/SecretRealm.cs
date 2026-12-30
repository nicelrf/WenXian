using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed partial class Actor {
    [field:JsonInclude,JsonPropertyName("inRealm"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    [JsonIgnore,JsonPropertyName(nameof(InRealm))] public bool InRealm {get;set{field=value;ChangedActivity();}}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public int MendedRoots;
}

public enum TrialResult { Inside, Withdrew, Hurt, Finished, Lost, Dispersed }
public sealed class Trial {
    public int Person,Passed;
    public long Entered,Left,Gear,Stone;
    public double Gain;
    public bool Ward;
    public TrialResult Result;
    public string Note="";
    [JsonIgnore] public bool Inside=>Result==TrialResult.Inside;
    [JsonIgnore] public long Next=>Entered+(Passed+1)*World.Month;
}

public sealed class SecretRealm {
    public int Number,Site,Tier,Limit,StoneRate,Risk,Months;
    public long Formed;
    public bool Armory,Guided;
    public string Name="";
    public SortedSet<int> Seen=[],Considered=[],Travellers=[];
    public SortedDictionary<int,long> Letters=[];
    public Dictionary<int,Trial> Trials=[];
    [JsonIgnore] public long Seal=>Formed+6*World.Month;
    [JsonIgnore] public long End=>Seal+3*World.Month;
    [JsonIgnore] public int Finished=>Trials.Values.Count(t=>t.Result==TrialResult.Finished);
    [JsonIgnore] public string Grade=>GradeOf(Tier);
    public static string GradeOf(int tier)=>tier switch{0=>"低境",1=>"中境",_=>"高境"};
    public string Gate(int stage)=>Armory?
        stage switch{0=>"渡刃溪",1=>"过剑阵",_=>"问器灵"}:
        stage switch{0=>"穿迷雾",1=>"登天阶",_=>"照心镜"};
}

public sealed record RealmRecord(int Number,int Site,string Name,long Formed,long Closed,bool Guided,
    int Entered,int Completed,int Hurt,int Lost,int Stones,string Ended);

public sealed partial class World {
    // Development switch. A preset or save cannot re-enable secret realms.
    public static bool SecretRealmsEnabled=>false;
    public SecretRealm? Realm;
    public int RealmNumber;
    public long LastNaturalRealm=-1;
    public List<RealmRecord> RealmRecords=[];
    [JsonIgnore] public long NextNaturalRealm=>LastNaturalRealm<0?(Tick/Month+1)*Month:LastNaturalRealm+(long)I("realmYears")*Year;

    static readonly string[] realmNames=["沧溟","赤霞","玄霜","烟岚","扶桑","重明","太华","玉京","流云","栖鹤","听雪","落星"];
    bool RealmGround(int map,int cell){
        var m=Maps[map];
        if(!m.OpenGround(cell)||m.OccupiedPlots.Contains(cell))return false;
        if(!m.Addresses.TryGetValue(cell,out int site))return true;
        return !Mines.Values.Any(v=>v.Mouth==site)&&!Gates.Any(g=>g.A==site||g.B==site)&&
               !People.Any(p=>p.BuildingUntil>0&&p.Site==site);
    }
    // A few rings around a real witness. Creating permanent addresses for rejected
    // positions would affect every later site number, including when merely reading UI.
    int RealmCell(int map,int anchor,int order,bool same){
        var m=Maps[map];
        if(!m.OpenGround(anchor))return -1;
        for(int d=same?0:3;d<=8;d++){
            if(d==0){if(RealmGround(map,anchor))return anchor;continue;}
            for(int i=0;i<8*d;i++){
                int t=(i+order)%(8*d);
                int dx=t<2*d?t-d:t<4*d?d:t<6*d?5*d-t:-d;
                int dy=t<2*d?-d:t<4*d?t-3*d:t<6*d?d:7*d-t;
                int x=anchor%m.Width+dx,y=anchor/m.Width+dy,c=x+y*m.Width;
                if((uint)x<m.Width&&(uint)y<m.Height&&dx*dx+dy*dy<=64&&RealmGround(map,c)&&m.Connected(anchor,c))return c;
            }
        }
        return -1;
    }
    public bool OpenRealmNear(Actor p,int tier,bool armory){
        if(!SecretRealmsEnabled||Realm!=null||!Wild||!HasKit(p)||p.Moving||p.BusyField||(uint)tier>2)return false;
        int map=Area[p.Site],cell=RealmCell(map,ActualCell(p),0,true);
        return cell>=0&&OpenRealmAt(Locate(map,cell),tier,armory);
    }
    public bool OpenRealmAt(int site,int tier,bool armory)=>FormRealm(site,tier,armory,true);
    bool FormRealm(int site,int tier,bool armory,bool guided){
        if(!SecretRealmsEnabled||Realm!=null||!Wild||!ValidSite(site)||(uint)tier>2||!RealmGround(Area[site],Cell(site)))return false;
        var at=Sites[site];
        if(RealmBases(tier,at.X,at.Y).Any(h=>!PlotFree(Area[site],h)))return false;
        var r=new SecretRealm{Number=++RealmNumber,Site=site,Formed=Tick,Tier=tier,Armory=armory,Guided=guided,
            Risk=I("realmRisk"),StoneRate=I("realmStone"),Limit=I("realmSize"),Months=I("realmXp")};
        r.Name=realmNames[IdentityRoll(Seed,r.Number,271)%realmNames.Length]+(armory?"器冢":"心塔");
        Realm=r;ConstructionRevision++;
        if(!guided)LastNaturalRealm=Tick;
        Maps[Area[site]].OccupiedPlots.Add(Cell(site));
        RealmEvent(site,(guided?"天道开启":"山野显现")+r.Grade+"「"+r.Name+"」，"+Lore.Ranks[tier]+"起可入，半年后封门");
        NoticeRealm(r);
        return true;
    }
    void NaturalRealm(){
        if(People.Count==0||LastNaturalRealm>=0&&Tick<NextNaturalRealm)return;
        int start=(int)(IdentityRoll(Seed,RealmNumber+1,263)%(uint)People.Count);
        // Find a site near a living witness. Do not scan all cells of a large map.
        for(int i=0,tries=0;i<People.Count&&tries<16;i++){
            var p=People[(start+i)%People.Count];
            if(!HasKit(p)||p.BusyField||OnMap(p)<0)continue;
            int map=Area[p.Site],c=ActualCell(p);
            if(c<0)continue;
            tries++;
            int cell=RealmCell(map,c,(int)(IdentityRoll(Seed,p.Id,264)%64),false);
            if(cell<0)continue;
            uint roll=IdentityRoll(Seed,RealmNumber+1,265);
            int tier=LastNaturalRealm<0&&!People.Any(a=>a.Rank>0)?0:
                roll%98<I("realmHigh")?2:roll/98%4==0?1:0;
            FormRealm(Locate(map,cell),tier,IdentityRoll(Seed,RealmNumber+1,266)%100<I("realmArmory"),false);
            return;
        }
    }
    void NoticeRealm(SecretRealm r){
        int map=Area[r.Site],cell=Cell(r.Site);
        var m=Maps[map];
        foreach(var p in People){
            if(p.Child||p.InMine>=0||r.Seen.Contains(p.Id)||p.End<=Tick)continue;
            bool news=r.Letters.TryGetValue(p.Id,out long due)&&due<=Tick;
            if(!news){
                if(OnMap(p)!=map)continue;
                int source=ActualCell(p);
                if(source<0||m.DistanceSquared(source,cell)>Sense(p)*Sense(p))continue;
            }
            r.Letters.Remove(p.Id);r.Seen.Add(p.Id);
            if(p.Star)FactOf(p,Deed.Expedition,(news?"接到传讯，得知":"察觉")+Place(r.Site)+"现出"+r.Name,personal:true);
            // A letter can carry knowledge, never a reservation or an instant teleport.
            foreach(int id in p.Links.Keys){
                if(r.Seen.Contains(id)||Get(id) is not {} q||q.Child||!Friendly(p,q)||!CanMessage(p,q.Site))continue;
                long when=Tick+HelpDelay(p,q);
                if(when<r.Seal&&when<r.Letters.GetValueOrDefault(id,long.MaxValue))r.Letters[id]=when;
            }
        }
    }
    string RealmBusy(Actor p,SecretRealm r){
        if(!HasKit(p))return "只限在世成年修士";
        if(p.Rank<r.Tier)return "至少需要"+Lore.Ranks[r.Tier]+"境";
        if(p.Wards is {Count:>0})return "正照看幼子，不能独入秘境";
        if(InCampaign(p))return "已应战，暂不能离队";
        if(!OpenShop(p)||p.Alert!=null||p.Mind.Interrupted||p.Refining||p.Cargo.Count!=0||p.TaskMine>=0||p.RescueBank>=0)
            return "须先结束行程、约定或手头要事";
        return "";
    }
    public string RealmBlock(Actor p){
        if(!SecretRealmsEnabled||Realm is not {} r)return "暂无秘境";
        if(r.Trials.ContainsKey(p.Id))return p.InRealm?"已入境":"本轮已出境，不能再入";
        if(Tick>=r.Seal)return "境门已封";
        if(r.Trials.Count>=r.Limit)return "入境名额已满";
        if(r.Travellers.Contains(p.Id))return "已在赴境途中";
        if(RealmBusy(p,r) is {Length:>0} reason)return reason;
        return p.Site==r.Site?ActualCell(p)==Cell(r.Site)?"":"请先走到境门":Next(p,r.Site)<0?"没有可行的路": "";
    }
    public bool SeekRealm(Actor p){
        if(Realm is not {} r||RealmBlock(p)!="")return false;
        if(p.Site!=r.Site&&!Go(p,r.Site,"前往"+r.Name+"，须在封门前抵达"))return false;
        r.Seen.Add(p.Id);r.Considered.Add(p.Id);r.Letters.Remove(p.Id);
        if(p.Moving){
            RemoveLocal(p);r.Travellers.Add(p.Id);
            FactOf(p,Deed.Expedition,"启程探访"+Place(r.Site)+"的"+r.Name);
        }else AdmitTrial(p,r);
        return true;
    }
    void AdmitTrial(Actor p,SecretRealm r){
        var t=new Trial{Person=p.Id,Entered=Tick,Ward=true};
        r.Trials.Add(p.Id,t);p.InRealm=true;RemoveLocal(p);
        // Entering the gate ends every sighting even though the map cell stays
        // fixed. Waiting for the next movement would reroll sightings on load.
        foreach(int id in p.Observers.Keys)Get(id)?.Pierced.Remove(p.Id);
        foreach(int id in p.Pierced.Keys)Get(id)?.Observers.Remove(p.Id);
        p.Observers.Clear();p.Pierced.Clear();
        Set(p,Work.Rest,3*Month,"进入"+r.Name+"，正要"+r.Gate(0));
        FactOf(p,Deed.Expedition,"亲至境门，进入"+r.Name);
        React(p,TrialThought(p,r.Name,TrialResult.Inside)??
            (r.Armory?"深处似有金铁声，须留心脚下。":"入塔先静心，莫被眼前所见牵走。"));
    }
    void OfferTrials(SecretRealm r){
        if(r.Trials.Count>=r.Limit)return;
        foreach(int id in r.Seen.ToArray()){
            if(r.Trials.Count>=r.Limit||r.Trials.Count+r.Travellers.Count>=2*r.Limit)break;
            if(r.Considered.Contains(id)||Get(id) is not {} p||RealmBusy(p,r)!=""||
                p.Act==Work.Talk||p.Until>Tick+Month||p.Xp>=Need(p)&&p.Rank<4&&!(p.Rank==3&&p.Roots!=31)||
                p.End<Tick+3*Month||!r.Armory&&p.Rank==4)continue;
            r.Considered.Add(id);
            int odds=48+(p.Goal==1?26:p.Goal==0?15:p.Goal==4?-20:0)
                +(p.Rank==3&&p.Roots!=31&&r.Armory&&r.Tier==2?45:0);
            if(IdentityRoll(Seed,id,unchecked(601+r.Number*7))%100>=odds)continue;
            long arrival=EstimateArrival(p,r.Site,r.Seal-1);
            if(arrival<0||arrival+1>=r.Seal)continue;
            SeekRealm(p);
        }
    }
    public bool WithdrawTrial(Actor p){
        if(Realm is not {} r||Get(p.Id)!=p||!p.InRealm||!r.Trials.TryGetValue(p.Id,out var t)||!t.Inside)return false;
        EndTrial(p,r,t,TrialResult.Withdrew,"主动出境，止于第"+Lore.CN(t.Passed+1)+"关");
        return true;
    }
    public double WardCost(Actor p)=>Math.Max(1,Math.Ceiling(Stats(p).Spirit*.12));
    public double TrialRisk(Actor p,SecretRealm r,Trial t){
        if(t.Passed>=3)return 0;
        double baseDefense=stageStats[p.Rank,Stage(p)-1].Defense;
        double defense=Math.Max(1,FightingStats(p).Defense/Math.Max(.0001,baseDefense));
        double scale=t.Passed switch{
            0=>1-Math.Clamp(Bonus(p,2),0,.8),
            1=>1.15/defense,
            _=>1+p.Stress/180
        };
        if(t.Ward&&p.Spirit>=WardCost(p))scale*=.6;
        return Math.Clamp(r.Risk*scale/(1+(p.Rank-r.Tier)*.55+(Stage(p)-1)*.07),0,100);
    }
    void TryGate(Actor p,SecretRealm r,Trial t){
        int stage=t.Passed;
        string gate=r.Gate(stage);
        double risk=TrialRisk(p,r,t);
        if(risk>0&&t.Ward&&p.Spirit>=WardCost(p))p.Spirit-=WardCost(p);
        if(risk>0&&Chance(risk)){
            EndTrial(p,r,t,TrialResult.Hurt,gate+"负伤，退至境门调养");
            return;
        }
        t.Passed++;
        string gain="";
        if(!r.Armory){
            double xp=p.Xp;
            Practice(p,Rate(p)*r.Months/12d,0);t.Gain+=p.Xp-xp;
            gain=$"，修为增加 {p.Xp-xp:0.##}";
        }
        if(t.Passed<3){
            t.Note="已过"+gate+gain;
            p.Why=r.Name+" · "+t.Note+"，正要"+r.Gate(t.Passed);
            if(p.InjuryUntil>Tick&&TrialRisk(p,r,t)>35&&Chance(40))
                EndTrial(p,r,t,TrialResult.Withdrew,"顾虑下一关凶险，过"+gate+"后退回");
            return;
        }
        string reward;
        if(r.Armory){
            var slot=(BodySlot)(p.Rank==0?1+Pick(9):Pick(10));
            var design=Armory.Get(p.Rank,slot,(Affinity)Pick(4),Pick(slot==BodySlot.Weapon?Armory.WeaponCount:10));
            var item=CreateWear(p,design,WearSource.Realm);t.Gear=item.Id;
            if(!p.ManualWear)ConsiderPiece(p,item);
            reward=$"得{design.Name}（编号 {item.Id}）";
            if(r.Tier==2&&r.StoneRate>0&&Chance(r.StoneRate)){
                t.Stone=++SkyStoneSeq;(p.Bag.SkyStones??=[]).Add(t.Stone);
                reward+="、补天石一枚";
                RealmEvent(r.Site,p.Name+"在"+r.Name+"寻得补天石（编号 "+t.Stone+"）",p.Id);
            }
            p.Shop.Note(Tick,r.Name+"三关尽过，"+reward);
        }else reward=$"共增修为 {t.Gain:0.##}";
        EndTrial(p,r,t,TrialResult.Finished,"三关尽过，"+reward);
    }
    void EndTrial(Actor p,SecretRealm r,Trial t,TrialResult result,string why){
        t.Left=Tick;t.Result=result;t.Note=why;p.InRealm=false;
        if(result==TrialResult.Lost){
            RealmEvent(r.Site,p.Name+"未能走出"+r.Name,p.Id);
            return;
        }
        if(result==TrialResult.Hurt){
            p.InjuryUntil=Tick+MemorySpan;p.Mind.Tended=false;Change(p,-9);
            Set(p,Work.Heal,HealingTime(p,I("heal")),why);WoundAlert(p);
        }else Set(p,Work.Rest,Month,why);
        FactOf(p,result==TrialResult.Hurt?Deed.Injured:result==TrialResult.Finished&&r.Armory?Deed.Treasure:Deed.Expedition,
            r.Name+"中"+why,personal:true,tag:result switch{
                TrialResult.Hurt=>FactTag.TrialHurt,TrialResult.Finished=>FactTag.TrialWon,
                TrialResult.Withdrew=>FactTag.TrialLeft,_=>FactTag.None
            });
        if(TrialThought(p,r.Name,result) is {} thought)React(p,thought);
    }
    void RealmDeath(Actor p){
        if(Realm is not {} r)return;
        r.Travellers.Remove(p.Id);r.Letters.Remove(p.Id);
        if(r.Trials.TryGetValue(p.Id,out var t)&&t.Inside)
            EndTrial(p,r,t,TrialResult.Lost,"殒于"+r.Gate(t.Passed));
    }
    void RealmTerrainChanged(int map){
        if(Realm is {} r&&Area[r.Site]==map&&!Maps[map].OpenGround(Cell(r.Site)))CloseRealm(r,"地貌突变，境门消散");
    }
    void CloseRealm(SecretRealm r,string reason){
        foreach(var t in r.Trials.Values)
            if(t.Inside&&Get(t.Person) is {} p)EndTrial(p,r,t,TrialResult.Dispersed,reason);
        var summary=ArchiveRealm(r,reason);
        RealmEvent(r.Site,$"{r.Name}{reason}，入境 {summary.Entered} 人，通关 {summary.Completed} 人，负伤 {summary.Hurt} 人，补天石 {summary.Stones} 枚");
    }
    RealmRecord ArchiveRealm(SecretRealm r,string reason){
        var summary=new RealmRecord(r.Number,r.Site,r.Name,r.Formed,Tick,r.Guided,r.Trials.Count,r.Finished,
            r.Trials.Values.Count(t=>t.Result==TrialResult.Hurt),r.Trials.Values.Count(t=>t.Result==TrialResult.Lost),
            r.Trials.Values.Count(t=>t.Stone!=0),reason);
        RealmRecords.Add(summary);
        if(RealmRecords.Count>64)RealmRecords.RemoveAt(0);
        Maps[Area[r.Site]].OccupiedPlots.Remove(Cell(r.Site));Realm=null;ConstructionRevision++;
        return summary;
    }
    // Retire a saved encounter without rolling a stage, recording a failure,
    // changing earlier rewards or triggering shop activity during loading.
    void RetireRealm(SecretRealm r){
        foreach(var t in r.Trials.Values){
            if(!t.Inside||Get(t.Person) is not {} p)continue;
            p.InRealm=false;
            p.Since=Tick;p.Until=Tick+1;p.Why="原地歇息";
        }
        foreach(int id in r.Travellers){
            if(Get(id) is not {Act:Work.Wander} p||p.Focus!=r.Site)continue;
            // Finish only the current leg, including a crossing already in flight.
            p.Focus=p.Target;p.Why="就近落脚";
        }
        ArchiveRealm(r,"境门隐去");
        Groups();
    }
    void RealmTick(){
        if(!SecretRealmsEnabled)return;
        if(Tick%Month==0){
            if(Realm==null)NaturalRealm();
            if(SkyStoneSeq>0)UseSkyStones();
        }
        if(Realm is not {} r)return;
        if(Tick>=r.End){CloseRealm(r,"期满隐去");return;}
        if(r.Travellers.Count>0)foreach(int id in r.Travellers.ToArray()){
            if(Get(id) is not {} p){r.Travellers.Remove(id);continue;}
            bool closed=Tick>=r.Seal||r.Trials.Count>=r.Limit;
            if(!closed&&p.Moving&&p.Act==Work.Wander&&p.Focus==r.Site)continue;
            r.Travellers.Remove(id);
            if(!closed&&p.Site==r.Site&&RealmBlock(p)=="")AdmitTrial(p,r);
            else if(p.End>Tick)FactOf(p,Deed.Expedition,closed?"错过"+r.Name+"入境时机":"赴"+r.Name+"途中受阻，未能入境");
        }
        if(Tick<r.Seal&&Tick>r.Formed&&Tick%Month==0){NoticeRealm(r);OfferTrials(r);}
        foreach(var t in r.Trials.Values)
            if(t.Inside&&Tick>=t.Next&&Get(t.Person) is {} p&&p.End>Tick)TryGate(p,r,t);
    }
}
