namespace WenXian.Sim;

public sealed partial class World {
    readonly record struct MineApproach(int Map,int Mouth,int Version,int Revision,double X,double Y,double DX,double DY) {
        public (double Along,double Side) At(double x,double y){
            double dx=x-X,dy=2*(y-Y);
            return (dx*DX+dy*DY,dy*DX-dx*DY);
        }
        public (double X,double Y) Point(double along,double side)=>
            (X+along*DX-side*DY,Y+(along*DY+side*DX)*.5);
    }
    readonly Dictionary<int,MineApproach> mineApproaches=[];
    readonly Dictionary<int,(double X,double Y)[]> mineAprons=[];
    readonly List<(int Map,double X,double Y)> mineLandings=[];
    long mineLandingTick=-1;

    void HoldMineLanding(Actor person){
        if(person.Leg is not {Flight:>0} leg||!person.OwnJourney||person.AirStep<0||
            person.Pilot!=null||person.Encounter!=null||person.CrossingId!=0)return;
        var pass=leg.Passage(person);
        if(Math.Abs(Tick-pass.End)>2&&person.Until>Tick+1)return;
        var before=RouteMotion(person,-1);
        if(!before.Airborne)return;
        var next=RouteMotion(person,1);
        if(next.Airborne&&person.Until>Tick+1)return;
        double x=next.Airborne?person.ToX:next.X,y=next.Airborne?person.ToY:next.Y;
        int map=Area[person.Site];
        foreach(var mine in Mines.Values){
            if(mine.Mouth<0||person.Target!=mine.Mouth&&person.Focus!=mine.Mouth||Area[mine.Mouth]!=map)continue;
            var mouth=Sites[mine.Mouth];
            double dx=x-mouth.X,dy=2*(y-mouth.Y);
            if(dx*dx+dy*dy>MineWaitingRadiusSquared)continue;
            if(mineLandingTick!=Tick){mineLandingTick=Tick;mineLandings.Clear();}
            if(!CanTouchDown(person,map,x,y)||!walking.ClearMineExit(this,map,x,y)||
                mineLandings.Any(p=>p.Map==map&&FootTraffic.FeetOverlap(p.X-x,p.Y-y))){
                DelayFootClock(person);
                if(person.Wards!=null)foreach(var ward in person.Wards)if(ward.Passenger)ward.Until=person.Until;
            }else mineLandings.Add((map,x,y));
            return;
        }
    }
    const double MineWaitingRadiusSquared=126*126;
    Mine? MineForArrival(int site){
        foreach(var mine in Mines.Values)if(mine.Mouth==site)return mine;
        return null;
    }

    MineApproach MineLane(Mine mine){
        int map=Area[mine.Mouth];
        var ground=Maps[map];
        if(mineApproaches.TryGetValue(mine.Site,out var known)&&known.Mouth==mine.Mouth&&
            known.Version==ground.LandVersion&&known.Revision==ConstructionRevision)return known;
        var mouth=Sites[mine.Mouth];
        var peak=Sites[mine.Site];
        double outward=Math.Atan2(2*(mouth.Y-peak.Y),mouth.X-peak.X);
        double best=double.NegativeInfinity;
        for(int turn=0;turn<16;turn++){
            double angle=turn*Math.Tau/16;
            var (dy,dx)=Math.SinCos(outward+angle);
            var lane=new MineApproach(map,mine.Mouth,ground.LandVersion,ConstructionRevision,mouth.X,mouth.Y,dx,dy);
            double score=8*Math.Cos(angle);
            for(int reach=8;reach<=104;reach+=8){
                var (x,y)=lane.Point(reach,0);
                if(!ground.LandSegment(mouth.X,mouth.Y,x,y)||!GroundClear(map,mouth.X,mouth.Y,x,y))break;
                score+=8;
            }
            if(score>best){best=score;known=lane;}
        }
        mineAprons[mine.Site]=MineApron(known,ground);
        return mineApproaches[mine.Site]=known;
    }
    (double X,double Y)[] MineApron(MineApproach lane,Region ground){
        // The visible exterior can bend around a rock immediately by the
        // entrance. Search that small connected apron on foot.
        const int radius=17,width=radius*2+1,limit=26;
        Span<int> queue=stackalloc int[width*width];
        Span<byte> depth=stackalloc byte[width*width];
        depth.Clear();
        int center=radius+radius*width,count=1;
        queue[0]=center;depth[center]=1;
        var feet=new List<(double X,double Y)>();
        for(int head=0;head<count;head++){
            int cell=queue[head],col=cell%width,row=cell/width;
            double x=lane.X+(col-radius)*6,y=lane.Y+(row-radius)*3;
            if((col+row)%2==0)feet.Add((x,y));
            if(depth[cell]>=limit)continue;
            for(int dy=-1;dy<=1;dy++)
            for(int dx=-1;dx<=1;dx++){
                int a=col+dx,b=row+dy;
                if((uint)a>=width||(uint)b>=width)continue;
                int next=a+b*width;
                if(depth[next]>0||(a-radius)*(a-radius)+(b-radius)*(b-radius)>radius*radius)continue;
                double toX=x+dx*6,toY=y+dy*3;
                if(!ground.LandSegment(x,y,toX,toY)||!GroundClear(lane.Map,x,y,toX,toY))continue;
                depth[next]=(byte)(depth[cell]+1);queue[count++]=next;
            }
        }
        return feet.ToArray();
    }
    bool MineExitFoot(Actor person,Mine mine,out Motion foot){
        var lane=MineLane(mine);
        foreach(var (x,y) in mineAprons[mine.Site]){
            if(ArrayWall(lane.Map,lane.X,lane.Y,x,y,person)||
                !CanTouchDown(person,lane.Map,x,y)||!walking.ClearMineExit(this,lane.Map,x,y)||
                !ClearMineExitMotion(person,lane.Map,x,y))continue;
            foot=new(x,y,Motion.Direction(lane.DX,lane.DY*.5,person.Facing));
            return true;
        }
        foot=default;
        return false;
    }
    bool ClearMineExitMotion(Actor occupant,int map,double x,double y){
        // An arriving flight can begin using the ground before it enters the
        // previous plan's pedestrian index. Include that live footprint.
        foreach(var person in People){
            if(person==occupant||Area[person.Site]!=map||person.Guardian!=0||person.InMine>=0||
                person.InRealm||person.Water!=null||person.Pilot!=null||person.CrossingId!=0||
                person.Rescue!=null||person.Rescuing!=0)continue;
            if(!person.Moving&&person.Step==null&&person.Encounter==null&&
                !FootTraffic.FeetOverlap(person.X-x,person.Y-y))continue;
            var start=MotionAt(person);
            var mid=MotionAt(person,.5);
            var end=MotionAt(person,1);
            if((FootTraffic.FootHits(start,mid,x,y)||FootTraffic.FootHits(mid,end,x,y))&&!UnderRoof(person))return false;
        }
        return true;
    }

