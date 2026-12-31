using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    static void CheckArtStudy(Rules rules,Action<bool,string> check){
        World New()=>new(874,0,rules,new(rules.Default){["visitors"]=0,["insight"]=0,["take"]=100,["risk"]=0,
            ["shopChance"]=0,["copyTurns"]=0,["artisanRate"]=0,["sectChance"]=0,["buildMonths"]=1},
            [Region.Generate(874,0,96,96,pixels:Enumerable.Repeat((byte)Ground.Grass,96*96).ToArray())]);
        Actor Add(World w){
            var p=w.SpawnAt(0,48*96+48);w.PlanPath(p,Discipline.Spell);w.Promote(p,true);
            p.Stones=9000;p.Until=p.Shop.Next=30*Year;return p;
        }
        Law Make(World w,Actor a,int level=1){
            w.Config["earthArt"]=level==3?100:0;w.Config["blackArt"]=level==2?100:0;
            if(!w.Awaken(a,true))throw new Exception("创法失败");
            return w.Laws[^1];
        }
        World Read(World w)=>Storage.Decode(Storage.Encode(w),rules);
        void Replay(World w,long span,string label){
            var other=Read(w);
            check(Storage.Hash(w)==Storage.Hash(other),label+" · 读回");
            w.Advance(span);other.Advance(span);
            check(Storage.Hash(w)==Storage.Hash(other),label+" · 续推");
        }
        {
            var w=New();var master=Add(w);var a=Add(w);var b=Add(w);
            var first=Make(w,master);var second=Make(w,master,2);var third=Make(w,master,3);
            check(w.StudyYears(first)==1&&w.StudyYears(second)==3&&w.StudyYears(third)==5&&
                master.Arts.Contains(first.Id)&&master.Studies==null,"创法者即悟，黄玄地三阶传人分别研习一、三、五年");
            string key="scroll."+first.Id;
            check(w.GiveTreasure(a,key,2)&&w.ReadCopy(a,a.Bag.Copies[0])&&w.BuyTreasure(b,key)&&
                w.DivineGrant(a,second)==""&&first.Holders==1&&first.Lineage.Count==1&&
                !w.EquipArt(a,first.Id,0)&&!w.WriteCopy(a,first.Id),"抄本、宝阁、天赐只开启研习，学成前不可装备或抄出");
            w.Advance(173);
            string before=Storage.Hash(w);
            check(!w.ReadCopy(a,a.Bag.Copies.Single())&&!w.BuyTreasure(a,key)&&w.DivineGrant(a,first)!=""&&
                Storage.Hash(w)==before,"同一卷重复研读不消耗抄本、额度、灵石，不重复计时");
            check(w.PrioritizeStudy(a,second.Id),"指定先读玄阶功法");
            w.Advance(83);
            check(a.Studying(first.Id)?.Spent==173&&a.Studying(second.Id)?.Spent==83&&b.Studying(first.Id)?.Spent==256,
                "两个人读同一本、一个人换书，进度各自独立且不按整月取整");
            w.Set(a,Heal,2*Year,"养伤");
            Replay(w,Year,"养伤暂停");
            check(a.Studying(second.Id)?.Spent==83&&a.Studying(first.Id)?.Spent==173&&b.Arts.Contains(first.Id)&&
                first.Lineage[^1] is {Kind:Succession.Treasury,Tick:Year},"养伤不涨，另一人满一年单独入谱");
            w.Apply(rules,new(w.Config){["studyYellow"]=2});
            w.Set(a,Meditate,3*Year,"打坐研习");w.PrioritizeStudy(a,first.Id);
            Replay(w,Year-174,"换回首卷并改规则");
            check(a.Studying(first.Id)?.Spent==Year-1&&!a.Arts.Contains(first.Id)&&first.Holders==2,"差一刻尚未学成，已开卷年限不变");
            Replay(w,1,"最后一刻");
            check(a.Arts.Contains(first.Id)&&a.Studying(first.Id)==null&&a.Studying(second.Id)?.Spent==83&&
                first.Lineage[^1] is {Kind:Succession.PersonalCopy,Generation:2,StudyTicks:Year}&&first.Holders==3,"恰满才入谱，剩余书卷下一刻续读");
            w.Advance(1);
            check(a.Studying(second.Id)?.Spent==84&&first.Holders==3,"自动继续下一本，学成不重复结算");
            a.Studying(second.Id)!.Spent=-1;
            try{Read(w);throw new Exception("负进度未拒绝");}catch(InvalidDataException){check(true,"拒绝损坏的研习进度");}
        }
        {
            var w=New();var master=Add(w);var pupil=Add(w);
            var black=Make(w,master,2);var earth=Make(w,master,3);
            check(w.DivineGrant(pupil,black)==""&&w.DivineGrant(pupil,earth)=="","玄阶与地阶依次开卷");
            w.Advance(3*Year-1);
            check(pupil.Studying(black.Id)?.Spent==3*Year-1&&pupil.Studying(earth.Id)?.Spent==0,
                "玄阶差一刻满三年，排在后面的地阶尚未计时");
            Replay(w,1,"玄阶满三年");
            check(black.Lineage[^1].StudyTicks==3*Year&&pupil.Studying(earth.Id)?.Spent==0,
                "玄阶学成时，同一刻不重复计给地阶");
            w.Advance(5*Year-1);
            check(pupil.Studying(earth.Id)?.Spent==5*Year-1&&earth.Holders==1,"地阶差一刻满五年仍未入谱");
            Replay(w,1,"地阶满五年");
            check(earth.Lineage[^1].StudyTicks==5*Year&&pupil.Studies==null&&pupil.Arts.Contains(earth.Id),
                "两门功法总计八年，地阶单独记五年");
        }
        {
            var w=New();var master=Add(w);var pupil=Add(w);var f=Make(w,master);
            w.Config["lesson"]=36;
            check(w.GuideLesson(master,pupil,f.Id)&&pupil.Until==Year&&master.Until==Year,
                "设定面授三年，黄阶只需听满一年");
            Replay(w,Year,"面授直接学满");
            check(pupil.Studies==null&&pupil.Arts.Contains(f.Id)&&f.Lineage[^1].StudyTicks==Year&&
                pupil.Act!=Learn&&master.Act!=Teach,"面授学满当刻结课，师徒均可自由行动");
        }
        {
            var w=New();var master=Add(w);var pupil=Add(w);var f=Make(w,master);
            check(w.GuideLesson(master,pupil,f.Id),"自悟功法师徒面授");
            Replay(w,67,"面授途中");
            w.Die(master,"身故");w.Set(pupil,Rest,10*Year,"等待续学");w.Advance(40);
            check(pupil.Studying(f.Id) is {Spent:67,NeedsTeacher:true}&&f.Holders==0&&f.RuinOpen,"师父中途身故，保留已学时间，未受完不空学");
            check(w.GiveTreasure(pupil,"scroll."+f.Id)&&w.ReadCopy(pupil,pupil.Bag.Copies.Single())&&
                pupil.Studying(f.Id) is {Spent:67,Kind:Succession.PersonalCopy},"换同一功法的抄本接续研习");
            Replay(w,Year-67,"改从抄本学成");
            check(f.Holders==1&&f.Shrine<0&&f.Lineage[^1].Source==master.Id,"学成才恢复失传功法");
        }
        {
            var w=New();var master=Add(w);var pupil=Add(w);var f=Make(w,master);
            w.GuideLesson(master,pupil,f.Id);w.Advance(71);
            w.Halt(master,"临时离开");w.Halt(pupil,"等待师父");w.Advance(20);
            int remaining=w.I("lesson")*Month-71;
            check(w.GuideLesson(master,pupil,f.Id)&&pupil.Until-w.Tick==remaining,"面授中断再开课，只需补足余下的面授时间");
            Replay(w,remaining,"断续面授");
            check(pupil.Studying(f.Id) is {NeedsTeacher:false} study&&study.Spent==w.I("lesson")*Month,"前后两次面授合计，不计间隔");
        }
        {
            var w=New();var master=Add(w);var pupil=Add(w);var f=Make(w,master);
            w.GuideLesson(master,pupil,f.Id);int face=w.I("lesson")*Month;
            w.Advance(face);w.Set(pupil,Rest,5*Year,"温习");w.Die(master,"身故");
            check(pupil.Studying(f.Id) is {NeedsTeacher:false} c&&c.Spent==face&&f.Holders==0,"面授完毕可独自研习，未满不计掌握");
            Replay(w,Year-face,"师父身故后自修");
            check(f.Lineage[^1] is {Kind:Succession.Lesson,Generation:2,Tick:Year}&&f.Holders==1&&
                Storage.Hash(w)==Storage.Hash(Read(w)),"自修学成追溯原师，面授也计入一年");
        }
        {
            var w=New();var maker=Add(w);var a=Add(w);var b=Add(w);var f=Make(w,maker);
            w.Die(maker,"身故");w.DiscoverRuin(a,f);
            check(!f.RuinOpen&&f.Holders==0&&!Read(w).Laws[f.Id].RuinOpen,"遗迹被取后不重复分发，未学成不算在世传人");
            w.Die(a,"身故");check(f.RuinOpen,"寻得遗法者未及学成身故，遗迹可再寻");
            var peer=Add(w);w.Claim(b,f);w.ReceiveArt(peer,f,Succession.Shared,maker.Id,partner:b.Id);
            w.Set(b,Heal,3*Year,"养伤");
            Replay(w,Year,"共参者先学成");
            check(f.Holders==1&&f.Lineage[^1].Receipt?.Partner==b.Id&&f.Shrine<0,"共参双方各自计时，保留引路人与遗法出处");
            w.Set(b,Rest,3*Year,"重读");Replay(w,Year,"寻得者后学成");
            check(f.Holders==2&&f.Lineage[^1].Kind==Succession.Ruin&&Storage.Hash(w)==Storage.Hash(Read(w)),"两位共参者各入谱一次");
        }
        {
            var w=New();var master=Add(w);var p=Add(w);var f=Make(w,master);
            w.Apprentice(master,p,true);w.FoundSect(master);var s=w.Leads(master)!;
            check(w.MemberOf(p)==s||w.Admit(s,p),"在现行山门实际入宗后方可查阅藏书阁");
            s.Stones=3000;
            for(int i=0;i<30&&!s.Has(Hall.Library);i++)w.Advance(Month);
            check(s.Has(Hall.Library),"等待藏书阁实际落成");
            w.CancelSite(s);
            w.Config["expandCost"]=100000;
            if(master.Moving)w.HaltOnRoad(master);
            if(p.Moving)w.HaltOnRoad(p);
            w.PlaceAt(master,s.Site);w.PlaceAt(p,s.Site);
            w.Halt(master,"准备传书");w.Halt(p,"准备阅卷");
            check(w.CopyScroll(s,master,f.Id)&&w.StudyScroll(s,p,f.Id)&&!w.StudyScroll(s,p,f.Id)&&f.Holders==1,
                "藏书阁研读不即时学成，不重复领取");
            // Read away from the entrance. Passing through a gate suspends study.
            w.PlaceAt(p,w.Locate(0,16*96+16));w.Halt(p,"安静研读藏书");
            master.Until=p.Until=w.Tick+2*Year;
            Replay(w,Year,"藏书阁研习");
            check(f.Lineage[^1] is {Kind:Succession.SectLibrary,Edition:1}&&Storage.Hash(w)==Storage.Hash(Read(w))&&
                p.History.Any(note=>note.Type==Deed.Learn&&note.Art==f.Id&&note.Other==master.Id&&LifeMilestones.Includes(note))&&
                p.Voice?.Text.Contains(f.Name)==true,"藏书阁学成后保留抄录者、版本、要事与心声");
        }
    }
}
