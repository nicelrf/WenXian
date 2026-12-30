using WenXian.Sim;
using static WenXian.Sim.World;

internal static class DivineEditorTests {
    public static void Run(Rules rules,Action<bool,string> check){
        const int side=128,mid=64*side+64;
        var map=Region.Generate(315,0,side,side,pixels:Enumerable.Repeat((byte)1,side*side).ToArray());
        var settings=new Dictionary<string,double>(rules.Default){["visitors"]=0,["sectChance"]=0,["risk"]=0,["insight"]=0};
        var w=new World(761,0,rules,settings,[map]);
        Actor Add(int cell,bool woman=false){
            var p=w.SpawnAt(0,cell,new BirthPlan{Type=4,Roots=1,Woman=woman});
            p.Until=Year*4;w.SetConsignment(p,false);
            return p;
        }
        World Reload()=>Storage.Decode(Storage.Encode(w),rules);
        void AssertRound(string title){
            var copy=Reload();
            check(Storage.Hash(w)==Storage.Hash(copy),"divine "+title+" round trip");
        }
        void Ok(string error,string title)=>check(error=="","divine "+title+" "+error);
        var a=Add(mid-2);var b=Add(mid+2,true);
        var vital=new DivineVital("江照月",31,2,Discipline.Spirit,3,347,62,77,false);
        string original=Storage.Hash(w);
        check(w.EditVital(a,vital with{Roots=0})!=""&&w.EditVital(a,vital with{Years=-1})!=""&&
            w.EditVital(a,vital with{Xp=double.NaN})!=""&&w.EditVital(a,vital with{Rank=5})!=""&&
            w.EditNatures(a,[0,0])!=""&&w.EditBond(a,b,new(99,20,-101,3))!=""&&
            w.EditWealth(a,new(123,1,2,3,-1,5,6))!=""&&Storage.Hash(w)==original,"divine reject invalid batches atomically");
        Ok(w.EditVital(a,vital),"identity and cultivation");
        check(a.Name==vital.Name&&a.Roots==31&&a.Left(w.Tick)==347&&a.Rank==2&&a.Path==Discipline.Spirit&&a.Xp==3&&
            a.Wolves?.Count==2&&Math.Abs(a.Fatigue-.23)<1e-6&&Math.Abs(a.Spirit/w.Stats(a).Spirit-.62)<1e-6,"divine personal values");
        int law=a.Arts.Single();a.Wolves![0].Level=4;
        Ok(w.EditVital(a,vital with{Rank=1,Path=Discipline.Body}),"switch discipline");
        check(a.Wolves==null&&a.SealedPack!=null&&a.SealedArts!.Contains(law)&&a.Arts.Count==1&&w.Laws[law].Holders==1,"divine seal incompatible disciplines");
        AssertRound("sealed wolves");
        Ok(w.EditVital(a,vital with{Rank=0,Path=Discipline.None,Xp=0}),"return to qi");
        check(a.Arts.Count==0&&a.SealedArts?.Count==2,"divine seals on demotion");
        int known=w.Laws.Count;
        var loss=Reload();loss.Die(loss.Get(a.Id)!,"寿尽");
        check(loss.Laws.Count==2&&loss.Laws.All(l=>l.Shrine<0&&l.Holders==0&&l.Lineage[^1].Kind==Succession.Lost),"sealed foundation arts go extinct without public ruins");
        Storage.Decode(Storage.Encode(loss),rules);
        w.PlanPath(a,Discipline.Spirit);w.Promote(a,true);
        check(w.Laws.Count==known&&a.Arts.Single()==law&&a.Wolves?.Count==2&&a.Wolves[0].Level==4,"divine restore without rerolling art or wolves");
        AssertRound("restored wolves");
        var originalBirth=(a.Origin,a.ExtraLife);
        var axes=DivineAxes(w.Seed,a.Id,1);
        Ok(w.EditMind(a,new(1,1,16,12.5,2,axes)),"mind");
        Ok(w.EditNatures(a,[a.NatureIds.Contains(0)?1:0]),"nature");
        check((a.Origin,a.ExtraLife)==originalBirth,"mind and nature edits preserve birth and lifespan bonus");
        check(a.Mood==16&&a.Type==1&&a.Goal==1&&a.Demon==2&&a.Stress==12.5&&a.Values.SequenceEqual(axes)&&a.NatureIds.Length==1,"divine changed psychology");
        Ok(w.EditWealth(a,new(1240,12,34,56,78,90,11)),"inventory");
        check(a.Stones==1240&&a.Bag.Pills==12&&a.Bag.Ore==34&&a.Bag.Brushes==11,"divine exact quantities");
        a.PreviouslyMet(b);
        Ok(w.EditBond(a,b,new(89,52,-70,-62)),"asymmetric bond");
        check(a.Affinity(b.Id)==89&&b.Affinity(a.Id)==-70&&a.Links[b.Id].Trust==52&&b.Links[a.Id].Trust==-62,"divine independent directions");
        Ok(w.EditTie(a,b,DivineTie.Teach),"apprentice");
        check(b.Teacher==a.Id&&w.EditTie(a,b,DivineTie.Study)!=""&&w.EditTie(a,b,DivineTie.Pair)!="","divine prevent cycles and marriage");
        Ok(w.EditTie(a,b,DivineTie.Unbind),"release apprentice");
        Ok(w.EditTie(a,b,DivineTie.Admire),"one sided attraction");
        Ok(w.EditTie(a,b,DivineTie.Pair),"pair");
        AssertRound("mind, relationship and marriage");
        Ok(w.EditTie(a,b,DivineTie.Unpair),"release pair");
        w.PlanPath(b,Discipline.Spirit);w.Promote(b,true);
        w.SeedHistoricalArt(a);
        var f=w.Laws[^1];
        Ok(w.EditArt(f,new("青山诀",2,46,8,3,1,LawCondition.Any)),"art");
        Ok(w.DivineGrant(b,f),"grant");
        check(f.Name=="青山诀"&&f.Holders==2&&f.Power==46&&f.Cost==8&&w.DivineGrant(b,f)!=""&&f.Lineage.Count==2,"divine grants while preserving lineage");
        AssertRound("teach");
        Sect Found(int cell){
            var lead=Add(cell);w.PlanPath(lead,Discipline.Body);w.Promote(lead,true);
            lead.Stones=5000;check(w.FoundSect(lead),"divine establish fixture");
            return w.Leads(lead)!;
        }
        var s=Found(mid-28);var t=Found(mid+28);
        var prior=w.Get(s.Leader)!;
        Ok(w.EditCourt(s,"归云宗",new(9999,55,12,34,56,78,90)),"court and treasury");
        check(w.Dynasties[s.Id].Name=="归云宗"&&s.Stones==9999&&s.Pills==55&&s.Stock.Ink==78&&s.Accounts.Last().Balance==9999,"divine ledger tracks vault");
        Ok(w.EditOffice(s,a,DivineOffice.Enter),"enter");
        check(w.EditCourt(s,"新宗",new(33,55,12,34,56,78,90),a,-1)!=""&&s.Name=="归云宗"&&s.Stones==9999,
            "divine reject bad loyalty before changing name or treasury");
        Ok(w.EditCourt(s,"归云宗",new(9998,55,12,34,56,78,90),a,98),"belonging and treasury together");
        check(a.Belonging==98&&s.Stones==9998,"divine apply loyalty and vault in one confirmation");
        Ok(w.EditOffice(s,a,DivineOffice.Elder),"appoint elder");
        Ok(w.EditOffice(s,a,DivineOffice.Heir),"designate heir");
        AssertRound("member");
        Ok(w.EditOffice(s,a,DivineOffice.Head),"take office");
        check(s.Leader==a.Id&&s.Heir==0&&w.MemberOf(prior)==s&&s.Elders.Count==0,"divine transfer head without losing old head");
        Ok(w.EditOffice(s,prior,DivineOffice.Leave),"leave");
        Ok(w.EditDiplomacy(s,t,62,2,6),"diplomacy");
        check(w.Treaty(s,t) is {Trust:62,Disputes:2,PeaceUntil:6*Month},"divine shared diplomatic relation");
        AssertRound("leadership");
        var saved=Reload();
        w.Advance(Year);saved.Advance(Year);
        check(Storage.Hash(w)==Storage.Hash(saved),"divine world agrees a year after reload");

        w=new World(761,0,rules,settings,[Region.Generate(315,0,side,side,pixels:Enumerable.Repeat((byte)1,side*side).ToArray())]);
        var teacher=Add(mid);var student=Add(mid,true);
        w.PlanPath(teacher,Discipline.Spell);w.Promote(teacher,true);
        w.PlanPath(student,Discipline.Spell);w.Promote(student,true);
        int lesson=teacher.Arts.Single();
        student.PreviouslyMet(teacher);
        Ok(w.EditTie(student,teacher,DivineTie.Study),"assign teacher");
        check(w.BeginLesson(teacher,student,lesson),"divine begin paired lesson");
        DivineVital Current(Actor p)=>new(p.Name,p.Roots,p.Rank,p.Path,p.Xp,null,null,null,p.DisabledByWound);
        long lessonEnd=student.Until;
        Ok(w.EditVital(student,Current(student) with{Spirit=60,Stamina=70,Disabled=true}),"adjust vitals during a lesson");
        check(student.Act==Work.Learn&&teacher.Act==Work.Teach&&student.Until==lessonEnd,"divine preserves compatible paired lesson");
        Ok(w.EditVital(student,Current(student) with{Rank=0,Path=Discipline.None}),"demote during incompatible lesson");
        check(student.Act==Work.Rest&&teacher.Act==Work.Rest&&!student.Arts.Contains(lesson),"divine ends incompatible lesson for both sides");
        AssertRound("interrupted lesson");

        string duelBlock=w.DuelBlock(teacher,student,DuelMotive.Spar);
        check(w.Challenge(teacher,student,DuelMotive.Spar)!=null,"divine begin spar "+duelBlock);
        var bout=teacher.Encounter;
        Ok(w.EditVital(teacher,Current(teacher) with{Name="顾青山",Spirit=38}),"rename and change spirit during spar");
        Ok(w.EditVital(teacher,Current(teacher) with{Rank=2,Path=Discipline.Spirit}),"change cultivation during spar");
        check(teacher.Encounter==bout&&student.Encounter==bout&&teacher.Wolves?.Count==2,"divine preserves active fight after cultivation changes");
        AssertRound("edited fighters");

        var walker=Add(mid+4);
        check(w.Send(walker,w.Locate(0,mid+18),false,out string travel),"divine start ground route "+travel);
        w.Advance(2);
        var position=w.MotionAt(walker);
        int destination=walker.Target;
        long arrival=walker.Until;
        Ok(w.EditVital(walker,Current(walker) with{Rank=1,Path=Discipline.Body,Stamina=60}),"edit while walking");
        check(walker.Target==destination&&walker.Until==arrival&&w.MotionAt(walker)==position&&Math.Abs(walker.Fatigue-.4)<1e-6,
            "divine applies stamina immediately without moving or delaying walker");
        AssertRound("edited stamina during travel");
        var reloaded=Reload();
        w.Advance(1);reloaded.Advance(1);
        check(walker.Fatigue is >=.399 and <.6&&Storage.Hash(w)==Storage.Hash(reloaded),"divine edited stamina persists after a tick and reload");

        var pilot=Add(mid-20);
        w.Promote(pilot,true);w.Promote(pilot,true);
        check(w.Possess(pilot)&&w.ToggleFlight(Way.Escape)==null&&pilot.Pilot!=null,"divine begin free flight");
        Ok(w.EditVital(pilot,Current(pilot) with{Stamina=20}),"adjust stamina while flying");
        check(pilot.Pilot!=null&&Math.Abs(pilot.Fatigue-.8)<1e-6,"divine preserves viable flight");
        Ok(w.EditVital(pilot,Current(pilot) with{Rank=1}),"demote while flying");
        check(pilot.Rank==1&&pilot.Pilot==null&&w.IsPossessed(pilot),"divine lands when new cultivation cannot sustain flight");
        AssertRound("edited flight");
    }
}
