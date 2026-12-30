using static WenXian.Sim.Work;
namespace WenXian.Sim;
public sealed partial class World {
    // Test the aftermath of a defeat separately from a voluntary withdrawal.
    static void KnockDownGroup(World w,Actor caster,Actor target){
        var body=caster.Encounter!.Live!.A;
        var aim=target.Encounter!.Live!.A;
        body.Cast=new(){Start=w.Tick-1,Release=w.Tick,End=w.Tick+1,Kind=CastKind.Ground,
            FromX=body.X,FromY=body.Y,X=body.X,Y=body.Y,AimX=aim.X,AimY=aim.Y,
            Radius=70,Power=1000000,AimedAt=target.Id,Blow=new("焚天火雨","",0,false)};
        w.Advance(1);
    }
    static void CheckLargeRaid(Rules rules,Action<bool,string> check){
        const int mid=32*64+32;
        var map=Region.Generate(418,0,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray());
        var w=new World(418,0,rules,new(rules.Default){
            ["outingSize"]=8,["concede"]=0,["raidKill"]=100,["fleePace"]=10,["rounds"]=8,
            ["chaseRange"]=10,["risk"]=0,["visitors"]=0,["evadeWill"]=0,["shopChance"]=0,
            ["sectChance"]=0,["artisanRate"]=0
        },[map]);
        var attackers=Enumerable.Range(0,8).Select(_=>w.SpawnAt(0,mid)).ToList();
        var mark=w.SpawnAt(0,mid);
        foreach(var p in w.People){
            p.Stones=100;p.Until=Year*2;
            p.Bag.AddPaper(Design.Fire,0,2,18);w.RefreshOffers(p);
        }
        for(int i=0;i<8;i++){
            double angle=i*Math.PI/4;
            attackers[i].X=mark.X+Math.Cos(angle)*4;attackers[i].Y=mark.Y+Math.Sin(angle)*2;
        }
        w.AcquireWear(mark,Armory.Get(0,BodySlot.Robe,Affinity.Myth),true);
        var prize=w.CovetedPrize(attackers[0],mark)!;
        w.PlanPath(mark,Discipline.Body);w.Promote(mark,true);w.Promote(mark,true);
        mark.Bag.AddPaper(Design.Fire,2,3,35);
        w.RefreshOffers(mark);
        w.Advance(1);w.BeginRaid(attackers,mark,prize);
        w.Advance(1);
        KnockDownGroup(w,mark,attackers[0]);
        int peak=0;
        while(w.ActiveDuels.Count>0&&w.Tick<2000){
            w.Advance(1);
            if(w.ActiveDuels.Count==1&&w.ActiveDuels[0].RaidRun is {} run)peak=Math.Max(peak,1+run.Fugitives.Count);
        }
        check(peak==8&&w.Past.Count==8&&w.Past.Values.All(d=>d.Killer==mark.Id)&&w.Duels.Single().DeathCount==8&&
            w.DuelDeaths==8&&w.Raids==1&&mark.Stones==900&&Storage.Hash(w)==Storage.Hash(Storage.Decode(Storage.Encode(w),rules)),
            $"八人围攻高阶宝主，最多 {peak} 人同时败逃，击杀 {w.DuelDeaths} 人，交手 {w.Raids} 场");
    }

