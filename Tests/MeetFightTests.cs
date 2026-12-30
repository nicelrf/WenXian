using WenXian.Sim;

static class MeetFightTests {
    static void CheckSaluteMarks(Action<bool,string> check){
        var center=new MeetFoot(5296,3172);
        MeetFoot Point(double x,double y)=>new(center.X+x,center.Y+y*.5);
        bool Valid(MeetFoot a,MeetFoot b,int side){
            var (p,q)=World.MeetSaluteMarks(center,a,b,side);
            return p.Gap(center)<=World.MeetStageRadius&&q.Gap(center)<=World.MeetStageRadius&&
                p.Gap(q)>=52-1e-7&&World.MeetSaluteMarks(center,a,b,side)==(p,q);
        }
        // Back away from the opponent, even when the first fighter entered
        // from the opposite side. Treat one map pixel in Y as two in X.
        bool reverse=true,boundary=true;
        for(int i=0;i<32;i++){
            double angle=Math.Tau*i/32,x=Math.Cos(angle),y=Math.Sin(angle);
            int side=i%2==0?1:-1;
            var a=Point(x*5,y*5);var b=Point(-x*5,-y*5);
            var (p,q)=World.MeetSaluteMarks(center,a,b,side);
            reverse&=Valid(a,b,side)&&(p.X-a.X)*x+2*(p.Y-a.Y)*y>0&&(q.X-b.X)*x+2*(q.Y-b.Y)*y<0;
            var edge=Point(x*125.999,y*125.999);
            var radial=Point(x*119,y*119);
            var tangent=Point(x*125-y*7,y*125+x*7);
            boundary&=Valid(edge,edge,side)&&Valid(edge,radial,side)&&Valid(radial,edge,side)&&Valid(edge,tangent,side);
        }
        check(reverse,"近身决胜后按最后站位向后退开，三十二个方向均相距至少五十二");
        check(boundary,"台沿同点、径向贴身和侧向相邻均在台内留出还礼距离");
        var left=World.MeetSaluteMarks(center,center,center,-1);
        var right=World.MeetSaluteMarks(center,center,center,1);
        check(Valid(center,center,-1)&&Valid(center,center,1)&&left.A.X<center.X&&left.B.X>center.X&&
            right.A.X>center.X&&right.B.X<center.X,"台心完全重合时按原上场侧分开，不消耗随机签");
        var farA=Point(0,-55);var farB=Point(0,55);
        check(World.MeetSaluteMarks(center,farA,farB,1)==(farA,farB),"已经相距足够远时在原战位收势");
    }
    public static void Run(Rules rules,Action<bool,string> check){
        CheckSaluteMarks(check);
        World New(int hp=160,int force=1)=>new(418,0,rules,new(rules.Default){
            ["visitors"]=0,["insight"]=0,["shopChance"]=0,["sectChance"]=0,["artisanRate"]=0,
            ["health0"]=hp,["damage0"]=1,["duelForce"]=force,["strikeSpread"]=0,["evadeWill"]=0
        },[Region.Generate(418,0,96,96,pixels:Enumerable.Repeat((byte)Ground.Grass,96*96).ToArray())]);
        const int arenaCell=48*96+48;
        static Actor Add(World w,bool armed=false){
            var p=w.SpawnAt(0,arenaCell,new BirthPlan{Roots=1});
            p.Until=World.Year;
            if(!armed){
                p.Stones=0;
                foreach(var g in p.Bag.Gear)g.Charge=0;
                p.Bag.Papers.Clear();
            }
            p.Bag.AddPaper(Design.Escape,0,0);
            w.RefreshOffers(p);return p;
        }
        static bool EscapeKept(Actor p)=>p.Bag.Papers.Any(x=>x.Kind==Design.Escape&&x.Count==1);
        World Round(World w)=>Storage.Decode(Storage.Encode(w),rules);
        bool Rejected(World w){try{Round(w);return false;}catch(InvalidDataException){return true;}}
        static Duel Finish(World w,Actor p){
            Duel? result=null;
            void Record(Duel d){if(d.MeetPriority>0)result=d;}
            w.DuelResolved+=Record;
            long until=w.Tick+20000;
            while(p.Encounter!=null&&w.Tick<until)w.Advance(1);
            w.DuelResolved-=Record;
            return result??throw new Exception($"arena unfinished at {w.Tick}, {p.Encounter?.Rounds.Count} actions");
        }
        {
            var w=New();var a=Add(w);var b=Add(w);
            check(w.Possess(a)&&w.StartMeetFight(a,b,a.Site,b.Id)&&w.PossessedId==0&&
                !w.Possess(b)&&!w.DodgeToward(a,a.X+25,a.Y)&&w.StayDuel(a.Encounter!)==null,
                "arena ends possession and rejects player control, dodge and stay");
            var f=a.Encounter!.Live!;
            while(a.Encounter!=null&&w.Tick<12000&&(f.A.Meet!.Prior==null||f.A.Casts<=64))w.Advance(1);
            check(w.Tick>240&&a.Encounter is {Rounds.Count:<=128}&&f.A.Casts>64&&f.A.Meet!.Prior!=null,
                "unarmed arena continues past ordinary deadlines and compacts its round log");
            var loaded=Round(w);
            check(Storage.Hash(loaded)==Storage.Hash(w),"long arena restores current health and accumulated hits");
            double health=f.A.Meet!.Health;
            f.A.Meet.Health=10;
            check(Rejected(w),"an unresolved arena at the elimination floor cannot be reloaded");
            f.A.Meet.Health=health;
            var end=Finish(w,a);var replay=Finish(loaded,loaded.Get(a.Id)!);
            check(end.Winner==replay.Winner&&end.Tick==replay.Tick&&Storage.Hash(loaded)==Storage.Hash(w),
                "restored arena reaches the same winner and simulation state");
            check(Math.Min(f.A.Meet!.Health,f.B.Meet!.Health)==10&&Math.Max(f.A.Meet.Health,f.B.Meet.Health)>10&&
                end.Rounds.All(r=>r.Miss||(r.SecondLeads?r.Reply:r.Attack).Loss*160>=1-1e-8)&&
                EscapeKept(a)&&EscapeKept(b)&&!a.SevereWound&&!b.SevereWound&&w.Spars==0&&w.Duels.Count==0,
                "palm hits cost at least one point, stop at ten and never spend an escape paper or settle a normal duel");
            check(w.StartMeetFight(a,b,a.Site,a.Id)&&a.Encounter!.Live!.A.Meet!.Health==160&&a.Encounter.Live.B.Meet!.Health==160,
                "both fighters can immediately return to the stage at full health");
            w.AbortMeetFight(a.Encounter!);
            check(a.Encounter==null&&b.Encounter==null,"aborting an arena releases both fighters");
        }
        foreach(bool lead in new[]{true,false}){
            var w=New(11);var a=Add(w);var b=Add(w);int first=lead?a.Id:b.Id;
            foreach(var p in new[]{a,b}){p.Bag.AddPaper(Design.Bind,0,0);w.RefreshOffers(p);}
            w.StartMeetFight(a,b,a.Site,first);
            var f=a.Encounter!.Live!;
            f.A.Ready=f.B.Ready=w.Tick+1;
            f.A.X=f.A.PrevX=w.Sites[a.Site].X-15;f.B.X=f.B.PrevX=w.Sites[a.Site].X+15;
            w.Advance(1);
            check(f.A.Cast!=null&&f.B.Cast?.Release==f.A.Cast.Release,"both palms release simultaneously");
            var loaded=Round(w);
            var end=Finish(loaded,loaded.Get(a.Id)!);
            check(end.Winner==first&&end.Rounds.Count==1&&end.Rounds[0].SecondLeads!=lead,
                "simultaneous decisive impacts use the saved lot and cancel the later hit");
            static bool KeptShield(Actor p)=>p.Bag.Papers.Any(s=>s.Kind==Design.Bind);
            check(KeptShield(loaded.Get(first)!)&&!KeptShield(loaded.Get(lead?b.Id:a.Id)!),
                "a palm lands for one point even through a stronger ward, and the cancelled blow consumes no ward");
        }
        {
            var w=New();var keeper=Add(w);var other=Add(w);
            w.PlanPath(keeper,Discipline.Spirit);w.Promote(keeper,true);
            w.PlanPath(other,Discipline.Spell);w.Promote(other,true);other.Spirit=0;
            w.AcquireWear(keeper,Armory.Weapon(1,Armory.Staff),true);
            var staff=keeper.Wearing(BodySlot.Weapon)!;
            var wear=staff.Wear;var mana=keeper.Spirit;
            w.StartMeetFight(keeper,other,keeper.Site,keeper.Id);
            var f=keeper.Encounter!.Live!;
            f.A.Ready=1;f.B.Ready=48;
            while(w.Tick<35&&f.A.LastHeal==0)w.Advance(1);
            check(staff.Wear==wear&&keeper.Spirit<mana&&f.A.LastHeal>0&&f.A.Casts==0,
                "arena keeper spends real spirit on wolf support without firing a staff attack");
            while(w.Tick<180&&!keeper.Encounter!.Rounds.Any(r=>r.SecondLeads))w.Advance(1);
            check(keeper.Encounter!.Rounds.Any(r=>r.SecondLeads&&r.Reply.Move=="击掌")&&!f.B.Withdrawing,
                "an exhausted spell wielder stays on stage and closes for an actual palm strike");
            w.AbortMeetFight(keeper.Encounter);
        }
        {
            var w=New(300,10);var a=Add(w,true);var b=Add(w,true);
            var gear=a.Bag.Gear[0];var charge=gear.Charge;
            check(w.Wear(a,gear),"equip a charged needle for the arena cost fixture");
            a.Bag.Papers.Clear();a.Bag.AddPaper(Design.Fire,0,0);a.Bag.AddPaper(Design.Escape,0,0);
            b.Bag.Gear.Clear();b.Bag.Papers.Clear();b.Bag.AddPaper(Design.Escape,0,0);
            w.RefreshOffers(a);w.RefreshOffers(b);
            w.StartMeetFight(a,b,a.Site,a.Id);
            a.Encounter!.Live!.B.Ready=w.Tick+40;
            bool paidNeedle=false,paidSeal=false;
            for(int i=0;i<50&&a.Encounter!=null;i++){
                w.Advance(1);
                paidNeedle|=gear.Charge<charge;
                paidSeal|=!a.Bag.Papers.Any(s=>s.Kind==Design.Fire);
            }
            var end=Finish(w,a);
            check(paidNeedle&&paidSeal&&EscapeKept(a)&&EscapeKept(b)&&
                !end.Attack.Escaped&&!end.Reply.Escaped,"arena spends real relic charge and offensive seals, but never escapes");
        }
    }
}
