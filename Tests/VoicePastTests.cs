using static WenXian.Sim.Lore;
using static WenXian.Sim.Work;
using V=WenXian.Sim.VoiceTopic;

namespace WenXian.Sim;

// Exercises the production event handlers, with outcomes fixed only here.
// Tests.csproj links Sim sources, so this fixture isn't exported with the game.
public sealed partial class World {
    internal static void CheckVoicePast(Rules rules,Action<bool,string> check,string? catalog){
        CheckNatureVoices(rules,check,catalog);
        World New()=>new(418,0,rules,new(rules.Default){["chance0"]=0,["chance1"]=0,["visitors"]=0,["insight"]=0,["risk"]=0});
        World Reload(World w)=>Storage.Decode(Storage.Encode(w),rules);
        string Said(Actor a)=>a.Voice?.Text??"";
        using var csv=catalog==null?null:new StreamWriter(Path.Combine(Path.GetDirectoryName(catalog)!,"心路实录.csv"),false,new System.Text.UTF8Encoding(true));
        csv?.WriteLine("情境,人格,先天属性,心性,心声");
        void Log(string label,Actor a){
            string line=Said(a);
            if(line.Length is 0 or >48||line.IndexOfAny(['@','#',','])>=0)throw new Exception(label+line);
            csv?.WriteLine($"{label},{Hearts[a.Type]},{a.OriginTrait},{a.Temper.Name},{line}");
        }
        check(VoiceBook.Gates.All(row=>row.Length==16)&&VoiceBook.ResolveGate.All(row=>row.Length==8)&&
            new[]{Again,Closer,Loss,TeachOn,Learned,GratefulResponse,Help,SettledDebt,Resentment,WoundResponse,Trouble,
                Recovery,FamilyCare,Journey,Shelter,EndFight,TrialWon}.All(row=>row.Length==8),
            "all biography lines cover their heart and response indices");
        void Fail(World w,Actor a){a.Xp=w.Need(a);w.Breakthrough(a);}
        var voices=new HashSet<string>();
        foreach(int h in Enumerable.Range(0,16)){
            // Isolate the personality responses. Repeated failures now also form dispositions.
            var z=New();z.Apply(rules,new(z.Config){["natureWeight"]=0});
            var x=z.SpawnOnLand(0,new BirthPlan{Type=h,NatureIds=[Array.FindIndex(Natures,n=>n.Name=="守信")]});

            var attempts=new HashSet<string>();
            for(int i=1;i<=8;i++){
                Fail(z,x);Log("筑基失手"+i,x);
                string wording=new(Said(x).Where(ch=>!"一二两三四五六七八九十".Contains(ch)).ToArray());
                if(!Said(x).Contains("筑基")||!attempts.Add(wording)||PastOf(x).Failures!=i)throw new Exception(Said(x));
            }
            voices.Add(Said(x));z.Config["chance0"]=100;x.Xp=z.Need(x);z.Breakthrough(x);Log("终于筑基",x);
            if(!Said(x).Contains("八")||!Said(x).Contains("筑基")||PastOf(x).Failures!=0)throw new Exception(Said(x));
            Fail(z,x);Log("结丹初败",x);
            if(PastOf(x).Failures!=1||Said(x).Contains("八")||!Said(x).Contains("结丹"))throw new Exception(Said(x));
        }
        check(voices.Count==16,"all 16 personalities after eight losses, recovery and a fresh gate");
        var evolving=New();var determined=evolving.SpawnOnLand(0,new BirthPlan{Type=0,NatureIds=[22]});

        for(int i=0;i<8;i++)Fail(evolving,determined);
        check(HasNature(determined,"执着")&&Said(determined).EndsWith(VoiceBook.ResolveGate[4][5])&&
            determined.History.Any(f=>f.Change?.To==HeartId("执着")&&f.Change.Trace!.Events>=2),
            "at the default weight, perseverance learned from repeated setbacks colors the next failure");
        // An imported meadow lets the scheduled retreat finish without mountain predators.
        const int side=128;
        var meadow=Region.Generate(418,0,side,side,pixels:Enumerable.Repeat((byte)1,side*side).ToArray());
        var live=new World(418,0,rules,new(rules.Default){["chance0"]=0,["chance1"]=0,["visitors"]=0,
            ["insight"]=0,["risk"]=0,["loss"]=0},[meadow]);
        live.SetOffer(PillKey,new(250,0));
        var hero=live.SpawnOnLand(0,new BirthPlan{Type=2,Goal=0,Roots=1});
        hero.Xp=live.Need(hero);
        for(int i=1;i<=8;i++){
            for(int month=0;month<400&&PastOf(hero).Failures<i;month++)live.Advance(Month);
            if(hero.Voice?.Topic!=V.Failed||PastOf(hero).Failures!=i)throw new Exception($"gate {i} was obscured by {hero.Voice}");
            if(i==3){live=Reload(live);hero=live.Get(hero.Id)!;}
        }
        live.Config["chance0"]=100;
        for(int month=0;month<400&&hero.Rank==0;month++)live.Advance(Month);
        check(hero.Rank==1&&hero.Voice?.Topic==V.Victory&&Said(hero).Contains("八")&&
            !hero.History.Any(f=>f.Type==Deed.Malice&&f.Text.Contains("若他们也尝")),
            "eight scheduled retreats, reload after third, no incidental thought eclipses the result");
        var w=New();var p=w.SpawnOnLand();
        Fail(w,p);Fail(w,p);Fail(w,p);
        var copy=Reload(w);var q=copy.Get(p.Id)!;
        check(q.Recalled==null&&PastOf(q).Failures==3&&Storage.Hash(w)==Storage.Hash(copy),"save only current voice, reconstruct counts from facts on demand");
        Fail(w,p);Fail(copy,q);
        check(p.Voice==q.Voice&&Said(q).Contains("四")&&Storage.Hash(w)==Storage.Hash(copy),"same fourth failure after loading");
        copy.Promote(q,true);Log("连败后点化",q);
        check(Said(q).Contains("四")&&Said(q).Contains("点化")&&PastOf(q).Failures==0,"heavenly gift has its own resolution");
        p.Bag.Pills=w.PillCount(p);
        check(w.BuyPills(p),"try pills after failure");
        w.Breakthrough(p);Log("连败后服丹",p);
        check(Said(p).Contains("四")&&Said(p).Contains("丹")&&PastOf(p).Failures==0,"pill breakthrough remembers failures without taking credit for a natural breakthrough");
        w=New();p=w.SpawnOnLand();
        w.FactOf(p,Deed.Fail,"闭关中止",tag:FactTag.Interrupted);
        w.FactOf(p,Deed.Devil,"入魔");w.FactOf(p,Deed.Fail,"旧卷中断");
        Fail(w,p);
        check(PastOf(p).Failures==1,"interruptions are not attempts, even in an earlier untagged record at the same tick");
        w=New();var teacher=w.SpawnOnLand();p=w.SpawnOnLand();var pupil=w.SpawnOnLand();
        w.SeedHistoricalArt(teacher);
        check(w.Apprentice(teacher,p,true)&&w.BeginLesson(teacher,p,0),"learn an actual art from the teacher");
        w.CompleteLesson(teacher);w.Die(teacher,"寿元已尽");Log("师父故去",p);
        check(Said(p).Contains(w.Laws[0].Name)&&Said(p).Contains("师父"),"bereavement recalls a lesson actually received");
        w=Reload(w);p=w.Get(p.Id)!;pupil=w.Get(pupil.Id)!;
        check(w.Apprentice(p,pupil,true)&&Said(p).Contains("先师"),"a former pupil remembers the late teacher on taking a disciple");
        Log("自己收徒",p);
        check(w.BeginLesson(p,pupil,0),"teach the same art to the next generation");
        w.CompleteLesson(p);Log("隔代传法",p);
        check(Said(p).Contains(w.Laws[0].Name)&&Said(p).Contains(pupil.Name)&&Said(p).Contains("师父"),"transmission matches by art id across save and load");
        w.SeedHistoricalArt(p);check(w.BeginLesson(p,pupil,1),"now teach a distinct self-authored art");
        w.CompleteLesson(p);Log("再授一法",p);
        check(!Said(p).Contains(w.Laws[0].Name)&&Said(p).Contains("第二门"),"a different method is never attributed to the old teacher");
        w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();var c=w.SpawnOnLand();
        void Rescue(Actor healer,Actor patient){
            healer.Act=Rest;patient.Act=Heal;patient.Mind.Tended=false;patient.Until=w.Tick+4*Month;
            w.Tend(healer,patient);
        }
        Rescue(b,a);Log("初次获救",a);
        Rescue(b,a);Log("同一人再救",a);
        check(Said(a).Contains("第二回")&&Said(a).Contains(b.Name),"repeat aid from the same person");
        Rescue(c,a);Log("换人救治",a);
        check(Said(a).Contains(c.Name)&&!Said(a).Contains("第二回")&&!Said(a).Contains(b.Name),"no borrowing another person's history");
        Rescue(a,b);Log("反过来相救",a);
        check(Said(a).Contains(b.Name)&&Said(a).Contains("救")&&Said(b).Contains("反了过来"),"both sides remember a reversal of roles");
        w.Resent(a,b,Offense.Robbery,w.Tick,0,-1);Log("恩人反目",a);
        check(Said(a).Contains(b.Name)&&Said(a).Contains("救命之恩"),"gratitude and resentment can point to the same person");
        w=New();p=w.SpawnOnLand();var rival=w.SpawnOnLand();
        w.Resent(p,rival,Offense.Assault,0,0,-1);
        w.Close(p,p.Ties!.Cases![0],Response.Forgiven,"不再追究");
        w.Tick++;w.Resent(p,rival,Offense.Assault,w.Tick,0,-1);Log("宽恕后再受袭",p);
        check(Said(p).Contains("放过一回"),"another injury after forgiving the same person");
        w.FactOf(p,Deed.Injured,"秘境负伤",tag:FactTag.TrialHurt);
        w.FactOf(p,Deed.Expedition,"主动撤出",tag:FactTag.TrialLeft);
        w.FactOf(p,Deed.Expedition,"三关尽过",tag:FactTag.TrialWon);
        w.React(p,w.TrialThought(p,"试炼塔",TrialResult.Finished)!);Log("秘境终成",p);
        check(Said(p).Contains("两次")&&PastOf(p).TrialMisses==0,"successful trial closes only the trial streak");
        w.FactOf(p,Deed.Devil,"初次入魔");w.FactOf(p,Deed.Clean,"脱离魔道");w.FactOf(p,Deed.Relapse,"旧患复发");
        w.TurningPoint(p,V.Devil);Log("心魔复发",p);
        check(Said(p).Contains("第二回"),"a relapse has its own count");
        var before=Storage.Hash(w);p.Recalled=null;var line=w.VoiceLine(p,V.Haunted,"");
        check(line.Contains("第二回")&&before==Storage.Hash(w),"rebuilding the index changes neither the RNG nor the save");
    }
}
