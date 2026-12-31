using WenXian.Sim;
using static WenXian.Sim.World;

static class HeartTests
{
    const int W=128,Start=64*W+12,End=Start+100;
    static Region Plain(int seed=418)=>Region.Generate(seed,0,W,W,pixels:Enumerable.Repeat((byte)Ground.Grass,W*W).ToArray());

    public static void Run(Rules rules,Action<bool,string> check,string output){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);

        var w=new World(418,0,rules,maps:[Plain()]);
        var sample=Enumerable.Range(0,400).Select(i=>w.SpawnOnLand()).ToList();
        check(sample.All(a=>a.OriginTrait=="天道诞生"&&a.Values.SequenceEqual(DivineAxes(w.Seed,a.Id,a.Type)))&&
            sample.GroupBy(a=>a.Type).All(g=>g.Select(a=>string.Join(",",a.Values)).Distinct().Count()>1),
            "heavenly placements keep independent variation in the eight axes");
        var p=sample[0];var baseChoices=w.Inclinations(p);
        check(!rules.ById.ContainsKey("nature")&&!System.Text.Json.JsonSerializer.SerializeToElement(p,Rules.Json).TryGetProperty("traits",out _),
            "no extra trait setting or serialized trait list");
        p.InjuryUntil=Year;p.GriefUntil=2*Year;
        check(w.Inclinations(p).Far<baseChoices.Far&&w.Inclinations(p).Sit>baseChoices.Sit,"grief and injury have separate effects");
        p.GriefUntil=p.InjuryUntil=0;
        var originalPace=w.WalkingPace(p);double risk=w.InjuryRisk(p);
        p.Trips=20;p.InjuryUntil=Year;
        check(w.WalkingPace(p)==originalPace&&w.InjuryRisk(p)==risk,
            "travel history and injury no longer add a hidden pace or danger bonus");
        check(risk==w.C("risk"),"no innate multiplier on travel risk");
        foreach(var invalid in new[]{((Origin)99,0),(Origin.Visitor,100),(Origin.Native,100)}){
            p.Origin=invalid.Item1;p.ExtraLife=invalid.Item2;
            try{_=Round(w);throw new Exception("bad origin accepted");}catch(InvalidDataException){check(true,"invalid origin or bonus rejected");}
        }
        var loss=new World(1,0,rules);
        var teacher=loss.SpawnOnLand();var close=loss.SpawnOnLand();var distant=loss.SpawnOnLand();

        loss.Apprentice(teacher,close,true);loss.Apprentice(teacher,distant,true);
        close.Links[teacher.Id].Like=80;
        int before=close.Mood,other=distant.Mood;
        loss.Die(teacher,"寿尽");
        check(before-close.Mood>other-distant.Mood&&close.GriefUntil==distant.GriefUntil&&
            loss.Concerns(close).Any(s=>s.Contains(teacher.Name)),"same teacher, different grief by bond");
        loss=Round(loss);loss.Advance(4*Year);
        check(!loss.Concerns(loss.Get(close.Id)!).Any(s=>s.Contains(teacher.Name))&&loss.Get(close.Id)!.History.Any(h=>h.Type==Deed.Grief),
            "mourning fades without erasing lifetime facts");

