using Godot;
using WenXian.Sim;
using Drug=WenXian.Sim.Medicine;
using V=Godot.Vector2;

namespace WenXian.Game;
public partial class Main {
    readonly List<ProduceSpot> produceRows=[];
    readonly List<World.MarketLine> produceQuotes=[];
    int produceOwner,produceMap,produceChoice=-1;
    bool harvestOnly;
    static readonly (string Source,string Use)[] materialGuide=[
        ("山脚采含铁岩层，水边淘黑砂。噬骨磨、背篓伥也可得铁。","锻兵、炼器、扎笔"),
        ("林缘和草甸循兽径小猎，或猎裂颌豺、青镰螳、赭掌魈。","制衣、炼器、扎笔"),
        ("苇岸割苇，林缘剥楮，草坡沤草。绊足桩、枯荷魅、断线鸢也出纸。","制符、抄写功法和锻造法"),
        ("松林烧烟，岩阴研苔。留苇满月可引灯喉蟾。提灯傀也出墨。","制符、抄写功法和锻造法"),
        ("备兽皮、玄铁各一份，选毫扎笔。提灯傀偶遗旧笔。","制符时须持笔，可反复用"),
        ("水岸草甸，叶尖缀着露珠。","回春、回灵、清心、玉髓丹"),
        ("开阔草坡、疏林下寻红籽。","回灵、定颜、复原丹及高阶法器"),
        ("树荫下寻白花，灵地亦见。","定颜、清心、复原丹及部分法器"),
        ("山脚岩缝或浓灵地。遇见背篓伥，可循白屑寻花。","普通续脉方及部分高阶法器"),
        ("仅十万大山自然生长，留意阴林和湿润岩脚。","玄霜续脉方，也可替代部分炼器药材"),
        ("十万大山险度一、二的兽巢可拾。原生妖兽也掉落。","与精血、甘霖草同炼玉髓丹"),
        ("十万大山险度三、四的兽巢可拾。原生妖兽也掉落。","玉髓丹、玄霜续脉方"),
        ("斩杀十万大山原生妖兽才有机会取得。品级越高越容易得丹。","玄霜续脉方，也可替代部分炼器药材")
    ];
    static string MaterialName(int k)=>k<5?World.SupplyNames[k]:Drug.Names[k-5];
    Holding MaterialStock(Actor p,int k)=>k<5?world.SupplyStock(p,k):world.MedicineStock(p,k-5);
    static string MaterialIntent(Actor p,Holding plan)=>plan.Count==0?"":StockIntent(plan)+"\n"+StockMotive(p,plan)+"\n";
    void OpenProduce(Actor? person=null,int choice=-1,int mark=-1,bool guide=false){
        if(Arena||!world.Wild){Notice("请在山野地图中查看物产");return;}
        var p=world.Get(world.PossessedId)??person??world.Get(selected);
        if(mark>=0&&p!=null&&world.OnMap(p)!=current)p=null;
        produceOwner=p?.Id??0;
        produceMap=p!=null&&world.OnMap(p)>=0?world.OnMap(p):current;
        produceChoice=choice;produceMark=mark;produceMarkMap=current;
        Open(Page.Produce);sub=guide?1:0;harvestOnly=false;toastLife=0;
    }
    void ProduceAction(Actor p,string error,string action){
        if(error.Length!=0){Notice(error);return;}
        Select(p.Id,true,!world.IsPossessed(p));
        Notice((p.Moving?"已动身，前往":"已开始")+action+(speed!=0?"":world.IsPossessed(p)?"  ·  按 0 继续":"  ·  空格继续"));
    }
    void PickMaterial(int k){
        produceChoice=k;index=0;sub=0;produceMark=-1;
    }
    string QuoteText(int k){
        int product=k<5?Exchange.FirstSupply+k:Exchange.FirstMedicine+k-5;
        foreach(var line in produceQuotes)if(line.Product/32==product&&line.Total>line.Mine)
            return $"{line.Total-line.Mine:N0} × {line.Price:N0}石";
        return "—";
    }
    void ProducePanel(){
        var p=world.Get(produceOwner);
        var m=world.Maps[produceMap];
        bool local=p!=null&&world.OnMap(p)==produceMap&&p.CrossingId==0&&world.ActualCell(p)>=0;
        if(local&&world.MarketOf(p!)>=0)world.ReadMarket(p!,produceQuotes);else produceQuotes.Clear();
        string basis=p==null?"以视野中心为准":local?$"{p.Name}所知 · 神识内 {world.ProduceRange(p)} 里及旧闻":p.Name+"在途，抵达后方可采制";
        Modal("山野物产",m.Name+"    /    "+basis+"    /    "+Lore.Date(world.Tick),115,45,1210,808);
        Btn(868,71,145,36,"山野妖兽",()=>OpenField(6));
        Btn(1026,71,181,36,showResources?"隐藏地图物产":"标出地图物产",()=>{
            showResources=!showResources;Open(Page.Game);
            if(showResources&&p!=null&&local)Select(p.Id,true,!world.IsPossessed(p));
        },showResources?1:0);
        ProduceAside(p);
        ArchiveTab(465,174,194,46,"寻产地",()=>{index=sub=0;},sub==0,20);
        ArchiveTab(672,174,194,46,"物产志",()=>{sub=1;index=0;},sub==1,20);
        ArchiveTab(879,174,194,46,"伐木",()=>{sub=2;index=0;},sub==2,20);
        ArchiveTab(1086,174,196,46,"药庐   U",()=>OpenMedicine(p),false,20);
        if(sub==1)ProduceGuide(p);else if(sub==2)LoggingPanel(p,m,local);else ProduceSpots(p,m,local);
    }
    readonly List<int> loggingRows=[];
    void LoggingPanel(Actor? p,Region m,bool local){
        var growth=world.ForestGrowthMonths;
        T(468,257,$"每株木料 {World.TimberPerTree} 根，{growth.Min}–{growth.Max} 个月后耗山林资源 1 份补生，缺则顺延。",17,mute,550);
        if(p!=null)T(1276,257,$"随身木料 {p.Bag.Timber:N0} 根",17,jade,235,2);
        if(!local&&p!=null){T(870,444,"请先在本界陆地停步",22,ink,680,1,true);return;}
        int center=p==null?HerbCenter(m,camera):world.ActualCell(p);
        int radius=p==null?16:world.ProduceRange(p);
        loggingRows.Clear();
        foreach(var (lo,hi) in TerrainBrush.Rows(m,center,radius))for(int cell=lo;cell<=hi;cell++){
            if(m.DistanceSquared(center,cell)<=radius*radius&&world.LoggingTree(produceMap,cell,out _))loggingRows.Add(cell);
        }
        if(loggingRows.Count==0){T(870,444,"附近没有可伐的林木",22,ink,680,1,true);return;}
        loggingRows.Sort((a,b)=>{
            int cmp=m.DistanceSquared(center,a).CompareTo(m.DistanceSquared(center,b));
            return cmp!=0?cmp:a.CompareTo(b);
        });
        Pager(loggingRows.Count,6,1138,774);
        int y=286;
        foreach(int cell in loggingRows.Skip(index*6).Take(6)){
            ItemIcon("木料",495,y+34,52);
            bool reachable=p!=null&&m.Connected(center,cell);
            T(536,y+28,$"野生林木  ({cell%m.Width}, {cell/m.Width})",19,ink,268,0,true);
            T(536,y+54,$"距 {Math.Sqrt(m.DistanceSquared(center,cell)):0.#} 里",15,mute,260);
            if(p?.ProduceWork is {Kind:ProduceKind.Timber} job&&job.Cell==cell)
                T(816,y+36,"正在伐木",17,jade,200);
            else if(p?.ProduceTrip is {Kind:ProduceKind.Timber} trip&&world.Cell(trip.Site)==cell)
                T(816,y+36,"正在前往",17,jade,200);
            else if(p!=null)T(816,y+36,reachable?"可步行":"陆路不通",17,reachable?jade:mute,200);
            Btn(1058,y+16,88,40,"定位",()=>{
                Open(Page.Game);following=0;current=produceMap;zoom=2.4f;
                camera=MapPoint(m,cell)+V.Right*(Inspecting?TrackOffset/zoom:0);
            });
            if(p is {Child:false,ProduceWork:null,ProduceTrip:null}&&reachable)
                Btn(1156,y+16,126,40,"前往伐木",()=>ProduceAction(p,world.CutTree(p,produceMap,cell),"伐木"),1);
            Line(463,y+74,825,line);y+=78;
        }
        T(466,798,"宗门至少保留半数成树。木料可入库，用于扩建或重建。",16,mute,620);
    }
    void ProduceAside(Actor? p){
        ArchiveNight(146,177,289,644,true);
        T(168,219,p?.Name??"山间见闻",25,ink,237,0,true);
        if(p==null){
            Paragraph(168,256,"选定一位成年修士，可按本人所见和旧闻寻材。",16,14,3,mute);
            Line(168,306,243,new Color(jade,.35f));
            (ProduceKind kind,string name,string clue)[] places=[
                (ProduceKind.Iron,"含铁岩层","山脚寻铁锈纹"),
                (ProduceKind.Trail,"兽径","草坡辨足迹"),
                (ProduceKind.Reed,"青苇荡","水岸割苇抄纸"),
                (ProduceKind.Pine,"松林","取松脂烧烟制墨")];
            int y=363;
            foreach(var item in places){
                ProducePlate(item.kind,new(205,y),78);
                T(254,y-5,item.name,18,ink,157,0,true);
                T(254,y+22,item.clue,15,mute,157);
                y+=89;
            }
            Paragraph(168,722,"按 F2 展开地图工具。\n点「资源」，双击产地查看。",16,14,3,jade);
            return;
        }
        var job=p.ProduceWork;
        string status=job!=null?p.FieldAction+" · 余 "+Math.Max(0,job.Due-world.Tick)+" 刻":
            p.ProduceTrip!=null?"前往"+World.ProduceTypes[(int)p.ProduceTrip.Kind].Name:CurrentDuty(p);
        T(168,250,status,16,mute,245);
        if(job!=null)Bar(168,261,241,(float)(world.Tick-job.Start)/Math.Max(1,job.Due-job.Start),jade);
        else Line(168,263,243,new Color(jade,.35f));
        T(166,292,"用料",15,mute);T(297,292,"随身",15,mute,69,2);
        T(416,292,"本界挂单",15,mute,115,2);
        for(int i=0;i<5;i++){
            int k=i,top=304+i*51;
            bool selected=sub==0&&k==produceChoice;
            bool hot=Hit(154,top,273,49,()=>{if(k==4){sub=1;index=0;}else PickMaterial(k);});
            ArchiveRow(154,top,273,49,selected,hot);
            ItemIcon(MaterialName(k),178,top+24,40);
            T(201,top+30,MaterialName(k),16,ink,50);
            var stock=MaterialStock(p,k);
            T(298,top+30,stock.Count.ToString("N0"),16,jade,63,2);
            T(416,top+30,QuoteText(k),15,mute,111,2);
            if(hot)Hint(MaterialName(k),MaterialIntent(p,stock)+materialGuide[k].Source+"\n本界挂单列出他人可售数量 × 单价。");
        }
        T(167,593,"备料",18,jade,75,0,true);
        T(414,593,world.TreasuryClosed?"宝阁已关闭":"宝阁已开",15,mute,155,2);
        string needs=world.ProduceNeeds(p);
        if(string.IsNullOrEmpty(needs))needs="暂无待备的材料。";
        Paragraph(166,622,needs,16,15,4,ink,6);
        if(ProfileHover(161,602,255,102))Hint("备料与留药",needs);
        if(!p.Child){
            if(job!=null||p.ProduceTrip!=null)Btn(165,719,251,39,"跟随采制",()=>Select(p.Id,true,!world.IsPossessed(p)),1);
            else{
                Btn(165,719,251,39,p.Bag.Brushes>0?"已有符笔，可反复用":"自制符笔 · "+ProduceWait(ProduceKind.Brush),
                    ()=>MakeProduceBrush(p),p.Bag.Brushes>0?0:1);
                if(ProfileHover(165,719,251,39))Hint("就地选毫扎笔","缺笔时可取玄铁和兽皮各一份扎笔。制符不耗笔。");
            }
            Btn(165,768,121,36,"交易行",()=>OpenExchange(p));
            Btn(295,768,121,36,"储物袋",()=>{Select(p.Id,false);OpenPouch(6);});
        }
    }
    void MakeProduceBrush(Actor p){
        if(p.Bag.Brushes>0){Notice("已有符笔，制符后仍可保留");return;}
        ProduceAction(p,world.MakeBrush(p),"选毫扎笔");
    }
    void ProduceSpots(Actor? p,Region m,bool local){
        if(p==null)world.NearbyProduce(produceMap,HerbCenter(m,camera),24,produceRows);
        else if(local)world.KnownProduce(p,produceRows);
        else produceRows.Clear();
        for(int k=-1;k<4;k++){
            int i=k,x=466+(k+1)*128;
            bool hot=Hit(x,237,119,32,()=>PickMaterial(i));
            ArchiveTag(x,238,119,k<0?"全部":MaterialName(k),hot?ink:jade,k==produceChoice);
        }
        Btn(1123,234,157,37,harvestOnly?"包括休养中":"只看可采",()=>{harvestOnly=!harvestOnly;index=0;},harvestOnly?1:0);
        produceRows.RemoveAll(h=>produceChoice>=0&&h.Supply!=produceChoice||harvestOnly&&!h.Ready(world.Tick));
        int marked=produceMarkMap==produceMap?produceRows.FindIndex(h=>h.Cell==produceMark):-1;
        if(marked>0){
            var h=produceRows[marked];produceRows.RemoveAt(marked);produceRows.Insert(0,h);
        }
        bool outside=produceMark>=0&&produceMarkMap==produceMap&&marked<0&&!harvestOnly;
        if(produceRows.Count==0){
            T(870,444,p!=null&&!local?"行程未了，暂时无法取材":"附近暂无已知的合适产地",22,ink,680,1,true);
            string clue=produceChoice>=0?materialGuide[produceChoice].Source:"山脚寻铁，草坡循迹。沿水割苇抄纸，入林烧烟制墨。";
            T(870,485,clue,17,mute,800,1);
            Btn(800,521,144,39,"查物产志",()=>{sub=1;index=0;});
        }
        Pager(produceRows.Count,6,1138,774);
        int y=286;
        foreach(var h in produceRows.Skip(index*6).Take(6)){
            bool ready=h.Ready(world.Tick),old=h.Seen<world.Tick;
            int here=local?world.ActualCell(p!):-1;
            bool blocked=local&&!m.Connected(here,h.Cell);
            bool canFly=local&&(p!.Rank>=2||p.Sword>0||p.Boat>0);
            string access=blocked?canFly?"须飞越":"山水阻隔":local?"可步行":"";
            if(h.Cell==produceMark&&h.Map==produceMarkMap)Fill(463,y,824,73,celadon);
            ProducePlate(h.Kind,new(495,y+35),62,ready);
            T(536,y+28,h.Habitat+"  ·  "+World.SupplyNames[h.Supply]+" × "+h.Yield,19,ink,260,0,true);
            T(536,y+54,$"({h.Cell%m.Width}, {h.Cell/m.Width})   距 {Math.Sqrt(h.Distance2):0.#} 里    "+access,15,mute,271);
            T(814,y+28,old?"旧闻 · "+Lore.Date(h.Seen):ready?h.Action+"  ·  "+ProduceWait(h.Kind):"休养中",17,old?mute:ready?jade:mute,234);
            string wait=!ready?Lore.Date(h.Ripe)+" 再生":old?"或已被采，抵达核实":
                h.Kind==ProduceKind.Reed?h.Ripe+World.Month<=world.Tick?"留苇满月 · 易引灯喉蟾":"留苇一月可引灯喉蟾":$"采后约 {h.Months} 个月再生";
            T(814,y+54,wait,15,mute,235);
            if(ProfileHover(463,y,593,74)){
                string news=old?"上次得知于"+Lore.Date(h.Seen)+"。到达时才知道是否仍能采制。":local?"本人神识内所见。":"视野中心二十四里内。";
                Hint(h.Habitat,news+"\n"+h.Action+"需"+ProduceWait(h.Kind)+"，采后约 "+h.Months+" 个月再生。"+ReedClue(h));
            }
            Btn(1058,y+16,88,40,"定位",()=>GoToProduce(h));
            if(p is {Child:false}&&ready){
                if(p.ProduceWork!=null||p.ProduceTrip!=null){
                    bool active=p.ProduceWork?.Cell==h.Cell||p.ProduceTrip is {} trip&&world.Cell(trip.Site)==h.Cell;
                    T(1217,y+42,active?p.ProduceWork!=null?"采制中":"正前往":"尚未得闲",16,active?jade:mute,126,1);
                }else if(blocked&&!canFly)T(1217,y+42,"暂不可达",16,mute,126,1);
                else Btn(1156,y+16,126,40,old?"前往查看":"前往采制",()=>ProduceAction(p,world.GatherProduce(p,h.Map,h.Cell),h.Action),1);
            }
            Line(463,y+74,825,line);y+=78;
        }
        T(466,798,outside?"此处暂无本人所知的产地，可先到附近察看。":p==null?"双击地图修士后可安排采制。":"旧闻可能有变，抵达时核实。悬停可看采制详情。",16,outside?red:mute,496);
    }
    void ProduceGuide(Actor? p){
        Pager(materialGuide.Length,5,1138,774);
        for(int i=index*5;i<Math.Min(materialGuide.Length,index*5+5);i++){
            int k=i,y=253+(i%5)*100;
            var info=materialGuide[k];
            ItemIcon(MaterialName(k),494,y+40,52);
            T(531,y+33,MaterialName(k),20,ink,111,0,true);
            var stock=p==null?default:MaterialStock(p,k);
            if(p!=null)T(531,y+61,"随身 "+stock.Count.ToString("N0"),15,jade,105);
            T(645,y+29,info.Use,16,jade,480);
            Paragraph(645,y+52,info.Source,15,30,2,mute,5);
            if(p!=null&&ProfileHover(462,y,664,82)){
                int saved=k<5?0:world.DoseReserve(p,k-5);
                Hint(MaterialName(k),$"囊中 {stock.Count}"+(saved>0?$" · 留药所需 {saved}":"")+"\n"+MaterialIntent(p,stock)+"本界挂单  "+QuoteText(k)+"\n"+info.Source);
            }
            if(k<4)Btn(1137,y+21,140,40,"寻找产地",()=>PickMaterial(k));
            else if(k==4&&p is {Child:false,ProduceWork:null,ProduceTrip:null})Btn(1137,y+21,140,40,p.Bag.Brushes==0?"自制符笔":"已有符笔",()=>MakeProduceBrush(p));
            else if(k is >=5 and <10)Btn(1137,y+21,140,40,"附近灵植",()=>{OpenMedicine(p);herbFilter=k-5;});
            else if(k>=10)Btn(1137,y+21,140,40,"查看兽巢",OpenGreatWild);
            Line(463,y+91,820,line);
        }
        T(466,798,"原生妖兽可出妖材。普通山野兽群只出百工料与灵石。",16,mute,518);
    }
}
