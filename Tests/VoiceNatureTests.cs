using V=WenXian.Sim.VoiceTopic;

namespace WenXian.Sim;

public sealed partial class World {
    static void CheckNatureVoices(Rules rules,Action<bool,string> check,string? catalog){
        using var csv=catalog==null?null:new StreamWriter(Path.Combine(Path.GetDirectoryName(catalog)!,"同一场救护与四十二心性.csv"),false,new System.Text.UTF8Encoding(true));
        csv?.WriteLine("种子,人格,心性,心性占比,入世心声,救护心声");
        // Same ID, date, MBTI, goal, patient and situation.
        // The ordinary 40% setting reaches every first wish at this seed.
        int NatureOf(string name)=>Array.FindIndex(Natures,n=>n.Name==name);
        (World,Actor) Start(params int[] ids){
            var w=new World(457,0,rules);
            return (w,w.SpawnOnLand(0,new BirthPlan{Type=8,Goal=0,Roots=1,NatureIds=ids}));
        }
        var first=new HashSet<string>();
        var saving=new HashSet<string>();
        void Compare(params int[] ids){
            var (w,a)=Start(ids);
            string entry=a.Voice!.Text;
            var b=w.SpawnOnLand(0,new BirthPlan{Name="沈青"});
            b.Act=Work.Heal;b.Until=4*Month;
            w.Tend(a,b);
            string aid=a.Voice!.Text;
            string name=a.Temper.Name;
            string? wish=ids.Length==1?FirstWish(name):MixedWish(name,V.Entry);
            string? care=ids.Length==1?HelpingWish(name):MixedWish(name,V.Helping);
            if(a.Voice.Topic!=V.Helping||!b.Mind.Tended||!aid.Contains(b.Name)||
               wish==null||care==null||!entry.EndsWith(wish)||!aid.EndsWith(care)||
               entry.Length>48||aid.Length>48||!first.Add(entry)||!saving.Add(aid))
                throw new Exception($"{name}  {entry} / {aid}");
            csv?.WriteLine($"{w.Seed},{Lore.Types[a.Type]},{name},{w.NatureWeight}%,{entry},{aid}");
        }
        for(int i=0;i<Natures.Length;i++)Compare(i);
        check(first.Count==42&&saving.Count==42,"all 42 natures can express different reactions to the same first aid without changing what happened");
        foreach(string combination in new[]{"邪恶、重情","深沉、忠义","善良、自私","霸道、公正","好胜、深沉、善良","虚伪、势利","邪恶、贪婪、霸道"})
            Compare(combination.Split('、').Select(NatureOf).ToArray());
        check(first.Count==49&&saving.Count==49,"seven mixed outlooks combine their motives, including custom selection in a different order");

        var (one,kindhearted)=Start(NatureOf("善良"));
        var (three,mixed)=Start(NatureOf("善良"),NatureOf("深沉"),NatureOf("独立"));
        var (allies,devoted)=Start(NatureOf("无私"),NatureOf("善良"),NatureOf("仁慈"));
        var (divided,torn)=Start(NatureOf("善良"),NatureOf("自私"));
        var words=new HashSet<string>();
        bool sameGate=true,undiluted=true;
        int simpleCount=0,strongCount=0,dividedCount=0;
        for(int i=0;i<1024;i++){
            one.Tick=three.Tick=allies.Tick=divided.Tick=i*Month;
            string? simple=one.NaturalEnding(kindhearted,V.Entry),combined=three.NaturalEnding(mixed,V.Entry);
            sameGate&=(simple!=null)==(combined!=null);
            if(combined!=null)words.Add(combined);
            string? care=one.NaturalEnding(kindhearted,V.Helping);
            undiluted&=care==three.NaturalEnding(mixed,V.Helping);
            if(care!=null)simpleCount++;
            if(allies.NaturalEnding(devoted,V.Helping)==FirmWish(V.Helping,true))strongCount++;
            if(divided.NaturalEnding(torn,V.Helping)!=null)dividedCount++;
        }
        check(sameGate&&words.Count==3&&mixed.NatureIds.All(id=>words.Contains(FirstWish(Natures[id].Name)!)),
            "all three outlooks can color an open-ended wish without multiplying their total weight");
        check(undiluted&&strongCount>simpleCount&&simpleCount>dividedCount,
            $"same 1024 dates at 40%, aid motives expressed: aligned {strongCount}, kind alone or with two unrelated natures {simpleCount}, ambivalent {dividedCount}");

        using var cases=catalog==null?null:new StreamWriter(Path.Combine(Path.GetDirectoryName(catalog)!,"同向心性与情境心声.csv"),false,new System.Text.UTF8Encoding(true));
        cases?.WriteLine("情境,人格,心性,合计权重,当次心性分,实际心声");
        var motives=new HashSet<string>();
        foreach(bool generous in new[]{true,false})for(int type=0;type<Lore.Types.Length;type++){
            int[] ids=generous?devoted.NatureIds:[NatureOf("贪婪"),NatureOf("邪恶"),NatureOf("自私")];
            var w=new World(457,0,rules);
            var a=w.SpawnOnLand(0,new BirthPlan{Type=type,Goal=0,Roots=1,NatureIds=ids});
            var b=w.SpawnOnLand(0,new BirthPlan{Name="上官清风明月无双"});
            b.Act=Work.Heal;b.Until=4*Month;
            w.Tend(a,b);
            string line=a.Voice!.Text;
            if(!b.Mind.Tended||a.Voice.Topic!=V.Helping||!line.Contains(b.Name)||line.Length>48||
               !line.EndsWith(FirmWish(V.Helping,generous)!)||!motives.Add(line))
                throw new Exception($"{Lore.Types[type]} {a.Temper.Name} {line}");
            cases?.WriteLine($"实际救护,{Lore.Types[type]},{a.Temper.Name},{w.NatureWeight}%,{a.Temper.Score(Work.Aid):0.##},{line}");
        }
        check(motives.Count==32,"16 MBTI perspectives describe the same rescue with either set of motives, even for an eight-character name");

        var divisions=new HashSet<(Terms,Work)>();
        foreach(var terms in new[]{Terms.Together,Terms.Separate,Terms.Unspecified})
        foreach(var outcome in new[]{Work.Share,Work.Hoard}){
            var (w,a)=Start(NatureOf("守信"));
            var b=w.SpawnOnLand();var maker=w.SpawnOnLand();w.SeedHistoricalArt(maker);w.Die(maker,"寿尽");
            var atDecision=a.Temper;
            a.Links[b.Id]=new(){Like=80,Trust=80};b.Links[a.Id]=new(){Like=80,Trust=80};
            w.Attune(a,outcome==Work.Share?Work.Hoard:Work.Share,2);
            w.Divide(a,b,w.Laws[0],terms,false);
            var frame=a.Mind.Recent[0];
            string line=a.Voice!.Text;
            bool vowed=terms==Terms.Together;
            if(frame.Choice!=outcome||frame.DivisionTerms!=terms||line.Contains("同享")!=vowed||
               line.Contains("食言")!=(vowed&&outcome==Work.Hoard)||w.Laws[0].Holders!=(outcome==Work.Share?2:1))
                throw new Exception($"{terms} {outcome} {line}");
            divisions.Add((frame.DivisionTerms,frame.Choice));
            cases?.WriteLine($"{Agreement(terms)}·{Lore.Actions[(int)outcome]},{Lore.Types[a.Type]},{atDecision.Name},{w.NatureWeight}%,{frame.NaturePoints(outcome,atDecision):0.##},{line}");
            w.Tick++;
            if(w.NaturalEnding(a,a.Voice.Topic)?.Contains("同享")==true)throw new Exception("stale promise");
        }
        check(divisions.Count==6,"six real division outcomes distinguish honoring and breaking a promise from separate or unspecified terms");

        var (trial,person)=Start(NatureOf("无私"));
        var (other,selfish)=Start(NatureOf("自私"));
        int ThoughtsOfPeople(World w,Actor a){
            int count=0;
            for(uint i=0;i<4096;i++)if(w.FirstReflection(a,(i/4)*256+i%4)==0)count++;
            return count;
        }
        int kind=ThoughtsOfPeople(trial,person),self=ThoughtsOfPeople(other,selfish);
        check(kind>self,"quiet thoughts of other people are more prominent for the selfless");
        trial.Apply(rules,new(trial.Config){["natureWeight"]=0});
        other.Apply(rules,new(other.Config){["natureWeight"]=0});
        bool original=true;
        for(uint i=0;i<4096;i++)original&=trial.FirstReflection(person,i)==i%4;
        string firstLine=other.VoiceLine(selfish,V.Helping,"沈青");
        check(original&&trial.VoiceLine(person,V.Helping,"沈青")==firstLine&&trial.NaturalEnding(person,V.Helping)==null,
            "zero nature weight restores the old topic order, focus and wording");
        trial.Apply(rules,new(trial.Config){["natureWeight"]=100});
        var patient=trial.SpawnOnLand();
        trial.FactOf(person,Deed.Aid,"蒙人相救",patient.Id,tag:FactTag.Saved);
        var before=Storage.Hash(trial);
        var memory=trial.VoiceLine(person,V.Helping,patient.Name,patient.Id);
        check(memory.Contains(patient.Name)&&memory.Contains("救过我")&&Storage.Hash(trial)==before,
            "even full nature weight preserves a real reversal of roles without mutating the save or RNG");
    }
}