        var island=Plain();
        for(int y=0;y<W;y++)island.Cells[y*W+50]=(byte)Ground.Sea;
        island.Cells[Start+1]=(byte)Ground.Peak;
        island.Cells[Start+W+1]=(byte)Ground.Wood;
        var walk=new World(123,0,rules,maps:[island]);
        var a=walk.SpawnAt(0,Start);
        var hash=Storage.Hash(walk);
        check(walk.GuideWalk(a,0,Start+1)!=""&&walk.GuideWalk(a,0,End)!=""&&walk.GuideWalk(a,0,Start+38)!=""&&
            Storage.Hash(walk)==hash,"peak, water and disconnected island reject commands without simulation changes");
        check(walk.GuideWalk(a,0,Start+W+1)==""&&a.Footpath!.SequenceEqual(new[]{Start,Start+W,Start+W+1}),
            "wild walk reaches forest and does not clip a blocked corner");
        walk.Advance(a.Until-walk.Tick);
        check(a.Act==Work.Rejoin&&walk.Maps[0].CellAt(a.X,a.Y)==Start+W+1,"round trip turns at the actual target");
        var saved=Round(walk);
        long remaining=a.Until-walk.Tick;
        walk.Advance(remaining);saved.Advance(remaining);
        check(Storage.Hash(saved)==Storage.Hash(walk)&&!a.Moving&&a.Trips==0&&a.Footpath==null&&walk.Maps[0].CellAt(a.X,a.Y)==Start,
            "return replay and no fictitious trip or injury from a local walk");
        walk=new World(418,0,rules,maps:[Plain()]);
        a=walk.SpawnAt(0,Start);
        int offroad=Start+35*W+16;
        var state=walk.State;
        check(walk.GuideWalk(a,0,offroad)==""&&walk.State==state&&a.Footpath![^1]==offroad&&a.Footpath.All(walk.Maps[0].Land),
            "player can reach off-road cells without consuming a simulation roll");
        walk.Advance(12);
        var brush=new TerrainBrush(walk,0);
        int middle=a.Footpath![a.Footpath.Length/2];
        check(walk.Maps[0].Land(middle)&&brush.Stroke(2*W+3,0,Ground.Wood),
            "brush edits away from the walk leave the path intact");
        walk.Reshape(0,brush.Draft.Cells);
        var copy=Round(walk);var clone=copy.Get(a.Id)!;
        check(walk.MotionAt(a,.45)==copy.MotionAt(clone,.45),"sub-tick position identical after wild route edit and save");
        clone.Footpath![1]=End;
        try{_=Round(copy);throw new Exception("bad trail accepted");}catch(InvalidDataException){check(true,"nonadjacent path rejected");}
        while(a.Moving){
            var pos=walk.MotionAt(a);
            if(!walk.Maps[0].Land(walk.Maps[0].CellAt(pos.X,pos.Y)))throw new Exception("left terrain");
            walk.Advance(1);
        }
        var calm=new Dictionary<string,double>(rules.Default){["risk"]=0,["short"]=0,["long"]=0,["visit"]=0,
            ["farm"]=1,["stroll"]=200,["radius"]=20};
        World OpenCrowd(int seed){
            // A road reconsideration reaches the weighted travel draw before optional field chores.
            var world=new World(seed,0,rules,calm,[Plain(seed)]);
            for(int i=0;i<100;i++){
                var actor=world.SpawnAt(0,(i/10*10+12)*W+i%10*10+12);
                actor.Until=1;actor.ReconsiderRoad=true;
            }
            world.Advance(1);
            return world;
        }
        var crowd=OpenCrowd(418);
        var strolling=crowd.People.Where(p=>p.Act==Work.Stroll).ToList();
        check(strolling.Count>=90&&strolling.Select(p=>p.Footpath![^1]).Distinct().Count()>60&&
            strolling.All(p=>p.Footpath!.All(c=>crowd.Maps[0].Land(c))),"autonomous excursions spread across open terrain");
        calm["stroll"]=0;
        var quiet=OpenCrowd(418);
        check(!quiet.People.Any(p=>p.WalkingOut),"zero stroll weight suppresses autonomous excursions");
        calm["short"]=100;
        var travelers=OpenCrowd(45);
        var routes=travelers.People.Where(p=>p.Mode==Way.Field).Select(p=>p.Footpath!).ToList();
        check(routes.Count>60&&routes.Select(c=>string.Join(",",c)).Distinct().Count()>5&&
            routes.Count(c=>c.Any(cell=>cell/W!=c[0]/W))>routes.Count/2,"distinct field routes on open land");
        copy=Round(travelers);travelers.Advance(Year*4);copy.Advance(Year*4);
        check(Storage.Hash(copy)==Storage.Hash(travelers),"long trails deterministic with warm and rebuilt caches");
        var natural=new World(418,300,rules,maps:Enumerable.Range(0,3).Select(i=>Region.Generate(418,i,128,128)).ToArray(),linkMaps:true);
        var innate=natural.People.ToDictionary(a=>a.Id,a=>a.Origin);
        natural.Advance(Year*36);var replay=Round(natural);
        check(natural.People.Any(p=>p.History.Any(h=>h.Type==Deed.Injured&&h.Other==0))&&natural.People.Any(p=>p.Trips>=4)&&
            natural.People.All(p=>!innate.TryGetValue(p.Id,out var origin)||p.Origin==origin),
            "natural travel and recorded injuries leave origin intact");
        natural.Advance(Year*3);replay.Advance(Year*3);
        check(Storage.Hash(natural)==Storage.Hash(replay),"three-map replay with origins, flying swords and off-road travel");
    }
}
