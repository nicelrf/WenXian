using WenXian.Sim;
using static WenXian.Sim.World;

static class CompoundTests {
    public static void Run(Rules rules,Action<bool,string> check){
        // Exercise the current court construction schedule, including its builder,
        // fees, on-foot travel, plot clearances and deterministic continuation.
        ConstructionTests.Run(rules,check,1);
        const int side=128;
        var map=Region.Generate(418,0,side,side,pixels:Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray());
        World New(int seed)=>new(seed,0,rules,new(rules.Default){
            ["buildMonths"]=1,["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["craftBase"]=100,
            ["insight"]=0,["stipend"]=0,["artisanRate"]=0,["pillPrice"]=1000000
        },maps:[map]);
        Actor Founder(World world,int cell){
            var p=world.SpawnAt(0,cell,new BirthPlan{Roots=1});
            world.Promote(p,true);p.Stones=12000;p.Until=Year*10;
            if(!world.FoundSect(p))throw new Exception("cannot found court on open grass");
            return p;
        }
        World Round(World x)=>Storage.Decode(Storage.Encode(x),rules);
        bool Rejected(World x){
            try{Round(x);return false;}catch(InvalidDataException){return true;}
        }
        var left=new Building(Hall.Dorm,1,4,9);
        var middle=new Building(Hall.Dorm,3,6,8);
        var shifted=middle with{Y=7};
        check(!CourtPlinth.Facing(2,left,true,1).Clears(CourtPlinth.Facing(2,middle,true,1),0)&&
            CourtPlinth.Facing(2,left,true,1).Clears(CourtPlinth.Facing(2,shifted,true,1)),
            "angled dorm terraces overlap at the original landing and clear the next plot");
        var w=New(418);
        check(w.Sects.Count==0&&w.Sites.Count==0&&w.Maps[0].OccupiedPlots.Count==0,"open terrain before founding");
        var first=Founder(w,side*42+42);var second=Founder(w,side*86+86);
        var s=w.Leads(first)!;var foreign=w.Leads(second)!;
        int look=s.Appearance;
        check(s.WildCourt&&foreign.WildCourt&&s.Has(Hall.Main)&&s.Has(Hall.Store)&&s.Has(Hall.Dorm)&&!s.Has(Hall.Alchemy),
            "founding places the three current buildings");
        check(w.MoveMaterial(s,first,5,true,10000),"deposit building money in the new store");
        check(w.MoveMaterial(s,first,0,true,1)&&!w.MoveMaterial(foreign,first,0,true,1)&&
            !w.CopyScroll(foreign,first,first.Arts[0])&&!w.Admit(foreign,first),"public property and membership remain separate");
        var pupil=w.SpawnAt(0,w.Cell(s.Site)+1,new BirthPlan{Roots=1});
        w.Promote(pupil,true);pupil.Until=10*Year;
        check(w.Admit(s,pupil)&&w.Designate(s,pupil.Id),"admit the successor to the newly founded court");
        w.Advance(Month);var replay=Round(w);
        check(replay.Sects[s.Site].Appearance==look&&replay.Sects[foreign.Site].Appearance==foreign.Appearance,
            "nearby courts retain their respective looks across reload");
        w.Advance(2*Year);replay.Advance(2*Year);
        check(Storage.Hash(replay)==Storage.Hash(w),"building and settlement replay over two years");
        var terrain=w.Maps[0];var brush=new TerrainBrush(w,0);
        var plots=s.Buildings.Select(b=>b.Cell(terrain,s.Site)).ToArray();
        check(plots.Length>3&&plots.Distinct().Count()==plots.Length&&plots.All(terrain.Land)&&
            plots.All(brush.Draft.OccupiedPlots.Contains),"actual construction occupies distinct land cells in the brush preview");
        var stock=s.Stock;w.Die(first,"寿尽");
        check(s.Leader==pupil.Id&&s.Stock==stock&&s.Appearance==look&&Storage.Hash(w)==Storage.Hash(Round(w)),
            "succession retains the public store, buildings and appearance");
        var seen=new HashSet<int>();
        for(int seed=1;seed<=512&&seen.Count<Sect.Looks;seed++){
            int expected=FoundingLook(seed,1,0);
            if(seen.Contains(expected))continue;
            var sample=New(seed);var leader=Founder(sample,side*64+64);
            seen.Add(sample.Leads(leader)!.Appearance);
        }
        check(seen.Order().SequenceEqual(Enumerable.Range(0,Sect.Looks)),"all current looks reachable through founding");
        foreach(int invalid in new[]{-1,Sect.Looks}){
            var pair=Round(w);
            pair.Sects[foreign.Site]=new Sect{Site=foreign.Site,Founded=foreign.Founded,Started=foreign.Started,Leader=foreign.Leader,
                Name=foreign.Name,Founder=foreign.Founder,Appearance=invalid,Buildings=foreign.Buildings};
            check(Rejected(pair),"reject out-of-range appearance "+invalid);
        }
    }
}
