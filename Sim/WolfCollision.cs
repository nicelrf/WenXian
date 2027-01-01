using System.Text.Json.Serialization;

namespace WenXian.Sim;

public class WolfFoot {
    public int Number;
    public double X,Y,PrevX,PrevY,Travel;
    public bool Placed;
    public long Stepped;
    internal virtual double Radius=>12;
    public (double X,double Y) At(long tick,double blend)=>Stepped==tick?
        (PrevX+(X-PrevX)*blend,PrevY+(Y-PrevY)*blend):(X,Y);
    internal bool Valid(long tick,double stride)=>Stepped>=0&&Stepped<=tick&&
        double.IsFinite(X+Y+PrevX+PrevY+Travel)&&Travel>=0&&
        World.WolfDistance(X-PrevX,Y-PrevY)<=stride+.001;
}

public sealed class DivineWolfFoot:WolfFoot {
    internal override double Radius=>42;
}

public sealed partial class Actor {
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public List<WolfFoot>? PursuitWolves;
}

public sealed partial class World {
    const double GodWolfStride=24;
    internal static double WolfDistance(double dx,double dy)=>LengthOf(dx,dy);
    double PersonRadius(Actor p)=>GiantTime(p)>0?40:p.Child?6:9;
    static double BeastRadius(WildBeast b)=>Math.Max(11,.11*b.Size)+BossCore(b);

    readonly SortedDictionary<int,Actor> wolfGods=[];
    public IEnumerable<Actor> WolfGodKeepers=>wolfGods.Values;
    List<WolfFoot>?[] solidWolves=[];
    long wolfIndexTick=long.MinValue,wolfPeopleTick=long.MinValue;
    internal void RestoreWolfGods(){
        foreach(var p in People)if(AuraOf(p)?.Wolf is {Placed:true})wolfGods[p.Id]=p;
    }
    double WolfGodTargetRadius(int target)=>target>0&&Get(target) is {} actor?PersonRadius(actor):
        target<0&&BeastById(-target) is {} beast?BeastRadius(beast):9;
    void StepWolfGod(Actor p,Manifestation aura,int target,double x,double y,double tx,double ty,int stage=-1){
        if(aura.Wolf is not {} wolf||wolf.Stepped==Tick||Tick<aura.Start+3||LengthOf(tx-x,ty-y)>160)return;
        if(!wolf.Placed){
            PlaceWolf(aura.Map,p,wolf,x,y,Math.Atan2((ty-y)/Aspect,tx-x),stage);
            return;
        }
        double dx=wolf.X-tx,dy=wolf.Y-ty;
        double direction=Math.Atan2(dy/Aspect,dx);
        aura.X=tx;aura.Y=ty;
        double reach=wolf.Radius+WolfGodTargetRadius(target)+5;
        WalkWolf(aura.Map,p,wolf,tx+Math.Cos(direction)*reach,ty+Math.Sin(direction)*reach*Aspect,GodWolfStride,p.Id%2==0?1:-1,stage);
    }
    void PruneWolfGods(){
        if(wolfGods.Count==0)return;
        foreach(int id in wolfGods.Keys.ToArray()){
            var p=wolfGods[id];
            if(Get(id)==p&&AuraOf(p) is {Wolf:{} body} aura){
                if(body.Placed&&!WolfTerrain(aura.Map,body.X,body.Y,body.X,body.Y,body.Radius))body.Placed=false;
                continue;
            }
            if(p.Manuals?.Aura?.Wolf is {} wolf)wolf.Placed=false;
            wolfGods.Remove(id);
        }
    }
    void BuildWolfIndex(){
        if(wolfIndexTick==Tick)return;
        wolfIndexTick=Tick;
        if(solidWolves.Length!=Maps.Length)solidWolves=new List<WolfFoot>?[Maps.Length];
        else foreach(var map in solidWolves)map?.Clear();
        foreach(var d in ActiveDuels){
            int map=Area[d.Site];
            if(d.Live is {} live){
                if(d.Unit?.Out!=true&&live.A.Pack is {} a)Add(map,a.Wolves);
                if(d.Unit==null&&live.B.Pack is {} b)Add(map,b.Wolves);
            }else if(d.Chase!=null){
                if(Get(d.First)?.PursuitWolves is {} a)Add(map,a);
                if(Get(d.Second)?.PursuitWolves is {} b)Add(map,b);
            }
        }
        if(Openings!=null)foreach(var action in Openings)
            if(action.Body.Pack is {Deployed:true} escorts)Add(Area[action.Site],escorts.Wolves);
        if(WildFighters!=null)foreach(var f in WildFighters.Values)if(f.Pack is {} pack)Add(pack.Map,pack.Wolves);
        foreach(var p in wolfGods.Values){
            if(Get(p.Id)==p&&p.Encounter?.Unit?.Out!=true&&AuraOf(p) is {Wolf:{Placed:true} body} aura)
                (solidWolves[aura.Map]??=[]).Add(body);
        }
        void Add<T>(int map,List<T> feet) where T:WolfFoot {
            foreach(var pet in feet)if(pet.Placed)(solidWolves[map]??=[]).Add(pet);
        }
    }

