namespace WenXian.Sim;

public sealed partial class World {
    internal static void TestShoreline(Rules rules,Action<bool,string> check,int runs){
        const int width=96,start=width*48+36;
        World Plain(byte[]? cells=null)=>new(418,0,rules,maps:[Region.Generate(418,0,width,width,
            pixels:cells??Enumerable.Repeat((byte)Ground.Grass,width*width).ToArray())]);
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);

        var road=Plain();var walker=road.SpawnAt(0,start);var m=road.Maps[0];
        check(road.GuideWalk(walker,0,start+6)=="","plan a dry walk with a separate shoulder");
        road.Advance(1);
        var original=road.MotionAt(walker);
        var shoulder=m.Point(start+width);
        var step=walker.Step!;
        step.NextX=shoulder.X;step.NextY=shoulder.Y;
        var flooded=(byte[])m.Cells.Clone();flooded[start+width]=0;
        road.Reshape(0,flooded);
        var held=road.MotionAt(walker,.99);
        check(walker.Moving&&walker.Water==null&&held.X==original.X&&held.Y==original.Y,
            "a flooded shoulder stops the committed sidestep without cancelling the dry route");
        var replay=Round(road);
        road.Advance(100);replay.Advance(100);
        check(Storage.Hash(road)==Storage.Hash(replay),"edited shoreline walk continues identically after reload");

        var chase=Plain();var first=chase.SpawnAt(0,start);var second=chase.SpawnAt(0,start-1);
        var (tx,ty)=chase.Maps[0].Point(start+6);
        var duel=new Duel(0,first.Site,DuelMotive.Wealth,false,first.Id,second.Id,first.Name,second.Name,NoBlow,NoBlow,second.Id,0,"追击") {Next=40,
            Chase=new(0,40,second.X,second.Y,tx,ty,false)};
        chase.Schedule(duel,first,second);
        flooded=(byte[])chase.Maps[0].Cells.Clone();flooded[start+3]=0;
        chase.Reshape(0,flooded);
        check(first.Encounter==null&&second.Encounter==null&&first.Water==null,
            "repainting a chase's route ahead as water stops both participants on dry ground");
        check(Storage.Hash(chase)==Storage.Hash(Round(chase)),"stopped chase saves and reloads");

        var bridge=Plain(flooded);m=bridge.Maps[0];int deck=start+3;
        m.Steps.Add(deck);m.Bridges.Add(deck);m.ResetLand();
        var waiting=bridge.SpawnAt(0,start+2);
        bridge.PlaceAt(waiting,bridge.Locate(0,deck));
        check(waiting.Water==null&&m.LandSegment(waiting.X,waiting.Y,m.Point(start+4).X,m.Point(start+4).Y),
            "a complete bridge supports stationary feet and walkers");
        bridge.RebuildPaths(0);
        check(!m.Land(deck)&&waiting.Water!=null&&!waiting.Moving&&waiting.Step==null,
            "removing bridge support drops a stationary actor into the real swimming state");
        replay=Round(bridge);
        bridge.Advance(20);replay.Advance(20);
        check(waiting.Water==null&&m.Land(bridge.ActualCell(waiting))&&Storage.Hash(bridge)==Storage.Hash(replay),
            "bridge fall swims ashore and replays from a mid-water save");

        var family=Plain();var guardian=family.SpawnAt(0,start,new BirthPlan{Woman=false});
        var mate=family.SpawnAt(0,start+2,new BirthPlan{Woman=true});
        family.Link(guardian,mate);family.Link(mate,guardian);
        family.Advance(1);family.Marry(guardian,mate);family.Marry(mate,guardian);
        family.Advance(1);var ward=family.NewChild(guardian,mate);
        var lake=(byte[])family.Maps[0].Cells.Clone();lake[start]=0;
        family.Reshape(0,lake);
        check(guardian.Water!=null&&ward.Guardian==guardian.Id&&family.ActualCell(ward)==start,
            "a child follows the swimmer when their tile floods");
        family.Die(guardian,"溺亡");
        check(ward.Guardian==0&&ward.Water!=null&&ward.Until==ward.MatureAt,
            "a child who loses their guardian in water starts swimming and keeps their birthday");
        replay=Round(family);
        family.Advance(20);replay.Advance(20);
        check(ward.Water==null&&family.Maps[0].Land(family.ActualCell(ward))&&Storage.Hash(replay)==Storage.Hash(family),
            "the child can save in the water and swim ashore after reload");

        var air=Plain(flooded);var flyer=air.SpawnAt(0,start+2);air.GiveSword(flyer);air.Possess(flyer);
        check(air.ControlFly(0,start+4)=="","manual flight can cross the same cut");
        bool overWater=false;
        for(int i=0;i<flyer.Until;i++)for(int j=0;j<8;j++){
            var foot=air.MotionAt(flyer,i+j/8d);
            if(air.Maps[0].Land(air.Maps[0].CellAt(foot.X,foot.Y)))continue;
            if(!foot.Airborne||foot.Lift<=0)throw new Exception("grounded flight frame above water");
            overWater=true;
        }
        check(overWater,"every water frame of the flight is airborne");

        for(int seed=1;seed<=runs;seed++){
            var map=Region.Generate(seed,0,96+(seed%3)*16,96,sea:15+(seed*11)%70);
            var world=new World(seed,200,rules,maps:[map]);
            AuditShoreline(world,rules,$"seed {seed}",10*Month,check);
        }
    }

    internal static void AuditShoreline(World world,Rules rules,string label,int ticks,Action<bool,string> check){
        int samples=0,airFrames=0,walks=0;
        for(int tick=0;tick<ticks;tick++){
            world.Advance(1);
            foreach(var actor in world.People){
                int area=world.OnMap(actor);
                if(area<0||actor.InMine>=0||actor.InRealm||world.IndoorAt(actor)!=null)continue;
                var escort=actor.Guardian==0?null:world.Get(actor.Guardian);
                var pilot=escort??actor;
                if(pilot.Water!=null||world.FlightFor(pilot)!=null)continue;
                var map=world.Maps[area];
                check(map.Wild,"shoreline uses current terrain");
                if(actor.Moving)walks++;
                if(actor.Step is {} step&&step.Matches(actor,world.Tick)&&!map.LandSegment(step.X,step.Y,step.NextX,step.NextY))
                    throw new Exception($"{label}, tick {world.Tick}, actor {actor.Id}: committed step crosses an obstacle");
                for(int j=0;j<4;j++){
                    var foot=world.MotionAt(actor,j/4d);samples++;
                    if(foot.Airborne){airFrames++;continue;}
                    int cell=map.CellAt(foot.X,foot.Y);
                    if(cell>=0&&map.Cells[cell]!=0||map.Land(cell))continue;
                    throw new Exception($"{label}, tick {world.Tick}+{j}/4, actor {actor.Id}, {actor.Act}/{actor.Mode}: ground foot at {cell}, {foot}");
                }
            }
        }
        check(walks>0,$"{label}: {samples:N0} ground/air samples, {walks:N0} moving ticks, {airFrames:N0} flight samples");
        var replay=Storage.Decode(Storage.Encode(world),rules);
        world.Advance(Month);replay.Advance(Month);
        check(Storage.Hash(replay)==Storage.Hash(world),$"{label}: walking resumes deterministically after save");
    }
}
