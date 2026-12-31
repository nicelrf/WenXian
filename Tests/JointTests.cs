using WenXian.Sim;
using static WenXian.Sim.Work;
using static WenXian.Sim.World;

static class JointTests {
    public static void Run(Rules schema,Action<bool,string> check){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),schema);
        World New(int risk=0)=>new World(714,0,schema,new(schema.Default){["risk"]=risk,["insight"]=0,["take"]=100},
            [Region.Generate(714,0,128,128,pixels:Enumerable.Repeat((byte)Ground.Grass,128*128).ToArray())]);
        void At(World w,long t)=>w.Advance(t-w.Tick);
        (World w,Actor a,Actor b) School(bool last=false){
            var w=New();var a=w.SpawnOnLand();var b=w.SpawnOnLand();
            a.Until=10000;
            void SendPupil(Actor pupil,int steps){
                if(!w.Apprentice(a,pupil,true)||!w.Send(pupil,w.Locate(0,w.Cell(a.Site)+steps),false))
                    throw new Exception("弟子未能下山");
                while(pupil.Moving&&pupil.Until>w.Tick&&pupil.Until<Year)At(w,pupil.Until);
                if(pupil.Moving||pupil.Site==a.Site)throw new Exception("应召前弟子未抵达远处落脚点");
                pupil.Until=10000;w.Attune(pupil,Keep,1);
            }
            w.SeedHistoricalArt(a);SendPupil(b,12);
            if(last){
                SendPupil(w.SpawnOnLand(),-12);
                a.End=w.Tick+2*Year;
            }
            w.Attune(a,Summon,1);a.Until=w.Tick+1;
            a.ReconsiderRoad=true;w.Advance(1);return(w,a,b);
        }
        var (w,a,b)=School();
        check(a.Act==Summon&&b.Incoming==null&&!b.Moving&&a.Invitation is {Purpose:Summon,Received:false,Depart:0},"master requests the return of a distant pupil");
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
        check(w.Send(a,w.Locate(0,w.Cell(a.Site)-10),false)&&b.Plan==null&&b.Links[a.Id].Memories?.Single().Kind==Grace.Absence,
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
            var w=New();var maker=w.SpawnAt(0,w.Cell(w.LandSpot())+6);w.SeedHistoricalArt(maker);w.Die(maker,"寿尽");
            var a=w.SpawnOnLand();var b=w.SpawnOnLand(1);
            a.Friend=b.Id;b.Friend=a.Id;b.Until=10000;
            a.Links[b.Id]=new Bond{Like=100,Trust=100};b.Links[a.Id]=new Bond{Like=100,Trust=100};
            a.PreviouslyMet(b);a.ReconsiderRoad=true;w.Attune(a,Share,1);
            // Decline ordinary outings so the invitation concerns the sensed relic.
            w.Attune(a,Keep,2);w.Attune(a,Invite,1);w.Attune(b,Keep,1);
            At(w,Month);return(w,a,b);
        }
        (w,a,b)=Pair();
        check(a.Act==Invite&&a.Plan is {Art:0,Depart:0,Received:false}&&a.Plan.Site==w.Laws[0].Shrine&&b.Incoming==null,"specific relic is included in invitation");
        int shrine=a.Plan!.Site;At(w,a.Until);
        check(a.Moving&&b.Moving&&a.Act==Invite&&b.Act==Keep&&a.Focus==shrine&&b.Focus==shrine,"expedition participants travel independently");
        long meet=a.Plan!.Meet;At(w,Math.Min(a.Until,b.Until));
        check(w.Tick<meet&&w.Laws[0].Holders==0&&(a.OnDuty||b.OnDuty),"first leg never awards a law before meeting");
        clone=Round(w);At(w,meet);At(clone,meet);
        check(a.Site==shrine&&b.Site==shrine&&a.Plan==null&&b.Plan==null&&w.Laws[0].Shrine<0&&
            a.History.Count(e=>e.Type==Deed.Expedition)==1&&b.History.Count(e=>e.Type==Deed.Expedition)==1&&
            Storage.Hash(w)==Storage.Hash(clone),"two real arrivals trigger one joint settlement, identical after reload");
        check(w.Laws[0].Holders==2&&Owed(b,a.Id)?.Kind==Grace.SharedLaw,"sharing a relic records a debt to the one who shared");
        (w,a,b)=Pair();At(w,a.Until);meet=a.Plan!.Meet;
        var third=w.Spawn(w.Laws[0].Shrine);third.Until=w.Tick+1;At(w,meet);
        check(third.Arts.Count==1&&w.Laws[0].Holders==1&&a.Plan==null&&b.Plan==null&&a.Arts.Count+b.Arts.Count==0&&
            !a.History.Any(e=>e.Type==Deed.Expedition),"a third party may get there first, no duplicate law");
        (w,a,b)=Pair();w.Attune(b,Keep,2);At(w,a.Until);
        check(a.Plan==null&&b.Plan==null&&a.Mind.Practice[(int)Invite]==0&&b.Links[a.Id].Memories==null,"refusal is not a breach");
        w=New(100);
        a=w.SpawnOnLand();b=w.SpawnOnLand();
        w.SeedHistoricalArt(a);
        check(w.Apprentice(a,b,true)&&w.BeginLesson(a,b,0),"求援前师徒先在本地开始授业");
        w.Attune(a,Meditate,1);w.Attune(b,Meditate,1);a.ReconsiderRoad=b.ReconsiderRoad=true;
        At(w,a.Until);
        b.Until=10000;w.Attune(a,Plea,1);
        check(Owed(b,a.Id)?.Kind==Grace.Lesson&&w.Send(a,w.Locate(0,w.Cell(a.Site)+10),false),"弟子铭记授业之恩后师父独自远行");
        At(w,a.Until);
        var call=a.Mind.Request;var preview=new MindFrame();w.Observe(b,preview);
        check(call!=null&&call.Delivered>w.Tick&&b.Alert==null&&preview.Request==null&&!preview.Available(Aid),"undelivered letter cannot enable remote aid");
        clone=Round(w);At(w,call!.Delivered);
        check(b.Alert==call&&b.Act==Aid&&b.Moving&&b.Mind.Recent[0].Motive?.Contains("授业之恩")==true&&a.Mind.Practice[(int)Plea]==0,"responder remembers a concrete lesson before setting out");
        long recovery=a.Until;
        while(b.Moving&&b.Until>w.Tick&&b.Until<recovery)At(w,b.Until);
        At(clone,w.Tick);
        check(a.Mind.Tended&&a.Mind.Request==null&&b.Alert==null&&a.Mind.Practice[(int)Plea]==1&&Owed(b,a.Id)==null&&
            Owed(a,b.Id)==null&&b.History.Count(e=>e.Type==Deed.Repaid)==1&&Storage.Hash(w)==Storage.Hash(clone),
            "rescuing teacher clears tuition debt without creating a rolling debt in reverse");
    }
}