    // Test the full two sweeps even when one body's next position is already
    // committed and the other's turn has yet to run on this tick.
    internal static bool SolidSweeps(double x,double y,double tx,double ty,double a,double b,double ta,double tb,double radius){
        if(Math.Max(x,tx)+radius<Math.Min(a,ta)||Math.Min(x,tx)-radius>Math.Max(a,ta)||
           Math.Max(y,ty)+radius*Aspect<Math.Min(b,tb)||Math.Min(y,ty)-radius*Aspect>Math.Max(b,tb))return false;
        double dx=tx-x,dy=(ty-y)/Aspect,ex=ta-a,ey=(tb-b)/Aspect;
        double u=a-x,v=(b-y)/Aspect;
        double cross=dx*ey-dy*ex;
        if(Math.Abs(cross)>1e-10){
            double p=(u*ey-v*ex)/cross,q=(u*dy-v*dx)/cross;
            if(p is >=0 and <=1&&q is >=0 and <=1)return true;
        }
        return Trunk(-u,-v,dx,dy,radius)<=1||Trunk(-u-ex,-v-ey,dx,dy,radius)<=1||
            Trunk(u,v,ex,ey,radius)<=1||Trunk(u-dx,v-dy,ex,ey,radius)<=1;
    }

    bool ClearOfWolves(int map,double x,double y,double tx,double ty,double radius,WolfFoot? except=null,bool separate=false){
        BuildWolfIndex();
        if(solidWolves[map] is not {} wolves)return true;
        foreach(var w in wolves){
            if(w==except||!w.Placed)continue;
            double other=radius+w.Radius;
            if(separate&&WolfDistance(x-w.X,y-w.Y)<other&&
               (x-w.X)*(tx-x)+(y-w.Y)*(ty-y)/(Aspect*Aspect)>0)continue;
            var (a,b)=w.At(Tick,0);
            if(SolidSweeps(x,y,tx,ty,a,b,w.X,w.Y,other))return false;
        }
        return true;
    }

