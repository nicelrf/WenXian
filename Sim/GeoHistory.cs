using System.Text.Json.Serialization;

namespace WenXian.Sim;

// The durable address remains the original (map,cell). A survey is rebuilt
// from that map at load. Save identities and changes, never per-cell owners.
public enum GeoEvent { Named, Renamed, Split, Merged, Reformed, Appeared, Vanished }
public sealed record GeoChange(GeoEvent Event,int From,string Before,int To,string After,int Cell){
    public string Description()=>Event switch{
        GeoEvent.Named or GeoEvent.Renamed=>Before+"更名为"+After,
        GeoEvent.Split=>Before+"分出"+After,
        GeoEvent.Merged=>Before+"并入"+After,
        GeoEvent.Appeared=>"新成"+After,
        GeoEvent.Vanished=>Before+"原貌已失",
        _=>Before==After?Before+"地貌改变":Before+"易形，今称"+After
    };
}
public sealed record GeoReference(int Map,int Cell,string Name,int Id);
public sealed record GeoPrior(string Name,int[] Sites);
public sealed record GeoEdit(int Map,long Tick,long LastFact,GeoChange[] Changes,GeoPrior[] Prior);
public sealed partial class World {
    public List<GeoFeature>[]? Gazetteers;
    public List<GeoEdit> GeoEdits=[];
    GeoChart[] charts=[];
    readonly Dictionary<int,List<(int Revision,string Name)>> geoPast=[];

    public IReadOnlyList<GeoFeature> Landmarks(int map)=>(uint)map<charts.Length?charts[map].Features:[];
    public GeoFeature? GeoAt(int map,int cell,bool ground=false)=>
        (uint)map<charts.Length&&(uint)cell<Maps[map].Cells.Length?charts[map].At(cell,ground):null;
    public string GeoName(int map,int x,int y){
        if((uint)map>=Maps.Length||(uint)x>=Maps[map].Width||(uint)y>=Maps[map].Height)return "";
        return IsGreatWild(map)?Maps[map].Name:GeoAt(map,y*Maps[map].Width+x)?.Name??"";
    }
    public string Here(Actor p){
        int map=OnMap(p);
        if(map<0)return "跨界途中";
        int cell=ActualCell(p);
        if(!Wild||cell<0)return Place(p.Site);
        return CellLabel(map,cell,GeoAt(map,cell)?.Name??"");
    }
    string CellLabel(int map,int cell,string name){
        var m=Maps[map];
        string place=IsGreatWild(map)?m.Name:(Maps.Length==1?"":m.Name+"·")+(name==""?"山野":name);
        return place+$"({cell%m.Width},{cell/m.Width})";
    }
    // A fact id separates events from two edits while time is paused. For
    // events without a serial, use the name on entering that tick.
    public string PlaceAt(int site,long tick,long factId=0){
        if(!geoPast.TryGetValue(site,out var history))return Place(site);
        foreach(var (revision,old) in history){
            var edit=GeoEdits[revision];
            if(edit.Tick>tick||edit.Tick==tick&&edit.LastFact>=factId)
                return CellLabel(Area[site],Cell(site),old);
        }
        return Place(site);
    }
    string AtEdition(int site,int edition){
        if(geoPast.TryGetValue(site,out var history))
            foreach(var (revision,old) in history)
                if(revision>=edition)return CellLabel(Area[site],Cell(site),old);
        return Place(site);
    }
    public string EventPlace(Annal e)=>e.Landmark is {} marker?CellLabel(marker.Map,marker.Cell,marker.Name):
        e.Site<0?"":AtEdition(e.Site,e.GeoEdition);

    // Deliberate renamings are public history even when nobody has ever
    // visited the place. Project those from the gazetteer. Creating a Site
    // just to display the entry would change future address allocation.
    IEnumerable<Annal> GeoAnnals(int map){
        foreach(var edit in GeoEdits){
            if(map>=0&&edit.Map!=map)continue;
            foreach(var change in edit.Changes){
                if(change.Event is not (GeoEvent.Named or GeoEvent.Renamed))continue;
                var point=new GeoReference(edit.Map,change.Cell,change.After,change.To);
                yield return new Annal(edit.Tick,-1,Maps[edit.Map].Name+" · "+change.Description(),"山河",Category:"易名"){
                    Landmark=point
                };
            }
        }
    }

