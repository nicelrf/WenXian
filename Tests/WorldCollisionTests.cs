using WenXian.Sim;
using static WenXian.Sim.World;

internal static class WorldCollisionTests {
    const int Width=96,Mid=48*Width+48;
    internal static World Field(Rules rules,Ground ground=Ground.Grass){
        var land=Enumerable.Repeat((byte)Ground.Grass,Width*Width).ToArray();
        land[Mid]=(byte)ground;
        var m=Region.Generate(315,0,Width,Width,pixels:land);
        var w=new World(312,0,rules,new(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,
            ["risk"]=0,["buildMonths"]=1,["evadeWill"]=0
        },[m]);
        w.LastNaturalRealm=0;
        // Leave just the chosen obstacle in the firing lane. Suppression
        // is persisted and obeyed by both the tree layout and the simulation.
        for(int u=-10;u<=10;u++)for(int v=-10;v<=10;v++)
            if((u,v)!=(0,0)||ground!=Ground.Wood)m.SuppressedTrees.Add(Mid+u*Width+v);
        return w;
    }
    static Actor Visitor(World w,int k){
        var p=w.SpawnAt(0,k,new BirthPlan{Roots=1});
        p.Until=Year;w.SetConsignment(p,false);
        return p;
    }
    static double Arrow(World w,double ax,double ay,double bx,double by){
        var cast=new SkillCast{Kind=CastKind.Bolt,PrevX=ax,PrevY=ay,X=bx,Y=by};
        return w.WallHit(w.Locate(0,Mid+6),cast);
    }
    static void Walk(World w,Rules rules,Action<bool,string> check,int start,int end,string obstacle){
        var p=Visitor(w,start);var a=w.Where(p);var goal=w.Locate(0,end);
        var b=w.Maps[0].Point(end);
        check(!w.GroundClear(0,a.X,a.Y,b.X,b.Y)&&w.Send(p,goal,true)&&p.Moving,
            obstacle+" blocks the straight route but allows a detour");
        var last=w.MotionAt(p);
        bool clear=true;int moving=0;
        World? other=null;
        long duration=p.Until-w.Tick;
        for(int step=0;step<=duration;step++){
            if(step==5)other=Storage.Decode(Storage.Encode(w),rules);
            int count=p.Moving?3:1;
            for(int sub=0;sub<count;sub++){
                var at=w.MotionAt(p,sub/3d);
                clear&=!at.Airborne&&w.GroundClear(0,last.X,last.Y,at.X,at.Y);
                if(at.X!=last.X||at.Y!=last.Y)moving++;
                last=at;
            }
            if(!p.Moving)break;
            w.Advance(1);other?.Advance(1);
        }
        check(clear&&!p.Moving&&p.Site==goal&&moving>25&&last.X==b.X&&last.Y==b.Y,
            obstacle+" detour reaches the requested cell on foot");
        check(other!=null&&Storage.Hash(w)==Storage.Hash(other),obstacle+" detour survives a mid-route save");
    }
    // Inject a single bolt already in flight into an ordinary live duel.
    // Hold both bodies for one tick so the measured impact is reproducible.
    static void Shoot(World w,Action<bool,string> check,double x,double y,double expected,string label,bool presses=false){
        var a=Visitor(w,Mid+5);var b=Visitor(w,Mid+5);
        var duel=w.Challenge(a,b,DuelMotive.Spar)??throw new Exception(w.DuelBlock(a,b,DuelMotive.Spar));
        var live=duel.Live!;
        void Stand(CombatBody body,double px){
            body.X=body.PrevX=body.HomeX=px;body.Y=body.PrevY=body.HomeY=y;
            body.Ready=w.Tick+5;body.PushUntil=w.Tick+2;
        }
        Stand(live.A,x-94);Stand(live.B,x+78);
        var shot=live.A.Cast=new SkillCast{
            Kind=CastKind.Bolt,Blow=new("试射长弓","",0,false),AimedAt=b.Id,Power=15,Radius=7,Presses=presses,
            FromX=x-94,FromY=y,X=x-94,Y=y,AimX=x+94,AimY=y,Release=w.Tick,End=w.Tick+1
        };
        if(presses)check(w.DodgeBlock(b)=="","树后目标不受隔障压制");
        w.Advance(1);
        var result=duel.Rounds.Single();
        bool stopped=double.IsFinite(expected);
        check(shot.Resolved==w.Tick&&result.Miss==stopped&&!result.Dodged&&
            (stopped?result.Attack.Loss==0&&Math.Abs(result.ImpactX-expected)<1e-5:result.Attack.Loss>0),
            label+" resolves at the first actual impact");
    }