    // A bucket can hold several coordinates. Keep the original insertion
    // order and the exact cell key, including for people who move later.
    struct WolfNeighbour {
        public Actor Person;
        public int Map,X,Y,Next;
    }
    WolfNeighbour[] wolfPeople=[];
    (int First,int Last)[] wolfBins=[];
    int wolfCount;
    int WolfBucket(int map,int x,int y)=>unchecked(map*83492791^x*73856093^y*19349663)&(wolfBins.Length-1);
    static int WolfBin(double x)=>(int)Math.Floor(x/128);
    void IndexWolfPeople(){
        if(wolfPeopleTick==Tick)return;
        wolfPeopleTick=Tick;
        int n=People.Count,prior=wolfCount;
        if(wolfBins.Length==0||wolfPeople.Length<n){
            int size=(int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(n,16));
            wolfPeople=new WolfNeighbour[size];
            wolfBins=new (int,int)[size*2];
        }else Array.Clear(wolfBins);
        wolfCount=0;
        bool indexed=rowCount==n&&rowSeq==Seq;
        for(int i=0;i<n;i++){
            var p=People[i];
            // A committed step has the exact position returned by MotionAt.
            // Don't run SyncActivity here: a duel may be changing the roster.
            if(indexed&&(activity.Dirty[i>>6]&(1UL<<i))==0){
                ref readonly var r=ref rows[i];
                if(!r.Special&&r.Person==p&&r.Step is {} s&&s.Start==Tick-1&&
                   s.Site==r.Site&&s.Target==r.Target&&s.AnchorX==r.X&&s.AnchorY==r.Y){
                    if(r.End>Tick)Add(p,r.Map,s.NextX,s.NextY);
                    continue;
                }
            }
            int map=OnMap(p);
            if(map<0||p.InRealm||p.InMine>=0||p.Water!=null||p.Passenger||p.End<=Tick||p.Encounter?.Unit?.Escaped==true)continue;
            var foot=MotionAt(p);
            if(foot.Airborne)continue;
            Add(p,map,foot.X,foot.Y);
        }
        if(prior>wolfCount)Array.Clear(wolfPeople,wolfCount,prior-wolfCount);
        void Add(Actor p,int map,double x,double y){
            int col=WolfBin(x),row=WolfBin(y);
            ref var bin=ref wolfBins[WolfBucket(map,col,row)];
            int slot=wolfCount++;
            wolfPeople[slot]=new(){Person=p,Map=map,X=col,Y=row};
            if(bin.First==0)bin.First=slot+1;
            else wolfPeople[bin.Last].Next=slot+1;
            bin.Last=slot;
        }
    }
    bool WolfClearActors(int map,double x,double y,double tx,double ty,double radius,bool swept=true){
        IndexWolfPeople();
        // A fighter can have moved since the bins were prepared. The margin
        // covers a full combat step, the largest body and a walking segment.
        const int margin=112;
        int right=WolfBin(Math.Max(x,tx)+margin),bottom=WolfBin(Math.Max(y,ty)+margin);
        for(int row=WolfBin(Math.Min(y,ty)-margin);row<=bottom;row++)
        for(int col=WolfBin(Math.Min(x,tx)-margin);col<=right;col++){
            for(int k=wolfBins[WolfBucket(map,col,row)].First-1;k>=0;k=wolfPeople[k].Next-1){
                ref readonly var item=ref wolfPeople[k];
                if(item.Map!=map||item.X!=col||item.Y!=row)continue;
                var p=item.Person;
                if(Get(p.Id)!=p||OnMap(p)!=map||p.Encounter?.Unit?.Escaped==true)continue;
                var foot=MotionAt(p);
                if(foot.Airborne)continue;
                var before=!swept?(foot.X,foot.Y):OwnBody(p) is {} body?(body.PrevX,body.PrevY):
                    p.Step is {} step&&step.Start==Tick-1&&step.Matches(p,step.Start)?(step.X,step.Y):(foot.X,foot.Y);
                double size=radius+PersonRadius(p);
                bool blocks=SolidSweeps(x,y,tx,ty,before.Item1,before.Item2,foot.X,foot.Y,size);
                if(swept&&!blocks&&p.Encounter?.Chase!=null){
                    var next=MotionAt(p,1);
                    blocks=!next.Airborne&&SolidSweeps(x,y,tx,ty,foot.X,foot.Y,next.X,next.Y,size);
                }
                if(blocks&&IndoorAt(p)==null)return false;
            }
        }
        return true;
    }

    internal bool WolfTerrain(int map,double x,double y,double tx,double ty,double radius){
        var ground=Maps[map];
        if(!ground.LandSegment(x,y,tx,ty)||(Houses(map)?.Entry(x,y,tx,ty,radius)??double.PositiveInfinity)<=1||
           NaturalHit(ground,Trees(map),x,y,tx,ty,radius).Cell>=0)return false;
        return ground.LandSegment(x-radius,y,tx-radius,ty)&&ground.LandSegment(x+radius,y,tx+radius,ty)&&
            ground.LandSegment(x,y-radius*.5,tx,ty-radius*.5)&&ground.LandSegment(x,y+radius*.5,tx,ty+radius*.5);
    }