    sealed partial class FootTraffic {
        const double MineLaneHalfWidth=29,MineWaitingReach=172;
        static readonly (double X,double Y)[] mineStepAxes=[
            (1,0),(.7071,.7071),(0,1),(-.7071,.7071),(-1,0),(-.7071,-.7071),(0,-1),(.7071,-.7071)
        ];
        static readonly int[] mineStepTurns=[0,1,-1,2,-2,3,-3,4];
        public static bool FeetOverlap(double dx,double dy)=>Math.Abs(dx)<BodyWidth&&Math.Abs(dy)<BodyDepth;
        public static bool FootHits(Motion from,Motion to,double x,double y){
            if(from.Airborne||to.Airborne)return
                !from.Airborne&&FeetOverlap(from.X-x,from.Y-y)||
                !to.Airborne&&FeetOverlap(to.X-x,to.Y-y);
            double enter=0,leave=1;
            return HouseBase.Slab(from.X-x,to.X-from.X,BodyWidth,ref enter,ref leave)&&
                HouseBase.Slab(from.Y-y,to.Y-from.Y,BodyDepth,ref enter,ref leave);
        }

        public bool ClearMineExit(World w,int map,double x,double y){
            if(indexedAt!=w.Tick-1)return true;
            double reachX=BodyWidth+sweep[map].X,reachY=BodyDepth+sweep[map].Y;
            for(int row=Grid(y-reachY);row<=Grid(y+reachY);row++)
            for(int col=Grid(x-reachX);col<=Grid(x+reachX);col++)
            for(int j=heads[Bin(col,row,map)]-1;j>=0;j=people[j].Next){
                ref Body b=ref people[j];
                if(b.Map!=map||b.Column!=col||b.Row!=row||b.Person.InMine>=0||w.Get(b.Person.Id)!=b.Person)continue;
                var at=w.MotionAt(b.Person);
                if(!at.Airborne&&FeetOverlap(at.X-x,at.Y-y))return false;
            }
            return true;
        }

        void ClearMineLanes(World w){
            foreach(var mine in w.Mines.Values){
                if(mine.Mouth<0||mine.Workers.Count+mine.Queue.Count+mine.Guards.Count==0)continue;
                var lane=w.MineLane(mine);
                bool exitWaiting=mine.Workers.Any(id=>w.Get(id) is {MineExitPending:true,Trapped:false});
                for(int row=Grid(lane.Y-MineWaitingReach*.5);row<=Grid(lane.Y+MineWaitingReach*.5);row++)
                for(int col=Grid(lane.X-MineWaitingReach);col<=Grid(lane.X+MineWaitingReach);col++)
                for(int i=heads[Bin(col,row,lane.Map)]-1;i>=0;i=people[i].Next){
                    ref Body body=ref people[i];
                    if(body.Map!=lane.Map||body.Column!=col||body.Row!=row||body.Walk||
                        body.WalkStep==null||body.DX!=0||body.DY!=0)continue;
                    var p=body.Person;
                    bool queued=p.QueueMine==mine.Site;
                    if(w.IsPossessed(p)||p.Guardian!=0||p.Guard||mine.Guards.Contains(p.Id)||p.Plan!=null||p.TradingAt>=0||
                        !queued&&(p.BusyField||p.TalkWith!=0||p.Act is not (Work.Rest or Work.Meditate or Work.Calm or Work.Retreat)))continue;
                    var (along,side)=lane.At(body.X,body.Y);
                    double distance=along*along+side*side;
                    if(distance>MineWaitingReach*MineWaitingReach)continue;
                    bool inLane=along>=-24&&along<=150&&Math.Abs(side)<MineLaneHalfWidth;
                    bool overlap=OverlapsAtRest(i);
                    bool makeSpace=exitWaiting&&!queued&&distance<92*92;
                    if(!inLane&&!overlap&&!makeSpace)continue;
                    MoveToMineSide(w,i,lane,along,side,overlap,makeSpace);
                }
            }
        }

