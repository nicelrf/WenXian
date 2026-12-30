namespace WenXian.Sim;

public sealed record GroundScar(long At,BeastMove Move,double X,double Y,double Angle,double Radius,int Seed);

public sealed partial class World {
    public static double ContactPhase(BeastArt art,int wave)=>art.Waves switch{
        2=>wave==0?.42:.76,3=>wave==0?.38:wave==1?.61:.84,_=>.55
    };
    public static bool Ram(BeastMove move)=>move is BeastMove.Tusk or BeastMove.Carapace or BeastMove.Fang;
    // Forward support of the skin at the baked contact samples. Root displacement
    // is owned by simulation. A skinned part never substitutes for a travelling body.
    public static double BossFront(WildBeast b)=>BossUnit(b.Kind,b.Size)*(b.Kind==1?2.96:b.Kind==4?1.92:3.61);
    public static double DriveAt(WildBeast b,double now){
        if(b.Cast is not {Drive:>0} c||b.Dead>=0)return 0;
        static double Ease(double x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}
        if(b.Strike>0){
            double length=Math.Min(b.Strike-b.Charge,b.Kind==6?3.5:5);
            return c.Drive*Ease(1-(b.Strike-now)/length);
        }
        return c.Drive*(1-Ease((now-c.Impact)/5));
    }
    public static (double X,double Y) BossOffset(Region m,WildBeast b,double now){
        double s=DriveAt(b,now);
        if(s<=0)return default;
        var z=BossZone(m,b,0);return (Math.Cos(z.Angle)*s,Math.Sin(z.Angle)*s*.5);
    }
    void PrepareDrive(WildBeast b){
        var cast=b.Cast!;
        if(!Ram(BossArt(b).Move))return;
        var m=Maps[b.Map];var z=BossZone(m,b,0);
        double range=Math.Max(0,z.Radius-14-BossFront(b)-10);
        double ux=Math.Cos(z.Angle),uy=Math.Sin(z.Angle);
        // Test the continuous swept volume. Also keep the flank, rear and
        // staging area clear while the animal returns to its feet.
        double possible=0;
        // Fractional sweeps preserve clearance against oblique walls even when
        // neither end falls on a cell centre. Stop at the last legal substep.
        for(double d=0;d<range;){
            double end=Math.Min(range,d+6);
            double radius=Math.Max(BossFront(b),BossUnit(b.Kind,b.Size)*(b.Kind==4?2.46:3.07))+4;
            bool clear=b.Mountain?MountainBossTerrain(b,b.Cell,b.Cell,ux*end,uy*end,radius):
                BossTerrain(b.Den,b.Size,b.Cell,b.Cell,ux*end,uy*end,radius);
            if(!clear)break;
            possible=d=end;
        }
        cast.Drive=possible;
        LimitDrive(b);
    }
    void LimitDrive(WildBeast b){
        var cast=b.Cast!;
        if(cast.Drive<=0)return;
        var z=BossZone(Maps[b.Map],b,0);
        double ux=Math.Cos(z.Angle),uy=Math.Sin(z.Angle);
        foreach(int id in BossAudience(b)){
            if(Get(id) is not {} q||OnMap(q)!=b.Map)continue;
            var p=MotionAt(q);if(p.Airborne)continue;
            double dx=p.X-z.X,dy=2*(p.Y-z.Y);
            // Separate the broad chest and the narrower leading tusks/head.
            double cap=BossFront(b)+10;
            double lat=Math.Abs(dy*ux-dx*uy);
            double along=dx*ux+dy*uy;
            double half=BossUnit(b.Kind,b.Size)*(b.Kind==6?.58:1.09)+12;
            if(lat>=half||along<0)continue;
            double depth=lat<z.Width?cap:BossUnit(b.Kind,b.Size)*(b.Kind==1?1.54:b.Kind==4?1.33:1.9);
            cast.Drive=Math.Min(cast.Drive,Math.Max(0,along-depth));
        }
        double high=cast.Drive,low=0;
        if(high<=0||ClearOfWolves(b.Map,z.X,z.Y,z.X+ux*high,z.Y+uy*high*.5,BossCore(b)))return;
        for(int i=0;i<8;i++){
            double step=(low+high)*.5;
            if(ClearOfWolves(b.Map,z.X,z.Y,z.X+ux*step,z.Y+uy*step*.5,BossCore(b)))low=step;
            else high=step;
        }
        cast.Drive=low;
    }
    // The target must intersect the actual swept head, not just the warning.
    bool TouchingRam(WildBeast b,Actor actor,BeastZone z){
        var at=MotionAt(actor);double u=Math.Cos(z.Angle),v=Math.Sin(z.Angle);
        double dx=at.X-z.X,dy=(at.Y-z.Y)*2;
        double forward=dx*u+dy*v,lateral=Math.Abs(dy*u-dx*v);
        double tip=BossFront(b)+b.Cast!.Drive;
        return lateral<=z.Width&&forward>=BossFront(b)-34&&forward<=tip+20;
    }
    static bool DriveBlocks(Region m,WildBeast b,double time,double x,double y,double tx,double ty){
        if(b.Cast is not {Drive:>0})return false;
        double reach=Math.Max(DriveAt(b,time),DriveAt(b,time+1));
        if(reach<=0)return false;
        var z=BossZone(m,b,0);
        double u=Math.Cos(z.Angle),v=Math.Sin(z.Angle);
        double dx=x-z.X,dy=2*(y-z.Y),vx=tx-x,vy=2*(ty-y);
        double along=dx*u+dy*v,side=dy*u-dx*v;
        double delta=vx*u+vy*v,across=vy*u-vx*v;
        // Permit escape along a separating normal if the approaching snout
        // will occupy the actor's old foot later in this tick.
        if(delta>=0&&across*side>=0)return false;
        double lo=0,hi=1;
        return HouseBase.Slab(along,delta,BossFront(b)+reach+9,ref lo,ref hi)&&
               HouseBase.Slab(side,across,z.Width,ref lo,ref hi)&&along+Math.Max(0,delta)>0;
    }
    bool ChangeAngle(WildBeast b,int mark){
        if(b.Cast is not {Flanked:false,Impact:>=0} cast||Tick<cast.Impact+5||b.Cell!=cast.Origin)return false;
        cast.Flanked=true;
        var m=Maps[b.Map];var a=m.Point(b.Cell);var q=m.Point(mark);
        double dx=q.X-a.X,dy=(q.Y-a.Y)*2,len=Math.Max(1,Math.Sqrt(dx*dx+dy*dy));
        double side=b.Kind==6?-1:1;
        if(cast.Index==1)side=-side;
        double desired=b.Kind switch {
            1=>cast.Index switch{0=>.61,1=>-.41,_=>-.93},
            4=>cast.Index switch{0=>-.2,1=>.72,_=>-.44},
            _=>cast.Index switch{0=>.1,1=>-.43,_=>.74}
        };
        if(len>WildReach(b)*WildTileSpan+12)desired=.93;
        double best=-2;int step=-1;
        for(int i=0;i<8;i++){
            int next=m.Step(b.Cell,i);
            if(!m.OpenGround(next)||!BossEdge(b,b.Cell,next)||!BossVisitors(b,b.Cell,next))continue;
            var t=m.Point(next);double x=t.X-a.X,y=2*(t.Y-a.Y),r=Math.Sqrt(x*x+y*y);
            double facing=(x*dx+y*dy)/(len*r),lean=(y*dx-x*dy)/(len*r);
            double score=desired*facing+side*Math.Sqrt(1-desired*desired)*lean;
            if(!m.ClearPatch(next,mark))score-=1;
            if(score>best){best=score;step=next;}
        }
        if(step<0||best<-.15)return false;
        b.Dir=BeastDirection(m,b.Cell,step);b.From=b.Cell;b.Cell=step;b.Stepped=Tick;
        b.NextStep=Tick+WildKinds[b.Kind].Pace+(b.Kind==6?4:0);return true;
    }
    void BossScars(WildBeast b,BeastArt art,ReadOnlySpan<BeastZone> zones){
        var marks=Mountains!.Scars;
        int seq=0;
        foreach(var z in zones){
            double r=art.Move switch{BeastMove.Stone=>28,BeastMove.Cinder=>26+10*b.Cast!.Wave,BeastMove.Bell=>49,
                BeastMove.Miasma=>29,BeastMove.Tusk=>31,BeastMove.Carapace=>36,BeastMove.Fang=>17,_=>18};
            double d=Ram(art.Move)?BossFront(b)+b.Cast!.Drive:art.Move switch{
                BeastMove.Bell=>BossCore(b)*.66,BeastMove.Scythe or BeastMove.Bristle=>z.Radius*.81,_=>0};
            double x=z.X+Math.Cos(z.Angle)*d,y=z.Y+Math.Sin(z.Angle)*d*.5;
            if(!Maps[b.Map].Land(Maps[b.Map].CellAt(x,y))||!GroundClear(b.Map,x,y,x,y))continue;
            if(marks.Count>=64)marks.RemoveAt(0);
            marks.Add(new(Tick,art.Move,x,y,z.Angle,r,(int)(Tick%30031)+b.Id*11+seq++));
        }
    }
    void CircleBoss(Actor p,WildBeast b){
        var m=Maps[b.Map];var at=MotionAt(p);
        int src=ActualCell(p),best=-1;double cost=double.MaxValue;
        for(int i=0;i<8;i++){
            int next=src;
            for(int j=0;j<3;j++){
                next=m.Step(next,i);if(!m.Land(next))break;
                var pt=m.Point(next);
                if(!GroundClear(b.Map,at.X,at.Y,pt.X,pt.Y)||
                   !(b.Mountain?MountainBossPassage(b.Map,at.X,at.Y,pt.X,pt.Y):BossPassage(at.X,at.Y,pt.X,pt.Y)))break;
                bool threatened=false;
                for(int zone=0;zone<ZoneCount(BossArt(b));zone++)
                    if(BossZone(m,b,b.Cast!.Wave,zone).Contains(pt.X,pt.Y))threatened=true;
                if(threatened)continue;
                double score=m.DistanceSquared(src,next)+.1*m.DistanceSquared(next,b.Cell);
                if(score<cost){best=next;cost=score;}
                break;
            }
        }
        if(best>=0)Go(p,Locate(b.Map,best),"侧身避开"+BossArt(b).Name,BeastEscape(p));
    }
    void ImpactActor(WildBeast b,Actor p,WildFighter f,BeastMove move){
        var pt=MotionAt(p);var from=Maps[b.Map].Point(b.Cell);
        double dx=pt.X-from.X,dy=(pt.Y-from.Y)*2,r=Math.Max(1,Math.Sqrt(dx*dx+dy*dy));
        double force=move switch{
            BeastMove.Tusk=>39,BeastMove.Carapace=>31,BeastMove.Fang=>19,BeastMove.Bell=>16,
            BeastMove.Bristle=>13,BeastMove.Scythe=>8,_=>0};
        f.Struck=Tick;f.Impactor=b.Id;f.PushX=dx/r*force;f.PushY=.5*dy/r*force;
    }
}
