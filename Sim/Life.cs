using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World
{
    public Actor Spawn(int site,BirthPlan? plan=null)=>Spawn(site,-1,plan:plan);
    public Actor SpawnAt(int map,int cell,BirthPlan? plan=null){
        if(IsGreatWild(map))throw new InvalidOperationException("十万大山无法投放修士。请在人界投放，再经界门或遁空入山");
        if((uint)map>=Maps.Length||!Maps[map].OpenGround(cell))
            throw new InvalidOperationException("请选择草地、林地或山谷");
        if(Houses(map) is {} houses){
            var foot=Maps[map].Point(cell);
            cell=houses.Approach(Maps[map],cell,foot.X,foot.Y,false);
            if(cell<0)throw new InvalidOperationException("房屋四周无落脚处");
        }
        return Spawn(Locate(map,cell),cell,plan:plan);
    }
    Actor Spawn(int site,int cell,string? surname=null,BirthPlan? plan=null,bool visitor=false){
        if(plan!=null&&CheckPlan(plan) is {Length:>0} error)throw new InvalidOperationException(error);
        if(!ValidSite(site)||IsGreatWild(Area[site])||PopulationFull)throw new InvalidOperationException("无效投放地点或已达世界人口上限");
        var a=new Actor{Settled=!Wild,Birthplace=site,Id=++Seq,Type=Pick(16),Home=site,Site=site,Start=Tick,Born=Tick-I("adult")*Year,
             NextYear=Tick+Year,Until=Tick+Month,PreferBoat=Pick(2)==1,Why="初到此地，暂歇一月，熟悉四周山水"};
        a.Origin=surname!=null?Origin.Native:visitor?Origin.Visitor:Origin.Heaven;
        a.BirthDress=PlainOf(a);
        if(plan?.Type>=0)a.Type=plan.Type;
        a.NatureIds=plan?.NatureIds is {Length:>0} chosen?chosen:DrawNatures(Seed,a.Id);
        a.ExtraLife=a.Origin==Origin.Heaven?I("heavenLife"):0;
        if(plan?.Name.Trim() is {Length:>0} name)a.Name=name;
        else for(int attempt=0;;attempt++){
            a.Name=NameOf(a.Id,Seed,surname,plan?.Woman??Woman(a.Id),attempt);
            if(!Names.Contains(a.Name)&&(surname==null||SurnameOf(a.Name)==surname))break;
        }
        Names.Add(a.Name);
        if(surname!=null){
            a.Born=Tick;a.MatureAt=a.Until=Tick+I("adult")*Year;
        }
        a.End=a.Born+(I("life0")+a.ExtraLife)*Year;
        if(!a.Child){a.Mind.Prepare();a.Stones=I("purse");}
        a.Values=DivineAxes(Seed,a.Id,a.Type);
        int n=1,bucket=Pick(1000);
        if(visitor)n=1+Pick(3);
        else while(n<5 && (bucket-=I("root"+n))>=0)n++;
        while(System.Numerics.BitOperations.PopCount((uint)a.Roots)<n)a.Roots|=1<<Pick(5);
        if(plan!=null)Customize(a,plan);
        int initial=FirstGoal(a,Pick(1000000));
        if(plan==null||plan.Goal<0)a.Goal=initial;
        a.Intent=a.Child?"待成年后自择志向":plan?.Goal>=0?"入世时由天道定志":"成年入世，依本心择志";
        var m=Maps[Area[site]];
        (a.X,a.Y)=cell<0?Spot(site):m.Point(cell);
        a.FromX=a.ToX=a.X;a.FromY=a.ToY=a.Y;
        a.Facing=(Facing)((int)Facing.SouthEast+a.Id%3);
        if(!a.Child){Local[site].Add(a);if(Local[site].Count==1)occupied.Add(site);}
        People.Add(a);Index.Add(a.Id,a);windows[a.Id%Month].Add(a);
        if(!initialPopulation&&Wild&&People.Count>=1000&&!a.Child&&!IsGreatWild(Area[site])&&C("mineWill")>0)
            m.PrepareRidges();
        dueActors.EnsureCapacity(People.Count);
        if(a.Child)return a;
        if(Wild)ObserveField(a);
        a.History.EnsureCapacity(16);
        BeginCraft(a);
        FactOf(a,Deed.Start,$"{a.OriginTrait}，年{CN(I("adult"))}，以炼气修士的身份在{Place(site)}入世，心性为{a.Temper.Name}，志在{Goals[a.Goal]}");
        Think(a,VoiceTopic.Entry);
        if(Wild&&!visitor&&StrandedOnIslet(a,Area[site],m.CellAt(a.X,a.Y)))StartDistress(a);
        if(!initialPopulation&&OpenShop(a))RefreshOffers(a);
        return a;
    }
    (double,double) Spot(int site)=>Outside(site);
    void FactOf(Actor a,Deed type,string text,int other=0,int art=-1,bool major=false,bool personal=false,FactTag tag=FactTag.None,HeartChange? change=null,int also=0,List<int>? companions=null){
        if(IsPossessed(a))text=ControlSource(type)+text;
        RecordLifeContext(a,other,also,companions);
        a.History.Add(new Fact(++Serial,Tick,type,a.Site,other,art,text,tag,change));
        TraceFact(a,a.History[^1]);
        GoalFromFact(a,type,tag);
        if(!personal&&major&&art<0){
            var s=MemberOf(a);
            bool turning=type is Deed.Devil or Deed.Clean&&(a.Rank>=2||s?.Leader==a.Id);
            RememberEvent(a.Site,(turning?TitleAt(a,s):a.Name)+" · "+text,"人物",a.Id,s?.Id??0,
                second:KnownId(other)?other:0,category:turning?(type==Deed.Devil?"入魔":"归正"):"细记");
        }
    }
    void Vow(Actor a,int target,string reason,bool divine=false){
        if(a.Goal==target||!divine&&IsPossessed(a))return;
        int past=a.Goal;a.Goal=target;a.Intent=reason;a.GoalChangedAt=Tick;
        string turn=$"由{Goals[past]}转而{Goals[target]}";
        FactOf(a,Deed.Vow,reason=="天道改志"?$"{reason}，{turn}":$"{turn}，缘于{reason}");
        if(!divine)React(a,$"从前想的是{Goals[past]}。经了这件事，往后的心力该用在{Goals[target]}上。",ThoughtKind.TurningPoint);
    }
    public void Star(Actor a){a.Star=!a.Star;}
    static readonly string[] costKeys=["cost0","cost1","cost2","cost3"];
    static readonly string[] conversionKeys=["conversion0","conversion1","conversion2","conversion3"];
    static readonly string[] movementKeys=["move0","move1","move2","move3","move4"];
    public double Need(Actor p)=>p.Rank<4?C(costKeys[p.Rank]):0;
    public double Apt(Actor a)=>Math.Pow(C("apt")/100,System.Numerics.BitOperations.PopCount((uint)a.Roots)-1);
    public double Rate(Actor a)=>a.Rank>=4?0:C("annual")*Apt(a)*InjuryFactor(a,LastingInjury.Channels)*(Wild?Efficiency(a)*Absorption(Aura(a.Site)):C("wild")/100*Sites[a.Site].Qi)*C(conversionKeys[a.Rank])*(1+Bonus(a,0))*(a.Stress>70?0.8:1)*DualRate(a);
    void Change(Actor a,int change){if(!IsPossessed(a))a.Mood=Math.Clamp(a.Mood+change,-100,100);}
    void Set(Actor a,Work act,long span,string reason,Distillation? furnace=null,bool waiting=false){
        TraceAction(a,act,span,reason);
        if(a.HostingAssembly>0&&act!=Rest&&Funds.Find(f=>f.Assembly?.Id==a.HostingAssembly) is {} assembly)
            EndAssembly(assembly,false);
        a.Errand=FieldErrand.None;
        if(act!=Wander){a.CallingOn=0;a.MarketVisit=false;}
        if(a.GiftFlight!=null)ReturnGiftBoat(a);
        // A detour around a crowded doorway renews the same journey.
        if(a.GiftFrom is {} sender&&(act!=Away||a.Target!=sender.Gift?.Destination)&&Get(a.Id)==a)
            ReturnGift(sender,"行程中断");
        if(a.Furnace!=null)AbandonFire(a);
        a.Furnace=furnace;
        CancelHerbTrip(a);a.ProduceTrip=null;
        if(a.ProduceWork!=null)StopProduce(a,"事务打断，采制中止");
        if(act!=Heal||a.Act!=Heal)a.WoundDosed=false;
        if(a.Act==Work.Construct&&act!=Work.Construct&&MemberOf(a) is {} court)ReleaseBuilder(court,a);
        if(IsPossessed(a)&&Get(a.Id)==a)Control!.DirectFlight=false;
        if(a.TalkWith!=0)LeaveTalk(a);
        if(a.RestAfterEscape>0&&act!=Heal){
            a.RestAfterEscape=0;a.SevereWound=false;
        }
        if(a.Party is {} outing&&act!=OutingRole(outing,a))LeaveOuting(a);
        if(a.Plan!=null)CheckCommitment(a,act);
        a.Mind.Interrupted=false;
        a.Leg=null;
        a.Act=act;
        if(a.Moment.Kind!=Gesture.None&&Get(a.Id)==a&&!CanPerform(a,a.Moment.Kind,a.Id==a.Moment.Lead))EndMoment(a);
        // A call reserves the helper only for the trip to that bank. A
        // washed-out route or another interruption can end it before arrival.
        if(a.RescueBank>=0&&(act!=Wander||a.Focus!=a.RescueBank))a.RescueBank=-1;
        if(a.TradingAt>=0&&(a.TradingAt!=MarketOf(a)||!MarketParticipant(a)))LeaveDesk(a);
        else if(a.TradingAt>=0&&act!=Rest){
            PackStall(a);
            if(a.Moving&&a.Asks!=null&&a.Mode is Way.Boat or Way.Sword)RefreshOffers(a);
        }
        if(Tick>0&&a.TradingAt<0&&OpenShop(a)&&Get(a.Id)==a){
            RefreshOffers(a);
            // A fair visitor can buy the goods that prompted the trip on arrival.
            if(Wild&&Fairs.Any(f=>f.Open&&f.Site==a.Site))SeekGoods(a);
            else if(a.Bag.Papers.Count==0)SeekGoods(a,(int)Design.Fire);
        }
        a.Why=reason;a.Since=Tick;a.Until=Tick+Math.Max(1,span);
        if(waiting)WatchIdleRest(a);
        else if(!a.OwnJourney)a.IdleFoot=null;
        if(a.Wards!=null&&a.OwnJourney&&Get(a.Id)==a)foreach(var p in a.Wards){
            if(p.Passenger)p.Until=a.Until;
            else EndPastime(p);
        }
    }
    void Halt(Actor a,string why){
        a.Target=-1;a.Focus=0;a.Pending=-1;Set(a,Rest,Month,why,waiting:true);
    }
    void Travel(Actor a,int destination,Work type,string why,bool guided=false,JourneyPurpose purpose=JourneyPurpose.Routine){
        string error=TravelLeg(a,destination,type,why,guided,false,purpose);
        if(error!=""){
            if(Wild&&purpose==JourneyPurpose.Routine)RememberBlockedRoad(a,destination,I("stay")*Month);
            Blocked(a,error);
        }
    }
    string TravelLeg(Actor a,int destination,Work type,string why,bool guided,bool preview,JourneyPurpose purpose=JourneyPurpose.Routine){
        if(UnsafeDestination(a,destination))return "彼岸无处落脚，另择去处";
        if(type==Aid)purpose=JourneyPurpose.Urgent;
        int next=Next(a,destination,out var transfer);
        if(next<0)return "行程受阻，"+RouteHint(a,destination);
        if(transfer is {} stop)next=Locate(stop.Map,stop.Cell);
        if(next!=destination&&UnsafeDestination(a,next))return "途中无处落脚，另择去处";
        if(purpose==JourneyPurpose.Mining&&Wild&&Area[a.Site]==Area[next]&&
            FlyMineRoute(a,next,Cell(next),type,why))return "";
        if(Area[a.Site]==Area[next]&&!SameLand(a.Site,next)){
            var m=Maps[Area[a.Site]];
            return CrossBarrier(a,next,m.Center(next),type,why,purpose);
        }
        // Healers take the direct route to a fixed meeting point. Estimation and
        // actual travel use identical geometry without consuming a wandering roll.
        if(TryCrossCountry(a,next,type,why,guided||type is Aid or Keep or Invite,purpose))return "";
        if(Wild&&Area[a.Site]==Area[next])return "陆路受阻，停下重新择路";
        a.FromX=a.X;a.FromY=a.Y;
        if(Wild&&Area[a.Site]!=Area[next]&&a.Step is {} step&&step.Matches(a,step.Start)){
            var foot=MotionAt(a);
            a.FromX=foot.X;a.FromY=foot.Y;
        }
        a.Target=next;
        (a.ToX,a.ToY)=type is Aid or Keep or Invite?(Sites[next].X,Sites[next].Y):LodgingOrSpot(a,next);
        if(Area[a.Site]!=Area[next]){
            if(Wild)(a.ToX,a.ToY)=Outside(next);
            bool mountainGate=IsMountainGateCrossing(a.Site,next)&&MountainGateNext(a,destination)==next;
            bool fly=!mountainGate&&CanFly(a,next);
            int distance=Distance(a.Site,next);
            int gate=fly||mountainGate?0:gateIds[(a.Site,next)];
            BeginCrossing(a,type,why,fly,gate,distance,preview);
            return "";
        }
        return "陆路受阻，停下重新择路";
    }
    void BeginCrossing(Actor a,Work type,string why,bool fly,int gate,int distance,bool preview,PilotFlight? border=null){
        a.Mode=fly?Way.Flight:Way.Gate;
        // Mountain gates accept everyone on arrival. Use the next world
        // tick for the landing so a crossing remains atomic and saveable.
        long duration=fly?(long)Math.Ceiling(distance*TickRate/C("flightSpeed")):gate==0?1:I("gateTime");
        RealmFlight? route=null;
        if(fly&&Wild&&border==null&&!IsPossessed(a))
            route=PlanRealmFlight(a,ref duration);
        Set(a,type,duration,why);
        if(fly&&border==null)SpendFlight(a,Way.Escape,distance,Range(a));
        if(preview)return;
        LeaveDesk(a);
        a.CrossingId=++Serial;
        var c=new Crossing(a.CrossingId,a.Id,a.Site,a.Target,a.Mode,Tick,a.Until,gate,distance){
            Name=a.Name,Sect=MemberOf(a)?.Id??0,GeoStart=GeoEdits.Count,BorderPilot=border,Route=route
        };
        Register(c);Crossings.Add(c);
        Think(a,VoiceTopic.Cross);
    }
    public bool Send(Actor a,int destination,bool roam)=>Send(a,destination,roam,out _);
    public bool Send(Actor a,int destination,bool roam,out string error){
        if(!ValidSite(destination)){error="目的地不存在";return false;}
        if(a.Site==destination){error="已在此地";return false;}
        if(a.BusyField||a.Encounter!=null||a.Child||Get(a.Id)!=a||a.Moving||a.Act is Teach or Learn or Retreat or Heal or Aid){
            error=a.Child?"尚未成年，无法独自启程":"正忙，暂时无法启程";return false;
        }
        if(Next(a,destination)<0){error=RouteHint(a,destination);return false;}
        StartJourney(a,destination,roam?Wander:Away,"应天道指引，前往"+Place(destination),true);
        if(!a.Moving){error=a.Why;return false;}
        Forced(a,a.Act,true); // Also refreshes Local after departure.
        error="";
        return true;
    }
    void StartJourney(Actor a,int site,Work act,string why,bool guided=false){
        if(Next(a,site)<0){Blocked(a,"行程受阻，"+RouteHint(a,site));return;}
        a.Journey=act==Wander?2:1;
        a.Depth=0;a.Focus=site;
        Travel(a,site,act,why,guided);
        if(!a.Moving)return;
        FactOf(a,act==Wander?Deed.Roam:Deed.Leave,act==Wander?"离开"+Place(a.Site)+"，出外云游":"自"+Place(a.Site)+"启程，往"+Place(site),personal:Area[a.Site]!=Area[site]);
        if(act==Wander)Passing(a,"脚下这条路，不知能走到哪一方山水。");
    }
    // Reuse this list across ticks. Deaths resolve in reverse list order and actions
    // in forward order, as before. A prior action may postpone a partner's deadline.
    readonly List<Actor> dueActors=new();
    public void Advance(long steps){
        long dest=checked(Tick+steps);
        if(steps<0)throw new ArgumentOutOfRangeException(nameof(steps));
        if(Wild&&Tick==0&&dest>0)PlanWalks();
        while(Tick<dest){
            int lastConstruction=ConstructionRevision;
            changedMarkets=0;
            if(Control!=null)BeginControlTravel();
            Tick++;
            if(wolfGods.Count!=0)PruneWolfGods();
            if(Wild){HoldWalkers();FieldTick();ExpireDeclines();RealmTick();BuildTick();}
            if(Control!=null){
                if(Control.FreeCast&&Get(Control.Id)?.Encounter==null)Control.FreeCast=false;
                if(Control.TargetId!=0&&(Get(Control.TargetId) is not {} target||Get(Control.Id) is not {} player||OnMap(target)!=OnMap(player))){
                    CancelGreeting();Control.TargetId=0;
                }
                StepControlTravel();
            }
            // Only active deadlines need service between monthly settlements.
            if(Tick%Month==0){
                AdvanceRegions();
                if(Wild){
                    GrowForest();
                    ReviewPolicies();FieldMonth();
                    foreach(var s in Sects.Values)ManageRequisitions(s);
                }
                for(int i=People.Count-1;i>=0;i--){
                    Actor a=People[i];
                    if(Tick>=a.End){Die(a,"寿元已尽");continue;}
                    if(a.OreCredit>0&&a.Stones<int.MaxValue){CreditOre(a,0);RefreshOffers(a);}
                    if(a.Child){Childhood(a);continue;}
                    if(a.NextYear<=Tick){a.NextYear+=Year;Annual(a);}
                    Monthly(a);
                }
                ArrayBookMonth();
                SectMonth();
                if(Wild)foreach(var court in Sects.Values)ArrayMonth(court);
                TradeMonth();
                if(Wild)ReviewFoundingCalls();
            }
            if(Wild)ReviewHoldings();
            if(notices.Count!=0)DeliverNotices();
            if(appeals.Count!=0)DeliverAppeals();
            bool needLocals=false;
            double recovery=C("restStamina")/(100*TickRate);
            dueActors.Clear();
            SyncActivity();
            if(rowCount>=4096&&Environment.ProcessorCount>=4){
                if(flightSamples.Length<rowCount)flightSamples=new FlightSample[rows.Length];
                SimulationBlocks((rowCount+255)/256,SampleFlights);
            }
            for(int i=People.Count-1;i>=0;i--){
                if(activity.Due[i]>Tick){
                    if(!activity.CheckStamina[i])continue;
                    // A previous plan may have sampled this precise instant.
                    // Any hold or change of journey wakes the full actor pass.
                    ref readonly var stamina=ref activity.Stamina[i];
                    if(stamina.At==Tick)People[i].Fatigue=stamina.Value;
                    else {
                        // A rest, stroll or freshly started journey still gets its
                        // exact stamina calculation on every tick. Other service
                        // deadlines and wakes are independent of recovery.
                        var actor=People[i];
                        ref readonly var row=ref rows[i];
                        if(row.Local&&!row.Special&&actor.Leg==null&&directTick!=Tick){
                            if(actor.Fatigue>0)actor.Fatigue=Math.Max(0,actor.Fatigue-recovery);
                        }else StepStamina(actor,recovery);
                        if(actor.Leg==null&&actor.Fatigue<=0)activity.CheckStamina[i]=false;
                    }
                    continue;
                }
                var p=People[i];
                if(activity.Due[i]==SampledFlight){
                    ApplyFlight(i,p,recovery);
                    continue;
                }
                if(p.Moment.Lead==p.Id&&!TryMoment(p,out _))EndMoment(p);
                if(p.ToolSpent>0||p.EscapeSpent>0||p.Leg is {Flight:>0})StepFlightBalance(p);
                if(p.Pilot!=null&&p.Encounter==null)StepPilot(p);
                if(p.Leg!=null||p.Fatigue>0)StepStamina(p,recovery);
                if(p.Furnace is {} job&&p.End>Tick)CheckFurnace(p,job);
                if(p.ProduceWork is {} production&&p.End>Tick)CheckProduce(p,production);
                if(p.End<=Tick){Die(p,"寿元已尽");continue;}
                if(p.NaturalEnd==Tick&&p.Benefits.Months>0)RecordBorrowedYears(p);
                if(p.Studies!=null&&p.Step?.Passage==null)StudyTick(p);
                if(p.Manuals is {} lib)StudyBooks(p,lib);
                activity.Due[i]=p.NextService(Tick,out activity.CheckStamina[i]);
                // A failed job can reissue its rest with a new Until. The
                // actor's own deadline still wakes it on the first overdue tick.
                if(p.IdleFoot is {} idle&&p.Act==Rest){
                    long due=IdleDeadline(idle);
                    if(due>Tick)activity.Due[i]=Math.Min(activity.Due[i],due);
                    else if(!OrdinaryWait(p))p.IdleFoot=null;
                    else if(StillWaiting(p,p.X,p.Y,Tick))p.Until=Tick;
                }
                if(p.Until<=Tick&&!p.BusyField&&!p.Passenger&&p.Encounter==null){
                    dueActors.Add(p);
                    if(!needLocals&&(!p.Moving||p.Act==Seek||p.Cargo.Count>0))needLocals=true;
                }
            }
            ResolveYin();
            // En route actors cannot socialize. Only decisions (including
            // lessons) need a settlement snapshot taken before the first Finish.
            if(ActiveDuels.Count>0)AdvanceDuels();
            StepControlCombat();
            if(collateralHits.Count>0)ResolveCollateralHits();
            if(Wild)AdvanceDiplomacy();
            // Snapshot after duels and diplomacy. During Finish the live
            // checks still see every change made by previous actors.
            batchPeers=Wild&&People.Count>=1000&&(dueActors.Count>=96||needLocals&&dueActors.Count>=12);
            if(batchPeers||needLocals)SyncActivity();
            if(batchPeers)peerColumns.Begin(this);
            try{
                if(needLocals)Groups(true);
                // A birth appends an identity. Newborns never act in their birth tick.
                for(int i=dueActors.Count-1;i>=0;i--){
                    var a=dueActors[i];
                    if(a.Until>Tick||Get(a.Id)!=a||a.Encounter!=null)continue;
                    if(a.Child)GrowUp(a);else Finish(a);
                }
            }finally{
                if(batchPeers){peerColumns.End(this);batchPeers=false;}
            }
            if(Tick%Month==0)ChildrenAtHome();
            else if(Tick%Month==MeetWalk)MeetPlaymates();
            if(Tick%Year==0){PruneHerbs();PruneProduce();NewYear();TryNaturalInsight();ConsiderForgeInsight();ArrayInsight();}
            TradeTick();
            if(Wild&&(lastConstruction!=ConstructionRevision||changedMarkets!=0)){
                for(int map=0;map<Maps.Length;map++)
                    if(NeedsFootProtection(map,lastConstruction))ProtectFeet(map);
            }
            if(LastShots!=null)AdvanceLastShots();
            if(WildFighters is {Count:>0} fighters)WildCombatTick(fighters);
            if(Mountains!=null)WildTick();
            MountainTick();
            if(Meets.Count!=0)AdvanceMeets();
            if(ActiveDuels.Count>0)AdvancePursuitWolves();
            StepGreeting();
            if(Wild){
                WorkMineExits();
                PlanWalks();
            }
        }
    }
    void Annual(Actor a){
        AnnualPurse(a);
        if(a.Stranded||IsPossessed(a))return;
        ReconsiderGoal(a);
        ConsiderTreasure(a);
        ConsiderRobe(a);
        FindWearable(a);
        if(a.Ties!=null&&a.Pupils.Count>0&&Dying(a))LeaveWord(a);
        int ease=(int)Math.Ceiling(Math.Abs(a.Mood)*C("ease")/100);
        Change(a,-Math.Sign(a.Mood)*ease);
        if(a.Left(Tick)<=I("legacy")&&a.Arts.Count>0&&a.Arts.Any(i=>AwaitingPupil(a,i))){
            a.Concern="余寿渐短，尚有功法未传";
            EncourageGoal(a,Aspiration.Teach,"所学恐将失传",17);
            Think(a,VoiceTopic.Legacy,Laws[a.Arts.First(i=>AwaitingPupil(a,i))].Name);
        }
    }
    void Monthly(Actor a){
        RelationsMonth(a);
        if(a.Encounter!=null||a.BusyField){TraceMonth(a,"occupied");return;}
        if(a.Step?.Passage!=null&&!a.Moving){TraceMonth(a,"passage");return;}
        if(a.Act==Meditate&&!CanMeditateHere(a)){
            TraceMonth(a,"relocate");
            if(IsPossessed(a))ControlIdle(a);else SeekMeditationGround(a);
            return;
        }
        if(a.Bag.AttireItems is {Count:>0}&&a.Id%12==Tick/Month%12)ConsiderCare(a);
        else if(a.BrokenSlots!=0&&a.Id%3==Tick/Month%3&&I("wearRepairAt")>0)ConsiderCare(a,retry:true);
        if(a.Disability is {} wound)Rehabilitate(a,wound);
        ReadHeldBooks(a);
        if(!a.ManualArts&&a.MainSecret==SecretArt.None&&a.Manuals!=null)AutoSecret(a);
        if(IsPossessed(a)){ControlMonth(a);return;}
        if(a.Bag.Medicines is {Count:>0})TakeNeededDose(a);
        if(a.Rank==0&&a.Bag.Pills>0)ConsiderPassingPills(a);
        if(a.Path==Discipline.Spirit)TendWolves(a);
        // A productive shift takes this month's practice, including its spirit recovery.
        // Evaluating a shortage or finding nothing worth making leaves the month free.
        if(a.Shop.Next<=Tick&&a.Act is Rest or Meditate&&!DualPractice(a)&&OpenShop(a))WorkAtBench(a);
        if(a.Act==Meditate&&a.Shop.LastWork!=Tick){
            Practice(a,Rate(a)*ArrayCultivation(a)/12);
        }
        if(a.Corresponding&&a.Invitation is {} plan)StudyWhileWaiting(a,plan);
        if(a.OnDuty&&a.Plan is {} order){
            if(a.Act==Keep||order.Depart>0&&order.Purpose==Invite){
                if(CanMeditateHere(a))Practice(a,Rate(a)/12);
            }else StudyWhileWaiting(a,order);
        }
        TraceMonth(a,"ordinary");
        if(a.Arts.Count>0||a.Stress>0||a.DarkPath)ResolveStress(a);
        if(a.Demon>0)TendMind(a);
    }
    void Finish(Actor a){
        if(a.HostingAssembly!=0&&KeepHosting(a))return;
        if(!a.Moving&&FinishMeetTrip(a))return;
        if(a.Corresponding){ReadReply(a);return;}
        if(a.OnDuty){
            if(a.Party is {} party)CheckOuting(a,party);else FinishDuty(a);
            return;
        }
        if(a.Moving){
            Actor? visited=null;
            var kind=a.Act;
            bool crossed=a.CrossingId!=0;
            var landing=MotionAt(a);
            if(a.GiftFlight!=null)ReturnGiftBoat(a);
            if(a.GiftFrom!=null&&RetryGiftDoor(a,landing))return;
            if(!crossed||landing.Airborne)a.Facing=landing.Facing;
            int outwardCapacity=a.Leg?.FlightCapacity??0;
            a.Leg=null;
            if(kind==Stroll&&(!IsPossessed(a)||Control!.Order=="漫步")){TurnAround(a,outwardCapacity);KeepFoot(a);return;}
            if(a.AirStep>=0){a.AirStep=-1;a.AirRatio=0;a.Mode=Way.Road;}
            a.Route=null;a.Footpath=null;a.FourWayLeg=false;a.Entry=a.Exit=0;
            var border=crossed?Passage(a)?.BorderPilot:null;
            if(crossed){
                if(!IsPossessed(a)&&Passage(a) is {Mode:Way.Gate,GateId:0}&&HumanMountainGates.Contains(a.Target))
                    (a.ToX,a.ToY)=MountainReturnFoot(a,a.Target);
                Resolve(a,"抵达");
            }
            bool onFoot=!crossed&&a.Step?.Matches(a,Tick-1)==true;
            a.Site=a.Target;a.X=onFoot?landing.X:a.ToX;a.Y=onFoot?landing.Y:a.ToY;a.Target=-1;
            TraceLanding(a);
            if(Mountains!=null&&IsGreatWild(Area[a.Site])){
                int intended=a.Site;
                BossLanding(a);
                // A blocked den mouth can move the landing to a safe neighbour.
                // Finish the final leg there instead of routing back into it.
                if(crossed&&a.Site!=intended&&a.Focus==intended&&kind is Wander or Away&&
                    a.Party==null&&!IsPossessed(a))a.Focus=a.Site;
            }
            KeepFoot(a);
            if(a.Wards is {Count:>0})Accompany(a,crossed);
            if(Wild&&!a.Settled&&!IsGreatWild(Area[a.Site])){a.Home=a.Site;a.Journey=0;}
            if(a.CrossingGoal!=null)ReachedOtherLand(a);
            if(border!=null&&IsPossessed(a)){
                ResumeBorderFlight(a,border);
                return;
            }
            if(border is {Care:>0}){LandWounded(a,border);return;}
            if(kind==Heal&&a.RestAfterEscape>0){
                ResumeCare(a,"已撤至后方，包扎养伤");return;
            }
            if(a.HerbTrip is {} gathering){PickOnArrival(a,gathering);return;}
            if(a.ProduceTrip is {} material){ProduceArrival(a,material);return;}
            if(a.GatherLoad is {} gatherLoad&&kind==Wander&&CourtById(gatherLoad.Court) is {} court&&a.Site==VaultSite(court)){
                a.Act=Rest;a.Focus=0;
                if(ReturnCourtGathering(a)&&a.Moving)return;
                Set(a,Rest,Month/2,"运料归来，稍作休息");return;
            }
            if(a.GiftFrom is {} sender){DeliverGift(a,sender);return;}
            if(FinishMeetTrip(a))return;
            if(kind==Wander&&Funds.Count>0&&ArriveAssembly(a))return;
            // Keep the real group, appointment or patient in charge of arrival.
            if(IsPossessed(a)&&a.Party==null&&a.Plan==null&&kind!=Aid&&
                !(kind==Seek&&Control!.Order=="寻徒"||kind==Rejoin&&Control!.Order=="漫步")){ControlArrival(a,crossed);return;}
            if(kind==Work.Construct){ArriveAtWorks(a);return;}
            if(kind==Rejoin){
                Reward(a,Stroll);
                Set(a,Rest,Month,"漫步归来，稍作休息");
                if(a.Sword==0&&C("findSword")>0&&Chance(C("findSword")))GiveSword(a,false);
                if(a.Boat==0&&C("findBoat")>0&&Chance(C("findBoat")))GiveBoat(a,false);
                return;
            }
            if(kind==Lodge){Set(a,Rest,Month,"回到"+Lodging(a)+"，稍作休息");return;}
            if(kind==Arrive){Set(a,Rest,Month,restText[a.Site]);return;}
            if(kind==Revenge){ReachDispute(a);return;}
            if(kind==Aid){
                // The battle, not the patient, owns a call to arms. Arrivals
                // within sight already joined in AdvanceDuels before Finish.
                if(a.VisitWho==0){
                    Halt(a,"赶到求救处，已不见交手，暂歇片刻");return;
                }
                var patient=Get(a.VisitWho);
                if(patient==null||patient.Act!=Heal||patient.RestAfterEscape>0||patient.Mind.Tended||patient.Site!=a.Focus||patient.Until<=Tick+1||
                    Claimed(patient,a)){
                    if(patient==null||!InConversation(a,patient))Blocked(a,"未能找到伤者",Inhibit.Gone,"不知如今伤势如何了。");
                    else if(patient.Mind.Tended||Claimed(patient,a))
                        Blocked(a,"已有同道相助，不必再赶路",Inhibit.Claimed,"有人照应"+patient.Name+"，我也放心了。");
                    else Blocked(a,"伤者已无须照料，不必再赶路",Inhibit.Gone,patient.Name+"已无大碍，真是万幸。");
                    return;
                }
                if(a.Site==a.Focus){
                    a.Depth++;if(a.Site==a.Home)a.Journey=0;
                    Tend(a,patient);return;
                }
                var reach=ArrivalForAid(a,patient);
                if(reach<0||reach>=patient.Until-1){
                    if(reach<0)Blocked(a,"救护的去路已断");
                    else Blocked(a,"抵达前伤势便会痊愈，暂且停步",Inhibit.TooFar,
                        "等我赶到，"+patient.Name+"的伤也该好了。");
                    return;
                }
            }
            if(a.Party is {} outing){CountTrip(a);CheckOuting(a,outing);return;}
            if(kind is Keep or Invite&&a.Plan is {Purpose:Summon or Invite} joint){JointArrival(a,joint);return;}
            if(kind==Invite||kind==Keep&&(a.Invitation==null||Tick>a.Invitation.Expires)){
                Blocked(a,"约期有变，暂且停步",Inhibit.Broken,"既已错过约期，还是改日再约吧。");return;
            }
            if(kind is Keep or Visit&&a.VisitWho>0){
                var friend=Get(a.VisitWho);
                if(friend!=null&&friend.Site==a.Site&&!friend.Moving&&Shuns(friend,a.Id)){
                    Decline(friend,a,"拜访");Blocked(a,"对方因旧怨不愿相见",Inhibit.Distrust);return;
                }
                if(a.Site!=a.Focus){Travel(a,a.Focus,kind,a.Why);return;}
                if(friend==null||friend.Site!=a.Focus||!InConversation(a,friend)||Solitary(friend)||!Free(friend)){
                    if(friend==null)Blocked(a,"未能见到故友，停下访友的脚步",Inhibit.Gone,"也不知他如今身在何处。");
                    else if(friend.Site!=a.Focus||friend.Moving)
                        Blocked(a,"故友已离开，暂且停步",Inhibit.Gone,"与"+friend.Name+"错过了，改日再来吧。");
                    else Blocked(a,"故友无暇相见，改日再访",Inhibit.Busy,friend.Name+"正忙，我就不打扰了。");
                    return;
                }
                if(a.Site==a.Focus){
                    if(kind==Keep){
                        ClearInvitation(a.Invitation!);
                        Reward(a,Visit);
                    }
                    visited=friend;
                    Social(a,friend,true);
                    if(kind==Keep){
                        // An accepted visit counts only at the actual reunion.
                        CostlyVisit(a,friend);
                        if(HasNature(friend,"寡信"))Shape(friend,Experience.Conviction,"守信","守约等到"+a.Name+"来访",other:a.Id);
                    }
                    a.VisitWho=0;a.Concern="";
                }
            }
            if(kind==Work.Return && a.Site!=a.Home){Travel(a,a.Home,kind,"沿途返乡");return;}
            if(kind!=Work.Return&&a.Site!=a.Focus){Travel(a,a.Focus,kind,a.Why);return;}
            if(kind!=Seek)Reward(a,kind);
            if(kind==Work.Return){
                a.Journey=0;Change(a,I("home"));if(!crossed)FactOf(a,Deed.Return,"归至"+Place(a.Home));
                Passing(a,"又见故乡的山色，心里也安定了些。");a.Concern="";
            }else {
                if(!crossed)FactOf(a,Deed.Reach,reachedText[a.Site]);
                CountTrip(a);Change(a,I("travel"));
                if(kind is not (Visit or Keep or Seek))Passing(a,a.Goal==1?"此间山水可记在心里，还想看看更远的地方。":"行路辛苦，先在此歇脚。");
            }
            if(Wild&&a.RescueBank==a.Site){
                a.RescueBank=-1;
                Set(a,Rest,Month,"已至岸边，准备接应");return;
            }
            if(Wild&&a.Cargo.Count>0&&a.Cargo.Any(load=>VaultSite(load)==a.Site)){
                a.Act=Rest;a.Focus=0;
                foreach(var load in a.Cargo.ToArray())
                    if(VaultSite(load)==a.Site&&DeliverCargo(a,load)&&a.Moving)return;
                Decide(a);
                return;
            }
            if(Chance(InjuryRisk(a))){
                if(visited!=null&&kind==Keep)Reward(visited,Keep);
                if(kind==Seek)Defer(a,Seek,Inhibit.Refused);
                RoadWound(a);return;
            }
            if(kind==Seek){
                // Apprentice requires both parties to have finished travelling.
                a.Act=Rest;SeekPupil(a,true);return;
            }
            if(kind==Wander&&a.TaskMine>=0&&Mines.TryGetValue(a.TaskMine,out var mine)&&a.Site==mine.Mouth){
                Set(a,Rest,1,"抵达矿口，准备交班");return;
            }
            if(kind==Wander&&a.Errand!=FieldErrand.None){FinishErrand(a);return;}
            // Survey as soon as the elected leader arrives. Ordinary rest may
            // move a traveller aside and change the address before the next choice.
            if(kind==Wander&&Funds.Count>0&&!IsPossessed(a)&&a.Cargo.Count==0&&a.Party==null&&
               Funds.Find(f=>f.Leader==a.Id&&f.Site==a.Site&&f.Short==0&&f.LandShort==0) is {} opening){
                Set(a,Rest,Month,"亲至山门，勘定开宗地基");
                if(CompleteFund(opening))a.Why="新宗落成，安顿同门";
                return;
            }
            int calling=a.CallingOn;bool atMarket=a.MarketVisit;
            bool returnedByGate=crossed&&a.NextWild>Tick&&HumanMountainGates.Contains(a.Site);
            // Let passage steering carry returnees out in different directions
            // before choosing another shared destination from the gate.
            Set(a,Rest,returnedByGate?Month:a.MountainQuarry!=0?1:IsGreatWild(Area[a.Site])?12:I("stay")*Month*(a.Journey==2?2:1),
                returnedByGate?"已还界，走出界门通路":kind is Visit or Keep?"与故友叙旧后，暂歇于"+Place(a.Site):restText[a.Site]);
            if(kind==Wander&&calling!=0&&Get(calling) is {} local&&TimeForCompany(a)&&Receptive(a,Talk)&&
                local.BuildingUntil<=Tick&&CanMeet(a,local)&&Chance(PersonalChance(78,local,Talk))&&BeginTalk(a,local,3*Month)&&atMarket){
                a.Why="赶集遇见"+local.Name+"，交流山中见闻";
                local.Why="在山集与"+a.Name+"论道";
                FactOf(a,Deed.Meet,"在"+Place(a.Site)+"赶集，遇见"+local.Name,local.Id);
            }
            if(visited!=null){
                ShowMoment(Gesture.Visit,a,visited);
                if(!IsPossessed(a))ContinueVisit(a,visited);
                if(kind==Keep)Reward(visited,Keep);
            }
            return;
        }
        if(a.Mind.Interrupted&&a.TalkWith!=0)LeaveTalk(a);
        if(!a.Mind.Interrupted)switch(a.Act){
            case Heal:{
                bool severe=a.SevereWound,lasting=a.DisabledByWound;
                if(severe&&!a.Mind.Tended)Survived(a);
                a.SevereWound=false;Dismiss(a,false);a.Mind.Tended=false;
                string outcome=lasting?"新伤已愈，旧患仍在（"+a.Disability!.Title+"）":"伤势痊愈";
                if(severe)LifeEvent(a,Deed.Recover,"重伤调养至今，"+outcome,lasting?"新伤已经养好，旧患往后仍得留意。":
                    "这场重伤总算熬过去了，可以一点点恢复往日的修行。");
                else FactOf(a,Deed.Recover,outcome);
                Reward(a,Heal);break;
            }
            case Retreat:Breakthrough(a);break;
            case Teach:case Learn:CompleteLesson(a);break;
            case Talk:if(!FinishTalk(a))return;break;
            case Meditate:
                if(!CanMeditateHere(a))break;
                if(!IsPossessed(a)&&a.Ties?.Secrets!=null)Demonstrate(a);
                Reward(a,Meditate);break;
            case Calm:case Aid:Reward(a,a.Act);break;
        }
        if(a.Encounter!=null)return;
        if(IsPossessed(a)){ControlIdle(a);return;}
        if(a.GatherLoad!=null&&ReturnCourtGathering(a)){
            if(!a.Moving)Set(a,Rest,Month/2,"交付物产，稍作休息");
            return;
        }
        if(a.Act==Rest&&a.MountainQuarry==0&&WalkHome(a))return;
        if(a.Act is Heal or Aid or Retreat or Court or Raise)a.Act=Rest;
        Decide(a);
    }
    void RoadWound(Actor a){
        if(a.TaskMine>=0&&!a.Seize&&!a.Guard)RestMineRoute(a);
        a.InjuryUntil=Tick+MemorySpan;
        FactOf(a,Deed.Injured,"行路受伤，暂歇于"+Place(a.Site));
        Think(a,VoiceTopic.OldWound);Change(a,-9);
        a.Mind.Tended=false;
        Set(a,Heal,HealingTime(a,I("heal")),"途中负伤，待伤愈后再定行程");
        Forced(a,Heal,IsPossessed(a));NotifyWound(a);
    }
    void Breakthrough(Actor a){
        if(a.Refining){Reward(a,Retreat);Promote(a,false);return;}
        if(a.Rank>=4||a.Xp<Need(a))return;
        if(Chance(C("chance"+a.Rank))){Reward(a,Retreat);Promote(a,false);}
        else{
            a.Xp=Math.Max(0,a.Xp-Need(a)*C("loss")/100);a.Retry=Tick+I("retry")*Year;
            a.Spirit=Math.Min(a.Spirit,Stats(a).Spirit);
            Defer(a,Retreat,Inhibit.Failed,a.Retry);
            Change(a,-12);Haunt(a,1,"冲关失利");
            FactOf(a,Deed.Fail,$"冲击{Ranks[a.Rank+1]}未成，暂息调养",tag:FactTag.Attempt);
            TurningPoint(a,VoiceTopic.Failed,Ranks[a.Rank+1]);
            if(PastOf(a).Failures>=2)
                Shape(a,Experience.Discovery,Reading(a,(Ti,Ni,"执着"),(Se,Te,"好胜"),(Fi,Ne,"进取"),(Si,Fe,"忍让")),
                    $"冲击{Ranks[a.Rank+1]}第{PastOf(a).Failures}次受挫");
        }
    }
    public void Promote(Actor a,bool gift){
        if(a.Child||a.Rank>=4||!Index.ContainsKey(a.Id))return;
        if(a.Act==Retreat)Halt(a,"冲关已毕");
        bool pill=a.Refining;a.Refining=false;
        a.Rank++;a.Xp=0;a.NaturalEnd=Tick+(I("life"+a.Rank)+a.ExtraLife)*Year;
        if(a.Rank>1&&a.SealedArts!=null)DivineRestoreArts(a);
        if(a.Rank!=1){ChooseWearables(a);a.Spirit=Stats(a).Spirit;}
        if(a.Rank>=3&&!a.Auto){a.Star=true;a.Auto=true;}
        Change(a,I("happy"));
        string ascent=(gift?"得天道点化，晋入":pill?"筑基丹炼化完毕，晋入":"闭关功成，晋入")+Ranks[a.Rank];
        RecordAscent(a,ascent);
        FactOf(a,gift?Deed.Gift:Deed.Win,ascent,personal:true,
            tag:pill&&!gift?FactTag.Pill:FactTag.None);
        if(a.Rank==1){
            EnterPath(a);
            ChooseWearables(a);a.Spirit=Stats(a).Spirit;
            foreach(var item in a.Bag.Gear)FitBest(a,item);
        }
        if(a.Rank>1&&a.Encounter==null)FitForBattle(a,a.Party!=null);
        if(!gift&&!pill&&PastOf(a).Overcame is var failed&&failed>=2)
            Shape(a,Experience.Discovery,"执着",$"冲击{Ranks[a.Rank]}屡败{failed}次，仍坚持到破境",2);
        else if(!gift&&!pill&&PastOf(a).Overcame==1)
            Shape(a,Experience.Discovery,Reading(a,(Ni,Te,"进取"),(Ti,Si,"执着"),(Se,Ne,"好胜"),(Fi,Fe,"谦和")),
                "受挫后再度冲关，终入"+Ranks[a.Rank],2);
        TurningPoint(a,VoiceTopic.Victory,Ranks[a.Rank]);
    }
}
