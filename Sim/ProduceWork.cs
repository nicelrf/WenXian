using System.Text.Json.Serialization;

namespace WenXian.Sim;

public sealed record ProduceOrder(int Site,ProduceKind Kind,int Court=0,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool KeepForest=false);
public sealed record ProduceJob(int Site,int Cell,ProduceKind Kind,long Start,long Due,int Court=0,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] bool KeepForest=false);
public sealed record ProduceNews(int Map,int Cell,ProduceKind Kind,long Ripe,long Seen);
public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public ProduceOrder? ProduceTrip;
    [field:JsonInclude,JsonPropertyName("produceWork"),JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    [JsonIgnore,JsonPropertyName(nameof(ProduceWork))] public ProduceJob? ProduceWork {get;set{field=value;ChangedActivity();}}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<ProduceNews>? Sources;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)] public long NextProduce;
}
public sealed partial class Sect {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<ProduceNews>? Sources;
}
public sealed partial class World {
    const int ProduceMemory=8;
    readonly List<ProduceSpot> localProduce=[];
    static void KeepSource(List<ProduceNews> all,ProduceNews news){
        int i=0;
        while(i<all.Count&&(all[i].Map!=news.Map||all[i].Cell!=news.Cell))i++;
        if(i<all.Count){
            if(all[i].Seen>news.Seen||all[i].Seen==news.Seen&&all[i].Ripe>=news.Ripe)return;
            all.RemoveAt(i);
        }
        int s=0;
        while(s<all.Count&&all[s].Seen>news.Seen)s++;
        all.Insert(s,news);
        if(all.Count>ProduceMemory){
            // Retain at least the most recent site of each material when possible.
            int mask=0,drop=ProduceMemory;
            for(int n=0;n<all.Count;n++){
                int bit=1<<ProduceTypes[(int)all[n].Kind].Supply;
                if((mask&bit)!=0)drop=n;
                mask|=bit;
            }
            all.RemoveAt(drop);
        }
    }
    void RememberProduce(Actor p,ProduceNews news){
        KeepSource(p.Sources??=[],news);
        if(MemberOf(p) is {WildCourt:true} sect&&AtSect(p,sect))KeepSource(sect.Sources??=[],news);
    }
    void NoteLocalProduce(Actor p,int map){
        if(!Wild||p.Moving&&p.CrossingId!=0||p.InRealm)return;
        int cell=ActualCell(p);
        NearbyProduce(map,cell,Math.Min(8,ProduceRange(p)),localProduce);
        RecordLocalProduce(p,map,localProduce);
    }
    void RecordLocalProduce(Actor p,int map,List<ProduceSpot> spots){
        if(spots.Count>0){
            var h=spots[(int)(IdentityRoll(Seed,p.Id,unchecked((int)(Tick/Year)+8193))%(uint)spots.Count)];
            RememberProduce(p,new(map,h.Cell,h.Kind,h.Ripe,Tick));
        }
        if(p.Sources is {} list&&MemberOf(p) is {WildCourt:true} s&&AtSect(p,s))
            foreach(var n in list)if(n.Seen+Year*5>=Tick)KeepSource(s.Sources??=[],n);
    }
    ProduceNews? ShareProduce(Actor p,Actor recipient){
        if(p.Sources==null)return null;
        ProduceNews? any=null;
        foreach(var n in p.Sources){
            if(n.Seen+Year*5<Tick)continue;
            if(NeedsSupply(recipient,ProduceTypes[(int)n.Kind].Supply))return n;
            any??=n;
        }
        return any;
    }
    public void KnownProduce(Actor p,List<ProduceSpot> result){
        result.Clear();
        if(!Wild||!HasKit(p))return;
        int map=OnMap(p);if(map<0)return;
        var m=Maps[map];int cell=ActualCell(p),r=ProduceRange(p);
        if(cell<0)return;
        NearbyProduce(map,cell,r,result,false);
        void AddReports(List<ProduceNews>? list){
            if(list==null)return;
            foreach(var n in list){
                if(n.Map!=map||n.Seen+Year*5<Tick)continue;
                int d=m.DistanceSquared(cell,n.Cell);
                if(d<=r*r)continue;
                int at=result.FindIndex(h=>h.Cell==n.Cell);
                if(at>=0&&result[at].Seen>=n.Seen)continue;
                var t=ProduceTypes[(int)n.Kind];
                var h=new ProduceSpot(n.Map,n.Cell,n.Kind,n.Ripe,Math.Max(1,(t.Months*I("produceGrowth")+50)/100),t.Yield,t.Name,d,n.Seen);
                if(at>=0)result[at]=h;else result.Add(h);
            }
        }
        AddReports(p.Sources);
        if(MemberOf(p) is {WildCourt:true} s&&AtSect(p,s))AddReports(s.Sources);
        SortProduce(result);
    }
    string ProduceBlockReason(Actor p){
        if(!HasKit(p)||!Wild||OnMap(p)<0)return "须在山野地图选择成年修士";
        if(p.MountainQuarry!=0||p.Guard||p.OnDuty||p.Passenger)return "围猎、值守或同行中";
        return MedicineBlock(p);
    }
    public string GatherProduce(Actor p,int map,int cell){
        if(ProduceBlockReason(p) is {Length:>0} stop)return stop;
        if(OnMap(p)!=map||map<0||(uint)cell>=Maps[map].Cells.Length)return "须本人在此界";
        int here=ActualCell(p),r=ProduceRange(p);
        if(here<0)return "先到陆地停步";
        var m=Maps[map];
        ProduceSpot h;
        if(m.DistanceSquared(here,cell)>r*r){
            KnownProduce(p,localProduce);
            int i=localProduce.FindIndex(t=>t.Cell==cell);
            if(i<0)return "未闻此处物产，请先靠近";
            h=localProduce[i];
        }else if(CurrentProduce(map,cell,here) is {} spot)h=spot;
        else return "此地已无可取的物产";
        return TravelToProduce(p,h,here);
    }
    string TravelToProduce(Actor p,ProduceSpot h,int here,int court=0){
        if(PassageCell(h.Map,h.Cell)||here==h.Cell&&OnPassage(p))return PassageNotice;
        if(!h.Ready(Tick))return "须等到"+Lore.Date(h.Ripe)+"再采";
        if(court==0&&Supply(p.Bag,h.Supply)>(1L<<50)-h.Yield)return "行囊已满";
        if(here==h.Cell){BeginProduce(p,h.Cell,h.Kind,court);return "";}
        var m=Maps[h.Map];
        if(!m.Connected(here,h.Cell)&&!LocalFlight(p))return "山水阻隔，须先找到通路";
        int site=Locate(h.Map,h.Cell);
        string err=TravelLeg(p,site,Work.Wander,(court>0?"奉宗门差事，":"")+"前往"+h.Habitat+h.Action,true,false);
        if(err!="")return err;
        p.ProduceTrip=new(site,h.Kind,court);p.Focus=site;
        RemoveLocal(p);
        if(IsPossessed(p))Control!.Order="取材";
        return "";
    }
    public string MakeBrush(Actor p){
        if(ProduceBlockReason(p) is {Length:>0} stop)return stop;
        if(OnPassage(p))return PassageNotice;
        if(p.Bag.Brushes>0)return "已有可反复使用的符笔";
        if(p.Bag.Ore<1||p.Bag.Hide<1)return "选毫扎笔需兽皮、玄铁各一份";
        int c=ActualCell(p);
        if(c<0||!Maps[OnMap(p)].Land(c))return "请先在陆地停步";
        BeginProduce(p,c,ProduceKind.Brush);
        return "";
    }
    void BeginProduce(Actor p,int cell,ProduceKind kind,int court=0,bool keepForest=false){
        int span=ProduceTime(kind);
        string action=ProduceTypes[(int)kind].Action;
        if(p.Step is {ClearRoad:true})p.Step=null;
        p.Focus=0;
        Set(p,Work.Rest,span,(court>0?"为宗门":"")+action+"，预计"+Lore.Date(Tick+span)+"完工");
        p.ProduceWork=new(p.Site,cell,kind,Tick,Tick+span,court,keepForest);
        if(IsPossessed(p))Control!.Order=action;
        RemoveLocal(p);
        RefreshOffers(p);
    }
    void ProduceArrival(Actor p,ProduceOrder order){
        p.ProduceTrip=null;p.Focus=0;p.Act=Work.Rest;
        int map=Area[p.Site],cell=Cell(order.Site);
        if(order.Court>0&&GatheringCourt(p,order.Court)==null){
            Set(p,Work.Rest,Month/2,"宗门差事已撤，停止作业");return;
        }
        if(order.Kind==ProduceKind.Timber){ArriveToLog(p,order.Site,map,cell,order.Court,order.KeepForest);return;}
        int here=ActualCell(p),r=ProduceRange(p);
        bool observed=map==Area[order.Site]&&here>=0&&Maps[map].DistanceSquared(here,cell)<=r*r;
        var h=observed?CurrentProduce(map,cell,cell):null;
        if(p.Site==order.Site&&here==cell&&!OnPassage(p)&&h is {} spot&&spot.Kind==order.Kind&&spot.Ready(Tick)&&
            p.Water==null&&!p.Mind.Interrupted&&WildThreat(p)==null){
            BeginProduce(p,cell,spot.Kind,order.Court);return;
        }
        if(h is {} found)RememberProduce(p,new(map,cell,found.Kind,found.Ripe,Tick));
        else if(observed)p.Sources?.RemoveAll(n=>n.Map==map&&n.Cell==cell);
        string reason=h is {} left&&!left.Ready(Tick)?"已被先采，再生于"+Lore.Date(left.Ripe):"未能到达原产地，停止采制";
        p.Shop.Note(Tick,reason);
        if(IsPossessed(p)){ControlIdle(p);p.Why=reason;}else Set(p,Work.Rest,Month/2,reason);
    }
    void StopProduce(Actor p,string reason){
        p.ProduceWork=null;
        p.Shop.Note(Tick,reason);
        p.Why=reason;
    }
    void CheckProduce(Actor p,ProduceJob job){
        if(p.Site!=job.Site||p.Act!=Work.Rest||p.Moving||p.Water!=null||p.Encounter!=null||p.Mind.Interrupted||
            p.Until!=job.Due||WildThreat(p)!=null){
            StopProduce(p,"作业受阻，未得材料");
            if((p.Encounter!=null||WildThreat(p)!=null||p.Water!=null)&&job.Kind!=ProduceKind.Brush)
                LifeEvent(p,Deed.Craft,ProduceTypes[(int)job.Kind].Action+"时遇险，被迫停工，未取到材料",
                    "这一带已经不安全，先脱身，材料以后再取。");
            return;
        }
        if(Tick<job.Due)return;
        if(job.Court>0&&GatheringCourt(p,job.Court)==null){StopProduce(p,"宗门差事已撤，停止作业");return;}
        int map=Area[p.Site],c=job.Cell;
        var type=ProduceTypes[(int)job.Kind];
        if(ActualCell(p)!=c){StopProduce(p,"已离开原地，未得材料");return;}
        if(job.Kind==ProduceKind.Timber){FinishLogging(p,map,c,job.Court,job.KeepForest);return;}
        if(job.Kind==ProduceKind.Brush){
            if(p.Bag.Brushes>0||p.Bag.Hide<1||p.Bag.Ore<1){StopProduce(p,"用料或需求已变，停止扎笔");return;}
            p.Bag.Hide--;p.Bag.Ore--;AuditSupply(0,-1,"制笔");AuditSupply(1,-1,"制笔");
        }else{
            var h=CurrentProduce(map,c,c);
            if(h is not {} deposit||deposit.Kind!=job.Kind||!deposit.Ready(Tick)){
                if(h is {} stale)RememberProduce(p,new(map,c,stale.Kind,stale.Ripe,Tick));
                StopProduce(p,h==null?"产地已变，未得材料":"已被先采，未得材料");return;
            }
            if(job.Court==0&&Supply(p.Bag,type.Supply)>(1L<<50)-type.Yield){StopProduce(p,"行囊已满，停止采制");return;}
            long due=Tick+deposit.Months*Month;
            ProduceRegrowth[ProduceKey(map,Maps[map],c)]=due;
            RememberProduce(p,new(map,c,job.Kind,due,Tick));
        }
        p.ProduceWork=null;
        if(job.Court>0){
            AuditSupply(type.Supply,type.Yield,"宗门"+type.Action);
            RecordCourtHarvest(p,new(job.Court,type.Supply,type.Yield));
            return;
        }
        var project=p.Shop.Project;
        var pattern=project is {} design&&ForgeLaw.Is(design)?PatternOf(design):null;
        bool ReadyForForge()=>pattern!=null&&p.Bag.Ore>=pattern.Ore&&p.Bag.Hide>=pattern.Hide&&
            MissingForge(p.Bag,pattern,Alternate(p.Bag,pattern,p),p)=="";
        bool hadMaterials=ReadyForForge();
        Supply(p.Bag,type.Supply)+=type.Yield;
        AuditSupply(type.Supply,type.Yield,type.Action);
        string prefix=type.Action+"，得"+SupplyNames[type.Supply]+" × ";
        string log=prefix+type.Yield;
        bool completedMaterials=project!=null&&!hadMaterials&&ReadyForForge();
        if(completedMaterials)log+="，已备齐"+Formula.All[(int)project!.Value].Name+"所需材料";
        p.Shop.Note(Tick,log);
        // Keep the shop's dated entries and group ordinary repeat trips in
        // the biography. A completed set and player-directed work stand alone.
        if(!IsPossessed(p)&&job.Kind!=ProduceKind.Brush&&!completedMaterials){
            var history=p.History;
            for(int n=history.Count-1;n>=0&&history[n].Tick/Year==Tick/Year;n--){
                var f=history[n];
                if(f.Type!=Deed.Craft||!f.Text.StartsWith(prefix,StringComparison.Ordinal))continue;
                var amount=f.Text.AsSpan(prefix.Length);
                int end=amount.IndexOf('（');
                if(!int.TryParse(end<0?amount:amount[..end],out int previous))continue;
                history[n]=f with {Text=prefix+(previous+type.Yield)+"（本年合计）"};
                RefreshOffers(p);return;
            }
        }
        if(completedMaterials||job.Kind==ProduceKind.Brush&&!p.History.Any(f=>f.Type==Deed.Craft&&f.Tag==FactTag.FirstBrush)){
            if(job.Kind==ProduceKind.Brush){
                FactOf(p,Deed.Craft,log,personal:true,tag:FactTag.FirstBrush);
                Think(p,"第一支符笔扎好了，纸墨齐备时便能着手画符。");
            }else LifeEvent(p,Deed.Craft,log,"备了这些日子的材料总算凑齐，可以照图开工了。");
        }else FactOf(p,Deed.Craft,log,personal:true);
        RefreshOffers(p);
    }
    void ValidateProduction(){
        if(!ValidProducePlots())throw new InvalidDataException("物产再生记录异常");
        bool ValidTip(ProduceNews n)=>n!=null&&(uint)n.Map<Maps.Length&&(uint)n.Cell<Maps[n.Map].Cells.Length&&
            (uint)n.Kind<(int)ProduceKind.Brush&&n.Seen>=0&&n.Seen<=Tick&&n.Ripe>=0&&n.Ripe<=n.Seen+Year*5;
        void CheckNews(List<ProduceNews>? list){
            if(list!=null&&(list.Count>ProduceMemory||list.Any(n=>!ValidTip(n))))
                throw new InvalidDataException("物产消息异常");
        }
        foreach(var l in FieldMail)if(l.Produce is {} n&&!ValidTip(n))throw new InvalidDataException("产地来信异常");
        foreach(var s in Sects.Values)CheckNews(s.Sources);
        foreach(var p in People){
            CheckNews(p.Sources);
            if(p.NextProduce<0||p.NextProduce>Tick+Year*3||p.Shop?.NeedMaterials is {} bill&&
                (bill.Units is <1 or >18||bill.Extra is <1 or >10||bill.Forge&&bill.Brush))
                throw new InvalidDataException("备料记录异常");
            if(p.ProduceTrip is {} trip&&(p.Child||!p.Moving||p.Act!=Work.Wander||p.Target!=trip.Site||
                !ValidSite(trip.Site)||Area[trip.Site]!=Area[p.Site]||p.HerbTrip!=null||
                (uint)trip.Kind>=(int)ProduceKind.Brush&&trip.Kind!=ProduceKind.Timber||!ValidGatherOrder(p,trip.Court)))
                throw new InvalidDataException("取材行程异常");
            if(p.ProduceWork is {} j&&(p.Child||j.Site!=p.Site||p.Moving||p.Furnace!=null||p.Act!=Work.Rest||
                (uint)j.Cell>=Maps[Area[p.Site]].Cells.Length||j.Start<0||j.Start>Tick||j.Due<=Tick||j.Due!=p.Until||
                j.Due>j.Start+Month*3||!Enum.IsDefined(j.Kind)||!ValidGatherOrder(p,j.Court)||j.Court>0&&j.Kind==ProduceKind.Brush))
                throw new InvalidDataException("采制作业异常");
        }
    }
}