    static void CheckGrownKin(Rules rules,Action<bool,string> check){
        var w=new World(418,0,rules,new(rules.Default){
            ["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,["insight"]=0,
            ["harmChance"]=10,["raidRate"]=100,["plunder"]=0
        });
        var father=w.SpawnOnLand(0,new BirthPlan{Woman=false});
        var mother=w.SpawnOnLand(0,new BirthPlan{Woman=true});
        w.Link(father,mother);w.Link(mother,father);w.Marry(father,mother,true);w.Marry(mother,father);
        foreach(var p in w.People)w.Set(p,Rest,30*Year,"休息");
        w.Advance(1);
        var child=w.NewChild(father,mother);
        w.Advance(child.MatureAt-w.Tick);
        w.Set(mother,Calm,Month,"静心");
        w.Set(father,Rest,Month,"休息");w.Set(child,Rest,Month,"休息");
        w.Haunt(father,10,"测试");
        father.Stones=10;child.Stones=500;father.Bag.AddPaper(Design.Fire,0,2,10);
        w.Groups();var f=father.Mind.Begin();f.Choice=Malice;
        w.YieldToMalice(father,f);
        check(!child.Child&&father.Encounter is {Motive:DuelMotive.Wealth} d&&d.Second==child.Id&&
            child.Family!.Father==father.Id&&Storage.Hash(w)==Storage.Hash(Storage.Decode(Storage.Encode(w),rules)),
            "成婚、生育、子女成年后，满层父亲会因心魔抢亲生子女，交手读档仍保留家谱");
    }

    static void CheckSolitude(Rules rules,Func<int,int,World> sample,Action<bool,string> check){
        var w=sample(418,3);var a=w.Get(1)!;var b=w.Get(2)!;
        w.Haunt(a,10,"测试");
        var f=new MindFrame();w.Observe(a,f);
        check(new[]{Talk,Teach,Learn,Seek,Visit,Aid,Keep,Invite,Plea,Summon,Court,Raise}.All(k=>
            f.Block(k)==Inhibit.Solitary&&!w.Receptive(a,k))&&!w.CanAsk(a,b)&&!w.CanAsk(b,a)&&
            !w.SendLetter(a,b,f)&&w.SendLetter(b,a,f)&&a.Plan==null,"心魔满层不主动，旁人仍可寄信，信未抵达尚无应约");
        w.BreakPromise(b.Invitation!,b,"取消拜访");b.Mind.Again[(int)Keep]=0;
        w.Haunt(a,-1,"测试");
        check(!Solitary(a)&&w.SendLetter(b,a,f),"退至九层又能收到拜帖");
        w.Haunt(a,1,"测试");
        check(a.Plan==null&&b.Corresponding,"收信人入魔不会隔空撤回在途拜帖");
        w.Advance(b.Invitation!.Reply-w.Tick);
        check(a.Incoming==null&&b.Invitation?.Host!=a.Id,"拜帖到达时，入魔者不应约");

        w=sample(423,3);a=w.Get(1)!;b=w.Get(2)!;
        var mark=w.Get(5)!;w.Haunt(mark,10,"测试");
        check(w.SeekPlunder(a)&&a.Party is {Subject:5,Asked.Count:3},"独行宝主照常会遭多人围劫");
        w.Haunt(b,10,"测试");
        check(a.Party is {Asked.Count:3} party&&party.Asked.Contains(b.Id),"收信人入魔时，在途同行邀约不被隔空撤回");
        w.Haunt(a,10,"测试");
        check(a.Party==null&&w.Outings.Count==0&&a.Act==Rest,"发起人入魔，撤销整队邀约");

        w=sample(423,3);a=w.Get(1)!;w.SeekPlunder(a);
        while(a.Party?.Stage==OutingStage.Letters&&w.Tick<500)w.Advance(1);
        b=a.Party!.Members.Select(id=>w.Get(id)!).First(p=>p.Moving);
        long eta=b.Until;int landing=b.Target;
        w.Haunt(b,10,"测试");
        check(b.Party==null&&b.Act==Away&&b.Moving&&b.Until==eta&&b.Target==landing&&
            a.Party is {Members.Count:3},"赶路人心魔满层独行至落脚点，其他三人仍可同行");
        var clone=Storage.Decode(Storage.Encode(w),rules);
        check(Storage.Hash(w)==Storage.Hash(clone)&&clone.Get(b.Id)!.Party==null&&clone.Get(a.Id)!.Party!.Members.Count==3,
            "途中离队立即存读，独行者不再列入同行名单");
        w.Config["settleStress"]=0;a.Stress=100;w.ResolveStress(a);
        check(a.Devil&&a.Demon<10&&Solitary(a)&&w.Outings.Count==0&&w.People.All(p=>p.Party==null),
            "领队走火入魔，即便心魔未满也当场散队");
        a.Stress=0;w.ResolveStress(a);
        check(!a.Devil&&a.DarkPath&&!Solitary(a)&&w.Receptive(a,Talk),"神志恢复且未满十层，身在魔道也可以再交往");

        w=sample(418,0);a=w.Get(1)!;b=w.Get(5)!;
        bool talking=w.BeginTalk(a,b,Month);w.Haunt(a,10,"测试");
        check(talking&&a.TalkWith==0&&b.TalkWith==0&&!w.BeginTalk(b,a,Month),"论道中入魔，双方结束交谈");

        w=sample(418,3);a=w.Get(1)!;b=w.Get(2)!;
        w.Set(b,Heal,Year,"负伤");w.Attune(b,Plea,1);w.Forced(b,Heal);w.NotifyWound(b);
        bool sent=a.Alert==null&&b.Mind.Request!=null;
        if(sent)w.Advance(b.Mind.Request!.Delivered-w.Tick);
        w.Haunt(a,10,"测试");
        check(sent&&a.Alert==null&&b.Mind.Request==null&&b.Mind.Rescuer==0,"收到求援后入魔，解除救援约定");
        w.Haunt(a,-1,"测试");w.Haunt(b,10,"测试");w.Forced(b,Heal);w.NotifyWound(b);
        check(a.Alert==null&&b.Mind.Request==null&&b.Mind.Rescuer==0,"独行伤者不发私人求援");
        w=sample(418,3);a=w.Get(1)!;b=w.Get(2)!;
        w.Set(b,Heal,Year,"负伤");b.Mind.Rescuer=a.Id;a.VisitWho=b.Id;
        w.StartJourney(a,b.Site,Aid,"前往救护");eta=a.Until;landing=a.Target;
        w.Haunt(b,10,"测试");
        check(b.Mind.Rescuer==0&&a.VisitWho==0&&a.Act==Away&&a.Moving&&a.Target==landing&&a.Until==eta&&
            b.Act==Heal&&b.Until==w.Tick+Year,"伤者入魔后撤回在途求援，照常养伤");
        clone=Storage.Decode(Storage.Encode(w),rules);
        w.Advance(Month);clone.Advance(Month);
        check(Storage.Hash(w)==Storage.Hash(clone)&&!b.Mind.Tended,"撤回求援读档续推一致，原援手不会照料独行伤者");
        w=sample(418,3);a=w.Get(1)!;b=w.Get(2)!;
        w.StartJourney(a,b.Site,Aid,"赶去助战");eta=a.Until;landing=a.Target;
        w.Haunt(a,10,"测试");
        check(a.VisitWho==0&&a.Moving&&a.Act==Away&&a.Target==landing&&a.Until==eta,
            "在途战场援手入魔后停止赴援，不瞬移");
    }
    static void CheckRaidBonds(Rules rules,Func<int,int,World> sample,Action<bool,string> check){
        CheckSolitude(rules,sample,check);
        static void Parent(World w,Actor p,Actor child){
            w.FamilyOf(p).Children.Add(child.Id);
            w.FamilyOf(child).Father=p.Id;
            w.Link(p,child).Like=w.Link(child,p).Like=100;
            p.Friend=child.Id;child.Friend=p.Id;
        }
        var w=sample(418,3);var a=w.Get(1)!;var mark=w.Get(5)!;
        Parent(w,a,mark);
        w.Haunt(a,9,"测试");
        check(!w.SeekPlunder(a)&&w.ProtectedFrom(a,mark)&&w.ProtectedFrom(mark,a),"九层心魔不劫成年子女");
        w.Haunt(a,1,"测试");
        check(!w.ProtectedFrom(a,mark)&&w.ProtectedFrom(mark,a)&&RobberyAffinity(a,mark.Id)==0&&
            !w.TryPlanRaid(a)&&a.Party==null,"十层不再顾念亲情，仍不邀人抢劫，反向保护不受影响");
        w.Haunt(a,-1,"测试");
        check(w.ProtectedFrom(a,mark)&&w.Related(a.Id,mark.Id)&&a.Affinity(mark.Id)==100,"退至九层恢复亲情保护，未抹去关系");
        w=sample(418,3);a=w.Get(1)!;mark=w.Get(5)!;
        var helper=w.Get(2)!;Parent(w,helper,mark);
        var prize=w.CovetedPrize(a,mark)!;
        w.Haunt(a,10,"测试");
        check(!w.RaidAlly(a,helper,mark,prize),"发起人满层不能替帮手忽视亲情");
        w.Haunt(a,-1,"测试");w.Haunt(helper,10,"测试");
        check(!w.RaidAlly(a,helper,mark,prize)&&!w.WillJoinRaid(a,helper,mark,prize),"满层帮手不会应邀合抢成年子女");
        foreach(int level in new[]{9,10}){
            w=sample(418,0);a=w.Get(1)!;mark=w.Get(5)!;
            Parent(w,a,mark);w.Haunt(a,level,"测试");
            mark.Stones=500;w.Config["raidRate"]=100;w.Config["harmChance"]=10;
            var f=a.Mind.Begin();f.Choice=Malice;
            w.YieldToMalice(a,f);
            check(level==10?a.Encounter is {Motive:DuelMotive.Wealth,Second:5}:a.Encounter?.Motive!=DuelMotive.Wealth,
                level+" 层心魔争财按当前层数判断成年子女");
        }
        w=sample(418,0);a=w.Get(1)!;mark=w.Get(5)!;
        Parent(w,a,mark);w.Haunt(a,10,"测试");
        mark.Xp=0;w.Promote(a,true);w.Groups();
        check(w.SeekPlunder(a)&&a.Encounter is {Motive:DuelMotive.Wealth,Second:5},"十层单独见财起意也能对成年子女动手");
    }
}
