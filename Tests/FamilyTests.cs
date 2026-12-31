using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;
using static WenXian.Sim.Lore;

static class FamilyTests {
    public static void Run(Rules schema,Action<bool,string> check,string output){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),schema);
        void Reject(Action act,string name){
            try{act();throw new Exception("accepted "+name);}catch(InvalidDataException){check(true,name);}
        }
        Reject(()=>schema.Validate(new(schema.Default){["sparse"]=70,["crowded"]=65}),"inverted population thresholds rejected");
        Reject(()=>schema.Validate(new(schema.Default){["birthGap"]=4}),"birth interval cannot be shorter than five years");

        int seed=Enumerable.Range(1,1000).First(s=>Female(s,1)!=Female(s,2)&&Female(s,3)!=Female(s,4));
        World New(bool maps=false)=>new(seed,0,schema,new(schema.Default){
            ["risk"]=0,["insight"]=0,["mindPCourt"]=4,["mindPRaise"]=4,["consent"]=100,
            ["consentChild"]=100,["adopt"]=0,["visitors"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0
        },Enumerable.Range(0,maps?2:1).Select(i=>Region.Generate(seed,i,96,96,pixels:Enumerable.Repeat((byte)Ground.Grass,96*96).ToArray())).ToArray());
        (Actor a,Actor b) Pair(World s){
            var x=s.SpawnOnLand();var y=s.SpawnOnLand();
            x.Links[y.Id]=new(){Like=90,Trust=80};y.Links[x.Id]=new(){Like=80,Trust=70};
            x.PreviouslyMet(y);x.Beloved=y.Id;y.Beloved=x.Id;
            x.ReconsiderRoad=true;
            x.Until=s.Tick+1;y.Until=s.Tick+Year*50;
            return (x,y);
        }
        static int Trail(World s)=>s.Locate(0,60+48*s.Maps[0].Width);
        static void Freeze(World s){
            foreach(var p in s.People)if(!p.Child){p.Act=Rest;p.Until=s.Tick+Year*50;}
        }
        static void Ready(World s,Actor x){
            Freeze(s);long tick=s.NextChild(x.Family!);x.Until=tick;x.ReconsiderRoad=true;s.Attune(x,Raise,1);s.Advance(tick-s.Tick);
        }
        var w=New();var (a,b)=Pair(w);b.Links[a.Id].Like=0;
        var f=new MindFrame();w.Observe(a,f);
        check(f.Available(Court)&&f.CompanionId==b.Id,"one-sided courtship has a real target");
        w.Advance(1);
        check(a.Family==null&&b.Family==null&&a.History.Count(h=>h.Type==Deed.Proposal)==1&&b.History.Last().Type==Deed.Proposal,"rejection leaves both free and records both accounts");
        w=New();(a,b)=Pair(w);w.Attune(b,Court,2);w.Advance(1);
        check(w.Families.Count==0,"other person's muted consent cannot be overridden");
        w=New();(a,b)=Pair(w);w.Advance(1);
        bool RecordedMarriage(Actor p,Actor mate){
            // Starting a household can also change disposition after the marriage entry.
            var events=p.History.Where(h=>h.Tick==w.Tick).ToArray();
            return events.Length is 1 or 2&&events[0].Type==Deed.Marriage&&events[0].Other==mate.Id&&
                (events.Length==1||events[1] is {Type:Deed.Tempered,Change:not null}&&events[1].Other==mate.Id);
        }
        check(a.Family?.Mate==b.Id&&b.Family?.Mate==a.Id&&a.Mind.Recent[0].Choice==Court&&
            b.Until==Year*50&&RecordedMarriage(a,b)&&RecordedMarriage(b,a),"mutual marriage retains the responding partner's work");
        w.Observe(a,f);check(f.Block(Raise)==Inhibit.FamilyWait&&f.Block(Court)==Inhibit.AlreadyPaired,"first birth waits and another marriage is blocked");
        var blocked=Round(w);blocked.Attune(blocked.Get(b.Id)!,Raise,2);Ready(blocked,blocked.Get(a.Id)!);
        check(blocked.People.Count==2,"both parents must agree");
        var house=Round(w);var ca=house.Get(a.Id)!;var cb=house.Get(b.Id)!;
        cb.Act=Rest;house.Promote(cb,true);cb.Stones=World.FoundingCost+house.I("robePrice");
        check(house.FoundSect(cb)&&house.BuyRobe(cb,9,1),"second parent founds a sect and pays for finery");
        house.GatherParents(ca,cb);
        Ready(house,ca);
        var newborn=house.People.Single(p=>p.Child);
        var uniform=house.OutfitOf(cb,0,0);
        check(house.OutfitOf(newborn).Title==uniform.Title&&uniform.Series=='M'&&newborn.Robes==null&&newborn.History[0].Text.Contains(uniform.Title)&&
            newborn.BirthDress==Round(house).Get(newborn.Id)!.BirthDress,"child receives the sole sect parent's uniform, never the purchased silk");
        Ready(w,a);var child=w.People.Single(p=>p.Child);
        {
            var gifts=Round(w);var minor=gifts.Get(child.Id)!;
            check(!gifts.GiveTreasure(minor,PillKey)&&gifts.GiveTreasure(minor,"gear.2.0.3")&&
                gifts.GiveTreasure(minor,SwordKey)&&gifts.GiveTreasure(minor,BoatKey)&&
                gifts.GiveTreasure(minor,"gear.40.1.3",10)&&!minor.Refining&&!minor.Bag.Gear.Single().Equipped&&
                Storage.Hash(Round(gifts))==Storage.Hash(gifts),"a child can hold heavenly gifts without adult actions");
        }
        check(child.BirthDress==a.BirthDress&&child.Robes==null&&child.WornRobe==0&&w.OutfitOf(child).Series=='S',"natural child inherits the first carer's plain clothes");
        check(child.Origin==Origin.Native&&child.OriginTrait==""&&Round(w).Get(child.Id)!.OriginTrait==""&&child.ExtraLife==0&&child.Age(w.Tick)==0&&child.Guardian==a.Id&&child.Family!=null&&child.Family.Father!=child.Family.Mother&&
            child.History.First().Type==Deed.Birth&&child.History.All(e=>e.Type!=Deed.Start)&&a.Family!.Children.SequenceEqual([child.Id])&&
            b.Family!.Children.SequenceEqual([child.Id])&&a.Mind.Recent[0].Choice==Raise,"one newborn with permanent parents and no adult entry history");
        check(w.NextChild(a.Family!)>=w.Tick+5*Year&&w.Related(child.Id,a.Id)&&w.Related(child.Id,b.Id),"both parents and spacing retained");
        int trail=Trail(w);var hash=Storage.Hash(w);w.Observe(child,f);w.Promote(child,true);
        check(!w.Send(child,trail,true)&&w.GuideWalk(child,0,0)!=""&&!w.Awaken(child,true)&&!w.Attune(child,Wander,1)&&
            !w.Apprentice(a,child,true)&&!w.Apprentice(child,b,true)&&Mind.Nodes.All(k=>f.Block(k)==Inhibit.Young)&&Storage.Hash(w)==hash,
            "no independent journey, adult decision, recruitment or breakthrough in childhood");
        var missing=Round(w);missing.Get(child.Id)!.Guardian=999999;
        Reject(()=>Round(missing),"unknown guardian rejected");
        var bad=Round(w);bad.Families[a.Id].Mate=0;
        Reject(()=>Round(bad),"one-sided marriage save rejected");
        bad=Round(w);bad.Families[child.Id].Father=child.Id;
        Reject(()=>Round(bad),"circular family save rejected");
        bad=Round(w);bad.Get(child.Id)!.Until=bad.Tick+Month;
        Reject(()=>Round(bad),"premature emancipation save rejected");
        var orphan=Round(w);var ward=orphan.Get(child.Id)!;
        var wealth=orphan.People.Sum(p=>p.Stones);
        var ore=orphan.People.Sum(p=>p.Bag.Ore);
        var owned=orphan.People.SelectMany(p=>p.Bag.Gear).Select(g=>g.Id).Order().ToArray();
        check(orphan.Challenge(ward,orphan.Get(a.Id)!,DuelMotive.Wealth)==null&&
            orphan.Challenge(orphan.Get(b.Id)!,ward,DuelMotive.Spar)==null,"children cannot give or receive a challenge");
        orphan.Die(orphan.Get(a.Id)!,"寿尽");
        check(orphan.Get(b.Id)!.Stones==wealth&&orphan.Get(b.Id)!.History.Count(h=>h.Type==Deed.Inherit)==1&&
            ward.Stones==0&&orphan.Estates.Count==0,"present spouse receives the estate before the child");
        check(ward.Guardian==b.Id&&ward.Family!.Father==child.Family!.Father&&orphan.Get(b.Id)!.Family!.Mate==a.Id,"other parent takes over without rewriting ancestry or lifelong bond");
        orphan.Die(orphan.Get(b.Id)!,"寿尽");orphan=Round(orphan);ward=orphan.Get(child.Id)!;
        check(orphan.Estates.Count==0&&ward.Stones==wealth&&ward.Bag.Gear.All(g=>!g.Equipped)&&
            ward.Bag.Gear.Select(g=>g.Id).Order().SequenceEqual(owned)&&ward.Asks==null&&ward.History.Count(f=>f.Type==Deed.Inherit)==1,
            "orphan inherits both sets of serials with no premature equipment or sale");
        var grownWorld=Round(orphan);var grown=grownWorld.Get(child.Id)!;
        grownWorld.Advance(grown.MatureAt-grownWorld.Tick);
        check(grown.Stones==wealth+grownWorld.I("purse")&&grown.Bag.Ore==ore+2&&
            grown.Bag.Gear.Count(g=>owned.Contains(g.Id))==owned.Length&&Storage.Hash(Round(grownWorld))==Storage.Hash(grownWorld),
            "coming of age grants new supplies without overwriting inherited materials");
        check(ward.Guardian==0&&orphan.Related(a.Id,ward.Id)&&ward.History.Count(e=>e.Type==Deed.Bereaved)==2&&orphan.Books.Count==0,"orphan waits and both unstarred parents remain in genealogy");
        orphan.Apply(schema,new(orphan.Config){["adopt"]=100});var host=orphan.SpawnOnLand();host.Until=orphan.Tick+Year*5;
        orphan.Advance(Year+Month);
        check(ward.Guardian==host.Id&&ward.Family!.Father==child.Family!.Father&&!orphan.Related(host.Id,ward.Id),"local adult adopts without becoming a blood relative");
        var orphanCopy=Round(orphan);orphan.Advance(Year);orphanCopy.Advance(Year);
        check(Storage.Hash(orphan)==Storage.Hash(orphanCopy),"adoption and ward index replay deterministically");
        var c=Round(w);var g=c.Get(a.Id)!;var passenger=c.Get(child.Id)!;
        check(c.Send(g,trail,false)&&!c.Send(passenger,trail,false),"guardian can travel with dependent");
        c.Advance((g.Until-c.Tick)/2);
        var pos=c.Where(g);var small=c.Where(passenger);var replay=Round(c);
        check(Math.Abs(pos.X-small.X)<=14&&Math.Abs(pos.Y-small.Y)<=6&&replay.Where(replay.Get(child.Id)!)==small,"dependent follows route through mid-leg reload");
        long remaining=g.Until-c.Tick;c.Advance(remaining);replay.Advance(remaining);
        check(passenger.Site==g.Site&&passenger.Trips==0&&Storage.Hash(c)==Storage.Hash(replay),"arrival moves child without solo trip reward");
        var lost=Round(w);check(lost.Send(lost.Get(a.Id)!,trail,false),"depart before losing the guardian");lost.Die(lost.Get(a.Id)!,"旅途身故");
        check(lost.Get(child.Id)!.Guardian==b.Id&&Storage.Hash(Round(lost))==Storage.Hash(lost),"guardian lost in transit returns child to last settled site");
        var realm=New(true);var (first,second)=Pair(realm);realm.Advance(1);Ready(realm,first);
        var young=realm.People.Single(p=>p.Child);int dest=realm.LandSpot(1);
        realm.Promote(first,true);realm.Promote(first,true);
        check(realm.Send(first,dest,false,out var error),"guardian begins the crossing "+error);
        var route=realm.Passage(first)!.Route!;
        realm.Advance(route.ExitAt+1-realm.Tick);
        var across=Round(realm);
        check(realm.OnMap(young)==-1&&realm.Crossings.Count==1,"crossing shares one journey");
        across.Advance(first.Until-realm.Tick);realm.Advance(first.Until-realm.Tick);
        check(young.Site==dest&&realm.OnMap(young)==1&&young.History.Count(x=>x.Type==Deed.Cross)==1&&Storage.Hash(realm)==Storage.Hash(across),"child crosses once with guardian and keeps ancestry");

        var siblings=Round(w);var parent=siblings.Get(a.Id)!;
        siblings.Apply(schema,new(siblings.Config){["population"]=6,["adopt"]=100});
        var outsider=siblings.SpawnOnLand();Freeze(siblings);
        siblings.Advance(16*Year);var elder=siblings.Get(child.Id)!;
        Freeze(siblings);parent.ReconsiderRoad=true;parent.Until=siblings.Tick+1;siblings.Advance(1);
        var youngest=siblings.People.Single(p=>p.Child);
        siblings.Die(parent,"寿尽");siblings.Die(siblings.Get(b.Id)!,"寿尽");
        check(youngest.Guardian==elder.Id&&youngest.Guardian!=outsider.Id&&siblings.Related(youngest.Id,elder.Id),"adult sibling has priority over a willing non-relative");
        var tiny=Enumerable.Repeat((byte)Ground.Sea,48*48).ToArray();
        for(int row=20;row<23;row++)for(int col=20;col<23;col++)tiny[row*48+col]=(byte)Ground.Grass;
        var island=Region.Generate(seed,0,48,48,pixels:tiny);
        var dense=new World(seed,0,schema,new(realm.Config){["densityStep"]=10,["densityYears"]=2,["densityMax"]=3},[island]);
        var (islander,_)=Pair(dense);dense.Advance(1);Ready(dense,islander);
        check(islander.Family!.ExtraYears==3&&dense.NextChild(islander.Family)==dense.Tick+8*Year&&
            Round(dense).Families[islander.Id].ExtraYears==3,"island crowding extends next interval with a persisted ceiling");

        Freeze(w);w.Apply(schema,new(w.Config){["adult"]=20});w.Advance(7*Year);
        check(child.Xp>0&&child.History.Count(x=>x.Type==Deed.Tutor)==1&&child.KnowsPerson(a.Id)&&a.KnowsPerson(child.Id)&&child.Mind.Recent.Count==0,"real lessons before majority, no autonomous choices");
        check(schema.Default["adult"]==16&&a.Age(a.Start)==16&&child.MatureAt==child.Born+16*Year,"founders and descendants default to sixteen");
        w.Advance(9*Year-1);
        check(child.Child&&child.Age(w.Tick)==15&&child.Guardian==a.Id,"still a dependent one tick before sixteen");
        var trip=Round(w);var parentOnRoad=trip.Get(a.Id)!;var birthday=trip.Get(child.Id)!;
        check(trip.Send(parentOnRoad,trail,false)&&parentOnRoad.Until>trip.Tick+1,"depart just before birthday");
        trip.Advance(1);
        check(!birthday.Child&&birthday.Moving&&birthday.Passenger&&birthday.Age(trip.Tick)==16&&
            birthday.History.Last().Type==Deed.ComingOfAge&&!trip.Send(birthday,trail,false),"birthday in transit changes age without creating another journey");
        var stranded=Round(trip);stranded.Die(stranded.Get(a.Id)!,"旅途身故");
        check(stranded.Get(child.Id) is {Child:false,Guardian:0,Moving:false}&&Storage.Hash(stranded)==Storage.Hash(Round(stranded)),"adult passenger needs no adoption");
        var riding=Round(trip);
        remaining=parentOnRoad.Until-trip.Tick;trip.Advance(remaining);riding.Advance(remaining);
        check(birthday.Guardian==0&&birthday.Home==parentOnRoad.Site&&birthday.Site==birthday.Home&&!birthday.Moving&&
            birthday.History.Count(x=>x.Type==Deed.ComingOfAge)==1&&Storage.Hash(riding)==Storage.Hash(trip),"adult finishes the shared leg exactly once after reload");
        replay=Round(w);w.Advance(1);replay.Advance(1);
        check(!child.Child&&child.Age(w.Tick)==16&&child.Guardian==0&&child.History.Last().Type==Deed.ComingOfAge&&
            Storage.Hash(w)==Storage.Hash(replay),"original age of majority survives config edits and reload");
        child.ReconsiderRoad=true;w.Advance(Month);
        check(child.Mind.Recent.Count>0&&child.History.Count(e=>e.Type==Deed.ComingOfAge)==1,"adult descendant makes independent choices");
        child.Star=true;w.Die(child,"天命既终");string book=w.Books.Single().Story;
        check(book.Contains("生于")&&book.Contains("自立")&&!book.Contains("以炼气修士之身入世")&&Round(w).Books.Single().Story==book,"descendant biography uses their real childhood");

        var yard=New();var firstPair=Pair(yard);var nextPair=Pair(yard);
        yard.Apply(schema,new(yard.Config){["playChance"]=100});
        yard.Advance(1);Freeze(yard);
        firstPair.a.ReconsiderRoad=nextPair.a.ReconsiderRoad=true;
        firstPair.a.Until=nextPair.a.Until=yard.NextChild(firstPair.a.Family!);
        yard.Advance(firstPair.a.Until-yard.Tick);Freeze(yard);
        var kids=yard.People.Where(p=>p.Child).ToArray();
        yard.Advance(4*Year-1);
        check(kids.Length==2&&kids.All(p=>p.Playmate==0),"under-fours stay close to the family");
        var early=Round(yard);early.Advance(Month);
        var one=early.Get(kids[0].Id)!;var two=early.Get(kids[1].Id)!;
        check(one.Playmate==two.Id&&!one.Links.ContainsKey(two.Id)&&Storage.Hash(early)==Storage.Hash(Round(early)),
            "scheduled encounter has no friendship credit before they arrive");
        check(early.Send(early.Get(one.Guardian)!,Trail(early),false),"leave before first encounter");
        early.Advance(Month);
        check(one.Playmate==0&&two.Playmate==0&&!two.Links.ContainsKey(one.Id),"interruption before meeting earns no social credit");
        var observed=new HashSet<Pastime>();
        for(int i=0;i<24;i++){
            yard.Advance(Month);
            observed.Add(kids[0].Pastime);
        }
        check(observed.SetEquals([Pastime.Play,Pastime.Chat])&&kids.All(p=>p.Playmate!=0&&p.Mind.Recent.Count==0&&p.Beloved==0)&&
            kids[0].Playmate==kids[1].Id&&kids[1].Playmate==kids[0].Id,"reciprocal play and chat without adult decisions");
        var startSpot=yard.MotionAt(kids[0]);yard.Advance(Month/2);
        var left=yard.MotionAt(kids[0]);var right=yard.MotionAt(kids[1]);
        check(left!=startSpot&&Math.Abs(Math.Abs(right.X-left.X)-34)<.001&&Math.Abs((int)left.Facing-(int)right.Facing)==4,
            "young companions walk to one meeting spot and face each other");
        check(kids.All(p=>p.Links[p.Playmate].ChildhoodMeetings==World.FriendsAfter&&p.Links[p.Playmate].Trust>0&&
            p.History.Count(h=>h.Type==Deed.Ally)==1&&p.History.Count(h=>h.Type==Deed.Meet)==1&&
            p.KnowsPerson(p.Playmate)&&p.History.Single(h=>h.Type==Deed.Meet).Text.Contains("互通姓名")),"friends after three meetings, no repeated log spam");
        var split=Round(yard);var traveler=split.Get(kids[0].Guardian)!;
        int clearing=Trail(split);
        check(split.Send(traveler,clearing,false)&&kids.All(p=>split.Get(p.Id)!.Playmate==0),"departure interrupts both children's pastimes");
        long limit=split.Tick+Year;
        while(traveler.Site!=clearing&&split.Tick<limit)split.Advance(1);
        check(traveler.Site==clearing&&!traveler.Moving,"guardian finishes the walk");
        Freeze(split);split.Advance(Year);
        check(split.Get(kids[0].Id)!.Site!=split.Get(kids[1].Id)!.Site&&kids.All(p=>split.Get(p.Id)!.Playmate==0),
            "children on separate clearings cannot socialize");
        var lonely=Round(yard);lonely.Apply(schema,new(lonely.Config){["playChance"]=0});
        observed.Clear();
        for(int i=0;i<36;i++){
            lonely.Advance(Month);
            foreach(var kid in kids)observed.Add(lonely.Get(kid.Id)!.Pastime);
        }
        check(observed.Contains(Pastime.Breathe)&&observed.Contains(Pastime.Read)&&observed.Contains(Pastime.Play)&&
            !observed.Contains(Pastime.Chat)&&kids.All(p=>lonely.Get(p.Id)!.Playmate==0),"reading, practice and solo play when invitations are disabled");
        var yardCopy=Round(yard);var gap=kids[0].MatureAt-yard.Tick;
        yard.Advance(gap);yardCopy.Advance(gap);
        check(kids[0].Friend==kids[1].Id&&kids[1].Friend==kids[0].Id&&kids.All(p=>!p.Child&&p.Playmate==0)&&
            Storage.Hash(yard)==Storage.Hash(yardCopy),"childhood friends remain after growing up and save replay");
        var end=New();var pair1=Pair(end);var pair2=Pair(end);
        end.Advance(1);Freeze(end);end.Apply(schema,new(end.Config){["population"]=5});
        long same=end.NextChild(pair1.a.Family!);pair1.a.ReconsiderRoad=pair2.a.ReconsiderRoad=true;pair1.a.Until=pair2.a.Until=same;
        var parallel=Round(end);end.Advance(same-end.Tick);parallel.Advance(same-parallel.Tick);
        check(end.People.Count==5&&end.People.Count(x=>x.Child)==1&&end.FamilyFactor()==0&&Storage.Hash(end)==Storage.Hash(parallel),"two families compete for one remaining place in the same tick");
        end.Apply(schema,new(end.Config){["population"]=3});end.Advance(10*Year);
        check(end.People.Count==5&&end.Seq==5,"lowered cap preserves living people and blocks new births");
        var pop=New();pop.Apply(schema,new(pop.Config){["population"]=10});
        pop.SpawnOnLand();double low=pop.FamilyFactor();
        for(int i=1;i<8;i++)pop.SpawnOnLand();double normal=pop.FamilyFactor();
        pop.SpawnOnLand();double near=pop.FamilyFactor();pop.SpawnOnLand();
        check(low>1&&low<=1.5&&normal==1&&near==.5&&pop.FamilyFactor()==0,"population curve boosts sparse and slows crowded worlds");
        foreach(var p in pop.People.ToArray())pop.Die(p,"寿尽");
        pop.Advance(Year*50);check(pop.People.Count==0&&pop.SpawnOnLand().Id==11,"no spontaneous repopulation after extinction");

        var tree=New();
        // Distinct parents on all branches except one shared ancestor, alternating sides.
        void Branch(int id,int depth,int offset){
            for(int j=0;j<depth;j++){
                int next=j+1==depth?1:id-1,other=offset+j;
                tree.Families[id]=new(){Father=j%2==0?next:other,Mother=j%2==0?other:next};id=next;
            }
        }
        Branch(100,4,10);Branch(200,4,20);Branch(300,5,30);Branch(400,5,40);
        check(tree.Related(100,200)&&tree.Ancestors(100,4).Contains(1)&&tree.Related(100,99),"shared fourth-generation maternal or paternal ancestor and direct parent barred");
        check(!tree.Related(300,400)&&!tree.Related(100,300),"fifth-generation-only common ancestor is not a blanket veto");
        check(tree.Related(300,1)&&tree.Related(1,400),"direct descent beyond four generations still barred");
    }
}

namespace WenXian.Sim {
    public sealed partial class World {
        internal void GatherParents(Actor a,Actor b){
            // Only the founder has access to the sect home. Meet outside the grounds.
            int open=Locate(0,12+12*Maps[0].Width);
            PlaceAt(a,open);PlaceAt(b,open);Reindex();
        }
    }
}
