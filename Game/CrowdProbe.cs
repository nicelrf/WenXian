using Godot;
using WenXian.Sim;
using V=Godot.Vector2;

namespace WenXian.Game;

// Controlled load, not a head count of offscreen actors. Exercise the ordinary
// World.Advance, GatherPeople, depth sort, terrain, HUD and skinning.
public partial class Main {
    int crowdStage,drawNumber,elapsedSeconds;
    ulong sampled,peakBytes;
    bool useMapRate;
    int expectedWeapons;
    bool inspectArms;
    long previousProbeTick,slowFrom,slowTo;
    double slowFrame;
    readonly List<string> crowdReport=["speed,seconds,frames,fps,p50_ms,p95_ms,p99_ms,max_ms,sim_ticks,unique_drawn,markers,mesh_triangles,viewport_primitives,peak_working_MiB"];
    readonly List<(Actor a,Actor b,double x,double y)> practicePairs=[];
    readonly List<string> probeMonths=["tick,frame_ms"];
    long countRounds,countBouts;
    int peakCasts,minimumCasts;
    string loadMode="walk";
    void PairUp(Actor a,Actor b,double x,double y){
        // For a sustained load repeat completed spars with the same weapons
        // and positions. Keep the real casting, movement, hit and miss rules.
        a.DuelReady=b.DuelReady=0;a.Act=b.Act=Work.Rest;
        a.X=x-18;b.X=x+18;a.Y=b.Y=y;
        if(world.Challenge(a,b,DuelMotive.Spar)?.Live==null)
            throw new Exception($"spar {a.Id} {world.DuelBlock(a,b,DuelMotive.Spar)}");
    }
    void CrowdFightSteps(int n){
        try{
            for(int k=0;k<n;k++){
                world.Advance(1);
                if(world.ActiveDuels.Count==practicePairs.Count)continue;
                foreach(var pair in practicePairs)
                    if(pair.a.Encounter==null)PairUp(pair.a,pair.b,pair.x,pair.y);
            }
        }catch(Exception e){GD.PrintErr("CROWD SPAR FAILED ",e);running=false;GetTree().Quit(2);}
    }
    void MakeSpar(Region map,int i){
        int col=i%100,row=i/100;
        double x=(col-49.5)*11.25/zoom,y=((row-24.5)*11+22)/zoom;
        var cell=map.CellAt(x,y);
        Actor Fighter(int style){
            var p=world.SpawnAt(0,cell);
            world.PlanPath(p,style==Armory.Staff?Discipline.Spirit:Discipline.Body);world.Promote(p,true);
            p.Act=Work.Rest;p.Until=World.Year;
            p.Bag.Papers.Clear();p.Bag.Gear.Clear();
            if(!world.AcquireWear(p,PracticeWeapon(style,0,Affinity.Attack),true))
                throw new Exception($"no weapon on {p.Id}");
            return p;
        }
        var a=Fighter(i%9);var b=Fighter((i/9+3)%9);
        practicePairs.Add((a,b,x,y));PairUp(a,b,x,y);
    }
    void FlyLane(Actor a,Region map,int i){
        var way=(i%3) switch{0=>Way.Sword,1=>Way.Boat,_=>Way.Escape};
        if(way==Way.Sword)world.GiveSword(a);
        if(way==Way.Boat)world.GiveBoat(a);
        if(way==Way.Escape)a.Rank=2;
        int start=map.CellAt(a.X,a.Y),end=map.CellAt(a.ToX,a.ToY);
        if(start==end)throw new Exception("empty flight");
        var from=map.Point(start);var to=map.Point(end);
        a.X=a.FromX=from.X;a.Y=a.FromY=from.Y;a.ToX=to.X;a.ToY=to.Y;
        a.Since=-800-i%241;a.Mode=way;a.AirStep=0;a.AirRatio=1;a.Footpath=[start,end];
        world.BindRoute(a,new Trail(a.Site,a.Target,way,a.Footpath,map.Width,0,1));
    }
    long Rounds()=>world.DuelRounds+world.ActiveDuels.Sum(d=>(long)d.Rounds.Count);
    void LoadCrowd(){
        var map=Region.Generate(418,0,160,160,pixels:Enumerable.Repeat((byte)Ground.Grass,160*160).ToArray());
        world=new World(418,0,rules,maps:[map]);
        EnterWorld();camera=V.Zero;zoom=.52f;labels=false;toastLife=0;pointer=new(1379,40);
        loadMode=command=="crowd-fight"?"fight":command=="crowd-air"?"air":"walk";
        inspectArms=loadMode is "air" or "fight"&&OS.GetCmdlineUserArgs().Contains("--armed");
        expectedWeapons=0;
        if(loadMode=="walk")zoom=.40f; // Full standing depth is 15 px. Leave turning room between lanes.
        Outing? company=null;
        if(loadMode=="fight")for(int i=0;i<5000;i++)MakeSpar(map,i);
        else for(int i=0;i<10000;i++){
            int col=i%125,row=i/125;
            double x=loadMode=="walk"?(col-62)*24+(row%2)*6:((col-62)*10.42+(row%2)*4)/zoom;
            double y=loadMode=="walk"?(row-39.5)*22+22:((row-39.5)*7.76+30)/zoom;
            var a=world.SpawnAt(0,map.CellAt(x,y));
            if(inspectArms){
                int style=i%Armory.WeaponCount;
                world.PlanPath(a,style==Armory.Staff?Discipline.Spirit:Discipline.Body);
                world.Promote(a,true);
                var gear=Armory.Weapon(1,style,(Affinity)(i/Armory.WeaponCount%4));
                if(!world.AcquireWear(a,gear,true)||a.Wearing(BodySlot.Weapon)?.Info!=gear)
                    throw new Exception($"missing weapon on pilot {a.Id}");
            }
            double angle=row*Math.Tau/80+col*.006;
            a.Act=Work.Away;a.Since=0;a.Until=2400;
            a.X=a.FromX=x;a.Y=a.FromY=y;
            a.ToX=x+179*Math.Sin(angle);a.ToY=y-89.5*Math.Cos(angle);
            a.Target=world.Locate(0,map.CellAt(a.ToX,a.ToY));
            if(loadMode=="air")FlyLane(a,map,i);
            if(command is "crowd-ramble" or "ramble-10000" or "ramble-switch"){
                // Synthetic long leg. Preserve the real traffic solver, poses,
                // depth sorting and clock while all 2,000 parties are walking.
                if(i%5==0){
                    company=new Outing{Leader=a.Id,Kind=OutingKind.Ramble,Origin=a.Site,
                        Stage=OutingStage.Walk,Stop=1,Deadline=3000,GraceLimit=3000};
                    company.Route.Add(world.Locate(0,map.CellAt(x+234,y)));
                    world.Outings.Add(company);
                }
                a.Party=company!;company!.Members.Add(a.Id);
                a.Act=i%5==0?Work.Invite:Work.Keep;a.Target=company.Target;
                a.ToX=x+186;a.ToY=y;
                a.Mode=Way.Field;
                a.Leg=new FootLeg(Gait.Stroll,186/Math.Sqrt(2048),0,0,100,1,0,0);
            }
        }
    }
    void Crowd3DTest(){
        try{
            ulong now=Time.GetTicksUsec();
            if(crowdStage==0){
                useMapRate=OS.GetCmdlineUserArgs().Contains("--cadence");
                Engine.MaxFps=useMapRate?(int)ProjectSettings.GetSetting("application/run/max_fps"):0;
                if(!useMapRate)DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                elapsedSeconds=OS.GetCmdlineUserArgs().Contains("--brief")?3:OS.GetCmdlineUserArgs().Contains("--eight")?8:15;
                LoadCrowd();
                if(inspectArms){
                    foreach(var actor in world.People){
                        var weapon=actor.Wearing(BodySlot.Weapon)??throw new Exception($"unarmed actor {actor.Id}");
                        expectedWeapons+=weapon.Info.Style==Armory.Gloves?2:1;
                    }
                    GD.Print($"EQUIPMENT {world.People.Count} armed, expected {expectedWeapons} meshes");
                }
                Speed(1);crowdStage=1;sampled=0;frames=0;
                GD.Print("CROWD 10000 real actors, ",command,", ",GetWindow().Size,", zoom ",zoom,", normal world clock, ",
                    useMapRate?"map cadence":"force redraw",", cap ",Engine.MaxFps,", vsync ",DisplayServer.WindowGetVsyncMode());
                QueueRedraw();return;
            }
            if(drawNumber==sceneFrame){
                // In regular play the map draws less often than _Process runs.
                if(useMapRate)return;
                throw new Exception("no redraw");
            }
            drawNumber=sceneFrame;
            if(lifeVisible||lifeCount!=0)throw new Exception("unexpected decorations at 10000");
            if(rendered.Count!=10000||batch.PeopleSubmitted!=10000+Sky.PackSubmissions||Sky.CrowdCount+Sky.DetailCount!=10000||
               rendered.Exists(p=>p.tiny||p.v.X<0||p.v.Y<0||p.v.X>=1440||p.v.Y>=900))
                throw new Exception($"drew {rendered.Count}, submitted {batch.PeopleSubmitted}, 3D {Sky.CrowdCount}+{Sky.DetailCount} tick {world.Tick} offscreen {rendered.Find(p=>p.tiny||p.v.X<0||p.v.Y<0||p.v.X>=1440||p.v.Y>=900)}");
            if(loadMode=="air"&&agents.Exists(p=>!p.flying))throw new Exception("grounded pilot");
            if(inspectArms&&Sky.Attachments!=expectedWeapons)
                throw new Exception($"weapon attachments {Sky.Attachments}, expected {expectedWeapons}, tick {world.Tick}");
            if(loadMode=="fight"){
                if(world.ActiveDuels.Count!=5000||formation.Count!=10000)
                    throw new Exception("incomplete battle");
                foreach(var (foot,id,_) in rendered)
                    if(!formation.TryGetValue(id,out var post)||post.Foot.DistanceSquaredTo(foot)>.001f)
                        throw new Exception($"fighter {id} drifted off the collision path");
                int casts=0;
                foreach(var duel in world.ActiveDuels){
                    if(duel.Live==null||duel.Chase!=null)throw new Exception("not a live fight");
                    if(duel.Live.A.Cast!=null)casts++;
                    if(duel.Live.B.Cast!=null)casts++;
                }
                if(frames>=35){peakCasts=Math.Max(peakCasts,casts);minimumCasts=Math.Min(minimumCasts,casts);}
                // The equipment capture checks actual casts and summoned companions.
                // The normal timed performance trial is separate and runs unchanged.
                if(inspectArms&&world.Tick>=6&&Sky.PackSubmissions>0&&casts>0){
                    if(rendered.Select(p=>p.id).Distinct().Count()!=10000)throw new Exception("duplicate fighters");
                    Snapshot("fight-armed");
                    GD.Print($"ARMED FIGHT COMPLETE tick {world.Tick}, 5000 pairs, 10000 fighters, {casts} casts, {Sky.Attachments} weapons, {Sky.PackDraws} companions, {Sky.PackSubmissions} opaque");
                    running=false;GetTree().Quit();return;
                }
                if(inspectArms&&world.Tick>30)throw new Exception("no simultaneous casts and companions");
            }
            if(++frames==10){
                Snapshot(loadMode+"-"+speed);
                GD.Print($"VISIBLE {rendered.Count}, {Sky.CrowdCount} instanced, triangles {Sky.Triangles}, submitted primitives {Sky.GroupPrimitives}, companions {Sky.PackDraws}, opaque {Sky.PackSubmissions}, attachments {Sky.Attachments}");
            }
            if(frames>=35){
                if(sampled==0){
                    lastFrame=sampled=now;simStart=previousProbeTick=world.Tick;intervals.Clear();peakBytes=0;slowFrame=0;
                    peakCasts=0;minimumCasts=10000;countRounds=Rounds();countBouts=world.Spars;probeMonths.RemoveRange(1,probeMonths.Count-1);
                }else{
                    double ms=(now-lastFrame)/1000d;
                    if(previousProbeTick/World.Month!=world.Tick/World.Month)
                        probeMonths.Add(FormattableString.Invariant($"{world.Tick/World.Month*World.Month},{ms:F3}"));
                    if(ms>slowFrame){slowFrame=ms;slowFrom=previousProbeTick;slowTo=world.Tick;}
                    intervals.Add(ms);lastFrame=now;previousProbeTick=world.Tick;
                    if(frames%10==0)peakBytes=Math.Max(peakBytes,(ulong)System.Environment.WorkingSet);
                }
                double seconds=(now-sampled)*.000001;
                if(seconds>=elapsedSeconds){
                    int unique=rendered.Select(p=>p.id).Distinct().Count();
                    if(unique!=10000||world.Tick<=simStart)throw new Exception("lost people or simulation");
                    if(loadMode=="fight"){
                        long strikes=Rounds()-countRounds;
                        if(strikes==0||world.People.Any(a=>a.Encounter?.Live==null))throw new Exception("no battle");
                        GD.Print($"FIGHTS 5000 active pairs, {strikes} resolved attacks, {world.Spars-countBouts} concluded spars, {minimumCasts}..{peakCasts} active casts");
                    }else if(world.People.Count(a=>a.Moving)!=10000)throw new Exception("lost moving actors");
                    if(loadMode=="air"){
                        if(world.People.Any(a=>!world.MotionAt(a).Airborne))throw new Exception("lost pilots");
                        GD.Print("AIRBORNE ",string.Join(" ",world.People.GroupBy(p=>p.Mode).Select(g=>g.Key+" "+g.Count())));
                    }
                    File.WriteAllLines(System.IO.Path.Combine(capture,$"months-{speed}.csv"),probeMonths);
                    int n=intervals.Count;
                    File.WriteAllLines(System.IO.Path.Combine(capture,$"times-{speed}.csv"),intervals.Select(t=>t.ToString("F3")));
                    intervals.Sort();
                    var entry=FormattableString.Invariant($"{speed},{seconds:F3},{n},{n/seconds:F2},{intervals[n/2]:F3},{intervals[n*95/100]:F3},{intervals[n*99/100]:F3},{intervals[^1]:F3},{world.Tick-simStart},{unique},0,{Sky.Triangles},{Sky.GroupPrimitives},{peakBytes>>20}");
                    GD.Print(entry);crowdReport.Add(entry);
                    GD.Print("Slowest map frame, world tick ",slowFrom," to ",slowTo);
                    File.WriteAllLines(System.IO.Path.Combine(capture,"results.csv"),crowdReport);
                    if(++crowdStage==3){
                        GD.Print("CROWD 3D COMPLETE");running=false;GetTree().Quit();return;
                    }
                    Speed(5);frames=0;sampled=0;
                }
            }
            if(!useMapRate)QueueRedraw();
        }catch(Exception e){GD.PrintErr("CROWD 3D FAILED ",e);running=false;GetTree().Quit(2);}
    }
}