    bool WolfClearBeasts(int map,double x,double y,double tx,double ty,double radius){
        var ground=Maps[map];
        foreach(var beast in BeastsOn(map)){
            if(beast.Dead>=0)continue;
            var cell=ground.Point(beast.Cell);
            double reach=radius+(beast.Boss?480:BeastRadius(beast)+100);
            if(Math.Min(x,tx)>cell.X+reach||Math.Max(x,tx)<cell.X-reach||
               Math.Min(y,ty)>cell.Y+reach*.6||Math.Max(y,ty)<cell.Y-reach*.6)continue;
            var before=BeastPosition(ground,beast,Tick-1);var next=BeastPosition(ground,beast,Tick+1);
            if(SolidSweeps(x,y,tx,ty,before.X,before.Y,next.X,next.Y,BeastRadius(beast)+radius))return false;
            if(beast.Boss&&Sliding(beast,Tick)&&BossTouches(beast,ground,beast.From,beast.Cell,true,x,y,tx,ty,radius))return false;
        }
        return true;
    }

    bool LegalWolfStep(int map,Actor keeper,WolfFoot pet,double x,double y,double tx,double ty,int stage=-1)=>
        (stage<0||OnMeetStage(stage,tx,ty))&&!ArrayWall(map,x,y,tx,ty,keeper)&&
        WolfTerrain(map,x,y,tx,ty,pet.Radius)&&ClearOfWolves(map,x,y,tx,ty,pet.Radius,pet)&&
        WolfClearActors(map,x,y,tx,ty,pet.Radius)&&WolfClearBeasts(map,x,y,tx,ty,pet.Radius);

    bool PlaceWolf(int map,Actor p,WolfFoot pet,double x,double y,double bearing,int stage=-1){
        BuildWolfIndex();
        double near=pet.Radius+PersonRadius(p)+3;
        for(int ring=0;ring<4;ring++){
            double distance=near+ring*pet.Radius;
            for(int i=0;i<16;i++){
                double angle=bearing+(i%2==0?-1:1)*((i+1)/2)*Math.PI/8;
                double tx=x+Math.Cos(angle)*distance,ty=y+Math.Sin(angle)*distance*Aspect;
                if(!Maps[map].LandSegment(x,y,tx,ty)||!Sight(map,x,y,tx,ty)||
                   !LegalWolfStep(map,p,pet,tx,ty,tx,ty,stage))continue;
                pet.X=pet.PrevX=tx;pet.Y=pet.PrevY=ty;pet.Stepped=Tick;
                if(!(solidWolves[map]??=[]).Contains(pet))solidWolves[map]!.Add(pet);
                pet.Placed=true;return true;
            }
        }
        return false;
    }

    void WalkWolf(int map,Actor p,WolfFoot pet,double goalX,double goalY,double speed,int side,int stage=-1){
        pet.PrevX=pet.X;pet.PrevY=pet.Y;pet.Stepped=Tick;
        double dx=goalX-pet.X,dy=goalY-pet.Y,distance=LengthOf(dx,dy);
        if(distance<.05){CheckStandingSpace();return;}
        if(!WolfTerrain(map,pet.X,pet.Y,goalX,goalY,pet.Radius)&&
           RoundObstacle(map,pet.X,pet.Y,goalX,goalY,out double ax,out double ay,pet.Radius)){
            dx=ax;dy=ay;distance=LengthOf(dx,dy);
        }else if(RoundWolfNeighbor(map,pet,goalX,goalY,side,stage,out ax,out ay)){
            dx=ax;dy=ay;distance=LengthOf(dx,dy);
        }
        double angle=Math.Atan2(dy/Aspect,dx);
        for(int i=0;i<=16;i++){
            double bearing=angle+side*(i%2==0?-1:1)*((i+1)/2)*.37;
            double stride=Math.Min(i<13?speed:speed*.45,distance);
            double tx=pet.X+Math.Cos(bearing)*stride,ty=pet.Y+Math.Sin(bearing)*stride*Aspect;
            if(!LegalWolfStep(map,p,pet,pet.X,pet.Y,tx,ty,stage))continue;
            pet.X=tx;pet.Y=ty;pet.Travel+=stride;return;
        }
        CheckStandingSpace();
        void CheckStandingSpace(){
            // An intervening terrain edit or a scripted arrival can consume
            // a standing spot. A trapped model cannot remain inside it.
            if(!WolfTerrain(map,pet.X,pet.Y,pet.X,pet.Y,pet.Radius)||
               !WolfClearActors(map,pet.X,pet.Y,pet.X,pet.Y,pet.Radius,false))pet.Placed=false;
        }
    }

