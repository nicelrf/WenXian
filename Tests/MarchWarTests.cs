using WenXian.Sim;
using static WenXian.Sim.World;

internal static class MarchWarTests {
    const int N=96,Mid=N*48+48;
    // Set only the initial locations. Every march, contact and reinforcement
    // after the declaration is produced by the regular world clock.
    internal static World Field(Rules rules,int[] west,int[] east,int goal=0,int strong=0,bool wall=false,int seed=761,bool corner=false,bool autonomous=false){
        var pixels=Enumerable.Repeat((byte)1,N*N).ToArray();
        if(corner)pixels[Mid]=0;
        if(wall)for(int row=-3;row<=3;row++)pixels[Mid+row*N]=0;
        var map=Region.Generate(315,0,N,N,pixels:pixels);
        var config=new Dictionary<string,double>(rules.Default){
            ["visitors"]=0,["sectChance"]=0,["shopChance"]=0,["artisanRate"]=0,["risk"]=0,
            ["stipend"]=0,["insight"]=0,["warKill"]=0,["warMuster"]=4,["warDuration"]=6,
            ["warParty"]=Math.Max(west.Length,east.Length),["duelForce"]=strong==0?1:100,["evadeWill"]=0
        };
        var w=new World(seed,0,rules,config,[map]);
        Sect Prepare(int sign,int[] positions){
            int home=Mid+sign*29;
            Sect? court=null;
            foreach(int offset in positions){
                var p=w.SpawnAt(0,home,new BirthPlan{Roots=1,Goal=autonomous?3:-1});
                w.PlanPath(p,Discipline.Body);w.Promote(p,true);
                if(strong==sign)w.Promote(p,true);
                p.Until=5*Year;p.Stones=1500;
                if(court==null){
                    if(!w.FoundSect(p))throw new Exception("court setup");
                    court=w.Leads(p)!;
                }else{
                    p.Friend=court.Leader;
                    if(!w.Admit(court,p))throw new Exception("fighter admission");
                }
                p.Site=w.Locate(0,Mid+offset);
                (p.X,p.Y)=map.Point(Mid+offset);
                p.FromX=p.ToX=p.X;p.FromY=p.ToY=p.Y;
                w.SetConsignment(p,false);
            }
            return court!;
        }
        var a=Prepare(-1,west);var b=Prepare(1,east);
        w.Reindex();
        if(autonomous){
            w.Config["warWill"]=200;
            // Keep both chiefs on the disputed border throughout the debate.
            // Personal funds could otherwise finance a new project back home.
            w.Config["expandCost"]=100000;
            a.Stones=0;
            a.Claims.Add(b.Land.First(k=>!map.OccupiedPlots.Contains(k)));
            return w;
        }
        if(!w.DeclareWar(a,b,"山道争夺",w.Locate(0,Mid+goal)))throw new Exception("march setup");
        return w;
    }
    static double Gap((double X,double Y) a,(double X,double Y) b){
        double x=a.X-b.X,y=(a.Y-b.Y)/.6;
        return Math.Sqrt(x*x+y*y);
    }
    static (double X,double Y) Point(World w,int site)=>(w.Sites[site].X,w.Sites[site].Y);
    public static void Run(Rules rules,Action<bool,string> check,string output){
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Replay(World w,long steps,string note){
            var x=Copy(w);var y=Copy(w);
            check(Storage.Hash(w)==Storage.Hash(x),note+" restores the complete state");
            x.Advance(steps);for(int i=0;i<steps;i++)y.Advance(1);
            check(Storage.Hash(x)==Storage.Hash(y)&&Storage.Hash(x)==Storage.Hash(Copy(x)),
                note+" continues identically after save and load");
        }
        void Save(World w,string name)=>File.WriteAllBytes(Path.Combine(output,name+".wxs"),Storage.Encode(w));
        bool Invalid(World w){
            try{Copy(w);return false;}catch(InvalidDataException){return true;}
        }
        var route=Field(rules,[-11,-16,-21],[11,16,21]);
        var c=route.Campaigns.Single();
        var sources=route.People.ToDictionary(p=>p.Id,p=>route.Where(p));
        check(c.Clash==0&&c.Front<0&&c.FocusSite==c.Site&&c.Hold==0&&c.CallUntil>c.Start,
            "war declaration chooses an objective without predicting a clash");
        var initial=Storage.Hash(route);
        check(!string.IsNullOrWhiteSpace(route.WarPhase(c))&&Storage.Hash(route)==initial,
            "reading the map phase does not change orders");
        route.Advance(1);
        var army=c.SideA.Concat(c.SideB).Select(id=>route.Get(id)!).ToArray();
        check(army.Length>=4&&c.SideA.Count>=2&&c.SideB.Count>=2&&army.All(p=>route.Where(p)==sources[p.Id]),
            "the call leaves each soldier at their own location");
        check(c.Clash==0&&route.ActiveDuels.Count==0&&army.Any(p=>p.Moving)&&army.All(p=>c.Marching(p.Id)),
            "independent march begins before the recruitment window closes");
        route.Advance(6);
        check(army.Count(p=>Gap(route.Where(p),sources[p.Id])>1)>=2&&c.Hold==0&&
            c.Front<0&&route.ActiveDuels.Count==0,"distant soldiers make real progress without remote hits or capture");
        Save(route,"on-the-road");
        Replay(route,Month,"travelling to contact");
        var recall=Copy(route);
        var atRecall=army.ToDictionary(p=>p.Id,p=>recall.Where(recall.Get(p.Id)!));
        check(recall.EndWar(recall.Campaigns.Single())&&recall.Campaigns.Count==0&&recall.WarDuels==0&&
            atRecall.All(k=>Gap(k.Value,recall.Where(recall.Get(k.Key)!))<.001),"recall changes intentions without snapping to home");
        Replay(recall,Month,"mid-march recall");
        var entered=new Dictionary<int,long>();
        bool joinedOnRoad=false;
        while(route.Tick<c.End&&route.Campaigns.Count>0&&entered.Count<army.Length){
            var previous=army.ToDictionary(p=>p.Id,p=>(moving:p.Moving,expected:route.Where(p,1)));
            route.Advance(1);
            foreach(var d in route.ActiveDuels.Where(d=>d.CampaignId==c.Id&&d.Live!=null&&d.Started==route.Tick)){
                var prior=previous[d.First];var body=d.Live!.A;
                if(prior.moving)joinedOnRoad=true;
                check(Gap((body.X,body.Y),prior.expected)<.001,
                    $"soldier {d.First} fights from the actual arrival point at tick {route.Tick}");
                entered.TryAdd(d.First,route.Tick);
            }
            if(c.Clash==0){
                if(route.ActiveDuels.Count!=0)throw new Exception("premature encounter");
                continue;
            }
            if(c.Clash!=route.Tick)continue;
            check(c.FocusSite==c.Front&&c.Front>=0&&c.Clash<c.CallUntil&&entered.Count>=2&&entered.Count<army.Length,
                "contact starts a local fight without waiting for the rearguard");
            check(entered.Keys.Any(id=>c.SideA.Contains(id)&&entered.Keys.Any(foe=>c.SideB.Contains(foe)&&
                Gap(route.Where(route.Get(id)!),route.Where(route.Get(foe)!))<=route.I("warContact")+.001)),
                "the opposing vanguards are physically within contact distance");
            check(army.Any(p=>!entered.ContainsKey(p.Id)&&p.Moving&&p.Encounter==null),
                "stragglers continue walking while the vanguard fights");
            Save(route,"first-contact");
            Replay(route,Month,"contact and staggered arrival");
            var invalid=Copy(route);invalid.Campaigns.Single().Front=-1;
            check(Invalid(invalid),"reject a live battlefield with its contact site removed");
        }
        check(joinedOnRoad&&entered.Values.Distinct().Count()>=2&&entered.Count==army.Length,
            "later arrivals join the existing fight at their own approach times");
        Replay(route,2*Month,"reinforced front");


        // The two patrols spot different enemies at different times.
        var split=Field(rules,[-15,17],[-13,12]);
        var fronts=split.Campaigns.Single();
        split.Advance(1);
        int westFront=fronts.Front;
        check(westFront>=0&&split.ActiveDuels.Count==2&&split.ActiveDuels.All(d=>d.Site==westFront),
            "first pair makes local contact while a remote patrol still travels");
        while(split.Tick<Month&&split.ActiveDuels.Count==2)split.Advance(1);
        var fields=split.ActiveDuels.GroupBy(d=>d.Site).ToArray();
        check(fields.Length==2&&fields.All(g=>g.Count()==2&&g.All(d=>d.Live!=null&&d.Next==split.Tick+1&&
            g.Any(peer=>peer.First==d.Second&&d.Live.B==peer.Live!.A)))&&
            fields.Select(g=>g.First().Live!.Deadline).Distinct().Count()==2&&
            Gap(Point(split,fields[0].Key),Point(split,fields[1].Key))>600,
            "separated fronts run concurrently with distinct deadlines and local target bodies");
        var left=fields.Single(g=>g.Key==westFront).First(d=>d.Unit!.Red);
        var right=fields.Single(g=>g.Key!=westFront);
        var chief=split.Get(left.First)!;
        check(!split.OrderWar(chief,right.First(d=>d.Unit!.Red).First)&&
            !split.OrderWar(chief,right.First(d=>!d.Unit!.Red).First)&&split.OrderWar(chief,left.Second),
            "orders stay within the local fight, including support");
        Save(split,"two-fronts");
        var together=Copy(split);
        split.Advance(42);
        for(int i=0;i<42;i++)together.Advance(1);
        check(Storage.Hash(together)==Storage.Hash(split)&&split.ActiveDuels.Count==4&&fields.All(g=>{
            var ids=g.Select(d=>d.First).ToHashSet();
            var blows=split.ActiveDuels.Where(d=>d.Site==g.Key).SelectMany(d=>d.Rounds).ToList();
            return blows.Count>0&&blows.All(h=>ids.Contains(h.Source)&&ids.Contains(h.Target)&&ids.Contains(h.AimedAt));
        }),"both fronts land strictly local blows and resume identically after reload");
        check(together.EndWar(together.Campaigns.Single())&&together.ActiveDuels.Count==0&&
            together.Duels.Count==0&&together.WarDuels==4,
            "a single ceasefire releases both fronts and keeps all four reports");
        Replay(together,Month,"recall on two fronts");
        split.Die(split.Get(right.First(d=>d.Unit!.Red).First)!,"测试");
        check(split.Campaigns.Count==1&&fronts.Front==westFront&&split.ActiveDuels.Count==2&&
            split.ActiveDuels.All(d=>d.Site==westFront&&d.Next==split.Tick+1),
            "losing a patrol breaks off just its own fight");
        Replay(split,Month,"survivors on another front");

        // Actual injury in the first skirmish, then a second deployment against relief.
        var veteran=Field(rules,[-15],[-13,18],12,seed:778);
        var resolved=new List<Duel>();veteran.DuelResolved+=resolved.Add;
        veteran.Config["duelForce"]=23;
        var second=veteran.Campaigns.Single();
        veteran.Advance(1);
        int survivor=second.SideA.Single();
        while(veteran.Tick<140&&!second.Vanguard.ContainsKey(survivor))veteran.Advance(1);
        check(second.Vanguard.TryGetValue(survivor,out var carried)&&carried.Loss>0&&carried.Loss<1&&
            second.LossA==carried.Loss&&second.SideB.Contains(carried.LastHit)&&second.Marching(survivor),
            "a wounded victor keeps their injury and its source on the road");
        var loaded=Copy(veteran);
        while(veteran.Tick<second.End&&second.Reentries==0)veteran.Advance(1);
        loaded.Advance(veteran.Tick-loaded.Tick);
        var next=veteran.Get(survivor)!.Encounter;
        check(Storage.Hash(loaded)==Storage.Hash(veteran)&&second.Reentries==1&&!second.Marching(survivor)&&
            next?.Unit is {} unit&&next.Second!=carried!.LastHit&&unit.PriorHit==carried.LastHit&&
            unit.PriorLoss==carried.Loss&&unit.Loss==carried.Loss&&next.Reply.Loss==carried.Loss,
            "fresh reserves meet a returning attacker with exactly the carried damage");
        Save(veteran,"wounded-second-contact");
        Replay(veteran,2*Month,"second skirmish");
        veteran.Advance(3*Month);
        var actions=resolved.Where(d=>d.First==survivor&&d.CampaignId==second.Id).ToArray();
        double received=actions.SelectMany(d=>d.Rounds).Where(h=>h.SecondLeads).Sum(h=>h.Reply.Loss);
        check(actions.Length==2&&Math.Abs(second.LossA-received)<1e-9&&received>carried!.Loss,
            "the war ledger counts each hit once across repeated deployments");

        // Place the columns so contact still spans the close of the muster.
        // Leave time for the two defenders to pass each other on approach.
        var recruits=Field(rules,[-19,-15,-24],[20,18]);
        var window=recruits.Campaigns.Single();
        var extra=recruits.Get(2)!;var late=recruits.Get(3)!;
        extra.DuelReady=15;late.DuelReady=window.CallUntil;
        recruits.Advance(1);
        check(window.SideA.Count==1&&!window.Contains(extra.Id)&&!window.Contains(late.Id),
            "unavailable fighters do not block the march");
        recruits.Advance(24);
        check(window.Marching(extra.Id)&&extra.Moving&&!window.Contains(late.Id),
            "a newly available recruit joins the march independently");
        recruits.Advance(window.CallUntil-recruits.Tick+11);
        check(recruits.Campaigns.Count==1&&!window.Contains(late.Id)&&!recruits.InCampaign(late)&&
            recruits.ActiveDuels.Any(d=>d.CampaignId==window.Id),
            "the call expires without recalling active fighters or adding late recruits");
        Replay(recruits,Month,"closed reinforcement window");

        // A yearly border dispute must first mature. The two scouts can still
        // meet on the very tick the chief actually declares war.
        var border=Field(rules,[-1],[1],autonomous:true);
        border.Advance(Year);
        check(border.Campaigns.Count==0&&border.Sects.Values.Any(s=>s.Debate?.Action==Policy.War),
            "the border dispute starts a proposal, not an instant campaign");
        border=Copy(border);
        border.Advance(border.I("schemeMonths")*Month);
        check(border.Campaigns.Count==1&&border.Campaigns[0].Start==border.Tick&&border.Campaigns[0].Clash==border.Tick&&
            border.ActiveDuels.Count==2,"a mature declaration can spark an immediate roadside engagement");
        Replay(border,Month,"war declared and fought during the same tick");

        var narrow=Field(rules,[-1],[1],8);
        narrow.Config["warContact"]=80;
        var broad=Copy(narrow);broad.Config["warContact"]=85;
        double separation=Gap(narrow.Where(narrow.Get(1)!),narrow.Where(narrow.Get(2)!));
        narrow.Advance(1);broad.Advance(1);
        check(separation>80&&separation<=85&&narrow.ActiveDuels.Count==0&&broad.ActiveDuels.Count==2,
            "the contact setting uses ground distance after correcting for the projected Y axis");
        var wall=Field(rules,[-1],[1],8,wall:true);
        wall.Advance(1);
        check(wall.Campaigns.Single().Clash==0&&wall.ActiveDuels.Count==0,
            "a water barrier prevents an instant clash between near opposite shores");
        Replay(wall,20,"detour around a flooded crossing");
        var bend=Field(rules,[-1],[12],N,corner:true);
        bend.Advance(1);
        var ford=bend.Campaigns.Single();
        var raider=bend.Get(1)!;
        check(Gap(bend.Where(raider),Point(bend,ford.Site))<65&&ford.Hold==0&&raider.Moving,
            "a nearby raider must get around the water before occupying the opposite bank");
        foreach(string key in new[]{"warHold","warContact"}){
            var badRule=Copy(bend);
            badRule.Config[key]++;
            check(Invalid(badRule),"reject an invalid "+key+" step in the saved war rules");
        }
        var close=Field(rules,[-9],[-7],8,strong:-1);
        var clash=close.Campaigns.Single();
        var origin=close.People.ToDictionary(p=>p.Id,p=>close.Where(p));
        close.Advance(1);
        check(clash.Clash==close.Tick&&clash.Front>=0&&clash.Front!=clash.Site&&close.ActiveDuels.Count==2&&
            close.People.All(p=>Gap(close.Where(p),origin[p.Id])<.001),"nearby enemies fight immediately at their own feet far from the objective");
        Save(close,"encounter-before-objective");
        Replay(close,Month,"off-objective battle");
        var standDown=Copy(close);var before=standDown.Campaigns.Single();
        check(standDown.EndWar(before)&&standDown.ActiveDuels.Count==0&&standDown.People.All(p=>p.Encounter==null)&&
            standDown.Duels.Count==0&&standDown.WarDuels>0,"ceasefire at a remote front clears every combatant");
        Replay(standDown,Month,"recall after contact");
        var flood=Copy(close);
        var terrain=(byte[])flood.Maps[0].Cells.Clone();
        terrain[flood.Cell(clash.Front)]=0;flood.Reshape(0,terrain);
        check(flood.Campaigns.Count==0&&flood.ActiveDuels.Count==0&&flood.People.All(p=>p.Encounter==null)&&
            flood.Maps[0].OpenGround(flood.Cell(clash.Site)),"flooding a remote front interrupts combat even if the objective is dry");
        Replay(flood,Month,"washed-out front");
        int victor=clash.SideA.Single();
        bool marchingAgain=false,holding=false;long occupiedAt=0;
        for(int i=0;i<400&&close.Campaigns.Count>0;i++){
            close.Advance(1);
            var p=close.Get(victor)!;
            if(!marchingAgain&&clash.WinsA>0&&p.Moving){
                marchingAgain=true;
                check(p.Encounter==null&&clash.Marching(victor)&&clash.Vanguard.ContainsKey(victor)&&clash.Hold==0,
                    "surviving vanguard resumes the attack after the roadside battle");
                Save(close,"advance-after-victory");Replay(close,Month,"march after a victory");
            }
            if(clash.Hold<=0||close.Campaigns.Count==0)continue;
            if(Gap(close.Where(p),Point(close,clash.Site))>34.001)throw new Exception("occupier outside the objective");
            if(holding)continue;
            holding=true;occupiedAt=close.Tick;
            check(clash.Hold==1&&marchingAgain,"the hold clock begins only at the objective");
            var recalled=Copy(close);
            check(recalled.EndWar(recalled.Campaigns.Single())&&recalled.Campaigns.Count==0&&
                recalled.Borders.Single().Event.Contains("调停")&&recalled.People.All(p=>!recalled.InCampaign(p)),
                "ending an occupation early demobilises the vanguard without awarding the objective");
            Save(close,"holding");Replay(close,close.I("warHold")+Month,"occupation and demobilisation");
        }
        check(marchingAgain&&holding&&close.Campaigns.Count==0&&close.Tick-occupiedAt+1==close.I("warHold"),
            "victory follows a full uninterrupted occupation");
        // The supporting runner now covers more ground than the marching
        // attacker. Start farther out so the hold has begun before contact.
        var contested=Field(rules,[-3],[11],strong:1);
        var relief=contested.Campaigns.Single();
        var goal=Point(contested,relief.Site);
        int previousHold=0;
        bool interrupted=false;
        for(int i=0;i<90&&contested.Campaigns.Count>0&&!interrupted;i++){
            bool walking=contested.Get(1)!.Moving;
            contested.Advance(1);
            bool inside=Gap(contested.Where(contested.Get(relief.SideA.Single())!),goal)<=34;
            bool defended=Gap(contested.Where(contested.Get(relief.SideB.Single())!),goal)<=105;
            bool blocked=defended||contested.ActiveDuels.Count>0;
            if(relief.Hold!=(inside&&!walking&&!blocked?previousHold+1:0))throw new Exception("incorrect occupation clock");
            interrupted=previousHold>0&&inside&&blocked;
            previousHold=relief.Hold;
        }
        check(interrupted&&contested.Campaigns.Count>0&&relief.Hold==0&&contested.ActiveDuels.Count>0,
            "defenders entering the perimeter immediately clear the occupation while the occupier is still present");
        var perimeter=Field(rules,[-3],[11],strong:1);
        perimeter.Config["warContact"]=80;
        var guard=perimeter.Campaigns.Single();
        bool denied=false;
        for(int t=0;t<80&&guard.Clash==0&&!denied;t++){
            int beforeHold=guard.Hold;
            perimeter.Advance(1);
            denied=beforeHold>0&&guard.Hold==0&&guard.Clash==0&&
                Gap(perimeter.Where(perimeter.Get(2)!),Point(perimeter,guard.Site))<=105;
        }
        check(denied,"defenders physically entering the 105-step perimeter block occupation before their first strike");
        Replay(contested,Month,"relief of a contested objective");
        contested.Advance(Month);
        check(contested.Campaigns.Count==0&&relief.WinsB>0&&relief.Hold==0&&contested.ActiveDuels.Count==0&&
            contested.Chronicle(campaign:relief.Id).Any(e=>e.Text.Contains("守住据点")),
            "a successful relief ends the attack and preserves the defender's victory");
    }
}
