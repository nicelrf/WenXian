using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;

static class JointTests {
    public static void Run(Rules schema,Action<bool,string> check){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),schema);
        World New()=>new World(714,0,schema,new(schema.Default){["risk"]=0,["insight"]=0,["take"]=100});
        void At(World w,long t)=>w.Advance(t-w.Tick);
        (World w,Actor a,Actor b) School(bool last=false){
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();
            w.Apprentice(a,b,true);w.SeedHistoricalArt(a);w.Send(b,1,false);
            if(last){
                a.End=2*Year;
                var c=w.SpawnOnLand();w.Apprentice(a,c,true);w.Send(c,1,false);w.Attune(c,Keep,1);
                a.Until=Math.Max(c.Until,b.Until)+1;
            }else a.Until=b.Until+1;
            w.Attune(a,Summon,1);w.Attune(b,Keep,1);
            At(w,a.Until-1);
            foreach(int id in a.Pupils)w.Get(id)!.Until=10000;
            w.Advance(1);return(w,a,b);
        }
        var (w,a,b)=School();
        check(a.Act==Summon&&b.Incoming?.Purpose==Summon&&!b.Moving&&a.Invitation?.Depart==0,"master requests the return of a distant pupil");
        var clone=Round(w);double xp=a.Xp;
        At(w,a.Until);At(clone,w.Tick);
        check(a.Xp>xp&&a.OnDuty&&b.Moving&&b.Act==Keep&&b.Until==a.Plan!.Meet&&Storage.Hash(w)==Storage.Hash(clone),
            "master cultivates while waiting, student departs after reply, deterministic on reload");
        check(b.Mind.Recent[0] is {Rolled:true,Draw:>=0,Choice:Keep}&&Round(w).Get(b.Id)!.Mind.Recent[0].Rolled,
            "journey retains the original decision roll in the saved mind");
        clone=Round(w);At(w,b.Until);At(clone,w.Tick);
        check(a.Act==Teach&&b.Act==Learn&&a.Plan==null&&b.Plan==null&&b.Site==a.Site&&Owed(b,a.Id)==null&&Storage.Hash(clone)==Storage.Hash(w),
            "returning starts tuition, no premature gratitude");
        At(w,a.Until);
        check(Owed(b,a.Id) is {Kind:Grace.Lesson,Art:0}&&b.Arts.Count==1&&b.History.Count(e=>e.Type==Deed.Gratitude)==1,
            "receiving a teaching records the teacher, time and law once");
        clone=Round(Round(w));
        check(Storage.Hash(w)==Storage.Hash(clone)&&clone.Get(b.Id)!.Links[a.Id].Memories!.Count==1,"repeated load does not duplicate favors");
        (w,a,b)=School();At(w,a.Until);
        check(w.Send(a,2,false)&&b.Plan==null&&b.Links[a.Id].Memories?.Single().Kind==Grace.Absence,
            "voluntary breach after acceptance is remembered by the traveler");
        clone=Round(w);At(w,b.Until);At(clone,w.Tick);
        check(a.Act!=Teach&&b.Act!=Learn&&b.Mind.Practice[(int)Keep]==0&&Storage.Hash(clone)==Storage.Hash(w),"broken summons cannot award credit");
        (w,a,b)=School();At(w,a.Until);w.Die(a,"寿尽");At(w,b.Until);
        check(b.Plan==null&&b.Links[a.Id].Memories==null&&!b.History.Any(e=>e.Type==Deed.Reunion),"death cancels without blame or false meeting");
        (w,a,b)=School(true);At(w,a.Until);
        check(a.Pupils.All(id=>w.Get(id)!.Act==Keep)&&a.Pupils.Count(id=>w.Get(id)!.Plan!.Extra)==1,
            "final summons can call more than one available pupil");
        clone=Round(w);At(w,a.Pupils.Max(id=>w.Get(id)!.Until));At(clone,w.Tick);
        check(a.History.Count(e=>e.Type==Deed.Reunion)==2&&a.Pupils.Count(id=>w.Get(id)!.Act==Learn)==1&&Storage.Hash(w)==Storage.Hash(clone),
            "two goodbyes but only one concurrent lesson");
        (World w,Actor a,Actor b) Pair(){
            var w=New();var maker=w.SpawnOnLand(2);w.SeedHistoricalArt(maker);w.Die(maker,"寿尽");
            var a=w.SpawnOnLand();var b=w.SpawnOnLand(1);
            a.Friend=b.Id;b.Friend=a.Id;b.Until=10000;
            a.Links[b.Id]=new Bond{Like=100,Trust=100};b.Links[a.Id]=new Bond{Like=100,Trust=100};
            w.Attune(a,Invite,1);w.Attune(b,Keep,1);
            At(w,Month);return(w,a,b);
        }
        (w,a,b)=Pair();
        check(a.Act==Invite&&a.Plan is {Art:0,Site:2,Depart:0}&&b.Incoming==a.Invitation,"specific relic is included in invitation");
        At(w,a.Until);
        check(a.Moving&&b.Moving&&a.Act==Invite&&b.Act==Keep&&a.Focus==2&&b.Focus==2,"expedition participants travel independently");
        long meet=a.Plan!.Meet;At(w,Math.Min(a.Until,b.Until));
        check(w.Tick<meet&&w.Laws[0].Holders==0&&(a.OnDuty||b.OnDuty),"first leg never awards a law before meeting");
        clone=Round(w);At(w,meet);At(clone,meet);
        check(a.Site==2&&b.Site==2&&a.Plan==null&&b.Plan==null&&w.Laws[0].Shrine<0&&
            a.History.Count(e=>e.Type==Deed.Expedition)==1&&b.History.Count(e=>e.Type==Deed.Expedition)==1&&
            Storage.Hash(w)==Storage.Hash(clone),"two real arrivals trigger one joint settlement, identical after reload");
        check(w.Laws[0].Holders==2&&Owed(b,a.Id)?.Kind==Grace.SharedLaw,"sharing a relic records a debt to the one who shared");
        (w,a,b)=Pair();At(w,a.Until);meet=a.Plan!.Meet;
        var third=w.SpawnOnLand(2);third.Until=w.Tick+1;At(w,meet);
        check(third.Arts.Count==1&&w.Laws[0].Holders==1&&a.Plan==null&&b.Plan==null&&a.Arts.Count+b.Arts.Count==0&&
            !a.History.Any(e=>e.Type==Deed.Expedition),"a third party may get there first, no duplicate law");
        (w,a,b)=Pair();w.Attune(b,Keep,2);At(w,a.Until);
        check(a.Plan==null&&b.Plan==null&&a.Mind.Practice[(int)Invite]==0&&b.Links[a.Id].Memories==null,"refusal is not a breach");
        w=new World(714,0,schema,new(schema.Default){["risk"]=100,["insight"]=0});
        a=w.SpawnOnLand();b=w.SpawnOnLand();w.Apprentice(a,b,true);w.SeedHistoricalArt(a);w.BeginLesson(a,b,0);At(w,a.Until);
        b.Until=10000;w.Attune(a,Plea,1);w.Send(a,1,false);At(w,a.Until);
        var call=a.Mind.Request;var preview=new MindFrame();w.Observe(b,preview);
        check(call!=null&&b.Alert==call&&preview.Request==null&&!preview.Available(Aid),"undelivered letter cannot enable remote aid");
        clone=Round(w);At(w,call!.Delivered);
        check(b.Act==Aid&&b.Moving&&b.Mind.Recent[0].Motive?.Contains("授业之恩")==true&&a.Mind.Practice[(int)Plea]==0,"responder remembers a concrete lesson before setting out");
        At(w,b.Until);At(clone,w.Tick);
        check(a.Mind.Tended&&a.Mind.Request==null&&b.Alert==null&&a.Mind.Practice[(int)Plea]==1&&Owed(b,a.Id)==null&&
            Owed(a,b.Id)==null&&b.History.Count(e=>e.Type==Deed.Repaid)==1&&Storage.Hash(w)==Storage.Hash(clone),
            "rescuing teacher clears tuition debt without creating a rolling debt in reverse");
    }
}
