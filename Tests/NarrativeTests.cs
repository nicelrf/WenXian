using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckNarrative(Rules rules,Action<bool,string> check){
        const int side=128,center=side/2*(side+1);
        World Fresh()=>new(418,0,rules,new(rules.Default){
            ["visitors"]=0,["risk"]=0,["insight"]=0,["meetAgain"]=0,["shopChance"]=0,["sectChance"]=0
        },[Region.Generate(418,0,side,side,pixels:Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray())]);
        Actor Person(World w,int offset=0,bool woman=false){
            var p=w.SpawnAt(0,center+offset,new(){Woman=woman,Goal=(int)Aspiration.Travel});
            p.Until=p.Shop.Next=w.Tick+10*Year;
            return p;
        }
        bool Milestone(Actor p,Deed type,string phrase,int other=0)=>p.History.Any(f=>f.Type==type&&
            f.Text.Contains(phrase)&&LifeMilestones.Includes(f)&&(other==0||f.Other==other));
        bool Voice(Actor p,string phrase)=>p.Voice?.Text.Contains(phrase)==true;
        World Copy(World w)=>Storage.Decode(Storage.Encode(w),rules);

        var meetWorld=MeetFixture.Create(rules);
        var meet=meetWorld.MeetAt(0)!;
        long deadline=meet.OpenAt+12*Year;
        while(meet.History.Count==0&&meetWorld.Tick<deadline)meetWorld.Advance(1);
        check(meet.History.Count==1&&meet.History[0].Medals.Count==6,"现行地形上赴会、比试、决出两组三甲");
        foreach(var medal in meet.History[0].Medals){
            var p=meetWorld.Get(medal.Person)!;
            string rank=MeetPlace(medal.Place);
            check(p.History.Count(f=>f.Type==Deed.Spar&&f.Text.Contains(rank)&&LifeMilestones.Includes(f))==1&&
                p.History.All(f=>f.Tag!=FactTag.HeavenGrant||f.Tick!=meetWorld.Tick)&&Biographer.Write(p).Contains(rank)&&
                Voice(p,medal.Place==1?"魁首":medal.Place==2?"最后一":"季军"),$"大会{rank}进入要事、传记与心声，奖金同条");
        }
        check(Storage.Hash(Copy(meetWorld))==Storage.Hash(meetWorld),"大会名次和人物关联保存后完整读回");
        var cancelled=MeetFixture.Create(rules);
        cancelled.Advance(4);
        var announced=cancelled.MeetAt(0)!;
        var travellers=announced.Entries.Where(e=>e.Departed>=0).Select(e=>cancelled.Get(e.Person)!).ToArray();
        cancelled.MeetSiteLost(announced);
        check(travellers.Length>0&&travellers.All(p=>Milestone(p,Deed.Contest,"会址受毁")&&Voice(p,"停办"))&&
            cancelled.People.Except(travellers).All(p=>!Milestone(p,Deed.Contest,"会址受毁")),"停办只落入实际出发的当事人生平");
        var lostSeat=MeetFixture.Create(rules);
        lostSeat.Advance(4);
        var lostMeet=lostSeat.MeetAt(0)!;
        var entry=lostMeet.Entries.First(e=>e.Rank==0&&e.Departed>=0);
        var contestant=lostSeat.Get(entry.Person)!;
        lostSeat.Promote(contestant,true);lostSeat.ReviewMeetSeats(lostMeet);
        check(entry.Out&&Milestone(contestant,Deed.Contest,"破境")&&Voice(contestant,"门槛"),"破境失去原组资格，保留退出缘由与个人反应");

        var war=MarchWarTests.Field(rules,[-2,-18],[2,18]);
        while(war.Campaigns.Count>0&&!war.ActiveDuels.Any(d=>d.Unit!=null)&&war.Tick<2*Month)war.Advance(1);
        var campaign=war.Campaigns.Single();
        var fighting=war.ActiveDuels.Where(d=>d.CampaignId==campaign.Id&&d.Unit!=null).Select(d=>d.First).ToHashSet();
        var far=war.SpawnAt(0,4*war.Maps[0].Width+4);
        check(fighting.Count>=2&&war.EndWar(campaign)&&fighting.All(id=>Milestone(war.Get(id)!,Deed.Duel,"宗战")||
            Milestone(war.Get(id)!,Deed.Duel,"参战"))&&!Milestone(far,Deed.Duel,"收兵"),"战场收兵记亲历者，远处旁人没有收到战果");
        check(fighting.All(id=>war.Get(id)!.Voice is {Kind:ThoughtKind.TurningPoint}),"战场收兵触发当事人心声");
        var mountains=new World(418,0,rules,new(rules.Default){["visitors"]=0},
            [Region.Generate(418,0,side,side,pixels:Enumerable.Repeat((byte)Ground.Grass,side*side).ToArray())],greatWild:true);
        var guide=Person(mountains);
        var helper=Person(mountains,3);
        var partner=Person(mountains,6);
        var currentBeast=mountains.Mountains!.Beasts.First(beast=>beast.Scout is {Team:>=0});
        int inMountain=mountains.Locate(mountains.GreatWildMap,currentBeast.Cell);
        var party=new Outing{Kind=OutingKind.Mountain,Stage=OutingStage.Pause,Leader=guide.Id,
            Members=[guide.Id,helper.Id,partner.Id]};
        mountains.Outings.Add(party);
        foreach(var hiker in new[]{guide,helper,partner}){
            var arrival=new Crossing(hiker.Id,hiker.Id,hiker.Site,inMountain,Way.Road,0,0,0,0);
            mountains.PlaceAt(hiker,inMountain);
            mountains.WildArrival(hiker,arrival);
            hiker.Party=party;
            hiker.Act=OutingRole(party,hiker);
        }
        check(Milestone(helper,Deed.Expedition,"初入十万大山")&&Voice(helper,"来路"),"初次抵达山界接入要事和心声");
        mountains.Mountains.Visits[partner.Id].Withdrawing=true;
        currentBeast.Target=partner.Id;
        mountains.HurtBeast(helper,currentBeast,.0001,false);
        mountains.HurtBeast(helper,currentBeast,.0001,false);
        check(helper.History.Count(f=>f.Tag==FactTag.Covered&&f.Other==partner.Id)==1&&
            partner.History.Count(f=>f.Tag==FactTag.Covered&&f.Other==helper.Id)==1&&
            guide.History.All(f=>f.Tag!=FactTag.Covered)&&Voice(helper,partner.Name)&&Voice(partner,helper.Name),
            "只有实际出手的掩护者与负伤者互记，连击不会刷生平");
        mountains.WildInjury(currentBeast,guide,new WildFighter(),PatrolArt(currentBeast),1);
        check(party.Leader==helper.Id&&Milestone(helper,Deed.Expedition,"领队之责",guide.Id)&&
            !Milestone(partner,Deed.Expedition,"领队之责")&&Voice(helper,"带队"),"领队阵亡，只给实际接任者写接任经过");
        var tripHome=mountains.Mountains.Visits[helper.Id];
        tripHome.ReturningWith=[partner.Id];tripHome.Collected=2;tripHome.Slain=1;
        int outside=tripHome.Origin;
        mountains.PlaceAt(helper,outside);
        mountains.WildArrival(helper,new Crossing(6,helper.Id,inMountain,outside,Way.Road,0,0,0,0));
        check(Milestone(helper,Deed.Expedition,"实收妖材2份")&&helper.Mentions(helper.History.Count-1,partner.Id)&&
            !Milestone(partner,Deed.Expedition,"回到人界"),"还界才生成结伴历练总结，写本人实收并保留队友关联");

        var w=Fresh();var a=Person(w);var b=Person(w,0,true);
        w.Link(a,b).Trust=w.Link(b,a).Trust=50;
        int history=a.History.Count;
        w.AgreeDate(a,b,a.Site,false);w.AgreeDate(a,b,a.Site,true);
        check(a.History.Count==history,"相约与改约不会连写两条生平");
        w.RecordDate(a,b,DateOutcome.Kept);
        check(Milestone(a,Deed.Meet,"重逢",b.Id)&&Milestone(b,Deed.Meet,"重逢",a.Id)&&
            Voice(a,b.Name)&&Voice(b,a.Name)&&Biographer.Write(a).Contains("重逢"),"实际重逢记双方要事、传记与心声");
        w=Fresh();a=Person(w);b=Person(w,6,true);
        w.Link(a,b).Trust=w.Link(b,a).Trust=50;
        w.AgreeDate(a,b,a.Site,false);
        w.RecordDate(a,b,DateOutcome.Missed);
        check(Milestone(a,Deed.Meet,"信任渐薄",b.Id)&&a.Links[b.Id].Trust<50&&b.Links[a.Id].Trust==50&&
            !Milestone(b,Deed.Meet,"信任渐薄"),"只有实际等候且信任下降的一方记失约要事");

        w=Fresh();a=Person(w);w.EditDisability(a,true);
        w.Advance(w.I("fateTherapy")*Month);
        check(a.Disability?.Adapted==true&&Milestone(a,Deed.Recover,"旧患仍在")&&Voice(a,"调养"),
            "旧伤缓解保留病根，进入要事与心声");
        w.MakeDrug(a,Medicine.Restore,0,center,1);
        check(w.UseMedicine(a,Medicine.Restore)==""&&a.Disability==null&&Milestone(a,Deed.Recover,"旧患已愈")&&
            Voice(a,"旧患")&&Biographer.Write(a).Contains("复原丹"),"复原丹治愈旧伤进入要事、心声与传记");
        w.FactOf(a,Deed.Recover,"伤势痊愈");
        w.FactOf(a,Deed.Petition,"日常邀约");
        w.Haunt(a,1,"冲关受挫");w.Haunt(a,1,"忧思");
        check(Milestone(a,Deed.Obsession,"心魔初生")&&!Milestone(a,Deed.Obsession,"心魔加深")&&
            !Milestone(a,Deed.Recover,"伤势痊愈")&&!Milestone(a,Deed.Petition,"邀约"),"保留心魔初生，略去层数波动、日常痊愈和邀约");
        w.Haunt(a,-2,"静心自省");
        check(Milestone(a,Deed.Obsession,"心魔消散"),"心魔真正消散进入要事");
        w.Advance(1);
        a.NatureIds=[HeartId("平和")];
        for(int i=0;i<12&&!a.History.Any(f=>f.Change!=null);i++)w.Shape(a,Experience.Contest,"好斗","经历数次守城交锋",2);
        check(a.History.Any(f=>f.Change is {Cause.Length:>0}&&LifeMilestones.Includes(f))&&Voice(a,"选择"),
            "心性转变保留触发缘由、进入要事并给出个人反思");
        w.Vow(a,(int)Aspiration.Craft,"亲手炼成一件器物");
        check(Milestone(a,Deed.Vow,"精研百艺")&&Voice(a,"精研百艺"),"改志附具体缘由及当下心声");

        var source=Person(w,7);
        var want=Person(w,8);
        var field=w.Locate(0,center+25);
        var note=new MineNews(field,field,2,0,w.Tick,[]);
        w.ReadField(new(want.Id,w.Tick,Mine:note,From:source.Id));
        w.ReadField(new(want.Id,w.Tick,Mine:note,From:source.Id));
        check(want.History.Count(f=>f.Other==source.Id&&f.Type==Deed.Counsel&&f.Text.Contains("尚待查证"))==1&&
            Voice(want,source.Name)&&!Milestone(want,Deed.Counsel,"尚待查证"),"接收新见闻保留来源和未核实状态，重读不记第二遍");
        w=Fresh();a=Person(w);
        check(w.GiveTreasure(a,BookOf(SecretArt.Yin).Key)&&w.InstantSecret(a,SecretArt.Yin)==""&&
            Milestone(a,Deed.Learn,"悟透")&&Voice(a,BookOf(SecretArt.Yin).Name),"实学天阶秘籍才有学成要事和心声");
        w=Fresh();a=Person(w);b=Person(w,0,true);
        a.PreviouslyMet(b);check(w.EditTie(a,b,DivineTie.Pair)==""&&w.GiveTreasure(a,BookOf(SecretArt.Lovers).Key)&&
            w.InstantSecret(a,SecretArt.Lovers)==""&&w.InstantSecret(b,SecretArt.Lovers)==""&&
            a.History.Count(f=>f.Tag==FactTag.DualReady&&f.Other==b.Id)==1&&
            b.History.Count(f=>f.Tag==FactTag.DualReady&&f.Other==a.Id)==1&&Voice(a,"参修")&&Voice(b,"参修"),
            "同地确认道侣两人均学成，各自只记一次并有心声");
        w.HouseholdMonth(a,a.Family!);
        check(a.History.Count(f=>f.Tag==FactTag.DualReady)==1&&b.History.Count(f=>f.Tag==FactTag.DualReady)==1,
            "后续继续同住不重复写共修要事");
        w=Fresh();a=Person(w);b=Person(w,0,true);
        w.PlanPath(a,Discipline.Spell);w.PlanPath(b,Discipline.Spell);
        w.Promote(a,true);w.Promote(b,true);
        var law=w.Laws[a.Arts[0]];
        check(w.Apprentice(a,b,true)&&w.BeginLesson(a,b,law.Id),"进入师徒实际面授");
        w.Advance(w.I("lesson")*Month);
        check(!b.Arts.Contains(law.Id)&&PastOf(a).Passed==0&&a.History.Any(f=>f.Tag==FactTag.LessonEnded),
            "讲完面授没提前写成传法有成");
        b.Until=w.Tick+2*Year;
        a.Until=b.Until;
        w.Advance(Year-w.I("lesson")*Month);
        check(b.Arts.Contains(law.Id)&&PastOf(a).Passed==0,"徒弟独立学成，尚未见面时老师无对应记忆");
        var readback=Copy(w);
        var teacher=readback.Get(a.Id)!;
        var pupil=readback.Get(b.Id)!;
        // The teacher can set out for work immediately after the lesson.
        if(teacher.Moving&&!readback.HaltOnRoad(teacher))throw new Exception("师父无法停下");
        readback.PlaceAt(teacher,pupil.Site);readback.PlaceAt(pupil,pupil.Site);
        readback.Set(teacher,Rest,Month,"与徒弟重逢");
        check(readback.InConversation(teacher,pupil),"确实重逢后才能亲口转告");
        readback.Social(pupil,teacher,true);
        bool told=teacher.Voice?.Topic==VoiceTopic.Taught;
        readback.Social(pupil,teacher,true);
        check(PastOf(teacher).Passed==1&&Milestone(teacher,Deed.Pass,"亲闻",pupil.Id)&&told,
            "读档后听徒弟转告学成，老师只记一次传法有成");
        w=Fresh();a=Person(w);b=Person(w,6);
        w.Promote(a,true);b.Stones=250;w.Caves[a.Site]=new(){Site=a.Site,Level=1};
        check(w.TakeCave(a)&&w.SetCaveListing(a,a.Cave,120),"以现行洞府交易流程挂牌");
        var quotes=new List<CaveListing>();w.ReadCaveMarket(b,quotes);
        check(w.BuyCave(b,quotes.Single())&&Milestone(a,Deed.Market,"120",b.Id)&&Milestone(b,Deed.Move,"120",a.Id)&&
            Voice(a,"易主")&&Voice(b,"洞府"),"洞府成交双方记同一价款并关联对方");
        b.PreviouslyMet(a);check(w.Relinquish(b,a)&&Milestone(a,Deed.Move,b.Name,b.Id)&&Milestone(b,Deed.Move,"赠予",a.Id),
            "赠府在收受和让出两方生平中绑定当事人");
        w=Fresh();a=Person(w);b=Person(w,6);
        w.Promote(a,true);w.Promote(a,true);
        var flight=new RescueFlight(a.Id,b.Id,a.Site,Way.Escape,4,1,w.Tick,1){Capacity=4};
        a.Rescuing=b.Id;b.Rescue=flight;w.Tick=flight.Land;
        check(w.AdvanceFlight(b)&&Milestone(a,Deed.Aid,"平安返岸",b.Id)&&
            Milestone(b,Deed.Aid,"救助",a.Id)&&Voice(a,b.Name)&&Voice(b,a.Name),
            "飞行救援实际落地后产生施救和获救双方记录及心声");
        a.Rescuing=b.Id;b.Rescue=flight with{Mode=Way.Boat,Start=w.Tick};
        check(!w.AdvanceFlight(b)&&Milestone(a,Deed.Aid,"接应中断",b.Id)&&Milestone(b,Deed.Aid,"接应中断",a.Id),
            "飞行手段丧失时双方写接应中断");

        w=Fresh();a=Person(w);a.Bag.Ore=a.Bag.Hide=1;a.Bag.Brushes=0;w.Halt(a,"备料");
        check(w.MakeBrush(a)=="","制笔从正常入口开工");
        w.Advance(a.ProduceWork!.Due-w.Tick);
        check(a.Bag.Brushes==1&&Milestone(a,Deed.Craft,"符笔")&&Voice(a,"符笔"),"首支符笔写完成当日的要事与心声");
        var copy=Copy(w);
        check(Storage.Hash(w)==Storage.Hash(copy),"新标签与心声存读一致");
        w.Advance(Month);copy.Advance(Month);
        check(Storage.Hash(w)==Storage.Hash(copy),"当前版本读档后继续推演一致");
    }
}
