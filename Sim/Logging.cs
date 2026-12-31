namespace WenXian.Sim;

public sealed partial class World {
    public const int TimberPerTree=4,TimberValue=5;
    public bool LoggingTree(int map,int cell,out TreeRoot tree){
        tree=default;
        if(!Wild||(uint)map>=Maps.Length)return false;
        var m=Maps[map];
        return (uint)cell<m.Cells.Length&&m.Cells[cell]==(byte)Ground.Wood&&
            Trees(map).TryCollisionRoot(cell,out tree)&&!tree.Garden&&!PassageCell(map,cell);
    }
    public int NearbyLoggingTree(int map,int center,int radius,int walker=-1,bool sustainable=false){
        var m=Maps[map];
        Dictionary<int,bool>? patches=sustainable?new():null;
        int best=-1,score=radius*radius+1;
        foreach(var (lo,hi) in TerrainBrush.Rows(m,center,radius))for(int cell=lo;cell<=hi;cell++){
            int dist=m.DistanceSquared(center,cell);
            if(dist>=score||!LoggingTree(map,cell,out _)||walker>=0&&!m.Connected(walker,cell))continue;
            if(patches!=null){
                int patch=ForestPatch(m,cell);
                if(!patches.TryGetValue(patch,out bool allowed))patches.Add(patch,allowed=ForestCanHarvest(map,cell));
                if(!allowed)continue;
            }
            best=cell;score=dist;
        }
        return best;
    }
    public string CutTree(Actor p,int map,int cell)=>CutTreeForCourt(p,map,cell,0,sustainable:false);
    string CutTreeForCourt(Actor p,int map,int cell,int court,bool sustainable=true){
        if(ProduceBlockReason(p) is {Length:>0} stop)return stop;
        if(OnMap(p)!=map||map<0)return "须本人在此界";
        int here=ActualCell(p),radius=ProduceRange(p);
        if(!LoggingTree(map,cell,out var tree))return "此处没有可砍的野生林木";
        if(sustainable&&!ForestCanHarvest(map,cell))return "此片林地正在休养，须留足成树";
        var m=Maps[map];
        if(here<0||m.DistanceSquared(here,cell)>radius*radius)return "未见此处林木，请先靠近";
        if(court==0&&p.Bag.Timber>(1L<<50)-TimberPerTree)return "行囊已满";
        if(here==cell&&LoggingReach(p,map,cell,tree)){
            StartLogging(p,cell,tree,court,sustainable);return "";
        }
        var houses=Houses(map)!;
        int start=DepartureCell(p,m,houses,here);
        var foot=m.Point(cell);
        if(start<0||!m.Connected(start,cell)||!GroundClear(map,foot.X,foot.Y,foot.X,foot.Y))return "林木附近无可走的陆路";
        var wall=ArrayPath(p,start);
        int end=houses.WalkLink(m,cell,foot.X,foot.Y);
        var link=m.Point(end);
        if(wall?.Blocks(cell)==true)return "宗门大阵封锁，无法穿行";
        if(!m.ClearPatch(end,cell)||!GroundClear(map,link.X,link.Y,foot.X,foot.Y))return "林木附近无可走的陆路";
        int[]? path=start==end&&m.ClearPatch(here,cell)&&GroundClear(map,p.X,p.Y,foot.X,foot.Y)
            ?[start]:landSearch.Find(m,start,end,WalkingStyle(p),int.MaxValue,houses,forbidden:wall);
        if(path==null||!houses.Clear(m,path,p.X,p.Y))return "林木附近无可走的陆路";
        int site=Locate(map,cell);
        FollowField(p,site,foot.X,foot.Y,path,Work.Wander,court>0?"奉宗门差事，前往林中伐木":"前往林中伐木");
        p.ProduceTrip=new(site,ProduceKind.Timber,court,sustainable);p.Focus=site;
        RemoveLocal(p);
        if(IsPossessed(p))Control!.Order="前往伐木";
        return "";
    }
    bool LoggingReach(Actor p,int map,int cell,TreeRoot tree)=>!OnPassage(p)&&
        LengthOf(p.X-tree.X,p.Y-tree.Y)<=32&&
        (Houses(map)?.Entry(p.X,p.Y,tree.X,tree.Y,0)??double.PositiveInfinity)>1&&
        NaturalHit(Maps[map],Trees(map),p.X,p.Y,tree.X,tree.Y,0).Cell==cell;
    void StartLogging(Actor p,int cell,TreeRoot tree,int court,bool sustainable){
        BeginProduce(p,cell,ProduceKind.Timber,court,sustainable);
        p.Facing=Motion.Direction(tree.X-p.X,tree.Y-p.Y);
    }
    void ArriveToLog(Actor p,int site,int map,int cell,int court,bool sustainable){
        if(p.Site==site&&ActualCell(p)==cell&&p.Water==null&&!p.Mind.Interrupted&&WildThreat(p)==null&&
            LoggingTree(map,cell,out var tree)&&LoggingReach(p,map,cell,tree)&&(!sustainable||ForestCanHarvest(map,cell))){
            StartLogging(p,cell,tree,court,sustainable);return;
        }
        Set(p,Work.Rest,Month/2,"未能到达可砍的林木，停止伐木");
        if(IsPossessed(p)){string why=p.Why;ControlIdle(p);p.Why=why;}
    }
    void FinishLogging(Actor p,int map,int cell,int court,bool sustainable){
        if(!LoggingTree(map,cell,out var tree)||!LoggingReach(p,map,cell,tree)){
            StopProduce(p,"林木已变或已被砍伐，未取到木料");return;
        }
        if(sustainable&&!ForestCanHarvest(map,cell)){StopProduce(p,"此片林地须留足成树，停止伐木");return;}
        if(court==0&&p.Bag.Timber>(1L<<50)-TimberPerTree){StopProduce(p,"行囊已满，停止伐木");return;}
        MarkFelledTree(map,cell);
        p.ProduceWork=null;
        if(court>0){RecordCourtHarvest(p,new(court,-1,TimberPerTree));return;}
        p.Bag.Timber+=TimberPerTree;
        string note=$"伐木，得木料 {TimberPerTree} 根";
        p.Shop.Note(Tick,note);FactOf(p,Deed.Craft,note,personal:true);
        if(IsPossessed(p)){ControlIdle(p);p.Why=note;}
        else if(MemberOf(p) is {SiteWork:null} sect&&NextConstruction(sect)!=null)
            Set(p,Work.Rest,Month-Tick%Month+1,note+"，歇息待工");
        else p.Why=note;
    }
}
