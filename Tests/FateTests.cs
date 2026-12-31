using static WenXian.Sim.Work;

namespace WenXian.Sim;

public sealed partial class World {
    public static void CheckFate(Rules rules,Action<bool,string> check){
        World Fresh(int seed=761)=>new(seed,0,rules,new(rules.Default){
            ["visitors"]=0,["risk"]=0,["shopChance"]=0,["sectChance"]=0,["insight"]=0,
            ["disabilityRate"]=100,["feudKill"]=100,["fleePace"]=10,["evadeWill"]=0,["artisanRate"]=0
        });
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Same(World w)=>Storage.Hash(w)==Storage.Hash(Round(w));
        bool Reject(World w,Action<World> change){
            var copy=Round(w);change(copy);
            try{Round(copy);return false;}catch(InvalidDataException){return true;}
        }
        Actor Add(World w,int site=0,bool female=false){
            var p=w.SpawnOnLand(site,new BirthPlan{Woman=female,Roots=1});p.Until=40*Year;
            return p;
        }
        static void Friends(Actor a,Actor b,int like=96){
            a.Links[b.Id]=new(){Like=like,Trust=80};b.Links[a.Id]=new(){Like=like,Trust=80};a.PreviouslyMet(b);
        }
        static List<Dispute> Cases(Actor p)=>p.Ties?.Cases?.Where(d=>d.Proof!=null).ToList()??[];
        static bool Is(Actor p,LostBond role)=>Cases(p).Any(d=>d.Proof!.Role==role);
        static int Known(Actor p)=>p.History.Count(f=>f.Type==Deed.Evidence);
        foreach(var (key,bad) in new[]{("fateTrust",0d),("fateTherapy",60.5),("fateScarLoss",81d)}){
            bool failed=false;
            try{rules.Validate(new(rules.Default){[key]=bad});}catch(InvalidDataException){failed=true;}
            check(failed,key+" 非法参数拒绝");
        }
        {
            var w=Fresh();var p=Add(w);var mate=Add(w,0,true);var killer=Add(w);
            var master=Add(w);var pupil=Add(w);var friend=Add(w);var single=Add(w);
            p.PreviouslyMet(mate);w.EditTie(p,mate,DivineTie.Pair);master.PreviouslyMet(p);p.PreviouslyMet(pupil);w.EditTie(master,p,DivineTie.Teach);w.EditTie(p,pupil,DivineTie.Teach);
            Friends(friend,p);Friends(single,p);p.Links[single.Id].Like=89;
            w.Star(p);w.Die(p,"遇害",killer);
            check(Is(mate,LostBond.Mate)&&Is(friend,LostBond.Friend)&&Is(master,LostBond.Pupil)&&
                Is(pupil,LostBond.Master)&&pupil.Testimony==pupil.Id&&Known(single)==0&&Known(killer)==0&&Same(w),
                "同案分别认出道侣、挚友、弟子、师父，单向好感与凶手本人除外");
            int mood=mate.Mood;w.Die(p,"重复",killer);
            check(mate.Mood==mood&&Known(mate)==1&&Cases(mate).Count==1&&
                mate.History.Count(e=>e.Type==Deed.Bereaved)==1&&p.History.Count==0&&w.Books.Count==1&&
                w.Past.Count==1&&killer.History.Count(e=>e.Type==Deed.Loot)==1,"重复身故不重复哀悼、证言、传记与遗物");
            check(w.Possess(mate)&&w.PlayerChallenge(mate,killer,DuelMotive.Blood)==""&&
                mate.Encounter!.Evidence.Contains("道侣")&&!mate.Encounter.Evidence.Contains("师父")&&Same(w),
                "附身 J 原命令，非师仇证言与战中读回");
            check(Reject(w,c=>c.ActiveDuels[0]=c.ActiveDuels[0] with{BloodVictim=single.Id}),"冒用其他亡者交战拒读");
        }
        {
            var w=Fresh();var father=Add(w);var mother=Add(w,0,true);
            father.PreviouslyMet(mother);w.EditTie(father,mother,DivineTie.Pair);w.Advance(1);var child=w.NewChild(father,mother);
            w.Advance(child.MatureAt-w.Tick);
            var killer=Add(w);var prior=Round(w);
            w.Die(child,"遇害",killer);
            var role=w.Woman(child.Id)?LostBond.Daughter:LostBond.Son;
            check(Is(father,role)&&Is(mother,role)&&Same(w),"真实出生并成年，双亲各自认出杀害子女者");
            w=prior;child=w.Get(child.Id)!;father=w.Get(father.Id)!;mother=w.Get(mother.Id)!;killer=w.Get(killer.Id)!;
            father.PreviouslyMet(child);w.EditTie(father,child,DivineTie.Teach);child.Mood=0;
            int grief=Math.Min(w.I("lossParent"),w.TeacherLoss(child,father));
            // Both deaths take place in full view, without concealment.
            mother.Hidden=false;w.PlaceAt(mother,child.Site);w.PlaceAt(father,child.Site);
            w.Die(father,"遇害",killer);w.Die(mother,"遇害",killer);
            check(Is(child,LostBond.Master)&&Is(child,LostBond.Mother)&&Cases(child).Count==2&&Known(child)==2&&
                child.Mood==Math.Max(-100,grief+w.I("lossParent"))&&Same(w),"生父兼师父不重复扣情绪，同刻再丧母独立记案");
            w=Round(w);child=w.Get(child.Id)!;
            check(w.Possess(child)&&w.ForgiveBlood(child,Cases(child).Single(d=>d.Proof!.Role==LostBond.Master))==""&&
                HasFeud(child,killer.Id)&&w.ChallengeBlood(child,Cases(child).Single(d=>d.Active))==""&&
                child.Encounter!.BloodVictim==mother.Id&&Same(w),"只放下一桩，另一桩可独立寻仇");
        }
        {
            var w=Fresh();var p=Add(w);var killer=Add(w);var innocent=Add(w);
            w.PlanPath(p,Discipline.Body);w.Promote(p,true);w.Promote(p,true);
            for(int i=0;i<8;i++){
                var friend=Add(w);Friends(p,friend);w.Die(friend,"遇害",killer);
                var other=Add(w);w.Resent(p,other,Offense.Robbery,w.Tick,p.Site,-1);
            }
            check(Cases(p).Count==8&&p.Ties!.Cases!.Count==14&&w.Challenge(p,innocent,DuelMotive.Blood)==null&&Same(w),
                "八案同凶手不被普通六条恩怨挤掉，不能攻击旁人");
            var fight=w.Challenge(p,killer,DuelMotive.Blood)!;
            var replay=Round(w);var end=BattleClock.Finish(w,fight);replay.Advance(w.Tick-replay.Tick);
            check(end.Fallen==killer.Id&&Cases(p).All(d=>!d.Active)&&p.History.Count(f=>f.Text.Contains("亲手报了"))==8&&
                p.History.Count(f=>f.Type==Deed.Loot&&f.Other==killer.Id)==1&&w.Feuds==1&&Same(w)&&Storage.Hash(replay)==Storage.Hash(w),
                "同案凶手只死亡、交割一次，八桩了结，半途存读续推一致");
        }
        World Remote(int trust=80){
            var w=Fresh();var learner=Add(w,1);var victim=Add(w);var killer=Add(w);var witness=Add(w);
            w.PlanPath(witness,Discipline.Body);w.Promote(witness,true);w.Promote(witness,true);
            learner.PreviouslyMet(victim);w.EditTie(learner,victim,DivineTie.Study);
            learner.Links[witness.Id]=new(){Trust=trust};learner.PreviouslyMet(witness);w.Die(victim,"遇害",killer);
            return w;
        }
        {
            var w=Remote(34);var p=w.Get(1)!;
            check(w.Letters==null&&Known(p)==0&&!p.History.Any(f=>f.Type==Deed.Grief)&&!HasFeud(p,3)&&Same(w),"死讯尚未到达，信任不足不传指认证言");
            var untrusted=w.Get(4)!;
            check(untrusted.History.Count(f=>f.Type==Deed.Counsel&&f.Text.Contains("亲见"))==1&&
                !HasFeud(untrusted,3),"目击与采信独立，真实旁证不能无故自立血仇");
            check(w.Send(untrusted,p.Site,false),"目击者亲身动身来访");
            while(untrusted.Moving)w.Advance(untrusted.Until-w.Tick);
            w.ShareEvidence(p,untrusted);
            check(Known(p)==0,"当面也须可信");
            p.Links[4].Trust=35;w.ShareEvidence(p,untrusted);
            check(Known(p)==1&&Cases(p).Single().Proof!.Route==EvidenceRoute.Told&&Same(w),"后来赢得信任，原目击者仍可面告");
            w=Remote(35);p=w.Get(1)!;var n=w.Letters!.Single();
            check(n.Victim==2&&n.From==4&&n.To==1&&Known(p)==0&&Same(w),"刚达采信门槛，信在途中不可知凶");
            check(Reject(w,c=>c.Letters=[n with{Victim=4}])&&Reject(w,c=>c.Letters=[n with{From=3}]),"错案与凶手伪作目击者拒读");
            var distrust=Round(w);distrust.Get(1)!.Links[4].Trust=0;distrust.Advance(n.Due);
            check(Known(distrust.Get(1)!)==0&&Same(distrust),"送达前失信不再采纳");
            var witness=w.Get(4)!;w.Die(witness,"寿尽");w.Advance(n.Due-1);
            var replay=Round(w);w.Advance(1);replay.Advance(1);
            check(Cases(p).Single().Proof is {Route:EvidenceRoute.Letter,Source:4}&&p.History.Count(f=>f.Type==Deed.Grief)==1&&Known(p)==1&&
                Storage.Hash(w)==Storage.Hash(replay)&&Same(w),"目击者寄信后身故，送达才认凶，情绪不重复结算");
            check(Reject(w,c=>Cases(c.Get(1)!)[0].Proof=new BloodProof(2,LostBond.Friend,4,EvidenceRoute.Letter))&&
                Reject(w,c=>c.Get(1)!.Ties!.Cases!.Add(Cases(c.Get(1)!)[0])),"伪造亲友身份或重复案件拒读");
        }
        {
            var w=Round(Remote());var p=w.Get(1)!;var witness=w.Get(4)!;
            var relay=Add(w,1);Friends(p,relay);
            w.ShareEvidence(p,relay);
            check(Known(p)==0,"未亲见的可信者不能指认");
            long due=w.Letters!.Single().Due;
            w.PlaceAt(witness,p.Site);w.RefreshOffers(witness);w.ShareEvidence(p,witness);w.ShareEvidence(p,witness);
            w.Advance(due);
            check(Known(p)==1&&Cases(p).Single().Proof!.Route==EvidenceRoute.Told&&p.History.Count(f=>f.Type==Deed.Grief)==1&&Same(w),
                "先当面转告，后到的信与重复转告均不二次立案");
            var d=Cases(p)[0];w.HearWarning(relay,p.Id,d,d.Proof!.Victim);
            check(!HasFeud(relay,d.Target)&&relay.History.Any(f=>f.Type==Deed.Counsel)&&Known(relay)==0,
                "求助只得二手示警，不能循环认凶");
            w.Die(w.Get(3)!,"另因身故");w.Reconsider(p);
            check(HasFeud(p,3)&&!p.KnowsDeath(3)&&p.History.All(f=>!f.Text.Contains("亲手报了"))&&Same(w),"仇家另因身故，不能冒记亲手雪恨");
        }
        {
            var w=Fresh();var p=Add(w);var mate=Add(w,0,true);
            p.PreviouslyMet(mate);w.EditTie(p,mate,DivineTie.Pair);w.Die(mate,"遭妖兽所害");
            check(Known(p)==0&&Cases(p).Count==0&&p.History.Any(f=>f.Type==Deed.Bereaved)&&Same(w),"妖兽等无修士凶手的死亡不诬指他人");
            var v=Add(w);var k=Add(w);Friends(p,v);p.Act=Retreat;w.Die(v,"遇害",k);
            check(Known(p)==0&&!HasFeud(p,k.Id),"闭关者不能隔室目击");
        }
        {
            var w=Fresh();var p=Add(w);var mate=Add(w,0,true);var target=Add(w);
            p.PreviouslyMet(mate);w.EditTie(p,mate,DivineTie.Pair);w.Die(mate,"遇害",target);
            float Weight(string nature){
                p.NatureIds=[Array.FindIndex(Natures,n=>n.Name==nature)];
                var f=new MindFrame();w.Observe(p,f);
                if(f.Priority[(int)Revenge]!=f.Priority[(int)Reconcile]||!f.Available(Revenge)||!f.Available(Reconcile))
                    throw new Exception("两种心念必须同级可选");
                return f.Weight[(int)Revenge]/f.Weight[(int)Reconcile];
            }
            var cruel=Weight("残暴");var kind=Weight("仁慈");
            check(cruel>kind,$"同人格换心性，追索与放下权重比 残暴 {cruel:0.00}，仁慈 {kind:0.00}");
            w.Attune(p,Revenge,2);w.Attune(p,Reconcile,1);p.ReconsiderRoad=true;p.Until=1;w.Advance(1);
            check(Cases(p).Single().State==Response.Forgiven&&w.Feuds==0&&Same(w),"自主选择放下后不再寻仇");
        }
        {
            const int cell=32*64+32;
            Region Map(int map)=>Region.Generate(761,map,64,64,pixels:Enumerable.Repeat((byte)1,4096).ToArray());
            var w=new World(761,0,rules,new(rules.Default){["visitors"]=0,["risk"]=0},[Map(0),Map(1)]);
            var victim=w.SpawnAt(0,cell);var enemy=w.SpawnAt(0,cell);var near=w.SpawnAt(0,cell+1);
            var away=w.SpawnAt(0,cell+19);var other=w.SpawnAt(1,cell);
            foreach(var friend in new[]{near,away,other})Friends(victim,friend);
            w.Die(victim,"遇害",enemy);
            check(HasFeud(near,enemy.Id)&&Known(away)==0&&Known(other)==0&&w.Letters==null&&Same(w),
                "山野相邻格可目击，远处及异界同格不可全知");
            var feet=(near.X,near.Y);
            w.ResolveDispute(near,Cases(near).Single(),Revenge);
            check(near.Encounter is {Guided:false,Motive:DuelMotive.Blood}&&feet==(near.X,near.Y)&&Same(w),
                "自主遇见相邻格的仇人，原地开战不传送");
        }
        {
            var w=Fresh();var father=Add(w);var mother=Add(w,0,true);var killer=Add(w);
            father.PreviouslyMet(mother);w.EditTie(father,mother,DivineTie.Pair);w.Advance(1);var child=w.NewChild(father,mother);
            w.Advance(w.I("tutorAge")*Year);
            w.Die(father,"遇害",killer);
            check(child.Child&&Is(child,LostBond.Father)&&w.Challenge(child,killer,DuelMotive.Blood)==null&&Same(w),
                "已启蒙子女可亲见丧父，幼时不得出战");
        }
        {
            var w=Fresh();var p=Add(w,1);var killer=Add(w);var witness=Add(w);
            w.PlanPath(witness,Discipline.Body);w.Promote(witness,true);w.Promote(witness,true);
            p.Links[witness.Id]=new(){Trust=80};p.PreviouslyMet(witness);
            for(int i=0;i<2;i++){
                var v=Add(w);Friends(p,v);w.Die(v,"遇害",killer);
            }
            var letters=w.Letters!;
            check(letters.Length==2&&letters[0].Victim!=letters[1].Victim&&letters[0].Origin==letters[1].Origin&&
                letters[0].Target==letters[1].Target&&Same(w),"同刻同地同凶手的两封信，以不同亡者编号投递");
            w.Advance(letters.Max(t=>t.Due));
            check(Cases(p).Count==2&&Known(p)==2&&Same(w),"多案分别收信，互不覆盖");
            var stranger=Add(w,1);stranger.Links[p.Id]=new(){Trust=80};stranger.PreviouslyMet(p);
            var first=Cases(p)[0];first.Asked=true;Cases(p)[1].Asked=true;
            w.Dispatch(stranger,p,first,NoticeKind.Pledge);
            check(Same(w),"联名回信携带对应案号");
            w.Advance(w.Letters!.Single().Due-w.Tick);
            check(first.Support==stranger.Id&&Cases(p)[1].Support==0&&Same(w),"同凶手多案只给对应血仇登记援手");
        }
        {
            var w=Fresh();var striker=Add(w);var mild=Add(w);w.Wound(mild,striker,.1);
            check(!mild.DisabledByWound&&!mild.SevereWound&&mild.Act==Heal&&!w.HealDisability(mild),"轻伤与永久伤残分离，不能空耗复原丹");
            var found=new Dictionary<LastingInjury,Actor>();
            for(int i=0;i<80&&found.Count<3;i++){
                var p=Add(w);w.Wound(p,striker,1);
                found.TryAdd(p.Disability!.Kind,p);
            }
            check(found.Count==3&&Same(w),"重伤幸存可留下三类永久伤残");
            var channel=found[LastingInjury.Channels];var leg=found[LastingInjury.Leg];var chest=found[LastingInjury.Chest];
            double rate=w.Rate(channel),step=w.DodgeStride(leg),hp=w.Stats(chest).Health;
            check(Math.Abs(w.FightingStats(leg).Damage/w.Stats(leg).Damage-.85)<1e-8&&w.CombatStep(leg)==.76&&
                Math.Abs(w.Stats(striker).Health*.76-hp)<1e-8,"基础伤害、交锋步幅、气血上限的实时折损");
            var copy=Round(w);var wounded=copy.Get(chest.Id)!;long due=wounded.Until;
            check(copy.NeedsRestoration(wounded)&&copy.HealDisability(wounded)&&!copy.HealDisability(wounded)&&
                wounded.Act==Heal&&wounded.SevereWound&&wounded.Until==due&&Same(copy),"复原丹只治旧患一次，不跳过普通疗伤");
            var original=leg.Disability;w.Wound(leg,striker,.99);
            check(leg.Disability==original&&Same(w),"再次重伤不叠加、不重抽部位");
            check(Reject(w,c=>c.Get(chest.Id)!.Disability=chest.Disability! with{Months=61})&&
                Reject(w,c=>c.Get(leg.Id)!.Disability=leg.Disability! with{Kind=(LastingInjury)99}),"篡改调养进度或部位拒读");
            w.Advance(due-w.Tick);
            // Individual care can run a few ticks longer. Never overwrite a pending Heal.
            for(int i=0;i<Month&&found.Values.Any(q=>q.SevereWound);i++)w.Advance(1);
            check(found.Values.All(q=>!q.SevereWound),"各自疗伤结束后再安排调养");
            foreach(var p in found.Values){
                if(p.Moving&&!w.HaltOnRoad(p))throw new Exception("调养前无法就地停步");
                w.Set(p,Rest,3*Year,"原地调养");
            }
            check(found.Values.All(q=>q.Disability is {Months:0}&&!q.SevereWound)&&Same(w),"普通伤愈完毕，保留旧患");
            w.Advance(3*Month);copy=Round(w);w.Advance(3*Month);copy.Advance(3*Month);
            // Compare the same cultivator at the same time and place. Local qi can change.
            var healthy=Round(w);var unhurt=healthy.Get(channel.Id)!;
            healthy.HealDisability(unhurt);
            rate=healthy.Rate(unhurt)*.76;
            check(found.Values.All(q=>q.Disability!.Adapted)&&Storage.Hash(w)==Storage.Hash(copy)&&
                Math.Abs(w.Rate(channel)/rate-.88/.76)<1e-8&&Math.Abs(w.DodgeStride(leg)/step-.88/.76)<1e-8&&
                Math.Abs(w.Stats(chest).Health/hp-.88/.76)<1e-8&&Same(w),"累计静养六个月，三类部位损失减半，读回继续一致");
            check(found.Values.All(w.HealDisability)&&w.Stats(chest).Health==w.Stats(striker).Health&&
                Math.Abs(w.Rate(channel)/rate-1/.76)<1e-8&&w.CombatStep(leg)==1&&Same(w),"服药根治后，修行、气血、步幅与基础伤害恢复");
            w.BeastWound(leg,"");check(!leg.DisabledByWound,"无妖兽来源不触发伤残");
            w.BeastWound(leg,"山豕");
            check(leg.Disability is {Striker:0} injury&&injury.Cause.Contains("山豕")&&Same(w),"妖兽伤残不占用修士编号");
        }
    }
}
