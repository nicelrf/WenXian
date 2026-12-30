namespace WenXian.Sim;

// One immutable bearing per cast. The same area is consumed by the map and
// combat. Geometry is measured on the ground (the map projects Y at half scale).
public enum BeastMove { Tusk, Bristle, Cinder, Stone, Bell, Carapace, Fang, Scythe, Miasma }
public sealed record BeastArt(BeastMove Move,string Name,string Hint,int Wind,int Clip,double Force,int Waves=1,int Interval=0);
public sealed class BeastCast {
    public int Index,Wave,Origin,Focus;
    public long Impact=-100;
    public double Drive;
    public bool Flanked;
}
public enum BeastShape { Lane, Sector, Circle, Ring }
public readonly record struct BeastZone(BeastShape Shape,double X,double Y,double Angle,double Radius,double Inner=0,double Width=0){
    public bool Contains(double x,double y){
        double dx=x-X,dy=2*(y-Y),d2=dx*dx+dy*dy;
        double u=Math.Cos(Angle),v=Math.Sin(Angle);
        if(Shape==BeastShape.Lane)
            return dx*u+dy*v>=0&&dx*u+dy*v<=Radius&&Math.Abs(dx*v-dy*u)<=Width;
        if(d2>Radius*Radius||d2<Inner*Inner)return false;
        return Shape!=BeastShape.Sector||dx*u+dy*v>=Math.Sqrt(d2)*Math.Cos(Width);
    }
}
public sealed partial class World {
    // Total damage per three techniques, including every wave, equals three
    // unarmed early Golden Core hits. Mitigation is resolved per connection.
    static readonly BeastArt[] tuskArts=[
        new(BeastMove.Tusk,"贯山牙","沿直线突进，向两侧闪开",12,9,1.10),
        new(BeastMove.Bristle,"燎鬃扫","横扫耗体力，闪身避锋",10,10,.70),
        new(BeastMove.Cinder,"裂烬踏","落点连震两次，离开火圈",15,11,.60,2,9)
    ],scaleArts=[
        new(BeastMove.Stone,"碎岩锥","三处落石，向外退开",15,9,.90),
        new(BeastMove.Bell,"回山钟","环震，贴近甲壳或退出外圈",14,10,1.15),
        new(BeastMove.Carapace,"伏甲震","侧肩冲撞，蓄势减伤一半",10,11,.95)
    ],fangArts=[
        new(BeastMove.Fang,"夺灵吻","直刺吸灵，侧移避开毒牙",11,11,1.00),
        new(BeastMove.Scythe,"赤冠镰","左右连扫，离开交叠处",11,12,.40,2,8),
        new(BeastMove.Miasma,"白鳞瘴","毒瘴三涌，闪身后走出毒圈",14,13,.40,3,8)
    ];
    public static ReadOnlySpan<BeastArt> BossArts(int kind)=>kind switch{1=>tuskArts,4=>scaleArts,6=>fangArts,_=>[]};
    public static BeastArt BossArt(WildBeast b)=>BossArts(b.Kind)[b.Cast?.Index??0];
    public int BossWind(BeastArt art,int wave=0)=>Math.Max(4,(wave==0?art.Wind:art.Interval)*I("wildsWarning")/100);
    [System.Text.Json.Serialization.JsonIgnore] public double BossVitality=>stageStats[2,2].Health*4;
    [System.Text.Json.Serialization.JsonIgnore] public double BossPower=>stageStats[2,0].Damage;
    public static int ZoneCount(BeastArt art)=>art.Move==BeastMove.Stone?3:1;
    public static BeastZone BossZone(Region m,WildBeast b,int wave,int zone=0){
        var cast=b.Cast!;var a=m.Point(cast.Origin);var t=m.Point(cast.Focus);
        double dx=t.X-a.X,dy=2*(t.Y-a.Y),angle=Math.Atan2(dy,dx);
        double span=WildTileSpan,range=Math.Max(Math.Sqrt(dx*dx+dy*dy),WildReach(b)*span),shell=BossCore(b);
        double side=(zone-1)*2.8*span;
        return BossArt(b).Move switch{
            BeastMove.Tusk=>new(BeastShape.Lane,a.X,a.Y,angle,Math.Sqrt(dx*dx+dy*dy)+14,0,.66*span),
            BeastMove.Bristle=>new(BeastShape.Sector,a.X,a.Y,angle,range+span,0,Math.PI*.41),
            BeastMove.Cinder=>new(BeastShape.Circle,t.X,t.Y,angle,(.85+.28*wave)*span),
            BeastMove.Stone=>new(BeastShape.Circle,t.X-Math.Sin(angle)*side,t.Y+.5*Math.Cos(angle)*side,angle,.81*span),
            BeastMove.Bell=>new(BeastShape.Ring,a.X,a.Y,angle,range+2.4*span,shell+.88*span),
            BeastMove.Carapace=>new(BeastShape.Lane,a.X,a.Y,angle,Math.Sqrt(dx*dx+dy*dy)+14,0,.86*span),
            BeastMove.Fang=>new(BeastShape.Lane,a.X,a.Y,angle,Math.Sqrt(dx*dx+dy*dy)+14,0,.58*span),
            BeastMove.Scythe=>new(BeastShape.Sector,a.X,a.Y,angle+(wave==0?-.64:.64),range+span,0,.78),
            BeastMove.Miasma=>new(BeastShape.Circle,t.X,t.Y,angle,1.16*span),
            _=>throw new InvalidOperationException()
        };
    }
    void StartBossCast(WildBeast b,int mark){
        b.Cast=new(){Index=((b.Cast?.Index??-1)+1)%BossArts(b.Kind).Length,Origin=b.Cell,Focus=mark};
        b.Charge=Tick;b.Strike=Tick+BossWind(BossArt(b));b.Aim=mark;PrepareDrive(b);
    }
    bool ValidBossCast(WildBeast b,Region m){
        if(b.Cast is not {} cast)return !b.Boss||b.Strike==0;
        if(!b.Boss||!double.IsFinite(cast.Drive)||cast.Drive is <0 or >180||(uint)cast.Index>=BossArts(b.Kind).Length||(uint)cast.Wave>=BossArt(b).Waves||
           !m.Land(cast.Origin)||!m.Land(cast.Focus)||cast.Impact>Tick||cast.Impact<0&&cast.Impact!=-100)return false;
        if(b.Strike==0)return true;
        return b.Dead<0&&b.Aim==cast.Focus&&b.Cell==cast.Origin&&b.Charge>=0&&
               m.DistanceSquared(b.Cell,b.Aim)<=WildReach(b)*WildReach(b)&&
               (cast.Wave==0?cast.Impact==-100:cast.Impact==b.Charge);
    }
    bool UnderBossArt(WildBeast b,Actor p){
        if(!WildExposed(p,b.Map))return false;
        var at=MotionAt(p);
        for(int i=0;i<ZoneCount(BossArt(b));i++)
            if(BossZone(Maps[b.Map],b,b.Cast!.Wave,i).Contains(at.X,at.Y))return WildLine(b,p);
        return false;
    }
    void BossHit(WildBeast b){
        var m=Maps[b.Map];var cast=b.Cast!;var art=BossArt(b);
        int target=b.Target;
        cast.Impact=Tick;
        // Death or escape may remove a visitor during resolution. Always
        // resolve this wave once per exposed actor, independent of save order.
        Span<BeastZone> zones=stackalloc BeastZone[ZoneCount(art)];
        for(int i=0;i<zones.Length;i++)zones[i]=BossZone(m,b,cast.Wave,i);
        if(!b.Mountain)BossScars(b,art,zones);
        foreach(int id in BossAudience(b).Order().ToArray()){
            if(Get(id) is not {} p||!WildExposed(p,b.Map))continue;
            var at=MotionAt(p);
            bool hit=false;
            foreach(var z in zones)if(z.Contains(at.X,at.Y)){hit=true;break;}
            if(!hit||!WildLine(b,p)||Ram(art.Move)&&!TouchingRam(b,p,zones[0]))continue;
            var f=WildBody(p);
            if(Tick<f.Evade)continue;
            double raw=BeastForce(b)*art.Force*C("wildsHarm")/100;
            double blow=KitGuard(p,raw,true,false,out bool escaped).Remaining;
            if(escaped){
                if(id==target){DropTarget(b);b.NextStep=Tick+Month;}
                continue;
            }
            SchoolGuard(p,ref blow);
            if(raw>0)WearOnHit(p);
            if(blow<=0)continue;
            if(art.Move==BeastMove.Fang)p.Spirit=Math.Max(0,p.Spirit-Stats(p).Spirit*.08);
            if(art.Move==BeastMove.Bristle)p.Fatigue=Math.Min(1,p.Fatigue+.12);
            ImpactActor(b,p,f,art.Move);
            WildInjury(b,p,f,art.Name,blow*C("duelForce")/Stats(p).Health);
        }
        if(b.Target==0)return;
        if(Get(target) is not {} foe||!WildExposed(foe,b.Map)){DropTarget(b);return;}
        if(cast.Wave+1<art.Waves){
            cast.Wave++;b.Charge=Tick;b.Strike=Tick+BossWind(art,cast.Wave);return;
        }
        b.Strike=0;b.Aim=-1;b.NextStep=Tick+5;
        b.NextAttack=Tick+Math.Max(5,I("roundTicks")-6);

    }
}
