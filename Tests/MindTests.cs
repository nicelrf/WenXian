using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;

static class MindTests {
    public static void Run(Rules schema,Action<bool,string> check,string output){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),schema);
        Region GroundMap()=>Region.Generate(714,0,96,96,pixels:Enumerable.Repeat((byte)Ground.Grass,96*96).ToArray());
        World New()=>new World(714,0,schema,maps:[GroundMap()]);
        MindFrame Read(World w,Actor p){var f=new MindFrame();w.Observe(p,f);return f;}
        void Reject(Action action,string note){
            try{action();throw new Exception("accepted "+note);}catch(InvalidDataException){check(true,note);}
        }
        var preset=Path.Combine(output,"v6-preset.json");
        var incomplete=new Dictionary<string,double>(schema.Default);incomplete.Remove("mindCAid");
        Storage.WritePreset(preset,incomplete);Reject(()=>Storage.ReadPreset(preset,schema),"partial brain preset refused");
        Reject(()=>schema.Validate(new(schema.Default){["mindPAid"]=5}),"emergency priority reserved");
        Reject(()=>schema.Validate(new(schema.Default){["mindCAid"]=-1}),"negative cooldown refused");
        var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();
        var state=Storage.Hash(w);
        var preview=Read(w,a);
        for(int i=0;i<200;i++)w.Observe(a,preview);
        check(Storage.Hash(w)==state&&a.Mind.Recent.Count==0,"mind panel is read only and consumes no random rolls");
        check(Mind.Nodes.Length==26&&Mind.Nodes.Distinct().Count()==26&&Mind.Nodes.All(k=>preview.Priority[(int)k]>0&&
            (k==Heal||schema.Default.ContainsKey(Mind.CoolKey(k))&&schema.Default.ContainsKey(Mind.PriorityKey(k)))),"every behavior maps to priority and recovery");
        check(!w.Attune(a,Heal,2)&&!w.Attune(a,Rest,1)&&!w.Attune(a,Wander,-1),"no disabling survival or changing non-neurons");
        int med=(int)Meditate,talk=(int)Talk,aid=(int)Aid,far=(int)Wander;
        double original=preview.Weight[med];a.Values[0]=a.Values[0]>50?5:95;
        check(Read(w,a).Weight[med]!=original,"personal dimensions change actual decision weight");
        var rankBefore=Read(w,a);
        w.Promote(a,true);
        check(Read(w,a).Weight[far]>rankBefore.Weight[far],"rank promotes travel");
        var trained=Read(w,a);a.Mind.Practice[(int)Heal]=5;
        var hurt=Read(w,a);
        check(hurt.Weight[far]<trained.Weight[far]&&hurt.Weight[aid]>trained.Weight[aid],"healing history inhibits long journeys and favors helping others");
        w.Attune(a,Talk,1);check(Read(w,a).Priority[talk]==2&&Read(w,b).Priority[talk]==1,"individual override is local");
        // A completed exchange requires the other person to stay available.
        // The case of leaving early is exercised separately by FeedbackTests.
        b.Until=Year;a.ReconsiderRoad=true;
        w.Apply(schema,new(w.Config){["mindCTalk"]=6,["sparRate"]=0});
        w.Advance(Month);
        check(a.Act==Talk&&a.Mind.Recent.Count==1&&a.Mind.Recent[0].Choice==Talk,"higher priority really wins over heavier choices");
        a.ReconsiderRoad=true;w.Advance(a.Until-w.Tick);
        check(a.Act!=Talk&&Read(w,a).Block(Talk)==Inhibit.Cooling&&a.Mind.Ready[talk]==w.Tick+6*Month&&
            a.Mind.Again[talk]==0&&a.Mind.Practice[talk]==1,"cooldown starts on completion and prevents immediate repetition");
        w.Apply(schema,new(w.Config){["mindCTalk"]=0});
        check(a.Mind.Recent[1].Cooldown[talk]==6&&Read(w,a).Wait[talk]==6,"new rule cannot rewrite history or an active timer");
        var clone=Round(w);
        check(Storage.Hash(w)==Storage.Hash(clone)&&clone.Get(a.Id)!.Mind.Bias[talk]==1,"mind snapshot, intervention and active timers round trip");
        w.Advance(20*Year);clone.Advance(20*Year);
        check(Storage.Hash(w)==Storage.Hash(clone)&&a.Mind.Recent.Count==3&&a.Mind.Recent[0].Tick>a.Mind.Recent[1].Tick,"bounded decision history and seeded continuation");
        a.Mind.Ready=new long[1];Reject(()=>Round(w),"truncated action state rejected");
        a.Mind.Ready=new long[Mind.Size];a.Mind.Recent[0].Choice=(Work)100;Reject(()=>Round(w),"unknown neuron in history rejected");
        w=New();a=w.SpawnOnLand();
        foreach(var k in Mind.Nodes)w.Attune(a,k,2);
        a.ReconsiderRoad=true;
        w.Advance(Month);check(a.Act==Rest&&a.Until>w.Tick,"all voluntary actions suppressed yields safe rest");
        a.Scar=a.DarkPath=a.Devil=true;a.Stress=100;w.Advance(Month);
        check(a.Act==Calm&&a.Mind.Recent[0].Priority[(int)Calm]==5,"acute demon overrides inhibition");
        w=New();a=w.SpawnOnLand();a.Xp=w.Need(a);
        w.Apply(schema,new(w.Config){["chance0"]=0,["retry"]=50});
        w.Advance(Month);check(a.Act==Retreat,"ready actor chooses breakthrough");
        w.Advance(a.Until-w.Tick);
        check(a.Rank==0&&Read(w,a).Block(Retreat)==Inhibit.Delayed&&Read(w,a).Wait[(int)Retreat]==600&&
            w.CoolUntil(a,Retreat)==0,"failed breakthrough keeps full retry deadline without success cooldown");
        w.Advance(1);for(int i=0;i<4;i++)w.Promote(a,true);
        check(!Read(w,a).Available(Retreat),"peak disables breakthrough");
        w=New();a=w.SpawnOnLand();b=w.SpawnOnLand();w.SeedHistoricalArt(a);w.Apprentice(a,b,true);
        w.Attune(b,Learn,2);
        check(!Read(w,a).Available(Teach)&&!Read(w,b).Available(Learn),"muted pupil cannot be forced by automatic teaching");
        w.Attune(b,Learn,0);a.ReconsiderRoad=b.ReconsiderRoad=true;w.Advance(Month);
        check(a.Act==Teach&&b.Act==Learn&&b.Mind.Recent[0].Choice==Learn,"teacher and student both record lesson");
        w.Advance(a.Until-w.Tick);
        check(a.Mind.Practice[(int)Teach]==1&&b.Mind.Practice[(int)Learn]==1&&b.Arts.Count==1,"lessons commit once at completion");
        var crisis=new World(714,0,schema,new(schema.Default){["risk"]=100,["heal"]=12,["messageNear"]=120},[GroundMap()]);
        var faithful=new BirthPlan{NatureIds=[1,6,20]};
        var master=crisis.SpawnOnLand();var pupil=crisis.SpawnOnLand(0,faithful);var other=crisis.SpawnOnLand(0,faithful);
        crisis.Apprentice(master,pupil,true);crisis.Apprentice(master,other,true);
        pupil.Until=other.Until=10000;crisis.Attune(other,Aid,2);
        crisis.Attune(master,Plea,1);
        check(crisis.Send(master,crisis.Locate(0,48*96+56),false),"travel to a connected site within message range");
        var together=Round(crisis);
        together.Attune(together.Get(other.Id)!,Aid,0);
        together.Advance(master.Until);
        var message=together.Get(master.Id)!.Mind.Request!;
        check(message!=null&&together.People.All(p=>p.Act!=Aid),"distant helpers cannot react before the plea arrives");
        var midLetter=Round(together);
        together.Advance(message!.Delivered-together.Tick);
        midLetter.Advance(message.Delivered-midLetter.Tick);
        check(Storage.Hash(together)==Storage.Hash(midLetter),"help request survives a mid-flight reload");
        check(together.People.Count(q=>q.Act==Aid)==1&&together.People.Count(q=>q.Until==10000)==1,
            "only one pupil wakes to help, others carry on");
        var patient=together.Get(master.Id)!;
        var witness=together.People.Single(q=>q.Act!=Heal&&q.Act!=Aid);
        var savedAid=Round(together);
        check(Read(together,witness).Block(Aid)==Inhibit.NoPatient&&
            Read(savedAid,savedAid.Get(witness.Id)!).Block(Aid)==Inhibit.NoPatient,"nonrecipients do not know of remote injury before or after reload");
        together.Advance(together.People.Where(q=>q.Act==Aid).Max(q=>q.Until)-together.Tick);
        check(patient.Mind.Tended&&patient.History.Count(e=>e.Type==Deed.Aid)==1&&
            together.People.All(q=>q.Mind.Again[aid]==0),"treatment once, no failed trip for other pupil");
        // Pin the second branch to an actual rescue so the following checks
        // can inspect interrupted travel, the injury link and treatment.
        crisis.Attune(pupil,Aid,1);
        crisis.Advance(master.Until);crisis.Advance(master.Mind.Request!.Delivered-crisis.Tick);
        check(master.Act==Heal&&pupil.Act==Aid&&other.Act==Rest&&pupil.VisitWho==master.Id&&
            master.Mind.Recent[1].Guided&&master.Mind.Practice[(int)Away]==0,"injury wakes unmuted pupil and guided trip is not a personal preference");
        int injuryLink=Array.FindIndex(Mind.Links,e=>e.From==Heal&&e.To==Aid);
        check(pupil.Mind.Recent[0].Signal(injuryLink)>0&&pupil.Mind.Recent[0].Patient==master.Id,
            "actual wound signal and person are retained in aid decision");
        var before=Round(crisis);var death=Round(crisis);long travel=pupil.Until-crisis.Tick;
        death.Die(death.Get(master.Id)!,"故去");death.Advance(travel);
        var orphan=death.Get(pupil.Id)!;
        check(orphan.Act!=Aid&&orphan.Mind.Again[aid]>death.Tick&&orphan.Mind.Ready[aid]==0&&
            !orphan.History.Any(h=>h.Type==Deed.Aid),"departed patient causes backoff, no success or fictitious healing");
        long prior=master.Until;
        crisis.Advance(travel);before.Advance(travel);
        check(master.Mind.Tended&&master.Until==prior-(prior-crisis.Tick)/2&&master.History.Count(h=>h.Type==Deed.Aid)==1&&
            Storage.Hash(crisis)==Storage.Hash(before),"real rescue shortens remaining injury once, including save in transit");
        crisis.Advance(Month);
        check(Read(crisis,pupil).Block(Aid)==Inhibit.Cooling&&pupil.Mind.Practice[aid]==1,"successful aid grows and cools");
        var recovered=Round(crisis);recovered.Advance(master.Until-crisis.Tick);
        check(recovered.Get(master.Id)!.History.Count(h=>h.Type==Deed.Aid)==1&&
            recovered.Get(master.Id)!.History.Count(h=>h.Type==Deed.Recover)==1,"saving after aid cannot duplicate treatment");
        var contest=New();a=contest.SpawnOnLand();b=contest.SpawnOnLand();
        contest.SpawnOnLand().Until=10000; // A listener stays in town if the first actor leaves.
        contest.Apply(schema,new(contest.Config){["mindPTalk"]=4,["mindCTalk"]=8,["sparRate"]=0});
        foreach(var trip in new[]{Away,Wander,Stroll,Visit})contest.Attune(b,trip,2);
        contest.Attune(a,Talk,2);a.ReconsiderRoad=b.ReconsiderRoad=true;contest.Advance(Month);
        check(a.Act!=Talk&&b.Act==Talk,"personal suppression beats highest configurable priority");
        b.ReconsiderRoad=true;contest.Advance(b.Until-contest.Tick);long ready=b.Mind.Ready[talk];
        contest.Attune(b,Talk,1);check(ready>contest.Tick&&Read(contest,b).Block(Talk)==Inhibit.Cooling,
            "personal boost never bypasses an active cooldown");
        check(ready==contest.Tick+8*Month,"talk deadline includes exactly eight months");
        // Keep the speaker at the meeting place while the timer runs.
        b.Until=ready+1;contest.Advance(ready-contest.Tick);
        // The initial listener now takes part and can leave after the talk.
        contest.Spawn(b.Site).Until=ready+Year;
        check(contest.Tick==ready&&Read(contest,b).Wait[talk]==0&&Read(contest,b).Available(Talk),
            "cooldown clears exactly at its deadline");
        var blocked=new World(44,0,schema,maps:[Region.Generate(44,0,64,64),Region.Generate(44,1,64,64)]);
        var friend=blocked.Spawn(blocked.LandSpot(1));a=blocked.SpawnOnLand();a.Friend=friend.Id;friend.PreviouslyMet(a);a.ReconsiderRoad=true;
        blocked.Attune(a,Visit,1);blocked.Advance(Month);
        check(a.Act!=Visit&&a.Mind.Recent[0].Block(Visit)==Inhibit.Road&&a.Mind.Ready[(int)Visit]==0&&a.Mind.Again[(int)Visit]==0,
            "disconnected friend filtered before drawing a destination");
        FeedbackTests.Run(schema,check);
        InvitationTests.Run(schema,check);
        JointTests.Run(schema,check);
        DisputeTests.Run(schema,check,output);
        FrictionTests.Run(schema,check);
        check(Mind.Links.All(e=>Mind.IsNode(e.From)&&Mind.IsNode(e.To)),"all visual links feed actual decisions");
    }
}
