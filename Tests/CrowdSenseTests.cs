using System.Text.Json;
using WenXian.Sim;

static class CrowdSenseTests {
    public static void Run(Rules rules,Action<bool,string> check){
        World.CheckDecisionSnapshots(rules,check);
        World.CheckLocalChanges(rules,check);
        var sample=new SightContacts();
        var reference=new SortedList<int,bool>();
        int[] ids=[1,127,128,129,190,191,192,193,256,319,320,321,32768,1_000_001];
        // Both kinds of entry (failed and successful) survive conversion.
        foreach(int id in ids.Reverse())sample[id]=reference[id]=(id&1)==0;
        sample.Prepare(128,319);
        void Verify(SightContacts given,string label){
            check(given.Count==reference.Count&&given.Keys.SequenceEqual(reference.Keys)&&
                ids.All(i=>given.ContainsKey(i)==reference.ContainsKey(i)&&given.GetValueOrDefault(i)==reference.GetValueOrDefault(i)),label);
            check(JsonSerializer.Serialize(reference,Rules.Json)==JsonSerializer.Serialize(given,Rules.Json),label+" save order");
        }
        Verify(sample,"packed bounds and sparse overflow");
        foreach(int id in ids.Where(id=>id%3==0)){
            sample.Remove(id);reference.Remove(id);
            if(sample.Remove(id))throw new Exception("duplicate contact removal");
        }
        sample[128]=reference[128]=false;
        Verify(sample,"clear present and success independently");
        Verify(JsonSerializer.Deserialize<SightContacts>(JsonSerializer.Serialize(sample,Rules.Json),Rules.Json)!,"contact readback");
        sample.Clear();reference.Clear();Verify(sample,"empty after portal");

        // Only discard an entry from the exit candidates when its endpoints are
        // on the same map and still within the observer's inclusive radius.
        var links=new SightContacts();
        links.Prepare(128,319);
        foreach(int id in new[]{1,128,129,130,131,132,133,134,135,32768})links[id]=id%2==1;
        var cells=new SightContacts.Location[6];
        cells[0]=new(1,3,4,16);   // exact boundary for 5, outside own 4
        cells[1]=new(1,6,0,36);   // outside 5, exact boundary for own 6
        cells[2]=new(2,0,0,64);   // other map
        cells[3]=new(1,0,0,64);   // self
        cells[4]=new(1,0,1,64);   // both within range
        var exits=new List<int>();
        links.CopyExits(exits,cells,129,1,0,0,25,132);
        check(exits.SequenceEqual(new[]{1,128,130,131,132,134,135,32768}),"outgoing radius, self, other map, absent and old contacts");
        links.CopyExits(exits,cells,129,1,0,0,0,132);
        check(exits.SequenceEqual(new[]{1,128,129,131,132,134,135,32768})&&links.Count==10,"inverse radius and sparse edges in order, no mutation");

        const int width=160;
        var map=Region.Generate(418,0,width,width,pixels:Enumerable.Repeat((byte)Ground.Grass,width*width).ToArray());
        var w=new World(418,0,rules,maps:[map]);
        for(int i=0;i<10000;i++){
            int cell=map.CellAt(((i%125-62)*10.42+(i/125%2)*4)/.52,((i/125-39.5)*7.76+30)/.52);
            var a=w.SpawnAt(0,cell);
            // Include longer sight ranges so the storage stress case exceeds half a million rolls.
            if(i%32==0)w.Promote(a,true);
            a.Act=Work.Rest;a.Until=2400;
        }
        w.Advance(World.Month);
        int total=w.People.Sum(a=>a.Pierced.Count);
        check(total>500000,$"ten thousand observers, {total} stored rolls");
        var bytes=Storage.Encode(w);
        var loaded=Storage.Decode(bytes,rules);
        check(Storage.Hash(w)==Storage.Hash(loaded),$"current save v{Storage.Version}, {bytes.Length} bytes");
        // Reverse lookups after a load must clear stationary observers too.
        // The move below changes stationary coordinates. Exclude travellers,
        // whose positions are sampled from an independent itinerary.
        var mover=w.People.Where(a=>!a.Moving&&a.Encounter==null&&!a.BusyField&&a.Guardian==0).MaxBy(a=>a.Observers.Count)!;
        int[] watchers=mover.Observers.Keys.ToArray();
        check(watchers.Length>100&&watchers.SequenceEqual(loaded.Get(mover.Id)!.Observers.Keys),"rebuilt observers");
        foreach(var sim in new[]{w,loaded}){
            var traveler=sim.Get(mover.Id)!;
            traveler.X=traveler.FromX=traveler.ToX=map.Point(width+1).X;
            traveler.Y=traveler.FromY=traveler.ToY=map.Point(width+1).Y;
            check(sim.ActualCell(traveler)==width+1,$"at new cell {traveler.X},{traveler.Y}, map {map.Width}x{map.Height} act {traveler.Action()}");
            sim.Advance(1);
            check(watchers.All(id=>!sim.Get(id)!.Pierced.ContainsKey(traveler.Id)),"moving target clears dense observers");
            sim.Advance(World.Month*2-1);
        }
        check(Storage.Hash(w)==Storage.Hash(loaded),"ten thousand deterministic continuation over two month ends");
        w.CheckPeerColumns(loaded,check);
        World.CheckMonthBatch(rules,check);
        World.CheckMarketStreets(check);
    }
}

