namespace WenXian.Sim;

public sealed partial class World {
    sealed partial class FootTraffic {
        // A diagonal cutting across the outbound file can block both banks.
        // On an open bank, join from behind the mouth. Never edit a shared trail.
        internal static Trail Approach(World w,int map,Trail trail){
            var m=w.Maps[map];
            FindLane(trail,m);
            int j=trail.LaneStart;
            if(j<4)return trail;
            int[] cells=trail.Cells;
            int mouth=cells[j-1],d=cells[j]-mouth,right=Math.Abs(d)==1?d*m.Width:-Math.Sign(d);
            if(cells[j-2]!=mouth-d-right&&cells[j-2]!=mouth-right)return trail;
            int via=mouth-2*d-right,join=mouth-d,from=cells[j-3];
            if(!m.Land(via)||!m.Land(join)||!m.ClearPatch(from,mouth))return trail;
            if(from!=mouth-2*right&&from!=mouth-d-2*right&&from!=mouth-2*d-2*right)return trail;
            int middle=mouth-d-2*right;
            bool extra=from==mouth-2*right;
            if(extra&&!m.Land(middle))return trail;
            bool Clear(int u,int v){
                if(m.DistanceSquared(u,v)>2||!m.ClearPatch(u,v))return false;
                var a=m.Point(u);var b=m.Point(v);
                return w.GroundClear(map,a.X,a.Y,b.X,b.Y);
            }
            if(extra&&!Clear(from,middle)||!Clear(extra?middle:from,via)||!Clear(via,join)||!Clear(join,mouth))return trail;
            int[] route=extra?[..cells.AsSpan(0,j-2),middle,via,join,..cells.AsSpan(j-1)]
                :[..cells.AsSpan(0,j-2),via,join,..cells.AsSpan(j-1)];
            return new Trail(trail.A,trail.B,Way.Field,route,m.Width);
        }

        // One tile across, with no shoulder on either side. Store indices on
        // the immutable route, not on the actor. A rebuilt bridge invalidates
        // the terrain cache even if the number of stepping stones is unchanged.
        static void FindLane(Trail trail,Region m){
            if(trail.LaneTerrain==m.LandVersion&&trail.LaneRevision==m.Revision)return;
            trail.LaneTerrain=m.LandVersion;trail.LaneRevision=m.Revision;
            trail.LaneStart=trail.LaneEnd=trail.LaneTail=0;
            var cells=trail.Cells;
            for(int j=1;j+1<cells.Length;j++){
                int c=cells[j],d=c-cells[j-1];
                bool thin=cells[j+1]==c+d&&
                    (Math.Abs(d)==1&&!m.Land(c-m.Width)&&!m.Land(c+m.Width)||
                     Math.Abs(d)==m.Width&&!m.Land(m.Adjacent(c,0))&&!m.Land(m.Adjacent(c,1)));
                if(thin){
                    if(trail.LaneStart==0)trail.LaneStart=j;
                    trail.LaneEnd=j;
                }else if(trail.LaneStart!=0)break;
            }
            // If the exit continues straight into the incoming file, stay
            // alongside it until the bend or goal rather than cutting across.
            if(trail.LaneStart!=0){
                int end=trail.LaneEnd,d=cells[end]-cells[end-1];
                while(end+1<cells.Length&&cells[end+1]-cells[end]==d)end++;
                trail.LaneTail=Math.Max(trail.LaneEnd+3,end);
            }
        }

