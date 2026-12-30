using static WenXian.Sim.Work;
namespace WenXian.Sim;

public sealed partial class World {
    static void CheckRaidAid(Func<int,int,World> sample,Rules rules,Action<bool,string> check){
        const int mid=32*64+32;
        World Clone(World w)=>Storage.Decode(Storage.Encode(w),rules);
        static Actor Owner(World w)=>w.Get(5)!;
        static Actor Thief(World w)=>w.Get(1)!;
        World Start(bool solo=false,int seed=423){
            var w=sample(seed,0);var a=Thief(w);var mark=Owner(w);
            w.Config["rounds"]=8;w.Config["duelForce"]=1;w.Config["pace"]=3;
            w.Config["raidKill"]=0;
            foreach(var p in w.People.Take(4))p.Site=mark.Site;
            if(solo){
                if(w.Fight(a,mark,DuelMotive.Wealth,false)==null)throw new Exception("争财未开打");
            }else w.BeginRaid(w.People.Take(4).ToList(),mark,w.CovetedPrize(a,mark)!);
            return w;
        }
        Actor Help(World w,int offset,int mode=1,bool friend=true){
            var p=w.SpawnAt(0,mid+offset);
            p.Until=w.Tick+2*Year;p.Stones=100;
            p.Bag.AddPaper(Design.Fire,0,2,25);w.RefreshOffers(p);
            if(friend){
                var mark=Owner(w);
                p.PreviouslyMet(mark);w.Link(p,mark).Like=w.Link(mark,p).Like=82;
            }
            w.Attune(p,Aid,mode);
            return p;
        }
        void SameAfter(World w,string what){
            var copy=Clone(w);bool same=Storage.Hash(w)==Storage.Hash(copy);
            int limit=700;
            while(w.ActiveDuels.Count>0&&limit-->0)w.Advance(1);
            copy.Advance(w.Tick-copy.Tick);
            check(limit>0&&same&&Storage.Hash(w)==Storage.Hash(copy)&&Storage.Hash(w)==Storage.Hash(Clone(w)),what);
        }
        var nearby=Start();var victim=Owner(nearby);
        nearby.Attune(victim,Plea,2);
        var friend=Help(nearby,1);var second=Help(nearby,64);
        var stranger=Help(nearby,2,friend:false);var refuse=Help(nearby,-2,2);
        var demon=Help(nearby,3);nearby.Haunt(demon,10,"测试");
        var distant=Help(nearby,10);
        nearby.Advance(1);
        check(nearby.ActiveDuels.Count==7&&nearby.ActiveDuels.Count(d=>d.Unit is {Red:false})==3&&
            friend.Encounter!=null&&second.Encounter!=null&&stranger.Encounter==null&&refuse.Encounter==null&&
            demon.Encounter==null&&Thief(nearby).Encounter!.Relief!.Letters.Count==0&&!distant.Moving&&
            victim.History.Count(f=>f.Type==Deed.Aid)==2,
            "宝主未传讯，两位目击好友主动参战，陌生人、拒救者、十层者与远方好友均未介入");
        nearby.Advance(16);
        check(friend.Encounter?.Live?.A.Casts>0&&friend.Encounter.Unit is {Red:false}&&
            nearby.Get(friend.Encounter.Second)?.Encounter?.Unit is {Red:true},"援手在同一战场出招，攻向真正的劫匪");
        var stopped=Clone(nearby);
        check(stopped.StayDuel(stopped.Get(friend.Id)!.Encounter!) is {Stayed:true}&&
            stopped.People.All(p=>p.Encounter==null)&&stopped.Duels.Count==1&&stopped.Duels[0].Property=="",
            "从援手止戈能解散整场，双方都无赃物");
        SameAfter(nearby,"多名援手战中读档、结算和续推一致");
        check(nearby.RaidDefenders==2&&nearby.RaidHelpers==3&&nearby.Raids==1&&nearby.WarDuels==0&&
            new[]{friend,second}.All(p=>p.History.All(h=>h.Type!=Deed.Loot))&&
            victim.Ties?.Cases?.Where(g=>g.Cause==Offense.Robbery).All(g=>g.Target<5)==true,
            "援护不算宗战，只有劫匪参与分赃和遭到记恨");

        var court=Start();
        var chief=court.SpawnAt(0,mid-19);court.Promote(chief,true);chief.Stones=1000;
        if(!court.FoundSect(chief))throw new Exception("护宗门人场景未能开宗");
        var sect=court.Leads(chief)!;var brother=Help(court,1,friend:false);var peer=Help(court,9,friend:false);
        court.Register(sect,Owner(court),null);court.Register(sect,brother,null);court.Register(sect,peer,null);
        court.Advance(1);
        check(brother.Encounter?.Unit is {Red:false}&&!Thief(court).Encounter!.Relief!.Letters.Any(x=>x.Helper==peer.Id)&&
            court.Campaigns.Count==0,"互不相识的同门只有亲见者可以就近出手，远方同门不会凭空接到求救");
        // Keep the rescue field identical while changing the social invitation
        // setting. The attack was already underway when the player changed it.
        var relief=Start();relief.Config["outingSize"]=2;
        var head=relief.SpawnAt(0,mid-19);relief.Promote(head,true);head.Stones=1000;
        if(!relief.FoundSect(head))throw new Exception("同门救援场景未能开宗");
        var hall=relief.Leads(head)!;relief.Attune(head,Aid,2);
        relief.Register(hall,Owner(relief),null);
        Actor Member(int offset){
            var p=Help(relief,offset,friend:false);
            relief.Register(hall,p,null);return p;
        }
        int[] nearOffsets=[1,2,3,-1,-2,-3,64,128,192,-64,-128,-192,65,63,-65,-63];
        int[] farOffsets=[7,8,-7,-8,7*64,8*64,-7*64,-8*64,7+64,7-64,-7+64,-7-64];
        // Keep an active attacker on site until the distant witnesses arrive.
        var anchor=Thief(relief);
        relief.PlanPath(anchor,Discipline.Body);relief.Promote(anchor,true);
        relief.PlanPath(Owner(relief),Discipline.Body);relief.Promote(Owner(relief),true);
        anchor.Encounter!.Live!.A.Ready=Owner(relief).Encounter!.Live!.A.Ready=relief.Tick+50;
        var witnesses=nearOffsets.Select(Member).ToList();
        var called=farOffsets.Select(Member).ToList();
        foreach(var helper in called)Owner(relief).PreviouslyMet(helper);
        var unwilling=Member(130);relief.Attune(unwilling,Aid,2);
        var isolated=Member(-130);relief.Haunt(isolated,10,"测试");
        relief.Advance(1);
        var response=Thief(relief).Encounter!.Relief!;
        check(witnesses.All(p=>p.Encounter?.Unit is {Red:false})&&unwilling.Encounter==null&&
            isolated.Encounter==null&&relief.Campaigns.Count==0,
            "结伴上限调到两人，十六位愿意相救的同门全部就近入战，拒救者和入魔者不参加");
        check(response.Letters.Select(c=>c.Helper).Order().SequenceEqual(called.Select(p=>p.Id).Order()),
            "已有十六人赴援，另十二名相识的异地同门仍能全部收到求救");
        var loaded=Clone(relief);
        relief.Advance(1);loaded.Advance(1);
        check(response.Coming.Count==called.Count&&called.All(p=>p.Act==Aid&&p.Moving)&&
            Storage.Hash(relief)==Storage.Hash(loaded),"十二位同门同时动身，求救信读档一致");
        loaded=Clone(relief);
        relief.Config["outingSize"]=8;loaded.Config["outingSize"]=2;
        for(int i=0;i<25&&called.Any(p=>p.Encounter==null);i++){relief.Advance(1);loaded.Advance(1);}
        relief.Config["outingSize"]=2;
        check(witnesses.Concat(called).All(p=>p.Encounter?.Unit is {Red:false})&&
            relief.ActiveDuels.Count==33&&response.Coming.Count==0&&response.Letters.Count==0&&
            Storage.Hash(relief)==Storage.Hash(loaded),
            "十六人目击、十二人闻讯赶到共二十八名援手，结伴上限二与八的交手完全一致");
        SameAfter(relief,"大批援手参战时存读、结算、继续推演一致");
        check(relief.Raids==1&&relief.RaidDefenders==28&&relief.RaidHelpers==3&&
            relief.People.All(p=>p.Encounter==null),"二十八名援手和四名劫匪只结算一场，各自退出战场");

        // Exercise a single area impact with many actual recipients, including
        // saving while the impact is visible and while the losers are escaping.
        World Impact(int count,double power){
            var b=Start();b.Config["outingSize"]=2;b.Config["evadeWill"]=0;
            b.Config["concede"]=0;b.Config["raidKill"]=100;
            b.Config["fleePace"]=10;b.Config["chaseRange"]=10;
            for(int i=0;i<count;i++)Help(b,0);
            b.Advance(1);
            var owner=Owner(b).Encounter!.Live!.A;
            var body=Thief(b).Encounter!.Live!.A;
            body.Cast=new(){Start=b.Tick-1,Release=b.Tick,End=b.Tick+1,Kind=CastKind.Ground,
                FromX=body.X,FromY=body.Y,X=body.X,Y=body.Y,AimX=owner.X,AimY=owner.Y,
                Radius=38,Power=power,AimedAt=Owner(b).Id,Blow=new("焚天火雨","",0,false)};
            b.Advance(1);
            return b;
        }
        var crowd=Impact(52,1);
        check(Thief(crowd).Encounter!.Live!.A.Cast!.Victims.Length==53&&
            Storage.Hash(crowd)==Storage.Hash(Clone(crowd)),"范围招式同时击中宝主与五十二名援手，命中记录完整读回");
        crowd.StayDuel(Thief(crowd).Encounter!);
        check(crowd.RaidDefenders==52&&crowd.ActiveDuels.Count==0&&Storage.Hash(crowd)==Storage.Hash(Clone(crowd)),
            "五十二名援手止戈后无遗漏，交手统计可读回");
        var chase=Impact(12,1000000);
        while(chase.ActiveDuels.Any(d=>d.Live!=null)&&chase.Tick<300)chase.Advance(1);
        check(chase.ActiveDuels.Count==1&&chase.ActiveDuels[0].RaidRun is {Defenders.Length:13,Fugitives.Count:>=11}&&
            chase.People.Skip(5).All(p=>p.Encounter?.Chase!=null),
            "十二名落败援手各自奔逃，追击名单包含所有援手");
        SameAfter(chase,"追击超过八名守方修士，战中及结局保存、重读、续推一致");
        check(chase.Duels.Single().DeathCount>8&&chase.Raids==1&&chase.RaidDefenders==12,
            $"大规模追逃结束，共 {chase.DuelDeaths} 名守方修士身亡，保留各人记录");

        var family=Start();var sibling=Help(family,1,friend:false);
        var master=Help(family,2,friend:false);
        var kin=Owner(family);
        family.FamilyOf(kin).Children.Add(sibling.Id);
        family.FamilyOf(sibling).Father=kin.Id;
        kin.Teacher=master.Id;master.Pupils.Add(kin.Id);kin.PreviouslyMet(master);kin.PreviouslyMet(sibling);
        family.Advance(1);
        check(master.Encounter?.Unit is {Red:false}&&sibling.Encounter?.Unit is {Red:false},"亲属和师父能认出遭劫者并出手相救");
        var lonely=Start();var quiet=Help(lonely,1);var quiet2=Help(lonely,10);
        lonely.Haunt(Owner(lonely),10,"测试");lonely.Advance(2);
        check(quiet.Encounter==null&&!quiet2.Moving&&Thief(lonely).Encounter!.Relief!.Letters.Count==0,
            "十层宝主受袭仍独自应战，不传讯、不拉同党");

        int agreed=0;
        for(int seed=418;seed<450;seed++){
            var trial=Start(true,seed);
            var known=Help(trial,1,0);
            trial.Advance(1);
            if(known.Encounter!=null)agreed++;
        }
        check(agreed is >0 and <32,$"不指定救护意愿，32 次熟人目击单人拦劫，出手 {agreed} 次，未出手 {32-agreed} 次");

        var fast=Start();var heard=Help(fast,7);
        fast.Advance(1);
        check(Thief(fast).Encounter!.Relief!.Letters.Single().Due==fast.Tick+1&&heard.Encounter==null,
            "感知范围内听见呼救，下一刻才动身，不能隔空出手");
        fast.Advance(1);
        check(heard.Act==Aid&&heard.Moving&&heard.Encounter==null,"听到近处呼救仍须亲自赶路");
        var road=Start();var caller=Owner(road);var far=Help(road,9);
        road.Advance(1);
        var letter=Thief(road).Encounter!.Relief!.Letters.Single();
        check(letter.Due>road.Tick+1&&letter.Helper==far.Id&&!far.Moving&&far.Encounter==null&&
            caller.History.Any(h=>h.Type==Deed.Petition&&h.Other==far.Id),"异地求救有传讯时间，未收到求救不会动身");
        var cancelled=Clone(road);cancelled.StayDuel(Thief(cancelled).Encounter!);cancelled.Advance(55);
        check(cancelled.Get(far.Id) is {Moving:false,Encounter:null}&&cancelled.Raids==1,"战斗提前结束，未送达的求救不再召人");
        var replay=Clone(road);road.Advance(letter.Due-road.Tick);replay.Advance(letter.Due-replay.Tick);
        check(far.Moving&&far.Act==Aid&&far.Encounter==null&&Storage.Hash(road)==Storage.Hash(replay),
            "求救信到后才动身，路程未走完不能出招，途中读档前后一致");
        var late=Clone(road);late.StayDuel(Thief(late).Encounter!);late.Advance(late.Get(far.Id)!.Until-late.Tick);
        check(!late.Get(far.Id)!.Moving&&late.ActiveDuels.Count==0&&late.Raids==1&&Storage.Hash(late)==Storage.Hash(Clone(late)),
            "援手赶到前已经停战，落脚后不重开战斗");
        var alone=Clone(road);alone.Haunt(alone.Get(far.Id)!,10,"测试");
        alone.Advance(45);
        check(alone.Get(far.Id)!.Encounter==null&&alone.Get(far.Id)!.Act!=Aid&&Storage.Hash(alone)==Storage.Hash(Clone(alone)),
            "途中满十层改为独行，不再赶来助战");
        replay=Clone(road);long departure=road.Tick;
        while(far.Moving&&far.Encounter==null&&road.Tick<departure+100)road.Advance(1);
        replay.Advance(road.Tick-replay.Tick);
        check(road.Tick>departure&&far.Encounter?.Unit is {Red:false}&&Storage.Hash(road)==Storage.Hash(replay)&&
            far.History.Any(h=>h.Type==Deed.Aid&&h.Text.Contains("赶来援战")),"闻讯赶路，抵达交手范围后才加入，途中存读继续同一场");
        SameAfter(road,"异地救援实战和灵石结算存读续推一致");

        var single=Start(true);var witness=Help(single,2);
        single.Attune(witness,Aid,2);
        single.Advance(20);
        var duel=Thief(single).Encounter!;
        var live=duel.Live!;int rounds=duel.Rounds.Count;
        single.Attune(witness,Aid,1);single.Advance(1);
        check(witness.Encounter?.Unit is {Red:false}&&Thief(single).Encounter?.Live?.A==live.A&&
            Owner(single).Encounter?.Live?.A==live.B&&witness.Encounter.Live!.Deadline==live.Deadline&&
            Thief(single).Encounter!.Rounds.Count>=rounds&&rounds>0,"单人争财打到一半有人介入，原交手者、出招记录、伤势和时限都保留");
        SameAfter(single,"单人遭劫转为多人交锋后能读档，不重复计数和结算");
        check(single.Raids==1&&single.RaidHelpers==0&&single.RaidDefenders==1&&single.Duels.Single().Title=="争财",
            "单人拦劫没有虚构同谋和分赃");
        var running=Start();var villain=Thief(running);
        var ally=Help(running,0);var other=Help(running,0);
        running.Config["concede"]=0;running.Config["raidKill"]=100;
        running.Config["evadeWill"]=0;running.Config["fleePace"]=10;running.Config["chaseRange"]=10;
        var held=Owner(running).Wearing(BodySlot.Robe)!.Id;
        running.Advance(1);
        KnockDownGroup(running,villain,Owner(running));
        while(running.ActiveDuels.Any(d=>d.Live!=null)&&running.Tick<300)running.Advance(1);
        check(running.ActiveDuels.SingleOrDefault()?.RaidRun?.Fugitives.Count==2&&
            ally.Encounter?.Chase!=null&&other.Encounter?.Chase!=null,"宝主和两位赴援者均落败，三人都有独立逃路");
        var stopHunt=Clone(running);
        stopHunt.Advance(stopHunt.ActiveDuels.Single().Next-stopHunt.Tick);
        var midway=Clone(stopHunt);
        check(stopHunt.DuelDeaths==1&&stopHunt.ActiveDuels.Single().RaidRun!.Spoils!=""&&
            stopHunt.StayDuel(stopHunt.ActiveDuels.Single()) is {Stayed:true,DeathCount:1,Property.Length:>0}&&
            Storage.Hash(stopHunt)==Storage.Hash(Clone(stopHunt)),"宝主被追上后止戈，保留既成伤亡及分赃，放过援手");
        SameAfter(midway,"夺宝后继续追击援手，读档与结算一致");
        check(midway.Duels.Single().DeathCount==3&&midway.Raids==1&&midway.Past.Count==3&&
            midway.Past.Values.All(p=>p.Killer==1)&&Thief(midway).Bag.AttireItems!.Count(i=>i.Id==held)==1&&
            midway.People.Sum(p=>p.Stones)==700&&midway.People.Skip(1).Sum(p=>p.Stones)==317,
            "夺宝方能追杀败逃的两名援手，原物和约定灵石只分一次");
        var walking=Start();var passer=Help(walking,10);
        walking.Attune(Owner(walking),Plea,2);
        if(!walking.Send(passer,walking.Locate(0,mid-8),true))throw new Exception("路过情境无法上路");
        for(int i=0;i<55&&passer.Moving;i++)walking.Advance(1);
        check(passer.Encounter?.Unit is {Red:false}&&walking.ActualCell(passer)!=mid-8&&
            Storage.Hash(walking)==Storage.Hash(Clone(walking)),"路过的好友在视野内停步助战，无需等走到原目的地");
    }
}
