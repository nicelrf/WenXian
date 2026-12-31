using static WenXian.Sim.Work;
using static WenXian.Sim.Lore;
namespace WenXian.Sim;

public sealed partial class World {
    internal static void CheckDisposition(Rules rules,Action<bool,string> check,string output){
        CheckHeartAxes(rules,check,output);
        CheckLifeExperiences(rules,check,output);
        CheckDispositionField(rules,check);
        CheckHeartChanges(rules,check);
        CheckReversal(rules,check,output);
        CheckAppealChoices(rules,check,output);
        CheckHeartCohort(rules,check,output);
    }

    static void CheckAppealChoices(Rules rules,Action<bool,string> check,string output){
        var ground=Region.Generate(925,0,64,64,pixels:Enumerable.Repeat((byte)Ground.Grass,64*64).ToArray());
        World Start(int seed){
            var w=new World(seed,0,rules,new(rules.Default){["visitors"]=0,["shopChance"]=0,["risk"]=0,["insight"]=0},[ground]);
            var a=w.SpawnOnLand(0,new BirthPlan{Name="沈照川",Type=2,Goal=0,NatureIds=[18],Roots=1});
            a.Xp=.89*w.Need(a);a.Until=Year;
            foreach(string name in new[]{"许渡","顾望舒","陆知微","叶清秋","苏远山","林秋白"}){
                var b=w.SpawnOnLand(0,new BirthPlan{Name=name});b.Until=2*Year;
                b.Friend=a.Id;b.Links[a.Id]=new(){Trust=60};a.Links[b.Id]=new();b.PreviouslyMet(a);
            }
            return w;
        }
        static void Call(World w,int id){
            var b=w.Get(id)!;var a=w.Get(1)!;
            // Meet on foot before each plea, including after an optional trip between treatments.
            if(a.Moving&&!w.HaltOnRoad(a)||b.Moving&&!w.HaltOnRoad(b))throw new Exception("cannot meet for local appeal");
            w.PlaceAt(a,a.Site);w.PlaceAt(b,a.Site);w.Groups();
            w.Set(b,Heal,6*Month,"行路负伤，等待救护");
            w.FactOf(b,Deed.Injured,"行路负伤，暂歇养伤");
            w.Forced(b,Heal);w.NotifyWound(b);
            if(b.Mind.Rescuer!=a.Id||!w.InConversation(a,b))throw new Exception("no local appeal");
        }
        World Load(byte[] bytes)=>Storage.Decode(bytes,rules);
        World first=null!;byte[] halfway=[];
        for(int seed=1;seed<=1024;seed++){
            first=Start(seed);Call(first,2);first.Advance(1);
            var actor=first.Get(1)!;
            if(actor.Act!=Meditate)continue;
            halfway=Storage.Encode(first);
            first.Advance(Month-1);Call(first,3);first.Advance(1);
            if(actor.Act!=Meditate||HasNature(actor,"薄情"))continue;
            first.Advance(Month-1);Call(first,6);first.Advance(1);
            if(HasNature(actor,"薄情"))break;
        }
        var a=first.Get(1)!;var twin=Load(halfway);
        check(HasNature(twin.Get(1)!,"重情")&&Mark(twin.Get(1)!,19)?.Points==1,"one refusal only leaves evidence");
        twin.Advance(Month-1);Call(twin,3);twin.Advance(1);
        check(twin.Get(1)!.Temper.Name=="重情"&&Mark(twin.Get(1)!,19)?.Trace is {Events:2} t&&t.Total<t.Need,
            "two refusals leave visible evidence below this person's threshold");
        File.WriteAllBytes(Path.Combine(output,"pending.wxs"),Storage.Encode(twin));
        twin.Advance(Month-1);Call(twin,6);twin.Advance(1);
        check(a.Temper.Name=="薄情"&&a.History.Count(h=>h.Type==Deed.TurnedAway)==3&&
            a.History.Single(h=>h.Change is {From:18,To:19}) is {Other:6,Tick:2*Month+1,Change.Trace.Moments:var steps}&&
            steps is [{Tick:1},{Tick:Month+1},{Tick:2*Month+1}]&&
            steps[0].Cause.Contains("许渡")&&steps[1].Cause.Contains("顾望舒")&&steps[2].Cause.Contains("苏远山")&&
            a.Mind.Recent[0].Profile(a).Name=="重情"&&first.NatureSource(a,19).Contains("苏远山")&&Storage.Hash(first)==Storage.Hash(twin),
            $"third actual refusal changes the heart on its own date (world {first.Seed}), identical after reload");
        var independent=Start(first.Seed);var initial=independent.Get(1)!;
        independent.Advance(3*Month);
        bool Stable(Actor x)=>x.Type==initial.Type&&x.Values.SequenceEqual(initial.Values)&&
            x.Origin==initial.Origin;
        check(initial.Temper.Name=="重情"&&initial.Impressions==null&&Stable(a),"no plea leaves the heart alone, base personality and origin stable");
        first.Advance(Month-1);Call(first,4);
        var before=Storage.Encode(first);string hash=Storage.Hash(first);var preview=new MindFrame();
        for(int i=0;i<40;i++)first.Observe(a,preview);
        check(Storage.Hash(first)==hash&&preview.Profile(a).Name=="薄情","forty previews do not add evidence or consume draws");
        // Normalize the XP gained during the three prior meditation sessions.
        initial.Xp=a.Xp;Call(independent,4);
        var neutral=new MindFrame();independent.Observe(initial,neutral);
        check(first.Tick==independent.Tick&&initial.Site==a.Site&&initial.Rank==a.Rank&&initial.Xp==a.Xp&&
            initial.Goal==a.Goal&&initial.Affinity(4)==a.Affinity(4)&&neutral.Patient==4&&preview.Patient==4&&
            neutral.Available(Aid)&&neutral.Available(Meditate)&&neutral.Personality.SequenceEqual(preview.Personality)&&
            preview.Preference(Aid,a)==Mix(preview.Personality[(int)Aid],Natures[19].Score(Aid),40)&&
            neutral.Preference(Aid,initial)==Mix(neutral.Personality[(int)Aid],Natures[18].Score(Aid),40)&&
            neutral.Preference(Aid,initial)>preview.Preference(Aid,a),"same request, same MBTI, different 40-percent contribution");
        var plain=Storage.Encode(independent);
        check(neutral.Probability(Aid)>preview.Probability(Aid),"a warmer disposition increases the probability of helping");
        var disabled=Load(before);var control=Load(plain);
        foreach(var w in new[]{disabled,control})w.Apply(rules,new(w.Config){["natureWeight"]=0});
        var off=new MindFrame();var offControl=new MindFrame();
        disabled.Observe(disabled.Get(1)!,off);control.Observe(control.Get(1)!,offControl);
        check(off.Weight[(int)Aid]==offControl.Weight[(int)Aid]&&off.Weight[(int)Meditate]==offControl.Weight[(int)Meditate]&&
            off.Probability(Aid)==offControl.Probability(Aid),"no separate heart multiplier at zero percent");
        var offBytes=Storage.Encode(disabled);var controlBytes=Storage.Encode(control);
        using var log=new StreamWriter(Path.Combine(output,"同人求救对照.csv"),false,new System.Text.UTF8Encoding(true));
        log.WriteLine("世界种子,试验,抽签,人格,无经历心性,拒救后心性,原偏好,新偏好,原救护率%,新救护率%,无经历,拒救后,零占比原组,零占比变化组");
        int baseline=0,cold=0,flips=0;bool saved=false;
        const int n=512;
        for(int i=1;i<=n;i++){
            var left=Load(plain);var right=Load(before);var muted=Load(offBytes);var original=Load(controlBytes);
            left.State=right.State=muted.State=original.State=1UL+IdentityRoll(first.Seed,i,83);
            left.Advance(1);right.Advance(1);muted.Advance(1);original.Advance(1);
            var l=left.Get(1)!.Mind.Recent[0];var r=right.Get(1)!.Mind.Recent[0];
            var m=muted.Get(1)!.Mind.Recent[0];var o=original.Get(1)!.Mind.Recent[0];
            bool Real(World scene,MindFrame f){
                var hero=scene.Get(1)!;var hurt=scene.Get(4)!;
                return Stable(hero)&&f.Rolled&&f.Patient==4&&f.Choice==hero.Act&&
                    (f.Choice==Aid?hurt.Mind.Tended&&hurt.Until<9*Month&&hero.History.Any(h=>h.Tag==FactTag.Tended&&h.Other==4):
                    f.Choice==Meditate&&!hurt.Mind.Tended&&hurt.Until==9*Month&&hero.History.Any(h=>h.Type==Deed.TurnedAway&&h.Other==4));
            }
            if(!Real(left,l)||!Real(right,r)||!Real(muted,m)||!Real(original,o)||l.Draw!=r.Draw||r.Draw!=m.Draw||m.Draw!=o.Draw||
                o.Choice!=m.Choice||o.Probability(Aid)!=m.Probability(Aid)||l.Preference(Aid,a)<=r.Preference(Aid,a)||
                l.Profile(a).Name!="重情"||r.Profile(a).Name!="薄情")throw new Exception($"unmatched appeal {i}");
            if(l.Choice==Aid)baseline++;
            if(r.Choice==Aid)cold++;
            log.WriteLine(FormattableString.Invariant($"{first.Seed},{i},{l.Draw},{Types[a.Type]},重情,薄情,{l.Preference(Aid,a):F2},{r.Preference(Aid,a):F2},{100*l.Probability(Aid):F2},{100*r.Probability(Aid):F2},{Actions[(int)l.Choice]},{Actions[(int)r.Choice]},{Actions[(int)o.Choice]},{Actions[(int)m.Choice]}"));
            if(l.Choice==r.Choice)continue;
            flips++;
            if(saved)continue;
            saved=true;
            File.WriteAllBytes(Path.Combine(output,"before.wxs"),Storage.Encode(left));
            File.WriteAllBytes(Path.Combine(output,"after.wxs"),Storage.Encode(right));
            var again=Load(Storage.Encode(right));
            check(again.Get(1)!.Mind.Recent[1].Profile(a).Name=="重情"&&again.Get(1)!.Mind.Recent[0].Profile(a).Name=="薄情"&&
                right.Get(1)!.Voice!.Text.Contains("从前也推辞过"),"new refusal reflects earlier refusals, old heart preserved");
            right.Advance(Year);again.Advance(Year);
            check(Storage.Hash(right)==Storage.Hash(again),"same world another year after the decision");
        }
        check(flips>0&&baseline-cold==flips,$"matched aid decisions: {baseline}/{n} -> {cold}/{n}, {flips} changes, probabilities {neutral.Probability(Aid):P2} -> {preview.Probability(Aid):P2}");
        World helped=null!;
        for(int i=1;i<=300;i++){
            helped=Load(before);helped.State=1UL+IdentityRoll(1,i,45);helped.Advance(1);
            if(helped.Get(4)!.Mind.Tended)break;
        }
        var healer=helped.Get(1)!;
        check(healer.Temper.Name=="薄情"&&Mark(healer,18)?.Points==1,"first real treatment starts reversing the change");
        helped.Advance(4*Month);Call(helped,5);var repeat=Storage.Encode(helped);
        for(int i=1;i<=300;i++){
            helped=Load(repeat);helped.State=1UL+IdentityRoll(2,i,45);helped.Advance(1);
            if(helped.Get(5)!.Mind.Tended)break;
        }
        var second=helped.Get(5)!;healer=helped.Get(1)!;
        check(second.Mind.Tended&&healer.Temper.Name=="薄情"&&Mark(healer,18)?.Events==2,
            "second actual treatment is still below the threshold");
        helped.Advance(4*Month);Call(helped,7);repeat=Storage.Encode(helped);
        for(int i=1;i<=300;i++){
            helped=Load(repeat);helped.State=1UL+IdentityRoll(3,i,45);helped.Advance(1);
            if(helped.Get(7)!.Mind.Tended)break;
        }
        healer=helped.Get(1)!;
        check(helped.Get(7)!.Mind.Tended&&healer.Temper.Name=="重情"&&Stable(healer)&&
            healer.History.Last(h=>h.Type==Deed.Tempered).Change is {From:19,To:18}&&
            healer.Mind.Recent[0] is {Choice:Aid,Rolled:true} last&&last.Profile(healer).Name=="薄情",
            "third treatment restores loyalty, keeps actual past choice and personality");
        File.WriteAllBytes(Path.Combine(output,"softened.wxs"),Storage.Encode(helped));
    }
    static void CheckReversal(Rules rules,Action<bool,string> check,string output){
        World w=null!;
        for(int seed=1;seed<=100;seed++){
            w=new(seed,0,rules,new(rules.Default){["visitors"]=0,["shopChance"]=0,["risk"]=0,["insight"]=0});
            var maker=w.SpawnOnLand();for(int i=0;i<4;i++)w.SeedHistoricalArt(maker);
            w.Die(maker,"寿尽");
            var owner=w.SpawnOnLand(0,new BirthPlan{Name="顾长宁",Type=1,Goal=0,NatureIds=[4]});
            foreach(var name in new[]{"林遥","沈清","黎秋","谢云舟"}){
                var guest=w.SpawnOnLand(0,new BirthPlan{Name=name,Type=1,Goal=1,NatureIds=[15]});
                owner.Links[guest.Id]=new(){Like=60,Trust=60};guest.Links[owner.Id]=new(){Like=60,Trust=60};
                guest.Until=3*Year;
            }
            w.Attune(owner,Hoard,1);w.Divide(owner,w.Get(3)!,w.Laws[0],Terms.Together,true);
            if(owner.Ties?.Secrets?.Count==1)break;
        }
        var a=w.Get(2)!;var other=w.Get(3)!;
        check(a.Temper.Name=="吝啬"&&other.Temper.Name=="坦荡"&&other.Ties?.Cases==null,
            "concealment changes the taker, not the uninformed companion");
        a.Until=3*Year;w.Advance(Month);
        w.Reveal(a,other,"当面认出旧卷",0);
        check(other.Temper.Name=="深沉"&&other.History.Single(h=>h.Type==Deed.Tempered).Tick==Month,
            "change dates from discovery, not the concealed act");
        void ShareWith(World scene,int index){
            var who=scene.Get(2)!;
            who.Until=3*Year;scene.Advance(5*Month);
            scene.Attune(who,Hoard,0);scene.Attune(who,Share,index==3?0:1);
            scene.Divide(who,scene.Get(index+3)!,scene.Laws[index],Terms.Unspecified,true);
        }
        ShareWith(w,1);
        var copy=Storage.Decode(Storage.Encode(w),rules);
        check(a.Temper.Name=="吝啬"&&Mark(a,4)?.Points==1&&w.Get(4)!.Arts.Contains(1),
            "first actual gift is learned but does not overturn a disposition by itself");
        ShareWith(w,2);ShareWith(copy,2);
        check(a.Temper.Name=="慷慨"&&w.Get(5)!.Arts.Contains(2)&&
            a.History.Any(h=>h.Change is {From:5,To:4}&&h.Other==5&&h.Tick==w.Tick)&&
            Storage.Hash(copy)==Storage.Hash(w),"the second actual gift restores generosity across reload");
        ShareWith(w,3);ShareWith(copy,3);
        var recent=a.Mind.Recent;
        check(recent[0].Rolled&&recent[0].Profile(a).Name=="慷慨"&&recent[1].Profile(a).Name=="吝啬"&&
            recent[0].Preference(Share,a)>recent[1].Preference(Share,a)&&Storage.Hash(copy)==Storage.Hash(w),
            "next free choice uses generosity, earlier decision still shows stinginess");
        File.WriteAllBytes(Path.Combine(output,"reversal.wxs"),Storage.Encode(w));
    }

