using WenXian.Sim;
using static WenXian.Sim.World;

static class MineTrafficTests {
    public static void Run(Rules rules,Action<bool,string> check){
        const int n=96,peak=n*48+47;
        World Field(bool islands=false){
            var ground=Enumerable.Repeat((byte)Ground.Grass,n*n).ToArray();
            ground[peak]=(byte)Ground.Peak;
            if(islands)for(int j=0;j<n*n;j++)if(j%n is >=58 and <65)ground[j]=(byte)Ground.Sea;
            var map=Region.Generate(315,0,n,n,pixels:ground);
            map.Manual.Add(new(peak,peak+1,3,0));
            return new World(418,0,rules,new(rules.Default){
                ["visitors"]=0,["risk"]=0,["sectChance"]=0,["settle"]=0,["shopChance"]=0,
                ["artisanRate"]=0,["insight"]=0,["courtShare"]=0
            },[map]);
        }
        World Reload(World w)=>Storage.Decode(Storage.Encode(w),rules);

        Sect Found(World w,int cell){
            var leader=w.SpawnAt(0,cell);w.Promote(leader,true);leader.Stones=1000;leader.Until=5*Year;
            check(w.FoundSect(leader),"founded court with a working treasury");
            return w.Leads(leader)!;
        }
        // The same distance in four directions gives four genuine landings on
        // the same tick. A small top-grade mine has just three work positions.
        {
            var w=Field();var m=w.Mines.Values.Single();var s=Found(w,peak+22);
            var map=w.Maps[0];int k=s.Buildings.Single(b=>b.Kind==Hall.Store).Cell(map,s.Site);
            int vault=w.Locate(0,k);
            var team=new List<(Actor person,Cargo bill)>();
            foreach(int d in new[]{10,-10,10*n,-10*n}){
                var a=w.SpawnAt(0,k+d);a.Stones=0;w.GiveBoat(a);
                var bill=new Cargo(m.Site,s.Site,20+a.Id,10+a.Id,0,0);
                a.Cargo.Add(bill);team.Add((a,bill));
                check(w.DeliverCargo(a,bill)&&a.Moving&&a.Target==vault&&a.AirStep==0,"take off for the actual store");
            }
            long land=team[0].person.Until;
            check(team.Count>m.Capacity&&team.All(t=>t.person.Until==land),"more simultaneous arrivals than mining positions");
            w.Advance(land-1);
            check(s.Stones==0&&team.All(t=>t.person.Stones==0&&t.person.Cargo.Single()==t.bill),
                "nothing paid on approach");
            var copy=Reload(w);
            w.Advance(1);copy.Advance(1);
            check(s.Stones==team.Sum(t=>t.bill.Amount)&&team.All(t=>t.person.Cargo.Count==0&&
                t.person.Site==vault&&t.person.Stones==t.bill.Wage&&w.IndoorAt(t.person)==null&&
                t.person.Unloading==null&&t.person.History.Any(f=>f.Type==Deed.Craft&&f.Tick==land&&f.Where==vault)),
                "everyone enters, delivers, takes their wage and exits on the landing tick");
            check(team.All(t=>t.person.Since==land&&t.person.Until>land&&
                (t.person.Moving||t.person.Mind.Recent.FirstOrDefault()?.Tick==land)&&
                !w.DeliverCargo(t.person,t.bill)),"no mandatory stay or double collection after handover");
            check(Storage.Hash(w)==Storage.Hash(copy),"simultaneous handovers match a save one tick before landing");
        }
        {
            var w=Field();var m=w.Mines.Values.Single();var s=Found(w,peak+22);
            var map=w.Maps[0];int k=s.Buildings.Single(b=>b.Kind==Hall.Store).Cell(map,s.Site);
            map.Cells[k]=(byte)Ground.Peak;map.Steps.Add(k);
            var p=w.SpawnAt(0,peak+6);p.Stones=0;w.GiveSword(p);
            p.X=p.FromX=p.ToX=p.X+7;p.Y=p.FromY=p.ToY=p.Y+2;
            var start=w.MotionAt(p);
            var load=new Cargo(m.Site,s.Site,56,24,0,0);p.Cargo.Add(load);
            check(w.DeliverCargo(p,load)&&p.AirStep==0&&p.Footpath![^1]==k&&w.MotionAt(p).Airborne&&
                w.MotionAt(p).X==start.X&&w.MotionAt(p).Y==start.Y,"fly from the real off-centre foot to a paved mountain store");
            w.Advance(2);var copy=Reload(w);
            long remaining=p.Until-w.Tick;w.Advance(remaining);copy.Advance(remaining);
            check(s.Stones==56&&p.Stones==24&&p.Cargo.Count==0&&Storage.Hash(w)==Storage.Hash(copy),
                "mountain store settles once and restores the same airborne path");
        }
        {
            var w=Field();var m=w.Mines.Values.Single();var s=Found(w,peak+16);
            m.Manager=s.Site;m.Flags.Add(s.Site);m.Quote=1;
            var p=w.SpawnAt(0,peak+1);p.TaskMine=m.Site;p.Until=1;
            for(int i=0;i<10;i++){
                var q=w.SpawnAt(0,peak+26+i);q.Until=Year;
                q.Cargo.Add(new(m.Site,s.Site,1,0,0,0));
            }
            w.Advance(2);
            check(p.InMine==m.Site&&m.Workers.Count==1,"outstanding deliveries do not close an available shift");
        }
        {
            var w=Field();var m=w.Mines.Values.Single();var s=Found(w,peak+16);
            var p=w.SpawnAt(0,peak+3);p.Stones=0;p.MineRetryAt=1;p.Until=1;
            var load=new Cargo(m.Site,s.Site,42,18,0,0);p.Cargo.Add(load);
            for(int i=0;i<8;i++){
                var a=w.SpawnAt(0,peak+7+i);w.Promote(a,true);a.Until=Year;
                if(!w.Admit(s,a))throw new Exception("pilot fixture");
                w.GiveBoat(a);
            }
            w.Advance(1);
            check(p.Rescue?.Store!=null,"a willing member flies out after a failed delivery");
            var f=p.Rescue!;var pilot=w.Get(f.Helper)!;
            check(pilot.Boat!=0&&p.Boat==0&&f.Span+f.ReturnSpan<=f.Range&&f.Span!=f.ReturnSpan&&
                w.MotionAt(pilot).Airborne&&!w.MotionAt(p).Airborne,"the pilot covers both unequal legs on their own equipment");
            var interrupted=Reload(w);
            interrupted.Die(interrupted.Get(f.Helper)!,"接应中断测试");
            check(interrupted.Get(p.Id) is {Rescue:null,Stones:0} held&&held.Cargo.Single()==load&&
                interrupted.Sects[s.Site].Stones==pilot.Stones,"interrupted pickup leaves the load unpaid, only the pilot's estate goes to the court");
            w.Advance(f.Aboard-w.Tick+1);
            var copy=Reload(w);var foot=w.MotionAt(p);var other=w.MotionAt(pilot);
            check(foot.Airborne&&foot.X==other.X&&foot.Y==other.Y&&p.Cargo.Single()==load&&s.Stones==0,
                "the miner travels with the pilot and the load remains unpaid");
            w.Advance(f.Land-w.Tick);copy.Advance(f.Land-copy.Tick);
            check(p.Rescue==null&&pilot.Rescuing==0&&p.Site==f.Bank&&p.Cargo.Count==0&&s.Stones==42&&
                p.Stones==18&&p.Since==f.Land&&w.IndoorAt(p)==null&&Storage.Hash(w)==Storage.Hash(copy),
                "only the miner earns the wage, clears the door and resumes activity on landing");
        }
        // Removing a bridge can invalidate the middle of an otherwise correct
        // delivery route. Check both banks and a traveller still on the span.
        foreach(int stage in new[]{0,1,2}){
            var w=Field(true);var m=w.Mines.Values.Single();var s=Found(w,peak+31);
            var map=w.Maps[0];int row=48*n;
            for(int x=58;x<65;x++){map.Bridges.Add(row+x);map.Steps.Add(row+x);}
            map.ResetLand();
            var p=w.SpawnAt(0,peak+3);p.Stones=0;
            var load=new Cargo(m.Site,s.Site,28,12,0,0);p.Cargo.Add(load);
            check(w.DeliverCargo(p,load)&&p.Moving&&p.Footpath!.Any(map.Bridges.Contains),"walk an actual bridge to the treasury");
            int Column(){var at=w.MotionAt(p);return map.CellAt(at.X,at.Y)%n;}
            for(int i=0;stage>0&&Column()<(stage==1?60:66)&&i<Year&&p.Moving;i++)w.Advance(1);
            var foot=w.MotionAt(p);
            check(p.Moving&&(stage==0?Column()<58:stage==1?Column() is >=58 and <65:Column()>=65),
                "bridge retirement occurs at the chosen stage");
            w.RebuildPaths(0);
            check(!p.Moving&&p.Footpath==null&&p.Cargo.Single()==load&&s.Stones==0&&p.Stones==0&&
                (stage==1?p.Water!=null:p.Water==null&&p.X==foot.X&&p.Y==foot.Y),
                "a retired bridge never pulls a courier to the store or abandons the bill");
            var copy=Reload(w);w.Advance(1);copy.Advance(1);
            check(Storage.Hash(w)==Storage.Hash(copy),"bridge interruption survives a save and the next tick");
        }
        // Stand on the ore side of a channel. The store is on the other side.
        foreach(int range in new[]{0,5,12,100}){
            var w=Field(true);var m=w.Mines.Values.Single();var s=Found(w,peak+31);
            var p=w.SpawnAt(0,peak+3);p.Stones=0;p.Until=1;
            m.Manager=s.Site;m.Flags.Add(s.Site);m.Quote=10;
            if(range==0){
                p.TaskMine=m.Site;
                w.Advance(1);
                for(int t=0;t<Year&&p.TaskMine>=0;t++)w.Advance(1);
                check(p.InMine<0&&p.QueueMine<0&&p.Cargo.Count==0&&p.TaskMine<0,
                    "an independent miner without a return crossing refuses an undeliverable shift");
                continue;
            }
            w.GiveSword(p);w.Apply(rules,new(w.Config){["swordRange"]=range});
            var load=new Cargo(m.Site,s.Site,70,30,0,0);p.Cargo.Add(load);
            w.Advance(1);
            if(range==5){
                check(p.Cargo.Count==1&&s.Stones==0&&p.AirStep==-1,"no out-of-range cargo flight");
                continue;
            }
            check(p.Mode==Way.Sword&&p.AirStep>=0&&p.Footpath!=null,"carrier actually flies across water");
            var path=p.Footpath!;
            check(World.SpanLength(path[p.AirStep],path[p.AirStep+1],n)<=range,"flight is within equipped range");
            if(range==12){
                check(p.AirStep>0&&path.Length>2,"short flight approaches the bank on foot");
                continue;
            }
            check(p.AirStep==0&&path.Length==2,"a long-range courier avoids the crowded ferry approach");
            w.Advance((p.Until-w.Tick)/2);var copy=Reload(w);
            check(w.MotionAt(p).Airborne&&p.Cargo.Single()==load&&s.Stones==0,"no payment while over water");
            long remaining=p.Until-w.Tick;w.Advance(remaining);copy.Advance(remaining);
            check(p.Cargo.Count==0&&s.Stones==70&&p.Stones==30&&Storage.Hash(w)==Storage.Hash(copy),
                "real delivery and payment after an airborne save");
        }
        // Reserve the feet of later walkers before displacing anyone near a fight.
        {
            const int size=96;
            var grass=Enumerable.Repeat((byte)Ground.Grass,size*size).ToArray();
            var w=new World(418,0,rules,new(rules.Default){["visitors"]=0,["sectChance"]=0},maps:[Region.Generate(418,0,size,size,pixels:grass)]);
            w.Tick=1;
            var m=w.Maps[0];
            Actor At(int x,int y,int? cell=null){
                var p=w.SpawnAt(0,cell??m.CellAt(x,y));p.Until=5000;
                p.X=p.FromX=p.ToX=x;p.Y=p.FromY=p.ToY=y;
                return p;
            }
            void Commit(Actor p)=>p.Step=new WalkingStep{Start=w.Tick,Site=p.Site,Target=p.Target,
                AnchorX=p.X,AnchorY=p.Y,X=p.X,Y=p.Y,NextX=p.X,NextY=p.Y};
            var walker=At(0,16);
            var standing=At(0,46);
            var a=At(-18,16);
            var b=At(-52,16,m.CellAt(-18,16));
            check(w.GuideWalk(walker,0,m.CellAt(192,16))==""&&w.Challenge(a,b,DuelMotive.Spar)!=null,"walk near an active sparring pair");
            Commit(walker);Commit(standing);
            w.Advance(1);
            var x=w.MotionAt(walker);var y=w.MotionAt(standing);
            check(Math.Abs(x.X-y.X)>=17.5||Math.Abs(x.Y-y.Y)>=12.5,"a walker displaced by combat respects the next established foot");
            var copy=Storage.Decode(Storage.Encode(w),rules);
            w.Advance(30);copy.Advance(30);
            check(Storage.Hash(w)==Storage.Hash(copy),"deterministic after displaced walker");
        }
        // All prospective miners hear the same news and decide on the same tick.
        {
            var w=Field();var m=w.Mines.Values.Single();
            for(int i=0;i<64;i++){
                var p=w.SpawnAt(0,peak+9+i%8+(i/8)*n);
                p.Stones=0;p.Until=1;
                p.Prospects[m.Site]=new(m.Site,m.Mouth,m.Grade,-1,w.Tick,[]);
            }
            w.Advance(1);
            int active=w.People.Count(p=>p.TaskMine==m.Site||p.QueueMine==m.Site||p.InMine==m.Site);
            check(active>0&&active<=m.Capacity,"same-tick mining applications count workers already on their way");
            var copy=Reload(w);
            w.Advance(Month);copy.Advance(Month);
            check(Storage.Hash(w)==Storage.Hash(copy),"inbound mine traffic survives reload");
        }
        {
            var w=Field();var m=w.Mines.Values.Single();var s=Found(w,peak+1);
            check(w.RaiseFlag(w.Get(s.Leader)!,m),"claim a single mine for a poor court");
            for(int i=0;i<6;i++){
                var p=w.SpawnAt(0,peak+3+i);w.Promote(p,true);p.Until=1;
                if(!w.Admit(s,p)||!w.RequiredDuty(s,p))throw new Exception("mandatory mining duty fixture");
            }
            w.Advance(1);
            int assigned=w.People.Count(p=>p.TaskMine==m.Site);
            check(assigned>0&&assigned<=m.Capacity,"required duty does not bypass incoming shift limits");
        }
        {
            var w=Field();var m=w.Mines.Values.Single();
            var p=w.SpawnAt(0,peak+10);p.TaskMine=m.Site;p.Until=1;
            w.Advance(1);
            check(p.Moving&&p.Focus==m.Mouth,"assigned miner walks to the real entrance");
            while(p.Moving&&w.Tick<Year)w.Advance(1);
            check(p.Site==m.Mouth,"arrived at the mine entrance");
            w.Advance(Month-1);
            check(p.InMine==m.Site&&m.Workers.Contains(p.Id)&&m.Remaining<m.Full,
                "arriving miner starts work without resting outside for months");
        }

        // A ring of neighbours in closed cultivation cannot help the walker make room.
        // Place them around the committed end of the next step, just outside its footprint.
        Actor[] Pin(World w,Actor p){
            var at=w.MotionAt(p,1);var ring=new List<Actor>();
            for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++){
                if(x==0&&y==0)continue;
                double u=at.X+18*x,v=at.Y+13*y;
                var q=w.SpawnAt(0,w.Maps[0].CellAt(u,v));
                q.X=q.FromX=q.ToX=u;q.Y=q.FromY=q.ToY=v;
                q.Act=Work.Retreat;q.Until=5*Year;
                q.Step=new WalkingStep{Start=w.Tick,Site=q.Site,Target=q.Target,
                    AnchorX=u,AnchorY=v,X=u,Y=v,NextX=u,NextY=v};
                ring.Add(q);
            }
            while(p.Moving&&w.Tick<Year)w.Advance(1);
            check(!p.Moving&&p.History.Any(f=>f.Type==Deed.Blocked)&&w.Maps[0].CellAt(at.X,at.Y)==w.Cell(p.Site),
                "sealed route ends at the blocked step");
            return ring.ToArray();
        }
        {
            var w=Field();var m=w.Mines.Values.Single();
            var p=w.SpawnAt(0,peak+10);p.TaskMine=m.Site;p.Until=1;
            w.Advance(1);Pin(w,p);
            check(p.TaskMine<0&&p.Site!=m.Mouth,"abandoned trip releases the mine slot");
            var copy=Reload(w);long wait=p.Until-w.Tick;
            w.Advance(wait);copy.Advance(wait);
            check(p.Mind.Recent.FirstOrDefault()?.Tick==w.Tick&&p.TaskMine<0,
                "stalled worker gets a fresh decision before returning");
            check(Storage.Hash(w)==Storage.Hash(copy),"reconsideration after a jam survives reload");
        }
        {
            var w=Field();var m=w.Mines.Values.Single();
            var p=w.SpawnAt(0,peak+10);
            check(w.Send(p,w.Locate(0,peak+25),true),"another trip starts before the mining assignment");
            w.Advance(1);p.TaskMine=m.Site;
            Pin(w,p);
            check(p.ReconsiderRoad&&p.TaskMine<0&&p.MineRetryAt>w.Tick,
                "a stranded traveller releases a mine slot reserved for a later trip");
            var copy=Reload(w);long wait=p.Until-w.Tick;
            w.Advance(wait);copy.Advance(wait);
            check(!p.ReconsiderRoad&&p.Mind.Recent[0].Tick==w.Tick&&Storage.Hash(w)==Storage.Hash(copy),
                "the next decision runs before another routine field order, including after reload");
        }
        {
            var w=Field();var m=w.Mines.Values.Single();
            // The blocking ring must stand clear of both the mine and the court entrances.
            var s=Found(w,peak+28);
            var p=w.SpawnAt(0,peak+12);p.Until=1;p.Stones=0;
            var load=new Cargo(m.Site,s.Site,56,24,0,0);p.Cargo.Add(load);
            var store=s.Buildings.Single(b=>b.Kind==Hall.Store);
            int vault=w.Locate(0,store.Cell(w.Maps[0],s.Site));
            w.Advance(1);
            check(p.Moving&&p.Focus==vault&&vault!=p.Site,"carrier heads for the store");
            var ring=Pin(w,p);
            check(p.Cargo.Single()==load&&p.Stones==0&&s.Stones==0&&!w.DeliverCargo(p,load),
                "no remote payment or immediate redispatch after a traffic stop");
            foreach(var q in ring)w.Die(q,"测试退场");
            var other=w.Locate(0,peak+11);
            check(w.Send(p,other,true),"unrelated journey while holding cargo");
            while(p.Moving&&w.Tick<Year)w.Advance(1);
            check(p.Site==other&&!p.Moving&&p.Cargo.Single()==load&&s.Stones==0&&p.Stones==0,
                "arrival elsewhere neither hijacks the journey nor pays the carrier");
            check(w.Send(p,vault,true),"carrier returns to the original store");
            var copy=Reload(w);
            while(p.Cargo.Count>0&&p.Moving&&w.Tick<2*Year){w.Advance(1);copy.Advance(1);}
            check(Storage.Hash(w)==Storage.Hash(copy),"loaded delivery continues identically");
            check(p.Site==vault&&p.Cargo.Count==0&&!w.DeliverCargo(p,load)&&s.Stones==load.Amount&&p.Stones==load.Wage,
                "only the promised treasury and courier receive their shares once");
        }
        {
            var w=Field();var m=w.Mines.Values.Single();var s=Found(w,peak+18);
            var store=s.Buildings.Single(b=>b.Kind==Hall.Store);
            int k=store.Cell(w.Maps[0],s.Site);
            var p=w.SpawnAt(0,k);p.Stones=0;
            var load=new Cargo(m.Site,s.Site,35,15,1,s.Leader);p.Cargo.Add(load);
            s.Buildings.Remove(store);
            check(!w.DeliverCargo(p,load)&&p.Cargo.Single()==load&&s.Stones==0&&p.Stones==0,
                "a missing store preserves the cargo, wage and witness");
            s.Buildings.Add(store);
            p.Site=w.Locate(0,k);
            (p.X,p.Y)=w.Maps[0].Point(k+8);
            check(w.DeliverCargo(p,load)&&p.Moving&&p.Cargo.Single()==load&&p.Stones==0&&s.Stones==0,
                "sharing a warehouse address cannot bypass the last stretch on foot");
            var copy=Reload(w);
            while(p.Cargo.Count>0&&p.Moving&&w.Tick<Year){w.Advance(1);copy.Advance(1);}
            check(p.Cargo.Count==0&&p.Stones==15&&s.Stones==35&&
                w.Get(s.Leader)!.History.Count(e=>e.Other==p.Id&&e.Text.Contains("私吞1枚"))==1&&
                Storage.Hash(w)==Storage.Hash(copy),"last stretch, witness settlement and payment replay exactly");
        }
    }
}