        // A full stop shifts both clock anchors by exactly one tick. On
        // interior ground segments this repeats the same two route samples.
        // Reuse those only. All reservations and collision tests run again.
        static bool ReuseHalted(World w,Actor p,ref Body b){
            if(b.HeldPath==null||b.Person!=p||p.Route!=b.HeldPath||!ReferenceEquals(p.Leg,b.HeldLeg)||
                p.AirStep>=0||p.Since!=b.Since+1||p.Until!=b.Until+1||p.Entry!=0||p.Exit!=0||
                p.Step is not {Wait:true} step||!step.Matches(p,w.Tick-1)||b.Map!=w.Area[p.Site])return false;
            // Only immutable route facts survive a complete stop. The gate,
            // lead, collision and priority decisions are rebuilt every tick.
            var m=w.Maps[b.Map];
            b.ReuseClaim=b.Line>0&&!step.KeepRight&&step.Detours==0&&
                b.Claim.Terrain==m.LandVersion&&b.Claim.Revision==m.Revision&&
                Math.Abs(step.NextX-b.AX)+Math.Abs(step.NextY-b.AY)<=.001;
            if(b.ReuseClaim)b.WalkStep=step;
            b.X=step.NextX;b.Y=step.NextY;b.Key=1;b.Line=0;
            // This is a held claim. BeginHeld owns the clock update, even
            // when the prior stride came from the batched route sampler.
            b.DX=b.DY=0;b.QueuedWait=b.Prepared=b.PlainTrail=false;
            if(!b.ReuseClaim){b.HeldPath=null;b.HeldLeg=null;}
            return true;
        }
        struct Claim {
            public int Entry,Exit,Flow,Prior,Goal,Front,Direction,Terrain,Revision;
            public bool Cleared;
        }
        struct Line {
            public int Count,Front;
            public bool Open,Opposing;
            public int[] Directory;
        }
        Line[] lines=[];
        readonly (long key,int line)[] lastGate=new (long,int)[4];
        readonly Dictionary<long,int> gates=[];
        // Separate directories by map and travel direction. Only occupied
        // 64-cell blocks need storage, shared from a single tick-local arena.
        // A slot is zero if free, i+1 for a goal, or ~i for a prior corner.
        const int BlockShift=6,BlockSize=1<<BlockShift;
        int[][] directories=new int[20][];
        int[] owners=[];
        int usedOwners;
        readonly List<(int[] Pages,int Slot)> occupiedPages=[];
        int[] DirectoryFor(int map,int flow,int length){
            int id=(map<<2)|flow;
            if(id>=directories.Length)Array.Resize(ref directories,id+4);
            int blocks=(length+BlockSize-1)>>BlockShift;
            if(directories[id] is not {} pages||pages.Length<blocks)
                directories[id]=new int[blocks];
            return directories[id];
        }
        void ClearClaims(){
            if(usedOwners==0)return;
            foreach(var page in occupiedPages)page.Pages[page.Slot]=0;
            occupiedPages.Clear();
            Array.Clear(owners,0,usedOwners);usedOwners=0;
        }
        int RentBlock(ref int entry,int[] pages,int slot){
            occupiedPages.Add((pages,slot));
            int offset=usedOwners;usedOwners+=BlockSize;
            if(usedOwners>owners.Length)Array.Resize(ref owners,Math.Max(usedOwners,owners.Length*2));
            return entry=offset+1;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        ref int Reservation(in Line line,int cell){
            ref int entry=ref line.Directory[cell>>BlockShift];
            int start=entry!=0?entry:RentBlock(ref entry,line.Directory,cell>>BlockShift);
            return ref owners[start-1+(cell&(BlockSize-1))];
        }
        static int Leader(int value)=>value<0?value:value-1;
        // Route claims are directional. Actual swept footprints are still
        // shared between all directions in Clear(), including both shoulders.
        static long Tile(int map,int c,int flow)=>((long)map<<35)|((long)flow<<32)|(uint)c;
        static double DistanceTo(in Body b,(int X,int Y) point){
            double dx=b.X-point.X,dy=b.Y-point.Y;
            return dx*dx+4*dy*dy;
        }
        // Claim the next waypoint before moving into a merge. The nearest
        // feet take precedence. Existing order breaks ties after a reload too.
        void BeginLines(){
            gates.Clear();ClearClaims();
            Array.Clear(lastGate);
        }
        void IndexLine(World w,int i){
            ref Body b=ref people[i];
            if(b.SharedEntry||b.PlainTrail)return;
            if(b.ReuseClaim){AddClaim(w,i);return;}
            if(!b.Walk||b.WalkStep is not {} step||b.Person.AirStep>=0||b.Person.Route is not {Mode:Way.Field} path||
                b.Waypoint>path.Cells.Length||
                !step.KeepRight&&Math.Abs(b.X-b.AX)+Math.Abs(b.Y-b.AY)>.001)return;
            var m=w.Maps[b.Map];
            // HorizontalExit reads the lane ends even after a detour. They
            // are derived from the trail and are cold after loading a save.
            if(step.Detours>0){FindLane(path,m);b.Line=-1;return;}
            if(b.Waypoint<=0||b.Waypoint>=path.Cells.Length)return;
            FindLane(path,m);
            if(path.LaneStart==0)return;
            if(b.Waypoint>path.LaneEnd+2){b.Line=-1;return;}
            int d=path.Cells[path.LaneStart]-path.Cells[path.LaneStart-1];
            // A clipped stride can already be inside the mouth while its
            // route clock still targets the previous centre. Reserve the
            // next cell from the actual foot, before anyone can claim it.
            if(step.KeepRight&&b.Waypoint==path.LaneStart-1&&b.NextCell>=path.LaneStart){
                var mouth=m.Point(path.Cells[b.Waypoint]);
                double ahead=(2*(b.Y-mouth.Y)+(Math.Abs(d)==1?b.X-mouth.X:mouth.X-b.X))*Math.Sign(d);
                if(ahead>1e-7)b.Waypoint=path.LaneStart;
            }
            int flow=d==1?0:d==-1?1:d>0?2:3;
            int j=b.Waypoint;
            var a=path.Cells;
            int delta=a[j]-a[j-1];
            // Beyond a short step from the corner, the walker behind
            // can start its approach. Its actual sweep must still clear
            // the leader. Keep full reservations for long strides.
            bool released=false;
            if(ShortStride(b.Person)){
                var prior=m.Point(a[j-1]);
                double x=b.AX-prior.X,y=b.AY-prior.Y;
                released=x*x+4*y*y>=.15*.15*2048;
            }
            b.Claim=new Claim{Cleared=released,Entry=a[path.LaneStart],Exit=a[path.LaneEnd],Flow=flow,
                Prior=a[j-1],Goal=a[j],Front=path.LaneStart-j,
                Direction=j+1<a.Length&&a[j+1]-a[j]==delta?delta:0,
                Terrain=m.LandVersion,Revision=m.Revision};
            AddClaim(w,i);
        }
        static bool ShortStride(Actor p)=>p.Leg is {Flight:0} leg&&leg.DurationWeight<=(p.Until-p.Since)*.1;
        void AddClaim(World w,int i){
            ref var b=ref people[i];
            ref var r=ref b.Claim;
            int flow=r.Flow;
            var key=Tile(b.Map,r.Entry,flow);
            // Adjacent walkers often share one gate in each direction.
            // Keep insertion order when another gate joins the queue.
            ref var cached=ref lastGate[flow];
            int n=cached.line;
            if(n==0||cached.key!=key){
                if(!gates.TryGetValue(key,out n)){
                    n=gates.Count+1;gates.Add(key,n);
                    if(n>=lines.Length)Array.Resize(ref lines,Math.Max(8,lines.Length*2));
                    lines[n]=new Line{Front=int.MaxValue,Directory=DirectoryFor(b.Map,flow,w.Maps[b.Map].Cells.Length)};
                    if(gates.TryGetValue(Tile(b.Map,r.Exit,flow^1),out int oncoming))
                        lines[n].Opposing=lines[oncoming].Opposing=true;
                }
                cached=(key,n);
            }
            ref var line=ref lines[n];line.Count++;b.Line=n;
            line.Front=Math.Min(line.Front,r.Front);
            // An actor leaving a bend still owns its inside corner. A
            // second stream must not step into the leader's exit sweep.
            int prior=r.Prior;
            if(!r.Cleared)Reservation(line,prior)=~i;
            int c=r.Goal;
            ref int owner=ref Reservation(line,c);
            if(owner!=0){
                if(owner<0)return;
                var pt=w.Maps[b.Map].Point(c);
                if(DistanceTo(people[owner-1],pt)<=DistanceTo(b,pt))return;
            }
            owner=i+1;
        }
        bool StraightAhead(in Body b,int owner){
            // A straight file can advance together. Reserve the full corner
            // only for a turn or a merge from a different direction.
            if(owner>=0)return false;
            ref var q=ref people[~owner];
            return b.Line==q.Line&&b.Claim.Direction!=0&&q.Claim.Direction==b.Claim.Direction;
        }
        // In projected coordinates a 17.5 x 15 pair needs 23.75 pixels
        // of transverse separation to pass at every phase. On a vertical
        // crossing the exit and the opposite queue head are just half a
        // tile apart. (16 + 15)/2 = 15.5 clears the 15px depth there.
        // Both offsets stay inside the half-tile limit of 16.
        bool Shoulder(World w,int i,Trail path,ref double dx,ref double dy){
            ref Body b=ref people[i];var s=b.Person.Step!;
            if(path.LaneStart<=0||b.Waypoint>path.LaneTail+2){s.KeepRight=false;return true;}
            var m=w.Maps[b.Map];int c=path.Cells[path.LaneStart];
            var origin=m.Point(c);
            int d=c-path.Cells[path.LaneStart-1],sign=Math.Sign(d);
            double x=b.AX+b.VX-origin.X,y=b.AY+b.VY-origin.Y;
            double u=(2*y+x)*sign/64,v=(2*y-x)*sign/64;
            bool horizontal=Math.Abs(d)==1;
            double along=horizontal?u:v,side=horizontal?v:-u;
            double exit=along-(path.LaneEnd-path.LaneStart);
            // With a straight approach and exit, split early enough for
            // unequal gaits. At a junction preserve the merge point itself.
            bool straight=path.LaneTail>path.LaneEnd+3&&path.LaneStart>=2&&
                path.Cells[path.LaneStart-1]-path.Cells[path.LaneStart-2]==d;
            double fade=(straight?Math.Clamp(along+2,0,1):Math.Clamp(2*(along+1),0,1))+Math.Clamp(2*exit-1,0,1);
            fade*=Math.Clamp(path.LaneTail-path.LaneEnd-exit,0,1);
            double shoulder=horizontal?13:15;
            // Release the lateral offset gradually through the outbound
            // turn so there is room for the next pair to leave the crossing.
            double taper=ShortStride(b.Person)&&exit>=1?3:1;
            double offset=shoulder*sign*fade*Math.Max(0,1-Math.Abs(side)/taper);
            // Split a fast step exactly at each bank, so even the chord
            // between consecutive positions stays on the dry side. Clipping
            // is part of the waypoint reservation, never an extra free move.
            double current=(2*(b.Y-origin.Y)+(horizontal?b.X-origin.X:origin.X-b.X))*sign/64;
            // On a vertical merge an unbroken diagonal across the centre
            // can clip the next row, even with both endpoints clear.
            if(!horizontal&&!straight&&current< -1-1e-7&&along> -1+1e-7){
                var mouth=m.Point(path.Cells[path.LaneStart-1]);
                dx=mouth.X-b.X;dy=mouth.Y-b.Y;
                return false;
            }
            double edge=current<-.5-1e-7?-.5:path.LaneEnd-path.LaneStart+.5;
            if(current<edge-1e-7&&along>edge+1e-7){
                double forward=32*edge*sign,across=shoulder*sign;
                dx=origin.X+(horizontal?forward:-forward)-across-b.X;
                dy=origin.Y+.5*(forward+(horizontal?across:-across))-b.Y;
                return false;
            }
            double tx=b.AX+b.VX-offset,ty=b.AY+b.VY+(horizontal?.5:-.5)*offset;
            dx=tx-b.X;dy=ty-b.Y;
            double change=Math.Sqrt(dx*dx+4*dy*dy);
            double allowance=1.38*Math.Sqrt(b.VX*b.VX+4*b.VY*b.VY);
            if(change<=allowance+.00001)return true;
            // Someone can join from the other bank after a walker has
            // entered. Close the gap in bounded, swept strides.
            double k=allowance/change;
            dx*=k;dy*=k;
            return false;
        }
        void Commit(ref Body b,double dx,double dy,bool full){
            var s=b.Person.Step!;
            s.NextX=b.X+dx;s.NextY=b.Y+dy;
            if(s.KeepRight)s.Facing=Motion.Direction(dx,dy,s.Facing);
            if(full){s.Stopped=s.Delayed=0;s.Missed=s.Bias=0;}
            else {s.Wait=MayWait=true;s.Delayed++;s.Missed+=b.Speed;s.Stopped++;}
        }
        bool CanAdvance(int i,int owner,double dx,double dy){
            if(owner>=0)return owner==i;
            ref Body b=ref people[i];ref Body q=ref people[~owner];
            return (Math.Abs(b.X+dx-q.X-q.DX)>=BodyWidth||Math.Abs(b.Y+dy-q.Y-q.DY)>=BodyDepth)&&StraightAhead(b,owner);
        }
        // On a projected horizontal exit, a leader can turn into a follower
        // even if both cleared the preceding straight step. Give a moving
        // neighbour enough room to make that turn before closing the gap.
        // The hard 17.5 x 15 sweep is still mandatory on every actual move.
        bool LeaveTurnSpace(int i,double dx,double dy){
            ref Body b=ref people[i];
            var road=b.Person.Route!;
            double squared=dx*dx+4*dy*dy;
            for(int row=Grid(b.Y-22);row<=Grid(b.Y+22);row++)
            for(int col=Grid(b.X-44);col<=Grid(b.X+44);col++)
            for(int j=heads[Bin(col,row,b.Map)]-1;j>=0;j=people[j].Next){
                ref Body q=ref people[j];
                if(j==i||q.Map!=b.Map||!q.Walk||q.Line==0||q.Person.Route is not {LaneStart:>0} path||
                    q.Waypoint<path.LaneEnd||path.Cells[path.LaneStart]!=road.Cells[road.LaneStart]||
                    path.Cells[path.LaneStart-1]!=road.Cells[road.LaneStart-1])continue;
                double x=q.X-b.X,y=q.Y-b.Y;
                double ahead=x*dx+4*y*dy,across=2*(x*dy-y*dx);
                if(ahead>0&&across*across<.26*.26*2048*squared&&
                    (ahead-squared)*(ahead-squared)<.77*.77*2048*squared)return true;
            }
            return false;
        }
        static bool HorizontalExit(in Body b,Trail path)=>path.LaneStart>0&&b.Waypoint>=path.LaneEnd&&
            Math.Abs(path.Cells[path.LaneStart]-path.Cells[path.LaneStart-1])==1&&ShortStride(b.Person);
        void HoldForTurn(ref Body b,bool following=false){
            var s=b.WalkStep!;
            s.Wait=MayWait=true;s.Stopped++;
            if(following){s.Delayed=0;s.Missed=0;}
            else{s.Delayed++;s.Missed+=b.Speed;}
        }
        static WalkingStep BeginHeld(ref Body b,long tick){
            var s=b.WalkStep!;
            s.Start=tick;s.X=b.X;s.Y=b.Y;s.ClearRoad=false;
            s.Facing=b.Facing;s.NextCell=b.NextCell;
            return s;
        }
        bool QueueStep(World w,int i){
            ref Body b=ref people[i];
            if(b.Line==0)return false;
            if(b.ReuseClaim){
                // The same stride must still claim each intermediate cell.
                // Check its last contested cell first (stored as cell + 1).
                // A released claim falls through to the normal full check.
                ref Line lane=ref lines[b.Line];
                if(lane.Count>=2&&(!lane.Opposing||b.Claim.Front>3)){
                    if((b.BlockedCell>0&&Reservation(lane,b.BlockedCell-1)!=0)||
                        !CanAdvance(i,Leader(Reservation(lane,b.Claim.Goal)),b.VX,b.VY)){
                        b.QueuedWait=true;b.Since++;b.Until++;
                        return true;
                    }
                }
                BeginHeld(ref b,w.Tick).Wait=false;
                b.HeldPath=null;b.HeldLeg=null;
            }
            b.BlockedCell=0;
            var p=b.Person;var step=b.WalkStep!;var path=p.Route!;
            if(b.Line>0&&lines[b.Line].Opposing&&b.Claim.Front<=3)step.KeepRight=true;
            double dx=b.VX,dy=b.VY;
            bool full=!step.KeepRight||Shoulder(w,i,path,ref dx,ref dy);
            if(b.Line<0||lines[b.Line].Count<2&&!step.KeepRight){
                // Keep the surveyed line when clear, even if a shoulder is occupied.
                bool leaving=b.Line<0&&HorizontalExit(b,path);
                if(leaving&&LeaveTurnSpace(i,dx,dy)){HoldForTurn(ref b,following:true);return true;}
                if(!Try(w,i,dx,dy)){
                    // Give the queue time to clear. A returning traveller who
                    // cuts across it may need a short local bypass instead.
                    if(leaving&&ExitClear(w,i,b.X,b.Y,b.X+dx,b.Y+dy)){
                        if(BypassTraffic(w,i,dx,dy))return true;
                        HoldForTurn(ref b);return true;
                    }
                    return b.Line<0&&ExitBlocked(w,i);
                }
                Commit(ref b,dx,dy,full);
                return true;
            }
            ref Line line=ref lines[b.Line];
            step.Bias=0;
            int owner=Leader(Reservation(line,b.Claim.Goal));
            bool free=CanAdvance(i,owner,dx,dy);
            bool cross=b.NextCell>b.Waypoint&&b.NextCell<path.Cells.Length;
            if(free&&cross){
                var pt=w.Maps[b.Map].Point(path.Cells[b.Waypoint]);
                cross=Math.Abs(b.AX+b.VX-pt.X)+Math.Abs(b.AY+b.VY-pt.Y)>.000001;
                // A walker reaching the centre exactly can take priority
                // over an incoming diagonal on the very next tick. Defer
                // only if that would leave its own segment blocked.
                if(!cross&&ShortStride(p)&&b.NextCell==b.Waypoint+1&&
                    Reservation(line,path.Cells[b.NextCell]) is var nextOwner&&nextOwner>0){
                    ref var q=ref people[nextOwner-1];
                    if(q.Claim.Prior!=path.Cells[b.Waypoint]&&q.Claim.Goal==path.Cells[b.NextCell]){
                        var next=w.Maps[b.Map].Point(q.Claim.Goal);
                        double x=q.X+q.VX,y=q.Y+q.VY,u=next.X-pt.X,v=next.Y-pt.Y;
                        double a=next.X-x,z=next.Y-y,from=0,to=1;
                        cross=a*a+4*z*z>=u*u+4*v*v&&
                            HouseBase.Slab(pt.X-x,u,BodyWidth,ref from,ref to)&&
                            HouseBase.Slab(pt.Y-y,v,BodyDepth,ref from,ref to);
                    }
                }
            }
            // A stride ending on a cell centre can report the following
            // waypoint. Claim every intermediate cell too, or a merging
            // walker may already own the centre we are about to occupy.
            if(free&&cross){
                for(int j=b.Waypoint+1;j<=b.NextCell;j++)
                    if(Reservation(line,path.Cells[j])!=0){b.BlockedCell=path.Cells[j]+1;free=false;break;}
            }
            if(free&&HorizontalExit(b,path)&&LeaveTurnSpace(i,dx,dy)){HoldForTurn(ref b,following:true);return true;}
            if(free&&Try(w,i,dx,dy)){
                if(cross)for(int j=b.Waypoint+1;j<=b.NextCell;j++)
                    Reservation(line,path.Cells[j])=i+1;
                Commit(ref b,dx,dy,full);
                if(b.Waypoint<=path.LaneEnd+1&&path.LaneStart-b.Waypoint<=Math.Max(0,line.Front)&&b.Speed>.000001)
                    line.Open=true;
            }else{
                if(free&&b.Waypoint>=path.LaneEnd+2&&BypassTraffic(w,i,dx,dy))return true;
                step.Wait=MayWait=true;step.Delayed++;step.Missed+=b.Speed;step.Stopped++;
                if(p.Entry==0&&p.Exit==0&&b.NextCell<path.Cells.Length){
                    b.HeldPath=path;b.HeldLeg=p.Leg;b.Since=p.Since;b.Until=p.Until;
                }
            }
            return true;
        }
        bool BypassTraffic(World w,int i,double dx,double dy){
            ref var b=ref people[i];var s=b.WalkStep!;
            return s.Detours<2&&s.Stopped%10==6&&
                !ExitClear(w,i,b.X,b.Y,b.X+dx,b.Y+dy,walkers:true,exceptLine:true)&&
                ExitBlocked(w,i,around:true);
        }
        // Once past the bottleneck, a stopped traveller may now occupy a
        // formerly clear cell. Rejoin an open street from the real foot,
        // leaving every settled neighbour exactly where they stand.
        bool ExitBlocked(World w,int i,bool around=false){
            ref Body b=ref people[i];
            var p=b.Person;var s=p.Step!;
            if(p.Act!=Work.Wander||p.Party!=null||p.Plan!=null||p.TaskMine>=0||p.Cargo.Count!=0||
                p.Leg is not {Style:Gait.Travel}||p.Wards is {Count:>0})return false;
            if(++s.Stopped>6&&s.Detours<2&&s.Stopped%10==7&&ExitRoute(w,i,around) is {} route){
                p.X=b.X;p.Y=b.Y;s.AnchorX=b.X;s.AnchorY=b.Y;
                var errand=p.Errand;
                w.FollowField(p,p.Target,p.ToX,p.ToY,route,p.Act,p.Why);
                p.Errand=errand;
                s.KeepRight=false;s.Detours++;s.NextCell=0;s.Stopped=s.Delayed=0;s.Missed=s.Bias=0;
            }
            if(s.Stopped>15&&!around)return false;
            s.Wait=MayWait=true;s.Delayed++;s.Missed+=b.Speed;
            return true;
        }
        readonly Queue<int> exitCells=[];
        readonly Dictionary<int,int> previous=[];
        int[]? ExitRoute(World w,int i,bool around){
            ref Body b=ref people[i];var p=b.Person;var m=w.Maps[b.Map];
            int from=m.CellAt(b.X,b.Y),to=m.CellAt(p.ToX,p.ToY);
            // A moving obstruction only warrants a short detour. Reuse the
            // untouched suffix and the original destination after rejoining.
            int join=around?Math.Min(p.Route!.Cells.Length-1,b.Waypoint+3):-1;
            if(around)to=p.Route!.Cells[join];
            if(!m.Land(from)||!m.Land(to)||m.DistanceSquared(from,to)>24*24)return null;
            exitCells.Clear();previous.Clear();
            for(int side=-1;side<8;side++){
                int c=side<0?from:m.Adjacent(from,side);
                if(!m.Land(c)||!m.ClearPatch(from,c))continue;
                var first=m.Point(c);
                if(!ExitClear(w,i,b.X,b.Y,first.X,first.Y,around))continue;
                if(c==to){
                    if(around&&join+1<p.Route!.Cells.Length)return [..p.Route.Cells.AsSpan(join)];
                    if(ExitClear(w,i,b.X,b.Y,p.ToX,p.ToY))return [to];
                    continue;
                }
                exitCells.Enqueue(c);previous[c]=-1;
            }
            while(exitCells.TryDequeue(out int c)&&previous.Count<(around?180:1200)){
                var a=m.Point(c);
                for(int d=0;d<4;d++){
                    int next=m.Adjacent(c,d);
                    if(!m.Land(next)||previous.ContainsKey(next))continue;
                    var z=m.Point(next);
                    if(!ExitClear(w,i,a.X,a.Y,z.X,z.Y,around))continue;
                    previous[next]=c;
                    if(next==to){
                        if((!around||join+1==p.Route!.Cells.Length)&&!ExitClear(w,i,z.X,z.Y,p.ToX,p.ToY))return null;
                        var path=new List<int>();
                        for(int k=next;k>=0;k=previous[k])path.Add(k);
                        path.Reverse();
                        if(around)return [..path,..p.Route!.Cells.AsSpan(join+1)];
                        return path.ToArray();
                    }
                    exitCells.Enqueue(next);
                }
            }
            return null;
        }
        bool ExitClear(World w,int i,double x,double y,double toX,double toY,bool walkers=false,bool exceptLine=false){
            int map=people[i].Map;
            for(int r=Grid(Math.Min(y,toY)-BodyDepth);r<=Grid(Math.Max(y,toY)+BodyDepth);r++)
            for(int c=Grid(Math.Min(x,toX)-BodyWidth);c<=Grid(Math.Max(x,toX)+BodyWidth);c++)
            for(int j=heads[Bin(c,r,map)]-1;j>=0;j=people[j].Next){
                ref Body q=ref people[j];
                if(j==i||!walkers&&q.Walk||q.Map!=map)continue;
                if(exceptLine&&q.Walk&&q.Person.Route is {LaneStart:>0} path&&people[i].Person.Route is {LaneStart:>0} road&&
                    path.Cells[path.LaneStart]==road.Cells[road.LaneStart]&&path.Cells[path.LaneStart-1]==road.Cells[road.LaneStart-1])continue;
                double a=0,z=1;
                if(HouseBase.Slab(x-q.X,toX-x,BodyWidth,ref a,ref z)&&
                    HouseBase.Slab(y-q.Y,toY-y,BodyDepth,ref a,ref z))return false;
            }
            return w.Maps[map].LandSegment(x,y,toX,toY)&&w.GroundClear(map,x,y,toX,toY);
        }
        // Only the head of a stopped file can know that the way is sealed.
        // Followers blocked by that person must not all abandon their
        // destinations on the same tick. Negative Front is inside the lane.
        bool WaitingForLeader(in Body b)=>lines[b.Line].Open||b.Claim.Front>lines[b.Line].Front;
        void RefreshLines(){
            if(gates.Count==0)return;
            for(int k=0;k<mobileCount;k++){
                int i=mobile[k];
                ref Body b=ref people[i];
                if(b.QueuedWait){
                    // Still waiting. Commit the held segment and the line
                    // verdict in one pass, avoiding a second random write.
                    var s=BeginHeld(ref b,b.WalkStep!.Start+1);
                    s.Bias=0;s.Wait=MayWait=true;s.Stopped++;
                    if(WaitingForLeader(b)){s.Delayed=0;s.Missed=0;}
                    else{s.Delayed++;s.Missed+=b.Speed;}
                }else if(b.Line>0&&WaitingForLeader(b)&&b.WalkStep is {Wait:true} step){
                    step.Delayed=0;step.Missed=0;
                }
            }
        }
    }
}