// Test the production batch against the live, unindexed decision path.
// The two worlds already have identical state after save and continuation.
namespace WenXian.Sim {
    public sealed partial class World {
        internal static void CheckMarketStreets(Action<bool,string> check){
            const int origin=137;
            var line=new List<FairCounter>(14);
            var free=new List<FairCounter>();
            foreach(int shift in new[]{-8,40,-72}){
                for(int mask=0;mask<(1<<14);mask++){
                    line.Clear();free.Clear();
                    for(int i=0;i<14;i++){
                        if((mask&(1<<i))==0)continue;
                        int drift=(i*17)%13-6,depth=i*7%24;
                        line.Add(new(origin+(i/2-3)*FairCounter.Pitch+drift,shift,0,(i&1)!=0,drift,depth));
                    }
                    int best=-1;
                    var expected=new List<FairCounter>();
                    foreach(var group in line.GroupBy(p=>p.Bay).Select((g,i)=>(g,i)).GroupBy(t=>t.g.Key-t.i*FairCounter.Pitch)){
                        var run=group.SelectMany(t=>t.g).ToList();
                        int offset=run.Min(p=>Math.Abs(p.Bay-origin));
                        if(offset>FairCounter.Pitch)continue;
                        int score=20*Math.Min(10,run.Count)-offset/4-Math.Abs(shift)/4+2*run.Count(p=>p.Recess>6);
                        if(score>best){best=score;expected=run;}
                    }
                    if(ScoreStreet(line,origin,shift,-1,free)!=best||!free.SequenceEqual(expected))
                        throw new Exception($"market run or tie order changed at {mask}, shift {shift}");
                    free.Clear();free.Add(new(0,0,123,false));
                    if(ScoreStreet(line,origin,shift,best,free)!=best||free.Count!=1||free[0].Seller!=123)
                        throw new Exception("equal score replaced an earlier street");
                }
            }
            check(true,"all 16384 stall patterns at three shifts match reference scores and order");
        }
        internal static void CheckLocalChanges(Rules rules,Action<bool,string> check){
            const int size=96;
            var grass=Enumerable.Repeat((byte)Ground.Grass,size*size).ToArray();
            var w=new World(952,0,rules,maps:[Region.Generate(952,0,size,size,pixels:grass)]);
            for(int i=0;i<193;i++)w.SpawnAt(0,200+i%11);
            void Compare(string label){
                w.SyncActivity();w.Groups(true);
                var expected=w.People.Where(p=>!p.Moving&&!p.Child&&!p.BusyField).GroupBy(p=>p.Site).ToArray();
                check(w.occupied.SequenceEqual(expected.Select(g=>g.Key))&&
                    expected.All(g=>w.Local[g.Key].SequenceEqual(g))&&w.Local.Sum(g=>g.Count)==expected.Sum(g=>g.Count()),label);
            }
            Compare("initial local sites in population order");
            var first=w.People[0];var second=w.People[11];
            w.RemoveLocal(first);w.RemoveLocal(second);
            first.Site=w.People[7].Site;second.Act=Work.Wander;
            w.People[136].Site=first.Site;
            Compare("two prior first occupants leaving before a shared arrival");
            w.RemoveLocal(first);
            second.Act=Work.Rest;
            Compare("same-tick return restores the first occupant and every seat");
            for(int i=1;i<180;i++)w.People[i].Site=first.Site;
            Compare("mass arrival preserves the order of all occupants");
            w.SpawnAt(0,940);
            Compare("a birth adds the new slot and rebuilds the local roster");
        }
        internal static void CheckMonthBatch(Rules rules,Action<bool,string> check){
            static World Build(Rules rules,bool courts=false){
                const int side=144;
                Region Grass(int id)=>Region.Generate(419,id,side,side,pixels:Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray());
                var world=new World(419,0,rules,maps:[Grass(0),Grass(1)]);
                for(int i=0;i<2113;i++){
                    var a=world.SpawnAt(i%2,(4+i/2%42*3)+side*(6+i/84*4));
                    a.Until=4000;
                }
                if(courts){
                    for(int map=0;map<2;map++){
                        int room=72+side*73,peak=78+side*75;
                        var leader=world.SpawnAt(map,room);
                        leader.Stones=3000;leader.Born=-36*Year;leader.End=64*Year;
                        world.Promote(leader,true);
                        if(!world.FoundSect(leader))throw new Exception("month comparison could not found a sect");
                        var sect=world.Leads(leader)!;
                        var pupil=world.SpawnAt(map,room);
                        world.Register(sect,pupil,sect.Vacancy(Hall.Dorm));
                        leader.Links[pupil.Id]=new Bond{Like=93,Trust=93};
                        pupil.Links[leader.Id]=new Bond{Like=93,Trust=93};
                        world.Maps[map].Cells[peak]=3;
                        var mine=world.AddOre(map,new Deposit(peak,peak+side,2,2));
                        mine.Flags.Add(sect.Site);mine.Manager=sect.Site;
                    }
                }
                return world;
            }
            var w=Build(rules);
            var serial=Build(rules);
            foreach(long tick in new long[]{Month,2*Month,Year+Month}){
                w.Tick=serial.Tick=tick;
                w.FieldMonth(true);
                serial.FieldMonth(false);
                check(w.State==serial.State&&Storage.Hash(w)==Storage.Hash(serial),$"batched and serial field memories and rolls agree at {tick}");
            }
            // Include both boundaries of every block and the short tail.
            for(int i=0;i<w.People.Count;i++){
                var p=w.People[i];var item=p.Bag.Gear[0];
                item.Charge=i%3==0?item.Capacity:i%3==1?item.Capacity-1:0;
                p.Shop.Next=w.Tick+i%2;
            }
            var charges=w.People.Select(p=>p.Bag.Gear[0]).Select(g=>(Item:g,Expected:Math.Min(g.Capacity,g.Charge+w.I("gearRegen")))).ToArray();
            var shifts=w.People.Select(p=>p.Shop.Shifts+(p.Shop.Next<=w.Tick&&OpenShop(p)?1:0)).ToArray();
            w.TradeMonth();
            check(charges.All(x=>x.Item.Charge==x.Expected)&&w.People.Select(p=>p.Shop.Shifts).SequenceEqual(shifts),
                "分块预查补能和工坊到期，完整分块和尾段均只结算一次");
            var courts=Build(rules,true);
            var serialCourts=Build(rules,true);
            foreach(long tick in new long[]{Month,2*Month,Year+Month}){
                courts.Tick=serialCourts.Tick=tick;
                courts.FieldMonth(true);
                serialCourts.FieldMonth(false);
                check(courts.Sects.Values.All(s=>s.Intel.Count>0)&&courts.State==serialCourts.State&&
                    Storage.Hash(courts)==Storage.Hash(serialCourts),
                    $"prepared land observations preserve ordered mine reports and council state at {tick}");
            }
            var actor=w.People[67];
            var m=w.Maps[0];
            var spot=m.Point(500);
            actor.Step=new WalkingStep{NextX=spot.X,NextY=spot.Y};
            w.batchPeers=true;
            w.SyncActivity();
            w.peerColumns.Begin(w);
            try{
                const int remoteSlot=69;
                var otherMap=w.People[remoteSlot];
                var observer=new Actor();
                bool CrossMapListed(){
                    var row=w.peerColumns.Candidates(w,observer,0,otherMap.X,576);
                    return (row[remoteSlot>>6]&(1UL<<remoteSlot))!=0;
                }
                check(!CrossMapListed(),"same projected column on another map is excluded");
                observer.Pierced[otherMap.Id]=false;
                check(CrossMapListed(),"known contact on another map still gets an exit check");

                void CompareCosts(int id,string label){
                    var map=w.Maps[id];
                    w.walkedAt=-1;
                    var indexed=w.Walkers(map,id);
                    // Walkers uses the activity index even outside a batch. Compare to live actors.
                    var all=new Dictionary<int,int>();
                    foreach(var person in w.People){
                        if(w.Area[person.Site]!=id||person.Step is not {} step)continue;
                        int cell=map.CellAt(step.NextX,step.NextY);
                        if(cell>=0)all[cell]=all.GetValueOrDefault(cell)+(step.Wait?32:person.Moving?8:25);
                    }
                    check(all.Count==indexed.Count&&all.All(pair=>indexed.GetValueOrDefault(pair.Key)==pair.Value),label);
                }
                CompareCosts(1,"route costs on original map");
                actor.Site=w.People[0].Site;
                CompareCosts(0,"moving a step to another map");
                actor.Step=null;
                w.People[135].Step=new WalkingStep{NextX=spot.X,NextY=spot.Y,Wait=true};
                CompareCosts(0,"a cancelled step leaves the previous map");
                CompareCosts(1,"a new waiting step enters the index");
                w.People.RemoveAt(w.People.Count-1);
                CompareCosts(1,"traffic index rebuilds after population change");
            }finally{w.peerColumns.End(w);w.batchPeers=false;}
        }
        internal void CheckPeerColumns(World other,Action<bool,string> check){
            batchPeers=true;
            SyncActivity();
            peerColumns.Begin(this);
            try{
                Groups(true);other.Groups();
                check(Local.Count==other.Local.Count&&Local.Select((g,i)=>g.Select(p=>p.Id).SequenceEqual(other.Local[i].Select(p=>p.Id))).All(ok=>ok),"parallel local groups preserve occupant order");
                for(int i=0;i<People.Count;i+=97){
                    var p=People[i];var copy=other.Get(p.Id)!;
                    if(NearbyPeer(p)?.Id!=other.NearbyPeer(copy)?.Id||State!=other.State||
                       !p.Pierced.Keys.SequenceEqual(copy.Pierced.Keys))
                        throw new Exception($"peer order or discovery changed for {p.Id}");
                }
            }finally{peerColumns.End(this);batchPeers=false;}
            check(Storage.Hash(this)==Storage.Hash(other),"batch decisions preserve discovery, RNG and order");

            // Use an isolated query column and a target in a different
            // 64-person word. Mutations must never make a live target vanish.
            var observer=new Actor();
            for(int i=65;i<=68;i++){
                var q=People[i];q.X=5000;q.Step=null;q.Guardian=0;
            }
            for(int i=69;i<=71;i++){
                var q=People[i];q.X=-5000;q.Site=People[0].Site;q.Step=null;q.Guardian=0;
                q.Act=i==69?Work.Wander:i==70?Work.Visit:Work.Rest;
                q.Target=People[0].Site;q.RestAfterEscape=i==71?1:0;
            }
            SyncActivity();
            peerColumns.Begin(this);
            bool Listed(int i){
                var row=peerColumns.Candidates(this,observer,0,-5000,576);
                return !row.IsEmpty&&(row[i>>6]&(1UL<<i))!=0;
            }
            try{
                check(!Listed(65)&&!Listed(66)&&!Listed(67)&&!Listed(68),"exclude distant columns");
                check(!Listed(69)&&!Listed(70)&&!Listed(71),"途中人物不占用本地交谈候选");
                People[69].Act=Work.Rest;
                People[70].Target=-1;
                People[71].RestAfterEscape=0;
                check(Listed(69)&&Listed(70)&&Listed(71),"同一批次内结束行程、到访和撤离后立刻可被查询");
                People[65].X=-5000;
                People[66].Step=new WalkingStep{NextX=-5000};
                People[67].Guardian=People[0].Id;
                observer.Pierced[People[68].Id]=false;
                check(Listed(65)&&Listed(66)&&Listed(67)&&Listed(68),"new anchor, step, guardian and failed detection");
                People.RemoveAt(100);
                check(peerColumns.Candidates(this,observer,0,-5000,576).IsEmpty,"population change falls back to full scan");
            }finally{peerColumns.End(this);}
            check(People.TrueForAll(p=>p.PeerChanges==null),"release peer index");
            People[130].X=-320000;
            People[131].X=320000;
            SyncActivity();
            peerColumns.Begin(this);
            try{
                check(Listed(130)&&Listed(131),"outlying coordinates retain a live check on both sides");
                People[132].Site=People[0].Site;
                check(Listed(132)&&People[132].PeerSlot==132,"refresh slots after population removal and a new batch");
            }finally{peerColumns.End(this);}
        }
    }
}
