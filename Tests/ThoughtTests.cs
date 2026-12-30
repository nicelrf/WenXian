using WenXian.Sim;
using static WenXian.Sim.World;

static class ThoughtTests {
    static void Catalog(Action<bool,string> check,string? path){
        using var csv=path==null?null:new StreamWriter(path,false,new System.Text.UTF8Encoding(true));
        csv?.WriteLine("序号,情境,人格,MBTI,志向,心声");
        var seen=new HashSet<string>();
        var topics=Enum.GetValues<VoiceTopic>().Skip(1).ToArray();
        int width=Lore.AspirationChoices.Length;
        check(VoiceBook.Starts.Select(r=>r.Topic).SequenceEqual(topics)&&
            VoiceBook.Starts.All(r=>r.Lines.Length==Lore.Hearts.Length)&&
            VoiceBook.Ends.Length*3==topics.Length&&VoiceBook.Ends.All(b=>b.Length==Lore.OriginalAspirationCount)&&VoiceBook.NewGoalEndings.Length==width-Lore.OriginalAspirationCount,"complete topic, heart and ambition tables");
        foreach(var row in VoiceBook.Starts){
            string arg=row.Topic switch{
                VoiceTopic.Near or VoiceTopic.Retreat or VoiceTopic.RankWish or VoiceTopic.Failed or VoiceTopic.Victory=>"筑基",
                VoiceTopic.Roots=>"木水",VoiceTopic.NeedPill=>"两",
                VoiceTopic.Created or VoiceTopic.Relic or VoiceTopic.Lesson or VoiceTopic.TeachWish or VoiceTopic.Legacy or VoiceTopic.Method=>"松风诀",
                VoiceTopic.Found or VoiceTopic.Leader or VoiceTopic.Member=>"栖霞宗",VoiceTopic.KinLoss=>"母亲",_=>"沈青"
            };
            for(int h=0;h<Lore.Hearts.Length;h++)foreach(var goal in Lore.AspirationChoices){
                int f=(int)goal;
                string line=VoiceBook.Line(row.Topic,h,f,arg);
                string key=new(VoiceBook.Line(row.Topic,h,f).Where(char.IsLetter).ToArray());
                if(!seen.Add(key)||line.Contains('@')||line.Length>48||line.Any(char.IsWhiteSpace))throw new Exception(row.Label+" "+line);
                csv?.WriteLine($"{seen.Count},{row.Label},{Lore.Hearts[h]},{Lore.Types[h]},{Lore.Goals[f]},{line}");
            }
        }
        check(width==Enum.GetValues<Aspiration>().Length&&seen.Count==topics.Length*Lore.Hearts.Length*width,
            $"{seen.Count} distinct lines cover each topic, personality and goal");
    }