    bool RoundWolfNeighbor(int map,WolfFoot pet,double tx,double ty,int side,int stage,out double ax,out double ay){
        ax=ay=0;
        BuildWolfIndex();
        if(solidWolves[map] is not {Count:>1} wolves)return false;
        WolfFoot? block=null;
        double first=1,dx=tx-pet.X,dy=(ty-pet.Y)/Aspect;
        foreach(var other in wolves){
            if(other==pet||!other.Placed)continue;
            double t=Trunk(pet.X-other.X,(pet.Y-other.Y)/Aspect,dx,dy,pet.Radius+other.Radius);
            if(t>=first)continue;
            first=t;block=other;
        }
        if(block==null)return false;
        double angle=Math.Atan2(dy,dx),radius=pet.Radius+block.Radius+6,best=double.PositiveInfinity;
        for(int i=0;i<8;i++){
            double bend=angle+side*(i%2==0?1:-1)*(1+i/2)*Math.PI/4;
            double x=block.X+Math.Cos(bend)*radius,y=block.Y+Math.Sin(bend)*radius*Aspect;
            double leg=LengthOf(x-pet.X,y-pet.Y);
            if(leg<3||stage>=0&&!OnMeetStage(stage,x,y)||!WolfTerrain(map,pet.X,pet.Y,x,y,pet.Radius)||
               !ClearOfWolves(map,pet.X,pet.Y,x,y,pet.Radius,pet))continue;
            double cost=leg+LengthOf(tx-x,ty-y)+(i%2==0?0:5);
            if(cost>=best)continue;
            best=cost;ax=x-pet.X;ay=y-pet.Y;
        }
        return double.IsFinite(best);
    }

    bool BeastWolfLane(WildBeast beast,int to){
        var m=Maps[beast.Map];var a=m.Point(beast.Cell);var b=m.Point(to);
        return ClearOfWolves(beast.Map,a.X,a.Y,b.X,b.Y,BeastRadius(beast),separate:true);
    }

    void AdvancePursuitWolves(){
        foreach(var chase in ActiveDuels){
            if(chase.Chase==null)continue;
            if(Get(chase.First) is {} first&&ReferenceEquals(first.Encounter,chase))Follow(first);
            if(Get(chase.Second) is {} second&&ReferenceEquals(second.Encounter,chase))Follow(second);
        }
        void Follow(Actor p){
            int limit=PackLimit(p);
            if(limit==0||p.Wolves is not {Count:>0} roster){
                ClearPursuitWolves(p);return;
            }
            var pack=p.PursuitWolves??=[];
            int count=Math.Min(limit,roster.Count);
            pack.RemoveAll(pet=>{
                for(int i=0;i<count;i++)if(roster[i].Number==pet.Number)return false;
                pet.Placed=false;return true;
            });
            var foot=MotionAt(p);var after=MotionAt(p,1);int map=OnMap(p);
            if(map<0||foot.Airborne||after.Airborne){ClearPursuitWolves(p);return;}
            double dx=after.X-foot.X,dy=after.Y-foot.Y;
            double bearing=LengthOf(dx,dy)>.1?Math.Atan2(dy/Aspect,dx):(int)foot.Facing*Math.PI/4-Math.PI/2;
            for(int i=0;i<count;i++){
                var pet=pack.Find(w=>w.Number==roster[i].Number);
                if(pet==null){pet=new(){Number=roster[i].Number};pack.Add(pet);}
                int side=i%2==0?1:-1;
                double angle=bearing+Math.PI+side*.67;
                if(!pet.Placed){PlaceWolf(map,p,pet,foot.X,foot.Y,angle);continue;}
                double gap=32+26*(i/2);
                WalkWolf(map,p,pet,foot.X+Math.Cos(angle)*gap,foot.Y+Math.Sin(angle)*gap*Aspect,28,side);
            }
        }
    }

    static void ClearPursuitWolves(Actor p){
        if(p.PursuitWolves is not {} pack)return;
        foreach(var pet in pack)pet.Placed=false;
        p.PursuitWolves=null;
    }
}