    static void CheckHeartCohort(Rules rules,Action<bool,string> check,string output){
        var w=new World(418,120,rules,maps:[Region.Generate(418,0,128,128)]);
        var initial=w.People.ToDictionary(p=>p.Id,p=>(p.Type,p.NatureIds,Axes:p.Values.ToArray(),p.Origin));
        w.Advance(20*Year);var copy=Storage.Decode(Storage.Encode(w),rules);w.Advance(Year);copy.Advance(Year);
        var original=w.People.Where(p=>initial.ContainsKey(p.Id)).ToList();
        check(original.Count>0&&original.All(p=>{
            var birth=initial[p.Id];
            return p.Type==birth.Type&&p.Values.SequenceEqual(birth.Axes)&&p.Origin==birth.Origin;
        }),$"seed 418 wild map, {original.Count} surviving original personalities, axes and origins stable across 21 years");
        int changes=0;
        using var log=new StreamWriter(Path.Combine(output,"山野心性记录.csv"),false,new System.Text.UTF8Encoding(true));
        log.WriteLine("人物编号,姓名,人格,当前心性,年份,月份,当事人编号,生平");
        foreach(var person in w.People){
            var keys=person.NatureIds.ToList();
            foreach(var h in person.History.Where(h=>h.Type==Deed.Tempered).Reverse()){
                if(h.Change is not {} m||m.Cause.Length==0||h.Tick<person.Start||h.Tick>w.Tick||
                    m.To is {} t&&!keys.Remove(t))throw new Exception("missing cause or invalid transition");
                if(m.From is {} lost)keys.Add(lost);
                changes++;
                log.WriteLine($"{person.Id},{person.Name},{Types[person.Type]},{person.Temper.Name},{1+h.Tick/Year},{1+h.Tick/Month%12},{h.Other},\"{h.Text}\"");
            }
            if(NatureError(person.NatureIds,false)!=""||initial.TryGetValue(person.Id,out var before)&&
                !keys.Order().SequenceEqual(before.NatureIds))throw new Exception("history and current dispositions disagree");
        }
        check(Storage.Hash(w)==Storage.Hash(copy),
            $"all {changes} changes for {w.People.Count} living actors replay from biographies, identical year 21 after reload");
    }

