using WenXian.Sim;
using static WenXian.Sim.World;
using static WenXian.Sim.Work;

static class FrictionTests {
    public static void Run(Rules schema,Action<bool,string> check){
        World Round(World w)=>Storage.Decode(Storage.Encode(w),schema);
        World New(int seed)=>new(seed,0,schema,new(schema.Default){["risk"]=0,["insight"]=0},
            [Region.Generate(seed,0,128,128,pixels:Enumerable.Repeat((byte)Ground.Grass,128*128).ToArray())]);

        bool walked=false,kept=false;
        for(int seed=1;seed<=180&&!(walked&&kept);seed++){
            var w=New(seed);var guest=w.SpawnOnLand();var host=w.SpawnOnLand(1);
            guest.PreviouslyMet(host);guest.ReconsiderRoad=true;guest.Goal=1;
            guest.NatureIds=[Array.FindIndex(Natures,n=>n.Name=="贪婪")];
            host.Until=5000;guest.Friend=host.Id;host.Friend=guest.Id;
            w.Attune(guest,Visit,1);w.Attune(host,Keep,1);
            w.Advance(Month);
            if(!guest.Corresponding)continue;
            long reply=guest.Until;w.Advance(reply-w.Tick);
            if(guest.Act==Keep){kept=true;continue;}
            if(guest.History.All(f=>f.Type!=Deed.Reneged))continue;
            walked=true;
            var mind=guest.Mind.Recent[0];
            check(guest.Moving&&guest.Act==Wander&&mind.Available(Keep)&&mind.Choice==Wander&&mind.Motive!.Contains("失约")&&
                guest.Plan==null&&host.Plan==null&&guest.Mind.Practice[(int)Keep]==0,"unforced detour wins the real draw and cancels both reservations");
            var letter=w.Letters!.Single();var replay=Round(w);
            check(letter.Kind==NoticeKind.Admission&&host.Ties?.Cases==null&&host.History.All(e=>e.Type!=Deed.PromiseLost),
                "no remote grievance before admission reaches host");
            w.Advance(letter.Due-w.Tick);replay.Advance(letter.Due-replay.Tick);
            var d=host.Ties!.Cases!.Single();
            check(d.Cause==Offense.Absence&&d.Origin==reply&&d.Known==letter.Due&&d.Known>d.Origin&&
                host.History.Count(e=>e.Type==Deed.PromiseLost)==1&&w.Letters==null&&Storage.Hash(w)==Storage.Hash(replay),
                "dated no-show notice is delivered exactly once across save");
        }
        check(walked&&kept,"a traveller can keep the appointment or choose to wander");

        bool captured=false;
        for(int seed=1;seed<=120&&!captured;seed++){
            var w=new World(seed,0,schema,new(schema.Default){["risk"]=0,["insight"]=0},[Region.Generate(seed,0,128,128)]);
            var map=w.Maps[0];
            var cell=Enumerable.Range(0,map.Cells.Length).FirstOrDefault(k=>map.OpenGround(k)&&map.LandSize(k)>256&&map.Qi(k,100)>=1.15,-1);
            if(cell<0)continue;
            var p=w.SpawnAt(0,cell);var other=w.SpawnAt(0,cell);
            if(!w.AllowsLeisure(p,0,p.X,p.Y))continue;
            p.PreviouslyMet(other);p.ReconsiderRoad=true;
            w.Tick=100;p.Until=101;other.Until=500;other.Act=Meditate;
            p.Xp=w.Need(p)*.94;other.Xp=w.Need(other)*.96;
            w.Attune(p,Meditate,1);
            p.NatureIds=[Array.FindIndex(Natures,n=>n.Name=="贪婪")];
            w.Reindex();var hash=Storage.Hash(w);var view=new MindFrame();
            for(int k=0;k<4;k++)w.Observe(p,view);
            if(Storage.Hash(w)!=hash)throw new Exception("previews consumed state");
            w.Advance(1);if(other.Ties?.Cases is not {} list)continue;
            captured=true;
            check(list.Single().Cause==Offense.Sabotaged&&list[0].Art==-1&&p.Act==Meditate&&other.Mind.Interrupted&&
                other.Until==w.Tick+1&&other.Mind.Failure[(int)Meditate]==(byte)Inhibit.Displaced,"contested seat actually interrupts meditation near breakthrough");
            var copy=Round(w);w.Advance(200);copy.Advance(200);
            check(Storage.Hash(w)==Storage.Hash(copy)&&other.History.Count(e=>e.Type==Deed.Grudge)==1,"displacement round trip preserves the original cause");
        }
        check(captured,"resource competition is reachable");

        bool rejected=false;
        for(int seed=1;seed<=250&&!rejected;seed++){
            var w=New(seed);var patient=w.SpawnOnLand(1);var responder=w.SpawnOnLand();
            patient.Act=Heal;patient.Until=900;patient.Mind.Rescuer=responder.Id;
            patient.Mind.Request=new(patient.Id,responder.Id,0,5,patient.Site);
            responder.Xp=w.Need(responder)*.92;responder.Goal=0;

            responder.NatureIds=[Array.FindIndex(Natures,n=>n.Name=="薄情"),Array.FindIndex(Natures,n=>n.Name=="贪婪")];
            responder.Links[patient.Id]=new(){Memories=[new(Grace.Rescue,0,0)]};
            responder.PreviouslyMet(patient);w.Reindex();w.Advance(5);
            if(responder.History.All(f=>f.Type!=Deed.TurnedAway))continue;
            rejected=true;
            var msg=w.Letters!.Single();
            check(responder.Act==Meditate&&responder.Alert==null&&patient.Until==900&&patient.Mind.Request==null&&
                patient.Ties?.Cases==null&&msg.Cause==Offense.Forsaken,"voluntary refusal to rescue a benefactor requires a feasible plea, keeps original healing deadline");
            var copy=Round(w);w.Advance(msg.Due-w.Tick);copy.Advance(msg.Due-copy.Tick);
            check(patient.Ties!.Cases!.Single().Severity==4&&Owed(responder,patient.Id)?.Kind==Grace.Rescue&&Storage.Hash(copy)==Storage.Hash(w),
                "refusing a rescuer preserves the underlying debt, delay and gravity");
        }
        check(rejected,"a feasible plea can be explicitly refused");
        {
            var w=New(714);var patient=w.SpawnOnLand(1);var responder=w.SpawnOnLand();
            patient.Act=Heal;patient.Until=7;patient.Mind.Rescuer=responder.Id;
            patient.Mind.Request=new(patient.Id,responder.Id,0,5,patient.Site);
            responder.PreviouslyMet(patient);w.Reindex();w.Advance(6);
            check(patient.Ties?.Cases==null&&patient.Mind.Request==null&&w.Letters==null&&responder.History.All(e=>e.Type!=Deed.TurnedAway),
                "not enough time to arrive is never a refusal");
        }
        foreach(bool byTeacher in new[]{true,false}){
            bool observed=false;
            for(int seed=1;seed<=100&&!observed;seed++){
                var w=New(seed);var elder=w.SpawnOnLand();var first=w.SpawnOnLand();var next=w.SpawnOnLand();
                w.Apprentice(elder,first,true);w.Apprentice(elder,next,true);w.SeedHistoricalArt(elder);
                w.Laws[0].Need=0;elder.Links[next.Id].Like=95;first.Until=500;
                elder.Until=byTeacher?1:500;next.Until=byTeacher?500:1;next.Goal=0;
                w.Advance(1);
                if(first.Ties?.Cases is not {} cases)continue;
                observed=true;var cause=cases.Single();
                check(cause.Cause==(byTeacher?Offense.Favored:Offense.Preempted)&&cause.Target==(byTeacher?elder:next).Id&&
                    elder.Act==Teach&&next.Act==Learn&&first.Arts.Count==0&&cause.Art==0,
                    "a present qualified senior distinguishes partiality from a junior initiating the lesson");
                var copy=Round(w);w.Advance(200);copy.Advance(200);
                check(Storage.Hash(copy)==Storage.Hash(w),"lesson dispute round trip");
            }
            check(observed,"rivalry has an actual witness");
        }
        {
            var w=New(54);var master=w.SpawnOnLand();var target=w.SpawnOnLand();var pupil=w.SpawnOnLand();
            w.Apprentice(master,pupil,true);master.PreviouslyMet(target);w.Send(pupil,w.Locate(0,w.Cell(master.Site)+12),false);
            master.Until=target.Until=2000;w.Advance(pupil.Until-w.Tick);pupil.Until=2000;
            master.Ties=new(){Cases=[new(){Target=target.Id,Cause=Offense.Sabotaged,Site=master.Site,State=Response.Severed}]};
            master.End=w.Tick+25;master.Until=w.Tick+1;master.ReconsiderRoad=true;w.Advance(1);
            var msg=w.Letters!.Single();
            check(msg.Kind==NoticeKind.Wish&&msg.Art==-1&&master.History.Single(e=>e.Type==Deed.Testament).Text.Contains("夺位扰关"),
                "a grave non-scripture grievance can become a last request");
            w.Advance(25);var copy=Round(w);w.Advance(200);copy.Advance(200);
            check(w.Get(master.Id)==null&&pupil.History.Count(e=>e.Type==Deed.Answer)==1&&Storage.Hash(w)==Storage.Hash(copy),
                "sealed non-scripture wish reaches a pupil after death, without duplicating the answer");
            pupil.Ties!.Cases![0].Art=0;
            try{Round(w);throw new Exception("invalid art accepted");}catch(InvalidDataException){check(true,"invalid dispute metadata rejected");}
        }
    }
}
