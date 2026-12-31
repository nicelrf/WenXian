using static WenXian.Sim.Lore;

namespace WenXian.Sim;

public sealed partial class World {
    public static void CheckFixedArts(Rules rules,Action<bool,string> check){
        World New()=>new(674,0,rules,new(rules.Default){["insight"]=0,["visitors"]=0,["shopChance"]=0,["sectChance"]=0},
            [Region.Generate(674,0,96,96,pixels:Enumerable.Repeat((byte)Ground.Grass,96*96).ToArray())]);
        Actor ActorAt(World world,int rank,int stage=1){
            var actor=world.SpawnOnLand();
            world.PlanPath(actor,Discipline.Spell);
            for(int i=0;i<rank;i++)world.Promote(actor,true);
            actor.Xp=world.Need(actor)*(stage-.75)/StageCount(rank);
            return actor;
        }
        static bool Close(double a,double b)=>Math.Abs(a-b)<=1e-10*Math.Max(1,Math.Abs(b));
        static void ForceGrade(World world,int grade){
            world.Config["blackArt"]=grade==1?100:0;
            world.Config["earthArt"]=grade==2?100:0;
        }
        var w=New();
        var qi=ActorAt(w,0);var transformed=ActorAt(w,4);
        check(!w.Awaken(qi,true)&&!w.Awaken(transformed,false),"只在筑基、结丹、元婴自行参悟");
        foreach(int rank in new[]{1,2,3}){
            for(int stage=1;stage<=4;stage++){
                var p=ActorAt(w,rank,stage);
                p.ManualArts=true;
                for(int grade=0;grade<3;grade++){
                    ForceGrade(w,grade);
                    if(!w.Awaken(p,false))throw new InvalidOperationException("参悟失败");
                    var f=w.Laws[^1];
                    int reference=stage==4?0:stage-1;
                    double basis=AttributeValue(w.stageStats[rank,reference],f.Attribute);
                    double peak=AttributeValue(w.stageStats[rank,3],f.Attribute);
                    double next=AttributeValue(w.stageStats[rank+1,0],f.Attribute);
                    double gain=f.FixedGain;
                    int reached=0;
                    for(int i=reference+1;i<=3;i++)
                        if(gain>=AttributeValue(w.stageStats[rank,i],f.Attribute)-basis)reached++;
                    check(f.Need==rank&&f.HasFixedGain&&f.School==Discipline.None&&f.Skills.Length==0&&f.Cost==0&&
                        reached==(int)f.Grade-1&&reached==Math.Min(grade,3-reference)&&gain<=peak-basis&&peak+gain<next,
                        $"{Ranks[rank]}{stage}期 · 目标{grade+1} · 单本定阶、最高值和大境界差距");
                }
            }
        }
        check(w.Natural==36,"自然参悟计入世界统计");

        w=New();ActorAt(w,1);
        w.Config["insight"]=rules.Default["insight"];
        w.Advance(40*Year);
        check(w.Natural==2&&w.Laws[^1].HasFixedGain,"世界年结触发自悟，前四十年有两次机会");
        var centuryReplay=Storage.Decode(Storage.Encode(w),rules);
        w.Advance(60*Year);centuryReplay.Advance(60*Year);
        check(w.Natural==5&&Storage.Hash(w)==Storage.Hash(centuryReplay),"百年五本，读档不会多发或重复参悟机会");
        w=New();
        w.Config["insight"]=rules.Default["insight"];
        for(int i=0;i<120;i++)ActorAt(w,3);
        for(int year=1;year<=100;year++){w.Tick=year*Year;w.TryNaturalInsight();}
        check(w.Natural==5,"有一百二十名合格修士时仍为每百年五本");
        w=New();var meditator=ActorAt(w,1);
        w.Apply(rules,new(w.Config){["advance2"]=1,["advanceMana2"]=1});
        check(!w.Awaken(meditator,true)&&meditator.Arts.Count==1,"F3 调低境界差时也不会生成跨境界功法");

        w=New();var teacher=ActorAt(w,2,4);var learner=ActorAt(w,2);var lower=ActorAt(w,1);
        var starter=w.Laws[teacher.Arts[0]];
        ForceGrade(w,2);
        check(w.Awaken(teacher,true),"促成参悟走普通功法入口");
        var book=w.Laws[^1];
        book.Attribute=ArtAttribute.Damage;
        book.FixedGain=w.stageStats[2,3].Damage-w.stageStats[2,0].Damage;
        learner.Bag.Sheets=teacher.Bag.Sheets=3;learner.Bag.Ink=teacher.Bag.Ink=3;
        check(!w.Catalogue().ContainsKey("scroll."+starter.Id)&&w.Catalogue().ContainsKey("scroll."+book.Id)&&
            !w.WriteCopy(teacher,starter.Id)&&w.DivineGrant(learner,starter)!=""&&w.DivineGrant(lower,book)!="",
            "初悟只可师徒私授 · 结丹地阶对筑基不可天赐学成");
        check(w.CanStudy(learner,book)&&w.Apprentice(teacher,learner,true)&&w.BeginLesson(teacher,learner,starter.Id),"筑基初悟可师徒私授");
        var replay=Storage.Decode(Storage.Encode(w),rules);
        w.Advance(w.I("lesson")*Month);replay.Advance(replay.I("lesson")*Month);
        check(starter.Holders==1&&learner.Studying(starter.Id)?.Spent==w.I("lesson")*Month&&
            Storage.Hash(w)==Storage.Hash(replay),"私授过程可存读续推，面授后继续自修");
        learner.Shop.Next=teacher.Shop.Next=20*Year;
        // The lesson may be followed immediately by a flight. Land at the actual foot
        // before fixing the next study interval, including the flight's first tick.
        foreach(var p in new[]{teacher,learner})if(p.Moving){
            var foot=w.MotionAt(p);int cell=w.Maps[0].CellAt(foot.X,foot.Y);
            w.StandAtFoot(p,0,cell,foot);
            w.CancelControlTrip(p);
        }
        w.Set(learner,Work.Rest,20*Year,"自行温习");w.Set(teacher,Work.Rest,20*Year,"歇息");lower.Until=20*Year;
        w.Advance(Year-w.I("lesson")*Month);
        check(starter.Lineage[^1].Kind==Succession.Lesson&&starter.Holders==2,"初悟累计满一年才入谱");
        double learnerXp=learner.Xp;
        check(w.WriteCopy(teacher,book.Id)&&w.Catalogue()["scroll."+book.Id].Detail.Contains(book.BenefitText)&&
            w.DivineGrant(learner,book)==""&&!w.EquipArt(learner,book.Id,0),"赐予合资格的结丹前期修士，研习中不可主修");
        w.Advance(w.StudyYears(book)*Year);
        check(w.EquipArt(learner,book.Id,0),"累计研习完成后可主修");
        var before=w.stageStats[2,w.Stage(learner)-1];var after=w.Stats(learner);
        check(Close(after.Damage,before.Damage+book.FixedGain)&&after.Health==before.Health&&after.Defense==before.Defense&&
            after.Stamina==before.Stamina&&after.Spirit==before.Spirit&&learner.Xp==learnerXp,"主修只增加一项固定属性，修为不变");
        w.Promote(learner,true);
        check(learner.Arts.Contains(book.Id)&&Close(w.Stats(learner).Damage,w.stageStats[3,0].Damage+book.FixedGain),"突破元婴后加值固定且可继续运转");
        check(book.FixedGain<(w.stageStats[3,1].Damage-w.stageStats[3,0].Damage)*.5,"结丹地阶上沿低于元婴黄阶伤害下沿");
        var second=w.Laws[lower.Arts[0]];
        w.Die(lower,"寿尽");
        check(second.Holders==0&&second.Shrine<0&&second.Lineage[^1].Kind==Succession.Lost,"初悟绝传时不留下公共遗迹");
        replay=Storage.Decode(Storage.Encode(w),rules);
        check(Storage.Hash(w)==Storage.Hash(replay)&&replay.Laws[book.Id].FixedGain==book.FixedGain&&
            replay.Catalogue().Values.Count(entry=>entry.GiftOnly&&entry.Category=="秘籍"&&entry.Detail.Contains("天阶秘籍"))==7,
            "当前存档完整复原功法和天阶七本秘籍入口");

        w=New();var scribe=ActorAt(w,1);var buyer=ActorAt(w,1);var reader=ActorAt(w,1);
        w.Config["buildMonths"]=1;w.Config["copyTurns"]=0;
        scribe.Until=buyer.Until=reader.Until=20*Year;
        scribe.Stones=buyer.Stones=reader.Stones=9000;
        w.PlaceAt(scribe,w.Locate(0,48*96+48));
        w.PlaceAt(buyer,w.Locate(0,24*96+24));
        w.PlaceAt(reader,w.Locate(0,72*96+72));
        check(w.FoundSect(scribe),"抄录测试中的修士开宗");
        var sect=w.Leads(scribe)!;
        sect.Stones=3000;
        for(int i=0;i<30&&!sect.Has(Hall.Library);i++)w.Advance(Month);
        check(sect.Has(Hall.Library),"按现行营建流程等待藏书阁落成 · "+(sect.BuildWait??scribe.Why));
        while(scribe.Act==Work.Construct&&scribe.Until>w.Tick)w.Advance(scribe.Until-w.Tick);
        check(w.Awaken(scribe,true),"参悟一门可抄的普通功法");
        var original=w.Laws[^1];string key="scroll."+original.Id;
        scribe.Bag.Sheets=scribe.Bag.Ink=4;
        check(w.CopyScroll(sect,scribe,original.Id)&&original.CopiesWritten==1,"藏书阁收录扣第一次额度");
        check(w.WriteCopy(scribe,original.Id)&&original.CopiesWritten==2,"个人抄录扣第二次额度");
        check(w.GiveTreasure(reader,key)&&w.BuyForBag(reader,key)&&w.BuyTreasure(buyer,key)&&original.CopiesWritten==5,
            "宝阁赐卷、买卷和购买研读共用同一门功法的剩余额度");
        string exhausted=Storage.Hash(w);
        check(!w.WriteCopy(scribe,original.Id)&&!w.GiveTreasure(reader,key)&&!w.BuyForBag(reader,key)&&
            !w.BuyTreasure(reader,key)&&w.OfferFor(w.Catalogue()[key]).Remaining==0&&Storage.Hash(w)==exhausted,
            "第六卷被拒绝，灵石、材料及存量均不扣减");
        var heldCopy=reader.Bag.Copies.First(copy=>copy.Law==original.Id);
        check(w.ReadCopy(reader,heldCopy)&&original.CopiesLeft==0,"研读现有抄本不占用额度，也不会补回额度");
        replay=Storage.Decode(Storage.Encode(w),rules);
        check(Storage.Hash(w)==Storage.Hash(replay)&&replay.GiftLimit(replay.Get(reader.Id)!,key)==0,"抄录额度耗尽后存读保持一致");
        CheckArtStudy(rules,check);
    }
}
