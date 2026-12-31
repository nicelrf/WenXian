using static WenXian.Sim.Work;
namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckRaids(Rules rules,Action<bool,string> check){
        const int mid=32*64+32;
        World Sample(int seed=418,int distance=3){
            var map=Region.Generate(seed,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray());
            var w=new World(seed,0,rules,new(rules.Default){
                ["plunder"]=100,["ransom"]=17,["visitors"]=0,["shopChance"]=0,["artisanRate"]=0,
                ["risk"]=0,["disciples"]=0,["sectChance"]=0
            },[map]);
            var a=w.SpawnAt(0,mid,new BirthPlan{NatureIds=[HeartId("贪婪")]});
            foreach(int offset in new[]{-1,-64,-2}){
                var b=w.SpawnAt(0,mid+offset,new BirthPlan{NatureIds=[HeartId("残暴")]});
                a.PreviouslyMet(b);w.Link(a,b).Like=w.Link(b,a).Like=72;w.Attune(b,Keep,1);
            }
            var t=w.SpawnAt(0,mid+distance,new BirthPlan{NatureIds=[HeartId("质朴")]});
            foreach(var p in w.People){
                p.Until=Year*3;p.Stones=100;
                p.Bag.AddPaper(Design.Fire,0,2,16);w.RefreshOffers(p);
            }
            t.Xp=w.Need(t)*.21;
            w.AcquireWear(t,Armory.Get(0,BodySlot.Robe,Affinity.Myth),true);
            w.Advance(1);w.Groups();
            return w;
        }
        static Actor Lead(World w)=>w.People[0];
        static Actor Mark(World w)=>w.People[4];
        World Clone(World w)=>Storage.Decode(Storage.Encode(w),rules);
        static void Until(World w,Func<bool> done){
            long end=w.Tick+3*Year;
            while(w.Tick<end&&!done())w.Advance(1);
            if(!done())throw new Exception("合抢超时 "+w.Tick+" "+string.Join(" | ",w.People.Select(p=>p.Name+p.Why)));
        }
        {
            var offer=Sample();var host=Lead(offer);var mark=Mark(offer);
            var loot=offer.CovetedPrize(host,mark)!;
            var candidate=offer.People.First(p=>offer.WillJoinRaid(host,p,mark,loot));
            candidate.Stones=int.MaxValue;
            string beforeOffer=Storage.Hash(offer);
            check(!offer.WillJoinRaid(host,candidate,mark,loot)&&Storage.Hash(offer)==beforeOffer,
                "原本愿意赴约的帮手钱袋满后拒绝邀请，未消耗随机数或转移财物");
        }
        CheckRaidRetreat(Sample,rules,check);
        // The owner is two qi layers higher. Keep the original 64 cases
        // and add a live defeat that exercises both pursuit outcomes.
        const int prizeSeed=796;
        int decided=0,victories=0;
        foreach(int seed in Enumerable.Range(418,64).Append(prizeSeed)){
            var open=Sample(seed);open.Config["raidKill"]=0;
            if(!open.SeekPlunder(Lead(open))||Lead(open).Party==null)continue;
            Until(open,()=>Lead(open).Party==null&&open.ActiveDuels.Count==0);
            if(open.Raids!=1)continue;
            decided++;
            if(open.Duels[^1].Property!=""){
                victories++;
            }else if(Mark(open).Wearing(BodySlot.Robe)==null||open.People.Any(p=>p.Stones!=100))
                throw new Exception("失败一方不应分到灵石或宝物");
        }
        check(victories>0&&decided>victories,$"64 个场景及指定夺宝场里 {decided} 场开打，{victories} 场夺得原物，失败不分赃");
        int offers=0,battles=0;
        for(int seed=418;seed<482;seed++){
            var game=Sample(seed);
            foreach(var helper in game.People.Skip(1).Take(3))game.Attune(helper,Keep,0);
            Lead(game).Until=game.Tick+1;game.Advance(1);
            if(Lead(game).Party?.Kind!=OutingKind.Raid)continue;
            offers++;
            Until(game,()=>Lead(game).Party==null);
            if(Lead(game).Encounter?.RaidLeader==Lead(game).Id)battles++;
        }
        check(battles>0&&offers>battles,$"具备目标和熟人，64 次不指定应约的自主决断，发起 {offers} 次，成战 {battles} 次");
        var w=Sample(prizeSeed);w.Config["concede"]=100;
        check(w.RaidStrength(Lead(w))<w.RaidStrength(Mark(w))&&w.CovetedPrize(Lead(w),Mark(w))!=null,
            "目睹强敌穿戴更有用的装备，单打不敌");
        var spare=Sample();spare.Config["plunder"]=0;
        check(!spare.SeekPlunder(Lead(spare)),"关闭见财起意不会招人合抢");
        spare=Sample();Mark(spare).Hidden=true;
        check(!spare.SeekPlunder(Lead(spare)),"不隔空识破隐匿者的装备");
        spare=Sample();Lead(spare).PreviouslyMet(Mark(spare));spare.Link(Lead(spare),Mark(spare)).Like=90;
        check(!spare.SeekPlunder(Lead(spare)),"不邀人围攻好友");
        spare=Sample();foreach(var p in spare.People.Skip(1).Take(3))spare.Attune(p,Keep,2);
        check(spare.SeekPlunder(Lead(spare)),"发信人不能预知熟人是否愿意赴约");
        Until(spare,()=>Lead(spare).Party==null);
        check(spare.Raids==0&&spare.ActiveDuels.Count==0,"无人应邀时不单独硬抢");
        check(w.SeekPlunder(Lead(w))&&Lead(w).Party is {Kind:OutingKind.Raid,Asked.Count:3}&&Mark(w).Encounter==null,
            "修士自己相邀，锁定持宝人及其原物，目标仍能离开");
        var serial=Lead(w).Party!.Prize!.Serial;
        var second=Clone(w);
        check(Storage.Hash(second)==Storage.Hash(w),"夺宝信件和约定实物能读回");
        var missing=Clone(w);var owner=Mark(missing);
        var worn=owner.Wearing(BodySlot.Robe)!;missing.ChangeWear(owner,worn);
        var other=missing.SpawnAt(0,mid+3);other.Until=Year*3;
        check(missing.GiveWear(owner,other,worn),"持宝人在抢夺前将原物当面送走");
        Until(missing,()=>Lead(missing).Party==null);
        check(missing.Raids==0&&missing.ActiveDuels.Count==0,"宝物转手后不抢错人");
        var flee=Clone(w);
        check(flee.Send(Mark(flee),flee.Locate(0,mid+17),false),"收到邀约前持宝人可以照常动身");
        Until(flee,()=>Lead(flee).Party==null);
        check(flee.Raids==0&&flee.ActiveDuels.Count==0,"目标离开视线不追踪、不分赃");
        Until(w,()=>Lead(w).Party==null);
        check(w.ActiveDuels.Count==5&&w.ActiveDuels.All(d=>d.RaidLeader==Lead(w).Id&&d.Live!=null)&&
            w.Campaigns.Count==0&&w.ActiveDuels.Select(d=>d.Live!.A).Distinct().Count()==5,"帮手逐个到场，每人独立交锋且不引发宗战");
        second.Advance(w.Tick-second.Tick);
        check(Storage.Hash(w)==Storage.Hash(second),"异地邀约、集结和围攻读档续推一致");
        var stopped=Clone(w);
        check(stopped.StayDuel(stopped.People[1].Encounter!) is {Stayed:true}&&stopped.ActiveDuels.Count==0&&
            stopped.People.All(p=>p.Encounter==null&&p.Stones==100)&&Mark(stopped).Wearing(BodySlot.Robe)?.Id==serial,
            "止戈释放整场围攻，不发宝物");
        var death=Clone(w);death.Die(death.People[1],"寿尽");
        check(death.ActiveDuels.Count==0&&death.People.All(p=>p.Encounter==null)&&Storage.Hash(death)==Storage.Hash(Clone(death)),
            "有人中途身故，余人退出战斗并可读回");
        w.Advance(8);
        check(w.ActiveDuels.Count==5&&w.ActiveDuels.Count(d=>d.Live!.A.Casts>0)>=2,"多人同时施法或使用武器");
        second=Clone(w);
        check(Storage.Hash(w)==Storage.Hash(second),"战中存读保留目标、弹道、各自的伤势");
        Until(w,()=>w.ActiveDuels.Count==0);
        second.Advance(w.Tick-second.Tick);
        check(Storage.Hash(w)==Storage.Hash(second)&&w.Raids==1&&w.WarDuels==0&&
            w.People.All(p=>p.Encounter==null)&&Storage.Hash(w)==Storage.Hash(Clone(w)),"围攻只算一场，结算和读回完全一致");
        check(Lead(w).Bag.AttireItems?.Any(i=>i.Id==serial)==true&&Mark(w).Wearing(BodySlot.Robe)?.Id!=serial&&
            Mark(w).Stones==83&&w.People.Skip(1).Take(3).Sum(p=>p.Stones)==317&&w.People.Sum(p=>p.Stones)==500,
            "合力击败更强的持宝人，主谋得原物，三个帮手实分17枚，灵石守恒");
        check(w.People.Take(4).All(p=>Mark(w).Ties?.Cases?.Any(x=>x.Cause==Offense.Robbery&&x.Target==p.Id)==true),
            "被抢者记住主谋及出手的帮凶");

        int given=0,accepted=0;
        for(int seed=418;seed<482;seed++){
            var game=Sample(seed);
            foreach(var helper in game.People.Skip(1).Take(3))game.Attune(helper,Keep,0);
            var lead=Lead(game);
            if(!game.SeekPlunder(lead)||lead.Party is not {} invitation)continue;
            given+=invitation.Asked.Count;
            Until(game,()=>invitation.Stage!=OutingStage.Letters||lead.Party==null);
            accepted+=invitation.Members.Count-1;
        }
        check(given>accepted&&accepted>0,$"64 个定向场景，逐人收到 {given} 份合抢邀请，实际应邀 {accepted} 人次，拒绝 {given-accepted} 人次");
        spare=Sample();
        var friend=spare.People[1];
        friend.PreviouslyMet(Mark(spare));spare.Link(friend,Mark(spare)).Like=80;
        check(spare.SeekPlunder(Lead(spare))&&Lead(spare).Party!.Asked.Contains(friend.Id),
            "发起人无法读取帮手与宝主的私交");
        var invitationToFriend=Lead(spare).Party!;
        Until(spare,()=>invitationToFriend.Stage!=OutingStage.Letters||Lead(spare).Party==null);
        check(!invitationToFriend.Members.Contains(friend.Id),"收到夺宝邀请后，帮手自行拒绝围攻好友");
        spare=Sample();
        var pair=Lead(spare);var mate=Mark(spare);
        spare.FamilyOf(pair).Mate=mate.Id;spare.FamilyOf(mate).Mate=pair.Id;
        check(!spare.SeekPlunder(pair),"发起人不劫道侣");
        spare=Sample();
        var pupil=Lead(spare);pupil.Teacher=Mark(spare).Id;
        check(!spare.SeekPlunder(pupil),"发起人不劫师父");
        CheckRaidAid(Sample,rules,check);
        CheckRaidWards(Sample,rules,check);
        CheckRaidBonds(rules,Sample,check);
        CheckLargeRaid(rules,check);
        CheckGrownKin(rules,check);
        World? winning=null,defending=null,escaping=null;
        int complete=0,multi=0;
        int hunterWins=0,defenderWins=0,survivors=0;
        // Replay the same defeat with a short and a long head start.
        foreach(var (seed,pace) in Enumerable.Range(418,64).Select(i=>(i,i>=450?150:10))
            .Append((463,10)).Append((prizeSeed,10)).Append((prizeSeed,150))){
            var game=Sample(seed);
            game.Config["concede"]=0;game.Config["raidKill"]=100;
            game.Config["fleePace"]=pace;
            if(seed<450)game.Config["rounds"]=8;
            if(!game.SeekPlunder(Lead(game)))continue;
            Until(game,()=>game.ActiveDuels.Any(d=>d.RaidRun!=null)||Lead(game).Party==null&&game.ActiveDuels.Count==0);
            if(game.ActiveDuels.SingleOrDefault() is not {Chase:{} path} hunt)continue;
            if(!path.Caught){survivors++;if(hunt.First==5)escaping??=game;continue;}
            if(hunt.First==5){hunterWins++;winning??=game;}
            else{
                defenderWins++;
                var start=Clone(game);
                Until(game,()=>game.ActiveDuels.Count==0);
                check(game.Raids==1&&game.Duels.Single().DeathCount==game.DuelDeaths&&
                    game.Get(5)!=null&&game.DuelDeaths<=4&&game.Past.Values.All(p=>p.Killer==5)&&
                    game.People.Sum(p=>p.Stones)==500&&Storage.Hash(game)==Storage.Hash(Clone(game)),
                    $"反击场景 {seed}，{start.ActiveDuels.Single().RaidRun!.Fugitives.Count+1} 人败逃，宝主击杀 {game.DuelDeaths} 人，计入同一场合抢，原物和灵石可读回");
                if(game.DuelDeaths>=2)multi++;
                if(game.DuelDeaths==4){complete++;defending??=start;}
            }
        }
        check(multi>0&&complete>0,$"强制拒降追击，{multi} 场反杀多人，其中 {complete} 场四名劫匪全部身亡");
        check(winning!=null&&defending!=null&&escaping!=null,$"开启追击的场景中，宝主被追上 {hunterWins} 次，劫匪被追上 {defenderWins} 次，摆脱追击 {survivors} 次");
        var run=winning!;
        var chase=run.ActiveDuels.Single();
        var item=chase.Stake!.Serial;
        check(run.People.Count==5&&run.Raids==0&&run.DuelDeaths==0&&run.People.All(p=>p.Stones==100)&&
            Mark(run).Wearing(BodySlot.Robe)?.Id==item,"实地追逃期间人还活着，未提前分赃");
        var halt=Clone(run);
        check(halt.StayDuel(halt.ActiveDuels.Single()) is {Stayed:true,Fallen:0,Property:""}&&
            halt.DuelDeaths==0&&halt.People.All(p=>p.Encounter==null&&p.Stones==100)&&halt.Raids==1&&
            Storage.Hash(halt)==Storage.Hash(Clone(halt)),"追击中止戈保命、不交财物、只结算一次");
        var interrupted=Clone(run);
        interrupted.Die(Mark(interrupted),"寿尽");
        check(interrupted.ActiveDuels.Count==0&&interrupted.DuelDeaths==0&&interrupted.Past[5].Killer==0&&
            interrupted.Raids==1&&Storage.Hash(interrupted)==Storage.Hash(Clone(interrupted)),"追逃中另因身故不算被杀");
        var counter=defending!;
        var initial=counter.ActiveDuels.Single();
        check(initial.RaidRun!.Fugitives.Count==3&&counter.People.All(p=>p.Encounter?.Chase!=null),
            "四名劫匪同时奔逃，宝主只占据一条追击路线");
        var side=initial.RaidRun.Fugitives[0];var at=counter.MotionAt(counter.Get(side.First)!);
        var midFlight=Clone(counter);
        midFlight.Advance(initial.Next-midFlight.Tick);
        var moved=midFlight.MotionAt(midFlight.Get(side.First)!);
        check((at.X!=moved.X||at.Y!=moved.Y)&&midFlight.DuelDeaths==1&&midFlight.Raids==0&&
            midFlight.ActiveDuels.Single().First!=initial.First&&Storage.Hash(midFlight)==Storage.Hash(Clone(midFlight)),
            "首人被追上时其他人已跑远，追第二人时可存读");
        var afterStop=Clone(midFlight);
        var extra=afterStop.ActiveDuels.Single().RaidRun!.Fugitives.First();
        check(afterStop.StayDuel(extra) is {Stayed:true,DeathCount:1}&&afterStop.DuelDeaths==1&&
            afterStop.ActiveDuels.Count==0&&afterStop.People.All(p=>p.Encounter==null)&&afterStop.Raids==1&&
            Storage.Hash(afterStop)==Storage.Hash(Clone(afterStop)),"从旁路逃走者发起止戈，留下已经发生的死亡，余者停止追逃");
        var interruptedSide=Clone(counter);
        interruptedSide.Die(interruptedSide.Get(side.First)!,"寿尽");
        check(interruptedSide.ActiveDuels.Count==1&&interruptedSide.ActiveDuels.Single().RaidRun!.Fugitives.Count==2&&
            interruptedSide.Past[side.First].Killer==0&&Storage.Hash(interruptedSide)==Storage.Hash(Clone(interruptedSide)),
            "旁路逃走者寿尽，其他人仍可追逃，寿尽不算击杀");
        foreach(var sample in new[]{run,counter,escaping!}){
            var one=sample.ActiveDuels.Single();
            var trail=one.Chase!;
            sample.Advance((trail.End-sample.Tick)/2);
            var afterLoad=Clone(sample);
            check(Storage.Hash(sample)==Storage.Hash(afterLoad),"追击中存读一致");
            int total=sample==counter?4:1;
            for(int i=0;i<total;i++){
                var step=sample.ActiveDuels.Single();
                var before=sample.Tick;
                sample.Advance(step.Next-before);afterLoad.Advance(step.Next-before);
                check(Storage.Hash(sample)==Storage.Hash(afterLoad)&&
                    Storage.Hash(sample)==Storage.Hash(Clone(sample))&&sample.Tick>before&&
                    (sample!=counter||sample.Past[step.First].Tick==sample.Tick&&sample.Past[step.First].Killer==5),
                    "每段追逃各自结算，凶手、时间与续推一致");
                afterLoad=Clone(afterLoad);
            }
            check(Storage.Hash(sample)==Storage.Hash(afterLoad)&&Storage.Hash(sample)==Storage.Hash(Clone(sample))&&
                sample.ActiveDuels.Count==0&&sample.Duels.Count==1&&sample.Raids==1&&sample.Chases==total&&sample.WarDuels==0&&
                sample.DuelDeaths==(trail.Caught?total:0)&&sample.People.All(p=>p.Encounter==null),
                "围攻和追逃共记一场，击杀、遗物、伤势续推一致");
            var done=sample.Duels.Single();
            if(!trail.Caught){
                check(done.Fallen==0&&sample.Escapes==1&&done.Property==""&&sample.People.All(p=>p.Stones==100)&&
                    Mark(sample).Wearing(BodySlot.Robe)?.Id==one.Stake!.Serial,"宝主逃脱，追兵没拿到原物或灵石");
            }else{
                check(done.DeathCount==total&&done.Winner==one.Second&&sample.Past[one.First].Killer==one.Second&&
                    sample.Past[done.Fallen].Site==done.Site&&sample.People.Sum(p=>p.Stones)==500,"死亡地点、凶手和灵石守恒");
                if(one.First==5)
                    check(sample.Get(1)!.Bag.AttireItems!.Count(i=>i.Id==item)==1&&sample.People.Skip(1).Sum(p=>p.Stones)==317&&
                        sample.Get(1)!.Stones==183&&sample.Estates.Count==0,"追杀得手，先依约分17枚，余下遗物不重复领取");
                else check(done.Property==""&&sample.Get(5)!.Stones==500&&sample.Get(5)!.Wearing(BodySlot.Robe)?.Id==one.Stake!.Serial&&
                    done.RaidFallen is {Length:4}&&sample.Past.Values.Select(p=>p.Tick).Distinct().Count()==4&&sample.Estates.Count==0,
                    "宝主四次追上并反杀全部劫匪，保住原物，每份遗物只收一次");
            }
            sample.Advance(Year);afterLoad.Advance(Year);
            check(Storage.Hash(sample)==Storage.Hash(afterLoad)&&Storage.Hash(sample)==Storage.Hash(Clone(sample)),
                "追逃读档后再过一年一致");
        }
    }
}
