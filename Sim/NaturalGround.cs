namespace WenXian.Sim;

// Projected map coordinates. A tree is a cylinder and a mountain cell is
// a closed diamond. Their silhouettes above ground never determine contact.
internal readonly record struct TerrainContact(double Fraction,int Cell,bool Tree,double X,double Y) {
    internal static readonly TerrainContact None=new(double.PositiveInfinity,-1,false,0,0);
}

public sealed partial class World {
    // Obstacle masks survive movement plans while the terrain and tree
    // layout are unchanged. Exact shapes and hit order are still tested.
    sealed class PlacementGround {
        readonly ulong[] blocks;
        uint generation;
        int terrain,land,suppressed,forest;
        TreeLayout? obstacleTrees;
        internal readonly Region Map;
        internal TreeLayout? Trees;
        internal HouseGrid? Houses;
        internal PlacementGround(Region map){
            Map=map;
            blocks=new ulong[(map.Cells.Length+31)/32];
        }
        internal void StartPlan(){
            Trees=null;Houses=null;
        }
        internal void Prepare(TreeLayout trees,HouseGrid? houses){
            Trees=trees;Houses=houses;
            // LandVersion also changes when steps move without changing count.
            if(obstacleTrees==trees&&terrain==Map.Revision&&land==Map.LandVersion&&
               suppressed==Map.SuppressedTrees.Count&&forest==Map.ForestRevision)return;
            obstacleTrees=trees;terrain=Map.Revision;land=Map.LandVersion;
            suppressed=Map.SuppressedTrees.Count;
            forest=Map.ForestRevision;
            if(++generation==0){Array.Clear(blocks);generation=1;}
        }
        internal int Next(int cell,int end,TreeLayout trees){
            int block=cell>>5,last=end>>5;
            uint mask=uint.MaxValue<<(cell&31);
            while(block<=last){
                ulong cached=blocks[block];
                if((uint)(cached>>32)!=generation){
                    uint obstacles=0;
                    int start=block<<5,limit=Math.Min(Map.Cells.Length,start+32);
                    for(int k=start;k<limit;k++){
                        if(Map.Cells[k]==3&&!Map.Steps.Contains(k)||trees.TryCollisionRoot(k,out _))
                            obstacles|=1u<<(k-start);
                    }
                    blocks[block]=cached=((ulong)generation<<32)|obstacles;
                }
                uint candidates=(uint)cached&mask;
                if(candidates!=0)return (block<<5)+System.Numerics.BitOperations.TrailingZeroCount(candidates);
                block++;mask=uint.MaxValue;
            }
            return end+1;
        }
    }
    // First time of impact with the trunk, including a grazing or zero-length step.
    static double Trunk(double x,double y,double dx,double dy,double radius){
        double c=x*x+y*y-radius*radius;
        if(c<=0)return 0;
        double a=dx*dx+dy*dy,b=dx*x+dy*y;
        if(a<1e-16||b>=0)return double.PositiveInfinity;
        double disc=b*b-a*c;
        if(disc<0)return double.PositiveInfinity;
        double t=c/(-b+Math.Sqrt(disc));
        return t<=1?t:double.PositiveInfinity;
    }
    // Scan only the strip touched by the line. One unprojected cell edge
    // measures sqrt(2048), and even the outermost trunk is within .62 cells.
    internal static TerrainContact NaturalHit(Region m,TreeLayout trees,double x,double y,double tx,double ty,
        double pad=3,bool cut=false,bool ignoreFelling=false)=>NaturalHit(m,trees,x,y,tx,ty,pad,cut,null,ignoreFelling);
    static TerrainContact NaturalHit(Region m,TreeLayout trees,double x,double y,double tx,double ty,
        double pad,bool cut,PlacementGround? placement,bool ignoreFelling=false,HashSet<int>? planting=null,HashSet<int>? blocked=null){
        double col=(x+2*y)/64+(m.Width-1)*.5,row=(2*y-x)/64+(m.Height-1)*.5;
        double dx=tx-x,dy=(ty-y)*2,dc=(dx+dy)/64,dr=(dy-dx)/64;
        double margin=.65+Math.Max(0,pad-3)/Math.Sqrt(2048);
        int top=Math.Max(0,(int)Math.Ceiling(Math.Min(row,row+dr)-margin));
        int bottom=Math.Min(m.Height-1,(int)Math.Floor(Math.Max(row,row+dr)+margin));
        var best=TerrainContact.None;
        for(int j=top;j<=bottom;j++){
            double start=0,finish=1;
            if(!HouseBase.Slab(row-j,dr,margin,ref start,ref finish))continue;
            double a=col+dc*start,b=col+dc*finish;
            int left=Math.Max(0,(int)Math.Ceiling(Math.Min(a,b)-margin));
            int right=Math.Min(m.Width-1,(int)Math.Floor(Math.Max(a,b)+margin));
            int offset=j*m.Width,end=offset+right;
            for(int cell=offset+left;cell<=end;cell++){
                if(placement!=null){cell=placement.Next(cell,end,trees);if(cell>end)break;}
                if(planting!=null&&!planting.Contains(cell))continue;
                int i=cell-offset;
                if(m.Cells[cell]==3&&!m.Steps.Contains(cell)){
                    if(cut)continue;
                    double half=.5+pad/Math.Sqrt(2048),lo=0,hi=1;
                    if(HouseBase.Slab(col-i,dc,half,ref lo,ref hi)&&HouseBase.Slab(row-j,dr,half,ref lo,ref hi)&&lo<best.Fraction){
                        var center=m.Point(cell);
                        best=new(lo,cell,false,center.X,center.Y);
                    }
                }else if(trees.TryCollisionRoot(cell,out var root,ignoreFelling)){
                    double t=Trunk(x-root.X,2*(y-root.Y),dx,dy,Math.Min(4.7,root.Scale*2.8)+pad);
                    if(t>=best.Fraction)continue;
                    if(cut)(blocked??m.SuppressedTrees).Add(cell);
                    else best=new(t,cell,true,root.X,root.Y);
                }
            }
        }
        return best;
    }
    public bool GroundClear(int map,double ax,double ay,double bx,double by)=>
        !Wild||HouseClear(map,ax,ay,bx,by)&&NaturalHit(Maps[map],Trees(map),ax,ay,bx,by).Cell<0;
    bool Sight(int map,double x,double y,double tx,double ty)=>!Wild||
        !ArrayWall(map,x,y,tx,ty)&&TerrainSight(map,x,y,tx,ty);
    bool TerrainSight(int map,double x,double y,double tx,double ty)=>
        (Houses(map)?.Entry(x,y,tx,ty,0)??double.PositiveInfinity)>1&&NaturalHit(Maps[map],Trees(map),x,y,tx,ty,0).Cell<0;
    // A continuous chase, a hit reaction and an ordinary combat step all
    // use the same solid objects. Don't keep firing into a tree.
    bool RoundObstacle(int map,CombatBody me,CombatBody foe,out double ax,out double ay)=>
        RoundObstacle(map,me.X,me.Y,foe.PrevX,foe.PrevY,out ax,out ay);
    bool RoundObstacle(int map,double x,double y,double tx,double ty,out double ax,out double ay,double pad=3){
        ax=ay=0;
        if(!Wild)return false;
        if(Houses(map)?.Round(x,y,tx,ty,out ax,out ay,pad)==true)return true;
        var hit=NaturalHit(Maps[map],Trees(map),x,y,tx,ty,pad);
        if(hit.Cell<0)return false;
        double length=Math.Max(1,LengthOf(tx-x,ty-y));
        double best=double.PositiveInfinity,reach=hit.Tree?11+pad:41+(pad-3)*Math.Sqrt(2);
        for(int i=0;i<8;i++){
            double angle=i*Math.PI/4;
            double px=hit.X+reach*Math.Cos(angle),py=hit.Y+reach*.5*Math.Sin(angle);
            double cost=LengthOf(px-x,py-y);
            if(cost<4||(pad==3?!GroundClear(map,x,y,px,py):!WolfTerrain(map,x,y,px,py,pad)))continue;
            cost+=LengthOf(tx-px,ty-py);
            if(!Sight(map,px,py,tx,ty))cost+=length+25;
            if(cost>=best)continue;
            best=cost;ax=px-x;ay=py-y;
        }
        return double.IsFinite(best);
    }
    // New planting and user edits must respect non-grid movement which is
    // already in progress. Eight ordinary centre-to-centre edges have a
    // guaranteed trunk clearance of at least 8 map units by construction.
    void ProtectFeet(int map,HashSet<int>? planting=null,HashSet<int>? blocked=null){
        if(!Wild)return;
        var m=Maps[map];var trees=Trees(map);
        void Check(double x,double y,double tx,double ty,double pad=3)=>
            NaturalHit(m,trees,x,y,tx,ty,pad,true,null,planting:planting,blocked:blocked);
        foreach(var p in People){
            if(OnMap(p)!=map||p.InMine>=0||p.InRealm||p.Water!=null)continue;
            var foot=MotionAt(p);
            if(!foot.Airborne)Check(foot.X,foot.Y,foot.X,foot.Y);
            if(!foot.Airborne&&p.Encounter is {Chase:{} chase} d){
                var end=chase.At(p,d.Winner,chase.End);
                Check(foot.X,foot.Y,end.X,end.Y);
            }
            if(planting!=null&&p.Step is {} step&&!foot.Airborne)Check(foot.X,foot.Y,step.NextX,step.NextY);
            if(!p.Moving||p.Route is not {Cells.Length:>0} route)continue;
            var from=m.Point(route.Cells[0]);var to=m.Point(route.Cells[^1]);
            if(!route.FromFoot&&from!=(p.FromX,p.FromY))Check(p.FromX,p.FromY,from.X,from.Y);
            if(to!=(p.ToX,p.ToY))Check(to.X,to.Y,p.ToX,p.ToY);
        }
        if(planting==null)return;
        long cachedWolves=wolfIndexTick;
        BuildWolfIndex();
        if(solidWolves[map] is {} wolves)foreach(var wolf in wolves){
            var from=wolf.At(Tick,0);
            Check(from.X,from.Y,wolf.X,wolf.Y,wolf.Radius);
        }
        if(cachedWolves!=Tick)wolfIndexTick=cachedWolves;
        foreach(var beast in BeastsOn(map))if(beast.Dead<0){
            var from=BeastPosition(m,beast,Tick);var to=m.Point(beast.Cell);
            Check(from.X,from.Y,to.X,to.Y,Math.Max(4,BossCore(beast)));
        }
    }
}