    void IndexGeoEdit(GeoEdit edit,int revision){
        foreach(var group in edit.Prior){
            if(group==null||group.Sites==null||group.Name!=""&&!GeoNames.Valid(group.Name))
                throw new InvalidDataException("山河旧址有误");
            foreach(int site in group.Sites){
                if(!ValidSite(site)||Area[site]!=edit.Map)throw new InvalidDataException("山河旧址跨界或越界");
                if(!geoPast.TryGetValue(site,out var history))geoPast.Add(site,history=[]);
                if(history.Count>0&&history[^1].Revision>=revision)throw new InvalidDataException("山河旧址重复");
                history.Add((revision,group.Name));
            }
        }
    }
    void PrepareNames(){
        charts=new GeoChart[Maps.Length];
        geoPast.Clear();
        bool first=Gazetteers==null;
        if(GeoEdits==null||first&&GeoEdits.Count!=0||!first&&Gazetteers!.Length!=Maps.Length)
            throw new InvalidDataException("山河图志与地图数目不符");
        Gazetteers??=new List<GeoFeature>[Maps.Length];
        for(int map=0;map<Maps.Length;map++){
            if(IsGreatWild(map)){
                charts[map]=new();
                Gazetteers[map]=charts[map].Features;
                continue;
            }
            var stored=Gazetteers[map];
            var region=Maps[map];
            int minimumArea=GeoFeature.MinimumNamedArea(region);
            // Existing gazetteers record their identities and can still be
            // reconstructed at their original survey scale.
            bool regional=stored==null||!stored.Exists(f=>f!=null&&f.Area<minimumArea);
            var chart=charts[map]=new(region,regional);
            if(first){
                GenerateNames(map,chart,null,[]);
                Gazetteers[map]=chart.Features;
                continue;
            }
            if(stored==null||stored.Count!=chart.Features.Count)throw new InvalidDataException("地名数目与地貌不符");
            HashSet<int> ids=[];
            HashSet<string> names=new(Maps.Select(m=>m.Name));
            for(int i=0;i<stored.Count;i++){
                var f=chart.Features[i];var g=stored[i];
                if(g==null||g.Id<=0||g.Id==int.MaxValue||!ids.Add(g.Id)||!GeoNames.Valid(g.Name)||!names.Add(g.Name)||
                    f.First!=g.First||f.Area!=g.Area||f.Kind!=g.Kind||f.Anchor!=g.Anchor)
                    throw new InvalidDataException("山河地名、编号或地貌不符");
                chart.Features[i]=g;
            }
            Gazetteers[map]=chart.Features;
        }
    }
    void RestoreGeoHistory(){
        long last=0,serial=0;
        for(int i=0;i<GeoEdits.Count;i++){
            var entry=GeoEdits[i];
            if(entry==null||(uint)entry.Map>=Maps.Length||entry.Tick<last||entry.Tick>Tick||
                entry.LastFact<serial||entry.LastFact>Serial||entry.Changes==null||entry.Prior==null)
                throw new InvalidDataException("山河沿革时间或界别有误");
            last=entry.Tick;serial=entry.LastFact;
            // Keep edition numbers used by human-world histories and crossings.
            if(IsGreatWild(entry.Map)){
                GeoEdits[i]=entry with {Changes=[],Prior=[]};
                continue;
            }
            foreach(var d in entry.Changes)
                if(d==null||!Enum.IsDefined(d.Event)||(uint)d.Cell>=Maps[entry.Map].Cells.Length||
                    d.From<0||d.To<0||d.From==int.MaxValue||d.To==int.MaxValue||
                    (d.Event==GeoEvent.Appeared?d.From!=0||d.Before!="":d.From==0||!GeoNames.Valid(d.Before))||
                    (d.Event==GeoEvent.Vanished?d.To!=0||d.After!="":d.To==0||!GeoNames.Valid(d.After)))
                    throw new InvalidDataException("山河沿革地名或地点异常");
            IndexGeoEdit(entry,i);
        }
        CheckGeoIdentities();
        bool Bad(int edition)=>(uint)edition>GeoEdits.Count;
        if(Annals.Any(e=>Bad(e.GeoEdition))||Laws.Any(f=>f.Lineage.Any(t=>Bad(t.GeoEdition)))||
            Crossings.Any(x=>Bad(x.GeoStart)||Bad(x.GeoEnd)))throw new InvalidDataException("事发时的山河卷次有误");
    }
    // Walk changes backwards. Every new name must still be on the
    // surviving feature, or have been removed by a later dated entry.
    void CheckGeoIdentities(){
        if(GeoEdits.Count==0){
            if(charts.Any(c=>c.Features.Exists(f=>f.Custom)))throw new InvalidDataException("手定地名缺少源流");
            return;
        }
        var known=charts.Select(c=>c.Features.ToDictionary(f=>f.Id,f=>f.Name)).ToArray();
        static void Require(bool ok){
            if(!ok)throw new InvalidDataException("山河沿革与现名不符");
        }
        for(int i=GeoEdits.Count-1;i>=0;i--){
            var edit=GeoEdits[i];var here=known[edit.Map];
            foreach(var d in edit.Changes){
                if(d.To!=0)Require(here.GetValueOrDefault(d.To)==d.After);
                Require(Math.Max(d.From,d.To)<=1024L*(i+2));
                Require(d.Event is GeoEvent.Reformed or GeoEvent.Named or GeoEvent.Renamed?
                    d.From==d.To:d.From!=d.To);
            }
            foreach(var d in edit.Changes){
                if(d.Event is GeoEvent.Appeared or GeoEvent.Split)Require(here.Remove(d.To));
                else if(d.Event is GeoEvent.Merged or GeoEvent.Vanished)Require(here.TryAdd(d.From,d.Before));
                else here[d.From]=d.Before;
            }
            foreach(var d in edit.Changes)if(d.From!=0)Require(here.GetValueOrDefault(d.From)==d.Before);
            Require(here.Count<=1024);
            var names=new HashSet<string>(here.Values);
            Require(names.Count==here.Count&&edit.Prior.All(g=>g.Name==""||names.Contains(g.Name)));
        }
    }
    bool ReservedGeoName(string name)=>Gazetteers!=null&&Gazetteers.Any(list=>list.Any(f=>f.Name==name));
    public string RenameGeo(int map,int id,string proposed){
        if(IsGreatWild(map))return "十万大山不另取地名";
        if((uint)map>=charts.Length||charts[map].Features.Find(f=>f.Id==id) is not {} f)return "此地已无原貌";
        string name=proposed.Trim();
        if(!GeoNames.Valid(name))return "地名限二至八个汉字，请避开宗派称谓和通用称呼";
        if(f.Name==name)return "与现名相同";
        if(name=="十万大山"||Maps.Any(m=>m.Name==name)||Dynasties.Values.Any(d=>d.Name==name))return "请避开界名和宗门名";
        if(charts[map].Features.Exists(g=>g.Name==name))return "本界已有此名";
        if(GeoEdits.Any(x=>x.Map==map&&x.Changes.Any(d=>d.From!=id&&d.Before==name||d.To!=id&&d.After==name)))
            return "此名已载于本界别处的沿革";
        GeoChange change=new(f.Custom?GeoEvent.Renamed:GeoEvent.Named,id,f.Name,id,name,f.Anchor);
        f.Name=name;f.Custom=true;
        RefreshGeoAddresses(map,[change],charts[map],change);
        return "";
    }
    void RefreshGeoAddresses(int map,List<GeoChange> changes,GeoChart previous,GeoChange? rename=null){
        Dictionary<string,List<int>> old=[];
        foreach(var (site,cell) in Maps[map].Coordinates){
            var feature=charts[map].At(cell);
            if(rename!=null&&feature?.Id!=rename.From)continue;
            string label=rename?.Before??previous.At(cell)?.Name??"";
            if(label==(feature?.Name??""))continue;
            string next=CellLabel(map,cell,feature?.Name??"");
            if(!old.TryGetValue(label,out var group))old[label]=group=[];
            group.Add(site);
            places[site]=next;restText[site]="在"+next+"歇脚";
            reachedText[site]="抵"+next;trainingText[site]="借"+next+"的灵气静修";
        }
        if(old.Count==0&&changes.Count==0)return;
        arrivalText.Clear();
        var edit=new GeoEdit(map,Tick,Serial,changes.ToArray(),old.Select(g=>new GeoPrior(g.Key,g.Value.ToArray())).ToArray());
        IndexGeoEdit(edit,GeoEdits.Count);GeoEdits.Add(edit);
    }
    // Called in the map job. The returned closure is the only part allowed
    // to mutate the world. Abandoned drafts cannot rename, retire or log.
    Action Resurvey(int map,Region m){
        var previous=charts[map];
        var chart=new GeoChart(m,previous.RegionalNames);
        List<GeoChange> changes=[];
        GenerateNames(map,chart,previous,changes);
        return ()=>{
            charts[map]=chart;Gazetteers![map]=chart.Features;
            RefreshGeoAddresses(map,changes,previous);
        };
    }
    void GenerateNames(int map,GeoChart chart,GeoChart? old,List<GeoChange> changes){
        int serial=0;
        HashSet<string> used=new(Maps.Select(m=>m.Name));
        used.UnionWith(Dynasties.Values.Select(d=>d.Name));
        HashSet<string> stems=[];
        void Reserve(int id,string name){
            serial=Math.Max(serial,id);
            if(name.Length==0)return;
            used.Add(name);stems.Add(name[..^1]);
        }
        foreach(var edit in GeoEdits)if(edit.Map==map)
            foreach(var d in edit.Changes){Reserve(d.From,d.Before);Reserve(d.To,d.After);}
        var current=chart.Features;
        List<GeoFeature> previous=old?.Features??[];
        foreach(var f in previous)Reserve(f.Id,f.Name);
        // Match inherited identities one-to-one. A hand-named feature has
        // priority at a merger. Otherwise prefer the largest shared area.
        var pairs=old?.Intersections(chart).OrderByDescending(p=>previous[p.Key.Old].Custom)
            .ThenByDescending(p=>p.Value).ThenBy(p=>previous[p.Key.Old].Id)
            .ThenBy(p=>current[p.Key.New].First).ToArray()??[];
        Dictionary<int,int> survivors=[],origins=[],parent=[],child=[];
        foreach(var (key,_) in pairs){
            parent.TryAdd(key.New,key.Old);child.TryAdd(key.Old,key.New);
            if(survivors.ContainsKey(key.Old)||origins.ContainsKey(key.New))continue;
            survivors[key.Old]=key.New;origins[key.New]=key.Old;
        }
        for(int i=0;i<current.Count;i++){
            var f=current[i];
            GeoFeature? prior=origins.TryGetValue(i,out int j)?previous[j]:null;
            f.Id=prior?.Id??checked(++serial);f.Custom=prior?.Custom==true;
            f.Name=prior!=null&&(prior.Kind==f.Kind||prior.Custom)?prior.Name:
                GeoNames.Draw(Maps[map],map,f,used,stems,prior?.Name??"");
            Reserve(f.Id,f.Name);
            if(prior!=null&&prior.Kind!=f.Kind)
                changes.Add(new(GeoEvent.Reformed,f.Id,prior.Name,f.Id,f.Name,f.Anchor));
        }
        if(old==null)return;
        for(int i=0;i<current.Count;i++){
            if(origins.ContainsKey(i))continue;
            var f=current[i];
            if(parent.TryGetValue(i,out int j)){
                var source=previous[j];
                changes.Add(new(GeoEvent.Split,source.Id,source.Name,f.Id,f.Name,f.Anchor));
            }else changes.Add(new(GeoEvent.Appeared,0,"",f.Id,f.Name,f.Anchor));
        }
        for(int j=0;j<previous.Count;j++){
            if(survivors.ContainsKey(j))continue;
            var prior=previous[j];
            if(child.TryGetValue(j,out int i)){
                var f=current[i];
                changes.Add(new(GeoEvent.Merged,prior.Id,prior.Name,f.Id,f.Name,prior.Anchor));
            }else changes.Add(new(GeoEvent.Vanished,prior.Id,prior.Name,0,"",prior.Anchor));
        }
    }
}
