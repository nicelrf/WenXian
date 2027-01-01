namespace WenXian.Sim;

public sealed partial class World {
    public static bool LesserBoss(int k)=>k is 1 or 4 or 6;
    const double WildTileSpan=45.254833995939045;
    public static double BossUnit(int k,int size)=>(k==1?15.3:k==4?16.8:15.8)*size/100;
    // Half-frame samples of the 38 skinned clips, with extra space for blending.
    // Terrain must remain clear through a complete turn, including the outstretched tail.
    public static double TurnRadius(int k,int size)=>BossUnit(k,size)*(k==1?3.57:k==4?2.62:8.55)+4;
    public static double BossCore(WildBeast b)=>b.Boss?BossUnit(b.Kind,b.Size)*(b.Kind==1?3.53:b.Kind==4?2.58:3.63):0;
    public static int StrideTicks(WildBeast b)=>b.Stride>0?b.Stride:WildKinds[b.Kind].Pace;
    public static double WalkProgress(WildBeast b,double time)=>Math.Clamp((time-b.Stepped)/StrideTicks(b),0,1);
    public static bool Sliding(WildBeast b,double time)=>b.Kind==6&&b.From!=b.Cell&&time<b.Stepped+StrideTicks(b)+4;
    public static double WildReach(WildBeast b)=>!b.Boss?WildKinds[b.Kind].Reach:
        Math.Max(WildKinds[b.Kind].Reach,(BossCore(b)+74)/WildTileSpan);
    bool AwayFromBossCourts(Region m,int cell){
        foreach(var d in Mountains!.Dens)if(LesserBoss(d.Kind)&&m.DistanceSquared(cell,d.Cell)<(d.Kind==6?18*18:12*12))return false;
        return true;
    }
    IEnumerable<HouseBase> CourtWalls(Region m,WildDen d){
        var (x,y)=m.Point(d.Cell);
        foreach(var s in BossGround.Walls(d.Kind).ToArray())
            yield return new(x+s.X,y+s.Y*.5,s.Width,s.Depth,0);
    }
    // Unprojected ground coordinates. Test the two face strips and the four
    // rounded corners, so diagonal passes don't miss walls or clip through them.
    static bool SweepBox(double x,double y,double dx,double dy,double hw,double hd,double r){
        if(Math.Abs(x)>hw+r+Math.Abs(dx)||Math.Abs(y)>hd+r+Math.Abs(dy))return false;
        double lo=0,hi=1;
        if(HouseBase.Slab(x,dx,hw+r,ref lo,ref hi)&&HouseBase.Slab(y,dy,hd,ref lo,ref hi))return true;
        lo=0;hi=1;
        if(HouseBase.Slab(x,dx,hw,ref lo,ref hi)&&HouseBase.Slab(y,dy,hd+r,ref lo,ref hi))return true;
        return Trunk(x-hw,y-hd,dx,dy,r)<=1||Trunk(x-hw,y+hd,dx,dy,r)<=1||
               Trunk(x+hw,y-hd,dx,dy,r)<=1||Trunk(x+hw,y+hd,dx,dy,r)<=1;
    }
    internal bool BossTerrain(int index,int size,int from,int to,double addX=0,double addY=0,double sweepRadius=0){
        var d=Mountains!.Dens[index];
        return BossSweep(GreatWildMap,d.Cell,d.Kind,size,from,to,true,addX,addY,sweepRadius);
    }
    bool MountainBossTerrain(WildBeast b,int from,int to,double addX=0,double addY=0,double sweepRadius=0){
        return BossSweep(b.Map,b.MountainHome,b.Kind,b.Size,from,to,false,addX,addY,sweepRadius);
    }
    bool BossSweep(int map,int home,int kind,int size,int from,int to,bool court,double addX,double addY,double sweepRadius){
        var m=Maps[map];
        if(!m.OpenGround(from)||!m.OpenGround(to)||IsGreatWild(map)&&
           (m.DistanceSquared(home,to)>81||m.DistanceSquared(home,from)>81))return false;
        double radius=sweepRadius>0?sweepRadius:TurnRadius(kind,size);
        var a=m.Point(from);var end=m.Point(to);var center=m.Point(home);
        double dx=end.X-a.X+addX,dy=(end.Y-a.Y)*2+addY;
        if(court)
            foreach(var s in BossGround.Walls(kind))
                if(SweepBox(a.X-center.X-s.X,(a.Y-center.Y)*2-s.Y,dx,dy,s.Width*.5,s.Depth*.5,radius))return false;
        // A large body spans many tiles. Scan the full swept strip, not just
        // the cells directly under its feet. Tree roots can be off-centre.
        var trees=Trees(map);
        int col=from%m.Width,row=from/m.Width,tx=to%m.Width,ty=to/m.Width;
        int pad=(int)Math.Ceiling((radius+Math.Sqrt(addX*addX+addY*addY))/WildTileSpan+.7);
        for(int y=Math.Min(row,ty)-pad;y<=Math.Max(row,ty)+pad;y++)
        for(int x=Math.Min(col,tx)-pad;x<=Math.Max(col,tx)+pad;x++){
            int cell=y*m.Width+x;
            if(x<0||x>=m.Width||y<0||y>=m.Height||!m.OpenGround(cell)||!court&&m.OccupiedPlots.Contains(cell)){
                if(SweepBox(col-x,row-y,(dx+dy)/64,(dy-dx)/64,.5,.5,radius/WildTileSpan))return false;
            }else if(trees.TryGet(cell,out var tree)&&Trunk(a.X-tree.X,(a.Y-tree.Y)*2,dx,dy,
                       radius+Math.Min(4.7,tree.Scale*2.8))<=1)return false;
        }
        return true;
    }
    // Immutable native terrain. Cache only the tested edges. Visitors are
    // dynamic and are checked independently on every committed step.
    readonly Dictionary<(int Den,int Scale,int A,int B),bool> bossEdges=[];
    bool BossEdge(WildBeast b,int from,int to){
        if(b.Mountain)return MountainBossTerrain(b,from,to);
        var key=(b.Den,b.Size,Math.Min(from,to),Math.Max(from,to));
        if(bossEdges.TryGetValue(key,out bool clear))return clear;
        if(bossEdges.Count>=16384)bossEdges.Clear();
        return bossEdges[key]=BossTerrain(b.Den,b.Size,from,to);
    }
    // Dynamic reservation over a whole step. A coiled serpent yields its
    // former tail space. An elongated serpent reserves a rear corridor in
    // its direction of travel until the four-tick recoil has finished.
    internal static bool BossTouches(WildBeast b,Region m,int from,int to,bool extended,
        double px,double py,double tx,double ty,double pad){
        var a=m.Point(from);var end=m.Point(to);
        double x=px-a.X,y=2*(py-a.Y),vx=tx-px,vy=2*(ty-py);
        double dx=end.X-a.X,dy=2*(end.Y-a.Y);
        double unit=BossUnit(b.Kind,b.Size);
        bool tail=extended&&b.Kind==6&&from!=to;
        double r=(tail?3.94*unit:BossCore(b))+pad;
        if(Math.Abs(x)>Math.Abs(dx)+Math.Abs(vx)+(tail?9*unit+pad:r)||
           Math.Abs(y)>Math.Abs(dy)+Math.Abs(vy)+(tail?9*unit+pad:r))return false;
        if(Trunk(x,y,vx,vy,r)<=1||Trunk(x-dx,y-dy,vx,vy,r)<=1||
           Trunk(x,y,-dx,-dy,r)<=1||Trunk(x+vx,y+vy,-dx,-dy,r)<=1)return true;
        if(from==to)return false;
        double length=Math.Sqrt(dx*dx+dy*dy),u=dx/length,v=dy/length;
        double rear=tail?8.58*unit:0;
        return SweepBox(x*u+y*v-(length-rear)/2,y*u-x*v,vx*u+vy*v,vy*u-vx*v,
            (length+rear)/2,tail?3.48*unit:r,tail?pad:0);
    }
    // A manual order can arrive between traffic passes. Do not take an
    // unchecked first step through a guardian before the next world tick.
    void CheckWildDeparture(Actor p,int map){
        var a=RouteMotion(p,0);var q=RouteMotion(p,1);
        if(a.Airborne||q.Airborne||BossPassage(a.X,a.Y,q.X,q.Y)&&HouseClear(map,a.X,a.Y,q.X,q.Y))return;
        p.Step=new(){Start=Tick,Site=p.Site,Target=p.Target,AnchorX=p.X,AnchorY=p.Y,
            X=a.X,Y=a.Y,NextX=a.X,NextY=a.Y,Facing=a.Facing,NextCell=a.NextCell,Wait=true};
        walking.MayWait=true;
    }
    internal bool BossPassage(double x,double y,double tx,double ty){
        var m=Maps[GreatWildMap];
        foreach(var b in Mountains!.Beasts){
            if(!b.Boss||b.Dead>=0||b.Map!=GreatWildMap)continue;
            bool extended=Sliding(b,Tick);
            int from=extended||Tick<b.Stepped+StrideTicks(b)?b.From:b.Cell;
            if(BossTouches(b,m,from,b.Cell,extended,x,y,tx,ty,11)||DriveBlocks(m,b,Tick,x,y,tx,ty))return false;
        }
        return true;
    }
    internal bool MountainBossPassage(int map,double x,double y,double tx,double ty){
        if(mountainChief is not {Dead:<0} b||b.Map!=map)return true;
        var m=Maps[map];var at=m.Point(b.Cell);
        if(Math.Min(x,tx)>at.X+480||Math.Max(x,tx)<at.X-480||
           Math.Min(y,ty)>at.Y+240||Math.Max(y,ty)<at.Y-240)return true;
        bool extended=Sliding(b,Tick);
        int from=extended||Tick<b.Stepped+StrideTicks(b)?b.From:b.Cell;
        return !BossTouches(b,m,from,b.Cell,extended,x,y,tx,ty,11)&&!DriveBlocks(m,b,Tick,x,y,tx,ty);
    }
    bool BossVisitors(WildBeast b,int start,int end){
        int map=b.Mountain?b.Map:GreatWildMap;
        var m=Maps[map];
        BuildWolfIndex();
        if(solidWolves[map] is {} wolves)foreach(var wolf in wolves){
            if(!wolf.Placed)continue;
            var (x,y)=wolf.At(Tick,0);
            if(BossTouches(b,m,start,end,true,x,y,wolf.X,wolf.Y,wolf.Radius))return false;
        }
        foreach(int id in BossAudience(b)){
            if(Get(id) is not {} actor||OnMap(actor)!=map)continue;
            var at=MotionAt(actor);
            if(at.Airborne)continue;
            if(BossTouches(b,m,start,end,true,at.X,at.Y,at.X,at.Y,12))return false;
        }
        return true;
    }
    IEnumerable<int> BossAudience(WildBeast b){
        if(!b.Mountain)return Mountains!.Visits.Keys;
        var m=Maps[b.Map];var at=m.Point(b.Cell);
        // Leads and their endpoints bound the stationary walkers. Nearby
        // moving actors use their current feet for the final zone test.
        var candidates=IsGreatWild(b.Map)&&rowCount==People.Count&&rowSeq==Seq?MountainVisitors():People;
        return candidates.Where(p=>!p.Child&&OnMap(p)==b.Map&&
            (p.Moving||Math.Abs(p.X-at.X)<900&&Math.Abs(p.Y-at.Y)<450)).Select(p=>p.Id);
    }
    IEnumerable<Actor> MountainVisitors(){
        // Preserve population order. A visit, escort or departure that has
        // not yet been synced must go through the live checks as well.
        for(int j=0;j<(rowCount+63)>>6;j++)
            for(ulong bits=activity.Mountain[j]|activity.Dirty[j];bits!=0;bits&=bits-1){
                int i=(j<<6)+System.Numerics.BitOperations.TrailingZeroCount(bits);
                if(i<rowCount)yield return People[i];
            }
    }
    int BossSpawn(int index,int size){
        var d=Mountains!.Dens[index];var m=Maps[GreatWildMap];
        var guard=new WildBeast{Kind=d.Kind,Size=size};
        for(int r=0;r<=6;r++)for(int j=-r;j<=r;j++)for(int h=-r;h<=r;h++){
            if(Math.Max(Math.Abs(j),Math.Abs(h))!=r)continue;
            int cell=d.Cell+j*m.Width+h;
            if(BossVisitors(guard,cell,cell)&&BossTerrain(index,size,cell,cell))return cell;
        }
        return -1;
    }
    // Flight and cross-world arrivals may aim at an occupied den. Resolve to
    // the nearest open approach once, before committing the landing and route.
    void BossLanding(Actor p){
        int map=GreatWildMap;var m=Maps[map];
        if(HouseClear(map,p.X,p.Y,p.X,p.Y)&&BossPassage(p.X,p.Y,p.X,p.Y))return;
        int c=Cell(p.Site),col=c%m.Width,row=c/m.Width,best=-1;
        double near=double.PositiveInfinity;
        for(int r=0;r<=m.Width&&near>(r-.8)*(r-.8)*2048;r++){
            for(int j=-r;j<=r;j++)for(int h=-r;h<=r;h++){
                if(Math.Max(Math.Abs(h),Math.Abs(j))!=r||(uint)(col+h)>=m.Width||(uint)(row+j)>=m.Height)continue;
                int k=c+j*m.Width+h;if(!m.OpenGround(k))continue;
                var a=m.Point(k);double dx=a.X-p.X,dy=2*(a.Y-p.Y),value=dx*dx+dy*dy;
                if(value>=near||!GroundClear(map,a.X,a.Y,a.X,a.Y)||!BossPassage(a.X,a.Y,a.X,a.Y))continue;
                best=k;near=value;
            }
        }
        if(best<0)throw new InvalidDataException("兽巢附近没有可落脚处");
        p.Site=Locate(map,best);
        var point=m.Point(best);p.X=p.FromX=p.ToX=point.X;p.Y=p.FromY=p.ToY=point.Y;p.Step=null;
    }
}