        bool OverlapsAtRest(int i){
            ref Body b=ref people[i];
            for(int row=Grid(b.Y-BodyDepth);row<=Grid(b.Y+BodyDepth);row++)
            for(int col=Grid(b.X-BodyWidth);col<=Grid(b.X+BodyWidth);col++)
            for(int j=heads[Bin(col,row,b.Map)]-1;j>=0;j=people[j].Next){
                ref Body other=ref people[j];
                if(i!=j&&other.Map==b.Map&&other.Column==col&&other.Row==row&&
                    FeetOverlap(other.X-b.X,other.Y-b.Y))return true;
            }
            return false;
        }

        void MoveToMineSide(World w,int i,MineApproach lane,double along,double side,bool overlap,bool makeSpace){
            ref Body b=ref people[i];
            double preferred=Math.Abs(side)>3?Math.Sign(side):(b.Person.Id&1)==0?1:-1;
            var ground=w.Maps[lane.Map];
            double pace=Math.Min(3.2,w.WalkingPace(b.Person)*w.PaceRatio(Gait.Stroll)*CellSpan/TickRate);
            if(pace<=0)return;
            for(int bank=0;bank<2;bank++){
                double sign=bank==0?preferred:-preferred;
                double targetSide=sign*Math.Max(37,Math.Abs(side)+8);
                double targetAlong=Math.Clamp(along,13,150);
                var (x,y)=lane.Point(targetAlong,targetSide);
                if(!ground.Land(ground.CellAt(x,y))||!w.GroundClear(lane.Map,x,y,x,y)){
                    (x,y)=lane.Point(Math.Min(160,targetAlong+26),targetSide);
                }
                double angle=Math.Atan2(2*(y-b.Y),x-b.X);
                int heading=(int)Math.Round(4*angle/Math.PI)&7;
                foreach(int turn in mineStepTurns){
                    var (dx,dy)=mineStepAxes[(heading+turn)&7];
                    dx*=pace;dy*=pace*.5;
                    if(!overlap&&Math.Abs(turn)>2)break;
                    var end=lane.At(b.X+dx,b.Y+dy);
                    if(!overlap&&(Math.Abs(end.Side)<=Math.Abs(side)||Math.Abs(side)>=MineLaneHalfWidth))continue;
                    if(TryMineStep(w,i,dx,dy,overlap))return;
                }
            }
            // A narrow bank can have no side room until farther down the
            // approach. Walk out to the wider section before taking a side.
            if(along>=150||Math.Abs(side)>=MineLaneHalfWidth&&!overlap&&!makeSpace)return;
            var (sin,cos)=Math.SinCos(Math.PI/7);
            if(TryMineStep(w,i,pace*lane.DX,pace*lane.DY*.5,overlap))return;
            for(int sign=-1;sign<=1;sign+=2){
                double dx=lane.DX*cos-lane.DY*sin*sign,dy=lane.DY*cos+lane.DX*sin*sign;
                if(TryMineStep(w,i,pace*dx,pace*dy*.5,overlap))return;
            }
            if(!makeSpace)return;
            // Open a gap in the outer ranks too when the doorway is full.
            double distance=along*along+side*side;
            foreach(var (x,y) in mineStepAxes){
                double dx=x*pace,dy=y*pace*.5;
                var end=lane.At(b.X+dx,b.Y+dy);
                if(end.Along*end.Along+end.Side*end.Side<=distance)continue;
                if(TryMineStep(w,i,dx,dy,overlap))return;
            }
        }
        bool TryMineStep(World w,int i,double dx,double dy,bool overlap){
            ref Body b=ref people[i];
            if(w.ArrayWall(b.Map,b.X,b.Y,b.X+dx,b.Y+dy,b.Person)||
                !Nudge(w,i,dx,dy,separating:overlap))return false;
            var step=b.WalkStep!;
            step.NextX=b.X+b.DX;step.NextY=b.Y+b.DY;
            step.Facing=Motion.Direction(b.DX,b.DY,b.Facing);
            step.MineAside=MayWait=true;
            step.WalkedPixels??=0;
            return true;
        }
    }
}
