using System.Diagnostics;

namespace WenXian.Sim;

public sealed partial class World {
    public static void SurveyLifeRecords(Rules rules,Action<bool,string> check,string output,int seed,int population,int years){
        var w=new World(seed,population,rules,maps:[Region.Generate(seed,0,128,128)]);
        string file=Path.Combine(output,"life-natural.wxs");
        var clock=Stopwatch.StartNew();
        for(int y=1;y<=years;y++){
            w.Advance(Year);
            if(y%50!=0&&y!=years)continue;
            long bytes=Storage.Write(file,w);
            var copy=Storage.Read(file,rules);
            check(Storage.Hash(w)==Storage.Hash(copy),$"natural restore at year {y}");
            var living=copy.People;
            int count=living.Sum(p=>p.History.Count),marks=living.Sum(p=>p.LifeMarks.Count);
            check(living.All(p=>p.LifeMarks.Count>0&&p.LifeMarks[0].First==0&&p.LifeAt(p.History.Count-1)!=null),
                $"first and last identities available for every actor in year {y}");
            check(living.All(p=>p.Teacher==0||copy.SchoolRank(p.Teacher,p.Id)>0&&p.TeacherSince!=null),
                "school references and admission dates remain consistent");
            Console.WriteLine($"NATURAL seed={seed} year={y} people={living.Count} dead={w.Past.Count} books={w.Books.Count} facts={count} marks={marks} bytes={bytes} seconds={clock.Elapsed.TotalSeconds:F1}");
            w=copy;
        }
        var hash=Storage.Hash(w);
        var watch=Stopwatch.StartNew();
        int entries=0,maxEntries=0;
        foreach(var person in w.People){
            var circle=w.LifeContacts(person);
            entries+=circle.Length;maxEntries=Math.Max(maxEntries,circle.Length);
            if(circle.Any(c=>c.Id==person.Id||!w.KnownId(c.Id))||circle.DistinctBy(c=>c.Id).Count()!=circle.Length)
                throw new Exception("unknown or repeated person");
            if(circle.MaxBy(c=>c.Count) is {} rich&&w.LifeSources(person,rich.Id).Count()!=rich.Count)
                throw new Exception("source mismatch");
        }
        watch.Stop();
        Console.WriteLine($"BROWSE people={w.People.Count} contacts={entries} largest={maxEntries} total_ms={watch.Elapsed.TotalMilliseconds:F2}");
        check(Storage.Hash(w)==hash,"natural browsing read-only");
        var branch=Storage.Read(file,rules);w.Advance(Year);branch.Advance(Year);
        check(Storage.Hash(w)==Storage.Hash(branch),"natural archive continues for one more year");
    }
    public static void CheckLifeLedger(Rules rules,Action<bool,string> check,string output){
        World New()=>new(761,0,rules,new(rules.Default){["visitors"]=0,["sectChance"]=0,["shopChance"]=0});
        World Round(World w){
            var before=Storage.Hash(w);
            var loaded=Storage.Decode(Storage.Encode(w),rules);
            check(before==Storage.Hash(loaded),"save and restore all identities, source offsets and relationships");
            return loaded;
        }
        void Refuse(World w,string label){
            try{Storage.Decode(Storage.Encode(w),rules);throw new Exception("accepted "+label);}
            catch(InvalidDataException e)when(e.Message.Contains("篇章")){check(true,label);}
        }
        static void Rename(World w,Actor a,string name){
            string error=w.EditVital(a,new(name,a.Roots,a.Rank,a.Path,a.Xp,null,null,null,a.DisabledByWound));
            if(error!="")throw new Exception(error);
        }

        var w=New();
        foreach(bool aged in new[]{false,true}){
            bool RoundTrip(Attire dress){
                ushort memory=dress.Remember(aged);
                return Attire.ValidMemory(memory)&&((memory&Attire.ElderFlag)!=0)==aged&&
                    Attire.Recall(memory,dress.Body)==dress;
            }
            check(Enumerable.Range(1,48).All(code=>RoundTrip(Attire.Daily(code,'B')))&&
                Enumerable.Range(1,100).All(n=>Enumerable.Range(0,5).All(dye=>RoundTrip(new('P',n,dye,'P')))),
                $"all 548 dressing keys preserved, elder={aged}");
        }
        var a=w.SpawnOnLand(0,new BirthPlan{Name="林衡",Woman=false});
        var junior=w.SpawnOnLand(0,new BirthPlan{Name="叶棠",Woman=true});
        var senior=w.SpawnOnLand(0,new BirthPlan{Name="沈慈",Woman=true});
        var master=w.SpawnOnLand(0,new BirthPlan{Name="苏衡",Woman=true});
        var friend=w.SpawnOnLand(0,new BirthPlan{Name="顾砚"});
        check(w.Apprentice(master,senior,true)&&w.Apprentice(master,a,true)&&w.Apprentice(master,junior,true),"teacher takes pupils in deliberate non-ID order");
        Rename(w,junior,"沈慈");
        check(w.SchoolTitle(a,senior.Id)=="大师姐"&&w.SchoolTitle(a,junior.Id)=="三师妹"&&
            w.SchoolTitle(master,a.Id)=="二徒弟","identical names, sex and same tick do not alter seniority");
        w.FactOf(a,Deed.Refusal,"婉拒沈慈的托付",senior.Id,personal:true);
        w.FactOf(a,Deed.Spar,"与沈慈切磋",junior.Id,personal:true);
        w.FactOf(a,Deed.Spar,"与沈慈再次切磋",junior.Id,personal:true);
        w.FactOf(junior,Deed.Meet,"应林衡之邀",a.Id,personal:true);
        check(w.LifeSources(a,junior.Id).Select(i=>a.History[i].Text).SequenceEqual(["与沈慈切磋","与沈慈再次切磋"])&&
            w.LifeSources(junior,a.Id).Count()==1&&!w.LifeSources(senior,a.Id).Any(),"separate accounts, no same-tick collapse, no invented reverse witness");
        w.FactOf(a,Deed.Meet,"结伴游山",senior.Id,personal:true,companions:[a.Id,senior.Id,junior.Id,friend.Id]);
        check(a.Parties(a.History.Count-1).SequenceEqual([senior.Id,junior.Id,friend.Id])&&
            w.LifeSources(a,friend.Id).Count()==1,"explicit companion identities per event, no name matching");
        a.PreviouslyMet(friend);w.EditBond(a,friend,new(100,93,98,66));
        check(w.LifeContacts(a).Single(c=>c.Id==friend.Id).In(LifeCircle.Friend),"reciprocal close friendship");
        w.EditBond(a,friend,new(100,93,4,10));
        check(!w.LifeContacts(a).Single(c=>c.Id==friend.Id).In(LifeCircle.Friend)&&w.LifeSources(a,friend.Id).Count()>1,
            "former friendship stays in accounts after feelings change");
        w.Die(senior,"伤重不治");w.Die(master,"寿元已尽");
        check(w.SchoolRank(master.Id,a.Id)==2&&w.Past[senior.Id].TeacherSince==0&&w.SchoolTitle(a,junior.Id)=="三师妹"&&
            w.PupilsOf(master.Id).SequenceEqual([senior.Id,a.Id,junior.Id]),"dead teacher and dead first pupil do not renumber this class");
        check(!w.Traceable(master.Id)&&!w.LifeSources(master,a.Id).Any()&&master.LifeMarks.Count==0&&master.LifePeers==null
            &&w.LifeSources(a,master.Id).Any(i=>a.History[i].Type==Deed.Grief),"survivor's grief only, no dead person's chronology");
        w=Round(w);a=w.Get(a.Id)!;junior=w.Get(junior.Id)!;friend=w.Get(friend.Id)!;
        check(w.SchoolTitle(a,junior.Id)=="三师妹"&&w.LifeContacts(a).Count(c=>c.In(LifeCircle.School))==3,"same names and school preserved on reload");
        int oldIndex=a.History.Count-1;
        Rename(w,a,"方潜");int mid=a.History.Count-1;
        Rename(w,a,"夏知微");int changed=a.History.Count-1;
        w.Promote(a,true);
        check(a.LifeAt(oldIndex)?.Name=="林衡"&&a.LifeAt(mid)?.Name=="方潜"&&a.LifeAt(changed) is {Name:"夏知微",Rank:0}&&
            a.LifeAt(a.History.Count-1) is {Rank:1},"same-tick names and stages retained by local source order");
        check(w.LifeNameMatches(a.Id,"林衡")&&w.LifeNameMatches(a.Id,"方潜")&&w.LifeNameMatches(a.Id,"夏知微"),"all former and present names retrievable");
        check(w.GiveStones(a,1000)&&w.FoundSect(a),"fund and found court with real title");
        var s=w.MemberOf(a)!;
        string old=s.Name;
        int then=a.History.Count-1;
        check(w.EditCourt(s,"逐云山",DivineWealth.Read(s.Stones,s.Pills,s.Stock))=="","rename the court");
        w.GiveStones(a,1);
        check(a.LifeAt(then)?.Sect==old&&a.LifeAt(then)?.Office=="宗主"&&a.LifeAt(a.History.Count-1)?.Sect=="逐云山","court title and name taken at the event");
        w=Round(w);a=w.Get(a.Id)!;junior=w.Get(junior.Id)!;
        var uniform=w.OutfitOf(a);
        w.Star(a);w.Die(a,"寿元已尽");
        check(uniform.Series=='M'&&Attire.Recall(w.Past[a.Id].LastDress,uniform.Body)==uniform,
            "founder's original uniform retained after succession");
        var book=w.Books.Single(b=>b.Id==a.Id);
        check(book.Story.Contains("林衡，太初")&&book.Story.Contains("由林衡改为方潜")&&book.Story.Contains("由方潜改为夏知微")&&
            !book.Story.Contains("夏知微，太初元年，天道诞生"),"biography begins with the entry name and tells both changes");
        check(w.LifeNameMatches(a.Id,"林衡")&&w.LifeNameMatches(a.Id,"方潜")&&w.LifeNameMatches(a.Id,"#"+a.Id)&&
            a.History.Capacity==0&&a.LifeMarks.Count==0&&a.LifePeers==null,"starred book searchable by alias with no hidden source records");
        w.Star(junior);w.Star(junior);w.Die(junior,"寿元已尽");
        check(!w.LifeNameMatches(junior.Id,"叶棠")&&!w.LifeNameMatches(junior.Id,"#"+junior.Id)&&
            !w.Traceable(junior.Id)&&w.Past[junior.Id].FormerNames==null&&
            !w.Chronicle(person:junior.Id).Any(),"unstarred names and IDs cannot reopen or filter the dead");
        var restored=Round(w);
        check(restored.PreviousName(a.Id,"林衡")=="林衡"&&restored.PreviousName(junior.Id,"叶棠")=="","book-only aliases round-trip");
        w.Advance(Year);restored.Advance(Year);
        check(Storage.Hash(w)==Storage.Hash(restored),"one more year after restore");
        restored.Past[junior.Id]=restored.Past[junior.Id] with{FormerNames=["叶棠"]};
        Refuse(restored,"forged alias for unstarred death rejected");
        w=New();
        var dad=w.SpawnOnLand(0,new BirthPlan{Name="谢观澜",Woman=false});
        var mom=w.SpawnOnLand(0,new BirthPlan{Name="徐瑶",Woman=true});
        dad.PreviouslyMet(mom);check(w.EditTie(dad,mom,DivineTie.Pair)=="","pair through existing intervention");
        w.Advance(1);
        var child=w.NewChild(dad,mom);
        check(child.Mentions(0,dad.Id)&&child.Mentions(0,mom.Id)&&child.LifeAt(0) is {Child:true}&&
            w.LifeSources(mom,dad.Id).Any(i=>mom.History[i].Type==Deed.Child),"birth and shared child indexed from each parent's own record");
        var next=w.NewChild(dad,mom);
        check(w.LifeContacts(next).Single(c=>c.Id==child.Id).Title==(w.Woman(child.Id)?"姐姐":"哥哥"),"sibling titles by birth order");
        var family=Round(w);
        check(family.LifeContacts(family.Get(child.Id)!).Count(c=>c.In(LifeCircle.Family))==3,"both parents, guardian and sibling without duplicate rows");
        family.Get(child.Id)!.LifePeers![0]=[dad.Id];Refuse(family,"duplicate participant rejected");
        family=Round(w);
        family.Get(child.Id)!.LifeMarks[0]=child.LifeMarks[0] with{First=999};Refuse(family,"out-of-range chapter rejected");
        var childhood=w.OutfitOf(child);
        w.Die(child,"伤重不治");
        family=Round(w);
        var memorial=family.Past[child.Id];
        check(!family.Traceable(child.Id)&&family.Get(child.Id)==null&&memorial.Age<16&&memorial.LastDress>0&&
            Attire.Recall(memorial.LastDress,childhood.Body)==childhood&&family.Get(mom.Id)!.Family!.Children.Contains(child.Id),
            "child's visual record retained in family, no profile or book");
        family.Past[child.Id]=memorial with{LastDress=ushort.MaxValue};
        try{Storage.Decode(Storage.Encode(family),rules);throw new Exception("accepted invalid portrait");}
        catch(InvalidDataException e)when(e.Message.Contains("故人")){check(true,"invalid memorial key rejected");}
        w=New();var parent=w.SpawnOnLand();var spouse=w.SpawnOnLand(0,new BirthPlan{Woman=!w.Woman(parent.Id)});
        parent.PreviouslyMet(spouse);w.EditTie(parent,spouse,DivineTie.Pair);w.Advance(1);
        var apprentice=w.NewChild(parent,spouse);
        foreach(var adult in w.People.Where(person=>!person.Child))adult.Until=World.Year*40;
        w.Advance(apprentice.MatureAt-w.Tick);
        parent.PreviouslyMet(apprentice);check(w.EditTie(parent,apprentice,DivineTie.Teach)==""&&w.LifeContacts(parent).Single(c=>c.Id==apprentice.Id) is {} tied&&
            tied.In(LifeCircle.Family)&&tied.In(LifeCircle.School)&&tied.Title.Contains("大徒弟")&&tied.Title.Contains("长"),"child and pupil retain both roles");
        check(w.EditTie(parent,apprentice,DivineTie.Unbind)==""&&apprentice.TeacherSince==null&&
            !w.LifeContacts(parent).Single(c=>c.Id==apprentice.Id).In(LifeCircle.School)&&
            w.LifeSources(parent,apprentice.Id).Any(i=>parent.History[i].Type==Deed.Pupil),"dissolution ends the title, retains the old record");
        w=New();var elder=w.SpawnOnLand();var heir=w.SpawnOnLand();var foe=w.SpawnOnLand();
        w.Apprentice(elder,heir,true);w.Die(elder,"斗法身故",foe);
        check(w.LifeSources(heir,foe.Id).Any(i=>heir.History[i].Type==Deed.Evidence&&heir.History[i].Text.Contains("亲见"))&&
            !w.LifeSources(foe,heir.Id).Any(),"actual witness fact does not become the killer's account");

        // Synthetic repeated meetings test paging cost independently of game balance.
        w=New();var narrator=w.SpawnOnLand();var peer=w.SpawnOnLand();var other=w.SpawnOnLand();
        for(int i=0;i<100000;i++)w.FactOf(narrator,Deed.Meet,"旧友重逢",i%2==0?peer.Id:other.Id,personal:true);
        var bytes=Storage.Encode(w);var copy=Storage.Decode(bytes,rules);narrator=copy.Get(narrator.Id)!;
        var stable=Storage.Hash(copy);var watch=Stopwatch.StartNew();
        var contacts=copy.LifeContacts(narrator);
        var offsets=copy.LifeSources(narrator,other.Id).ToArray();watch.Stop();
        Console.WriteLine($"LONG rows={narrator.History.Count} marks={narrator.LifeMarks.Count} compressed={bytes.Length} contacts+query={watch.Elapsed.TotalMilliseconds:F2}ms");
        check(offsets.Length==50000&&offsets[0]==2&&offsets[^1]==100000&&contacts.Length==2&&narrator.LifeMarks.Count==1&&stable==Storage.Hash(copy),
            "100000 meetings remain separate, sparse and read-only");
        var natural=new World(418,48,rules,new(rules.Default){["visitors"]=0});
        natural.Advance(Year*25);
        var continued=Round(natural);
        natural.Advance(Year*2);continued.Advance(Year*2);
        Console.WriteLine($"NATURAL seed=418 years=27 people={natural.People.Count} facts={natural.People.Sum(p=>p.History.Count)} marks={natural.People.Sum(p=>p.LifeMarks.Count)}");
        check(Storage.Hash(natural)==Storage.Hash(continued),"25 natural years and two more after loading");
    }
}
