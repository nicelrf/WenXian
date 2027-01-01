using Godot;
using WenXian.Sim;
using V=Godot.Vector2;
using Drug=WenXian.Sim.Medicine;
namespace WenXian.Game;

public partial class Main {
    readonly List<HerbSpot> remedyRows=[],mapHerbs=[];
    readonly List<HerbNote> herbNotes=[];
    static readonly string[] medicineTabs=["附近灵植","丹方与炉火","药匣与来源","寻药见闻"];
    int herbNoteFilter=-1;
    int medicineOwner,medicineMap,herbFilter=-1,highlightCell=-1,highlightMap=-1;
    bool herbNames;
    static readonly Color[] blossoms=[new("ffdd85"),new("ff785b"),new("d2bcff"),new("b0f2ec"),new("f4faff")];
    long drugSelection;
    int requestedDrug=-1;
    void OpenMedicine(Actor? person=null,int tab=0,int mark=-1,int drug=-1){
        if(Arena||!world.Wild){Notice("请在山野地图中查看药庐");return;}
        var p=world.Get(world.PossessedId)??person??world.Get(selected);
        medicineOwner=p?.Id??0;requestedDrug=drug;drugSelection=0;
        medicineMap=p!=null&&world.OnMap(p)>=0?world.OnMap(p):current;
        Open(Page.Medicine);sub=tab;herbFilter=herbNoteFilter=-1;
        highlightCell=mark;highlightMap=current;
        toastLife=0;
    }
    static int HerbCenter(Region m,V at){
        int x=Math.Clamp((int)Math.Floor(at.X/64+at.Y/32+m.Width*.5),0,m.Width-1);
        int y=Math.Clamp((int)Math.Floor(at.Y/32-at.X/64+m.Height*.5),0,m.Height-1);
        return y*m.Width+x;
    }
    void GoToHerb(HerbSpot h){
        Open(Page.Game);following=0;current=h.Map;
        var t=world.Maps[current].Point(h.Cell);
        zoom=2.1f;camera=new(t.X+(selected==0?0:TrackOffset/zoom),t.Y-16);
        highlightCell=h.Cell;highlightMap=h.Map;herbNames=true;
    }
    readonly HerbBatch herbs=new();
    readonly List<HerbBatch.Glyph> visibleHerbs=new();
    void DrawMapHerbs(Region m){
        mapHerbs.Clear();
        if(!live||view!=Page.Game||placing||zoom<(herbNames?.6f:1.1f))return;
        world.NearbyHerbs(current,HerbCenter(m,camera),Math.Min(75,(int)(36/zoom)+4),mapHerbs,false);
        bool mountain=world.IsGreatWild(current);
        bool retain=!herbNames&&(highlightMap!=current||highlightCell<0)&&!mountain;
        visibleHerbs.Clear();
        float scale=Math.Min(3,zoom);
        foreach(var h in mapHerbs){
            var pos=CellScreen(m,h.Cell);
            if(pos.X<0||pos.X>1440||pos.Y<0||pos.Y>930)continue;
            bool ripe=h.Ready(world.Tick);
            if(herbNames&&ripe||h.Map==highlightMap&&h.Cell==highlightCell)
                GroundRing(pos,12*zoom,new Color("fff0adc0"),1.6f);
            visibleHerbs.Add(new(pos,h.Kind,ripe,m.Cells[h.Cell]==2));
        }
        // The mountain's beds are drawn on the main canvas. Keep its herbs
        // above those beds, and place all search rings below the plants.
        var target=retain
            ? herbs.BeginLayer(floor.GetCanvasItem(),mapWardrobe!.Material.GetRid(),visibleHerbs,scale)
            : GetCanvasItem();
        if(target!=default)herbs.DrawMap(target,visibleHerbs,scale,mountain);
    }
    void HerbLabels(Region m,List<Rect2> occupied){
        if(!herbNames||zoom<.6f)return;
        foreach(var h in mapHerbs){
            bool ripe=h.Ready(world.Tick);
            float height=herbs.Height(h.Kind,ripe)*Math.Min(3,zoom);
            var v=CellScreen(m,h.Cell)-new V(0,height+12);
            if(v.Y<104||v.Y>797||v.X<46||v.X>1394||world.PossessedId!=0&&v.Y>657&&v.X<954)continue;
            bool marked=h.Cell==highlightCell&&current==highlightMap;
            var box=new Rect2(v.X-40,v.Y-15,80,24);
            if(OverlapsLabel(occupied,box))continue;
            occupied.Add(box);
            bool hot=Hit(v.X-40,v.Y-15,80,24,()=>OpenMedicine(mark:h.Cell));
            Fill(v.X-40,v.Y-15,80,24,hot?jade:new Color("11362ee5"));
            if(marked)Border(v.X-40,v.Y-15,80,24,gold);
            T(v.X,v.Y+3,Drug.Names[h.Find>=0?h.Find:h.Kind],15,ripe?h.Find>=0?gold:blossoms[h.Kind]:silver,78,1);
            if(hot)Hint(Drug.Names[h.Kind]+(h.Find<0?"":" · 伴生"+Drug.Names[h.Find]),$"{h.Habitat} · "+
                (ripe?$"可采 {h.Yield} 份":"成熟于"+Lore.Date(h.Ripe))+(h.Find<0?"":"\n"+Drug.Notes[h.Find])+"\n双击查看药庐");
        }
    }
    void MedicineAction(Actor p,string issue,string note){
        if(issue!=""){Notice(issue);return;}
        Select(p.Id,true);
        Notice(note+(speed==0?world.PossessedId!=0?"  ·  按 0 继续":"  ·  空格继续":""));
    }
    void MedicinePanel(){
        var p=world.Get(medicineOwner);
        var m=world.Maps[medicineMap];
        string place=p!=null?world.Place(p.Site):m.Name+" · 以视野中心为准";
        Modal("药庐",place+"     /     "+Lore.Date(world.Tick)+"     /     灵植采后再生，先到先得。",115,45,1210,808);
        Btn(876,71,126,36,"山野物产",()=>OpenProduce(p));
        Btn(1016,71,184,36,herbNames?"隐藏地图药名":"标出地图药名",()=>{herbNames=!herbNames;Open(Page.Game);},herbNames?1:0);
        ArchiveNight(146,177,289,644,true);
        T(172,222,p?.Name??"山中草木",26,ink,235,0,true);
        T(172,255,p==null?"双击地图修士后可安排药事":world.RealmName(p)+"   ·   "+CurrentDuty(p),16,mute,239);
        Line(172,276,236,new Color(jade,.44f));
        if(p!=null){
            T(172,310,"熟练度",17,mute,160);
            T(406,310,p.MedicineSkill+" / 100",17,jade,109,2);
            Bar(172,323,234,p.MedicineSkill/100f,mute);
            T(172,373,p.Furnace!=null?"炉火未熄":"炉中无药",21,ink,228,0,true);
            if(p.Furnace is {} job){
                T(172,406,Drug.Recipes[job.Formula].Name+"  ·  "+job.Chance+"%",17,jade,235);
                T(172,434,$"余 {job.Due-world.Tick} 刻",17,mute,235);
                Bar(172,450,234,(float)(world.Tick-job.Start)/(job.Due-job.Start),jade);
            }else{
                Paragraph(172,406,p.SavedRecipe>0?"留料 · "+Drug.Recipes[p.SavedRecipe-1].Name+"\n囊中所需原料优先留用。":
                    "开炉即耗材，失败不退。\n本宗建有炼丹房时，回宗\n开炉多一成把握。",16,14,3,mute);
            }
            Line(172,487,234,new Color(jade,.38f));
            T(172,524,"随身药物",17,mute,120);
            T(407,524,(p.Bag.Medicines?.Count??0)+" 件",17,ink,91,2);
            T(172,562,"容貌",17,mute);
            T(407,562,p.FaceKept?"已定颜":"随年岁变化",17,ink,161,2);
            T(172,600,"伤势",17,mute);
            T(407,600,p.DisabledByWound?"有永久伤残":p.Act==Work.Heal?"调养中":"无恙",17,ink,160,2);
            if(!p.Child){
                Btn(172,682,234,42,"交易行   F4",()=>OpenExchange(p),1);
                Btn(172,745,234,42,"返回行囊",()=>{Select(p.Id,false);OpenPouch();});
            }
        }else{
            for(int k=0;k<Drug.Bone;k++){
                int y=323+90*k;
                herbs.DrawPlate(DrawingCanvas,new V(189,y+8),k,1.7f,true);
                T(221,y,Drug.Names[k],19,ink,170,0,true);
                T(171,y+31,Drug.Notes[k],15,mute,236);
            }
        }
        int tabs=p is {Child:false}?4:3,step=tabs==3?278:208;
        if(sub>=tabs){sub=0;index=0;}
        for(int i=0;i<tabs;i++){
            int j=i;
            ArchiveTab(465+i*step,177,step-11,46,medicineTabs[i],()=>{sub=j;index=0;drugSelection=0;},sub==i,20);
        }
        if(sub==0)PlantRows(m,p);
        else if(sub==1)RecipeRows(p);
        else if(sub==3&&p!=null)HerbNoteRows(p);
        else MedicineBag(p);
    }
    void HerbFilters(bool notes){
        for(int i=-1;i<Drug.Bone;i++){
            int key=i,x=466+(i+1)*115;
            bool hot=Hit(x,237,109,34,()=>{if(notes)herbNoteFilter=key;else herbFilter=key;index=0;});
            ArchiveTag(x,238,109,i<0?"全部":Drug.Names[i],hot?ink:jade,(notes?herbNoteFilter:herbFilter)==key);
        }
    }
    string HerbActivity(Actor p){
        string recent=world.HerbSearchStatus(p);
        if(p.HerbTrip is {Scout:false} trip&&(recent==""||p.SearchHerb?.Result!=HerbResult.Seen))
            return "正在前往采摘"+Drug.Names[trip.Kind];
        if(recent!="")return recent;
        return p.SavedRecipe>0?"正为"+Drug.Recipes[p.SavedRecipe-1].Name+"留料":"近日未记下寻药行程";
    }
    void HerbNoteRows(Actor p){
        // This page is a record of what was seen. Never probe distant plots or
        // update a person's knowledge while browsing the journal.
        world.KnownHerbNotes(p,herbNotes);
        if(herbNoteFilter>=0)herbNotes.RemoveAll(n=>n.Kind!=herbNoteFilter);
        HerbFilters(true);
        T(1284,261,herbNotes.Count+" 条",16,mute,106,2);
        Fill(465,284,823,63,celadon);
        ArchiveTag(478,300,92,"寻药近况",jade,true);
        T(585,309,HerbActivity(p),18,ink,685,0,true);
        T(585,334,herbNoteFilter<0?"药草或已被人采走，旧闻须到场查实。":Drug.Names[herbNoteFilter]+"  ·  "+Drug.Notes[herbNoteFilter],15,mute,685);
        if(herbNotes.Count==0){
            T(875,486,herbNoteFilter<0?"近五年未记下灵植见闻":"近五年未记下"+Drug.Names[herbNoteFilter]+"的生处",22,ink,780,1,true);
            T(875,527,"沿途亲见的灵植、相谈时听来的消息，都会记在这里。",17,mute,782,1);
            if(world.OnMap(p)==medicineMap)
                Btn(787,555,176,42,"查看附近灵植",()=>{sub=0;index=0;herbFilter=herbNoteFilter;highlightCell=-1;});
        }
        Pager(herbNotes.Count,5,1138,774);
        int y=355;
        foreach(var note in herbNotes.Skip(index*5).Take(5)){
            var map=world.Maps[note.Map];
            string name=Drug.Names[note.Kind],where=$"{map.Name}  ({note.Cell%map.Width}, {note.Cell/map.Width})";
            bool own=note.Source==0,ripe=note.Ripe<=note.Seen,wait=note.Ripe>world.Tick;
            string teller=own?"":world.Who(note.Source);
            string source=own?"亲见":teller=="无"?"听闻":"听闻  ·  "+teller;
            string timing=ripe?"当时已熟":wait?"候采":"已到预计采期";
            string estimate=ripe?"须再往查探":"预计 "+Lore.Date(note.Ripe)+" 成熟";
            ItemIcon(name,496,y+37,49);
            T(535,y+29,name,20,ink,195,0,true);
            T(535,y+55,where,15,mute,213);
            T(762,y+29,source,17,own?jade:ink,222);
            T(762,y+55,Lore.Date(note.Seen),15,mute,220);
            T(1003,y+29,timing,17,wait?jade:ink,273);
            T(1003,y+55,estimate,15,mute,275);
            if(ProfileHover(465,y,823,74))
                Hint(name+"  ·  "+source,where+"\n"+Lore.Date(note.Seen)+" 所见，"+(ripe?"当时已熟。":estimate+"。")+"\n旧闻只记当时的情形，抵达后才知能否采得。");
            Line(465,y+75,823,line);y+=81;
        }
        T(466,798,"最多记十处。自最初亲见起保留五年，转述不延长。",16,mute,518);
    }
    void PlantRows(Region m,Actor? p){
        bool local=p!=null&&world.OnMap(p)==medicineMap;
        int center=local?world.ActualCell(p!):HerbCenter(m,camera);
        int radius=local?world.HerbRange(p!):20;
        world.NearbyHerbs(medicineMap,center,radius,remedyRows);
        if(highlightMap==medicineMap&&highlightCell>=0&&!remedyRows.Any(h=>h.Cell==highlightCell)){
            var singled=new List<HerbSpot>();world.NearbyHerbs(medicineMap,highlightCell,0,singled);
            if(singled.Count==1&&center>=0)remedyRows.Insert(0,singled[0] with{Distance2=m.DistanceSquared(center,highlightCell)});
        }
        if(herbFilter>=0)remedyRows.RemoveAll(h=>h.Kind!=herbFilter);
        if(highlightMap==medicineMap&&remedyRows.FindIndex(h=>h.Cell==highlightCell) is int row&&row>0){
            var focus=remedyRows[row];remedyRows.RemoveAt(row);remedyRows.Insert(0,focus);
        }
        HerbFilters(false);
        T(1284,261,radius+" 里内",16,mute,106,2);
        if(remedyRows.Count==0)T(871,475,"这附近暂无此类灵植",20,mute,715,1);
        Pager(remedyRows.Count,6,1010,774);
        int y=287;
        foreach(var h in remedyRows.Skip(index*6).Take(6)){
            bool ready=h.Ready(world.Tick);
            if(h.Cell==highlightCell&&highlightMap==h.Map)Fill(463,y,826,73,celadon);
            herbs.DrawPlate(DrawingCanvas,new V(495,y+52),h.Kind,2.15f,ready);
            T(532,y+28,Drug.Names[h.Kind]+" · "+(h.Find<0?h.Habitat:Drug.Names[h.Find]),20,ink,275,0,true);
            if(h.Specialty is >=0 and var rare&&ProfileHover(465,y,603,74))
                Hint(Drug.Names[rare],Drug.Notes[rare]+"\n采得一份，交易行基价 "+Drug.Price[rare]+" 灵石");
            T(532,y+55,$"({h.Cell%m.Width},{h.Cell/m.Width})   距 {Math.Sqrt(h.Distance2):0.#} 里    灵气 {m.Qi(h.Cell,world.Tick):0.00}",15,mute,281);
            T(823,y+29,ready?$"可采 {h.Yield} 份":Lore.Date(h.Ripe)+" 成熟",17,ready?jade:mute,230);
            T(823,y+55,$"采后约 {h.Months} 个月再生",15,mute,225);
            Btn(1070,y+16,93,40,"定位",()=>GoToHerb(h));
            if(p!=null&&ready&&!p.Child&&h.Distance2>radius*radius)T(1227,y+42,"须先靠近",16,mute,110,1);
            else if(p!=null&&ready&&!p.Child)Btn(1173,y+16,110,40,"前往采摘",()=>{
                string issue=world.GatherMedicine(p,h.Map,h.Cell);
                MedicineAction(p,issue,(p.Moving?"动身采摘":"已采得")+Drug.Names[h.Kind]);
            },1);
            Line(463,y+74,825,line);y+=78;
        }
        T(466,798,"按 U 开药庐  ·  拉近可看花叶",16,mute,346);
    }
    void RecipeRows(Actor? p){
        int y=239;
        const int pageSize=7;
        Pager(Drug.Recipes.Length,pageSize,1010,774);
        for(int i=index*pageSize;i<Math.Min((index+1)*pageSize,Drug.Recipes.Length);i++){
            int k=i;var f=Drug.Recipes[i];bool saved=p?.SavedRecipe==i+1;
            bool ready=p!=null&&world.HasIngredients(p,i);
            if(saved)Fill(463,y,826,72,celadon);
            if(new Rect2(464,y,624,73).HasPoint(pointer))
                Hint(Drug.Names[f.Product],Drug.Notes[f.Product]+"\n"+f.Name+" · "+(ready?"药材已备齐":p==null?"选中修士后查看药材":"尚缺"+world.MissingIngredients(p,i)));
            ItemIcon(Drug.Names[f.Product],487,y+36,44);
            T(511,y+29,Drug.Names[f.Product]+" × "+f.Yield,19,ink,125,0,true);
            T(511,y+55,f.Name,15,mute,125);
            T(640,y+28,string.Join("   ",f.Inputs.Select(t=>Drug.Names[t.Kind]+"×"+t.Count)),16,ink,335);
            string effect=f.Product==Drug.Spring?$"本次养伤缩短 {world.I("medicineHeal")}%":Drug.Notes[f.Product];
            T(640,y+54,effect,15,mute,335);
            T(1064,y+29,(p==null?f.Chance:world.BrewChance(p,i))+"%",18,jade,88,2);
            int ticks=world.BrewTime(i);
            T(1064,y+55,ticks%World.Month==0?ticks/World.Month+" 个月":ticks+" 刻",15,mute,88,2);
            if(p!=null&&!p.Child){
                Btn(1085,y+16,95,40,saved?"取消留料":"留料",()=>{
                    if(!world.ReserveMedicine(p,k))Notice("守火期间暂不能调整留料");
                },saved?1:0);
                Btn(1190,y+16,92,40,ready?"开炉":"缺料",()=>{
                    if(!ready){Notice("尚缺"+world.MissingIngredients(p,k));return;}
                    MedicineAction(p,world.BrewMedicine(p,k),"开炉炼制"+Drug.Names[f.Product]);
                },ready?1:0);
            }
            Line(463,y+73,825,line);y+=75;
        }
        T(470,800,"悬停查看缺料。留料后优先备齐本炉药材。",16,mute,525);
    }
    void MedicineBag(Actor? p){
        if(p?.Bag.Medicines is not {Count:>0} items){
            T(874,460,p==null?"先在地图双击修士":"药匣尚空，附近灵植可采",20,mute,790,1);return;
        }
        var rows=items.GroupBy(t=>(t.Kind,t.Maker,t.Map,t.Cell,t.Tick,t.Formula)).OrderByDescending(g=>g.Key.Kind>=Drug.Spring).ToList();
        int per=drugGrid.Capacity;
        if(requestedDrug>=0){
            int wanted=rows.FindIndex(r=>r.Key.Kind==requestedDrug);
            if(wanted>=0){index=wanted/per;drugSelection=rows[wanted].First().Id;}
            requestedDrug=-1;
        }
        Pager(rows.Count,per,1042,774);
        int start=index*per,shown=Math.Min(per,rows.Count-start);
        int selectedRow=rows.FindIndex(start,shown,g=>g.First().Id==drugSelection);
        if(selectedRow<0)selectedRow=start;
        var chosen=rows[selectedRow];
        var item=chosen.First();drugSelection=item.Id;
        for(int slot=0;slot<per;slot++){
            if(slot>=shown)break;
            var g=rows[start+slot];var u=g.First();int key=u.Kind;
            if(ItemSlot(drugGrid,slot,Drug.Names[key],g.Count(),selectedRow==start+slot,false,()=>drugSelection=u.Id)){
                var plan=world.MedicineStock(p,key);
                Hint(Drug.Names[key],Drug.Notes[key]+"\n"+world.DrugSource(u)+
                    $"\n此批 {g.Count():N0} 份 · 首件编号 {u.Id} · 同类共 {plan.Count:N0} 份\n"+StockIntent(plan)+"\n"+StockMotive(p,plan));
            }
        }
        int kind=item.Kind;
        Line(465,669,820,line);
        T(470,699,Drug.Names[kind]+"  × "+chosen.Count().ToString("N0"),21,ink,245,0,true);
        T(720,697,Drug.Notes[kind],16,mute,426);
        if(!p.Child)T(470,729,"同类合计    "+StockIntent(world.MedicineStock(p,kind)),16,jade,666);
        T(470,756,world.DrugSource(item),16,mute,665);
        if(kind<Drug.Spring){
            int recipe=Array.FindIndex(Drug.Recipes,f=>f.Needs(kind)>0);
            if(recipe>=0)Btn(1160,699,120,40,"查丹方",()=>{sub=1;index=recipe/7;});
            else if(Drug.Mountain(kind))Btn(1160,699,120,40,"看行情",()=>OpenExchange(p));
        }
        else if(!p.Child)Btn(1160,699,120,40,"服用",()=>{
            string issue=world.UseMedicine(p,kind,item.Id);
            Notice(issue==""?"已服"+Drug.Names[kind]:issue);
        },1);
        T(470,799,p.Withhold?"寄售和见面赠礼已暂停，药物仍在囊中":"按来源分格，悬停查看自留、愿售和留赠的缘由",16,mute,405);
    }
}