    static void CheckHeartChanges(Rules rules,Action<bool,string> check){
        var w=new World(418,0,rules,new(rules.Default){["insight"]=0,["risk"]=0,["visitors"]=0,
            // Isolate conflict resolution and expiry with uniform sensitivity and thresholds.
            ["heartFeeling"]=0,["heartResolve"]=0});
        var a=w.SpawnOnLand(0,new BirthPlan{NatureIds=[15,4,18]});var b=w.SpawnOnLand();
        var innate=a.Origin;var axes=a.Values.ToArray();int type=a.Type;
        w.Resent(a,b,Offense.Absence,0,0,-1);
        w.Resent(a,b,Offense.Absence,0,0,-1);
        w.Decline(a,b,"拜访");w.Decline(a,b,"同行");
        check(a.Origin==innate&&Mark(a,13)?.Points==1&&Mark(a,19)==null,
            "same offence once, refusing a visit or an expedition is not turning down a rescue");
        w.Tick=Year*w.I("heartYears")+1;w.Shape(a,Experience.Bond,"深沉","又一次得知失约",1,b.Id);
        check(!HasNature(a,"深沉"),"unrelated time passing does not promote old evidence");
        var rng=w.State;
        w.Shape(a,Experience.Interest,"吝啬","拒分遗法",1,b.Id);
        var copy=Storage.Decode(Storage.Encode(w),rules);
        check(HasNature(a,"慷慨")&&Mark(copy.Get(a.Id)!,5)?.Points==1,"one contrary event does not flip a disposition");
        foreach(var scene in new[]{w,copy})scene.Shape(scene.Get(a.Id)!,Experience.Interest,"吝啬","再次拒分遗法",1,b.Id);
        check(a.NatureKeys.SequenceEqual([5,15,18])&&a.History[^1].Change is {From:4,To:5}&&Storage.Hash(w)==Storage.Hash(copy),
            "two contrary acts replace the conflicting disposition even at capacity");
        w.Tick++;w.Shape(a,Experience.Interest,"吝啬","拒分遗法",1,b.Id);
        w.Shape(a,Experience.Discovery,"执着","冲关受挫后终破境",2);
        check(!HasNature(a,"执着"),"an isolated event cannot erase an unrelated disposition at capacity");
        w.Shape(a,Experience.Discovery,"执着","再次屡败后破境",2);
        check(a.Origin==innate&&a.NatureKeys.SequenceEqual([5,18,40])&&w.State==rng&&a.Type==type&&a.Values.SequenceEqual(axes),
            "sustained experience replaces the least recently reinforced entry without RNG");
        var broken=Storage.Decode(Storage.Encode(w),rules);
        broken.Get(a.Id)!.Impressions![0].Since=w.Tick+1;
        bool rejected=false;try{Storage.Decode(Storage.Encode(broken),rules);}catch(InvalidDataException){rejected=true;}
        check(rejected,"reject an impression from the future");
        var many=w.SpawnOnLand(0,new BirthPlan{NatureIds=[1,3,39]});
        w.Shape(many,Experience.Interest,"贪婪","为夺财背弃同伴",2,b.Id);
        check(many.Temper.Name=="贪婪"&&many.History.Count(h=>h.Change!=null)==3,"remove every contradiction, never end up empty");
        var cancelling=w.SpawnOnLand(0,new BirthPlan{NatureIds=[18]});
        w.Shape(cancelling,Experience.Bond,"薄情","第一次拒救");w.Shape(cancelling,Experience.Bond,"重情","救助故友");w.Shape(cancelling,Experience.Bond,"薄情","再度拒救");
        check(cancelling.Temper.Name=="重情"&&Mark(cancelling,19)?.Points==1,"opposite experience breaks an incomplete streak");
        int cases=0;
        foreach(var (left,right) in oppositeNatures)foreach(var (from,to) in new[]{(left,right),(right,left)}){
            var p=w.SpawnOnLand(0,new BirthPlan{NatureIds=[HeartId(from)]});
            w.Shape(p,Experience.Conviction,to,"互斥规则验证",2);
            if(p.Temper.Name!=to||p.Origin!=Origin.Heaven||p.History[^1].Change?.From!=HeartId(from))throw new Exception(from+" → "+to);
            cases++;
        }
        check(cases==72,"all 36 conflict pairs tested in both directions across the 42-entry table");
    }
}