    public static void Run(Rules rules,Action<bool,string> check,string output){
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        static bool Near(double a,double b)=>Math.Abs(a-b)<1e-7;
        var grove=Field(rules,Ground.Wood);
        check(grove.Trees(0).TryGet(Mid,out var root)&&!root.Garden,"a lone natural trunk appears on forest terrain");
        double x=root.X,y=root.Y,r=Math.Min(4.7,root.Scale*2.8);
        check(!grove.GroundClear(0,x,y,x,y)&&grove.HouseClear(0,x-22,y,x+22,y)&&
            !grove.GroundClear(0,x-22,y,x+22,y)&&!grove.GroundClear(0,x+22,y,x-22,y),
            "a trunk blocks movement in both directions independently of houses");
        check(!grove.GroundClear(0,x-50,y+(r+2.99)/2,x+50,y+(r+2.99)/2)&&
            grove.GroundClear(0,x-50,y+(r+3.01)/2,x+50,y+(r+3.01)/2),
            "walking leaves three units of clearance at a trunk");
        double line=(200-r)/400;
        check(Near(Arrow(grove,x-200,y,x+200,y),line)&&Near(Arrow(grove,x+200,y,x-200,y),line)&&
            Near(Arrow(grove,x,y-100,x,y+100),line)&&Arrow(grove,x,y,x,y)==0,
            "a fast bolt hits the trunk even if neither endpoint is inside");
        double thin=r-.001;
        check(Near(Arrow(grove,x-200,y+thin/2,x+200,y+thin/2),(200-Math.Sqrt(r*r-thin*thin))/400)&&
            double.IsPositiveInfinity(Arrow(grove,x-200,y+(r+.001)/2,x+200,y+(r+.001)/2)),
            "a grazing bolt distinguishes a thin chord from a near miss");
        Shoot(Copy(grove),check,x,y,x-r,"a tree in front of the defender");
        Shoot(Copy(grove),check,x,y,x-r,"境界压制仍由树干挡住",true);
        Shoot(Copy(grove),check,x,y+12,double.PositiveInfinity,"a clear parallel arrow");
        var m=grove.Maps[0];
        var (from,to)=Lane();
        (int start,int end) Lane(){
            for(int u=-5;u<=5;u++)for(int v=-5;v<=5;v++){
                int start=Mid+u*Width+v,end=Mid-(u-1)*Width-v;
                var a=m.Point(start);var b=m.Point(end);
                if(Math.Abs(a.X-b.X)<140)continue;
                var entry=Arrow(grove,a.X,a.Y,b.X,b.Y);
                if(entry>.2&&entry<.8)return (start,end);
            }
            throw new Exception("no lane through this trunk");
        }
        Walk(Copy(grove),rules,check,from,to,"tree");
        var edited=(byte[])m.Cells.Clone();edited[Mid]=0;
        grove.Reshape(0,edited);
        check(!grove.Trees(0).TryGet(Mid,out _)&&grove.GroundClear(0,x-20,y,x+20,y)&&
            double.IsPositiveInfinity(Arrow(Copy(grove),x-20,y,x+20,y)),"removed woodland does not keep a ghost trunk");
        var mountain=Field(rules,Ground.Peak);
        var point=mountain.Maps[0].Point(Mid);
        x=point.X;y=point.Y;
        check(!mountain.GroundClear(0,x-180,y,x+180,y)&&Near(Arrow(mountain,x-180,y,x+180,y),148d/360)&&
            Near(Arrow(mountain,x,y+90,x,y-90),74d/180),"both axes hit the solid mountain diamond");
        check(Near(Arrow(mountain,x-80,y+15.999,x+80,y+15.999),79.998/160)&&
            double.IsPositiveInfinity(Arrow(mountain,x-80,y+16.001,x+80,y+16.001)),
            "a high speed arrow clips a mountain corner only on its inside");
        Shoot(Copy(mountain),check,x,y,x-32,"a mountain between the two fighters");
        int west=Mid+4*(Width-1),east=Mid-4*(Width-1);
        Walk(Copy(mountain),rules,check,west,east,"mountain");
        mountain.Maps[0].Steps.Add(Mid);
        check(mountain.GroundClear(0,x-90,y,x+90,y)&&double.IsPositiveInfinity(Arrow(mountain,x-90,y,x+90,y)),
            "a carved mountain passage is open");
        mountain.Maps[0].Steps.Remove(Mid);
        check(!mountain.GroundClear(0,x-90,y,x+90,y),"closing a pass restores the mountain obstacle");

        var cave=Field(rules);var owner=Visitor(cave,Mid);
        cave.PlanPath(owner,Discipline.Body);cave.Promote(owner,true);owner.Stones=2000;
        check(cave.BuildCave(owner),"a cultivator starts a real retreat");
        cave.Advance(Month);
        for(int level=1;level<=4;level++){
            if(level>1)check(cave.Upgrade(owner),"the retreat reaches level "+level);
            var wall=CaveBase(level,x,y);
            var again=Copy(cave);
            check(cave.Caves[owner.Site].Level==level&&cave.OtherStructures(0).Single().X==wall.X&&
                !cave.GroundClear(0,wall.X-76,wall.Y,wall.X+76,wall.Y)&&
                !again.GroundClear(0,wall.X,wall.Y,wall.X,wall.Y)&&again.GroundClear(0,x,y,x,y),
                "level "+level+" walls are solid and the cave entrance stays open on reload");
        }
        Walk(Copy(cave),rules,check,west-(Width+1),east-(Width+1),"level four cave");
        var stone=CaveBase(4,x,y);
        double first=stone.Entry(stone.X-94,stone.Y,stone.X+94,stone.Y,0);
        Shoot(Copy(cave),check,stone.X,stone.Y,stone.X-94+188*first,"the cave wall");
        var school=Field(rules);var founder=Visitor(school,Mid);
        school.PlanPath(founder,Discipline.Body);school.Promote(founder,true);founder.Stones=2000;
        check(school.FoundSect(founder),"a court is built for the hall test");
        var court=school.Leads(founder)!;
        var hall=new HouseBase(court.Appearance,court.Buildings.Single(b=>b.Kind==Hall.Main),x,y);
        double front=hall.Entry(hall.X-94,hall.Y,hall.X+94,hall.Y,0);
        check(front>0&&front<.5&&Near(Arrow(school,hall.X-94,hall.Y,hall.X+94,hall.Y),front),
            "a bolt hits the near wall of a hall");
        Shoot(school,check,hall.X,hall.Y,hall.X-94+188*front,"the hall wall");
    }
}
