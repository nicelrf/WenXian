using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;

static class LineageTests {
    public static void Run(Rules schema,Action<bool,string> check,string output){
        World Round(World sim)=>Storage.Decode(Storage.Encode(sim),schema);
        World New()=>new(710,0,schema,new(schema.Default){["risk"]=0,["insight"]=0,["take"]=100},
            [Region.Generate(710,0,128,128,pixels:Enumerable.Repeat((byte)Ground.Grass,128*128).ToArray())]);
        void Reject(Action act,string label){
            try{act();throw new Exception("accepted "+label);}catch(InvalidDataException){check(true,label);}
        }
        static bool Near(double a,double b)=>Math.Abs(a-b)<1e-9;
        Reject(()=>schema.Validate(new(schema.Default){["releaseStress"]=40}),"overlapping pressure bounds");

        var w=New();var p=w.SpawnOnLand();p.Values=[90,80,15,15,15,15,15,15];
        for(int i=0;i<3;i++){
            w.SeedHistoricalArt(p);
            var l=w.Laws[i];l.Power=l.Cost=20;l.Up=i==0?0:1;l.Down=i==0?1:0;
        }
        Span<Contribution> rows=stackalloc Contribution[3];
        check(Near(w.Contributions(p,0,rows),.275)&&rows[0].Net==20&&rows[1].Net==5&&rows[2].Net==2.5,
            "20 + 5 + 2.5 equals applied 27.5 percent");
        double pressure=w.Pressure(p),rate=w.Rate(p);
        check(Near(pressure,(.18+.22+.22+2*.6)*1.6),"raw personal costs and two opposing pairs counted once each");
        var original=Storage.Hash(w);var f=new MindFrame();
        w.Observe(p,f);Span<int> axes=stackalloc int[8];w.DecisionAxes(p,axes);
        check(axes[0]==84&&axes[1]==86&&Storage.Hash(w)==original,"decision axes are reversible without editing personality or history");
        double weight=f.Weight[(int)Meditate];
        (p.Arts[1],p.Arts[2])=(p.Arts[2],p.Arts[1]);w.Observe(p,f);
        check(w.Contributions(p,0,rows)==.275&&rows[1].Id==1&&rows[2].Id==2&&w.Pressure(p)==pressure&&w.Rate(p)==rate&&
            f.Weight[(int)Meditate]==weight,"swap does not change contribution, stress, cultivation or choice");
        w.Laws[2].Power=60;
        check(Near(w.Contributions(p,0,rows),.425)&&rows[0].Id==2&&rows[0].Net==30&&rows[1].Net==10,"strong auxiliary outranks primary");
        w.Laws[2].Condition=LawCondition.Travel;
        check(w.Bonus(p,0)==.25&&Near(w.Pressure(p),1.6),"inactive condition consumes neither attenuation slot nor pressure");
        p.Trips++;
        check(Near(w.Bonus(p,0),.425)&&w.SetActive(p,2,false)&&!w.SetActive(p,2,false)&&p.Arts.Count==3&&
            w.Laws[2].Holders==1&&w.Bonus(p,0)==.25,"stop without forgetting or relinquishing ownership");
        var saved=Round(w);
        check(Storage.Hash(w)==Storage.Hash(saved)&&saved.Bonus(saved.Get(1)!,0)==.25,"suspension survives saving");
        w.Laws[2].Kind=1;
        check(w.Range(p)==0&&w.SetActive(p,2,true)&&w.Range(p)==0&&w.Bonus(p,1)==.3,"movement arts accelerate walking without bypassing realm flight rules");
        w.Apply(schema,new(w.Config){["lawAxis"]=0});w.Observe(p,f);
        check(f.Weight[(int)Meditate]!=weight&&p.Values[0]==90,"effective axes change actual deliberation");
        p.Suspended=[99];Reject(()=>Round(w),"suspending an unknown art");

        w=New();p=w.SpawnOnLand();w.SeedHistoricalArt(p);
        var art=w.Laws[0];art.Down=0;art.Up=1;art.Cost=100;p.Values[0]=100;
        w.Apply(schema,new(w.Config){["calm"]=30,["strain"]=10,["releaseMonths"]=4});
        p.Stress=99.9;w.Attune(p,Calm,2);w.Advance(Month);
        check(p.Devil&&p.DarkPath&&p.Scar&&p.Act==Calm&&p.Mind.Recent[0].Priority[(int)Calm]==5,"loss of control overrides inhibition");
        w.SetActive(p,0,false);
        int Events(Deed kind)=>p.History.Count(h=>h.Type==kind);
        for(int i=0;i<30&&p.Devil;i++)w.Advance(Month);
        check(!p.Devil&&p.DarkPath&&Events(Deed.Devil)==1&&Events(Deed.Ease)==1&&Events(Deed.Lucid)==1&&Events(Deed.Clean)==0,
            "stress eases then lucidity, distinct from release");
        w.Advance(Year);check(p.Act!=Calm&&p.DarkPath,"lucid character can choose while the affinity remains");
        p.Stress=19;w.Advance(2*Month);check(p.SteadyMonths==2,"two low months count");
        p.Stress=22;w.Advance(Month);check(p.SteadyMonths==0,"interrupted progress resets");
        p.Stress=19;w.Advance(3*Month);
        var copy=Round(w);
        w.Advance(Month);copy.Advance(Month);
        check(Storage.Hash(w)==Storage.Hash(copy)&&!p.DarkPath&&p.Scar&&Events(Deed.Clean)==1&&p.SteadyMonths==0,"reload at final month exits exactly once");
        w.Advance(Year);
        check(!p.Devil&&Events(Deed.Clean)==1&&w.Pressure(p)==0&&p.Stress<19,"no spontaneous relapse without pressure");
        w.SetActive(p,0,true);
        check(Near(w.Pressure(p),19.5),"permanent scar affects future conflicts");
        for(int m=0;m<72&&!p.Devil;m++)w.Advance(Month);
        check(p.Devil&&Events(Deed.Relapse)==1&&Events(Deed.Devil)==1&&Storage.Hash(w)==Storage.Hash(Round(w)),
            "renewed conflict causes a single relapse, never a second first episode");
        p.Scar=false;Reject(()=>Round(w),"inconsistent path and scar");
        w=New();p=w.SpawnOnLand();w.SeedHistoricalArt(p);
        var book=w.Laws[0];book.Down=2;book.Up=3;book.Cost=100;p.Values[2]=100;
        p.Xp=w.Need(p);double normal=w.Pressure(p);p.Act=Retreat;p.Until=Year;
        check(Near(w.Pressure(p),normal*3),"retreat multiplies only existing conflict");
        p.Stress=99.9;w.Advance(Month);
        check(p.Act==Calm&&p.Xp==w.Need(p)&&p.Rank==0&&p.History.Count(e=>e.Type==Deed.Fail)==1,
            "crisis interrupts retreat without consuming accumulated cultivation");
        w=New();var mentor=w.SpawnOnLand();var novice=w.SpawnOnLand();
        w.SeedHistoricalArt(mentor);
        check(w.Apprentice(mentor,novice,true)&&w.BeginLesson(mentor,novice,0),"心魔前师徒已开始实际授业");
        mentor.Values[w.Laws[0].Down]=100;w.Laws[0].Cost=100;mentor.Stress=99.9;
        w.Advance(Month);
        check(mentor.Act==Calm&&novice.Act==Rest&&novice.Pending<0&&mentor.Pending<0&&novice.Arts.Count==0&&
            !w.BeginLesson(mentor,novice,0)&&Storage.Hash(w)==Storage.Hash(Round(w)),
            "acute teaching interruption releases both sides without teaching an unearned law");
        w=New();var teacher=w.SpawnOnLand();var junior=w.SpawnOnLand();w.SeedHistoricalArt(teacher);
        check(w.Apprentice(teacher,junior,true)&&w.BeginLesson(teacher,junior,0)&&w.Laws[0].Lineage.Count==1,
            "apprenticeship and pending lesson are not acquisition");
        w.Advance(w.I("lesson")*Month-1);copy=Round(w);copy.Die(copy.Get(1)!,"身故");
        check(copy.Laws[0].Lineage is [{Kind:Succession.Founder},{Kind:Succession.Lost}]&&copy.Get(2)!.Arts.Count==0,
            "teacher death one tick early leaves one shrine without false succession");
        w.Advance(1);copy=Round(w);copy.Die(copy.Get(1)!,"身故");
        check(copy.Laws[0].Lineage[^1] is {Kind:Succession.Lesson,Source:1,Generation:2}&&copy.Laws[0].Shrine<0,"completed lesson survives death");
        teacher.End=junior.End=w.Tick+1;
        w.Advance(1);
        check(w.Laws[0].Lineage.Count(t=>t.Kind==Succession.Lost)==1&&w.Laws[0].Holders==0&&w.Laws[0].Shrine==junior.Site,
            "simultaneous extinction leaves exactly one relic");
        var heir=w.SpawnOnLand();var peer=w.SpawnOnLand();
        w.Attune(heir,Meditate,1);w.Attune(peer,Meditate,1);
        heir.ReconsiderRoad=peer.ReconsiderRoad=true;copy=Round(w);w.Advance(Month);copy.Advance(Month);
        var law=w.Laws[0];
        check(law.Holders==1&&law.Lineage[^1] is {Kind:Succession.Ruin,Source:1,Generation:2}&&
            w.Natural==0&&heir.Arts.Single()==0&&peer.Arts.Count==0&&law.Shrine<0&&Storage.Hash(w)==Storage.Hash(copy),
            "two seekers, one recovery of same art with no new discovery");
        var firstName=heir.Name;heir.Name="改名";w.Die(heir,"身故");
        check(law.Lineage[^2].Name==firstName&&law.Lineage[^1].Name=="改名"&&w.Books.Count==0,"historical names remain in context without unstarred biographies");
        peer.Until=w.Tick+1;w.Advance(1);
        check(law.Lineage[^1] is {Kind:Succession.Ruin,Source:3,Generation:3}&&Storage.Hash(w)==Storage.Hash(Round(w)),
            "second interruption and recovery across generations");
        law.Lineage[^1]=law.Lineage[^1] with{Source=999};Reject(()=>Round(w),"mismatched source of a recovered technique");
    }
}