    public static void Run(Rules rules,Action<bool,string> check,string? path=null){
        Catalog(check,path);
        CheckVoicePast(rules,check,path);
        // Isolate the goal ending. CheckVoicePast covers disposition-specific alternatives.
        var probe=new World(781,0,rules,new(rules.Default){["natureWeight"]=0});
        var match=new HashSet<string>();
        for(int h=0;h<Lore.Hearts.Length;h++){
            var a=probe.SpawnOnLand(0,new BirthPlan{Type=h,Goal=3});
            var before=probe.State;
            probe.Observe(a,new MindFrame());
            if(before!=probe.State||a.Voice?.Text!=VoiceBook.Line(VoiceTopic.Entry,h,a.Goal))
                throw new Exception("invalid goal ending for "+Lore.Hearts[h]);
            probe.Promote(a,true);
            var v=a.Voice!;
            if(!v.Text.StartsWith(VoiceBook.Starts[(int)VoiceTopic.Victory-1].Lines[h].Replace("@","筑基")))throw new Exception(v.Text);
            match.Add(v.Text);
        }
        check(match.Count==16,"same breakthrough spoken from all 16 perspectives, current goal, RNG intact");

        var quiet=new Dictionary<string,double>(rules.Default){
            ["risk"]=0,["insight"]=0,["visitors"]=0,["shopChance"]=0,["sectChance"]=0
        };
        const int side=128;
        var meadow=Region.Generate(418,0,side,side,pixels:Enumerable.Repeat((byte)1,side*side).ToArray());
        var w=new World(418,0,rules,quiet,[meadow]);
        var pupil=w.SpawnOnLand();
        var teacher=w.SpawnOnLand();
        check(w.Apprentice(teacher,pupil,true)&&pupil.Voice!.Kind==ThoughtKind.TurningPoint&&
            pupil.Voice!.Text.Contains(teacher.Name),"accepting a teacher immediately surfaces the actual relationship");
        w.Die(teacher,"寿元已尽");
        var loss=pupil.Voice!;
        check(loss.Kind==ThoughtKind.TurningPoint&&loss.Text.Contains("师父")&&pupil.Testimony==0,
            "loss replaces the earlier thought even on the same tick, with no invented culprit");
        int step=meadow.Step(w.ActualCell(pupil),0);
        int destination=w.Locate(0,step);
        check(w.Send(pupil,destination,true),"mourning traveller has a valid route");
        for(int i=0;i<2*Month&&pupil.Site!=destination;i++)w.Advance(1);
        check(pupil.Site==destination&&pupil.History.Any(e=>e.Type==Deed.Reach)&&pupil.Voice==loss,
            "ordinary departure and arrival remain in history without burying grief");
        w.Promote(pupil,true);
        check(pupil.Voice!.Text.Contains("筑基")&&pupil.History.Any(f=>f.Type==Deed.Grief&&f.Other==teacher.Id)&&
            pupil.History.Any(f=>f.Type==Deed.Gift&&f.Text.Contains("筑基")),
            "the breakthrough replaces grief while both facts remain in the biography");
        var copy=Storage.Decode(Storage.Encode(w),rules);
        var saved=copy.Get(pupil.Id)!;
        var json=System.Text.Json.JsonSerializer.SerializeToElement(saved,Rules.Json);
        // Heart traces contain arrays. Compare their saved contents, not their references.
        check(saved.Voice==pupil.Voice&&json.GetProperty("history").GetRawText()==
            System.Text.Json.JsonSerializer.Serialize(pupil.History,Rules.Json)&&
            json.GetProperty("voice").ValueKind==System.Text.Json.JsonValueKind.Object&&
            !System.Text.RegularExpressions.Regex.Unescape(json.GetRawText()).Contains(loss.Text),
            "one current voice, no old quote in save, all original events survive");
        w.Advance(5*Year);
        for(int i=0;i<60;i++)copy.Advance(Month);
        check(Storage.Hash(w)==Storage.Hash(copy),"same continuation in monthly steps after reload");
        var senior=w.SpawnOnLand();var youth=w.SpawnOnLand();
        w.Apprentice(senior,youth,true);
        w.Die(youth,"寿元已尽");
        check(senior.Voice is {Topic:VoiceTopic.LostPupil} grief&&grief.Text.Contains(youth.Name)&&
            senior.History.Count(f=>f.Type==Deed.Grief&&f.Other==youth.Id)==1,
            "a teacher keeps a factual record of losing a pupil");
        var friend=w.SpawnOnLand();
        senior.Friend=friend.Id;friend.Links[senior.Id]=new Bond{Like=90};senior.Links[friend.Id]=new Bond{Like=90};
        senior.History.Add(new(++w.Serial,w.Tick,Deed.Ally,0,friend.Id,-1,"与"+friend.Name+"结为挚友"));
        w.Die(friend,"寿元已尽");
        check(senior.Voice is {Topic:VoiceTopic.LostFriend} farewell&&farewell.Text.Contains(friend.Name)&&
            senior.History.Any(f=>f.Type==Deed.Grief&&f.Other==friend.Id)&&senior.History.Any(f=>f.Type==Deed.Grief&&f.Other==youth.Id),
            "subsequent loss replaces the voice but leaves both records");

        // Sample what a player sees over time, including quiet years before
        // most people have a teacher. A low write count alone is insufficient.
        w=new World(714,100,rules,maps:[Region.Generate(714,0,96,96)]);
        int shown=0,daily=0,reflections=0;
        bool spacing=true,coverage=true;
        var lastDaily=new Dictionary<int,long>();
        for(int month=1;month<=12*12;month++){
            w.Advance(Month);
            foreach(var p in w.People){
                if(p.Child)continue;
                if(p.Voice is not {} v){coverage=false;continue;}
                if(month<=12)continue;
                shown++;
                if(v.Kind==ThoughtKind.Reflection)reflections++;
                if(v.Kind!=ThoughtKind.Daily)continue;
                daily++;
                if(lastDaily.TryGetValue(p.Id,out long prior)&&prior!=v.Tick&&v.Tick-prior<5*Year)spacing=false;
                lastDaily[p.Id]=v.Tick;
            }
        }
        check(coverage&&spacing,"one voice per adult and shared spacing across activities");
        check(daily>0&&daily*3<shown&&reflections>daily,$"quiet years retain occasional daily details ({daily}/{shown} monthly views, {reflections} reflections)");
        var encoded=Storage.Encode(w);
        copy=Storage.Decode(encoded,rules);
        check(Storage.Hash(w)==Storage.Hash(copy),"natural mix of daily thoughts and reflections roundtrips");
        w.Advance(Year);copy.Advance(Year);
        check(Storage.Hash(w)==Storage.Hash(copy),"natural play remains deterministic after saving");
    }
}
