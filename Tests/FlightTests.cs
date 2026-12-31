using WenXian.Sim;

static class FlightTests
{
    const int W=64,A=32*W+13,B=32*W+50;
    static Region Banks(Ground obstacle,bool bridge=false){
        var m=new Region{Name="中州",Width=W,Height=W,Cells=Enumerable.Repeat((byte)1,W*W).ToArray(),Wild=true};
        for(int c=0;c<W*W;c++)
            if(c%W is >=26 and <38&&(!bridge||c/W!=26))m.Cells[c]=(byte)obstacle;
        return m;
    }
    public static void Run(Rules rules,Action<bool,string> check){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        foreach(var ground in new[]{Ground.Peak,Ground.Sea}){
            var w=new World(418,0,rules,maps:[Banks(ground)]);
            var a=w.SpawnAt(0,A);int dest=w.Locate(0,B),origin=a.Site;
            var hash=Storage.Hash(w);
            check(!w.Send(a,dest,false)&&w.RouteHint(a,dest).Contains("飞剑")&&Storage.Hash(w)==hash,ground+" blocks ordinary walkers");
            check(w.GiveSword(a)&&!w.GiveSword(a)&&a.Sword==1,"one personal sword "+ground);
            w.Apply(rules,new(w.Config){["swordRange"]=12});
            check(!w.Send(a,dest,false)&&a.Spirit==0,"out of range "+ground);
            w.Apply(rules,new(w.Config){["swordRange"]=13});
            check(w.Send(a,dest,false)&&a.Mode==Way.Sword&&a.AirStep==12&&a.Stones==10&&a.Spirit==0&&
                !w.MotionAt(a).Airborne&&a.Footpath![a.AirStep+1]-a.Footpath[a.AirStep]==13,
                "walk to near bank, exact 13-cell flight instead of charging full 37-cell trip "+ground);
            w.Advance(a.Until/2);var replay=Round(w);var other=replay.Get(1)!;
            check(w.MotionAt(a).Airborne&&w.MotionAt(a)==replay.MotionAt(other)&&other.Spirit==0&&w.OnMap(a)==0&&w.Crossings.Count==0,
                "airborne reload, local flight stays on map "+ground);
            w.Advance(a.Until-w.Tick-1);replay.Advance(other.Until-replay.Tick-1);
            check(!w.MotionAt(a).Airborne&&a.Moving,"land before reaching destination "+ground);
            w.Advance(1);replay.Advance(1);
            check(a.Site==dest&&a.Trips==1&&a.AirStep==-1&&a.Spirit==0&&Storage.Hash(w)==Storage.Hash(replay),$"finish once after flight {ground} site={a.Site}/{dest}, trips={a.Trips}, air={a.AirStep}, spirit={a.Spirit}");
            check(a.ToolSpent is >0 and <13&&!w.Send(a,origin,false),"only the walk after landing recovers range "+ground);
            var detour=new World(418,0,rules,maps:[Banks(ground,true)]);
            var h=detour.SpawnAt(0,A);detour.GiveSword(h);
            check(detour.Send(h,detour.Locate(0,B),false)&&h.AirStep<0&&h.Spirit==0&&h.Footpath!.Any(c=>c/W==26),
                "walkable detour wins over sword "+ground);
        }
        var rough=Banks(Ground.Sea);
        rough.Cells[A+5]=(byte)Ground.Peak;rough.Cells[B-4]=(byte)Ground.Peak;
        var valley=new World(418,0,rules,new(rules.Default){["swordRange"]=13},maps:[rough]);
        var walker=valley.SpawnAt(0,A);
        valley.GiveSword(walker);
        check(valley.Send(walker,valley.Locate(0,B),false)&&walker.Footpath![walker.AirStep]==A+12&&
            walker.Footpath[walker.AirStep+1]==B-12&&walker.Footpath.All(rough.Land)&&Round(valley).Get(1)!.Spirit==0,
            "walk around isolated peaks on both banks before measuring sword range");
        // Keep this a single passenger across New Year. New arrivals can
        // now buy from the passenger during the crossing.
        var guided=new World(19,0,rules,new(rules.Default){["visitors"]=0},maps:[Banks(Ground.Sea)]);
        var p=guided.SpawnAt(0,A);check(guided.GiveBoat(p)&&!guided.GiveBoat(p),"one personal boat");
        p.Stones=0;
        check(guided.GuideWalk(p,0,B)==""&&p.Mode==Way.Boat&&p.Spirit==0&&p.Stones==0,"boat round trip costs nothing");
        guided.Advance(p.Until);
        var loaded=Round(guided);var returning=loaded.Get(1)!;
        loaded.Advance(returning.Until-loaded.Tick);
        check(returning.Spirit==0&&returning.Stones==0&&returning.Boat==1&&returning.Site==p.Home&&returning.Trips==0&&!returning.Moving&&loaded.Maps[0].CellAt(returning.X,returning.Y)==A,
            $"guided return flight survives reload with no second deduction spirit={returning.Spirit} stones={returning.Stones} boat={returning.Boat} site={returning.Site}/{p.Home} trips={returning.Trips} moving={returning.Moving} cell={loaded.Maps[0].CellAt(returning.X,returning.Y)}/{A} action={returning.Action()}");
        var banks=Banks(Ground.Sea);
        var wait=new World(19,0,rules,new(rules.Default){["boatRange"]=13,["flightRecovery0"]=13},maps:[banks]);
        var shortBoat=wait.SpawnAt(0,A+12);
        wait.GiveBoat(shortBoat);
        check(wait.GuideWalk(shortBoat,0,B-12)=="","guided crossing uses exactly the available range");
        wait.Advance(shortBoat.Until-wait.Tick);
        check(shortBoat.Act==Work.Rejoin&&wait.FlightLeft(shortBoat,Way.Boat)==0,"empty on the far bank");
        wait.Advance(World.Year/2);
        check(Math.Abs(wait.FlightLeft(shortBoat,Way.Boat)-6.5)<1e-7&&wait.ActualCell(shortBoat)==B-12&&
            !wait.MotionAt(shortBoat).Airborne&&wait.TravelLabel(shortBoat).Contains("恢复"),
            "wait ashore when the return flight needs more range");
        var waitCopy=Round(wait);
        wait.Advance(World.Year/2+1);waitCopy.Advance(World.Year/2+1);
        long ticks=shortBoat.Until-wait.Tick;
        wait.Advance(ticks);waitCopy.Advance(ticks);
        check(wait.ActualCell(shortBoat)==A+12&&wait.FlightLeft(shortBoat,Way.Boat)==0&&
            Storage.Hash(wait)==Storage.Hash(waitCopy),"return on recovered range after reload");
        var magic=new World(12,0,rules,maps:[Banks(Ground.Peak)]);
        var sage=magic.SpawnAt(0,A);sage.Trips=1;
        check(magic.SeedHistoricalArt(sage,true)&&magic.Range(sage)==0&&!magic.Send(sage,magic.Locate(0,B),false),"travel art cannot unlock flight in qi");
        magic.Promote(sage,true);
        check(magic.Range(sage)==0&&!magic.Send(sage,magic.Locate(0,B),false),"foundation still requires an artifact");
        magic.Promote(sage,true);magic.GiveSword(sage);
        check(magic.Send(sage,magic.Locate(0,B),false)&&sage.Mode==Way.Escape&&Round(magic).Get(1)!.AirStep==12,"natural escape preferred from core");
        var gates=new World(18,0,rules,maps:[Banks(Ground.Sea),Banks(Ground.Peak)]);
        var novice=gates.SpawnAt(0,A);gates.GiveSword(novice);int across=gates.Locate(1,A);
        check(!gates.Send(novice,across,false),"sword alone cannot cross worlds");
        check(!gates.AddGate(gates.Locate(0,B),across)&&!gates.Send(novice,across,false)&&!novice.Moving,"no indirect route via isolated gate entrance");
        gates.Promote(novice,true);gates.GiveBoat(novice);
        check(!gates.Send(novice,across,false)&&!gates.RouteHint(novice,across).Contains("通道"),"foundation cannot cross by boat or sword");
        gates.Promote(novice,true);
        check(gates.Send(novice,across,false)&&novice.Mode==Way.Flight&&novice.CrossingId>0,"core formation can fly directly");
        var gift=new World(9,0,rules,new(rules.Default){["findSword"]=100,["findBoat"]=100},maps:[Banks(Ground.Sea)]);
        var lucky=gift.SpawnAt(0,A);
        gift.GuideWalk(lucky,0,A+4);gift.Advance(lucky.Until);gift.Advance(lucky.Until-gift.Tick);
        check(lucky.Sword>0&&Round(gift).Get(1)!.Sword==lucky.Sword,"found artifact has persistent ownership");
        check(lucky.History.Any(f=>f.Type==Deed.Sword)&&lucky.Boat>0&&lucky.History.Last().Type==Deed.Boat&&lucky.History.All(f=>f.Type!=Deed.Gift),"finding a sword is not a realm breakthrough");
        var otherSword=gift.SpawnOnLand();otherSword.Sword=lucky.Sword;
        try{_=Round(gift);throw new Exception("double ownership");}catch(InvalidDataException){check(true,"duplicate ownership refused");}
    }
}
