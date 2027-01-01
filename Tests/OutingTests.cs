using static WenXian.Sim.Work;
namespace WenXian.Sim;
public sealed partial class World {
    internal static void SurveyOutings(Rules rules,Action<bool,string> check,int years,int seed,int population){
        var w=new World(seed,population,rules,maps:[Region.Generate(seed,0,96,96)]);
        var groups=new HashSet<Outing>();
        var movers=new Dictionary<Outing,int>();
        var finished=new HashSet<Outing>();
        int raids=0,split=0,largest=0,raidersSlain=0,ownersSlain=0,rescuersSlain=0,hunts=0;
        var owners=new Dictionary<(long,int),int>();
        var involved=new HashSet<Actor>();
        w.DuelResolved+=d=>{
            if(d.RaidLeader==0||d.SoloRaid)return;
            raids++;
            if(d.Chase!=null)hunts++;
            if(d.DeathCount>0){
                if(d.RaidFallen!=null){
                    if(w.Past[d.RaidFallen[0]].Killer==d.RaidLeader){
                        int owner=owners.GetValueOrDefault((d.Started,d.RaidLeader));
                        if(d.RaidFallen.Contains(owner))ownersSlain++;
                        rescuersSlain+=d.RaidFallen.Count(id=>id!=owner);
                    }else raidersSlain+=d.RaidFallen.Length;
                }
                else if(d.Fallen==d.First)raidersSlain++;else ownersSlain++;
                if(raidersSlain+ownersSlain<=6)Console.WriteLine($"第 {1+d.Tick/Year} 年 · {d.Evidence} · {d.Result}");
            }
            if(d.Property=="")return;
            split++;
            if(split<=4)Console.WriteLine($"第 {1+d.Tick/Year} 年 · {d.Evidence} · {d.Property}");
        };
        double widest=0;int frames=0,spread=0;
        for(int t=0;t<years*Year;t++){
            foreach(var d in w.ActiveDuels){
                if(d.Stake!=null)owners[(d.Started,d.RaidLeader)]=d.Stake.Owner;
                if(d.Motive!=DuelMotive.Wealth)continue;
                involved.Add(w.Get(d.First)!);involved.Add(w.Get(d.Second)!);
                if(d.Relief!=null)foreach(var call in d.Relief.Letters)
                    if(w.Get(call.Helper) is {} recipient)involved.Add(recipient);
            }
            var active=w.Outings.ToArray();
            w.Advance(1);
            foreach(var o in active)if(!w.Outings.Contains(o)&&o.Members.Count>=2&&
                w.Get(o.Leader) is {} a&&a.Mind.Ready[(int)Invite]==w.Tick+w.I("mindCInvite")*Month)finished.Add(o);
            foreach(var o in w.Outings){
                if(o.Kind==OutingKind.Raid)largest=Math.Max(largest,o.Members.Count);
                groups.Add(o);
                if(o.Stage!=OutingStage.Walk)continue;
                movers[o]=Math.Max(movers.GetValueOrDefault(o),o.Members.Count);
                var lead=w.MotionAt(w.Get(o.Leader)!);
                foreach(int id in o.Members.Skip(1)){
                    var p=w.MotionAt(w.Get(id)!);double d=CellsApart(p.X-lead.X,p.Y-lead.Y);
                    frames++;if(d>4)spread++;widest=Math.Max(widest,d);
                }
            }
            if(t%Year==Year/2){
                var copy=Storage.Decode(Storage.Encode(w),rules);
                check(Storage.Hash(copy)==Storage.Hash(w),$"自然推演第 {t/Year+1} 年，有 {w.Outings.Count} 组正在相约，存读一致");
            }
        }
        Console.WriteLine($"seed={seed} initial={population} alive={w.People.Count} years={years} scheduled={groups.Count} joint departures={movers.Count} 3+={movers.Count(k=>k.Value>=3)} ended={finished.Count} >4 cells={spread}/{frames} max={widest:0.00}");
        Console.WriteLine($"sects={w.Sects.Count} unclaimed sites={w.Estates.Count}");
        Console.WriteLine($"actual raids={raids} split={split} pursuits={hunts} attackers killed={raidersSlain} owners killed={ownersSlain} helpers killed={rescuersSlain} largest party assembled={largest}");
        var aid=involved.SelectMany(p=>p.History.Where(h=>h.Type==Deed.Aid||h.Type==Deed.Petition).Select(h=>(p.Name,h.Text))).ToList();
        Console.WriteLine($"All joined defenders={w.RaidDefenders}, recorded pleas={aid.Count(x=>x.Text.Contains("拦劫，传讯"))} witnessed={aid.Count(x=>x.Text.Contains("遭劫，出手相助")&&x.Text.StartsWith("眼见"))} sent={aid.Count(x=>x.Text.Contains("求救，赶往"))} arrived={aid.Count(x=>x.Text.Contains("求救，赶来援战"))}");
        foreach(var (name,entry) in aid.Where(x=>x.Text.Contains("求救，赶来援战")).Take(6))Console.WriteLine(name+" · "+entry);
        foreach(var (name,entry) in aid.Where(x=>x.Text.Contains("求救")||x.Text.Contains("遭劫，出手相助")).Take(10))Console.WriteLine(name+" · "+entry);
        foreach(var k in Enum.GetValues<OutingKind>())
            Console.WriteLine($"{k}: offers {groups.Count(o=>o.Kind==k)}, ended {finished.Count(o=>o.Kind==k)}");
        Console.WriteLine($"3+ completed {finished.Count(o=>o.Members.Count>=3)}; 4+ {finished.Count(o=>o.Members.Count>=4)}; 5+ {finished.Count(o=>o.Members.Count>=5)}");
        foreach(var (id,desc) in w.People.SelectMany(p=>p.History.Where(e=>e.Type==Deed.Meet&&e.Text.Contains("结伴游山")||e.Text.Contains("引荐")||e.Text.Contains("赴约收下")||e.Text.Contains("结伴夺宝")).Select(e=>(p.Name,e.Text))).Take(12))Console.WriteLine(id+" → "+desc);
    }
    internal static void CheckOutings(Rules rules,Action<bool,string> check){
        const int center=32*64+32;
        World Make(int people,bool local=false,bool water=false){
            var land=Enumerable.Repeat((byte)1,4096).ToArray();
            if(water)for(int row=-4;row<=4;row++)land[center+5+64*row]=0;
            var w=new World(418,0,rules,new(rules.Default){
                ["visitors"]=0,["plunder"]=0,["risk"]=0,["sectChance"]=0,["shopChance"]=0,["disciples"]=0
            },[Region.Generate(418,0,64,64,pixels:land)]);
            for(int i=0;i<people;i++){
                var p=w.SpawnAt(0,center+(local?0:i*2));
                p.Until=Year*3;p.Shop.Next=Year*3;w.Attune(p,Keep,1);
                if(i==0)continue;
                var leader=w.People[0];leader.PreviouslyMet(p);w.Link(leader,p).Like=w.Link(p,leader).Like=72;
            }
            w.Groups();return w;
        }
        Outing Ask(World w,OutingKind kind=OutingKind.Ramble,int dest=-1,int subject=0,int count=0){
            var a=w.People[0];var b=w.People[1];
            var o=new Outing{Kind=kind,Leader=a.Id,Origin=a.Site,Destination=dest<0?a.Site:dest,
                Subject=subject,Gift=kind==OutingKind.Gift?w.OfferedGiftName(a,b):"",
                Asked=w.People.Skip(1).Take(count==0?w.People.Count-1:count).Select(p=>p.Id).ToList()};
            var f=a.Mind.Begin();w.Observe(a,f);f.Choice=Invite;w.SendOuting(a,o,f);
            return o;
        }
        void Until(World w,Func<bool> condition){
            long end=w.Tick+Year*3;
            while(!condition()&&w.Tick<end)w.Advance(1);
            if(!condition())throw new Exception("结伴未能推进 "+w.Tick+" "+string.Join(" ",w.People.Select(p=>p.Name+p.Why)));
        }
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Replay(World w,string stage){
            var clone=Copy(w);var other=Copy(w);
            bool identical=Storage.Hash(w)==Storage.Hash(clone);
            clone.Advance(Year);for(int i=0;i<Year;i++)other.Advance(1);
            check(identical&&Storage.Hash(clone)==Storage.Hash(other),stage+"可存读、按刻或整年续推一致");
        }
        {
            var visit=Make(2,local:true);
            var guest=visit.People[0];var host=visit.People[1];
            visit.Tick=1;
            (guest.X,guest.Y)=visit.Maps[0].Point(center+2);
            guest.VisitWho=host.Id;
            var meeting=new Invitation(guest.Id,host.Id,host.Site,1,"凝神吐纳",1,80,130,Received:true);
            guest.Invitation=host.Incoming=meeting;
            visit.StartJourney(guest,host.Site,Keep,"同址赴约");
            check(guest.Moving&&guest.Site==guest.Target&&guest.Footpath is {Length:>1},
                "同址赴约从当前位置步行到约定地点");
            guest.Invitation=null;
            check(!visit.ValidJourney(guest),"没有约定的同址行程仍被拒绝");
            guest.Invitation=meeting with{Guest=host.Id};
            check(!visit.ValidJourney(guest),"不能用别人的约定通过同址行程校验");
            guest.Invitation=meeting;
            var resumed=Copy(visit);
            visit.Advance(3);resumed.Advance(3);
            check(Storage.Hash(visit)==Storage.Hash(resumed),"同址赴约途中存读后续推一致");
        }
        var listener=Make(1);
        var walker=listener.People[0];
        listener.Remember(walker,new Sighting(0,center,listener.Aura(walker.Site)*2+1,0));
        check(Enumerable.Range(0,64).All(_=>listener.ExploreField(walker,true)!=walker.Site),
            "同伴提及本地昔日灵气，外出游历不会从原地走向原地");
        var w=Make(5);var a=w.People[0];var b=w.People[1];
        w.Attune(w.People[4],Keep,2);
        var o=Ask(w);Replay(w,"等待答复");
        w.Advance(o.Deadline);
        check(o.Members.Count==4&&w.People[4].Party==null&&o.Stage==OutingStage.Gather&&
            a.OnDuty&&!a.Moving&&b.Moving&&b.Site!=a.Site,"四人应邀会合，一人拒绝，发起人留在原处");
        Replay(w,"分头赴约");
        Until(w,()=>o.Stage==OutingStage.Walk);
        var group=w.People.Take(4).ToArray();
        check(o.Stop==1&&o.Route.Count is >=2 and <=4&&o.Route.Count==o.Stops?.Count&&!o.Route.Contains(o.Origin)&&o.Route.Distinct().Count()==o.Route.Count&&
            group.All(p=>p.Site==o.Origin&&p.Focus==o.Target)&&a.Moving&&group.Skip(1).All(p=>!p.Moving&&p.OnDuty),
            "四人到齐才启程，领路人先走，同伴仍在会合处准备");
        Replay(w,"尚有人未动身时");
        var delayed=Copy(w);
        delayed.Die(delayed.People[0],"寿尽");
        check(delayed.Outings.Count==0&&delayed.People.All(p=>p.Party==null&&!p.Moving&&!p.OnDuty),
            "领路人刚动身就身故，尚未起步者原地结束约定");
        Until(w,()=>group.All(p=>p.Moving));
        check(group.All(p=>p.Target==o.Target)&&group.Select(p=>p.Since).Distinct().Count()>=3&&
            group.Select(p=>p.Until).Distinct().Count()>=2&&group.Select(p=>(p.ToX,p.ToY)).Distinct().Count()==4,
            "同一站各自择路，四人出发有先后，预计抵达时间和落脚处各异");
        w.Advance(Math.Max(1,(a.Until-w.Tick)/2));
        var point=w.MotionAt(a);var other=w.MotionAt(b);
        check(w.ActualCell(a)!=center&&CellsApart(point.X-other.X,point.Y-other.Y)<4&&
            (point.X!=other.X||point.Y!=other.Y),"实走途中位置已变化，同路近行并避让");
        var clone=Copy(w);
        Until(w,()=>group.Any(p=>!p.Moving));
        check(o.Stage==OutingStage.Walk&&group.Any(p=>p.Moving)&&group.Any(p=>p.OnDuty&&p.Site==o.Target),
            "先到者在目的地等候，尚未到齐不提前活动");
        Until(w,()=>o.Stage==OutingStage.Pause);
        Replay(w,"第一站"+o.ActivityText);
        Until(w,()=>o.Stop==2);
        Until(w,()=>group.All(p=>p.Moving));
        check(group.All(p=>p.Site==o.Route[0]&&p.Target==o.Route[1])&&o.Memories?.Count==1,"首站结束后陆续跟上领路人去第二站");
        Until(w,()=>a.Party==null);
        clone.Advance(w.Tick-clone.Tick);
        check(Storage.Hash(clone)==Storage.Hash(w)&&o.Memories?.Count==o.Route.Count&&w.Outings.Count==0&&
            w.People.Take(4).All(p=>p.Site==o.Destination&&p.Party==null&&p.History.Count(e=>e.Type==Deed.Meet&&e.Text.Contains("结伴游山"))==1)&&
            b.Affinity(w.People[2].Id)>0,"逐站记录、同伴相识且仅结算一次，途中读档后整档一致");
        w=Make(4);a=w.People[0];b=w.People[1];o=Ask(w);w.Advance(o.Deadline);
        w.Die(b,"寿尽");
        check(o.Members.Count==3&&a.Party==o,"途中一人离开，其余三人继续");
        Until(w,()=>o.Stage==OutingStage.Walk);
        Until(w,()=>w.People.All(p=>p.Moving));
        w.Die(a,"寿尽");w=Copy(w);
        check(w.Outings.Count==0&&w.People.All(p=>p.Party==null&&p.Moving),"领队身故，其他人沿当时路径到下个落脚处");
        Until(w,()=>w.People.All(p=>!p.Moving));
        check(w.People.All(p=>!p.OnDuty&&!p.History.Any(e=>e.Type==Deed.Meet&&e.Text.Contains("结伴游山"))),"解散不虚记同行收益");
        w=Make(3,true);a=w.People[0];
        var owner=w.SpawnAt(0,center+7);owner.Stones=101;w.Die(owner,"寿尽");
        var total=w.People.Sum(p=>p.Stones);
        o=Ask(w,OutingKind.Treasure,owner.Site,owner.Id);w.Advance(1);
        check(a.Moving&&w.Estates.ContainsKey(owner.Site)&&w.People.Sum(p=>p.Stones)==total,"未到遗物所在地不提前分宝");
        clone=Copy(w);var outsider=clone.SpawnAt(0,center+7);outsider.Until=Year;
        check(clone.TakeEstate(outsider,clone.FindEstate(outsider)!),"途中旁人可以抢先取走");
        Until(w,()=>a.Party==null);clone.Advance(w.Tick-clone.Tick);
        check(w.People.Sum(p=>p.Stones)==total+101&&!w.Estates.ContainsKey(owner.Site)&&
            clone.People.Take(3).Sum(p=>p.Stones)==total&&clone.People.Take(3).All(p=>p.Why.Contains("空手")),
            "同一路程结算真实遗物，旁人抢先则全员空手");
        w=Make(3,true,true);a=w.People[0];
        owner=w.SpawnAt(0,center+13);w.Die(owner,"寿尽");
        o=Ask(w,OutingKind.Treasure,owner.Site,owner.Id);w.Advance(1);
        clone=Copy(w);
        bool dry=true;double widest=0;
        while(a.Party!=null&&w.Tick<Year*2){
            w.Advance(1);
            var lead=w.MotionAt(a);
            foreach(var p in w.People){
                var at=w.MotionAt(p);
                widest=Math.Max(widest,CellsApart(at.X-lead.X,at.Y-lead.Y));
                dry&=w.Maps[0].Land(w.ActualCell(p));
            }
        }
        clone.Advance(w.Tick-clone.Tick);
        check(dry&&widest<4&&Storage.Hash(w)==Storage.Hash(clone)&&!w.Estates.ContainsKey(owner.Site)&&
            w.People.All(p=>p.Party==null&&p.Site==owner.Site),$"三人绕水而行，距领路人最远 {widest:0.00} 格，错峰出发前读档结果一致");
        w=Make(2);a=w.People[0];b=w.People[1];
        a.Type=14;a.NatureIds=[HeartId("慷慨")];
        b.Type=8;b.NatureIds=[HeartId("质朴")];
        a.Bag.AddPaper(Design.Ward,0,3,20);
        o=Ask(w,OutingKind.Gift);w.Advance(o.Deadline);
        check(o.Gift!=""&&b.Moving&&b.Bag.Papers.All(s=>s.Kind!=Design.Ward),"邀赠信说明礼品，赴约途中未收到");
        clone=Copy(w);clone.People[0].Bag.Papers.Clear();
        Until(w,()=>a.Party==null);clone.Advance(w.Tick-clone.Tick);
        check(a.Bag.Papers.Single(s=>s.Kind==Design.Ward).Count==19&&b.Bag.Papers.Single(s=>s.Kind==Design.Ward).Count==1&&
            clone.People[1].Bag.Papers.All(s=>s.Kind!=Design.Ward),"当面送符，行前有礼而会合时失去则不替换或凭空发放");
        w=Make(2);a=w.People[0];b=w.People[1];
        const SecretArt manual=SecretArt.Marsh;
        w.PlanPath(b,Discipline.Spell);w.Promote(b,true);b.Roots=16;b.Stones=0;
        check(w.GiveTreasure(a,BookOf(manual).Key)&&w.CanOfferGift(a,b),"修途不合的余卷可邀约赠给合适的同道");
        o=Ask(w,OutingKind.Gift);w.Advance(o.Deadline);
        check(o.Gift.Contains(BookOf(manual).Name)&&b.Moving&&b.Bag.CopiesOf(manual)==0,"秘籍随邀约明确品名，途中尚未交付");
        clone=Copy(w);Until(w,()=>a.Party==null);clone.Advance(w.Tick-clone.Tick);
        check(a.Bag.CopiesOf(manual)==0&&b.Bag.CopiesOf(manual)==1&&b.Stones==0&&Storage.Hash(w)==Storage.Hash(clone),
            "当面交付原卷，随行存读不会重复赠送或扣钱");
        w=Make(2,true);a=w.People[0];b=w.People[1];
        var chief=w.SpawnAt(0,center+8);chief.Until=Year;w.Promote(chief,true);chief.Stones=1000;
        if(!w.FoundSect(chief))throw new Exception("结伴入宗开宗失败");
        var s=w.Leads(chief)!;w.Admit(s,a);s.Stones=4000;
        o=Ask(w,OutingKind.Sect,s.Site,s.Id,1);w.Advance(1);
        Until(w,()=>b.Moving);
        check(b.Moving&&b.Target==s.Site&&w.MemberOf(b)==null,"普通门人引路，散修未到山门不入册");
        Until(w,()=>a.Party==null);
        clone=Copy(w);
        check(w.MemberOf(b)==s&&clone.MemberOf(clone.Get(b.Id)!)?.Id==s.Id&&clone.Residence(clone.Get(b.Id)!)?.Kind==Hall.Dorm,"相携抵达后办理入宗并可读回");
        w=Make(7,true);a=w.People[0];w.Attune(a,Invite,1);
        // The invitation-cap check needs a free decision, without a paper
        // gathering errand pre-empting it before the mind is consulted.
        a.NextProduce=Month;
        var hash=Storage.Hash(w);var frame=new MindFrame();w.Observe(a,frame);
        check(frame.Available(Invite)&&Storage.Hash(w)==hash,"无遗法时也能邀伴，查看识海不改动模拟");
        a.Until=1;w.Advance(1);
        check(a.Party is {Asked.Count:4},"普通决断自主邀约，含发起人默认最多五位");
        w=Make(2);a=w.People[0];b=w.People[1];
        w.Attune(a,Invite,1);a.VisitWho=b.Id;w.StartJourney(a,b.Site,Visit,"访友");
        Until(w,()=>a.Site==b.Site);
        Until(w,()=>b.Moving);
        check(a.Party is {Stage:OutingStage.Walk}&&a.Party==b.Party&&a.Moving&&b.Moving,
            "访友见面后能直接相邀同行");
        if(FairsEnabled){
            w=Make(4,true);a=w.People[0];b=w.People[1];
            foreach(var guest in w.People){guest.Stones=1000;guest.Bag=new();guest.Sword=guest.Boat=0;w.RefreshOffers(guest);}
            var seller=w.SpawnAt(0,center+4);w.Promote(seller,true);seller.Until=Year;seller.Goal=1;
            seller.Bag=new(){Pills=30};seller.Stones=500;w.RefreshOffers(seller);w.CheckFairs();
            check(w.Fairs.Count==1&&w.Fairs.Single().Host==0,"山野自发集市没有指定摊主发起人");
            clone=Copy(w);
            var host=clone.Get(seller.Id)!;var caller=clone.Get(a.Id)!;
            check(clone.SendLetter(caller,host,new MindFrame())&&clone.Fairs.Count==0&&
                Storage.Hash(clone)==Storage.Hash(Copy(clone)),"唯一摊主收到拜帖立即收摊，异地赶集信息读回一致");
            w.Config["fairVisit"]=100;
            check(w.SuggestOuting(a,new MindFrame())&&a.Party?.Kind==OutingKind.Market,"得知开市后主动邀人同行");
            clone=Copy(w);
            clone.SetConsignment(clone.Get(seller.Id)!,false);
            Until(w,()=>a.Party==null);clone.Advance(w.Tick-clone.Tick);
            check(w.People.Take(4).All(p=>p.Site==seller.Site&&p.Bag.Pills>0)&&seller.Shop.Sales>0,
                "赶集到场后各自按需实际买入，摊主入账");
            check(clone.People.Take(4).All(p=>p.Bag.Pills==0&&p.Why.Contains("已散")),"赶集信件读回后摊主收摊，不虚构买卖");
        }
        w=Make(3,true);a=w.People[0];b=w.People[1];
        owner=w.SpawnAt(0,center+6);w.Die(owner,"寿尽");
        w.State=1;
        check(w.SuggestOuting(a,new MindFrame())&&a.Party is {Kind:OutingKind.Treasure,Asked.Count:2},
            "真实神识线索可触发三人夺宝邀约");
        w=Make(3,true);a=w.People[0];b=w.People[1];
        w.Config["outingSize"]=2;
        check(w.SuggestOuting(a,new MindFrame())&&a.Party is {Asked.Count:1},"下调上限仅新邀一人");
        w.Attune(b,Keep,2);w.Advance(1);
        check(w.Outings.Count==0&&a.Party==null&&b.Party==null&&a.Mind.Practice[(int)Invite]==0,"唯一受邀者临时婉拒，不记同行经历");
        // Seed the circumstances only. Both the decision to send and each
        // response are ordinary AI draws, including refusal or doing nothing.
        foreach(bool introduce in new[]{true,false}){
            w=Make(3,true);a=w.People[0];a.Goal=2;
            foreach(var p in w.People)w.Attune(p,Keep,0);
            if(introduce){
                w.Promote(a,true);a.Stones=1000;
                if(!w.FoundSect(a))throw new Exception("未能建立引荐环境");
                w.Leads(a)!.Stones=4000;
            }else{
                owner=w.SpawnAt(0,center+5);owner.Stones=100;w.Die(owner,"寿尽");
            }
            a.NextProduce=Month;
            a.Until=1;
            var raw=Storage.Encode(w);
            int sent=0,success=0;
            var kind=introduce?OutingKind.Sect:OutingKind.Treasure;
            for(int i=0;i<80;i++){
                var sample=Storage.Decode(raw,rules);
                sample.State=1UL+IdentityRoll(418,i,7801);
                sample.Advance(1);
                if(sample.People[0].Party?.Kind!=kind)continue;
                sent++;sample.Advance(Year/2);
                if(introduce?sample.People[0].History.Any(h=>h.Text.Contains("拜入")):
                    sample.People[0].History.Any(h=>h.Type==Deed.Expedition&&h.Text.Contains("分得")))success++;
            }
            check(sent>0&&success>0&&sent<80,$"{(introduce?"可收徒的宗门与两位熟人":"附近有遗物与两位熟人")}，80 次无天道干预的决断中发出 {sent} 次，半年内办成 {success} 次");
        }
        var config=new Dictionary<string,double>(rules.Default){["outingSize"]=9};
        bool invalid=false;try{rules.Validate(config);}catch(InvalidDataException){invalid=true;}
        check(invalid,"人数上限校验");
    }
}
