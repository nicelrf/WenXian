using WenXian.Sim;
using static WenXian.Sim.World;
static class SettlementTests {
    public static void Run(Rules rules,Action<bool,string> check,string output){
        const int w=96,c=w*48+48;
        byte[] land=Enumerable.Repeat((byte)1,w*w).ToArray();
        var config=new Dictionary<string,double>(rules.Default){["visitors"]=0,["sectChance"]=0,["chance0"]=100,["chance1"]=100};
        Region Map(int id=0)=>Region.Generate(315,id,w,w,pixels:land);
        World Make()=>new(418,0,rules,config,[Map()]);
        World Continue(World a,int n,string label){
            var bytes=Storage.Encode(a);File.WriteAllBytes(Path.Combine(output,label+".wxs"),bytes);
            var b=Storage.Decode(bytes,rules);
            check(Storage.Hash(a)==Storage.Hash(b),label+" save roundtrip");
            a.Advance(n);b.Advance(n);
            if(Storage.Hash(a)!=Storage.Hash(b)){
                var x=System.Text.Json.JsonSerializer.Serialize(a,Rules.Json);var y=System.Text.Json.JsonSerializer.Serialize(b,Rules.Json);
                var i=Enumerable.Range(0,Math.Min(x.Length,y.Length)).FirstOrDefault(j=>x[j]!=y[j]);Console.WriteLine(x.Substring(Math.Max(0,i-100),240));Console.WriteLine(y.Substring(Math.Max(0,i-100),240));
            }
            check(Storage.Hash(a)==Storage.Hash(b),label+" deterministic continuation "+n);return b;
        }
        Actor Rich(World a,int k,int coins=1000){
            var p=a.SpawnAt(0,k);a.Promote(p,true);p.Stones=coins;return p;
        }
        var empty=new World(418,0,rules,maps:[Map(),Map(1),Map(2)],linkMaps:true);
        empty.Advance(Year);
        check(empty.Maps.All(m=>m.Wild&&m.Cells.Length==m.Width*m.Height)&&empty.People.Count==0&&empty.Gates.Count==0&&empty.Mines.Count==0,"three empty maps without gates");
        var first=empty.SpawnAt(1,c);check(empty.Cell(first.Site)==c&&!first.Moving&&!first.Settled,"first placement stays on the clicked cell");
        check(empty.GuideWalk(first,1,c+10)==""&&first.Moving,"walk in uninhabited map");
        Continue(empty,120,"first");
        var a=Make();var p=a.SpawnAt(0,c);p.Stones=100;
        check(!a.BuildCave(p)&&!a.FoundSect(p)&&a.Efficiency(p)==.5,"Qi cannot build or found");
        check(Absorption(.5)==.5&&Absorption(8)==1.35&&Absorption(10)==1.45,"regional absorption");
        p.Xp=a.Need(p);a.Advance(Month);
        check(p.Act==Work.Retreat&&!p.Settled,"wild retreat");
        a.Advance(p.Until-a.Tick);check(p.Rank==1,"wild breakthrough");
        var pills=Make();var patient=pills.SpawnAt(0,c);patient.Stones=5000;
        check(pills.BuyPills(patient),"wild pill refinement");pills.Advance(patient.Until);check(patient.Rank==1,"wild pill promotion");
        var high=Make();var adult=Rich(high,c,0);adult.Xp=high.Need(adult);high.Advance(Month);high.Advance(adult.Until-high.Tick);
        check(adult.Rank==2,"wild higher breakthrough");
        var home=Make();var owner=Rich(home,c);var child=home.SpawnAt(0,c,new(){Woman=!home.Woman(owner.Id)});
        owner.PreviouslyMet(child);
        check(home.EditTie(owner,child,DivineTie.Pair)=="","the designated heir shares the owner's room");
        // This guest stays for the inheritance and the two decay ticks.
        child.Until=Month+3;
        check(home.BuildCave(owner)&&!owner.Settled,"building not yet settled");
        Continue(home,Month,"building");
        check(owner.Settled&&home.Efficiency(owner)==.7&&home.Upgrade(owner)&&home.Upgrade(owner)&&home.Upgrade(owner)&&!home.Upgrade(owner)&&home.Efficiency(owner)==1&&owner.Stones==0,"four levels and exact costs");
        home.Caves[owner.Cave].Heir=child.Id;home.Die(owner,"实测");
        check(child.KnowsDeath(owner.Id)&&child.Cave==child.Site&&child.Rank==0,"Qi designated heir witnesses the death");
        home.Relinquish(child);var abandoned=home.Caves[child.Site];abandoned.Decay=40*Year-2;
        check(home.CultivationNeeds(child).Housing==50,"borrowing a vacant room only partly resolves housing pressure");
        home.Advance(1);check(abandoned.Level==4&&home.Efficiency(child)==1&&!child.Settled,"temporary stay halves decay");
        home.Advance(1);check(abandoned.Level==3,"one level decays");
        Continue(home,200,"inherit");
        var court=Make();var lord=Rich(court,c);
        check(court.FoundSect(lord)&&lord.Stones==0&&court.Sects[lord.Site].Buildings.Count==3&&court.Sects[lord.Site].Land.Count==441,"direct paid founding, three legal plots and 441 cells");
        var sect=court.Sects[lord.Site];
        var outsider=Rich(court,c+3);check(!court.BuildCave(outsider),"territory bars outsider");
        court.LayClaim(sect,13,0);check(sect.SquareRadius==13&&sect.Land.Count==729,"centred square expansion");
        Continue(court,Year,"court");
        var lodging=Make();var chiefAtHome=Rich(lodging,c);
        check(lodging.FoundSect(chiefAtHome),"open a court for the walk home");
        var quarters=lodging.Leads(chiefAtHome)!;quarters.Stones=2400;
        var returnedDisciple=Rich(lodging,c+1,0);
        check(lodging.Admit(quarters,returnedDisciple)&&lodging.Send(returnedDisciple,returnedDisciple.Home,false)&&
            !lodging.InResidence(returnedDisciple),"no indoor benefit on the way home");
        for(int step=0;step<300&&returnedDisciple.Moving;step++)lodging.Advance(1);
        returnedDisciple.Act=Work.Meditate;returnedDisciple.Until=lodging.Tick+100;
        check(!returnedDisciple.Moving&&lodging.InResidence(returnedDisciple)&&lodging.Efficiency(returnedDisciple)==1,
            "a walk to the new front steps enters the dorm");
        check(lodging.CultivationNeeds(returnedDisciple).Housing==0,"a real dorm bed removes housing pressure");
        // The preferred landing is now inside the address cell. Also test
        // the neighbouring clear step on the same stair explicitly.
        var who=returnedDisciple;
        if(lodging.Maps[0].CellAt(who.X,who.Y)==lodging.Cell(who.Home)){
            check(lodging.GroundClear(0,who.X,who.Y,who.X,who.Y+6),"adjacent landing is reachable");
            who.Y=who.FromY=who.ToY=who.Y+6;
        }
        var inside=Storage.Decode(Storage.Encode(lodging),rules);
        check(!returnedDisciple.Moving&&lodging.IndoorAt(returnedDisciple)?.Room?.Kind==Hall.Dorm&&
            lodging.Maps[0].CellAt(returnedDisciple.X,returnedDisciple.Y)!=lodging.Cell(returnedDisciple.Home)&&
            lodging.InResidence(returnedDisciple)&&lodging.Efficiency(returnedDisciple)==1&&inside.Efficiency(inside.Get(returnedDisciple.Id)!)==1,
            "indoor practice counts at the dorm even when its entrance lies one cell away");
        var f=Make();var founders=Enumerable.Range(0,5).Select(i=>Rich(f,c+i,200)).ToArray();
        var fund=f.StartFund(founders[0])!;
        foreach(var q in founders){
            if(q!=founders[0]){founders[0].PreviouslyMet(q);founders[0].Friend=q.Id;q.Friend=founders[0].Id;}
            check(f.PledgeTo(fund,q,200,founder:true)&&q.Available==0,"reserve share "+q.Id);
            check(f.CultivationNeeds(q).Target==Math.Max(fund.Short,f.I("stoneFloor")),"only the remaining charter cost counts");
        }
        var leader=f.Get(f.Elect(fund))!;
        if(leader.Site!=fund.Site){f.Withdraw(fund,founders[0]);check(founders[0].Available==200,"withdraw releases");fund.Site=leader.Site;f.PledgeTo(fund,founders[0],200,founder:true);}
        fund.Site=f.Get(f.Elect(fund))!.Site;
        check(f.CompleteFund(fund)&&f.Sects.Values.Single().Elders.Count==4&&f.Sects.Values.Single().Used(Hall.Dorm)==4,"elected head, four elders in dorm");
        check(founders.All(p=>p.Belonging==f.I("foundLoyalty")),"all original founders including the elected chief receive founding loyalty");
        Continue(f,Year,"joint");
        var claimedPlot=Make();var fundOwner=Rich(claimedPlot,c,1200);var caveBuilder=Rich(claimedPlot,c,100);
        fundOwner.Until=caveBuilder.Until=Year*5;
        var deferred=claimedPlot.StartFund(fundOwner)!;
        check(claimedPlot.PledgeTo(deferred,fundOwner,1000)&&claimedPlot.BuildCave(caveBuilder),"others can settle on an unsigned plot");
        claimedPlot.Advance(Month*claimedPlot.I("caveBuildMonths"));
        check(caveBuilder.Cave==deferred.Site&&!claimedPlot.Negotiate(deferred,caveBuilder.Cave,caveBuilder.Id,100,true)&&
            !claimedPlot.CompleteFund(deferred)&&deferred.RecheckPlot==claimedPlot.Tick+Year,
            "a cave on the main hall plot cannot be purchased as a way to unblock it");
        claimedPlot.Tick=deferred.RecheckPlot;
        check(!claimedPlot.CompleteFund(deferred)&&deferred.Site!=fundOwner.Site&&deferred.RecheckPlot<0&&
            fundOwner.Stones==1200&&fundOwner.Reserved==1000&&claimedPlot.Caves[caveBuilder.Cave].Owner==caveBuilder.Id,
            "an occupied centre allows a later resurvey without payment or eviction");
        // A stationary visitor on the planned main hall cannot be built over.
        // Keep the original site for one annual cycle, and never charge twice.
        var crowded=Make();var organizer=Rich(crowded,c);
        var plotVisitor=crowded.SpawnAt(0,c-w-1);
        plotVisitor.Until=3*Year; // Keep this visitor stationary during the resurvey and the walk.
        var delayed=crowded.StartFund(organizer)!;
        check(crowded.PledgeTo(delayed,organizer,1000)&&!crowded.CompleteFund(delayed)&&
            delayed.Site==organizer.Site&&delayed.RecheckPlot==Year&&organizer.Reserved==1000,"occupied opening keeps its location and money");
        var retry=Storage.Decode(Storage.Encode(crowded),rules);var delayedFund=retry.Funds.Single();
        retry.Tick=Year-1;
        check(!retry.CompleteFund(delayedFund)&&delayedFund.Site==organizer.Site,"no early move after reloading");
        retry.Tick=Year;
        var sponsor=retry.Get(organizer.Id)!;
        check(!retry.CompleteFund(delayedFund)&&delayedFund.Site!=sponsor.Site&&delayedFund.RecheckPlot<0&&
            retry.Maps[0].DistanceSquared(c,retry.Cell(delayedFund.Site))<=100&&sponsor.Stones==1000&&sponsor.Reserved==1000&&
            retry.Get(plotVisitor.Id)!.Site==plotVisitor.Site&&retry.Sects.Count==0,"one local alternative, no payment, teleport or displaced visitor");
        check(!retry.CompleteFund(delayedFund)&&retry.Send(sponsor,delayedFund.Site,false),"founder must travel to new site");
        while(sponsor.Moving&&retry.Tick<Year*2)retry.Advance(1);
        var relocated=Storage.Decode(Storage.Encode(retry),rules);
        relocated.SpawnAt(0,relocated.Cell(delayedFund.Site)-w-1);relocated.Tick+=Year;
        check(!relocated.CompleteFund(relocated.Funds.Single())&&relocated.Funds.Single().Site==delayedFund.Site&&
            relocated.Funds.Single().RecheckPlot<0,"another obstruction cannot move the same group twice");
        int beforeClosing=sponsor.Stones;
        check(sponsor.Site==delayedFund.Site&&retry.CompleteFund(delayedFund)&&sponsor.Stones==beforeClosing-1000&&sponsor.Reserved==0&&
            retry.Sects[sponsor.Site].Buildings.All(b=>(b.X,b.Y)==Sect.Plot(b.Kind,b.Number)),"normal courtyard and payment on arrival");
        var sight=Make();var observer=sight.SpawnAt(0,c);var hidden=Rich(sight,c+4);hidden.Hidden=true;
        check(!sight.Detect(observer,hidden)&&observer.Links.Count==0,"hidden senior");
        sight.Promote(observer,true);check(!sight.Detect(observer,hidden)&&sight.DetectChance(observer,hidden)==50,"no reroll during encounter");
        Continue(sight,100,"hidden");
        var faces=Map();
        var picks=Enumerable.Range(c-36,72).Select(k=>faces.SurveyMine(k,1,1)!).ToArray();
        check(picks.Select(p=>p.Entrance-p.Peak).Distinct().Count()==8,"open slopes include front, flank and rear");
        check(picks.All(p=>faces.Entrance(p.Peak,[])==p.Entrance&&faces.Entrance(p.Peak,[p.Entrance])!=p.Entrance),"stable preview with an alternative if reserved");
        var rock=(byte[])land.Clone();rock[c]=3;
        World Mountain(int grade=1,int size=1){
            var m=Region.Generate(1,0,w,w,pixels:rock);m.Manual.Add(new(c,c+1,grade,size));
            return new(155,0,rules,config,[m]);
        }
        var ore=Mountain();var mine=ore.Mines.Values.Single();var miner=Rich(ore,c+1,0);
        void WaitForExit(World world,Actor actor){
            int limit=actor.InMine<0?0:4*world.Mines[actor.InMine].Workers.Count;
            for(int i=0;i<limit&&actor.MineExitPending;i++)world.Advance(1);
            check(!actor.MineExitPending&&actor.InMine<0,"first free exit after a shift");
        }
        check(mine.Capacity==24&&mine.Full==1600*Year&&ore.QueueShift(miner,mine,false),"manual mine and free entry");
        Continue(ore,75,"mining");ore.Advance(75);
        check(miner.Worked==150&&mine.Remaining==mine.Full-150,"exact shift length before queuing to leave");
        WaitForExit(ore,miner);
        check(miner.Stones==80&&mine.Remaining==mine.Full-150,"quarter year 80 stones from actual work");
        var claimed=Mountain();var v=claimed.Mines.Values.Single();var chief=Rich(claimed,c+1);claimed.FoundSect(chief);
        var s=claimed.Sects[chief.Site];var worker=Rich(claimed,c+1,0);
        check(claimed.Admit(s,worker)&&claimed.RaiseFlag(chief,v)&&claimed.QueueShift(worker,v,true),"plant flag at entrance and dispatch");
        chief.Until=10000;claimed.Advance(150);
        WaitForExit(claimed,worker);
        check(s.Stones==0&&worker.Stones==0&&worker.Cargo.Single().Amount==56,"personal delivery pending");
        // Check the first handover itself. Within 300 ticks the worker can now
        // deliver a second shift and the court can spend its receipts.
        var firstLoad=Storage.Decode(Storage.Encode(claimed),rules);
        var carrier=firstLoad.Get(worker.Id)!;
        for(int i=0;i<300&&carrier.Cargo.Count!=0;i++)firstLoad.Advance(1);
        check(carrier.Cargo.Count==0&&firstLoad.Sects[s.Site].Stones==56&&carrier.Stones==24&&
            firstLoad.Cell(carrier.Site)==s.Buildings.Single(b=>b.Kind==Hall.Store).Cell(claimed.Maps[0],s.Site),
            "70/30 at warehouse on the first delivery tick");
        Continue(claimed,300,"cargo");
        {
            var freelance=Mountain();var contractMine=freelance.Mines.Values.Single();
            var manager=Rich(freelance,c+1);manager.Until=10000;
            check(freelance.FoundSect(manager)&&freelance.RaiseFlag(manager,contractMine),"independent miner has a real claim to pay");
            var contractor=Rich(freelance,c+1,100);
            check(freelance.QueueShift(contractor,contractMine,true),"independent miner accepts the quoted share");
            freelance.Advance(3*Month-1);
            // Exactly the same worker, ore and accepted quote. Give both branches
            // the same ~10% draw at settlement, with no guards or other workers.
            var fork=Storage.Encode(freelance);
            (int missing,bool balanced) Settle(params string[] names){
                var forked=Storage.Decode(fork,rules);var person=forked.Get(contractor.Id)!;
                person.NatureIds=names.Select(name=>Array.FindIndex(Natures,n=>n.Name==name)).Order().ToArray();
                int stones=person.Stones,earned=person.ShiftStones,due=earned*person.Percent/100;
                forked.FinishShift(person,forked.Mines[contractMine.Site]);
                forked.State=75;WaitForExit(forked,person);
                var load=person.Cargo.Single();
                return (load.Missing,load.Amount+load.Missing==due&&person.Stones-stones+load.Amount==earned);
            }
            var selfish=Settle("自私");var giving=Settle("无私");
            check(selfish.missing>0&&giving.missing==0&&selfish.balanced&&giving.balanced,
                "nature changes what the miner turns over without changing production or the quoted share");
            var discreet=Settle("忠义","深沉");var deceitful=Settle("虚伪","势利");
            check(discreet.missing==0&&deceitful.missing>0&&discreet.balanced&&deceitful.balanced,
                "keeping a low profile and breaking an agreement affect a real delivery differently");
        }
        var flood=Mountain();var cave=flood.Mines.Values.Single();var fly=flood.SpawnAt(0,c+1);var stay=flood.SpawnAt(0,c+1);
        flood.GiveSword(fly);flood.QueueShift(fly,cave,true);flood.QueueShift(stay,cave,true);flood.Advance(10);
        byte[] terrain=(byte[])rock.Clone();terrain[c+1]=0;flood.Reshape(0,terrain);
        check(cave.Mouth>=0&&cave.Mouth!=flood.Locate(0,c+1)&&stay.Site==cave.Mouth,"new entrance same peak");
        for(int d=0;d<8;d++)terrain[flood.Maps[0].Adjacent(c,d)]=0;
        flood.Reshape(0,terrain);
        check(cave.Mouth<0&&stay.Trapped&&stay.Water==null&&fly.InMine<0&&fly.Water==null,"sealed cave traps only nonflier");
        long held=cave.Remaining;Continue(flood,3,"trapped");
        check(held==cave.Remaining&&cave.Refill==0&&stay.Trapped,"suspended, no replenishment or drowning");
        var reopened=Storage.Decode(Storage.Encode(flood),rules);
        var passage=(byte[])terrain.Clone();passage[c-1]=1;reopened.Reshape(0,passage);
        var blocked=reopened.Get(stay.Id)!;var reopenedMine=reopened.Mines.Values.Single();
        check(!blocked.Trapped&&blocked.InMine==reopenedMine.Site&&blocked.Site==reopenedMine.Mouth&&blocked.Water==null,"same mountain opens after terrain restored");
        reopened.Advance(1);check(reopenedMine.Remaining==held-1,"mining resumed from exact remaining hours");
        var gift=Storage.Decode(Storage.Encode(flood),rules);var stuck=gift.Get(stay.Id)!;
        gift.GiveSword(stuck);gift.Advance(1);
        check(!stuck.Trapped&&stuck.InMine<0&&stuck.Water==null,"gift enables flight after entrapment");
        var solid=Storage.Decode(Storage.Encode(flood),rules);var soil=(byte[])terrain.Clone();soil[c]=1;solid.Reshape(0,soil);
        check(solid.Mines.Count==0&&solid.Get(stay.Id)!.Water==null&&solid.Cell(solid.Get(stay.Id)!.Site)==c,"erase mountain to grass");
        var dry=Storage.Decode(Storage.Encode(flood),rules);terrain[c]=2;dry.Reshape(0,terrain);
        check(dry.Mines.Count==0&&dry.Get(stay.Id)!.Water==null,"mountain erased to forest");
        terrain[c]=0;flood.Reshape(0,terrain);
        check(flood.Mines.Count==0&&stay.Water!=null,"mountain erased to water");
        Continue(flood,5,"swimming");
        var drowning=Make();var swimmer=drowning.SpawnAt(0,c);drowning.Reshape(0,new byte[w*w]);
        drowning.Advance(10);check(swimmer.Water!.Stamina==0&&swimmer.Water.Health==100,"first ten ticks stamina only");
        drowning.Advance(10);check(drowning.Get(swimmer.Id)==null,"fixed 100 HP per second");
        // Fixed participants for boundaries that a natural run need not exercise.
        var fees=Make();var prospective=Rich(fees,c,1100);var neighbor=Rich(fees,c+16);
        check(fees.FoundSect(neighbor),"neighbor founded");
        var prior=fees.Sects[neighbor.Site];var pooled=fees.StartFund(prospective)!;
        var lot=fees.Locate(0,c+9);
        check(fees.Negotiate(pooled,lot,prior.Site,100,false)&&fees.PledgeTo(pooled,prospective,1000)
            &&!fees.CompleteFund(pooled)&&prior.Land.Contains(c+9)&&prior.Stones==0&&prospective.Stones==1100,"fee cannot cover plot; no advance transfer");
        check(fees.PledgeTo(pooled,prospective,0,100)&&prospective.Available==0&&!fees.PledgeTo(pooled,prospective,1)&&!fees.BuildCave(prospective),"reserved assets unavailable");
        var signed=Storage.Decode(Storage.Encode(fees),rules);var contracted=signed.Funds.Single();
        signed.SpawnAt(0,c-w-1);signed.CompleteFund(contracted);signed.Tick+=Year;
        check(!signed.CompleteFund(contracted)&&contracted.Site==prospective.Site&&contracted.Purchases.Count==1&&
            signed.Get(prospective.Id)!.Reserved==1100,"a signed purchase cannot be relocated");
        Continue(fees,1,"purchase");
        check(fees.CompleteFund(pooled)&&prospective.Stones==0&&prior.Stones==100&&!prior.Land.Contains(c+9),"simultaneous transfer on founding");
        var buyer=fees.Sects[prospective.Site];
        check(buyer.Land.Contains(c+9)&&buyer.Claims.Contains(c+8)&&prior.Land.Contains(c+8)&&!buyer.Land.Contains(c+8),"unresolved overlap controlled by original sect");
        Continue(fees,Year+1,"border");
        var pending=Make();var backer=pending.SpawnAt(0,c);backer.Stones=500;var proposer=Rich(pending,c+5,500);
        proposer.PreviouslyMet(backer);proposer.Friend=backer.Id;var pledge=pending.StartFund(proposer)!;
        check(pending.PledgeTo(pledge,backer,500)&&!pending.PledgeTo(pledge,backer,0,founder:true)&&backer.Available==0,"Qi sponsor cannot vote");
        pending.Withdraw(pledge,proposer);check(backer.Available==500&&pending.Funds.Count==0,"last founder withdraws");
        var bed=Make();var resident=Rich(bed,c+3,100);resident.Goal=4;
        check(bed.BuildCave(resident),"resident starts a private dwelling");bed.Advance(Month);
        // Exercise bed allocation with a friendly founder. A hostile founder can
        // legally redraw the boundary around a cave whose owner refuses to leave.
        var head=bed.SpawnAt(0,c,new BirthPlan{Type=0,Goal=0,NatureIds=[Array.FindIndex(Natures,n=>n.Name=="谦和")]});
        bed.Promote(head,true);head.Stones=1000;
        head.Links[resident.Id]=new(){Like=100,Trust=100};
        head.PreviouslyMet(resident);
        check(bed.FoundSect(head),"friendly founder opens a court");var school=bed.Sects[head.Site];bed.Apply(rules,new(config){["disciples"]=2});
        check(bed.AtSect(resident,school)&&(bed.MemberOf(resident)==school||bed.Admit(school,resident))&&
            resident.Cave>=0&&resident.CaveHome&&bed.Caves[resident.Cave].Owner==resident.Id,"owner joins with dwelling");
        for(int j=0;j<20;j++)if(!bed.Admit(school,bed.SpawnAt(0,c)))throw new Exception("vacant bed rejected");
        check(school.Disciples==21&&school.Used(Hall.Dorm)==20&&!bed.Admit(school,bed.SpawnAt(0,c))&&
            !bed.MoveResidence(resident,false),"20 actual beds, offsite owner, manual over soft limit");
        var damaged=(byte[])land.Clone();damaged[c]=0;bed.Reshape(0,damaged);
        check(school.Declining&&school.Leader==head.Id&&school.Roster.Count==22&&school.Land.Count==441&&head.Water!=null,"flooded hall retains leadership, roster, territory");
        school.Stones=9000;Continue(bed,Month,"decline");
        // The flooded court hires a real worker. Departure, a blocked approach
        // and replacement can take longer than the construction work itself.
        check(school.Declining&&school.SiteWork?.Plot.Kind==Hall.Main,"hall rebuild funded before completion");
        Continue(bed,Year+bed.I("buildMonths")*Month,"rebuild-in-progress");
        check(!school.Declining&&school.Has(Hall.Main),"paid hall rebuild");
        if(FairsEnabled){
            var shops=Make();
            Actor Vendor(World wld,int k){
                var actor=Rich(wld,k,500);actor.Goal=1;actor.Bag.Pills=30;actor.Until=Year;wld.RefreshOffers(actor);return actor;
            }
            var host=Vendor(shops,c);var guests=Enumerable.Range(0,3).Select(_=>Vendor(shops,c)).ToArray();
            Shopper(shops,c+6);shops.CheckFairs();check(shops.Fairs.Count==0,"four sellers, buyer at six li");
            Shopper(shops,c-5);shops.CheckFairs();check(shops.Fairs.Single().Open,"natural market includes fifth at five li");
            var street=shops.Fairs.Single();
            var rows=street.Counters!.ToArray();
            check(rows.Length==4&&rows.Select(r=>r.Bay).Distinct().Count()>=2&&rows.Any(r=>r.North)&&rows.Any(r=>!r.North)&&
                rows.Select(r=>r.Middle).Distinct().Count()==1&&rows.All(r=>shops.Get(r.Seller) is {} a&&
                    a.Site==street.Site&&a.X==r.X&&a.Y==r.Y),"four actual vendors with staggered frontage on both sides");
            int middle=rows[0].Middle;
            for(int lane=-1;lane<=1;lane++){
                int y=middle+lane*FairCounter.Lane;
                check(shops.GroundClear(0,rows.Min(r=>r.X)-24,y,rows.Max(r=>r.X)+24,y),"continuous clear market lane "+lane);
            }
            var oldPitch=rows.First(r=>r.Seller==guests[0].Id);
            shops.SetConsignment(guests[0],false);
            var replacement=Vendor(shops,c);
            shops.CheckFairs();
            check(street.Counters!.Contains(oldPitch with{Seller=replacement.Id})&&
                rows.Where(r=>r.Seller!=guests[0].Id).All(street.Counters!.Contains),"fill empty pitch without shuffling survivors");
            shops.SetConsignment(replacement,false);
            foreach(var q in guests)shops.SetConsignment(q,false);
            shops.CheckFairs();check(shops.Fairs.Single().Stalls.SetEquals([host.Id]),"one stall keeps the fair alive");
            shops.SetConsignment(host,false);shops.CheckFairs();check(!shops.Fairs.Any(t=>t.Site==host.Site),"last merchant closes");
            var plan=Make();var convener=Vendor(plan,c);Vendor(plan,c);
            check(plan.PlanFair(convener),"invitation sent");plan.Advance(3*Month);
            check(!plan.Fairs.Single().Open,"two cannot open");Shopper(plan,c);plan.CheckFairs();
            check(plan.Fairs.Single().Open,"host and two actual arrivals open");
            Continue(plan,Month,"fair");
            Actor Shopper(World wld,int cell){
                var a=wld.SpawnAt(0,cell);a.Bag=new();a.Sword=a.Boat=0;a.Stones=1000;a.Goal=2;a.Until=Year;wld.RefreshOffers(a);return a;
            }
            var buyersOnly=Make();
            var buyers=Enumerable.Range(0,5).Select(_=>Shopper(buyersOnly,c)).ToArray();
            check(buyers.All(q=>!buyersOnly.HasFairGoods(q)&&!buyersOnly.PlanFair(q)),"empty-handed buyers cannot invite");
            buyersOnly.CheckFairs();check(buyersOnly.Fairs.Count==0,"five buyers alone do not open a fair");
            var stock=Vendor(buyersOnly,c);stock.Bag=new(){Pills=30};stock.Sword=stock.Boat=0;buyersOnly.RefreshOffers(stock);
            stock.Bag.Pills=0;check(!buyersOnly.HasFairGoods(stock)&&!buyersOnly.PlanFair(stock),"stale consignment is not inventory");
            stock.Bag.Pills=30;buyersOnly.RefreshOffers(stock);buyersOnly.CheckFairs();
            check(buyersOnly.Fairs.Single().Stalls.SetEquals([stock.Id]),"legitimate seller and visiting buyers");
            buyersOnly.SetConsignment(stock,false);check(buyersOnly.Fairs.Count==0&&!buyersOnly.PlanFair(stock),"withholding last lot closes immediately");
            stock.Bag.Pills=1;buyersOnly.SetConsignment(stock,true);buyersOnly.CheckFairs();
            var stockRows=new List<World.MarketLine>();buyersOnly.ReadMarket(buyers[0],stockRows);
            check(buyersOnly.Fairs.Single().Open&&stockRows.Single().Total==1,"one item reopens");
            var quote=stockRows.Single();
            check(buyersOnly.BuyPosted(buyers[0],quote.Product,quote.Price)&&buyers[0].Bag.Pills==1&&
                buyersOnly.Fairs.Count==0,"last actual item sold closes the fair");
            var awayFair=new World(418,0,rules,config,[Map(),Map(1)]);var starter=Vendor(awayFair,c);starter.Bag=new(){Pills=30};starter.Sword=starter.Boat=0;awayFair.RefreshOffers(starter);Shopper(awayFair,c);Shopper(awayFair,c);
            var streetTrees=awayFair.Trees(0);var otherTrees=awayFair.Trees(1);
            check(awayFair.PlanFair(starter),"invitation from owner with stock");
            check(awayFair.Trees(0)==streetTrees&&awayFair.Trees(1)==otherTrees,"a planned fair clears no trees");
            awayFair.Tick=awayFair.Fairs.Single().Opens;starter.Bag.Pills=0;awayFair.CheckFairs();
            check(awayFair.Fairs.Count==0,"inviter ran out before opening");
            starter.Bag.Pills=30;awayFair.RefreshOffers(starter);check(awayFair.PlanFair(starter),"fresh invitation after restocking");
            awayFair.Tick=awayFair.Fairs.Single().Opens;awayFair.CheckFairs();
            check(awayFair.Fairs.Single().Open&&awayFair.Fairs.Single().Stalls.SetEquals([starter.Id]),"two buyers may join a real seller");
            var openTrees=awayFair.Trees(0);
            check(openTrees!=streetTrees&&awayFair.Trees(1)==otherTrees,"opening stalls only refreshes their own map");
            awayFair.SetConsignment(starter,false);
            check(awayFair.Fairs.Count==0&&awayFair.Trees(0)!=openTrees&&awayFair.Trees(1)==otherTrees,
                "removing the last stall only refreshes its own map");
            var grounds=Make();var landOwner=Rich(grounds,c,3000);
            check(grounds.FoundSect(landOwner),"test sect territory");var marketSchool=grounds.Sects[landOwner.Site];
            var localVendor=Vendor(grounds,c+7);marketSchool.Permits.Add(localVendor.Id);
            check(marketSchool.Land.Contains(c+7)&&!grounds.PlanFair(localVendor),"permit does not allow a market on sect land");
            for(int i=1;i<5;i++)Shopper(grounds,c+7);
            grounds.CheckFairs();check(grounds.Fairs.Count==0,"seller and four paying buyers inside sect bounds cannot open");
            Vendor(grounds,c+12);
            grounds.CheckFairs();check(grounds.Fairs.Count==1&&grounds.Cell(grounds.Fairs.Single().Site)==c+12,"market just outside sect territory");
            grounds.LayClaim(marketSchool,13,-1);check(grounds.Fairs.Count==0,"annexation closes a fair immediately");
            grounds.CheckFairs();check(grounds.Fairs.Count==0,"annexed stalls stay closed");

            var drop=Make();
            for(int i=0;i<100;i++)drop.SpawnAt(0,c-5-5*w+i%10+i/10*w);
            check(drop.People.Any(drop.HasFairGoods)&&!drop.People.Any(drop.CanSetStall),"birth talismans can be offered but cannot start a fair");
            bool opened=false;
            for(int tick=0;tick<Month;tick++){
                drop.Advance(1);
                opened|=drop.Fairs.Count!=0||drop.People.Any(a=>a.Why.Contains("赶集"));
            }
            check(!opened,"no opening, including transient fairs or forced trips, on first month");
            var small=Make();var sellerOfPaper=Vendor(small,c);sellerOfPaper.Bag=new();
            sellerOfPaper.Type=14;sellerOfPaper.Values=[50,50,0,100,0,100,50,50];
            sellerOfPaper.Bag.AddPaper(Design.Fire,0,0);small.RefreshOffers(sellerOfPaper);
            var paperBuyers=Enumerable.Range(0,4).Select(i=>Shopper(small,c)).ToArray();
            foreach(var customer in paperBuyers){customer.Type=8;customer.Values=[50,50,100,0,100,0,50,50];}
            small.CheckFairs();
            check(small.HasFairGoods(sellerOfPaper)&&!small.PlanFair(sellerOfPaper)&&small.Fairs.Count==0&&
                small.SeekGoods(paperBuyers[0])&&paperBuyers[0].Bag.Papers.Single().Count==1,"one cheap posting sells directly, without a fair");
            sellerOfPaper.Bag.AddPaper(Design.Fire,0,0,small.I("fairValue"));small.RefreshOffers(sellerOfPaper);
            small.Tick=Month;small.CheckFairs();
            check(small.Fairs.Count==1,"combined base value admits a batch of inexpensive papers");
            sellerOfPaper.Bag.Papers.Single().Count=1;small.RefreshOffers(sellerOfPaper);small.CheckFairs();
            check(!small.CanSetStall(sellerOfPaper)&&small.Fairs.Single().Stalls.Contains(sellerOfPaper.Id),"seller may finish the last paper");
            var cold=Make();var onlyPills=Vendor(cold,c);onlyPills.Bag=new(){Pills=30};cold.RefreshOffers(onlyPills);
            var crowd=Enumerable.Range(1,4).Select(i=>Shopper(cold,c+i)).ToArray();
            foreach(var customer in crowd)customer.Stones=10;
            cold.CheckFairs();check(cold.Fairs.Count==0&&crowd.All(a=>cold.FairInterest(a,onlyPills)==0),"unaffordable pills attract no customers");
            foreach(var customer in crowd)customer.Stones=1000;
            crowd[0].Reserved=999;cold.CheckFairs();
            check(cold.Fairs.Count==0,"reserved funds cannot be used to qualify a buyer");
            crowd[0].Reserved=0;crowd[0].Act=Work.Meditate;cold.CheckFairs();
            check(cold.Fairs.Count==0&&crowd[0].Act==Work.Meditate,"do not interrupt meditation to make five");
            crowd[0].Act=Work.Rest;crowd[0].Bag.Pills=cold.PillCount(crowd[0]);cold.CheckFairs();
            check(cold.Fairs.Count==0,"rich buyer with enough pills does not want an extra dose");
            crowd[0].Bag.Pills=0;cold.CheckFairs();
            check(cold.Fairs.Single().Open&&crowd.All(a=>!a.Moving),"news of a fair does not force departures");
            var nearby=Vendor(cold,c-5);
            check(!cold.PlanFair(nearby),"no adjacent invitation within five li of an open fair");
            cold.Apply(rules,new(config){["fairVisit"]=0});
            check(!cold.ConsiderFair(crowd[0])&&!crowd[0].Moving,"zero visit setting leaves remote buyers in place");
            cold.Apply(rules,new(config){["fairVisit"]=100,["risk"]=0});
            var infoBefore=Storage.Hash(cold);
            check(cold.StallSummary(onlyPills).Contains("筑基丹 × 30")&&Storage.Hash(cold)==infoBefore,"live goods summary does not mutate the world");
            check(cold.ConsiderFair(crowd[0])&&crowd[0].Target==onlyPills.Site,"a nearby motivated customer travels to the seller");
            var resumed=Continue(cold,Month,"fair-trip");
            check(resumed.Get(crowd[0].Id)!.Bag.Pills==1&&resumed.Get(onlyPills.Id)!.Shop.Sales>0,"arrival buys the advertised item after reloading");
            var lanes=Make();lanes.Apply(rules,new(config){["fairVisit"]=100,["risk"]=0});
            var front=Vendor(lanes,c);front.Bag=new(){Pills=30};lanes.RefreshOffers(front);
            for(int j=1;j<=4;j++)Shopper(lanes,c+j);
            lanes.CheckFairs();
            var follow=Vendor(lanes,c-w);follow.Goal=2;follow.Bag=new(){Pills=30};lanes.RefreshOffers(follow);
            check(lanes.ConsiderFair(follow)&&follow.Target==front.Site&&lanes.Fairs.Count==1,"stocked newcomer chooses the existing street");
            var again=Continue(lanes,Month*2,"join-row");var joined=again.Fairs.Single();
            check(joined.Counters is {Count:2} pair&&pair[0].North==pair[1].North&&
                Math.Abs(pair[0].Bay-pair[1].Bay)==FairCounter.Pitch&&Math.Abs(pair[0].X-pair[1].X)>=30&&
                joined.Stalls.SetEquals([front.Id,follow.Id]),"seller arrives in person and opens next door");
            var invite=Make();invite.Apply(rules,new(config){["fairVisit"]=100,["risk"]=0});
            var sender=Vendor(invite,c);sender.Bag=new(){Pills=30};invite.RefreshOffers(sender);
            var guestA=Shopper(invite,c+1);var guestB=Shopper(invite,c-1);var sleeping=Shopper(invite,c+w);
            foreach(var invitedGuest in new[]{guestA,guestB,sleeping})sender.Links[invitedGuest.Id]=new Bond{Like=70};
            sleeping.Act=Work.Meditate;sleeping.Until=2*Year;
            check(invite.PlanFair(sender)&&invite.FieldMail.Count(l=>l.Inviter==sender.Id)==2&&
                invite.FieldMail.All(l=>l.To!=sleeping.Id),"direct invitations go to both interested friends, never interrupt practice");
            var replies=Continue(invite,3*Month,"invitation");
            check(replies.Fairs.Single().Open&&replies.Get(guestA.Id)!.Site==sender.Site&&replies.Get(guestB.Id)!.Site==sender.Site&&
                replies.Get(sleeping.Id)!.Act==Work.Meditate,"read, travel, arrive and open a three-person invited fair");
            var rivals=Make();
            for(int i=0;i<6;i++){var rival=Vendor(rivals,c);rival.Bag=new(){Pills=30};rivals.RefreshOffers(rival);}
            rivals.CheckFairs();check(rivals.Fairs.Count==0,"six merchants with identical wares and no buyer cannot open");
            check(rivals.PlanFair(rivals.People[0])&&!rivals.PlanFair(Vendor(rivals,c+5)),"pending invitation reserves the same radius");
            rivals.Tick=rivals.Fairs.Single().Opens;rivals.CheckFairs();
            check(!rivals.Fairs.Single().Open,"three or more attendees without compatible demand cannot open an invitation");
            foreach(var (key,value) in new[]{("fairValue",1),("fairVisit",105)}){
                bool rejected=false;
                try{rules.Validate(new(config){[key]=value});}catch(InvalidDataException){rejected=true;}
                check(rejected,key+" validated");
            }
        }
        for(int grade=0;grade<4;grade++)for(int size=0;size<3;size++){
            var d=Mountain(grade,size);var pit=d.Mines.Values.Single();int scale=3+size;
            check(pit.Capacity==new[]{9,6,3,1}[grade]*scale&&pit.Full==new[]{800,400,160,40}[grade]*scale*Year&&
                d.MineYield(d.SpawnAt(0,c+1),pit)==40*(1<<grade),"capacity reserve output "+grade+"/"+size);
        }
        var exhausted=Mountain();var shaft=exhausted.Mines.Values.Single();shaft.Remaining=1;
        var digger=exhausted.SpawnAt(0,c+1);exhausted.QueueShift(digger,shaft,true);exhausted.Advance(1);
        digger.Until=20*Year;exhausted.Advance(10*Year-1);
        check(shaft.Remaining==0&&shaft.Workers.Count==0&&shaft.Refill==exhausted.Tick+1,"depleted without gradual renewal");
        Continue(exhausted,1,"renew");check(shaft.Remaining==shaft.Full,"ten year refill in full");
        var busy=Mountain(3,0);var target=busy.Mines.Values.Single();
        Actor Arrive(int k){
            var a=Rich(busy,k);if(!busy.FoundSect(a))throw new Exception("test leader did not found");
            a.Until=5000;return a;
        }
        void AtMouth(Actor a){
            a.Step=null;a.Site=target.Mouth;(a.X,a.Y)=busy.Maps[0].Point(c+1);
            a.FromX=a.ToX=a.X;a.FromY=a.ToY=a.Y;busy.RefreshOffers(a);
        }
        var red=Arrive(c-22);var blue=Arrive(c+22);var green=Arrive(c+w*22);var gold=Arrive(c-w*22);
        var one=busy.Leads(red)!;var two=busy.Leads(blue)!;var three=busy.Leads(green)!;var four=busy.Leads(gold)!;
        check(!busy.RaiseFlag(red,target),"no remote flag");
        var local=busy.SpawnAt(0,c+1);busy.QueueShift(local,target,false);busy.Advance(1);
        AtMouth(red);AtMouth(blue);AtMouth(green);AtMouth(gold);
        check(local.InMine==target.Site&&busy.RaiseFlag(red,target)&&local.Percent==0&&!one.Land.Contains(c),"started freelance shift protected, flag gives no territory");
        target.Replies.Add(new(two.Site,one.Site,red.Id,true,4000));
        check(busy.ApplyJoint(two,target)&&busy.RaiseFlag(blue,target),"unanimous joint arrival");
        target.Replies.Add(new(three.Site,one.Site,red.Id,true,4000));
        target.Replies.Add(new(three.Site,two.Site,blue.Id,false,3000));
        check(!busy.RaiseFlag(green,target),"one refusal blocks entry");
        target.Replies.RemoveAt(target.Replies.Count-1);target.Replies.Add(new(three.Site,two.Site,blue.Id,true,4000));
        check(busy.RaiseFlag(green,target)&&target.Manager==one.Site,"first flag retains management");
        var next=busy.SpawnAt(0,c+1);next.Stones=100;next.Until=5000;
        check(!busy.QueueShift(next,target,false)&&busy.QueueShift(next,target,true)&&busy.QueueShift(red,target,true)&&busy.QueueShift(blue,target,true),"freelancer quote required");
        target.Last=one.Site;
        for(int i=0;i<Month&&target.Workers.Count<3;i++)busy.Advance(1);
        check(target.Workers.SequenceEqual([local.Id,blue.Id,red.Id])&&next.QueueMine<0&&next.InMine<0&&target.Queue.Count==0,"rotating priority decides this shift only");
        busy.RemoveFlag(one,target);check(target.Manager==-1&&target.Quote>0,"equal power consultation retains price");
        next.Until=5000; // The second application below is explicit.
        busy.FinishShift(local,target);WaitForExit(busy,local);local.Until=5000;
        AtMouth(next);check(busy.QueueShift(next,target,true),"freelancer applies again after a vacancy");
        for(int i=0;i<Month&&next.InMine<0;i++)busy.Advance(1);
        check(next.InMine==target.Site,"returning freelancer takes the place vacated at the exit");
        int agreed=next.Percent;next.ShiftStones=100;busy.FinishShift(next,target);
        WaitForExit(busy,next);
        check(next.Cargo.Single().Recipient<0&&next.Cargo[0].Amount==agreed,"waiting cargo retained by miner");
        next.Until=5000;Continue(busy,Month,"handoff");int former=target.Manager;
        check(former>=0&&next.Cargo.Single().Recipient==former,"recipient locked on succession");
        var wanderer=busy.SpawnAt(0,c+1);wanderer.Stones=100;busy.QueueShift(wanderer,target,true);
        for(int i=0;i<Month&&wanderer.InMine<0;i++)busy.Advance(1);
        AtMouth(green);AtMouth(gold);
        check(wanderer.InMine==target.Site,"freelancer started before takeover");int oldQuote=wanderer.Percent;target.Guards.Add(green.Id);
        // Fork before promotion so both sides still have to contest the entrance.
        {
            var dispute=Storage.Decode(Storage.Encode(busy),rules);
            var shaftUnderGuard=dispute.Mines[target.Site];
            var invader=dispute.Get(gold.Id)!;var watcher=dispute.Get(green.Id)!;
            int[] formerFlags=[..shaftUnderGuard.Flags];
            check(!dispute.RaiseFlag(invader,shaftUnderGuard,true)&&invader.Assault==target.Site&&
                invader.Encounter is {Motive:DuelMotive.Spar,Rounds.Count:0}&&watcher.Encounter==invader.Encounter&&
                shaftUnderGuard.Flags.SequenceEqual(formerFlags)&&shaftUnderGuard.Guards.Contains(watcher.Id),
                "an evenly matched guard starts a live spar before any change of mine ownership");
            var peace=Continue(dispute,3,"guard");
            var intruder=peace.Get(gold.Id)!;var contested=peace.Mines[target.Site];
            check(peace.StayDuel(intruder.Encounter!) is {Stayed:true}&&intruder.Assault<0&&intruder.TaskMine<0&&
                contested.Guards.Contains(green.Id)&&contested.Flags.SequenceEqual(formerFlags),
                "stopping the spar leaves the original guard and mining rights intact");
            Continue(peace,1,"guard-truce");
            for(int i=0;i<2*Month&&invader.Encounter!=null;i++)dispute.Advance(1);
            var result=dispute.Duels.Single();
            bool repelled=result.Winner!=invader.Id;
            check(invader.Assault<0&&result.Motive==DuelMotive.Spar&&dispute.DuelRounds>0&&result.Rounds.Count==0&&
                shaftUnderGuard.Flags.SequenceEqual(formerFlags)&&shaftUnderGuard.Guards.Contains(watcher.Id)==repelled&&
                (invader.TaskMine==target.Site&&invader.Seize)==!repelled,
                "only an actual win over a guard permits a fresh takeover attempt");
        }
        busy.Promote(gold,true);
        check(busy.RaiseFlag(gold,target,true)&&target.Flags.SequenceEqual([four.Site])&&target.Guards.Count==0,"overpower guard and replace all flags");
        wanderer.ShiftStones=100;busy.FinishShift(wanderer,target);
        WaitForExit(busy,wanderer);
        var shipment=wanderer.Cargo.Single();
        check(shipment.Amount+shipment.Missing==oldQuote&&shipment.Recipient==four.Site&&next.Cargo.Single().Recipient==former,"change flag honors accepted quote and already exited shipment");
        Continue(busy,Year,"takeover");
        var brushWorld=Make();var brush=new TerrainBrush(brushWorld,0);
        check(brush.PlaceOre(c,0,0),"first painted mine");brush.End();
        check(brush.PlaceOre(c+2,3,2)&&brush.Additions.Select(x=>x.Entrance).Distinct().Count()==2,"manual peaks within 30 use separate entrances");
        brush.End();check(brush.Additions.ToArray().All(d=>!brush.PlaceOre(d.Entrance,2,1)),"both actual entrances already reserved");
        var none=Make();var vacant=none.SpawnAt(0,c);
        vacant.Until=2*Year;none.Apply(rules,new(config){["shopChance"]=0,["artisanRate"]=0});none.Advance(Year);
        check(none.Mines.Count==0&&none.Sects.Count==0&&!vacant.Settled&&vacant.Stones==none.I("purse"),"no synthetic ore or annual grant on empty land");
        var store=Make();var keeper=Rich(store,c);store.FoundSect(keeper);
        var warehouse=store.Sects.Values.Single();warehouse.Pills=10;warehouse.Stones=100;warehouse.Stock.Ore=100;
        int locker=warehouse.Buildings.Single(b=>b.Kind==Hall.Store).Cell(store.Maps[0],keeper.Site);
        var water=(byte[])land.Clone();water[locker]=0;store.Reshape(0,water);
        check(warehouse.Has(Hall.Main)&&!warehouse.Has(Hall.Store)&&warehouse.Stones==0&&warehouse.Pills==0&&warehouse.Stock.Ore==0&&store.Estates.Count==0,"drowned store destroys contents without salvage");
        Continue(store,Month,"store");
        var hillside=Mountain();var visitor=Rich(hillside,c+2,200);
        var summit=hillside.Locate(0,c);
        check(!hillside.CanBuild(visitor,summit)&&hillside.Next(visitor,summit)<0,"no foot route to bare summit");
        hillside.GiveSword(visitor);
        check(hillside.CanBuild(visitor,summit)&&hillside.Next(visitor,summit)==summit&&hillside.GuideWalk(visitor,0,c)=="","fly to summit");
        Continue(hillside,1,"flight");
        var adjusted=Mountain(0,1);var miner2=Rich(adjusted,c+1,0);var mineral=adjusted.Mines.Values.Single();
        adjusted.Apply(rules,new(config){["yield0"]=1.5});
        adjusted.QueueShift(miner2,mineral,false);adjusted.Advance(150);
        WaitForExit(adjusted,miner2);
        check(miner2.Stones==60&&mineral.Full-mineral.Remaining==150,"yield scales independently from work");
        var slow=Make();var wet=slow.SpawnAt(0,c);
        slow.Apply(rules,new(config){["swimCost"]=.5});slow.Reshape(0,new byte[w*w]);slow.Advance(20);
        check(wet.Water is {Stamina:0,Health:100},"configurable exhaustion time");
        Continue(slow,10,"drown");
        var rescue=Make();var swimmer2=rescue.SpawnAt(0,c);var helper=Rich(rescue,c+5);
        rescue.GiveSword(helper);var lake=(byte[])land.Clone();
        foreach(var (l,r) in TerrainBrush.Rows(rescue.Maps[0],c,3))Array.Fill(lake,(byte)0,l,r-l+1);
        rescue.Reshape(0,lake);
        swimmer2.Water!.Help=[new(helper.Id,rescue.Tick+1,helper.Site)];
        swimmer2.Water.Health=5000;rescue.Advance(1);
        check(swimmer2.Water!=null&&swimmer2.Rescue is {Mode:Way.Sword} launch&&launch.Reach>rescue.Tick&&helper.Rescuing==swimmer2.Id,"rescue requires actual travel time");
        Continue(rescue,(int)(swimmer2.Rescue!.Land-rescue.Tick),"rescue");
        check(swimmer2.Water==null&&swimmer2.Site==helper.Site,"flier brought swimmer to bank");
        (World world,Actor victim,Actor pilot) ShoreCase(Way mode,int limit=10){
            var water=Make();
            var victim=water.SpawnAt(0,c);var pilot=water.SpawnAt(0,c+5);
            water.Apply(rules,new(config){["swordRange"]=limit,["boatRange"]=limit,["escape2"]=limit});
            if(mode==Way.Escape){water.Promote(pilot,true);water.Promote(pilot,true);}
            if(mode==Way.Boat)water.GiveBoat(pilot);
            if(mode==Way.Sword)water.GiveSword(pilot);
            pilot.Until=200;
            var pool=(byte[])land.Clone();
            for(int j=0;j<pool.Length;j++)if(water.Maps[0].DistanceSquared(j,c)<25)pool[j]=0;
            water.Reshape(0,pool);
            victim.Water!.Stamina=0;victim.Water.Health=500;
            return (water,victim,pilot);
        }
        var (noAir,sink,bystander)=ShoreCase(Way.Road);
        check(sink.Water!.Help.Count==0,"no invitation for wading rescue");
        sink.Water.Help.Add(new(bystander.Id,1,bystander.Site));
        noAir.Advance(12);
        check(sink.Rescue==null&&!bystander.BusyField&&sink.Water.Health==380&&noAir.Cell(sink.Site)==c,
            "stale reply without flight rejected and exhausted swimmer cannot drift to shore");
        foreach(var mode in new[]{Way.Escape,Way.Sword,Way.Boat}){
            var (shortTrip,waiting,limited)=ShoreCase(mode,9);
            check(waiting.Water!.Help.Count==0,"one way enough but not round trip "+mode);
            shortTrip.GiveBoat(limited);shortTrip.GiveSword(limited);
            waiting.Water.Help=[new(limited.Id,1,limited.Site)];
            shortTrip.Advance(1);check(waiting.Rescue==null&&limited.Rescuing==0,"flight budgets cannot be combined "+mode);
            var (air,drenched,pilot)=ShoreCase(mode);
            drenched.Water!.Help=[new(pilot.Id,1,pilot.Site)];
            air.Advance(1);
            var ride=drenched.Rescue!;
            check(ride.Mode==mode&&ride.Span==5&&ride.Left(air.Tick)==10&&pilot.BusyField&&
                !OpenShop(pilot)&&air.GuideWalk(pilot,0,c+6)!="","single mode locked on launch "+mode);
            int healthAtContact=500-10*(1+ride.Travel);
            Continue(air,ride.Travel,"out-"+mode);
            check(ride.Step(air.Tick)==RescueStep.Reach&&ride.Left(air.Tick)==5&&drenched.Water.Health==healthAtContact&&
                air.Where(pilot)==air.Where(drenched),"at victim before boarding "+mode);
            Continue(air,4,"hand-"+mode);
            check(ride.Step(air.Tick)==RescueStep.Lift&&drenched.Water.Health==healthAtContact-30,"grip interrupts drowning "+mode);
            Continue(air,7,"lift-"+mode);
            check(ride.Step(air.Tick)==RescueStep.Return&&drenched.Water.Health==healthAtContact-30&&drenched.Site!=pilot.Site,
                "lifting takes time and shore is not reached "+mode);
            air.Advance(4);
            check(air.Where(pilot)==air.Where(drenched)&&air.MotionAt(drenched).Airborne&&ride.Left(air.Tick) is >0 and <5,
                "shared return remaining range "+mode);
            Continue(air,(int)(ride.Land-air.Tick),"aboard-"+mode);
            check(drenched.Water==null&&pilot.Site==drenched.Site&&ride.Left(air.Tick)==0&&
                !pilot.BusyField&&drenched.Rescue==null,"set down only at shore "+mode);
            check(air.FlightLeft(pilot,mode)==0&&drenched.ToolSpent==0&&drenched.EscapeSpent==0,
                "helper alone pays for both legs and lands empty "+mode);
        }
        var (choice,caller,volunteer)=ShoreCase(Way.Sword);
        choice.GiveBoat(volunteer);volunteer.PreferBoat=true;
        var other=choice.SpawnAt(0,c+5);choice.GiveSword(other);
        caller.Water!.Help=[new(other.Id,1,other.Site),new(volunteer.Id,1,volunteer.Site)];
        choice.Advance(1);
        check(caller.Rescue?.Mode==Way.Boat&&other.Rescuing==0&&volunteer.Rescuing==caller.Id,"one pilot uses preferred tool");
        caller.Water.Health=10;choice.Advance(1);
        check(choice.Get(caller.Id)==null&&volunteer.Rescuing==0,"death before contact releases pilot");
        var report=Mountain();var informer=Rich(report,c+25);report.FoundSect(informer);
        var guild=report.Leads(informer)!;var peer=report.SpawnAt(0,c+25);report.Admit(guild,peer);
        var source=report.Mines.Values.Single();var dispatch=new MineNews(source.Site,source.Mouth,source.Grade,-1,report.Tick,[]);
        report.FieldMail.Add(new(informer.Id,report.Tick+4,Mine:dispatch,Report:guild.Site));report.Advance(3);
        check(guild.Intel.Count==0&&peer.Prospects.Count==0,"no omniscient report before arrival");
        Continue(report,1,"report");
        var bulletin=report.FieldMail.Single(l=>l.Bulletin==guild.Id&&l.To==peer.Id&&l.Mine?.Site==source.Site);
        check(guild.Intel.ContainsKey(source.Site)&&bulletin.Due>report.Tick&&!peer.Prospects.ContainsKey(source.Site),
            "sect receives the dispatch and sends a bulletin without revealing the mine in advance");
        Continue(report,(int)(bulletin.Due-report.Tick),"mine-bulletin");
        check(peer.Prospects.ContainsKey(source.Site),"a disciple learns of the mine on delivery");
        var encounters=Make();var fixedObserver=encounters.SpawnAt(0,c);fixedObserver.Until=Year*5;
        var traveler=Rich(encounters,c+4);traveler.Hidden=true;
        check(!encounters.Detect(fixedObserver,traveler)&&fixedObserver.Pierced.ContainsKey(traveler.Id),"concealed visitor detected once");
        check(encounters.GuideWalk(traveler,0,c+14)=="","hidden target moves, observer remains still");
        encounters.Advance(traveler.Until-encounters.Tick);
        check(!fixedObserver.Pierced.ContainsKey(traveler.Id),"only moving target left radius, roll cleared");
        // The slower return spans multiple monthly sight passes. Promote
        // before re-entry so the first new check already uses the new rank.
        encounters.Promote(fixedObserver,true);encounters.Promote(fixedObserver,true);
        encounters.Advance(traveler.Until-encounters.Tick);
        traveler.Hidden=true;check(encounters.Detect(fixedObserver,traveler),"return to range permits new roll");
        var supply=Make();var solo=supply.SpawnAt(0,c);double alone=supply.Rate(solo);
        for(int i=0;i<99;i++)supply.SpawnAt(0,c);
        check(supply.Rate(solo)==alone,"100 meditators do not diminish aura");
        CaveMarketTests.Run(rules,check);
        var natural=new World(418,0,rules,maps:[Region.Generate(418,0,128,128)]);
        var map=natural.Maps[0];var actual=natural.Mines.Values.ToList();
        check(actual.Count>0&&actual.All(i=>actual.All(j=>i==j||map.DistanceSquared(natural.Cell(i.Site),natural.Cell(j.Site))>=900)),"natural spacing");
        natural.SpawnAt(0,map.FindLand(20));
        natural.Advance(60*Year);
        Console.WriteLine($"NATURAL year 60 residents={natural.People.Count} mines={natural.Mines.Count} mined={natural.Mines.Values.Sum(m=>m.Full-m.Remaining)} ticks caves={natural.Caves.Count} sects={natural.Sects.Count} rank1+={natural.People.Count(p=>p.Rank>0)} social={natural.People.Count(p=>p.Links.Count>0)} sales={natural.People.Sum(p=>p.Shop.Sales)}");
        Continue(natural,2*Year,"natural");
    }
}
